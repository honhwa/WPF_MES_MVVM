using KanbanManager.Feature.Models;
using WPF_MES.Shared;

namespace KanbanManager.Feature.Services;

/// <summary>
/// 看板管理插件配置读写。
/// </summary>
public static class KanbanManagerSettingsStore
{
    private static readonly JsonConfig<KanbanManagerSettings> Config =
        new("kanban_manager.json");

    public static KanbanManagerSettings Data => Config.Data;

    public static void Save() => Config.Save();
}
