using System.Data.Common;
using System.Net;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace Ashenfall.Api.Safety;

/// <summary>Explicit, isolated verification mode. Never enabled by normal gameplay configuration.</summary>
public sealed record ReadOnlyAcceptance(string ConnectionString, string ApplicationName,string? EvidencePath=null)
{
    readonly object evidenceLock=new();
    public const string Failure = "Read-only acceptance database safety verification failed.";
    public override string ToString() => "ReadOnlyAcceptance (isolated configuration)";
    public static ReadOnlyAcceptance? Configure(IConfiguration config, bool development)
    {
        var enabled = config["ASHENFALL_READ_ONLY_ACCEPTANCE"];
        if (enabled is null or "0") return null;
        if (enabled != "1" || !development || config["ASHENFALL_CHARACTERS_ENABLED"] != "1" ||
            (config["urls"] ?? config["ASPNETCORE_URLS"]) != "http://127.0.0.1:5093" ||
            config.GetSection("Kestrel:Endpoints").GetChildren().Any() ||
            !Guid.TryParseExact(config["ASHENFALL_READ_ONLY_ACCEPTANCE_RUN_ID"], "N", out var run) || run == Guid.Empty)
            throw new InvalidOperationException(Failure);
        NpgsqlConnectionStringBuilder db;
        try { db = new(config["ASHENFALL_DB_CONNECTION"]); }
        catch { throw new InvalidOperationException(Failure); }
        var permitted = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "Host", "Port", "Database", "Username", "Options", "Pooling", "Timeout", "Command Timeout",
            "Application Name", "No Reset On Close", "Multiplexing"
        };
        if (db.Keys.Cast<string>().Any(key => !permitted.Contains(key))) throw new InvalidOperationException(Failure);
        if (db.Host is not ("localhost" or "127.0.0.1" or "::1") || db.Port != 5432 ||
            db.Database != "ashenfall_09b3_test" || db.Username != "ashenfall_app" ||
            !string.IsNullOrEmpty(db.Password) || !string.IsNullOrEmpty(db.Passfile) ||
            db.Multiplexing || db.NoResetOnClose ||
            (!string.IsNullOrEmpty(db.Options) && db.Options != "-c default_transaction_read_only=on"))
            throw new InvalidOperationException(Failure);
        var name = "c3c-readonly-" + run.ToString("N");
        db.Options = "-c default_transaction_read_only=on";
        // Disable pooling here; hooks also verify every logical open and transaction, never a cached observation.
        db.Pooling = false; db.Timeout = 5; db.CommandTimeout = 10; db.ApplicationName = name;
        return new(db.ConnectionString, name,AcceptanceProbeEvidence.ValidatePath(config["ASHENFALL_READ_ONLY_ACCEPTANCE_EVIDENCE"]));
    }

    public static bool AllowsRequest(string method) => method is "GET" or "HEAD";
    public static async Task InvokeAsync(HttpContext context,RequestDelegate next)
    {
        if(!AllowsRequest(context.Request.Method)){context.Response.StatusCode=StatusCodes.Status405MethodNotAllowed;return;}
        try {await next(context);}
        catch
        {
            // Do not let Development exception pages reflect request headers or provider details in this mode.
            if(context.Response.HasStarted || context.RequestAborted.IsCancellationRequested){context.Abort();return;}
            context.Response.Clear();context.Response.StatusCode=StatusCodes.Status503ServiceUnavailable;
            context.Response.ContentType="text/plain";await context.Response.WriteAsync("Read-only acceptance service unavailable.");
        }
    }

    public sealed record Observation(string Database, string User, string SessionUser, string Address,
        int Port, int ServerVersion, string Cluster, string Application, bool DefaultReadOnly,
        bool TransactionReadOnly, bool UnsafeRole, string Isolation, int BackendPid);

    public void Validate(Observation value, bool transaction)
    {
        if (value.Database != "ashenfall_09b3_test" || value.User != "ashenfall_app" ||
            value.SessionUser != "ashenfall_app" || !IPAddress.TryParse(value.Address, out var address) ||
            !IPAddress.IsLoopback(address) || value.Port != 5432 || value.ServerVersion is < 180000 or >= 190000 ||
            value.Cluster != "7708337984335018212" || value.Application != ApplicationName ||
            !value.DefaultReadOnly || !value.TransactionReadOnly || value.UnsafeRole || value.BackendPid <= 0 ||
            (transaction && value.Isolation != "repeatable read"))
            throw new InvalidOperationException(Failure);
    }

    public async Task VerifyAsync(DbConnection connection, DbTransaction? transaction, ILogger logger, CancellationToken ct)
    {
        try
        {
            using var bound = CancellationTokenSource.CreateLinkedTokenSource(ct);
            bound.CancelAfter(TimeSpan.FromSeconds(5));
            await using var command = connection.CreateCommand();
            command.Transaction = transaction; command.CommandTimeout = 5;
            command.CommandText = """
                SELECT current_database(),current_user,session_user,host(inet_server_addr()),inet_server_port(),
                  current_setting('server_version_num')::integer,(SELECT system_identifier::text FROM pg_control_system()),
                  current_setting('application_name'),current_setting('default_transaction_read_only')='on',
                  current_setting('transaction_read_only')='on',
                  (SELECT rolsuper OR rolcreatedb OR rolcreaterole OR rolreplication OR rolbypassrls
                    OR EXISTS(SELECT 1 FROM pg_auth_members m WHERE m.member=r.oid)
                    FROM pg_roles r WHERE rolname=current_user),
                  current_setting('transaction_isolation'),pg_backend_pid()
                """;
            await using var row = await command.ExecuteReaderAsync(bound.Token);
            if (!await row.ReadAsync(bound.Token) || Enumerable.Range(0, 13).Any(row.IsDBNull))
                throw new InvalidOperationException(Failure);
            var observation = new Observation(row.GetString(0), row.GetString(1), row.GetString(2), row.GetString(3),
                row.GetInt32(4), row.GetInt32(5), row.GetString(6), row.GetString(7), row.GetBoolean(8),
                row.GetBoolean(9), row.GetBoolean(10), row.GetString(11), row.GetInt32(12));
            Validate(observation, transaction is not null);
            lock(evidenceLock)AcceptanceProbeEvidence.Append(EvidencePath,observation,transaction is not null);
            // Fixed safe fields only. Never log provider exception text, connection strings, SQL or headers.
            logger.LogInformation("Read-only acceptance verified: process {ProcessId}, backend {BackendPid}, run {Run}, transaction {InTransaction}, database {Database}, role {Role}, cluster {Cluster}, read-only {ReadOnly}, default read-only {DefaultReadOnly}, isolation {Isolation}",
                Environment.ProcessId, observation.BackendPid, ApplicationName, transaction is not null, observation.Database, observation.User,
                observation.Cluster, observation.TransactionReadOnly, observation.DefaultReadOnly, observation.Isolation);
        }
        catch
        {
            // Fail before application queries and evict this physical connection; no fallback or retry here.
            try { await connection.CloseAsync(); } catch { /* Preserve the sanitized safety failure. */ }
            throw new InvalidOperationException(Failure);
        }
    }
}

public sealed class AcceptanceConnectionGuard(ReadOnlyAcceptance mode, ILogger<AcceptanceConnectionGuard> logger) : DbConnectionInterceptor
{
    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
        => mode.VerifyAsync(connection, null, logger, CancellationToken.None).GetAwaiter().GetResult();
    public override Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken ct = default)
        => mode.VerifyAsync(connection, null, logger, ct);
}

public sealed class AcceptanceTransactionGuard(ReadOnlyAcceptance mode, ILogger<AcceptanceTransactionGuard> logger) : DbTransactionInterceptor
{
    public override DbTransaction TransactionStarted(DbConnection connection, TransactionEndEventData eventData, DbTransaction result)
    {
        mode.VerifyAsync(connection, result, logger, CancellationToken.None).GetAwaiter().GetResult(); return result;
    }
    public override async ValueTask<DbTransaction> TransactionStartedAsync(DbConnection connection, TransactionEndEventData eventData,
        DbTransaction result, CancellationToken ct = default)
    {
        await mode.VerifyAsync(connection, result, logger, ct); return result;
    }
}
