using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI.ViewManagement;

namespace Lexnip.App;

public sealed class SettingsDisclosureBody : Panel
{
    public static readonly DependencyProperty IsOpenProperty = DependencyProperty.Register(
        nameof(IsOpen), typeof(bool), typeof(SettingsDisclosureBody),
        new PropertyMetadata(false, (sender, args) => ((SettingsDisclosureBody)sender).Animate((bool)args.NewValue)));

    public bool IsOpen { get => (bool)GetValue(IsOpenProperty); set => SetValue(IsOpenProperty, value); }

    readonly UISettings settings = new();
    readonly RectangleGeometry clip = new();
    double progress, start, target, duration;
    long started;
    bool rendering;

    public SettingsDisclosureBody()
    {
        Visibility = Visibility.Collapsed;
        Unloaded += (_, _) => Settle(IsOpen);
    }

    void Animate(bool open)
    {
        var end = open ? 1d : 0d;
        if (!IsLoaded || !settings.AnimationsEnabled || Math.Abs(end - progress) < 0.001)
        {
            Settle(open);
            return;
        }
        IsHitTestVisible = open;
        Visibility = Visibility.Visible;
        start = progress;
        target = end;
        duration = Math.Abs(target - start) * (open ? 190 : 160);
        started = Stopwatch.GetTimestamp();
        if (!rendering)
        {
            CompositionTarget.Rendering += OnRendering;
            rendering = true;
        }
    }

    void OnRendering(object? sender, object args)
    {
        var time = Stopwatch.GetElapsedTime(started).TotalMilliseconds / duration;
        if (time >= 1) { Settle(IsOpen); return; }
        var eased = time * time * (3 - 2 * time);
        SetProgress(start + (target - start) * eased);
    }

    void Settle(bool open)
    {
        if (rendering)
        {
            CompositionTarget.Rendering -= OnRendering;
            rendering = false;
        }
        IsHitTestVisible = open;
        SetProgress(open ? 1 : 0);
        Visibility = open ? Visibility.Visible : Visibility.Collapsed;
    }

    void SetProgress(double value)
    {
        progress = value;
        InvalidateMeasure();
    }

    // Keep the controls at their natural size. The same layout height moves the card and clips its contents.
    protected override Size MeasureOverride(Size availableSize)
    {
        if (Children.Count == 0) return default;
        var content = Children[0];
        content.Measure(new Size(availableSize.Width, double.PositiveInfinity));
        return new Size(content.DesiredSize.Width, content.DesiredSize.Height * progress);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Children.Count > 0) Children[0].Arrange(new Rect(0, 0, finalSize.Width, Children[0].DesiredSize.Height));
        clip.Rect = new Rect(0, 0, finalSize.Width, finalSize.Height);
        Clip = progress < 1 ? clip : null;
        return finalSize;
    }
}
