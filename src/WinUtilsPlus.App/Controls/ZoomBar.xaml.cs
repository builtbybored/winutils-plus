using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace WinUtilsPlus.App.Controls;

/// <param name="Step">1 to zoom in, -1 to zoom out and 0 to go back to the usual size.</param>
/// <param name="Mouse">Where the mouse is, if its wheel was used.</param>
public sealed record ZoomRequest(int Step, PointerRoutedEventArgs? Mouse = null);

/// <summary>Zoom out, the current size, and zoom in. Also listens to Ctrl with the wheel, plus, minus and 0.</summary>
public sealed partial class ZoomBar : UserControl
{
    // These keys have no name in Windows.
    private const VirtualKey PlusKey = (VirtualKey)187;
    private const VirtualKey MinusKey = (VirtualKey)189;

    public ZoomBar()
    {
        InitializeComponent();
        KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden;
        AddKey(PlusKey, 1);
        AddKey(VirtualKey.Add, 1);
        AddKey(MinusKey, -1);
        AddKey(VirtualKey.Subtract, -1);
        AddKey(VirtualKey.Number0, 0);
        AddKey(VirtualKey.NumberPad0, 0);
    }

    public event EventHandler<ZoomRequest>? Requested;

    public void Show(double zoom, bool canZoomOut, bool canZoomIn)
    {
        string size = zoom.ToString("P0", System.Globalization.CultureInfo.CurrentCulture);
        ResetButton.Content = size;
        AutomationProperties.SetName(ResetButton, Text.Format("ZoomNow", size));
        OutButton.IsEnabled = canZoomOut;
        InButton.IsEnabled = canZoomIn;
    }

    /// <summary>Makes Ctrl and the mouse wheel zoom while the mouse is over this element.</summary>
    public void Follow(UIElement element)
    {
        element.PointerWheelChanged += (_, args) =>
        {
            if (!DragSelection.IsDown(VirtualKey.Control))
            {
                return;
            }

            args.Handled = true;
            int turned = args.GetCurrentPoint(element).Properties.MouseWheelDelta;
            Requested?.Invoke(this, new ZoomRequest(Math.Sign(turned), args));
        };
    }

    private void AddKey(VirtualKey key, int step)
    {
        KeyboardAccelerator accelerator = new() { Key = key, Modifiers = VirtualKeyModifiers.Control };
        accelerator.Invoked += (_, args) =>
        {
            args.Handled = true;
            Requested?.Invoke(this, new ZoomRequest(step));
        };
        KeyboardAccelerators.Add(accelerator);
    }

    private void OnZoomOut(object sender, RoutedEventArgs args)
    {
        Requested?.Invoke(this, new ZoomRequest(-1));
    }

    private void OnReset(object sender, RoutedEventArgs args)
    {
        Requested?.Invoke(this, new ZoomRequest(0));
    }

    private void OnZoomIn(object sender, RoutedEventArgs args)
    {
        Requested?.Invoke(this, new ZoomRequest(1));
    }
}
