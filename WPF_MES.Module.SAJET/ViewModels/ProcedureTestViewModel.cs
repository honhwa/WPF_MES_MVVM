using System.Collections.ObjectModel;
using System.Text;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WPF_MES.Module.SAJET.Models;
using WPF_MES.Module.SAJET.Services;
using WPF_MES.Shared;

namespace WPF_MES.Module.SAJET.ViewModels;

/// <summary>
/// 单个存储过程测试页。
/// </summary>
public partial class ProcedureTestViewModel : ObservableObject
{
    [ObservableProperty] private string _procedureName = string.Empty;
    [ObservableProperty] private string _statusMessage = "请输入存储过程名，例如 SAJET.SJ_CHK_WQC_CARTON。";
    [ObservableProperty] private string _logText = string.Empty;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _overloadInfo = string.Empty;

    public ObservableCollection<ProcedureTestParamItem> Parameters { get; } = new();

    private readonly StringBuilder _logBuilder = new();
    private bool _parametersLoaded;

    [RelayCommand]
    private void LoadParameters()
    {
        var name = ProcedureName.Trim();
        if (name.Length == 0)
        {
            WPF_MES.Shared.ThemedMessageBox.Show("请输入存储过程名。", "提示",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            IsBusy = true;
            var all = ProcedureTestService.LoadParameters(name);

            Parameters.Clear();
            _parametersLoaded = true;

            var overloads = all
                .Select(x => x.Overload)
                .Distinct(StringComparer.Ordinal)
                .ToList();

            if (overloads.Count > 1)
            {
                var selected = overloads[0];
                var selectedItems = all.Where(x => x.Overload == selected).ToList();

                foreach (var item in selectedItems)
                    Parameters.Add(item);

                OverloadInfo = $"重载 {selected}（共 {overloads.Count} 个，默认使用第一个）";
                AppendLog($"[WARNING] 检测到 {overloads.Count} 个重载，默认使用 {selected}。");
            }
            else
            {
                foreach (var item in all)
                    Parameters.Add(item);

                OverloadInfo = overloads.Count == 1 ? $"重载 {overloads[0]}" : "无重载信息";
            }

            AppendLog($"[INFO] Loaded {Parameters.Count} parameter(s) for {name}.");
            foreach (var item in Parameters)
                AppendLog($"[INFO] {item.Direction} {item.Name} : {item.DataType}");

            StatusMessage = $"已读取 {Parameters.Count} 个参数。";
            Logger.Info($"[PROCTEST] Loaded parameters: {name}, count={Parameters.Count}");
        }
        catch (Exception ex)
        {
            _parametersLoaded = false;
            AppendLog($"[ERROR] Load parameters failed: {ex.Message}");
            Logger.Error($"[PROCTEST] Load parameters failed: {ex}");
            StatusMessage = "读取参数失败：" + ex.Message;

            WPF_MES.Shared.ThemedMessageBox.Show("读取参数失败：" + ex.Message, "错误",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void Execute()
    {
        var name = ProcedureName.Trim();
        if (name.Length == 0)
        {
            WPF_MES.Shared.ThemedMessageBox.Show("请输入存储过程名。", "提示",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!_parametersLoaded)
        {
            WPF_MES.Shared.ThemedMessageBox.Show("请先读取参数。", "提示",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            IsBusy = true;
            var result = ProcedureTestService.Execute(name, Parameters);

            AppendLog(result.Log);

            foreach (var item in Parameters)
            {
                if (result.Outputs.TryGetValue(item.Name, out var value))
                    item.OutputValue = value;
            }

            StatusMessage = result.Status;

            if (!result.Success)
            {
                WPF_MES.Shared.ThemedMessageBox.Show(result.Status, "执行失败",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                Logger.Error($"[PROCTEST] Execute failed: {name}, {result.Status}");
            }
            else
            {
                Logger.Info($"[PROCTEST] Execute succeeded: {name}, {result.Status}");
            }
        }
        catch (Exception ex)
        {
            AppendLog($"[ERROR] Execute failed: {ex.Message}");
            Logger.Error($"[PROCTEST] Execute failed: {ex}");
            StatusMessage = "执行失败：" + ex.Message;

            WPF_MES.Shared.ThemedMessageBox.Show("执行失败：" + ex.Message, "错误",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void ClearLog()
    {
        _logBuilder.Clear();
        LogText = string.Empty;
        StatusMessage = "日志已清空。";
    }

    [RelayCommand]
    private void ClearParameters()
    {
        Parameters.Clear();
        _parametersLoaded = false;
        OverloadInfo = string.Empty;
        StatusMessage = "参数已清空。";
        AppendLog("[INFO] Parameters cleared");
    }

    private void AppendLog(string text)
    {
        _logBuilder.AppendLine(text);
        LogText = _logBuilder.ToString();
    }
}
