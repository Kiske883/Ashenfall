using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Npgsql;

namespace Ashenfall.CatalogPublisher.Balance;

/// <summary>Explicit read-only acceptance export. No backups, migrations, fixture creation or publications.</summary>
public static class BalanceAcceptanceEvidence
{
    public static readonly string[] PreservedTables=["catalog_releases","character_classes","enemy_definitions","item_definitions","class_level_rules",
        "item_stat_modifiers","catalog_v2_manifest","catalog_class_successors","catalog_item_successors","accounts","player_characters",
        "owned_items","character_equipment","equipment_operation_receipts"];
    static readonly string[] Extensions=["catalog_combat_rules","item_combat_timing","physical_combat_schema_review"];
    public static string FileDigest(string file) { using var stream=File.OpenRead(file);return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant(); }
    public static async Task<(string All,string Preserved,string Players)> FingerprintAsync(NpgsqlConnection c,NpgsqlTransaction tx,CancellationToken ct=default)
    {
        V2CatalogPublication.RequireIsolatedConnection(c.ConnectionString);
        var all=new StringBuilder();var preserved=new StringBuilder();var players=new StringBuilder();
        foreach(var name in PreservedTables.Concat(Extensions)) {
            await using var exists=new NpgsqlCommand("SELECT to_regclass(@n) IS NOT NULL",c,tx);exists.Parameters.AddWithValue("n","public."+name);
            string value="<absent>";
            if(await exists.ExecuteScalarAsync(ct) is true) {
                // Table identifiers come only from this compiled allow-list, never a user argument.
                await using var q=new NpgsqlCommand($"SELECT coalesce(string_agg(j::text,E'\\n' ORDER BY j::text),'') FROM (SELECT to_jsonb(t) j FROM public.{name} t) fingerprint_rows",c,tx);
                value=(string)(await q.ExecuteScalarAsync(ct))!;
            } else if(PreservedTables.Contains(name)) throw new InvalidOperationException("Acceptance baseline table missing.");
            all.Append(name).Append(':').Append(value).Append('\n');
            if(PreservedTables.Contains(name))preserved.Append(name).Append(':').Append(value).Append('\n');
            if(name is "accounts" or "player_characters" or "owned_items" or "character_equipment" or "equipment_operation_receipts") players.Append(name).Append(':').Append(value).Append('\n');
        }
        string Hash(StringBuilder s)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s.ToString()))).ToLowerInvariant();
        return (Hash(all),Hash(preserved),Hash(players));
    }
    public static void VerifyArchive(string path)
    {
        using var file=File.OpenRead(path);Span<byte> header=stackalloc byte[5];
        if(file.Read(header)!=5 || !header.SequenceEqual("PGDMP"u8))throw new ArgumentException("A PostgreSQL custom-format archive is required; additionally verify with pg_restore --list.");
    }
    static void PrivatePath(string path)
    {
        if(!Path.IsPathFullyQualified(path)) throw new ArgumentException("Private absolute path required.");
        if(File.Exists(path) && (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0) throw new ArgumentException("Linked evidence files are not supported.");
        for(var parent=new DirectoryInfo(Path.GetDirectoryName(Path.GetFullPath(path))!);parent is not null;parent=parent.Parent)
            if(parent.Exists && (parent.Attributes&FileAttributes.ReparsePoint)!=0) throw new ArgumentException("Linked evidence directories are not supported.");
        var directory=new DirectoryInfo(AppContext.BaseDirectory);
        while(directory is not null && !File.Exists(Path.Combine(directory.FullName,"project.godot")))directory=directory.Parent;
        // CLI may be built outside the repository by the PowerShell initializer: compare against its source root too.
        var root=directory?.FullName??RepositoryRoot;
        if(Path.GetFullPath(path).Equals(root,StringComparison.OrdinalIgnoreCase) || Path.GetFullPath(path).StartsWith(root.TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Acceptance evidence must stay outside the repository.");
    }
    // MSBuild-independent source location; a missing source tree fails closed when using relocated binaries.
    static string RepositoryRoot=>FindRoot();
    static string FindRoot([System.Runtime.CompilerServices.CallerFilePath]string source="")
    {
        var folder=new DirectoryInfo(Path.GetDirectoryName(source)!);
        while(folder is not null && !File.Exists(Path.Combine(folder.FullName,"project.godot")))folder=folder.Parent;
        return folder?.FullName??throw new InvalidOperationException("Cannot establish repository boundary for private evidence.");
    }
    public static async Task ExportAsync(string backup,string specification,string output,CancellationToken ct=default)
    {
        PrivatePath(backup);PrivatePath(specification);PrivatePath(output);
        if(!File.Exists(backup) || !File.Exists(specification) || File.Exists(output))throw new ArgumentException("Existing private backup/spec and a new output are required.");
        VerifyArchive(backup);
        var backupHash=FileDigest(backup);var specHash=FileDigest(specification);
        await using var c=new NpgsqlConnection(BalanceManagementService.LocalConnection);await c.OpenAsync(ct);
        await using var tx=await c.BeginTransactionAsync(IsolationLevel.RepeatableRead,ct);
        await using(var readOnly=new NpgsqlCommand("SET TRANSACTION READ ONLY",c,tx))await readOnly.ExecuteNonQueryAsync(ct);
        var state=await BalanceManagementService.LoadAsync(c,tx,ct);state.Active.Verify();
        var fingerprints=await FingerprintAsync(c,tx,ct);
        var result=new { Database="ashenfall_09b3_test",Cluster="7708337984335018212",BackupArchive=backup,BackupSha256=backupHash,
            ActiveRelease=state.Active.Catalog.Release.Id,ActiveHash=state.Active.Hash,DataFingerprint=fingerprints.All,
            PreservedFingerprint=fingerprints.Preserved,PlayerFingerprint=fingerprints.Players,PreparationFile=specification,PreparationSha256=specHash };
        using(var file=new FileStream(output,FileMode.CreateNew,FileAccess.Write))JsonSerializer.Serialize(file,result,BalanceJson.Options);
        await tx.CommitAsync(ct); // READ ONLY. Never a catalog/data commit.
    }
}
