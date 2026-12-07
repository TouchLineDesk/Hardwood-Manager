using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;

namespace Hardwood.Desktop.Controls;

/// <summary>Run 360: the Board's "How it works" (the approved mock-up's second screen): the money loop and your job, as boxes
/// and arrows. It's drawn at its own size and the page shrinks it to fit.</summary>
public sealed class BoardDiagram : Canvas
{
    private static readonly Color Grey = Color.Parse("#7D8696"), Plain = Color.Parse("#2C3340"), Gold = Color.Parse("#C9A24A"), Green = Color.Parse("#3F8F5F");

    public BoardDiagram()
    {
        Width = 1160; Height = 732;
        Label("MONEY", 0, 0, 200, Color.Parse("#E2C172"), true); Label("YOUR JOB", 0, 440, 200, Color.Parse("#7FDCA0"), true);
        Box("Wins", "your results", 0, 24, Gold); Box("Fan base", "grows with wins, titles", 320, 24, Plain);
        Box("Revenue", "fans × arena × record", 640, 24, Plain); Box("Arena & prices", "seats, facilities, tickets", 960, 24, Plain);
        Box("Squad", "who you can afford", 0, 184, Plain); Box("Wage budget", "set each summer", 640, 184, Gold); Box("Bank", "revenue − wages − costs", 960, 184, Plain);
        Box("Owner's ambition", "sets the share", 640, 344, Plain);
        Box("Season goal", "wins pace vs target", 0, 472, Plain); Box("Board confidence", "0–100, moves weekly", 320, 472, Green);
        Box("Season review", "result vs goal", 640, 472, Plain); Box("Your job", "kept · warned · sacked", 960, 472, Plain);
        Box("Owner", "patience · demands", 320, 632, Plain);
        Arrow(200, 60, 320, 60); Arrow(520, 60, 640, 60); Arrow(960, 60, 840, 60); Arrow(740, 96, 740, 184); Arrow(960, 220, 840, 220);
        Arrow(740, 344, 740, 256); Arrow(640, 220, 200, 220); Arrow(100, 184, 100, 96);
        Arrow(200, 508, 320, 508); Arrow(520, 508, 640, 508); Arrow(840, 508, 960, 508); Arrow(420, 632, 420, 544);
        Label("each summer", 200, 36, 120); Label("owner's share", 752, 132, 130, centre: false); Label("debt cuts it", 840, 228, 120);
        Label("55–74% of revenue", 752, 292, 150, centre: false); Label("you sign players", 320, 196, 200); Label("wins games", 112, 132, 100, centre: false);
        Label("weekly", 200, 484, 120); Label("season end", 520, 484, 120); Label("patience sets the speed", 432, 580, 190, centre: false);
    }

    /// <summary>A line with a filled head, as shapes (a panel can't draw its own).</summary>
    private void Arrow(double x1, double y1, double x2, double y2)
    {
        Point a = new(x1, y1), b = new(x2, y2);
        var d = b - a; double len = Math.Sqrt(d.X * d.X + d.Y * d.Y); var u = new Vector(d.X / len, d.Y / len); var n = new Vector(-u.Y, u.X);
        var neck = b - u * 9;
        var brush = new SolidColorBrush(Grey);
        Children.Add(new Line { StartPoint = a, EndPoint = neck, Stroke = brush, StrokeThickness = 2 });
        Children.Add(new Polygon { Points = new List<Point> { b - u, neck + n * 4.5, neck - n * 4.5 }, Fill = brush });
    }

    private void Label(string text, double x, double y, double w, Color? ink = null, bool head = false, bool centre = true)
    {
        var t = new TextBlock { Text = text, Width = w, FontSize = head ? 12 : 13, FontWeight = head ? FontWeight.Bold : FontWeight.Normal, LetterSpacing = head ? 1 : 0,
                                TextAlignment = centre && !head ? TextAlignment.Center : TextAlignment.Left, Foreground = new SolidColorBrush(ink ?? Color.Parse("#9AA3B2")) };
        SetLeft(t, x); SetTop(t, y); Children.Add(t);
    }

    private void Box(string name, string sub, double x, double y, Color edge)
    {
        var b = new Border
        {
            Width = 200, Height = 72, CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(edge), Background = new SolidColorBrush(Color.Parse("#1D222C")),
            Child = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    new TextBlock { Text = name, FontSize = 15, FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center, Foreground = new SolidColorBrush(Color.Parse("#E8EBF0")) },
                    new TextBlock { Text = sub, FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center, Foreground = new SolidColorBrush(Color.Parse("#9AA3B2")) },
                },
            },
        };
        SetLeft(b, x); SetTop(b, y); Children.Add(b);
    }
}
