using System.Data;
using Ashenfall.Domain;
using Microsoft.EntityFrameworkCore;

namespace Ashenfall.Api.Characters;

public sealed class SessionCapabilityException() : InvalidOperationException("Session bootstrap requires a V2 catalog.");

public static class SessionBootstrapFactory
{
    public static SessionBootstrap Create(EffectiveCharacterCatalog view,CharacterRow character,
        IReadOnlyList<OwnedItemRow> owned,IReadOnlyList<EquipmentRow> equipment,AdvancedEquipmentState? advanced=null)
    {
        view.Validate();
        if(!view.IsV2) throw new SessionCapabilityException();
        // Reuse the complete ownership, inventory, mapping and calculated-state boundary.
        var inventory=CharacterInventoryViewFactory.Create(view,character,owned,equipment);
        var cls=view.ResolveClass(character.ClassDefinitionId);var combat=view.Combat.Single(x=>x.ClassId==cls.Id);
        var levels=view.Progression.Where(x=>x.ClassId==cls.Id).OrderBy(x=>x.Level).Select(x=>new SessionLevel(x.Level,
            x.RequiredTotalXp,x.HealthBonus,x.DamageBonus,x.AttributePoints,x.MinDamageBonus,x.MaxDamageBonus,
            x.CriticalChanceBonusPercent,x.CriticalDamageBonusPercent)).ToArray();
        var definitions=owned.Select(x=>view.ResolveItem(x.ItemDefinitionId)).DistinctBy(x=>x.Id).OrderBy(x=>x.Id).ToArray();
        var result=view.Calculate(character,equipment.Select(x=>owned.Single(i=>i.Id==x.OwnedItemId).ItemDefinitionId).ToArray());
        var stats=result.Stats;var fight=result.Combat!;
        var bootstrap=new SessionBootstrap(view.IsV3?2:1,view.IsV3?2:1,
            new(character.Id,character.CharacterName,character.ClassDefinitionId,cls.Id,character.RowRevision,CharacterRules.Input(character)),
            new(view.Active.Release.Id,view.Active.Release.VersionKey,view.Hash,view.HashFormat),
            new(cls.Id,cls.Code,cls.VisualKey,cls.BaseMaxHealth,cls.FixedDamage,cls.BaseStrength??0,cls.BaseDexterity??0,
                cls.BaseVitality??0,cls.BaseArmor??0,combat.MinDamage,combat.MaxDamage,combat.CriticalChancePercent,combat.CriticalDamageBonusPercent),
            levels,definitions.Select(d=>new SessionDefinition(d.Id,d.Code,d.DisplayName,d.Category,d.Rarity,d.Stackable,d.MaxStack,d.EquipSlot,d.HandRequirement,d.VisualKey)).ToArray(),
            definitions.SelectMany(d=>view.ItemModifiers(d.Id)).Where(m=>GameSession.SupportedStats.Contains(m.StatCode)).Select(CharacterRules.Input).ToArray(),
            character.ClassDefinitionId==cls.Id?[]:[new(character.ClassDefinitionId,cls.Id)],
            inventory.Items.Where(x=>x.HistoricalDefinitionId!=x.EffectiveDefinitionId).Select(x=>new DefinitionMapping(x.HistoricalDefinitionId,x.EffectiveDefinitionId)).Distinct().ToArray(),
            inventory.Items.Select(x=>new SessionItem(x.OwnedItemId,x.HistoricalDefinitionId,x.EffectiveDefinitionId,x.Quantity,x.ItemRevision)).ToArray(),
            equipment.Select(x=>new SessionEquipment(x.SlotCode,x.OwnedItemId)).ToArray(),
            new(stats.Level,stats.MaxHealth,stats.Damage,stats.Strength,stats.Dexterity,stats.Vitality,stats.Armor),
            new(fight.MinDamage,fight.MaxDamage,fight.CriticalChancePercent,fight.CriticalDamageBonusPercent),
            view.IsV3?new(view.Physical!.Rules,new(cls.AttackCycleMs,cls.ImpactMs),
                view.Physical.Weapons.Where(w=>definitions.Any(d=>d.Id==w.ItemDefinitionId)).ToArray(),
                view.Active.Enemies.Select(e=>new EnemyCombatDefinition(e.Id,e.Code,e.FixedDamage,e.BaseArmor??0)).ToArray()):null);
        if(advanced is not null) {
            bootstrap=bootstrap with{Advanced=advanced};var calculated=GameSession.Calculate(bootstrap,bootstrap.Equipment);
            bootstrap=bootstrap with{EffectiveStats=calculated.Stats,Combat=calculated.Combat};
        }
        // Check the projected inputs independently against the trusted server result before serialization.
        return GameSession.Initialize(bootstrap,character.Id).State;
    }
}

public sealed class CharacterSessionBootstrapReader(CharacterDbContext db)
{
    public async Task<SessionBootstrap?> ReadAsync(string provider,string subject,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead,ct);
        await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY",ct);
        var account=await db.Accounts.AsNoTracking().SingleOrDefaultAsync(x=>x.IdentityProvider==provider && x.ProviderSubject==subject,ct);
        if(account is null) { await tx.CommitAsync(ct);return null; }
        var character=await db.Characters.AsNoTracking().SingleOrDefaultAsync(x=>x.AccountId==account.Id && x.DeletedAt==null,ct);
        if(character is null) { await tx.CommitAsync(ct);return null; }
        var view=await ActiveCatalogReader.LoadAsync(db,ct);
        var owned=await db.OwnedItems.AsNoTracking().Where(x=>x.CharacterId==character.Id).ToListAsync(ct);
        var equipment=await db.Equipment.AsNoTracking().Where(x=>x.CharacterId==character.Id).ToListAsync(ct);
        var result=SessionBootstrapFactory.Create(view,character,owned,equipment,await Ashenfall.Api.Advanced.AdvancedPersistence.ItemsAsync(db,character.Id,ct));
        await tx.CommitAsync(ct);return result;
    }
}
