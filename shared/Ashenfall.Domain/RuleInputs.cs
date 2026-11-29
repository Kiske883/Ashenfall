namespace Ashenfall.Domain;

public sealed record CharacterValues(long Experience, int AllocatedStrength, int AllocatedDexterity, int AllocatedVitality);
public sealed record ProgressionRule(Guid ClassDefinitionId, int Level, long RequiredTotalXp,
    int HealthBonus, int DamageBonus, int AttributePoints);
public sealed record ItemModifier(Guid ItemDefinitionId, string StatCode, string ModifierKind, decimal Amount);

public static class StackRules
{
    public static void Validate(bool stackable, int maximumStack, int quantity)
    {
        if (quantity < 1 || quantity > maximumStack || (!stackable && quantity != 1))
            throw new ArgumentException("Invalid quantity for the effective item definition.");
    }
}
