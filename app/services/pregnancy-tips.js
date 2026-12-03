// 2026-12-04 查阅 NHS 官方页面后用中文整理；保留逐条来源和适用孕周。
// 一般科普不替代个体化产检；随机池只抽取当前阶段适用内容。
const tips = [
  {
    "id": 1,
    "category": "饮食搭配",
    "text": "每天让餐盘里有不同种类的食物，营养来自长期搭配。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/have-a-healthy-diet/"
  },
  {
    "id": 2,
    "category": "饮食搭配",
    "text": "怀孕不需要把饭量简单翻倍，根据饥饿感和产检建议进食。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/have-a-healthy-diet/"
  },
  {
    "id": 3,
    "category": "饮食搭配",
    "text": "尽量规律吃早餐，减少之后依赖高糖零食充饥。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/have-a-healthy-diet/"
  },
  {
    "id": 4,
    "category": "饮食搭配",
    "text": "蔬菜水果提供纤维，有助于维持消化规律。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/have-a-healthy-diet/"
  },
  {
    "id": 5,
    "category": "饮食搭配",
    "text": "新鲜、冷冻和合适的罐装蔬果都可以作为搭配选择。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/have-a-healthy-diet/"
  },
  {
    "id": 6,
    "category": "饮食搭配",
    "text": "糙米、全麦面和燕麦可以替换一部分精制主食。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/have-a-healthy-diet/"
  },
  {
    "id": 7,
    "category": "饮食搭配",
    "text": "主食是能量来源，不必因怀孕就完全戒掉。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/have-a-healthy-diet/"
  },
  {
    "id": 8,
    "category": "饮食搭配",
    "text": "每天安排一些蛋白质食物，例如豆类、熟鸡蛋或瘦肉。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/have-a-healthy-diet/"
  },
  {
    "id": 9,
    "category": "饮食搭配",
    "text": "烹调肉类时可选瘦肉，禽肉去皮并少放额外油脂。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/have-a-healthy-diet/"
  },
  {
    "id": 10,
    "category": "饮食搭配",
    "text": "牛奶和酸奶可以提供钙，选择巴氏杀菌产品。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/have-a-healthy-diet/"
  },
  {
    "id": 11,
    "category": "饮食搭配",
    "text": "选择植物奶时，留意无糖并强化钙的产品。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/have-a-healthy-diet/"
  },
  {
    "id": 12,
    "category": "饮食搭配",
    "text": "加餐可以选原味酸奶配水果。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/have-a-healthy-diet/"
  },
  {
    "id": 13,
    "category": "饮食搭配",
    "text": "洗净的黄瓜或胡萝卜条可以作为清爽加餐。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/have-a-healthy-diet/"
  },
  {
    "id": 14,
    "category": "饮食搭配",
    "text": "燕麦粥或少量全谷早餐食品可以替换部分甜点。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/have-a-healthy-diet/"
  },
  {
    "id": 15,
    "category": "饮食搭配",
    "text": "豆类蔬菜汤也能为一餐增加食物种类。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/have-a-healthy-diet/"
  },
  {
    "id": 16,
    "category": "饮食搭配",
    "text": "甜饮、蛋糕等高糖食品尽量少量、低频享用。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/have-a-healthy-diet/"
  },
  {
    "id": 17,
    "category": "饮食搭配",
    "text": "查看包装上的糖和饱和脂肪信息，帮助选择零食。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/have-a-healthy-diet/"
  },
  {
    "id": 18,
    "category": "饮食搭配",
    "text": "脂肪并非越少越好，可少量使用植物油。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/have-a-healthy-diet/"
  },
  {
    "id": 19,
    "category": "饮食搭配",
    "text": "一餐没搭配完美不必苛责自己，把饮食平衡放到一周来看。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/have-a-healthy-diet/"
  },
  {
    "id": 20,
    "category": "饮食搭配",
    "text": "有特殊饮食需求时，把日常食物清单带给产检人员讨论。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/have-a-healthy-diet/"
  },
  {
    "id": 21,
    "category": "食物安全",
    "text": "喝奶前看一下标签，避免未经巴氏杀菌的奶制品。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/foods-to-avoid/"
  },
  {
    "id": 22,
    "category": "食物安全",
    "text": "肉类充分加热，避免生肉或未熟透的肉。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/foods-to-avoid/"
  },
  {
    "id": 23,
    "category": "食物安全",
    "text": "普通鸡蛋煮熟后再吃，不依赖国外特定认证的例外。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/foods-to-avoid/"
  },
  {
    "id": 24,
    "category": "食物安全",
    "text": "鸭蛋、鹅蛋和鹌鹑蛋也应彻底煮熟。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/foods-to-avoid/"
  },
  {
    "id": 25,
    "category": "食物安全",
    "text": "寿司可选熟鱼或熟虾馅，避开生鱼和生贝类。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/foods-to-avoid/"
  },
  {
    "id": 26,
    "category": "食物安全",
    "text": "冷熏或腌制鱼类应加热至内部滚烫后再食用。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/foods-to-avoid/"
  },
  {
    "id": 27,
    "category": "食物安全",
    "text": "冷藏预熟虾也要充分复热后再吃。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/foods-to-avoid/"
  },
  {
    "id": 28,
    "category": "食物安全",
    "text": "避免鲨鱼、剑鱼等高汞鱼类。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/foods-to-avoid/"
  },
  {
    "id": 29,
    "category": "食物安全",
    "text": "鱼类轮换品种，不要长期只吃大量金枪鱼。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/foods-to-avoid/"
  },
  {
    "id": 30,
    "category": "食物安全",
    "text": "含白色霉菌外皮的软奶酪，食用前应彻底加热。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/foods-to-avoid/"
  },
  {
    "id": 31,
    "category": "食物安全",
    "text": "蓝纹软奶酪也应充分加热后再吃。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/foods-to-avoid/"
  },
  {
    "id": 32,
    "category": "食物安全",
    "text": "沙拉蔬菜仔细冲洗，去除泥土。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/foods-to-avoid/"
  },
  {
    "id": 33,
    "category": "食物安全",
    "text": "金针菇充分煮熟后再食用。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/foods-to-avoid/"
  },
  {
    "id": 34,
    "category": "食物安全",
    "text": "预切水果保持冷藏，并在保质期限内食用。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/foods-to-avoid/"
  },
  {
    "id": 35,
    "category": "食物安全",
    "text": "预包装三明治和沙拉注意冷链和食用期限。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/foods-to-avoid/"
  },
  {
    "id": 36,
    "category": "食物安全",
    "text": "避免动物肝脏及肝制品，以免摄入过量维生素 A。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/foods-to-avoid/"
  },
  {
    "id": 37,
    "category": "食物安全",
    "text": "咖啡因要合并计算咖啡、茶、可乐、巧克力等来源。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/foods-to-avoid/"
  },
  {
    "id": 38,
    "category": "食物安全",
    "text": "咖啡因每日不超过 200 毫克；杯型和品牌不同，含量会变化。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/foods-to-avoid/"
  },
  {
    "id": 39,
    "category": "食物安全",
    "text": "草本茶不等于天然安全，含甘草根的茶应避免。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/foods-to-avoid/"
  },
  {
    "id": 40,
    "category": "食物安全",
    "text": "没有过敏或医嘱限制时，不必因怀孕自行排除所有坚果。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/foods-to-avoid/"
  },
  {
    "id": 41,
    "category": "舒适活动",
    "text": "有基础疾病或孕期并发症时，先确认适合自己的活动方式。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/exercise/"
  },
  {
    "id": 42,
    "category": "舒适活动",
    "text": "以前运动较少，可以从短时间散步慢慢开始。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/exercise/"
  },
  {
    "id": 43,
    "category": "舒适活动",
    "text": "中等强度活动时应还能说话，不需要追求气喘吁吁。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/exercise/"
  },
  {
    "id": 44,
    "category": "舒适活动",
    "text": "活动可以拆成几段完成，不必一次做很久。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/exercise/"
  },
  {
    "id": 45,
    "category": "舒适活动",
    "text": "普通步行也算活动，不一定要去健身房。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/exercise/"
  },
  {
    "id": 46,
    "category": "舒适活动",
    "text": "游泳的浮力能减轻关节压力，前提是医护人员认为适合。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/exercise/"
  },
  {
    "id": 47,
    "category": "舒适活动",
    "text": "参加课程时，先告诉教练自己怀孕了。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/exercise/"
  },
  {
    "id": 48,
    "category": "舒适活动",
    "text": "活动期间记得补水。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/exercise/"
  },
  {
    "id": 49,
    "category": "舒适活动",
    "text": "选择透气衣物，避免活动时过热。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/exercise/"
  },
  {
    "id": 50,
    "category": "舒适活动",
    "text": "觉得不舒服、太热或身体不适时停止活动。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/exercise/"
  },
  {
    "id": 51,
    "category": "舒适活动",
    "text": "避开容易跌倒或撞击腹部的运动。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/exercise/"
  },
  {
    "id": 52,
    "category": "舒适活动",
    "text": "孕期不要进行水肺潜水。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/exercise/"
  },
  {
    "id": 53,
    "category": "舒适活动",
    "text": "不要空腹运动，以免头晕不适。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/exercise/"
  },
  {
    "id": 54,
    "category": "舒适活动",
    "text": "孕期不宜突然开始以前没有做过的剧烈运动。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/exercise/"
  },
  {
    "id": 55,
    "category": "舒适活动",
    "text": "随着身体变化，可以把原来的跑步调整为舒适步行。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/exercise/"
  },
  {
    "id": 56,
    "category": "营养补充",
    "text": "叶酸等补充剂应结合当地孕期建议和医嘱安排。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/pregnancy-vitamins-and-supplements/"
  },
  {
    "id": 57,
    "category": "营养补充",
    "text": "备孕或刚发现怀孕时，及时向医生确认叶酸补充。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/pregnancy-vitamins-and-supplements/"
  },
  {
    "id": 58,
    "category": "营养补充",
    "text": "食物中的叶酸很重要，但不能直接代替建议使用的叶酸补充剂。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/pregnancy-vitamins-and-supplements/"
  },
  {
    "id": 59,
    "category": "营养补充",
    "text": "有既往神经管缺陷妊娠史时，主动告知产检医生。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/pregnancy-vitamins-and-supplements/"
  },
  {
    "id": 60,
    "category": "营养补充",
    "text": "有糖尿病或长期用药时，叶酸剂量应由医生评估。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/pregnancy-vitamins-and-supplements/"
  },
  {
    "id": 61,
    "category": "营养补充",
    "text": "选择孕期复合营养品前，核对成分表。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/pregnancy-vitamins-and-supplements/"
  },
  {
    "id": 62,
    "category": "营养补充",
    "text": "不要把鱼肝油当作普通孕期营养补充品自行服用。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/pregnancy-vitamins-and-supplements/"
  },
  {
    "id": 63,
    "category": "营养补充",
    "text": "避免自行补充含视黄醇形式维生素 A 的产品。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/pregnancy-vitamins-and-supplements/"
  },
  {
    "id": 64,
    "category": "营养补充",
    "text": "是否补铁应结合检查结果，不因疲倦就自行加量。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/pregnancy-vitamins-and-supplements/"
  },
  {
    "id": 65,
    "category": "营养补充",
    "text": "日照少、长期室内活动时，可以咨询维生素 D 补充安排。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/pregnancy-vitamins-and-supplements/"
  },
  {
    "id": 66,
    "category": "用药沟通",
    "text": "把长期使用的药物整理好，在确认怀孕后告知医生。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/medicines/"
  },
  {
    "id": 67,
    "category": "用药沟通",
    "text": "处方药不要突然自行停用，先与开药医生讨论。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/medicines/"
  },
  {
    "id": 68,
    "category": "用药沟通",
    "text": "购买非处方药前，也要说明自己怀孕了。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/medicines/"
  },
  {
    "id": 69,
    "category": "用药沟通",
    "text": "药师可以帮助核对药品是否适合孕期。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/medicines/"
  },
  {
    "id": 70,
    "category": "用药沟通",
    "text": "就诊时告诉牙医自己的孕期情况。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/medicines/"
  },
  {
    "id": 71,
    "category": "用药沟通",
    "text": "保健品也要纳入用药清单一起核对。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/medicines/"
  },
  {
    "id": 72,
    "category": "用药沟通",
    "text": "草药和偏方同样需要评估，不因天然就默认安全。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/medicines/"
  },
  {
    "id": 73,
    "category": "用药沟通",
    "text": "阅读药品说明书，有不理解的内容询问专业人员。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/medicines/"
  },
  {
    "id": 74,
    "category": "用药沟通",
    "text": "感冒或止痛药不要照搬孕前习惯，先确认。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/medicines/"
  },
  {
    "id": 75,
    "category": "用药沟通",
    "text": "找不到可靠孕期用药信息时，不猜测，联系医生或药师。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/medicines/"
  },
  {
    "id": 76,
    "category": "休息与睡眠",
    "text": "孕早期疲倦很常见，给自己安排休息时间。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/related-conditions/common-symptoms/tiredness/"
  },
  {
    "id": 77,
    "category": "休息与睡眠",
    "text": "愿意时接受家人和同事的帮助，减少勉强支撑。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/related-conditions/common-symptoms/tiredness/"
  },
  {
    "id": 78,
    "category": "休息与睡眠",
    "text": "睡前留一点放松时间，让身体逐渐安静下来。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/related-conditions/common-symptoms/tiredness/"
  },
  {
    "id": 79,
    "category": "休息与睡眠",
    "text": "晚间减少咖啡、茶和可乐，有助于避免咖啡因影响睡眠。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/related-conditions/common-symptoms/tiredness/"
  },
  {
    "id": 80,
    "category": "休息与睡眠",
    "text": "孕期奇怪的梦不代表事情一定会发生。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/related-conditions/common-symptoms/tiredness/"
  },
  {
    "id": 81,
    "category": "休息与睡眠",
    "text": "梦境让你担心时，可以和对象或产检人员聊聊。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/related-conditions/common-symptoms/tiredness/"
  },
  {
    "id": 82,
    "category": "休息与睡眠",
    "text": "用枕头支持腹部、夹在双膝之间，寻找舒服的睡姿。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/related-conditions/common-symptoms/tiredness/"
  },
  {
    "id": 83,
    "category": "休息与睡眠",
    "text": "失眠影响日常生活时，告诉医生或助产士。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/related-conditions/common-symptoms/tiredness/"
  },
  {
    "id": 84,
    "category": "情绪与陪伴",
    "text": "可以向信任的人说出感受，不必把担忧都留给自己。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/mental-health/"
  },
  {
    "id": 85,
    "category": "情绪与陪伴",
    "text": "给喜欢的小事留一点时间，保持日常的愉快体验。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/mental-health/"
  },
  {
    "id": 86,
    "category": "情绪与陪伴",
    "text": "参加合适的产前课程，了解信息并认识处境相似的人。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/mental-health/"
  },
  {
    "id": 87,
    "category": "情绪与陪伴",
    "text": "产检时如实说出情绪变化，医护人员也会关心心理状态。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/mental-health/"
  },
  {
    "id": 88,
    "category": "情绪与陪伴",
    "text": "担心自己的心理健康时，可以主动寻求支持。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/mental-health/"
  },
  {
    "id": 89,
    "category": "情绪与陪伴",
    "text": "有既往心理健康问题时，尽早与治疗团队讨论孕期支持。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/mental-health/"
  },
  {
    "id": 90,
    "category": "情绪与陪伴",
    "text": "心理治疗和必要的药物方案可由专业人员共同评估。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/mental-health/"
  },
  {
    "id": 91,
    "category": "出行准备",
    "text": "出行前了解目的地的就医地点。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/travelling/"
  },
  {
    "id": 92,
    "category": "出行准备",
    "text": "出远门带好产检记录，方便需要时提供信息。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/travelling/"
  },
  {
    "id": 93,
    "category": "出行准备",
    "text": "订机票前核对航空公司的孕期乘机规则。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/travelling/"
  },
  {
    "id": 94,
    "category": "出行准备",
    "text": "长时间乘车时安排休息，安全停车后活动一下。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/travelling/"
  },
  {
    "id": 95,
    "category": "出行准备",
    "text": "乘车系好安全带，腰带放在腹部下方的骨盆位置。",
    "minWeek": 1,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/travelling/"
  },
  {
    "id": 96,
    "category": "关注胎动",
    "text": "开始感到胎动的时间有个体差异，通常在孕 16–24 周之间。",
    "minWeek": 16,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/your-babys-movements/"
  },
  {
    "id": 97,
    "category": "关注胎动",
    "text": "到孕 24 周仍未感觉到胎动，应联系产检人员。",
    "minWeek": 16,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/your-babys-movements/"
  },
  {
    "id": 98,
    "category": "关注胎动",
    "text": "认识宝宝平时的活动规律，比与别人的次数比较更有意义。",
    "minWeek": 16,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/your-babys-movements/"
  },
  {
    "id": 99,
    "category": "关注胎动",
    "text": "胎动较平时减少、停止或明显改变时，立即联系产科，不要等到第二天。",
    "minWeek": 16,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/your-babys-movements/"
  },
  {
    "id": 100,
    "category": "关注胎动",
    "text": "家用胎心仪不能证明宝宝一切正常，不用它替代就医评估。",
    "minWeek": 16,
    "maxWeek": 42,
    "source": "https://www.nhs.uk/pregnancy/keeping-well/your-babys-movements/"
  }
];
function selectTips(week, previous = []) {
    const eligible = tips.filter(item => week >= item.minWeek && week <= item.maxWeek);
    let pool = eligible.filter(item => !previous.includes(item.id));
    if (pool.length < 2) pool = eligible.slice();
    const first = pool.splice(Math.floor(Math.random() * pool.length), 1)[0];
    const different = pool.filter(item => item.category !== first.category);
    const secondPool = different.length ? different : pool;
    return [first, secondPool[Math.floor(Math.random() * secondPool.length)]];
}
module.exports = { selectTips };
