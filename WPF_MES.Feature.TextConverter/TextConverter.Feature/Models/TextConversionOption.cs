namespace TextConverter.Feature.Models;

/// <summary>
/// 功能下拉框选项。
/// </summary>
public sealed class TextConversionOption
{
    public TextConversionOption(TextConversionMode mode, string name, string hint)
    {
        Mode = mode;
        Name = name;
        Hint = hint;
    }

    public TextConversionMode Mode { get; }

    public string Name { get; }

    public string Hint { get; }
}
