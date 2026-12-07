using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace DiscordOverlay;

internal static class VoiceIndicator
{
    /// <summary>
    /// Poziom Twojego mikrofonu 0..1 (null = brak pomiaru). Discord podaje przez RPC tylko „mówi / nie mówi”,
    /// więc prawdziwy poziom znamy wyłącznie dla Ciebie; pozostałe osoby mają animację w stylu korektora.
    /// </summary>
    internal static Func<float?>? MyLevel;

    sealed class Live
    {
        public required ScaleTransform[] Bars;
        public required double[] Value;
        public required double[] Target;
        public bool Me;
    }

    static readonly List<Live> Active = new();
    static DispatcherTimer? _timer;
    static readonly Random Rng = new();

    /// <summary>Liczba aktywnych korektorów (do testów).</summary>
    internal static int LiveCount => Active.Count;

    // Pulse/Bars/Static: stan mówienia. Equalizer: słupki skaczą jak w korektorze, dla Ciebie według poziomu mikrofonu.
    internal static FrameworkElement Create(string style, bool talking, bool small, bool square, Brush brush, bool animate, bool me = false)
    {
        if (style == "Equalizer") return Equalizer(talking, small, brush, animate, me);
        double size = small ? 8 : 10;
        var slot = new Grid { Width = 14, Height = 16, Margin = new Thickness(small ? 4 : 0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
        bool bars = style == "Bars";
        int count = bars ? 3 : 1;
        var shapes = new List<Shape>();
        for (int i = 0; i < count; i++)
        {
            Shape shape = bars || square ? new Rectangle() : new Ellipse();
            shape.Width = bars ? 3 : size;
            shape.Height = bars ? (talking ? 14 : 3) : size;
            shape.Fill = brush;
            shape.HorizontalAlignment = HorizontalAlignment.Center;
            shape.VerticalAlignment = VerticalAlignment.Center;
            if (bars) shape.Margin = new Thickness((i - 1) * 8, 0, 0, 0);
            shapes.Add(shape); slot.Children.Add(shape);
        }
        bool active = talking && animate && style != "Static";
        slot.Loaded += (_, _) =>
        {
            if (!active) return;
            for (int i = 0; i < shapes.Count; i++)
            {
                var shape = shapes[i];
                int duration = bars ? 240 + i * 75 : 600;
                var animation = new DoubleAnimation(bars ? .25 : .4, 1, TimeSpan.FromMilliseconds(duration))
                {
                    AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever,
                    BeginTime = TimeSpan.FromMilliseconds(-(Environment.TickCount64 % (duration * 2))),
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
                };
                if (bars)
                {
                    var scale = new ScaleTransform(1, 1);
                    shape.RenderTransformOrigin = new Point(.5, .5);
                    shape.RenderTransform = scale;
                    scale.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
                }
                else shape.BeginAnimation(UIElement.OpacityProperty, animation);
            }
        };
        slot.Unloaded += (_, _) =>
        {
            foreach (var shape in shapes)
            {
                shape.BeginAnimation(UIElement.OpacityProperty, null);
                if (shape.RenderTransform is ScaleTransform scale) scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            }
        };
        return slot;
    }

    static FrameworkElement Equalizer(bool talking, bool small, Brush brush, bool animate, bool me)
    {
        const int count = 4;
        double height = small ? 12 : 15;
        var slot = new StackPanel
        {
            Orientation = Orientation.Horizontal, Height = 16, Width = 15,
            Margin = new Thickness(small ? 4 : 0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center,
        };
        var bars = new ScaleTransform[count];
        double[] rest = [.25, .45, .35, .2];
        for (int i = 0; i < count; i++)
        {
            bars[i] = new ScaleTransform(1, talking ? .55 + .25 * (i % 2) : rest[i]);
            slot.Children.Add(new Rectangle
            {
                Width = 2.5, Height = height, Fill = brush, RadiusX = 1, RadiusY = 1,
                Margin = new Thickness(0, 0, i < count - 1 ? 1.3 : 0, 0), VerticalAlignment = VerticalAlignment.Center,
                RenderTransformOrigin = new Point(.5, .5), RenderTransform = bars[i],
            });
        }
        if (!talking || !animate) return slot;
        var live = new Live { Bars = bars, Value = bars.Select(b => b.ScaleY).ToArray(), Target = new double[count], Me = me };
        slot.Loaded += (_, _) => { if (!Active.Contains(live)) Active.Add(live); EnsureTimer(); };
        slot.Unloaded += (_, _) => Active.Remove(live);
        return slot;
    }

    static void EnsureTimer()
    {
        if (_timer != null) { if (!_timer.IsEnabled) _timer.Start(); return; }
        _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(55) };
        _timer.Tick += (_, _) => Step();
        _timer.Start();
    }

    /// <summary>Jedna klatka korektora dla wszystkich mówiących.</summary>
    internal static void Step()
    {
        if (Active.Count == 0) { _timer?.Stop(); return; }
        float? mine = MyLevel?.Invoke();
        foreach (var live in Active)
        {
            // Dla Ciebie: poziom mikrofonu (skala logarytmiczna jak w mierniku), dla innych: losowa „mowa”.
            double energy = live.Me && mine is { } level
                ? Math.Clamp(0.15 + Math.Log10(1 + level * 60) / Math.Log10(61) * 0.95, 0.15, 1)
                : 0.45 + Rng.NextDouble() * 0.5;
            for (int i = 0; i < live.Bars.Length; i++)
            {
                if (Rng.NextDouble() < 0.6)
                {
                    double shape = i is 1 or 2 ? 1 : 0.75;
                    live.Target[i] = Math.Clamp(energy * shape * (0.55 + Rng.NextDouble() * 0.6), 0.15, 1);
                }
                // szybki skok w górę, wolniejszy opad — jak wskaźnik szczytowy
                double k = live.Target[i] > live.Value[i] ? 0.7 : 0.35;
                live.Value[i] += (live.Target[i] - live.Value[i]) * k;
                live.Bars[i].ScaleY = live.Value[i];
            }
        }
    }
}
