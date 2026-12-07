using Ashenfall.Api.Catalog.Persistence;
using Ashenfall.Api.Catalog.Services;
using System.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ashenfall.Api.Characters;

/// <summary>Trusted account identity comes from the server boundary, never a request DTO.</summary>
public sealed class CharacterService
{
    private readonly CharacterDbContext db;
    // Keep existing construction/DI compatibility; all operation queries now use one context/transaction.
    public CharacterService(CharacterDbContext db,CatalogDbContext catalog) { this.db=db; _=catalog; }

    public Task<AccountRow?> FindAccountAsync(string provider, string subject, CancellationToken ct) =>
        db.Accounts.AsNoTracking().SingleOrDefaultAsync(x =>
            x.IdentityProvider == provider && x.ProviderSubject == subject, ct);

    public async Task<AccountRow> GetOrCreateAccountAsync(string provider, string subject, CancellationToken ct)
    {
        var existing = await db.Accounts.AsNoTracking().SingleOrDefaultAsync(x =>
            x.IdentityProvider == provider && x.ProviderSubject == subject, ct);
        if (existing is not null) return existing;
        var account = new AccountRow { Id = Guid.NewGuid(), IdentityProvider = provider,
            ProviderSubject = subject, CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow };
        db.Accounts.Add(account);
        try { await db.SaveChangesAsync(ct); return account; }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: "23505" })
        {
            db.Entry(account).State = EntityState.Detached;
            return await db.Accounts.AsNoTracking().SingleAsync(x =>
                x.IdentityProvider == provider && x.ProviderSubject == subject, ct);
        }
    }

    public async Task<CharacterRow?> GetActiveAsync(Guid accountId, CancellationToken ct) {
        var c=await db.Characters.AsNoTracking().SingleOrDefaultAsync(x => x.AccountId == accountId && x.DeletedAt == null, ct);
        if(c is not null)await Ashenfall.Api.Advanced.AdvancedPersistence.RequireCompatibleModeAsync(db,c.Id,ct);
        return c;
    }

    public async Task<CharacterRow> CreateAsync(Guid accountId, Guid classId, string name, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Character name is required.");
        name = name.Trim();
        if (name.Length is < 3 or > 32 || name.Any(char.IsControl))
            throw new ArgumentException("Character name must contain 3 to 32 visible characters.");
        await using var tx=await CatalogPublicationSynchronization.BeginCommandAsync(db,ct);
        var view=await ActiveCatalogReader.LoadAsync(db,ct);
        if (!view.Active.Classes.Any(x=>x.Id==classId))
            throw new ArgumentException("The class must belong to a published catalog release.");
        var character = new CharacterRow { Id = Guid.NewGuid(), AccountId = accountId,
            ClassDefinitionId = classId, CharacterName = name, CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow };
        db.Characters.Add(character);
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return character; }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: "23505" })
        {
            db.Entry(character).State = EntityState.Detached;
            throw new InvalidOperationException("This account already has an active character.");
        }
    }

    public async Task<CharacterRow> SaveAsync(Guid accountId, long expectedRevision,
        long experience, int strength, int dexterity, int vitality, CancellationToken ct)
    {
        if (experience < 0 || strength < 0 || dexterity < 0 || vitality < 0 || expectedRevision < 1)
            throw new ArgumentException("Persistent character values must be non-negative.");
        await using var tx=await CatalogPublicationSynchronization.BeginCommandAsync(db,ct);
        var current=await LockedCharacterAsync(accountId,expectedRevision,ct);
        if(experience<current.Experience) throw new ArgumentException("Experience cannot decrease.");
        var view=await ActiveCatalogReader.LoadAsync(db,ct);
        var rules=view.Rules(view.ResolveClass(current.ClassDefinitionId).Id);
        CharacterRules.ValidateAllocation(experience,strength,dexterity,vitality,rules);
        var proposed=new CharacterRow { Id=current.Id,AccountId=current.AccountId,ClassDefinitionId=current.ClassDefinitionId,
            Experience=experience,AllocatedStrength=strength,AllocatedDexterity=dexterity,AllocatedVitality=vitality,RowRevision=current.RowRevision };
        await ValidateEffectiveStateAsync(view,proposed,ct);
        current.Experience=experience;current.AllocatedStrength=strength;current.AllocatedDexterity=dexterity;current.AllocatedVitality=vitality;
        current.RowRevision++;current.UpdatedAt=DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return current;
    }

    public async Task SoftDeleteAsync(Guid accountId, long expectedRevision, CancellationToken ct)
    {
        int changed = await db.Characters.Where(x => x.AccountId == accountId &&
            x.DeletedAt == null && x.RowRevision == expectedRevision).ExecuteUpdateAsync(set => set
            .SetProperty(x => x.DeletedAt, DateTimeOffset.UtcNow)
            .SetProperty(x => x.RowRevision, expectedRevision + 1)
            .SetProperty(x => x.UpdatedAt, DateTimeOffset.UtcNow), ct);
        if (changed != 1) throw new DbUpdateConcurrencyException("Character revision is stale or character is absent.");
    }

    public async Task<IReadOnlyList<OwnedItemRow>> InventoryAsync(Guid accountId, CancellationToken ct)
    {
        var character = await GetActiveAsync(accountId, ct);
        return character is null ? [] : await db.OwnedItems.AsNoTracking()
            .Where(x => x.CharacterId == character.Id).ToListAsync(ct);
    }

    public async Task<EffectiveCharacterStats?> EffectiveStatsAsync(Guid accountId, CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead,ct);
        await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY",ct);
        var character=await GetActiveAsync(accountId,ct);
        if(character is null) { await tx.CommitAsync(ct);return null; }
        var view=await ActiveCatalogReader.LoadAsync(db,ct);
        var equipped=await (from gear in db.Equipment join item in db.OwnedItems on gear.OwnedItemId equals item.Id
            where gear.CharacterId==character.Id && item.CharacterId==character.Id select item.ItemDefinitionId).ToListAsync(ct);
        var result=view.Calculate(character,equipped).Stats;
        if(db.AdvancedEnabled) {
            var owned=await db.OwnedItems.AsNoTracking().Where(i=>i.CharacterId==character.Id).ToListAsync(ct);
            var gear=await db.Equipment.AsNoTracking().Where(e=>e.CharacterId==character.Id).ToListAsync(ct);
            var b=SessionBootstrapFactory.Create(view,character,owned,gear,await Ashenfall.Api.Advanced.AdvancedPersistence.ItemsAsync(db,character.Id,ct));
            var x=b.EffectiveStats;result=new(x.Level,x.MaxHealth,x.Damage,x.Strength,x.Dexterity,x.Vitality,x.Armor);
        }
        await tx.CommitAsync(ct);return result;
    }

    public async Task<CharacterInventoryView?> InventoryViewAsync(Guid accountId,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead,ct);
        await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY",ct);
        var character=await GetActiveAsync(accountId,ct);
        if(character is null) { await tx.CommitAsync(ct);return null; }
        var view=await ActiveCatalogReader.LoadAsync(db,ct);
        var owned=await db.OwnedItems.AsNoTracking().Where(x=>x.CharacterId==character.Id).ToListAsync(ct);
        var equipment=await db.Equipment.AsNoTracking().Where(x=>x.CharacterId==character.Id).ToListAsync(ct);
        var result=CharacterInventoryViewFactory.Create(view,character,owned,equipment);
        if(db.AdvancedEnabled){var b=SessionBootstrapFactory.Create(view,character,owned,equipment,await Ashenfall.Api.Advanced.AdvancedPersistence.ItemsAsync(db,character.Id,ct));var s=b.EffectiveStats;
            result=result with{EffectiveStats=new(s.Level,s.MaxHealth,s.Damage,s.Strength,s.Dexterity,s.Vitality,s.Armor),Items=result.Items.Where(i=>!b.Advanced!.Sockets.Any(x=>x.GemId==i.OwnedItemId)).Select(i=>i with{DisplayName=b.Advanced!.Instances.SingleOrDefault(s=>s.OwnedItemId==i.OwnedItemId)?.CustomName??i.DisplayName,
                Modifiers=Ashenfall.Domain.EquipmentGeneration.Modifiers(b,i.OwnedItemId).Select(m=>new ItemModifierView(m.StatCode,m.ModifierKind,m.Amount,true)).ToArray()}).ToArray()};
        }
        await tx.CommitAsync(ct);return result;
    }

    private async Task ValidateEffectiveStateAsync(EffectiveCharacterCatalog view,CharacterRow character,CancellationToken ct)
    {
        var ids=await (from gear in db.Equipment join item in db.OwnedItems on gear.OwnedItemId equals item.Id
            where gear.CharacterId==character.Id && item.CharacterId==character.Id select item.ItemDefinitionId).ToListAsync(ct);
        if(db.AdvancedEnabled){var owned=await db.OwnedItems.AsNoTracking().Where(i=>i.CharacterId==character.Id).ToListAsync(ct);var gear=await db.Equipment.AsNoTracking().Where(e=>e.CharacterId==character.Id).ToListAsync(ct);SessionBootstrapFactory.Create(view,character,owned,gear,await Ashenfall.Api.Advanced.AdvancedPersistence.ItemsAsync(db,character.Id,ct));}
        else view.Calculate(character,ids);
    }

    /// <summary>Trusted server-side grant only; never expose as a client inventory endpoint.</summary>
    public async Task<OwnedItemRow> GrantItemAsync(Guid characterId, Guid definitionId, int quantity, CancellationToken ct)
    {
        if (quantity < 1) throw new ArgumentOutOfRangeException(nameof(quantity));
        await using var tx=await CatalogPublicationSynchronization.BeginCommandAsync(db,ct);
        var character=await LockCharacterByIdAsync(characterId,ct);
        var view=await ActiveCatalogReader.LoadAsync(db,ct);
        var definition=view.Active.Items.SingleOrDefault(x=>x.Id==definitionId) ?? throw new ArgumentException("New grants require an active definition.");
        Ashenfall.Domain.StackRules.Validate(definition.Stackable,definition.MaxStack,quantity);
        await ValidateEffectiveStateAsync(view,character,ct);
        var item = new OwnedItemRow { Id = Guid.NewGuid(), CharacterId = characterId,
            ItemDefinitionId = definitionId, Quantity = quantity, CreatedAt = DateTimeOffset.UtcNow };
        db.OwnedItems.Add(item);
        character.RowRevision++;
        character.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return item;
    }

    /// <summary>Trusted inventory mutation with optimistic item revision.</summary>
    public async Task<OwnedItemRow> SetQuantityAsync(Guid characterId, Guid itemId,
        long expectedRevision, int quantity, CancellationToken ct)
    {
        await using var tx = await CatalogPublicationSynchronization.BeginCommandAsync(db,ct);
        var character = await LockCharacterByIdAsync(characterId, ct);
        if(db.AdvancedEnabled && await db.Set<Ashenfall.Api.Advanced.AdvancedSocketRow>().AnyAsync(s=>s.CharacterId==characterId&&(s.ItemId==itemId||s.GemId==itemId),ct))throw new ArgumentException("Extract gems before changing this item.");
        var item = await db.OwnedItems.SingleOrDefaultAsync(x =>
            x.Id == itemId && x.CharacterId == characterId, ct)
            ?? throw new ArgumentException("Owned item not found.");
        var view=await ActiveCatalogReader.LoadAsync(db,ct);
        if(db.AdvancedEnabled && await db.Set<Ashenfall.Api.Advanced.AdvancedItemRow>().AnyAsync(i=>i.ItemId==itemId,ct))throw new ArgumentException("Individual equipment quantities are not interchangeable stacks.");
        view.ResolveClass(character.ClassDefinitionId);
        CharacterCatalogCommands.Quantity(view,item,expectedRevision,quantity,await db.Equipment.AnyAsync(x=>x.OwnedItemId==itemId,ct));
        item.Quantity = quantity;
        item.RowRevision++;
        character.RowRevision++;
        character.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return item;
    }

    /// <summary>Remove an unequipped owned item; a stale item revision cannot remove it.</summary>
    public async Task DeleteItemAsync(Guid characterId, Guid itemId,
        long expectedRevision, CancellationToken ct)
    {
        await using var tx = await CatalogPublicationSynchronization.BeginCommandAsync(db,ct);
        var character = await LockCharacterByIdAsync(characterId, ct);
        if(db.AdvancedEnabled && await db.Set<Ashenfall.Api.Advanced.AdvancedSocketRow>().AnyAsync(s=>s.CharacterId==characterId&&(s.ItemId==itemId||s.GemId==itemId),ct))throw new ArgumentException("Extract gems before changing this item.");
        var item = await db.OwnedItems.SingleOrDefaultAsync(x =>
            x.Id == itemId && x.CharacterId == characterId, ct)
            ?? throw new ArgumentException("Owned item not found.");
        if (item.RowRevision != expectedRevision)
            throw new DbUpdateConcurrencyException("Owned item revision is stale.");
        if (await db.Equipment.AnyAsync(x => x.OwnedItemId == itemId, ct))
            throw new ArgumentException("Unequip the item before deleting it.");
        db.OwnedItems.Remove(item);
        character.RowRevision++;
        character.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<IReadOnlyList<EquipmentRow>> EquipmentAsync(Guid accountId, CancellationToken ct)
    {
        var character = await GetActiveAsync(accountId, ct);
        return character is null ? [] : await db.Equipment.AsNoTracking()
            .Where(x => x.CharacterId == character.Id).ToListAsync(ct);
    }

    public async Task EquipAsync(Guid accountId, Guid ownedId, string slot, long expectedRevision, CancellationToken ct)
    {
        await using var tx = await CatalogPublicationSynchronization.BeginCommandAsync(db,ct);
        var character = await LockedCharacterAsync(accountId, expectedRevision, ct);
        var item = await db.OwnedItems.SingleOrDefaultAsync(x => x.Id == ownedId && x.CharacterId == character.Id, ct)
            ?? throw new ArgumentException("Item is not owned by this character.");
        var view=await ActiveCatalogReader.LoadAsync(db,ct);
        var current=await db.Equipment.Where(x=>x.CharacterId==character.Id).ToListAsync(ct);
        var owned=await db.OwnedItems.AsNoTracking().Where(x=>x.CharacterId==character.Id).ToListAsync(ct);
        CharacterCatalogCommands.Equip(view,character,item,slot,expectedRevision,owned,current);
        if(db.AdvancedEnabled){var proposed=current.Where(e=>e.SlotCode!=slot).Append(new EquipmentRow{CharacterId=character.Id,SlotCode=slot,OwnedItemId=ownedId}).ToArray();SessionBootstrapFactory.Create(view,character,owned,proposed,await Ashenfall.Api.Advanced.AdvancedPersistence.ItemsAsync(db,character.Id,ct));}
        var previous = current.FirstOrDefault(x => x.SlotCode == slot);
        if (previous is not null)
        {
            previous.OwnedItemId = ownedId;
            previous.EquippedAt = DateTimeOffset.UtcNow;
        }
        else db.Equipment.Add(new EquipmentRow { CharacterId = character.Id, SlotCode = slot,
            OwnedItemId = ownedId, EquippedAt = DateTimeOffset.UtcNow });
        character.RowRevision++;
        character.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task UnequipAsync(Guid accountId, string slot, long expectedRevision, CancellationToken ct)
    {
        await using var tx = await CatalogPublicationSynchronization.BeginCommandAsync(db,ct);
        var character = await LockedCharacterAsync(accountId, expectedRevision, ct);
        var equipped = await db.Equipment.SingleOrDefaultAsync(x => x.CharacterId == character.Id && x.SlotCode == slot, ct)
            ?? throw new ArgumentException("The slot is empty.");
        var view=await ActiveCatalogReader.LoadAsync(db,ct);
        var remaining=await (from gear in db.Equipment join item in db.OwnedItems on gear.OwnedItemId equals item.Id
            where gear.CharacterId==character.Id && item.CharacterId==character.Id && gear.SlotCode!=slot select item.ItemDefinitionId).ToListAsync(ct);
        if(db.AdvancedEnabled){var owned=await db.OwnedItems.AsNoTracking().Where(i=>i.CharacterId==character.Id).ToListAsync(ct);var gear=await db.Equipment.AsNoTracking().Where(e=>e.CharacterId==character.Id&&e.SlotCode!=slot).ToListAsync(ct);SessionBootstrapFactory.Create(view,character,owned,gear,await Ashenfall.Api.Advanced.AdvancedPersistence.ItemsAsync(db,character.Id,ct));}
        else view.Calculate(character,remaining);
        db.Equipment.Remove(equipped);
        character.RowRevision++;
        character.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private async Task<CharacterRow> LockedCharacterAsync(Guid accountId, long expectedRevision, CancellationToken ct)
    {
        var character = await db.Characters.FromSqlInterpolated(
            $"SELECT * FROM player_characters WHERE account_id = {accountId} AND deleted_at IS NULL FOR UPDATE")
            .SingleOrDefaultAsync(ct);
        if (character is null) throw new DbUpdateConcurrencyException("Character is absent.");
        await Ashenfall.Api.Advanced.AdvancedPersistence.RequireCompatibleModeAsync(db,character.Id,ct);
        CharacterCatalogCommands.Revision(character.RowRevision,expectedRevision);
        return character;
    }

    private async Task<CharacterRow> LockCharacterByIdAsync(Guid characterId, CancellationToken ct)
    {
        var character = await db.Characters.FromSqlInterpolated(
            $"SELECT * FROM player_characters WHERE id = {characterId} AND deleted_at IS NULL FOR UPDATE")
            .SingleOrDefaultAsync(ct);
        if(character is null)throw new ArgumentException("Character is absent or deleted.");
        await Ashenfall.Api.Advanced.AdvancedPersistence.RequireCompatibleModeAsync(db,character.Id,ct);
        return character;
    }
}
