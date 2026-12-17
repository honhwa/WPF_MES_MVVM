using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KanbanManager.Core;
using KanbanManager.Core.Models;
using KanbanManager.Feature.Services;
using Microsoft.Win32;
using WPF_MES.Shared;

namespace KanbanManager.Feature.ViewModels;

/// <summary>
/// 看板管理插件主视图模型。
/// 数据访问使用 KanbanManager.Core，主题、弹窗、日志和配置使用宿主共享库。
/// </summary>
public sealed partial class KanbanManagerViewModel : ObservableObject
{
    private KanbanAdminService? _service;

    [ObservableProperty] private int _selectedTabIndex;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _statusMessage = "就绪";
    [ObservableProperty] private string _settingsStatusMessage = "";

    [ObservableProperty] private long _editId;
    [ObservableProperty] private string _editName = "";
    [ObservableProperty] private string _editLine = "";
    [ObservableProperty] private string _editXamlPath = "";
    [ObservableProperty] private string _editJsonPath = "";
    [ObservableProperty] private string? _editParameters;
    [ObservableProperty] private bool _editEnabled = true;
    [ObservableProperty] private string _editNeedUpdate = "N";

    [ObservableProperty] private string _connectionString = "";
    [ObservableProperty] private string _onlineTimeoutText = "30";

    public ObservableCollection<KanbanBoardDto> Boards { get; } = new();
    public ObservableCollection<KanbanClientDto> Clients { get; } = new();
    public string[] NeedUpdateOptions { get; } = ["Y", "N", "P", "S"];

    private KanbanBoardDto? _selectedBoard;
    public KanbanBoardDto? SelectedBoard
    {
        get => _selectedBoard;
        set
        {
            if (!SetProperty(ref _selectedBoard, value)) return;
            if (value is null) return;

            EditId = value.Id;
            EditName = value.Name;
            EditLine = value.Line;
            EditXamlPath = value.XamlPath;
            EditJsonPath = value.JsonPath;
            EditParameters = value.Parameters;
            EditEnabled = value.Enabled;
            EditNeedUpdate = value.NeedUpdate;
        }
    }

    public KanbanManagerViewModel()
    {
        ConnectionString = KanbanManagerSettingsStore.Data.ConnectionString;
        OnlineTimeoutText = KanbanManagerSettingsStore.Data.OnlineTimeoutSeconds.ToString();
        _service = CreateServiceOrNull();
    }

    public Task InitializeAsync() => LoadAsync();

    private KanbanAdminService? CreateServiceOrNull()
    {
        var connectionString = KanbanManagerSettingsStore.Data.ConnectionString.Trim();
        return string.IsNullOrWhiteSpace(connectionString)
            ? null
            : new KanbanAdminService(connectionString, ParseTimeout(KanbanManagerSettingsStore.Data.OnlineTimeoutSeconds));
    }

    private KanbanAdminService? GetServiceOrShowSettings()
    {
        if (_service is not null) return _service;

        SelectedTabIndex = 1;
        SettingsStatusMessage = "请先配置并保存看板数据库连接字符串。";
        StatusMessage = "尚未配置数据库连接，已切换到系统设置页。";
        return null;
    }

    private static int ParseTimeout(int value) => value is >= 1 and <= 3600 ? value : 30;

