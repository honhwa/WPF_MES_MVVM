using System.Text;
using System.Text.RegularExpressions;
using TextConverter.Feature.Models;

namespace TextConverter.Feature.Services;

/// <summary>
/// 纯文本转换逻辑，与 UI 解耦，便于后续增加功能。
/// </summary>
public static class TextConversionService
{
    private static readonly Regex TrailingNumberRegex = new(
        @"^(.*?)(\d+)$",
        RegexOptions.Compiled);

    private static readonly Regex SqlFieldRegex = new(
        @"^[A-Za-z_][A-Za-z0-9_$#]*(\.[A-Za-z_][A-Za-z0-9_$#]*){0,2}$",
        RegexOptions.Compiled);

    public static TextConversionResult Convert(
        string input,
        TextConversionMode mode,
        string? sqlFieldName = null,
        string? removeTarget = null)
        => mode switch
        {
            TextConversionMode.SplitWhitespaceAndSort => SplitWhitespaceAndSort(input),
            TextConversionMode.MergeConsecutive => MergeConsecutive(input),
            TextConversionMode.BuildSqlCondition => BuildSqlCondition(input, sqlFieldName),
            TextConversionMode.RemoveText => RemoveText(input, removeTarget),
            TextConversionMode.ProcedureToAnonymousBlock => ConvertProcedureToAnonymousBlock(input),
            _ => TextConversionResult.Failed("未知的文本转换功能。"),
        };

    private static TextConversionResult SplitWhitespaceAndSort(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return TextConversionResult.Ok("", "请输入待转换文本。");

        var values = input.Split(
            (char[]?)null,
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (values.Length == 0)
            return TextConversionResult.Ok("", "未识别到有效文本。");

        var unique = new List<string>(values.Length);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var value in values)
        {
            if (seen.Add(value))
                unique.Add(value);
        }

        var sorted = unique
            .OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();

        var removed = values.Length - sorted.Length;
        var message = removed == 0
            ? $"已拆分并升序排列 {sorted.Length} 项。"
            : $"已拆分并升序排列 {sorted.Length} 项，去除重复 {removed} 项。";

        return TextConversionResult.Ok(string.Join(Environment.NewLine, sorted), message);
    }

    private static TextConversionResult MergeConsecutive(string input)
    {
        var values = ParseValues(input);
        if (values.Count == 0)
            return TextConversionResult.Ok("", "请输入待处理编号。");

        var groups = BuildGroups(values);
        var outputLines = new List<string>(groups.Count);
        var mergedCount = 0;
        var singleCount = 0;

        foreach (var group in groups)
        {
            if (group.IsRange)
            {
                outputLines.Add($"{group.Start}-{group.End}");
                mergedCount++;
            }
            else
            {
                outputLines.Add(group.Start);
                singleCount++;
            }
        }

        var message = $"已处理 {values.Count} 个编号：合并为 {mergedCount} 个连续区间，保留 {singleCount} 个独立编号。";
        return TextConversionResult.Ok(string.Join(Environment.NewLine, outputLines), message);
    }

    private static TextConversionResult BuildSqlCondition(string input, string? sqlFieldName)
    {
        var field = (sqlFieldName ?? "").Trim();
        if (field.Length == 0)
            return TextConversionResult.Failed("请输入 SQL 字段名，例如 SN 或 S.SERIAL_NUMBER。");

        if (!SqlFieldRegex.IsMatch(field))
            return TextConversionResult.Failed("SQL 字段名格式不支持，可使用 SN、S.SERIAL_NUMBER 或 SCHEMA.TABLE.COLUMN。");

        var values = ParseValues(input);
        if (values.Count == 0)
            return TextConversionResult.Ok("", "请输入待生成 SQL 条件的编号。");

        var groups = BuildGroups(values);
        var rangeConditions = new List<string>();
        var singles = new List<string>();

        foreach (var group in groups)
        {
            if (group.IsRange)
                rangeConditions.Add($"{field} BETWEEN {SqlLiteral(group.Start)} AND {SqlLiteral(group.End)}");
            else
                singles.Add(group.Start);
        }

        var conditions = new List<string>(rangeConditions);
        if (singles.Count == 1)
        {
            conditions.Add($"{field} = {SqlLiteral(singles[0])}");
        }
        else if (singles.Count > 1)
        {
            var inValues = string.Join(", ", singles.Select(SqlLiteral));
            conditions.Add($"{field} IN ({inValues})");
        }

        var sql = string.Join(" OR ", conditions);
        var message = $"已生成 SQL 条件：{rangeConditions.Count} 个连续区间，{singles.Count} 个零散编号。";
        return TextConversionResult.Ok(sql, message);
    }

