using SkiaSharp;

namespace API.Tools.Common;

/// <summary>
/// 图片元数据校验与工作簿缩略图，不依赖商业授权组件。
/// </summary>
public static class ImageFiles
{
    /// <summary>
    /// 只读取图片头，超大或无效的聊天图片仍按普通附件处理。
    /// </summary>
    public static bool CanPreview(string path, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        using var stream = File.OpenRead(path);
        using var codec = SKCodec.Create(stream);
        token.ThrowIfCancellationRequested();
        return codec is not null && codec.Info.Width is > 0 and <= 12000
            && codec.Info.Height is > 0 and <= 12000 && (long)codec.Info.Width * codec.Info.Height <= 40000000;
    }

    /// <summary>
    /// 保留首帧、EXIF 方向及透明留白，生成固定 224×176 的 PNG。
    /// </summary>
    public static byte[] WorkbookThumbnail(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        using var codec = SKCodec.Create(stream) ?? throw new BusinessException("记账录入内容无效");
        var info = codec.Info;
        if (info.Width <= 0 || info.Height <= 0) throw new BusinessException("记账录入内容无效");
        if ((long)info.Width * info.Height > 64000000) throw new BusinessException("图片尺寸过大");
        // JPEG 等格式在解码时缩小；其他格式仍受总像素上限保护。
        var size = codec.GetScaledDimensions(Math.Min(1f, Math.Min(320f / info.Width, 240f / info.Height)));
        var decodedInfo = new SKImageInfo(size.Width, size.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var bitmap = new SKBitmap(decodedInfo);
        if (codec.GetPixels(decodedInfo, bitmap.GetPixels()) != SKCodecResult.Success)
            throw new BusinessException("记账录入内容无效");
        var width = bitmap.Width;
        var height = bitmap.Height;
        var swapped = codec.EncodedOrigin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var orientedWidth = swapped ? height : width;
        var orientedHeight = swapped ? width : height;
        var scale = Math.Min(224f / orientedWidth, 176f / orientedHeight);
        using var output = new SKBitmap(224, 176, SKColorType.Bgra8888, SKAlphaType.Premul);
        using (var canvas = new SKCanvas(output))
        {
            canvas.Clear(SKColors.Transparent);
            canvas.Translate((224 - orientedWidth * scale) / 2, (176 - orientedHeight * scale) / 2);
            canvas.Scale(scale);
            var orientation = codec.EncodedOrigin switch
            {
                SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, width, 0, 1, 0, 0, 0, 1),
                SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, width, 0, -1, height, 0, 0, 1),
                SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, height, 0, 0, 1),
                SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
                SKEncodedOrigin.RightTop => new SKMatrix(0, -1, height, 1, 0, 0, 0, 0, 1),
                SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, height, -1, 0, width, 0, 0, 1),
                SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, width, 0, 0, 1),
                _ => SKMatrix.Identity
            };
            canvas.Concat(in orientation);
            using var image = SKImage.FromBitmap(bitmap);
            canvas.DrawImage(image, 0, 0, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        }
        using var thumbnail = SKImage.FromBitmap(output);
        using var encoded = thumbnail.Encode(SKEncodedImageFormat.Png, 100);
        return encoded.ToArray();
    }
}
