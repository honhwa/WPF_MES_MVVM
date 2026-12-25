using System.Windows.Controls;
using WPF_MES.Contracts;
using WPF_MES.Module.GEDTA.Services;
using WPF_MES.Module.GEDTA.Views;

namespace WPF_MES.Module.GEDTA;

/// <summary>
/// GEDTA 空白模块模板。
///
/// 新模块开发时请复制本工程，然后至少修改：
/// 1. 命名空间 WPF_MES.Module.GEDTA
/// 2. 工程文件名和程序集名
/// 3. ModuleKey、DisplayName
/// 4. 菜单节点和示例视图
/// </summary>
public sealed class GedtaTemplateModule : IModule
{
    /// <summary>
    /// 模块唯一标识。登录记录按此值保存，上线后不要随意修改。
    /// </summary>
    public string ModuleKey => "GEDTA";

    /// <summary>
    /// 登录界面和主窗口显示的模块名称。
    /// </summary>
    public string DisplayName => "GEDTA 模块模板";

    /// <summary>
    /// 创建模块认证服务。模板认证默认放行，正式模块应替换为真实校验。
    /// </summary>
    public IAuthService CreateAuthService() => new TemplateAuthService();

    /// <summary>
    /// 使用主程序 Shell 时返回 null；独立窗口模块可实现 IStandaloneWindowModule。
    /// </summary>
    public UserControl? CreateMainView(string userName) => null;

    /// <summary>
    /// 菜单树示例：一个分组节点，下面挂一个叶子页面。
    /// </summary>
    public IEnumerable<ModuleMenuNode> GetMenuItems()
    {
        return
        [
            new ModuleMenuNode
            {
                Title = "P00模板",
                Children =
                [
                    new ModuleMenuNode
                    {
                        Title = "模板页面",
                        ViewFactory = () => new TemplateView(),
                    },
                ],
            },
        ];
    }
}
