using System.Windows.Controls;
using KanbanManager.Feature.ViewModels;

namespace KanbanManager.Feature.Views;

/// <summary>
/// 看板管理插件主视图。
/// </summary>
public sealed partial class KanbanManagerView : UserControl
{
    public KanbanManagerViewModel ViewModel { get; }

    public KanbanManagerView()
    {
        ViewModel = new KanbanManagerViewModel();
        DataContext = ViewModel;

        InitializeComponent();
        Loaded += async (_, _) => await ViewModel.InitializeAsync();
    }
}
