using System.Windows.Controls;
using TextConverter.Feature.ViewModels;

namespace TextConverter.Feature.Views;

/// <summary>
/// 文本转换插件主视图。
/// </summary>
public sealed partial class TextConverterView : UserControl
{
    public TextConverterViewModel ViewModel { get; }

    public TextConverterView()
    {
        InitializeComponent();
        ViewModel = new TextConverterViewModel();
        DataContext = ViewModel;
    }
}
