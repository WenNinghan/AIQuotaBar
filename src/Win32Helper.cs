using System;
using System.IO;
using System.Reflection;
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

        private const uint MONITOR_DEFAULTTONEAREST = 2;
        private const uint ABM_GETSTATE = 0x00000004;
        private const int ABS_AUTOHIDE = 0x00000001;
        private const int MDT_EFFECTIVE_DPI = 0;

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct APPBARDATA
        {
            public int cbSize;
            public IntPtr hWnd;
            public uint uCallbackMessage;
            public uint uEdge;
            public RECT rc;
            public IntPtr lParam;
        }

        public delegate void WinEventDelegate(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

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

        [DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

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
        private static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

        [DllImport("user32.dll")]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        [DllImport("shell32.dll")]
        private static extern UIntPtr SHAppBarMessage(uint dwMessage, ref APPBARDATA pData);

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

        // Returns true ONLY when the foreground window is fullscreen on the SAME monitor as Shell_TrayWnd,
        // so fullscreen apps on a secondary monitor never hide the primary taskbar strip.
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
                IntPtr fgMon = MonitorFromWindow(fg, MONITOR_DEFAULTTONEAREST);
                if (fgMon == IntPtr.Zero) return false;

                IntPtr tray = FindWindow("Shell_TrayWnd", null);
                if (tray != IntPtr.Zero)
                {
                    IntPtr trayMon = MonitorFromWindow(tray, MONITOR_DEFAULTTONEAREST);
                    if (trayMon != IntPtr.Zero && fgMon != trayMon)
                    {
                        return false;
                    }
                }

                MONITORINFO mi = new MONITORINFO();
                mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
                if (!GetMonitorInfo(fgMon, ref mi)) return false;
                return wr.Left <= mi.rcMonitor.Left && wr.Top <= mi.rcMonitor.Top
                    && wr.Right >= mi.rcMonitor.Right && wr.Bottom >= mi.rcMonitor.Bottom;
            }
            catch
            {
                return false;
            }
        }

        public static bool IsTaskbarAutoHideEnabled()
        {
            try
            {
                APPBARDATA abd = new APPBARDATA();
                abd.cbSize = Marshal.SizeOf(typeof(APPBARDATA));
                uint state = SHAppBarMessage(ABM_GETSTATE, ref abd).ToUInt32();
                return (state & ABS_AUTOHIDE) != 0;
            }
            catch
            {
                return false;
            }
        }

        // True when taskbar auto-hide is enabled AND Shell_TrayWnd is currently retracted to the screen edge.
        public static bool IsTaskbarCurrentlyHidden()
        {
            try
            {
                if (!IsTaskbarAutoHideEnabled()) return false;
                IntPtr tray = FindWindow("Shell_TrayWnd", null);
                if (tray == IntPtr.Zero) return false;
                RECT tr;
                if (!GetWindowRect(tray, out tr)) return false;
                IntPtr mon = MonitorFromWindow(tray, MONITOR_DEFAULTTONEAREST);
                if (mon == IntPtr.Zero) return false;
                MONITORINFO mi = new MONITORINFO();
                mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
                if (!GetMonitorInfo(mon, ref mi)) return false;

                int visW = Math.Min(tr.Right, mi.rcMonitor.Right) - Math.Max(tr.Left, mi.rcMonitor.Left);
                int visH = Math.Min(tr.Bottom, mi.rcMonitor.Bottom) - Math.Max(tr.Top, mi.rcMonitor.Top);
                return visW <= 6 || visH <= 6;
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

        public static double GetDpiScaleForWindow(Window window)
        {
            try
            {
                if (window != null)
                {
                    PresentationSource src = PresentationSource.FromVisual(window);
                    if (src != null && src.CompositionTarget != null)
                    {
                        double m11 = src.CompositionTarget.TransformToDevice.M11;
                        if (m11 > 0.1) return m11;
                    }
                    IntPtr hwnd = new WindowInteropHelper(window).Handle;
                    if (hwnd != IntPtr.Zero)
                    {
                        uint dpi = GetDpiForWindow(hwnd);
                        if (dpi > 0) return dpi / 96.0;
                    }
                }
            }
            catch
            {
            }
            return 1.0;
        }

        private static double GetDpiScaleForMonitor(IntPtr hMonitor, double fallbackScale)
        {
            if (hMonitor != IntPtr.Zero)
            {
                try
                {
                    uint dx, dy;
                    if (GetDpiForMonitor(hMonitor, MDT_EFFECTIVE_DPI, out dx, out dy) == 0 && dx > 0)
                    {
                        return dx / 96.0;
                    }
                }
                catch
                {
                }
            }
            return fallbackScale > 0.1 ? fallbackScale : 1.0;
        }

        // Returns the work area (in WPF DIPs) of the monitor that contains anchorRectDip.
        public static Rect GetMonitorWorkAreaDipForRect(Window selfWindow, Rect anchorRectDip)
        {
            try
            {
                double winScale = GetDpiScaleForWindow(selfWindow);
                if (winScale <= 0.1) winScale = 1.0;

                double cxDip = anchorRectDip.IsEmpty ? 0.0 : (anchorRectDip.Left + anchorRectDip.Width / 2.0);
                double cyDip = anchorRectDip.IsEmpty ? 0.0 : (anchorRectDip.Top + anchorRectDip.Height / 2.0);
                POINT pt = new POINT
                {
                    X = (int)Math.Round(cxDip * winScale),
                    Y = (int)Math.Round(cyDip * winScale)
                };
                IntPtr mon = MonitorFromPoint(pt, MONITOR_DEFAULTTONEAREST);
                if (mon != IntPtr.Zero)
                {
                    MONITORINFO mi = new MONITORINFO();
                    mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
                    if (GetMonitorInfo(mon, ref mi))
                    {
                        double monScale = GetDpiScaleForMonitor(mon, winScale);
                        return new Rect(
                            mi.rcWork.Left / monScale,
                            mi.rcWork.Top / monScale,
                            (mi.rcWork.Right - mi.rcWork.Left) / monScale,
                            (mi.rcWork.Bottom - mi.rcWork.Top) / monScale);
                    }
                }
            }
            catch
            {
            }
            return SystemParameters.WorkArea;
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
                        // Under PerMonitorV2, prefer selfWindow's WPF device transform if available;
                        // fall back to Shell_TrayWnd's DPI before the window has a PresentationSource.
                        PresentationSource src = selfWindow != null ? PresentationSource.FromVisual(selfWindow) : null;
                        if (src == null || src.CompositionTarget == null)
                        {
                            uint trayDpi = 96;
                            try { trayDpi = GetDpiForWindow(shellTray); } catch { trayDpi = 96; }
                            if (trayDpi > 0) scale = trayDpi / 96.0;
                        }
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
            string exePath = "";
            try { exePath = Assembly.GetExecutingAssembly().Location; } catch { }
            return IsEnabled(exePath);
        }

        public static bool IsEnabled(string expectedExePath)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key != null)
                    {
                        object val = key.GetValue(AppValueName);
                        if (val == null) return false;
                        return MatchesRegisteredCommand(val.ToString(), expectedExePath);
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        internal static bool MatchesRegisteredCommand(string regValue, string expectedExePath)
        {
            if (string.IsNullOrEmpty(regValue)) return false;
            string s = regValue.Trim();
            if (s.Length == 0) return false;

            string registeredPath;
            if (s[0] == '"')
            {
                int close = s.IndexOf('"', 1);
                registeredPath = close > 1 ? s.Substring(1, close - 1) : s.Trim('"');
            }
            else
            {
                int space = s.IndexOf(' ');
                registeredPath = space > 0 ? s.Substring(0, space) : s;
            }

            if (string.IsNullOrEmpty(expectedExePath))
            {
                return registeredPath.Length > 0;
            }

            try
            {
                string normReg = Path.GetFullPath(registeredPath).TrimEnd('\\');
                string normExp = Path.GetFullPath(expectedExePath.Trim().Trim('"')).TrimEnd('\\');
                return string.Equals(normReg, normExp, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return string.Equals(registeredPath, expectedExePath.Trim().Trim('"'), StringComparison.OrdinalIgnoreCase);
            }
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
