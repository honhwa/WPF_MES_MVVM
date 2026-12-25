using System.Windows.Controls;
using TextConverter.Feature.Views;
using WPF_MES.Contracts;

namespace TextConverter.Feature;

/// <summary>
/// 文本转换功能插件。
/// 挂载位置：P13程序执行 / 文本转换。
/// </summary>
public sealed class TextConverterFeature : IFeatureModule
{
    public string MenuPath => "P13程序执行/文本转换";

    public UserControl CreateView() => new TextConverterView();
}
