namespace Ashenfall.Domain;

// Additive session protocol. No account identity, engine state, transport or persistence entities.
public sealed record SessionCharacter(Guid Id,string Name,Guid HistoricalClassId,Guid EffectiveClassId,
    long Revision,CharacterValues Values);
public sealed record SessionCatalog(Guid ReleaseId,string Version,string Hash,string HashFormat);
public sealed record SessionClass(Guid Id,string Code,string VisualKey,int BaseHealth,int FixedDamage,
    int Strength,int Dexterity,int Vitality,int Armor,int MinDamage,int MaxDamage,
    decimal CriticalChancePercent,decimal CriticalDamageBonusPercent);
public sealed record SessionLevel(int Level,long RequiredTotalXp,int HealthBonus,int DamageBonus,int AttributePoints,
    int MinDamageBonus,int MaxDamageBonus,decimal CriticalChanceBonusPercent,decimal CriticalDamageBonusPercent);
public sealed record SessionDefinition(Guid Id,string Code,string DisplayName,string Category,string Rarity,
    bool Stackable,int MaximumStack,string? EquipSlot,short? HandRequirement,string? VisualKey);
public sealed record SessionItem(Guid OwnedItemId,Guid HistoricalDefinitionId,Guid EffectiveDefinitionId,int Quantity,long ItemRevision);
public sealed record SessionEquipment(string Slot,Guid OwnedItemId);
public sealed record DefinitionMapping(Guid HistoricalId,Guid EffectiveId);
public sealed record SessionBootstrap(int ContractVersion,int RulesetVersion,SessionCharacter Character,
    SessionCatalog Catalog,SessionClass Class,IReadOnlyList<SessionLevel> Progression,
    IReadOnlyList<SessionDefinition> Definitions,IReadOnlyList<ItemModifier> Modifiers,
    IReadOnlyList<DefinitionMapping> ClassMappings,IReadOnlyList<DefinitionMapping> ItemMappings,
    IReadOnlyList<SessionItem> Items,IReadOnlyList<SessionEquipment> Equipment,
    EffectiveCharacterStats EffectiveStats,EffectiveCombatStats Combat);
public sealed record EquipmentIntent(Guid OwnedItemId,string? Slot);

public sealed class SessionCatalogChangedException() : InvalidOperationException("Catalog inputs changed. Reinitialize at an explicit safe encounter checkpoint.");

