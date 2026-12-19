using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
namespace ZNotes;

internal sealed class NotesGraphSurface : FrameworkElement {
    static Brush BrushOf(string color){var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));b.Freeze();return b;}
    static Pen PenOf(Brush b,double width){var p=new Pen(b,width);p.Freeze();return p;}
    static readonly Brush Background=BrushOf("#100C18"),Text=BrushOf("#ECE2F6"),Muted=BrushOf("#B9A7CC"),Selected=BrushOf("#F3D4FF"),Halo=BrushOf("#405F3D83");
    static readonly Pen EdgePen=PenOf(BrushOf("#665078"),0.85),ActivePen=PenOf(BrushOf("#D0A2FF"),1.7),Ring=PenOf(Selected,1.7),GridPen=PenOf(BrushOf("#272034"),0.65);
    static readonly Brush[] Palette=new[]{"#BA8EF0","#6BC9D6","#E59BCC","#8FD5AC","#E5B779","#8CA9F4","#D3C782","#C79FE2"}.Select(BrushOf).ToArray();
    static readonly Typeface Face=new("Segoe UI");
    GraphData data=new(Array.Empty<GraphNode>(),Array.Empty<GraphEdge>(),0,false,0,0,null);
    Point[] points=Array.Empty<Point>();Brush[] colors=Array.Empty<Brush>(); int[] degree=Array.Empty<int>();
    double scale=1;Vector offset;int selected=-1,drag=-1;bool panning,moved;Point down,last;bool labels=true;
    internal bool ShowGrid {get;set;}=true;
    internal bool FolderColors {get;set;}=true;
    internal event Action<GraphNode?>? SelectionChanged;
    internal event Action<GraphNode>? OpenRequested;
    internal NotesGraphSurface(){Focusable=true;ClipToBounds=true;SizeChanged+=(_,_)=>InvalidateVisual();Cursor=Cursors.Hand;LostMouseCapture+=(_,_)=>{drag=-1;panning=false;};}
    internal GraphNode? Current=>selected>=0&&selected<data.Nodes.Length?data.Nodes[selected]:null;
    internal void SetData(GraphData graph){if(IsMouseCaptured)ReleaseMouseCapture();drag=-1;panning=false;data=graph;points=NotesGraph.Layout(graph).Select(p=>new Point(p.X,p.Y)).ToArray();colors=graph.Nodes.Select(n=>FolderColors?ColorForFolder(n.Folder):Palette[0]).ToArray();degree=new int[points.Length];foreach(var e in data.Edges){degree[e.Source]++;degree[e.Target]++;}selected=Array.FindIndex(graph.Nodes,n=>n.Id==graph.CenterId);Fit();SelectionChanged?.Invoke(Current);}
    internal static Brush ColorForFolder(string folder)=>Palette[FolderColor(folder)];
    static int FolderColor(string folder){uint hash=2166136261;foreach(char c in folder.Split('/')[0].ToUpperInvariant())hash=unchecked((hash^c)*16777619);return (int)(hash%(uint)Palette.Length);}
    internal void SetLabels(bool show){labels=show;InvalidateVisual();}
    internal void Fit(){if(points.Length==0){scale=1;offset=new Vector();InvalidateVisual();return;}double minX=points.Min(p=>p.X),maxX=points.Max(p=>p.X),minY=points.Min(p=>p.Y),maxY=points.Max(p=>p.Y);scale=Math.Clamp(Math.Min(Math.Max(80,ActualWidth-110)/Math.Max(100,maxX-minX),Math.Max(80,ActualHeight-100)/Math.Max(100,maxY-minY)),0.15,2.5);offset=new Vector(-(minX+maxX)/2*scale,-(minY+maxY)/2*scale);InvalidateVisual();}
    internal void Zoom(double multiplier)=>ZoomAt(multiplier,new Point(ActualWidth/2,ActualHeight/2));
    void ZoomAt(double multiplier,Point anchor){double next=Math.Clamp(scale*multiplier,0.15,5);var relative=anchor-new Point(ActualWidth/2,ActualHeight/2)-offset;offset+=relative*(1-next/scale);scale=next;InvalidateVisual();}
    Point Screen(Point p)=>new(ActualWidth/2+offset.X+p.X*scale,ActualHeight/2+offset.Y+p.Y*scale);
    double Radius(int i)=>Math.Clamp((7+Math.Sqrt(degree[i])*2+(data.Nodes[i].Pinned?2:0))*Math.Sqrt(scale),5,25);
    int Hit(Point p){int best=-1;double distance=double.MaxValue;for(int i=0;i<points.Length;i++){double d=(p-Screen(points[i])).LengthSquared;double r=Radius(i)+4;if(d<=r*r&&d<distance){best=i;distance=d;}}return best;}
    void Select(int index){selected=index;SelectionChanged?.Invoke(Current);InvalidateVisual();}
    protected override void OnRender(DrawingContext dc){base.OnRender(dc);dc.DrawRectangle(Background,null,new Rect(RenderSize));if(ActualWidth<=0||ActualHeight<=0)return;
        // Screen-space grid and drawing; no per-node UIElements or animation timers.
        if(ShowGrid)for(double i=24;i<ActualWidth;i+=40)dc.DrawLine(GridPen,new Point(i,0),new Point(i,ActualHeight));
        if(ShowGrid)for(double i=24;i<ActualHeight;i+=40)dc.DrawLine(GridPen,new Point(0,i),new Point(ActualWidth,i));
        if(points.Length==0){var msg=Label("No matching notes. Change the graph filters or create a note.",14,Muted);dc.DrawText(msg,new Point(Math.Max(10,(ActualWidth-msg.Width)/2),Math.Max(10,(ActualHeight-msg.Height)/2)));return;}
        foreach(var e in data.Edges){bool active=e.Source==selected||e.Target==selected;dc.DrawLine(active?ActivePen:EdgePen,Screen(points[e.Source]),Screen(points[e.Target]));}
        for(int i=0;i<points.Length;i++){var p=Screen(points[i]);var r=Radius(i);if(p.X < -100||p.Y < -40||p.X > ActualWidth+100||p.Y > ActualHeight+40)continue;if(i==selected)dc.DrawEllipse(Halo,null,p,r+7,r+7);dc.DrawEllipse(colors[i],i==selected?Ring:null,p,r,r);if(i==selected||data.Nodes[i].Id==data.CenterId)dc.DrawEllipse(null,Ring,p,r+3,r+3);
            if(i==selected||(labels&&(points.Length<=60||scale>=0.75))){string name=data.Nodes[i].Title; if(name.Length>32)name=name[..31]+"…";var ft=Label(name,i==selected?13:11,i==selected?Selected:Text);dc.DrawText(ft,new Point(p.X-ft.Width/2,p.Y+r+4));}}
    }
    FormattedText Label(string text,double size,Brush brush)=>new(text,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,Face,size,brush,VisualTreeHelper.GetDpi(this).PixelsPerDip);
    protected override void OnMouseWheel(MouseWheelEventArgs e){base.OnMouseWheel(e);ZoomAt(Math.Pow(1.15,e.Delta/120.0),e.GetPosition(this));e.Handled=true;}
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e){base.OnMouseLeftButtonDown(e);Focus();down=last=e.GetPosition(this);moved=false;int i=Hit(down);Select(i);if(i>=0&&e.ClickCount>=2){OpenRequested?.Invoke(data.Nodes[i]);e.Handled=true;return;}drag=i;panning=i<0;CaptureMouse();e.Handled=true;}
    protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(!IsMouseCaptured||e.LeftButton!=MouseButtonState.Pressed)return;var p=e.GetPosition(this);if(!moved&&(p-down).Length<3)return;moved=true;var delta=p-last;last=p;if(drag>=0)points[drag]+=delta/scale;else if(panning)offset+=delta;InvalidateVisual();e.Handled=true;}
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e){base.OnMouseLeftButtonUp(e);if(IsMouseCaptured)ReleaseMouseCapture();drag=-1;panning=false;e.Handled=true;}
}
