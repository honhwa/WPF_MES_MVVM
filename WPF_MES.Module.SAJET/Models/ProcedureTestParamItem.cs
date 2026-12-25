using CommunityToolkit.Mvvm.ComponentModel;

namespace WPF_MES.Module.SAJET.Models;

/// <summary>
/// 存储过程测试参数行。
/// </summary>
public partial class ProcedureTestParamItem : ObservableObject
{
    public string Name { get; init; } = string.Empty;
    public string Direction { get; init; } = string.Empty;
    public string DataType { get; init; } = string.Empty;
    public int Position { get; init; }
    public string Overload { get; init; } = string.Empty;

    public bool IsInput => Direction is "IN" or "IN/OUT";
    public bool IsOutput => Direction is "OUT" or "IN/OUT";

    [ObservableProperty] private string _inputValue = string.Empty;
    [ObservableProperty] private string _outputValue = string.Empty;

    public ProcedureTestParamItem()
    {
    }

    public ProcedureTestParamItem(
        string name,
        string direction,
        string dataType,
        int position,
        string overload)
    {
        Name = name;
        Direction = direction;
        DataType = dataType;
        Position = position;
        Overload = overload;
    }
}
