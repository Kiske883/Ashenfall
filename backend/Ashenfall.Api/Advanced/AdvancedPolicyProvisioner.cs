using System.Data;
using Ashenfall.Api.Characters;
using Ashenfall.Api.Catalog.Services;
using Ashenfall.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Ashenfall.Api.Advanced;

public sealed record AdvancedPolicyPublication(Guid Id,string Version,string Hash,bool NoOp);

/// <summary>Explicit administrative entry point only; not registered with API routes/startup.
/// Future execution needs separate authorization. Never hashes PostgreSQL's JSONB text.</summary>
public static class AdvancedPolicyProvisioner
{
    public static AdvancedPolicyPublication Validate(Guid id,string json,string catalogHash,AdvancedCatalogData catalog,IEnumerable<string> enemies)
    {
        if(id==Guid.Empty)throw new ArgumentException("Non-empty policy ID required.");
        var policy=AdvancedCodec.Read<AdvancedGameplayPolicy>(json);
        AdvancedGameplay.ValidateCatalog(policy,catalogHash,catalog,enemies);
        return new(id,policy.Version,AdvancedCodec.Hash(policy),false);
    }

    public static async Task<AdvancedPolicyPublication> PublishAsync(CharacterDbContext db,Guid id,string reviewedJson,CancellationToken ct=default)
    {
        if(db.Database.CurrentTransaction is not null)throw new InvalidOperationException("Provisioner owns its transaction.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted,ct);
        var result=await PublishInTransactionAsync(db,id,reviewedJson,ct);
        await tx.CommitAsync(ct);return result;
    }
    /// <summary>Same provisioning path with caller-owned rollback/commit, never a nested transaction.</summary>
    public static async Task<AdvancedPolicyPublication> PublishInTransactionAsync(CharacterDbContext db,Guid id,string reviewedJson,CancellationToken ct=default)
    {
        var tx=db.Database.CurrentTransaction??throw new InvalidOperationException("Caller transaction required.");
        if(tx.GetDbTransaction().IsolationLevel!=IsolationLevel.ReadCommitted)throw new InvalidOperationException("Policy provisioning requires READ COMMITTED.");
        await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout='8s'; SET LOCAL statement_timeout='30s'",ct);
        await using(var check=db.Database.GetDbConnection().CreateCommand()) {
            check.Transaction=tx.GetDbTransaction();check.CommandTimeout=5;
            check.CommandText="SELECT current_database()='ashenfall_09b3_test' AND current_user='postgres' AND session_user='postgres' AND inet_server_addr() IN ('127.0.0.1'::inet,'::1'::inet) AND inet_server_port()=5432 AND current_setting('server_version_num')::integer BETWEEN 180000 AND 189999 AND (SELECT system_identifier::text FROM pg_control_system())='7708337984335018212'";
            if(await check.ExecuteScalarAsync(ct) is not true)throw new InvalidOperationException("Policy provisioning target mismatch.");
        }
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({CatalogPublicationSynchronization.Namespace},{CatalogPublicationSynchronization.Resource})",ct);
        // The exclusive publication lock pins definitions while the persisted draft is validated.
        var view=await ActiveCatalogReader.LoadAsync(db,ct);
        if(!view.IsV3)throw new InvalidOperationException("V3 policy catalog required.");
        var catalog=AdvancedPersistence.Catalog(view);var enemies=view.Active.Enemies.Select(e=>e.Code).ToArray();
        var result=Validate(id,reviewedJson,view.Hash,catalog,enemies);
        // Every publication outcome, including exact replay, requires the runtime privilege boundary.
        await using(var grants=db.Database.GetDbConnection().CreateCommand()){
            grants.Transaction=tx.GetDbTransaction();grants.CommandText="SELECT has_table_privilege('ashenfall_app','public.advanced_gameplay_policies','SELECT') AND NOT has_table_privilege('ashenfall_app','public.advanced_gameplay_policies','INSERT,UPDATE,DELETE,TRUNCATE')";
            if(await grants.ExecuteScalarAsync(ct) is not true)throw new InvalidOperationException("Policy runtime privileges differ.");
        }
        var existing=await db.Set<AdvancedPolicyRow>().AsNoTracking().SingleOrDefaultAsync(p=>p.Id==id||p.Version==result.Version,ct);
        if(existing is not null){
            if(existing.Id!=id||!existing.Published||existing.Version!=result.Version||existing.Hash!=result.Hash||AdvancedCodec.Hash(AdvancedCodec.Read<AdvancedGameplayPolicy>(existing.Snapshot))!=result.Hash)
                throw new InvalidOperationException("Policy identity/version already exists with different content or draft state.");
            return result with{NoOp=true};
        }
        var typed=AdvancedCodec.Read<AdvancedGameplayPolicy>(reviewedJson);
        var row=new AdvancedPolicyRow{Id=id,Version=result.Version,Hash=result.Hash,Snapshot=AdvancedCodec.Write(typed),Published=false};
        db.Add(row);await db.SaveChangesAsync(ct);
        var stored=await db.Set<AdvancedPolicyRow>().AsNoTracking().SingleAsync(p=>p.Id==id,ct);
        var verified=Validate(id,stored.Snapshot,view.Hash,catalog,enemies);
        if(stored.Published||verified.Hash!=stored.Hash||verified.Version!=stored.Version)throw new InvalidOperationException("Persisted policy draft integrity differs.");
        row.Published=true;await db.SaveChangesAsync(ct);return result;
    }
}
