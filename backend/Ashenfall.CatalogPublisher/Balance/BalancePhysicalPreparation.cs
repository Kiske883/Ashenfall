using Ashenfall.Api.Catalog.Services;
using Ashenfall.Api.Characters;
using Ashenfall.Domain;

namespace Ashenfall.CatalogPublisher.Balance;

public sealed record BalanceModifierChange(string Action,Guid ItemDefinitionId,string StatCode,string ModifierKind,decimal Amount);
public sealed record V3DraftPreparation(Guid SourceReleaseId,string SourceHash,decimal MitigationK,
    IReadOnlyList<WeaponTiming> WeaponTimings,IReadOnlyList<BalanceModifierChange> Modifiers);
public sealed record BalanceStructuralDifference(string Action,string Target);
public sealed record BalanceCombatProjection(string Configuration,int Level,int MaxHealth,OffensiveProfile Offense,
    DefensiveProfile Defense,decimal TheoreticalDps);
public sealed record BalanceLegacyProjection(string Configuration,int Level,int MaxHealth,int Minimum,int Maximum,
    decimal CriticalChancePercent,decimal CriticalDamageBonusPercent,int Armor,int CycleMs,int ImpactMs);
public sealed record BalancePlanV3(string ActiveIntegrityFormat,string SourceIntegrityFormat,string TargetIntegrityFormat,
    int TargetRuleset,string CandidateSignature,V3DraftPreparation? Preparation,
    PhysicalGameplaySnapshot? ExpectedSnapshot,IReadOnlyList<BalanceCombatProjection> ExpectedProfiles,
    IReadOnlyList<BalanceStructuralDifference> StructuralDifferences,IReadOnlyList<string> Validation);

