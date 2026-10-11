# Autofac 依赖注入

入口是 `API/Program.cs`，通过 `AutofacServiceProviderFactory` 接管 ASP.NET Core 容器。业务注册规则集中在 `API/Infrastructure/ApiAutofacModule.cs`；Identity、JWT、日志、配置及数据库基础设施仍通过原有扩展方法注册，并自动导入 Autofac。

## 自动注册约定

当前 API 程序集中的公开、非抽象、非开放泛型业务类按以下规则自动注册：

- 命名空间为 `API.Services` 或其子命名空间，类名以 `Service` 结尾。
- 命名空间为 `API.Repositories` 或其子命名空间，类名以 `Repository` 结尾。
- `API.Services` 或其子命名空间中实现 `IValidator<T>` 的验证器。

Service 和 Repository 同时支持通过具体类型及实现的接口注入，不必逐个添加 `AddScoped`。验证器通过 `IValidator<T>` 或具体类型注入。文件夹位置不会自动改变命名空间，需要确保代码里的 namespace 符合约定。生成器产生的服务、仓储和验证器已符合这些规则，无需修改生成模板。

## 如何使用

例如，新增一个业务服务文件 `API/Services/Production/OrderService.cs`：

```csharp
using API.Repositories;

namespace API.Services;

/// <summary>
/// 生产工单业务服务示例
/// </summary>
/// <param name="repository">工单仓储</param>
public sealed class OrderService(OrderRepository repository)
{
    // 方法内直接使用 repository 不需要自己 new
}
```

`OrderRepository` 需位于 `API.Repositories` 或其子命名空间，采用相同的构造函数注入方式。以上为使用示例，工单模块尚未实现。

Controller 的构造函数直接声明 `OrderService service` 即可。如果 `OrderService` 实现 `IOrderService`，也可以声明 `IOrderService service`；无需重复注册接口。已有 `DashboardController(DashboardService service, SystemMonitorService monitor)` 就是现成用法。

数据库仓储直接接收 `IRepository<TEntity>`，验证器直接接收 `IValidator<TDto>`。公共 `BaseRepository<>` 和 `ManagementService<,>` 已作为开放泛型统一注册。

同一个接口存在多个实现时，不要依赖扫描顺序选择默认实现；在 Autofac 模块中明确使用命名或键控注册，或注入 `IEnumerable<TInterface>` 获取全部实现。新增其他程序集不会自动扫描，需要在模块中明确加入相应程序集。

## 生命周期与特殊注册

自动扫描的业务对象使用 `InstancePerLifetimeScope`，对应 HTTP 请求范围：一次请求内复用，请求结束后释放。具体类型和接口共享该注册的实例。组织上下文、当前用户、事务边界、初始化器和权限过滤器也采用同样生命周期。

`DatabaseFactory` 和框架配置保持单例；数据库连接保持请求范围。后台任务必须先创建作用域，再解析服务，不能长期保存某次请求的用户、组织上下文或数据库连接。

其他命名、单例、工厂或开放泛型等特殊需求，明确写到 `ApiAutofacModule.Load` 中。例如：

```csharp
builder.RegisterType<MyCache>().AsSelf().SingleInstance();
```

单例不能依赖请求内的组织、用户、事务或数据库连接。Controller 不需要显式扫描注册，ASP.NET Core 会通过 Autofac 提供其构造函数依赖。不要自行调用 `BuildServiceProvider()` 或创建第二个根容器。

项目已添加 `Autofac.Extensions.DependencyInjection` 11.0.2 包引用，Autofac 核心由该包传递引入。本次只修改源码，未执行 NuGet 还原、构建或测试；正常启动新源码前需完成依赖还原和构建。

官方参考：[ASP.NET Core 集成](https://autofac.readthedocs.io/en/latest/integration/aspnetcore.html)、[程序集扫描](https://autofac.readthedocs.io/en/latest/register/scanning.html)。
