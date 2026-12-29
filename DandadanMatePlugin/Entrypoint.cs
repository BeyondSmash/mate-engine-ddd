using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Doorstop
{
    public static class Entrypoint
    {
        public static volatile bool PositioningReady = false;
        public static volatile bool StartupRevealed = false;
        public static volatile bool BootGuardExited = false;
        public static volatile IntPtr BootHiddenHwnd = IntPtr.Zero;
        private static readonly object logLock = new object();
        private static string cachedLogPath;

        private static void SafeLog(string msg)
        {
            try
            {
                lock (logLock)
                {
                    if (string.IsNullOrEmpty(cachedLogPath))
                    {
                        string dir = Path.GetDirectoryName(typeof(Entrypoint).Assembly.Location) ?? ".";
                        cachedLogPath = Path.Combine(dir, "DandadanMatePlugin.log");
                    }
                    File.AppendAllText(cachedLogPath, $"[{DateTime.Now:HH:mm:ss}] {msg}\n");
                }
            }
            catch { }
        }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentProcessId();
        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);
        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")]
        private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")]
        private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);
        [DllImport("user32.dll")]
        private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);
        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        private const int GWL_EXSTYLE = -20;
        private const long WS_EX_LAYERED = 0x00080000L;
        private const uint LWA_ALPHA = 0x00000002;
        private static readonly IntPtr HWND_BOTTOM = new IntPtr(1);
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_ASYNCWINDOWPOS = 0x4000;

        public static void Start()
        {
            try
            {
                PositioningReady = false;
                StartupRevealed = false;
                BootGuardExited = false;
                BootHiddenHwnd = IntPtr.Zero;
                string dir = Path.GetDirectoryName(typeof(Entrypoint).Assembly.Location) ?? ".";
                File.WriteAllText(Path.Combine(dir, "DandadanMatePlugin.log"), $"[{DateTime.Now:HH:mm:ss}] Doorstop.Entrypoint.Start() OK!\n");

                // Immediately guard the native Unity boot window at 1ms cadence so it NEVER flashes even 1 frame
                var guard = new Thread(BootWindowGuardLoop) { IsBackground = true, Priority = ThreadPriority.Highest };
                guard.Start();

                var t = new Thread(WaitAndAttach) { IsBackground = true };
                t.Start();
            }
            catch { }
        }

        private static IntPtr FindOwnUnityWindow(uint myPid)
        {
            IntPtr found = IntPtr.Zero;
            var cls = new StringBuilder(64);
            EnumWindows((hWnd, lParam) =>
            {
                GetWindowThreadProcessId(hWnd, out uint pid);
                if (pid != myPid) return true;
                cls.Clear();
                if (GetClassName(hWnd, cls, cls.Capacity) > 0 && cls.ToString() == "UnityWndClass")
                {
                    found = hWnd;
                    return false;
                }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        private static void BootWindowGuardLoop()
        {
            string dir = Path.GetDirectoryName(typeof(Entrypoint).Assembly.Location) ?? ".";
            string log = Path.Combine(dir, "DandadanMatePlugin.log");
            uint myPid = GetCurrentProcessId();
            var sw = Stopwatch.StartNew();
            IntPtr hwnd = IntPtr.Zero;
            bool loggedFound = false;

            try
            {
                // Stage 1 (!PositioningReady): park window off-screen (-32000,-32000) + LWA_ALPHA=0 + HWND_BOTTOM
                //   so even when UniWinCore toggles GWL_EXSTYLE for transparency, ZERO pixels can flash on any monitor!
                // Stage 2 (PositioningReady && !StartupRevealed): stop overriding X/Y while DandadanController places it,
                //   but keep LWA_ALPHA=0 until StartupRevealed!
                while (!StartupRevealed && sw.ElapsedMilliseconds < 25000)
                {
                    if (hwnd == IntPtr.Zero || !IsWindow(hwnd))
                        hwnd = FindOwnUnityWindow(myPid);

                    if (hwnd != IntPtr.Zero)
                    {
                        BootHiddenHwnd = hwnd;
                        long ex = GetWindowLongPtr64(hwnd, GWL_EXSTYLE).ToInt64();
                        if ((ex & WS_EX_LAYERED) == 0)
                            SetWindowLongPtr64(hwnd, GWL_EXSTYLE, new IntPtr(ex | WS_EX_LAYERED));
                        SetLayeredWindowAttributes(hwnd, 0, 0, LWA_ALPHA);

                        if (!PositioningReady)
                        {
                            // Only move off-screen when actually on-screen (avoids flooding the Win32 message queue!)
                            if (GetWindowRect(hwnd, out RECT wr) && wr.Left > -10000)
                                SetWindowPos(hwnd, HWND_BOTTOM, -32000, -32000, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE);
                        }

                        if (!loggedFound)
                        {
                            loggedFound = true;
                            SafeLog($"BootGuard: parked UnityWndClass off-screen hwnd={hwnd} at +{sw.ElapsedMilliseconds}ms");
                        }
                    }
                    Thread.Sleep(1);
                }

                // Failsafe: if 25s elapsed without StartupRevealed, restore visibility so the app is never stuck invisible
                if (!StartupRevealed && hwnd != IntPtr.Zero && IsWindow(hwnd))
                {
                    SetLayeredWindowAttributes(hwnd, 0, 255, LWA_ALPHA);
                    SetWindowPos(hwnd, IntPtr.Zero, 100, 100, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS);
                    SafeLog($"BootGuard: failsafe timeout at +{sw.ElapsedMilliseconds}ms -> restored");
                }
                else
                {
                    SafeLog($"BootGuard: released cleanly at +{sw.ElapsedMilliseconds}ms");
                }
            }
            catch (Exception ex)
            {
                SafeLog($"BootGuard err: {ex.Message}");
            }
            finally
            {
                BootGuardExited = true;
            }
        }

        private static void WaitAndAttach()
        {
            try
            {
                // Wait until Assembly-CSharp is loaded and Unity has finished ReloadAssembly
                for (int i = 0; i < 150; i++)
                {
                    Thread.Sleep(100);
                    foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        if (asm.GetName().Name == "Assembly-CSharp")
                        {
                            Thread.Sleep(350);
                            SafeLog("Found Assembly-CSharp -> attaching via Canvas.willRenderCanvases");
                            var bt = typeof(Entrypoint).Assembly.GetType("DandadanMatePlugin.DandadanBootstrap");
                            bt?.GetMethod("AttachViaCanvas", BindingFlags.Static | BindingFlags.Public)?.Invoke(null, null);
                            return;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                SafeLog($"WaitAndAttach err: {ex}");
            }
        }
    }
}
