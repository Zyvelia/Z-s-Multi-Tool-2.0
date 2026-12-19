using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ZAudio.Core;
using Za = ZAudio.Player;

namespace ZMediaCenter;

public partial class PlayerWindow
{
    private Za.MediaPlayer? analysisPlayer;
    private bool analysisRequested,analysisBusy;
    private string? analysisError;
    private long lastCapture=-1,lastFrame=-1,lastSignalTime;
    private object? lastSignalSource;
    private bool VisualizationActive=>!closing&&nowPageOpen&&IsVisible&&layout.VisualizationMode!="Off"&&playing&&opened&&incomingAudio==null;
    private void InitializeVisualization()=>ApplyVisualizationPreferences();
    private void ApplyVisualizationPreferences()
    {
        nowPageTimer.Interval=TimeSpan.FromMilliseconds(1000/layout.VisualizationRate);
        VisualizationOptionsButton.Content="Visualization: "+layout.VisualizationMode;
        NowLevelRows.Visibility=layout.VisualizationMode=="Off"?Visibility.Collapsed:Visibility.Visible;
        NowSignalGraph.Visibility=layout.VisualizationMode is "Spectrum" or "Waveform" or "Both"?Visibility.Visible:Visibility.Collapsed;
        NowSignalGraph.Mode=layout.VisualizationMode;
        NowSignalGraph.Height=layout.VisualizationMode=="Both"?216:132;
        NowSignalGraph.Range=layout.VisualizationSensitivity;
        if(layout.VisualizationColor=="Theme")NowSignalGraph.SetResourceReference(SignalGraph.GraphBrushProperty,"Accent");
        else NowSignalGraph.GraphBrush=layout.VisualizationColor switch{"Cyan"=>Brushes.DeepSkyBlue,"Green"=>Brushes.MediumSpringGreen,_=>Brushes.MediumPurple};
        ClearVisualization();
        if(nowPageOpen&&IsVisible)UpdateNowMeter();
    }
    private void VisualizationOptions(object sender,RoutedEventArgs e)
    {
        var menu=MusicMenu(VisualizationOptionsButton);
        void Add(string label,bool chosen,Func<MusicLayoutPreferences> change)=>MusicAction(menu,(chosen?"✓  ":"    ")+label,(_,_)=>{layout=change().Clean();ApplyVisualizationPreferences();SaveLayoutPreferences();});
        foreach(var mode in new[]{"Off","Meters","Spectrum","Waveform","Both"})Add(mode,layout.VisualizationMode==mode,()=>layout with{VisualizationMode=mode});
        menu.Items.Add(new Separator());
        foreach(int fps in new[]{5,10,20})Add($"{fps} updates/sec"+(fps==5?" (low performance)":""),layout.VisualizationRate==fps,()=>layout with{VisualizationRate=fps});
        menu.Items.Add(new Separator());
        foreach(int range in new[]{30,60,90})Add($"Spectrum range: −{range} dB",layout.VisualizationSensitivity==range,()=>layout with{VisualizationSensitivity=range});
        menu.Items.Add(new Separator());
        foreach(var color in new[]{"Theme","Cyan","Violet","Green"})Add(color,layout.VisualizationColor==color,()=>layout with{VisualizationColor=color});
        menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom;menu.IsOpen=true;
    }
    // Only one SDK configuration in flight. If the desired state changes during an await,
    // reconcile it on completion, including when Now Playing is hidden.
    private async void SyncZaAnalysis()
    {
        if(analysisBusy)return;
        var p=zaPlayer;
        bool wanted=VisualizationActive&&p!=null;
        if(!ReferenceEquals(analysisPlayer,p)){analysisPlayer=p;analysisRequested=false;analysisError=null;}
        if(p==null||closing||analysisRequested==wanted)return;
        analysisRequested=wanted;analysisError=null;analysisBusy=true;
        try{await p.ConfigureAnalysisAsync(new SignalAnalysisSettings(wanted,2048));}
        catch(Exception ex){if(ReferenceEquals(zaPlayer,p))analysisError=ex.Message;}
        finally{analysisBusy=false;if(!closing)SyncZaAnalysis();}
    }
    private void ClearVisualization()
    {
        lastCapture=lastFrame=-1;lastSignalSource=null;lastSignalTime=0;
        DisplayNoSignal();
    }
    private void DisplayNoSignal()
    {
        NowPeak.Value=NowRms.Value=NowLeft.Value=NowRight.Value=0;
        NowPeakText.Text=NowRmsText.Text=NowStereoText.Text=NowFullScale.Text="—";
        NowSignalGraph.Frame=null;
    }
    private void UpdateVisualization()
    {
        if(!VisualizationActive)
        {
            ClearVisualization();NowMeterStatus.Text=layout.VisualizationMode=="Off"?"Visualization disabled":incomingAudio!=null?"Meter paused during crossfade":current==null?"Select a track to view levels.":"Playback inactive";return;
        }
        SignalSnapshot? frame=null;object? source=null;string label;
        if(zaPlayer is {} p)
        {
            label="Z Audio · post-master PCM";source=p;
            try{if(!analysisBusy&&analysisRequested&&analysisError==null&&!zaBusy&&p.TryGetAnalysis(out var value)&&value!=null&&value.CaptureId==p.AnalysisCaptureId)frame=value;}
            catch(Exception ex){analysisError=ex.Message;}
            if(analysisError!=null){DisplayNoSignal();NowMeterStatus.Text="Z Audio analysis unavailable: "+analysisError;return;}
        }
        else if(nowMeterEngine is {} engine)
        {
            label="WASAPI · post-DSP PCM"+(engine.AnalysisChannels==1?" · mono duplicated":engine.AnalysisChannels>2?" · first two channels":"");source=engine;
            if(engine.AnalysisFailure==null&&engine.TryReadAnalysis(out var value))frame=value;
            if(engine.AnalysisFailure is {} error){DisplayNoSignal();var levels=engine.ReadLevels();NowPeak.Value=ClampLevel(levels?.Peak??0);NowRms.Value=ClampLevel(levels?.Rms??0);NowPeakText.Text=LevelText(levels?.Peak);NowRmsText.Text=LevelText(levels?.Rms);NowMeterStatus.Text="WASAPI spectrum unavailable: "+error;return;}
        }
        else{ClearVisualization();NowMeterStatus.Text="Live levels unavailable for this backend (select Z Audio or WASAPI).";return;}
        if(!ReferenceEquals(source,lastSignalSource)){ClearVisualization();lastSignalSource=source;}
        if(frame!=null&&(frame.CaptureId!=lastCapture||frame.EndFrame!=lastFrame))
        {lastCapture=frame.CaptureId;lastFrame=frame.EndFrame;lastSignalTime=Stopwatch.GetTimestamp();}
        if(frame==null||lastSignalTime==0||Stopwatch.GetElapsedTime(lastSignalTime)>TimeSpan.FromMilliseconds(500))
        {DisplayNoSignal();NowMeterStatus.Text=label+" · waiting for fresh samples…";return;}
        NowMeterStatus.Text=label+$" · {frame.SampleRate:N0} Hz · {frame.FftSize}-point FFT";
        double peak=Math.Max(frame.PeakLeft,frame.PeakRight),rms=Math.Sqrt((frame.RmsLeft*frame.RmsLeft+frame.RmsRight*frame.RmsRight)/2.0);
        NowPeak.Value=ClampLevel(peak);NowRms.Value=ClampLevel(rms);NowLeft.Value=ClampLevel(frame.PeakLeft);NowRight.Value=ClampLevel(frame.PeakRight);
        NowPeakText.Text=LevelText(peak);NowRmsText.Text=LevelText(rms);
        NowStereoText.Text=$"L {LevelText(frame.PeakLeft)} / R {LevelText(frame.PeakRight)}";
        NowFullScale.Text=frame.FullScaleSamples>0?$"Full scale: {frame.FullScaleSamples:N0} samples in window (possible clipping)":"No full-scale samples in window";
        NowSignalGraph.Frame=NowSignalGraph.Visibility==Visibility.Visible?frame:null;
    }
    private static double ClampLevel(double value)=>double.IsFinite(value)?Math.Clamp(value,0,1):0;
}

