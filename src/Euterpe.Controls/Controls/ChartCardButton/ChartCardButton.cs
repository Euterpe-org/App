namespace Euterpe.Controls;

public sealed class ChartCardButton : Button
{
    private IPointer? _pressedPointer;

    protected override Type StyleKeyOverride => typeof(Button);

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (IsPressed && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            _pressedPointer = e.Pointer;
        }
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        _pressedPointer = null;
        base.OnPointerCaptureLost(e);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        // A captured press must end before this button can act on another chart.
        _pressedPointer?.Capture(null);
        base.OnDataContextChanged(e);
    }
}
