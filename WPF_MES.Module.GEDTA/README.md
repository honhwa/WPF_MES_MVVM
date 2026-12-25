# WPF_MES.Module.GEDTA —— 模块开发模板

本工程现在是一个**空白业务模块模板**，用于演示如何编写可加载、可登录、可挂载菜单的 MES 业务模块。

当前模块不会再提供 GEDTA 业务功能。新模块开发时，建议直接复制本工程作为起点。

---

## 1. 模块与功能插件的区别

| 类型 | 接口 | DLL 位置 | 适用场景 |
| --- | --- | --- | --- |
| 业务模块 | `IModule` | `Modules/WPF_MES.Module.*.dll` | 有独立登录体系、独立菜单树的业务系统 |
| 独立窗口模块 | `IModule` + `IStandaloneWindowModule` | `Modules/WPF_MES.Module.*.dll` | 登录后打开独立窗口，不进入 Shell |
| 功能插件 | `IFeatureModule` | `Features/WPF_MES.Feature.*.dll` | 单个功能页面，挂载到已有模块菜单路径 |

本模板对应第一种：**业务模块**。

---

## 2. 目录结构

推荐结构：

```text
WPF_MES.Module.GEDTA/
├── WPF_MES.Module.GEDTA.csproj
├── GedtaTemplateModule.cs        # IModule 入口
├── README.md
├── Views/
│   └── TemplateView.xaml(.cs)    # 页面
├── ViewModels/
│   └── TemplateViewModel.cs      # MVVM 状态与命令
├── Services/
│   └── TemplateAuthService.cs    # 认证服务；业务服务也放这里
└── Models/                       # 数据模型
```

说明：

- `Views`：只放 XAML 和极少量无法用命令处理的事件代码。
- `ViewModels`：放状态、命令和业务调用。
- `Services`：放认证、数据库、接口、文件等服务。
- `Models`：放 DTO、表格行模型、配置模型。

---

## 3. 工程配置

模板工程关键配置：

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <TargetFramework>net10.0-windows</TargetFramework>
    <UseWPF>true</UseWPF>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="CommunityToolkit.Mvvm" Version="8.4.2" />
  </ItemGroup>

  <ItemGroup>
    <ProjectReference Include="..\WPF_MES.Contracts\WPF_MES.Contracts.csproj" />
    <ProjectReference Include="..\WPF_MES.Shared\WPF_MES.Shared.csproj" />
  </ItemGroup>

  <Target Name="CopyToHostModules" AfterTargets="Build">
    <!-- 构建后复制 DLL/PDB 到主程序 Modules 目录 -->
  </Target>

</Project>
```

约定：

- 工程名必须是 `WPF_MES.Module.<模块标识>`。
- 输出 DLL 必须以 `WPF_MES.Module.` 开头，否则 `ModuleLoader` 不会扫描。
- 业务模块必须引用 `WPF_MES.Contracts` 和 `WPF_MES.Shared`。
- 只有需要 Oracle 的模块才添加 `Oracle.ManagedDataAccess.Core` 并导入 `build/SharedRuntime.targets`。
- 不要把 Oracle 等共享 DLL 复制到模块目录，它们应由主程序 `SharedRuntime/` 统一加载。

---

## 4. 实现 `IModule`

接口位置：`WPF_MES.Contracts/IModule.cs`

```csharp
public interface IModule
{
    string ModuleKey { get; }
    string DisplayName { get; }
    Version ModuleVersion => GetType().Assembly.GetName().Version!;
    IAuthService CreateAuthService();
    UserControl? CreateMainView(string userName);
    IEnumerable<ModuleMenuNode> GetMenuItems();
}
```

各成员含义：

| 成员 | 说明 |
| --- | --- |
| `ModuleKey` | 模块唯一标识，用于登录记录和当前用户上下文，上线后不要随意修改 |
| `DisplayName` | 登录界面和主窗口标题 |
| `ModuleVersion` | 默认取程序集版本，一般不用重写 |
| `CreateAuthService()` | 返回该模块的认证服务 |
| `CreateMainView()` | 使用 Shell 主界面时返回 `null`；独立窗口模块另实现 `IStandaloneWindowModule` |
| `GetMenuItems()` | 返回模块菜单树 |

模板入口示例：

```csharp
public sealed class GedtaTemplateModule : IModule
{
    public string ModuleKey => "GEDTA";
    public string DisplayName => "GEDTA 模块模板";