    [RelayCommand]
    private async Task LoadAsync()
    {
        var service = GetServiceOrShowSettings();
        if (service is null)
        {
            Boards.Clear();
            Clients.Clear();
            return;
        }

        try
        {
            IsBusy = true;
            StatusMessage = "正在加载看板...";

            var boards = await service.GetBoardsAsync();
            var clients = await service.GetClientsAsync();

            Boards.Clear();
            foreach (var board in boards) Boards.Add(board);

            Clients.Clear();
            foreach (var client in clients) Clients.Add(client);

            StatusMessage = $"已加载 {Boards.Count} 个看板，{Clients.Count} 个显示终端";
            Logger.Info($"[KANBAN] Loaded boards={Boards.Count}, clients={Clients.Count}");
        }
        catch (Exception ex)
        {
            StatusMessage = $"加载失败：{ex.Message}";
            Logger.Error($"[KANBAN] Load failed: {ex}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void New()
    {
        SelectedBoard = null;
        EditId = 0;
        EditName = "";
        EditLine = "";
        EditXamlPath = "";
        EditJsonPath = "";
        EditParameters = null;
        EditEnabled = true;
        EditNeedUpdate = "N";
        StatusMessage = "已切换到新增模式";
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (string.IsNullOrWhiteSpace(EditName))
        {
            StatusMessage = "名称不能为空";
            return;
        }

        var board = new KanbanBoardDto
        {
            Id = EditId,
            Name = EditName.Trim(),
            Line = EditLine.Trim(),
            XamlPath = EditXamlPath.Trim(),
            JsonPath = EditJsonPath.Trim(),
            Parameters = string.IsNullOrWhiteSpace(EditParameters) ? null : EditParameters.Trim(),
            Enabled = EditEnabled,
            NeedUpdate = EditNeedUpdate,
        };

        var service = GetServiceOrShowSettings();
        if (service is null) return;

        try
        {
            IsBusy = true;
            if (EditId == 0)
            {
                EditId = await service.CreateBoardAsync(board, "MES");
                StatusMessage = $"已新增看板 ID={EditId}";
            }
            else
            {
                await service.UpdateBoardAsync(board, "MES");
                StatusMessage = "已保存看板定义";
            }

            Logger.Info($"[KANBAN] Saved board {EditId}");
            await LoadAsync();
            SelectedBoard = Boards.FirstOrDefault(b => b.Id == EditId);
        }
        catch (Exception ex)
        {
            StatusMessage = $"保存失败：{ex.Message}";
            Logger.Error($"[KANBAN] Save failed: {ex}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (EditId <= 0)
        {
            StatusMessage = "请先选择一个看板";
            return;
        }

        var result = WPF_MES.Shared.ThemedMessageBox.Show(
            $"确认删除看板 ID={EditId}？此操作会同时删除对应心跳记录。",
            "删除确认",
            System.Windows.MessageBoxButton.YesNo,
            System.Windows.MessageBoxImage.Warning);
        if (result != MessageBoxResult.Yes) return;

        var service = GetServiceOrShowSettings();
        if (service is null) return;

        try
        {
            IsBusy = true;
            await service.DeleteBoardAsync(EditId);
            StatusMessage = "已删除看板";
            Logger.Info($"[KANBAN] Deleted board {EditId}");
            New();
            await LoadAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = $"删除失败：{ex.Message}";
            Logger.Error($"[KANBAN] Delete failed: {ex}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private Task PublishAsync() => SetStatusAsync("Y", "已发布，显示端将自动重载");

    [RelayCommand]
    private Task SetNAsync() => SetStatusAsync("N", "已设为无需更新");

    [RelayCommand]
    private Task SetSAsync() => SetStatusAsync("S", "已设为更新失败");

    private async Task SetStatusAsync(string status, string successMessage)
    {
        if (EditId <= 0)
        {
            StatusMessage = "请先选择一个看板";
            return;
        }

        var service = GetServiceOrShowSettings();
        if (service is null) return;

        try
        {
            IsBusy = true;
            await service.SetNeedUpdateAsync(EditId, status, "MES");
            StatusMessage = successMessage;
            Logger.Info($"[KANBAN] Board {EditId} status={status}");
            await LoadAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = $"状态更新失败：{ex.Message}";
            Logger.Error($"[KANBAN] Set status failed: {ex}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task TestConnectionAsync()
    {
        var connectionString = ConnectionString.Trim();
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            SettingsStatusMessage = "连接字符串不能为空";
            return;
        }

        try
        {
            SettingsStatusMessage = "正在测试连接...";
            await KanbanAdminService.TestConnectionAsync(connectionString);
            SettingsStatusMessage = "连接成功";
            Logger.Info("[KANBAN] Connection test succeeded");
        }
        catch (Exception ex)
        {
            SettingsStatusMessage = $"连接失败：{ex.Message}";
            Logger.Error($"[KANBAN] Connection test failed: {ex}");
        }
    }

    [RelayCommand]
    private async Task SaveSettingsAsync()
    {
        var connectionString = ConnectionString.Trim();
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            SettingsStatusMessage = "连接字符串不能为空";
            return;
        }

        if (!int.TryParse(OnlineTimeoutText.Trim(), out var timeout) || timeout is < 1 or > 3600)
        {
            SettingsStatusMessage = "在线判定超时需要在 1 到 3600 秒之间";
            return;
        }

        KanbanManagerSettingsStore.Data.ConnectionString = connectionString;
        KanbanManagerSettingsStore.Data.OnlineTimeoutSeconds = timeout;
        KanbanManagerSettingsStore.Save();

        _service = new KanbanAdminService(connectionString, timeout);
        SettingsStatusMessage = "数据库设置已保存，正在加载看板...";
        SelectedTabIndex = 0;

        await LoadAsync();
    }

    [RelayCommand]
    private void ExportBoards()
    {
        var dialog = new SaveFileDialog
        {
            Filter = "CSV 文件 (*.csv)|*.csv|所有文件 (*.*)|*.*",
            FileName = $"kanban_boards_{DateTime.Now:yyyyMMdd}.csv",
        };
        if (dialog.ShowDialog() != true) return;

        try
        {
            CsvExporter.Export(
                dialog.FileName,
                ["ID", "名称", "线别", "XAML", "JSON", "状态", "启用", "更新时间", "更新人"],
                Boards,
                b => [
                    b.Id.ToString(), b.Name, b.Line, b.XamlPath, b.JsonPath,
                    b.NeedUpdate, b.Enabled ? "是" : "否",
                    b.DefinitionUpdatedAt.ToString("yyyy-MM-dd HH:mm:ss"),
                    b.UpdatedBy ?? "",
                ]);
            StatusMessage = $"已导出 {Boards.Count} 条看板配置";
            Logger.Info($"[KANBAN] Exported boards -> {dialog.FileName}");
        }
        catch (Exception ex)
        {
            StatusMessage = $"导出看板失败：{ex.Message}";
            Logger.Error($"[KANBAN] Export boards failed: {ex}");
        }
    }

    [RelayCommand]
    private void ExportClients()
    {
        var dialog = new SaveFileDialog
        {
            Filter = "CSV 文件 (*.csv)|*.csv|所有文件 (*.*)|*.*",
            FileName = $"kanban_clients_{DateTime.Now:yyyyMMdd}.csv",
        };
        if (dialog.ShowDialog() != true) return;

        try
        {
            CsvExporter.Export(
                dialog.FileName,
                ["CLIENT_ID", "BOARD_ID", "主机名", "版本", "最后心跳", "在线"],
                Clients,
                c => [
                    c.ClientId.ToString(), c.BoardId.ToString(), c.HostName ?? "",
                    c.AppVersion ?? "", c.LastSeenAt.ToString("yyyy-MM-dd HH:mm:ss"),
                    c.Online ? "是" : "否",
                ]);
            StatusMessage = $"已导出 {Clients.Count} 条终端记录";
            Logger.Info($"[KANBAN] Exported clients -> {dialog.FileName}");
        }
        catch (Exception ex)
        {
            StatusMessage = $"导出终端失败：{ex.Message}";
            Logger.Error($"[KANBAN] Export clients failed: {ex}");
        }
    }
}
