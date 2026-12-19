using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace ZSecureVault;

internal enum VaultDoorEvent { Idle, Verifying, Opening, Rejected, Closing, Sealing }

// Presentation only. The renderer receives an integer tier, never credential material.
internal sealed class VaultDoorArt : FrameworkElement
{
    private readonly VaultMotion state=new();
    private readonly DispatcherTimer motion=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(33)};
    private readonly Stopwatch clock=new();
    private double last, orbit, unlockPhase;
    private string? lastCaption;
    private bool initialReplay;
    public VaultAnimationQuality Quality {get;init;}=VaultAnimationQuality.Balanced;
    private TimeSpan IdleInterval=>TimeSpan.FromMilliseconds(Quality==VaultAnimationQuality.High?33:50);
    private TimeSpan ActiveInterval=>TimeSpan.FromMilliseconds(Quality switch{VaultAnimationQuality.Low=>80,VaultAnimationQuality.High=>16,_=>33});
    private bool AnimateIdle=>UnlockScene&&Quality!=VaultAnimationQuality.Low;
    public bool AnimateSelection { get; init; }
    // Neutral unlock artwork: never tied to master password content or strength.
    public bool UnlockScene { get; init; }
    private VaultDoorEvent scene;
    private double eventProgress;
    private bool EventActive=>scene!=VaultDoorEvent.Idle&&scene!=VaultDoorEvent.Verifying&&eventProgress<1;
    private bool Verifying=>scene==VaultDoorEvent.Verifying;
    private double EventDuration=>Quality==VaultAnimationQuality.Low?.36:.68;
    public void PlayEvent(VaultDoorEvent value){scene=value;eventProgress=0;if(Quality==VaultAnimationQuality.Off||!SystemParameters.ClientAreaAnimation)eventProgress=1;SyncMotion();InvalidateVisual();PublishCaption();}
    private static DrawingGroup? unlockTrack, unlockScanner, unlockLatch, unlockPulse, rejectionLight, openChamber, sealLight;
    private static readonly DrawingGroup?[] settled=new DrawingGroup?[5], locks=new DrawingGroup?[7];
    private Window? motionOwner;
    private static DrawingGroup? chassis, hub, baseRing, legendaryPulse;
    private static readonly DrawingGroup?[] armor=new DrawingGroup?[4], piston=new DrawingGroup?[4], ring=new DrawingGroup?[4], light=new DrawingGroup?[4];
    private static readonly Point Center=new(180,180);
    private static readonly string[] Colors={"#A6A1B2","#AE8BFA","#F38DFF","#FFD27B"};
    public VaultDoorArt(){
        motion.Tick+=(_,_)=>Advance();
        Loaded+=(_,_)=>{motionOwner=Window.GetWindow(this);if(motionOwner!=null)motionOwner.StateChanged+=OwnerStateChanged;
            SyncMotion();};
        Unloaded+=(_,_)=>{if(motionOwner!=null)motionOwner.StateChanged-=OwnerStateChanged;motionOwner=null;StopMotion();};
        IsVisibleChanged+=(_,_)=>SyncMotion();SizeChanged+=(_,_)=>SyncMotion();
    }
    public event EventHandler? MotionChanged;
    public string MotionCaption {
        get {
            if(scene==VaultDoorEvent.Sealing)return EventActive?"Engaging locking bolts…":"Entry sealed · visual only";
            if(!state.Active)return Tier==0?"Awaiting input · visual preview":"Assembly complete · visual tier only";
            if(state.Position>state.Target)return "Retracting locking hardware…";
            double phase=state.Position-Math.Floor(state.Position);
            return phase<.35?"Aligning mechanical gears…":phase<.58?"Installing armor plates…":phase<.86?"Extending locking bolts…":"Energizing security rings…";
        }
    }
    public void Replay(){scene=VaultDoorEvent.Idle;eventProgress=0;int target=Tier;state.Retarget(0,false);state.Retarget(target,CanAnimate);SyncMotion();InvalidateVisual();PublishCaption();}
    public int Tier {get=>state.Target;set{int next=Math.Clamp(value,0,4);if(next==Tier)return;state.Retarget(next,CanAnimate);SyncMotion();InvalidateVisual();PublishCaption();}}
    private void OwnerStateChanged(object? sender,EventArgs e)=>SyncMotion();
    private bool CanAnimate=>Quality!=VaultAnimationQuality.Off&&IsLoaded&&IsVisible&&motionOwner?.WindowState!=WindowState.Minimized&&ActualWidth>=100&&ActualHeight>=100&&SystemParameters.ClientAreaAnimation;
    private void PublishCaption(){string caption=MotionCaption;if(caption==lastCaption)return;lastCaption=caption;MotionChanged?.Invoke(this,EventArgs.Empty);}
    private void StopMotion(){bool changed=motion.IsEnabled||state.Active;motion.Stop();clock.Stop();state.Snap();if(IsLoaded&&EventActive&&(!IsVisible||motionOwner?.WindowState==WindowState.Minimized||!SystemParameters.ClientAreaAnimation||Quality==VaultAnimationQuality.Off)){eventProgress=1;changed=true;}if(changed)InvalidateVisual();PublishCaption();}
    private void SyncMotion(){
        if(AnimateSelection&&!initialReplay&&CanAnimate){initialReplay=true;Replay();return;}
        if(!CanAnimate||(!state.Active&&!EventActive&&!AnimateIdle&&!Verifying)){StopMotion();return;}
        if(!motion.IsEnabled){motion.Interval=state.Active||EventActive||Verifying?ActiveInterval:IdleInterval;clock.Restart();last=0;motion.Start();}
    }
    private void Advance(){
        if(!CanAnimate){StopMotion();return;}
        double now=clock.Elapsed.TotalSeconds;double delta=Math.Clamp(now-last,0,.12);last=now;
        if(EventActive)eventProgress=Math.Min(1,eventProgress+delta/EventDuration);
        if(UnlockScene){orbit=(orbit+delta*(Verifying?150:22))%360;unlockPhase=Math.Clamp(unlockPhase+delta*(Verifying?2.1:-3.2),0,1);}
        var interval=state.Active||EventActive||Verifying?ActiveInterval:IdleInterval;if(motion.Interval!=interval)motion.Interval=interval;
        state.Advance(delta);InvalidateVisual();PublishCaption();
        if(!state.Active&&!EventActive&&!AnimateIdle&&!Verifying)StopMotion();
    }
    private static Color C(string value)=>(Color)ColorConverter.ConvertFromString(value)!;
    private static SolidColorBrush B(string value)=>new(C(value));
    private static Pen P(string value,double width)=>new(B(value),width);
    private static Brush Metal(string hi,string lo)=>new LinearGradientBrush(new GradientStopCollection{new(C(lo),0),new(C(hi),.17),new(C(lo),.31),new(C(hi),.48),new(C(lo),.67),new(C(hi),.82),new(C(lo),1)},35);
    private static Brush Steel(string hi,string lo)=>new RadialGradientBrush(new GradientStopCollection{new(C(hi),0),new(C(lo),.70),new(C(hi),.89),new(C(lo),1)}){GradientOrigin=new Point(.27,.23)};
    private static Brush? backdrop, chamber, panelGlow;
    public static Brush Backdrop()=>backdrop??=Frozen(new RadialGradientBrush(new GradientStopCollection{new(C("#512759"),0),new(C("#211529"),.48),new(C("#100D16"),1)}){Center=new Point(.5,.45),GradientOrigin=new Point(.5,.4),RadiusX=.82,RadiusY=.92});
    // Bound the drawing explicitly: off-canvas diagonals must not change the brush's viewbox.
    public static Brush Chamber(){if(chamber!=null)return chamber;var drawing=Layer(dc=>{
        var bounds=new Rect(0,0,800,480);dc.PushClip(new RectangleGeometry(bounds));
        dc.DrawRectangle(Backdrop(),null,bounds);
        for(int x=-320;x<900;x+=132){dc.DrawLine(P("#18101F",3),new Point(x,0),new Point(x+300,480));dc.DrawLine(P("#38263F",.8),new Point(x+4,0),new Point(x+304,480));}
        dc.Pop();
    });var brush=new DrawingBrush(drawing){Viewbox=new Rect(0,0,800,480),ViewboxUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,1,1),ViewportUnits=BrushMappingMode.RelativeToBoundingBox,AlignmentX=AlignmentX.Center,AlignmentY=AlignmentY.Center,Stretch=Stretch.UniformToFill};brush.Freeze();return chamber=brush;}
    public static Brush PanelGlow()=>panelGlow??=Frozen(new LinearGradientBrush(new GradientStopCollection{new(C("#291C35"),0),new(C("#21172B"),.55),new(C("#18121F"),1)},0));
    private static T Frozen<T>(T value) where T:Freezable{value.Freeze();return value;}
    public static string TierName(int value)=>value switch{1=>"Basic",2=>"Reinforced",3=>"Fortified",4=>"Legendary",_=>"Unrated"};
    public static Brush TierBrush(int value)=>B(value>0?Colors[Math.Clamp(value,1,4)-1]:"#9884B1");
    private static DrawingGroup Layer(Action<DrawingContext> draw){var layer=new DrawingGroup();using(var dc=layer.Open())draw(dc);layer.Freeze();return layer;}
    private static void Disc(DrawingContext dc,double r,string hi,string lo,string edge,double w=1.5)=>dc.DrawEllipse(Steel(hi,lo),P(edge,w),Center,r,r);
    private static void Circle(DrawingContext dc,double r,string color,double w)=>dc.DrawEllipse(null,P(color,w),Center,r,r);
    private static Point Polar(double r,double angle){double a=angle*Math.PI/180;return new(180+r*Math.Cos(a),180+r*Math.Sin(a));}
    private static Geometry Sector(double outer,double inner,double start,double sweep){var g=new StreamGeometry();using(var s=g.Open()){s.BeginFigure(Polar(outer,start),true,true);s.ArcTo(Polar(outer,start+sweep),new Size(outer,outer),0,sweep>180,SweepDirection.Clockwise,true,false);s.LineTo(Polar(inner,start+sweep),true,false);s.ArcTo(Polar(inner,start),new Size(inner,inner),0,sweep>180,SweepDirection.Counterclockwise,true,false);}g.Freeze();return g;}
    private static void Bolt(DrawingContext dc,Point p,double r){dc.DrawEllipse(Metal("#C2B5CD","#41354B"),P("#0F0B15",1),p,r,r);dc.DrawLine(P("#282030",1.5),new Point(p.X-r*.55,p.Y),new Point(p.X+r*.55,p.Y));}
    private static void EnsureLayers(){
        if(chassis!=null)return;
        chassis=Layer(dc=>{
            var halo=new RadialGradientBrush(new GradientStopCollection{new(C("#43254F"),0),new(C("#211429"),.75),new(Color.FromArgb(0,44,20,54),1)});dc.DrawEllipse(halo,null,Center,179,179);
            Disc(dc,158,"#807086","#251E2D","#A692AD",2);Circle(dc,151,"#0D0A12",5);Disc(dc,147,"#62546D","#201928","#8D7B98");Circle(dc,139,"#120D18",4);Disc(dc,135,"#494151","#17131E","#6E5B7B");
            for(int i=0;i<20;i++)Bolt(dc,Polar(146,i*18),3.4);
            for(int i=0;i<6;i++){dc.PushTransform(new RotateTransform(i*60,180,180));dc.DrawRoundedRectangle(Metal("#76677F","#241D2D"),P("#110D17",2),new Rect(161,15,38,20),3,3);Bolt(dc,new Point(170,25),2.5);Bolt(dc,new Point(190,25),2.5);dc.Pop();}
            Disc(dc,111,"#67596F","#17111E","#7F6C8C");Circle(dc,104,"#15101B",3);Disc(dc,99,"#4E4059","#18121F","#7B6687");
        });
        baseRing=Layer(dc=>{Circle(dc,91,"#100C16",5);Circle(dc,87,"#796A85",1.4);for(int i=0;i<16;i++){dc.PushTransform(new RotateTransform(i*22.5,180,180));dc.DrawRoundedRectangle(Metal("#9785A1","#34283F"),P("#15101B",.8),new Rect(176,89,8,13),1,1);dc.Pop();}});
        hub=Layer(dc=>{Disc(dc,58,"#A99AB5","#2A2035","#9986A5",2);Circle(dc,52,"#110D18",4);Disc(dc,48,"#6C567B","#21162B","#BCA2CA");for(int i=0;i<6;i++)Bolt(dc,Polar(53,i*60),2.6);});
    }
    private static void EnsureTierLayers(){
        if(armor[3]!=null && light[3]!=null)return;
        for(int stage=1;stage<=4;stage++){
            int k=stage-1;string tint=Colors[k];double outer=new[]{119d,133d,147d,162d}[k],inner=outer-10;
            armor[k]=Layer(dc=>{var g=Sector(outer,inner,-27,54);dc.DrawGeometry(Metal(stage==4?"#D5AC70":"#9E8CAC",stage==4?"#49301C":"#282031"),P("#100C17",1.8),g);dc.DrawGeometry(null,P(stage==4?"#E5BD84":"#A28BB2",.9),Sector(outer-2,inner+2,-25,50));Bolt(dc,Polar(outer-7,-19),2.7);Bolt(dc,Polar(outer-7,19),2.7);});
            ring[k]=Layer(dc=>{double r=outer-17;Circle(dc,r,"#100C15",7);Circle(dc,r,stage==4?"#9D6A38":"#665172",4);Circle(dc,r+2,tint,1.2);for(int i=0;i<12;i++){dc.PushTransform(new RotateTransform(i*30,180,180));dc.DrawRoundedRectangle(Metal("#B4A1C0","#34263F"),P("#110D17",.6),new Rect(177,180-r-2,6,6),1,1);dc.Pop();}});
            piston[k]=Layer(dc=>{ // right-facing hydraulic cylinder and steel locking shaft
                double x=252+k*3;dc.DrawRoundedRectangle(Metal("#B6A7C1","#35283F"),P("#100B15",1.4),new Rect(x,174,Math.Max(12,outer-72-k*3),12),4,4);
                dc.DrawRoundedRectangle(Metal(stage==4?"#E9BF7D":"#867594",stage==4?"#5F3A1D":"#251A30"),P("#100C16",1.4),new Rect(x+7,168,25,24),4,4);
                dc.DrawRoundedRectangle(Metal("#D0C0DB","#40324B"),P("#15101B",1),new Rect(x+2,170,7,20),2,2);dc.DrawLine(P(tint,2),new Point(x+11,173),new Point(x+26,173));
            });
            light[k]=Layer(dc=>{double r=outer-5;for(int i=0;i<6;i++){dc.PushTransform(new RotateTransform(i*60,180,180));dc.DrawGeometry(B(tint),null,Sector(r+1,r-3,-19,38));dc.DrawGeometry(B(stage==4?"#FFF1C5":"#F6CCFF"),null,Sector(r,r-1,-13,26));dc.Pop();}});
        }
    }
    private static void DrawRotated(DrawingContext dc,Drawing drawing,double angle,double offset=0){dc.PushTransform(new RotateTransform(angle,180,180));if(offset!=0)dc.PushTransform(new TranslateTransform(offset,0));dc.DrawDrawing(drawing);if(offset!=0)dc.Pop();dc.Pop();}
    // Full settled tiers are immutable and shared across entry selection, privacy refresh, and editor instances.
    private static DrawingGroup Settled(int tier)=>settled[tier]??=Layer(dc=>DrawAssembly(dc,tier));
    private static DrawingGroup LockArt(int variant)=>locks[variant]??=Layer(dc=>{
        var accent=variant>=5?B(variant==6?"#F5BDFF":"#D18CFA"):TierBrush(variant);
        var shackle=new StreamGeometry();using(var g=shackle.Open()){g.BeginFigure(new Point(163,177),false,false);g.LineTo(new Point(163,158),true,false);g.BezierTo(new Point(163,134),new Point(197,134),new Point(197,158),true,false);g.LineTo(new Point(197,177),true,false);}shackle.Freeze();
        dc.DrawGeometry(null,new Pen(accent,5),shackle);
        dc.DrawRoundedRectangle(Metal("#665475","#241A30"),new Pen(accent,2),new Rect(151,173,58,45),7,7);dc.DrawEllipse(accent,null,new Point(180,188),4.5,4.5);dc.DrawRoundedRectangle(accent,null,new Rect(178,188,4,11),2,2);
    });
    private static void DrawAssembly(DrawingContext dc,double pos){
        if(pos>0)EnsureTierLayers();
        dc.DrawDrawing(chassis!);DrawRotated(dc,baseRing!,pos*35);
        for(int k=0;k<4;k++){
            int stage=k+1;double align=VaultMotion.Phase(pos,stage,0,.35),plate=VaultMotion.Phase(pos,stage,.08,.58),bolt=VaultMotion.Phase(pos,stage,.43,.86),power=VaultMotion.Phase(pos,stage,.78,1);
            if(align>0){dc.PushOpacity(align);DrawRotated(dc,ring[k]!, (1-align)*75+k*9);dc.Pop();}
            if(plate>0){dc.PushOpacity(plate);for(int i=0;i<6;i++)DrawRotated(dc,armor[k]!,i*60+k*10+(1-plate)*20,(1-plate)*36);dc.Pop();}
            // Higher-tier locking shafts replace the previous set instead of stacking over it.
            double replacement=k<3?VaultMotion.Phase(pos,stage+1,.08,.43):0;
            if(bolt>0&&replacement<1){dc.PushOpacity(bolt*(1-replacement));for(int i=0;i<(k>=2?6:3);i++)DrawRotated(dc,piston[k]!,i*(k>=2?60:120)+k*15,-(1-bolt)*30);dc.Pop();}
            if(power>0){dc.PushOpacity(power);dc.DrawDrawing(light[k]!);dc.Pop();}
        }
        dc.DrawDrawing(hub!);dc.DrawDrawing(LockArt(Math.Clamp((int)Math.Ceiling(pos),0,4)));
        if(pos>3.78&&pos<4){legendaryPulse??=Layer(d=>{Circle(d,167,"#FFE8A0",3);Circle(d,56,"#FFD27B",4);});dc.PushOpacity(Math.Sin(Math.PI*(pos-3.78)/.22));dc.DrawDrawing(legendaryPulse);dc.Pop();}
    }
    private static void EnsureUnlockLayers(){
        unlockTrack??=Layer(d=>{Circle(d,176,"#453050",1);Circle(d,170,"#32223F",2);for(int i=0;i<60;i++)d.DrawLine(P(i%5==0?"#9464B4":"#4A335B",i%5==0?1.5:.7),Polar(172,i*6),Polar(176,i*6));});
        unlockScanner??=Layer(d=>{for(int i=0;i<3;i++){d.DrawGeometry(B("#614075"),null,Sector(175,165,i*120,45));d.DrawGeometry(B("#D58DFF"),null,Sector(172,168,i*120+6,30));d.DrawGeometry(B("#F3C9FF"),null,Sector(171,169,i*120+20,12));}});
        unlockLatch??=Layer(d=>{d.DrawRoundedRectangle(Metal("#B0A0BC","#302438"),P("#160F20",1.4),new Rect(277,170,39,20),3,3);d.DrawRoundedRectangle(Metal("#776283","#2B2035"),P("#15101B",1),new Rect(290,165,20,30),4,4);Bolt(d,new Point(300,172),2.2);Bolt(d,new Point(300,188),2.2);d.DrawLine(P("#B77AE3",2),new Point(279,177),new Point(287,177));});
        unlockPulse??=Layer(d=>Circle(d,46,"#D18CFA",2.2));
        rejectionLight??=Layer(d=>{Circle(d,171,"#FF526E",5);Circle(d,132,"#C92B50",3);Circle(d,46,"#FF6980",4);});
        openChamber??=Layer(d=>{Disc(d,156,"#30233B","#0B0811","#9679AD",3);Disc(d,143,"#170E22","#08060D","#513961",4);Circle(d,126,"#9E66D3",2);for(int i=0;i<12;i++)DrawRotated(d,unlockLatch!,i*30,-20);});
    }
    protected override void OnRender(DrawingContext dc){
        base.OnRender(dc);double size=Math.Min(ActualWidth,ActualHeight);if(size<=0)return;EnsureLayers();
        dc.PushClip(new RectangleGeometry(new Rect(0,0,ActualWidth,ActualHeight)));dc.PushTransform(new TranslateTransform((ActualWidth-size)/2,(ActualHeight-size)/2));dc.PushTransform(new ScaleTransform(size/360,size/360));
        if(UnlockScene){
            EnsureUnlockLayers();dc.DrawDrawing(unlockTrack!);
            double t=eventProgress*eventProgress*(3-2*eventProgress);
            double open=scene==VaultDoorEvent.Opening?Math.Clamp((t-.26)/.74,0,1):scene==VaultDoorEvent.Closing?1-t:0;
            double retract=scene==VaultDoorEvent.Opening?Math.Min(1,t*3):scene==VaultDoorEvent.Closing?1-t:0;
            if(open>0)dc.DrawDrawing(openChamber!);
            // Hinge-style perspective: contract the door about its left edge, leaving the chamber exposed.
            dc.PushTransform(new ScaleTransform(1-.86*open,1,24,180));
            dc.DrawDrawing(chassis!);DrawRotated(dc,baseRing!,-orbit*.38);DrawRotated(dc,unlockScanner!,orbit);
            double travel=unlockPhase*7-retract*28;
            for(int i=0;i<6;i++)DrawRotated(dc,unlockLatch!,i*60+30,travel);
            dc.DrawDrawing(hub!);dc.PushOpacity(.48+.32*Math.Sin(orbit*Math.PI/180));dc.DrawDrawing(unlockPulse!);dc.Pop();dc.DrawDrawing(LockArt(Verifying?6:5));
            dc.Pop();
            if(scene==VaultDoorEvent.Rejected){dc.PushOpacity(.22+.78*(1-t));dc.DrawDrawing(rejectionLight!);dc.Pop();}
        }else if(scene==VaultDoorEvent.Sealing&&EventActive){
            dc.DrawDrawing(Settled(Tier));EnsureUnlockLayers();double t=eventProgress*eventProgress*(3-2*eventProgress);
            dc.PushOpacity(Math.Sin(t*Math.PI));for(int i=0;i<6;i++)DrawRotated(dc,unlockLatch!,i*60+30,-22*(1-t));dc.Pop();
            sealLight??=Layer(d=>{Circle(d,165,"#98E7B6",3);Circle(d,47,"#98E7B6",3);});dc.PushOpacity(Math.Sin(t*Math.PI));dc.DrawDrawing(sealLight);dc.Pop();
        }else if(state.Active){DrawAssembly(dc,state.Position);}
        else{dc.DrawDrawing(Settled(Tier));}
        dc.Pop();dc.Pop();dc.Pop();
    }
}
