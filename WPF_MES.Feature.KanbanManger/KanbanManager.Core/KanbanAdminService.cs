using System.Globalization;
using KanbanManager.Core.Models;
using Oracle.ManagedDataAccess.Client;

namespace KanbanManager.Core;

/// <summary>
/// 看板管理 API。MES 或其他系统可直接引用本 DLL 调用。
/// </summary>
public sealed class KanbanAdminService
{
    private readonly string _connectionString;
    private readonly int _onlineTimeoutSeconds;

    public KanbanAdminService(string connectionString, int onlineTimeoutSeconds = 30)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new ArgumentException("连接串不能为空", nameof(connectionString));

        _connectionString = connectionString;
        _onlineTimeoutSeconds = Math.Max(1, onlineTimeoutSeconds);
    }

    public KanbanAdminService(KanbanManagerOptions options)
        : this(options.ConnectionString, options.OnlineTimeoutSeconds)
    {
    }

    /// <summary>测试连接串是否能连接定义库。</summary>
    public static async Task TestConnectionAsync(
        string connectionString,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new ArgumentException("连接串不能为空", nameof(connectionString));

        using var connection = new OracleConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT 1 FROM DUAL";
        _ = await cmd.ExecuteScalarAsync(cancellationToken);
    }

    /// <summary>读取全部看板定义。</summary>
    public async Task<IReadOnlyList<KanbanBoardDto>> GetBoardsAsync(
        CancellationToken cancellationToken = default)
    {
        var result = new List<KanbanBoardDto>();
        using var conn = await OpenAsync(cancellationToken);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
SELECT ID, NAME, LINE, XAMLPATH, JSONPATH, PARAMETERS,
       NEEDUPDATE, ENABLED, DEFINITIONUPDATEDAT, UPDATEDBY, IP_LIST
  FROM KANBAN_BASE
 ORDER BY ID";

        using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            result.Add(ReadBoard(reader));

        return result;
    }

    /// <summary>按 ID 读取看板定义。</summary>
    public async Task<KanbanBoardDto?> GetBoardAsync(
        long id,
        CancellationToken cancellationToken = default)
    {
        using var conn = await OpenAsync(cancellationToken);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
SELECT ID, NAME, LINE, XAMLPATH, JSONPATH, PARAMETERS,
       NEEDUPDATE, ENABLED, DEFINITIONUPDATEDAT, UPDATEDBY, IP_LIST
  FROM KANBAN_BASE
 WHERE ID = :id";
        cmd.Parameters.Add(new OracleParameter("id", id));

        using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadBoard(reader) : null;
    }

    /// <summary>新增看板定义，返回新 ID。</summary>
    public async Task<long> CreateBoardAsync(
        KanbanBoardDto board,
        string updatedBy = "MANAGER",
        CancellationToken cancellationToken = default)
    {
        using var conn = await OpenAsync(cancellationToken);

        long id;
        using (var seq = conn.CreateCommand())
        {
            seq.CommandText = "SELECT SEQ_KANBAN_BASE.NEXTVAL FROM DUAL";
            id = Convert.ToInt64(await seq.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture);
        }

        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
INSERT INTO KANBAN_BASE
    (ID, NAME, LINE, XAMLPATH, JSONPATH, PARAMETERS, NEEDUPDATE,
     ENABLED, DEFINITIONUPDATEDAT, UPDATEDBY, IP_LIST)
VALUES
    (:id, :name, :line, :xaml, :json, :parameters, 'Y',
     :enabled, SYSTIMESTAMP, :updatedBy, :ipList)";
        Add(cmd, "id", id);
        Add(cmd, "name", board.Name);
        Add(cmd, "line", board.Line);
        Add(cmd, "xaml", board.XamlPath);
        Add(cmd, "json", board.JsonPath);
        Add(cmd, "parameters", board.Parameters);
        Add(cmd, "enabled", board.Enabled ? 1 : 0);
        Add(cmd, "updatedBy", updatedBy);
        Add(cmd, "ipList", string.IsNullOrWhiteSpace(board.IpList) ? "MANUAL" : board.IpList);

        await cmd.ExecuteNonQueryAsync(cancellationToken);
        return id;
    }

    /// <summary>更新看板定义，不改变 NEEDUPDATE。</summary>
    public async Task UpdateBoardAsync(
        KanbanBoardDto board,
        string updatedBy = "MANAGER",
        CancellationToken cancellationToken = default)
    {
        using var conn = await OpenAsync(cancellationToken);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
UPDATE KANBAN_BASE
   SET NAME = :name,
       LINE = :line,
       XAMLPATH = :xaml,
       JSONPATH = :json,
       PARAMETERS = :parameters,
       ENABLED = :enabled,
       DEFINITIONUPDATEDAT = SYSTIMESTAMP,
       UPDATEDBY = :updatedBy
 WHERE ID = :id";
        Add(cmd, "name", board.Name);
        Add(cmd, "line", board.Line);
        Add(cmd, "xaml", board.XamlPath);
        Add(cmd, "json", board.JsonPath);
        Add(cmd, "parameters", board.Parameters);
        Add(cmd, "enabled", board.Enabled ? 1 : 0);
        Add(cmd, "updatedBy", updatedBy);
        Add(cmd, "id", board.Id);

        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>删除看板定义及其心跳记录。</summary>
    public async Task DeleteBoardAsync(
        long id,
        CancellationToken cancellationToken = default)
    {
        using var conn = await OpenAsync(cancellationToken);

        using (var heart = conn.CreateCommand())
        {
            heart.CommandText = "DELETE FROM KANBAN_HEART WHERE BOARDID = :id";
            Add(heart, "id", id);
            await heart.ExecuteNonQueryAsync(cancellationToken);
        }

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM KANBAN_BASE WHERE ID = :id";
        Add(cmd, "id", id);
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>发布看板：设置 NEEDUPDATE='Y'，显示端会自动重载。</summary>
    public async Task PublishAsync(
        long id,
        string updatedBy = "MANAGER",
        CancellationToken cancellationToken = default)
        => await SetNeedUpdateAsync(id, "Y", updatedBy, cancellationToken);

    /// <summary>设置 NEEDUPDATE 状态：Y/N/P/S。</summary>
    public async Task SetNeedUpdateAsync(
        long id,
        string status,
        string updatedBy = "MANAGER",
        CancellationToken cancellationToken = default)
    {
        if (status is not ("Y" or "N" or "P" or "S"))
            throw new ArgumentException("状态必须是 Y/N/P/S", nameof(status));

        using var conn = await OpenAsync(cancellationToken);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
UPDATE KANBAN_BASE
   SET NEEDUPDATE = :status,
       DEFINITIONUPDATEDAT = SYSTIMESTAMP,
       UPDATEDBY = :updatedBy
 WHERE ID = :id";
        Add(cmd, "status", status);
        Add(cmd, "updatedBy", updatedBy);
        Add(cmd, "id", id);

        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>读取显示端心跳及在线状态。</summary>
    public async Task<IReadOnlyList<KanbanClientDto>> GetClientsAsync(
        CancellationToken cancellationToken = default)
    {
        var result = new List<KanbanClientDto>();
        using var conn = await OpenAsync(cancellationToken);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
SELECT CLIENTID, BOARDID, HOSTNAME, APPVERSION, LASTSEENAT,
       CASE WHEN LASTSEENAT >= SYSTIMESTAMP - NUMTODSINTERVAL(:seconds, 'SECOND')
            THEN 1 ELSE 0 END AS ONLINE
  FROM KANBAN_HEART
 ORDER BY LASTSEENAT DESC";
        Add(cmd, "seconds", _onlineTimeoutSeconds);

        using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add(new KanbanClientDto
            {
                ClientId = reader.GetInt64(0),
                BoardId = reader.GetInt64(1),
                HostName = reader.IsDBNull(2) ? null : reader.GetString(2),
                AppVersion = reader.IsDBNull(3) ? null : reader.GetString(3),
                LastSeenAt = reader.GetDateTime(4),
                Online = reader.GetDecimal(5) == 1
            });
        }

        return result;
    }

    private async Task<OracleConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = new OracleConnection(_connectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    private static void Add(OracleCommand command, string name, object? value)
    {
        var parameter = new OracleParameter(name, value is null ? DBNull.Value : value);
        command.Parameters.Add(parameter);
    }

    private static KanbanBoardDto ReadBoard(OracleDataReader reader) => new()
    {
        Id = Convert.ToInt64(reader.GetDecimal(0), CultureInfo.InvariantCulture),
        Name = reader.IsDBNull(1) ? "" : reader.GetString(1),
        Line = reader.IsDBNull(2) ? "" : reader.GetString(2),
        XamlPath = reader.IsDBNull(3) ? "" : reader.GetString(3),
        JsonPath = reader.IsDBNull(4) ? "" : reader.GetString(4),
        Parameters = reader.IsDBNull(5) ? null : reader.GetString(5),
        NeedUpdate = reader.IsDBNull(6) ? "N" : reader.GetString(6),
        Enabled = !reader.IsDBNull(7) && reader.GetDecimal(7) == 1,
        DefinitionUpdatedAt = reader.IsDBNull(8) ? DateTime.MinValue : reader.GetDateTime(8),
        UpdatedBy = reader.IsDBNull(9) ? null : reader.GetString(9),
        IpList = reader.IsDBNull(10) ? null : reader.GetString(10)
    };
}
