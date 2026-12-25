using CommunityToolkit.Mvvm.ComponentModel;

namespace WPF_MES.Module.GEDTA.ViewModels;

/// <summary>
/// 模板页面 ViewModel。
/// 新模块可在此添加 ObservableProperty、RelayCommand 和业务服务调用。
/// </summary>
public sealed partial class TemplateViewModel : ObservableObject
{
    [ObservableProperty] private string _title = "GEDTA 模块模板";
    [ObservableProperty] private string _description =
        "这是一个空白模块模板。请复制本工程，修改模块标识、菜单和视图，然后添加业务逻辑。";
}
