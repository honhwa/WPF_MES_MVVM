using System.Data;
using System.Globalization;
using System.Text;
using Oracle.ManagedDataAccess.Client;
using WPF_MES.Module.SAJET.Models;

namespace WPF_MES.Module.SAJET.Services;

/// <summary>
/// 单个存储过程测试服务。
/// 复用 SAJET.json 连接配置，参数元数据来自 ALL_ARGUMENTS。
/// </summary>
internal static class ProcedureTestService
{
    private sealed record ProcedureIdentifier(
        string Owner,
        string PackageName,
        string ObjectName,
        string CallName);

    /// <summary>
    /// 读取存储过程参数。支持 OWNER.NAME 和 OWNER.PACKAGE.NAME。
    /// </summary>
    public static List<ProcedureTestParamItem> LoadParameters(string procedureName)
    {
        var identifier = ParseProcedureName(procedureName);

        var sql = new StringBuilder(@"
            SELECT ARGUMENT_NAME, IN_OUT, DATA_TYPE, POSITION, OVERLOAD
            FROM ALL_ARGUMENTS
            WHERE OWNER = :owner
              AND OBJECT_NAME = :objectName
              AND ARGUMENT_NAME IS NOT NULL
              AND POSITION > 0");

        var parameters = new Dictionary<string, object>
        {
            { "owner", identifier.Owner },
            { "objectName", identifier.ObjectName },
        };

        if (identifier.PackageName.Length > 0)
        {
            sql.Append(" AND PACKAGE_NAME = :packageName");
            parameters["packageName"] = identifier.PackageName;
        }
        else
        {
            sql.Append(" AND PACKAGE_NAME IS NULL");
        }

        sql.Append(" ORDER BY OVERLOAD, POSITION");

        var table = OracleHelper.QueryDataTable(sql.ToString(), parameters);
        var result = new List<ProcedureTestParamItem>(table.Rows.Count);

        foreach (System.Data.DataRow row in table.Rows)
        {
            var name = OracleHelper.GetStr(row, "ARGUMENT_NAME").Trim().ToUpperInvariant();
            var direction = NormalizeDirection(OracleHelper.GetStr(row, "IN_OUT"));
            if (name.Length == 0 || direction.Length == 0) continue;

            var dataType = OracleHelper.GetStr(row, "DATA_TYPE").Trim();
            var positionText = OracleHelper.GetStr(row, "POSITION");
            var overload = OracleHelper.GetStr(row, "OVERLOAD").Trim();

            int.TryParse(positionText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var position);

            result.Add(new ProcedureTestParamItem(name, direction, dataType, position, overload));
        }

        return result;
    }

    /// <summary>
    /// 执行单个存储过程，并返回输出参数。
    /// </summary>
    public static ProcedureExecutionResult Execute(
        string procedureName,
        IEnumerable<ProcedureTestParamItem> parameters)
    {
        var log = new StringBuilder();
        var identifier = ParseProcedureName(procedureName);
        var items = parameters.ToList();

        log.AppendLine($"[INFO] Procedure: {identifier.CallName}");
        log.AppendLine($"[INFO] Parameter count: {items.Count}");

        var placeholders = Enumerable.Range(0, items.Count).Select(i => $":p{i}").ToArray();
        var call = placeholders.Length == 0
            ? $"BEGIN {identifier.CallName}; END;"
            : $"BEGIN {identifier.CallName}({string.Join(", ", placeholders)}); END;";

        log.AppendLine($"[INFO] Call: {call}");

        using var conn = OracleHelper.GetConnection();
        using var cmd = new OracleCommand(call, conn)
        {
            BindByName = true,
        };

        var inputLog = new List<string>();

        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var oracleType = MapOracleType(item.DataType);
            var direction = item.Direction == "IN"
                ? ParameterDirection.Input
                : item.Direction == "OUT"
                    ? ParameterDirection.Output
                    : ParameterDirection.InputOutput;

            var size = NeedSize(oracleType) ? 4000 : 0;
            var parameter = size > 0
                ? new OracleParameter($"p{i}", oracleType, size)
                : new OracleParameter($"p{i}", oracleType);

            parameter.Direction = direction;

            if (direction is ParameterDirection.Input or ParameterDirection.InputOutput)
            {
                var text = item.InputValue ?? string.Empty;
                parameter.Value = ConvertInput(text, oracleType);

                if (size > 0 && text.Length > size)
                    parameter.Size = text.Length;

                inputLog.Add($"{item.Name}={(text.Length == 0 ? "(空)" : text)}");
            }

            cmd.Parameters.Add(parameter);
        }

        if (inputLog.Count > 0)
            log.AppendLine($"[INFO] IN: {string.Join(", ", inputLog)}");

        try
        {
            cmd.ExecuteNonQuery();
        }
        catch (Exception ex)
        {
            log.AppendLine($"[ERROR] Execute failed: {ex.Message}");
            return new ProcedureExecutionResult
            {
                Success = false,
                Log = log.ToString(),
                Status = "执行失败",
            };
        }

        var outputs = new Dictionary<string, string>();
        var outputLog = new List<string>();

        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            if (!item.IsOutput) continue;

            var value = cmd.Parameters[$"p{i}"].Value?.ToString()?.Trim() ?? string.Empty;
            outputs[item.Name] = value;
            outputLog.Add($"{item.Name}={(value.Length == 0 ? "(空)" : value)}");
        }

