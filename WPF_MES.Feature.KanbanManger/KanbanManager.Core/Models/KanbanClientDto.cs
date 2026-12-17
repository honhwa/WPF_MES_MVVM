namespace KanbanManager.Core.Models;

/// <summary>
/// 显示端心跳 DTO，对应 KANBAN_HEART 表。
/// </summary>
public sealed class KanbanClientDto
{
    public long ClientId { get; set; }
    public long BoardId { get; set; }
    public string? HostName { get; set; }
    public string? AppVersion { get; set; }
    public DateTime LastSeenAt { get; set; }
    public bool Online { get; set; }
}
