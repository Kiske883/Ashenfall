using System.Text.Json;
using Ashenfall.Api.Catalog.Services;
using Ashenfall.Api.Catalog.Persistence;
using Ashenfall.Api.Characters;
using Ashenfall.Domain;
using Ashenfall.Characters;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Ashenfall.Tests;

public sealed class PhysicalCatalogTests
{
    [Fact] public void V3HashCoversTimingKAndPreservesHistoricalHashes()
    {
        var s=BalanceManagementTests.Fixture(true);var a=s.Active;
        var links=a.ClassLinks.Select(x=>(x.SourceId,x.TargetId)).ToArray();var items=a.ItemLinks.Select(x=>(x.SourceId,x.TargetId)).ToArray();
        var p=new CatalogPhysicalContent(new(2,100),a.Catalog.Items.Where(x=>x.Category=="weapon").Select(x=>new WeaponTiming(x.Id,new(1700,940))).ToArray());
        string Hash(CatalogPhysicalContent input)=>CombatCatalogHashV3.Compute(a.Catalog,a.Combat,a.Levels,a.Modifiers,links,items,input);
        var v1=CatalogHash.Compute(a.Catalog);var v2=a.ComputeHash();var v3=Hash(p);
        Assert.Equal(v3,Hash(p with { Weapons=p.Weapons.Reverse().ToArray() }));
        Assert.NotEqual(v3,Hash(p with { Rules=new(2,101) }));
        Assert.NotEqual(v3,Hash(p with { Weapons=p.Weapons.Select((w,i)=>i==0?w with { Timing=new(2000,1106) }:w).ToArray() }));
        Assert.Equal(v1,CatalogHash.Compute(a.Catalog));Assert.Equal(v2,a.ComputeHash());
        Assert.Throws<ArgumentException>(()=>Hash(p with { Weapons=[] }));
        Assert.Throws<ArgumentException>(()=>Hash(p with { Weapons=[p.Weapons[0],p.Weapons[0]] }));
    }
    [Fact] public void V3BackendBootstrapAndSnapshotUseActualInputsAndStrictContracts()
    {
        var s=BalanceManagementTests.Fixture(true);s.Characters[0].CharacterName="Physical Dwarf";var a=s.Active;
        var sword=a.Catalog.Items.Single(x=>x.Code=="guardian_sword");
        var modifiers=new CatalogModifierV2[]{new(sword.Id,"min_damage","flat",8),new(sword.Id,"max_damage","flat",13)};
        var physical=new CatalogPhysicalContent(new(2,100),a.Catalog.Items.Where(x=>x.Category=="weapon").Select(x=>new WeaponTiming(x.Id,new(1400,774))).ToArray());
        var v2=CombatCatalogHashV2.Compute(a.Catalog,a.Combat,a.Levels,modifiers,[],[]);
        var hash=CombatCatalogHashV3.Compute(a.Catalog,a.Combat,a.Levels,modifiers,[],[],physical);
        var view=new EffectiveCharacterCatalog(a.Catalog,a.Catalog.Classes,a.Catalog.Items,[a.Catalog.Release],a.Combat,a.Levels,modifiers,[],[],v2,physical,hash);
        var before=JsonSerializer.Serialize(new {s.Characters,s.OwnedItems,s.Equipment});
        var b=SessionBootstrapFactory.Create(view,s.Characters[0],s.OwnedItems,s.Equipment);
        Assert.Equal(2,b.ContractVersion);Assert.Equal(hash,b.Catalog.Hash);Assert.Equal(35,b.Combat.MinDamage);Assert.Equal(40,b.Combat.MaxDamage);
        Assert.Equal(105,b.EffectiveStats.MaxHealth);Assert.Equal(1400,SessionPhysicalCombat.Create(b).Offense!.Timing.CycleMs);
        var snapshot=PhysicalGameplaySnapshot.FromSession(b);snapshot.Validate(b.Character.Id);Assert.Equal(3,snapshot.SchemaVersion);
        var encoded=JsonSerializer.SerializeToUtf8Bytes(b,new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Equal(b.Combat,PersistedCharacterClient.DecodeBootstrap(encoded,b.Character.Id).Combat);
        Assert.Equal(before,JsonSerializer.Serialize(new {s.Characters,s.OwnedItems,s.Equipment}));
        Assert.Throws<SessionCapabilityException>(()=>ActiveCatalogReader.RequireManifestCapability(CombatCatalogHashV3.Format,1));
        ActiveCatalogReader.RequireManifestCapability(CombatCatalogHashV2.Format,1);
        ActiveCatalogReader.RequireManifestCapability(CombatCatalogHashV3.Format,2);
        Assert.Throws<InvalidGameplaySnapshotException>(()=>ActiveCatalogReader.RequireManifestCapability("unknown",2));
        Assert.Throws<InvalidGameplaySnapshotException>(()=>(view with { V3Hash=new string('0',64) }).Validate());
    }
    [Fact] public void AdditiveEfMappingsHaveRestrictedReferencesAndNoAutomaticExecution()
    {
        using var db=new CatalogDbContext(new DbContextOptionsBuilder<CatalogDbContext>().UseNpgsql("Host=127.0.0.1;Port=1;Database=never_opened;Username=synthetic").Options);
        Assert.Equal("item_combat_timing",db.Model.FindEntityType(typeof(ItemCombatTimingRow))!.GetTableName());
        Assert.Equal(DeleteBehavior.Restrict,db.Model.FindEntityType(typeof(ItemCombatTimingRow))!.GetForeignKeys().Single().DeleteBehavior);
        Assert.Equal("numeric",db.Model.FindEntityType(typeof(CatalogCombatRulesRow))!.FindProperty(nameof(CatalogCombatRulesRow.MitigationK))!.GetColumnType());
    }
}
