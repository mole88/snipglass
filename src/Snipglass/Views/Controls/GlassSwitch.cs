using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Snipglass.Views.Controls;

/// <summary>
/// iOS-style switch. The knob position is set in code so it is correct from the first frame
/// (storyboard triggers do not run before the first render) and animated afterwards.
/// </summary>
public class GlassSwitch : ToggleButton
{
    private const double Travel = 18;
    private static readonly Duration AnimationDuration = TimeSpan.FromMilliseconds(180);

    private TranslateTransform? _knobShift;

    public GlassSwitch()
    {
        SetResourceReference(StyleProperty, "GlassSwitch");
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        if (GetTemplateChild("Knob") is FrameworkElement knob)
        {
            _knobShift = new TranslateTransform();
            knob.RenderTransform = _knobShift;
        }

        MoveKnob(animate: false);
    }

    protected override void OnChecked(RoutedEventArgs e)
    {
        base.OnChecked(e);
        MoveKnob(animate: IsLoaded);
    }

    protected override void OnUnchecked(RoutedEventArgs e)
    {
        base.OnUnchecked(e);
        MoveKnob(animate: IsLoaded);
    }

    private void MoveKnob(bool animate)
    {
        if (_knobShift is null)
        {
            return;
        }

        var target = IsChecked == true ? Travel : 0;
        if (!animate || !SystemParameters.ClientAreaAnimation)
        {
            _knobShift.BeginAnimation(TranslateTransform.XProperty, null);
            _knobShift.X = target;
            return;
        }

        _knobShift.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(target, AnimationDuration)
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        });
    }
}
