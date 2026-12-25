namespace TextConverter.Feature.Models;

/// <summary>
/// 转换结果。
/// </summary>
public sealed record TextConversionResult(bool Success, string Output, string Message)
{
    public static TextConversionResult Ok(string output, string message)
        => new(true, output, message);

    public static TextConversionResult Failed(string message)
        => new(false, string.Empty, message);
}