// One drawing surface, no per-bar WPF elements, no simulated data.
public sealed class SignalGraph : FrameworkElement
{
    public static readonly DependencyProperty GraphBrushProperty=DependencyProperty.Register(nameof(GraphBrush),typeof(Brush),typeof(SignalGraph),new FrameworkPropertyMetadata(Brushes.MediumPurple,FrameworkPropertyMetadataOptions.AffectsRender));
    public Brush GraphBrush {get=>(Brush)GetValue(GraphBrushProperty);set=>SetValue(GraphBrushProperty,value);}
    internal string Mode="Spectrum";
    internal int Range=60;
    private SignalSnapshot? frame;
    internal SignalSnapshot? Frame{get=>frame;set{if(ReferenceEquals(frame,value))return;frame=value;InvalidateVisual();}}
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);double w=ActualWidth,h=ActualHeight;if(w<4||h<4)return;
        dc.PushClip(new RectangleGeometry(new Rect(0,0,w,h)));
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(30,128,128,128)),null,new Rect(0,0,w,h),6,6);
        if(frame is {} f)
        {
            bool both=Mode=="Both";
            if(Mode is "Spectrum" or "Both")DrawSpectrum(dc,f,w,both?h/2-4:h);
            if(Mode is "Waveform" or "Both")DrawWaveform(dc,f,w,both?h/2+4:0,both?h/2-4:h);
        }
        dc.Pop();
    }
    private void DrawSpectrum(DrawingContext dc,SignalSnapshot f,double w,double h)
    {
        var bins=f.Spectrum.Span;double upper=Math.Min(20000,f.SampleRate/2.0),binHz=f.BinHz;
        if(bins.Length<2||!double.IsFinite(binHz)||binHz<=0||upper<=20)return;
        const int bands=32;double step=w/bands;
        for(int i=0;i<bands;i++)
        {
            double lo=20*Math.Pow(upper/20,i/(double)bands),hi=20*Math.Pow(upper/20,(i+1)/(double)bands);
            int start=Math.Clamp((int)Math.Ceiling(lo/binHz),1,bins.Length-1),end=Math.Clamp((int)Math.Ceiling(hi/binHz),start,bins.Length);
            double amp=0;for(int k=start;k<end;k++)if(float.IsFinite(bins[k]))amp=Math.Max(amp,bins[k]);
            double normalized=amp>0?Math.Clamp((20*Math.Log10(amp)+Range)/Range,0,1):0;
            double bar=normalized*Math.Max(0,h-8);if(bar>0)dc.DrawRoundedRectangle(GraphBrush,null,new Rect(i*step+1,h-4-bar,Math.Max(.5,step-2),bar),2,2);
        }
    }
    private void DrawWaveform(DrawingContext dc,SignalSnapshot f,double w,double y,double h)
    {
        var samples=f.Waveform.Span;int count=samples.Length/2;if(count<2)return;
        var gridPen=new Pen(GraphBrush,.5);var pen=new Pen(GraphBrush,1.3);int points=Math.Min(256,count);
        for(int channel=0;channel<2;channel++)
        {
            double center=y+h*(channel==0?.25:.75),scale=h*.21;dc.DrawLine(gridPen,new Point(0,center),new Point(w,center));
            var path=new StreamGeometry();using(var ctx=path.Open())for(int i=0;i<points;i++)
            {int index=(int)((long)i*(count-1)/(points-1));float v=samples[2*index+channel];var point=new Point(i*w/(points-1),center-(float.IsFinite(v)?Math.Clamp(v,-1,1):0)*scale);if(i==0)ctx.BeginFigure(point,false,false);else ctx.LineTo(point,true,false);}
            path.Freeze();dc.DrawGeometry(null,pen,path);
        }
    }
}
