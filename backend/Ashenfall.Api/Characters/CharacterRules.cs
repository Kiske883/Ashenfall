using Rules = Ashenfall.Domain.CharacterRules;

namespace Ashenfall.Api.Characters;

// Compatibility adapters: the calculation implementation lives only in Ashenfall.Domain.
public sealed record EffectiveCharacterStats(int Level, int MaxHealth, int Damage,
    int Strength, int Dexterity, int Vitality, int Armor);
public sealed record EffectiveCombatStats(int MinDamage, int MaxDamage,
    decimal CriticalChancePercent, decimal CriticalDamageBonusPercent);

public static class CharacterRules
{
    public static Ashenfall.Domain.ProgressionRule Input(LevelRuleRow r) =>
        new(r.ClassDefinitionId,r.Level,r.RequiredTotalXp,r.HealthBonus,r.DamageBonus,r.AttributePoints);
    public static Ashenfall.Domain.ItemModifier Input(ItemModifierRow r) =>
        new(r.ItemDefinitionId,r.StatCode,r.ModifierKind,r.Amount);
    public static Ashenfall.Domain.CharacterValues Input(CharacterRow c) =>
        new(c.Experience,c.AllocatedStrength,c.AllocatedDexterity,c.AllocatedVitality);
    public static EffectiveCombatStats CalculateCombatStats(int minimum,int maximum,
        decimal criticalChancePercent,decimal criticalBonusPercent,int levelDamageBonus,
        decimal levelCriticalChanceBonus,decimal levelCriticalDamageBonus,IReadOnlyList<ItemModifierRow> modifiers)
    {
        var r=Rules.CalculateCombatStats(minimum,maximum,criticalChancePercent,criticalBonusPercent,
            levelDamageBonus,levelCriticalChanceBonus,levelCriticalDamageBonus,modifiers.Select(Input).ToArray());
        return new(r.MinDamage,r.MaxDamage,r.CriticalChancePercent,r.CriticalDamageBonusPercent);
    }
    public static void ValidateProgression(IReadOnlyList<LevelRuleRow> rules) => Rules.ValidateProgression(rules.Select(Input).ToArray());
    public static void ValidateCatalogProgression(IReadOnlyCollection<Guid> ids,IReadOnlyCollection<LevelRuleRow> rules) =>
        Rules.ValidateCatalogProgression(ids,rules.Select(Input).ToArray());
    public static int DeriveLevel(long xp,IReadOnlyList<LevelRuleRow> rules) => Rules.DeriveLevel(xp,rules.Select(Input).ToArray());
    public static void ValidateAllocation(long xp,int strength,int dexterity,int vitality,IReadOnlyList<LevelRuleRow> rules) =>
        Rules.ValidateAllocation(xp,strength,dexterity,vitality,rules.Select(Input).ToArray());
    public static void ValidateEquipment(string slot,string category,string? authoredSlot,short? hands,
        bool stackable,int quantity,bool mainHandIsTwoHanded,bool offHandOccupied) =>
        Rules.ValidateEquipment(slot,category,authoredSlot,hands,stackable,quantity,mainHandIsTwoHanded,offHandOccupied);
    public static EffectiveCharacterStats CalculateStats(int baseHealth,int baseDamage,int baseStrength,
        int baseDexterity,int baseVitality,int baseArmor,CharacterRow character,IReadOnlyList<LevelRuleRow> progression,
        IReadOnlyList<ItemModifierRow> equipment,IReadOnlyDictionary<string,decimal>? temporary=null,bool rejectOutOfRange=false)
    {
        var r=Rules.CalculateStats(baseHealth,baseDamage,baseStrength,baseDexterity,baseVitality,baseArmor,
            Input(character),progression.Select(Input).ToArray(),equipment.Select(Input).ToArray(),temporary,rejectOutOfRange);
        return new(r.Level,r.MaxHealth,r.Damage,r.Strength,r.Dexterity,r.Vitality,r.Armor);
    }
}
