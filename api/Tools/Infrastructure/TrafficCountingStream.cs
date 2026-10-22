namespace API.Infrastructure;

/// <summary>
/// 透传正文流并累计实际读写字节 不缓冲正文也不关闭底层流
/// </summary>
/// <param name="inner">请求或响应原始流</param>
public sealed class TrafficCountingStream(Stream inner) : Stream
{
    /// <summary>
    /// 已读取的正文字节
    /// </summary>
    public long ReadBytes { get; private set; }
    /// <summary>
    /// 已写出的正文字节
    /// </summary>
    public long WrittenBytes { get; private set; }
    /// <summary>
    /// 底层流读取能力
    /// </summary>
    public override bool CanRead => inner.CanRead;
    /// <summary>
    /// 底层流定位能力
    /// </summary>
    public override bool CanSeek => inner.CanSeek;
    /// <summary>
    /// 底层流写入能力
    /// </summary>
    public override bool CanWrite => inner.CanWrite;
    /// <summary>
    /// 底层流长度
    /// </summary>
    public override long Length => inner.Length;
    /// <summary>
    /// 底层流位置
    /// </summary>
    public override long Position { get => inner.Position; set => inner.Position = value; }
    /// <summary>
    /// 透传同步刷新
    /// </summary>
    public override void Flush() => inner.Flush();
    /// <summary>
    /// 透传异步刷新
    /// </summary>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>刷新任务</returns>
    public override Task FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);
    /// <summary>
    /// 读取并累计有效字节
    /// </summary>
    /// <param name="buffer">目标缓冲区</param>
    /// <param name="offset">偏移量</param>
    /// <param name="count">最多读取字节</param>
    /// <returns>实际读取字节</returns>
    public override int Read(byte[] buffer, int offset, int count)
    {
        var read = inner.Read(buffer, offset, count);
        ReadBytes += read;
        return read;
    }
    /// <summary>
    /// 异步读取并累计有效字节
    /// </summary>
    /// <param name="buffer">目标缓冲区</param>
    /// <param name="offset">偏移量</param>
    /// <param name="count">最多读取字节</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>实际读取字节</returns>
    public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        var read = await inner.ReadAsync(buffer, offset, count, cancellationToken);
        ReadBytes += read;
        return read;
    }
    /// <summary>
    /// 使用内存缓冲区异步读取并累计
    /// </summary>
    /// <param name="buffer">目标缓冲区</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>实际读取字节</returns>
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        var read = await inner.ReadAsync(buffer, cancellationToken);
        ReadBytes += read;
        return read;
    }
    /// <summary>
    /// 写出并累计有效字节
    /// </summary>
    /// <param name="buffer">源缓冲区</param>
    /// <param name="offset">偏移量</param>
    /// <param name="count">写入字节</param>
    public override void Write(byte[] buffer, int offset, int count)
    {
        inner.Write(buffer, offset, count);
        WrittenBytes += count;
    }
    /// <summary>
    /// 异步写出并累计有效字节
    /// </summary>
    /// <param name="buffer">源缓冲区</param>
    /// <param name="offset">偏移量</param>
    /// <param name="count">写入字节</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>写入任务</returns>
    public override async Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        await inner.WriteAsync(buffer, offset, count, cancellationToken);
        WrittenBytes += count;
    }
    /// <summary>
    /// 使用只读内存异步写出并累计
    /// </summary>
    /// <param name="buffer">源缓冲区</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>写入任务</returns>
    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        await inner.WriteAsync(buffer, cancellationToken);
        WrittenBytes += buffer.Length;
    }
    /// <summary>
    /// 透传定位操作
    /// </summary>
    /// <param name="offset">偏移量</param>
    /// <param name="origin">定位起点</param>
    /// <returns>定位后的偏移量</returns>
    public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);
    /// <summary>
    /// 透传长度调整
    /// </summary>
    /// <param name="value">目标长度</param>
    public override void SetLength(long value) => inner.SetLength(value);
}
