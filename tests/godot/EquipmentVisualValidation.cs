#nullable enable
using System;
using System.Linq;
using System.Threading.Tasks;
using Ashenfall.Characters;
using Ashenfall.Combat;
using Ashenfall.Domain;
using Ashenfall.Enemies;
using Ashenfall.Inventory;
using Ashenfall.UI;
using Godot;
namespace Ashenfall.Validation;
public partial class AdvancedGameplayValidation
{
 async Task RunEquipmentValidation(bool render)
 {
  bool polish=OS.GetCmdlineUserArgs().Any(a=>a is "--polish-capture" or "--polish-checks" or "--sword-quality-checks" or "--sword-quality-capture" or "--sword-edge-checks" or "--sword-edge-capture" or "--vertical-sword-checks" or "--vertical-sword-capture");string imagePrefix=OS.GetCmdlineUserArgs().Contains("--vertical-sword-capture")?"09D4_9_":OS.GetCmdlineUserArgs().Contains("--sword-edge-capture")?"09D4_8_":OS.GetCmdlineUserArgs().Contains("--sword-quality-capture")?"09D4_7_":polish?"09D4_6_":"09D4_5_";
  var f=AdvancedFixture.Create();var b=store.Snapshot.Session;
  var hostPolicy=f.Policy.Generators[0] with{Version="visual-acceptance-sword",InitialLevel=new(1,1),AllowedGemTags=["strength","vitality","critical_chance"],Rarities=f.Policy.Generators[0].Rarities.Where(r=>r.Id=="legendary").ToArray()};
  var host=EquipmentGeneration.Generate(hostPolicy,new CaptureRandom(),AdvancedFixture.StartingSword);
  var gems=new[]{"strength","vitality","critical_chance"}.Select((family,i)=>EquipmentGeneration.Generate(f.Policy.Generators[1] with{Version="visual-"+family,GemTag=family,BaseStats=[new(family,"flat",new(3,3))]},new CaptureRandom(),i==0?AdvancedFixture.StartingGem:Guid.NewGuid())).ToArray();
  var instances=b.Advanced!.Instances.Where(i=>i.OwnedItemId!=AdvancedFixture.StartingGem&&i.OwnedItemId!=AdvancedFixture.StartingSword).Append(new(AdvancedFixture.StartingSword,host,0,null,1)).Concat(gems.Select(g=>new ItemInstanceState(g.GenerationId,g,0,InventoryPresentation.Title(g.GemTag!)+" shard",1))).ToArray();
  var additional=gems.Where(g=>b.Items.All(i=>i.OwnedItemId!=g.GenerationId)).Select(g=>new SessionItem(g.GenerationId,g.DefinitionId,g.DefinitionId,1,1));
  b=AdvancedGameplay.Recalculate(b with{Progression=Enumerable.Range(1,20).Select(l=>b.Progression.Single(p=>p.Level==Math.Min(l,2)) with{Level=l,RequiredTotalXp=50L*l*(l-1),HealthBonus=l<3?b.Progression.Single(p=>p.Level==l).HealthBonus:5+3*(l-2),DamageBonus=l<3?b.Progression.Single(p=>p.Level==l).DamageBonus:2+(l-2)/2}).ToArray(),Items=b.Items.Concat(additional).ToArray(),Advanced=new(1,instances,[])});store.Restore(AdvancedCodec.Write(store.Snapshot with{Session=b}));
  await Load();GetWindow().Size=new(1280,800);await Ticks(20);Pack.SetOpen(true);
  var inspector=(AdvancedEquipmentPanel)Pack.FindChild("ItemInspector",true,false);inspector.SelectItem(AdvancedFixture.StartingSword);
  async Task Capture(string name,int settle=10){if(!render)return;await Ticks(settle);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://docs/architecture/images/"+imagePrefix+name+".png"));}
  var actor=world.GetNode<PlayerController>("World/FutureActors/Player");var initialPosition=actor.GlobalPosition;int initialAttackSequence=world.GetNode<PlayerMeleeController>("PlayerMelee").AttackSequence;
  foreach(var item in session.Confirmed!.Items){Check(EquipmentIconLibrary.Texture(item) is not null,"replaceable icon resource exists for "+EquipmentIconLibrary.Key(item));if(item.IsGem)Check(InventoryItemSlot.Border(item)==InventoryItemSlot.Content(item),"gem attribute border equals glyph color independently of rarity");}
  await Capture("inventory");
  var scroll=(ScrollContainer)inspector.FindChild("InspectorScroll",true,false);scroll.ScrollVertical=10000;await Ticks(10);
  GemSocketTarget Socket()=>inspector.FindChildren("*","",true,false).OfType<GemSocketTarget>().First();
  InventoryItemSlot Loose()=>Pack.FindChildren("*","",true,false).OfType<InventoryItemSlot>().Single(s=>s.TargetSlot is null&&s.Item?.OwnedItemId==AdvancedFixture.StartingGem);
  async Task Drag(Control source,Control target,bool cancel=false){var from=source.GetGlobalRect().GetCenter();var to=target.GetGlobalRect().GetCenter();void Send(InputEvent e)=>GetViewport().PushInput(e,true);
   Send(new InputEventMouseMotion{Position=from,GlobalPosition=from});Send(new InputEventMouseButton{Position=from,GlobalPosition=from,ButtonIndex=MouseButton.Left,Pressed=true});await Ticks(3);
   Send(new InputEventMouseMotion{Position=from+new Vector2(22,0),GlobalPosition=from+new Vector2(22,0),Relative=new(22,0),ButtonMask=MouseButtonMask.Left});await Ticks(3);
   if(cancel)to=new Vector2(12,12);
   Send(new InputEventMouseMotion{Position=to,GlobalPosition=to,Relative=to-from,ButtonMask=MouseButtonMask.Left});await Ticks(3);
   if(!cancel&&target is GemSocketTarget socket)Check(socket.DropHighlighted,"compatible empty socket highlights during native dragging");
   Send(new InputEventMouseButton{Position=to,GlobalPosition=to,ButtonIndex=MouseButton.Left,Pressed=false});await Ticks(5);
  }
  var wrong=new Godot.Collections.Dictionary{{"owned_id",Guid.NewGuid().ToString()}};int beforeCommands=commands;
  Check(!Socket()._CanDropData(Vector2.Zero,wrong),"unowned gem drop rejected");Socket()._DropData(Vector2.Zero,wrong);await Ticks(2);Check(commands==beforeCommands,"invalid gem drop sends no command");
  var loose=Loose();
  await Drag(loose,Socket(),true);Check(commands==beforeCommands&&!session.AdvancedBusy,"cancelled drag changes no state");
  var generation=AdvancedCodec.Hash(store.Snapshot.Session.Advanced!.Instances.Single(i=>i.OwnedItemId==AdvancedFixture.StartingGem).Generated);
  await Drag(Loose(),Socket());await Until(()=>!session.AdvancedBusy&&store.Snapshot.Session.Advanced!.Sockets.Any(s=>s.GemId==AdvancedFixture.StartingGem));await Ticks(5);
  Check(actor.GlobalPosition.DistanceTo(initialPosition)<.01f&&!actor.InputEnabled&&world.GetNode<PlayerMeleeController>("PlayerMelee").AttackSequence==initialAttackSequence,"gem dragging cannot issue world movement or attack input");
  Check(session.Game!.State.EffectiveStats.Strength==3,"confirmed insertion immediately refreshes authoritative stats");
  scroll.ScrollVertical=10000;await Ticks(8);await Capture("sockets");
  var occupied=Socket();Check(occupied.SocketGem==AdvancedFixture.StartingGem,"occupied socket retains exact gem identity");
  var destination=Pack.FindChildren("*","",true,false).OfType<InventoryItemSlot>().First(s=>s.TargetSlot is null&&s.Item is null);
  await Drag(occupied,destination);await Until(()=>!session.AdvancedBusy&&store.Snapshot.Session.Advanced!.Sockets.All(s=>s.GemId!=AdvancedFixture.StartingGem));
  Check(session.Confirmed!.Items.Count(i=>i.OwnedItemId==AdvancedFixture.StartingGem)==1&&AdvancedCodec.Hash(store.Snapshot.Session.Advanced!.Instances.Single(i=>i.OwnedItemId==AdvancedFixture.StartingGem).Generated)==generation,"native extraction returns exactly the same gem/properties once");
  Check(session.Game!.State.EffectiveStats.Strength==0,"confirmed extraction removes the same modifier");
  if(polish){
   await Ticks(8);scroll.ScrollVertical=10000;await Ticks(4);
   Check(inspector.FindChildren("SocketExtract","Button",true,false).Count==0,"empty sockets have no extraction X");
   var startCommands=commands;await Drag(Loose(),Socket());await Until(()=>!session.AdvancedBusy&&store.Snapshot.Session.Advanced!.Sockets.Any(s=>s.GemId==AdvancedFixture.StartingGem));await Ticks(5);scroll.ScrollVertical=10000;await Ticks(5);
   destination=Pack.FindChildren("*","",true,false).OfType<InventoryItemSlot>().First(s=>s.TargetSlot is null&&s.Item is null);var x=Socket().GetNode<Button>("SocketExtract");await Drag(x,destination,true);Check(commands==startCommands+1&&Socket().SocketGem==AdvancedFixture.StartingGem,"drag starting at X and leaving cancels extraction");
   var point=x.GetGlobalRect().GetCenter();stateDelay=250;int beforeX=commands;
   GetViewport().PushInput(new InputEventMouseMotion{Position=point,GlobalPosition=point},true);GetViewport().PushInput(new InputEventMouseButton{Position=point,GlobalPosition=point,ButtonIndex=MouseButton.Left,Pressed=true},true);GetViewport().PushInput(new InputEventMouseButton{Position=point,GlobalPosition=point,ButtonIndex=MouseButton.Left,Pressed=false},true);
   GetViewport().PushInput(new InputEventMouseButton{Position=point,GlobalPosition=point,ButtonIndex=MouseButton.Left,Pressed=true},true);GetViewport().PushInput(new InputEventMouseButton{Position=point,GlobalPosition=point,ButtonIndex=MouseButton.Left,Pressed=false},true);await Ticks(2);
   Check(session.AdvancedBusy&&inspector.FindChildren("*","",true,false).OfType<GemSocketTarget>().All(s=>s.Disabled),"conflicting sockets disabled while X extraction awaits confirmation");
   await Until(()=>!session.AdvancedBusy&&store.Snapshot.Session.Advanced!.Sockets.All(s=>s.GemId!=AdvancedFixture.StartingGem));stateDelay=0;
   Check(commands==beforeX+1&&session.Confirmed!.Items.Count(i=>i.OwnedItemId==AdvancedFixture.StartingGem)==1,"native X click plus duplicate activation sends exactly one extraction");
   Check(AdvancedCodec.Hash(store.Snapshot.Session.Advanced!.Instances.Single(i=>i.OwnedItemId==AdvancedFixture.StartingGem).Generated)==generation&&session.Game!.State.EffectiveStats.Strength==0,"X extraction preserves generation and recalculates confirmed stats");
   await Ticks(8);scroll.ScrollVertical=10000;await Ticks(3);await Drag(Loose(),Socket());await Until(()=>!session.AdvancedBusy&&store.Snapshot.Session.Advanced!.Sockets.Any(s=>s.GemId==AdvancedFixture.StartingGem));await Ticks(8);scroll.ScrollVertical=10000;await Ticks(3);
   store.LoseResponseAfterCommit=true;var retryX=Socket().GetNode<Button>("SocketExtract");var click=retryX.GetGlobalRect().GetCenter();GetViewport().PushInput(new InputEventMouseMotion{Position=click,GlobalPosition=click},true);GetViewport().PushInput(new InputEventMouseButton{Position=click,GlobalPosition=click,ButtonIndex=MouseButton.Left,Pressed=true},true);GetViewport().PushInput(new InputEventMouseButton{Position=click,GlobalPosition=click,ButtonIndex=MouseButton.Left,Pressed=false},true);
   await Until(()=>!session.AdvancedBusy&&!store.LoseResponseAfterCommit);await Ticks(8);
   Check(!inspector.CustomizationAvailable&&Socket().Disabled&&session.Game!.State.Advanced!.Sockets.Any(s=>s.GemId==AdvancedFixture.StartingGem),"lost acknowledgment keeps socket actions disabled and original pending intent");int receipts=store.Snapshot.Receipts.Count;long revision=store.Snapshot.Session.Character.Revision;
   Check(await Pack.AdvancedCommand!("retry",Guid.Empty,Guid.Empty,0,null),"retry reconciles the original extraction receipt");await Ticks(8);
   Check(store.Snapshot.Receipts.Count==receipts&&store.Snapshot.Session.Character.Revision==revision&&session.Confirmed!.Items.Count(i=>i.OwnedItemId==AdvancedFixture.StartingGem)==1&&inspector.CustomizationAvailable,"receipt replay restores one original gem without a second mutation");
   var guard=DwarfSwordMotion.Sample(0,.774f,1.4f,false,0,0,true);var walk=DwarfSwordMotion.Sample(0,.774f,1.4f,false,1,0,true);
   Check(guard.Blade.Z<-.45f&&guard.Blade.Y>.8f,"sword guard points forward/up with articulated retarget");Check(walk.ShieldYaw>1.4f&&walk.LeftGrip.X<-.4f,"walking shield faces outward at the character side");
   Check((DwarfSwordMotion.HandBasis(guard)*DwarfSwordMotion.SwordMount*Vector3.Up).AngleTo(guard.Blade)<.001f,"wrist and sword retain the same grip axis");
   Vector3 BladeAt(float t)=>DwarfSwordMotion.Sample(.774f*t,.774f,1.4f,true,0,0,true).Blade;
   Check(BladeAt(.90f).AngleTo(BladeAt(.99f))/.09f>1.5f*BladeAt(.15f).AngleTo(BladeAt(.25f))/.10f,"strike accelerates beyond the initial preparation");
   foreach(bool hasShield in new[]{false,true}){bool finite=true;for(int n=0;n<=200;n++){var sample=DwarfSwordMotion.Sample(1.4f*n/200,.774f,1.4f,true,0,0,hasShield);finite&=sample.RightGrip.IsFinite()&&sample.Blade.IsFinite()&&sample.Torso.IsFinite()&&sample.RightGrip.Y+.84f*sample.Blade.Y>.03f;}Check(finite,"finite, above-ground sword poses with shield="+hasShield);}
   var wind=DwarfSwordMotion.Sample(.774f*.70f,.774f,1.4f,true,0,0,true);var strike=DwarfSwordMotion.Sample(.774f,.774f,1.4f,true,0,0,true);Check(wind.RightGrip.Y>guard.RightGrip.Y+.15f&&wind.Torso.X>0&&strike.Torso.X<0&&Mathf.Abs(wind.RightGrip.X-strike.RightGrip.X)<.002f,"raised windup and forward torso inclination accompany the vertical strike at supplied impact");
  }
  Pack.SetOpen(false);await Enter();actor=world.GetNode<PlayerController>("World/FutureActors/Player");world.GetNode<EnemyController>("FallenGuardian").AttacksEnabled=false;
  var melee=world.GetNode<PlayerMeleeController>("PlayerMelee");
  EquipmentPresentationController Visual()=>world.GetNode<EquipmentPresentationController>("EquipmentPresentation");
  async Task Change(Guid item,string? slot){Check(await session.ChangeAsync(item,slot),"equipment transition accepted");await session.SynchronizeAsync();await Ticks(4);}
  await Change(AdvancedFixture.StartingShield,null);await Change(PhysicalSessionFixture.Axe,"main_hand");
  Check(Visual().MainVisual=="dwarf_battle_axe"&&!Visual().ShieldVisible&&!Visual().SwordVisible,"axe preserves original two-hand visual and removes off-hand/sword");
  var presenter=world.GetNode<DwarfPlayerPresentation>("DwarfPresentation");var camera=GetViewport().GetCamera3D();
  var facing=camera.GlobalPosition-actor.GlobalPosition;actor.GetNode<Node3D>("Visual").Rotation=new(0,Mathf.Atan2(-facing.X,-facing.Z),0);presenter.ResetMotionTracking();
  async Task GearCapture(string key){if(!key.Contains("attack")){var direction=camera.GlobalPosition-actor.GlobalPosition;actor.GetNode<Node3D>("Visual").Rotation=new(0,Mathf.Atan2(-direction.X,-direction.Z),0);world.GetNode<DwarfPlayerPresentation>("DwarfPresentation").ResetMotionTracking();}await Capture(key+"_gameplay");float old=camera.Size;camera.Size=3.0f;await Capture(key+"_detail");camera.Size=old;}
  async Task PhaseCapture(string key){await Capture(key,0);float old=camera.Size;camera.Size=3;await Capture(key+"_detail",0);camera.Size=old;}
  await GearCapture("axe");
  Check(presenter.Presentation.EquipmentArmPose is null,"two-handed animation retains its approved exact IK path");
  await Change(AdvancedFixture.StartingSword,"main_hand");Check(Visual().SwordVisible&&!presenter.Presentation.OriginalWeapon.Visible&&!Visual().ShieldVisible,"one-hand sword replaces the permanently attached axe");await GearCapture("sword");
  if(polish){var model=presenter.Presentation.GetNode<Node3D>("Model");var nativeSword=presenter.Presentation.HandAttachment(false).GetNode<Node3D>("GuardianSword");var blade=(model.GlobalBasis.Inverse()*nativeSword.GlobalBasis*Vector3.Up).Normalized();GD.Print($"ACTUAL GAMEPLAY GUARD: blade={blade}, target={Visual().CurrentSwordPose.Blade}, hand={model.ToLocal(nativeSword.GlobalPosition)}");Check(blade.Y>.8f&&blade.Z<-.45f,"actual gameplay sword points forward/up through complete presentation adapter");}

  if(polish){
   Check(melee.IssueAttack(null!),"sword-only attack uses the existing command and timing");await Until(()=>melee.State==PlayerMeleeController.MeleeState.Attack);
   float impact=melee.CommittedOffense.Timing.ImpactMs/1000f;await Until(()=>melee.CommittedElapsed>=impact*.65f);await PhaseCapture("sword_only_windup");await Until(()=>melee.CommittedElapsed>=impact);await PhaseCapture("sword_only_strike");
   await Until(()=>melee.State!=PlayerMeleeController.MeleeState.Attack);await Ticks(14);
   Check(melee.IssueAttack(null!),"one-hand cancellation test starts normally");await Until(()=>melee.State==PlayerMeleeController.MeleeState.Attack&&melee.CommittedElapsed>=impact*.25f);var interrupted=Visual().CurrentSwordPose;int oldImpact=melee.ImpactSequence;Input.ActionPress(actor.MoveRightAction);await Ticks(2);
   Check(melee.State!=PlayerMeleeController.MeleeState.Attack&&melee.ImpactSequence==oldImpact&&Visual().CurrentSwordPose.RightGrip.DistanceTo(interrupted.RightGrip)<.13f,"voluntary movement cancels before impact with a smooth visual return");Input.ActionRelease(actor.MoveRightAction);await Ticks(28);

  }
  Input.ActionPress(actor.MoveRightAction);await Ticks(14);Check(world.GetNode<DwarfPlayerPresentation>("DwarfPresentation").ActualHorizontalSpeed>.1f&&Visual().SwordVisible,"one-hand locomotion preserves independent sword attachment");if(OS.GetCmdlineUserArgs().Any(a=>a is "--sword-edge-checks" or "--sword-edge-capture" or "--vertical-sword-checks" or "--vertical-sword-capture")){
   var clock=presenter.Presentation.GetNode<AnimationPlayer>("AnimationPlayer");float previousPhase=0;bool matches=true,oscillates=false;var previousPose=Visual().CurrentSwordPose;float largestStep=0;
   for(int tick=0;tick<36;tick++){await Ticks(1);float phase=(float)typeof(EquipmentPresentationController).GetField("swordGait",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.GetValue(Visual())!;float expected=Mathf.Tau*(float)(clock.CurrentAnimationPosition/clock.GetAnimation("Combat/CombatWalk").Length);matches&=Mathf.Abs(Mathf.AngleDifference(phase,expected))<.35f;oscillates|=Mathf.Abs(Mathf.AngleDifference(phase,previousPhase))>.05f;largestStep=Mathf.Max(largestStep,Visual().CurrentSwordPose.RightGrip.DistanceTo(previousPose.RightGrip));previousPose=Visual().CurrentSwordPose;previousPhase=phase;}
   Check(matches&&oscillates,"sword gait follows the actual existing leg clip within one physics tick");Check(largestStep<.04f,"walking sword motion has no frame discontinuity");
   Input.ActionRelease(actor.MoveRightAction);await Ticks(1);var entry=Visual().CurrentSwordPose;Check(melee.IssueAttack(null!),"walking-to-sword attack uses existing authority");
   float entryStep=0;for(int tick=0;tick<8;tick++){await Ticks(1);var now=Visual().CurrentSwordPose;entryStep=Mathf.Max(entryStep,(now.RightGrip+now.Blade*.72f).DistanceTo(entry.RightGrip+entry.Blade*.72f));entry=now;}Check(entryStep<.12f,"walking-to-attack blend preserves continuous hand and blade pose");
   await Until(()=>melee.CommittedElapsed>=melee.CommittedDuration-.15f);Input.ActionPress(actor.MoveRightAction);float returnStep=0;var returning=Visual().CurrentSwordPose;
   for(int tick=0;tick<16;tick++){await Ticks(1);var now=Visual().CurrentSwordPose;returnStep=Mathf.Max(returnStep,(now.RightGrip+now.Blade*.72f).DistanceTo(returning.RightGrip+returning.Blade*.72f));returning=now;}Check(returnStep<.12f,"late recovery-to-locomotion has no blade pose snap");

  }
  await Capture("sword_walk");Input.ActionRelease(actor.MoveRightAction);await Ticks(6);
  await Change(AdvancedFixture.StartingShield,"off_hand");Check(Visual().ShieldVisible,"off-hand shield visible");await GearCapture("sword_shield");
  if(polish){Input.ActionPress(actor.MoveRightAction);await Ticks(20);await Capture("shield_side_carry");float oldSize=camera.Size;camera.Size=3;await Capture("shield_side_carry_detail");camera.Size=oldSize;
   var rig=presenter.Presentation;var normal=rig.GetNode<Node3D>("Model").GlobalBasis.Inverse()*(rig.HandAttachment(true).GlobalBasis*Vector3.Forward);Check(normal.Dot(Vector3.Left)>.9f,"rendered walking shield faces the outside of the left arm");Input.ActionRelease(actor.MoveRightAction);await Ticks(18);}
  await Load();await Enter();Check(Visual().SwordVisible&&Visual().ShieldVisible,"reload restores exact equipped presentation");
  world.GetNode<EnemyController>("FallenGuardian").AttacksEnabled=false;
  actor=world.GetNode<PlayerController>("World/FutureActors/Player");melee=world.GetNode<PlayerMeleeController>("PlayerMelee");camera=GetViewport().GetCamera3D();
  var enemy=world.GetNode<EnemyController>("FallenGuardian");var back=GetViewport().GetCamera3D().GlobalBasis.Z;back.Y=0;actor.GlobalPosition=enemy.GlobalPosition+back.Normalized()*1.1f;actor.Velocity=Vector3.Zero;
  Check(melee.IssueAttack(enemy.GetNode<MeleeTarget>("MeleeTarget")),"one-hand attack starts through existing combat authority");await Until(()=>melee.State==PlayerMeleeController.MeleeState.Attack);float duration=melee.CommittedDuration;
  if(polish){float impact=melee.CommittedOffense.Timing.ImpactMs/1000f;await Until(()=>melee.CommittedElapsed>=impact*.65f);await PhaseCapture("shield_attack_windup");}
  Check(await session.ChangeAsync(AdvancedFixture.StartingShield,null),"active-attack off-hand transition accepted");Check(await session.ChangeAsync(PhysicalSessionFixture.Axe,"main_hand"),"active-attack main-hand transition accepted");await Ticks(1);
  Check(Visual().SwordVisible&&Visual().ShieldVisible&&melee.CommittedDuration==duration,"mid-attack equipment swap preserves captured visual and cadence");await GearCapture("sword_attack");await session.SynchronizeAsync();
  await Until(()=>melee.State!=PlayerMeleeController.MeleeState.Attack);await Ticks(4);Check(Visual().MainVisual=="dwarf_battle_axe"&&!Visual().ShieldVisible,"pending visual switches only after committed attack finishes");
  await Change(PhysicalSessionFixture.Axe,null);Check(!Visual().SwordVisible&&!Visual().ShieldVisible&&!world.GetNode<DwarfPlayerPresentation>("DwarfPresentation").Presentation.OriginalWeapon.Visible,"unarmed state has no stale weapon meshes");await Capture("unarmed");
  GD.Print($"EQUIPMENT VISUAL/INTERACTION PASSED: {checks} checks; synthetic backend only; no database.");GetTree().Quit();
 }
}