    public IAuthService CreateAuthService() => new TemplateAuthService();

    public UserControl? CreateMainView(string userName) => null;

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
```

要求：

- 类必须 `public`，并有公共无参构造函数。
- 同一 DLL 中可以有多个 `IModule` 实现，但通常保持一个。
- `ModuleKey` 在系统中必须唯一。

---

## 5. 认证服务

接口位置：`WPF_MES.Contracts/IAuthService.cs`

```csharp
public interface IAuthService
{
    LoginResult Login(string userNo, string password);
}
```

`LoginResult` 字段：

| 字段 | 说明 |
| --- | --- |
| `Success` | 是否登录成功 |
| `Message` | 失败原因或提示信息 |
| `UserNo` | 登录工号 |
| `UserName` | 显示姓名 |

模板中的 `TemplateAuthService` 默认放行，仅用于开发骨架。正式模块应替换为真实校验：

```csharp
internal sealed class MyAuthService : IAuthService
{
    public LoginResult Login(string userNo, string password)
    {
        if (string.IsNullOrWhiteSpace(userNo) || string.IsNullOrWhiteSpace(password))
            return new LoginResult { Success = false, Message = "工号或密码不能为空" };

        // TODO: 查询数据库或调用统一认证接口
        return new LoginResult
        {
            Success = true,
            Message = "OK",
            UserNo = userNo,
            UserName = "用户名称",
        };
    }
}
```

---

## 6. 菜单树

`ModuleMenuNode` 分两类：

```csharp
// 分组节点：有 Children，没有 ViewFactory
new ModuleMenuNode
{
    Title = "P00模板",
    Children = [ ... ]
}

// 叶子节点：有 ViewFactory
new ModuleMenuNode
{
    Title = "模板页面",
    ViewFactory = () => new TemplateView()
}
```

规则：

- `ViewFactory` 每次调用都应返回一个**新的** `UserControl` 实例。
- 不要在 `ViewFactory` 中复用静态页面对象。
- 叶子节点必须设置 `ViewFactory`，否则打开页面时会提示“功能尚未实现”。
- 菜单标题通常是 `Pxx分组/功能名` 的结构。

---

## 7. 页面与 MVVM

页面位于 `Views/`，ViewModel 位于 `ViewModels/`。

模板页面合并共享主题：

```xml
<UserControl.Resources>
    <ResourceDictionary>
        <ResourceDictionary.MergedDictionaries>
            <ResourceDictionary Source="pack://application:,,,/WPF_MES.Shared;component/Themes/SharedStyles.xaml"/>
        </ResourceDictionary.MergedDictionaries>
    </ResourceDictionary>
</UserControl.Resources>
```

ViewModel 使用 `CommunityToolkit.Mvvm`：

```csharp
public sealed partial class TemplateViewModel : ObservableObject
{
    [ObservableProperty] private string _title = "标题";

