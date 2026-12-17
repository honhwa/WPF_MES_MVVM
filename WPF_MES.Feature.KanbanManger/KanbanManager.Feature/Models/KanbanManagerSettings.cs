namespace KanbanManager.Feature.Models;

/// <summary>
/// 看板管理插件设置，保存在 EXE/config/kanban_manager.json。
/// 主题由主程序统一管理，这里不保存主题开关。
/// </summary>
public sealed class KanbanManagerSettings
{
    /// <summary>看板定义库连接串。</summary>
    public string ConnectionString { get; set; } = "";

    /// <summary>终端在线判定超时（秒）。</summary>
    public int OnlineTimeoutSeconds { get; set; } = 30;
}
