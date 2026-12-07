#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Ashenfall.Characters;
using Ashenfall.Combat;
using Ashenfall.Domain;
using Ashenfall.Enemies;
using Ashenfall.Inventory;
using Ashenfall.Loot;
using Ashenfall.UI;
using Godot;
namespace Ashenfall.Validation;
/// <summary>Own synthetic loopback server and typed copy/commit store. Never PostgreSQL or real API credentials.</summary>
public partial class AdvancedGameplayValidation:Node
{
 readonly AdvancedSyntheticStore store=new();readonly CancellationTokenSource life=new();TcpListener server=null!;Task? serving;string token=Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
 CharacterPersistencePreview preview=null!;InventorySession session=null!;Node world=null!;int checks,commands;int initialItemCount;int stateDelay;
 void Check(bool ok,string text){if(!ok)throw new InvalidOperationException(text);checks++;GD.Print("PASS advanced: "+text);}
 async Task Ticks(int n){for(int i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
 async Task Until(Func<bool> done,int n=1800){for(int i=0;i<n;i++){if(done())return;await Ticks(1);await Task.Delay(1);}throw new InvalidOperationException("Advanced synthetic condition timed out; "+session?.Status);}
 async Task Serve(){try{while(!life.IsCancellationRequested){using var peer=await server.AcceptTcpClientAsync(life.Token);await using var stream=peer.GetStream();using var reader=new StreamReader(stream,Encoding.UTF8,false,8192,true);var first=(await reader.ReadLineAsync(life.Token))!.Split(' ');int size=0;bool auth=false;string? header;while(!string.IsNullOrEmpty(header=await reader.ReadLineAsync(life.Token))){if(header.StartsWith("Content-Length:",StringComparison.OrdinalIgnoreCase))size=int.Parse(header[(header.IndexOf(':')+1)..]);if(header.StartsWith("X-Ashenfall-Dev-Token:",StringComparison.OrdinalIgnoreCase))auth=header[(header.IndexOf(':')+1)..].Trim()==token;}var chars=new char[size];int read=0;while(read<size)read+=await reader.ReadAsync(chars.AsMemory(read,size-read),life.Token);int code=200;string body;
  try{if(!auth){code=401;body="{}";}else if(first[0]=="GET"){if(first[1].Contains("advanced/state")&&stateDelay>0)await Task.Delay(stateDelay,life.Token);body=first[1].Contains("advanced/state")?AdvancedCodec.Write(store.Read()):AdvancedCodec.Write(store.Snapshot.Session);}
  else if(first[0]=="POST"){commands++;var r=AdvancedCodec.Read<AdvancedCommand>(new string(chars));var outcome=await store.Execute(r);body=AdvancedCodec.Write(outcome);}
  else {var r=System.Text.Json.JsonSerializer.Deserialize<EquipmentSetRequest>(new string(chars),AdvancedCodec.Options)!;body=AdvancedCodec.Write(store.Equipment(r));}}
  catch(AdvancedConflictException e){code=409;body="{\"code\":\""+e.Code+"\"}";}catch(Exception){code=503;body="{}";}
  var bytes=Encoding.UTF8.GetBytes(body);await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {code} OK\r\nContent-Type: application/json\r\nContent-Length: {bytes.Length}\r\nConnection: close\r\n\r\n"),life.Token);await stream.WriteAsync(bytes,life.Token);
 }}catch(OperationCanceledException){}catch(SocketException){}catch(ObjectDisposedException){}}
 async Task Load(bool training=false){if(preview is not null){RemoveChild(preview);preview.QueueFree();await Ticks(4);}System.Environment.SetEnvironmentVariable("ASHENFALL_PREVIEW_TRAINING",training?"1":null);preview=GD.Load<PackedScene>("res://scenes/world/CharacterPersistencePreview.tscn").Instantiate<CharacterPersistencePreview>();AddChild(preview);await Until(()=>preview.GetNodeOrNull<Node>("AshenfallDwarfPlayableDemo") is not null);Bind();await Ticks(30);}
 void Bind(){world=preview.GetNode("AshenfallDwarfPlayableDemo");session=(InventorySession)typeof(CharacterPersistencePreview).GetField("_inventorySession",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(preview)!;}
 InventoryWindow Pack=>preview.GetNode<InventoryWindow>("InventoryWindow");
 async Task Enter(){Pack.BeginEncounter!();await Until(()=>preview.PinnedSnapshot is not null);Bind();await Until(()=>session.AdvancedState?.Runs.Any(r=>r.Current)==true||System.Environment.GetEnvironmentVariable("ASHENFALL_PREVIEW_TRAINING")=="1");await Ticks(20);}
 sealed class CaptureRandom:ICombatRandom{public int NextIntInclusive(int a,int b)=>a;public double NextUnit()=>.99;}
 public override void _Ready(){Engine.PhysicsTicksPerSecond=60;Run();}
 async void Run(){try{
  server=new(IPAddress.Loopback,0);server.Start();serving=Serve();System.Environment.SetEnvironmentVariable("ASHENFALL_CATALOG_API_URL",null);System.Environment.SetEnvironmentVariable("ASHENFALL_CHARACTER_API_URL",$"http://127.0.0.1:{((IPEndPoint)server.LocalEndpoint).Port}/");System.Environment.SetEnvironmentVariable("ASHENFALL_CHARACTER_DEV_TOKEN",token);System.Environment.SetEnvironmentVariable("ASHENFALL_CHARACTER_ID",store.Snapshot.Session.Character.Id.ToString());
  if(OS.GetCmdlineUserArgs().Any(a=>a is "--approved-sword-checks" or "--approved-sword-capture")){await RunApprovedSwordValidation(OS.GetCmdlineUserArgs().Contains("--approved-sword-capture"));return;}
  if(OS.GetCmdlineUserArgs().Any(a=>a is "--equipment-capture" or "--equipment-checks" or "--polish-capture" or "--polish-checks" or "--sword-quality-checks" or "--sword-quality-capture" or "--sword-edge-checks" or "--sword-edge-capture" or "--vertical-sword-checks" or "--vertical-sword-capture")){await RunEquipmentValidation(OS.GetCmdlineUserArgs().Any(a=>a is "--equipment-capture" or "--polish-capture" or "--sword-quality-capture" or "--sword-edge-capture" or "--vertical-sword-capture"));return;}
  bool readability=OS.GetCmdlineUserArgs().Contains("--readability-capture");
  if(readability){
   var state=store.Snapshot;var b=state.Session;var f=AdvancedFixture.Create();var generated=new System.Collections.Generic.List<GeneratedItem>();
   foreach(var rarity in EquipmentGeneration.Rarities){var generator=f.Policy.Generators[0] with{InitialLevel=new(1,1),Rarities=f.Policy.Generators[0].Rarities.Where(r=>r.Id==rarity).ToArray()};generated.Add(EquipmentGeneration.Generate(generator,new CaptureRandom(),Guid.NewGuid()));}
   foreach(var family in new[]{"strength","vitality","critical_chance"}){var generator=f.Policy.Generators[1] with{GemTag=family,BaseStats=[new(family,"flat",new(3,3))]};generated.Add(EquipmentGeneration.Generate(generator,new CaptureRandom(),Guid.NewGuid()));}
   var levels=Enumerable.Range(1,20).Select(l=>b.Progression.Single(p=>p.Level==Math.Min(l,2)) with{Level=l,RequiredTotalXp=50L*l*(l-1),HealthBonus=l<3?b.Progression.Single(p=>p.Level==l).HealthBonus:5+3*(l-2),DamageBonus=l<3?b.Progression.Single(p=>p.Level==l).DamageBonus:2+(l-2)/2}).ToArray();
   b=b with{Progression=levels,Character=b.Character with{Values=b.Character.Values with{Experience=275}},Items=b.Items.Concat(generated.Select(g=>new SessionItem(g.GenerationId,g.DefinitionId,g.DefinitionId,1,1))).ToArray(),Advanced=b.Advanced! with{Instances=b.Advanced.Instances.Concat(generated.Select(g=>new ItemInstanceState(g.GenerationId,g,0,g.Kind=="gem"?InventoryPresentation.Title(g.GemTag!)+" shard":InventoryPresentation.Title(g.Rarity)+" sword",1))).ToArray()}};
   store.Restore(AdvancedCodec.Write(state with{Session=AdvancedGameplay.Recalculate(b)}));
  }
  await Load();initialItemCount=store.Snapshot.Session.Items.Count;Check(session.Game!.State.Advanced is not null,"actual preview initializes advanced bootstrap");var initialLegacy=store.Snapshot.Session.Items.Single(i=>i.OwnedItemId==PhysicalSessionFixture.Axe);Check(store.Snapshot.Session.Advanced!.Instances.All(i=>i.OwnedItemId!=initialLegacy.OwnedItemId),"legacy equipment is not randomized");
  Pack.SetOpen(true);var health=world.GetNode<HealthComponent>("World/FutureActors/Player/Health");health.ApplyDamage(7);int hp=health.CurrentHealth;
  var selectedInspector=(AdvancedEquipmentPanel)Pack.FindChild("ItemInspector",true,false);selectedInspector.SelectItem(AdvancedFixture.StartingSword);
  var nameInput=(LineEdit)selectedInspector.FindChild("CustomItemName",true,false);nameInput.GrabFocus();Input.ParseInputEvent(new InputEventKey{Keycode=Key.I,PhysicalKeycode=Key.I,Unicode='i',Pressed=true});await Ticks(2);Check(Pack.IsOpen,"typing I in a name does not close inventory or release gameplay input");nameInput.ReleaseFocus();
  if(OS.GetCmdlineUserArgs().Contains("--ux-capture")||readability){
   var inspector=(AdvancedEquipmentPanel)Pack.FindChild("ItemInspector",true,false);inspector.SelectItem(AdvancedFixture.StartingSword);
   foreach(var size in new[]{new Vector2I(1280,800),new Vector2I(1024,768),new Vector2I(1600,900)}){
    GetWindow().Size=size;await Ticks(20);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
    var packRect=((ScrollContainer)Pack.FindChild("PackScroll",true,false)).GetGlobalRect();var inspectorRect=inspector.GetGlobalRect();Check(packRect.End.X<=inspectorRect.Position.X&&inspectorRect.End.X<=GetViewport().GetVisibleRect().End.X,"separate bounded inventory/inspection at "+size);
    if(readability&&size.X==1280){var image=GetViewport().GetTexture().GetImage();image.Convert(Image.Format.Rgba8);var pixels=image.GetData();foreach(var hex in new[]{"E5E7EB","3399FF","C05CFF","FFBC38","FF4141","398CFF","2CDB70"}){var color=new Color(hex);int count=0;for(int pixel=0;pixel<pixels.Length;pixel+=4)if(Math.Abs(pixels[pixel]-color.R8)<=2&&Math.Abs(pixels[pixel+1]-color.G8)<=2&&Math.Abs(pixels[pixel+2]-color.B8)<=2)count++;Check(count>20,"rendered palette "+hex+" visible in "+count+" pixels");}}
    GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath($"res://docs/architecture/images/09D4_4_inventory_{size.X}x{size.Y}.png"));
   }
   GetWindow().Size=new(1280,800);await Ticks(20);
   ((ScrollContainer)inspector.FindChild("InspectorScroll",true,false)).ScrollVertical=10000;await Ticks(10);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
   GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://docs/architecture/images/09D4_4_sockets.png"));
   var filter=(OptionButton)Pack.FindChild("InventoryFilter",true,false);filter.Select(2);filter.EmitSignal(OptionButton.SignalName.ItemSelected,2L);inspector.SelectItem(readability?store.Snapshot.Session.Advanced!.Instances.First(i=>i.Generated?.GemTag=="strength").OwnedItemId:AdvancedFixture.StartingGem);await Ticks(20);((ScrollContainer)inspector.FindChild("InspectorScroll",true,false)).ScrollVertical=0;await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
   GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://docs/architecture/images/09D4_4_gems.png"));
   filter.Select(0);filter.EmitSignal(OptionButton.SignalName.ItemSelected,0L);inspector.SelectItem(PhysicalSessionFixture.Sword);await Ticks(20);((ScrollContainer)inspector.FindChild("InspectorScroll",true,false)).ScrollVertical=10000;await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
   GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://docs/architecture/images/09D4_4_comparison.png"));
   var hoverSlot=Pack.FindChildren("*","",true,false).OfType<InventoryItemSlot>().First(s=>s.TargetSlot is null&&s.Item?.OwnedItemId==AdvancedFixture.StartingGem);var hover=hoverSlot.GetGlobalRect().GetCenter();Input.ParseInputEvent(new InputEventMouseMotion{Position=hover,GlobalPosition=hover});await ToSignal(GetTree().CreateTimer(1),SceneTreeTimer.SignalName.Timeout);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
   GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://docs/architecture/images/09D4_4_tooltip.png"));
   Pack.SetOpen(false);await Enter();await Ticks(20);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
   GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://docs/architecture/images/09D4_4_gameplay_xp.png"));
   if(readability){
    world.GetNode<EnemyController>("FallenGuardian").AttacksEnabled=false;world.GetNode<HealthComponent>("FallenGuardian/Health").ApplyDamage(100000);
    await Until(()=>store.Snapshot.Session.Character.Values.Experience==300&&!session.AdvancedBusy);await Ticks(20);
    var rewards=preview.GetChildren().OfType<EncounterRewardCoordinator>().Single();Check(rewards.Status.Contains("Character level up! Level 3"),"visible character level-up feedback after an authoritative reward");Check(CharacterExperienceProgress.Calculate(session.Game!.State.Character.Values.Experience,session.Game.State.Progression).Level==3,"HUD progresses to level 3 from shared authoritative thresholds");
    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://docs/architecture/images/09D4_4_level_up.png"));
   }
   GD.Print("UX rendered captures complete.");GetTree().Quit();return;
  }
  Check(await Pack.AdvancedCommand!("rename",AdvancedFixture.StartingSword,Guid.Empty,0,"Cinder edge"),"rename through typed authenticated transport");Check(session.Confirmed!.Items.Single(i=>i.OwnedItemId==AdvancedFixture.StartingSword).DisplayName=="Cinder edge","instance name visible in inventory");
  var inspection=session.Confirmed.Items.Single(i=>i.OwnedItemId==AdvancedFixture.StartingSword).Inspection!;Check(inspection.Contains("item level")&&inspection.Contains("Sockets")&&inspection.Contains("Original base"),"inspection exposes generation/progression/socket data");
  int beforeArmor=health.PhysicalDefense!.Armor;var socketTarget=selectedInspector.FindChildren("*","",true,false).OfType<GemSocketTarget>().First();var gemDrag=new Godot.Collections.Dictionary{{"owned_id",AdvancedFixture.StartingGem.ToString()}};
  Check(socketTarget._CanDropData(Vector2.Zero,gemDrag),"socket drop target accepts the compatible loose gem");Check(!socketTarget._CanDropData(Vector2.Zero,new Godot.Collections.Dictionary{{"owned_id",Guid.NewGuid().ToString()}}),"socket drop target rejects unowned gem identities");socketTarget._DropData(Vector2.Zero,gemDrag);await Until(()=>!session.AdvancedBusy&&store.Snapshot.Session.Advanced!.Sockets.Any(s=>s.GemId==AdvancedFixture.StartingGem));await Ticks(3);
  Check(!session.Confirmed.Items.Any(i=>i.OwnedItemId==AdvancedFixture.StartingGem)&&health.PhysicalDefense.Armor>beforeArmor,"socketed gem unavailable in pack and modifies equipped defense");Check(health.CurrentHealth==hp,"socket/name reconciliation does not heal");
  Check(await Pack.AdvancedCommand("extract",AdvancedFixture.StartingSword,AdvancedFixture.StartingGem,0,null),"gem extraction succeeds");Check(session.Confirmed!.Items.Any(i=>i.OwnedItemId==AdvancedFixture.StartingGem)&&health.PhysicalDefense.Armor==beforeArmor,"same gem returns to inventory and modifiers revert");
  Check(await Pack.AdvancedCommand("rename",AdvancedFixture.StartingSword,Guid.Empty,0,null),"restore original item display name");Pack.SetOpen(false);
  await Enter();var run=store.Snapshot.Runs.Single(r=>r.Current).Id;var enemy=world.GetNode<EnemyController>("FallenGuardian");enemy.AttacksEnabled=false;var actor=world.GetNode<PlayerController>("World/FutureActors/Player");var melee=world.GetNode<PlayerMeleeController>("PlayerMelee");var enemyHealth=enemy.GetNode<HealthComponent>("Health");
  while(enemyHealth.IsAlive){await Until(()=>melee.CadenceRemaining<=.00001);var back=GetViewport().GetCamera3D().GlobalBasis.Z;back.Y=0;actor.GlobalPosition=enemy.GlobalPosition+back.Normalized()*1.1f;actor.Velocity=Vector3.Zero;int sequence=melee.AttackSequence;Check(melee.IssueAttack(enemy.GetNode<MeleeTarget>("MeleeTarget")),"real player attack committed against Guardian");await Until(()=>melee.ImpactSequence>sequence);}
  await Until(()=>store.Snapshot.Session.Character.Values.Experience==125&&!session.AdvancedBusy);Check(store.Snapshot.Session.Advanced!.Instances.Single(i=>i.OwnedItemId==AdvancedFixture.StartingSword).Experience==10,"equipped sword gains independent item XP");Check(store.Snapshot.Session.Advanced.Instances.Single(i=>i.OwnedItemId==AdvancedFixture.StartingShield).Experience==10,"eligible equipped armor also gains XP");Check(store.Snapshot.Session.Advanced.Instances.Single(i=>i.OwnedItemId==AdvancedFixture.SpareSword).Experience==0,"unequipped instance gains no XP");
  var drop=store.Snapshot.Drops.Single();var generationHash=AdvancedCodec.Hash(drop.Item);Check(!drop.Claimed&&world.GetChildren().OfType<GroundLootMarker>().Any(m=>m.State.Id==drop.Id),"defeat materializes persistent typed ground loot and actual marker");
  await Load();await Enter();Check(store.Snapshot.Runs.Single(r=>r.Current).Id==run&&store.Snapshot.Session.Character.Values.Experience==125,"reload resumes same run without new reward");enemy=world.GetNode<EnemyController>("FallenGuardian");Check(!enemy.GetNode<HealthComponent>("Health").IsAlive,"confirmed defeated Guardian stays defeated on resume");
  var marker=world.GetChildren().OfType<GroundLootMarker>().Single(m=>m.State.Id==drop.Id);var camera=GetViewport().GetCamera3D();var point=camera.UnprojectPosition(marker.GlobalPosition+Vector3.Up*.3f);GetViewport().PushInput(new InputEventMouseButton{ButtonIndex=MouseButton.Left,Pressed=true,Position=point,GlobalPosition=point},true);GetViewport().PushInput(new InputEventMouseButton{ButtonIndex=MouseButton.Left,Pressed=false,Position=point,GlobalPosition=point},true);
  await Until(()=>store.Snapshot.Drops[0].Claimed&&!session.AdvancedBusy);Check(store.Snapshot.Session.Items.Count==initialItemCount+1,"actual world click approaches and picks up exactly one owned instance");Check(generationHash==AdvancedCodec.Hash(store.Snapshot.Session.Advanced!.Instances.Single(i=>i.OwnedItemId==drop.Item.GenerationId).Generated),"pickup preserves exact pre-generated properties");
  Check(await session.ChangeAsync(drop.Item.GenerationId,"main_hand"),"generated loot equips through existing local inventory rules");await session.SynchronizeAsync();Check(session.Synchronization!.Bankable,"generated equipment uses normal equipment-set persistence");
  await Load();Check(session.Game!.State.Equipment.Any(e=>e.OwnedItemId==drop.Item.GenerationId),"reload retains equipped generated identity");Check(session.Confirmed!.Items.Single(i=>i.OwnedItemId==AdvancedFixture.StartingSword).Inspection!.Contains("XP 10"),"item progression survives reload");
  await Enter();var coordinator=preview.GetChildren().OfType<EncounterRewardCoordinator>().Single();Check(await coordinator.AdvanceEncounter(),"explicit advancement creates the next durable encounter only after pickup");
  stateDelay=300;await Load();Pack.BeginEncounter!();await Until(()=>preview.PinnedSnapshot is not null);Bind();world.GetNode<HealthComponent>("FallenGuardian/Health").ApplyDamage(100000);await Until(()=>store.Snapshot.Session.Character.Values.Experience==150&&!session.AdvancedBusy);stateDelay=0;Check(store.Snapshot.Runs.Count==2,"death during delayed initialization is retained and old encounter remains archived");
  int receipts=store.Snapshot.Receipts.Count;store.RewardsEnabled=false;await Load(true);await Enter();world.GetNode<HealthComponent>("FallenGuardian/Health").ApplyDamage(100000);await Ticks(30);Check(store.Snapshot.Session.Character.Values.Experience==150&&store.Snapshot.Receipts.Count==receipts,"training death generates no XP, loot or reward receipt");
  using(var http=PersistedCharacterClient.CreateHttpClient()){var client=new PersistedCharacterClient(http);bool rejected=false;try{await client.SendAdvancedAsync(new Uri(System.Environment.GetEnvironmentVariable("ASHENFALL_CHARACTER_API_URL")!),token,store.Snapshot.Session.Character.Id,AdvancedFixture.Command(store.Snapshot,"defeat"));}catch(AdvancedTransportException){rejected=true;}Check(rejected&&store.Snapshot.Receipts.Count==receipts,"training server rejects forged normal reward command");}
  GD.Print($"ADVANCED GAMEPLAY PASSED: {checks} checks; synthetic advanced commands {commands}; no database");RemoveChild(preview);preview.QueueFree();await Ticks(4);GetTree().Quit();
 }catch(Exception e){GD.PushError("ADVANCED GAMEPLAY FAILED: "+e);GetTree().Quit(1);}finally{life.Cancel();server?.Stop();}}
}
