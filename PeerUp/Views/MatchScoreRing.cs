using System;
using System.Collections.Generic;
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace PeerUp.Views;

public class MatchScoreRing : UserControl
{
    public static readonly StyledProperty<object?> ScoreProperty =
        AvaloniaProperty.Register<MatchScoreRing, object?>(nameof(Score));

    public static readonly StyledProperty<double> RingSizeProperty =
        AvaloniaProperty.Register<MatchScoreRing, double>(nameof(RingSize), 48.0);

    public static readonly StyledProperty<double> StrokeWidthProperty =
        AvaloniaProperty.Register<MatchScoreRing, double>(nameof(StrokeWidth), 3.5);

    public static readonly StyledProperty<int> DurationMsProperty =
        AvaloniaProperty.Register<MatchScoreRing, int>(nameof(DurationMs), 850);

    private static readonly Color MutedColor = Color.Parse("#64748B");
    private static readonly Color RedColor = Color.Parse("#EF4444");
    private static readonly Color AmberColor = Color.Parse("#F59E0B");
    private static readonly Color GreenColor = Color.Parse("#10B981");

    private readonly Ellipse _track;
    private readonly Arc _arc;
    private readonly TextBlock _label;
    private readonly SolidColorBrush _dynamicBrush = new(MutedColor);
    private readonly DispatcherTimer _timer;
    private readonly Stopwatch _stopwatch = new();
    private readonly List<Visual> _trackedVisuals = [];

    private int _targetScore;
    private bool _wasShown;

    static MatchScoreRing()
    {
        ScoreProperty.Changed.AddClassHandler<MatchScoreRing>((ring, _) => ring.OnScoreChanged());
        RingSizeProperty.Changed.AddClassHandler<MatchScoreRing>((ring, _) => ring.ApplyDimensions());
        StrokeWidthProperty.Changed.AddClassHandler<MatchScoreRing>((ring, _) => ring.ApplyDimensions());
    }

    public object? Score
    {
        get => GetValue(ScoreProperty);
        set => SetValue(ScoreProperty, value);
    }

    public double RingSize
    {
        get => GetValue(RingSizeProperty);
        set => SetValue(RingSizeProperty, value);
    }

    public double StrokeWidth
    {
        get => GetValue(StrokeWidthProperty);
        set => SetValue(StrokeWidthProperty, value);
    }

    public int DurationMs
    {
        get => GetValue(DurationMsProperty);
        set => SetValue(DurationMsProperty, value);
    }

    public MatchScoreRing()
    {
        _track = new Ellipse();
        _track.Bind(Shape.StrokeProperty, this.GetResourceObservable("BorderDefaultBrush"));

        _arc = new Arc
        {
            StartAngle = -90,
            SweepAngle = 0,
            Stroke = _dynamicBrush,
            StrokeLineCap = PenLineCap.Round,
            IsVisible = false
        };

        _label = new TextBlock
        {
            Text = "0%",
            FontWeight = FontWeight.Bold,
            Foreground = _dynamicBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        var root = new Grid();
        root.Children.Add(_track);
        root.Children.Add(_arc);
        root.Children.Add(_label);
        Content = root;

        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(16)
        };
        _timer.Tick += OnTimerTick;

        ApplyDimensions();
        AttachedToVisualTree += OnAttachedToVisualTree;
        DetachedFromVisualTree += OnDetachedFromVisualTree;
    }

    private void ApplyDimensions()
    {
        double size = RingSize > 0 ? RingSize : 48.0;
        double stroke = StrokeWidth > 0 ? StrokeWidth : 3.5;

        Width = size;
        Height = size;

        _track.Width = size;
        _track.Height = size;
        _track.StrokeThickness = stroke;

        _arc.Width = size;
        _arc.Height = size;
        _arc.StrokeThickness = stroke;

        _label.FontSize = Math.Max(10, Math.Round(size * 0.25));
    }

