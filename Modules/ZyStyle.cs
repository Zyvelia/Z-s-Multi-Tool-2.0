using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ShapePath = System.Windows.Shapes.Path;

// Linked into each ZMod. No new dependency on a particular host SDK version.
internal static class ZyStyle
{
    internal const string Chat = "M3 4H21V17H10L4 21V17H3Z M7 9H17 M7 13H13";
    internal const string Apps = "M3 3H10V10H3Z M14 3H21V10H14Z M3 14H10V21H3Z M14 17H21 M17.5 14V21";
    internal const string Games = "M7 6H17Q20 6 21 12L22 18Q21 22 17 18L15 16H9L7 18Q3 22 2 18L3 12Q4 6 7 6Z M6 11H10 M8 9V13 M15 12H15.4 M18 10H18.4";
    internal const string Arcade = "M3 3H21V16H3Z M8 21H16 M12 16V21 M7 9H11 M9 7V11 M16 9H16.5";
    internal const string Servers = "M3 3H21V10H3Z M3 14H21V21H3Z M7 6.5H8 M7 17.5H8 M16 6.5H18 M16 17.5H18";
    internal const string Image = "M3 3H21V21H3Z M3 17L9 11L13 15L16 12L21 17 M15 7H16";
    internal const string Convert = "M3 7H21L16 2 M21 17H3L8 22 M21 7L16 12 M3 17L8 12";
    internal const string Notes = "M4 2H20V16L14 22H4Z M14 22V16H20 M8 7H16 M8 11H13";
    internal const string Tasks = "M3 20V12 M9 20V5 M15 20V9 M21 20V2";
    internal const string Send = "M2 10L22 2L14 22L10 14Z M10 14L22 2";
    internal const string Remote = "M3 4H21V16H3Z M12 16V21 M8 21H16 M8 10H16 M13 7L16 10L13 13";
    internal const string Vault = "M4 10H20V22H4Z M7 10V7A5 5 0 0 1 17 7V10 M12 14V18";
    internal const string Terminal = "M2 4H22V20H2Z M6 9L9 12L6 15 M13 15H18";
    internal const string SystemPulse = "M1 12H6L10 3L14 21L18 12H23";

    private static LinearGradientBrush Surface(Color top,Color bottom)
    {
        var brush = new LinearGradientBrush(top,bottom,new Point(0,0),new Point(.76,1));
        brush.Freeze();
        return brush;
    }
    internal static readonly Brush Card = Surface(Color.FromRgb(43,26,39),Color.FromRgb(21,14,23));
    internal static readonly Brush Canvas = Surface(Color.FromRgb(28,12,23),Color.FromRgb(9,7,12));

    internal static DockPanel Title(TextBlock label,string geometry)
    {
        var row = new DockPanel { Margin = label.Margin, HorizontalAlignment=HorizontalAlignment.Left };
        label.Margin = new Thickness(0);
        label.VerticalAlignment = VerticalAlignment.Center;
        label.FontWeight = FontWeights.SemiBold;
        label.FontSize = System.Math.Min(label.FontSize,22);
        var icon = new ShapePath {
            Data=Geometry.Parse(geometry), Width=18, Height=18, Stretch=Stretch.Uniform,
            StrokeThickness=1.7, StrokeLineJoin=PenLineJoin.Round,
            StrokeStartLineCap=PenLineCap.Round, StrokeEndLineCap=PenLineCap.Round
        };
        icon.SetResourceReference(ShapePath.StrokeProperty,"Accent");
        var badge=new Border {
            Child=icon, Width=31, Height=31, CornerRadius=new CornerRadius(9),
            BorderThickness=new Thickness(1), BorderBrush=new SolidColorBrush(Color.FromArgb(105,255,78,157)),
            Background=Surface(Color.FromRgb(76,24,51),Color.FromRgb(35,14,28)),
            Margin=new Thickness(0,0,10,0), VerticalAlignment=VerticalAlignment.Center, IsHitTestVisible=false
        };
        DockPanel.SetDock(badge,Dock.Left);
        row.Children.Add(badge);
        row.Children.Add(label);
        return row;
    }
}
