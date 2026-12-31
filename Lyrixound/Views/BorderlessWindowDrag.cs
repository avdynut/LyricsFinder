using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace Lyrixound.Views;

internal static class BorderlessWindowDrag
{
    public static void TryDrag(Window window, MouseButtonEventArgs e)
    {
        if (window == null || e == null)
            return;

        if (e.ChangedButton != MouseButton.Left || e.ButtonState != MouseButtonState.Pressed)
            return;

        if (e.Handled || IsInteractive(e.OriginalSource as DependencyObject))
            return;

        try
        {
            window.DragMove();
        }
        catch (InvalidOperationException)
        {
        }
    }

    private static bool IsInteractive(DependencyObject source)
    {
        while (source != null)
        {
            if (source is ButtonBase or Hyperlink or TextBoxBase or Selector or Thumb or ScrollBar)
                return true;

            source = source is FrameworkContentElement content
                ? content.Parent
                : VisualTreeHelper.GetParent(source) ?? LogicalTreeHelper.GetParent(source);
        }

        return false;
    }
}
