using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Linq;

namespace Gozcu.Scanner
{
    public class WindowInfo
    {
        public IntPtr Handle { get; set; }
        public string Title { get; set; } = string.Empty;
        public int ProcessId { get; set; }
        public string ProcessName { get; set; } = string.Empty;
    }

    public class WindowScanner
    {
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc enumProc, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder strText, int maxCount);

        [DllImport("user32.dll")]
        private static extern int GetWindowTextLength(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        public List<WindowInfo> GetOpenWindows()
        {
            var windows = new List<WindowInfo>();

            EnumWindows((hWnd, lParam) =>
            {
                if (!IsWindowVisible(hWnd))
                    return true;

                int length = GetWindowTextLength(hWnd);
                if (length == 0)
                    return true;

                var builder = new StringBuilder(length + 1);
                GetWindowText(hWnd, builder, builder.Capacity);

                GetWindowThreadProcessId(hWnd, out uint processId);
                string processName = "Bilinmiyor";

                try
                {
                    using var process = Process.GetProcessById((int)processId);
                    processName = process.ProcessName;
                }
                catch
                {
                    // Erişim engelli sistem süreçleri için yoksay
                }

                windows.Add(new WindowInfo
                {
                    Handle = hWnd,
                    Title = builder.ToString(),
                    ProcessId = (int)processId,
                    ProcessName = processName
                });

                return true;
            }, IntPtr.Zero);

            return windows;
        }

        public bool HasVisibleWindow()
        {
            return GetOpenWindows().Count > 0;
        }
        /// <summary>Verilen süreç numarasına ait görünür bir pencere var mı?</summary>
        public bool HasVisibleWindow(int processId)
        {
            return GetOpenWindows().Any(w => w.ProcessId == processId);
        }
        public static bool HasVisibleWindow(IntPtr hWnd)
        {
            return IsWindowVisible(hWnd);
        }
    }
}