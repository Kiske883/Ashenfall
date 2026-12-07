#nullable enable
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ashenfall.Characters;
using Ashenfall.Combat;
using Ashenfall.Domain;
using Ashenfall.Enemies;
using Ashenfall.Inventory;
using Ashenfall.UI;
using Godot;
namespace Ashenfall.Loot;

/// <summary>Preview adapter only. Durable identifiers and outcomes come from the backend, never visual nodes.</summary>
public partial class EncounterRewardCoordinator:Node
{
    InventorySession session=null!;Node world=null!;PlayerController actor=null!;PlayerMeleeController melee=null!;EnemyController enemy=null!;InventoryWindow pack=null!;
    AdvancedJournal journal=null!,deathJournal=null!,customJournal=null!;CancellationTokenSource lifetime=new();bool training,encounter,working,initialized,initializing,restoring;AdvancedCommand? earlyDefeat;double retryDelay;Label? message;Func<Vector2,bool>? previousClick;Guid? pickup;double repath,approach;
    readonly System.Collections.Generic.Dictionary<Guid,GroundLootMarker> markers=[];
    Label? xp;ProgressBar? xpProgress;
    public string Status {get;private set;}="";
    public void Bind(InventorySession value,Node adventure,InventoryWindow inventory,Uri endpoint,Guid character,bool isTraining,bool isEncounter)
    {
        session=value;world=adventure;pack=inventory;training=isTraining;encounter=isEncounter;actor=world.GetNode<PlayerController>("World/FutureActors/Player");melee=world.GetNode<PlayerMeleeController>("PlayerMelee");enemy=world.GetNode<EnemyController>("FallenGuardian");
        var key=AdvancedCodec.Hash(endpoint.AbsoluteUri)[..16]+"-"+character.ToString("N");journal=new AdvancedJournal(ProjectSettings.GlobalizePath("user://advanced-pending/"+key+".json"),endpoint,character);
        deathJournal=new AdvancedJournal(ProjectSettings.GlobalizePath("user://advanced-pending/"+key+"-defeat.json"),endpoint,character);
        customJournal=new AdvancedJournal(ProjectSettings.GlobalizePath("user://advanced-pending/"+key+"-custom.json"),endpoint,character);
        var layer=new CanvasLayer();AddChild(layer);message=new Label{Position=new(20,318),Size=new(680,0),AutowrapMode=TextServer.AutowrapMode.WordSmart,MouseFilter=Control.MouseFilterEnum.Ignore};layer.AddChild(message);
        xp=new Label{Position=new(20,270),MouseFilter=Control.MouseFilterEnum.Ignore};xp.AddThemeFontSizeOverride("font_size",16);layer.AddChild(xp);
        xpProgress=new ProgressBar{Position=new(20,298),Size=new(360,10),ShowPercentage=false,MouseFilter=Control.MouseFilterEnum.Ignore};xpProgress.AddThemeStyleboxOverride("background",new StyleBoxFlat{BgColor=new Color("182327")});xpProgress.AddThemeStyleboxOverride("fill",new StyleBoxFlat{BgColor=new Color("FFBC38")});layer.AddChild(xpProgress);
        pack.AdvancedCommand=Customize;pack.HasPendingCustomization=()=>customJournal.Load() is not null;pack.Render();
        if(!training&&encounter){previousClick=actor.TryConsumeWorldClick;actor.TryConsumeWorldClick=Consume;enemy.GetNode<HealthComponent>("Health").Died+=OnDefeat;_ = Initialize();}
    }
    AdvancedCommand Command(string kind,Guid item=default,Guid gem=default,int socket=0,string? name=null)
    {
        var b=session.Game!.State;return new(1,Guid.NewGuid(),kind,b.Character.Revision,b.Items.SingleOrDefault(i=>i.OwnedItemId==item)?.ItemRevision??0,b.Items.SingleOrDefault(i=>i.OwnedItemId==gem)?.ItemRevision??0,b.Catalog.Hash,session.AdvancedState?.Runs.SingleOrDefault(r=>r.Current)?.Id??Guid.Empty,"guardian",item,gem,socket,name,Point(actor.GlobalPosition),b.Equipment.ToArray());
    }
    static WorldPoint Point(Vector3 p)=>p.IsFinite()&&Mathf.Abs(p.X)<=100000&&Mathf.Abs(p.Y)<=100000&&Mathf.Abs(p.Z)<=100000?new((decimal)p.X,(decimal)p.Y,(decimal)p.Z):new(1000001,1000001,1000001);
    async Task<bool> Send(AdvancedCommand c,AdvancedJournal? destination=null){if(working)return false;working=true;var previousLevel=session.Game!.State.EffectiveStats.Level;var picked=session.AdvancedState?.Drops.SingleOrDefault(d=>d.Id==c.ItemId);try{var ok=await session.AdvancedAsync(destination??journal,c,training,lifetime.Token);Status=session.Status;if(IsInsideTree()){
        if(ok&&session.LastAdvancedOutcome is {Kind:"defeat"} outcome){var spawn=session.AdvancedState?.Runs.SingleOrDefault(r=>r.Id==outcome.RunId)?.Spawns.SingleOrDefault(s=>s.Key==c.SpawnKey);Status=$"Victory! +{outcome.CharacterExperienceAwarded} character XP; +{outcome.ItemAwards?.Sum(a=>a.Awarded)??0} equipment XP. "+(spawn?.LootResult=="drop"?"Loot dropped - follow the glowing marker.":"No loot this time. Choose New encounter to continue.");foreach(var award in outcome.ItemAwards??[])if(award.Level>award.PreviousLevel)Status+=$" {session.Confirmed?.Items.SingleOrDefault(i=>i.OwnedItemId==award.ItemId)?.DisplayName??"Equipment"} reached item level {award.Level}!";}
        if(ok&&session.Game!.State.EffectiveStats.Level>previousLevel)Status+=$" Character level up! Level {session.Game.State.EffectiveStats.Level}.";
        if(message is not null)message.Modulate=Colors.White;
        if(ok&&c.Kind=="pickup"&&picked is not null){Status=$"{picked.Item.Rarity.ToUpperInvariant()} {Ashenfall.Inventory.InventoryPresentation.ItemName(picked.Item.DefinitionCode,picked.Item.DefinitionCode)} collected and saved to your pack.";if(message is not null)message.Modulate=picked.Item.Kind=="gem"?new Color(Ashenfall.Inventory.ItemVisualIdentity.GemColor(Ashenfall.Inventory.ItemVisualIdentity.GemFamily(picked.Item))):InventoryItemSlot.Rarity(picked.Item.Rarity);}
        DrawDrops();pack.Render();}return ok;}catch(OperationCanceledException){return false;}finally{working=false;}}
    async Task Initialize(){if(initializing)return;initializing=true;try{
        var defeat=deathJournal.Load();if(defeat is not null){if(!await Send(defeat,deathJournal))return;}
        var pending=journal.Load();if(pending is not null){if(!await Send(pending))return;}
        var customization=customJournal.Load();if(customization is not null){if(!await Send(customization,customJournal))return;}
        if(!await session.ReadAdvancedAsync(lifetime.Token)){Status=session.Status;return;}
        lifetime.Token.ThrowIfCancellationRequested();
        if(session.AdvancedState!.Policy is not {MapKey:"preview",MapRevision:1})throw new InvalidOperationException("Unsupported preview map identity or revision.");
        if(session.AdvancedState!.Runs.All(r=>!r.Current)){if(!await Send(Command("begin")))return;}
        var run=session.AdvancedState!.Runs.Single(r=>r.Current);if(run.Spawns.Count!=1||run.Spawns[0].EnemyCode!="fallen_guardian")throw new InvalidOperationException("Preview requires one explicit Guardian binding.");
        if(run.Spawns[0].Defeated){restoring=true;try{enemy.GetNode<HealthComponent>("Health").ApplyDamage(enemy.GetNode<HealthComponent>("Health").CurrentHealth);}finally{restoring=false;}earlyDefeat=null;Status="Completed encounter restored. Claim remaining loot; use New encounter to advance.";}
        DrawDrops();initialized=true;if(earlyDefeat is {} observed){earlyDefeat=null;RecordDefeat(observed with{RunId=run.Id});}
    }catch(OperationCanceledException){}catch(Exception e)when(e is InvalidOperationException or ArgumentException or System.IO.IOException){Status="Encounter reward unavailable: "+e.Message;}finally{initializing=false;}}
    void OnDefeat(){if(restoring)return;var frozen=Command("defeat") with{Position=Point(enemy.GlobalPosition)};if(!initialized){earlyDefeat=frozen;Status="Defeat observed; waiting for durable encounter initialization.";return;}RecordDefeat(frozen);}
    void RecordDefeat(AdvancedCommand command){var raw=new Vector3((float)command.Position.X,(float)command.Position.Y,(float)command.Position.Z);var agent=actor.GetNode<NavigationAgent3D>("NavigationAgent3D");var map=agent.GetNavigationMap();var fallback=session.AdvancedState!.Runs.Single(r=>r.Current).Spawns[0].Anchor;
        WorldPoint accepted=fallback;
        if(raw.IsFinite()&&map.IsValid&&NavigationServer3D.MapGetIterationId(map)>0){var closest=NavigationServer3D.MapGetClosestPoint(map,raw);var path=NavigationServer3D.MapGetPath(map,actor.GlobalPosition,closest,true);if(closest.DistanceTo(raw)<=.75f&&path.Length>0)accepted=Point(closest);}
        // Freeze at the observed death, before awaiting persistence. Later swaps do not change XP recipients.
        var frozen=command with{SpawnKey=session.AdvancedState!.Runs.Single(r=>r.Current).Spawns[0].Key,Position=accepted};
        try{var old=deathJournal.Load();if(old is null)deathJournal.Save(frozen);_ = Send(old??frozen,deathJournal);}catch(Exception e)when(e is System.IO.IOException or InvalidOperationException){Status="Defeat pending: "+e.Message;}
    }
    void DrawDrops(){foreach(var m in markers.Values)m.QueueFree();markers.Clear();if(training||!encounter)return;foreach(var d in session.AdvancedState?.Drops.Where(d=>!d.Claimed)??[]){var marker=new GroundLootMarker{State=d};world.AddChild(marker);marker.GlobalPosition=new((float)d.Position.X,(float)d.Position.Y,(float)d.Position.Z);markers.Add(d.Id,marker);}}
    bool Consume(Vector2 screen){var camera=actor.MovementCamera??GetViewport().GetCamera3D();if(camera is null)return false;var q=PhysicsRayQueryParameters3D.Create(camera.ProjectRayOrigin(screen),camera.ProjectRayOrigin(screen)+camera.ProjectRayNormal(screen)*camera.Far,3);q.CollideWithAreas=true;q.Exclude=new Godot.Collections.Array<Rid>{actor.GetRid()};var hit=actor.GetWorld3D().DirectSpaceState.IntersectRay(q);
        if(hit.Count>0&&hit["collider"].AsGodotObject() is GroundLootMarker marker){melee.CancelAttackIntent();pickup=marker.State.Id;approach=0;repath=0;return true;}
        pickup=null;return previousClick?.Invoke(screen)??false;
    }
    public override void _Process(double delta){if(message is not null){message.Text=Status;message.Visible=!pack.IsOpen;}
        if(xp is not null&&xpProgress is not null&&session.Game is {} game){var b=game.State;var progress=CharacterExperienceProgress.Calculate(b.Character.Values.Experience,b.Progression);xp.Text=$"Level {progress.Level}  |  Total {progress.Total} character XP"+(progress.Maximum?"  |  Maximum level":$"  |  {progress.Earned}/{progress.Required} XP  |  {progress.Remaining} remaining");xpProgress.Value=progress.Percent;xp.Visible=xpProgress.Visible=!pack.IsOpen;}
        retryDelay-=delta;if(!training&&encounter&&!working&&retryDelay<=0){retryDelay=5;if(!initialized){_=Initialize();return;}try{foreach(var store in new[]{deathJournal,journal,customJournal}){var pending=store.Load();if(pending is not null){_=Send(pending,store);break;}}}catch(InvalidOperationException){Status="A saved change needs confirmation. Reconnect and choose Retry save.";}}}
    public override void _PhysicsProcess(double delta){if(pickup is not {} id)return;if(!actor.InputEnabled||pack.IsOpen||!actor.IsInsideTree()||!markers.TryGetValue(id,out var marker)||Input.GetVector(actor.MoveLeftAction,actor.MoveRightAction,actor.MoveUpAction,actor.MoveDownAction)!=Vector2.Zero){pickup=null;actor.CancelDestination();return;}
        approach+=delta;if(approach>12){pickup=null;actor.CancelDestination();Status="Loot approach timed out.";return;}
        var policy=session.AdvancedState?.Policy;if(policy is null)return;
        if(Point(actor.GlobalPosition).Near(marker.State.Position,policy.PickupRadius,policy.VerticalTolerance)){pickup=null;actor.CancelDestination();if(!working)_=Send(Command("pickup",id) with{RunId=marker.State.RunId});return;}
        repath-=delta;if(repath<=0){repath=.15;if(!actor.TrySetAttackApproachDestination(marker.GlobalPosition)){pickup=null;Status="Loot is currently unreachable.";}}
    }
    public async Task<bool> Customize(string kind,Guid item,Guid gem,int index,string? name)
    {
        if(kind=="retry"){
            var pending=training?customJournal.Load():deathJournal.Load()??journal.Load()??customJournal.Load();if(pending is null)return false;
            var destination=customJournal.Load()?.OperationId==pending.OperationId?customJournal:!training&&deathJournal.Load()?.OperationId==pending.OperationId?deathJournal:journal;
            if(session.AdvancedRejectedOperation==pending.OperationId){destination.Acknowledge(pending.OperationId);Status="Definitively rejected operation discarded; read current state before choosing again.";return await session.RefreshAsync(lifetime.Token);}
            return await Send(pending,destination);
        }
        return await Send(Command(kind,item,gem,index,name),customJournal);
    }
    public async Task<bool> AdvanceEncounter(){if(training||!encounter)return false;if(journal.Load() is not null||deathJournal.Load() is not null||customJournal.Load() is not null){Status="Confirm the previous save first: open your pack and choose Retry save.";return false;}var run=session.AdvancedState?.Runs.SingleOrDefault(r=>r.Current);if(run is null)return false;if(run.Spawns.Any(s=>!s.Defeated))return true;if(session.AdvancedState!.Drops.Any(d=>d.RunId==run.Id&&!d.Claimed)){Status="Collect the glowing ground loot before starting the next encounter.";return false;}return await Send(Command("advance"));}
    public override void _ExitTree(){lifetime.Cancel();if(GodotObject.IsInstanceValid(actor)&&actor.TryConsumeWorldClick?.Target==this)actor.TryConsumeWorldClick=previousClick;if(GodotObject.IsInstanceValid(enemy))enemy.GetNode<HealthComponent>("Health").Died-=OnDefeat;if(pack.AdvancedCommand?.Target==this)pack.AdvancedCommand=null;lifetime.Dispose();}
}
