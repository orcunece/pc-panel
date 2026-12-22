using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;

namespace PcPanel;

internal enum Mood { Calm, Worried, Alarmed, Asleep }

/// <summary>The small PC that shows how the real one feels. Shape changes too, not only color.</summary>
internal sealed class Mascot : FrameworkElement
{
    private readonly Look look;
    private Mood mood;
    private bool sweat;

    public Mascot(Look look)
    {
        this.look = look;
        (Width, Height) = (look.Em(6.6), look.Em(5.8));
        IsHitTestVisible = false;
    }

    public void Set(Mood m, bool warm)
    {
        if (m == mood && warm == sweat && AutomationProperties.GetName(this).Length > 0) return;
        (mood, sweat) = (m, warm);
        AutomationProperties.SetName(this, "Mascot, " + m.ToString().ToLowerInvariant());
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double k = Math.Min(ActualWidth / 96, ActualHeight / 84);
        dc.PushTransform(new ScaleTransform(k, k));
        Brush body = Look.Make(look.Theme.Body), dark = Look.Make(look.Theme.BodyDark), face = Look.Make(look.Theme.Face);
        Brush lamp = mood switch { Mood.Worried => look.Amber, Mood.Alarmed => look.Red, Mood.Asleep => look.Dim, _ => look.Good };
        void Line(string path, Brush b, double width) => dc.DrawGeometry(null, new Pen(b, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, Icons.Parse(path));
        Line("M28 20 C26 10 19 7 15 9", dark, 4);
        dc.DrawEllipse(lamp, null, new Point(14, 9), 5, 5);
        dc.DrawRoundedRectangle(dark, null, new Rect(25, 70, 14, 10), 5, 5);
        dc.DrawRoundedRectangle(dark, null, new Rect(57, 70, 14, 10), 5, 5);
        dc.DrawRoundedRectangle(body, null, new Rect(10, 18, 76, 56), 17, 17);
        dc.DrawGeometry(dark, null, Icons.Parse("M10 58 L86 58 C86 68 79 74 69 74 L27 74 C17 74 10 68 10 58 Z"));
        Line("M24 66 H40 M46 66 H50 M56 66 H60", face, 3);
        (string eyes, double width, string mouth) = mood switch
        {
            Mood.Worried => ("M36 37 V42 M60 37 V42 M31 31 L38 29 M65 31 L58 29", 4.5, "M42 50 H54"),
            Mood.Alarmed => ("M32 35 L39 39 L32 43 M64 35 L57 39 L64 43", 3.5, "M40 52 Q44 47 48 52 T56 52"),
            Mood.Asleep => ("M31 40 Q36 44 41 40 M55 40 Q60 44 65 40", 3.5, "M45 51 H51"),
            _ => ("M36 36 V42 M60 36 V42", 6, "M41 48 Q48 54 55 48"),
        };
        Line(eyes, face, width);
        Line(mouth, face, 3);
        if (sweat)
        {
            Brush drop = Look.Make("#a9dcff");
            dc.DrawGeometry(drop, null, Icons.Parse("M76 26 C71 34 71 39 76 39 C81 39 81 34 76 26 Z"));
            if (mood == Mood.Alarmed) dc.DrawGeometry(drop, null, Icons.Parse("M20 26 C16 32 16 36 20 36 C24 36 24 32 20 26 Z"));
        }
        dc.Pop();
    }
}
