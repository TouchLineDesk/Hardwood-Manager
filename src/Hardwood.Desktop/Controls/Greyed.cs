using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

namespace Hardwood.Desktop.Controls;

/// <summary>
/// Run 342 (queue item 1, Danny's game-wide rule "greyed actions show the reason"): <c>c:Greyed.Reason="…"</c> on any
/// control. While the control can't be used (disabled, or its command can't run) its tooltip is the reason, shown even though
/// the control is greyed; while it can be used, the control's own tooltip (<c>c:Greyed.Tip</c>, or none) is shown instead.
/// One place for the rule, so a page never has to pair <c>ToolTip.ShowOnDisabled</c> with a second binding by hand.
/// </summary>
public sealed class Greyed : AvaloniaObject
{
    /// <summary>Why the control is greyed right now (bind it to the view model's reason; empty means "no reason given").</summary>
    public static readonly AttachedProperty<string?> ReasonProperty =
        AvaloniaProperty.RegisterAttached<Greyed, Control, string?>("Reason");

    /// <summary>The tooltip while the control can be used (optional).</summary>
    public static readonly AttachedProperty<string?> TipProperty =
        AvaloniaProperty.RegisterAttached<Greyed, Control, string?>("Tip");

    public static string? GetReason(Control e) => e.GetValue(ReasonProperty);
    public static void SetReason(Control e, string? v) => e.SetValue(ReasonProperty, v);
    public static string? GetTip(Control e) => e.GetValue(TipProperty);
    public static void SetTip(Control e, string? v) => e.SetValue(TipProperty, v);

    static Greyed()
    {
        ReasonProperty.Changed.AddClassHandler<Control>((e, _) => Apply(e));
        TipProperty.Changed.AddClassHandler<Control>((e, _) => Apply(e));
        InputElement.IsEffectivelyEnabledProperty.Changed.AddClassHandler<Control>((e, _) =>
        {
            if (e.IsSet(ReasonProperty) || e.IsSet(TipProperty)) Apply(e);
        });
    }

    /// <summary>The tooltip the control should show now: the reason while greyed, its own tip otherwise.</summary>
    public static string? TipNow(Control e)
    {
        var reason = GetReason(e);
        return !e.IsEffectivelyEnabled && !string.IsNullOrWhiteSpace(reason) ? reason : GetTip(e);
    }

    private static void Apply(Control e)
    {
        ToolTip.SetShowOnDisabled(e, true);
        ToolTip.SetTip(e, TipNow(e));
    }
}