    private static TextConversionResult RemoveText(string input, string? removeTarget)
    {
        if (string.IsNullOrEmpty(removeTarget))
            return TextConversionResult.Failed("请输入要移除的字符或字符串。");

        if (input.Length == 0)
            return TextConversionResult.Ok("", "输入文本为空，未移除任何内容。");

        var output = input.Replace(removeTarget, string.Empty, StringComparison.Ordinal);
        var removed = (input.Length - output.Length) / removeTarget.Length;

        if (removed == 0)
            return TextConversionResult.Ok(input, $"未找到要移除的内容：{removeTarget}");

        return TextConversionResult.Ok(output, $"已移除 {removed} 处指定内容，剩余 {output.Length} 个字符。");
    }

    private static TextConversionResult ConvertProcedureToAnonymousBlock(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return TextConversionResult.Ok("", "请输入存储过程源码。");

        var source = input.ToUpperInvariant()
            .Replace("\r\n", "\n")
            .Replace('\r', '\n');

        var identifier = @"(?:[A-Z0-9_$#]+|""[^""]+"")";
        var headerPattern = @"\b(?:CREATE\s+(?:OR\s+REPLACE\s+)?PROCEDURE|PROCEDURE)\s+" +
                            identifier + @"(?:\." + identifier + @")*";
        var header = Regex.Match(source, headerPattern);

        if (!header.Success)
            return TextConversionResult.Failed("未识别到 CREATE PROCEDURE，请粘贴完整存储过程源码。");

        var afterHeader = source.Substring(header.Index + header.Length);
        var parameterText = string.Empty;
        var afterParameters = afterHeader;

        var openParen = FindTopLevelChar(afterHeader, '(');
        if (openParen >= 0)
        {
            var closeParen = FindMatchingParen(afterHeader, openParen);
            if (closeParen < 0)
                return TextConversionResult.Failed("存储过程参数括号不匹配，请检查源码。");

            parameterText = afterHeader.Substring(openParen + 1, closeParen - openParen - 1);
            afterParameters = afterHeader.Substring(closeParen + 1);
        }

        var isAs = Regex.Match(afterParameters, @"\b(?:IS|AS)\b");
        if (!isAs.Success)
            return TextConversionResult.Failed("未识别到存储过程的 IS/AS 声明段。");

        var afterIsAs = afterParameters.Substring(isAs.Index + isAs.Length);
        var begin = Regex.Match(afterIsAs, @"\bBEGIN\b");
        if (!begin.Success)
            return TextConversionResult.Failed("未识别到存储过程的 BEGIN 主体。");

        var declarationText = afterIsAs.Substring(0, begin.Index).Trim();
        var bodyText = afterIsAs.Substring(begin.Index + begin.Length).Trim();

        bodyText = Regex.Replace(bodyText, @"\s*/\s*$", string.Empty).Trim();

        var endPattern = @"\bEND\s*(?!IF\b|LOOP\b|CASE\b)(?:" + identifier + @")?\s*;\s*$";
        var finalEnd = Regex.Match(bodyText, endPattern);
        if (!finalEnd.Success)
            return TextConversionResult.Failed("未识别到存储过程结尾的 END;。");

        bodyText = bodyText.Substring(0, finalEnd.Index).Trim();

        var parameters = ParseProcedureParameters(parameterText);
        var declarations = ParseDeclarations(declarationText);
        var statements = LexStatements(bodyText);
        var bodyLines = FormatStatements(statements, out var outputCount);

        var lines = new List<string>();

        if (parameters.Count > 0 || declarations.Count > 0)
        {
            lines.Add("DECLARE");
            lines.AddRange(parameters.Select(x => "\t" + x));
            lines.AddRange(declarations.Select(x => "\t" + x));
        }

        lines.Add("BEGIN");
        lines.Add("\tDBMS_OUTPUT.ENABLE;");
        lines.AddRange(bodyLines);
        lines.Add("END;");
        lines.Add("/");

        var message = $"已转换为匿名块：参数 {parameters.Count} 个，声明 {declarations.Count} 项，INTO 输出 {outputCount} 个。";
        return TextConversionResult.Ok(string.Join("\n", lines), message);
    }

