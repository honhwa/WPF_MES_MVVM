namespace TextConverter.Feature.Models;

/// <summary>
/// 支持的文本转换功能。新增功能时在此添加枚举值并扩展转换器即可。
/// </summary>
public enum TextConversionMode
{
    /// <summary>按空格和换行拆分，去空项、去重后升序排序。</summary>
    SplitWhitespaceAndSort,

    /// <summary>连续编号合并为“起始-结束”，不连续编号保留单项。</summary>
    MergeConsecutive,

    /// <summary>根据连续段生成 SQL 条件：BETWEEN / = / IN。</summary>
    BuildSqlCondition,

    /// <summary>按字面移除指定的字符或字符串。</summary>
    RemoveText,

    /// <summary>将存储过程源码转换为可调试输出的匿名块。</summary>
    ProcedureToAnonymousBlock,
}
