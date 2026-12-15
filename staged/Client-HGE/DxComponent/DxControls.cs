using System.Drawing;
using System.Runtime.CompilerServices;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent;

/// <summary>TDxControl.TAlign ordering from VCL, including the custom no-op value.</summary>
public enum DxControlAlign : byte
{
    None = 0,
    Top = 1,
    Bottom = 2,
    Left = 3,
    Right = 4,
    Client = 5,
    Custom = 6
}

/// <summary>
/// Geometry slice from DxControls.pas, layered over the existing TDxControl behavior
/// model instead of introducing a second control tree. Rendering, fonts, image-index
/// collections, and the full legacy TDxControl class remain host integration work.
/// </summary>
public static class DxControlGeometry
{
    private sealed class State
    {
        public DxControlAlign Align;
        public bool Center;
    }

    private static readonly ConditionalWeakTable<DxControlBehavior, State> States = new();

    public static DxControlAlign GetAlign(this DxControlBehavior control) => StateFor(control).Align;

    /// <summary>
    /// Sets Delphi Align and immediately applies the source's initial docking rules.
    /// The source aligns against the owner's client width/height and ignores margins.
    /// </summary>
    public static void SetAlign(this DxControlBehavior control, DxControlAlign align)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (!Enum.IsDefined(align)) throw new ArgumentOutOfRangeException(nameof(align));
        State state = StateFor(control);
        if (state.Align == align) return;
        state.Align = align;

        DxControlBehavior? owner = control.Owner;
        if (owner is null) return;
        Rectangle current = control.ClientRect;
        Rectangle parent = owner.ClientRect;
        Rectangle aligned = align switch
        {
            DxControlAlign.Top => Rectangle.FromLTRB(0, 0, parent.Width, current.Height),
            DxControlAlign.Bottom => Rectangle.FromLTRB(0, parent.Height - current.Height, parent.Width, parent.Height),
            DxControlAlign.Left => Rectangle.FromLTRB(0, 0, current.Width, parent.Height),
            DxControlAlign.Right => Rectangle.FromLTRB(parent.Width - current.Width, 0, parent.Width, parent.Height),
            DxControlAlign.Client => Rectangle.FromLTRB(0, 0, parent.Width, parent.Height),
            _ => current
        };
        control.ClientRect = aligned;
    }

    /// <summary>
    /// Applies the Delphi ClientRect setter. With a docking mode active, the requested
    /// rectangle is normalized using the control's existing width/height, as DoResize
    /// does in the source before replacing FClientRect.
    /// </summary>
    public static void SetClientRect(this DxControlBehavior control, Rectangle requested)
    {
        ArgumentNullException.ThrowIfNull(control);
        Rectangle result = ApplyResizeRule(control, requested);
        control.ClientRect = result;
    }

    public static void MoveTo(this DxControlBehavior control, int x, int y)
    {
        ArgumentNullException.ThrowIfNull(control);
        Rectangle rect = control.ClientRect;
        rect.X = x;
        rect.Y = y;
        control.SetClientRect(rect);
    }

    public static void MoveBy(this DxControlBehavior control, int dx, int dy)
    {
        ArgumentNullException.ThrowIfNull(control);
        Rectangle rect = control.ClientRect;
        rect.X += dx;
        rect.Y += dy;
        control.SetClientRect(rect);
    }

    public static void ResizeBy(this DxControlBehavior control, int dx, int dy)
    {
        ArgumentNullException.ThrowIfNull(control);
        Rectangle rect = control.ClientRect;
        rect.Width += dx;
        rect.Height += dy;
        control.SetClientRect(rect);
    }

    /// <summary>Clips the control rectangle to the requested constraint, like ShortRect.</summary>
    public static void ApplyConstraint(this DxControlBehavior control, Rectangle constraint)
    {
        ArgumentNullException.ThrowIfNull(control);
        Rectangle rect = control.ClientRect;
        control.ClientRect = Rectangle.FromLTRB(
            Math.Max(rect.Left, constraint.Left), Math.Max(rect.Top, constraint.Top),
            Math.Min(rect.Right, constraint.Right), Math.Min(rect.Bottom, constraint.Bottom));
    }

    public static bool GetCenter(this DxControlBehavior control) => StateFor(control).Center;

    /// <summary>Setting Center true repositions immediately only outside design mode.</summary>
    public static void SetCenter(this DxControlBehavior control, bool center)
    {
        ArgumentNullException.ThrowIfNull(control);
        State state = StateFor(control);
        if (state.Center == center) return;
        state.Center = center;
        if (center && control.Owner is not null && !control.Designing)
            control.CenterWithinOwner();
    }

    public static void CenterWithinOwner(this DxControlBehavior control)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.Owner is null) return;
        Rectangle rect = control.ClientRect;
        rect.X = (control.Owner.ClientRect.Width - rect.Width) / 2;
        rect.Y = (control.Owner.ClientRect.Height - rect.Height) / 2;
        control.SetClientRect(rect);
    }

    public static void WidthCenter(this DxControlBehavior control)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.Owner is null) return;
        Rectangle rect = control.ClientRect;
        rect.X = (control.Owner.ClientRect.Width - rect.Width) / 2;
        control.SetClientRect(rect);
    }

    public static void HeightCenter(this DxControlBehavior control)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.Owner is null) return;
        Rectangle rect = control.ClientRect;
        rect.Y = (control.Owner.ClientRect.Height - rect.Height) / 2;
        control.SetClientRect(rect);
    }

    private static State StateFor(DxControlBehavior control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return States.GetValue(control, static _ => new State());
    }

    private static Rectangle ApplyResizeRule(DxControlBehavior control, Rectangle requested)
    {
        if (control.Owner is null) return requested;
        Rectangle current = control.ClientRect;
        Rectangle parent = control.Owner.ClientRect;
        return StateFor(control).Align switch
        {
            DxControlAlign.Top => Rectangle.FromLTRB(0, 0, parent.Width, current.Height),
            DxControlAlign.Bottom => Rectangle.FromLTRB(0, parent.Height - current.Height, parent.Width, parent.Height),
            DxControlAlign.Left => Rectangle.FromLTRB(0, 0, current.Width, parent.Height),
            DxControlAlign.Right => Rectangle.FromLTRB(parent.Width - current.Width, 0, parent.Width, parent.Height),
            DxControlAlign.Client => Rectangle.FromLTRB(0, 0, parent.Width, parent.Height),
            _ => requested
        };
    }
}
