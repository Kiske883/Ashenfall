using System.Text.Json;
using Ashenfall.Domain;
using Ashenfall.Api.Catalog.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Ashenfall.Api.Characters;

public sealed class EquipmentSetConflictException(string code) : InvalidOperationException(code)
{ public string Code { get; }=code; }
public sealed class EquipmentReceiptRow
{
    public Guid CharacterId { get; set; }
    public Guid OperationId { get; set; }
    public string RequestHash { get; set; }="";
    public string Outcome { get; set; }="";
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>One shared-publication lock followed by one character lock, including receipt replay.</summary>
public sealed class EquipmentSetService(CharacterDbContext db)
{
    public static EquipmentSetOutcome ReplayReceipt(EquipmentSetRequest request,Guid characterId,EquipmentReceiptRow receipt)
    {
        var hash=EquipmentSetProtocol.Fingerprint(request);
        if(receipt.CharacterId!=characterId || receipt.OperationId!=request.OperationId || receipt.RequestHash!=hash)
            throw new EquipmentSetConflictException("operation_payload_conflict");
        var replay=JsonSerializer.Deserialize<EquipmentSetOutcome>(receipt.Outcome)??throw new InvalidOperationException("Invalid stored receipt.");
        EquipmentSetProtocol.ValidateOutcome(request,replay,characterId);return replay;
    }
    public async Task<EquipmentSetOutcome> ApplyAsync(string provider,string subject,EquipmentSetRequest request,CancellationToken ct=default)
    {
        EquipmentSetProtocol.Validate(request);
        request=request with { Equipment=Array.AsReadOnly(request.Equipment.ToArray()) };
        await using var tx=await CatalogPublicationSynchronization.BeginCommandAsync(db,ct);
        var outcome=await ApplyInTransactionAsync(provider,subject,request,ct);
        await tx.CommitAsync(ct);return outcome;
    }
    /// <summary>Caller owns the transaction and must roll it back on failure. No commit or secondary connection.</summary>
    public async Task<EquipmentSetOutcome> ApplyInTransactionAsync(string provider,string subject,EquipmentSetRequest request,CancellationToken ct=default)
    {
        string hash=EquipmentSetProtocol.Fingerprint(request);
        request=request with { Equipment=Array.AsReadOnly(request.Equipment.ToArray()) };
        if(db.Database.CurrentTransaction is null || db.Database.CurrentTransaction.GetDbTransaction().IsolationLevel!=System.Data.IsolationLevel.ReadCommitted)
            throw new InvalidOperationException("Equipment requires a caller-owned READ COMMITTED transaction.");
        await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout='8s'",ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock_shared({CatalogPublicationSynchronization.Namespace},{CatalogPublicationSynchronization.Resource})",ct);
        var account=await db.Accounts.AsNoTracking().SingleOrDefaultAsync(x=>x.IdentityProvider==provider && x.ProviderSubject==subject,ct)
            ?? throw new ArgumentException("Account not found.");
        var character=await db.Characters.FromSqlInterpolated($"SELECT * FROM player_characters WHERE account_id={account.Id} AND deleted_at IS NULL FOR UPDATE").SingleOrDefaultAsync(ct)
            ?? throw new ArgumentException("Character not found.");
        var receipt=await db.EquipmentReceipts.AsNoTracking().SingleOrDefaultAsync(x=>x.CharacterId==character.Id && x.OperationId==request.OperationId,ct);
        if(receipt is not null)
        {
            var replay=ReplayReceipt(request,character.Id,receipt);
            return replay;
        }
        if(character.RowRevision!=request.ExpectedRevision) throw new EquipmentSetConflictException("revision_conflict");
        var view=await ActiveCatalogReader.LoadAsync(db,ct);
        if(!view.IsV2 || view.Active.Release.Id!=request.CatalogReleaseId || view.Hash!=request.CatalogHash)
            throw new EquipmentSetConflictException("catalog_conflict");
        var owned=await db.OwnedItems.AsNoTracking().Where(x=>x.CharacterId==character.Id).ToListAsync(ct);
        var existing=await db.Equipment.Where(x=>x.CharacterId==character.Id).ToListAsync(ct);
        var bootstrap=SessionBootstrapFactory.Create(view,character,owned,existing,await Ashenfall.Api.Advanced.AdvancedPersistence.ItemsAsync(db,character.Id,ct));
        if(request.ContractVersion!=bootstrap.ContractVersion || request.RulesetVersion!=bootstrap.RulesetVersion) throw new EquipmentSetConflictException("ruleset_conflict");
        GameSession.ValidateEquipment(bootstrap,request.Equipment);
        var stats=GameSession.Calculate(bootstrap,request.Equipment);
        GameSession.Validate(bootstrap with { Equipment=request.Equipment,EffectiveStats=stats.Stats,Combat=stats.Combat },character.Id);
        var assignments=request.Equipment.OrderBy(x=>x.Slot,StringComparer.Ordinal).ToArray();
        bool changed=!existing.Select(x=>new SessionEquipment(x.SlotCode,x.OwnedItemId)).OrderBy(x=>x.Slot,StringComparer.Ordinal).SequenceEqual(assignments);
        if(changed)
        {
            // Remove the entire old set before inserts so immediate hand/unique guards see no invalid intermediate set.
            db.Equipment.RemoveRange(existing);await db.SaveChangesAsync(ct);
            db.Equipment.AddRange(assignments.Select(x=>new EquipmentRow { CharacterId=character.Id,SlotCode=x.Slot,OwnedItemId=x.OwnedItemId,EquippedAt=DateTimeOffset.UtcNow }));
            character.RowRevision=checked(character.RowRevision+1);character.UpdatedAt=DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(ct);
        }
        var outcome=new EquipmentSetOutcome(request.ContractVersion,character.Id,request.OperationId,hash,character.RowRevision,request.CatalogReleaseId,request.CatalogHash,changed,Array.AsReadOnly(assignments));
        db.EquipmentReceipts.Add(new() { CharacterId=character.Id,OperationId=request.OperationId,RequestHash=hash,Outcome=JsonSerializer.Serialize(outcome),CreatedAt=DateTimeOffset.UtcNow });
        await db.SaveChangesAsync(ct);return outcome;
    }
}