    private static List<string> ParseProcedureParameters(string parameterText)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(parameterText)) return result;

        foreach (var segment in SplitTopLevel(parameterText, ','))
        {
            var normalized = NormalizeStatement(segment).Trim();
            if (normalized.Length == 0) continue;

            var parts = normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) continue;

            var name = parts[0];
            var index = 1;

            if (parts[index] is "IN" or "OUT")
            {
                if (parts[index] == "IN" && index + 1 < parts.Length && parts[index + 1] == "OUT")
                    index += 2;
                else
                    index++;
            }

            if (index < parts.Length && parts[index] == "NOCOPY")
                index++;

            var typeParts = new List<string>();
            for (; index < parts.Length; index++)
            {
                if (parts[index] is "DEFAULT" or ":=") break;
                typeParts.Add(parts[index]);
            }

            var type = string.Join(" ", typeParts).Trim().TrimEnd(';');
            if (type.Length == 0) continue;

            result.Add($"{name} {type} := NULL;");
        }

        return result;
    }

    private static List<string> ParseDeclarations(string declarationText)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(declarationText)) return result;

        foreach (var item in LexStatements(declarationText))
        {
            if (item.IsComment)
            {
                result.Add(CollapseWhitespace(item.Text));
                continue;
            }

            var normalized = NormalizeStatement(item.Text).Trim();
            if (normalized.Length == 0) continue;
            if (!normalized.EndsWith(';')) normalized += ";";
            result.Add(normalized);
        }

        return result;
    }

    private static List<string> FormatStatements(List<SourceStatement> statements, out int outputCount)
    {
        outputCount = 0;
        var lines = new List<string>();
        var stack = new List<ControlFrame> { new("BEGIN", 0) };

        foreach (var item in statements)
        {
            if (item.IsComment)
            {
                lines.Add(Tabs(stack.Count) + CollapseWhitespace(item.Text));
                continue;
            }

            var remaining = NormalizeStatement(item.Text).Trim();

            while (remaining.Length > 0)
            {
                if (TryTakeControl(remaining, out var control, out var kind, out var rest))
                {
                    RenderControl(control, kind, stack, lines);
                    remaining = rest;
                    continue;
                }

                foreach (var line in SplitSqlClauses(remaining))
                    lines.Add(Tabs(stack.Count) + line);

                var targets = ExtractIntoTargets(remaining);
                outputCount += targets.Count;

                foreach (var target in targets)
                {
                    var label = target.Replace("'", "''");
                    lines.Add(Tabs(stack.Count) + $"DBMS_OUTPUT.PUT_LINE('{label}=' || {target});");
                }

                remaining = string.Empty;
            }
        }

        CloseRemainingFrames(stack, lines);
        return lines;
    }

    private static void RenderControl(
        string control,
        string kind,
        List<ControlFrame> stack,
        List<string> lines)
    {
        switch (kind)
        {
            case "BEGIN":
            case "IF":
            case "LOOP":
            case "CASE":
                lines.Add(Tabs(stack.Count) + control);
                stack.Add(new ControlFrame(kind, stack.Count));
                break;

            case "ELSIF":
            case "ELSE":
            {
                var index = FindLastFrame(stack, "IF", "CASE");
                if (index < 0)
                {
                    lines.Add(Tabs(stack.Count) + control);
                    break;
                }

                var frame = stack[index];
                stack.RemoveRange(index + 1, stack.Count - index - 1);
                lines.Add(Tabs(frame.Base) + control);
                break;
            }

            case "EXCEPTION":
            {
                var index = FindLastFrame(stack, "BEGIN");
                if (index < 0)
                {
                    lines.Add(Tabs(stack.Count) + control);
                    break;
                }

                var frame = stack[index];
                stack.RemoveRange(index + 1, stack.Count - index - 1);
                lines.Add(Tabs(frame.Base) + control);
                break;
            }

            case "WHEN":
                if (stack.Count > 0 && stack[^1].Type == "WHEN")
                    stack.RemoveAt(stack.Count - 1);

                lines.Add(Tabs(stack.Count) + control);
                stack.Add(new ControlFrame("WHEN", stack.Count));
                break;

            case "END_IF":
            case "END_LOOP":
            case "END_CASE":
            {
                var type = kind switch
                {
                    "END_IF" => "IF",
                    "END_LOOP" => "LOOP",
                    _ => "CASE",
                };
                var index = FindLastFrame(stack, type);
                if (index < 0)
                {
                    lines.Add(Tabs(Math.Max(0, stack.Count - 1)) + control);
                    break;
                }

                var frame = stack[index];
                stack.RemoveRange(index, stack.Count - index);
                lines.Add(Tabs(frame.Base) + control);
                break;
            }

            case "END":
            {
                var index = FindLastFrame(stack, "BEGIN");
                if (index <= 0)
                {
                    lines.Add(Tabs(0) + control);
                    break;
                }

                var frame = stack[index];
                stack.RemoveRange(index, stack.Count - index);
                lines.Add(Tabs(frame.Base) + control);
                break;
            }
        }
    }

    private static void CloseRemainingFrames(List<ControlFrame> stack, List<string> lines)
    {
        while (stack.Count > 1)
        {
            var frame = stack[^1];
            stack.RemoveAt(stack.Count - 1);

            if (frame.Type == "WHEN") continue;

            var closing = frame.Type switch
            {
                "IF" => "END IF;",
                "LOOP" => "END LOOP;",
                "CASE" => "END CASE;",
                _ => "END;",
            };
            lines.Add(Tabs(frame.Base) + closing);
        }
    }

    private static int FindLastFrame(List<ControlFrame> stack, params string[] types)
    {
        for (var i = stack.Count - 1; i >= 0; i--)
        {
            if (types.Contains(stack[i].Type, StringComparer.Ordinal))
                return i;
        }
        return -1;
    }

    private static bool TryTakeControl(
        string text,
        out string control,
        out string kind,
        out string rest)
    {
        var patterns = new (string Pattern, string Kind)[]
        {
            (@"^END\s+IF\s*;", "END_IF"),
            (@"^END\s+LOOP\s*;", "END_LOOP"),
            (@"^END\s+CASE\s*;", "END_CASE"),
            (@"^END\s*;", "END"),
            (@"^ELSIF\b.*?\bTHEN\b", "ELSIF"),
            (@"^ELSE\b", "ELSE"),
            (@"^EXCEPTION\b", "EXCEPTION"),
            (@"^WHEN\b.*?\bTHEN\b", "WHEN"),
            (@"^IF\b.*?\bTHEN\b", "IF"),
            (@"^FOR\b.*?\bLOOP\b", "LOOP"),
            (@"^WHILE\b.*?\bLOOP\b", "LOOP"),
            (@"^LOOP\b", "LOOP"),
            (@"^BEGIN\b", "BEGIN"),
            (@"^CASE\b", "CASE"),
        };

        foreach (var (pattern, patternKind) in patterns)
        {
            var match = Regex.Match(text, pattern);
            if (!match.Success) continue;

            control = NormalizeStatement(match.Value);
            kind = patternKind;
            rest = text.Substring(match.Index + match.Length).TrimStart();
            return true;
        }

        control = string.Empty;
        kind = string.Empty;
        rest = text;
        return false;
    }

    private static List<string> SplitSqlClauses(string statement)
    {
        var text = NormalizeStatement(statement).Trim();
        if (text.Length == 0) return [];

        var result = new List<string>();
        var current = new StringBuilder();
        var depth = 0;
        var inString = false;
        var inDoubleQuote = false;

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];

            if (inString)
            {
                current.Append(c);
                if (c == '\'')
                {
                    if (i + 1 < text.Length && text[i + 1] == '\'')
                    {
                        current.Append(text[i + 1]);
                        i++;
                    }
                    else
                    {
                        inString = false;
                    }
                }
                continue;
            }

            if (inDoubleQuote)
            {
                current.Append(c);
                if (c == '"') inDoubleQuote = false;
                continue;
            }

            if (c == '\'')
            {
                inString = true;
                current.Append(c);
                continue;
            }

            if (c == '"')
            {
                inDoubleQuote = true;
                current.Append(c);
                continue;
            }

            if (c == '(') depth++;
            else if (c == ')') depth--;

            if (depth == 0 && IsClauseKeywordAt(text, i, out var keywordLength))
            {
                var segment = current.ToString().Trim();
                if (segment.Length > 0) result.Add(segment);
                current.Clear();

                current.Append(text, i, keywordLength);
                i += keywordLength - 1;
                continue;
            }

            current.Append(c);
        }

        var tail = current.ToString().Trim();
        if (tail.Length > 0) result.Add(tail);
        return result;
    }

    private static bool IsClauseKeywordAt(string text, int index, out int length)
    {
        string[] keywords =
        [
            "UNION ALL", "GROUP BY", "ORDER BY", "CONNECT BY", "START WITH",
            "INTO", "FROM", "WHERE", "HAVING", "UNION", "MINUS", "INTERSECT",
            "USING", "RETURNING",
        ];

        if (index > 0 && !char.IsWhiteSpace(text[index - 1]))
        {
            length = 0;
            return false;
        }

        foreach (var keyword in keywords)
        {
            if (index + keyword.Length > text.Length) continue;
            if (!text.AsSpan(index, keyword.Length).Equals(keyword, StringComparison.Ordinal)) continue;

            var after = index + keyword.Length;
            if (after < text.Length && !char.IsWhiteSpace(text[after]) && text[after] != ';')
                continue;

            length = keyword.Length;
            return true;
        }

        length = 0;
        return false;
    }

    private static List<string> ExtractIntoTargets(string statement)
    {
        var text = NormalizeStatement(statement).Trim();
        if (!Regex.IsMatch(text, @"^(SELECT|FETCH|EXECUTE\s+IMMEDIATE)\b"))
            return [];

        var intoIndex = FindTopLevelKeyword(text, "INTO");
        if (intoIndex < 0) return [];

        var rest = text.Substring(intoIndex + 4);

        var stop = FindTopLevelKeyword(rest, "FROM");
        if (stop < 0) stop = FindTopLevelKeyword(rest, "USING");
        if (stop < 0) stop = FindTopLevelKeyword(rest, "RETURNING");
        if (stop >= 0) rest = rest.Substring(0, stop);

        rest = rest.Trim().TrimEnd(';').Trim();
        if (rest.Length == 0) return [];

        var result = new List<string>();
        foreach (var part in SplitTopLevel(rest, ','))
        {
            var target = NormalizeStatement(part).Trim().TrimEnd(';').Trim();
            if (target.Length > 0) result.Add(target);
        }

        return result;
    }

    private static List<SourceStatement> LexStatements(string text)
    {
        var result = new List<SourceStatement>();
        var current = new StringBuilder();
        var inString = false;
        var inDoubleQuote = false;
        var inLineComment = false;
        var inBlockComment = false;

        void FlushCurrent(bool isComment)
        {
            var value = current.ToString().Trim();
            if (value.Length > 0) result.Add(new SourceStatement(value, isComment));
            current.Clear();
        }

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            var next = i + 1 < text.Length ? text[i + 1] : '\0';

            if (inLineComment)
            {
                if (c == '\n')
                {
                    inLineComment = false;
                    FlushCurrent(true);
                }
                else
                {
                    current.Append(c);
                }
                continue;
            }

            if (inBlockComment)
            {
                current.Append(c);
                if (c == '*' && next == '/')
                {
                    current.Append(next);
                    i++;
                    inBlockComment = false;
                    FlushCurrent(true);
                }
                continue;
            }

            if (inString)
            {
                current.Append(c);
                if (c == '\'')
                {
                    if (next == '\'')
                    {
                        current.Append(next);
                        i++;
                    }
                    else
                    {
                        inString = false;
                    }
                }
                continue;
            }

            if (inDoubleQuote)
            {
                current.Append(c);
                if (c == '"') inDoubleQuote = false;
                continue;
            }

            if (c == '-' && next == '-')
            {
                FlushCurrent(false);
                inLineComment = true;
                current.Append("--");
                i++;
                continue;
            }

            if (c == '/' && next == '*')
            {
                FlushCurrent(false);
                inBlockComment = true;
                current.Append("/*");
                i++;
                continue;
            }

            if (c == '\'')
            {
                inString = true;
                current.Append(c);
                continue;
            }

            if (c == '"')
            {
                inDoubleQuote = true;
                current.Append(c);
                continue;
            }

            if (c == ';')
            {
                current.Append(c);
                FlushCurrent(false);
                continue;
            }

            current.Append(c);
        }

        FlushCurrent(inLineComment || inBlockComment);
        return result;
    }

    private static List<string> SplitTopLevel(string text, char separator)
    {
        var result = new List<string>();
        var current = new StringBuilder();
        var depth = 0;
        var inString = false;
        var inDoubleQuote = false;

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];

            if (inString)
            {
                current.Append(c);
                if (c == '\'')
                {
                    if (i + 1 < text.Length && text[i + 1] == '\'')
                    {
                        current.Append(text[i + 1]);
                        i++;
                    }
                    else
                    {
                        inString = false;
                    }
                }
                continue;
            }

            if (inDoubleQuote)
            {
                current.Append(c);
                if (c == '"') inDoubleQuote = false;
                continue;
            }

            switch (c)
            {
                case '\'':
                    inString = true;
                    current.Append(c);
                    break;
                case '"':
                    inDoubleQuote = true;
                    current.Append(c);
                    break;
                case '(':
                    depth++;
                    current.Append(c);
                    break;
                case ')':
                    depth--;
                    current.Append(c);
                    break;
                default:
                    if (c == separator && depth == 0)
                    {
                        result.Add(current.ToString());
                        current.Clear();
                    }
                    else
                    {
                        current.Append(c);
                    }
                    break;
            }
        }

        result.Add(current.ToString());
        return result;
    }

    private static int FindTopLevelChar(string text, char target)
    {
        var depth = 0;
        var inString = false;
        var inDoubleQuote = false;

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];

            if (inString)
            {
                if (c == '\'')
                {
                    if (i + 1 < text.Length && text[i + 1] == '\'') i++;
                    else inString = false;
                }
                continue;
            }

            if (inDoubleQuote)
            {
                if (c == '"') inDoubleQuote = false;
                continue;
            }

            if (c == '\'') { inString = true; continue; }
            if (c == '"') { inDoubleQuote = true; continue; }
            if (c == target && depth == 0) return i;
            if (c == '(') depth++;
            else if (c == ')') depth--;
        }

        return -1;
    }

    private static int FindMatchingParen(string text, int openIndex)
    {
        var depth = 0;
        var inString = false;
        var inDoubleQuote = false;

        for (var i = openIndex; i < text.Length; i++)
        {
            var c = text[i];

            if (inString)
            {
                if (c == '\'')
                {
                    if (i + 1 < text.Length && text[i + 1] == '\'') i++;
                    else inString = false;
                }
                continue;
            }

            if (inDoubleQuote)
            {
                if (c == '"') inDoubleQuote = false;
                continue;
            }

            if (c == '\'') { inString = true; continue; }
            if (c == '"') { inDoubleQuote = true; continue; }

            if (c == '(') depth++;
            else if (c == ')')
            {
                depth--;
                if (depth == 0) return i;
            }
        }

        return -1;
    }

    private static int FindTopLevelKeyword(string text, string keyword)
    {
        var depth = 0;
        var inString = false;
        var inDoubleQuote = false;

        for (var i = 0; i <= text.Length - keyword.Length; i++)
        {
            var c = text[i];

            if (inString)
            {
                if (c == '\'')
                {
                    if (i + 1 < text.Length && text[i + 1] == '\'') i++;
                    else inString = false;
                }
                continue;
            }

            if (inDoubleQuote)
            {
                if (c == '"') inDoubleQuote = false;
                continue;
            }

            if (c == '\'') { inString = true; continue; }
            if (c == '"') { inDoubleQuote = true; continue; }
            if (c == '(') { depth++; continue; }
            if (c == ')') { depth--; continue; }
            if (depth != 0) continue;

            if (!text.AsSpan(i, keyword.Length).Equals(keyword, StringComparison.Ordinal))
                continue;

            var beforeOk = i == 0 || char.IsWhiteSpace(text[i - 1]);
            var afterIndex = i + keyword.Length;
            var afterOk = afterIndex == text.Length ||
                          char.IsWhiteSpace(text[afterIndex]) ||
                          text[afterIndex] == ';';

            if (beforeOk && afterOk) return i;
        }

        return -1;
    }

    private static string NormalizeStatement(string text)
    {
        var collapsed = CollapseWhitespace(text);
        var result = new StringBuilder();
        var inString = false;
        var inDoubleQuote = false;

        for (var i = 0; i < collapsed.Length; i++)
        {
            var c = collapsed[i];
            var next = i + 1 < collapsed.Length ? collapsed[i + 1] : '\0';

            if (inString)
            {
                result.Append(c);
                if (c == '\'')
                {
                    if (next == '\'')
                    {
                        result.Append(next);
                        i++;
                    }
                    else
                    {
                        inString = false;
                    }
                }
                continue;
            }

            if (inDoubleQuote)
            {
                result.Append(c);
                if (c == '"') inDoubleQuote = false;
                continue;
            }

            if (c == '\'')
            {
                inString = true;
                result.Append(c);
                continue;
            }

            if (c == '"')
            {
                inDoubleQuote = true;
                result.Append(c);
                continue;
            }

            if (c == ':' && next == '=')
            {
                if (result.Length > 0) result.Append(' ');
                result.Append(":=");
                result.Append(' ');
                i++;
                continue;
            }

            if (c == '|' && next == '|')
            {
                if (result.Length > 0) result.Append(' ');
                result.Append("||");
                result.Append(' ');
                i++;
                continue;
            }

            result.Append(c);
        }

        return CollapseWhitespace(result.ToString()).Trim();
    }

    private static string CollapseWhitespace(string text)
    {
        var result = new StringBuilder();
        var inString = false;
        var inDoubleQuote = false;
        var pendingSpace = false;

        foreach (var c in text)
        {
            if (c == '\'')
            {
                if (pendingSpace && result.Length > 0 && NeedsSpace(result[^1], c))
                    result.Append(' ');
                pendingSpace = false;
                result.Append(c);
                inString = !inString;
                continue;
            }

            if (c == '"')
            {
                if (pendingSpace && result.Length > 0 && NeedsSpace(result[^1], c))
                    result.Append(' ');
                pendingSpace = false;
                result.Append(c);
                inDoubleQuote = !inDoubleQuote;
                continue;
            }

            if (!inString && !inDoubleQuote && char.IsWhiteSpace(c))
            {
                pendingSpace = true;
                continue;
            }

            if (pendingSpace && result.Length > 0 && NeedsSpace(result[^1], c))
                result.Append(' ');
            pendingSpace = false;
            result.Append(c);
        }

        return result.ToString().Trim();
    }

    private static bool NeedsSpace(char previous, char current)
        => current is not (')' or ',' or ';' or '.') && previous is not ('(' or '.');

    private static string Tabs(int depth)
        => new('\t', Math.Max(0, depth));

    private sealed record SourceStatement(string Text, bool IsComment);

    private sealed record ControlFrame(string Type, int Base);

    private static List<string> ParseValues(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return [];

        var rawValues = input.Split(
            [',', '，', ';', '；', ' ', '\t', '\r', '\n'],
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var values = new List<string>(rawValues.Length);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var value in rawValues)
        {
            if (value.Length > 0 && seen.Add(value))
                values.Add(value);
        }

        return values;
    }

    private static List<NumberGroup> BuildGroups(List<string> values)
    {
        var numeric = new List<ParsedNumber>();
        var others = new List<string>();

        foreach (var value in values)
        {
            if (TryParseNumber(value, out var parsed))
                numeric.Add(parsed);
            else
                others.Add(value);
        }

        numeric.Sort((left, right) =>
        {
            var prefixCompare = StringComparer.OrdinalIgnoreCase.Compare(left.Prefix, right.Prefix);
            if (prefixCompare != 0) return prefixCompare;

            var exactPrefixCompare = StringComparer.Ordinal.Compare(left.Prefix, right.Prefix);
            if (exactPrefixCompare != 0) return exactPrefixCompare;

            return left.Number.CompareTo(right.Number);
        });

        var groups = new List<NumberGroup>();

        for (var i = 0; i < numeric.Count;)
        {
            var start = numeric[i];
            var end = start;
            var j = i + 1;

            while (j < numeric.Count)
            {
                var next = numeric[j];
                var samePrefix = string.Equals(start.Prefix, next.Prefix, StringComparison.Ordinal);
                var consecutive = next.Number == end.Number + 1;

                if (!samePrefix || !consecutive)
                    break;

                end = next;
                j++;
            }

            groups.Add(new NumberGroup(start.Value, end.Value, j - i > 1));
            i = j;
        }

        foreach (var value in others)
            groups.Add(new NumberGroup(value, value, false));

        return groups;
    }

    private static bool TryParseNumber(string value, out ParsedNumber parsed)
    {
        parsed = default;

        var match = TrailingNumberRegex.Match(value);
        if (!match.Success) return false;
        if (!long.TryParse(match.Groups[2].Value, out var number)) return false;

        parsed = new ParsedNumber(value, match.Groups[1].Value, number);
        return true;
    }

    private static string SqlLiteral(string value)
        => "'" + value.Replace("'", "''") + "'";

    private readonly record struct ParsedNumber(string Value, string Prefix, long Number);

    private readonly record struct NumberGroup(string Start, string End, bool IsRange);
}
