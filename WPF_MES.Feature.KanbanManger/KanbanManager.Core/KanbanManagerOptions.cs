namespace KanbanManager.Core;

/// <summary>
/// 管理端服务配置。
/// </summary>
public sealed class KanbanManagerOptions
{
    public string ConnectionString { get; set; } = "";
    public int OnlineTimeoutSeconds { get; set; } = 30;
    public bool DarkTheme { get; set; }
}
