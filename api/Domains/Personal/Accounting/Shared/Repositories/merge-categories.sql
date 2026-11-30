-- 平台库一次性迁移。先备份，停止旧版本写入，再用 psql -v ON_ERROR_STOP=1 -f 执行。
BEGIN;
LOCK TABLE personal_accounting_category, personal_accounting_entry,
    personal_accounting_budget, personal_accounting_template IN SHARE ROW EXCLUSIVE MODE;

-- 已经引用同一个原始分类的副本沿用原始创建者。独立创建的分类仍归创建者。
UPDATE personal_accounting_category c
SET created_by_user_id = source.created_by_user_id
FROM personal_accounting_category source
WHERE c.shared_space_id IS NOT NULL AND c.source_category_id = source.id
    AND source.shared_space_id IS NULL AND source.created_by_user_id IS NOT NULL;

CREATE TEMP TABLE category_merge ON COMMIT DROP AS
SELECT id AS old_id, first_id AS keep_id
FROM (
    SELECT id, first_value(id) OVER (
        PARTITION BY created_by_user_id, kind, btrim(name)
        ORDER BY created_at NULLS LAST, id
    ) AS first_id
    FROM personal_accounting_category
    WHERE NOT is_deleted AND created_by_user_id IS NOT NULL
) ranked
WHERE id <> first_id;
CREATE UNIQUE INDEX ON category_merge (old_id);

-- 保留已有分类层级；若最早项是子分类，将它提升到被合并的一级位置。
UPDATE personal_accounting_category keep SET parent_id = NULL
WHERE keep.parent_id IS NOT NULL AND EXISTS (
    SELECT 1 FROM category_merge m JOIN personal_accounting_category duplicate ON duplicate.id = m.old_id
    WHERE m.keep_id = keep.id AND duplicate.parent_id IS NULL
);
UPDATE personal_accounting_category child SET parent_id = m.keep_id
FROM category_merge m WHERE child.parent_id = m.old_id;

-- 旧共享账本中，成员可以在他人的一级分类下新建自己的分类。
-- 迁移到本人目录后，使用同名的本人一级分类；无对应项时保留该分类为一级。
UPDATE personal_accounting_category child
SET parent_id = (
    SELECT root.id FROM personal_accounting_category root
    WHERE root.created_by_user_id = child.created_by_user_id AND root.kind = child.kind
        AND root.parent_id IS NULL AND root.id <> child.id AND NOT root.is_deleted
        AND btrim(root.name) = btrim(parent.name)
        AND NOT EXISTS (SELECT 1 FROM category_merge m WHERE m.old_id = root.id)
    ORDER BY root.created_at NULLS LAST, root.id LIMIT 1
)
FROM personal_accounting_category parent
WHERE child.parent_id = parent.id AND child.created_by_user_id IS DISTINCT FROM parent.created_by_user_id
    AND (child.shared_space_id IS NOT NULL OR parent.shared_space_id IS NOT NULL);

UPDATE personal_accounting_entry entry
SET category_id = m.keep_id, updated_at = CURRENT_TIMESTAMP
FROM category_merge m WHERE entry.category_id = m.old_id;

-- 预算快照和模板中同时存在 PascalCase、camelCase 以及数字或字符串 ID。
CREATE OR REPLACE FUNCTION pg_temp.merge_category_refs(node jsonb) RETURNS jsonb LANGUAGE plpgsql AS $$
DECLARE result jsonb;
BEGIN
    CASE jsonb_typeof(node)
    WHEN 'object' THEN
        SELECT coalesce(jsonb_object_agg(item.key, CASE
            WHEN m.keep_id IS NULL THEN pg_temp.merge_category_refs(item.value)
            WHEN jsonb_typeof(item.value) = 'string' THEN to_jsonb(m.keep_id::text)
            ELSE to_jsonb(m.keep_id) END), '{}'::jsonb)
        INTO result FROM jsonb_each(node) item
        LEFT JOIN category_merge m ON lower(item.key) = 'categoryid' AND item.value #>> '{}' = m.old_id::text;
    WHEN 'array' THEN
        SELECT coalesce(jsonb_agg(pg_temp.merge_category_refs(item.value) ORDER BY item.ordinality), '[]'::jsonb)
        INTO result FROM jsonb_array_elements(node) WITH ORDINALITY item;
    ELSE result := node;
    END CASE;
    RETURN result;
