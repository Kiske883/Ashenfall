using Ashenfall.Api.Catalog.Domain;
using Ashenfall.Api.Catalog.Services;

namespace Ashenfall.Api.Characters;

public sealed record GameplaySnapshotStatsV2(int Level, int MaxHealth, int FixedDamage,
    int MinDamage, int MaxDamage, decimal CriticalChancePercent, decimal CriticalDamageBonusPercent);
public sealed record CharacterGameplaySnapshotV2(int SchemaVersion, Guid CharacterId, long CharacterRevision,
    Guid ClassDefinitionId, Guid CatalogReleaseId, string CatalogVersion, string CatalogHash, GameplaySnapshotStatsV2 EffectiveStats);

/// <summary>Builds a V2 response only from a complete hash-verified published catalog view.</summary>
public static class GameplaySnapshotV2Factory
{
    public static CharacterGameplaySnapshotV2 Create(CharacterRow character, CharacterClass originalClass,
        CatalogRelease originalRelease, CatalogSnapshot active, IReadOnlyCollection<CatalogCombatClassV2> combat,
        IReadOnlyCollection<CatalogProgressionV2> progression, IReadOnlyCollection<CatalogModifierV2> modifiers,
        IReadOnlyCollection<(Guid SourceId, Guid TargetId)> classLinks, IReadOnlyCollection<Guid> equippedItemIds,
        string manifestHash, IReadOnlyCollection<(Guid SourceId, Guid TargetId)>? itemLinks = null,
        IReadOnlyCollection<ItemDefinition>? historicalItems = null,
        IReadOnlyCollection<CatalogRelease>? historicalItemReleases = null)
    {
        try
        {
            var context = new EffectiveCharacterCatalog(active,
                active.Classes.Append(originalClass).DistinctBy(x => x.Id).ToArray(),
                active.Items.Concat(historicalItems ?? Array.Empty<ItemDefinition>()).DistinctBy(x => x.Id).ToArray(),
                (historicalItemReleases ?? Array.Empty<CatalogRelease>()).Append(originalRelease).Append(active.Release).DistinctBy(x => x.Id).ToArray(),
                combat, progression, modifiers, classLinks, itemLinks ?? Array.Empty<(Guid SourceId, Guid TargetId)>(), manifestHash);
            if (character.ClassDefinitionId != originalClass.Id || originalClass.CatalogReleaseId != originalRelease.Id)
                throw new InvalidGameplaySnapshotException();
            return context.Snapshot(character, equippedItemIds);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or OverflowException)
        { throw new InvalidGameplaySnapshotException(); }
    }
}
