using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;

namespace AIQuotaBar
{
    // Read-only accessibility query of the Windows taskbar layout (same API screen readers use).
    // Supports both centered Windows 11 taskbars (gap between Widgets and Start)
    // and left-aligned Windows 10/11 taskbars (open area before the system tray).
    public static class TaskbarProbe
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string lpszWindow);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);

        // Returns the free gap in DIPs (preferring left gap on centered taskbar, right gap on left-aligned taskbar).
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

                // Centered taskbar: use the clean gap between Widgets and Start.
                if (sr.Left - leftEdgePx >= 60)
                {
                    gapLeftDip = leftEdgePx / scale;
                    gapRightDip = sr.Left / scale;
                    return true;
                }

                // Left-aligned taskbar: locate the system tray on the right and dock immediately to its left.
                double rightBoundPx = trayRect.Right - 220.0 * scale;
                IntPtr notifyWnd = FindWindowEx(tray, IntPtr.Zero, "TrayNotifyWnd", null);
                if (notifyWnd != IntPtr.Zero)
                {
                    RECT nr;
                    if (GetWindowRect(notifyWnd, out nr) && nr.Left > trayRect.Left + 260.0 * scale)
                    {
                        rightBoundPx = nr.Left - 8.0 * scale;
                    }
                }

                double candidateLeftPx = Math.Max(sr.Right + 240.0 * scale, rightBoundPx - 280.0 * scale);
                if (rightBoundPx - candidateLeftPx >= 120.0 * scale)
                {
                    gapLeftDip = candidateLeftPx / scale;
                    gapRightDip = rightBoundPx / scale;
                    return true;
                }

                return false;
            }
            catch
            {
                return false;
            }
        }
    }
}
