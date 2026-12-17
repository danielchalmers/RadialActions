using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace RadialActions;

internal sealed class PieSliceVisual
{
    public required int Index { get; init; }
    public required double MidAngle { get; init; }
    public required PieAction Action { get; init; }
    public required Path Path { get; init; }
    public required SolidColorBrush FillBrush { get; init; }
    public required ContextMenu ContextMenu { get; init; }

    /// <summary>
    /// Where the slice's icon and label are centered, in canvas coordinates; also the point assistive technology clicks.
    /// </summary>
    public required Point ContentCenter { get; init; }
    public Rect HintBounds { get; set; }

    /// <summary>
    /// Accent arc just inside the rim that marks the hovered, keyboard-selected or release-targeted slice; null when the slice is too narrow for one.
    /// </summary>
    public Path SelectionArc { get; set; }

    /// <summary>
    /// High contrast only: one brush shared by every foreground on the slice, so selection can switch them all from WindowText to HighlightText.
    /// </summary>
    public SolidColorBrush ForegroundBrush { get; set; }

    public bool IsPressed { get; set; }

    /// <summary>
    /// Rotates the slice path around the pie center during drag reordering.
    /// </summary>
    public RotateTransform PathRotation { get; set; }

    /// <summary>
    /// Orbits the content panel around the pie center during drag reordering.
    /// </summary>
    public RotateTransform ContentOrbit { get; set; }

    /// <summary>
    /// Counter-rotates the content panel about its own center so it stays upright while orbiting.
    /// </summary>
    public RotateTransform ContentCounter { get; set; }

    public StackPanel ContentPanel { get; set; }

    /// <summary>
    /// The number key hint at the slice rim, or null for slices past the ninth.
    /// </summary>
    public TextBlock DigitHint { get; set; }

    /// <summary>
    /// Shown in place of the digit hint while releasing the held activation hotkey would trigger this slice.
    /// </summary>
    public TextBlock ReleaseHint { get; set; }

    /// <summary>
    /// The slot this slice currently occupies; starts equal to <see cref="Index"/>.
    /// </summary>
    public int CurrentSlot { get; set; }

    /// <summary>
    /// The rotation in degrees this slice has settled at (or is animating toward) relative to its built position.
    /// </summary>
    public double RotationOffset { get; set; }

    public PieSelectionController.Item ToSelectionItem()
    {
        return new PieSelectionController.Item(Index, MidAngle);
    }
}