END $$;

-- 一个预算内多个旧分类合并为同一项时加总额度，保留第一项的字段。
CREATE OR REPLACE FUNCTION pg_temp.merge_budget_items(items jsonb) RETURNS jsonb LANGUAGE sql AS $$
    WITH rows AS (
        SELECT value, ordinality,
            coalesce(value->>'categoryId', value->>'CategoryId', '@' || ordinality::text) AS category,
            coalesce(value->>'amount', value->>'Amount')::numeric AS amount
        FROM jsonb_array_elements(items) WITH ORDINALITY
    ), grouped AS (
        SELECT (array_agg(value ORDER BY ordinality))[1] AS first_item,
            min(ordinality) AS position, sum(amount) AS amount, count(*) AS item_count
        FROM rows GROUP BY category
    )
    SELECT coalesce(jsonb_agg(CASE WHEN item_count > 1 THEN
        jsonb_set(first_item, ARRAY[CASE WHEN first_item ? 'Amount' THEN 'Amount' ELSE 'amount' END], to_jsonb(amount))
        ELSE first_item END ORDER BY position), '[]'::jsonb)
    FROM grouped
$$;

WITH migrated AS (
    SELECT id, pg_temp.merge_budget_items(pg_temp.merge_category_refs(payload::jsonb)) AS value
    FROM personal_accounting_budget WHERE EXISTS (SELECT 1 FROM category_merge)
)
UPDATE personal_accounting_budget b SET payload = m.value::text
FROM migrated m WHERE b.id = m.id AND b.payload::jsonb IS DISTINCT FROM m.value;

WITH rewritten AS (
    SELECT id, pg_temp.merge_category_refs(payload::jsonb) AS value
    FROM personal_accounting_template WHERE EXISTS (SELECT 1 FROM category_merge)
), migrated AS (
    SELECT id, CASE
        WHEN jsonb_typeof(value->'Items') = 'array' THEN jsonb_set(value, '{Items}', pg_temp.merge_budget_items(value->'Items'))
        WHEN jsonb_typeof(value->'items') = 'array' THEN jsonb_set(value, '{items}', pg_temp.merge_budget_items(value->'items'))
        ELSE value END AS value
    FROM rewritten
)
UPDATE personal_accounting_template t SET payload = m.value::text, updated_at = CURRENT_TIMESTAMP
FROM migrated m WHERE t.id = m.id AND t.payload::jsonb IS DISTINCT FROM m.value;

UPDATE personal_accounting_category c
SET source_category_id = CASE WHEN c.id = m.keep_id THEN NULL ELSE m.keep_id END
FROM category_merge m WHERE c.source_category_id = m.old_id;

DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM personal_accounting_entry e JOIN category_merge m ON m.old_id = e.category_id)
        OR EXISTS (SELECT 1 FROM personal_accounting_category c JOIN category_merge m ON m.old_id IN (c.parent_id, c.source_category_id))
        OR EXISTS (SELECT 1 FROM personal_accounting_budget b WHERE b.payload::jsonb <> pg_temp.merge_category_refs(b.payload::jsonb))
        OR EXISTS (SELECT 1 FROM personal_accounting_template t WHERE t.payload::jsonb <> pg_temp.merge_category_refs(t.payload::jsonb))
    THEN RAISE EXCEPTION '仍有数据引用待删除分类，已取消分类去重';
    END IF;
END $$;

DELETE FROM personal_accounting_category c USING category_merge m WHERE c.id = m.old_id;
UPDATE personal_accounting_category SET shared_space_id = NULL
WHERE shared_space_id IS NOT NULL;

SELECT count(*) AS merged_categories FROM category_merge;
COMMIT;