        if (outputLog.Count > 0)
            log.AppendLine($"[INFO] OUT: {string.Join(", ", outputLog)}");

        var status = outputs.TryGetValue("TRES", out var tres) && tres.Length > 0
            ? $"TRES: {tres}"
            : "执行完成";

        log.AppendLine($"[INFO] {status}");

        return new ProcedureExecutionResult
        {
            Success = true,
            Log = log.ToString(),
            Status = status,
            Outputs = outputs,
        };
    }

    private static ProcedureIdentifier ParseProcedureName(string procedureName)
    {
        var text = (procedureName ?? string.Empty).Trim();
        var parts = text.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (parts.Length == 2)
        {
            var owner = parts[0].ToUpperInvariant();
            var objectName = parts[1].ToUpperInvariant();
            return new ProcedureIdentifier(owner, string.Empty, objectName, $"{owner}.{objectName}");
        }

        if (parts.Length == 3)
        {
            var owner = parts[0].ToUpperInvariant();
            var packageName = parts[1].ToUpperInvariant();
            var objectName = parts[2].ToUpperInvariant();
            return new ProcedureIdentifier(owner, packageName, objectName, $"{owner}.{packageName}.{objectName}");
        }

        throw new FormatException("存储过程名格式应为 OWNER.NAME 或 OWNER.PACKAGE.NAME。");
    }

    private static string NormalizeDirection(string raw)
    {
        var value = (raw ?? string.Empty)
            .Trim()
            .ToUpperInvariant()
            .Replace(" ", string.Empty)
            .Replace("_", string.Empty);

        return value switch
        {
            "IN" => "IN",
            "OUT" => "OUT",
            "IN/OUT" => "IN/OUT",
            "INOUT" => "IN/OUT",
            _ => string.Empty,
        };
    }

    private static OracleDbType MapOracleType(string dataType)
    {
        var type = (dataType ?? string.Empty).Trim().ToUpperInvariant();

        return type switch
        {
            "NUMBER" or "NUMERIC" or "DECIMAL" or "FLOAT" or "DOUBLE PRECISION" => OracleDbType.Decimal,
            "INTEGER" or "INT" or "SMALLINT" => OracleDbType.Int32,
            "BINARY_INTEGER" or "PLS_INTEGER" => OracleDbType.Int32,
            "DATE" => OracleDbType.Date,
            "TIMESTAMP" or "TIMESTAMP WITH TIME ZONE" or "TIMESTAMP WITH LOCAL TIME ZONE" => OracleDbType.TimeStamp,
            _ => OracleDbType.Varchar2,
        };
    }

    private static bool NeedSize(OracleDbType type)
        => type is OracleDbType.Varchar2 or OracleDbType.Char or OracleDbType.NChar or OracleDbType.NVarchar2;

    private static object ConvertInput(string value, OracleDbType type)
    {
        var text = value ?? string.Empty;
        if (text.Length == 0) return DBNull.Value;

        switch (type)
        {
            case OracleDbType.Decimal:
                if (decimal.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out var decimalValue))
                    return decimalValue;
                throw new FormatException($"参数值“{text}”不是有效数字。");

            case OracleDbType.Int32:
                if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var intValue))
                    return intValue;
                throw new FormatException($"参数值“{text}”不是有效整数。");

            case OracleDbType.Date:
                if (DateTime.TryParse(text, CultureInfo.CurrentCulture, DateTimeStyles.None, out var dateValue))
                    return dateValue;
                throw new FormatException($"参数值“{text}”不是有效日期。");

            case OracleDbType.TimeStamp:
                if (DateTime.TryParse(text, CultureInfo.CurrentCulture, DateTimeStyles.None, out var timestampValue))
                    return timestampValue;
                throw new FormatException($"参数值“{text}”不是有效时间戳。");

            default:
                return text;
        }
    }
}
