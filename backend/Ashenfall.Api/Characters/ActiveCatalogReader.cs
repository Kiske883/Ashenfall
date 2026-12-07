using System.Data.Common;
using Ashenfall.Domain;
using Ashenfall.Api.Catalog.Domain;
using Ashenfall.Api.Catalog.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Ashenfall.Api.Characters;

/// <summary>Loads one effective catalog on the caller's connection and transaction; never starts an independent view.</summary>
public static class ActiveCatalogReader
{
    public static void RequireManifestCapability(string format,int supportedRuleset)
    {
        if(format==CombatCatalogHashV3.Format && supportedRuleset<2) throw new SessionCapabilityException();
        if(format!=CombatCatalogHashV2.Format && format!=CombatCatalogHashV3.Format) throw new InvalidGameplaySnapshotException();
    }
    public static Task<EffectiveCharacterCatalog> LoadAsync(CharacterDbContext db,CancellationToken ct)=>LoadCoreAsync(db,null,ct);
    public static Task<EffectiveCharacterCatalog> LoadHistoricalAsync(CharacterDbContext db,Guid release,CancellationToken ct)=>LoadCoreAsync(db,release,ct);
    private static async Task<EffectiveCharacterCatalog> LoadCoreAsync(CharacterDbContext db,Guid? historical,CancellationToken ct)
    {
        var tx = db.Database.CurrentTransaction ?? throw new InvalidOperationException("Active catalog resolution requires an operation transaction.");
        var release = await db.SnapshotReleases.AsNoTracking().SingleOrDefaultAsync(x => historical==null?x.Status==CatalogStates.Published:x.Id==historical&&(x.Status==CatalogStates.Published||x.Status==CatalogStates.Retired), ct)
            ?? throw new InvalidGameplaySnapshotException();
        async Task Read(string sql, Action<DbDataReader> accept)
        {
            await using var cmd = db.Database.GetDbConnection().CreateCommand();
            cmd.Transaction = tx.GetDbTransaction(); cmd.CommandText = sql;
            var p = cmd.CreateParameter(); p.ParameterName = "r"; p.Value = release.Id; cmd.Parameters.Add(p);
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct)) accept(reader);
        }
        bool hasV2Table;
        await using (var schema = db.Database.GetDbConnection().CreateCommand())
        {
            schema.Transaction = tx.GetDbTransaction();
            schema.CommandText = "SELECT to_regclass('public.catalog_v2_manifest') IS NOT NULL";
            hasV2Table = (bool)(await schema.ExecuteScalarAsync(ct))!;
        }
        string? hash = null;string? format=null;
        if (hasV2Table)
            await Read("SELECT hash_format,content_sha256 FROM catalog_v2_manifest WHERE release_id=@r", r => {
                format=r.GetString(0);
                RequireManifestCapability(format,2);
                hash=r.GetString(1);
            });
        if(hash is null)
        {
            await using var columns=db.Database.GetDbConnection().CreateCommand();columns.Transaction=tx.GetDbTransaction();
            columns.CommandText="SELECT EXISTS(SELECT 1 FROM information_schema.columns WHERE table_schema='public' AND table_name='character_classes' AND column_name='min_damage')";
            if(await columns.ExecuteScalarAsync(ct) is true)
                await Read("SELECT min_damage FROM character_classes WHERE catalog_release_id=@r AND min_damage IS NOT NULL", _ => throw new InvalidGameplaySnapshotException());
        }
        var allReleases = await db.SnapshotReleases.AsNoTracking().ToListAsync(ct);
        var allClasses = await db.SnapshotClasses.AsNoTracking().ToListAsync(ct);
        var allItems = await db.SnapshotItems.AsNoTracking().ToListAsync(ct);
        var active = new CatalogSnapshot(release, allClasses.Where(x => x.CatalogReleaseId == release.Id).ToArray(),
            await db.SnapshotEnemies.AsNoTracking().Where(x => x.CatalogReleaseId == release.Id).ToListAsync(ct),
            allItems.Where(x => x.CatalogReleaseId == release.Id).ToArray());
        if (release.ContentSha256 != CatalogHash.Compute(active)) throw new InvalidGameplaySnapshotException();
        var combat = new List<CatalogCombatClassV2>(); var levels = new List<CatalogProgressionV2>();
        var modifiers = new List<CatalogModifierV2>(); var classLinks = new List<(Guid SourceId, Guid TargetId)>();
        var itemLinks = new List<(Guid SourceId, Guid TargetId)>();
        if (hash is not null)
        {
            await Read("SELECT id,min_damage,max_damage,critical_chance_percent,critical_damage_bonus_percent FROM character_classes WHERE catalog_release_id=@r", r => { if (Enumerable.Range(1, 4).Any(r.IsDBNull)) throw new InvalidGameplaySnapshotException(); combat.Add(new(r.GetGuid(0), r.GetInt32(1), r.GetInt32(2), r.GetDecimal(3), r.GetDecimal(4))); });
            await Read("SELECT l.class_definition_id,l.level,l.required_total_xp,l.health_bonus,l.damage_bonus,l.attribute_points,l.min_damage_bonus,l.max_damage_bonus,l.critical_chance_bonus_percent,l.critical_damage_bonus_percent FROM class_level_rules l JOIN character_classes c ON c.id=l.class_definition_id WHERE c.catalog_release_id=@r", r => { if (Enumerable.Range(6, 4).Any(r.IsDBNull)) throw new InvalidGameplaySnapshotException(); levels.Add(new(r.GetGuid(0), r.GetInt32(1), r.GetInt64(2), r.GetInt32(3), r.GetInt32(4), r.GetInt32(5), r.GetInt32(6), r.GetInt32(7), r.GetDecimal(8), r.GetDecimal(9))); });
            await Read("SELECT m.item_definition_id,m.stat_code,m.modifier_kind,m.amount FROM item_stat_modifiers m JOIN item_definitions i ON i.id=m.item_definition_id WHERE i.catalog_release_id=@r", r => modifiers.Add(new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetDecimal(3))));
            await Read("SELECT s.source_class_id,s.target_class_id FROM catalog_class_successors s JOIN character_classes c ON c.id=s.target_class_id WHERE c.catalog_release_id=@r", r => classLinks.Add((r.GetGuid(0), r.GetGuid(1))));
            await Read("SELECT s.source_item_id,s.target_item_id FROM catalog_item_successors s JOIN item_definitions i ON i.id=s.target_item_id WHERE i.catalog_release_id=@r", r => itemLinks.Add((r.GetGuid(0), r.GetGuid(1))));
        }
        else
        {
            // Explicit V1 compatibility only: never fabricate progression for a V2 manifest.
            var classIds = active.Classes.Select(x => x.Id).ToArray();
            var rules = await db.LevelRules.AsNoTracking().Where(x => classIds.Contains(x.ClassDefinitionId)).ToListAsync(ct);
            foreach (var cls in active.Classes)
            {
                var own = rules.Where(x => x.ClassDefinitionId == cls.Id).ToArray();
                if (own.Length == 0) own = [new LevelRuleRow { ClassDefinitionId = cls.Id, Level = 1 }];
                levels.AddRange(own.Select(x => new CatalogProgressionV2(x.ClassDefinitionId,x.Level,x.RequiredTotalXp,x.HealthBonus,x.DamageBonus,x.AttributePoints,0,0,0,0)));
            }
            var ids = active.Items.Select(x => x.Id).ToArray();
            modifiers.AddRange((await db.ItemModifiers.AsNoTracking().Where(x => ids.Contains(x.ItemDefinitionId)).ToListAsync(ct))
                .Select(x => new CatalogModifierV2(x.ItemDefinitionId,x.StatCode,x.ModifierKind,x.Amount)));
        }
        CatalogPhysicalContent? physical=null;string? v3Hash=null;
        if(format==CombatCatalogHashV3.Format)
        {
            PhysicalRules? rules=null;var timings=new List<WeaponTiming>();
            await Read("SELECT ruleset_version,mitigation_k FROM catalog_combat_rules WHERE release_id=@r",r=>rules=new(r.GetInt32(0),r.GetDecimal(1)));
            await Read("SELECT t.item_definition_id,t.attack_cycle_ms,t.impact_ms FROM item_combat_timing t JOIN item_definitions i ON i.id=t.item_definition_id WHERE i.catalog_release_id=@r",r=>timings.Add(new(r.GetGuid(0),new(r.GetInt32(1),r.GetInt32(2)))));
            physical=new(rules??throw new InvalidGameplaySnapshotException(),timings);
            v3Hash=hash;hash=CombatCatalogHashV2.Compute(active,combat,levels,modifiers,classLinks,itemLinks);
        }
        var view = new EffectiveCharacterCatalog(active,allClasses,allItems,allReleases,combat,levels,modifiers,classLinks,itemLinks,hash,physical,v3Hash);
        view.Validate(allowHistorical:historical is not null); return view;
    }
}
