#nullable enable
using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Ashenfall.Characters;
namespace Ashenfall.Validation;

public partial class SwordKeyPosePreview
{
    bool animated,playing;float elapsed,speed=1;
    Button playPause=null!,single=null!;CheckButton loop=null!;OptionButton rate=null!;HSlider timeline=null!;Label clock=null!;
    void BuildPlaybackUi(VBoxContainer box)
    {
        var row=new HBoxContainer();box.AddChild(row);
        playPause=new Button{Text="Play",FocusMode=Control.FocusModeEnum.None};row.AddChild(playPause);playPause.Pressed+=PlayPause;
        single=new Button{Text="Single attack",FocusMode=Control.FocusModeEnum.None};row.AddChild(single);single.Pressed+=()=>{loop.SetPressedNoSignal(false);EnterAnimation(0,true);};
        loop=new CheckButton{Text="Loop"};row.AddChild(loop);
        row.AddChild(new Label{Text="  Speed"});rate=new OptionButton();foreach(var text in new[]{"1.0x","0.5x","0.25x"})rate.AddItem(text);row.AddChild(rate);rate.ItemSelected+=index=>speed=new[]{1f,.5f,.25f}[(int)index];
        clock=new Label();row.AddChild(clock);
        var line=new HBoxContainer();box.AddChild(line);line.AddChild(new Label{Text="Candidate 3 timeline"});
        timeline=new HSlider{MinValue=0,MaxValue=SwordJointPreviewAnimation.Duration,Step=.001,CustomMinimumSize=new(580,24),TooltipText="Scrubbing pauses playback. Impact at "+SwordJointPreviewAnimation.Impact.ToString("F3")+" s."};line.AddChild(timeline);timeline.ValueChanged+=time=>EnterAnimation((float)time,false);
        line.AddChild(new Label{Text="Space: play/pause | pose controls return to static review"});
    }
    void StaticSelection(){animated=false;playing=false;if(compare is not null)compare.Disabled=false;}
    void EnterAnimation(float seconds,bool play)
    {
        candidate=2;candidates.Select(2);compare.SetPressedNoSignal(false);compare.Disabled=true;
        animated=true;elapsed=Mathf.Clamp(seconds,0,SwordJointPreviewAnimation.Duration);playing=play;Apply();
    }
    void PlayPause()
    {
        if(!ready)return;
        if(animated&&playing){playing=false;Apply();return;}
        EnterAnimation(!animated||elapsed>=SwordJointPreviewAnimation.Duration?0:elapsed,true);
    }
    public override void _Process(double delta)
    {
        if(!ready||!playing)return;
        elapsed+=(float)delta*speed;
        if(elapsed>=SwordJointPreviewAnimation.Duration){if(loop.ButtonPressed)elapsed%=SwordJointPreviewAnimation.Duration;else{elapsed=SwordJointPreviewAnimation.Duration;playing=false;}}
        Apply();
    }
    void RefreshPlaybackUi()
    {
        if(timeline is null)return;timeline.SetValueNoSignal(elapsed);playPause.Text=playing?"Pause":"Play";
        string phase=elapsed<SwordJointPreviewAnimation.Times[1]?"Preparation":elapsed<SwordJointPreviewAnimation.Impact?"Descending strike":elapsed<SwordJointPreviewAnimation.Times[3]?"Follow-through":"Recovery";
        clock.Text=$"  {elapsed:F3} / {SwordJointPreviewAnimation.Duration:F3} s | impact {SwordJointPreviewAnimation.Impact:F3} s | {(animated?phase:"Static selection")}";
    }
    void ValidateAnimation()
    {
        var a=actors[2];var keys=SwordKeyPoseCandidates.Sets[2].Poses;
        Check(keys.All(k=>k.Wrist==0),"candidate 3 has a steady local wrist at every key");
        Check(SwordJointPreviewAnimation.Timing.CycleMs==1400&&SwordJointPreviewAnimation.Timing.ImpactMs==774,"existing approved sword timing reference");
        for(int i=0;i<5;i++)Check(SwordJointPreviewAnimation.Sample(SwordJointPreviewAnimation.Times[i])==keys[i],"authored joint key is retained at its timeline time");
        Check(SwordJointPreviewAnimation.Sample(SwordJointPreviewAnimation.Duration)==keys[0],"cycle finishes at accepted guard");
        var beforeWind=SwordKeyPoseCandidates.Sets[2].Poses[1] with{Shoulder=new(46,-4,6),Elbow=8,Torso=new(3,-6,0)};
        ApplyJointKey(a,beforeWind);float oldHeight=a.Model.ToLocal(a.Sword.GlobalPosition).Y;
        ApplyJointKey(a,keys[1]);float newHeight=a.Model.ToLocal(a.Sword.GlobalPosition).Y;
        Check(newHeight>oldHeight+.06f,"revised wind-up visibly raises the sword hand");
        Node3D bladeMesh=a.Sword.GetNode<Node3D>("Blade");
        Vector3 Point(float time,float along){ApplyJointKey(a,SwordJointPreviewAnimation.Sample(time));return a.Rig.ToLocal(a.Sword.ToGlobal(new(0,along,0)));}
        var wrist=a.Wrist.Basis;float maxJointStep=0,maxGripStep=0,minEdge=1,maxFace=0,impactEdge=0,minAt=0,backPull=0,furthest=float.PositiveInfinity;int movingSamples=0;
        var previous=new[]{a.Shoulder.Basis.GetRotationQuaternion(),a.Elbow.Basis.GetRotationQuaternion(),a.Torso.Basis.GetRotationQuaternion()};
        var previousGrip=Point(0,0);
        for(int i=0;i<=168;i++){
            float t=SwordJointPreviewAnimation.Duration*i/168;var key=SwordJointPreviewAnimation.Sample(t);ApplyJointKey(a,key);
            var joints=new[]{a.Shoulder.Basis.GetRotationQuaternion(),a.Elbow.Basis.GetRotationQuaternion(),a.Torso.Basis.GetRotationQuaternion()};
            if(i>0)for(int joint=0;joint<joints.Length;joint++)maxJointStep=Mathf.Max(maxJointStep,previous[joint].AngleTo(joints[joint]));previous=joints;
            var grip=a.Rig.ToLocal(a.Sword.GlobalPosition);maxGripStep=Mathf.Max(maxGripStep,grip.DistanceTo(previousGrip));previousGrip=grip;
            Check(a.Wrist.Basis.IsEqualApprox(wrist)&&a.Sword.Transform==new Transform3D(Ashenfall.Characters.DwarfSwordMotion.SwordMount,Vector3.Zero),"steady wrist and constant sword attachment while sampling");
            if(t>=SwordJointPreviewAnimation.Impact&&t<=SwordJointPreviewAnimation.Times[3]){furthest=Mathf.Min(furthest,grip.Z);backPull=Mathf.Max(backPull,grip.Z-furthest);}
        }
        // Observe actual attached geometry; never feed measurements into a pose or weapon correction.
        for(int i=1;i<=38;i++){
            float t=Mathf.Lerp(SwordJointPreviewAnimation.Times[1],SwordJointPreviewAnimation.Times[3],i/40f);
            foreach(float along in new[]{.25f,.50f,.75f}){
                var v=(Point(t+.001f,along)-Point(t-.001f,along))/.002f;if(v.Length()<.10f)continue;
                Point(t,along);var axis=(a.Rig.GlobalBasis.Inverse()*a.Sword.GlobalBasis*Vector3.Up).Normalized();v=(v-axis*axis.Dot(v)).Normalized();
                var edge=(a.Rig.GlobalBasis.Inverse()*bladeMesh.GlobalBasis*Vector3.Right).Normalized();var face=(a.Rig.GlobalBasis.Inverse()*bladeMesh.GlobalBasis*Vector3.Back).Normalized();
                if(Mathf.Abs(edge.Dot(v))<minEdge){minEdge=Mathf.Abs(edge.Dot(v));minAt=t;}maxFace=Mathf.Max(maxFace,Mathf.Abs(face.Dot(v)));movingSamples++;
            }
        }
        var impactVelocity=(Point(SwordJointPreviewAnimation.Impact+.001f,.75f)-Point(SwordJointPreviewAnimation.Impact-.001f,.75f))/.002f;
        Point(SwordJointPreviewAnimation.Impact,.75f);var bladeAxis=(a.Rig.GlobalBasis.Inverse()*a.Sword.GlobalBasis*Vector3.Up).Normalized();impactVelocity=(impactVelocity-bladeAxis*bladeAxis.Dot(impactVelocity)).Normalized();impactEdge=Mathf.Abs((a.Rig.GlobalBasis.Inverse()*a.Sword.GlobalBasis*Vector3.Right).Dot(impactVelocity));
        Check(movingSamples>0&&minEdge>maxFace&&impactEdge>.98f,"cutting edge leads the moving blade through the sampled strike and follow-through");
        Check(backPull<.005f,"no material backward grip pull during follow-through");
        Check(maxJointStep<Mathf.DegToRad(7)&&maxGripStep<.055f,"sampled local joints and grip remain continuous");
        GD.Print($"ANIMATION METRICS: hand wind-up {oldHeight:F3} -> {newHeight:F3}m; max 1/120s joint step {Mathf.RadToDeg(maxJointStep):F2}deg; hand step {maxGripStep:F4}m; follow hand retreat {backPull:F4}m");
        GD.Print($"CUT GEOMETRY: {movingSamples} moving samples; min transverse edge {minEdge:F4} at {minAt:F3}s; max face {maxFace:F4}; impact edge {impactEdge:F4}");
        // Check the actual playback controls without waiting for real-time animation.
        EnterAnimation(0,true);_Process(.10);float at=elapsed;PlayPause();_Process(.10);Check(elapsed==at&&!playing,"pause freezes the preview clock");
        rate.Select(2);rate.EmitSignal(OptionButton.SignalName.ItemSelected,2L);EnterAnimation(0,true);_Process(.10);Check(Mathf.Abs(elapsed-.025f)<.0001f,"slow motion scales only the preview clock");
        playing=false;timeline.Value=SwordJointPreviewAnimation.Impact;Check(animated&&!playing&&Mathf.Abs(elapsed-SwordJointPreviewAnimation.Impact)<.001f,"timeline scrubbing pauses at impact");
        speed=1;rate.Select(0);loop.SetPressedNoSignal(true);EnterAnimation(SwordJointPreviewAnimation.Duration-.02f,true);_Process(.04);Check(playing&&elapsed<.03f,"loop wraps without changing combat timing");
        loop.SetPressedNoSignal(false);EnterAnimation(0,true);_Process(SwordJointPreviewAnimation.Duration+.1f);Check(!playing&&elapsed==SwordJointPreviewAnimation.Duration,"single attack stops at guard");
        StaticSelection();Apply();
    }
    async Task CaptureAnimation()
    {
        if(DisplayServer.GetName()=="headless")throw new InvalidOperationException("Animation capture requires a rendered display.");
        var output=ProjectSettings.GlobalizePath("res://docs/architecture/images/09D4_12");var frames=ProjectSettings.GlobalizePath("res://.godot/09D4_12_frames");System.IO.Directory.CreateDirectory(output);System.IO.Directory.CreateDirectory(frames);
        candidate=2;candidates.Select(2);compare.SetPressedNoSignal(false);close.SetPressedNoSignal(false);loop.SetPressedNoSignal(false);
        async Task Draw(){await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);}
        foreach(int angle in new[]{0,1})foreach(bool withShield in new[]{false,true}){
            view=angle;views.Select(view);shield.SetPressedNoSignal(withShield);
            for(int frame=0;frame<=66;frame++){
                EnterAnimation(Mathf.Clamp(frame/30f-.25f,0,SwordJointPreviewAnimation.Duration),false);await Draw();
                GetViewport().GetTexture().GetImage().SavePng(frames+$"/{(angle==0?"gameplay":"side")}_{(withShield?"shield":"sword")}_{frame:D3}.png");
            }
        }
        foreach(int angle in new[]{0,1,2}){
            view=angle;views.Select(view);shield.SetPressedNoSignal(false);
            foreach(int key in new[]{0,1,2,3,4}){StaticSelection();pose=key;poses.Select(key);Apply();await Draw();GetViewport().GetTexture().GetImage().SavePng(output+$"/{new[]{"gameplay","side","front"}[angle]}_{key}.png");}
        }
    }
}
