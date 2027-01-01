using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LiteWall
{
    /// <summary>
    /// Smart Occlusion & Fullscreen Monitor:
    /// Pauses mpv (0% GPU decode) whenever:
    /// 1) A Direct3D exclusive fullscreen game is active (SHQueryUserNotificationState == 3), OR
    /// 2) A visible foreground window is maximized (IsZoomed) or covers >=95% of the primary working area.
    /// Instantly resumes in <15ms the moment the Desktop is visible again.
    /// </summary>
    internal static class FullscreenMonitor
    {
        private const int QUNS_RUNNING_D3D_FULL_SCREEN = 3;
        private const int DWMWA_CLOAKED = 14;
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left, Top, Right, Bottom;
        }

        [DllImport("shell32.dll")]
        private static extern int SHQueryUserNotificationState(out int pquns);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsZoomed(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);

        public static bool IsFullscreenAppActive(IntPtr ownHwnd)
        {
            // 1. Direct3D exclusive fullscreen (games / video players)
            int state;
            if (SHQueryUserNotificationState(out state) == 0 && state == QUNS_RUNNING_D3D_FULL_SCREEN)
                return true;

            // 2. Smart Desktop Occlusion: maximized or full-screen borderless foreground window
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == ownHwnd || !IsWindowVisible(fg) || IsIconic(fg))
                return false;

            int cloaked;
            if (DwmGetWindowAttribute(fg, DWMWA_CLOAKED, out cloaked, sizeof(int)) == 0 && cloaked != 0)
                return false;

            int exStyle = GetWindowLong(fg, GWL_EXSTYLE);
            if ((exStyle & WS_EX_TOOLWINDOW) != 0)
                return false;

            string cls = Win32DesktopHost.GetWindowClassName(fg);
            if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" ||
                cls == "Shell_SecondaryTrayWnd" || cls == "NotifyIconOverflowWindow" ||
                cls == "Windows.UI.Core.CoreWindow")
                return false;

            RECT r;
            if (!GetWindowRect(fg, out r))
                return false;

            var work = Screen.PrimaryScreen.WorkingArea;
            int w = r.Right - r.Left;
            int h = r.Bottom - r.Top;

            if (IsZoomed(fg) && w >= work.Width - 20 && h >= work.Height - 20)
                return true;

            return w >= work.Width - 8 && h >= work.Height - 8 &&
                   r.Left <= work.Left + 8 && r.Top <= work.Top + 8;
        }
    }
}
