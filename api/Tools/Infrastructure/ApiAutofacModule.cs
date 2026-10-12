using API.Repositories;
using API.Services;
using Autofac;
using FluentValidation;

namespace API.Infrastructure;

/// <summary>
/// 业务依赖统一注册 自动扫描当前程序集中的服务 仓储和验证器
/// </summary>
public sealed class ApiAutofacModule : Autofac.Module
{
    /// <summary>
    /// 请求作用域内复用业务对象 接口和具体类型解析得到同一实例
    /// </summary>
    /// <param name="builder">Autofac 容器构建器</param>
    protected override void Load(ContainerBuilder builder)
    {
        var assembly = typeof(ApiAutofacModule).Assembly;

        // 只扫描业务命名空间和类型后缀 不把实体 DTO 静态工具或基础泛型当作业务服务
        builder.RegisterAssemblyTypes(assembly)
            .Where(type => type.IsPublic && !type.ContainsGenericParameters
                && ((IsNamespace(type, "API.Services") && type.Name.EndsWith("Service", StringComparison.Ordinal))
                    || (IsNamespace(type, "API.Repositories") && type.Name.EndsWith("Repository", StringComparison.Ordinal))))
            .AsSelf().AsImplementedInterfaces().InstancePerLifetimeScope();

        // 校验器不再按 DTO 名称拼接类型名 手写和生成的验证器采用同一注册方式
        builder.RegisterAssemblyTypes(assembly)
            .Where(type => type.IsPublic && !type.ContainsGenericParameters && IsNamespace(type, "API.Services"))
            .AsClosedTypesOf(typeof(IValidator<>)).AsSelf().InstancePerLifetimeScope();

        // 开放泛型明确注册 避免与特定模块服务的接口注册竞争
        builder.RegisterGeneric(typeof(BaseRepository<>)).As(typeof(IRepository<>)).AsSelf().InstancePerLifetimeScope();
        builder.RegisterGeneric(typeof(ManagementService<,>)).AsSelf().InstancePerLifetimeScope();

        // 不以 Service 或 Repository 命名的请求内基础对象集中保留
        builder.RegisterTypes(typeof(OrganizationContext), typeof(CurrentUser), typeof(DatabaseUnitOfWork),
            typeof(DatabaseSeeder), typeof(PermissionFilter)).AsSelf().InstancePerLifetimeScope();
    }

    /// <summary>
    /// 匹配指定业务命名空间及其子命名空间
    /// </summary>
    /// <param name="type">候选类型</param>
    /// <param name="name">命名空间</param>
    /// <returns>是否属于指定命名空间</returns>
    private static bool IsNamespace(Type type, string name) => type.Namespace == name
        || type.Namespace?.StartsWith(name + ".", StringComparison.Ordinal) == true;
}
