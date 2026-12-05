using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;

namespace AIQuotaBar
{
    // Read-only accessibility query of the taskbar layout (same API screen readers use).
    // Finds the free area between the Widgets (weather) button and the Start button.
    public static class TaskbarProbe
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);

        // Returns the free gap in DIPs; false when it cannot be determined (e.g. left-aligned taskbar).
        public static bool TryGetFreeGapDip(out double gapLeftDip, out double gapRightDip)
        {
            gapLeftDip = 0;
            gapRightDip = 0;
            try
            {
                IntPtr tray = FindWindow("Shell_TrayWnd", null);
                if (tray == IntPtr.Zero) return false;
                double scale = 1.0;
                uint dpi = GetDpiForWindow(tray);
                if (dpi > 0) scale = dpi / 96.0;

                AutomationElement root = AutomationElement.FromHandle(tray);
                if (root == null) return false;

                AutomationElement start = root.FindFirst(TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.AutomationIdProperty, "StartButton"));
                if (start == null) return false;
                Rect sr = start.Current.BoundingRectangle;
                if (sr.IsEmpty || sr.Width <= 0) return false;

                Rect trayRect = root.Current.BoundingRectangle;
                double leftEdgePx = trayRect.Left;

                AutomationElement widgets = root.FindFirst(TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.AutomationIdProperty, "WidgetsButton"));
                if (widgets != null)
                {
                    Rect wr = widgets.Current.BoundingRectangle;
                    // Widgets button sits at the far left only when the taskbar is centered
                    if (!wr.IsEmpty && wr.Width > 0 && wr.Right < sr.Left)
                    {
                        leftEdgePx = wr.Right;
                    }
                }

                // Left-aligned taskbar: Start is at the far left, there is no gap to use.
                if (sr.Left - leftEdgePx < 60) return false;

                gapLeftDip = leftEdgePx / scale;
                gapRightDip = sr.Left / scale;
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