/// <summary>Immutable local publications, with a separately tracked persistent baseline.</summary>
public sealed class GameSession
{
    public const int ContractVersion=1, RulesetVersion=1;
    public const string HashFormat="ASHENFALL-CATALOG-CONTENT-V2";
    public static IReadOnlyList<string> Slots { get; }=Array.AsReadOnly(new[]{"head","chest","hands","legs","feet","main_hand","off_hand"});
    public static IReadOnlyList<string> SupportedStats { get; }=Array.AsReadOnly(new[]{"max_health","fixed_damage","strength","dexterity","vitality","armor","min_damage","max_damage","critical_chance","critical_multiplier"});
    private sealed record Publication(SessionBootstrap State,long Version);
    private Publication _current;
    private readonly object _mutationGate=new();
    public SessionBootstrap State=>Volatile.Read(ref _current).State;
    public long StateVersion=>Volatile.Read(ref _current).Version;
    private SessionBootstrap _confirmed;
    public SessionBootstrap Confirmed=>Volatile.Read(ref _confirmed);
    public long ConfirmedDatabaseRevision=>Confirmed.Character.Revision;
    public bool Dirty=>!State.Equipment.SequenceEqual(Confirmed.Equipment);
    private GameSession(SessionBootstrap state) { _current=new(state,1);_confirmed=state; }
    public static GameSession Initialize(SessionBootstrap bootstrap,Guid expectedCharacter)
    {
        var state=Freeze(bootstrap);Validate(state,expectedCharacter);return new(state);
    }
    private static IReadOnlyList<T> Copy<T>(IEnumerable<T> values)=>Array.AsReadOnly(values.ToArray());
    private static SessionBootstrap Freeze(SessionBootstrap b)=>b with {
        Progression=Copy(b.Progression),Definitions=Copy(b.Definitions.OrderBy(x=>x.Id)),
        Modifiers=Copy(b.Modifiers.OrderBy(x=>x.ItemDefinitionId).ThenBy(x=>x.StatCode).ThenBy(x=>x.ModifierKind)),
        ClassMappings=Copy(b.ClassMappings.OrderBy(x=>x.HistoricalId)),ItemMappings=Copy(b.ItemMappings.OrderBy(x=>x.HistoricalId)),
        Items=Copy(b.Items.OrderBy(x=>x.OwnedItemId)),Equipment=Copy(b.Equipment.OrderBy(x=>x.Slot)) };
    private static bool Text(string? value,int max)=>!string.IsNullOrWhiteSpace(value) && value.Length<=max && !value.Any(char.IsControl);
    private static void Require(bool valid) { if(!valid) throw new ArgumentException("Session bootstrap failed domain validation."); }
    private static void Mappings(IReadOnlyList<DefinitionMapping> actual,IEnumerable<DefinitionMapping> required)
    {
        Require(actual.All(x=>x.HistoricalId!=Guid.Empty && x.EffectiveId!=Guid.Empty && x.HistoricalId!=x.EffectiveId));
        Require(actual.Select(x=>x.HistoricalId).Distinct().Count()==actual.Count);
        Require(actual.OrderBy(x=>x.HistoricalId).SequenceEqual(required.Distinct().OrderBy(x=>x.HistoricalId)));
    }
    public static void Validate(SessionBootstrap b,Guid expectedCharacter)
    {
        Require(b.ContractVersion==ContractVersion && b.RulesetVersion==RulesetVersion);
        var c=b.Character;var cls=b.Class;var catalog=b.Catalog;
        Require(expectedCharacter!=Guid.Empty && c.Id==expectedCharacter && c.Revision>0 && Text(c.Name,32) && c.Name.Length>=3 &&
            c.HistoricalClassId!=Guid.Empty && c.EffectiveClassId!=Guid.Empty && cls.Id==c.EffectiveClassId &&
            catalog.ReleaseId!=Guid.Empty && Text(catalog.Version,64) && catalog.HashFormat==HashFormat && catalog.Hash is { Length:64 } &&
            catalog.Hash.All(x=>x is >= '0' and <= '9' or >= 'a' and <= 'f'));
        Require(Text(cls.Code,64) && Text(cls.VisualKey,100) && cls.BaseHealth>0 && cls.FixedDamage>=0 &&
            cls.Strength>=0 && cls.Dexterity>=0 && cls.Vitality>=0 && cls.Armor>=0);
        Mappings(b.ClassMappings,c.HistoricalClassId==cls.Id?Array.Empty<DefinitionMapping>():new[]{new DefinitionMapping(c.HistoricalClassId,cls.Id)});
        var rules=b.Progression.Select(x=>new ProgressionRule(cls.Id,x.Level,x.RequiredTotalXp,x.HealthBonus,x.DamageBonus,x.AttributePoints)).ToArray();
        CharacterRules.ValidateAllocation(c.Values.Experience,c.Values.AllocatedStrength,c.Values.AllocatedDexterity,c.Values.AllocatedVitality,rules);
        Require(b.Progression.All(x=>x.MinDamageBonus>=0 && x.MaxDamageBonus>=0 && x.CriticalChanceBonusPercent>=0 && x.CriticalDamageBonusPercent>=0));
        Require(b.Definitions.Select(x=>x.Id).Distinct().Count()==b.Definitions.Count && b.Items.Select(x=>x.OwnedItemId).Distinct().Count()==b.Items.Count);
        foreach(var d in b.Definitions)
            Require(d.Id!=Guid.Empty && Text(d.Code,64) && Text(d.DisplayName,100) && d.Category is "weapon" or "armor" or "consumable" or "quest" &&
                d.Rarity is "common" or "uncommon" or "rare" or "epic" or "legendary" && d.MaximumStack>=1 && (d.Stackable || d.MaximumStack==1) &&
                (d.EquipSlot is null || Slots.Contains(d.EquipSlot)) && (d.VisualKey is null || Text(d.VisualKey,100)) &&
                (d.Category=="weapon"?d.HandRequirement is 1 or 2 && d.EquipSlot is "main_hand" or "off_hand":d.HandRequirement is null) &&
                (d.HandRequirement!=2 || d.EquipSlot=="main_hand") && (d.Category!="armor" || d.EquipSlot is not null) &&
                (d.Category is not ("consumable" or "quest") || d.EquipSlot is null));
        foreach(var i in b.Items)
        {
            Require(i.OwnedItemId!=Guid.Empty && i.HistoricalDefinitionId!=Guid.Empty && i.ItemRevision>0);
            var d=b.Definitions.Single(x=>x.Id==i.EffectiveDefinitionId);
            StackRules.Validate(d.Stackable,d.MaximumStack,i.Quantity);
        }
        Require(b.Definitions.All(d=>b.Items.Any(i=>i.EffectiveDefinitionId==d.Id)));
        Mappings(b.ItemMappings,b.Items.Where(x=>x.HistoricalDefinitionId!=x.EffectiveDefinitionId).Select(x=>new DefinitionMapping(x.HistoricalDefinitionId,x.EffectiveDefinitionId)));
        Require(b.Modifiers.GroupBy(x=>(x.ItemDefinitionId,x.StatCode,x.ModifierKind)).All(x=>x.Count()==1));
        Require(b.Modifiers.All(x=>b.Definitions.Any(d=>d.Id==x.ItemDefinitionId) && SupportedStats.Contains(x.StatCode) &&
            x.ModifierKind is "flat" or "percent" && x.Amount is >= -100000 and <= 100000 &&
            (x.StatCode is not ("critical_chance" or "critical_multiplier") || x.ModifierKind=="flat")));
        ValidateEquipment(b,b.Equipment);
        var (stats,fight)=Calculate(b,b.Equipment);
        Require(stats==b.EffectiveStats && fight==b.Combat && stats.MaxHealth is >=1 and <=10000 && stats.Damage is >=0 and <=1000 &&
            fight.MaxDamage*(1m+fight.CriticalDamageBonusPercent/100m)<=int.MaxValue);
    }
    public static void ValidateEquipment(SessionBootstrap b,IReadOnlyList<SessionEquipment> assignment)
    {
        Require(assignment.Select(x=>x.Slot).Distinct().Count()==assignment.Count && assignment.Select(x=>x.OwnedItemId).Distinct().Count()==assignment.Count);
        bool two=assignment.Any(e=>e.Slot=="main_hand" && b.Definitions.Single(d=>d.Id==b.Items.Single(i=>i.OwnedItemId==e.OwnedItemId).EffectiveDefinitionId).HandRequirement==2);
        foreach(var e in assignment)
        {
            Require(Slots.Contains(e.Slot));var item=b.Items.Single(x=>x.OwnedItemId==e.OwnedItemId);var d=b.Definitions.Single(x=>x.Id==item.EffectiveDefinitionId);
            CharacterRules.ValidateEquipment(e.Slot,d.Category,d.EquipSlot,d.HandRequirement,d.Stackable,item.Quantity,two,assignment.Any(x=>x.Slot=="off_hand"));
        }
    }
    public static (EffectiveCharacterStats Stats,EffectiveCombatStats Combat) Calculate(SessionBootstrap b,IReadOnlyList<SessionEquipment> assignment)
    {
        var c=b.Class;var values=b.Character.Values;
        var rules=b.Progression.Select(x=>new ProgressionRule(c.Id,x.Level,x.RequiredTotalXp,x.HealthBonus,x.DamageBonus,x.AttributePoints)).ToArray();
        var mods=assignment.SelectMany(e=>b.Modifiers.Where(m=>m.ItemDefinitionId==b.Items.Single(i=>i.OwnedItemId==e.OwnedItemId).EffectiveDefinitionId)).ToArray();
        var stats=CharacterRules.CalculateStats(c.BaseHealth,c.FixedDamage,c.Strength,c.Dexterity,c.Vitality,c.Armor,values,rules,mods,rejectOutOfRange:true);
        var level=b.Progression.Single(x=>x.Level==stats.Level);
        var fight=CharacterRules.CalculateCombatStats(checked(c.MinDamage+level.MinDamageBonus),checked(c.MaxDamage+level.MaxDamageBonus),
            c.CriticalChancePercent,c.CriticalDamageBonusPercent,level.DamageBonus,level.CriticalChanceBonusPercent,level.CriticalDamageBonusPercent,mods);
        return(stats,fight);
    }
    public bool CanEquip(EquipmentIntent intent)
    {
        try
        {
            var b=State;var proposed=Propose(b,intent);
            ValidateEquipment(b,proposed);var result=Calculate(b,proposed);
            Validate(b with { Equipment=proposed,EffectiveStats=result.Stats,Combat=result.Combat },b.Character.Id);return true;
        }
        catch(Exception e) when(e is ArgumentException or InvalidOperationException or OverflowException) { return false; }
    }
    private static SessionEquipment[] Propose(SessionBootstrap b,EquipmentIntent intent)
    {
        var item=b.Items.Single(x=>x.OwnedItemId==intent.OwnedItemId);
        if(intent.Slot is null) {
            if(!b.Equipment.Any(x=>x.OwnedItemId==item.OwnedItemId)) throw new ArgumentException("Item is not equipped.");
            return b.Equipment.Where(x=>x.OwnedItemId!=item.OwnedItemId).ToArray();
        }
        if(b.Equipment.Any(x=>x.OwnedItemId==item.OwnedItemId)) throw new ArgumentException("Item is already equipped.");
        bool displaceOff=intent.Slot=="main_hand" && b.Definitions.Single(x=>x.Id==item.EffectiveDefinitionId).HandRequirement==2;
        return b.Equipment.Where(x=>x.Slot!=intent.Slot && !(displaceOff && x.Slot=="off_hand"))
            .Append(new(intent.Slot,item.OwnedItemId)).OrderBy(x=>x.Slot).ToArray();
    }
    public void ApplyLocal(EquipmentIntent intent)
    {
        lock(_mutationGate) {
        var previous=Volatile.Read(ref _current);var proposed=Propose(previous.State,intent);
        ValidateEquipment(previous.State,proposed);var result=Calculate(previous.State,proposed);
        var next=Freeze(previous.State with { Equipment=proposed,EffectiveStats=result.Stats,Combat=result.Combat });
        Validate(next,next.Character.Id);
        Volatile.Write(ref _current,new(next,checked(previous.Version+1)));
        }
    }
    public void Acknowledge(EquipmentSetRequest request,EquipmentSetOutcome outcome)
    {
        lock(_mutationGate) {
        EquipmentSetProtocol.ValidateOutcome(request,outcome,State.Character.Id);
        var old=Confirmed;
        if(old.Character.Revision!=request.ExpectedRevision || old.Catalog.ReleaseId!=request.CatalogReleaseId || old.Catalog.Hash!=request.CatalogHash)
            throw new InvalidOperationException("Acknowledgement does not match the confirmed baseline.");
        var result=Calculate(old,outcome.Equipment);
        Volatile.Write(ref _confirmed,Freeze(old with { Character=old.Character with { Revision=outcome.Revision },Equipment=outcome.Equipment,EffectiveStats=result.Stats,Combat=result.Combat }));
        // An old acknowledgement never replaces a more recent local equipment choice.
        var local=Volatile.Read(ref _current);
        Volatile.Write(ref _current,new(local.State with { Character=local.State.Character with { Revision=outcome.Revision } },checked(local.Version+1)));
        }
    }
    public void AcceptConfirmed(SessionBootstrap bootstrap)
    {
        lock(_mutationGate) {
        if(Dirty) throw new InvalidOperationException("Resolve pending equipment before refreshing the session.");
        var next=Freeze(bootstrap);var previous=Volatile.Read(ref _current);var old=previous.State;
        Validate(next,old.Character.Id);
        if(next.Catalog!=old.Catalog || next.Class!=old.Class || !next.Progression.SequenceEqual(old.Progression) ||
            !next.Definitions.SequenceEqual(old.Definitions) || !next.Modifiers.SequenceEqual(old.Modifiers) ||
            !next.ClassMappings.SequenceEqual(old.ClassMappings) || !next.ItemMappings.SequenceEqual(old.ItemMappings)) throw new SessionCatalogChangedException();
        Require(next.Character.HistoricalClassId==old.Character.HistoricalClassId && next.Character.Revision>=old.Character.Revision);
        foreach(var item in next.Items)
        {
            var prior=old.Items.SingleOrDefault(x=>x.OwnedItemId==item.OwnedItemId);
            if(prior is not null) Require(item.HistoricalDefinitionId==prior.HistoricalDefinitionId && item.ItemRevision>=prior.ItemRevision &&
                (item.Quantity==prior.Quantity || item.ItemRevision>prior.ItemRevision));
        }
        if(next.Character.Revision==old.Character.Revision)
        {
            Require(next.Character==old.Character && next.Items.SequenceEqual(old.Items) && next.Equipment.SequenceEqual(old.Equipment));
            return; // A fresh read of unchanged confirmed state is not a new local state version.
        }
        // No async gap: the caller serializes confirmed commands; publish the complete state in one exchange.
        Volatile.Write(ref _current,new Publication(next,checked(previous.Version+1)));
        Volatile.Write(ref _confirmed,next);
        }
    }
}
