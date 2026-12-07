using System.Data;
using Microsoft.EntityFrameworkCore;
namespace Ashenfall.Api.Characters;

/// <summary>Reads one active catalog and character in a read-only repeatable view.</summary>
public sealed class GameplaySnapshotV2Reader(CharacterDbContext db)
{
    public async Task<(bool IsV2, CharacterGameplaySnapshotV2? Snapshot)> ReadAsync(string provider,string subject,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead,ct);
        await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY",ct);
        var view=await ActiveCatalogReader.LoadAsync(db,ct);
        if(view.IsV3) ActiveCatalogReader.RequireManifestCapability(view.HashFormat,1);
        if(!view.IsV2) { await tx.CommitAsync(ct);return(false,null); }
        var account=await db.Accounts.AsNoTracking().SingleOrDefaultAsync(x=>x.IdentityProvider==provider && x.ProviderSubject==subject,ct);
        if(account is null) { await tx.CommitAsync(ct);return(true,null); }
        var character=await db.Characters.AsNoTracking().SingleOrDefaultAsync(x=>x.AccountId==account.Id && x.DeletedAt==null,ct);
        if(character is null) { await tx.CommitAsync(ct);return(true,null); }
        var equipped=await (from e in db.Equipment join i in db.OwnedItems on e.OwnedItemId equals i.Id
            where e.CharacterId==character.Id && i.CharacterId==character.Id select i.ItemDefinitionId).ToListAsync(ct);
        var result=view.Snapshot(character,equipped);
        await tx.CommitAsync(ct);return(true,result);
    }
}
