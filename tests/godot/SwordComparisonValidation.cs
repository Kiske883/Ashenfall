#nullable enable
using System;
using System.Linq;
using Godot;
using System.Threading.Tasks;
using Ashenfall.Characters;
namespace Ashenfall.Validation;

/// <summary>Development-only animation authoring/comparison. No gameplay, credentials, API or database.</summary>
public partial class SwordComparisonValidation:Node3D
{
    Node3D guardian=null!;AnimationPlayer player=null!;
    const string Torso="Presentation/PoseRoot/PelvisPivot/TorsoPivot";
    static readonly Vector3 SourceBlade=new Vector3(.68f,.065f,-.39f)-new Vector3(.465f,.79f,-.26f);
    Basis guardUpper,guardLower,guardWeapon,guardTorso;
    static readonly Vector3 TargetUpper=new Vector3(.06f,-.255f,-.055f).Normalized(),TargetFore=new Vector3(.02f,.35f,-.94f).Normalized();
    static readonly Basis TargetWeapon=new(new Quaternion(Vector3.Up,new Vector3(.06f,.86f,-.51f).Normalized()));
    static readonly Basis ChildGrip=new(new Quaternion(Vector3.Up,new Vector3(.92f,1.05f,0).Normalized()));
    public override void _Ready()
    {
        try {
        guardian=GD.Load<PackedScene>("res://scenes/enemies/FallenGuardianV3AttackPresentation.tscn").Instantiate<Node3D>();AddChild(guardian);
        player=guardian.GetNode<AnimationPlayer>("AnimationPlayer");player.CallbackModeProcess=AnimationMixer.AnimationCallbackModeProcess.Manual;
        if(OS.GetCmdlineUserArgs().Contains("--bake-edge")){BakeEdge();GetTree().Quit();return;}
        if(OS.GetCmdlineUserArgs().Contains("--diagnose-edge")){Diagnose();GetTree().Quit();return;}
        if(OS.GetCmdlineUserArgs().Contains("--bake-retarget")){Bake();GetTree().Quit();}else Compare();
        }catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
    }
    void BakeEdge()
    {
        var attack=GD.Load<AnimationLibrary>("res://resources/animations/DwarfGuardianSwordRetarget.tres").GetAnimation("Attack");
        (Vector3 Grip,Quaternion Q) Raw(double t)=>(attack.ValueTrackInterpolate(0,t).AsVector3(),attack.ValueTrackInterpolate(1,t).AsQuaternion().Normalized());
        Vector3 Tip(double t){var p=Raw(Math.Clamp(t,0,1.6));return p.Grip+p.Q*Vector3.Up*.72f;}
        float Angle(double t){var p=Raw(t);var blade=p.Q*Vector3.Up;var edge=p.Q*Vector3.Right;var v=Tip(t+.016)-Tip(t-.016);v=(v-blade*v.Dot(blade)).Normalized();float a=Mathf.Atan2(blade.Dot(edge.Cross(v)),edge.Dot(v));return Mathf.PosMod(a+Mathf.Pi/2,Mathf.Pi)-Mathf.Pi/2;}
        float impact=Angle(.72);var curve=new Animation{Length=1.6};int track=curve.AddTrack(Animation.TrackType.Value);curve.TrackSetPath(track,"LongitudinalRoll");
        float Smooth(float x){x=Mathf.Clamp(x,0,1);return x*x*(3-2*x);}
        for(int i=0;i<=80;i++){
            float t=i*.02f;float sample=Mathf.Clamp(t,.60f,.82f);float raw=Angle(sample);raw=impact+Mathf.PosMod(raw-impact+Mathf.Pi/2,Mathf.Pi)-Mathf.Pi/2;
            float weight=Smooth((t-.30f)/.30f)*(1-Smooth((t-.90f)/.55f));
            // Prepare from the measured strike plane; only track the local plane during the actual cut.
            float follow=Smooth((t-.54f)/.08f);
            float roll=Mathf.Lerp(impact,raw,follow)*weight;
            curve.TrackInsertKey(track,t,roll);
            if(i%5==0||i==36)GD.Print($"EDGE ROLL source={t:F2} angle={Mathf.RadToDeg(roll):F2}deg");
        }
        curve.SetMeta("source","DwarfGuardianSwordRetarget: measured 0.72m blade sample tangent, Y longitudinal / X edge / Z face; guard preserved");
        var error=ResourceSaver.Save(curve,"res://resources/animations/DwarfSwordEdgeAlignment.tres");if(error!=Error.Ok)throw new InvalidOperationException(error.ToString());
        GD.Print("SWORD EDGE ALIGNMENT BAKE PASSED");
    }
    void Diagnose()
    {
        Vector3 Tip(float t){var p=DwarfSwordMotion.Sample(t,.774f,1.4f,true,0,0,false);return p.RightGrip+p.Blade*.72f;}
        var p=DwarfSwordMotion.Sample(.774f,.774f,1.4f,true,0,0,false);
        var velocity=Tip(.775f)-Tip(.773f);GD.Print($"IMPACT complete tip motion edge fraction={Mathf.Abs((p.WeaponOrientation*Vector3.Right).Dot(velocity.Normalized()))}; shaft fraction={Mathf.Abs(p.Blade.Dot(velocity.Normalized()))}");velocity=(velocity-p.Blade*velocity.Dot(p.Blade)).Normalized();
        GD.Print($"IMPACT edge-leading={Mathf.Abs((p.WeaponOrientation*Vector3.Right).Dot(velocity))}, flat-leading={Mathf.Abs((p.WeaponOrientation*Vector3.Back).Dot(velocity))}; tangent={velocity}");
        var a=DwarfSwordMotion.Sample(0,.774f,1.4f,false,1,0,false);var b=DwarfSwordMotion.Sample(0,.774f,1.4f,false,1,Mathf.Pi/2,false);
        GD.Print($"WALK quarter-cycle blade angle={Mathf.RadToDeg(a.Blade.AngleTo(b.Blade))}deg; grip displacement={a.RightGrip.DistanceTo(b.RightGrip)}m");
    }
    void Seek(string clip,double time){player.Play("Idle",0);player.Seek(0,true);player.Play(clip,0);player.Seek(time,true);player.Advance(0);}
    (Vector3 Grip,Quaternion Rotation,Vector3 Pole,Vector3 Torso,Vector3 Body) Pose(Vector3 guardPelvis)
    {
        var torso=guardian.GetNode<Node3D>(Torso);var shoulder=torso.GetNode<Node3D>("RightShoulderPivot");var elbow=shoulder.GetNode<Node3D>("RightElbowPivot");var wrist=elbow.GetNode<Node3D>("RightWristPivot");var sword=wrist.GetNode<Node3D>("SwordAttachment/Sword");
        Vector3 Local(Node3D n)=>guardian.ToLocal(n.GlobalPosition);
        var inverse=guardian.GlobalBasis.Inverse();
        var blade=(inverse*sword.GlobalBasis*SourceBlade).Normalized();
var face=inverse*sword.GlobalBasis*Vector3.Back;face=(face-blade*face.Dot(blade)).Normalized();
        var x=blade.Cross(face).Normalized();var weapon=new Basis(x,blade,x.Cross(blade).Normalized());
        var targetWeapon=weapon*guardWeapon.Inverse()*TargetWeapon;
        var rotation=targetWeapon.GetRotationQuaternion();var hand=targetWeapon*ChildGrip.Inverse();
        var torsoBasis=inverse*torso.GlobalBasis*guardTorso.Inverse();var pelvis=guardian.GetNode<Node3D>("Presentation/PoseRoot/PelvisPivot");
        var body=(Local(pelvis)-guardPelvis)*.75f;
        var dwarfShoulder=new Vector3(0,.83f,0)+body+torsoBasis*new Vector3(.32f,.245f,.015f);
        var upperDirection=(inverse*shoulder.GlobalBasis*guardUpper.Inverse()*TargetUpper).Normalized();
        var lowerDirection=(inverse*elbow.GlobalBasis*guardLower.Inverse()*TargetFore).Normalized();
        var dwarfElbow=dwarfShoulder+upperDirection*.30f;var dwarfWrist=dwarfElbow+lowerDirection*.30f;
        var axis=(dwarfWrist-dwarfShoulder).Normalized();var bend=upperDirection-axis*upperDirection.Dot(axis);
        var pole=bend.LengthSquared()>.00001f?bend.Normalized():new Vector3(.25f,-1,.15f).Normalized();
        return(dwarfWrist+hand*new Vector3(0,0,-.075f),rotation,pole,torsoBasis.GetEuler(),body);
    }
    Vector3 Calibrate()
    {
        Seek("Idle",0);var pelvis=guardian.ToLocal(guardian.GetNode<Node3D>("Presentation/PoseRoot/PelvisPivot").GlobalPosition);
        var torso=guardian.GetNode<Node3D>(Torso);var shoulder=torso.GetNode<Node3D>("RightShoulderPivot");var elbow=shoulder.GetNode<Node3D>("RightElbowPivot");var sword=elbow.GetNode<Node3D>("RightWristPivot/SwordAttachment/Sword");
        guardUpper=guardian.GlobalBasis.Inverse()*shoulder.GlobalBasis;guardLower=guardian.GlobalBasis.Inverse()*elbow.GlobalBasis;guardTorso=guardian.GlobalBasis.Inverse()*torso.GlobalBasis;
        var blade=(guardian.GlobalBasis.Inverse()*sword.GlobalBasis*SourceBlade).Normalized();var face=guardian.GlobalBasis.Inverse()*sword.GlobalBasis*Vector3.Back;face=(face-blade*face.Dot(blade)).Normalized();var x=blade.Cross(face).Normalized();guardWeapon=new Basis(x,blade,x.Cross(blade).Normalized());
        GD.Print($"ACTUAL GUARDIAN GUARD blade={blade}; target bind blade={TargetWeapon*Vector3.Up}");
        return pelvis;
    }
    void Bake()
    {
        var pelvis=Calibrate();
        var library=new AnimationLibrary();
        foreach(var entry in new[]{("Guard","Idle",0d),("Attack","Combat/Attack",1.6d)}){
            var animation=new Animation{Length=Math.Max(.02,entry.Item3)};
            foreach(var path in new[]{"Grip","Rotation","Pole","Torso","Body"}){int track=animation.AddTrack(Animation.TrackType.Value);animation.TrackSetPath(track,new NodePath(path));animation.TrackSetInterpolationType(track,Animation.InterpolationType.Linear);}
            int samples=(int)Math.Round(entry.Item3/.02);
            for(int i=0;i<=samples;i++){double t=i*.02;Seek(entry.Item2,t);var pose=Pose(pelvis);animation.TrackInsertKey(0,t,pose.Grip);animation.TrackInsertKey(1,t,pose.Rotation);animation.TrackInsertKey(2,t,pose.Pole);animation.TrackInsertKey(3,t,pose.Torso);animation.TrackInsertKey(4,t,pose.Body);
                if(i==0)GD.Print($"SOURCE {entry.Item1}: blade={pose.Rotation*Vector3.Up}, dwarf grip={pose.Grip}, elbow plane={pose.Pole}");
            }
            library.AddAnimation(entry.Item1,animation);
        }
        library.SetMeta("source","FallenGuardianV3AttackPresentation: actual guard-grip binding and animated FK, 20ms sampling; dwarf arms 0.30m / 0.30m");
        var result=ResourceSaver.Save(library,"res://resources/animations/DwarfGuardianSwordRetarget.tres");if(result!=Error.Ok)throw new InvalidOperationException(result.ToString());GD.Print("RETARGET BAKE PASSED");
    }

