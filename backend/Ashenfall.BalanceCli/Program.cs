using System.Globalization;
using System.Text.Json;
using Ashenfall.CatalogPublisher.Balance;
using Ashenfall.Api.Catalog.Services;

// All business rules live in BalanceManagementService/BalancePlanner. This process never loads .env files or tokens.
try
{
    if (args.Length == 0 || args[0] is "help" or "--help")
    {
        Console.WriteLine("""
            Ashenfall Balance CLI (isolated database only)
            status
            acceptance-evidence --backup PRIVATE.dump --spec PRIVATE.json --out NEW_PRIVATE.json (read-only DB)
            parameters [--category class|enemy|level|modifier|weapon|rules] [--filter substring] [--release GUID]
            prepare-requirements [--release GUID]
            prepare-v3 --version VERSION --spec FILE.json [--set PARAMETER=VALUE] [--character GUID] --out NEW.json
            show-plan --plan FILE.json (database-free inspection)
            inspect --character GUID
            history
            diff --from GUID --to GUID
            plan --version VERSION --set PARAMETER=VALUE [--set ...] [--character GUID] --out NEW.json
            restore-plan --from GUID --version VERSION [--spec FILE.json] [--character GUID] --out NEW.json
            validate --plan FILE.json
            apply --plan FILE.json [--apply]
            Values use invariant decimal notation: 5 means 5%, not 0.05. Use parameters for ranges and units.
            apply requires --apply for unattended execution, or interactive typed database confirmation.
            Credentials: existing private PostgreSQL pgpass. No password/token/connection arguments accepted.
            """);
        return 0;
    }
    var command = args[0];
    var options = new Dictionary<string,List<string>>(StringComparer.Ordinal);
    for (int i=1;i<args.Length;i++)
    {
        var key=args[i];
        if (key=="--apply") { if (!options.TryAdd(key, ["true"])) throw new ArgumentException("Duplicate flag."); continue; }
        if (!key.StartsWith("--",StringComparison.Ordinal) || i+1>=args.Length || args[i+1].StartsWith("--",StringComparison.Ordinal))
            throw new ArgumentException("Expected named option and value.");
        if (!options.TryGetValue(key,out var values)) options[key]=values=[];
        values.Add(args[++i]);
        if (key!="--set" && values.Count>1) throw new ArgumentException("Duplicate option.");
    }
    string[] allowed = command switch {
        "status" or "history" => [], "acceptance-evidence" => ["--backup","--spec","--out"], "parameters" => ["--category","--filter","--release"],
        "inspect" => ["--character"], "prepare-requirements" => ["--release"],
        "prepare-v3" => ["--version","--spec","--set","--character","--out"], "show-plan" => ["--plan"], "diff" => ["--from","--to"],
        "plan" => ["--version","--set","--character","--out"],
        "restore-plan" => ["--from","--version","--spec","--character","--out"],
        "validate" => ["--plan"], "apply" => ["--plan","--apply"], _ => throw new ArgumentException("Unknown command; use help.") };
    if (options.Keys.Any(x=>!allowed.Contains(x))) throw new ArgumentException("Unsupported option; use help.");
    string Required(string key) => options.TryGetValue(key,out var v) ? v.Single() : throw new ArgumentException("Missing "+key);
    Guid Id(string key) => Guid.TryParse(Required(key),out var id) && id!=Guid.Empty ? id : throw new ArgumentException("Invalid GUID option.");
    Guid? OptionalId(string key) => options.ContainsKey(key) ? Id(key) : null;
    void Output(object value) => Console.WriteLine(JsonSerializer.Serialize(value,BalanceJson.Options));
    BalancePlan ReadPlan()
    {
        var file=new FileInfo(Required("--plan"));
        if (!file.Exists || file.Length>1024*1024) throw new ArgumentException("Plan missing or exceeds 1 MiB.");
        return JsonSerializer.Deserialize<BalancePlan>(File.ReadAllText(file.FullName),BalanceJson.Options) ?? throw new ArgumentException("Invalid plan JSON.");
    }
    V3DraftPreparation? ReadPreparation()
    {
        if(!options.ContainsKey("--spec"))return null;
        var info=new FileInfo(Required("--spec"));
        if(!info.Exists || info.Length>1024*1024)throw new ArgumentException("Preparation missing or exceeds 1 MiB.");
        return JsonSerializer.Deserialize<V3DraftPreparation>(File.ReadAllText(info.FullName),BalanceJson.Options)??throw new ArgumentException("Invalid preparation.");
    }
    if(command=="show-plan")
    {
        var plan=ReadPlan();
        if(plan.FormatVersion is not (1 or 2) || (plan.FormatVersion==2)!=(plan.V3 is not null)) throw new ArgumentException("Unsupported plan schema.");
        Output(new { DatabaseVerified=false,Plan=plan });return 0;
    }
    if(command=="acceptance-evidence") {
        await BalanceAcceptanceEvidence.ExportAsync(Required("--backup"),Required("--spec"),Required("--out"));
        Output(new { Created=true,Target=BalanceManagementService.Target,DatabaseWrites=false });return 0;
    }
    var service=new BalanceManagementService();
    Console.Error.WriteLine("Target: "+BalanceManagementService.Target+" (no automatic target fallback)");
    if (command=="apply")
    {
        var plan=ReadPlan();
        if (!options.ContainsKey("--apply"))
        {
            if (Console.IsInputRedirected) throw new ArgumentException("Noninteractive publication requires --apply.");
            Console.Error.Write("Publish reviewed plan? Type ashenfall_09b3_test: ");
            if (Console.ReadLine()!="ashenfall_09b3_test") throw new ArgumentException("Publication cancelled.");
        }
        Output(await service.ApplyAsync(plan,true)); return 0;
    }
    var state=await service.InspectAsync(); state.Active.Verify();
    var active=state.Active;
    BalanceCatalog Release(Guid id) => state.Catalogs.Single(x=>x.Catalog.Release.Id==id);
    object Summary(BalanceCatalog c) => new { c.Catalog.Release.Id,c.Catalog.Release.VersionKey,c.Catalog.Release.Status,
        c.Catalog.Release.PublishedAt,V1Hash=c.Catalog.Release.ContentSha256,V2Hash=c.IntegrityFormat==CombatCatalogHashV2.Format?c.Hash:null,
        V3Hash=c.IntegrityFormat==CombatCatalogHashV3.Format?c.Hash:null,c.IntegrityFormat,Ruleset=c.Ruleset,
        CatalogSchema=c.Catalog.Release.SchemaMajor,SnapshotSchema=c.Ruleset==2?3:c.IntegrityFormat==CatalogHash.Format?1:2 };
    switch(command)
    {
        case "status": Output(new { Target=BalanceManagementService.Target,Active=Summary(active),Categories=new[]{"class","enemy","level","modifier","weapon","rules"} }); break;
        case "history": foreach(var historical in state.Catalogs.Where(c=>c.Catalog.Release.Status is "published" or "retired"))historical.Verify(); Output(state.Catalogs.OrderBy(x=>x.Catalog.Release.CreatedAt).Select(Summary)); break;
        case "parameters":
            var selected=OptionalId("--release") is {} release ? Release(release) : active; selected.Verify();
            Output(BalanceParameters.Discover(selected)
                .Where(x=>!options.ContainsKey("--category") || x.Category==Required("--category"))
                .Where(x=>!options.ContainsKey("--filter") || x.Key.Contains(Required("--filter"),StringComparison.OrdinalIgnoreCase)).Select(x=>x.Describe())); break;
        case "prepare-requirements":
            var preparationSource=OptionalId("--release") is {} prepId?Release(prepId):active;preparationSource.Verify();
            Output(new { Source=Summary(preparationSource),Requirements=BalancePhysicalPreparation.Requirements(preparationSource) });break;
        case "inspect":
            var characterId=Id("--character");var character=state.Characters.Single(x=>x.Id==characterId && x.DeletedAt is null);
            Output(new { character.Id,character.ClassDefinitionId,character.Experience,character.RowRevision,
                Catalog=Summary(active),Snapshot=active.IntegrityFormat==CatalogHash.Format?null:active.Ruleset==2?(object)BalancePhysicalPreparation.Snapshot(state,active,characterId):BalancePlanner.Snapshot(state,active,characterId),
                OwnedEquipmentProjections=active.Ruleset==2?BalancePhysicalPreparation.Profiles(state,active,characterId):[] }); break;
        case "diff":
            var from=Release(Id("--from")); var to=Release(Id("--to")); from.Verify();to.Verify();
            Output(new { From=Summary(from),To=Summary(to),AuthoredConfigurationChanged=BalancePlanner.ConfigurationSignature(from)!=BalancePlanner.ConfigurationSignature(to),
                Differences=BalancePlanner.Differences(from,to),StructuralDifferences=BalancePhysicalPreparation.StructuralDifferences(from,to) }); break;
        case "validate":
            var reviewed=ReadPlan(); var candidate=BalancePlanner.Materialize(state,reviewed);
            // Detached candidate only: expose exact historical successor IDs for owner review, never persist a draft.
            Output(new { Valid=true,Plan=reviewed,CandidateReview=new {
                ReleaseId=candidate.Catalog.Release.Id,IntegrityFormat=candidate.IntegrityFormat,Ruleset=candidate.Ruleset,
                CoreHash=CatalogHash.Compute(candidate.Catalog),CanonicalHash=candidate.Hash,
                ClassMappings=candidate.ClassLinks.OrderBy(x=>x.SourceId).Select(x=>new { x.SourceId,x.TargetId }),
                ItemMappings=candidate.ItemLinks.OrderBy(x=>x.SourceId).Select(x=>new { x.SourceId,x.TargetId }),
                ClassDefinitions=candidate.Catalog.Classes,ItemDefinitions=candidate.Catalog.Items,
                EnemyDefinitions=candidate.Catalog.Enemies,Progression=candidate.Levels,
                Modifiers=candidate.Modifiers,Physical=candidate.Physical,
                SourceOwnedEquipmentProfiles=reviewed.CharacterId is {} sourceActor?BalancePhysicalPreparation.LegacyProfiles(state,active,sourceActor):[],
                Differences=BalancePlanner.Differences(active,candidate),
                StructuralDifferences=BalancePhysicalPreparation.StructuralDifferences(active,candidate)
            } }); break;
        case "plan": case "restore-plan": case "prepare-v3":
            var edits=new List<BalanceEdit>();
            foreach(var text in options.GetValueOrDefault("--set",[]))
            {
                var split=text.Split('=');
                if(split.Length!=2 || !decimal.TryParse(split[1],NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var value))
                    throw new ArgumentException("Use PARAMETER=VALUE with decimal points; no percent sign or thousands separators.");
                edits.Add(new BalanceEdit(split[0],value));
            }
            if(command=="plan" && edits.Count==0) throw new ArgumentException("At least one --set is required.");
            if(command=="prepare-v3" && !options.ContainsKey("--spec"))throw new ArgumentException("Explicit complete preparation specification required.");
            var planned=BalancePlanner.Plan(state,Guid.NewGuid(),Required("--version"),edits,
                command=="restore-plan"?Id("--from"):null,OptionalId("--character"),ReadPreparation());
            // Never overwrite a previously reviewed plan or another file.
            using(var file=new FileStream(Required("--out"),FileMode.CreateNew,FileAccess.Write))
                JsonSerializer.Serialize(file,planned,BalanceJson.Options);
            Output(planned); break;
    }
    return 0;
}
catch(Exception error)
{
    // PostgreSQL/provider exceptions can contain server details: do not print arbitrary exception text.
    if(error is ArgumentException or InvalidOperationException && error.Source?.StartsWith("Npgsql",StringComparison.Ordinal)!=true)
        Console.Error.WriteLine("Rejected: "+error.Message);
    else Console.Error.WriteLine("Balance operation failed ("+error.GetType().Name+"). No partial publication was committed; inspect the target safely.");
    return 1;
}
