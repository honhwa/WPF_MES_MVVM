namespace WPF_MES.Module.SAJET.Models;

/// <summary>
/// 单个存储过程执行结果。
/// </summary>
public sealed class ProcedureExecutionResult
{
    public bool Success { get; init; }
    public string Log { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public Dictionary<string, string> Outputs { get; init; } = new();
}
