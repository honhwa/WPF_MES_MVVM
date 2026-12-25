using System.Windows.Controls;
using WPF_MES.Module.GEDTA.ViewModels;

namespace WPF_MES.Module.GEDTA.Views;

/// <summary>
/// 模板页面。页面每次从菜单打开时由 ViewFactory 新建。
/// </summary>
public sealed partial class TemplateView : UserControl
{
    public TemplateView()
    {
        InitializeComponent();
        DataContext = new TemplateViewModel();
    }
}