    DwarfBerserkerPresentation dwarf=null!;DwarfSwordPose current;Node3D shield=null!;Camera3D camera=null!;Label caption=null!;int checks;
    void Check(bool value,string label){if(!value)throw new InvalidOperationException(label);checks++;}
    async void Compare(){try{
        GetWindow().Size=new(1280,800);Seek("Idle",0);
        var environment=new WorldEnvironment{Environment=new Godot.Environment{BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new Color("263438"),AmbientLightSource=Godot.Environment.AmbientSource.Color,AmbientLightColor=Colors.White,AmbientLightEnergy=.7f}};AddChild(environment);
        AddChild(new DirectionalLight3D{RotationDegrees=new(-45,-35,0),LightEnergy=1.3f,ShadowEnabled=true});
        var floor=new MeshInstance3D{Mesh=new PlaneMesh{Size=new(30,30)},MaterialOverride=new StandardMaterial3D{AlbedoColor=new Color("526263"),Roughness=1}};AddChild(floor);
        // Arrange actors across screen, preserving the actual gameplay camera's 45/45 inclination/azimuth.
        guardian.Position=new(-1.25f,0,1.25f);guardian.RotationDegrees=new(0,180,0);
        dwarf=GD.Load<PackedScene>("res://scenes/characters/DwarfCombatGuardImpactC.tscn").Instantiate<DwarfBerserkerPresentation>();AddChild(dwarf);dwarf.Position=new(1.25f,0,-1.25f);dwarf.RotationDegrees=new(0,180,0);dwarf.SetProcess(false);dwarf.OriginalWeapon.Visible=false;
        var sword=GD.Load<PackedScene>("res://scenes/equipment/GuardianSword.tscn").Instantiate<Node3D>();dwarf.HandAttachment(false).AddChild(sword);sword.Basis=DwarfSwordMotion.SwordMount;
        shield=GD.Load<PackedScene>("res://scenes/equipment/WardenShield.tscn").Instantiate<Node3D>();dwarf.HandAttachment(true).AddChild(shield);
        dwarf.EquipmentArmPose=arm=>{bool left=arm==0;var basis=left?new Basis(Vector3.Up,current.ShieldYaw):DwarfSwordMotion.HandBasis(current);var grip=left?current.LeftGrip:current.RightGrip;return(grip-basis*new Vector3(0,0,-.075f),basis,left?new Vector3(-.2f,-1,.15f):current.RightPole);};
        dwarf.EquipmentTorsoPose=()=>current.Torso;dwarf.EquipmentBodyPose=()=>current.BodyShift;
        camera=new Camera3D{Projection=Camera3D.ProjectionType.Orthogonal,Size=6.5f,Position=new(7,10.7f,7)};AddChild(camera);camera.LookAt(new(0,.8f,0));camera.Current=true;
        var layer=new CanvasLayer();AddChild(layer);caption=new Label{Position=new(30,24),Text="Guardian quality reference (left) | Vertical dwarf cut (right)",MouseFilter=Control.MouseFilterEnum.Ignore};caption.AddThemeFontSizeOverride("font_size",22);layer.AddChild(caption);
        var output=ProjectSettings.GlobalizePath("res://docs/architecture/images/"+(OS.GetCmdlineUserArgs().Contains("--vertical-cut")?"09D4_9":OS.GetCmdlineUserArgs().Contains("--edge-polish")?"09D4_8":"09D4_7"));System.IO.Directory.CreateDirectory(output);var frames=ProjectSettings.GlobalizePath("res://.godot/"+(OS.GetCmdlineUserArgs().Contains("--vertical-cut")?"09D4_9_frames":OS.GetCmdlineUserArgs().Contains("--edge-polish")?"09D4_8_frames":"09D4_7_frames"));System.IO.Directory.CreateDirectory(frames);
        bool capture=OS.GetCmdlineUserArgs().Contains("--capture");
        var guard=DwarfSwordMotion.Sample(0,.774f,1.4f,false,0,0,true);
        InspectWrist(guard);
        ValidateEdgeAndWalk(sword,guard);
        Check(guard.Blade.Y>.6f&&guard.Blade.Z<-.45f,"guard forward/up");
        Check((DwarfSwordMotion.HandBasis(guard)*DwarfSwordMotion.SwordMount*Vector3.Up).DistanceTo(guard.Blade)<.0001f,"hand, grip and blade use one orientation");
        foreach(bool hasShield in new[]{false,true}){
            shield.Visible=hasShield;
            DwarfSwordPose previous=guard;
            var elbowNode=(Node3D)dwarf.FindChild("RightElbowPivot",true,false);var wristNode=(Node3D)dwarf.FindChild("RightWristPivot",true,false);current=guard;dwarf.SamplePose("Idle",0);var lastElbow=elbowNode.GlobalPosition;
            for(int n=0;n<=160;n++){
                float reference=n/100f;float elapsed=PhaseElapsed(reference);
                current=DwarfSwordMotion.Sample(elapsed,.774f,1.4f,true,0,0,hasShield);
                Check(current.RightGrip.IsFinite()&&current.Blade.IsFinite()&&current.RightPole.IsFinite(),"finite vertical cut");
                Check(current.RightGrip.DistanceTo(previous.RightGrip)<.08f&&current.Blade.AngleTo(previous.Blade)<.25f,"continuous 10ms reference motion");Check(2*Mathf.Acos(Mathf.Clamp(Mathf.Abs(current.WeaponOrientation.Dot(previous.WeaponOrientation)),0,1))<.30f,"wrist orientation continuous, without longitudinal flips");previous=current;
                Seek("Combat/Attack",reference);
                dwarf.SamplePose("Idle",0);
                var actualBlade=(dwarf.GlobalBasis.Inverse()*sword.GlobalBasis*Vector3.Up).Normalized();
                Check(actualBlade.DistanceTo(current.Blade)<.002f,"render rig matches blade direction");
                Check((dwarf.GlobalBasis.Inverse()*sword.GlobalBasis*Vector3.Right).DistanceTo(current.WeaponOrientation*Vector3.Right)<.002f,"render rig also matches cutting-edge roll");
                Check(dwarf.ToLocal(dwarf.HandAttachment(false).GlobalPosition).DistanceTo(current.RightGrip)<.003f,"reachable hand target with natural two-bone articulation");
                Check(elbowNode.GlobalPosition.DistanceTo(lastElbow)<.08f,"elbow trajectory has no pose jump");lastElbow=elbowNode.GlobalPosition;
                Check((wristNode.GlobalPosition-elbowNode.GlobalPosition).AngleTo(dwarf.HandAttachment(false).GlobalPosition-wristNode.GlobalPosition)<Mathf.DegToRad(61),"actual wrist remains within the tested bend limit throughout recovery too");
            }
            foreach(var phase in new[]{("guard",0f),("windup",.6f),("impact",.72f),("follow",.82f),("recovery",1.3f),("return",1.6f)}){
                Sample(phase.Item2);caption.Text=$"Guardian quality reference (left) | Vertical dwarf {(hasShield?"sword + shield":"sword only")} (right) | {phase.Item1} [{phase.Item2:F2}s source]";
                await Frame();if(capture)GetViewport().GetTexture().GetImage().SavePng(output+"/"+(hasShield?"shield_":"sword_")+phase.Item1+".png");
            }
        }
        // Full motion sequence, equivalent phases, 30 fps. Inspection does not rely on a handful of key poses.
        foreach(bool hasShield in new[]{false,true}){shield.Visible=hasShield;for(int frame=0;frame<=60;frame++){
            float reference=Mathf.Clamp((frame/30f-.2f)*1.0f,0,1.6f);Sample(reference);caption.Text=$"Guardian reference | Vertical dwarf {(hasShield?"sword + shield":"sword only")} | reference {reference:F2}s / 1.60s";
            await Frame();if(capture)GetViewport().GetTexture().GetImage().SavePng(frames+$"/{(hasShield?"shield":"sword")}_motion_{frame:D3}.png");
        }
        }
        if(OS.GetCmdlineUserArgs().Any(a=>a is "--edge-polish" or "--vertical-cut")){
            foreach(bool hasShield in new[]{false,true}){
                shield.Visible=hasShield;
                for(int frame=0;frame<=60;frame++){
                    float seconds=frame/30f,phase=Mathf.Tau*seconds/.6f;Seek("Walk",seconds%1.4);
                    current=DwarfSwordMotion.Sample(0,.774f,1.4f,false,1,phase,hasShield,phase);dwarf.SamplePose("Walk",seconds%.6);
                    caption.Text=$"Step-synchronized guard | {(hasShield?"sword + shield":"sword only")} | walk clock {seconds:F2}s";
                    await Frame();if(capture)GetViewport().GetTexture().GetImage().SavePng(frames+$"/{(hasShield?"shield":"sword")}_walk_{frame:D3}.png");
                }
            }
            shield.Visible=true;Sample(.72f);
            var diagnostic=EdgeDiagnostic(sword);AddChild(diagnostic);
            var target=dwarf.Position+new Vector3(0,1,0);camera.Size=2.7f;
            foreach(var view in new[]{("impact_front",new Vector3(0,1,5)),("impact_side",new Vector3(5,1,0)),("impact_high",new Vector3(3,5,3))}){
                camera.Position=target+view.Item2;camera.LookAt(target);caption.Text="Impact axes: red = edge | blue = face normal | amber = cutting motion";
                await Frame();if(capture)GetViewport().GetTexture().GetImage().SavePng(output+"/"+view.Item1+".png");
            }
            diagnostic.QueueFree();await Frame();
            foreach(var view in new[]{("front",new Vector3(0,1,5)),("side",new Vector3(5,1,0)),("gameplay",new Vector3(3,4.24f,3))}){
                camera.Position=target+view.Item2;camera.LookAt(target);
                foreach(bool hasShield in new[]{false,true}){
                    shield.Visible=hasShield;
                    Sample(0);caption.Text=$"{view.Item1}: guard edge forward | {(hasShield?"sword + shield":"sword only")}";await Frame();if(capture)GetViewport().GetTexture().GetImage().SavePng(output+$"/{view.Item1}_{(hasShield?"shield":"sword")}_guard.png");
                    current=DwarfSwordMotion.Sample(0,.774f,1.4f,false,1,Mathf.Pi/2,hasShield,Mathf.Pi/2);dwarf.SamplePose("Walk",.15);caption.Text=$"{view.Item1}: walking edge forward";await Frame();if(capture)GetViewport().GetTexture().GetImage().SavePng(output+$"/{view.Item1}_{(hasShield?"shield":"sword")}_walk.png");
                    for(int frame=0;frame<=60;frame++){
                        float elapsed=Mathf.Clamp(frame/30f-.2f,0,1.4f);current=DwarfSwordMotion.Sample(elapsed,.774f,1.4f,true,0,0,hasShield);dwarf.SamplePose("Idle",0);
                        caption.Text=$"{view.Item1}: vertical cut | {(hasShield?"sword + shield":"sword only")} | physical time {elapsed:F2}s";
                        await Frame();if(capture)GetViewport().GetTexture().GetImage().SavePng(frames+$"/{view.Item1}_{(hasShield?"shield":"sword")}_{frame:D3}.png");
                    }
                }
            }
            camera.Size=6.5f;

        }
        // Side diagnostic makes local forward/up guard independent of isometric foreshortening.
        camera.Position=new(9,2,0);camera.LookAt(new(0,.9f,0));Sample(0);caption.Text="Side diagnostic: calibrated forward/up guard";await Frame();if(capture)GetViewport().GetTexture().GetImage().SavePng(output+"/side_guard.png");
        GD.Print($"VERTICAL SWORD COMPARISON PASSED: {checks} checks; geometry verified; rendered={DisplayServer.GetName()!="headless"}; capture={capture}; no network or database.");GetTree().Quit();
    }catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}}
    void InspectWrist(DwarfSwordPose guard)
    {
        var elbow=(Node3D)dwarf.FindChild("RightElbowPivot",true,false);var wrist=(Node3D)dwarf.FindChild("RightWristPivot",true,false);
        float Angle(){return Mathf.RadToDeg((wrist.GlobalPosition-elbow.GlobalPosition).AngleTo(dwarf.HandAttachment(false).GlobalPosition-wrist.GlobalPosition));}
        current=guard;dwarf.SamplePose("Idle",0);float rest=Angle(),max=0,maxTime=0;
        for(int i=0;i<=200;i++){current=DwarfSwordMotion.Sample(1.4f*i/200,.774f,1.4f,true,0,0,true);dwarf.SamplePose("Idle",0);if(Angle()>max){max=Angle();maxTime=1.4f*i/200;}}
        Check(rest<55&&max<61,"actual guard and complete cut avoid excessive palm/forearm folding");
        GD.Print($"ACTUAL PALM/FOREARM: guard bend={rest:F2}deg, maximum attack bend={max:F2}deg at {maxTime:F3}s");
        foreach(float t in new[]{.5418f,.774f,.94928f,maxTime}){current=DwarfSwordMotion.Sample(t,.774f,1.4f,true,0,0,true);dwarf.SamplePose("Idle",0);GD.Print($"WRIST t={t:F3} bend={Angle():F2}, palm={dwarf.GlobalBasis.Inverse()*(dwarf.HandAttachment(false).GlobalPosition-wrist.GlobalPosition).Normalized()}, grip={current.RightGrip}, pole={current.RightPole}");}
    }
    MeshInstance3D EdgeDiagnostic(Node3D sword)
    {
        var mesh=new ImmediateMesh();var material=new StandardMaterial3D{ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,VertexColorUseAsAlbedo=true,NoDepthTest=true};mesh.SurfaceBegin(Mesh.PrimitiveType.Lines,material);
        var start=sword.ToGlobal(new(0,.72f,0));
        void Line(Vector3 direction,Color color){mesh.SurfaceSetColor(color);mesh.SurfaceAddVertex(start);mesh.SurfaceSetColor(color);mesh.SurfaceAddVertex(start+direction*.30f);}
        var before=DwarfSwordMotion.Sample(.773f,.774f,1.4f,true,0,0,true);var after=DwarfSwordMotion.Sample(.775f,.774f,1.4f,true,0,0,true);
        var v=after.RightGrip+after.Blade*.72f-before.RightGrip-before.Blade*.72f;v=(v-current.Blade*v.Dot(current.Blade)).Normalized();
        Line(sword.GlobalBasis*Vector3.Right,Colors.Red);Line(sword.GlobalBasis*Vector3.Back,Colors.DeepSkyBlue);Line(dwarf.GlobalBasis*v,Colors.Orange);
        mesh.SurfaceEnd();return new MeshInstance3D{Mesh=mesh};
    }
    void ValidateEdgeAndWalk(Node3D sword,DwarfSwordPose guard)
    {
        var mesh=(BoxMesh)sword.GetNode<MeshInstance3D>("Blade").Mesh;
        Check(mesh.Size.Y>mesh.Size.X&&mesh.Size.X>2*mesh.Size.Z,"actual mesh Y shaft, X edges, Z broad faces");
        var original=GD.Load<AnimationLibrary>("res://resources/animations/DwarfGuardianSwordRetarget.tres").GetAnimation("Guard");
        Check(guard.Blade.DistanceTo(original.ValueTrackInterpolate(1,0).AsQuaternion().Normalized()*Vector3.Up)<.0001f,"accepted forward/up guard direction preserved");
        var fingerMount=new Basis(new Quaternion(Vector3.Up,new Vector3(.92f,1.05f,0).Normalized()));
        var acceptedHand=new Basis(original.ValueTrackInterpolate(1,0).AsQuaternion().Normalized())*fingerMount.Inverse();
        Check(Mathf.Abs(acceptedHand.GetRotationQuaternion().Dot(DwarfSwordMotion.HandBasis(guard).GetRotationQuaternion()))>.99999f,"guard preserves the accepted natural fist orientation while correcting blade indexing");
        Check((DwarfSwordMotion.SwordMount*Vector3.Up).DistanceTo(fingerMount*Vector3.Up)<.0001f,"longitudinal attachment correction preserves the finger-wrap handle axis");
        Check(Mathf.Abs((guard.WeaponOrientation*Vector3.Back).X)>.995f&&(guard.WeaponOrientation*Vector3.Right).Z<-.8f,"baseline broad faces outward and cutting edge faces forward");
        float lowest=1,faceMax=0;
        var bladeMesh=sword.GetNode<MeshInstance3D>("Blade");
        var faces=bladeMesh.Mesh.GetFaces();Vector3 faceNormal=Vector3.Zero;
        for(int i=0;i<faces.Length;i+=3){var normal=(faces[i+1]-faces[i]).Cross(faces[i+2]-faces[i]).Normalized();if(normal.Z>.9f){faceNormal=normal;break;}}
        Check(faceNormal.Length()>.99f,"actual blade triangle geometry supplies the broad-face normal");
        current=guard;dwarf.SamplePose("Idle",0);
        var idleNormal=(dwarf.GlobalBasis.Inverse()*bladeMesh.GlobalBasis*faceNormal).Normalized();var idleEdge=(dwarf.GlobalBasis.Inverse()*(bladeMesh.ToGlobal(new(mesh.Size.X/2,0,0))-bladeMesh.ToGlobal(new(-mesh.Size.X/2,0,0)))).Normalized();
        Check(Mathf.Abs(idleNormal.X)>.995f&&idleEdge.Z<-.8f,"actual idle geometry has outward broad face and forward cutting edge");
        foreach(bool hasShield in new[]{false,true}){
            Vector3 Tip(float t){current=DwarfSwordMotion.Sample(t,.774f,1.4f,true,0,0,hasShield);dwarf.SamplePose("Idle",0);var nativeTip=sword.GetNode<MeshInstance3D>("Tip");return dwarf.ToLocal(nativeTip.ToGlobal(new(0,.06f,0)));}
            var high=Tip(.70f*.774f);var low=Tip(.774f+.28f*.626f);float minX=high.X,maxX=high.X,minZ=high.Z,maxZ=high.Z;var previousTip=high;
            for(int step=1;step<=120;step++){
                var tip=Tip(Mathf.Lerp(.70f*.774f,.774f+.28f*.626f,step/120f));
                Check(tip.Y<=previousTip.Y+.001f,"actual mesh tip descends throughout the cut");previousTip=tip;
                minX=Mathf.Min(minX,tip.X);maxX=Mathf.Max(maxX,tip.X);minZ=Mathf.Min(minZ,tip.Z);maxZ=Mathf.Max(maxZ,tip.Z);
                var normal=(dwarf.GlobalBasis.Inverse()*bladeMesh.GlobalBasis*faceNormal).Normalized();Check(Mathf.Abs(normal.X)>.995f,"actual broad face stays outward during descending cut");
            }
            Check(high.Y-low.Y>1f&&maxX-minX<.025f&&high.Y-low.Y>1.3f*(maxZ-minZ),"actual blade motion is predominantly vertical without a lateral sweep");
            GD.Print($"VERTICAL MESH shield={hasShield}: fall={high.Y-low.Y:F3}m, lateral span={maxX-minX:F4}m, forward span={maxZ-minZ:F3}m");
            for(int i=0;i<=18;i++){
                float reference=.64f+i*.01f;float elapsed=PhaseElapsed(reference);
                var p=DwarfSwordMotion.Sample(elapsed,.774f,1.4f,true,0,0,hasShield);var v=Tip(elapsed+.001f)-Tip(elapsed-.001f);
                if(v.Length()/.002f<.10f){Check(elapsed>.774f,"only the stopped follow-through is excluded from a directional velocity metric");continue;}
                v=(v-p.Blade*v.Dot(p.Blade)).Normalized();
                Tip(elapsed);var actualEdge=(dwarf.GlobalBasis.Inverse()*(bladeMesh.ToGlobal(new(mesh.Size.X/2,0,0))-bladeMesh.ToGlobal(new(-mesh.Size.X/2,0,0)))).Normalized();var actualFace=(dwarf.GlobalBasis.Inverse()*bladeMesh.GlobalBasis*faceNormal).Normalized();
                float edge=Mathf.Abs(actualEdge.Dot(v)),face=Mathf.Abs(actualFace.Dot(v));lowest=Mathf.Min(lowest,edge);faceMax=Mathf.Max(faceMax,face);
                Check(edge>.95f&&face<.32f,"edge leads measured moving-mesh cutting trajectory");
                if(i==8){Check(edge>.995f&&face<.01f,"actual mesh cutting edge leads at the authoritative impact");GD.Print($"ACTUAL IMPACT GEOMETRY shield={hasShield}: edge={edge:F5}, face={face:F5}");}
            }
            var a=DwarfSwordMotion.Sample(0,.774f,1.4f,false,1,0,hasShield,0);float minUp=1,maxTipTravel=0;
            var joints=new[]{"RightShoulderPivot","RightElbowPivot","RightWristPivot"}.Select(name=>(Node3D)dwarf.FindChild(name,true,false)).ToArray();var startJoints=new Quaternion[3];var jointTravel=new float[3];
            for(int i=0;i<=120;i++){
                float phase=Mathf.Tau*i/120;var p=DwarfSwordMotion.Sample(0,.774f,1.4f,false,1,0,hasShield,phase);
                minUp=Mathf.Min(minUp,p.Blade.Y);maxTipTravel=Mathf.Max(maxTipTravel,(p.RightGrip+p.Blade*.72f).DistanceTo(a.RightGrip+a.Blade*.72f));
                Check(p.Blade.Y>.8f&&p.Blade.Z<-.45f,"walking remains restrained forward/up guard");
                Check(Mathf.Abs((p.WeaponOrientation*Vector3.Back).X)>.99f&&(p.WeaponOrientation*Vector3.Right).Z<-.8f,"walking retains forward edge with outward broad face");
                Check(p.LeftGrip==a.LeftGrip&&p.ShieldYaw==a.ShieldYaw,"sword phase never modifies accepted left-arm/shield calculation");
                current=p;shield.Visible=hasShield;dwarf.SamplePose("Walk",.6f*i/120);
                Check(dwarf.ToLocal(dwarf.HandAttachment(false).GlobalPosition).DistanceTo(p.RightGrip)<.003f,"walking grip remains reachable and attached");
                Check((joints[2].GlobalPosition-joints[1].GlobalPosition).AngleTo(dwarf.HandAttachment(false).GlobalPosition-joints[2].GlobalPosition)<Mathf.DegToRad(65),"accepted walking movement retains a restrained wrist bend after baseline roll correction");
                var walkFace=(dwarf.GlobalBasis.Inverse()*bladeMesh.GlobalBasis*faceNormal).Normalized();Check(Mathf.Abs(walkFace.X)>.99f,"actual walking blade triangle face remains outward");
                for(int joint=0;joint<3;joint++){var q=(dwarf.GlobalBasis.Inverse()*joints[joint].GlobalBasis).GetRotationQuaternion().Normalized();if(i==0)startJoints[joint]=q;jointTravel[joint]=Mathf.Max(jointTravel[joint],2*Mathf.Acos(Mathf.Clamp(Mathf.Abs(q.Dot(startJoints[joint])),0,1)));}
            }
            Check(jointTravel.All(angle=>angle>Mathf.DegToRad(1)),"walking articulates shoulder, elbow and wrist rather than moving a detached weapon");
            Check(maxTipTravel>.065f&&maxTipTravel<.18f,"visible but restrained complete-cycle sword movement");
            GD.Print($"WALK shield={hasShield}: minUp={minUp:F3}, max tip excursion={maxTipTravel:F3}m; shoulder/elbow/wrist degrees={string.Join(",",jointTravel.Select(a=>Mathf.RadToDeg(a).ToString("F2")))}");
        }
        GD.Print($"CUTTING WINDOW: minimum edge-leading={lowest:F4}, maximum flat-leading={faceMax:F4}");
    }
    static float PhaseElapsed(float phase)
    {
        if(phase<=.60f)return .70f*.774f*phase/.60f;
        if(phase<=.72f)return Mathf.Lerp(.70f*.774f,.774f,(phase-.60f)/.12f);
        if(phase<=.82f)return Mathf.Lerp(.774f,.774f+.28f*.626f,(phase-.72f)/.10f);
        return Mathf.Lerp(.774f+.28f*.626f,1.4f,(phase-.82f)/.78f);
    }
    void Sample(float reference){Seek("Combat/Attack",reference);float elapsed=PhaseElapsed(reference);current=DwarfSwordMotion.Sample(elapsed,.774f,1.4f,true,0,0,shield.Visible);dwarf.SamplePose("Idle",0);}
    async Task Frame(){await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);if(DisplayServer.GetName()!="headless")await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);}
}
