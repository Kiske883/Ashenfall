#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Ashenfall.Domain;
namespace Ashenfall.Validation;

public sealed record AdvancedAcceptancePolicies(int SchemaVersion,string Notice,AdvancedGameplayPolicy Ordinary,IReadOnlyList<AdvancedGameplayPolicy> Deterministic);
public static class AdvancedAcceptanceFixture
{
    public static AdvancedCatalogData Catalog(AdvancedAcceptancePolicies proposal)
    {
        var old=AdvancedFixture.Create().Catalog;
        var definitions=proposal.Ordinary.Generators.Select(g=>old.Definitions.SingleOrDefault(d=>d.Id==g.DefinitionId)??new SessionDefinition(g.DefinitionId,g.DefinitionCode,g.DefinitionCode,g.Category,"common",g.Stackable,g.MaximumStack,g.EquipSlot,g.HandRequirement,g.DefinitionCode=="guardian_sword"?"guardian_sword":g.DefinitionCode=="training_battle_axe"?"dwarf_battle_axe":null)).ToArray();
        return old with{Definitions=definitions,Weapons=proposal.Ordinary.Generators.Where(g=>g.WeaponTiming is not null).Select(g=>new WeaponTiming(g.DefinitionId,g.WeaponTiming!)).ToArray()};
    }
}
