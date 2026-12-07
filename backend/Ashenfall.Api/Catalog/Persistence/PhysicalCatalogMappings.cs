using Microsoft.EntityFrameworkCore;

namespace Ashenfall.Api.Catalog.Persistence;

public sealed class CatalogCombatRulesRow
{
    public Guid ReleaseId {get;set;}
    public int RulesetVersion {get;set;}
    public decimal MitigationK {get;set;}
}
public sealed class ItemCombatTimingRow
{
    public Guid ItemDefinitionId {get;set;}
    public int AttackCycleMs {get;set;}
    public int ImpactMs {get;set;}
}
public static class PhysicalCatalogMappings
{
    public static void Apply(ModelBuilder model)
    {
        var r=model.Entity<CatalogCombatRulesRow>();r.ToTable("catalog_combat_rules");r.HasKey(x=>x.ReleaseId);
        r.Property(x=>x.ReleaseId).HasColumnName("release_id");r.Property(x=>x.RulesetVersion).HasColumnName("ruleset_version");
        r.Property(x=>x.MitigationK).HasColumnName("mitigation_k").HasColumnType("numeric");
        r.HasOne<Domain.CatalogRelease>().WithMany().HasForeignKey(x=>x.ReleaseId).OnDelete(DeleteBehavior.Restrict);
        var t=model.Entity<ItemCombatTimingRow>();t.ToTable("item_combat_timing");t.HasKey(x=>x.ItemDefinitionId);
        t.Property(x=>x.ItemDefinitionId).HasColumnName("item_definition_id");t.Property(x=>x.AttackCycleMs).HasColumnName("attack_cycle_ms");
        t.Property(x=>x.ImpactMs).HasColumnName("impact_ms");
        t.HasOne<Domain.ItemDefinition>().WithMany().HasForeignKey(x=>x.ItemDefinitionId).OnDelete(DeleteBehavior.Restrict);
    }
}
