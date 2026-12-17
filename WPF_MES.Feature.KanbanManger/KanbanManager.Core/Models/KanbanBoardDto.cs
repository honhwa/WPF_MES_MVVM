namespace KanbanManager.Core.Models;

/// <summary>
/// 看板定义 DTO，对应 KANBAN_BASE 表。
/// </summary>
public sealed class KanbanBoardDto
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string Line { get; set; } = "";
    public string XamlPath { get; set; } = "";
    public string JsonPath { get; set; } = "";
    public string? Parameters { get; set; }
    public string NeedUpdate { get; set; } = "N";
    public bool Enabled { get; set; } = true;
    public DateTime DefinitionUpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
    public string? IpList { get; set; }
}