    private void OnAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        TrackVisibilityChain();
        _targetScore = ParseScorePercent(Score);
        UpdateVisibilityState();
    }

    private void OnDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        StopAnimation();
        UntrackVisibilityChain();
        _wasShown = false;
    }

    private void TrackVisibilityChain()
    {
        UntrackVisibilityChain();

        _trackedVisuals.Add(this);
        this.PropertyChanged += OnTrackedVisualPropertyChanged;

        foreach (var ancestor in this.GetVisualAncestors())
        {
            _trackedVisuals.Add(ancestor);
            ancestor.PropertyChanged += OnTrackedVisualPropertyChanged;
        }
    }

    private void UntrackVisibilityChain()
    {
        foreach (var visual in _trackedVisuals)
            visual.PropertyChanged -= OnTrackedVisualPropertyChanged;

        _trackedVisuals.Clear();
    }

    private void OnTrackedVisualPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == IsVisibleProperty)
            UpdateVisibilityState();
    }

    private void OnScoreChanged()
    {
        int next = ParseScorePercent(Score);
        if (next == _targetScore && _wasShown)
            return;

        _targetScore = next;

        if (IsShownOnScreen())
        {
            _wasShown = true;
            StartAnimation();
        }
        else
        {
            ApplyFrame(0);
        }
    }

    private void UpdateVisibilityState()
    {
        bool shown = IsShownOnScreen();

        if (shown && !_wasShown)
        {
            _wasShown = true;
            StartAnimation();
        }
        else if (!shown && _wasShown)
        {
            _wasShown = false;
            StopAnimation();
            ApplyFrame(0);
        }
    }

    private bool IsShownOnScreen()
    {
        if (!IsVisible || TopLevel.GetTopLevel(this) == null)
            return false;

        foreach (var ancestor in this.GetVisualAncestors())
        {
            if (!ancestor.IsVisible)
                return false;
        }

        return true;
    }

    private void StartAnimation()
    {
        StopAnimation();

        if (_targetScore <= 0)
        {
            ApplyFrame(0);
            return;
        }

        ApplyFrame(0);
        _stopwatch.Restart();
        _timer.Start();
    }

    private void StopAnimation()
    {
        _timer.Stop();
        _stopwatch.Reset();
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        double duration = DurationMs > 0 ? DurationMs : 850.0;
        double progress = Math.Clamp(_stopwatch.Elapsed.TotalMilliseconds / duration, 0.0, 1.0);
        double eased = 1.0 - Math.Pow(1.0 - progress, 3.0);

        ApplyFrame(_targetScore * eased);

        if (progress >= 1.0)
        {
            StopAnimation();
            ApplyFrame(_targetScore);
        }
    }

    private void ApplyFrame(double currentScore)
    {
        int displayed = (int)Math.Round(currentScore);
        _label.Text = $"{displayed}%";

        if (currentScore <= 0.1)
        {
            _arc.IsVisible = false;
            _arc.SweepAngle = 0;
            _dynamicBrush.Color = MutedColor;
        }
        else
        {
            _arc.IsVisible = true;
            _arc.SweepAngle = Math.Min(currentScore * 3.6, 359.5);
            _dynamicBrush.Color = EvaluateColor(currentScore);
        }
    }

    private static Color EvaluateColor(double score)
    {
        if (score < 40)
            return RedColor;

        if (score < 60)
            return LerpColor(RedColor, AmberColor, (score - 40.0) / 20.0);

        if (score < 80)
            return LerpColor(AmberColor, GreenColor, (score - 60.0) / 20.0);

        return GreenColor;
    }

    private static Color LerpColor(Color from, Color to, double t)
    {
        t = Math.Clamp(t, 0.0, 1.0);
        byte r = (byte)Math.Round(from.R + (to.R - from.R) * t);
        byte g = (byte)Math.Round(from.G + (to.G - from.G) * t);
        byte b = (byte)Math.Round(from.B + (to.B - from.B) * t);
        return Color.FromRgb(r, g, b);
    }

    private static int ParseScorePercent(object? value)
    {
        if (value is null || value == AvaloniaProperty.UnsetValue)
            return 0;

        double score;
        try
        {
            score = Convert.ToDouble(value);
        }
        catch
        {
            return 0;
        }

        if (double.IsNaN(score) || double.IsInfinity(score))
            return 0;

        if (score > 0 && score <= 1.0)
            score *= 100.0;

        return (int)Math.Clamp(Math.Round(score), 0, 100);
    }
}