    [RelayCommand]
    private void Save()
    {
        // 业务逻辑
    }
}
```

页面只做必要初始化：

```csharp
public sealed partial class TemplateView : UserControl
{
    public TemplateView()
    {
        InitializeComponent();
        DataContext = new TemplateViewModel();
    }
}
```

UI 约定：

- 优先使用共享主题画刷和样式，例如 `PageBackgroundBrush`、`CardBackgroundBrush`、`PrimaryButton`。
- 不要在 XAML 中写死颜色。
- 多行文本区域使用 `ThemeTextArea`。
- 表格使用 `DataGridStyle`。
- 弹窗使用 `WPF_MES.Shared.ThemedMessageBox`，不要直接用 `System.Windows.MessageBox`。
- 日志使用 `WPF_MES.Shared.Logger`。

---

## 8. 模块加载流程

主程序启动流程：

1. `ModuleLoader` 扫描 `Modules/WPF_MES.Module.*.dll`
2. 反射查找实现 `IModule` 的公共非抽象类
3. 创建模块实例
4. 登录窗口根据 `ModuleKey` / `DisplayName` 显示模块
5. 调用 `CreateAuthService()` 校验登录
6. 登录后由 `ShellViewModel` 调用 `GetMenuItems()` 构建菜单
7. 用户点击叶子菜单时调用 `ViewFactory()` 创建页面

---

## 9. 独立窗口模块

如果模块登录后要打开独立窗口，不进入 Shell：

```csharp
public sealed class MyModule : IModule, IStandaloneWindowModule
{
    public Window CreateMainWindow(string userName)
        => new MainWindow(userName);
}
```

此时 `CreateMainView()` 仍可实现，但主程序会优先使用 `IStandaloneWindowModule.CreateMainWindow()`。

---

## 10. 接入解决方案与发布

新建模块后需要：

1. 在 `WPF_MES.slnx` 添加工程：
   ```xml
   <Project Path="WPF_MES.Module.MyModule/WPF_MES.Module.MyModule.csproj" />
   ```

2. 构建后，MSBuild 目标会把模块 DLL/PDB 复制到：
   ```text
   WPF_MES_MVVM/bin/<Configuration>/net10.0-windows/Modules/
   ```

3. 如需单模块发布更新包，在 `release.ps1` 的 `switch -Wildcard ($target.BaseName)` 中添加映射：
   ```powershell
   'WPF_MES.Module.MyModule' {
       Copy-FilesToStage $td 'Modules' @(
           'WPF_MES.Module.MyModule.dll',
           'WPF_MES.Module.MyModule.pdb',
           'WPF_MES.Module.MyModule.version'
       )
   }
   ```

4. 如模块有独立配置文件，添加构建复制目标，把配置放到主程序 `config/` 目录。

---

## 11. 从模板创建新模块步骤

1. 复制 `WPF_MES.Module.GEDTA` 文件夹。
2. 修改文件夹名和工程名为 `WPF_MES.Module.<标识>`。
3. 修改所有命名空间 `WPF_MES.Module.GEDTA` → `WPF_MES.Module.<标识>`。
4. 修改模块类名、`ModuleKey`、`DisplayName`。
5. 删除或替换 `TemplateAuthService`、`TemplateView`、`TemplateViewModel`。
6. 在 `GetMenuItems()` 中注册自己的菜单。
7. 在 `Services/` 中添加数据库、接口、文件等服务。
8. 在 `Models/` 中添加数据模型。
9. 将工程加入 `WPF_MES.slnx`。
10. 编译确认；必要时补充 `release.ps1` 映射。

---

## 12. 常见错误

| 问题 | 原因 |
| --- | --- |
| 登录界面看不到模块 | DLL 文件名未以 `WPF_MES.Module.` 开头，或没有公共 `IModule` 实现 |
| 模块加载失败 | 缺少 Contracts/Shared 引用，或依赖 DLL 没放到 `SharedRuntime/` |
| 菜单点击提示尚未实现 | 叶子节点没有设置 `ViewFactory` |
| 打开页面后主题不对 | XAML 没有合并 `SharedStyles.xaml`，或使用了硬编码颜色 |
| 修改 DLL 后没生效 | 主程序仍在运行，旧 DLL 被占用；关闭主程序后重新编译 |
| Oracle 驱动冲突 | 模块目录复制了 Oracle DLL；应统一放到主程序 `SharedRuntime/` |
