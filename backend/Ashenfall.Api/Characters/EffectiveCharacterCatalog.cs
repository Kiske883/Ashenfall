using Ashenfall.Api.Catalog.Domain;
using Ashenfall.Api.Catalog.Services;

namespace Ashenfall.Api.Characters;

/// <summary>One detached, transaction-pinned catalog view; shared by snapshot, commands and UI reads.</summary>
public sealed record EffectiveCharacterCatalog(CatalogSnapshot Active,
    IReadOnlyList<CharacterClass> Classes, IReadOnlyList<ItemDefinition> Items, IReadOnlyList<CatalogRelease> Releases,
    IReadOnlyCollection<CatalogCombatClassV2> Combat, IReadOnlyCollection<CatalogProgressionV2> Progression,
    IReadOnlyCollection<CatalogModifierV2> Modifiers, IReadOnlyCollection<(Guid SourceId, Guid TargetId)> ClassLinks,
    IReadOnlyCollection<(Guid SourceId, Guid TargetId)> ItemLinks, string? V2Hash, CatalogPhysicalContent? Physical=null,string? V3Hash=null)
{
    public bool IsV3=>Physical is not null && V3Hash is not null;
    public string HashFormat=>IsV3?CombatCatalogHashV3.Format:CombatCatalogHashV2.Format;
    public bool IsV2 => V2Hash is not null;
    public string Hash => V3Hash ?? V2Hash ?? Active.Release.ContentSha256 ?? throw new InvalidGameplaySnapshotException();
    public void Validate(bool allowHistorical=false)
    {
        if ((Active.Release.Status != CatalogStates.Published && !(allowHistorical&&Active.Release.Status==CatalogStates.Retired)) || Active.Release.PublishedAt is null ||
            (IsV2 && V2Hash != CombatCatalogHashV2.Compute(Active, Combat, Progression, Modifiers, ClassLinks, ItemLinks)))
            throw new InvalidGameplaySnapshotException();
        if((Physical is null)!=(V3Hash is null) || IsV3 && V3Hash!=CombatCatalogHashV3.Compute(Active,Combat,Progression,Modifiers,ClassLinks,ItemLinks,Physical!))
            throw new InvalidGameplaySnapshotException();
    }
    public CharacterClass ResolveClass(Guid historicalId)
    {
        var source = Classes.Single(x => x.Id == historicalId);
        return CatalogClassTransition.Resolve(source, Releases.Single(x => x.Id == source.CatalogReleaseId),
            Active.Release, Active.Classes, ClassLinks);
    }
    public ItemDefinition ResolveItem(Guid historicalId)
    {
        var direct = Active.Items.SingleOrDefault(x => x.Id == historicalId);
        if (direct is not null) return direct;
        var source = Items.SingleOrDefault(x => x.Id == historicalId) ?? throw new InvalidGameplaySnapshotException();
        var release = Releases.SingleOrDefault(x => x.Id == source.CatalogReleaseId);
        if (release is null || release.Status is not (CatalogStates.Published or CatalogStates.Retired) || release.Id == Active.Release.Id)
            throw new InvalidGameplaySnapshotException();
        var links = ItemLinks.Where(x => x.SourceId == historicalId).ToArray();
        if (links.Length != 1) throw new InvalidGameplaySnapshotException();
        var target = Active.Items.SingleOrDefault(x => x.Id == links[0].TargetId) ?? throw new InvalidGameplaySnapshotException();
        if (source.Code != target.Code || source.Category != target.Category || source.EquipSlot != target.EquipSlot ||
            source.HandRequirement != target.HandRequirement || source.Stackable != target.Stackable || source.MaxStack != target.MaxStack)
            throw new InvalidGameplaySnapshotException();
        return target;
    }
    public IReadOnlyList<LevelRuleRow> Rules(Guid effectiveClass) => Progression.Where(x => x.ClassId == effectiveClass)
        .OrderBy(x => x.Level).Select(x => new LevelRuleRow { ClassDefinitionId=x.ClassId,Level=x.Level,
            RequiredTotalXp=x.RequiredTotalXp,HealthBonus=x.HealthBonus,DamageBonus=x.DamageBonus,AttributePoints=x.AttributePoints }).ToArray();
    public IReadOnlyList<ItemModifierRow> ItemModifiers(Guid effectiveItem) => Modifiers.Where(x => x.ItemId == effectiveItem)
        .Select(x => new ItemModifierRow { ItemDefinitionId=x.ItemId,StatCode=x.StatCode,ModifierKind=x.ModifierKind,Amount=x.Amount }).ToArray();

    public (EffectiveCharacterStats Stats, EffectiveCombatStats? Combat) Calculate(CharacterRow character, IReadOnlyCollection<Guid> equippedIds)
    {
        try { return CalculateCore(character,equippedIds); }
        catch(Exception e) when(e is ArgumentException or InvalidOperationException or OverflowException)
        { throw new InvalidGameplaySnapshotException(); }
    }
    private (EffectiveCharacterStats Stats, EffectiveCombatStats? Combat) CalculateCore(CharacterRow character,IReadOnlyCollection<Guid> equippedIds)
    {
        Validate();
        if (character.Id == Guid.Empty || character.AccountId == Guid.Empty || character.RowRevision < 1 || character.DeletedAt is not null)
            throw new InvalidGameplaySnapshotException();
        var definition = ResolveClass(character.ClassDefinitionId);
        var rules = Rules(definition.Id);
        CharacterRules.ValidateAllocation(character.Experience,character.AllocatedStrength,character.AllocatedDexterity,character.AllocatedVitality,rules);
        var modifiers = equippedIds.SelectMany(x => ItemModifiers(ResolveItem(x).Id)).ToArray();
        var stats = CharacterRules.CalculateStats(definition.BaseMaxHealth,definition.FixedDamage,definition.BaseStrength??0,
            definition.BaseDexterity??0,definition.BaseVitality??0,definition.BaseArmor??0,character,rules,modifiers,rejectOutOfRange:true);
        if (stats.MaxHealth is < 1 or > GameplaySnapshotFactory.MaxHealth || stats.Damage is < 0 or > GameplaySnapshotFactory.MaxDamage)
            throw new InvalidGameplaySnapshotException();
        EffectiveCombatStats? fight = null;
        if (IsV2)
        {
            var combat = Combat.Single(x => x.ClassId == definition.Id);
            var level = Progression.Single(x => x.ClassId == definition.Id && x.Level == stats.Level);
            fight = CharacterRules.CalculateCombatStats(checked(combat.MinDamage+level.MinDamageBonus),checked(combat.MaxDamage+level.MaxDamageBonus),
                combat.CriticalChancePercent,combat.CriticalDamageBonusPercent,level.DamageBonus,level.CriticalChanceBonusPercent,
                level.CriticalDamageBonusPercent,modifiers);
            if (fight.MaxDamage*(1m+fight.CriticalDamageBonusPercent/100m)>int.MaxValue) throw new InvalidGameplaySnapshotException();
        }
        return (stats,fight);
    }
    public CharacterGameplaySnapshotV2 Snapshot(CharacterRow character,IReadOnlyCollection<Guid> equippedIds)
    {
        var (stats,combat)=Calculate(character,equippedIds);
        if(combat is null) throw new InvalidGameplaySnapshotException();
        return new(2,character.Id,character.RowRevision,character.ClassDefinitionId,Active.Release.Id,Active.Release.VersionKey,Hash,
            new(stats.Level,stats.MaxHealth,stats.Damage,combat.MinDamage,combat.MaxDamage,combat.CriticalChancePercent,combat.CriticalDamageBonusPercent));
    }
}
