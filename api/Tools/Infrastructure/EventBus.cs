namespace API.Infrastructure;

/// <summary>
/// 进程内事件订阅 处理器在发布者作用域内依次执行
/// </summary>
public interface IEventHandler<in T> where T : class
{
    /// <summary>
    /// 在发布方作用域中处理类型事件
    /// </summary>
    /// <param name="message">待发布的事件消息</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>异步操作完成任务</returns>
    Task HandleAsync(T message, CancellationToken cancellationToken);
}

/// <summary>
/// 进程内事件发布契约 不提供跨进程可靠消息投递
/// </summary>
public interface IEventBus
{
    /// <summary>
    /// 发布事件并等待所有已注册处理器完成
    /// </summary>
    /// <param name="message">待发布的事件消息</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>异步操作完成任务</returns>
    Task PublishAsync<T>(T message, CancellationToken cancellationToken = default) where T : class;
}

/// <summary>
/// 同步等待所有处理器 失败抛给调用者 不吞错 不承诺消息持久化
/// </summary>
/// <param name="services">当前依赖注入服务提供器</param>
public sealed class InProcessEventBus(IServiceProvider services) : IEventBus
{
    /// <summary>
    /// 依次调用当前依赖注入作用域内的类型事件处理器
    /// </summary>
    /// <param name="message">待发布的事件消息</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>异步操作完成任务</returns>
    public async Task PublishAsync<T>(T message, CancellationToken cancellationToken = default) where T : class
    {
        ArgumentNullException.ThrowIfNull(message);
        foreach (var handler in services.GetServices<IEventHandler<T>>())
        {
            cancellationToken.ThrowIfCancellationRequested();
            await handler.HandleAsync(message, cancellationToken);
        }
    }
}
