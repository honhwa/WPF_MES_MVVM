using System.Windows.Controls;
using KanbanManager.Feature.Views;
using WPF_MES.Contracts;

namespace KanbanManager.Feature;

/// <summary>
/// 看板管理功能插件。
/// 挂载位置：P13程序执行 / 看板管理。
/// </summary>
public sealed class KanbanManagerFeature : IFeatureModule
{
    public string MenuPath => "P13程序执行/看板管理";

    public UserControl CreateView() => new KanbanManagerView();
}
