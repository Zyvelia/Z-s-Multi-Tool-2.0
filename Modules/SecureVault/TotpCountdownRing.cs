using System;
using System.Windows;
using System.Windows.Media;

namespace ZSecureVault;

// A single small visual; no independent timer, secrets, or input handlers.
internal sealed class TotpCountdownRing : FrameworkElement
{
    private TotpCountdown? frame;
    private static readonly Brush[] Colors={Frozen("#D6A1FF"),Frozen("#E6B96C"),Frozen("#F28B8B")};
    private static Brush Frozen(string color){var brush=(Brush)new BrushConverter().ConvertFromString(color)!;brush.Freeze();return brush;}
    private static readonly Pen Track=MakePen(Frozen("#54405F"));
    private static readonly Pen[] Pens=Array.ConvertAll(Colors,MakePen);
    private static Pen MakePen(Brush brush){var pen=new Pen(brush,5){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};pen.Freeze();return pen;}
    public TotpCountdownRing(){Width=76;Height=76;IsHitTestVisible=false;}
    public void Update(TotpCountdown? value){if(frame==value)return;frame=value;InvalidateVisual();}
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if(frame is not TotpCountdown f)return;
        var center=new Point(ActualWidth/2,ActualHeight/2);
        double radius=Math.Max(0,Math.Min(ActualWidth,ActualHeight)/2-6);
        if(radius<=0)return;
        dc.DrawEllipse(null,Track,center,radius,radius);
        var pen=Pens[f.Warning];
        if(f.Fraction>=.99999){dc.DrawEllipse(null,pen,center,radius,radius);return;}
        if(f.Fraction<=0)return;
        double angle=f.Fraction*2*Math.PI-Math.PI/2;
        var end=new Point(center.X+radius*Math.Cos(angle),center.Y+radius*Math.Sin(angle));
        var geometry=new StreamGeometry();
        using(var g=geometry.Open()){
            g.BeginFigure(new Point(center.X,center.Y-radius),false,false);
            g.ArcTo(end,new Size(radius,radius),0,f.Fraction>.5,SweepDirection.Clockwise,true,false);
        }
        geometry.Freeze();dc.DrawGeometry(null,pen,geometry);
    }
}
