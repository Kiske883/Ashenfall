using System.Security.Cryptography;
using System.Text;
using Ashenfall.Api.Catalog.Domain;
using Ashenfall.Domain;

namespace Ashenfall.Api.Catalog.Services;

public sealed record CatalogPhysicalContent(PhysicalRules Rules,IReadOnlyList<WeaponTiming> Weapons)
{
    public void Validate(CatalogSnapshot catalog)
    {
        Rules.Validate();
        if(catalog.Enemies.Any(e=>e.FixedDamage<0 || e.FixedDamage==int.MaxValue || e.BaseArmor<0)) throw new ArgumentException("Unsupported physical enemy statistics.");
        if(Weapons.Select(x=>x.ItemDefinitionId).Distinct().Count()!=Weapons.Count ||
            !Weapons.Select(x=>x.ItemDefinitionId).Order().SequenceEqual(catalog.Items.Where(x=>x.Category=="weapon").Select(x=>x.Id).Order()))
            throw new ArgumentException("Complete unique weapon timing is required.");
        foreach(var w in Weapons) w.Timing.Validate();
        foreach(var c in catalog.Classes) new AttackTiming(c.AttackCycleMs,c.ImpactMs).Validate();
    }
}
public static class CombatCatalogHashV3
{
    public const string Format=SessionPhysicalCombat.HashFormat;
    public static string Compute(CatalogSnapshot catalog,IReadOnlyCollection<CatalogCombatClassV2> classes,
        IReadOnlyCollection<CatalogProgressionV2> levels,IReadOnlyCollection<CatalogModifierV2> modifiers,
        IReadOnlyCollection<(Guid SourceId,Guid TargetId)> classLinks,IReadOnlyCollection<(Guid SourceId,Guid TargetId)> itemLinks,
        CatalogPhysicalContent physical)
    {
        physical.Validate(catalog);
        if(modifiers.Any(m=>m.StatCode=="attack_speed")) throw new ArgumentException("V3 requires explicit timing, not unsupported attack_speed modifiers.");
        using var stream=new MemoryStream();using var writer=new BinaryWriter(stream,new UTF8Encoding(false,true),true);
        // Length-prefixed UTF8, deterministic ordinal UUID ordering and invariant decimal text.
        writer.Write(Format);writer.Write(CombatCatalogHashV2.Compute(catalog,classes,levels,modifiers,classLinks,itemLinks));
        writer.Write(physical.Rules.RulesetVersion);
        writer.Write(physical.Rules.MitigationK.ToString("G29",System.Globalization.CultureInfo.InvariantCulture));
        writer.Write(physical.Weapons.Count);
        foreach(var w in physical.Weapons.OrderBy(x=>x.ItemDefinitionId.ToString("D"),StringComparer.Ordinal))
        { writer.Write(w.ItemDefinitionId.ToString("D"));writer.Write(w.Timing.CycleMs);writer.Write(w.Timing.ImpactMs); }
        writer.Flush();return Convert.ToHexString(SHA256.HashData(stream.ToArray())).ToLowerInvariant();
    }
}
