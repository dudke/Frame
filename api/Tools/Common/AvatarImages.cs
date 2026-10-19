namespace API.Tools.Common;

/// <summary>
/// 用户维护和本人资料共用的头像容量与图片头校验
/// </summary>
public static class AvatarImages
{
    /// <summary>
    /// 头像只接受小尺寸 PNG 或 JPEG 数据并核对文件签名
    /// </summary>
    /// <param name="value">头像数据</param>
    public static void Validate(string value)
    {
        if (value.Length == 0) return;
        if (value.Length > 90000) throw new BusinessException("头像不能超过 64 KB");
        var png = value.StartsWith("data:image/png;base64,", StringComparison.Ordinal);
        var jpeg = value.StartsWith("data:image/jpeg;base64,", StringComparison.Ordinal);
        if (!png && !jpeg) throw new BusinessException("头像仅支持 PNG 或 JPEG 图片");
        byte[] bytes;
        try { bytes = Convert.FromBase64String(value[(value.IndexOf(',') + 1)..]); }
        catch (FormatException) { throw new BusinessException("头像格式不正确"); }
        if (bytes.Length > 65536 || (png ? bytes.Length < 24 || !bytes.AsSpan(0, 8).SequenceEqual(new byte[] {137,80,78,71,13,10,26,10})
            : bytes.Length < 4 || bytes[0] != 255 || bytes[1] != 216 || bytes[2] != 255 || bytes[^2] != 255 || bytes[^1] != 217))
            throw new BusinessException("头像格式不正确");
        var dimensions = png
            ? (System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16, 4)), System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20, 4)))
            : JpegSize(bytes);
        if (dimensions.Item1 is <= 0 or > 512 || dimensions.Item2 is <= 0 or > 512)
            throw new BusinessException("头像尺寸不能超过 512 像素");
    }
    /// <summary>
    /// 从 JPEG 帧头读取图片尺寸 不解压用户上传内容
    /// </summary>
    /// <param name="bytes">已限制大小并校验签名的图片</param>
    /// <returns>宽度与高度</returns>
    private static (int, int) JpegSize(byte[] bytes)
    {
        var offset = 2;
        while (offset + 3 < bytes.Length)
        {
            if (bytes[offset++] != 255) break;
            while (offset < bytes.Length && bytes[offset] == 255) offset++;
            if (offset >= bytes.Length) break;
            var marker = bytes[offset++];
            if (marker is 0xD9 or 0xDA) break;
            if (marker is 0x01 or >= 0xD0 and <= 0xD8) continue;
            if (offset + 2 > bytes.Length) break;
            var length = (bytes[offset] << 8) | bytes[offset + 1];
            if (length < 2 || offset + length > bytes.Length) break;
            if (marker is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC))
            {
                if (length < 8) break;
                return ((bytes[offset + 5] << 8) | bytes[offset + 6], (bytes[offset + 3] << 8) | bytes[offset + 4]);
            }
            offset += length;
        }
        throw new BusinessException("头像格式不正确");
    }
}
