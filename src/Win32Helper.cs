using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace AIQuotaBar
{
    public static class Win32Helper
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;

        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOACTIVATE = 0x0010;
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);

        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;
        private const int DWMWCP_ROUND = 2;
        private const int DWMSBT_TRANSIENTWINDOW = 3;

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MARGINS
        {
            public int Left;
            public int Right;
            public int Top;
            public int Bottom;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("dwmapi.dll")]
        private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS margins);

        public delegate void WinEventDelegate(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr hmodWinEventProc, WinEventDelegate lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);

        [DllImport("user32.dll")]
        public static extern bool UnhookWinEvent(IntPtr hWinEventHook);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("user32.dll")]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        // Out-of-context foreground-change notifications (read-only, nothing is injected into other processes).
        public static IntPtr HookForegroundChanges(WinEventDelegate callback)
        {
            const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
            const uint WINEVENT_OUTOFCONTEXT = 0x0000;
            const uint WINEVENT_SKIPOWNPROCESS = 0x0002;
            return SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, callback, 0, 0, WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);
        }

        public static string GetWindowClass(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return "";
            StringBuilder sb = new StringBuilder(256);
            GetClassName(hwnd, sb, sb.Capacity);
            return sb.ToString();
        }

        public static bool IsTaskbarWindow(IntPtr hwnd)
        {
            string cls = GetWindowClass(hwnd);
            return cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd";
        }

        public static bool IsForegroundFullscreen()
        {
            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero) return false;
                string cls = GetWindowClass(fg);
                if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd")
                {
                    return false;
                }
                RECT wr;
                if (!GetWindowRect(fg, out wr)) return false;
                IntPtr mon = MonitorFromWindow(fg, 2);
                MONITORINFO mi = new MONITORINFO();
                mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
                if (mon == IntPtr.Zero || !GetMonitorInfo(mon, ref mi)) return false;
                return wr.Left <= mi.rcMonitor.Left && wr.Top <= mi.rcMonitor.Top
                    && wr.Right >= mi.rcMonitor.Right && wr.Bottom >= mi.rcMonitor.Bottom;
            }
            catch
            {
                return false;
            }
        }

        public static void ApplyToolWindowNoActivate(Window window)
        {
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;
            int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            exStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
            SetWindowLong(hwnd, GWL_EXSTYLE, exStyle);
        }

        public static void ApplyToolWindow(Window window)
        {
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;
            int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            exStyle |= WS_EX_TOOLWINDOW;
            SetWindowLong(hwnd, GWL_EXSTYLE, exStyle);
        }

        public static void EnsureTopmostNoActivate(Window window)
        {
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;
            SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }

        // Read-only Z-order check: true if `window` is already above Shell_TrayWnd.
        public static bool IsWindowAboveTaskbar(Window window)
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(window).Handle;
                if (hwnd == IntPtr.Zero) return true;
                IntPtr tray = FindWindow("Shell_TrayWnd", null);
                if (tray == IntPtr.Zero) return true;
                const uint GW_HWNDPREV = 3;
                IntPtr cur = GetWindow(tray, GW_HWNDPREV);
                int guard = 0;
                while (cur != IntPtr.Zero && guard < 200)
                {
                    if (cur == hwnd) return true;
                    cur = GetWindow(cur, GW_HWNDPREV);
                    guard++;
                }
                return false;
            }
            catch
            {
                return true;
            }
        }

        public static int GetWindowsBuild()
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("CurrentBuildNumber");
                        int build;
                        if (val != null && int.TryParse(val.ToString(), out build))
                        {
                            return build;
                        }
                    }
                }
            }
            catch
            {
            }
            return 0;
        }

        public static void SetDarkMode(IntPtr hwnd, bool dark)
        {
            if (hwnd == IntPtr.Zero) return;
            try
            {
                int v = dark ? 1 : 0;
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref v, 4);
            }
            catch
            {
            }
        }

        // Windows 11 flyout look: DWM rounded corners + native shadow + acrylic (transient) backdrop.
        public static bool ApplyFlyoutBackdrop(IntPtr hwnd, bool isLight)
        {
            if (hwnd == IntPtr.Zero) return false;
            int build = GetWindowsBuild();
            try
            {
                SetDarkMode(hwnd, !isLight);
                if (build >= 22000)
                {
                    int corner = DWMWCP_ROUND;
                    DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, 4);
                }
                if (build >= 22621)
                {
                    MARGINS m = new MARGINS();
                    m.Left = -1;
                    m.Right = -1;
                    m.Top = -1;
                    m.Bottom = -1;
                    DwmExtendFrameIntoClientArea(hwnd, ref m);
                    int backdrop = DWMSBT_TRANSIENTWINDOW;
                    int hr = DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop, 4);
                    return hr == 0;
                }
            }
            catch
            {
            }
            return false;
        }

        public static double GetDpiScaleForWindow(Window window)
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(window).Handle;
                if (hwnd != IntPtr.Zero)
                {
                    uint dpi = GetDpiForWindow(hwnd);
                    if (dpi > 0) return dpi / 96.0;
                }
            }
            catch
            {
            }
            return 1.0;
        }

        public static Rect GetTaskbarRectDip(Window selfWindow)
        {
            double scale = GetDpiScaleForWindow(selfWindow);
            if (scale <= 0.1) scale = 1.0;
            try
            {
                IntPtr shellTray = FindWindow("Shell_TrayWnd", null);
                if (shellTray != IntPtr.Zero)
                {
                    RECT r;
                    if (GetWindowRect(shellTray, out r) && r.Right > r.Left && r.Bottom > r.Top)
                    {
                        uint trayDpi = 96;
                        try { trayDpi = GetDpiForWindow(shellTray); } catch { trayDpi = 96; }
                        if (trayDpi > 0) scale = trayDpi / 96.0;
                        return new Rect(r.Left / scale, r.Top / scale, (r.Right - r.Left) / scale, (r.Bottom - r.Top) / scale);
                    }
                }
            }
            catch
            {
            }

            double screenW = SystemParameters.PrimaryScreenWidth;
            double screenH = SystemParameters.PrimaryScreenHeight;
            Rect work = SystemParameters.WorkArea;
            double barH = Math.Max(40.0, screenH - work.Bottom);
            return new Rect(0, screenH - barH, screenW, barH);
        }

        public static Rect GetTaskbarDockRect(Window selfWindow, double stripWidthDip, double stripHeightDip, double customLeftDip)
        {
            Rect tb = GetTaskbarRectDip(selfWindow);
            double minLeft = tb.Left + 4.0;
            double maxLeft = Math.Max(minLeft, tb.Right - stripWidthDip - 4.0);
            // Safe right-of-center fallback prevents overlapping Start / pinned icons on left-aligned taskbars.
            double fallbackLeft = Math.Max(minLeft, tb.Right - stripWidthDip - 340.0);
            double leftDip = (customLeftDip >= 0.0) ? customLeftDip : fallbackLeft;
            if (leftDip < minLeft) leftDip = minLeft;
            if (leftDip > maxLeft) leftDip = maxLeft;
            double topDip = tb.Top + Math.Max(0.0, (tb.Height - stripHeightDip) / 2.0);
            return new Rect(leftDip, topDip, stripWidthDip, stripHeightDip);
        }

        public static bool IsWindowsTaskbarLightTheme()
        {
            return ReadPersonalizeFlag("SystemUsesLightTheme", true);
        }

        public static bool IsAppsLightTheme()
        {
            return ReadPersonalizeFlag("AppsUseLightTheme", true);
        }

        private static bool ReadPersonalizeFlag(string name, bool defaultValue)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (key != null)
                    {
                        object val = key.GetValue(name);
                        if (val != null)
                        {
                            return Convert.ToInt32(val) != 0;
                        }
                    }
                }
            }
            catch
            {
            }
            return defaultValue;
        }

        public static Color GetSystemAccentColor(bool isLight)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM"))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("AccentColor");
                        if (val != null)
                        {
                            uint v = unchecked((uint)Convert.ToInt32(val));
                            byte r = (byte)(v & 0xFF);
                            byte g = (byte)((v >> 8) & 0xFF);
                            byte b = (byte)((v >> 16) & 0xFF);
                            return Color.FromRgb(r, g, b);
                        }
                    }
                }
            }
            catch
            {
            }
            return isLight ? Color.FromRgb(0, 95, 184) : Color.FromRgb(96, 205, 255);
        }
    }

    public static class AutoStartHelper
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppValueName = "AIQuotaBar";

        public static bool IsEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key != null)
                    {
                        object val = key.GetValue(AppValueName);
                        return val != null && !string.IsNullOrEmpty(val.ToString());
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        public static bool SetEnabled(bool enable, string exePath)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null) return false;
                    if (enable)
                    {
                        key.SetValue(AppValueName, "\"" + exePath + "\"");
                    }
                    else
                    {
                        if (key.GetValue(AppValueName) != null)
                        {
                            key.DeleteValue(AppValueName, false);
                        }
                    }
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }
    }
}
