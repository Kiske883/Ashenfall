#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Ashenfall.Characters;
using Ashenfall.Catalog;
using Godot;
namespace Ashenfall.Validation;

/// <summary>Offline forward-kinematic authoring preview only. No encounter, HTTP client or persistence.</summary>
public partial class SwordKeyPosePreview:Node3D
{
    sealed class Actor
    {
        public DwarfBerserkerPresentation Rig=null!;public Node3D Model=null!,Torso=null!,Shoulder=null!,Elbow=null!,Wrist=null!,Sword=null!,Shield=null!;
        public Label3D Label=null!;public readonly Dictionary<Node3D,Transform3D> Guard=new();public DwarfSwordJointRig JointBinding=null!;
    }
    readonly List<Actor> actors=new();Camera3D camera=null!;Label title=null!,details=null!;
    OptionButton candidates=null!,poses=null!,views=null!;CheckButton compare=null!,close=null!,shield=null!;
    int candidate=2,pose,view,checks;bool ready;
    public override void _Ready(){try{Setup();Run();}catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}}
    void Setup()
    {
        // Use the isolated launcher: the project autoload must remain unconfigured before this scene enters.
        if(!string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("ASHENFALL_CATALOG_API_URL")))
            throw new InvalidOperationException("Use Start-SwordKeyPosePreview.ps1 to isolate inherited API configuration.");
        GetWindow().Size=new(1600,900);GetWindow().Title="Ashenfall - 09D.4.12 joint-driven sword animation preview";
        AddChild(new WorldEnvironment{Environment=new Godot.Environment{BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new Color("263438"),AmbientLightSource=Godot.Environment.AmbientSource.Color,AmbientLightColor=Colors.White,AmbientLightEnergy=.7f}});
        AddChild(new DirectionalLight3D{RotationDegrees=new(-45,-35,0),LightEnergy=1.3f,ShadowEnabled=true});
        AddChild(new MeshInstance3D{Mesh=new PlaneMesh{Size=new(35,35)},MaterialOverride=new StandardMaterial3D{AlbedoColor=new Color("526263"),Roughness=1}});
        foreach(var set in SwordKeyPoseCandidates.Sets){
            var rig=GD.Load<PackedScene>("res://scenes/characters/DwarfCombatGuardImpactC.tscn").Instantiate<DwarfBerserkerPresentation>();AddChild(rig);rig.SetProcess(false);rig.RotationDegrees=new(0,180,0);rig.OriginalWeapon.Visible=false;
            var a=new Actor{Rig=rig,Model=rig.GetNode<Node3D>("Model")};Node3D Find(string n)=>(Node3D)a.Model.FindChild(n,true,false);
            a.Torso=Find("TorsoPivot");a.Shoulder=Find("RightShoulderPivot");a.Elbow=Find("RightElbowPivot");a.Wrist=Find("RightWristPivot");
            a.Sword=GD.Load<PackedScene>("res://scenes/equipment/GuardianSword.tscn").Instantiate<Node3D>();rig.HandAttachment(false).AddChild(a.Sword);a.Sword.Basis=DwarfSwordMotion.SwordMount;
            a.Shield=GD.Load<PackedScene>("res://scenes/equipment/WardenShield.tscn").Instantiate<Node3D>();rig.HandAttachment(true).AddChild(a.Shield);a.Shield.Visible=false;
            var accepted=DwarfSwordMotion.Sample(0,.774f,1.4f,false,0,0,true);
            rig.EquipmentArmPose=arm=>{bool left=arm==0;var basis=left?new Basis(Vector3.Up,accepted.ShieldYaw):DwarfSwordMotion.HandBasis(accepted);return((left?accepted.LeftGrip:accepted.RightGrip)-basis*new Vector3(0,0,-.075f),basis,left?new Vector3(-.2f,-1,.15f):accepted.RightPole);};
            rig.EquipmentTorsoPose=()=>accepted.Torso;rig.EquipmentBodyPose=()=>accepted.BodyShift;rig.SamplePose("Idle",0);
            // Capture accepted local joint transforms ONCE; no IK or hand/weapon targets are evaluated for B-E.
            foreach(var node in new[]{a.Torso,a.Shoulder,a.Elbow,a.Wrist})a.Guard[node]=node.Transform;
            a.JointBinding=new DwarfSwordJointRig(rig);
            rig.EquipmentArmPose=null;rig.EquipmentTorsoPose=null;rig.EquipmentBodyPose=null;
            a.Label=new Label3D{Text=set.Name,Position=new(0,2.25f,0),FontSize=44,PixelSize=.0025f,Billboard=BaseMaterial3D.BillboardModeEnum.Enabled,OutlineSize=8};rig.AddChild(a.Label);actors.Add(a);
        }
        camera=new Camera3D{Projection=Camera3D.ProjectionType.Orthogonal};AddChild(camera);camera.Current=true;BuildUi();ready=true;Apply();
    }
    void BuildUi()
    {
        var layer=new CanvasLayer();AddChild(layer);var panel=new PanelContainer{Position=new(16,12),Size=new(1568,0)};layer.AddChild(panel);
        var box=new VBoxContainer();panel.AddChild(box);title=new Label{Text="STATIC KEY POSES - shared approved sword curve - owner selection pending"};title.AddThemeFontSizeOverride("font_size",22);box.AddChild(title);
        var row=new HBoxContainer();box.AddChild(row);row.AddChild(new Label{Text="Candidate"});candidates=new OptionButton();foreach(var s in SwordKeyPoseCandidates.Sets)candidates.AddItem(s.Name);row.AddChild(candidates);candidates.Select(candidate);candidates.ItemSelected+=n=>{StaticSelection();candidate=(int)n;Apply();};
        row.AddChild(new Label{Text="  Pose"});poses=new OptionButton();foreach(var s in SwordKeyPoseCandidates.Names)poses.AddItem(s);row.AddChild(poses);poses.ItemSelected+=n=>{StaticSelection();pose=(int)n;Apply();};
        row.AddChild(new Label{Text="  Camera"});views=new OptionButton();foreach(var s in new[]{"Gameplay 45 deg / 45 deg","Side - sword arm","Front"})views.AddItem(s);row.AddChild(views);views.ItemSelected+=n=>{view=(int)n;Apply();};
        compare=new CheckButton{Text="Compare 3",ButtonPressed=false};row.AddChild(compare);compare.Toggled+=_=>Apply();
        close=new CheckButton{Text="Grip / elbow close-up"};row.AddChild(close);close.Toggled+=on=>{if(on)compare.SetPressedNoSignal(false);Apply();};
        shield=new CheckButton{Text="Show shield"};row.AddChild(shield);shield.Toggled+=_=>Apply();
        var buttons=new HBoxContainer();box.AddChild(buttons);for(int i=0;i<5;i++){int index=i;var b=new Button{Text=SwordKeyPoseCandidates.Names[i],FocusMode=Control.FocusModeEnum.None};buttons.AddChild(b);b.Pressed+=()=>{StaticSelection();pose=index;poses.Select(pose);Apply();};}
        BuildPlaybackUi(box);
        details=new Label{Position=new(20,812),Size=new(1550,82)};details.AddThemeFontSizeOverride("font_size",17);layer.AddChild(details);
    }
    void PoseActor(Actor a,int set,int index)
    {
        foreach(var saved in a.Guard)saved.Key.Transform=saved.Value;
        ApplyJointKey(a,SwordKeyPoseCandidates.Sets[set].Poses[index]);
    }
    void ApplyJointKey(Actor a,SwordJointKey k)
    {
        a.JointBinding.Apply(k);
    }

    void Apply()
    {
        if(!ready)return;
        if(compare.ButtonPressed&&close.ButtonPressed)close.SetPressedNoSignal(false);
        var direction=view switch{1=>new Vector3(-1,.15f,0),2=>new Vector3(0,.15f,1),_=>new Vector3(1,Mathf.Sqrt(2),1)};
        camera.Position=new Vector3(0,.9f,0)+direction*6;camera.LookAt(new(0,.9f,0));
        for(int i=0;i<actors.Count;i++){
            var a=actors[i];a.Rig.Position=compare.ButtonPressed?camera.GlobalBasis.X*(i-1)*2.1f:Vector3.Zero;a.Rig.Visible=compare.ButtonPressed||i==candidate;
            if(animated&&i==2)ApplyJointKey(a,SwordJointPreviewAnimation.Sample(elapsed));else PoseActor(a,i,pose);a.Shield.Visible=shield.ButtonPressed;a.Label.Visible=compare.ButtonPressed;a.Label.Modulate=i==candidate?Colors.Gold:Colors.White;a.Label.Text=SwordKeyPoseCandidates.Sets[i].Name+"\n"+SwordKeyPoseCandidates.Names[pose];
        }
        var focus=close.ButtonPressed?(actors[candidate].Shoulder.GlobalPosition+actors[candidate].Wrist.GlobalPosition)*.5f:new Vector3(0,1.15f,0);
        camera.Position=focus+direction*6;camera.LookAt(focus);camera.Size=close.ButtonPressed?1.50f:compare.ButtonPressed?4.1f:3.4f;
        var spec=animated?SwordJointPreviewAnimation.Sample(elapsed):SwordKeyPoseCandidates.Sets[candidate].Poses[pose];
        title.Text="09D.4.12 - "+(animated?"ANIMATED candidate 3 | "+(playing?"Playing":"Paused"):"STATIC joint keys | "+SwordKeyPoseCandidates.Names[pose])+" | Offline only - shared approved sword curve";
        RefreshPlaybackUi();
        details.Text=SwordKeyPoseCandidates.Sets[candidate].Name+": "+SwordKeyPoseCandidates.Sets[candidate].Description+"\n"+
            $"Selected joint deltas from accepted guard: shoulder {spec.Shoulder} deg, elbow flex {spec.Elbow} deg, forearm roll {spec.ForearmRoll} deg, wrist {spec.Wrist} deg."+
            "\nLeft/Right: pose | Up/Down: candidate | F1/F2/F3: gameplay/side/front. Select with mouse; close-up isolates selected candidate.";
    }
    public override void _UnhandledKeyInput(InputEvent e)
    {
        if(e is not InputEventKey k||!k.Pressed||k.Echo||!ready)return;
        if(k.Keycode==Key.Space){PlayPause();GetViewport().SetInputAsHandled();return;}
        if(k.Keycode is Key.Left or Key.Right or Key.Up or Key.Down)StaticSelection();
        switch(k.Keycode){case Key.Left:pose=(pose+4)%5;poses.Select(pose);break;case Key.Right:pose=(pose+1)%5;poses.Select(pose);break;case Key.Up:candidate=(candidate+2)%3;candidates.Select(candidate);break;case Key.Down:candidate=(candidate+1)%3;candidates.Select(candidate);break;case Key.F1:view=0;views.Select(view);break;case Key.F2:view=1;views.Select(view);break;case Key.F3:view=2;views.Select(view);break;default:return;}
        Apply();GetViewport().SetInputAsHandled();
    }
    void Check(bool value,string label){if(!value)throw new InvalidOperationException(label);checks++;}
    async void Run(){try{
        bool validate=OS.GetCmdlineUserArgs().Contains("--validate"),capture=OS.GetCmdlineUserArgs().Contains("--capture"),movie=OS.GetCmdlineUserArgs().Contains("--capture-animation");
        if(!validate&&!capture&&!movie)return;
        for(int set=0;set<3;set++)for(int key=0;key<5;key++){
            var a=actors[set];PoseActor(a,set,key);
            Check(a.Sword.Transform==new Transform3D(DwarfSwordMotion.SwordMount,Vector3.Zero),"sword mount stays constant");
            Check(a.Wrist.GlobalTransform.IsFinite()&&a.Elbow.GlobalTransform.IsFinite(),"finite FK pose");
            Check(a.Elbow.Position.IsEqualApprox(a.Guard[a.Elbow].Origin)&&a.Wrist.Position.IsEqualApprox(a.Guard[a.Wrist].Origin),"bone offsets/lengths unchanged");
            if(key==0)Check(a.Guard.All(p=>p.Key.Transform==p.Value),"accepted guard is exactly preserved");
            float wristDelta=Mathf.RadToDeg(a.Guard[a.Wrist].Basis.GetRotationQuaternion().AngleTo(a.Wrist.Basis.GetRotationQuaternion()));Check(wristDelta<=10.01f,"restrained wrist change relative to accepted guard");
            var blade=(a.Rig.GlobalBasis.Inverse()*a.Sword.GlobalBasis*Vector3.Up).Normalized();var grip=a.Model.ToLocal(a.Sword.GlobalPosition);
            var upper=(a.Elbow.GlobalPosition-a.Shoulder.GlobalPosition).Normalized();var lower=(a.Wrist.GlobalPosition-a.Elbow.GlobalPosition).Normalized();
            var edge=(a.Rig.GlobalBasis.Inverse()*a.Sword.GlobalBasis*Vector3.Right).Normalized();
            if(key==2)Check(edge.Y<-.65f,"static impact cutting edge faces the intended descending cut");
            if(key==3)Check(blade.Y<-.05f&&blade.Y>-.50f,"follow-through blade is mildly diagonal down rather than steeply down");
            GD.Print($"KEY set={set+1} {SwordKeyPoseCandidates.Names[key]} grip={grip}, blade={blade}, elbow turn={Mathf.RadToDeg(upper.AngleTo(lower)):F1}deg, wrist delta={wristDelta:F1}deg, edge-down={-edge.Y:F2}");
        }
        Check(GetNode<CatalogRuntime>("/root/CatalogRuntime").ActiveSnapshot is null,"no catalog autoload data");
        Check(System.Environment.GetEnvironmentVariable("ASHENFALL_KEYPOSE_ISOLATION_SENTINEL") is null,"child configuration prefix was stripped by launcher");
        Check(actors.All(a=>a.Rig.EquipmentArmPose is null&&!a.Rig.IsProcessing()),"IK callbacks and automatic rig processing disabled for FK review");
        candidates.Select(1);candidates.EmitSignal(OptionButton.SignalName.ItemSelected,1L);poses.Select(2);poses.EmitSignal(OptionButton.SignalName.ItemSelected,2L);views.Select(2);views.EmitSignal(OptionButton.SignalName.ItemSelected,2L);
        Check(candidate==1&&pose==2&&view==2,"candidate, pose and camera selectors operate");
        close.ButtonPressed=true;Check(!compare.ButtonPressed&&actors.Count(a=>a.Rig.Visible)==1&&camera.Size<2,"close-up isolates selected candidate");
        shield.ButtonPressed=true;Check(actors.All(a=>a.Shield.Visible),"optional shield is visible without equipment services");
        close.SetPressedNoSignal(false);compare.SetPressedNoSignal(true);shield.SetPressedNoSignal(false);candidate=0;pose=0;view=0;candidates.Select(0);poses.Select(0);views.Select(0);Apply();
        ValidateAnimation();
        if(movie)await CaptureAnimation();
        if(capture){
            if(DisplayServer.GetName()=="headless")throw new InvalidOperationException("Capture requires a rendered display.");
            var path=ProjectSettings.GlobalizePath("res://docs/architecture/images/09D4_12");System.IO.Directory.CreateDirectory(path);
            async Task Save(string name){await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SavePng(path+"/"+name+".png");}
            shield.SetPressedNoSignal(false);compare.SetPressedNoSignal(true);close.SetPressedNoSignal(false);
            for(int v=0;v<3;v++)for(int key=0;key<5;key++){view=v;views.Select(view);pose=key;poses.Select(pose);Apply();await Save($"compare_{new[]{"gameplay","side","front"}[v]}_{key}");}
            compare.SetPressedNoSignal(false);close.SetPressedNoSignal(true);
            for(int set=0;set<3;set++){candidate=set;candidates.Select(candidate);view=1;views.Select(view);pose=2;poses.Select(pose);Apply();await Save($"grip_{set+1}_impact");pose=3;poses.Select(pose);Apply();await Save($"grip_{set+1}_follow");}
            close.SetPressedNoSignal(false);compare.SetPressedNoSignal(true);shield.SetPressedNoSignal(true);view=0;views.Select(view);pose=2;poses.Select(pose);Apply();await Save("compare_shield_impact");
        }
        GD.Print($"OFFLINE SWORD PREVIEW CHECKS PASSED: {checks}; offline validation; no network.");GetTree().Quit();
    }catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}}
}
