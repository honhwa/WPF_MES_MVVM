using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TextConverter.Feature.Models;
using TextConverter.Feature.Services;
using WPF_MES.Shared;

namespace TextConverter.Feature.ViewModels;

/// <summary>
/// 文本转换插件主视图模型。
/// </summary>
public sealed partial class TextConverterViewModel : ObservableObject
{
    [ObservableProperty] private string _inputText = string.Empty;
    [ObservableProperty] private string _outputText = string.Empty;
    [ObservableProperty] private string _statusMessage = "请输入文本并选择转换功能。";
    [ObservableProperty] private TextConversionOption? _selectedOption;
    [ObservableProperty] private bool _showSqlField;
    [ObservableProperty] private string _sqlFieldName = "SN";
    [ObservableProperty] private bool _showRemoveTarget;
    [ObservableProperty] private string _removeTarget = "'";

    public ObservableCollection<TextConversionOption> Options { get; } = new()
    {
        new(
            TextConversionMode.SplitWhitespaceAndSort,
            "按空格和换行拆分并排序",
            "去空项、去重，按升序排列，每行输出一项"),
        new(
            TextConversionMode.MergeConsecutive,
            "连续编号合并",
            "按前缀+尾部数字升序排序；连续编号合并为 起始-结束，不连续编号保留，每行一项"),
        new(
            TextConversionMode.BuildSqlCondition,
            "生成 SQL 条件",
            "字段名可修改；连续编号用 BETWEEN，单个用 =，多个零散编号用 IN，条件用 OR 连接"),
        new(
            TextConversionMode.RemoveText,
            "移除指定字符/字符串",
            "按字面匹配移除全部指定字符或字符串，区分大小写，其他内容保持不变"),
        new(
            TextConversionMode.ProcedureToAnonymousBlock,
            "存储过程转匿名块",
            "全大写并按层级TAB缩进；参数声明置空；每个INTO后追加DBMS_OUTPUT变量输出"),
    };

    [ObservableProperty] private string _selectedHint = "去空项、去重，按升序排列，每行输出一项";

    public TextConverterViewModel()
    {
        SelectedOption = Options[0];
    }

    partial void OnSelectedOptionChanged(TextConversionOption? value)
    {
        SelectedHint = value?.Hint ?? "";
        ShowSqlField = value?.Mode == TextConversionMode.BuildSqlCondition;
        ShowRemoveTarget = value?.Mode == TextConversionMode.RemoveText;
        Convert();
    }

    partial void OnSqlFieldNameChanged(string value)
    {
        if (SelectedOption?.Mode == TextConversionMode.BuildSqlCondition)
            Convert();
    }

    partial void OnRemoveTargetChanged(string value)
    {
        if (SelectedOption?.Mode == TextConversionMode.RemoveText)
            Convert();
    }

    [RelayCommand]
    private void Convert()
    {
        if (SelectedOption is null)
        {
            StatusMessage = "请选择转换功能。";
            return;
        }

        var result = TextConversionService.Convert(
            InputText,
            SelectedOption.Mode,
            SqlFieldName,
            RemoveTarget);

        OutputText = result.Output;
        StatusMessage = result.Message;

        if (!result.Success)
            Logger.Warn($"[TEXT] {result.Message}");
    }

    [RelayCommand]
    private void Clear()
    {
        InputText = string.Empty;
        OutputText = string.Empty;
        StatusMessage = "已清空输入和结果。";
    }

    [RelayCommand]
    private void CopyResult()
    {
        if (string.IsNullOrEmpty(OutputText))
        {
            StatusMessage = "没有可复制的结果。";
            return;
        }

        try
        {
            System.Windows.Clipboard.SetText(OutputText);
            StatusMessage = $"已复制 {OutputText.Length} 个字符。";
        }
        catch (Exception ex)
        {
            StatusMessage = $"复制失败：{ex.Message}";
            Logger.Error($"[TEXT] Copy failed: {ex}");
        }
    }
}
