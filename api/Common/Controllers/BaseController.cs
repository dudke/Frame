using API.Common.Dtos;
using API.Common.Services;
// 公共基础复用 HTTP 接口
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Common.Controllers;
/// <summary>
/// 通用 CRUD 控制器 只处理 HTTP 与响应 业务逻辑交给 Service
/// </summary>
/// <typeparam name="TDto">DTO 类型</typeparam>
/// <param name="service">模块业务服务</param>
[ApiController]
[Authorize]
public abstract class BaseController<TDto>(ICrudService<TDto> service) : ControllerBase
    where TDto : BaseDto, new()
{
    /// <summary>
    /// 模块字段元数据
    /// </summary>
    /// <returns>中文名称 类型 查询和导入能力</returns>
    [HttpGet("fields")]
    [ResourceAction("read")]
    public ApiResponse<FieldDefinition[]> Fields() => ApiResponse<FieldDefinition[]>.Create(HttpContext, service.Fields());
    /// <summary>
    /// 上传后读取列头供前端建立映射
    /// </summary>
    /// <param name="file">工作簿</param>
    /// <returns>导入预览</returns>
    [HttpPost("import-preview")]
    [ResourceAction("import")]
    public async Task<ApiResponse<ImportPreview>> PreviewAsync(IFormFile file) => ApiResponse<ImportPreview>.Create(HttpContext, await service.PreviewAsync(file));
    #region 分页与 CRUD
    /// <summary>
    /// 分页查询 按模块公开字段过滤
    /// </summary>
    /// <param name="input">页码 每页数量 字段过滤条件</param>
    /// <returns>统一分页响应</returns>
    [HttpGet]
    [ResourceAction("read")]
    public async Task<ApiResponse<PageResponse<TDto>>> PageAsync([FromQuery] PageQuery input)
        => ApiResponse<PageResponse<TDto>>.Create(HttpContext, await service.PageAsync(input));
    /// <summary>
    /// 读取单条记录
    /// </summary>
    /// <param name="id">主键</param>
    /// <returns>统一数据响应</returns>
    [HttpGet("{id:long}")]
    [ResourceAction("read")]
    public async Task<ApiResponse<TDto>> GetAsync(long id) => ApiResponse<TDto>.Create(HttpContext, await service.GetAsync(id));
    /// <summary>
    /// 创建记录
    /// </summary>
    /// <param name="input">模块保存对象</param>
    /// <returns>新记录</returns>
    [HttpPost]
    [ResourceAction("create")]
    public async Task<ActionResult<ApiResponse<TDto>>> CreateAsync(TDto input)
    {
        var dto = await service.CreateAsync(input);
        return StatusCode(201, ApiResponse<TDto>.Create(HttpContext, dto, 201, "创建成功"));
    }
    /// <summary>
    /// 更新记录
    /// </summary>
    /// <param name="id">主键</param>
    /// <param name="input">模块保存对象</param>
    /// <returns>更新后记录</returns>
    [HttpPut("{id:long}")]
    [ResourceAction("update")]
    public async Task<ApiResponse<TDto>> UpdateAsync(long id, TDto input) => ApiResponse<TDto>.Create(HttpContext, await service.UpdateAsync(id, input));
    /// <summary>
    /// 软删除记录
    /// </summary>
    /// <param name="id">主键</param>
    /// <returns>操作响应</returns>
    [HttpDelete("{id:long}")]
    [ResourceAction("delete")]
    public async Task<ApiResponse<object>> DeleteAsync(long id)
    {
        await service.DeleteAsync(id);
        return ApiResponse<object>.Create(HttpContext, null, message: "删除成功");
    }
    #endregion
    /// <summary>
    /// 文件名读取业务元数据并按请求语言翻译
    /// </summary>
    /// <returns>业务导出名称</returns>
    private string ExportTitle()
    {
        var resource = GetType().GetCustomAttributes(typeof(ResourcePermissionAttribute), true).Cast<ResourcePermissionAttribute>().Single().Resource;
        return resource switch
        {
            "users" => "用户", "roles" => "角色", "menus" => "菜单", "organizations" => "组织",
            "departments" => "部门", "positions" => "岗位",
            "sessions" => "登录会话", "login-logs" => "上线记录", "operation-logs" => "操作审计",
            "exception-logs" => "异常日志", "audit-logs" => "审计日志",
            _ => (typeof(TDto).GetCustomAttributes(typeof(GeneratedEntityAttribute), false).Cast<GeneratedEntityAttribute>().FirstOrDefault()?.EntityType
                .GetCustomAttributes(typeof(SqlSugar.SugarTable), false).Cast<SqlSugar.SugarTable>().FirstOrDefault()?.TableDescription ?? typeof(TDto).Name.Replace("Dto", "", StringComparison.Ordinal))
        };
    }
    #region Excel 文件接口
    /// <summary>
    /// 导出当前数据范围 行数上限由配置控制
    /// </summary>
    /// <param name="query">当前列表查询条件</param>
    /// <returns>Excel 下载</returns>
    [HttpGet("export")]
    [ResourceAction("export")]
    public async Task<FileContentResult> ExportAsync([FromQuery] PageQuery query) => File(await service.ExportAsync(query: query),
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", ApiMessages.Text(ExportTitle()) + ".xlsx");
    /// <summary>
    /// 下载导入模板
    /// </summary>
    /// <returns>Excel 模板</returns>
    [HttpGet("import-template")]
    [ResourceAction("import")]
    public async Task<FileContentResult> TemplateAsync() => File(await service.ExportAsync(true),
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", ApiMessages.Text("{0}导入模板.xlsx", [ApiMessages.Text(ExportTitle())]));
    /// <summary>
    /// 导入 Excel 整批事务保存
    /// </summary>
    /// <param name="file">multipart 表单中的 file 文件</param>
    /// <param name="mapping">来源列与目标字段的一对一映射 JSON</param>
    /// <returns>成功导入行数</returns>
    [HttpPost("import")]
    [ResourceAction("import")]
    public async Task<ApiResponse<int>> ImportAsync(IFormFile file, [FromForm] string mapping)
    {
        var resource = GetType().GetCustomAttributes(typeof(ResourcePermissionAttribute), true).Cast<ResourcePermissionAttribute>().Single().Resource;
        return ApiResponse<int>.Create(HttpContext, await service.ImportAsync(file, resource, mapping));
    }
    #endregion
}