/// <summary>Finite draft-only structural operations, not an item editor or a publication mechanism.</summary>
public static class BalancePhysicalPreparation
{
    public static V3DraftPreparation Normalize(V3DraftPreparation p)=>p with {
        WeaponTimings=p.WeaponTimings.OrderBy(x=>x.ItemDefinitionId).ToArray(),
        Modifiers=p.Modifiers.OrderBy(x=>x.ItemDefinitionId).ThenBy(x=>x.StatCode,StringComparer.Ordinal).ThenBy(x=>x.ModifierKind,StringComparer.Ordinal).ToArray() };
    public static void Apply(BalanceCatalog draft,V3DraftPreparation input)
    {
        if(input.SourceReleaseId!=draft.Catalog.Release.Id || input.SourceHash!=draft.Hash)
            throw new ArgumentException("Preparation source identity/hash mismatch.");
        if(draft.IntegrityFormat is not (CombatCatalogHashV2.Format or CombatCatalogHashV3.Format))
            throw new ArgumentException("Structural preparation requires complete versioned V2/V3 combat inputs.");
        if(input.Modifiers.GroupBy(x=>(x.ItemDefinitionId,x.StatCode,x.ModifierKind)).Any(x=>x.Count()!=1))
            throw new ArgumentException("Duplicate/ambiguous structural modifier operation.");
        foreach(var change in input.Modifiers)
        {
            var item=draft.Catalog.Items.SingleOrDefault(x=>x.Id==change.ItemDefinitionId)??throw new ArgumentException("Unknown structural item identity.");
            if((change.StatCode is not ("min_damage" or "max_damage" or "max_health" or "fixed_damage" or "armor") && !(change.StatCode=="attack_speed" && change.Action=="remove")) ||
                change.ModifierKind is not ("flat" or "percent") || change.Amount is < -100000 or >100000 || decimal.Round(change.Amount,4)!=change.Amount)
                throw new ArgumentException("Unsupported structural modifier.");
            if(item.Category is not ("weapon" or "armor")) throw new ArgumentException("Structural modifiers require equipment.");
            var existing=draft.Modifiers.SingleOrDefault(x=>x.ItemId==item.Id && x.StatCode==change.StatCode && x.ModifierKind==change.ModifierKind);
            if(change.Action=="add" && existing is null) draft.Modifiers.Add(new(item.Id,change.StatCode,change.ModifierKind,change.Amount));
            else if(change.Action=="remove" && existing is not null && existing.Amount==change.Amount) draft.Modifiers.Remove(existing);
            else throw new ArgumentException("Structural operation requires an absent add or an exact existing removal.");
        }
        draft.Physical=new(new(2,input.MitigationK),input.WeaponTimings.ToArray());
        draft.IntegrityFormat=CombatCatalogHashV3.Format;draft.Physical.Validate(draft.Catalog);
    }
    public static IReadOnlyList<object> Requirements(BalanceCatalog c)=>c.Catalog.Items.Where(x=>x.Category is "weapon" or "armor")
        .Select(x=>(object)new { x.Id,x.Code,PreparationRequired=c.Physical is null || x.Category=="weapon" && !c.Physical.Weapons.Any(w=>w.ItemDefinitionId==x.Id),
            MissingModifierRows=(x.Category=="weapon"?new[]{"min_damage","max_damage"}:new[]{"armor"}).Where(stat=>!c.Modifiers.Any(m=>m.ItemId==x.Id && m.StatCode==stat && m.ModifierKind=="flat")).ToArray() }).ToArray();
    public static IReadOnlyList<BalanceStructuralDifference> StructuralDifferences(BalanceCatalog before,BalanceCatalog after)
    {
        var result=new List<BalanceStructuralDifference>();
        if(before.IntegrityFormat!=after.IntegrityFormat) result.Add(new("Changed","integrity-format:"+before.IntegrityFormat+"->"+after.IntegrityFormat));
        if(before.Physical is null && after.Physical is not null)result.Add(new("Added","catalog_combat_rules"));
        var old=before.Physical?.Weapons.Select(w=>before.Catalog.Items.Single(i=>i.Id==w.ItemDefinitionId).Code).ToHashSet()??[];
        var next=after.Physical?.Weapons.Select(w=>after.Catalog.Items.Single(i=>i.Id==w.ItemDefinitionId).Code).ToHashSet()??[];
        result.AddRange(next.Except(old).Order(StringComparer.Ordinal).Select(x=>new BalanceStructuralDifference("Added","item_combat_timing/"+x)));
        result.AddRange(old.Except(next).Order(StringComparer.Ordinal).Select(x=>new BalanceStructuralDifference("Removed","item_combat_timing/"+x)));
        return result;
    }
    public static SessionBootstrap Bootstrap(BalanceState state,BalanceCatalog c,Guid character)
    {
        var release=BalanceJson.Copy(c.Catalog.Release);release.Status="published";release.PublishedAt=DateTimeOffset.UnixEpoch;
        var view=new EffectiveCharacterCatalog(c.Catalog with { Release=release },state.Catalogs.SelectMany(x=>x.Catalog.Classes).ToArray(),
            state.Catalogs.SelectMany(x=>x.Catalog.Items).ToArray(),state.Catalogs.Select(x=>x.Catalog.Release).ToArray(),c.Combat,c.Levels,c.Modifiers,
            c.ClassLinks.Select(x=>(x.SourceId,x.TargetId)).ToArray(),c.ItemLinks.Select(x=>(x.SourceId,x.TargetId)).ToArray(),c.V2Digest(),c.Physical,c.Ruleset==2?c.Hash:null);
        return SessionBootstrapFactory.Create(view,state.Characters.Single(x=>x.Id==character && x.DeletedAt is null),
            state.OwnedItems.Where(x=>x.CharacterId==character).ToArray(),state.Equipment.Where(x=>x.CharacterId==character).ToArray());
    }
    public static PhysicalGameplaySnapshot Snapshot(BalanceState s,BalanceCatalog c,Guid id)=>PhysicalGameplaySnapshot.FromSession(Bootstrap(s,c,id));
    /// <summary>Read-only V2 comparison using the same shared session rules, never a persistence equipment command.</summary>
    public static IReadOnlyList<BalanceLegacyProjection> LegacyProfiles(BalanceState s,BalanceCatalog c,Guid id)
    {
        if(c.Ruleset!=1 || c.IntegrityFormat!=CombatCatalogHashV2.Format) return [];
        var b=Bootstrap(s,c,id);var cls=c.Catalog.Classes.Single(x=>x.Id==b.Class.Id);
        var result=new List<BalanceLegacyProjection>();
        void Add(string name,IReadOnlyList<SessionEquipment> equipment)
        {
            GameSession.ValidateEquipment(b,equipment);var value=GameSession.Calculate(b,equipment);
            result.Add(new(name,value.Stats.Level,value.Stats.MaxHealth,value.Combat.MinDamage,value.Combat.MaxDamage,
                value.Combat.CriticalChancePercent,value.Combat.CriticalDamageBonusPercent,value.Stats.Armor,cls.AttackCycleMs,cls.ImpactMs));
        }
        Add("unarmed",[]);
        foreach(var item in b.Items.OrderBy(x=>x.OwnedItemId))
        {
            var definition=b.Definitions.Single(x=>x.Id==item.EffectiveDefinitionId);
            if(definition.Category!="weapon" || definition.EquipSlot!="main_hand")continue;
            Add(definition.Code,[new("main_hand",item.OwnedItemId)]);
            if(definition.HandRequirement==1)foreach(var off in b.Items.OrderBy(x=>x.OwnedItemId))
            {
                var shield=b.Definitions.Single(x=>x.Id==off.EffectiveDefinitionId);
                if(shield.Category=="armor" && shield.EquipSlot=="off_hand")Add(definition.Code+" + "+shield.Code,[new("main_hand",item.OwnedItemId),new("off_hand",off.OwnedItemId)]);
            }
        }
        return result;
    }
    public static IReadOnlyList<BalanceCombatProjection> Profiles(BalanceState s,BalanceCatalog c,Guid id)
    {
        var b=Bootstrap(s,c,id);var results=new List<BalanceCombatProjection>();
        void Add(string label,IReadOnlyList<SessionEquipment> equipment)
        {
            GameSession.ValidateEquipment(b,equipment);var calculated=GameSession.Calculate(b,equipment);
            var v=SessionPhysicalCombat.Create(b with { Equipment=equipment,EffectiveStats=calculated.Stats,Combat=calculated.Combat });
            var offense=v.Offense!;
            results.Add(new(label,calculated.Stats.Level,calculated.Stats.MaxHealth,offense,v.Defense!,
                ((decimal)offense.Minimum+offense.Maximum)/2m*(1m+offense.CriticalChancePercent/100m*offense.CriticalDamageBonusPercent/100m)/(offense.Timing.CycleMs/1000m)));
        }
        Add("unarmed",[]);
        foreach(var item in b.Items.OrderBy(x=>x.OwnedItemId))
        {
            var d=b.Definitions.Single(x=>x.Id==item.EffectiveDefinitionId);if(d.Category!="weapon" || d.EquipSlot!="main_hand")continue;
            Add(d.Code,[new("main_hand",item.OwnedItemId)]);
            if(d.HandRequirement==1) foreach(var off in b.Items.OrderBy(x=>x.OwnedItemId))
            {
                var shield=b.Definitions.Single(x=>x.Id==off.EffectiveDefinitionId);
                if(shield.Category=="armor" && shield.EquipSlot=="off_hand") Add(d.Code+" + "+shield.Code,[new("main_hand",item.OwnedItemId),new("off_hand",off.OwnedItemId)]);
            }
        }
        return results;
    }
}
