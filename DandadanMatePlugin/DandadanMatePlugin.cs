using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using UniGLTF;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Networking;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.PostProcessing;
using UnityEngine.SceneManagement;
using VRM;

namespace DandadanMatePlugin
{
    public static class DandadanBootstrap
    {
        private static string logPath;

        public static void Log(string msg)
        {
            try
            {
                if (string.IsNullOrEmpty(logPath))
                {
                    string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? ".";
                    logPath = Path.Combine(dir, "DandadanMatePlugin.log");
                }
                File.AppendAllText(logPath, $"[{DateTime.Now:HH:mm:ss}] {msg}\n");
            }
            catch { }
        }

        private static bool attached = false;
        public static void AttachViaCanvas()
        {
            Canvas.willRenderCanvases += OnFirstCanvasRender;
            Log("Subscribed to Canvas.willRenderCanvases!");
        }

        private static void OnFirstCanvasRender()
        {
            Canvas.willRenderCanvases -= OnFirstCanvasRender;
            if (attached) return;
            attached = true;
            try
            {
                if (DandadanController.Instance == null)
                {
                    var go = new GameObject("DandadanMatePluginHost");
                    UnityEngine.Object.DontDestroyOnLoad(go);
                    go.AddComponent<DandadanController>();
                    Log("Spawned DandadanController on main thread!");
                }
            }
            catch (Exception ex)
            {
                Log($"OnFirstCanvasRender error: {ex}");
            }
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            try
            {
                if (DandadanController.Instance == null)
                {
                    var go = new GameObject("DandadanMatePluginHost");
                    UnityEngine.Object.DontDestroyOnLoad(go);
                    go.AddComponent<DandadanController>();
                    Log("Spawned DandadanController on scene load");
                }
            }
            catch (Exception ex)
            {
                Log($"OnSceneLoaded error: {ex}");
            }
        }
    }

    public class DandadanController : MonoBehaviour
    {
        public static DandadanController Instance;

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);
        [DllImport("user32.dll")]
        private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);
        [DllImport("user32.dll")]
        private static extern bool MoveWindow(IntPtr hWnd, int X, int Y, int nWidth, int nHeight, bool bRepaint);
        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private static readonly IntPtr HWND_BOTTOM = new IntPtr(1);
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOACTIVATE = 0x0010;
        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
        [DllImport("user32.dll")]
        private static extern bool IsZoomed(IntPtr hWnd);
        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        private const int SW_SHOWNOACTIVATE = 4;
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder lpClassName, int nMaxCount);
        [DllImport("user32.dll")]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")]
        private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);
        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X, Y; }

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT lpPoint);

        [StructLayout(LayoutKind.Sequential)]
        private struct MARGINS { public int cxLeftWidth, cxRightWidth, cyTopHeight, cyBottomHeight; }

        [DllImport("dwmapi.dll")]
        private static extern int DwmExtendFrameIntoClientArea(IntPtr hWnd, ref MARGINS pMarInset);

        [DllImport("dwmapi.dll")]
        private static extern int DwmIsCompositionEnabled(out bool pfEnabled);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")]
        private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);
        [DllImport("user32.dll")]
        private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);
        private const int GWL_EXSTYLE = -20;
        private const long WS_EX_LAYERED = 0x00080000L;
        private const long WS_EX_TRANSPARENT = 0x00000020L;
        private const uint LWA_ALPHA = 0x00000002;
        private const int VK_MBUTTON = 0x04;

        private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, ref RECT lprcMonitor, IntPtr dwData);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        private const int VK_SHIFT = 0x10;
        private const int VK_CONTROL = 0x11;
        private const int VK_MENU = 0x12; // Alt
        private const int VK_ESCAPE = 0x1B;
        private const int VK_M = 0x4D;
        private const int VK_V = 0x56;
        private const int VK_N = 0x4E;
        private const int VK_R = 0x52;
        private const int VK_F = 0x46;
        private const int VK_A = 0x41;

        private sealed class HotkeyBinding
        {
            public readonly string Id;
            public readonly string Label;
            public bool Ctrl;
            public bool Alt;
            public bool Shift;
            public int Vk;
            public readonly bool DefaultCtrl;
            public readonly bool DefaultAlt;
            public readonly bool DefaultShift;
            public readonly int DefaultVk;
            public bool PrevDown;

            public HotkeyBinding(string id, string label, bool ctrl, bool alt, bool shift, int vk)
            {
                Id = id;
                Label = label;
                Ctrl = DefaultCtrl = ctrl;
                Alt = DefaultAlt = alt;
                Shift = DefaultShift = shift;
                Vk = DefaultVk = vk;
            }

            public void ResetToDefault()
            {
                Ctrl = DefaultCtrl;
                Alt = DefaultAlt;
                Shift = DefaultShift;
                Vk = DefaultVk;
            }

            public void Clear()
            {
                Ctrl = false;
                Alt = false;
                Shift = false;
                Vk = 0;
            }

            public bool IsDefault => Ctrl == DefaultCtrl && Alt == DefaultAlt && Shift == DefaultShift && Vk == DefaultVk;

            public string Format()
            {
                if (Vk == 0) return "Unbound";
                var parts = new List<string>(4);
                if (Ctrl) parts.Add("Ctrl");
                if (Alt) parts.Add("Alt");
                if (Shift) parts.Add("Shift");
                parts.Add(VkToName(Vk));
                return string.Join("+", parts.ToArray());
            }

            public string FormatParen() => Vk == 0 ? "" : $" ({Format()})";

            public bool IsPressedNow()
            {
                if (Vk == 0) return false;
                bool ctrl = IsKeyDown(VK_CONTROL);
                bool alt = IsKeyDown(VK_MENU);
                bool shift = IsKeyDown(VK_SHIFT);
                return ctrl == Ctrl && alt == Alt && shift == Shift && IsKeyDown(Vk);
            }

            public void Parse(string spec)
            {
                if (string.IsNullOrWhiteSpace(spec)) { Clear(); return; }
                string trimmed = spec.Trim();
                if (trimmed.Equals("Unbound", StringComparison.OrdinalIgnoreCase) ||
                    trimmed.Equals("None", StringComparison.OrdinalIgnoreCase))
                {
                    Clear();
                    return;
                }
                bool c = false, a = false, s = false;
                int key = 0;
                foreach (string raw in trimmed.Split('+'))
                {
                    string tok = raw.Trim();
                    if (tok.Length == 0) continue;
                    if (tok.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) || tok.Equals("Control", StringComparison.OrdinalIgnoreCase)) c = true;
                    else if (tok.Equals("Alt", StringComparison.OrdinalIgnoreCase)) a = true;
                    else if (tok.Equals("Shift", StringComparison.OrdinalIgnoreCase)) s = true;
                    else
                    {
                        int parsed = NameToVk(tok);
                        if (parsed != 0) key = parsed;
                    }
                }
                if (key != 0)
                {
                    Ctrl = c;
                    Alt = a;
                    Shift = s;
                    Vk = key;
                }
            }
        }

        private readonly HotkeyBinding hkMenu = new HotkeyBinding("Menu", "Toggle Controls Panel", true, true, false, VK_M);
        private readonly HotkeyBinding hkHide = new HotkeyBinding("Hide", "Hide / Show Avatar", true, true, false, VK_V);
        private readonly HotkeyBinding hkFreeze = new HotkeyBinding("Freeze", "Freeze / Unfreeze Frame", true, true, false, VK_F);
        private readonly HotkeyBinding hkCycleAnim = new HotkeyBinding("CycleAnim", "Cycle Next Animation", true, true, false, VK_A);
        private readonly HotkeyBinding hkNextMon = new HotkeyBinding("NextMon", "Move to Next Monitor", true, true, false, VK_N);
        private readonly HotkeyBinding hkRestart = new HotkeyBinding("Restart", "Restart MateEngine", true, true, false, VK_R);
        private HotkeyBinding[] _allHotkeys = null;
        private HotkeyBinding[] GetAllHotkeys() => _allHotkeys ?? (_allHotkeys = new[] { hkMenu, hkHide, hkFreeze, hkCycleAnim, hkNextMon, hkRestart });

        private HotkeyBinding capturingHotkey = null;
        private readonly HashSet<int> captureHeldAtStart = new HashSet<int>();
        private string captureNotice = "";
        private long hotkeySuppressUntilTicks = 0;

        private static readonly int[] BindableVks = new int[]
        {
            // A-Z
            0x41,0x42,0x43,0x44,0x45,0x46,0x47,0x48,0x49,0x4A,0x4B,0x4C,0x4D,
            0x4E,0x4F,0x50,0x51,0x52,0x53,0x54,0x55,0x56,0x57,0x58,0x59,0x5A,
            // 0-9
            0x30,0x31,0x32,0x33,0x34,0x35,0x36,0x37,0x38,0x39,
            // F1-F12
            0x70,0x71,0x72,0x73,0x74,0x75,0x76,0x77,0x78,0x79,0x7A,0x7B,
            // Numpad 0-9 & operators
            0x60,0x61,0x62,0x63,0x64,0x65,0x66,0x67,0x68,0x69,0x6A,0x6B,0x6D,0x6E,0x6F,
            // Navigation & special keys
            0x20,0x09,0x08,0x13,0x21,0x22,0x23,0x24,0x25,0x26,0x27,0x28,0x2D,0x2E,
            // OEM punctuation
            0xBA,0xBB,0xBC,0xBD,0xBE,0xBF,0xC0,0xDB,0xDC,0xDD,0xDE
        };

        private static bool IsStandaloneSafeVk(int vk)
        {
            // F1-F12, Pause, Insert, Home, PgUp, PgDn, End, Delete can be bound without a modifier
            if (vk >= 0x70 && vk <= 0x7B) return true;
            return vk == 0x13 || vk == 0x2D || vk == 0x24 || vk == 0x23 || vk == 0x21 || vk == 0x22;
        }

        private static string VkToName(int vk)
        {
            if (vk >= 0x41 && vk <= 0x5A) return ((char)vk).ToString();
            if (vk >= 0x30 && vk <= 0x39) return ((char)vk).ToString();
            if (vk >= 0x70 && vk <= 0x7B) return "F" + (vk - 0x6F);
            if (vk >= 0x60 && vk <= 0x69) return "Num" + (vk - 0x60);
            switch (vk)
            {
                case 0x20: return "Space";
                case 0x09: return "Tab";
                case 0x08: return "Backspace";
                case 0x13: return "Pause";
                case 0x21: return "PgUp";
                case 0x22: return "PgDn";
                case 0x23: return "End";
                case 0x24: return "Home";
                case 0x25: return "Left";
                case 0x26: return "Up";
                case 0x27: return "Right";
                case 0x28: return "Down";
                case 0x2D: return "Insert";
                case 0x2E: return "Delete";
                case 0x6A: return "Num*";
                case 0x6B: return "Num+";
                case 0x6D: return "Num-";
                case 0x6E: return "Num.";
                case 0x6F: return "Num/";
                case 0xBA: return ";";
                case 0xBB: return "=";
                case 0xBC: return ",";
                case 0xBD: return "-";
                case 0xBE: return ".";
                case 0xBF: return "/";
                case 0xC0: return "`";
                case 0xDB: return "[";
                case 0xDC: return "\\";
                case 0xDD: return "]";
                case 0xDE: return "'";
                default: return $"0x{vk:X2}";
            }
        }

        private static int NameToVk(string name)
        {
            if (string.IsNullOrEmpty(name)) return 0;
            if (name.Length == 1)
            {
                char ch = char.ToUpperInvariant(name[0]);
                if (ch >= 'A' && ch <= 'Z') return (int)ch;
                if (ch >= '0' && ch <= '9') return (int)ch;
                switch (ch)
                {
                    case ';': return 0xBA;
                    case '=': return 0xBB;
                    case ',': return 0xBC;
                    case '-': return 0xBD;
                    case '.': return 0xBE;
                    case '/': return 0xBF;
                    case '`': return 0xC0;
                    case '[': return 0xDB;
                    case '\\': return 0xDC;
                    case ']': return 0xDD;
                    case '\'': return 0xDE;
                }
            }
            if ((name[0] == 'F' || name[0] == 'f') && int.TryParse(name.Substring(1), out int fNum) && fNum >= 1 && fNum <= 12)
                return 0x6F + fNum;
            if (name.StartsWith("Num", StringComparison.OrdinalIgnoreCase) && name.Length == 4)
            {
                char nch = name[3];
                if (nch >= '0' && nch <= '9') return 0x60 + (nch - '0');
                if (nch == '*') return 0x6A;
                if (nch == '+') return 0x6B;
                if (nch == '-') return 0x6D;
                if (nch == '.') return 0x6E;
                if (nch == '/') return 0x6F;
            }
            if (name.StartsWith("0x", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(name.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int hexVk))
                return hexVk;
            switch (name.ToLowerInvariant())
            {
                case "space": return 0x20;
                case "tab": return 0x09;
                case "backspace": return 0x08;
                case "pause": return 0x13;
                case "pgup": case "pageup": return 0x21;
                case "pgdn": case "pagedown": return 0x22;
                case "end": return 0x23;
                case "home": return 0x24;
                case "left": return 0x25;
                case "up": return 0x26;
                case "right": return 0x27;
                case "down": return 0x28;
                case "ins": case "insert": return 0x2D;
                case "del": case "delete": return 0x2E;
                default: return 0;
            }
        }

        private void BeginHotkeyCapture(HotkeyBinding target)
        {
            if (capturingHotkey == target)
            {
                capturingHotkey = null;
                captureNotice = "";
                statusMessage = "Hotkey rebind cancelled";
                return;
            }
            capturingHotkey = target;
            captureNotice = "";
            captureHeldAtStart.Clear();
            foreach (int vk in BindableVks)
            {
                if (IsKeyDown(vk)) captureHeldAtStart.Add(vk);
            }
            if (IsKeyDown(VK_ESCAPE)) captureHeldAtStart.Add(VK_ESCAPE);
            statusMessage = $"Press new shortcut for '{target.Label}' (Esc to cancel)...";
        }

        private void PollHotkeyCapture()
        {
            if (capturingHotkey == null) return;
            if (!showWindow || activeTab != 3)
            {
                capturingHotkey = null;
                captureNotice = "";
                return;
            }

            // Clear any keys from captureHeldAtStart once released
            if (captureHeldAtStart.Count > 0)
            {
                var toRemove = new List<int>();
                foreach (int vk in captureHeldAtStart)
                    if (!IsKeyDown(vk)) toRemove.Add(vk);
                foreach (int vk in toRemove) captureHeldAtStart.Remove(vk);
            }

            if (IsKeyDown(VK_ESCAPE) && !captureHeldAtStart.Contains(VK_ESCAPE))
            {
                capturingHotkey = null;
                captureNotice = "";
                hotkeySuppressUntilTicks = DateTime.UtcNow.Ticks + TimeSpan.FromMilliseconds(250).Ticks;
                statusMessage = "Hotkey rebind cancelled";
                return;
            }

            foreach (int vk in BindableVks)
            {
                if (!IsKeyDown(vk) || captureHeldAtStart.Contains(vk)) continue;

                bool ctrl = IsKeyDown(VK_CONTROL);
                bool alt = IsKeyDown(VK_MENU);
                bool shift = IsKeyDown(VK_SHIFT);
                if (!ctrl && !alt && !shift && !IsStandaloneSafeVk(vk))
                {
                    captureNotice = $"Hold Ctrl, Alt, or Shift with '{VkToName(vk)}' (or use F1-F12 / Insert / Home / End)";
                    captureHeldAtStart.Add(vk);
                    return;
                }

                // Clear duplicate binding if another action used this exact combo
                string clearedOther = null;
                foreach (var other in GetAllHotkeys())
                {
                    if (other != capturingHotkey && other.Vk == vk && other.Ctrl == ctrl && other.Alt == alt && other.Shift == shift)
                    {
                        other.Clear();
                        clearedOther = other.Label;
                    }
                }

                capturingHotkey.Ctrl = ctrl;
                capturingHotkey.Alt = alt;
                capturingHotkey.Shift = shift;
                capturingHotkey.Vk = vk;
                capturingHotkey.PrevDown = true;
                string boundText = capturingHotkey.Format();
                string boundLabel = capturingHotkey.Label;
                capturingHotkey = null;
                captureNotice = "";
                hotkeySuppressUntilTicks = DateTime.UtcNow.Ticks + TimeSpan.FromMilliseconds(350).Ticks;
                SaveConfig();
                statusMessage = clearedOther != null
                    ? $"Bound '{boundLabel}' -> {boundText} (unbound duplicate from '{clearedOther}')"
                    : $"Bound '{boundLabel}' -> {boundText}";
                return;
            }
        }
        private bool avatarFrozen = false;
        private float blinkHoldTimer = 0f;
        private bool blinkSuppressUntilReset = false;
        private float cfgBlinkMaxHold = 0.045f; // ~45ms crisp anime blink hold, counted from when the eyes visibly close
        private float occluderScanTimer = 0f;
        private readonly List<Renderer> cachedOccluderRenderers = new List<Renderer>();
        private GameObject taskbarDepthQuad = null;
        private Material taskbarDepthMat = null;
        private Dictionary<string, float> cfgPerSitDepthZ = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, float> cfgPerSitDepthYaw = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private bool cfgEnable3DTaskbarDepth = true;
        private int currentMonitorIndex = 0;

        // Settings
        private string cfgPath;
        private bool cfgDisableShadows = true;
        private bool cfgAutoHusbando = true;
        private bool cfgEnableColorGrading = true;
        private float cfgExposure = 0.066f;
        private float cfgGamma = -0.055f;
        private float cfgContrast = 10.989f;
        private float cfgSaturation = 9.89f;
        private float cfgVibrance = -50.549f;
        private float cfgTemperature = 0f;
        private float cfgTint = 0f;
        private float cfgLightMultiplier = 1f;
        private bool cfgRandomCompassAnims = true;
        private float cfgRandomAnimInterval = 300f;
        private bool cfgPlayVoiceWithAnim = true;
        private string cfgCompassRoot = @"C:\Users\Beyon\OneDrive\Documents\DDD_CompassGame";
        private bool cfgAntiCheatGuard = true;
        private bool cfgAutoHideDuringGames = true;
        private bool cfgAutoHideOnFullscreen = true;
        private bool hiddenByFullscreen = false;
        private float fullscreenCheckTimer = 0f;
        private string cfgExtraGameProcesses = "";

        // Rim Light settings (VRM MToon shader)
        private bool cfgEnableRimLight = true;
        private float cfgRimIntensity = 0.404f;
        private float cfgRimReach = 0.11f;
        private float cfgRimSharpness = 9.22f;
        // Dynamic Ambient Occlusion (PostProcessing SAO — works with Ultra MSAA!)
        private bool cfgEnableBakedAO = true;
        private float cfgBakedAOStrength = 0.106f;
        private readonly Dictionary<Texture2D, Color32[]> origBakedBaseTextures = new Dictionary<Texture2D, Color32[]>();
        private readonly Dictionary<Texture2D, Texture2D> compositeAOTextures = new Dictionary<Texture2D, Texture2D>();
        private readonly Dictionary<string, byte[]> cachedAOMapBytes = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        private string lastAppliedAOModelKey = "";
        private int lastAppliedAOAvatarId = 0;

        private bool cfgEnableDynamicAO = true;
        private int cfgAOMode = 1; // 1 = SAO (MSAA-compatible, default!), 0 = MSVO (non-MSAA only)
        private float cfgAOIntensity = 1.8f;
        private float cfgAOThickness = 2.0f;
        private float cfgAORadius = 0.45f;
        private float cfgAODirectLight = 0.35f;
        private float cfgAOR = 0.14f;
        private float cfgAOG = 0.10f;
        private float cfgAOB = 0.18f;
        private float cfgRimLightMix = 0.5f;
        private float cfgRimR = 0.654f;
        private float cfgRimG = 0.874f;
        private float cfgRimB = 1.0f;
        private float cfgModelOpacity = 1.0f;
        private bool cfgHoverGhostOutline = false;
        private float cfgHoverGhostStroke = 0.22f;
        private bool cfgBlackOutline = true;
        private float cfgBlackOutlineWidth = 0.204f;
        private bool cfgShowDevControls = false;
        private const string PluginVersion = "v1.0.0";
        private bool cfgClickPassthrough = false;
        private bool hoverGhostActive = false;
        private bool isHoveringAvatarNow = false;
        private bool prevMButtonDown = false;
        private bool appliedPassthroughExStyle = false;
        private object cachedUwc = null;
        private PropertyInfo uwcIsClickThroughProp = null;
        private FieldInfo uwcIsHitTestField = null;
        private FieldInfo uwcOnObjectField = null;
        private FieldInfo uwcOpacityThresholdField = null;
        private float uwcOrigOpacityThreshold = 0.1f;
        private bool uwcSavedOrigThreshold = false;
        private bool uwcOverrideActive = false;
        private float passthroughToastTimer = 0f;
        private string passthroughToastText = "";
        private readonly Dictionary<Renderer, Material[]> savedGhostOrigMats = new Dictionary<Renderer, Material[]>();
        private readonly List<Renderer> hiddenGhostBlinkRenderers = new List<Renderer>();
        private readonly List<GameObject> ghostOutlineClones = new List<GameObject>();
        private int ghostCloneAvatarId = 0;
        private Material ghostDepthOnlyMat;
        private Material ghostWhiteOutlineMat;
        private readonly List<GameObject> blackOutlineClones = new List<GameObject>();
        private readonly List<Mesh> blackOutlineMeshes = new List<Mesh>();
        private MenuActions _cachedMenuActions = null;
        private bool _catIsDragging = false;
        private bool _wasCatDragging = false;
        private int _catGrabVariant = 1; // Cycles 0 = Eye 3 (> <) Blender scruff-grab loop, 1 = Eye 7 furious fight
        private const float DefaultCatGrabX = 7.088f, DefaultCatGrabY = -25.512f, DefaultCatGrabZ = 11.339f;
        private const float DefaultCatGrab1X = 19.843f, DefaultCatGrab1Y = -17.008f, DefaultCatGrab1Z = 7.087f;
        private float cfgCatGrabRotX = DefaultCatGrabX, cfgCatGrabRotY = DefaultCatGrabY, cfgCatGrabRotZ = DefaultCatGrabZ;
        private float cfgCatGrab1RotX = DefaultCatGrab1X, cfgCatGrab1RotY = DefaultCatGrab1Y, cfgCatGrab1RotZ = DefaultCatGrab1Z;
        private static readonly Vector3 CatBindHips = new Vector3(0f, .092796f, -.067563f);
        private bool _catPreviewGrab = false;
        private bool _wasCatSitting = false;
        private int _catSitVariant = 2; // Cycles 0 = Crossed-legs lean-back, 1 = Laying down, 2 = 3/4 upright sit
        private GameObject _catCoinRestAv = null;
        private Vector3 _catCoinRestPos = Vector3.zero;
        private bool _catCoinRestPosValid = false;
        private float cfgCoatLapLift = 1.068f;
        private float cfgMinAvatarScale = 0.272f;
        private float cfgMaxAvatarScale = 1.618f;
        private int cfgOpacityMode = 2; // 0=Flattened 2D (DWM), 1=3D Depth-Sorted, 2=3D Soft Blend
        private Vector2 visualsScroll = Vector2.zero;
        private Vector2 modelsScroll = Vector2.zero;
        private struct OrigMatAlpha
        {
            public float ColorA;
            public float BaseColorA;
            public float ShadeA;
            public int RenderQueue;
            public float BlendMode;
            public float AlphaMode;
            public float SrcBlend;
            public float DstBlend;
            public float ZWrite;
            public bool HasBlendMode;
            public bool HasAlphaMode;
            public bool WasAlphaBlend;
            public bool WasAlphaTest;
            public bool WasMToonTrans;
        }
        private bool loggedShaderDiag = false;
        private Dictionary<Material, OrigMatAlpha> origMatAlphas = new Dictionary<Material, OrigMatAlpha>();
        // Audio settings
        private bool cfgMuteStartupSound = false;
        private bool cfgDisableStartupPitchVar = true;
        private string cfgCustomStartupAudio = "";
        private string cfgStartupAudioMomo = @"C:\Users\Beyon\OneDrive\Documents\DDD_CompassGame\dandadan_audio\vo_hero_dm00_home_start01.wav";
        private string cfgStartupAudioOkarun = @"C:\Users\Beyon\OneDrive\Documents\DDD_CompassGame\dandadan_audio\vo_hero_do00_home_start01.wav";
        private string cfgStartupAudioTurbo = @"C:\Users\Beyon\OneDrive\Documents\DDD_CompassGame\dandadan_audio\vo_hero_do00_game_start02.wav";
        private string cfgStartupAudioCat = "";
        private float cfgStartupVolume = 0.366f;
        private bool cfgMuteModels = false;
        private float cfgModelVolume = 0.32f;
        private bool cfgEnableGlobalHotkeys = true;
        private float cfgSitYOffset = 0f;
        private float cfgRefTaskbarWorldY = float.NaN;
        private bool cfgHasSavedSitYOffset = false;
        private Dictionary<string, float> cfgPerSitYOffsets = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, float> cfgResSitBias = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private float cfgWinSitBias = 0f; // saved as WinSitLift: the old WinSitBias (-0.053) made every pose float above app windows
        private bool lastOnAppWin = false;
        private bool cfgFallOnWindowMax = true;
        private IntPtr trackedSitAppHwnd = IntPtr.Zero;
        private bool fallAnimRunning = false;
        private Dictionary<string, float> cfgPerSitSpine = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, float> cfgPerSitLLeg = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, float> cfgPerSitRLeg = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, float> cfgPerSitLArm = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, float> cfgPerSitRArm = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, bool> cfgPerSitClip = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, bool> cfgPerSitLockHead = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, bool> cfgPerSitLockLFoot = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, bool> cfgPerSitLockRFoot = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        private string lockedLFootPoseKey = "";
        private Quaternion lockedLLowerLegRot = Quaternion.identity;
        private Quaternion lockedLFootRot = Quaternion.identity;
        private string lockedRFootPoseKey = "";
        private Quaternion lockedRLowerLegRot = Quaternion.identity;
        private Quaternion lockedRFootRot = Quaternion.identity;
        private Dictionary<string, float> cfgModelHeadMaxRot = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, float> cfgModelSpineMaxRot = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, float> cfgModelHeadPitch = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, float> cfgModelHeadYaw = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, float> cfgModelHeadRoll = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, float> cfgModelBodyPitch = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private bool cfgDisableCursorHeadTracking = false;
        private float savedHeadBlendBeforeDisable = 0.7f;
        private bool cfgDisableCursorSpineTracking = false;
        private float savedSpineBlendBeforeDisable = 0.5f;
        private bool cfgDisableGroinCover = true;
        private readonly Dictionary<object, float> savedIntimeHoverRadii = new Dictionary<object, float>();
        private readonly Dictionary<object, Transform> savedIntimeBones = new Dictionary<object, Transform>();
        private bool loggedGroinRegions = false;
        private float groinCoverCheckTimer = 0f;
        private bool cfgClipBehindTaskbar = true;
        private HashSet<string> cfgExcludedAnims = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private HashSet<string> cfgExcludedAnimsMale = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private HashSet<string> ActiveExcludedAnims => IsCurrentAvatarMale() ? cfgExcludedAnimsMale : cfgExcludedAnims;
        private string lastSitClipKey = "";
        private string activeSitClipKey = "";
        private bool hasPrevWinPos = false;
        private int prevWinLeft = 0;
        private int prevWinTop = 0;
        private bool cfgSnapToTaskbarTop = false;
        private float cfgStandYOffset = 0f;
        private float cfgFootPitch = 0f;
        private bool cfgAutoFootFloorIK = true;
        private bool cfgShowIKDebugLines = false;
        private Dictionary<string, float> cfgModelStandArmSpread = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private bool prevSnapApplied = false;
        private float snapAppliedDeltaY = 0f;
        private float origUnsnappedY = float.NaN;
        private float origCamPosY = float.NaN;
        private float origCamFov = float.NaN;
        private int origScreenHeight = 0;
        private bool expandedWindowHeight = false;
        private bool loggedSnapDiag = false;
        private float origStartupVol = -1f;
        private float origStartupPitchMin = -1f;
        private float origStartupPitchMax = -1f;
        private List<AudioClip> origStartupClips = null;
        private AudioClip loadedCustomStartupClip = null;
        private string loadedCustomStartupPath = "";

        // Runtime state
        private bool showWindow = false;
        private bool avatarHidden = false;
        private Rect windowRect = new Rect(40, 40, 500, 680);
        private Vector2 animScroll = Vector2.zero;
        private int activeTab = 0; // 0=Visuals, 1=Audio, 2=Anims, 3=Hotkeys
        private float liveSitYOffset = 0f;
        private string lastActiveModelKey = "";
        private int lastAvatarInstanceId = 0;
        private float lastAppliedSitScale = -1f;
        private float postAvatarSwapReapplyTimer = 0f;
        private float postAvatarSwapReapplyTimer2 = 0f;
        private bool sitOffsetInitialized = false;
        private bool wasBlockingDrag = false;
        private List<Behaviour> pausedDragBehaviours = new List<Behaviour>();
        private Vector3 lockedAvatarPos;
        private Vector3 lockedAvatarScale;
        private bool avatarPosLocked = false;
        private float antiCheatCheckTimer = 0f;
        private bool antiCheatPausedSitting = false;
        private bool antiCheatHidAvatar = false;
        private string activeDetectedGame = "";
        private GameObject lastTrackedAvatar = null;
        private bool trayHooked = false;

        private Dictionary<Light, float> originalLightIntensity = new Dictionary<Light, float>();
        private PostProcessVolume customPPVolume;
        private ColorGrading customColorGrading;
        private PostProcessVolume customAOVolume;
        private AmbientOcclusion customAO;
        private Texture2D opaqueBgTex;
        private Texture2D headerBgTex;
        private Texture2D borderStrokeTex;
        private Texture2D dividerTex;
        private Texture2D speechBubbleTex;
        private Texture2D speechBubbleTailTex;
        private bool startupRevealed = false;
        private Texture2D glassesMatCapTex;
        private Dictionary<string, string> sliderTextBufs = new Dictionary<string, string>();

        // #COMPASS Animations & Tandem
        private List<CompassPoseClip> momoCompassPoses = new List<CompassPoseClip>();
        private List<CompassPoseClip> okarunCompassPoses = new List<CompassPoseClip>();
        private List<CompassPoseClip> okarunTurboCompassPoses = new List<CompassPoseClip>();
        private CompassPoseRunner mainCompassRunner = new CompassPoseRunner();
        private CompassPoseRunner tandemCompassRunner = new CompassPoseRunner();
        private bool compassAnimCharOkarun = false;
        private PlayableGraph mainGraph;
        private bool mainGraphActive = false;
        private bool lyingPoseOnWindow = false;
        private float mainClipRemaining = 0f;
        private bool manualAnimHold = true;
        private string manualAnimClipName = "";
        private int animFilterTab = 4; // 0=Sit, 1=Idle, 2=Dance, 3=All, 4=#COMPASS
        private List<AnimationClip> cachedMateClips = new List<AnimationClip>();
        private RuntimeAnimatorController cachedMateCtrl = null;

        private RuntimeGltfInstance tandemInstance;
        private PlayableGraph tandemGraph;
        private bool tandemGraphActive = false;
        private bool keepTandemVisible = false;
        private bool tandemUseTurbo = false;
        private float tandemOffsetX = 0.72f;
        private AudioSource voiceSource;
        private Dictionary<string, string> voiceTranscripts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, string> voiceTranscriptsJP = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private List<int> activeDialogueMouthRows = new List<int>();
        private float voicePlayStartTime = 0f;
        private float voicePlayDuration = 1.5f;
        private int activeDialogueEyeRow = 0;
        private int activeDialogueClosedMouthRow = 0;
        private int manualEyeRow = -1;   // -1 = Auto (dialogue/blink), 0..15 = manual override
        private int manualMouthRow = -1; // -1 = Auto (dialogue visemes), 0..14 = manual override
        private bool cfgShowBigHands = false;
        private bool cfgAutoBigHands = true;
        private float cfgBigHandSize = 1f;     // overall size
        private float cfgBigHandFill = 0.428f;  // see-through centre opacity
        private float cfgBigHandGlow = 0.799f;   // halo strength
        private float cfgBigHandRim = 0.661f;   // inner Fresnel rim intensity
        private float cfgBigHandReach = 0.30f; // how far the giant arm keeps going along her own forearm before it bends
        private float cfgBigHandWrap = 1f;     // how loosely the giant arm wraps around her own arm
        private float cfgBigHandFollow = 0.6f; // how much the giant hand itself goes where a raised arm points
        private PsychicHand leftBigHand;
        private PsychicHand rightBigHand;
        private int cfgBigHandPoseMode = 0; // 0=Auto Cycle, 1=Guard Arch, 2=Psychic Grab, 3=Palm Blast, 4=Victory Spread
        private bool bigHandLoadFailed = false;
        private float bigHandShowLerp = 0f;
        private bool reaction05SawHeart = false;
        private float reaction05HeartGrace = 0f;
        private string lastPsychicAnimTag = "";
        private bool cfgShowSpeechBubble = true;
        private float cfgBubbleYOffset = 8f;
        private float cfgBubbleFontSize = 15f;
        private bool cfgBubbleBold = true;
        private float cfgBubbleShadowIntensity = 0.75f;
        private float cfgBubbleShadowFalloff = 2.0f;
        private Vector2 audioScroll = Vector2.zero;
        private string activeSpeechText = "";
        private float speechBubbleTimer = 0f;
        private BlendShapePreset activeVoiceMood = BlendShapePreset.Neutral;
        private bool voiceExprActive = false;

        // Session persistence (resolution/aspect-independent anchor, scale, active/locked anim)
        private bool cfgHasSavedWinPos = false;
        private int cfgSavedWinX = 0;
        private int cfgSavedWinY = 0;
        private bool cfgHasSavedAnchor = false;
        private float cfgSavedAnchorX = 0.85f;      // 0..1 across monitor work area width
        private float cfgSavedAnchorBottom = 0.0f;  // 0..1 fraction from bottom of work area (0 = taskbar)
        private int cfgSavedMonIndex = 0;
        private string lastMonitorResKey = "";
        private float resCheckTimer = 0f;
        private bool cfgHasSavedScale = false;
        private float cfgSavedScale = 1.0f;
        private string cfgLastAnimName = "";
        private bool cfgLastAnimIsCompass = true;
        private bool cfgLastAnimOkarun = false;
        private bool cfgLastAnimHold = true;
        private bool cfgSavedWasSitting = false;
        private string cfgSavedSitClipName = "";
        private float sessionSaveTimer = 0f;
        private bool sessionRestored = false;

        // Auto-Play Scheduler: 0=Off, 1=Pool (Idle <-> Unique), 2=Single Anim Lock
        private int cfgAutoAnimMode = 0;
        private float cfgNonIdleFreq = 0.50f; // 0=rare (180s idle), 0.5=balanced (~35s), 1.0=frequent (3s)
        private string cfgLockedAnimName = "";
        private bool cfgLockedAnimIsCompass = true;
        private bool cfgLockedAnimOkarun = false;
        private string lastPoolAnimName = "";
        private float poolIdleTimer = 0f;

        private string statusMessage = "Ready";

        private static readonly string[] MaleKeywords = { "okarun", "turbogranny", "bugdoll", "bd00", "evileye", "cm00", "at00", "jiji", "male" };
        private static readonly HashSet<string> DefaultAntiCheatAndGames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "vgc", "VALORANT-Win64-Shipping", "EasyAntiCheat", "EasyAntiCheat_EOS",
            "BEService", "BEDaisy", "EAAntiCheat.GameService", "FaceitService",
            "FortniteClient-Win64-Shipping", "cs2", "r5apex", "Overwatch",
            "League of Legends", "RainbowSix", "TslGame", "helldivers2",
            "Marvel-Win64-Shipping", "ELDENRING", "cod", "ModernWarfare",
        };

        private uint _lastDwmPid = 0;
        private bool _wasDwmEnabled = true;
        private float _nextDwmCheckTime = 0f;
        private bool _dwmRecoveryRunning = false;

        private static uint QueryDwmPid()
        {
            try
            {
                IntPtr h = FindWindow("Dwm", null);
                if (h != IntPtr.Zero)
                {
                    GetWindowThreadProcessId(h, out uint pid);
                    return pid;
                }
            }
            catch { }
            return 0;
        }

        private void CheckDwmTransparencyHealth()
        {
            if (!startupRevealed || _dwmRecoveryRunning) return;
            float dt = Time.unscaledDeltaTime;
            float now = Time.unscaledTime;
            bool stalled = dt > 1.5f;
            if (!stalled && now < _nextDwmCheckTime) return;
            _nextDwmCheckTime = now + 4.0f;

            string reason = null;
            try
            {
                bool dwmOn = true;
                if (DwmIsCompositionEnabled(out bool en) == 0) dwmOn = en;
                if (dwmOn && !_wasDwmEnabled) reason = "DWM composition re-enabled";
                _wasDwmEnabled = dwmOn;

                uint pid = QueryDwmPid();
                if (pid != 0)
                {
                    if (_lastDwmPid != 0 && pid != _lastDwmPid)
                        reason = $"DWM restarted (pid {_lastDwmPid} -> {pid})";
                    _lastDwmPid = pid;
                }
                if (reason == null && stalled && !IsUniWindowTransparent())
                    reason = $"post-stall transparency loss (dt={dt:F2}s)";
            }
            catch { }

            if (reason != null)
                StartCoroutine(RecoverDwmTransparencyCo(reason));
        }

        private IEnumerator RecoverDwmTransparencyCo(string reason)
        {
            _dwmRecoveryRunning = true;
            DandadanBootstrap.Log($"DwmTransparencyRecovery: triggered ({reason})");
            try
            {
                ApplyDwmGlassAndCameraClear();
                var uwc = GetUniWindowController();
                PropertyInfo prop = uwc != null ? uwc.GetType().GetProperty("isTransparent", BindingFlags.Public | BindingFlags.Instance) : null;
                if (prop != null && prop.CanWrite)
                {
                    try { prop.SetValue(uwc, false, null); } catch { }
                    yield return null;
                    try { prop.SetValue(uwc, true, null); } catch { }
                }
                ApplyDwmGlassAndCameraClear();
                yield return new WaitForSecondsRealtime(0.6f);
                ApplyDwmGlassAndCameraClear();
                DandadanBootstrap.Log($"DwmTransparencyRecovery: complete (isTransparent={IsUniWindowTransparent()})");
            }
            finally
            {
                _dwmRecoveryRunning = false;
            }
        }

        private void ApplyDwmGlassAndCameraClear()
        {
            try
            {
                IntPtr hwnd = GetUnityHwnd();
                if (hwnd != IntPtr.Zero)
                {
                    var m = new MARGINS { cxLeftWidth = -1, cxRightWidth = -1, cyTopHeight = -1, cyBottomHeight = -1 };
                    DwmExtendFrameIntoClientArea(hwnd, ref m);
                }
                var cam = Camera.main;
                if (cam != null)
                {
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                }
            }
            catch { }
        }

        private void Awake()
        {
            Instance = this;
            _lastDwmPid = QueryDwmPid();
            Camera.onPreCull += ApplyCatFaceBeforeRender;
            cfgPath = Path.Combine(Application.persistentDataPath, "DandadanMatePlugin.ini");
            LoadConfig();

            voiceSource = gameObject.AddComponent<AudioSource>();
            voiceSource.playOnAwake = false;
            voiceSource.spatialBlend = 0f;

            // Apply startup audio overrides immediately before PlayStartupDelayed fires
            LoadVoiceTranscripts();
            ApplyAudioSettings();
            StartCoroutine(InitialSetupCo());
        }

        private IEnumerator InitialSetupCo()
        {
            yield return new WaitForSeconds(1.5f);
            HookSystemTray();
            ApplyShadowSettings();
            ApplyColorCorrection();
            ApplyRimLight();
            ApplyGlassesShaderFix();
            ApplyOpacity();
            ApplyBakedAO(true);
            ApplyCursorHeadTracking();
            ApplyAudioSettings();
            UnlockAvatarScaleLimits();
            StartCoroutine(RestoreSessionDelayedCo());
            if (cfgHasSavedSitYOffset)
            {
                var sitSlider = GetSitYOffsetSlider();
                if (sitSlider != null)
                {
                    if (sitSlider.minValue > -2.0f) sitSlider.minValue = -2.0f;
                    if (sitSlider.maxValue < 2.0f) sitSlider.maxValue = 2.0f;
                    liveSitYOffset = cfgSitYOffset;
                    sitSlider.value = cfgSitYOffset;
                    sitOffsetInitialized = true;
                }
            }
            LoadCompassAnimationBundles();
            CheckAutoHusbandoFromSettings();
            DandadanBootstrap.Log($"InitialSetupCo done! cfgPath={cfgPath}, trayHooked={trayHooked}");
        }

        private void OnApplicationQuit()
        {
            CaptureSessionState();
            SaveConfig();
            StopMainCustomAnim();
            DespawnTandem();
        }

        private void ResolvePortableAssetPaths()
        {
            try
            {
                if (string.IsNullOrEmpty(cfgCompassRoot) || !Directory.Exists(cfgCompassRoot))
                {
                    string dllDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? "";
                    string portable = Path.Combine(dllDir, "DandadanAssets");
                    if (Directory.Exists(portable))
                    {
                        cfgCompassRoot = portable;
                        DandadanBootstrap.Log($"Auto-detected portable asset folder: {cfgCompassRoot}");
                    }
                    else if (Directory.Exists(Path.Combine(dllDir, "vrm_output")))
                    {
                        cfgCompassRoot = dllDir;
                    }
                }
                if (!string.IsNullOrEmpty(cfgCompassRoot) && Directory.Exists(cfgCompassRoot))
                {
                    string audioDir = Path.Combine(cfgCompassRoot, "dandadan_audio");
                    if (Directory.Exists(audioDir))
                    {
                        RemapAudioIfMissing(ref cfgStartupAudioMomo, audioDir, "vo_hero_dm00_home_start01.wav");
                        RemapAudioIfMissing(ref cfgStartupAudioOkarun, audioDir, "vo_hero_do00_home_start01.wav");
                        RemapAudioIfMissing(ref cfgStartupAudioTurbo, audioDir, "vo_hero_do00_game_start02.wav");
                        if (!string.IsNullOrEmpty(cfgCustomStartupAudio) && !File.Exists(cfgCustomStartupAudio))
                            RemapAudioIfMissing(ref cfgCustomStartupAudio, audioDir, Path.GetFileName(cfgCustomStartupAudio));
                    }
                }
            }
            catch { }
        }

        private static void RemapAudioIfMissing(ref string path, string audioDir, string fallbackFile)
        {
            if (!string.IsNullOrEmpty(path) && File.Exists(path)) return;
            string name = !string.IsNullOrEmpty(path) ? Path.GetFileName(path) : fallbackFile;
            if (string.IsNullOrEmpty(name)) return;
            string candidate = Path.Combine(audioDir, name);
            if (File.Exists(candidate)) path = candidate;
            else if (!string.IsNullOrEmpty(fallbackFile))
            {
                string fb = Path.Combine(audioDir, fallbackFile);
                if (File.Exists(fb)) path = fb;
            }
        }

        private void LoadConfig()
        {
            try
            {
                if (!File.Exists(cfgPath)) { ResolvePortableAssetPaths(); SaveConfig(); return; }
                foreach (var raw in File.ReadAllText(cfgPath).Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int eq = raw.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = raw.Substring(0, eq).Trim();
                    string v = raw.Substring(eq + 1).Trim();
                    switch (k)
                    {
                        case "DisableShadows": bool.TryParse(v, out cfgDisableShadows); break;
                        case "AutoHusbando": bool.TryParse(v, out cfgAutoHusbando); break;
                        case "EnableColorGrading": bool.TryParse(v, out cfgEnableColorGrading); break;
                        case "Exposure": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgExposure); break;
                        case "Gamma": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgGamma); break;
                        case "Contrast": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgContrast); break;
                        case "Saturation": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgSaturation); break;
                        case "Vibrance": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgVibrance); break;
                        case "Temperature": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgTemperature); break;
                        case "Tint": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgTint); break;
                        case "LightMultiplier": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgLightMultiplier); break;
                        case "RandomCompassAnims": bool.TryParse(v, out cfgRandomCompassAnims); break;
                        case "RandomAnimInterval": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgRandomAnimInterval); break;
                        case "PlayVoiceWithAnim": bool.TryParse(v, out cfgPlayVoiceWithAnim); break;
                        case "CompassRoot": if (!string.IsNullOrEmpty(v)) cfgCompassRoot = v; break;
                        case "AntiCheatGuard": bool.TryParse(v, out cfgAntiCheatGuard); break;
                        case "AutoHideDuringGames": bool.TryParse(v, out cfgAutoHideDuringGames); break;
                        case "AutoHideOnFullscreen": bool.TryParse(v, out cfgAutoHideOnFullscreen); break;
                        case "ExtraGameProcesses": cfgExtraGameProcesses = v; break;
                        case "MuteStartupSound": bool.TryParse(v, out cfgMuteStartupSound); break;
                        case "DisableStartupPitchVar": bool.TryParse(v, out cfgDisableStartupPitchVar); break;
                        case "CustomStartupAudio": cfgCustomStartupAudio = v; break;
                        case "StartupAudioMomo": cfgStartupAudioMomo = v; break;
                        case "StartupAudioOkarun": cfgStartupAudioOkarun = v; break;
                        case "StartupAudioTurbo": cfgStartupAudioTurbo = v; break;
                        case "StartupAudioCat": cfgStartupAudioCat = v; break;
                        case "StartupVolume": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgStartupVolume); break;
                        case "MuteModels": bool.TryParse(v, out cfgMuteModels); break;
                        case "ModelVolume": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgModelVolume); break;
                        case "EnableGlobalHotkeys": bool.TryParse(v, out cfgEnableGlobalHotkeys); break;
                        case "Hotkey_Menu": hkMenu.Parse(v); break;
                        case "Hotkey_Hide": hkHide.Parse(v); break;
                        case "Hotkey_Freeze": hkFreeze.Parse(v); break;
                        case "Hotkey_CycleAnim": hkCycleAnim.Parse(v); break;
                        case "Hotkey_NextMon": hkNextMon.Parse(v); break;
                        case "Hotkey_Restart": hkRestart.Parse(v); break;
                        case "SitYOffset":
                            if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgSitYOffset))
                                cfgHasSavedSitYOffset = true;
                            break;
                        case "RefTaskbarWorldY":
                            float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgRefTaskbarWorldY);
                            break;
                        case "SnapToTaskbarTop": bool.TryParse(v, out cfgSnapToTaskbarTop); break;
                        case "ClipBehindTaskbar": bool.TryParse(v, out cfgClipBehindTaskbar); break;
                        case "Enable3DTaskbarDepth": bool.TryParse(v, out cfgEnable3DTaskbarDepth); break;
                        case "StandYOffset": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgStandYOffset); break;
                        case "WinSitLift": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgWinSitBias); break;
                        case "FallOnWindowMax": bool.TryParse(v, out cfgFallOnWindowMax); break;
                        case "FootPitch": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgFootPitch); break;
                        case "AutoFootFloorIK": bool.TryParse(v, out cfgAutoFootFloorIK); break;
                        case "ShowIKDebugLines": bool.TryParse(v, out cfgShowIKDebugLines); break;
                        case "ShowStandPulse": bool.TryParse(v, out cfgShowStandPulse); break;
                        case "TurboMaskMode": if (int.TryParse(v, out int tm)) cfgTurboMaskMode = Mathf.Clamp(tm, 0, 2); break;
                        case "TurboGrannyBackpack": bool.TryParse(v, out cfgTurboGrannyBackpack); break;
                        case "CatGrabRotX": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgCatGrabRotX); break;
                        case "CatGrabRotY": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgCatGrabRotY); break;
                        case "CatGrabRotZ": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgCatGrabRotZ); break;
                        case "CatGrab1RotX": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgCatGrab1RotX); break;
                        case "CatGrab1RotY": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgCatGrab1RotY); break;
                        case "CatGrab1RotZ": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgCatGrab1RotZ); break;
                        case "EnableRimLight": bool.TryParse(v, out cfgEnableRimLight); break;
                        case "RimIntensity": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgRimIntensity); break;
                        case "RimReach": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgRimReach); break;
                        case "RimSharpness": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgRimSharpness); break;
                        case "RimLightMix": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgRimLightMix); break;
                        case "RimR": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgRimR); break;
                        case "RimG": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgRimG); break;
                        case "RimB": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgRimB); break;
                        case "DisableCursorHeadTracking": bool.TryParse(v, out cfgDisableCursorHeadTracking); break;
                        case "SavedHeadBlend": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out savedHeadBlendBeforeDisable); break;
                        case "DisableCursorSpineTracking": bool.TryParse(v, out cfgDisableCursorSpineTracking); break;
                        case "DisableGroinCover": bool.TryParse(v, out cfgDisableGroinCover); break;
                        case "SavedSpineBlend": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out savedSpineBlendBeforeDisable); break;
                        case "EnableBakedAO": bool.TryParse(v, out cfgEnableBakedAO); break;
                        case "BakedAOStrength": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgBakedAOStrength); break;
                        case "EnableDynamicAO": bool.TryParse(v, out cfgEnableDynamicAO); break;
                        case "AOMode": int.TryParse(v, out cfgAOMode); break;
                        case "AOIntensity": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgAOIntensity); break;
                        case "AOThickness": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgAOThickness); break;
                        case "AORadius": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgAORadius); break;
                        case "AODirectLight": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgAODirectLight); break;
                        case "AOR": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgAOR); break;
                        case "AOG": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgAOG); break;
                        case "AOB": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgAOB); break;
                        case "ModelOpacity": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgModelOpacity); break;
                        case "HoverGhostOutline": bool.TryParse(v, out cfgHoverGhostOutline); break;
                        case "HoverGhostStroke": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgHoverGhostStroke); break;
                        case "ClickPassthrough": bool.TryParse(v, out cfgClickPassthrough); break;
                        case "ShowBigHands": bool.TryParse(v, out cfgShowBigHands); break;
                        case "AutoBigHands": bool.TryParse(v, out cfgAutoBigHands); break;
                        case "BigHandPoseMode": int.TryParse(v, out cfgBigHandPoseMode); break;
                        case "BigHandSize": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgBigHandSize); break;
                        case "BigHandFill": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgBigHandFill); break;
                        case "BigHandGlow": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgBigHandGlow); break;
                        case "BigHandRim": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgBigHandRim); break;
                        case "BigHandReach": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgBigHandReach); break;
                        case "BigHandWrap": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgBigHandWrap); break;
                        case "BigHandFollow": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgBigHandFollow); break;
                        case "ShowDevControls": bool.TryParse(v, out cfgShowDevControls); break;
                        case "BlackOutlineWidth": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgBlackOutlineWidth); break;
                        case "BlackOutline": bool.TryParse(v, out cfgBlackOutline); break;
                        case "CoatLapLift": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgCoatLapLift); break;
                        case "MinAvatarScale": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgMinAvatarScale); break;
                        case "MaxAvatarScale": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgMaxAvatarScale); break;
                        case "OpacityMode": int.TryParse(v, out cfgOpacityMode); break;
                        case "ShowSpeechBubble": bool.TryParse(v, out cfgShowSpeechBubble); break;
                        case "BubbleYOffset": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgBubbleYOffset); break;
                        case "BubbleFontSize": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgBubbleFontSize); break;
                        case "BubbleBold": bool.TryParse(v, out cfgBubbleBold); break;
                        case "BubbleShadowIntensity": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgBubbleShadowIntensity); break;
                        case "BubbleShadowFalloff": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgBubbleShadowFalloff); break;
                        case "SavedWinX": if (int.TryParse(v, out cfgSavedWinX)) cfgHasSavedWinPos = true; break;
                        case "SavedWinY": if (int.TryParse(v, out cfgSavedWinY)) cfgHasSavedWinPos = true; break;
                        case "SavedAnchorX": if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgSavedAnchorX)) cfgHasSavedAnchor = true; break;
                        case "SavedAnchorBottom": if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgSavedAnchorBottom)) cfgHasSavedAnchor = true; break;
                        case "SavedMonIndex": int.TryParse(v, out cfgSavedMonIndex); break;
                        case "SavedScale": if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgSavedScale)) cfgHasSavedScale = true; break;
                        case "LastAnimName": cfgLastAnimName = v; break;
                        case "LastAnimIsCompass": bool.TryParse(v, out cfgLastAnimIsCompass); break;
                        case "LastAnimOkarun": bool.TryParse(v, out cfgLastAnimOkarun); break;
                        case "LastAnimHold": bool.TryParse(v, out cfgLastAnimHold); break;
                        case "SavedWasSitting": bool.TryParse(v, out cfgSavedWasSitting); break;
                        case "SavedSitClipName": cfgSavedSitClipName = v; break;
                        case "AutoAnimMode": int.TryParse(v, out cfgAutoAnimMode); break;
                        case "NonIdleFreq": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgNonIdleFreq); break;
                        case "LockedAnimName": cfgLockedAnimName = v; break;
                        case "LockedAnimIsCompass": bool.TryParse(v, out cfgLockedAnimIsCompass); break;
                        case "LockedAnimOkarun": bool.TryParse(v, out cfgLockedAnimOkarun); break;
                        case "TandemUseTurbo": bool.TryParse(v, out tandemUseTurbo); break;
                        case "KeepTandemVisible": bool.TryParse(v, out keepTandemVisible); break;
                        case "TandemOffsetX": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out tandemOffsetX); break;
                        case "ExcludedAnims":
                            cfgExcludedAnims.Clear();
                            foreach (var part in v.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries))
                            {
                                string trimmed = part.Trim();
                                if (!string.IsNullOrEmpty(trimmed)) cfgExcludedAnims.Add(trimmed);
                            }
                            break;
                        case "ExcludedAnimsMale":
                            cfgExcludedAnimsMale.Clear();
                            foreach (var part in v.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries))
                            {
                                string trimmed = part.Trim();
                                if (!string.IsNullOrEmpty(trimmed)) cfgExcludedAnimsMale.Add(trimmed);
                            }
                            break;
                        default:
                            if (k.StartsWith("SitYOffset_", StringComparison.OrdinalIgnoreCase) &&
                                float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float poseOff))
                            {
                                string poseKey = k.Substring("SitYOffset_".Length).Trim();
                                if (!string.IsNullOrEmpty(poseKey))
                                    cfgPerSitYOffsets[poseKey] = poseOff;
                            }
                            else if (k.StartsWith("ResSitBias_", StringComparison.OrdinalIgnoreCase) &&
                                float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float rbVal))
                            {
                                string rk = k.Substring("ResSitBias_".Length).Trim();
                                if (!string.IsNullOrEmpty(rk)) cfgResSitBias[rk] = rbVal;
                            }
                            else if (k.StartsWith("SitSpine_", StringComparison.OrdinalIgnoreCase) &&
                                float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float spVal))
                            {
                                string pk = k.Substring("SitSpine_".Length).Trim();
                                if (!string.IsNullOrEmpty(pk)) cfgPerSitSpine[pk] = spVal;
                            }
                            else if (k.StartsWith("SitLLeg_", StringComparison.OrdinalIgnoreCase) &&
                                float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float llVal))
                            {
                                string pk = k.Substring("SitLLeg_".Length).Trim();
                                if (!string.IsNullOrEmpty(pk)) cfgPerSitLLeg[pk] = llVal;
                            }
                            else if (k.StartsWith("SitRLeg_", StringComparison.OrdinalIgnoreCase) &&
                                float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float rlVal))
                            {
                                string pk = k.Substring("SitRLeg_".Length).Trim();
                                if (!string.IsNullOrEmpty(pk)) cfgPerSitRLeg[pk] = rlVal;
                            }
                            else if (k.StartsWith("SitLArm_", StringComparison.OrdinalIgnoreCase) &&
                                float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float laVal))
                            {
                                string pk = k.Substring("SitLArm_".Length).Trim();
                                if (!string.IsNullOrEmpty(pk)) cfgPerSitLArm[pk] = laVal;
                            }
                            else if (k.StartsWith("SitRArm_", StringComparison.OrdinalIgnoreCase) &&
                                float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float raVal))
                            {
                                string pk = k.Substring("SitRArm_".Length).Trim();
                                if (!string.IsNullOrEmpty(pk)) cfgPerSitRArm[pk] = raVal;
                            }
                            else if (k.StartsWith("SitClip_", StringComparison.OrdinalIgnoreCase) &&
                                bool.TryParse(v, out bool scVal))
                            {
                                string pk = k.Substring("SitClip_".Length).Trim();
                                if (!string.IsNullOrEmpty(pk)) cfgPerSitClip[pk] = scVal;
                            }
                            else if (k.StartsWith("SitLockHead_", StringComparison.OrdinalIgnoreCase) &&
                                bool.TryParse(v, out bool slhVal))
                            {
                                string pk = k.Substring("SitLockHead_".Length).Trim();
                                if (!string.IsNullOrEmpty(pk)) cfgPerSitLockHead[pk] = slhVal;
                            }
                            else if (k.StartsWith("SitLockLFoot_", StringComparison.OrdinalIgnoreCase) &&
                                bool.TryParse(v, out bool sllfVal))
                            {
                                string pk = k.Substring("SitLockLFoot_".Length).Trim();
                                if (!string.IsNullOrEmpty(pk)) cfgPerSitLockLFoot[pk] = sllfVal;
                            }
                            else if (k.StartsWith("SitLockRFoot_", StringComparison.OrdinalIgnoreCase) &&
                                bool.TryParse(v, out bool slrfVal))
                            {
                                string pk = k.Substring("SitLockRFoot_".Length).Trim();
                                if (!string.IsNullOrEmpty(pk)) cfgPerSitLockRFoot[pk] = slrfVal;
                            }
                            else if (k.StartsWith("SitDepthZ_", StringComparison.OrdinalIgnoreCase) &&
                                float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float dzVal))
                            {
                                string pk = k.Substring("SitDepthZ_".Length).Trim();
                                if (!string.IsNullOrEmpty(pk)) cfgPerSitDepthZ[pk] = dzVal;
                            }
                            else if (k.StartsWith("SitDepthYaw_", StringComparison.OrdinalIgnoreCase) &&
                                float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float dyVal))
                            {
                                string pk = k.Substring("SitDepthYaw_".Length).Trim();
                                if (!string.IsNullOrEmpty(pk)) cfgPerSitDepthYaw[pk] = dyVal;
                            }
                            else if (k.StartsWith("HeadMaxRot_", StringComparison.OrdinalIgnoreCase) &&
                                float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float hmVal))
                            {
                                string mk = k.Substring("HeadMaxRot_".Length).Trim();
                                if (!string.IsNullOrEmpty(mk)) cfgModelHeadMaxRot[mk] = hmVal;
                            }
                            else if (k.StartsWith("SpineMaxRot_", StringComparison.OrdinalIgnoreCase) &&
                                float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float smVal))
                            {
                                string mk = k.Substring("SpineMaxRot_".Length).Trim();
                                if (!string.IsNullOrEmpty(mk)) cfgModelSpineMaxRot[mk] = smVal;
                            }
                            else if (k.StartsWith("HeadPitch_", StringComparison.OrdinalIgnoreCase) &&
                                float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float hpVal))
                            {
                                string mk = k.Substring("HeadPitch_".Length).Trim();
                                if (!string.IsNullOrEmpty(mk)) cfgModelHeadPitch[mk] = hpVal;
                            }
                            else if (k.StartsWith("HeadYaw_", StringComparison.OrdinalIgnoreCase) &&
                                float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float hyVal))
                            {
                                string mk = k.Substring("HeadYaw_".Length).Trim();
                                if (!string.IsNullOrEmpty(mk)) cfgModelHeadYaw[mk] = hyVal;
                            }
                            else if (k.StartsWith("HeadRoll_", StringComparison.OrdinalIgnoreCase) &&
                                float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float hrVal))
                            {
                                string mk = k.Substring("HeadRoll_".Length).Trim();
                                if (!string.IsNullOrEmpty(mk)) cfgModelHeadRoll[mk] = hrVal;
                            }
                            else if (k.StartsWith("BodyPitch_", StringComparison.OrdinalIgnoreCase) &&
                                float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float bpVal))
                            {
                                string mk = k.Substring("BodyPitch_".Length).Trim();
                                if (!string.IsNullOrEmpty(mk)) cfgModelBodyPitch[mk] = bpVal;
                            }
                            else if (k.StartsWith("StandArmSpread_", StringComparison.OrdinalIgnoreCase) &&
                                float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float saVal))
                            {
                                string mk = k.Substring("StandArmSpread_".Length).Trim();
                                if (!string.IsNullOrEmpty(mk)) cfgModelStandArmSpread[mk] = saVal;
                            }
                            break;
                    }
                }
                ResolvePortableAssetPaths();
                DandadanBootstrap.Log($"Loaded config from {cfgPath}");
            }
            catch (Exception ex) { DandadanBootstrap.Log($"LoadConfig error: {ex.Message}"); }
        }

        private void SaveConfig()
        {
            try
            {
                var lines = new List<string>
                {
                    $"DisableShadows={cfgDisableShadows}",
                    $"AutoHusbando={cfgAutoHusbando}",
                    $"EnableColorGrading={cfgEnableColorGrading}",
                    $"Exposure={cfgExposure.ToString(CultureInfo.InvariantCulture)}",
                    $"Gamma={cfgGamma.ToString(CultureInfo.InvariantCulture)}",
                    $"Contrast={cfgContrast.ToString(CultureInfo.InvariantCulture)}",
                    $"Saturation={cfgSaturation.ToString(CultureInfo.InvariantCulture)}",
                    $"Vibrance={cfgVibrance.ToString(CultureInfo.InvariantCulture)}",
                    $"Temperature={cfgTemperature.ToString(CultureInfo.InvariantCulture)}",
                    $"Tint={cfgTint.ToString(CultureInfo.InvariantCulture)}",
                    $"LightMultiplier={cfgLightMultiplier.ToString(CultureInfo.InvariantCulture)}",
                    $"RandomCompassAnims={cfgRandomCompassAnims}",
                    $"RandomAnimInterval={cfgRandomAnimInterval.ToString(CultureInfo.InvariantCulture)}",
                    $"PlayVoiceWithAnim={cfgPlayVoiceWithAnim}",
                    $"CompassRoot={cfgCompassRoot}",
                    $"AntiCheatGuard={cfgAntiCheatGuard}",
                    $"AutoHideDuringGames={cfgAutoHideDuringGames}",
                    $"AutoHideOnFullscreen={cfgAutoHideOnFullscreen}",
                    $"ExtraGameProcesses={cfgExtraGameProcesses}",
                    $"MuteStartupSound={cfgMuteStartupSound}",
                    $"DisableStartupPitchVar={cfgDisableStartupPitchVar}",
                    $"CustomStartupAudio={cfgCustomStartupAudio}",
                    $"StartupAudioMomo={cfgStartupAudioMomo}",
                    $"StartupAudioOkarun={cfgStartupAudioOkarun}",
                    $"StartupAudioTurbo={cfgStartupAudioTurbo}",
                    $"StartupAudioCat={cfgStartupAudioCat}",
                    $"StartupVolume={cfgStartupVolume.ToString(CultureInfo.InvariantCulture)}",
                    $"MuteModels={cfgMuteModels}",
                    $"ModelVolume={cfgModelVolume.ToString(CultureInfo.InvariantCulture)}",
                    $"EnableGlobalHotkeys={cfgEnableGlobalHotkeys}",
                    $"Hotkey_Menu={hkMenu.Format()}",
                    $"Hotkey_Hide={hkHide.Format()}",
                    $"Hotkey_Freeze={hkFreeze.Format()}",
                    $"Hotkey_CycleAnim={hkCycleAnim.Format()}",
                    $"Hotkey_NextMon={hkNextMon.Format()}",
                    $"Hotkey_Restart={hkRestart.Format()}",
                    $"SitYOffset={cfgSitYOffset.ToString(CultureInfo.InvariantCulture)}",
                    $"RefTaskbarWorldY={(float.IsNaN(cfgRefTaskbarWorldY) ? "" : cfgRefTaskbarWorldY.ToString(CultureInfo.InvariantCulture))}",
                    $"SnapToTaskbarTop={cfgSnapToTaskbarTop}",
                    $"ClipBehindTaskbar={cfgClipBehindTaskbar}",
                    $"Enable3DTaskbarDepth={cfgEnable3DTaskbarDepth}",
                    $"StandYOffset={cfgStandYOffset.ToString(CultureInfo.InvariantCulture)}",
                    $"WinSitLift={cfgWinSitBias.ToString(CultureInfo.InvariantCulture)}",
                    $"FallOnWindowMax={cfgFallOnWindowMax}",
                    $"FootPitch={cfgFootPitch.ToString(CultureInfo.InvariantCulture)}",
                    $"AutoFootFloorIK={cfgAutoFootFloorIK}",
                    $"ShowIKDebugLines={cfgShowIKDebugLines}",
                    $"ShowStandPulse={cfgShowStandPulse}",
                    $"TurboMaskMode={cfgTurboMaskMode}",
                    $"TurboGrannyBackpack={cfgTurboGrannyBackpack}",
                    $"CatGrabRotX={cfgCatGrabRotX.ToString(CultureInfo.InvariantCulture)}",
                    $"CatGrabRotY={cfgCatGrabRotY.ToString(CultureInfo.InvariantCulture)}",
                    $"CatGrabRotZ={cfgCatGrabRotZ.ToString(CultureInfo.InvariantCulture)}",
                    $"CatGrab1RotX={cfgCatGrab1RotX.ToString(CultureInfo.InvariantCulture)}",
                    $"CatGrab1RotY={cfgCatGrab1RotY.ToString(CultureInfo.InvariantCulture)}",
                    $"CatGrab1RotZ={cfgCatGrab1RotZ.ToString(CultureInfo.InvariantCulture)}",
                    $"EnableRimLight={cfgEnableRimLight}",
                    $"RimIntensity={cfgRimIntensity.ToString(CultureInfo.InvariantCulture)}",
                    $"RimReach={cfgRimReach.ToString(CultureInfo.InvariantCulture)}",
                    $"RimSharpness={cfgRimSharpness.ToString(CultureInfo.InvariantCulture)}",
                    $"RimLightMix={cfgRimLightMix.ToString(CultureInfo.InvariantCulture)}",
                    $"RimR={cfgRimR.ToString(CultureInfo.InvariantCulture)}",
                    $"RimG={cfgRimG.ToString(CultureInfo.InvariantCulture)}",
                    $"RimB={cfgRimB.ToString(CultureInfo.InvariantCulture)}",
                    $"DisableCursorHeadTracking={cfgDisableCursorHeadTracking}",
                    $"SavedHeadBlend={savedHeadBlendBeforeDisable.ToString(CultureInfo.InvariantCulture)}",
                    $"DisableCursorSpineTracking={cfgDisableCursorSpineTracking}",
                    $"DisableGroinCover={cfgDisableGroinCover}",
                    $"SavedSpineBlend={savedSpineBlendBeforeDisable.ToString(CultureInfo.InvariantCulture)}",
                    $"EnableBakedAO={cfgEnableBakedAO}",
                    $"BakedAOStrength={cfgBakedAOStrength.ToString(CultureInfo.InvariantCulture)}",
                    $"EnableDynamicAO={cfgEnableDynamicAO}",
                    $"AOMode={cfgAOMode}",
                    $"AOIntensity={cfgAOIntensity.ToString(CultureInfo.InvariantCulture)}",
                    $"AOThickness={cfgAOThickness.ToString(CultureInfo.InvariantCulture)}",
                    $"AORadius={cfgAORadius.ToString(CultureInfo.InvariantCulture)}",
                    $"AODirectLight={cfgAODirectLight.ToString(CultureInfo.InvariantCulture)}",
                    $"AOR={cfgAOR.ToString(CultureInfo.InvariantCulture)}",
                    $"AOG={cfgAOG.ToString(CultureInfo.InvariantCulture)}",
                    $"AOB={cfgAOB.ToString(CultureInfo.InvariantCulture)}",
                    $"ModelOpacity={cfgModelOpacity.ToString(CultureInfo.InvariantCulture)}",
                    $"HoverGhostOutline={cfgHoverGhostOutline}",
                    $"HoverGhostStroke={cfgHoverGhostStroke.ToString(CultureInfo.InvariantCulture)}",
                    $"ClickPassthrough={cfgClickPassthrough}",
                    $"ShowBigHands={cfgShowBigHands}",
                    $"AutoBigHands={cfgAutoBigHands}",
                    $"BigHandPoseMode={cfgBigHandPoseMode}",
                    $"BigHandSize={cfgBigHandSize.ToString(CultureInfo.InvariantCulture)}",
                    $"BigHandFill={cfgBigHandFill.ToString(CultureInfo.InvariantCulture)}",
                    $"BigHandGlow={cfgBigHandGlow.ToString(CultureInfo.InvariantCulture)}",
                    $"BigHandRim={cfgBigHandRim.ToString(CultureInfo.InvariantCulture)}",
                    $"BigHandReach={cfgBigHandReach.ToString(CultureInfo.InvariantCulture)}",
                    $"BigHandWrap={cfgBigHandWrap.ToString(CultureInfo.InvariantCulture)}",
                    $"BigHandFollow={cfgBigHandFollow.ToString(CultureInfo.InvariantCulture)}",
                    $"BlackOutlineWidth={cfgBlackOutlineWidth.ToString(CultureInfo.InvariantCulture)}",
                    $"BlackOutline={cfgBlackOutline}",
                    $"ShowDevControls={cfgShowDevControls}",
                    $"CoatLapLift={cfgCoatLapLift.ToString(CultureInfo.InvariantCulture)}",
                    $"MinAvatarScale={cfgMinAvatarScale.ToString(CultureInfo.InvariantCulture)}",
                    $"MaxAvatarScale={cfgMaxAvatarScale.ToString(CultureInfo.InvariantCulture)}",
                    $"OpacityMode={cfgOpacityMode}",
                    $"ShowSpeechBubble={cfgShowSpeechBubble}",
                    $"BubbleYOffset={cfgBubbleYOffset.ToString(CultureInfo.InvariantCulture)}",
                    $"BubbleFontSize={cfgBubbleFontSize.ToString(CultureInfo.InvariantCulture)}",
                    $"BubbleBold={cfgBubbleBold}",
                    $"BubbleShadowIntensity={cfgBubbleShadowIntensity.ToString(CultureInfo.InvariantCulture)}",
                    $"BubbleShadowFalloff={cfgBubbleShadowFalloff.ToString(CultureInfo.InvariantCulture)}",
                    $"LastAnimName={cfgLastAnimName}",
                    $"LastAnimIsCompass={cfgLastAnimIsCompass}",
                    $"LastAnimOkarun={cfgLastAnimOkarun}",
                    $"LastAnimHold={cfgLastAnimHold}",
                    $"SavedWasSitting={cfgSavedWasSitting}",
                    $"SavedSitClipName={cfgSavedSitClipName}",
                    $"AutoAnimMode={cfgAutoAnimMode}",
                    $"NonIdleFreq={cfgNonIdleFreq.ToString(CultureInfo.InvariantCulture)}",
                    $"LockedAnimName={cfgLockedAnimName}",
                    $"LockedAnimIsCompass={cfgLockedAnimIsCompass}",
                    $"LockedAnimOkarun={cfgLockedAnimOkarun}",
                    $"TandemUseTurbo={tandemUseTurbo}",
                    $"KeepTandemVisible={keepTandemVisible}",
                    $"TandemOffsetX={tandemOffsetX.ToString(CultureInfo.InvariantCulture)}",
                    $"ExcludedAnims={string.Join("|", cfgExcludedAnims.OrderBy(x => x))}",
                    $"ExcludedAnimsMale={string.Join("|", cfgExcludedAnimsMale.OrderBy(x => x))}",
                };
                foreach (var kv in cfgPerSitYOffsets.OrderBy(x => x.Key))
                    lines.Add($"SitYOffset_{kv.Key}={kv.Value.ToString(CultureInfo.InvariantCulture)}");
                foreach (var kv in cfgResSitBias.OrderBy(x => x.Key))
                    if (Mathf.Abs(kv.Value) > 0.0001f) lines.Add($"ResSitBias_{kv.Key}={kv.Value.ToString(CultureInfo.InvariantCulture)}");
                foreach (var kv in cfgPerSitSpine.OrderBy(x => x.Key))
                    if (Mathf.Abs(kv.Value) > 0.01f) lines.Add($"SitSpine_{kv.Key}={kv.Value.ToString(CultureInfo.InvariantCulture)}");
                foreach (var kv in cfgPerSitLLeg.OrderBy(x => x.Key))
                    if (Mathf.Abs(kv.Value) > 0.01f) lines.Add($"SitLLeg_{kv.Key}={kv.Value.ToString(CultureInfo.InvariantCulture)}");
                foreach (var kv in cfgPerSitRLeg.OrderBy(x => x.Key))
                    if (Mathf.Abs(kv.Value) > 0.01f) lines.Add($"SitRLeg_{kv.Key}={kv.Value.ToString(CultureInfo.InvariantCulture)}");
                foreach (var kv in cfgPerSitLArm.OrderBy(x => x.Key))
                    if (Mathf.Abs(kv.Value) > 0.01f) lines.Add($"SitLArm_{kv.Key}={kv.Value.ToString(CultureInfo.InvariantCulture)}");
                foreach (var kv in cfgPerSitRArm.OrderBy(x => x.Key))
                    if (Mathf.Abs(kv.Value) > 0.01f) lines.Add($"SitRArm_{kv.Key}={kv.Value.ToString(CultureInfo.InvariantCulture)}");
                foreach (var kv in cfgPerSitClip.OrderBy(x => x.Key))
                    lines.Add($"SitClip_{kv.Key}={kv.Value}");
                foreach (var kv in cfgPerSitLockHead.OrderBy(x => x.Key))
                    if (kv.Value) lines.Add($"SitLockHead_{kv.Key}=True");
                foreach (var kv in cfgPerSitLockLFoot.OrderBy(x => x.Key))
                    if (kv.Value) lines.Add($"SitLockLFoot_{kv.Key}=True");
                foreach (var kv in cfgPerSitLockRFoot.OrderBy(x => x.Key))
                    if (kv.Value) lines.Add($"SitLockRFoot_{kv.Key}=True");
                foreach (var kv in cfgPerSitDepthZ.OrderBy(x => x.Key))
                    if (Mathf.Abs(kv.Value) > 0.0005f) lines.Add($"SitDepthZ_{kv.Key}={kv.Value.ToString(CultureInfo.InvariantCulture)}");
                foreach (var kv in cfgPerSitDepthYaw.OrderBy(x => x.Key))
                    if (Mathf.Abs(kv.Value) > 0.05f) lines.Add($"SitDepthYaw_{kv.Key}={kv.Value.ToString(CultureInfo.InvariantCulture)}");
                foreach (var kv in cfgModelHeadMaxRot.OrderBy(x => x.Key))
                    lines.Add($"HeadMaxRot_{kv.Key}={kv.Value.ToString(CultureInfo.InvariantCulture)}");
                foreach (var kv in cfgModelSpineMaxRot.OrderBy(x => x.Key))
                    lines.Add($"SpineMaxRot_{kv.Key}={kv.Value.ToString(CultureInfo.InvariantCulture)}");
                foreach (var kv in cfgModelHeadPitch.OrderBy(x => x.Key))
                    if (Mathf.Abs(kv.Value) > 0.01f) lines.Add($"HeadPitch_{kv.Key}={kv.Value.ToString(CultureInfo.InvariantCulture)}");
                foreach (var kv in cfgModelHeadYaw.OrderBy(x => x.Key))
                    if (Mathf.Abs(kv.Value) > 0.01f) lines.Add($"HeadYaw_{kv.Key}={kv.Value.ToString(CultureInfo.InvariantCulture)}");
                foreach (var kv in cfgModelHeadRoll.OrderBy(x => x.Key))
                    if (Mathf.Abs(kv.Value) > 0.01f) lines.Add($"HeadRoll_{kv.Key}={kv.Value.ToString(CultureInfo.InvariantCulture)}");
                foreach (var kv in cfgModelBodyPitch.OrderBy(x => x.Key))
                    if (Mathf.Abs(kv.Value) > 0.01f) lines.Add($"BodyPitch_{kv.Key}={kv.Value.ToString(CultureInfo.InvariantCulture)}");
                foreach (var kv in cfgModelStandArmSpread.OrderBy(x => x.Key))
                    if (Mathf.Abs(kv.Value) > 0.01f) lines.Add($"StandArmSpread_{kv.Key}={kv.Value.ToString(CultureInfo.InvariantCulture)}");
                if (cfgHasSavedWinPos)
                {
                    lines.Add($"SavedWinX={cfgSavedWinX}");
                    lines.Add($"SavedWinY={cfgSavedWinY}");
                }
                if (cfgHasSavedAnchor)
                {
                    lines.Add($"SavedAnchorX={cfgSavedAnchorX.ToString(CultureInfo.InvariantCulture)}");
                    lines.Add($"SavedAnchorBottom={cfgSavedAnchorBottom.ToString(CultureInfo.InvariantCulture)}");
                    lines.Add($"SavedMonIndex={cfgSavedMonIndex}");
                }
                if (cfgHasSavedScale)
                    lines.Add($"SavedScale={cfgSavedScale.ToString(CultureInfo.InvariantCulture)}");
                File.WriteAllText(cfgPath, string.Join("\n", lines));
            }
            catch (Exception ex) { DandadanBootstrap.Log($"SaveConfig error: {ex.Message}"); }
        }

        private void HookSystemTray()
        {
            if (trayHooked) return;
            try
            {
                var trayType = typeof(SystemTray).Assembly.GetType("Utils.TrayIcon");
                if (trayType == null) return;
                var fOnBuild = trayType.GetField("OnBuildMenu", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (fOnBuild == null) return;
                var orig = fOnBuild.GetValue(null) as Func<List<(string, Action)>>;
                if (orig == null) return;

                Func<List<(string, Action)>> wrapped = () =>
                {
                    var list = orig();
                    if (list == null) return list;

                    // Insert "Move to Next Monitor" directly under "Move To Main Monitor"
                    int mainMonIdx = list.FindIndex(item => item.Item1 != null && item.Item1.IndexOf("Main Monitor", StringComparison.OrdinalIgnoreCase) >= 0);
                    var nextMonItem = ($"Move to Next Monitor{hkNextMon.FormatParen()}", (Action)(() => MoveToNextMonitor()));
                    if (mainMonIdx >= 0) list.Insert(mainMonIdx + 1, nextMonItem);
                    else list.Insert(0, nextMonItem);

                    int quitIdx = list.FindIndex(item => item.Item1 != null && item.Item1.IndexOf("Quit", StringComparison.OrdinalIgnoreCase) >= 0);
                    var extras = new List<(string, Action)>
                    {
                        ($"Dandadan Controls{hkMenu.FormatParen()}", () => showWindow = !showWindow),
                        (avatarHidden ? $"Show Avatar{hkHide.FormatParen()}" : $"Hide Avatar{hkHide.FormatParen()}", () => ToggleHideAvatar()),
                        (avatarFrozen ? $"Unfreeze Frame{hkFreeze.FormatParen()}" : $"Freeze Frame{hkFreeze.FormatParen()}", () => ToggleFreezeFrame()),
                        ($"Cycle Animation{hkCycleAnim.FormatParen()}", () => CycleNextAnimation()),
                        (cfgEnableGlobalHotkeys ? "[ON] Global Hotkeys (Click to Disable)" : "[OFF] Global Hotkeys (Click to Enable)", () => { cfgEnableGlobalHotkeys = !cfgEnableGlobalHotkeys; SaveConfig(); statusMessage = cfgEnableGlobalHotkeys ? "Global Hotkeys ON" : "Global Hotkeys OFF (Tray-only)"; }),
                        ($"Restart MateEngine{hkRestart.FormatParen()}", () => RestartApp()),
                    };
                    if (quitIdx >= 0) list.InsertRange(quitIdx, extras);
                    else list.AddRange(extras);
                    return list;
                };
                fOnBuild.SetValue(null, wrapped);
                trayHooked = true;
            }
            catch (Exception ex)
            {
                DandadanBootstrap.Log($"HookSystemTray error: {ex.Message}");
            }
        }

        public void MoveToNextMonitor()
        {
            try
            {
                var monitors = new List<RECT>();
                EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMon, IntPtr hdc, ref RECT r, IntPtr data) =>
                {
                    monitors.Add(r);
                    return true;
                }, IntPtr.Zero);

                if (monitors.Count <= 1)
                {
                    statusMessage = "Only 1 monitor detected";
                    return;
                }

                // Prefer UniWindowController.monitorToFit if available
                var toggles = FindFirstObjectByType<SettingsHandlerToggles>();
                var uwc = GetField(toggles, "uniWindowController");
                if (uwc != null)
                {
                    var pMon = uwc.GetType().GetProperty("monitorToFit", BindingFlags.Instance | BindingFlags.Public);
                    var pFit = uwc.GetType().GetProperty("shouldFitMonitor", BindingFlags.Instance | BindingFlags.Public);
                    if (pMon != null && pMon.CanWrite)
                    {
                        int cur = Convert.ToInt32(pMon.GetValue(uwc));
                        int next = (cur + 1) % monitors.Count;
                        pMon.SetValue(uwc, next);
                        if (pFit != null && pFit.CanWrite) pFit.SetValue(uwc, true);
                        currentMonitorIndex = next;
                        statusMessage = $"Moved to Monitor {next + 1} / {monitors.Count}";
                        DandadanBootstrap.Log(statusMessage);
                        return;
                    }
                }

                // Fallback: move Unity overlay HWND directly to the next monitor rect
                IntPtr hwnd = IntPtr.Zero;
                var taskbar = FindFirstObjectByType<AvatarTaskbarController>();
                if (taskbar != null)
                {
                    var fHwnd = GetField(taskbar, "unityHWND");
                    if (fHwnd is IntPtr p && p != IntPtr.Zero) hwnd = p;
                }
                if (hwnd == IntPtr.Zero)
                    hwnd = Process.GetCurrentProcess().MainWindowHandle;
                if (hwnd == IntPtr.Zero)
                    hwnd = FindWindow("UnityWndClass", null);

                if (hwnd != IntPtr.Zero)
                {
                    // Find which monitor we're currently on by window center
                    if (GetWindowRect(hwnd, out RECT wr))
                    {
                        int cx = (wr.Left + wr.Right) / 2;
                        int cy = (wr.Top + wr.Bottom) / 2;
                        for (int i = 0; i < monitors.Count; i++)
                        {
                            if (cx >= monitors[i].Left && cx < monitors[i].Right && cy >= monitors[i].Top && cy < monitors[i].Bottom)
                            {
                                currentMonitorIndex = i;
                                break;
                            }
                        }
                    }
                    int next = (currentMonitorIndex + 1) % monitors.Count;
                    var mr = monitors[next];
                    MoveWindow(hwnd, mr.Left, mr.Top, mr.Right - mr.Left, mr.Bottom - mr.Top, true);
                    currentMonitorIndex = next;
                    statusMessage = $"Moved to Monitor {next + 1} / {monitors.Count}";
                    DandadanBootstrap.Log(statusMessage);
                }
            }
            catch (Exception ex)
            {
                statusMessage = $"Move monitor error: {ex.Message}";
                DandadanBootstrap.Log(statusMessage);
            }
        }

        public void RestartApp()
        {
            try
            {
                SaveConfig();
                string exePath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "MateEngineX.exe"));
                if (File.Exists(exePath))
                {
                    CaptureSessionState();
                    SaveConfig();
                    string exeDir = Path.GetDirectoryName(exePath) ?? "";
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "cmd.exe",
                        Arguments = $"/C timeout /t 2 /nobreak >nul & explorer.exe \"{exePath}\"",
                        WorkingDirectory = exeDir,
                        WindowStyle = ProcessWindowStyle.Hidden,
                        CreateNoWindow = true,
                    });
                }
                Application.Quit();
            }
            catch (Exception ex)
            {
                DandadanBootstrap.Log($"RestartApp error: {ex.Message}");
            }
        }

        private static void SetField(object obj, string name, object val)
        {
            if (obj == null) return;
            var f = obj.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            f?.SetValue(obj, val);
        }

        private static AudioType GuessAudioType(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".ogg") return AudioType.OGGVORBIS;
            if (ext == ".mp3") return AudioType.MPEG;
            return AudioType.WAV;
        }

        private string GetActiveCharacterKey()
        {
            string hint = lastSwitchedVrmName;
            if (string.IsNullOrEmpty(hint))
            {
                var av = GetCurrentAvatarObject();
                if (av != null)
                {
                    foreach (var r in av.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == null) continue;
                        string gn = r.gameObject.name;
                        if (gn.IndexOf("okarun", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            gn.IndexOf("momo", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            gn.IndexOf("turbo", StringComparison.OrdinalIgnoreCase) >= 0)
                        { hint = gn; break; }
                        if (r.sharedMaterials != null)
                        {
                            foreach (var m in r.sharedMaterials)
                            {
                                if (m != null && (m.name.IndexOf("okarun", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                  m.name.IndexOf("momo", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                  m.name.IndexOf("turbo", StringComparison.OrdinalIgnoreCase) >= 0))
                                { hint = m.name; break; }
                            }
                        }
                        if (!string.IsNullOrEmpty(hint)) break;
                    }
                }
            }
            if (string.IsNullOrEmpty(hint))
            {
                try
                {
                    string settingsFile = Path.Combine(Application.persistentDataPath, "settings.json");
                    if (File.Exists(settingsFile))
                    {
                        string txt = File.ReadAllText(settingsFile);
                        int idx = txt.IndexOf("\"selectedModelPath\"", StringComparison.OrdinalIgnoreCase);
                        if (idx >= 0)
                        {
                            int q1 = txt.IndexOf('"', idx + 20);
                            int q2 = q1 >= 0 ? txt.IndexOf('"', q1 + 1) : -1;
                            if (q1 >= 0 && q2 > q1) hint = txt.Substring(q1 + 1, q2 - q1 - 1);
                        }
                    }
                }
                catch { }
            }
            if (string.IsNullOrEmpty(hint)) return "momo";
            string lower = hint.ToLowerInvariant();
            if (lower.Contains("turbogranny") || lower.Contains("granny")) return "cat";
            if (lower.Contains("okarun") && lower.Contains("turbo")) return "turbo";
            if (lower.Contains("okarun")) return "okarun";
            return "momo";
        }

        private bool IsCurrentAvatarMale()
        {
            string k = GetActiveCharacterKey();
            return k == "okarun" || k == "turbo";
        }

        private string GetEffectiveStartupAudioPath()
        {
            string key = GetActiveCharacterKey();
            if (key == "cat")
                return (!string.IsNullOrEmpty(cfgStartupAudioCat) && File.Exists(cfgStartupAudioCat)) ? cfgStartupAudioCat : "";
            string perChar = key == "turbo" ? cfgStartupAudioTurbo : (key == "okarun" ? cfgStartupAudioOkarun : cfgStartupAudioMomo);
            if (!string.IsNullOrEmpty(perChar) && File.Exists(perChar)) return perChar;
            return cfgCustomStartupAudio;
        }

        private static float PerceptualGain(float slider01)
        {
            float c = Mathf.Clamp01(slider01);
            return Mathf.Pow(c, 2.5f);
        }

        private void ApplyAudioSettings()
        {
            try
            {
                // 1. Startup sound (MenuAudioHandler) — uses its own perceptual Startup Volume
                float startupGain = cfgMuteStartupSound ? 0f : PerceptualGain(cfgStartupVolume);
                var menuAudio = FindFirstObjectByType<MenuAudioHandler>();
                if (menuAudio != null)
                {
                    if (origStartupVol < 0f)
                    {
                        origStartupVol = Convert.ToSingle(GetField(menuAudio, "startupVolume") ?? 1f);
                        origStartupPitchMin = Convert.ToSingle(GetField(menuAudio, "startupPitchMin") ?? 0.9f);
                        origStartupPitchMax = Convert.ToSingle(GetField(menuAudio, "startupPitchMax") ?? 1.1f);
                        var origList = GetField(menuAudio, "startupSounds") as List<AudioClip>;
                        if (origList != null) origStartupClips = new List<AudioClip>(origList);
                    }

                    SetField(menuAudio, "startupVolume", startupGain);
                    SetField(menuAudio, "startupPitchMin", cfgDisableStartupPitchVar ? 1.0f : origStartupPitchMin);
                    SetField(menuAudio, "startupPitchMax", cfgDisableStartupPitchVar ? 1.0f : origStartupPitchMax);

                    string activeStartupPath = GetEffectiveStartupAudioPath();
                    if (!startupRevealed)
                    {
                        // Suppress MateEngineX's early PlayStartupDelayed while the avatar is hidden during startup restore;
                        // RestoreSessionDelayedCo will play the startup voice + bubble right after the avatar reveals!
                        SetField(menuAudio, "startupSounds", new List<AudioClip>());
                    }
                    else if (!string.IsNullOrEmpty(activeStartupPath) && File.Exists(activeStartupPath))
                    {
                        if (loadedCustomStartupPath != activeStartupPath || loadedCustomStartupClip == null)
                        {
                            StartCoroutine(LoadCustomStartupClipCo(activeStartupPath, menuAudio, false));
                        }
                        else
                        {
                            SetField(menuAudio, "startupSounds", new List<AudioClip> { loadedCustomStartupClip });
                        }
                    }
                    else if (origStartupClips != null)
                    {
                        SetField(menuAudio, "startupSounds", new List<AudioClip>(origStartupClips));
                    }
                }

                // 2. Model / Pet audio mute & perceptual volume
                float effectiveVol = cfgMuteModels ? 0f : PerceptualGain(cfgModelVolume);
                if (voiceSource != null)
                {
                    voiceSource.volume = effectiveVol;
                }

                var audioSettings = FindFirstObjectByType<SettingsHandlerAudio>();
                if (audioSettings != null)
                {
                    var petSlider = GetField(audioSettings, "petVolumeSlider") as UnityEngine.UI.Slider;
                    if (petSlider != null)
                    {
                        float sliderVal = Mathf.Clamp(effectiveVol, petSlider.minValue, petSlider.maxValue);
                        if (Mathf.Abs(petSlider.value - sliderVal) > 0.005f)
                            petSlider.value = sliderVal;
                    }
                    var petSources = GetField(audioSettings, "petAudioSources") as List<AudioSource>;
                    if (petSources != null)
                    {
                        foreach (var src in petSources)
                        {
                            if (src == null) continue;
                            src.volume = Mathf.Clamp01(effectiveVol);
                        }
                    }
                }

                foreach (var pvr in FindObjectsByType<PetVoiceReactionHandler>(FindObjectsSortMode.None))
                {
                    foreach (var fname in new[] { "voiceAudioSource", "layeredAudioSource" })
                    {
                        var src = GetField(pvr, fname) as AudioSource;
                        if (src != null) src.volume = Mathf.Clamp01(effectiveVol);
                    }
                }

                foreach (var dragSnd in FindObjectsByType<AvatarDragSoundHandler>(FindObjectsSortMode.None))
                {
                    foreach (var fname in new[] { "dragStartSound", "dragStopSound" })
                    {
                        var src = GetField(dragSnd, fname) as AudioSource;
                        if (src != null) src.volume = Mathf.Clamp01(effectiveVol);
                    }
                }
            }
            catch (Exception ex)
            {
                DandadanBootstrap.Log($"ApplyAudioSettings error: {ex.Message}");
            }
        }

        private IEnumerator LoadCustomStartupClipCo(string path, MenuAudioHandler menuAudio, bool playTestAfter)
        {
            string uri = "file:///" + path.Replace("\\", "/");
            using (var req = UnityWebRequestMultimedia.GetAudioClip(uri, GuessAudioType(path)))
            {
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                {
                    var clip = DownloadHandlerAudioClip.GetContent(req);
                    if (clip != null)
                    {
                        loadedCustomStartupClip = clip;
                        loadedCustomStartupPath = path;
                        if (menuAudio != null && startupRevealed)
                            SetField(menuAudio, "startupSounds", new List<AudioClip> { clip });
                        statusMessage = $"Loaded startup audio: {Path.GetFileName(path)}";
                        if (playTestAfter && voiceSource != null)
                        {
                            voiceSource.pitch = cfgDisableStartupPitchVar ? 1.0f : UnityEngine.Random.Range(0.95f, 1.05f);
                            voiceSource.volume = cfgMuteStartupSound ? 0f : PerceptualGain(cfgStartupVolume);
                            voiceSource.Stop();
                            voiceSource.clip = clip;
                            voiceSource.Play();
                            ShowVoiceBubbleForPath(path, clip.length);
                        }
                    }
                }
                else
                {
                    statusMessage = $"Audio load failed: {req.error}";
                }
            }
        }

        private void TestStartupSound(string overridePath = null)
        {
            if (cfgMuteStartupSound) { statusMessage = "Startup sound is muted!"; return; }
            var menuAudio = FindFirstObjectByType<MenuAudioHandler>();
            string targetPath = !string.IsNullOrEmpty(overridePath) ? overridePath : GetEffectiveStartupAudioPath();
            if (!string.IsNullOrEmpty(targetPath) && File.Exists(targetPath))
            {
                StartCoroutine(LoadCustomStartupClipCo(targetPath, menuAudio, true));
                return;
            }
            if (menuAudio != null)
            {
                var clips = GetField(menuAudio, "startupSounds") as List<AudioClip>;
                if (clips != null && clips.Count > 0 && voiceSource != null)
                {
                    var c = clips[UnityEngine.Random.Range(0, clips.Count)];
                    float p = cfgDisableStartupPitchVar ? 1.0f : UnityEngine.Random.Range(origStartupPitchMin > 0 ? origStartupPitchMin : 0.9f, origStartupPitchMax > 0 ? origStartupPitchMax : 1.1f);
                    voiceSource.pitch = p;
                    voiceSource.volume = cfgMuteStartupSound ? 0f : PerceptualGain(cfgStartupVolume);
                    voiceSource.Stop();
                    voiceSource.clip = c;
                    voiceSource.Play();
                    statusMessage = $"Testing startup sound (vol {cfgStartupVolume:F2}, pitch {p:F2})";
                }
            }
        }

        private static object GetField(object obj, string name)
        {
            if (obj == null) return null;
            var f = obj.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return f?.GetValue(obj);
        }

        private GameObject GetCurrentAvatarObject()
        {
            var loader = FindFirstObjectByType<VRMLoader>();
            if (loader != null)
            {
                var curr = GetField(loader, "currentModel") as GameObject;
                if (curr != null && curr.activeInHierarchy) return curr;
                var main = GetField(loader, "mainModel") as GameObject;
                if (main != null && main.activeInHierarchy) return main;
            }
            var animCtrl = FindFirstObjectByType<AvatarAnimatorController>();
            return animCtrl != null ? animCtrl.gameObject : null;
        }

        private Animator GetCurrentAvatarAnimator()
        {
            var go = GetCurrentAvatarObject();
            if (go != null)
            {
                var anim = go.GetComponentInChildren<Animator>();
                if (anim != null) return anim;
            }
            var ctrl = FindFirstObjectByType<AvatarAnimatorController>();
            return GetField(ctrl, "animator") as Animator;
        }

        private string lastSwitchedVrmName = "";

        private void CheckAutoHusbandoFromSettings()
        {
            if (!cfgAutoHusbando) return;
            try
            {
                string hint = lastSwitchedVrmName;
                if (string.IsNullOrEmpty(hint))
                {
                    // Check loaded avatar material/mesh names first (always up to date!)
                    var av = GetCurrentAvatarObject();
                    if (av != null)
                    {
                        foreach (var r in av.GetComponentsInChildren<Renderer>(true))
                        {
                            if (r == null) continue;
                            if (r.gameObject.name.IndexOf("okarun", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                r.gameObject.name.IndexOf("momo", StringComparison.OrdinalIgnoreCase) >= 0)
                            { hint = r.gameObject.name; break; }
                            if (r.sharedMaterials != null)
                            {
                                foreach (var m in r.sharedMaterials)
                                {
                                    if (m != null && (m.name.IndexOf("okarun", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                      m.name.IndexOf("momo", StringComparison.OrdinalIgnoreCase) >= 0))
                                    { hint = m.name; break; }
                                }
                            }
                            if (!string.IsNullOrEmpty(hint)) break;
                        }
                    }
                }
                if (string.IsNullOrEmpty(hint))
                {
                    string settingsFile = Path.Combine(Application.persistentDataPath, "settings.json");
                    if (File.Exists(settingsFile))
                    {
                        string txt = File.ReadAllText(settingsFile);
                        int idx = txt.IndexOf("\"selectedModelPath\"", StringComparison.OrdinalIgnoreCase);
                        if (idx >= 0)
                        {
                            int q1 = txt.IndexOf('"', idx + 20);
                            int q2 = q1 >= 0 ? txt.IndexOf('"', q1 + 1) : -1;
                            if (q1 >= 0 && q2 > q1) hint = txt.Substring(q1 + 1, q2 - q1 - 1);
                        }
                    }
                }
                if (string.IsNullOrEmpty(hint)) return;
                string lower = hint.ToLowerInvariant();
                bool shouldBeMale = MaleKeywords.Any(k => lower.Contains(k));
                ApplyHusbandoState(shouldBeMale);
            }
            catch { }
        }

        // Which of our characters a loaded model is, read from the model itself. Null for anyone else's model.
        private static string ModelKind(GameObject av)
        {
            foreach (var r in av.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r.sharedMaterials == null) continue;
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) continue;
                    string n = m.name.ToLowerInvariant();
                    if (n.Contains("turbogranny")) return "cat";
                    if (n.Contains("okarun")) return n.Contains("turbo") ? "turbo" : "okarun";
                    if (n.Contains("momo")) return "momo";
                }
            }
            return null;
        }

        private GameObject movementAvatar;
        private string movementKind;
        private AvatarAnimatorController movementCtrl;
        private Animator movementAnim;
        private readonly List<(int hash, AnimatorControllerParameterType type)> sitIndexParams = new List<(int, AnimatorControllerParameterType)>();

        // The animator clip is "sit 1", while the plugin stores "sit1".
        private static bool IsPlainSit(string name) =>
            string.Equals(name, "sit1", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(name, "sit 1", StringComparison.OrdinalIgnoreCase);

        private static bool IsFeminineSitClip(string clipName)
        {
            if (string.IsNullOrEmpty(clipName)) return false;
            return clipName.Equals("PET_SIT_01", StringComparison.OrdinalIgnoreCase)
                || clipName.Equals("PET_SIT_02", StringComparison.OrdinalIgnoreCase)
                || clipName.Equals("PET_SIT_03", StringComparison.OrdinalIgnoreCase)
                || clipName.Equals("PET_SIT_04", StringComparison.OrdinalIgnoreCase)
                || clipName.Equals("PET_SIT_05", StringComparison.OrdinalIgnoreCase);
        }

        // Our characters always move as themselves: Momo female, everyone else male, whatever Mate's own
        // toggle says. Other people's models keep Mate's setting.
        private void KeepOwnMovements(GameObject av)
        {
            if (av != movementAvatar)
            {
                bool wasOurs = movementKind != null;
                activeSitClipKey = "";
                lockedLFootPoseKey = lockedRFootPoseKey = "";
                crossedIdleTime = crossedIdleWeight = 0f;
                movementAvatar = av;
                movementKind = ModelKind(av);
                catEyeMaterial = catMouthMaterial = null;
                catBlinkOverlay = null;
                catEyeOffset = catMouthOffset = Vector2.zero;
                if (movementKind == "cat")
                    catBlinkOverlay = av.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                        .FirstOrDefault(r => r.name.IndexOf("BlinkOverlay", StringComparison.OrdinalIgnoreCase) >= 0);
                movementCtrl = av.GetComponentInChildren<AvatarAnimatorController>(true) ?? FindFirstObjectByType<AvatarAnimatorController>();
                movementAnim = GetCurrentAvatarAnimator();
                hasWalkLeft = hasWalkRight = false;
                walkReleaseTime = _turboHunchBlend = _maleSitHandsBlend = 0f;
                _wasInMaleSit1 = false;
                sitIndexParams.Clear();
                if (movementAnim != null)
                {
                    foreach (var p in movementAnim.parameters)
                    {
                        if (p.type == AnimatorControllerParameterType.Bool)
                        {
                            hasWalkLeft |= p.name == "WalkLeft";
                            hasWalkRight |= p.name == "WalkRight";
                        }
                        if ((p.type == AnimatorControllerParameterType.Float || p.type == AnimatorControllerParameterType.Int) &&
                            p.name.IndexOf("Sit", StringComparison.OrdinalIgnoreCase) >= 0 &&
                            p.name.IndexOf("Index", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            sitIndexParams.Add((p.nameHash, p.type));
                        }
                    }
                    if (sitIndexParams.Count == 0)
                        sitIndexParams.Add((Animator.StringToHash("WindowSitIndex"), AnimatorControllerParameterType.Float));
                }
                if (movementKind == null && wasOurs && movementCtrl != null && SaveLoadHandler.Instance != null)
                    movementCtrl.enableHusbandoMode = SaveLoadHandler.Instance.data.enableHusbandoMode;
                // Loaded from Mate's own library: forget the character we switched to earlier, or this one gets its voice, faces and animations
                if (movementKind != null && lastSwitchedVrmName != "" && GetActiveCharacterKey() != movementKind) lastSwitchedVrmName = "";
                DandadanBootstrap.Log($"Movements: {movementKind ?? "other model"}");
            }
            if (movementKind != null && movementCtrl != null) movementCtrl.enableHusbandoMode = movementKind != "momo";
            // Mate has no male sitting poses. Of its sits only 4 (sit1) and 5 (PET_SIT_06, propped on an arm) suit Okarun;
            // Turbo Granny Cat uses ONLY 4 (sit1) so she never lies sideways (PET_SIT_06) and clips behind the taskbar.
            if (movementKind != null && movementKind != "momo" && movementAnim != null)
            {
                bool catOnlySit1 = (movementKind == "cat");
                for (int i = 0; i < sitIndexParams.Count; i++)
                {
                    var sp = sitIndexParams[i];
                    if (sp.type == AnimatorControllerParameterType.Float)
                    {
                        float sit = movementAnim.GetFloat(sp.hash);
                        if (catOnlySit1) { if (sit != 4f) movementAnim.SetFloat(sp.hash, 4f); }
                        else if (sit != 4f && sit != 5f) movementAnim.SetFloat(sp.hash, 4f + (Mathf.Abs((int)sit) % 2));
                    }
                    else
                    {
                        int sit = movementAnim.GetInteger(sp.hash);
                        if (catOnlySit1) { if (sit != 4) movementAnim.SetInteger(sp.hash, 4); }
                        else if (sit != 4 && sit != 5) movementAnim.SetInteger(sp.hash, 4 + (Mathf.Abs(sit) % 2));
                    }
                }
                // Fallback if Mate's taskbar sit or a restored PlayableGraph enters a blocked sit clip
                bool blockedSit = IsFeminineSitClip(activeSitClipKey) || (catOnlySit1 && string.Equals(activeSitClipKey, "PET_SIT_06", StringComparison.OrdinalIgnoreCase));
                if (!mainCompassRunner.Active && blockedSit)
                {
                    RefreshMateAnimClips(movementAnim);
                    var safeClip = cachedMateClips.FirstOrDefault(c => IsPlainSit(c.name))
                                ?? cachedMateClips.FirstOrDefault(c => c.name.Equals("PET_SIT_06", StringComparison.OrdinalIgnoreCase));
                    if (safeClip != null)
                    {
                        PlayClipOnMain(safeClip, null, true);
                        activeSitClipKey = IsPlainSit(safeClip.name) ? "sit1" : safeClip.name;
                    }
                }
            }
        }

        private float _claspedHandBlend = 0f;
        private float _turboHunchBlend = 0f;
        private float _maleSitHandsBlend = 0f;
        private bool _wasInMaleSit1 = false;
        private int _maleSitVariant = -1; // 0 hands on knees, 1 lean back, 2 arms crossed, 3 hunched

        // MateEngine's Husbando idle clasps both hands in front of the waist, causing Okarun's larger stylized
        // anime hands to clip through each other. Smoothly spread his arms slightly and layer his left hand
        // cleanly IN FRONT OF / OVER his right hand whenever they get too close.
        private void SeparateClaspedHands(GameObject av, Animator anim)
        {
            if (av == null || anim == null || !anim.isHuman || mainCompassRunner.Active || avatarHidden || hiddenByFullscreen)
            {
                _claspedHandBlend = 0f;
                return;
            }
            if (movementKind != "okarun" && movementKind != "turbo")
            {
                _claspedHandBlend = 0f;
                return;
            }

            var lHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            var rHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            var lUpper = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var lLower = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            var rUpper = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var rLower = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            if (lHand == null || rHand == null || lUpper == null || rUpper == null) return;

            float scale = Mathf.Max(0.05f, av.transform.lossyScale.y);
            float unscaledDist = Vector3.Distance(lHand.position, rHand.position) / scale;
            // Activate smoothly when wrists come within 24cm (since Okarun's stylized hands/fingers extend ~14cm past the wrist)
            float targetW = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((0.24f - unscaledDist) / 0.12f));
            _claspedHandBlend = Mathf.MoveTowards(_claspedHandBlend, targetW, Time.deltaTime * 6f);
            if (_claspedHandBlend <= 0.001f) return;

            float w = _claspedHandBlend;
            Vector3 avRight = av.transform.right;
            Vector3 avFwd = av.transform.forward;

            // Left hand is naturally in front in this idle: bring left arm cleanly forward/over, tuck right arm back/under, spread both slightly outward, and lift right hand slightly
            lUpper.rotation = Quaternion.AngleAxis(-10.5f * w, avRight) * Quaternion.AngleAxis(-5.5f * w, avFwd) * lUpper.rotation;
            rUpper.rotation = Quaternion.AngleAxis(6.5f * w, avRight) * Quaternion.AngleAxis(5.5f * w, avFwd) * rUpper.rotation;
            if (lLower != null)
                lLower.rotation = Quaternion.AngleAxis(-6.0f * w, avRight) * lLower.rotation;
            if (rLower != null)
                rLower.rotation = Quaternion.AngleAxis(-7.5f * w, avFwd) * rLower.rotation;
        }

        // Signature Turbo Okarun brooding hunched-over standing posture (Turbo Okarun outfits only, standing idle).
        private bool hasWalkLeft, hasWalkRight;
        private float walkReleaseTime;

        // AvatarLocomotionController clears its bool before the outgoing clip
        // finishes. Cover both sides of the crossfade, including manual clips.
        private bool InWalk(Animator anim)
        {
            if (anim == null || !anim.isHuman || anim.layerCount == 0) return false;
            bool Striding(string name) => name != null &&
                (name.IndexOf("walk", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 name.IndexOf("run_", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 name.StartsWith("run", StringComparison.OrdinalIgnoreCase));
            bool WalkClip()
            {
                foreach (var c in anim.GetCurrentAnimatorClipInfo(0))
                    if (c.clip != null && Striding(c.clip.name)) return true;
                return false;
            }
            bool moving = (hasWalkLeft && anim.GetBool("WalkLeft")) ||
                          (hasWalkRight && anim.GetBool("WalkRight")) ||
                          ((mainCompassRunner.Active || mainGraphActive) && Striding(manualAnimClipName));
            if (!moving) moving = WalkClip();
            if (moving) walkReleaseTime = Time.unscaledTime + 0.12f;
            return moving || Time.unscaledTime < walkReleaseTime;
        }

        private void ApplyTurboOkarunHunch(GameObject av, Animator anim)
        {
            bool shouldHunch = false;
            if (av != null && anim != null && anim.isHuman && movementKind == "turbo" &&
                !mainCompassRunner.Active && !mainGraphActive && !fallAnimRunning &&
                !avatarHidden && !hiddenByFullscreen && string.IsNullOrEmpty(activeSitClipKey))
            {
                bool dragging = false;
                var wh = GetCachedWh();
                if (wh != null && GetField(wh, "wasDragging") is bool wd && wd) dragging = true;
                if (!dragging) shouldHunch = true;
            }

            _turboHunchBlend = Mathf.MoveTowards(_turboHunchBlend, shouldHunch ? 1f : 0f, Time.deltaTime * 3.2f);
            if (_turboHunchBlend <= 0.001f || av == null || anim == null) return;

            float w = Mathf.SmoothStep(0f, 1f, _turboHunchBlend);
            Vector3 avRight = av.transform.right;
            Vector3 avUp = av.transform.up;

            // Forward slump through Spine -> Chest -> UpperChest (in Unity LH, +deg around +avRight pitches +Y forward toward +Z)
            var spine = anim.GetBoneTransform(HumanBodyBones.Spine);
            var chest = anim.GetBoneTransform(HumanBodyBones.Chest);
            var uChest = anim.GetBoneTransform(HumanBodyBones.UpperChest);
            var lSh = anim.GetBoneTransform(HumanBodyBones.LeftShoulder);
            var rSh = anim.GetBoneTransform(HumanBodyBones.RightShoulder);
            var neck = anim.GetBoneTransform(HumanBodyBones.Neck);
            var head = anim.GetBoneTransform(HumanBodyBones.Head);

            if (spine != null) spine.rotation = Quaternion.AngleAxis(8.0f * w, avRight) * spine.rotation;
            if (chest != null) chest.rotation = Quaternion.AngleAxis(9.0f * w, avRight) * chest.rotation;
            if (uChest != null) uChest.rotation = Quaternion.AngleAxis(5.0f * w, avRight) * uChest.rotation;

            // Roll shoulders slightly forward for the iconic depressed/slouched silhouette
            if (lSh != null) lSh.rotation = Quaternion.AngleAxis(8.0f * w, avUp) * Quaternion.AngleAxis(4.0f * w, avRight) * lSh.rotation;
            if (rSh != null) rSh.rotation = Quaternion.AngleAxis(-8.0f * w, avUp) * Quaternion.AngleAxis(4.0f * w, avRight) * rSh.rotation;

            // Counter-pitch neck & head back so he glares straight ahead from under his brow
            if (neck != null) neck.rotation = Quaternion.AngleAxis(-7.0f * w, avRight) * neck.rotation;
            if (head != null) head.rotation = Quaternion.AngleAxis(-11.0f * w, avRight) * head.rotation;
        }

        // Universal limb, sit, stand, and pick-up guard for TurboGranny_Cat across all MateEngine human animations:
        // - Picked up (dragging): upright facing camera (never shows top of head!), head tilted slightly up so face is clear,
        //   arms & legs dangling downward with a cute wiggle.
        // - Sitting: clean dedicated cat-sitting pose on top of the taskbar/window edge (no twisted human sit1 limbs or split coin!).
        // - Standing: straight short cat legs (zero bent knees!) and paws clear of belly/gold coin.
        private static Quaternion SampleLoopQ(Quaternion[] k, float u)
        {
            int n = k.Length;
            float f = (u - Mathf.Floor(u)) * n;
            int i0 = ((int)f) % n;
            int i1 = (i0 + 1) % n;
            return Quaternion.Slerp(k[i0], k[i1], f - Mathf.Floor(f));
        }

        private static readonly Quaternion[] _catGrab0Spine = {
            new Quaternion(0.59519f, -0.03250f, 0.01271f, 0.80283f), new Quaternion(0.60757f, -0.02221f, 0.00908f, 0.79390f),
            new Quaternion(0.61980f, 0f, 0f, 0.78476f), new Quaternion(0.61211f, 0.02216f, -0.00921f, 0.79041f),
            new Quaternion(0.59519f, 0.03250f, -0.01271f, 0.80283f), new Quaternion(0.57838f, 0.02253f, -0.00827f, 0.81541f),
            new Quaternion(0.57074f, 0f, 0f, 0.82113f), new Quaternion(0.58304f, -0.02248f, 0.00840f, 0.81209f)
        };
        private static readonly Quaternion[] _catGrab0Head = {
            new Quaternion(-0.32537f, 0.03300f, 0.01136f, 0.94494f), new Quaternion(-0.33816f, 0.01669f, 0.02453f, 0.94062f),
            new Quaternion(-0.34999f, -0.01222f, 0.03269f, 0.93610f), new Quaternion(-0.34179f, -0.03075f, 0.01432f, 0.93916f),
            new Quaternion(-0.32537f, -0.03300f, -0.01136f, 0.94494f), new Quaternion(-0.30887f, -0.01542f, -0.03022f, 0.95050f),
            new Quaternion(-0.30052f, 0.01049f, -0.03328f, 0.95314f), new Quaternion(-0.31263f, 0.02825f, -0.00906f, 0.94941f)
        };
        private static readonly Quaternion[] _catGrab0LArm = {
            new Quaternion(0.84319f, 0.11480f, -0.34197f, 0.39863f), new Quaternion(0.82367f, 0.13142f, -0.40623f, 0.37319f),
            new Quaternion(0.75722f, 0.16215f, -0.53211f, 0.34233f), new Quaternion(0.68092f, 0.14740f, -0.56527f, 0.44168f),
            new Quaternion(0.65431f, 0.16073f, -0.49266f, 0.55076f), new Quaternion(0.70241f, 0.15494f, -0.39165f, 0.57378f),
            new Quaternion(0.75817f, 0.11856f, -0.28654f, 0.57360f), new Quaternion(0.80972f, 0.11541f, -0.30733f, 0.48640f)
        };
        private static readonly Quaternion[] _catGrab0LFore = {
            new Quaternion(0.03367f, -0.13504f, -0.23957f, 0.96085f), new Quaternion(0.03925f, -0.17796f, -0.21177f, 0.96018f),
            new Quaternion(0.03519f, -0.22218f, -0.15243f, 0.96237f), new Quaternion(0.01922f, -0.19737f, -0.09501f, 0.97553f),
            new Quaternion(0.00971f, -0.13883f, -0.06908f, 0.98786f), new Quaternion(0.00771f, -0.07917f, -0.09662f, 0.99214f),
            new Quaternion(0.00819f, -0.05169f, -0.15622f, 0.98633f), new Quaternion(0.02064f, -0.09360f, -0.21438f, 0.97204f)
        };
        private static readonly Quaternion[] _catGrab0RArm = {
            new Quaternion(0.65431f, -0.16073f, 0.49266f, 0.55076f), new Quaternion(0.69464f, -0.06016f, 0.48244f, 0.53020f),
            new Quaternion(0.77027f, 0.07978f, 0.40028f, 0.49000f), new Quaternion(0.83633f, 0.05254f, 0.32526f, 0.43818f),
            new Quaternion(0.84319f, -0.11480f, 0.34197f, 0.39863f), new Quaternion(0.77019f, -0.25792f, 0.38367f, 0.43941f),
            new Quaternion(0.68443f, -0.34704f, 0.44977f, 0.45698f), new Quaternion(0.66799f, -0.27016f, 0.50151f, 0.47884f)
        };
        private static readonly Quaternion[] _catGrab0RFore = {
            new Quaternion(0.00971f, 0.13883f, 0.06908f, 0.98786f), new Quaternion(0.01766f, 0.18138f, 0.09531f, 0.97862f),
            new Quaternion(0.03519f, 0.22218f, 0.15243f, 0.96237f), new Quaternion(0.04271f, 0.19365f, 0.21110f, 0.95714f),
            new Quaternion(0.03367f, 0.13504f, 0.23957f, 0.96085f), new Quaternion(0.01713f, 0.07768f, 0.21469f, 0.97344f),
            new Quaternion(0.00819f, 0.05169f, 0.15622f, 0.98633f), new Quaternion(0.00929f, 0.09539f, 0.09649f, 0.99071f)
        };
        private static readonly Quaternion[] _catGrab0LUpLeg = {
            new Quaternion(-0.16258f, -0.07198f, -0.11676f, 0.97711f), new Quaternion(-0.04226f, -0.08463f, -0.10638f, 0.98982f),
            new Quaternion(0.07870f, -0.09602f, -0.09442f, 0.98776f), new Quaternion(0.00312f, -0.08906f, -0.10207f, 0.99078f),
            new Quaternion(-0.16258f, -0.07198f, -0.11676f, 0.97711f), new Quaternion(-0.32372f, -0.05288f, -0.12816f, 0.93594f),
            new Quaternion(-0.39421f, -0.04367f, -0.13216f, 0.90842f), new Quaternion(-0.28049f, -0.05826f, -0.12539f, 0.94985f)
        };
        private static readonly Quaternion[] _catGrab0LLeg = {
            new Quaternion(0.29233f, 0.00331f, 0.00325f, 0.95630f), new Quaternion(0.26615f, 0.00301f, 0.00296f, 0.96392f),
            new Quaternion(0.20789f, 0.00235f, 0.00231f, 0.97815f), new Quaternion(0.14887f, 0.00169f, 0.00166f, 0.98885f),
            new Quaternion(0.12185f, 0.00138f, 0.00136f, 0.99255f), new Quaternion(0.14887f, 0.00169f, 0.00166f, 0.98885f),
            new Quaternion(0.20789f, 0.00235f, 0.00231f, 0.97815f), new Quaternion(0.26615f, 0.00301f, 0.00296f, 0.96392f)
        };
        private static readonly Quaternion[] _catGrab0RUpLeg = {
            new Quaternion(0.13028f, 0.10047f, 0.08885f, 0.98236f), new Quaternion(0.00961f, 0.08967f, 0.10144f, 0.99075f),
            new Quaternion(-0.11121f, 0.07754f, 0.11251f, 0.98436f), new Quaternion(-0.03578f, 0.08527f, 0.10578f, 0.99008f),
            new Quaternion(0.13028f, 0.10047f, 0.08885f, 0.98236f), new Quaternion(0.29268f, 0.11284f, 0.06942f, 0.94699f),
            new Quaternion(0.36404f, 0.11742f, 0.05990f, 0.92201f), new Quaternion(0.24902f, 0.10976f, 0.07493f, 0.95934f)
        };
        private static readonly Quaternion[] _catGrab0RLeg = {
            new Quaternion(0.12185f, -0.00138f, -0.00136f, 0.99255f), new Quaternion(0.14887f, -0.00169f, -0.00166f, 0.98885f),
            new Quaternion(0.20789f, -0.00235f, -0.00231f, 0.97815f), new Quaternion(0.26615f, -0.00301f, -0.00296f, 0.96392f),
            new Quaternion(0.29233f, -0.00331f, -0.00325f, 0.95630f), new Quaternion(0.26615f, -0.00301f, -0.00296f, 0.96392f),
            new Quaternion(0.20789f, -0.00235f, -0.00231f, 0.97815f), new Quaternion(0.14887f, -0.00169f, -0.00166f, 0.98885f)
        };
        private static readonly Quaternion[] _catGrab0Coin = {
            new Quaternion(-0.48104f, -0.01740f, 0.03025f, 0.87601f), new Quaternion(-0.45032f, -0.01123f, 0.02120f, 0.89255f),
            new Quaternion(-0.41901f, 0f, 0f, 0.90798f), new Quaternion(-0.43859f, 0.01095f, -0.02135f, 0.89836f),
            new Quaternion(-0.48104f, 0.01740f, -0.03025f, 0.87601f), new Quaternion(-0.52268f, 0.01295f, -0.02020f, 0.85219f),
            new Quaternion(-0.54130f, 0f, 0f, 0.84083f), new Quaternion(-0.51148f, -0.01268f, 0.02037f, 0.85896f)
        };
        private static readonly Quaternion[] _catGrab0Bell = {
            new Quaternion(-0.30628f, -0.00133f, 0.04360f, 0.95094f), new Quaternion(-0.28143f, -0.00013f, 0.02999f, 0.95911f),
            new Quaternion(-0.25634f, 0f, 0f, 0.96659f), new Quaternion(-0.27200f, -0.00017f, -0.02999f, 0.96183f),
            new Quaternion(-0.30628f, 0.00133f, -0.04360f, 0.95094f), new Quaternion(-0.34048f, 0.00199f, -0.02993f, 0.93977f),
            new Quaternion(-0.35597f, 0f, 0f, 0.93450f), new Quaternion(-0.33124f, -0.00170f, 0.02995f, 0.94307f)
        };

        private static void ApplyCatPunch(Transform upper, Transform lower, Transform paw, float side, float swing)
        {
            // Stay curled through the crossover, then extend the elbow late in the stroke.
            float reach = .5f + .5f * side * swing;
            float extend = reach * reach;
            // Counter the forward lean of the chest before lifting the paw past the cheek.
            upper.localRotation = Quaternion.Euler(-6f - 40f * reach, 0f, 0f)
                * Quaternion.Euler(0f, side * (27f - 14f * reach), side * (63f - 90f * reach));
            if (lower != null) lower.localRotation = Quaternion.Euler(0f, side * (42f - 33f * extend), side * (18f - 22f * extend));
            if (paw != null) paw.localRotation = Quaternion.identity;
        }

        private void GuardCatLimbs(GameObject av, Animator anim, bool walking)
        {
            _catIsDragging = false;
            if (av == null || anim == null || !anim.isHuman || movementKind != "cat" || avatarHidden || hiddenByFullscreen) return;

            var hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            var spine = anim.GetBoneTransform(HumanBodyBones.Spine);
            var chest = anim.GetBoneTransform(HumanBodyBones.Chest);
            var neck = anim.GetBoneTransform(HumanBodyBones.Neck);
            var head = anim.GetBoneTransform(HumanBodyBones.Head);
            var lUpper = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var lLower = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            var lHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            var rUpper = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var rLower = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var rHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            var lUpLeg = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            var lLoLeg = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            var rUpLeg = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            var rLoLeg = anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            if (hips == null || lUpper == null || rUpper == null) return;

            // Check if user is currently picking up / dragging Turbo Granny
            bool isDragging = false;
            try
            {
                var ctrlDrag = GetCachedAnimCtrl();
                if (ctrlDrag != null && GetField(ctrlDrag, "isDraggingParam") is int dragHash && anim.GetBool(dragHash))
                    isDragging = true;
                if (!isDragging)
                {
                    var whDrag = GetCachedWh();
                    if (whDrag != null && GetField(whDrag, "wasDragging") is bool wd && wd)
                        isDragging = true;
                }
            }
            catch { }
            if (_catPreviewGrab) isDragging = true;
            if (isDragging && !_wasCatDragging)
                _catGrabVariant = (_catGrabVariant + 1) % 2;
            _wasCatDragging = isDragging;
            _catIsDragging = isDragging;

            bool sitting = !isDragging && !string.IsNullOrEmpty(activeSitClipKey);
            if (sitting && !_wasCatSitting)
                _catSitVariant = (_catSitVariant + 1) % 3;
            _wasCatSitting = sitting;

            bool fightGrab = isDragging && (_catGrabVariant == 1);
            float t = Time.time;
            float breath = NaturalBreathWave(t, 2.8f);
            float freq = fightGrab ? 18.5f : 13.0f;
            float beat = t * freq + .5f * Mathf.Sin(t * 4.5f);
            float kick = Mathf.Sin(beat * .83f + .7f);

            // Reset Cat_Coin / Cat_Bell (direct children of Character1_Spine1 / Chest) unless overridden by a specific pose
            var catCoin = chest != null ? chest.Find("Cat_Coin") : null;
            var catBell = chest != null ? chest.Find("Cat_Bell") : null;
            if (catCoin != null)
            {
                if (!_catCoinRestPosValid || _catCoinRestAv != av)
                {
                    _catCoinRestPos = catCoin.localPosition;
                    _catCoinRestAv = av;
                    _catCoinRestPosValid = true;
                }
                catCoin.localPosition = _catCoinRestPos;
                catCoin.localRotation = Quaternion.identity;
            }
            if (catBell != null) catBell.localRotation = Quaternion.identity;

            // Grab Variant 0 (Eye 3 > <): User's custom 24-frame scruff-held dangling flail loop from pose_turbogranny_grab_eyescrunch_base1.blend!
            if (isDragging && !fightGrab)
            {
                float u = t * 1.35f; // snappy ~0.74s loop cycle matching 24fps Blender feel
                var cam0 = Camera.main;
                Quaternion facing0 = cam0 != null ? Quaternion.LookRotation(-cam0.transform.forward, cam0.transform.up) : Quaternion.identity;
                Quaternion userRot0 = Quaternion.Euler(cfgCatGrabRotX, cfgCatGrabRotY, cfgCatGrabRotZ);
                hips.rotation = facing0 * userRot0 * new Quaternion(-0.09842f, 0f, 0f, 0.99515f);
                if (spine != null) spine.localRotation = SampleLoopQ(_catGrab0Spine, u);
                if (chest != null) chest.localRotation = new Quaternion(0.25834f, 0f, 0f, 0.96605f);
                if (neck != null) neck.localRotation = new Quaternion(-0.16928f, 0f, 0f, 0.98557f);
                if (head != null) head.localRotation = SampleLoopQ(_catGrab0Head, u);
                lUpper.localRotation = SampleLoopQ(_catGrab0LArm, u);
                if (lLower != null) lLower.localRotation = SampleLoopQ(_catGrab0LFore, u);
                if (lHand != null) lHand.localRotation = Quaternion.identity;
                rUpper.localRotation = SampleLoopQ(_catGrab0RArm, u);
                if (rLower != null) rLower.localRotation = SampleLoopQ(_catGrab0RFore, u);
                if (rHand != null) rHand.localRotation = Quaternion.identity;
                if (lUpLeg != null) lUpLeg.localRotation = SampleLoopQ(_catGrab0LUpLeg, u);
                if (lLoLeg != null) lLoLeg.localRotation = SampleLoopQ(_catGrab0LLeg, u);
                if (rUpLeg != null) rUpLeg.localRotation = SampleLoopQ(_catGrab0RUpLeg, u);
                if (rLoLeg != null) rLoLeg.localRotation = SampleLoopQ(_catGrab0RLeg, u);
                if (catCoin != null) catCoin.localRotation = SampleLoopQ(_catGrab0Coin, u);
                if (catBell != null) catBell.localRotation = SampleLoopQ(_catGrab0Bell, u);
                var lfG = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                var rfG = anim.GetBoneTransform(HumanBodyBones.RightFoot);
                if (lfG != null) lfG.localRotation = Quaternion.identity;
                if (rfG != null) rfG.localRotation = Quaternion.identity;
                return;
            }

            // Sit Variant 0: Crossed-legs lean-back braced on both paws (from pose_turbogranny_crossed_legs_sitting2.blend)
            if (sitting && _catSitVariant == 0)
            {
                // Lower hips so both braced palms sit 100% flush ON TOP of the taskbar while crossed legs drape over the edge!
                hips.localPosition = new Vector3(0f, GetCanonicalSeatY("TurboGranny") - 0.030f, 0.06756f);
                hips.localRotation = new Quaternion(-0.31614f, 0f, 0f, 0.94871f);
                if (spine != null) spine.localRotation = new Quaternion(-0.23812f, 0f, 0f, 0.97123f) * Quaternion.Euler(-2.8f * breath, 0f, 0f);
                if (chest != null) chest.localRotation = new Quaternion(0.31088f, 0f, 0f, 0.95045f) * Quaternion.Euler(-2.6f * breath, 0f, 0f);
                if (neck != null) neck.localRotation = Quaternion.identity;
                if (head != null) head.localRotation = new Quaternion(0.29738f, 0f, 0f, 0.95476f) * Quaternion.Euler(2.0f * breath, Mathf.Sin(t * 0.65f) * 3.0f, 0f);

                // Natural -26 deg tilt + 1.2cm forward offset keeps coin cleanly resting on top of her belly (AO stain removed!)
                if (catCoin != null)
                {
                    catCoin.localPosition = _catCoinRestPos + new Vector3(0f, 0f, 0.012f);
                    catCoin.localRotation = Quaternion.Euler(-26f + 3.2f * breath, 0f, 0f);
                }
                if (catBell != null) catBell.localRotation = Quaternion.Euler(-8f + 2.2f * breath, 0f, 0f);

                lUpper.localRotation = new Quaternion(0.19649f, -0.36007f, 0.30663f, 0.85891f);
                if (lLower != null) lLower.localRotation = Quaternion.identity;
                if (lHand != null) lHand.localRotation = new Quaternion(0.29876f, -0.37149f, -0.27852f, 0.83376f);

                rUpper.localRotation = new Quaternion(0.19187f, 0.39982f, -0.34176f, 0.82857f);
                if (rLower != null) rLower.localRotation = Quaternion.identity;
                if (rHand != null) rHand.localRotation = new Quaternion(0.23974f, 0.39794f, 0.29834f, 0.83376f);

                // Crossed legs with a subtle relaxed bounce on the top crossed leg
                float legBob = Mathf.Sin(t * 1.7f) * 3.0f;
                if (lUpLeg != null) lUpLeg.localRotation = new Quaternion(-0.40781f, 0.11685f, 0.21743f, 0.87907f);
                if (lLoLeg != null) lLoLeg.localRotation = Quaternion.identity;
                if (rUpLeg != null) rUpLeg.localRotation = new Quaternion(-0.64510f, -0.16719f, -0.16737f, 0.72655f) * Quaternion.Euler(legBob, 0f, 0f);
                if (rLoLeg != null) rLoLeg.localRotation = Quaternion.identity;
                var lfC = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                var rfC = anim.GetBoneTransform(HumanBodyBones.RightFoot);
                if (lfC != null) lfC.localRotation = new Quaternion(-0.17226f, 0.07784f, -0.27478f, 0.94274f);
                if (rfC != null) rfC.localRotation = Quaternion.identity;
                return;
            }

            // Sit Variant 1: Laying-down lounging sitting pose (exact Unity quaternions from pose_turbogranny_laying_base1.blend)
            if (sitting && _catSitVariant == 1)
            {
                hips.localPosition = new Vector3(0f, GetCanonicalSeatY("TurboGranny") + 0.0644f, 0.06756f);
                hips.localRotation = new Quaternion(-0.14773f, 0.20656f, -0.56265f, 0.78673f);
                if (spine != null) spine.localRotation = new Quaternion(0.13469f, -0.04600f, 0f, 0.98982f) * Quaternion.Euler(-3.4f * breath, 0f, 0f);
                if (chest != null) chest.localRotation = Quaternion.Euler(-2.6f * breath, 0f, 0f);
                if (neck != null) neck.localRotation = new Quaternion(0.20366f, -0.09324f, 0.19155f, 0.95558f);
                if (head != null) head.localRotation = Quaternion.Euler(2.0f * breath, Mathf.Sin(t * 0.6f) * 2.5f, 0f);
                if (catCoin != null) catCoin.localRotation = Quaternion.Euler(3.0f * breath, 0f, 0f);
                if (catBell != null) catBell.localRotation = Quaternion.Euler(2.0f * breath, 0f, 0f);

                lUpper.localRotation = new Quaternion(0.02664f, 0f, 0.53220f, 0.84620f) * Quaternion.Euler(0f, 0f, -3.5f * breath);
                if (lLower != null) lLower.localRotation = new Quaternion(0.49073f, 0.01514f, 0.07559f, 0.86790f);
                if (lHand != null) lHand.localRotation = Quaternion.identity;

                rUpper.localRotation = new Quaternion(0.19663f, -0.27938f, 0.51456f, 0.78646f);
                if (rLower != null) rLower.localRotation = new Quaternion(0f, 0f, 0.11365f, 0.99352f);
                if (rHand != null) rHand.localRotation = Quaternion.identity;

                if (lUpLeg != null) lUpLeg.localRotation = new Quaternion(-0.35823f, 0.16918f, 0.10272f, 0.91241f);
                if (lLoLeg != null) lLoLeg.localRotation = Quaternion.identity;
                if (rUpLeg != null) rUpLeg.localRotation = new Quaternion(0f, 0f, -0.15870f, 0.98733f);
                if (rLoLeg != null) rLoLeg.localRotation = new Quaternion(0.12323f, -0.00128f, 0f, 0.99238f) * Quaternion.Euler(Mathf.Sin(t * 1.5f) * 3.0f, 0f, 0f);
                var lfL = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                var rfL = anim.GetBoneTransform(HumanBodyBones.RightFoot);
                if (lfL != null) lfL.localRotation = Quaternion.identity;
                if (rfL != null) rfL.localRotation = Quaternion.identity;
                return;
            }

            // Sit Variant 2: User's angled 3/4 upright sit (exact Unity quaternions from pose_turbogranny_upright_sit_base1.blend)
            if (sitting && _catSitVariant == 2)
            {
                hips.localPosition = new Vector3(0f, GetCanonicalSeatY("TurboGranny") + 0.010f, 0.06756f);
                hips.localRotation = new Quaternion(-0.14855f, -0.14855f, -0.04904f, 0.97645f);
                if (spine != null) spine.localRotation = new Quaternion(-0.01790f, 0.02027f, 0.02405f, 0.99934f) * Quaternion.Euler(-3.4f * breath, 0f, 0f);
                if (chest != null) chest.localRotation = Quaternion.Euler(-2.6f * breath, 0f, 0f);
                if (neck != null) neck.localRotation = new Quaternion(0.21562f, 0.01670f, -0.00657f, 0.97631f);
                if (head != null) head.localRotation = new Quaternion(0.00228f, 0.10450f, -0.02170f, 0.99429f) * Quaternion.Euler(2.0f * breath, Mathf.Sin(t * 0.65f) * 2.5f, 0f);

                if (catCoin != null) catCoin.localRotation = Quaternion.Euler(-14f + 3.2f * breath, 0f, 0f);
                if (catBell != null) catBell.localRotation = Quaternion.Euler(-5f + 2.2f * breath, 0f, 0f);

                lUpper.localRotation = new Quaternion(0.13496f, -0.17138f, 0.48611f, 0.84623f) * Quaternion.Euler(0f, 0f, -3.8f * breath);
                if (lLower != null) lLower.localRotation = new Quaternion(0f, -0.08716f, 0f, 0.99619f);
                if (lHand != null) lHand.localRotation = new Quaternion(0.05721f, -0.04511f, 0.11985f, 0.99012f);

                rUpper.localRotation = new Quaternion(-0.13605f, 0.17276f, -0.49004f, 0.84351f) * Quaternion.Euler(0f, 0f, 3.8f * breath);
                if (rLower != null) rLower.localRotation = new Quaternion(0f, 0.08716f, 0f, 0.99619f);
                if (rHand != null) rHand.localRotation = new Quaternion(-0.01097f, 0.03875f, -0.11355f, 0.99272f);

                float kickU = Mathf.Sin(t * 1.6f) * 2.5f;
                if (lUpLeg != null) lUpLeg.localRotation = new Quaternion(-0.62565f, -0.08565f, -0.11264f, 0.76716f) * Quaternion.Euler(kickU * 0.4f, 0f, 0f);
                if (lLoLeg != null) lLoLeg.localRotation = new Quaternion(0.22492f, 0.00255f, 0.00250f, 0.97437f);
                if (rUpLeg != null) rUpLeg.localRotation = new Quaternion(-0.65565f, 0.10732f, 0.13870f, 0.73442f) * Quaternion.Euler(-kickU, 0f, 0f);
                if (rLoLeg != null) rLoLeg.localRotation = new Quaternion(0.22492f, -0.00255f, -0.00250f, 0.97437f);
                var lfU = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                var rfU = anim.GetBoneTransform(HumanBodyBones.RightFoot);
                if (lfU != null) lfU.localRotation = Quaternion.identity;
                if (rfU != null) rfU.localRotation = Quaternion.identity;
                return;
            }

            // While sitting, keep both paws relaxed down at her sides in a cozy 3/4 angled sit.
            if (sitting)
            {
                float armB = 1.8f * breath;
                lUpper.localRotation = Quaternion.Euler(10f, 14f, 44f - armB);
                rUpper.localRotation = Quaternion.Euler(10f, -14f, -44f + armB);
                if (lLower != null) lLower.localRotation = Quaternion.Euler(0f, 0f, 10f);
                if (rLower != null) rLower.localRotation = Quaternion.Euler(0f, 0f, -10f);
                if (lHand != null) lHand.localRotation = Quaternion.identity;
                if (rHand != null) rHand.localRotation = Quaternion.identity;
            }
            else if (fightGrab)
            {
                // Eye 7. Hips lead each shoulder, then the hanging ornaments trail the strike.
                float swing = Mathf.Sin(beat);
                float drive = Mathf.Sin(beat + .35f);
                float impact = -Mathf.Cos(2f * beat - .35f);
                var cam = Camera.main;
                Quaternion facing = cam != null ? Quaternion.LookRotation(-cam.transform.forward, cam.transform.up) : Quaternion.identity;
                Quaternion grab = Quaternion.Euler(cfgCatGrab1RotX, cfgCatGrab1RotY, cfgCatGrab1RotZ);
                hips.rotation = facing * grab * Quaternion.Euler(9f + 1.8f * impact, 5f * drive, -3f * drive);
                // Absolute bind-relative offset prevents drift when the preview is left on.
                hips.localPosition = CatBindHips + hips.localRotation * new Vector3(-.009f * drive, .004f * impact, .005f * impact);
                float lean = 15f + 3f * kick + 2f * impact;
                if (spine != null) spine.localRotation = Quaternion.Euler(lean, 6f * drive, -2f * drive);
                if (chest != null) chest.localRotation = Quaternion.Euler(10f + 2f * impact, 8f * swing, -3f * swing);
                if (neck != null) neck.localRotation = Quaternion.identity;
                if (head != null) head.localRotation = Quaternion.Euler(-13f - lean - 3f * impact, -9f * swing + 3f * kick, 4f * swing);
                ApplyCatPunch(lUpper, lLower, lHand, 1f, swing);
                ApplyCatPunch(rUpper, rLower, rHand, -1f, swing);
                float drag = Mathf.Sin(beat - .85f);
                if (catCoin != null) catCoin.localRotation = Quaternion.Euler(-35f + 5f * impact, -6f * drag, 10f * drag);
                if (catBell != null) catBell.localRotation = Quaternion.Euler(-28f + 6f * impact, 0f, 14f * Mathf.Sin(beat - .55f));
            }
            else
            {
                float angle = 38f - 4.2f * breath;
                lUpper.localRotation = Quaternion.Euler(0f, 8f, angle);
                rUpper.localRotation = Quaternion.Euler(0f, -8f, -angle);
                if (lLower != null) lLower.localRotation = Quaternion.Euler(0f, 0f, 22f);
                if (rLower != null) rLower.localRotation = Quaternion.Euler(0f, 0f, -22f);
                if (lHand != null) lHand.localRotation = Quaternion.identity;
                if (rHand != null) rHand.localRotation = Quaternion.identity;
            }
            if (walking && !isDragging && !sitting)
            {
                // Layer visible breathing even during walking/locomotion
                if (spine != null) spine.localRotation *= Quaternion.Euler(-2.6f * breath, 0f, 0f);
                if (chest != null) chest.localRotation *= Quaternion.Euler(-2.0f * breath, 0f, 0f);
                if (catCoin != null) catCoin.localRotation = Quaternion.Euler(2.5f * breath, 0f, 0f);
                if (catBell != null) catBell.localRotation = Quaternion.Euler(1.8f * breath, 0f, 0f);
                return;
            }

            // Bind-pose ankle height is .01368, with both paw soles at Y=0.
            // A human idle moves the pelvis even if all leg angles are zero.
            if (sitting)
            {
                hips.localPosition = new Vector3(0f, GetCanonicalSeatY("TurboGranny") + .032f, .06756f);
                // Sassy 3/4 angled sit instead of stiff dead-on 0 deg
                hips.localRotation = Quaternion.Euler(-4f, 18f, 0f);
            }
            else if (!fightGrab)
            {
                if (fallAnimRunning) return;
                // Keep Turbo Granny's hips & short legs planted solidly on the taskbar across ALL standing animations
                // (including MateEngine idle variations & reactions — never float/sway in mid-air like Tinker Bell!)
                hips.localRotation = Quaternion.identity;
                hips.localPosition = CatBindHips;
                // Preserve intentional desktop placement away from the taskbar.
                float correction = GetTaskbarFloorWorldY(av) - av.transform.position.y;
                if (Mathf.Abs(correction) < .065f * av.transform.lossyScale.y)
                    hips.position += Vector3.up * correction;
            }

            if (!fightGrab)
            {
                float lean = sitting ? -2.0f - 3.4f * breath : -3.6f * breath;
                if (spine != null) spine.localRotation = Quaternion.Euler(lean, sitting ? -3f : 0f, sitting ? -2f : 0f);
                if (chest != null) chest.localRotation = Quaternion.Euler(-2.8f * breath, 0f, 0f);
                if (catCoin != null) catCoin.localRotation = Quaternion.Euler(-4f + 3.2f * breath, 0f, 0f);
                if (catBell != null) catBell.localRotation = Quaternion.Euler(-2f + 2.2f * breath, 0f, 0f);
                if (sitting)
                {
                    if (neck != null) neck.localRotation = Quaternion.identity;
                    if (head != null) head.localRotation = Quaternion.Euler(breath * 2.0f, -12f + Mathf.Sin(t * 0.65f) * 3.0f, 2.5f);
                }
                else if (head != null)
                {
                    head.localRotation *= Quaternion.Euler(1.8f * breath, 0f, 0f);
                }
            }

            float thigh = sitting ? -80f : isDragging ? -14f : 0f;
            float spread = sitting ? 17f : isDragging ? 12f : 0f;
            float stride = fightGrab ? 54f * kick : (sitting ? Mathf.Sin(t * 1.6f) * 3.0f : 0f);
            float splay = isDragging ? 14f : sitting ? 4f : 0f;
            if (lUpLeg != null) lUpLeg.localRotation = Quaternion.Euler(thigh + 2f + stride * 0.4f, -spread + 2f, -splay);
            if (rUpLeg != null) rUpLeg.localRotation = Quaternion.Euler(thigh - 3f - stride, spread + 2f, splay);
            float bend = sitting ? 26f : isDragging ? 21f : 0f;
            float flick = isDragging ? 17f * Mathf.Sin(beat * .83f) : 0f;
            if (lLoLeg != null) lLoLeg.localRotation = Quaternion.Euler(bend + flick, 0f, 0f);
            if (rLoLeg != null) rLoLeg.localRotation = Quaternion.Euler(bend - flick, 0f, 0f);
            var lf = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
            var rf = anim.GetBoneTransform(HumanBodyBones.RightFoot);
            if (lf != null) lf.localRotation = Quaternion.identity;
            if (rf != null) rf.localRotation = Quaternion.identity;
        }

        private static void CurlHandFingers(Animator anim, bool isLeft, float curlDeg, float weight)
        {
            var bones = isLeft
                ? new[] {
                    HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftLittleProximal,
                    HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftRingIntermediate, HumanBodyBones.LeftLittleIntermediate
                }
                : new[] {
                    HumanBodyBones.RightIndexProximal, HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightRingProximal, HumanBodyBones.RightLittleProximal,
                    HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightLittleIntermediate
                };
            float zSign = isLeft ? 1f : -1f;
            Quaternion target = Quaternion.Euler(0f, 0f, zSign * curlDeg);
            for (int i = 0; i < bones.Length; i++)
            {
                var b = anim.GetBoneTransform(bones[i]);
                if (b != null) b.localRotation = Quaternion.Slerp(b.localRotation, target, weight);
            }
        }

        // A continuous phase warp shortens the inhale without a pause or
        // acceleration discontinuity at the top or bottom of a breath.
        private static float NaturalBreathWave(float t, float period = 3.8f)
        {
            float phase = 2f * (float)Math.PI * ((t % period) / period);
            phase += .34f * (1f - Mathf.Cos(phase));
            return .5f - .5f * Mathf.Cos(phase);
        }

        // In MateEngine's plain sit (sit1), stop horizontal sliding, layer subtle breathing, and cycle through 4 clean masculine sit poses
        // for Okarun / Turbo Okarun:
        //   0: Hands resting flat palm-down on both knees (zero karate-chop, zero finger clipping)
        //   1: Lean-Back Cool Sit (leaning back ~20 deg, arms braced behind hips, palms flat with fingers pointing back)
        //   2: Arms Crossed (from pose_arms_crossed_base1.blend)
        //   3: Hunched Elbows on Knees, head looking forward (from pose_arms_crossed_base2.blend)
        private void ApplyMaleSitHandsOnKnees(GameObject av, Animator anim)
        {
            bool inMaleSit1 = (av != null && anim != null && anim.isHuman && !mainCompassRunner.Active && !avatarHidden && !hiddenByFullscreen &&
                (movementKind == "okarun" || movementKind == "turbo") &&
                string.Equals(activeSitClipKey, "sit1", StringComparison.OrdinalIgnoreCase));

            if (inMaleSit1 && !_wasInMaleSit1)
                _maleSitVariant = (_maleSitVariant + 1) % 4;
            _wasInMaleSit1 = inMaleSit1;

            _maleSitHandsBlend = Mathf.MoveTowards(_maleSitHandsBlend, inMaleSit1 ? 1f : 0f, Time.deltaTime * 4.5f);
            if (_maleSitHandsBlend <= 0.001f || av == null || anim == null) return;

            int variant = Mathf.Clamp(_maleSitVariant, 0, 3);
            float w = Mathf.SmoothStep(0f, 1f, _maleSitHandsBlend);
            float scale = Mathf.Max(0.05f, av.transform.lossyScale.y);
            Vector3 avUp = av.transform.up;
            var hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            if (hips == null) return;
            bool turbo = movementKind == "turbo";
            bool brace = variant == 1;

            // sit1 animates all six pelvis channels. The Blender poses start
            // upright, so pin the complete frame before posing either leg.
            var seat = new Vector3(0f, turbo ? 1.103f : .821f, -.115f);
            hips.localPosition = Vector3.Lerp(hips.localPosition, seat, w);
            hips.localRotation = Quaternion.Slerp(hips.localRotation,
                Quaternion.Euler(0f, brace ? -5f : -17f, 0f), w);
            float spread = variant == 0 ? 6f : brace ? 9f : variant == 2 ? 13f : turbo ? 15f : 19f;
            float thigh = variant == 3 ? (turbo ? -91f : -86f) : -86f;
            float shin = variant == 0 ? 5f : 0f;
            SetBone(HumanBodyBones.LeftUpperLeg, Quaternion.Euler(thigh, -spread, 0f));
            SetBone(HumanBodyBones.RightUpperLeg, Quaternion.Euler(thigh, spread, 0f));
            SetBone(HumanBodyBones.LeftLowerLeg, Quaternion.Euler(91f, 0f, shin));
            SetBone(HumanBodyBones.RightLowerLeg, Quaternion.Euler(91f, 0f, -shin));
            SetBone(HumanBodyBones.LeftFoot, Quaternion.identity);
            SetBone(HumanBodyBones.RightFoot, Quaternion.identity);
            SetBone(HumanBodyBones.LeftToes, Quaternion.identity);
            SetBone(HumanBodyBones.RightToes, Quaternion.identity);

            if (variant == 2) { ApplyCrossedArms(anim, avUp, w, false); return; }
            if (variant == 3) { ApplyHunchedElbowsOnKnees(anim, avUp, w); return; }

            float b = NaturalBreathWave(Time.time, brace ? 4f : 3.9f);
            SetBone(HumanBodyBones.Spine, Quaternion.Euler((brace ? -23f : 11f) - .6f * b, 0f, 0f));
            SetBone(HumanBodyBones.Chest, Quaternion.Euler((brace ? -12f : 0f) - 1.2f * b, 0f, 0f));
            SetBone(HumanBodyBones.UpperChest, Quaternion.Euler((brace ? -4f : 0f) - .4f * b, 0f, 0f));
            SetBone(HumanBodyBones.Neck, Quaternion.Euler((brace ? 19f : -7f) + 1.2f * b, 0f, 0f));
            SetBone(HumanBodyBones.Head, Quaternion.Euler(brace ? 16f : 0f, 0f, 0f));
            float shoulder = (brace ? 13f : 6f) - .7f * b;
            SetBone(HumanBodyBones.LeftShoulder, Quaternion.Euler(0f, 0f, shoulder));
            SetBone(HumanBodyBones.RightShoulder, Quaternion.Euler(0f, 0f, -shoulder));

            Vector3 forward = hips.forward;
            Vector3 right = hips.right;
            float edgeY = hips.position.y - (turbo ? .15f : .09f) * scale;
            var cam = Camera.main;
            if (brace && cam != null && inMaleSit1)
            {
                var point = cam.WorldToScreenPoint(hips.position);
                point.y = GetSeatWindowTopPx(GetCurrentMonitorTaskbarPixels());
                edgeY = cam.ScreenToWorldPoint(point).y;
            }
            PoseArm(true);
            PoseArm(false);

            void SetBone(HumanBodyBones id, Quaternion rotation)
            {
                var bone = anim.GetBoneTransform(id);
                if (bone != null) bone.localRotation = Quaternion.Slerp(bone.localRotation, rotation, w);
            }

            void PoseArm(bool left)
            {
                var upper = anim.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                var lower = anim.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                var hand = anim.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                var knee = anim.GetBoneTransform(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
                if (!upper || !lower || !hand || !knee) return;
                Vector3 outward = left ? -right : right;
                float unit = (turbo ? 1f : .89f) * scale;
                Vector3 target, pole;
                Quaternion palm;
                if (brace)
                {
                    // Keep the fingers visible beyond the silhouette. The wrist
                    // sits one palm thickness above the actual window edge.
                    // Use the resting shoulder projection so breathing never
                    // slides the palms along the edge.
                    float wristY = edgeY + .023f * unit;
                    float drop = hips.position.y + (turbo ? .318f : .356f) * scale - wristY;
                    float back = (turbo ? .198f : .213f) * scale + drop * .364f; // tan(20 degrees)
                    target = hips.position + outward * (.294f * unit) - forward * back;
                    target.y = wristY;
                    pole = -forward + outward * .45f;
                    palm = Quaternion.LookRotation(forward * .87f + outward * .5f, avUp + outward * .04f);
                }
                else
                {
                    // Place the middle of the palm, rather than the wrist, on
                    // the knee centerline in the seated character's frame.
                    target = knee.position + (avUp * .089f - forward * .068f) * unit;
                    pole = outward * .85f - forward * .45f - avUp * .25f;
                    palm = Quaternion.LookRotation(-outward, avUp + forward * .17f);
                }

                // Start with a straight arm so the IK bend pole cannot inherit
                // any of the baked clip's elbow sway or forearm twist.
                var oldUpper = upper.localRotation;
                var oldLower = lower.localRotation;
                upper.rotation = hips.rotation;
                lower.localRotation = Quaternion.identity;
                SolveTwoBoneLegIK(upper, lower, hand, target, pole.normalized, 1f);
                upper.localRotation = Quaternion.Slerp(oldUpper, upper.localRotation, w);
                lower.localRotation = Quaternion.Slerp(oldLower, lower.localRotation, w);
                hand.rotation = Quaternion.Slerp(hand.rotation, palm, w);
                CurlHandFingers(anim, left, brace ? 5f : 14f, w);
            }
        }

        private float crossedIdleTime, crossedIdleWeight;

        private void UpdateCrossedIdle(Animator anim, bool canIdle)
        {
            if (!canIdle || anim == null || !anim.isHuman ||
                (movementKind != "okarun" && movementKind != "turbo") ||
                mainGraphActive || mainCompassRunner.Active || fallAnimRunning ||
                !anim.GetCurrentAnimatorStateInfo(0).IsName("Idle"))
            {
                crossedIdleTime = crossedIdleWeight = 0f;
                return;
            }
            crossedIdleTime = (crossedIdleTime + Time.deltaTime) % 24f;
            bool crossed = crossedIdleTime >= 4f && crossedIdleTime < 11f && !anim.IsInTransition(0);
            crossedIdleWeight = Mathf.MoveTowards(crossedIdleWeight, crossed ? 1f : 0f, Time.deltaTime * 2f);
            if (crossedIdleWeight > 0f)
                ApplyCrossedArms(anim, anim.transform.up, Mathf.SmoothStep(0f, 1f, crossedIdleWeight), true);
        }

        private static void ApplyCrossedArms(Animator anim, Vector3 avUp, float w, bool standing)
        {
            var hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            var spine = anim.GetBoneTransform(HumanBodyBones.Spine);
            var neck = anim.GetBoneTransform(HumanBodyBones.Neck);
            var lUpper = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var lLower = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            var lHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            var rUpper = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var rLower = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var rHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            if (!lUpper || !lLower || !lHand || !rUpper || !rLower || !rHand) return;
            // Blender's rest-basis conjugation R * delta * inverse(R)
            // maps to Unity (x,-z,y,w). The source clavicles and chest
            // are neutral. Retaining sit1's shrug raises both elbows.
            float b2 = NaturalBreathWave(Time.time, 3.8f);
            SetBone(HumanBodyBones.LeftShoulder, Quaternion.Euler(0f, 0f, 0.6f * b2));
            SetBone(HumanBodyBones.RightShoulder, Quaternion.Euler(0f, 0f, -0.6f * b2));
            SetBone(HumanBodyBones.Chest, Quaternion.Euler(-1.2f * b2, 0f, 0f));
            SetBone(HumanBodyBones.UpperChest, Quaternion.Euler(-0.4f * b2, 0f, 0f));
            // Level the upper body for the standing version as well.
            if (spine != null && hips != null)
            {
                var forward = standing ? anim.transform.forward : hips.forward;
                var level = Quaternion.LookRotation(Vector3.ProjectOnPlane(forward, avUp), avUp);
                var target = Quaternion.Inverse(hips.rotation) * level * Quaternion.Euler(-6f - 0.5f * b2, 0f, 0f);
                spine.localRotation = Quaternion.Slerp(spine.localRotation, target, w);
            }
            SetBone(HumanBodyBones.Head, Quaternion.identity);
            if (neck != null) neck.localRotation = Quaternion.Slerp(neck.localRotation, new Quaternion(0.0349f, 0f, 0f, 0.99939f) * Quaternion.Euler(0.9f * b2, 0f, 0f), w);

            lUpper.localRotation = Quaternion.Slerp(lUpper.localRotation, new Quaternion(0.36643f, 0.64001f, 0.10984f, 0.66637f), w);
            lLower.localRotation = Quaternion.Slerp(lLower.localRotation, new Quaternion(-0.19056f, 0.76511f, 0.08715f, 0.60884f), w);
            lHand.localRotation  = Quaternion.Slerp(lHand.localRotation, Quaternion.identity, w);

            rUpper.localRotation = Quaternion.Slerp(rUpper.localRotation, new Quaternion(0.21913f, -0.63356f, -0.23834f, 0.70269f), w);
            rLower.localRotation = Quaternion.Slerp(rLower.localRotation, new Quaternion(-0.06663f, -0.70573f, 0.02114f, 0.70502f), w);
            rHand.localRotation  = Quaternion.Slerp(rHand.localRotation, new Quaternion(-0.01707f, 0.00925f, -0.10131f, 0.99467f), w);

            // Exact finger poses from pose_arms_crossed_base1.blend
            void SetBone(HumanBodyBones hb, Quaternion q) { var b = anim.GetBoneTransform(hb); if (b != null) b.localRotation = Quaternion.Slerp(b.localRotation, q, w); }
            var qLF = new Quaternion(0f, 0f, 0.70711f, 0.70711f);
            foreach (var hb in new[] {
                HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftIndexDistal,
                HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal,
                HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftRingIntermediate, HumanBodyBones.LeftRingDistal,
                HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal
            }) SetBone(hb, qLF);
            var qLT = new Quaternion(-0.06098f, -0.2015f, -0.26955f, 0.93969f);
            SetBone(HumanBodyBones.LeftThumbProximal, qLT);
            SetBone(HumanBodyBones.LeftThumbIntermediate, qLT);
            SetBone(HumanBodyBones.LeftThumbDistal, qLT);

            var qR1 = new Quaternion(0f, 0f, -0.37346f, 0.92764f);
            var qR2 = new Quaternion(0f, 0f, -0.21156f, 0.97737f);
            var qR3 = new Quaternion(0f, 0f, -0.29449f, 0.95565f);
            var qRR = new Quaternion(0f, 0f, -0.43677f, 0.89957f);
            SetBone(HumanBodyBones.RightIndexProximal, qR1); SetBone(HumanBodyBones.RightIndexIntermediate, qR2); SetBone(HumanBodyBones.RightIndexDistal, qR3);
            SetBone(HumanBodyBones.RightMiddleProximal, qR1); SetBone(HumanBodyBones.RightMiddleIntermediate, qR2); SetBone(HumanBodyBones.RightMiddleDistal, qR3);
            SetBone(HumanBodyBones.RightRingProximal, qR1); SetBone(HumanBodyBones.RightRingIntermediate, qRR); SetBone(HumanBodyBones.RightRingDistal, qRR);
            SetBone(HumanBodyBones.RightLittleProximal, qR1); SetBone(HumanBodyBones.RightLittleIntermediate, qRR); SetBone(HumanBodyBones.RightLittleDistal, qRR);
            SetBone(HumanBodyBones.RightThumbProximal, new Quaternion(0.03148f, 0.05587f, 0.26242f, 0.96282f));
            SetBone(HumanBodyBones.RightThumbIntermediate, new Quaternion(0.08896f, 0.15165f, -0.06139f, 0.98251f));
            SetBone(HumanBodyBones.RightThumbDistal, new Quaternion(0.11574f, 0.1973f, -0.07987f, 0.9702f));
        }

        // Exact hunched, elbows-on-knees, head-forward sitting pose from pose_arms_crossed_base2.blend + subtle breathing
        private static void ApplyHunchedElbowsOnKnees(Animator anim, Vector3 avUp, float w)
        {
            var hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            var spine = anim.GetBoneTransform(HumanBodyBones.Spine);
            var chest = anim.GetBoneTransform(HumanBodyBones.Chest);
            var neck = anim.GetBoneTransform(HumanBodyBones.Neck);
            var head = anim.GetBoneTransform(HumanBodyBones.Head);
            var lUpper = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var lLower = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            var lHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            var rUpper = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var rLower = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var rHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            if (!lUpper || !lLower || !lHand || !rUpper || !rLower || !rHand) return;

            void SetBone(HumanBodyBones hb, Quaternion q) { var b = anim.GetBoneTransform(hb); if (b != null) b.localRotation = Quaternion.Slerp(b.localRotation, q, w); }

            float b3 = NaturalBreathWave(Time.time, 3.8f);
            SetBone(HumanBodyBones.LeftShoulder, Quaternion.Euler(0f, 0f, 0.6f * b3));
            SetBone(HumanBodyBones.RightShoulder, Quaternion.Euler(0f, 0f, -0.6f * b3));
            SetBone(HumanBodyBones.UpperChest, Quaternion.Euler(-0.4f * b3, 0f, 0f));

            if (spine != null && hips != null)
            {
                var level = Quaternion.LookRotation(Vector3.ProjectOnPlane(hips.forward, avUp), avUp);
                var qSpine = new Quaternion(0.27073f, 0f, 0f, 0.96266f) * Quaternion.Euler(-0.5f * b3, 0f, 0f);
                var target = Quaternion.Inverse(hips.rotation) * level * qSpine;
                spine.localRotation = Quaternion.Slerp(spine.localRotation, target, w);
            }
            if (chest != null)
            {
                var qChest = new Quaternion(0.37962f, 0f, 0f, 0.92514f) * Quaternion.Euler(-1.3f * b3, 0f, 0f);
                chest.localRotation = Quaternion.Slerp(chest.localRotation, qChest, w);
            }
            if (neck != null) neck.localRotation = Quaternion.Slerp(neck.localRotation, new Quaternion(-0.35353f, 0f, 0f, 0.93542f) * Quaternion.Euler(1.1f * b3, 0f, 0f), w);
            if (head != null) head.localRotation = Quaternion.Slerp(head.localRotation, Quaternion.Euler(-19f, 0f, 0f), w);

            lUpper.localRotation = Quaternion.Slerp(lUpper.localRotation, new Quaternion(0.11530f, 0.63881f, -0.11663f, 0.75168f), w);
            lLower.localRotation = Quaternion.Slerp(lLower.localRotation, new Quaternion(-0.22760f, 0.76010f, 0.05686f, 0.60598f), w);
            lHand.localRotation  = Quaternion.Slerp(lHand.localRotation,  new Quaternion(0.34846f, -0.04925f, -0.01105f, 0.93596f), w);

            rUpper.localRotation = Quaternion.Slerp(rUpper.localRotation, new Quaternion(-0.07819f, -0.67610f, 0.03309f, 0.73190f), w);
            rLower.localRotation = Quaternion.Slerp(rLower.localRotation, new Quaternion(-0.06663f, -0.70573f, 0.02114f, 0.70502f), w);
            rHand.localRotation  = Quaternion.Slerp(rHand.localRotation,  new Quaternion(-0.01707f, 0.00925f, -0.10131f, 0.99467f), w);

            // Exact finger poses from pose_arms_crossed_base2.blend
            var qLF = new Quaternion(0f, 0f, 0.70711f, 0.70711f);
            foreach (var hb in new[] {
                HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftIndexDistal,
                HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal,
                HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftRingIntermediate, HumanBodyBones.LeftRingDistal,
                HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal
            }) SetBone(hb, qLF);
            var qLT = new Quaternion(-0.06098f, -0.20150f, -0.26955f, 0.93969f);
            SetBone(HumanBodyBones.LeftThumbProximal, qLT);
            SetBone(HumanBodyBones.LeftThumbIntermediate, qLT);
            SetBone(HumanBodyBones.LeftThumbDistal, qLT);

            var qR1 = new Quaternion(0f, 0f, -0.37346f, 0.92764f);
            var qR2 = new Quaternion(0f, 0f, -0.21156f, 0.97737f);
            var qR3 = new Quaternion(0f, 0f, -0.29449f, 0.95565f);
            var qRR = new Quaternion(0f, 0f, -0.43677f, 0.89957f);
            SetBone(HumanBodyBones.RightIndexProximal, qR1); SetBone(HumanBodyBones.RightIndexIntermediate, qR2); SetBone(HumanBodyBones.RightIndexDistal, qR3);
            SetBone(HumanBodyBones.RightMiddleProximal, qR1); SetBone(HumanBodyBones.RightMiddleIntermediate, qR2); SetBone(HumanBodyBones.RightMiddleDistal, qR3);
            SetBone(HumanBodyBones.RightRingProximal, qR1); SetBone(HumanBodyBones.RightRingIntermediate, qRR); SetBone(HumanBodyBones.RightRingDistal, qRR);
            SetBone(HumanBodyBones.RightLittleProximal, qR1); SetBone(HumanBodyBones.RightLittleIntermediate, qRR); SetBone(HumanBodyBones.RightLittleDistal, qRR);
            SetBone(HumanBodyBones.RightThumbProximal, new Quaternion(0.03148f, 0.05587f, 0.26242f, 0.96282f));
            SetBone(HumanBodyBones.RightThumbIntermediate, new Quaternion(0.08896f, 0.15165f, -0.06139f, 0.98251f));
            SetBone(HumanBodyBones.RightThumbDistal, new Quaternion(0.11574f, 0.19730f, -0.07987f, 0.97020f));
        }

        private void ApplyHusbandoState(bool shouldBeMale)
        {
            var toggles = FindFirstObjectByType<SettingsHandlerToggles>(FindObjectsInactive.Include);
            if (toggles != null)
            {
                var toggle = GetField(toggles, "enableHusbandoModeToggle") as UnityEngine.UI.Toggle;
                if (toggle != null && toggle.isOn != shouldBeMale)
                    toggle.isOn = shouldBeMale;
            }
            var animCtrl = FindFirstObjectByType<AvatarAnimatorController>(FindObjectsInactive.Include);
            if (animCtrl != null)
            {
                SetField(animCtrl, "enableHusbandoMode", shouldBeMale);
                var anim = GetCurrentAvatarAnimator();
                if (anim != null)
                {
                    if (GetField(animCtrl, "isMaleParam") is int mp) anim.SetBool(mp, shouldBeMale);
                    if (GetField(animCtrl, "isFemaleParam") is int fp) anim.SetBool(fp, !shouldBeMale);
                }
            }
            statusMessage = $"Auto-Husbando: {(shouldBeMale ? "ON (Male)" : "OFF (Female)")}";
        }

        private AvatarScaleController cachedScaleCtrl = null;
        private SettingsHandlerSliders cachedSettingsSliders = null;
        private float liveFloorGuardTimer = 0f;

        private void EnforceAvatarScaleLimits()
        {
            if (fallAnimRunning)
            {
                // the fall owns the size: a scroll meanwhile would otherwise pop in when it ends
                if (cachedScaleCtrl != null && GetField(cachedScaleCtrl, "avatarSizeSlider") is UnityEngine.UI.Slider fs && fs != null)
                    SetField(cachedScaleCtrl, "targetSize", fs.value);
                return;
            }
            float lo = Mathf.Clamp(cfgMinAvatarScale, 0.05f, 2.9f);
            float hi = Mathf.Clamp(cfgMaxAvatarScale, lo + 0.05f, 3.0f);
            if (cachedScaleCtrl == null)
                cachedScaleCtrl = FindFirstObjectByType<AvatarScaleController>(FindObjectsInactive.Include);
            if (cachedSettingsSliders == null)
                cachedSettingsSliders = FindFirstObjectByType<SettingsHandlerSliders>(FindObjectsInactive.Include);
            if (cachedScaleCtrl == null) return;

            if (GetField(cachedScaleCtrl, "minSize") is float curMin && Mathf.Abs(curMin - lo) > 0.0005f)
                SetField(cachedScaleCtrl, "minSize", lo);
            if (GetField(cachedScaleCtrl, "maxSize") is float curMax && Mathf.Abs(curMax - hi) > 0.0005f)
                SetField(cachedScaleCtrl, "maxSize", hi);

            var sl = GetField(cachedScaleCtrl, "avatarSizeSlider") as UnityEngine.UI.Slider;
            if (sl != null)
            {
                if (Mathf.Abs(sl.minValue - lo) > 0.0005f) sl.minValue = lo;
                if (Mathf.Abs(sl.maxValue - hi) > 0.0005f) sl.maxValue = hi;
            }
            if (cachedSettingsSliders != null)
            {
                var ssl = GetField(cachedSettingsSliders, "avatarSizeSlider") as UnityEngine.UI.Slider;
                if (ssl != null)
                {
                    if (Mathf.Abs(ssl.minValue - lo) > 0.0005f) ssl.minValue = lo;
                    if (Mathf.Abs(ssl.maxValue - hi) > 0.0005f) ssl.maxValue = hi;
                }
            }

            float targetClamped = -1f;
            if (GetField(cachedScaleCtrl, "targetSize") is float ts)
            {
                float cts = Mathf.Clamp(ts, lo, hi);
                targetClamped = cts;
                if (Mathf.Abs(cts - ts) > 0.0005f)
                    SetField(cachedScaleCtrl, "targetSize", cts);
            }

            if (GetField(cachedScaleCtrl, "modelRoot") is Transform mr && mr != null)
            {
                // MateEngineX's SaveLoadHandler.ApplyAllSettingsToAllAvatars() scales the active avatar child
                // (AvatarAnimatorController.transform), NEVER modelRoot ("Model"). Keep modelRoot at 1.0 so
                // parent * child scales NEVER double-multiply into tiny^2 scale and pop 3x on first hover!
                if (Mathf.Abs(mr.localScale.x - 1f) > 0.001f || Mathf.Abs(mr.localScale.y - 1f) > 0.001f || Mathf.Abs(mr.localScale.z - 1f) > 0.001f)
                    mr.localScale = Vector3.one;
            }

            var avObj = GetCurrentAvatarObject();
            if (avObj != null)
            {
                float curS = avObj.transform.localScale.x;
                float clampedS = Mathf.Clamp(curS, lo, hi);
                if (Mathf.Abs(clampedS - curS) > 0.001f)
                    avObj.transform.localScale = Vector3.one * clampedS;
                else if (targetClamped > 0.04f && sl != null && Mathf.Abs(sl.value - targetClamped) < 0.01f && Mathf.Abs(curS - targetClamped) > 0.01f)
                    avObj.transform.localScale = Vector3.one * targetClamped;
            }
        }

        private void UnlockAvatarScaleLimits()
        {
            try
            {
                float lo = Mathf.Clamp(cfgMinAvatarScale, 0.05f, 2.9f);
                float hi = Mathf.Clamp(cfgMaxAvatarScale, lo + 0.05f, 3.0f);
                foreach (var sc in FindObjectsByType<AvatarScaleController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    SetField(sc, "minSize", lo);
                    SetField(sc, "maxSize", hi);
                    var sl = GetField(sc, "avatarSizeSlider") as UnityEngine.UI.Slider;
                    if (sl != null)
                    {
                        float prev = sl.value;
                        sl.minValue = lo;
                        sl.maxValue = hi;
                        float clamped = Mathf.Clamp(prev, lo, hi);
                        if (Mathf.Abs(clamped - prev) > 0.0005f)
                            sl.value = clamped;
                        else
                            sl.SetValueWithoutNotify(clamped);
                    }
                    if (GetField(sc, "targetSize") is float ts)
                    {
                        float cts = Mathf.Clamp(ts, lo, hi);
                        if (Mathf.Abs(cts - ts) > 0.0005f)
                            SetField(sc, "targetSize", cts);
                    }
                }
                var sliders = FindFirstObjectByType<SettingsHandlerSliders>(FindObjectsInactive.Include);
                if (sliders != null)
                {
                    var sl = GetField(sliders, "avatarSizeSlider") as UnityEngine.UI.Slider;
                    if (sl != null)
                    {
                        float prev = sl.value;
                        sl.minValue = lo;
                        sl.maxValue = hi;
                        float clamped = Mathf.Clamp(prev, lo, hi);
                        if (Mathf.Abs(clamped - prev) > 0.0005f)
                            sl.value = clamped;
                        else
                            sl.SetValueWithoutNotify(clamped);
                    }
                }
            }
            catch (Exception ex) { DandadanBootstrap.Log($"UnlockAvatarScaleLimits error: {ex.Message}"); }
        }

        private static bool IsShadowMesh(Renderer r)
        {
            if (r == null || !(r is MeshRenderer)) return false;
            string n = r.gameObject.name ?? "";
            if (n.IndexOf("shadow", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("blob", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            if (r.sharedMaterials != null)
            {
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) continue;
                    string mn = m.name ?? "";
                    if (mn.IndexOf("shadow", StringComparison.OrdinalIgnoreCase) >= 0)
                        return true;
                }
            }
            return false;
        }

        private List<Renderer> cachedShadowRenderers = new List<Renderer>();

        private void ApplyShadowSettings()
        {
            bool disable = cfgDisableShadows;
            // Keep ShadowCastingMode.On on the avatar when Dynamic AO is enabled (Unity Built-in Forward rendering
            // requires ShadowCastingMode.On to populate _CameraDepthTexture for SSAO/MSVO!).
            // receiveShadows = false on all renderers + hiding floor shadow meshes still eliminates all cast shadows!
            bool keepDepthPassForAO = cfgEnableDynamicAO;
            cachedShadowRenderers.Clear();
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (r == null || (taskbarDepthQuad != null && r.gameObject == taskbarDepthQuad)) continue;
                if (IsShadowMesh(r))
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    r.enabled = !disable;
                    cachedShadowRenderers.Add(r);
                }
                else
                {
                    r.shadowCastingMode = (disable && !keepDepthPassForAO) ? ShadowCastingMode.Off : ShadowCastingMode.On;
                    r.receiveShadows = !disable;
                }
            }
        }

        private void ApplyRimLight()
        {
            ApplyRimLightToObject(GetCurrentAvatarObject());
            if (tandemInstance != null)
                ApplyRimLightToObject(tandemInstance.Root);
        }

        private Texture2D GetOrCreateGlassesMatCap()
        {
            if (glassesMatCapTex != null) return glassesMatCapTex;
            int sz = 128;
            glassesMatCapTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            glassesMatCapTex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < sz; y++)
            {
                float ny = (y / (float)(sz - 1)) * 2f - 1f;
                for (int x = 0; x < sz; x++)
                {
                    float nx = (x / (float)(sz - 1)) * 2f - 1f;
                    // Diagonal coordinate (45-degree anisotropic streak across the lens)
                    float d = (nx * 0.78f + ny * 0.62f);
                    // Primary sharp diagonal streak + subtle secondary parallel streak
                    float s1 = Mathf.Exp(-Mathf.Pow((d - 0.18f) / 0.11f, 2f)) * 0.85f;
                    float s2 = Mathf.Exp(-Mathf.Pow((d + 0.22f) / 0.055f, 2f)) * 0.45f;
                    // Soft radial falloff so edges stay smooth
                    float r2 = nx * nx + ny * ny;
                    float mask = Mathf.Clamp01(1f - Mathf.Max(0f, r2 - 0.55f) * 2.2f);
                    float v = Mathf.Clamp01((s1 + s2) * mask);
                    glassesMatCapTex.SetPixel(x, y, new Color(v * 0.92f, v * 0.97f, v, 1f));
                }
            }
            glassesMatCapTex.Apply();
            return glassesMatCapTex;
        }

        private void ApplyGlassesShaderFix()
        {
            ApplyGlassesShaderFixToObject(GetCurrentAvatarObject());
            if (tandemInstance != null)
                ApplyGlassesShaderFixToObject(tandemInstance.Root);
        }

        private void ApplyGlassesShaderFixToObject(GameObject root)
        {
            if (root == null) return;
            try
            {
                var matcap = GetOrCreateGlassesMatCap();
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    var mats = r.sharedMaterials;
                    if (mats == null) continue;
                    foreach (var mat in mats)
                    {
                        if (mat == null || string.IsNullOrEmpty(mat.name)) continue;
                        string mn = mat.name;
                        bool isOkarunLens =
                            (mn.IndexOf("Okarun", StringComparison.OrdinalIgnoreCase) >= 0 && mn.IndexOf("Translucent", StringComparison.OrdinalIgnoreCase) >= 0) ||
                            (mn.IndexOf("sprinter_29", StringComparison.OrdinalIgnoreCase) >= 0 && mn.IndexOf("Translucent", StringComparison.OrdinalIgnoreCase) >= 0) ||
                            mn.IndexOf("glasses", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            mn.IndexOf("megane", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            mn.IndexOf("lens", StringComparison.OrdinalIgnoreCase) >= 0;
                        if (!isOkarunLens) continue;

                        if (mat.HasProperty("_Color"))
                            mat.SetColor("_Color", new Color(0.88f, 0.95f, 1.0f, 0.22f));
                        if (mat.HasProperty("_BaseColor"))
                            mat.SetColor("_BaseColor", new Color(0.88f, 0.95f, 1.0f, 0.22f));
                        if (mat.HasProperty("_ShadeColor"))
                            mat.SetColor("_ShadeColor", new Color(0.75f, 0.85f, 0.95f, 0.22f));
                        if (mat.HasProperty("_BlendMode")) mat.SetFloat("_BlendMode", 2f);
                        if (mat.HasProperty("_AlphaMode")) mat.SetFloat("_AlphaMode", 2f);
                        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", 5f);
                        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", 10f);
                        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                        mat.DisableKeyword("_ALPHATEST_ON");
                        mat.EnableKeyword("_ALPHABLEND_ON");
                        mat.EnableKeyword("_MTOON_SURFACE_TRANSPARENT");
                        mat.SetOverrideTag("RenderType", "Transparent");
                        mat.renderQueue = 3000;

                        // MToon 0.x / 1.0 MatCap additive diagonal glare streak
                        if (mat.HasProperty("_SphereAdd"))
                            mat.SetTexture("_SphereAdd", matcap);
                        if (mat.HasProperty("_MatcapTex"))
                            mat.SetTexture("_MatcapTex", matcap);
                        if (mat.HasProperty("_MatcapColor"))
                            mat.SetColor("_MatcapColor", new Color(0.85f, 0.93f, 1.0f, 1f));

                        // Refresh cached opacity baseline so Opacity slider respects 0.22f lens alpha
                        origMatAlphas.Remove(mat);
                    }
                }
            }
            catch (Exception ex) { DandadanBootstrap.Log($"ApplyGlassesShaderFix error: {ex.Message}"); }
        }

        private void ApplyWindowAlpha(float alpha01)
        {
            if (!startupRevealed) return; // Never unhide the boot window before startup reveal
            try
            {
                IntPtr hwnd = GetUnityHwnd();
                if (hwnd == IntPtr.Zero) return;
                byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(alpha01 * 255f), 12, 255);
                long ex = GetWindowLongPtr64(hwnd, GWL_EXSTYLE).ToInt64();
                if ((ex & WS_EX_LAYERED) == 0)
                    SetWindowLongPtr64(hwnd, GWL_EXSTYLE, new IntPtr(ex | WS_EX_LAYERED));
                SetLayeredWindowAttributes(hwnd, 0, a, LWA_ALPHA);
            }
            catch (Exception ex) { DandadanBootstrap.Log($"ApplyWindowAlpha error: {ex.Message}"); }
        }

        private FlatOpacityCameraEffect flatOpacityEffect;

        private void EnsureFlatOpacityEffect()
        {
            var cam = Camera.main;
            if (cam == null) return;
            if (flatOpacityEffect == null || flatOpacityEffect.gameObject != cam.gameObject)
            {
                flatOpacityEffect = cam.GetComponent<FlatOpacityCameraEffect>() ?? cam.gameObject.AddComponent<FlatOpacityCameraEffect>();
            }
        }

        private void ApplyOpacity()
        {
            float op = Mathf.Clamp(cfgModelOpacity, 0.05f, 1.0f);
            ApplyWindowAlpha(1.0f);
            EnsureFlatOpacityEffect();
            if (flatOpacityEffect != null)
                flatOpacityEffect.Opacity = op;
        }

        private void ApplyOpacityToObject(GameObject root, float op, int mode)
        {
            if (root == null) return;
            try
            {
                bool translucent = op < 0.99f && mode != 0;
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null || (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer))) continue;
                    var mats = r.sharedMaterials;
                    if (mats == null) continue;
                    foreach (var mat in mats)
                    {
                        if (mat == null) continue;
                        if (!loggedShaderDiag && mat.shader != null)
                        {
                            loggedShaderDiag = true;
                            DandadanBootstrap.Log($"ShaderDiag: mat={mat.name} shader={mat.shader.name} rq={mat.renderQueue} hasColor={mat.HasProperty("_Color")} hasBase={mat.HasProperty("_BaseColor")} hasBlend={mat.HasProperty("_BlendMode")} hasAlphaMode={mat.HasProperty("_AlphaMode")}");
                        }
                        if (!origMatAlphas.TryGetValue(mat, out OrigMatAlpha orig))
                        {
                            orig = new OrigMatAlpha
                            {
                                ColorA = mat.HasProperty("_Color") ? mat.GetColor("_Color").a : 1f,
                                BaseColorA = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor").a : 1f,
                                ShadeA = mat.HasProperty("_ShadeColor") ? mat.GetColor("_ShadeColor").a : 1f,
                                RenderQueue = mat.renderQueue,
                                HasBlendMode = mat.HasProperty("_BlendMode"),
                                BlendMode = mat.HasProperty("_BlendMode") ? mat.GetFloat("_BlendMode") : 0f,
                                HasAlphaMode = mat.HasProperty("_AlphaMode"),
                                AlphaMode = mat.HasProperty("_AlphaMode") ? mat.GetFloat("_AlphaMode") : 0f,
                                SrcBlend = mat.HasProperty("_SrcBlend") ? mat.GetFloat("_SrcBlend") : 1f,
                                DstBlend = mat.HasProperty("_DstBlend") ? mat.GetFloat("_DstBlend") : 0f,
                                ZWrite = mat.HasProperty("_ZWrite") ? mat.GetFloat("_ZWrite") : 1f,
                                WasAlphaBlend = mat.IsKeywordEnabled("_ALPHABLEND_ON"),
                                WasAlphaTest = mat.IsKeywordEnabled("_ALPHATEST_ON"),
                                WasMToonTrans = mat.IsKeywordEnabled("_MTOON_SURFACE_TRANSPARENT"),
                            };
                            origMatAlphas[mat] = orig;
                        }

                        if (mat.HasProperty("_Color"))
                        {
                            Color c = mat.GetColor("_Color");
                            c.a = orig.ColorA * op;
                            mat.SetColor("_Color", c);
                        }
                        if (mat.HasProperty("_BaseColor"))
                        {
                            Color bc = mat.GetColor("_BaseColor");
                            bc.a = orig.BaseColorA * op;
                            mat.SetColor("_BaseColor", bc);
                        }
                        if (mat.HasProperty("_ShadeColor"))
                        {
                            Color sc = mat.GetColor("_ShadeColor");
                            sc.a = orig.ShadeA * op;
                            mat.SetColor("_ShadeColor", sc);
                        }

                        if (translucent)
                        {
                            bool soft3D = (mode == 2);
                            if (mat.HasProperty("_BlendMode")) mat.SetFloat("_BlendMode", soft3D ? 2f : 3f);
                            if (mat.HasProperty("_AlphaMode")) mat.SetFloat("_AlphaMode", 2f);
                            if (mat.HasProperty("_TransparentWithZWrite")) mat.SetFloat("_TransparentWithZWrite", soft3D ? 0f : 1f);
                            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", 5f);
                            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", 10f);
                            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", soft3D ? 0f : 1f);
                            mat.DisableKeyword("_ALPHATEST_ON");
                            mat.EnableKeyword("_ALPHABLEND_ON");
                            mat.EnableKeyword("_MTOON_SURFACE_TRANSPARENT");
                            mat.SetOverrideTag("RenderType", "Transparent");
                            mat.renderQueue = soft3D ? 3000 : 2501;
                        }
                        else
                        {
                            if (orig.HasBlendMode && mat.HasProperty("_BlendMode")) mat.SetFloat("_BlendMode", orig.BlendMode);
                            if (orig.HasAlphaMode && mat.HasProperty("_AlphaMode")) mat.SetFloat("_AlphaMode", orig.AlphaMode);
                            if (mat.HasProperty("_TransparentWithZWrite")) mat.SetFloat("_TransparentWithZWrite", 0f);
                            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", orig.SrcBlend);
                            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", orig.DstBlend);
                            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", orig.ZWrite);
                            if (orig.WasAlphaBlend) mat.EnableKeyword("_ALPHABLEND_ON"); else mat.DisableKeyword("_ALPHABLEND_ON");
                            if (orig.WasAlphaTest) mat.EnableKeyword("_ALPHATEST_ON"); else mat.DisableKeyword("_ALPHATEST_ON");
                            if (orig.WasMToonTrans) mat.EnableKeyword("_MTOON_SURFACE_TRANSPARENT"); else mat.DisableKeyword("_MTOON_SURFACE_TRANSPARENT");
                            mat.SetOverrideTag("RenderType", orig.WasAlphaBlend || orig.WasMToonTrans ? "Transparent" : (orig.WasAlphaTest ? "TransparentCutout" : "Opaque"));
                            mat.renderQueue = orig.RenderQueue;
                        }
                    }
                }
            }
            catch (Exception ex) { DandadanBootstrap.Log($"ApplyOpacity error: {ex.Message}"); }
        }

        private void SwitchAvatarVrm(string fileName)
        {
            try
            {
                string fullPath = Path.Combine(cfgCompassRoot, "vrm_output", fileName);
                if (!File.Exists(fullPath)) { statusMessage = $"Missing {fileName}"; return; }
                var loader = FindFirstObjectByType<VRMLoader>(FindObjectsInactive.Include);
                if (loader == null) { statusMessage = "VRMLoader not found"; return; }
                StopMainCustomAnim();
                mainCompassRunner.ResetCache();
                lastSwitchedVrmName = fileName;
                loader.LoadVRM(fullPath);
                if (cfgAutoHusbando)
                {
                    string lower = fileName.ToLowerInvariant();
                    ApplyHusbandoState(MaleKeywords.Any(k => lower.Contains(k)));
                }
                statusMessage = $"Switched to {Path.GetFileNameWithoutExtension(fileName)}";
            }
            catch (Exception ex) { statusMessage = $"Switch error: {ex.Message}"; }
        }

        private void ApplyRimLightToObject(GameObject root)
        {
            if (root == null) return;
            try
            {
                Color rimCol = cfgEnableRimLight
                    ? new Color(cfgRimR * cfgRimIntensity, cfgRimG * cfgRimIntensity, cfgRimB * cfgRimIntensity, 1f)
                    : Color.black;

                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    var mats = r.sharedMaterials;
                    if (mats == null) continue;
                    foreach (var mat in mats)
                    {
                        if (mat == null) continue;
                        if (mat.HasProperty("_RimColor"))
                            mat.SetColor("_RimColor", rimCol);
                        if (mat.HasProperty("_RimFresnelPower"))
                            mat.SetFloat("_RimFresnelPower", Mathf.Max(0.1f, cfgRimSharpness));
                        if (mat.HasProperty("_RimLift"))
                            mat.SetFloat("_RimLift", cfgRimReach);
                        if (mat.HasProperty("_RimLightingMix"))
                            mat.SetFloat("_RimLightingMix", Mathf.Clamp01(cfgRimLightMix));
                    }
                }
            }
            catch (Exception ex) { DandadanBootstrap.Log($"ApplyRimLight error: {ex.Message}"); }
        }

        private void ApplyColorCorrection()
        {
            foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (!originalLightIntensity.ContainsKey(light))
                    originalLightIntensity[light] = light.intensity;
                light.intensity = originalLightIntensity[light] * cfgLightMultiplier;
            }

            var cam = Camera.main;
            if (cam == null) return;
            var ppLayer = cam.GetComponent<PostProcessLayer>();
            if (ppLayer == null) return;

            if (customPPVolume == null)
            {
                var volGo = new GameObject("DandadanColorGradingVolume");
                DontDestroyOnLoad(volGo);
                int layerMask = ppLayer.volumeLayer.value;
                for (int i = 0; i < 32; i++)
                {
                    if ((layerMask & (1 << i)) != 0) { volGo.layer = i; break; }
                }
                customPPVolume = volGo.AddComponent<PostProcessVolume>();
                customPPVolume.isGlobal = true;
                customPPVolume.priority = 100f;
                var profile = ScriptableObject.CreateInstance<PostProcessProfile>();
                customColorGrading = profile.AddSettings<ColorGrading>();
                customColorGrading.enabled.Override(true);
                customColorGrading.gradingMode.Override(GradingMode.HighDefinitionRange);
                customPPVolume.sharedProfile = profile;
            }

            customPPVolume.enabled = cfgEnableColorGrading;
            if (customColorGrading != null)
            {
                customColorGrading.postExposure.Override(cfgExposure);
                customColorGrading.gamma.Override(new Vector4(1f, 1f, 1f, cfgGamma));
                customColorGrading.contrast.Override(cfgContrast);
                customColorGrading.saturation.Override(cfgSaturation);
                customColorGrading.temperature.Override(cfgTemperature);
                customColorGrading.tint.Override(cfgTint);

                // Authentic Vibrance via satVsSatCurve (boosts muted/mid-low saturation while leaving vivid colors alone)
                float vNorm = Mathf.Clamp(cfgVibrance / 100f, -1f, 1f);
                float midY = Mathf.Clamp01(0.5f + vNorm * 0.25f);
                var curve = new AnimationCurve(
                    new Keyframe(0.0f, 0.5f),
                    new Keyframe(0.35f, midY),
                    new Keyframe(1.0f, 0.5f)
                );
                customColorGrading.satVsSatCurve.Override(new Spline(curve, 0.5f, false, new Vector2(0f, 1f)));
            }
            ApplyAmbientOcclusion();
        }

        private static Color32[] ReadTexturePixelsSafe(Texture2D src)
        {
            if (src == null) return null;
            try
            {
                if (src.isReadable) return src.GetPixels32();
            }
            catch { }
            RenderTexture rt = null;
            RenderTexture prev = RenderTexture.active;
            Texture2D tmp = null;
            try
            {
                rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(src, rt);
                RenderTexture.active = rt;
                tmp = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false, false);
                tmp.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0);
                tmp.Apply(false, false);
                return tmp.GetPixels32();
            }
            finally
            {
                RenderTexture.active = prev;
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (tmp != null) Destroy(tmp);
            }
        }

        private readonly Dictionary<Material, Texture2D> origMatMainTex = new Dictionary<Material, Texture2D>();

        private void ApplyBakedAO(bool force = false)
        {
            try
            {
                var currAvatar = GetCurrentAvatarObject();
                if (currAvatar == null) return;
                string mk = GetActiveModelKey();
                int avId = currAvatar.GetInstanceID();
                if (!force && avId == lastAppliedAOAvatarId && string.Equals(mk, lastAppliedAOModelKey, StringComparison.OrdinalIgnoreCase))
                    return;

                lastAppliedAOAvatarId = avId;
                lastAppliedAOModelKey = mk;

                var renderers = currAvatar.GetComponentsInChildren<Renderer>(true);
                if (renderers == null || renderers.Length == 0) return;

                if (!cfgEnableBakedAO || cfgBakedAOStrength <= 0.001f)
                {
                    // Restore original untouched textures immediately
                    foreach (var r in renderers)
                    {
                        if (r == null) continue;
                        var mats = r.sharedMaterials;
                        for (int i = 0; i < mats.Length; i++)
                        {
                            var m = mats[i];
                            if (m != null && origMatMainTex.TryGetValue(m, out var origTex) && origTex != null)
                            {
                                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", origTex);
                                if (m.HasProperty("_ShadeTexture")) m.SetTexture("_ShadeTexture", origTex);
                            }
                        }
                    }
                    return;
                }

                // Locate baked AO map for this model (skip TurboGranny_Cat — her bright hand-painted texture stays crisper without Cycles AO)
                if (mk.IndexOf("TurboGranny", StringComparison.OrdinalIgnoreCase) >= 0) return;
                string aoPath = Path.Combine(cfgCompassRoot, "vrm_output", "ao_maps", mk + "_ao.png");
                if (!File.Exists(aoPath))
                {
                    DandadanBootstrap.Log($"BakedAO: map not found for {mk} at {aoPath}");
                    return;
                }

                if (!cachedAOMapBytes.TryGetValue(aoPath, out byte[] aoPngBytes))
                {
                    aoPngBytes = File.ReadAllBytes(aoPath);
                    cachedAOMapBytes[aoPath] = aoPngBytes;
                }

                Texture2D aoTex = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
                var icType = Type.GetType("UnityEngine.ImageConversion, UnityEngine.ImageConversionModule");
                var loadM = icType?.GetMethod("LoadImage", new[] { typeof(Texture2D), typeof(byte[]), typeof(bool) });
                if (loadM == null || !(bool)loadM.Invoke(null, new object[] { aoTex, aoPngBytes, false }))
                {
                    Destroy(aoTex);
                    return;
                }
                int aoW = aoTex.width, aoH = aoTex.height;
                Color32[] aoPixels = aoTex.GetPixels32();
                Destroy(aoTex);

                float strength = Mathf.Clamp01(cfgBakedAOStrength);
                // Soft warm-violet anime shadow tint
                const float tintR = 0.82f, tintG = 0.72f, tintB = 0.84f;
                float floorR = (1f - strength) * tintR;
                float floorG = (1f - strength) * tintG;
                float floorB = (1f - strength) * tintB;

                var perTexComposite = new Dictionary<Texture2D, Texture2D>();
                int appliedCount = 0;

                foreach (var r in renderers)
                {
                    if (r == null || IsShadowMesh(r)) continue;
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        var m = mats[i];
                        if (m == null || !m.HasProperty("_MainTex")) continue;
                        // Skip eyes/mouth/blink/glasses/backpack materials so they stay 100% crisp
                        string mn = m.name.ToLowerInvariant();
                        if (mn.Contains("eye") || mn.Contains("mouth") || mn.Contains("blink") || mn.Contains("glass") || mn.Contains("tgbackpack")) continue;

                        if (!origMatMainTex.TryGetValue(m, out Texture2D baseTex) || baseTex == null)
                        {
                            baseTex = m.GetTexture("_MainTex") as Texture2D;
                            if (baseTex == null) continue;
                            origMatMainTex[m] = baseTex;
                        }

                        if (!perTexComposite.TryGetValue(baseTex, out Texture2D compTex))
                        {
                            if (!origBakedBaseTextures.TryGetValue(baseTex, out Color32[] srcPx) || srcPx == null)
                            {
                                srcPx = ReadTexturePixelsSafe(baseTex);
                                if (srcPx == null || srcPx.Length == 0) continue;
                                origBakedBaseTextures[baseTex] = srcPx;
                            }

                            int bw = baseTex.width, bh = baseTex.height;
                            if (!compositeAOTextures.TryGetValue(baseTex, out compTex) || compTex == null || compTex.width != bw || compTex.height != bh)
                            {
                                if (compTex != null) Destroy(compTex);
                                compTex = new Texture2D(bw, bh, TextureFormat.RGBA32, true, false);
                                compTex.name = baseTex.name + "_BakedAO";
                                compTex.wrapMode = baseTex.wrapMode;
                                compTex.filterMode = baseTex.filterMode;
                                compositeAOTextures[baseTex] = compTex;
                            }

                            Color32[] dstPx = new Color32[srcPx.Length];
                            bool sameSize = (bw == aoW && bh == aoH);
                            for (int y = 0; y < bh; y++)
                            {
                                int ay = sameSize ? y : (y * aoH / bh);
                                int rowB = y * bw;
                                int rowA = ay * aoW;
                                for (int x = 0; x < bw; x++)
                                {
                                    int ax = sameSize ? x : (x * aoW / bw);
                                    float ao = aoPixels[rowA + ax].r * (1f / 255f);
                                    float fR = floorR + (1f - floorR) * ao;
                                    float fG = floorG + (1f - floorG) * ao;
                                    float fB = floorB + (1f - floorB) * ao;
                                    Color32 s = srcPx[rowB + x];
                                    dstPx[rowB + x] = new Color32(
                                        (byte)Mathf.Clamp((int)(s.r * fR + 0.5f), 0, 255),
                                        (byte)Mathf.Clamp((int)(s.g * fG + 0.5f), 0, 255),
                                        (byte)Mathf.Clamp((int)(s.b * fB + 0.5f), 0, 255),
                                        s.a);
                                }
                            }
                            compTex.SetPixels32(dstPx);
                            compTex.Apply(true, false);
                            perTexComposite[baseTex] = compTex;
                        }

                        m.SetTexture("_MainTex", compTex);
                        if (m.HasProperty("_ShadeTexture")) m.SetTexture("_ShadeTexture", compTex);
                        appliedCount++;
                    }
                }
                DandadanBootstrap.Log($"BakedAO: applied to {appliedCount} mat(s) on {mk} (strength={strength:F2})");
            }
            catch (Exception ex) { DandadanBootstrap.Log($"ApplyBakedAO error: {ex.Message}"); }
        }

        private void ApplyAmbientOcclusion()
        {
            try
            {
                var cam = Camera.main;
                if (cam == null) return;
                var ppLayer = cam.GetComponent<PostProcessLayer>();
                if (ppLayer == null) return;

                if (cfgEnableDynamicAO)
                    cam.depthTextureMode |= DepthTextureMode.Depth | DepthTextureMode.DepthNormals;

                // Prefer driving MateEngineX's own built-in Ambient Occlusion PostProcessVolume directly
                PostProcessVolume activeVol = null;
                AmbientOcclusion activeAO = null;
                var toggles = FindFirstObjectByType<SettingsHandlerToggles>(FindObjectsInactive.Include);
                if (toggles != null && GetField(toggles, "ambientOcclusionObject") is GameObject stockAo && stockAo != null)
                {
                    stockAo.SetActive(cfgEnableDynamicAO);
                    var spv = stockAo.GetComponent<PostProcessVolume>();
                    if (spv != null)
                    {
                        spv.isGlobal = true;
                        spv.priority = 101f;
                        spv.weight = 1f;
                        spv.enabled = cfgEnableDynamicAO;
                        if (spv.profile != null && spv.profile.TryGetSettings(out AmbientOcclusion sAo))
                        {
                            activeVol = spv;
                            activeAO = sAo;
                        }
                    }
                    if (customAOVolume != null) customAOVolume.enabled = false;
                }

                if (activeAO == null)
                {
                    if (customAOVolume == null)
                    {
                        var volGo = new GameObject("DandadanAmbientOcclusionVolume");
                        DontDestroyOnLoad(volGo);
                        int layerMask = ppLayer.volumeLayer.value;
                        for (int i = 0; i < 32; i++)
                        {
                            if ((layerMask & (1 << i)) != 0) { volGo.layer = i; break; }
                        }
                        customAOVolume = volGo.AddComponent<PostProcessVolume>();
                        customAOVolume.isGlobal = true;
                        customAOVolume.priority = 101f;
                        var profile = ScriptableObject.CreateInstance<PostProcessProfile>();
                        customAO = profile.AddSettings<AmbientOcclusion>();
                        customAO.enabled.Override(true);
                        customAOVolume.sharedProfile = profile;
                    }
                    customAOVolume.enabled = cfgEnableDynamicAO;
                    activeVol = customAOVolume;
                    activeAO = customAO;
                }

                if (activeAO != null)
                {
                    activeAO.active = cfgEnableDynamicAO;
                    activeAO.enabled.Override(cfgEnableDynamicAO);
                    activeAO.mode.Override(cfgAOMode == 1 ? AmbientOcclusionMode.ScalableAmbientObscurance : AmbientOcclusionMode.MultiScaleVolumetricObscurance);
                    activeAO.intensity.Override(Mathf.Clamp(cfgAOIntensity, 0f, 4f));
                    activeAO.thicknessModifier.Override(Mathf.Clamp(cfgAOThickness, 1f, 10f));
                    activeAO.radius.Override(Mathf.Clamp(cfgAORadius, 0.02f, 2f));
                    activeAO.directLightingStrength.Override(Mathf.Clamp01(cfgAODirectLight));
                    activeAO.ambientOnly.Override(false);
                    activeAO.color.Override(new Color(Mathf.Clamp01(cfgAOR), Mathf.Clamp01(cfgAOG), Mathf.Clamp01(cfgAOB), 1f));
                    activeAO.quality.Override(AmbientOcclusionQuality.High);
                    DandadanBootstrap.Log($"AODiag: en={cfgEnableDynamicAO} mode={activeAO.mode.value} int={activeAO.intensity.value:F2} rad={activeAO.radius.value:F2} vol={(activeVol != null ? activeVol.gameObject.name : "null")} camPath={cam.actualRenderingPath} hdr={cam.allowHDR}");
                }
            }
            catch (Exception ex) { DandadanBootstrap.Log($"ApplyAmbientOcclusion error: {ex.Message}"); }
        }

        private void SetRenderersEnabled(GameObject go, bool enabled)
        {
            if (go == null) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                r.enabled = enabled;
        }

        private void ToggleHideAvatar()
        {
            avatarHidden = !avatarHidden;
            SetRenderersEnabled(GetCurrentAvatarObject(), !avatarHidden);
            if (tandemInstance != null)
                SetRenderersEnabled(tandemInstance.Root, !avatarHidden);
            statusMessage = avatarHidden
                ? (hkHide.Vk != 0 ? $"Avatar Hidden ({hkHide.Format()} to show)" : "Avatar Hidden")
                : "Avatar Visible";
        }

        private void ToggleFreezeFrame()
        {
            avatarFrozen = !avatarFrozen;
            ApplyFreezeState();
            statusMessage = avatarFrozen
                ? (hkFreeze.Vk != 0 ? $"Frame Frozen ({hkFreeze.Format()} to unfreeze)" : "Frame Frozen")
                : "Animation Resumed";
        }

        private void ApplyFreezeState()
        {
            float spd = avatarFrozen ? 0f : 1f;
            var anim = GetCurrentAvatarAnimator();
            if (anim != null) anim.speed = spd;
            if (mainGraphActive && mainGraph.IsValid())
                mainGraph.GetRootPlayable(0).SetSpeed(spd);
            if (tandemInstance != null && tandemInstance.Root != null)
            {
                var oAnim = tandemInstance.Root.GetComponentInChildren<Animator>();
                if (oAnim != null) oAnim.speed = spd;
            }
            if (tandemGraphActive && tandemGraph.IsValid())
                tandemGraph.GetRootPlayable(0).SetSpeed(spd);
            // Also pause VRM SpringBone components while frozen
            var go = GetCurrentAvatarObject();
            if (go != null)
            {
                foreach (var sb in go.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (sb != null && sb.GetType().Name.IndexOf("SpringBone", StringComparison.OrdinalIgnoreCase) >= 0)
                        sb.enabled = !avatarFrozen;
                }
            }
        }

        private void LoadCompassAnimationBundles()
        {
            momoCompassPoses.Clear();
            okarunCompassPoses.Clear();
            okarunTurboCompassPoses.Clear();
            LoadPoseFolder(Path.Combine(cfgCompassRoot, "compass_anims", "momo"), "momo", momoCompassPoses);
            LoadPoseFolder(Path.Combine(cfgCompassRoot, "compass_anims", "okarun"), "okarun", okarunCompassPoses);
            LoadPoseFolder(Path.Combine(cfgCompassRoot, "compass_anims", "okarun_turbo"), "okarun_turbo", okarunTurboCompassPoses);
            DandadanBootstrap.Log($"Loaded #COMPASS .cmusc anims: momo={momoCompassPoses.Count}, okarun={okarunCompassPoses.Count}, okarun_turbo={okarunTurboCompassPoses.Count}");
        }

        private void LoadPoseFolder(string dir, string category, List<CompassPoseClip> target)
        {
            if (!Directory.Exists(dir)) return;
            foreach (var f in Directory.GetFiles(dir, "*.cmusc").OrderBy(x => x))
            {
                try
                {
                    var clip = CompassPoseClip.Load(f, category);
                    if (clip != null) target.Add(clip);
                }
                catch (Exception ex) { DandadanBootstrap.Log($"Pose load error ({Path.GetFileName(f)}): {ex.Message}"); }
            }
        }

        // The vo_hero_do00_ lines hold both of his voices: menu lines are regular Okarun, battle lines are Turbo.
        private static string OkarunVoiceFor(string n, bool turbo)
        {
            string l =
                n.Contains("game_start") ? (turbo ? "game_start*" : "home_start02") :
                n.Contains("gacha") && n.Contains("result") ? (turbo ? "life_max*" : "gacha_result*") :
                n.Contains("gacha") ? (turbo ? "cap_start*" : "gacha_start*") :
                n.Contains("error") ? (turbo ? "debuff*" : "reaction07_01") :
                n.Contains("landing") ? (turbo ? "landing*" : "home_start03") :
                n.Contains("medal") ? (turbo ? "thx_buff*" : "medal*") :
                n.Contains("respawn") ? (turbo ? "respown*" : "reaction05_05") :
                n.Contains("skill_start") ? (turbo ? "sp_start*" : "reaction09*") :
                n.Contains("reaction01") ? (turbo ? "taunt*" : "reaction01*") :
                n.Contains("reaction02") ? (turbo ? "stan01" : "reaction02*") :
                n.Contains("reaction03") ? (turbo ? "card_skill0*" : "inbox*") :
                n.Contains("reaction04") ? (turbo ? "other*" : "reaction04*") :
                n.Contains("reaction05") ? (turbo ? "passive*" : "selected*") :
                n.Contains("reaction06") ? (turbo ? "kill_enemy*" : "reaction06*") :
                n.Contains("idle") ? (turbo ? "game_start*" : "home_start*") :
                turbo ? "taunt*" : "pose*";
            return "vo_hero_do00_" + l + ".wav";
        }

        private string GetVoicePatternForCompassAnim(string animName, bool isOkarun)
        {
            string who = GetActiveCharacterKey();
            if (who == "cat") return null; // she has no voice lines
            if (isOkarun) return OkarunVoiceFor((animName ?? "").ToLowerInvariant(), who == "turbo");
            string p = "vo_hero_dm00_";
            if (string.IsNullOrEmpty(animName)) return p + "pose*.wav";
            string n = animName.ToLowerInvariant();

            if (n.Contains("game_start")) return p + "game_start*.wav";
            if (n.Contains("gacha") && n.Contains("result")) return p + "gacha_result*.wav";
            if (n.Contains("gacha")) return p + "gacha_start*.wav";
            if (n.Contains("error")) return p + "debuff*.wav";
            if (n.Contains("landing")) return p + "landing*.wav";
            if (n.Contains("medal")) return p + "medal*.wav";
            if (n.Contains("respawn")) return p + "respown*.wav";
            if (n.Contains("skill_start")) return p + "sp_start*.wav";
            if (n.Contains("reaction01")) return p + "reaction01*.wav";
            if (n.Contains("reaction02")) return p + "reaction02*.wav";
            if (n.Contains("reaction03")) return p + "reaction03*.wav";
            if (n.Contains("reaction04")) return p + "reaction10*.wav";
            if (n.Contains("reaction05")) return p + "reaction08.wav";
            if (n.Contains("reaction06")) return p + "reaction06*.wav";
            if (n.Contains("idle")) return p + "home_start*.wav";
            return p + "pose*.wav";
        }

        private void PlayCompassPose(CompassPoseClip clip, string optionalWavPattern = null, bool loop = false)
        {
            if (clip == null) return;
            var anim = GetCurrentAvatarAnimator();
            // Capture current live anatomical pose BEFORE stopping previous clip so transitions crossfade directly (zero idle snap!)
            if (anim != null) mainCompassRunner.CaptureSnapshot(anim, 0.38f);
            bool destroyedGraph = false;
            if (mainGraphActive && mainGraph.IsValid()) { mainGraph.Destroy(); destroyedGraph = true; }
            mainGraphActive = false;
            mainClipRemaining = 0f;
            manualAnimClipName = clip.Name;
            if (destroyedGraph) mainCompassRunner.ResetCache();
            if (anim != null) anim.enabled = true;
            mainCompassRunner.Play(clip, loop);
            cfgLastAnimName = clip.Name;
            cfgLastAnimIsCompass = true;
            cfgLastAnimOkarun = clip.Category != "momo";
            cfgLastAnimHold = loop;
            SaveConfig();
            statusMessage = loop ? $"Holding #COMPASS: {clip.Name}" : $"Playing #COMPASS: {clip.Name} ({clip.Duration:F1}s)";
            if (cfgPlayVoiceWithAnim && !string.IsNullOrEmpty(optionalWavPattern))
                TryPlayWav(optionalWavPattern);
        }

        private void PlayClipOnMain(AnimationClip clip, string optionalWavPattern = null, bool holdLoop = false)
        {
            var anim = GetCurrentAvatarAnimator();
            if (anim == null || clip == null) { statusMessage = "No active Animator found"; return; }
            // Snapshot current pose so PlayableGraph clip smoothly eases in over 0.35s instead of 1-frame popping!
            mainCompassRunner.BeginFadeOut(anim, 0.35f);
            if (mainGraphActive && mainGraph.IsValid()) mainGraph.Destroy();

            mainGraph = PlayableGraph.Create("CompassMainAnim");
            mainGraph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            var output = AnimationPlayableOutput.Create(mainGraph, "AnimOut", anim);
            var playable = AnimationClipPlayable.Create(mainGraph, clip);
            playable.SetApplyFootIK(false);
            output.SetSourcePlayable(playable);
            mainGraph.Play();
            mainCompassRunner.ResetCache();
            mainGraphActive = true;
            manualAnimClipName = clip.name;
            mainClipRemaining = holdLoop ? float.PositiveInfinity : Mathf.Max(clip.length, 1.0f);
            cfgLastAnimName = clip.name;
            cfgLastAnimIsCompass = false;
            cfgLastAnimHold = holdLoop;
            SaveConfig();
            statusMessage = holdLoop ? $"Holding: {clip.name}" : $"Playing: {clip.name} ({clip.length:F1}s)";

            if (cfgPlayVoiceWithAnim && !string.IsNullOrEmpty(optionalWavPattern))
                TryPlayWav(optionalWavPattern);
        }

        // Mate's window lying pose is a different animation from the taskbar one the user tuned (spine, legs, arm, foot).
        // On a window, Momo plays the taskbar one so both look the same. True if the pose changed this frame.
        private bool UseTaskbarLyingPose(Animator anim)
        {
            const string lying = "PET_SIT_06";
            if (fallAnimRunning) { lyingPoseOnWindow = false; return false; }
            if (lyingPoseOnWindow)
            {
                if (mainGraphActive && manualAnimClipName == lying)
                {
                    if (GetField(GetCachedWh(), "wasSitting") is bool ws && ws) return false;
                    StopMainCustomAnim(false); // the window is gone
                }
                lyingPoseOnWindow = false;
                return true;
            }
            if (mainGraphActive || movementKind != "momo" || activeSitClipKey != "BETA_PET_WINDOW_LAY" ||
                IsUserDraggingNow() || !IsSittingOnAppWindow()) return false;
            RefreshMateAnimClips(anim);
            var clip = cachedMateClips.FirstOrDefault(c => c.name == lying);
            if (clip == null) return false;
            string prevName = cfgLastAnimName;
            bool prevCompass = cfgLastAnimIsCompass, prevHold = cfgLastAnimHold;
            PlayClipOnMain(clip, null, true);
            cfgLastAnimName = prevName;
            cfgLastAnimIsCompass = prevCompass;
            cfgLastAnimHold = prevHold;
            SaveConfig();
            return lyingPoseOnWindow = true;
        }

        private void StopMainCustomAnim(bool clearSavedAnim = true)
        {
            var anim = GetCurrentAvatarAnimator();
            bool hadCustom = mainGraphActive || mainCompassRunner.Active;
            if (hadCustom && anim != null)
                mainCompassRunner.BeginFadeOut(anim, 0.35f);
            else
                mainCompassRunner.Stop();
            bool destroyedGraph = false;
            if (mainGraphActive && mainGraph.IsValid()) { mainGraph.Destroy(); destroyedGraph = true; }
            mainGraphActive = false;
            mainClipRemaining = 0f;
            manualAnimClipName = "";
            if (destroyedGraph) mainCompassRunner.ResetCache();
            tandemCompassRunner.Stop();
            if (clearSavedAnim && !string.IsNullOrEmpty(cfgLastAnimName))
            {
                cfgLastAnimName = "";
                SaveConfig();
            }
        }

        private void RefreshMateAnimClips(Animator anim)
        {
            if (anim == null || anim.runtimeAnimatorController == null) return;
            if (anim.runtimeAnimatorController == cachedMateCtrl && cachedMateClips.Count > 0) return;
            cachedMateCtrl = anim.runtimeAnimatorController;
            cachedMateClips.Clear();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var clips = cachedMateCtrl.animationClips;
            if (clips != null)
            {
                foreach (var c in clips.OrderBy(x => x != null ? x.name : ""))
                {
                    if (c != null && !string.IsNullOrEmpty(c.name) && seen.Add(c.name))
                        cachedMateClips.Add(c);
                }
            }
        }

        private List<AnimationClip> GetFilteredMateClips(int filterTab, bool includeExcluded)
        {
            return cachedMateClips.Where(c =>
            {
                if (c == null) return false;
                if (!includeExcluded && ActiveExcludedAnims.Contains(c.name)) return false;
                string n = c.name;
                if (filterTab == 0) return n.IndexOf("sit", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("lay", StringComparison.OrdinalIgnoreCase) >= 0;
                if (filterTab == 1) return n.IndexOf("idle", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("stand", StringComparison.OrdinalIgnoreCase) >= 0;
                if (filterTab == 2) return n.IndexOf("dance", StringComparison.OrdinalIgnoreCase) >= 0;
                return true;
            }).ToList();
        }

        private void CycleNextAnimation()
        {
            if (animFilterTab == 4 && string.IsNullOrEmpty(activeSitClipKey))
            {
                var pool = (compassAnimCharOkarun ? okarunCompassPoses : momoCompassPoses)
                    .Where(c => !ActiveExcludedAnims.Contains(c.Name)).ToList();
                if (pool.Count == 0) { statusMessage = "No non-excluded #COMPASS anims"; return; }
                string cur = mainCompassRunner.Active ? mainCompassRunner.ActiveClip.Name : "";
                int ci = pool.FindIndex(c => string.Equals(c.Name, cur, StringComparison.OrdinalIgnoreCase));
                var nextPose = pool[(ci + 1) % pool.Count];
                string wavPat = GetVoicePatternForCompassAnim(nextPose.Name, compassAnimCharOkarun);
                PlayCompassPose(nextPose, wavPat, manualAnimHold);
                return;
            }

            var anim = GetCurrentAvatarAnimator();
            RefreshMateAnimClips(anim);
            if (cachedMateClips.Count == 0) { statusMessage = "No animations loaded"; return; }

            int tab = !string.IsNullOrEmpty(activeSitClipKey) ? 0 : animFilterTab;
            var list = GetFilteredMateClips(tab, false);
            if (list.Count == 0) list = GetFilteredMateClips(3, false);
            if (list.Count == 0) { statusMessage = "All animations are excluded!"; return; }

            string curName = mainGraphActive ? manualAnimClipName : "";
            if (string.IsNullOrEmpty(curName) && anim != null)
            {
                var clips = anim.GetCurrentAnimatorClipInfo(0);
                if (clips != null && clips.Length > 0 && clips[0].clip != null) curName = clips[0].clip.name;
            }
            int idx = list.FindIndex(c => string.Equals(c.name, curName, StringComparison.OrdinalIgnoreCase));
            var next = list[(idx + 1) % list.Count];
            PlayClipOnMain(next, null, manualAnimHold);
        }

        private string GetActiveModelKey()
        {
            string hint = !string.IsNullOrEmpty(lastSwitchedVrmName) ? Path.GetFileNameWithoutExtension(lastSwitchedVrmName) : "";
            if (string.IsNullOrEmpty(hint))
            {
                var av = GetCurrentAvatarObject();
                if (av != null)
                {
                    foreach (var r in av.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        if (r != null && !string.IsNullOrEmpty(r.gameObject.name) &&
                            (r.gameObject.name.IndexOf("Momo", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             r.gameObject.name.IndexOf("Okarun", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             r.gameObject.name.IndexOf("Turbo", StringComparison.OrdinalIgnoreCase) >= 0) &&
                            r.gameObject.name.IndexOf("Blink", StringComparison.OrdinalIgnoreCase) < 0)
                        {
                            hint = r.gameObject.name;
                            break;
                        }
                    }
                }
            }
            if (string.IsNullOrEmpty(hint))
            {
                try
                {
                    string settingsFile = Path.Combine(Application.persistentDataPath, "settings.json");
                    if (File.Exists(settingsFile))
                    {
                        string txt = File.ReadAllText(settingsFile);
                        int idx = txt.IndexOf("\"selectedModelPath\"", StringComparison.OrdinalIgnoreCase);
                        if (idx >= 0)
                        {
                            int q1 = txt.IndexOf('"', idx + 20);
                            int q2 = q1 >= 0 ? txt.IndexOf('"', q1 + 1) : -1;
                            if (q1 >= 0 && q2 > q1) hint = Path.GetFileNameWithoutExtension(txt.Substring(q1 + 1, q2 - q1 - 1));
                        }
                    }
                }
                catch { }
            }
            if (string.IsNullOrEmpty(hint)) return "default";
            var chars = hint.Where(c => char.IsLetterOrDigit(c) || c == '_' || c == '-').ToArray();
            string clean = chars.Length > 0 ? new string(chars) : "default";
            // Canonicalize mesh names (Momo_Outfit_00/01/02) to VRM filenames (Momo_Ayase_00/01/02)
            // so switching via Models tab vs MateEngine startup ALWAYS uses the exact same key!
            if (clean.StartsWith("Momo_Outfit_", StringComparison.OrdinalIgnoreCase))
                clean = "Momo_Ayase_" + clean.Substring("Momo_Outfit_".Length);
            return clean;
        }

        private bool IsFullscreenOnSameMonitor()
        {
            try
            {
                IntPtr unityHwnd = GetUnityHwnd();
                IntPtr fg = GetForegroundWindow();
                if (unityHwnd == IntPtr.Zero || fg == IntPtr.Zero || fg == unityHwnd) return false;
                if (!IsWindowVisible(fg) || IsIconic(fg)) return false;

                // Ignore Windows desktop shell / taskbar / lock screen windows
                var sb = new System.Text.StringBuilder(64);
                if (GetClassName(fg, sb, sb.Capacity) > 0)
                {
                    string cls = sb.ToString();
                    if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" ||
                        cls == "Shell_SecondaryTrayWnd" || cls == "Windows.UI.Core.CoreWindow")
                        return false;
                }

                // Only trigger if the fullscreen window is on the SAME monitor as MateEngineX
                IntPtr hMonUnity = MonitorFromWindow(unityHwnd, 2);
                IntPtr hMonFg = MonitorFromWindow(fg, 2);
                if (hMonUnity == IntPtr.Zero || hMonFg != hMonUnity) return false;

                var mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
                if (!GetMonitorInfo(hMonFg, ref mi)) return false;
                if (!GetWindowRect(fg, out RECT fgr)) return false;

                // True fullscreen covers the entire monitor rect (including over the taskbar),
                // whereas a normal maximized window stops at rcWork (above the taskbar).
                bool coversFullMon = fgr.Left <= mi.rcMonitor.Left + 4 &&
                                     fgr.Top <= mi.rcMonitor.Top + 4 &&
                                     fgr.Right >= mi.rcMonitor.Right - 4 &&
                                     fgr.Bottom >= mi.rcMonitor.Bottom - 4;
                return coversFullMon;
            }
            catch { return false; }
        }

        private bool GetCurrentMonitorInfoEx(out RECT monRect, out RECT workRect, out int monIndex)
        {
            monRect = new RECT();
            workRect = new RECT();
            monIndex = 0;
            try
            {
                IntPtr hwnd = GetUnityHwnd();
                if (hwnd == IntPtr.Zero) return false;
                IntPtr hMon = MonitorFromWindow(hwnd, 2);
                var mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
                if (GetMonitorInfo(hMon, ref mi))
                {
                    monRect = mi.rcMonitor;
                    workRect = mi.rcWork;
                    var all = new List<RECT>();
                    EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hm, IntPtr hdc, ref RECT r, IntPtr d) => { all.Add(r); return true; }, IntPtr.Zero);
                    for (int i = 0; i < all.Count; i++)
                    {
                        if (all[i].Left == monRect.Left && all[i].Top == monRect.Top) { monIndex = i; break; }
                    }
                    return true;
                }
            }
            catch { }
            return false;
        }

        private string GetResolutionProfileKey()
        {
            if (GetCurrentMonitorInfoEx(out RECT mon, out _, out _))
            {
                int w = Mathf.Max(1, mon.Right - mon.Left);
                int h = Mathf.Max(1, mon.Bottom - mon.Top);
                return $"{w}x{h}";
            }
            return $"{Screen.width}x{Screen.height}";
        }

        private float GetTaskbarWorldY()
        {
            var cam = Camera.main;
            var av = GetCurrentAvatarObject();
            if (cam == null || av == null) return float.NaN;
            float depth = Mathf.Abs(av.transform.position.z - cam.transform.position.z);
            float tbPx = GetCurrentMonitorTaskbarPixels();
            return cam.ScreenToWorldPoint(new Vector3(Screen.width * 0.5f, tbPx, depth)).y;
        }

        private float GetWinYCompensation() => 0f;

        // MateEngineX's RuntimeModelStats.HasProperArmature() checks for a bone named exactly "Hips"
        // with a parent that isn't the model root. Our VRM uses "Character1_Hips", so we add a child
        // named "Hips" under it to satisfy the check and flip the label to "Bones: Perfect".
        private void EnsureHipsAliasBone(GameObject model)
        {
            try
            {
                if (model == null) return;
                var allT = model.GetComponentsInChildren<Transform>(true);
                foreach (var t in allT)
                    if (t.name == "Hips") return; // already exists
                foreach (var t in allT)
                {
                    if (t.name.EndsWith("Hips", StringComparison.OrdinalIgnoreCase) && t.name != "Hips")
                    {
                        var alias = new GameObject("Hips");
                        alias.transform.SetParent(t, false);
                        DandadanBootstrap.Log($"Added 'Hips' alias under '{t.name}' for RuntimeModelStats");
                        return;
                    }
                }
            }
            catch (Exception ex) { DandadanBootstrap.Log($"EnsureHipsAlias error: {ex.Message}"); }
        }

        private bool IsSittingOnAppWindow()
        {
            try
            {
                var wh = FindFirstObjectByType<AvatarWindowHandler>();
                if (wh == null) return false;
                if (!(GetField(wh, "wasSitting") is bool ws && ws)) return false;
                if (GetField(wh, "snappedHWND") is IntPtr sh && sh != IntPtr.Zero && GetWindowRect(sh, out RECT sr))
                {
                    if (GetCurrentMonitorInfoEx(out _, out RECT work, out _))
                    {
                        // Sitting on an app window if its top edge is clearly above the taskbar top (work.Bottom)
                        return sr.Top < work.Bottom - 25;
                    }
                }
            }
            catch { }
            return false;
        }

        private float GetResSitBias()
        {
            string res = GetResolutionProfileKey();
            float b = cfgResSitBias.TryGetValue(res, out float rb) ? rb : 0f;
            if (IsSittingOnAppWindow()) b += cfgWinSitBias;
            return b;
        }

        // Okarun borrows Momo's seat heights, which were tuned to her skirt, so his trousers hung 9-31 px above the edge (size 0.5).
        // Measured per pose; one full unit is about 545 px at that size.
        private float GetSeatContactFix(string sitClipKey)
        {
            if (string.IsNullOrEmpty(sitClipKey) || sitClipKey == "PET_SIT_06") return 0f;
            string mk = GetActiveModelKey();
            if (mk.IndexOf("Momo", StringComparison.OrdinalIgnoreCase) >= 0) return sitClipKey == "PET_SIT_03" ? 0.013f : 0f;
            if (mk.IndexOf("Okarun", StringComparison.OrdinalIgnoreCase) < 0) return 0f;
            if (sitClipKey == "PET_SIT_05") return 0.017f;
            return (sitClipKey == "PET_SIT_03" ? 0.057f : 0.040f) - (mk.IndexOf("Turbo", StringComparison.OrdinalIgnoreCase) >= 0 ? 0.018f : 0f);
        }

        private float GetSavedSitYOffset(string sitClipKey)
        {
            float bias = GetResSitBias() + GetWinYCompensation() + GetSeatContactFix(sitClipKey);
            if (string.IsNullOrEmpty(sitClipKey)) return cfgSitYOffset + bias;
            string res = GetResolutionProfileKey();
            string mk = GetActiveModelKey();
            // 1. Exact resolution + model + pose
            if (cfgPerSitYOffsets.TryGetValue($"{res}__{mk}__{sitClipKey}", out float resModelVal))
                return resModelVal + bias;
            // Small cat model should NOT inherit human Momo/Okarun's negative sitting Y offsets
            if (mk.IndexOf("TurboGranny", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                if (cfgPerSitYOffsets.TryGetValue($"{mk}__{sitClipKey}", out float catVal))
                    return catVal + bias;
                return bias;
            }
            // 2. Exact resolution + base pose
            if (cfgPerSitYOffsets.TryGetValue($"{res}__{sitClipKey}", out float resBaseVal))
                return resBaseVal + bias;
            // 3. Model + pose (any resolution fallback + this resolution's global bias!)
            if (cfgPerSitYOffsets.TryGetValue($"{mk}__{sitClipKey}", out float modelVal))
                return modelVal + bias;
            // 4. Base pose fallback + this resolution's global bias
            if (cfgPerSitYOffsets.TryGetValue(sitClipKey, out float baseVal))
                return baseVal + bias;
            return cfgSitYOffset + bias;
        }

        private void SetSavedSitYOffset(string sitClipKey, float val)
        {
            float baseVal = val - GetResSitBias() - GetWinYCompensation() - GetSeatContactFix(sitClipKey);
            if (string.IsNullOrEmpty(sitClipKey))
            {
                cfgSitYOffset = baseVal;
                cfgHasSavedSitYOffset = true;
                return;
            }
            string res = GetResolutionProfileKey();
            string mk = GetActiveModelKey();
            cfgPerSitYOffsets[$"{res}__{mk}__{sitClipKey}"] = baseVal;
            if (mk.EndsWith("_00", StringComparison.OrdinalIgnoreCase))
                cfgPerSitYOffsets[$"{res}__{sitClipKey}"] = baseVal;
        }

        private float GetSavedSitBone(Dictionary<string, float> dict, string sitClipKey)
        {
            if (string.IsNullOrEmpty(sitClipKey)) return 0f;
            string res = GetResolutionProfileKey();
            string mk = GetActiveModelKey();
            if (dict.TryGetValue($"{res}__{mk}__{sitClipKey}", out float rmv)) return rmv;
            if (dict.TryGetValue($"{res}__{sitClipKey}", out float rbv)) return rbv;
            if (dict.TryGetValue($"{mk}__{sitClipKey}", out float mv)) return mv;
            if (dict.TryGetValue(sitClipKey, out float bv)) return bv;
            return 0f;
        }

        private void SetSavedSitBone(Dictionary<string, float> dict, string sitClipKey, float val)
        {
            if (string.IsNullOrEmpty(sitClipKey)) return;
            string res = GetResolutionProfileKey();
            string mk = GetActiveModelKey();
            dict[$"{res}__{mk}__{sitClipKey}"] = val;
            if (mk.EndsWith("_00", StringComparison.OrdinalIgnoreCase))
                dict[$"{res}__{sitClipKey}"] = val;
        }

        private bool GetSavedSitClip(string sitClipKey)
        {
            if (string.IsNullOrEmpty(sitClipKey)) return false;
            if (cfgPerSitClip.TryGetValue(sitClipKey, out bool v)) return v;
            // Default ON only for lying-flat poses (e.g. PET_SIT_06 / LAY); OFF for dangling-leg poses so legs render over taskbar!
            string up = sitClipKey.ToUpperInvariant();
            return up.Contains("SIT_06") || up.Contains("LAY");
        }

        private float GetModelHeadMaxRot()
        {
            string mk = GetActiveModelKey();
            if (cfgModelHeadMaxRot.TryGetValue(mk, out float v)) return v;
            return mk.IndexOf("TurboGranny", StringComparison.OrdinalIgnoreCase) >= 0 ? 22f : 90f;
        }

        private float GetModelSpineMaxRot()
        {
            string mk = GetActiveModelKey();
            if (cfgModelSpineMaxRot.TryGetValue(mk, out float v)) return v;
            return mk.IndexOf("TurboGranny", StringComparison.OrdinalIgnoreCase) >= 0 ? 18f : 90f;
        }

        private float GetModelHeadPitch()
        {
            string mk = GetActiveModelKey();
            if (cfgModelHeadPitch.TryGetValue(mk, out float v)) return v;
            return mk.IndexOf("TurboGranny", StringComparison.OrdinalIgnoreCase) >= 0 ? 12f : 0f;
        }

        private float GetModelHeadYaw()
        {
            string mk = GetActiveModelKey();
            return cfgModelHeadYaw.TryGetValue(mk, out float v) ? v : 0f;
        }

        private float GetModelHeadRoll()
        {
            string mk = GetActiveModelKey();
            return cfgModelHeadRoll.TryGetValue(mk, out float v) ? v : 0f;
        }

        private void ApplyGroinCoverSetting(Animator anim)
        {
            try
            {
                foreach (var handler in FindObjectsByType<PetVoiceReactionHandler>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (handler == null || handler.regions == null) continue;
                    foreach (var reg in handler.regions)
                    {
                        if (reg == null) continue;
                        string rn = reg.name ?? "";
                        string hp = reg.hoverAnimationParameter ?? "";
                        string hs = reg.hoverAnimationState ?? "";
                        bool isGroin =
                            hp.IndexOf("Intime", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            hs.IndexOf("Intime", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            rn.IndexOf("Intime", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            rn.IndexOf("Groin", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            rn.IndexOf("Skirt", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            rn.IndexOf("Pelvis", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            reg.targetBone == HumanBodyBones.Hips;
                        if (!isGroin) continue;

                        if (cfgDisableGroinCover)
                        {
                            if (!savedIntimeHoverRadii.ContainsKey(reg) && reg.hoverRadius > 0f)
                                savedIntimeHoverRadii[reg] = reg.hoverRadius;
                            if (!savedIntimeBones.ContainsKey(reg) && reg.bone != null)
                                savedIntimeBones[reg] = reg.bone;
                            // IMPORTANT: hoverRadius=-1 gets SQUARED to +1m in PetVoiceReactionHandler! Must use 0f + bone=null!
                            reg.hoverRadius = 0f;
                            reg.bone = null;
                            reg.wasHovering = false;
                            if (!loggedGroinRegions)
                            {
                                loggedGroinRegions = true;
                                DandadanBootstrap.Log($"DisableGroinCover: disabled VoiceRegion name='{rn}' param='{hp}' state='{hs}' bone={reg.targetBone}");
                            }
                        }
                        else
                        {
                            if (savedIntimeHoverRadii.TryGetValue(reg, out float origR))
                                reg.hoverRadius = origR;
                            if (savedIntimeBones.TryGetValue(reg, out Transform origB) && origB != null)
                                reg.bone = origB;
                        }
                    }
                }
                if (cfgDisableGroinCover && anim != null && anim.isActiveAndEnabled && anim.runtimeAnimatorController != null)
                {
                    foreach (var p in anim.parameters)
                    {
                        if (p.type == AnimatorControllerParameterType.Bool &&
                            p.name.IndexOf("Intime", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            if (anim.GetBool(p.nameHash))
                                anim.SetBool(p.nameHash, false);
                        }
                    }
                }
            }
            catch { }
        }

        private void ApplyCursorHeadTracking()
        {
            try
            {
                var sliders = FindFirstObjectByType<SettingsHandlerSliders>(FindObjectsInactive.Include);
                if (sliders == null) return;
                var sl = GetField(sliders, "headBlendSlider") as UnityEngine.UI.Slider;
                if (sl != null)
                {
                    if (cfgDisableCursorHeadTracking)
                    {
                        if (sl.value > 0.01f) savedHeadBlendBeforeDisable = sl.value;
                        if (sl.value != 0f) sl.value = 0f;
                    }
                    else
                    {
                        float restore = savedHeadBlendBeforeDisable > 0.01f ? savedHeadBlendBeforeDisable : 0.7f;
                        if (sl.value < 0.01f) sl.value = restore;
                    }
                }
                var slSpine = GetField(sliders, "spineBlendSlider") as UnityEngine.UI.Slider;
                if (slSpine != null)
                {
                    if (cfgDisableCursorSpineTracking)
                    {
                        if (slSpine.value > 0.01f) savedSpineBlendBeforeDisable = slSpine.value;
                        if (slSpine.value != 0f) slSpine.value = 0f;
                    }
                    else
                    {
                        float restoreS = savedSpineBlendBeforeDisable > 0.01f ? savedSpineBlendBeforeDisable : 0.5f;
                        if (slSpine.value < 0.01f) slSpine.value = restoreS;
                    }
                }
            }
            catch (Exception ex) { DandadanBootstrap.Log($"ApplyCursorHeadTracking error: {ex.Message}"); }
        }

        private float GetModelBodyPitch()
        {
            string mk = GetActiveModelKey();
            if (cfgModelBodyPitch.TryGetValue(mk, out float v)) return v;
            return 0f;
        }

        private void ApplySitYOffsetDirect(float val)
        {
            var sitSlider = GetSitYOffsetSlider();
            if (sitSlider != null)
            {
                if (sitSlider.minValue > -2.0f) sitSlider.minValue = -2.0f;
                if (sitSlider.maxValue < 2.0f) sitSlider.maxValue = 2.0f;
                // Force Slider.onValueChanged to fire even if value already matches (crucial after VRMLoader.LoadVRM swap!)
                if (Mathf.Abs(sitSlider.value - val) < 0.0001f)
                    sitSlider.value = val + 0.0002f;
                sitSlider.value = val;
            }
            foreach (var wh in FindObjectsByType<AvatarWindowHandler>(FindObjectsSortMode.None))
            {
                if (wh != null) SetField(wh, "windowSitYOffset", val);
            }
            liveSitYOffset = val;
        }

        private void LoadVoiceTranscripts()
        {
            voiceTranscripts.Clear();
            try
            {
                string csvPath = Path.Combine(cfgCompassRoot, "dandadan_audio", "voice_transcripts.csv");
                if (!File.Exists(csvPath)) return;
                foreach (var raw in File.ReadAllText(csvPath).Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (raw.StartsWith("Character,", StringComparison.OrdinalIgnoreCase)) continue;
                    var cols = ParseCsvLine(raw);
                    if (cols.Count >= 5 && !string.IsNullOrEmpty(cols[2]) && !string.IsNullOrEmpty(cols[4]))
                    {
                        string key = cols[2].Trim();
                        voiceTranscripts[key] = cols[4].Trim();
                        if (!string.IsNullOrEmpty(cols[3]))
                            voiceTranscriptsJP[key] = cols[3].Trim();
                    }
                }
                DandadanBootstrap.Log($"Loaded {voiceTranscripts.Count} EN voice transcripts for speech bubbles");
            }
            catch (Exception ex) { DandadanBootstrap.Log($"LoadVoiceTranscripts error: {ex.Message}"); }
        }

        private static List<string> ParseCsvLine(string line)
        {
            var res = new List<string>();
            bool inQ = false;
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '"')
                {
                    if (inQ && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                    else inQ = !inQ;
                }
                else if (c == ',' && !inQ) { res.Add(sb.ToString()); sb.Length = 0; }
                else sb.Append(c);
            }
            res.Add(sb.ToString());
            return res;
        }

        private void ShowVoiceBubbleForPath(string path, float clipLen)
        {
            if (string.IsNullOrEmpty(path)) return;
            string fname = Path.GetFileName(path);
            string en = "";
            string jp = "";
            if (voiceTranscripts.TryGetValue(fname, out en) && !string.IsNullOrEmpty(en))
            {
                activeSpeechText = en;
                speechBubbleTimer = Mathf.Max(2.2f, clipLen + 1.5f);
            }
            voiceTranscriptsJP.TryGetValue(fname, out jp);

            string fl = fname.ToLowerInvariant();
            string enLow = (en ?? "").ToLowerInvariant();
            if (fl.Contains("taunt") || fl.Contains("error") || fl.Contains("reaction08") || fl.Contains("attack") || fl.Contains("hs"))
            {
                activeVoiceMood = BlendShapePreset.Angry;
                activeDialogueEyeRow = enLow.Contains("!") ? 4 : 5;
                activeDialogueClosedMouthRow = 5;
            }
            else if (fl.Contains("reaction06") || fl.Contains("rank_down") || fl.Contains("dead") || fl.Contains("damage") || enLow.Contains("sigh") || enLow.Contains("bummed"))
            {
                activeVoiceMood = BlendShapePreset.Sorrow;
                activeDialogueEyeRow = 7;
                activeDialogueClosedMouthRow = 9;
            }
            else if (fl.Contains("home_start") || fl.Contains("win") || fl.Contains("medal") || fl.Contains("mission") || fl.Contains("pose") || enLow.Contains("?"))
            {
                activeVoiceMood = BlendShapePreset.Joy;
                activeDialogueEyeRow = enLow.Contains("?") ? 14 : 12;
                activeDialogueClosedMouthRow = 0;
            }
            else
            {
                activeVoiceMood = BlendShapePreset.Fun;
                activeDialogueEyeRow = enLow.Contains("!") ? 15 : 0;
                activeDialogueClosedMouthRow = 0;
            }
            BuildDialogueVisemes(string.IsNullOrEmpty(jp) ? en : jp, activeVoiceMood, enLow.Contains("!"));
            voicePlayStartTime = UnityEngine.Time.time;
            voicePlayDuration = Mathf.Max(0.25f, clipLen);
        }

        private void BuildDialogueVisemes(string text, BlendShapePreset mood, bool exclaim)
        {
            activeDialogueMouthRows.Clear();
            if (string.IsNullOrEmpty(text))
            {
                activeDialogueMouthRows.Add(2);
                activeDialogueMouthRows.Add(3);
                activeDialogueMouthRows.Add(8);
                return;
            }
            bool angry = (mood == BlendShapePreset.Angry);
            bool sad = (mood == BlendShapePreset.Sorrow);
            int rowA = angry ? (exclaim ? 10 : 6) : (sad ? 7 : 2);
            int rowI = angry ? 1 : 12;
            int rowU = 4;
            int rowE = angry ? 7 : 3;
            int rowO = exclaim ? 10 : 8;
            int rowC = activeDialogueClosedMouthRow;

            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                // Japanese Hiragana & Katakana exact vowel mapping
                if ("あかさたなはまやらわがざだばぱぁゃアカサタナハマヤラワガザダバパァャ".IndexOf(ch) >= 0)
                    activeDialogueMouthRows.Add(rowA);
                else if ("いきしちにひみりぎじぢびぴぃイキシチニヒミリギジヂビピィ".IndexOf(ch) >= 0)
                    activeDialogueMouthRows.Add(rowI);
                else if ("うくすつぬふむゆるぐずづぶぷぅゅウクスツヌフムユルグズヅブプゥュ".IndexOf(ch) >= 0)
                    activeDialogueMouthRows.Add(rowU);
                else if ("えけせてねへめれげぜでべぺぇエケセテネヘメレゲゼデベペェ".IndexOf(ch) >= 0)
                    activeDialogueMouthRows.Add(rowE);
                else if ("おこそとのほもよろをごぞどぼぽぉょオコソトノホモヨロヲゴゾドボポォョ".IndexOf(ch) >= 0)
                    activeDialogueMouthRows.Add(rowO);
                else if (ch == 'ん' || ch == 'ン' || ch == 'っ' || ch == 'ッ' || ch == '、' || ch == '。' || ch == ' ' || ch == ',' || ch == '.')
                    activeDialogueMouthRows.Add(rowC);
                else if (ch == 'ー')
                {
                    if (activeDialogueMouthRows.Count > 0)
                        activeDialogueMouthRows.Add(activeDialogueMouthRows[activeDialogueMouthRows.Count - 1]);
                }
                else
                {
                    // English fallback vowels/bilabials
                    char lc = char.ToLowerInvariant(ch);
                    if (lc == 'a') activeDialogueMouthRows.Add(rowA);
                    else if (lc == 'i' || lc == 'y') activeDialogueMouthRows.Add(rowI);
                    else if (lc == 'u' || lc == 'w') activeDialogueMouthRows.Add(rowU);
                    else if (lc == 'e') activeDialogueMouthRows.Add(rowE);
                    else if (lc == 'o') activeDialogueMouthRows.Add(rowO);
                    else if (lc == 'm' || lc == 'b' || lc == 'p') activeDialogueMouthRows.Add(rowC);
                }
            }
            if (activeDialogueMouthRows.Count == 0)
                activeDialogueMouthRows.Add(rowA);
        }

        // Every character's face sheet is laid out differently. The dialogue code speaks in Momo's rows; these translate
        // them to the closest drawn face of the others (index = Momo row). Max = last row that has a face on it.
        private static readonly int[] OkarunEyes  = { 0, 1, 2, 4, 4, 5, 6, 10, 10, 2, 2, 2, 11, 2, 3, 11 };
        private static readonly int[] OkarunMouth = { 0, 10, 2, 3, 4, 0, 9, 2, 8, 10, 9, 0, 3, 4, 7, 0 };
        private static readonly int[] TurboEyes   = { 0, 1, 2, 3, 3, 5, 2, 6, 6, 2, 2, 2, 0, 2, 6, 3 };
        private static readonly int[] TurboMouth  = { 0, 1, 2, 3, 4, 0, 2, 2, 4, 1, 2, 0, 3, 4, 3, 0 };
        private static readonly int[] CatEyes     = { 0, 4, 6, 4, 5, 5, 6, 7, 7, 6, 4, 0, 0, 4, 0, 0 };
        private static readonly int[] CatMouth    = { 0, 1, 1, 1, 1, 0, 1, 1, 1, 0, 1, 0, 1, 1, 1, 0 };

        private static int[] FaceMap(string mn, bool mouth, out int max)
        {
            max = mouth ? 14 : 15;
            if (mn.Contains("turbogranny_cat")) { max = mouth ? 4 : 7; return mouth ? CatMouth : CatEyes; }
            if (mn.Contains("okarun_turbo")) { max = mouth ? 5 : 7; return mouth ? TurboMouth : TurboEyes; }
            if (mn.Contains("okarun_normal")) { max = mouth ? 11 : 12; return mouth ? OkarunMouth : OkarunEyes; }
            return null;
        }

        private readonly List<Material> faceMats = new List<Material>();
        private readonly List<int> faceMatMax = new List<int>();
        private int faceMatsAvatarId = 0;
        private float faceMatsNext = 0f;

        private readonly Vector3[] _radialCorners = new Vector3[4];

        // CircleSelector.Update also uses zRotation for hit testing. Disable
        // its X/Y tilt at the source, then clamp the actual Background image
        // after MenuActions has followed the avatar bone for this frame.
        private void FixRadialMenuClampAndRotation()
        {
            if (_cachedMenuActions == null) _cachedMenuActions = FindFirstObjectByType<MenuActions>();
            if (_cachedMenuActions == null) return;
            var obj = _cachedMenuActions.radialMenuObject;
            if (!obj || !obj.activeInHierarchy) return;
            var wheel = obj.GetComponent<Xamin.CircleSelector>();
            if (!wheel) return;
            wheel.tiltTowardsMouse = false;
            var root = (RectTransform)obj.transform;
            if (root.localScale.x < .001f) return;
            root.localRotation = Quaternion.AngleAxis(wheel.zRotation, Vector3.forward);
            var bg = root.Find("Background") as RectTransform;
            var canvas = root.GetComponentInParent<Canvas>();
            var cam = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? (canvas.worldCamera ?? Camera.main) : null;
            float left = 0, right = Screen.width, bottom = 0, top = Screen.height;
            var hwnd = GetUnityHwnd();
            if (hwnd != IntPtr.Zero && GetWindowRect(hwnd, out RECT wr) &&
                GetCurrentMonitorInfoEx(out _, out RECT work, out _))
            {
                float sx = Screen.width / Mathf.Max(1f, wr.Right - wr.Left);
                float sy = Screen.height / Mathf.Max(1f, wr.Bottom - wr.Top);
                left = Mathf.Max(left, (work.Left - wr.Left) * sx);
                right = Mathf.Min(right, (work.Right - wr.Left) * sx);
                bottom = Mathf.Max(bottom, (wr.Bottom - work.Bottom) * sy);
                top = Mathf.Min(top, (wr.Bottom - work.Top) * sy);
            }
            if (right-left <= 28f || top-bottom <= 28f) return;
            (bg ? bg : root).GetWorldCorners(_radialCorners);
            Vector2 lo = Vector2.one * float.MaxValue, hi = Vector2.one * float.MinValue;
            foreach (var p in _radialCorners)
            {
                var screen = RectTransformUtility.WorldToScreenPoint(cam, p);
                lo = Vector2.Min(lo, screen);
                hi = Vector2.Max(hi, screen);
            }
            Vector2 center = (lo + hi) * .5f;
            Vector2 size = hi - lo;
            float fit = Mathf.Min(1f, (right-left-28f)/Mathf.Max(size.x,1f), (top-bottom-28f)/Mathf.Max(size.y,1f));
            if (fit < 1f) root.localScale *= fit;
            Vector2 half = size * (.5f * fit);
            Vector2 dest = new Vector2(Mathf.Clamp(center.x, left+14f+half.x, right-14f-half.x),
                                       Mathf.Clamp(center.y, bottom+14f+half.y, top-14f-half.y));
            var parent = root.parent as RectTransform;
            if (parent && RectTransformUtility.ScreenPointToWorldPointInRectangle(parent, center, cam, out var from) &&
                RectTransformUtility.ScreenPointToWorldPointInRectangle(parent, dest, cam, out var to))
                root.position += to - from;
        }

        // Runs last each frame: whatever moved the face (animation, blended expressions, manual pick),
        // it ends on one whole row that really has a face drawn on it, never between rows or on blank skin.
        private float tgBackpackBlinkWait = 1.9f;
        private float tgBackpackBlinkHold = 0f;
        private int tgBackpackLastRow = -1;

        // Independent eye blink for the Turbo Granny backpack cat (offset from Okarun's own blink cycle)
        private void UpdateTurboGrannyBackpackBlink(GameObject av)
        {
            if (av == null || !cfgTurboGrannyBackpack || avatarHidden || hiddenByFullscreen) return;
            if (tgBackpackBlinkHold > 0f)
            {
                tgBackpackBlinkHold -= Time.deltaTime;
                if (tgBackpackBlinkHold <= 0f)
                {
                    tgBackpackBlinkHold = 0f;
                    tgBackpackBlinkWait = UnityEngine.Random.Range(2.4f, 5.4f);
                }
            }
            else
            {
                tgBackpackBlinkWait -= Time.deltaTime;
                if (tgBackpackBlinkWait <= 0f)
                    tgBackpackBlinkHold = 0.065f; // crisp 65ms cat blink
            }

            int wantRow = (tgBackpackBlinkHold > 0f) ? 2 : 0; // row 2 = closed eyes on 16-row atlas
            if (wantRow == tgBackpackLastRow) return;
            tgBackpackLastRow = wantRow;
            float offY = -wantRow / 16f;

            foreach (var r in av.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                var mats = r.sharedMaterials;
                if (mats == null) continue;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    string mn = m.name.ToLowerInvariant();
                    if (!mn.Contains("tgbackpack") || !mn.Contains("face_eyes")) continue;
                    if (m.HasProperty("_MainTex_ST")) m.SetVector("_MainTex_ST", new Vector4(1f, 1f, 0f, offY));
                    if (m.HasProperty("_ShadeTexture_ST")) m.SetVector("_ShadeTexture_ST", new Vector4(1f, 1f, 0f, offY));
                    if (m.HasProperty("_MainTex")) m.SetTextureOffset("_MainTex", new Vector2(0f, offY));
                    if (m.HasProperty("_ShadeTexture")) m.SetTextureOffset("_ShadeTexture", new Vector2(0f, offY));
                }
            }
        }

        private GameObject _tgGravAvatar = null;
        private Transform _tgCat3 = null, _tgCat4 = null, _tgCat5 = null;

        // Apply gentle gravity to the Turbo Granny backpack's torso (cat_3) and legs (cat_4)
        // so she hangs naturally downward instead of diagonally planking when Okarun hunches/leans!
        private void ApplyTurboGrannyBackpackGravity(GameObject av)
        {
            if (av == null || !cfgTurboGrannyBackpack || avatarHidden || hiddenByFullscreen) return;
            if (movementKind != "turbo") return;

            if (av != _tgGravAvatar)
            {
                _tgGravAvatar = av;
                _tgCat3 = _tgCat4 = _tgCat5 = null;
                foreach (var t in av.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "cat_3") _tgCat3 = t;
                    else if (t.name == "cat_4") _tgCat4 = t;
                    else if (t.name == "cat_5") _tgCat5 = t;
                }
            }

            if (_tgCat3 != null && _tgCat4 != null)
            {
                Vector3 curDir = (_tgCat4.position - _tgCat3.position);
                if (curDir.sqrMagnitude > 1e-6f)
                {
                    Quaternion toDown = Quaternion.FromToRotation(curDir.normalized, Vector3.down);
                    _tgCat3.rotation = Quaternion.Slerp(_tgCat3.rotation, toDown * _tgCat3.rotation, 0.55f);
                }
            }
            if (_tgCat4 != null && _tgCat5 != null)
            {
                Vector3 curDir = (_tgCat5.position - _tgCat4.position);
                if (curDir.sqrMagnitude > 1e-6f)
                {
                    Quaternion toDown = Quaternion.FromToRotation(curDir.normalized, Vector3.down);
                    _tgCat4.rotation = Quaternion.Slerp(_tgCat4.rotation, toDown * _tgCat4.rotation, 0.85f);
                }
            }
        }

        private float catExprWait = 3.0f;
        private float catExprHold = 0f;
        private int catExprEye = 0;
        private int catExprMouth = 0;

        // Ambient mouth & eye expressions for standalone TurboGranny_Cat (8 eye rows & 5 mouth rows)
        private float nextCatBlink, catBlinkEnd;
        private Material catEyeMaterial, catMouthMaterial;
        private Vector2 catEyeOffset, catMouthOffset;
        private SkinnedMeshRenderer catBlinkOverlay;

        private void OnDestroy() => Camera.onPreCull -= ApplyCatFaceBeforeRender;

        // UniVRM can reapply the neutral material bindings after LateUpdate.
        // Commit the final atlas frame just before the camera consumes it for ALL characters (Momo, Okarun, Turbo Granny).
        private void ApplyCatFaceBeforeRender(Camera camera)
        {
            if (camera != Camera.main) return;
            if (movementKind == "cat" && catBlinkOverlay) catBlinkOverlay.enabled = false;
            if (movementKind != "cat" && !voiceExprActive && !fallAnimRunning && manualEyeRow < 0 && manualMouthRow < 0) return;
            void SetOffset(Material mat, Vector2 offset)
            {
                if (!mat) return;
                if (mat.HasProperty("_MainTex_ST")) mat.SetVector("_MainTex_ST", new Vector4(1f, 1f, 0f, offset.y));
                if (mat.HasProperty("_ShadeTexture_ST")) mat.SetVector("_ShadeTexture_ST", new Vector4(1f, 1f, 0f, offset.y));
                mat.SetTextureOffset("_MainTex", offset);
                if (mat.HasProperty("_ShadeTexture")) mat.SetTextureOffset("_ShadeTexture", offset);
            }
            SetOffset(catEyeMaterial, catEyeOffset);
            SetOffset(catMouthMaterial, catMouthOffset);
        }

        private void UpdateCatAmbientExpressions(GameObject av)
        {
            if (av == null || movementKind != "cat" || avatarHidden || hiddenByFullscreen) return;
            if (manualEyeRow >= 0 || manualMouthRow >= 0) return;

            float now = Time.unscaledTime;
            if (now >= nextCatBlink)
            {
                catBlinkEnd = now + .065f;
                nextCatBlink = now + UnityEngine.Random.Range(2.4f, 5.2f);
            }
            bool blink = now < catBlinkEnd;
            if (_catIsDragging)
            {
                float chatter = Mathf.Sin(now * 25f + 1.3f * Mathf.Sin(now * 5f));
                int grabEye = (_catGrabVariant == 1) ? 7 : 3; // Variant 0 = Eye 3 (> <), Variant 1 = Eye 7 (furious fight)
                SetFaceAtlasRows(av, blink ? 2 : grabEye, chatter > -.2f ? 1 : 3, false);
                return;
            }

            if (voiceExprActive)
            {
                if (blink) SetFaceAtlasRows(av, 2, -1, false);
                return;
            }
            if (catExprHold > 0f)
            {
                catExprHold -= Time.deltaTime;
                if (catExprHold <= 0f)
                {
                    catExprHold = 0f;
                    catExprEye = 0;
                    catExprMouth = 0;
                    catExprWait = UnityEngine.Random.Range(2.0f, 4.2f);
                }
            }
            else
            {
                catExprWait -= Time.deltaTime;
                if (catExprWait <= 0f)
                {
                    // Atlas rows 1-3 close the eyes. Reserve 2 for brief blinks.
                    int[][] presets = {
                        new[] { 0, 1 }, new[] { 6, 1 }, new[] { 5, 0 }, new[] { 4, 1 }
                    };
                    var pick = presets[UnityEngine.Random.Range(0, presets.Length)];
                    catExprEye = pick[0];
                    catExprMouth = pick[1];
                    catExprHold = UnityEngine.Random.Range(1.8f, 3.0f);
                }
            }
            SetFaceAtlasRows(av, blink ? 2 : catExprEye, catExprMouth, false);
        }

        private void KeepFaceOnDrawnRows(GameObject av)
        {
            if (av == null) return;
            if (faceMatsAvatarId != av.GetInstanceID() || UnityEngine.Time.time >= faceMatsNext)
            {
                faceMatsAvatarId = av.GetInstanceID();
                faceMatsNext = UnityEngine.Time.time + 1f;
                faceMats.Clear(); faceMatMax.Clear();
                foreach (var r in av.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r != null ? r.sharedMaterials : null;
                    if (mats == null) continue;
                    foreach (var m in mats)
                    {
                        if (m == null || faceMats.Contains(m)) continue;
                        string mn = m.name.ToLowerInvariant();
                        bool mouth = mn.Contains("face_mouth");
                        if (!mouth && (!mn.Contains("face_eyes") || mn.Contains("closed"))) continue;
                        if (!mn.Contains("momo") && FaceMap(mn, mouth, out _) == null) continue; // other characters: leave alone
                        FaceMap(mn, mouth, out int max);
                        faceMats.Add(m); faceMatMax.Add(max);
                    }
                }
            }
            for (int i = 0; i < faceMats.Count; i++)
            {
                var m = faceMats[i];
                if (m == null || !m.HasProperty("_MainTex")) continue;
                float raw = -m.GetTextureOffset("_MainTex").y * 16f;
                int row = Mathf.RoundToInt(raw);
                if (row < 0 || row > faceMatMax[i]) row = 0;
                if (Mathf.Abs(raw - row) < 0.01f) continue;
                var off = new Vector2(0f, -row / 16f);
                m.SetTextureOffset("_MainTex", off);
                if (m.HasProperty("_ShadeTexture")) m.SetTextureOffset("_ShadeTexture", off);
            }
        }

        // momoRows: the numbers are Momo's and get translated; false = exact row (manual pick)
        private void SetFaceAtlasRows(GameObject currAvatar, int eyeRow, int mouthRow, bool momoRows = true)
        {
            if (currAvatar == null) return;
            foreach (var r in currAvatar.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                var mats = r.sharedMaterials;
                if (mats == null) continue;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    string mn = m.name.ToLowerInvariant();
                    if (mn.Contains("face_eyes") && !mn.Contains("closed") && !mn.Contains("tgbackpack") && eyeRow >= 0)
                    {
                        var map = momoRows ? FaceMap(mn, false, out _) : null;
                        float offY = -(map != null ? map[eyeRow] : eyeRow) / 16f;
                        catEyeMaterial = m;
                        catEyeOffset = new Vector2(0f, offY);
                        if (m.HasProperty("_MainTex_ST")) m.SetVector("_MainTex_ST", new Vector4(1f, 1f, 0f, offY));
                        if (m.HasProperty("_ShadeTexture_ST")) m.SetVector("_ShadeTexture_ST", new Vector4(1f, 1f, 0f, offY));
                        if (m.HasProperty("_MainTex")) m.SetTextureOffset("_MainTex", new Vector2(0f, offY));
                        if (m.HasProperty("_ShadeTexture")) m.SetTextureOffset("_ShadeTexture", new Vector2(0f, offY));
                    }
                    else if (mn.Contains("face_mouth") && !mn.Contains("tgbackpack") && mouthRow >= 0)
                    {
                        var map = momoRows ? FaceMap(mn, true, out _) : null;
                        float offY = -(map != null ? map[mouthRow] : mouthRow) / 16f;
                        catMouthMaterial = m;
                        catMouthOffset = new Vector2(0f, offY);
                        if (m.HasProperty("_MainTex_ST")) m.SetVector("_MainTex_ST", new Vector4(1f, 1f, 0f, offY));
                        if (m.HasProperty("_ShadeTexture_ST")) m.SetVector("_ShadeTexture_ST", new Vector4(1f, 1f, 0f, offY));
                        if (m.HasProperty("_MainTex")) m.SetTextureOffset("_MainTex", new Vector2(0f, offY));
                        if (m.HasProperty("_ShadeTexture")) m.SetTextureOffset("_ShadeTexture", new Vector2(0f, offY));
                    }
                }
            }
        }

        private void UpdateVoiceExpressions(GameObject currAvatar)
        {
            if (currAvatar == null) return;

            // Manual 16x16 expression override takes priority when set
            if (manualEyeRow >= 0 || manualMouthRow >= 0)
            {
                SetFaceAtlasRows(currAvatar, manualEyeRow, manualMouthRow, false);
                return;
            }

            bool speaking = voiceSource != null && voiceSource.isPlaying && !cfgMuteModels;
            if (speaking)
            {
                voiceExprActive = true;
                int mouthRow = activeDialogueClosedMouthRow;
                if (activeDialogueMouthRows.Count > 0 && voicePlayDuration > 0.05f)
                {
                    float elapsed = Mathf.Max(0f, UnityEngine.Time.time - voicePlayStartTime);
                    float frac = Mathf.Clamp01(elapsed / voicePlayDuration);
                    int idx = Mathf.Clamp(Mathf.FloorToInt(frac * activeDialogueMouthRows.Count), 0, activeDialogueMouthRows.Count - 1);
                    mouthRow = activeDialogueMouthRows[idx];
                    float pulse = Mathf.Sin(elapsed * 22f);
                    if (pulse < -0.82f) mouthRow = activeDialogueClosedMouthRow;
                }
                SetFaceAtlasRows(currAvatar, activeDialogueEyeRow, mouthRow);
            }
            else if (fallAnimRunning)
            {
                voiceExprActive = true; // pained face for the whole fall; reset by the branch below afterwards
                SetFaceAtlasRows(currAvatar, 7, 9);
            }
            else if (voiceExprActive)
            {
                voiceExprActive = false;
                SetFaceAtlasRows(currAvatar, 0, 0);
                var proxy = currAvatar.GetComponentInChildren<VRMBlendShapeProxy>();
                if (proxy != null)
                {
                    proxy.ImmediatelySetValue(BlendShapeKey.CreateFromPreset(BlendShapePreset.A), 0f);
                    proxy.ImmediatelySetValue(BlendShapeKey.CreateFromPreset(BlendShapePreset.O), 0f);
                    proxy.ImmediatelySetValue(BlendShapeKey.CreateFromPreset(BlendShapePreset.E), 0f);
                    proxy.ImmediatelySetValue(BlendShapeKey.CreateFromPreset(BlendShapePreset.Joy), 0f);
                    proxy.ImmediatelySetValue(BlendShapeKey.CreateFromPreset(BlendShapePreset.Fun), 0f);
                    proxy.ImmediatelySetValue(BlendShapeKey.CreateFromPreset(BlendShapePreset.Angry), 0f);
                    proxy.ImmediatelySetValue(BlendShapeKey.CreateFromPreset(BlendShapePreset.Sorrow), 0f);
                }
            }
        }

        private Mesh LoadDmeshFile(string path, string meshName)
        {
            if (!File.Exists(path)) return null;
            try
            {
                byte[] bytes = File.ReadAllBytes(path);
                int off = 0;
                int vCount = BitConverter.ToInt32(bytes, off); off += 4;
                int iCount = BitConverter.ToInt32(bytes, off); off += 4;
                var verts = new Vector3[vCount];
                for (int i = 0; i < vCount; i++)
                {
                    float x = BitConverter.ToSingle(bytes, off); off += 4;
                    float y = BitConverter.ToSingle(bytes, off); off += 4;
                    float z = BitConverter.ToSingle(bytes, off); off += 4;
                    verts[i] = new Vector3(x, y, z);
                }
                var norms = new Vector3[vCount];
                for (int i = 0; i < vCount; i++)
                {
                    float x = BitConverter.ToSingle(bytes, off); off += 4;
                    float y = BitConverter.ToSingle(bytes, off); off += 4;
                    float z = BitConverter.ToSingle(bytes, off); off += 4;
                    norms[i] = new Vector3(x, y, z);
                }
                var uvs = new Vector2[vCount];
                for (int i = 0; i < vCount; i++)
                {
                    float u = BitConverter.ToSingle(bytes, off); off += 4;
                    float v = BitConverter.ToSingle(bytes, off); off += 4;
                    uvs[i] = new Vector2(u, v);
                }
                var tris = new int[iCount];
                for (int i = 0; i < iCount; i++)
                {
                    tris[i] = BitConverter.ToInt32(bytes, off); off += 4;
                }
                var m = new Mesh { name = meshName };
                m.vertices = verts;
                m.normals = norms;
                m.uv = uvs;
                m.triangles = tris;
                m.RecalculateBounds();
                return m;
            }
            catch (Exception ex) { DandadanBootstrap.Log($"LoadDmeshFile error ({path}): {ex.Message}"); return null; }
        }

        private void UpdatePsychicBigHands(GameObject currAvatar)
        {
            if (currAvatar == null) return;
            bool isMomo = GetActiveCharacterKey() == "momo";

            bool psychicAnimPlaying = false;
            int animPoseOverride = -1;
            var anim = GetCurrentAvatarAnimator();
            if (isMomo && cfgAutoBigHands && mainCompassRunner != null && mainCompassRunner.Active && !string.IsNullOrEmpty(manualAnimClipName))
            {
                string cn = manualAnimClipName.ToLowerInvariant();
                if (cn != lastPsychicAnimTag || mainCompassRunner.Time < 0.08f)
                {
                    lastPsychicAnimTag = cn;
                    reaction05SawHeart = false;
                    reaction05HeartGrace = 0f;
                }
                if (cn.Contains("attack") || cn.Contains("hs") || cn.Contains("skill") || cn.Contains("ability") ||
                    cn.Contains("reaction05") || cn.Contains("herogacha") || cn.Contains("game_start") ||
                    cn.Contains("win") || cn.Contains("pose") || cn.Contains("appeal"))
                {
                    psychicAnimPlaying = true;
                    if (cn.Contains("reaction05"))
                    {
                        // Heart-hands reaction: show hands during the heart pose, then retract cleanly right after!
                        float heartNow = anim != null ? PsychicHand.HandsTogether(anim) : 0f;
                        if (heartNow > 0.22f)
                        {
                            reaction05SawHeart = true;
                            reaction05HeartGrace = 0.22f;
                        }
                        else if (reaction05SawHeart)
                        {
                            reaction05HeartGrace -= Time.deltaTime;
                            if (reaction05HeartGrace <= 0f)
                                psychicAnimPlaying = false;
                        }
                        animPoseOverride = 3; // Palm Blast / Heart follow
                    }
                    else if (cn.Contains("skill") || cn.Contains("attack"))
                        animPoseOverride = 3; // Palm Blast
                    else if (cn.Contains("herogacha") || cn.Contains("game_start") || cn.Contains("win"))
                        animPoseOverride = 4; // Victory Spread
                }
            }
            else
            {
                lastPsychicAnimTag = "";
                reaction05SawHeart = false;
            }

            bool wantHands = isMomo && startupRevealed && !avatarHidden && !hiddenByFullscreen && (cfgShowBigHands || psychicAnimPlaying);
            float targetLerp = wantHands ? 1f : 0f;
            bigHandShowLerp = Mathf.MoveTowards(bigHandShowLerp, targetLerp, Time.deltaTime * 2.8f);

            if (bigHandShowLerp <= 0.005f)
            {
                if (leftBigHand != null && leftBigHand.Root.activeSelf) leftBigHand.Root.SetActive(false);
                if (rightBigHand != null && rightBigHand.Root.activeSelf) rightBigHand.Root.SetActive(false);
                return;
            }

            var cam = Camera.main;
            if (cam == null || bigHandLoadFailed) return;
            if (leftBigHand == null || rightBigHand == null)
            {
                var srcL = LoadDmeshFile(Path.Combine(cfgCompassRoot, "vrm_output", "Momo_LeftBigHand.dmesh"), "Momo_LeftBigHand");
                var srcR = LoadDmeshFile(Path.Combine(cfgCompassRoot, "vrm_output", "Momo_RightBigHand.dmesh"), "Momo_RightBigHand");
                if (srcL == null || srcR == null)
                {
                    bigHandLoadFailed = true;
                    DandadanBootstrap.Log("Psychic hands disabled: Momo_*BigHand.dmesh missing or unreadable");
                    return;
                }
                leftBigHand = new PsychicHand(srcL, -1f);
                rightBigHand = new PsychicHand(srcR, 1f);
                Destroy(srcL);
                Destroy(srcR);
            }

            float t = UnityEngine.Time.time;
            // Retract all the way into the shoulder root first; only fade opacity at the very end once fully retracted!
            float retract = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((bigHandShowLerp - 0.08f) / 0.92f));
            float fadeAlpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(bigHandShowLerp / 0.22f));
            int activePose = animPoseOverride >= 0 ? animPoseOverride : Mathf.Clamp(cfgBigHandPoseMode, 0, PsychicHand.PoseNames.Length - 1);
            PsychicHand.SetLook(cfgBigHandFill, cfgBigHandGlow, cfgBigHandRim, fadeAlpha, 0.88f + 0.12f * Mathf.Sin(t * 2.6f));
            PlaceBigHand(leftBigHand, currAvatar, anim, -1f, activePose, t, retract, cam);
            PlaceBigHand(rightBigHand, currAvatar, anim, 1f, activePose, t, retract, cam);
        }

        // End of her own hand, following the wrist's bend and half of how far the fingers are curled (a fist must not fold the giant arm back).
        private static Vector3 HandTip(Animator anim, bool left, Transform elbow, Transform wrist)
        {
            var knuckle = anim.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
            var joint = anim.GetBoneTransform(left ? HumanBodyBones.LeftMiddleIntermediate : HumanBodyBones.RightMiddleIntermediate);
            if (knuckle == null) return wrist.position + (wrist.position - elbow.position) * 0.75f;
            Vector3 palm = knuckle.position - wrist.position, d = palm.normalized;
            if (joint != null) d = (d + (joint.position - knuckle.position).normalized).normalized;
            return knuckle.position + d * palm.magnitude;
        }

        // Deliberately not parented to the avatar: the avatar-wide rim/outline/opacity loops would overwrite its materials.
        private void PlaceBigHand(PsychicHand hand, GameObject avatar, Animator anim, float side, int pose, float t, float show, Camera cam)
        {
            if (!hand.Root.activeSelf) { hand.Root.SetActive(true); hand.Restart(); }
            bool left = side < 0f, human = anim != null && anim.isHuman;
            var shoulder = human ? anim.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm) : null;
            var otherShoulder = human ? anim.GetBoneTransform(left ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm) : null;
            var elbow = human ? anim.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm) : null;
            var wrist = human ? anim.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand) : null;
            var otherElbow = human ? anim.GetBoneTransform(left ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm) : null;
            var otherWrist = human ? anim.GetBoneTransform(left ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand) : null;
            var tr = hand.Root.transform;
            var av = avatar.transform;
            float st = t + (left ? 0f : 0.7f);
            tr.position = shoulder != null ? shoulder.position : av.TransformPoint(new Vector3(side * 0.12f, 1.25f, 0f));
            tr.rotation = av.rotation * Quaternion.Euler(Mathf.Sin(st * 1.3f) * 2.5f, Mathf.Sin(st * 0.9f) * 3f, side * Mathf.Sin(st * 1.7f) * 2.5f);
            tr.localScale = Vector3.one * (av.lossyScale.y * cfgBigHandSize * Mathf.Lerp(0.02f, 1f, show));

            Vector3 e = new Vector3(side * 0.05f, -0.24f, 0f), w = new Vector3(side * 0.08f, -0.46f, 0f), tip = new Vector3(side * 0.09f, -0.63f, 0f);
            Vector3 oe = new Vector3(-side * 0.29f, -0.24f, 0f), otherTip = new Vector3(-side * 0.33f, -0.63f, 0f);
            float midX = -side * 0.12f;
            if (shoulder != null && otherShoulder != null && elbow != null && wrist != null && otherElbow != null && otherWrist != null)
            {
                e = tr.InverseTransformPoint(elbow.position); w = tr.InverseTransformPoint(wrist.position);
                tip = tr.InverseTransformPoint(HandTip(anim, left, elbow, wrist));
                oe = tr.InverseTransformPoint(otherElbow.position); otherTip = tr.InverseTransformPoint(HandTip(anim, !left, otherElbow, otherWrist));
                midX = tr.InverseTransformPoint((shoulder.position + otherShoulder.position) * 0.5f).x;
            }
            // Her arm keeps its real size whatever the giant hand's size, so the wrap is given in her units.
            float wrap = 0.062f * cfgBigHandWrap * av.lossyScale.y / tr.lossyScale.y;
            var her = human ? PsychicHand.ReadHand(anim, left, tr) : new PsychicHand.HerHand();
            var other = human ? PsychicHand.ReadHand(anim, !left, tr) : her;
            her.middle = (her.middle + other.middle) * 0.5f;
            her.low = (her.low + other.low) * 0.5f;
            hand.UpdatePose(pose, t, Time.deltaTime, e, w, tip, oe, otherTip, midX, cfgBigHandReach, cfgBigHandFollow, wrap, her, her.ok && other.ok ? PsychicHand.HandsTogether(anim) : 0f);
            hand.AimAt(cam);
        }

        private bool CaptureSessionState()
        {
            if (!sessionRestored || !startupRevealed) return false;
            bool changed = false;
            try
            {
                // Never snapshot mid-drag window coordinates
                bool draggingNow = false;
                var whChk = FindFirstObjectByType<AvatarWindowHandler>();
                if (whChk != null && GetField(whChk, "wasDragging") is bool wd && wd) draggingNow = true;
                if (!draggingNow && !string.IsNullOrEmpty(activeSitClipKey) &&
                    activeSitClipKey.IndexOf("DRAGGING", StringComparison.OrdinalIgnoreCase) >= 0) draggingNow = true;

                IntPtr hwnd = GetUnityHwnd();
                if (!draggingNow && hwnd != IntPtr.Zero && GetWindowRect(hwnd, out RECT wr))
                {
                    bool belowFloor = false;
                    bool isSittingNow = !string.IsNullOrEmpty(activeSitClipKey) ||
                                        (whChk != null && GetField(whChk, "wasSitting") is bool cws && cws);
                    if (GetCurrentMonitorInfoEx(out RECT chkMon, out RECT chkWork, out int _))
                    {
                        if (wr.Top > chkWork.Bottom - 100)
                        {
                            belowFloor = true;
                        }
                        else if (!isSittingNow)
                        {
                            float maxAllowedY = ComputeStandingMaxWinY(Mathf.Max(1, wr.Bottom - wr.Top), chkWork.Bottom);
                            if (!float.IsNaN(maxAllowedY) && wr.Top > maxAllowedY + 14f)
                                belowFloor = true;
                        }
                    }
                    if (!belowFloor && (!cfgHasSavedWinPos || wr.Left != cfgSavedWinX || wr.Top != cfgSavedWinY))
                    {
                        cfgSavedWinX = wr.Left;
                        cfgSavedWinY = wr.Top;
                        cfgHasSavedWinPos = true;
                        changed = true;
                    }
                    if (!belowFloor && GetCurrentMonitorInfoEx(out RECT mon, out RECT work, out int mIdx))
                    {
                        int winW = Mathf.Max(1, wr.Right - wr.Left);
                        int winH = Mathf.Max(1, wr.Bottom - wr.Top);
                        int workW = Mathf.Max(1, work.Right - work.Left);
                        int workH = Mathf.Max(1, work.Bottom - work.Top);
                        // Anchor by window center X fraction across work area, and bottom offset relative to taskbar (work.Bottom)
                        float ax = Mathf.Clamp01(((wr.Left + winW * 0.5f) - work.Left) / workW);
                        float ab = Mathf.Clamp((work.Bottom - wr.Bottom) / (float)workH, -0.5f, 1.0f);
                        if (!cfgHasSavedAnchor || Mathf.Abs(ax - cfgSavedAnchorX) > 0.005f || Mathf.Abs(ab - cfgSavedAnchorBottom) > 0.005f || mIdx != cfgSavedMonIndex)
                        {
                            cfgSavedAnchorX = ax;
                            cfgSavedAnchorBottom = ab;
                            cfgSavedMonIndex = mIdx;
                            cfgHasSavedAnchor = true;
                            changed = true;
                        }
                    }
                }
                var sc = FindFirstObjectByType<AvatarScaleController>(FindObjectsInactive.Include);
                if (sc != null)
                {
                    float curS = 0f;
                    var avS = GetCurrentAvatarObject();
                    if (GetField(sc, "targetSize") is float ts && ts > 0.05f) curS = ts;
                    else if (avS != null && avS.transform.localScale.x > 0.05f) curS = avS.transform.localScale.x;
                    if (curS > 0.05f && (!cfgHasSavedScale || Mathf.Abs(curS - cfgSavedScale) > 0.005f))
                    {
                        cfgSavedScale = curS;
                        cfgHasSavedScale = true;
                        changed = true;
                    }
                }
                bool curSit = !string.IsNullOrEmpty(activeSitClipKey);
                if (curSit != cfgSavedWasSitting || (curSit && !string.Equals(activeSitClipKey, cfgSavedSitClipName, StringComparison.OrdinalIgnoreCase)))
                {
                    cfgSavedWasSitting = curSit;
                    cfgSavedSitClipName = curSit ? activeSitClipKey : "";
                    changed = true;
                }
            }
            catch { }
            return changed;
        }

        private bool IsUserDraggingNow()
        {
            var wh = FindFirstObjectByType<AvatarWindowHandler>();
            return wh != null && GetField(wh, "wasDragging") is bool wd && wd;
        }

        private static float GetCanonicalSeatY(string modelKey)
        {
            if (!string.IsNullOrEmpty(modelKey))
            {
                if (modelKey.IndexOf("TurboGranny", StringComparison.OrdinalIgnoreCase) >= 0) return 0.145f;
                if (modelKey.IndexOf("Okarun_Turbo", StringComparison.OrdinalIgnoreCase) >= 0) return 1.030f;
                if (modelKey.IndexOf("Okarun", StringComparison.OrdinalIgnoreCase) >= 0) return 0.795f;
            }
            return 0.876f; // Momo_00 / 01 / 02 exact Hips rest Y
        }

        private IntPtr FindTaskbarHwndForMonitor(RECT targetMon, out RECT tbRect)
        {
            IntPtr found = IntPtr.Zero;
            RECT foundRect = default(RECT);
            var cls = new System.Text.StringBuilder(64);
            EnumWindows((hWnd, lParam) =>
            {
                if (!IsWindowVisible(hWnd)) return true;
                cls.Clear();
                if (GetClassName(hWnd, cls, cls.Capacity) <= 0) return true;
                string cn = cls.ToString();
                if (cn != "Shell_TrayWnd" && cn != "Shell_SecondaryTrayWnd") return true;
                if (!GetWindowRect(hWnd, out RECT r)) return true;
                int cx = (r.Left + r.Right) / 2;
                int cy = (r.Top + r.Bottom) / 2;
                if (cx >= targetMon.Left && cx <= targetMon.Right && cy >= targetMon.Top && cy <= targetMon.Bottom)
                {
                    found = hWnd;
                    foundRect = r;
                    return false;
                }
                return true;
            }, IntPtr.Zero);

            if (found == IntPtr.Zero)
            {
                IntPtr primary = FindWindow("Shell_TrayWnd", null);
                if (primary != IntPtr.Zero && GetWindowRect(primary, out RECT pr))
                {
                    found = primary;
                    foundRect = pr;
                }
            }
            tbRect = foundRect;
            return found;
        }

        private bool IsUniWindowTransparent()
        {
            try
            {
                var uwc = GetUniWindowController();
                if (uwc == null) return false;
                var prop = uwc.GetType().GetProperty("isTransparent", BindingFlags.Public | BindingFlags.Instance);
                if (prop != null && prop.GetValue(uwc, null) is bool t) return t;
            }
            catch { }
            return false;
        }

        private float ComputeStandingMaxWinY(int winH, int workBottom)
        {
            var av = GetCurrentAvatarObject();
            var anim = GetCurrentAvatarAnimator();
            var cam = Camera.main;
            if (av == null || anim == null || cam == null) return float.NaN;

            // Standing: keep lowest foot above workBottom
            Vector3 footWorld = av.transform.position;
            if (anim.isHuman)
            {
                Transform lf = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                Transform rf = anim.GetBoneTransform(HumanBodyBones.RightFoot);
                if (lf != null && rf != null)
                    footWorld = (lf.position.y <= rf.position.y) ? lf.position : rf.position;
                else if (lf != null) footWorld = lf.position;
                else if (rf != null) footWorld = rf.position;
            }
            float sc = Mathf.Max(0.2f, av.transform.lossyScale.y);
            if (movementKind == "cat") footWorld = av.transform.position;
            else footWorld.y -= 0.04f * sc;
            Vector3 sp = cam.WorldToScreenPoint(footWorld);
            if (sp.z <= 0.01f) return float.NaN;
            float fromTop = (cam.pixelHeight - sp.y) * ((float)winH / Mathf.Max(1, cam.pixelHeight));
            return workBottom - fromTop;
        }

        private void ClampStandingWindowAboveTaskbar(string tag, bool updateSaved)
        {
            IntPtr hwnd = GetUnityHwnd();
            if (hwnd == IntPtr.Zero || !GetWindowRect(hwnd, out RECT wr)) return;
            if (!GetCurrentMonitorInfoEx(out RECT mon, out RECT work, out int mIdx)) return;
            int winW = Mathf.Max(1, wr.Right - wr.Left);
            int winH = Mathf.Max(1, wr.Bottom - wr.Top);
            float maxWinY = ComputeStandingMaxWinY(winH, work.Bottom);
            if (float.IsNaN(maxWinY)) return;

            if (wr.Top > maxWinY + 4f)
            {
                int clampedY = Mathf.RoundToInt(maxWinY);
                MoveWindow(hwnd, wr.Left, clampedY, winW, winH, true);
                DandadanBootstrap.Log($"StandingFloorClamp[{tag}]: winY {wr.Top} -> {clampedY} (maxWinY={maxWinY:F0}, workBottom={work.Bottom})");
                if (updateSaved)
                {
                    cfgSavedWinY = clampedY;
                    int workH = Mathf.Max(1, work.Bottom - work.Top);
                    cfgSavedAnchorBottom = Mathf.Clamp((work.Bottom - (clampedY + winH)) / (float)workH, -0.5f, 1.0f);
                    cfgHasSavedWinPos = true;
                    cfgHasSavedAnchor = true;
                    SaveConfig();
                }
            }
        }


        // Window Y that puts a world point exactly on the taskbar's top edge
        private static float WinYForFloor(Camera cam, Vector3 world, int winH, int workBottom)
        {
            float fromTop = (cam.pixelHeight - cam.WorldToScreenPoint(world).y) * winH / Mathf.Max(1, cam.pixelHeight);
            return workBottom - fromTop;
        }

        private static readonly HumanBodyBones[] FallContactBones =
        {
            HumanBodyBones.Hips, HumanBodyBones.Head, HumanBodyBones.LeftHand, HumanBodyBones.RightHand,
            HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot,
            HumanBodyBones.LeftToes, HumanBodyBones.RightToes
        };

        // Crossfades from whatever pose is on screen into a #COMPASS clip, without saving it as the "last animation"
        private void PlayFallClip(Animator anim, CompassPoseClip clip, float startTime, float blend)
        {
            mainCompassRunner.CaptureSnapshot(anim, blend);
            if (mainGraphActive && mainGraph.IsValid()) { mainGraph.Destroy(); mainCompassRunner.ResetCache(); }
            mainGraphActive = false;
            mainClipRemaining = 0f;
            manualAnimClipName = clip.Name;
            mainCompassRunner.Play(clip, false, startTime);
        }

        // Restarts Mate's 12 s idle timer so it does not change idles mid-recovery. index 1 = arms at the sides (male index 0 crosses the arms).
        private void HoldMateIdle(Animator anim, int index)
        {
            foreach (var c in FindObjectsByType<AvatarAnimatorController>(FindObjectsSortMode.None))
            {
                SetField(c, "idleTimer", 0f);
                if (index < 0) continue;
                if (GetField(c, "idleTransitionCoroutine") is Coroutine co) c.StopCoroutine(co);
                SetField(c, "idleState", index);
                anim.SetFloat("IdleIndex", index);
            }
        }

        // Falls, splats face-down on the taskbar, pushes up on arms and knees, stands up dazed. Never uses a sitting pose.
        private IEnumerator WindowFallAndSplatCo()
        {
            if (fallAnimRunning) yield break;
            fallAnimRunning = true;
            var av = GetCurrentAvatarObject();
            var anim = GetCurrentAvatarAnimator();
            IntPtr hwnd = GetUnityHwnd();
            var cam = Camera.main;
            Vector3 origScale = av != null ? av.transform.localScale : Vector3.one;
            AnimationClip flailClip = null;
            var clips = new CompassPoseClip[2];
            try
            {
                if (av == null || anim == null || !anim.isHuman || cam == null || hwnd == IntPtr.Zero ||
                    !GetWindowRect(hwnd, out RECT wr) || !GetCurrentMonitorInfoEx(out RECT _, out RECT work, out _))
                    yield break;

                string who = GetActiveCharacterKey();
                bool momo = who == "momo";
                var pool = momo ? momoCompassPoses : okarunCompassPoses;
                clips[0] = pool.FirstOrDefault(c => c.Name == (momo ? "respawn00" : "menu_herogacha00")); // hands and knees -> feet
                clips[1] = momo ? pool.FirstOrDefault(c => c.Name == "menu_error_up00") : null;           // hunched and dazed -> upright (Okarun's version grabs his groin; his first clip already ends dazed on his feet)
                float[] from = momo ? new[] { 0.60f, 0f } : new[] { 4.60f, 2.10f };
                float[] to = { momo ? 2.15f : 9.20f, float.MaxValue }; // Okarun's clip crosses his arms after 9.2 s, so he leaves it with a hand on his sore neck

                // 1. Let go of the window and flail
                foreach (var wh in FindObjectsByType<AvatarWindowHandler>(FindObjectsSortMode.None))
                {
                    if (wh != null)
                        wh.GetType().GetMethod("ForceExitWindowSitting", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(wh, null);
                }
                RefreshMateAnimClips(anim);
                flailClip = cachedMateClips.FirstOrDefault(c => c != null && c.name.IndexOf("DRAGGING", StringComparison.OrdinalIgnoreCase) >= 0);
                if (flailClip != null)
                {
                    string prevName = cfgLastAnimName;
                    bool prevCompass = cfgLastAnimIsCompass, prevHold = cfgLastAnimHold;
                    PlayClipOnMain(flailClip, null, true);
                    cfgLastAnimName = prevName;
                    cfgLastAnimIsCompass = prevCompass;
                    cfgLastAnimHold = prevHold;
                    SaveConfig();
                }
                yield return null; // flail pose must be on her before measuring
                if (av == null || IsUserDraggingNow()) yield break;

                int winW = wr.Right - wr.Left, winH = wr.Bottom - wr.Top, winX = wr.Left;
                float curY = wr.Top;
                float TouchY()
                {
                    float y = float.MaxValue;
                    foreach (var hb in FallContactBones)
                    {
                        var b = anim.GetBoneTransform(hb);
                        if (b != null) y = Mathf.Min(y, WinYForFloor(cam, b.position, winH, work.Bottom));
                    }
                    return y;
                }
                if (TouchY() < curY + 80f) // already near the taskbar (Test Fall while standing): drop from higher up
                    curY = Mathf.Max(work.Top - winH / 3, TouchY() - 340f);

                // 2. Free fall until any part of her touches the taskbar
                float vy = 120f, fallTime = 0f;
                while (fallTime < 1.2f)
                {
                    if (av == null || IsUserDraggingNow()) yield break;
                    float dt = Mathf.Min(Time.deltaTime, 0.05f);
                    fallTime += dt;
                    vy += 4200f * dt;
                    float touchY = TouchY();
                    curY = Mathf.Min(touchY, curY + vy * dt);
                    MoveWindow(hwnd, winX, Mathf.RoundToInt(curY), winW, winH, true);
                    if (curY >= touchY) break;
                    yield return null;
                }
                DandadanBootstrap.Log($"Fall[{who}]: hit taskbar at winY={curY:F0} after {fallTime:F2}s");

                mainCompassRunner.MinBodyY = 0.05f; // lets the on-the-ground frames actually reach the ground

                // 3. Impact ("ow"), then 4. arms and knees -> feet, then 5. dazed. Window eases to the standing height once.
                if (cfgPlayVoiceWithAnim && who != "cat")
                    TryPlayWav(momo ? "vo_hero_dm00_damage*.wav" : who == "turbo" ? "vo_hero_do00_damage*.wav" : "vo_hero_do00_reaction05_05.wav");
                if (clips[0] == null && clips[1] == null) StopMainCustomAnim(false);
                float land = 0f;
                for (int s = 0; s < 2; s++)
                {
                    var clip = clips[s];
                    if (clip != null) PlayFallClip(anim, clip, from[s], s == 0 ? 0.14f : 0.40f);
                    HoldMateIdle(anim, momo ? -1 : 1);
                    while (land < 0.30f || (clip != null && mainCompassRunner.ActiveClip == clip && mainCompassRunner.Time < to[s]))
                    {
                        yield return null;
                        if (av == null || IsUserDraggingNow()) yield break;
                        if (land >= 0.30f) continue;
                        land += Time.deltaTime;
                        float u = Mathf.Clamp01(land / 0.14f);
                        float floorY = WinYForFloor(cam, av.transform.position, winH, work.Bottom);
                        MoveWindow(hwnd, winX, Mathf.RoundToInt(Mathf.Lerp(curY, floorY, u * (2f - u))), winW, winH, true);
                        float q = Mathf.Clamp01(land / 0.28f);
                        float squash = q < 1f ? Mathf.Sin(q * 3.14159265f) * Mathf.Exp(-q * 1.4f) : 0f;
                        av.transform.localScale = Vector3.Scale(origScale, new Vector3(1f + 0.28f * squash, 1f - 0.32f * squash, 1f + 0.28f * squash));
                    }
                    if (clip != null && mainCompassRunner.Active && mainCompassRunner.ActiveClip != clip) yield break; // user picked another animation
                }
                if (!momo && mainCompassRunner.Active) // lower the arm slowly into the normal standing pose
                {
                    mainCompassRunner.BeginFadeOut(anim, 1.5f);
                    manualAnimClipName = "";
                }
                HoldMateIdle(anim, -1);
                var idle = anim.GetCurrentAnimatorStateInfo(0);
                if (!momo && idle.IsName("Idle")) anim.Play(idle.fullPathHash, 0, 0.56f); // calm stretch of that idle, past its jacket fidget
                DandadanBootstrap.Log($"Fall[{who}]: back on feet");
            }
            finally
            {
                if (av != null) av.transform.localScale = origScale;
                bool ours = mainGraphActive ? flailClip != null && manualAnimClipName == flailClip.name
                                            : mainCompassRunner.Active && Array.IndexOf(clips, mainCompassRunner.ActiveClip) >= 0;
                if (ours) StopMainCustomAnim(false); // interrupted (picked up, model swapped)
                mainCompassRunner.MinBodyY = 0.40f;
                poolIdleTimer = 0f; // auto-play waits its full pause before the next animation
                fallAnimRunning = false;
            }
        }

        private void ApplySavedScale()
        {
            if (!cfgHasSavedScale || cfgSavedScale < 0.05f) return;
            float lo = Mathf.Clamp(cfgMinAvatarScale, 0.05f, 2.9f);
            float hi = Mathf.Clamp(cfgMaxAvatarScale, lo + 0.05f, 3.0f);
            float safeScale = Mathf.Clamp(cfgSavedScale, lo, hi);
            UnlockAvatarScaleLimits();
            foreach (var sc in FindObjectsByType<AvatarScaleController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                SetField(sc, "targetSize", safeScale);
                if (GetField(sc, "modelRoot") is Transform mr && mr != null)
                    mr.localScale = Vector3.one;
                var sl = GetField(sc, "avatarSizeSlider") as UnityEngine.UI.Slider;
                if (sl != null) sl.SetValueWithoutNotify(safeScale);
            }
            var curAv = GetCurrentAvatarObject();
            if (curAv != null)
            {
                if (curAv.transform.parent != null && curAv.transform.parent.name == "Model")
                    curAv.transform.parent.localScale = Vector3.one;
                curAv.transform.localScale = Vector3.one * safeScale;
            }
            var sliders = FindFirstObjectByType<SettingsHandlerSliders>(FindObjectsInactive.Include);
            if (sliders != null)
            {
                var sl = GetField(sliders, "avatarSizeSlider") as UnityEngine.UI.Slider;
                if (sl != null) sl.SetValueWithoutNotify(safeScale);
            }
            try
            {
                var slh = SaveLoadHandler.Instance;
                if (slh != null && slh.data != null)
                    slh.data.avatarSize = safeScale;
            }
            catch { }
        }

        private void InvokePinToTarget(AvatarWindowHandler wh, RECT tbRect)
        {
            if (wh == null) return;
            try
            {
                var awhRectType = typeof(AvatarWindowHandler).GetNestedType("RECT", BindingFlags.Public | BindingFlags.NonPublic);
                var mPin = typeof(AvatarWindowHandler).GetMethod("PinToTarget", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (awhRectType != null && mPin != null)
                {
                    object boxed = Activator.CreateInstance(awhRectType);
                    awhRectType.GetField("Left").SetValue(boxed, tbRect.Left);
                    awhRectType.GetField("Top").SetValue(boxed, tbRect.Top);
                    awhRectType.GetField("Right").SetValue(boxed, tbRect.Right);
                    awhRectType.GetField("Bottom").SetValue(boxed, tbRect.Bottom);
                    mPin.Invoke(wh, new object[] { boxed });
                }
            }
            catch (Exception ex) { DandadanBootstrap.Log($"InvokePinToTarget err: {ex.Message}"); }
        }

        private bool SnapAvatarToTaskbarCleanly(AvatarWindowHandler wh, Animator anim, string sitClipName, float desiredCenterX, RECT targetMon, out RECT outTbRect)
        {
            outTbRect = default(RECT);
            if (wh == null || anim == null) return false;
            try
            {
                IntPtr tbHwnd = FindTaskbarHwndForMonitor(targetMon, out RECT tbRect);
                if (tbHwnd == IntPtr.Zero) return false;
                outTbRect = tbRect;

                // Ensure AvatarWindowHandler has a valid unityHWND and populated cachedWindows
                IntPtr uHwnd = GetUnityHwnd();
                if (uHwnd != IntPtr.Zero) SetField(wh, "unityHWND", uHwnd);
                var mUpdateWin = typeof(AvatarWindowHandler).GetMethod("UpdateCachedWindows", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                mUpdateWin?.Invoke(wh, null);

                // Resolve & play the exact saved sitting pose (remap feminine PET_SIT_01..05 to sit1 for male characters)
                string startupKind = ModelKind(GetCurrentAvatarObject());
                bool isMaleStartup = (startupKind != null && startupKind != "momo");
                string resolvedClipName = sitClipName;
                if (startupKind == "cat" || (isMaleStartup && IsFeminineSitClip(resolvedClipName)))
                    resolvedClipName = "sit1";
                if (!string.IsNullOrEmpty(resolvedClipName))
                {
                    RefreshMateAnimClips(anim);
                    var sitClip = cachedMateClips.FirstOrDefault(c => IsPlainSit(resolvedClipName) ? IsPlainSit(c.name) : string.Equals(c.name, resolvedClipName, StringComparison.OrdinalIgnoreCase))
                               ?? cachedMateClips.FirstOrDefault(c => c.name.IndexOf(resolvedClipName, StringComparison.OrdinalIgnoreCase) >= 0)
                               ?? cachedMateClips.FirstOrDefault(c => isMaleStartup ? IsPlainSit(c.name) : c.name.Equals("PET_SIT_01", StringComparison.OrdinalIgnoreCase))
                               ?? cachedMateClips.FirstOrDefault(c => c.name.IndexOf("PET_SIT", StringComparison.OrdinalIgnoreCase) >= 0);
                    if (sitClip != null)
                    {
                        PlayClipOnMain(sitClip, null, true);
                        resolvedClipName = IsPlainSit(sitClip.name) ? "sit1" : sitClip.name;
                    }
                }
                activeSitClipKey = !string.IsNullOrEmpty(resolvedClipName) ? resolvedClipName : (isMaleStartup ? "sit1" : "PET_SIT_01");

                anim.SetBool("isWindowSit", true);
                anim.SetBool("isTaskbarSit", true);
                var tbCtrl = FindFirstObjectByType<AvatarTaskbarController>(FindObjectsInactive.Include);
                if (tbCtrl != null && GetField(tbCtrl, "IsSitting") is int sitHash)
                    anim.SetBool(sitHash, true);
                anim.Update(0f);

                // Compute real local bounds via AvatarWindowHandler's own methods so GetSeatWorldCurrent() is 100% exact
                Vector3 boundsMin = Vector3.zero;
                Vector3 boundsSize = new Vector3(0.5f, 1.55f, 0.5f);
                var mComb = typeof(AvatarWindowHandler).GetMethod("GetCombinedWorldBounds", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                var mToLocal = typeof(AvatarWindowHandler).GetMethod("WorldBoundsToRootLocal", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (mComb != null && mToLocal != null)
                {
                    object wb = mComb.Invoke(wh, null);
                    if (wb is Bounds bWorld && mToLocal.Invoke(wh, new object[] { bWorld }) is Bounds bLocal && bLocal.size.y > 0.1f)
                    {
                        boundsMin = bLocal.min;
                        boundsSize = bLocal.size;
                    }
                }

                float canonicalSeatY = GetCanonicalSeatY(GetActiveModelKey());
                float seatNormY = Mathf.Clamp01((canonicalSeatY - boundsMin.y) / Mathf.Max(0.0001f, boundsSize.y));
                float poseOff = GetSavedSitYOffset(activeSitClipKey);

                SetField(wh, "boundsMinSnapLocal", boundsMin);
                SetField(wh, "boundsSizeSnapLocal", boundsSize);
                SetField(wh, "seatLocalAtSnap", movementKind == "cat" ? new Vector3(0f, canonicalSeatY, .054f) : new Vector3(-.08f, canonicalSeatY, -.13f));
                SetField(wh, "seatNormY", seatNormY);
                SetField(wh, "seatCalibrated", true);
                SetField(wh, "_postSettleRecalib", false);
                SetField(wh, "_postSettleFrames", 0);
                SetField(wh, "snappedHWND", tbHwnd);
                SetField(wh, "wasSitting", true);
                SetField(wh, "_lastSnapTopY", tbRect.Top);
                SetField(wh, "_guard", 0);
                SetField(wh, "_latch", 0);
                SetField(wh, "_guardZoneActive", false);
                SetField(wh, "_recentUnsnap", false);
                SetField(wh, "_snapSmoothingActive", false);
                SetField(wh, "_snapVelX", 0f);
                SetField(wh, "_snapVelY", 0f);
                SetField(wh, "_havePrevSnapRect", false);

                float tbW = Mathf.Max(1f, tbRect.Right - tbRect.Left);
                float snapFrac = Mathf.Clamp01((desiredCenterX - tbRect.Left) / tbW);
                SetField(wh, "snapFraction", snapFrac);

                ApplySitYOffsetDirect(poseOff);
                SetField(wh, "windowSitYOffset", poseOff);

                var mRebuild = typeof(AvatarWindowHandler).GetMethod("RebuildActiveOccluders", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                mRebuild?.Invoke(wh, null);
                InvokePinToTarget(wh, tbRect);

                RECT afterWr = default(RECT);
                if (uHwnd != IntPtr.Zero) GetWindowRect(uHwnd, out afterWr);
                DandadanBootstrap.Log($"SnapToTaskbarCleanly: pose='{activeSitClipKey}' tb=({tbRect.Left},{tbRect.Top},{tbRect.Right},{tbRect.Bottom}) snapFrac={snapFrac:F3} seatNormY={seatNormY:F3} bSizeY={boundsSize.y:F3} poseOff={poseOff:F3} winAfter=({afterWr.Left},{afterWr.Top},{afterWr.Right - afterWr.Left}x{afterWr.Bottom - afterWr.Top})");
                return true;
            }
            catch (Exception ex)
            {
                DandadanBootstrap.Log($"SnapToTaskbarCleanly err: {ex.Message}");
                return false;
            }
        }

        private IEnumerator RestoreSessionDelayedCo()
        {
            // 1. Wait for avatar, camera, and UniWindowController transparency before positioning/revealing
            float waited = 0f;
            while ((GetCurrentAvatarObject() == null || Camera.main == null) && waited < 6f)
            {
                yield return new WaitForSeconds(0.15f);
                waited += 0.15f;
            }
            float transWaited = 0f;
            while (!IsUniWindowTransparent() && transWaited < 4f)
            {
                yield return new WaitForSeconds(0.1f);
                transWaited += 0.1f;
            }
            // Brief settle for MateEngineX SaveLoadHandler / AvatarWindowHandler.Start() / VRMLoader
            yield return new WaitForSeconds(0.55f);

            // UniWindowController is now transparent; release BootGuard's off-screen X/Y hold while keeping LWA_ALPHA=0
            Doorstop.Entrypoint.PositioningReady = true;
            yield return null;

            var av = GetCurrentAvatarObject();
            if (av != null)
            {
                // Window is alpha=0 at OS level, so keeping renderers enabled gives exact GetCombinedWorldBounds()
                if (!avatarHidden && !hiddenByFullscreen)
                    SetRenderersEnabled(av, true);
                UpdateCameraHeadroom(av);
            }

            // 2. Single clean deterministic restore pass (scale -> pose -> position -> visuals)
            RECT snappedTbRect = default(RECT);
            bool snappedToTaskbar = ApplySavedSessionOnce("init", out snappedTbRect);

            // 3. Let 2 frames run so LateUpdate (coat drape, FOV, 3D depth slice, scale) settles cleanly
            yield return null;
            yield return null;

            // 4. Final pre-reveal sync (zero post-reveal jump!)
            ApplySavedScale();
            if (snappedToTaskbar)
            {
                var whFinal = FindFirstObjectByType<AvatarWindowHandler>(FindObjectsInactive.Include);
                if (whFinal != null)
                {
                    SetField(whFinal, "_snapSmoothingActive", false);
                    InvokePinToTarget(whFinal, snappedTbRect);
                }
            }
            else if (!cfgSavedWasSitting)
            {
                ClampStandingWindowAboveTaskbar("preReveal", false);
            }

            sessionRestored = true;
            // Wait 1 rendered frame so the final posed & positioned frame is already in the backbuffer
            yield return null;

            // 5. REVEAL atomically: stop BootGuard and wait for it to exit before applying alpha=255 + TOPMOST
            Doorstop.Entrypoint.StartupRevealed = true;
            var swWait = Stopwatch.StartNew();
            while (!Doorstop.Entrypoint.BootGuardExited && swWait.ElapsedMilliseconds < 100)
                System.Threading.Thread.Sleep(1);
            startupRevealed = true;
            IntPtr revealHwnd = GetUnityHwnd();
            ApplyOpacity();
            if (revealHwnd != IntPtr.Zero)
                SetWindowPos(revealHwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE);
            try
            {
                var uwcRev = GetUniWindowController();
                var tmProp = uwcRev?.GetType().GetProperty("isTopmost", BindingFlags.Public | BindingFlags.Instance);
                if (tmProp != null && tmProp.CanWrite) tmProp.SetValue(uwcRev, true, null);
            }
            catch { }

            // Wait 1 visible frame before startup sound + speech bubble fire
            yield return null;
            if (!cfgMuteStartupSound)
            {
                string spath = GetEffectiveStartupAudioPath();
                if (!string.IsNullOrEmpty(spath) && File.Exists(spath))
                    StartCoroutine(LoadCustomStartupClipCo(spath, FindFirstObjectByType<MenuAudioHandler>(), true));
            }
            RECT finalWr = default(RECT);
            if (revealHwnd != IntPtr.Zero) GetWindowRect(revealHwnd, out finalWr);
            var whLog = FindFirstObjectByType<AvatarWindowHandler>(FindObjectsInactive.Include);
            object wsLog = whLog != null ? GetField(whLog, "wasSitting") : null;
            DandadanBootstrap.Log($"StartupReveal OK: trans={IsUniWindowTransparent()} win=({finalWr.Left},{finalWr.Top},{finalWr.Right - finalWr.Left}x{finalWr.Bottom - finalWr.Top}) scale={cfgSavedScale:F3} sit={cfgSavedWasSitting} ws={wsLog} pose='{activeSitClipKey}'");
        }

        private bool ApplySavedSessionOnce(string tag, out RECT snappedTbRect)
        {
            snappedTbRect = default(RECT);
            bool snappedToTaskbar = false;
            try
            {
                // Always sync scale first so seat/foot projections use the exact final scale
                ApplySavedScale();

                // Resolve target monitor and desired horizontal center X
                var monInfos = new List<MONITORINFO>();
                EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hm, IntPtr hdc, ref RECT r, IntPtr d) =>
                {
                    var mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
                    if (GetMonitorInfo(hm, ref mi)) monInfos.Add(mi);
                    return true;
                }, IntPtr.Zero);

                RECT targetMon = default(RECT);
                RECT targetWork = default(RECT);
                bool hasMon = monInfos.Count > 0;
                if (hasMon)
                {
                    int idx = Mathf.Clamp(cfgSavedMonIndex, 0, monInfos.Count - 1);
                    targetMon = monInfos[idx].rcMonitor;
                    targetWork = monInfos[idx].rcWork;
                }

                IntPtr hwnd = GetUnityHwnd();
                int winW = 1024, winH = 1024;
                float desiredCenterX = 960f;
                if (hwnd != IntPtr.Zero && GetWindowRect(hwnd, out RECT wr))
                {
                    winW = Mathf.Max(1, wr.Right - wr.Left);
                    winH = Mathf.Max(1, wr.Bottom - wr.Top);
                    desiredCenterX = wr.Left + winW * 0.5f;
                }
                if (hasMon && cfgHasSavedAnchor)
                {
                    int workW = Mathf.Max(1, targetWork.Right - targetWork.Left);
                    desiredCenterX = targetWork.Left + cfgSavedAnchorX * workW;
                }
                else if (cfgHasSavedWinPos)
                {
                    desiredCenterX = cfgSavedWinX + winW * 0.5f;
                }

                // Restore sitting directly via AvatarWindowHandler's own taskbar snap & PinToTarget (zero tug-of-war!)
                if (cfgSavedWasSitting && !mainCompassRunner.Active && !mainGraphActive && hasMon)
                {
                    var anim = GetCurrentAvatarAnimator();
                    var wh = FindFirstObjectByType<AvatarWindowHandler>(FindObjectsInactive.Include);
                    if (wh != null && anim != null)
                    {
                        snappedToTaskbar = SnapAvatarToTaskbarCleanly(wh, anim, cfgSavedSitClipName, desiredCenterX, targetMon, out snappedTbRect);
                    }
                }

                // Standing (or fallback if taskbar snap unavailable): restore saved window X/Y cleanly
                if (!snappedToTaskbar && (cfgHasSavedAnchor || cfgHasSavedWinPos) && hwnd != IntPtr.Zero && winW > 100 && winH > 100)
                {
                    int targetX = cfgSavedWinX;
                    int targetY = cfgSavedWinY;
                    if (cfgHasSavedAnchor && hasMon)
                    {
                        int workW = Mathf.Max(1, targetWork.Right - targetWork.Left);
                        int workH = Mathf.Max(1, targetWork.Bottom - targetWork.Top);
                        targetX = Mathf.RoundToInt(targetWork.Left + cfgSavedAnchorX * workW - winW * 0.5f);
                        int targetBottom = Mathf.RoundToInt(targetWork.Bottom - cfgSavedAnchorBottom * workH);
                        targetY = targetBottom - winH;
                        int minX = targetWork.Left + 100 - winW / 2;
                        int maxX = targetWork.Right - 100 - winW / 2;
                        int minY = targetWork.Top - 200;
                        int maxY = targetWork.Bottom - 200;
                        targetX = Mathf.Clamp(targetX, minX, maxX);
                        targetY = Mathf.Clamp(targetY, minY, maxY);
                    }
                    bool ok = MoveWindow(hwnd, targetX, targetY, winW, winH, true);
                    GetWindowRect(hwnd, out RECT after);
                    DandadanBootstrap.Log($"RestoreWin[{tag}]: res={GetResolutionProfileKey()} req=({targetX},{targetY}) ok={ok} after=({after.Left},{after.Top},{winW}x{winH})");
                }

                // Re-apply visual settings after MateEngineX finishes spawning/initializing the avatar
                ApplyShadowSettings();
                ApplyColorCorrection();
                ApplyRimLight();
                ApplyGlassesShaderFix();
                ApplyOpacity();

                if (!snappedToTaskbar)
                {
                    if (cfgAutoAnimMode == 2 && !string.IsNullOrEmpty(cfgLockedAnimName))
                    {
                        if (!mainCompassRunner.Active && !mainGraphActive)
                            ApplyLockedAnimation();
                    }
                    else if (cfgAutoAnimMode == 0 && !string.IsNullOrEmpty(cfgLastAnimName) && cfgLastAnimHold && !mainCompassRunner.Active && !mainGraphActive)
                    {
                        if (cfgLastAnimIsCompass)
                        {
                            var pool = cfgLastAnimOkarun ? okarunCompassPoses : momoCompassPoses;
                            var clip = pool.FirstOrDefault(c => string.Equals(c.Name, cfgLastAnimName, StringComparison.OrdinalIgnoreCase));
                            if (clip != null) PlayCompassPose(clip, null, true);
                        }
                        else
                        {
                            var anim = GetCurrentAvatarAnimator();
                            RefreshMateAnimClips(anim);
                            var clip = cachedMateClips.FirstOrDefault(c => string.Equals(c.name, cfgLastAnimName, StringComparison.OrdinalIgnoreCase));
                            if (clip != null) PlayClipOnMain(clip, null, true);
                        }
                    }
                }
            }
            catch (Exception ex) { DandadanBootstrap.Log($"ApplySavedSessionOnce error: {ex.Message}"); }
            return snappedToTaskbar;
        }

        private void LockCurrentAnimation()
        {
            if (mainCompassRunner.Active && mainCompassRunner.ActiveClip != null)
            {
                cfgLockedAnimName = mainCompassRunner.ActiveClip.Name;
                cfgLockedAnimIsCompass = true;
                cfgLockedAnimOkarun = mainCompassRunner.ActiveClip.Category != "momo";
                cfgAutoAnimMode = 2;
                mainCompassRunner.Loop = true;
                SaveConfig();
                statusMessage = $"Locked Single Anim: {cfgLockedAnimName}";
                return;
            }
            if (mainGraphActive && !string.IsNullOrEmpty(manualAnimClipName))
            {
                cfgLockedAnimName = manualAnimClipName;
                cfgLockedAnimIsCompass = false;
                cfgAutoAnimMode = 2;
                mainClipRemaining = float.PositiveInfinity;
                SaveConfig();
                statusMessage = $"Locked Single Anim: {cfgLockedAnimName}";
                return;
            }
            statusMessage = "Play an animation first, then click Lock This!";
        }

        private void ApplyLockedAnimation()
        {
            if (string.IsNullOrEmpty(cfgLockedAnimName)) return;
            if (cfgLockedAnimIsCompass)
            {
                var pool = cfgLockedAnimOkarun ? okarunCompassPoses : momoCompassPoses;
                var clip = pool.FirstOrDefault(c => string.Equals(c.Name, cfgLockedAnimName, StringComparison.OrdinalIgnoreCase));
                if (clip != null) PlayCompassPose(clip, null, true);
            }
            else
            {
                var anim = GetCurrentAvatarAnimator();
                RefreshMateAnimClips(anim);
                var clip = cachedMateClips.FirstOrDefault(c => string.Equals(c.name, cfgLockedAnimName, StringComparison.OrdinalIgnoreCase));
                if (clip != null) PlayClipOnMain(clip, null, true);
            }
        }

        private void TryPlayWav(string pattern)
        {
            try
            {
                string audioDir = Path.Combine(cfgCompassRoot, "dandadan_audio");
                if (!Directory.Exists(audioDir)) return;
                var files = Directory.GetFiles(audioDir, pattern);
                if (files.Length == 0) return;
                StartCoroutine(PlayWavCo(files[UnityEngine.Random.Range(0, files.Length)]));
            }
            catch { }
        }

        private IEnumerator PlayWavCo(string path)
        {
            string uri = "file:///" + path.Replace("\\", "/");
            using (var req = UnityWebRequestMultimedia.GetAudioClip(uri, AudioType.WAV))
            {
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                {
                    var clip = DownloadHandlerAudioClip.GetContent(req);
                    if (clip != null && voiceSource != null)
                    {
                        voiceSource.pitch = 1.0f;
                        voiceSource.volume = cfgMuteModels ? 0f : PerceptualGain(cfgModelVolume);
                        voiceSource.Stop();
                        voiceSource.clip = clip;
                        voiceSource.Play();
                        ShowVoiceBubbleForPath(path, clip.length);
                    }
                }
            }
        }

        private async void SpawnAndRunTandemCoAnim(int pairIndex = 0)
        {
            var mainAvatar = GetCurrentAvatarObject();
            if (mainAvatar == null) { statusMessage = "Load Momo first!"; return; }

            string okarunVrm = Path.Combine(cfgCompassRoot, "vrm_output",
                tandemUseTurbo ? "Okarun_Turbo_00.vrm" : "Okarun_Normal_00.vrm");
            if (!File.Exists(okarunVrm)) { statusMessage = $"Missing {Path.GetFileName(okarunVrm)}"; return; }

            try
            {
                if (tandemInstance == null)
                {
                    statusMessage = "Loading Okarun tandem partner...";
                    var bytes = File.ReadAllBytes(okarunVrm);
                    var parsed = new GlbLowLevelParser(okarunVrm, bytes).Parse();
                    var vrmData = new VRMData(parsed);
                    using (var importer = new VRMImporterContext(vrmData))
                    {
                        tandemInstance = await importer.LoadAsync(new ImmediateCaller());
                        ApplyTurboOkarunAccessories(tandemInstance.Root);
                        tandemInstance.ShowMeshes();
                    }
                    tandemCompassRunner.ResetCache();
                }

                var root = tandemInstance.Root;
                root.transform.position = mainAvatar.transform.position + mainAvatar.transform.right * tandemOffsetX;
                root.transform.rotation = mainAvatar.transform.rotation;
                root.transform.localScale = mainAvatar.transform.localScale;
                ApplyShadowSettings();
                ApplyRimLight();
                ApplyGlassesShaderFix();
                ApplyOpacity();

                // Two exact frame-synced Momo x Okarun #COMPASS co-animations:
                // Pair 0 (20.67s, 621f): Momo menu_reaction04_do + Okarun menu_reaction04
                // Pair 1 (23.37s, 702f): Momo menu_reaction04    + Okarun menu_reaction04_dm
                CompassPoseClip momoCoop = pairIndex == 0
                    ? (momoCompassPoses.FirstOrDefault(c => c.Name == "menu_reaction04_do") ?? momoCompassPoses.FirstOrDefault())
                    : (momoCompassPoses.FirstOrDefault(c => c.Name == "menu_reaction04") ?? momoCompassPoses.FirstOrDefault());
                CompassPoseClip okarunCoop = pairIndex == 0
                    ? (okarunCompassPoses.FirstOrDefault(c => c.Name == "menu_reaction04") ?? okarunCompassPoses.FirstOrDefault())
                    : (okarunCompassPoses.FirstOrDefault(c => c.Name == "menu_reaction04_dm") ?? okarunCompassPoses.FirstOrDefault());

                if (momoCoop != null) PlayCompassPose(momoCoop, "vo_hero_dm00_reaction04*.wav", false);
                if (okarunCoop != null) tandemCompassRunner.Play(okarunCoop, false);
                statusMessage = $"Tandem Co-Anim {pairIndex + 1}! {momoCoop?.Name} + {okarunCoop?.Name}";
            }
            catch (Exception ex) { statusMessage = $"Tandem error: {ex.Message}"; }
        }

        private void DespawnTandem()
        {
            if (tandemGraphActive && tandemGraph.IsValid()) tandemGraph.Destroy();
            tandemGraphActive = false;
            tandemCompassRunner.Stop();
            tandemCompassRunner.ResetCache();
            if (tandemInstance != null) { tandemInstance.Dispose(); tandemInstance = null; }
        }

        private UnityEngine.UI.Slider GetSitYOffsetSlider()
        {
            var sliders = FindFirstObjectByType<SettingsHandlerSliders>();
            return GetField(sliders, "windowSitYOffsetSlider") as UnityEngine.UI.Slider;
        }

        private UnityEngine.UI.Toggle GetWindowSittingToggle()
        {
            var toggles = FindFirstObjectByType<SettingsHandlerToggles>();
            return GetField(toggles, "enableWindowSittingToggle") as UnityEngine.UI.Toggle;
        }

        private void CheckAntiCheatAndGames()
        {
            // System.Diagnostics.Process.GetProcesses() is stripped in MateEngineX's Unity 6.2 runtime.
            return;
        }

        private void CheckAntiCheatAndGames_LegacyUnused()
        {
            try
            {
                var extra = cfgExtraGameProcesses.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).Where(s => s.Length > 0);
                string found = null;
                foreach (var p in System.Array.Empty<Process>())
                {
                    string name;
                    try { name = p.ProcessName; } catch { continue; }
                    if (DefaultAntiCheatAndGames.Contains(name) || extra.Any(e => e.Equals(name, StringComparison.OrdinalIgnoreCase)))
                    {
                        found = name; break;
                    }
                }

                if (found != null)
                {
                    activeDetectedGame = found;
                    var sitToggle = GetWindowSittingToggle();
                    if (sitToggle != null && sitToggle.isOn)
                    {
                        sitToggle.isOn = false;
                        antiCheatPausedSitting = true;
                        statusMessage = $"Game Guard ({found}): Window Sitting OFF";
                    }
                    if (cfgAutoHideDuringGames && !avatarHidden)
                    {
                        ToggleHideAvatar();
                        antiCheatHidAvatar = true;
                    }
                }
                else
                {
                    activeDetectedGame = "";
                    if (antiCheatPausedSitting)
                    {
                        var sitToggle = GetWindowSittingToggle();
                        if (sitToggle != null) sitToggle.isOn = true;
                        antiCheatPausedSitting = false;
                        statusMessage = "Game closed: Window Sitting restored";
                    }
                    if (antiCheatHidAvatar && avatarHidden)
                    {
                        ToggleHideAvatar();
                        antiCheatHidAvatar = false;
                    }
                }
            }
            catch { }
        }

        private static bool IsKeyDown(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

        // Turbo Okarun's rig has three mutually-exclusive face-accessory roots:
        //   Mask_all_1 (full teeth mask), Mask_half_1 (half mask), Glasses_MaskOff (glasses only, mask off)
        // plus MaskCollar_* (high mask-collar spikes) and cat_1 (Turbo Granny cat backpack on all 3 Turbo outfits).
        private void ApplyTurboOkarunAccessories(GameObject root)
        {
            if (root == null) return;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Mask_all_1")
                    t.localScale = (cfgTurboMaskMode == 0) ? Vector3.one : Vector3.zero;
                else if (t.name == "Mask_half_1")
                    t.localScale = (cfgTurboMaskMode == 1) ? Vector3.one : Vector3.zero;
                else if (t.name == "Glasses_MaskOff")
                    t.localScale = (cfgTurboMaskMode == 2) ? Vector3.one : Vector3.zero;
                else if (t.name == "MaskCollar_C1" || t.name == "MaskCollar_L1" || t.name == "MaskCollar_R1")
                    t.localScale = (cfgTurboMaskMode == 2) ? Vector3.zero : Vector3.one;
                else if (t.name == "cat_1")
                    t.localScale = cfgTurboGrannyBackpack ? Vector3.one : Vector3.zero;
            }
        }

        private void ApplyTurboOkarunAccessoriesToAll()
        {
            var curr = GetCurrentAvatarObject();
            if (curr != null) ApplyTurboOkarunAccessories(curr);
            if (tandemInstance != null && tandemInstance.Root != null) ApplyTurboOkarunAccessories(tandemInstance.Root);
        }

        private void HandleAvatarSwapped(GameObject currAvatar)
        {
            if (currAvatar == null || currAvatar == lastTrackedAvatar) return;
            lastTrackedAvatar = currAvatar;
            StopMainCustomAnim();
            mainCompassRunner.ResetCache();
            ApplyTurboOkarunAccessories(currAvatar);
            string charKey = GetActiveCharacterKey();
            compassAnimCharOkarun = (charKey == "okarun" || charKey == "turbo");
            ApplyShadowSettings();
            ApplyColorCorrection();
            ApplyRimLight();
            ApplyGlassesShaderFix();
            ApplyOpacity();
            ApplyBakedAO(true);
            UnlockAvatarScaleLimits();
            CheckAutoHusbandoFromSettings();
            EnsureHipsAliasBone(currAvatar);
            if (avatarHidden) SetRenderersEnabled(currAvatar, false);
        }

        private void Update()
        {
            if (!trayHooked) HookSystemTray();

            // Detect avatar swap cleanly without Harmony
            var currAvatar = GetCurrentAvatarObject();
            if (currAvatar != null) UpdateCameraHeadroom(currAvatar);
            HandleAvatarSwapped(currAvatar);

            // Auto-hide when a browser video (YouTube/Twitch/etc.) or app goes true fullscreen on the SAME monitor
            fullscreenCheckTimer -= Time.deltaTime;
            if (fullscreenCheckTimer <= 0f)
            {
                fullscreenCheckTimer = 0.35f;
                bool fsNow = cfgAutoHideOnFullscreen && IsFullscreenOnSameMonitor();
                if (fsNow && !hiddenByFullscreen)
                {
                    hiddenByFullscreen = true;
                    if (!avatarHidden)
                    {
                        var avFs = GetCurrentAvatarObject();
                        if (avFs != null) SetRenderersEnabled(avFs, false);
                        if (tandemInstance != null && tandemInstance.Root != null) SetRenderersEnabled(tandemInstance.Root, false);
                        if (taskbarDepthQuad != null && taskbarDepthQuad.activeSelf) taskbarDepthQuad.SetActive(false);
                    }
                }
                else if (!fsNow && hiddenByFullscreen)
                {
                    hiddenByFullscreen = false;
                    if (!avatarHidden)
                    {
                        var avFs = GetCurrentAvatarObject();
                        if (avFs != null) SetRenderersEnabled(avFs, true);
                        if (tandemInstance != null && tandemInstance.Root != null) SetRenderersEnabled(tandemInstance.Root, true);
                    }
                }
            }

            // Keep menu stationary on desktop even when Unity OS window moves with the avatar
            IntPtr unityHwnd = GetUnityHwnd();
            if (unityHwnd != IntPtr.Zero && GetWindowRect(unityHwnd, out RECT curWr))
            {
                if (hasPrevWinPos && showWindow && (curWr.Left != prevWinLeft || curWr.Top != prevWinTop))
                {
                    float dpiX = (float)Screen.width / Mathf.Max(1, curWr.Right - curWr.Left);
                    float dpiY = (float)Screen.height / Mathf.Max(1, curWr.Bottom - curWr.Top);
                    windowRect.x -= (curWr.Left - prevWinLeft) * dpiX;
                    windowRect.y -= (curWr.Top - prevWinTop) * dpiY;
                }
                prevWinLeft = curWr.Left;
                prevWinTop = curWr.Top;
                hasPrevWinPos = true;
            }

            // Decouple menu interaction from VRM dragging/moving
            bool overMenu = false;
            if (showWindow)
            {
                Vector3 mp = Input.mousePosition;
                Vector2 guiMouse = new Vector2(mp.x, Screen.height - mp.y);
                Rect padded = new Rect(windowRect.x - 16, windowRect.y - 16, windowRect.width + 32, windowRect.height + 32);
                overMenu = padded.Contains(guiMouse) || GUIUtility.hotControl != 0;
            }
            SetAvatarDragBlocked(overMenu, currAvatar);

            // Hotkey rebinding capture takes priority over normal global hotkeys
            if (capturingHotkey != null)
            {
                PollHotkeyCapture();
                foreach (var hk in GetAllHotkeys()) hk.PrevDown = false;
            }
            else if (cfgEnableGlobalHotkeys && DateTime.UtcNow.Ticks >= hotkeySuppressUntilTicks)
            {
                bool downM = hkMenu.IsPressedNow();
                bool downH = hkHide.IsPressedNow();
                bool downF = hkFreeze.IsPressedNow();
                bool downN = hkNextMon.IsPressedNow();
                bool downR = hkRestart.IsPressedNow();
                bool downA = hkCycleAnim.IsPressedNow();
                if (downM && !hkMenu.PrevDown) showWindow = !showWindow;
                if (downH && !hkHide.PrevDown) ToggleHideAvatar();
                if (downF && !hkFreeze.PrevDown) ToggleFreezeFrame();
                if (downN && !hkNextMon.PrevDown) MoveToNextMonitor();
                if (downR && !hkRestart.PrevDown) RestartApp();
                if (downA && !hkCycleAnim.PrevDown) CycleNextAnimation();
                hkMenu.PrevDown = downM;
                hkHide.PrevDown = downH;
                hkFreeze.PrevDown = downF;
                hkNextMon.PrevDown = downN;
                hkRestart.PrevDown = downR;
                hkCycleAnim.PrevDown = downA;
            }
            else
            {
                foreach (var hk in GetAllHotkeys()) hk.PrevDown = hk.IsPressedNow();
            }

            CheckDwmTransparencyHealth();

            if (mainGraphActive)
            {
                mainClipRemaining -= Time.deltaTime;
                if (mainClipRemaining <= 0f)
                {
                    StopMainCustomAnim();
                    if (!keepTandemVisible && tandemInstance != null) DespawnTandem();
                    statusMessage = "Returned to MateEngine idle";
                }
            }

            if (tandemInstance != null && tandemInstance.Root != null && currAvatar != null)
            {
                tandemInstance.Root.transform.position = currAvatar.transform.position + currAvatar.transform.right * tandemOffsetX;
                tandemInstance.Root.transform.rotation = currAvatar.transform.rotation;
                tandemInstance.Root.transform.localScale = currAvatar.transform.localScale;
            }

            // Keep the MateEngineX boot/loading window in the background (HWND_BOTTOM) until startup reveal finishes
            // so the opaque Unity startup window never flashes over your screen!
            if (!startupRevealed)
            {
                IntPtr bootHwnd = GetUnityHwnd();
                if (bootHwnd != IntPtr.Zero)
                    SetWindowPos(bootHwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE);
            }

            // Speech bubble timer + live voice facial expressions/lip-sync
            if (speechBubbleTimer > 0f) speechBubbleTimer -= Time.deltaTime;
            // Voice-driven mouth/eye expressions run in LateUpdate (after VRMBlendShapeProxy.LateUpdate!)
            // UpdateVoiceExpressions(currAvatar);

            // Detect live resolution/aspect ratio changes (e.g. Parsec connect/disconnect) and re-anchor + re-sync Sit Y-Off
            if (sessionRestored)
            {
                resCheckTimer += Time.deltaTime;
                if (resCheckTimer >= 1.5f)
                {
                    resCheckTimer = 0f;
                    string curRes = GetResolutionProfileKey();
                    if (!string.IsNullOrEmpty(lastMonitorResKey) && curRes != lastMonitorResKey)
                    {
                        DandadanBootstrap.Log($"Resolution changed: {lastMonitorResKey} -> {curRes}; syncing Sit Y-Off");
                        lastMonitorResKey = curRes;
                        if (!string.IsNullOrEmpty(activeSitClipKey))
                        {
                            ApplySitYOffsetDirect(GetSavedSitYOffset(activeSitClipKey));
                            sliderTextBufs.Remove("Sit Y-Off");
                        }
                    }
                    else if (string.IsNullOrEmpty(lastMonitorResKey))
                    {
                        lastMonitorResKey = curRes;
                    }
                }

                sessionSaveTimer += Time.deltaTime;
                if (sessionSaveTimer >= 2.0f)
                {
                    sessionSaveTimer = 0f;
                    if (CaptureSessionState()) SaveConfig();
                }
            }

            // Auto-Play Scheduler: 1 = Pool (Idle <-> Unique), 2 = Single Anim Lock
            if (cfgAutoAnimMode == 2 && !string.IsNullOrEmpty(cfgLockedAnimName) && !mainCompassRunner.Active && !mainGraphActive && !avatarHidden)
            {
                ApplyLockedAnimation();
            }
            else if (cfgAutoAnimMode == 1 && !mainGraphActive && !mainCompassRunner.Active && !avatarHidden &&
                     string.IsNullOrEmpty(activeSitClipKey) && !IsAvatarSittingOrDragging(GetCurrentAvatarAnimator()))
            {
                float idleDuration = Mathf.Lerp(180f, 3f, Mathf.Clamp01(cfgNonIdleFreq));
                poolIdleTimer += Time.deltaTime;
                if (poolIdleTimer >= idleDuration)
                {
                    poolIdleTimer = 0f;
                    bool male = IsCurrentAvatarMale();
                    var srcPool = male ? okarunCompassPoses : momoCompassPoses;
                    var uniquePool = srcPool.Where(c =>
                        !ActiveExcludedAnims.Contains(c.Name) &&
                        c.Name.IndexOf("idle", StringComparison.OrdinalIgnoreCase) < 0 &&
                        c.Name.IndexOf("_loop", StringComparison.OrdinalIgnoreCase) < 0).ToList();
                    if (uniquePool.Count > 1 && !string.IsNullOrEmpty(lastPoolAnimName))
                        uniquePool = uniquePool.Where(c => !string.Equals(c.Name, lastPoolAnimName, StringComparison.OrdinalIgnoreCase)).ToList();
                    if (uniquePool.Count > 0)
                    {
                        var pick = uniquePool[UnityEngine.Random.Range(0, uniquePool.Count)];
                        lastPoolAnimName = pick.Name;
                        string wavPat = GetVoicePatternForCompassAnim(pick.Name, male);
                        PlayCompassPose(pick, wavPat, false);
                    }
                }
            }

            if (cfgAntiCheatGuard)
            {
                antiCheatCheckTimer += Time.deltaTime;
                if (antiCheatCheckTimer >= 3.0f)
                {
                    antiCheatCheckTimer = 0f;
                    CheckAntiCheatAndGames();
                }
            }
        }

        private void SetAvatarDragBlocked(bool block, GameObject currAvatar)
        {
            if (block)
            {
                if (!wasBlockingDrag)
                {
                    wasBlockingDrag = true;
                    pausedDragBehaviours.Clear();
                    var animCtrl = FindFirstObjectByType<AvatarAnimatorController>();
                    if (animCtrl != null)
                    {
                        var f = typeof(AvatarAnimatorController).GetField("BlockDraggingOverride", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        f?.SetValue(animCtrl, true);
                    }
                    foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                    {
                        if (mb == null || mb == this || !mb.enabled) continue;
                        string tn = mb.GetType().Name;
                        if (mb is AvatarScaleController ||
                            tn.IndexOf("AvatarScale", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            tn.IndexOf("Zoom", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            tn.IndexOf("WindowMove", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            tn.IndexOf("Drag", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            tn.IndexOf("Grab", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            tn.IndexOf("MouseMove", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            mb.enabled = false;
                            pausedDragBehaviours.Add(mb);
                        }
                    }
                    if (currAvatar != null)
                    {
                        lockedAvatarPos = currAvatar.transform.position;
                        lockedAvatarScale = currAvatar.transform.localScale;
                        avatarPosLocked = true;
                    }
                }
                if (avatarPosLocked && currAvatar != null)
                {
                    currAvatar.transform.position = lockedAvatarPos;
                    currAvatar.transform.localScale = lockedAvatarScale;
                }
            }
            else if (wasBlockingDrag)
            {
                wasBlockingDrag = false;
                avatarPosLocked = false;
                var animCtrl = FindFirstObjectByType<AvatarAnimatorController>();
                if (animCtrl != null)
                {
                    var f = typeof(AvatarAnimatorController).GetField("BlockDraggingOverride", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    f?.SetValue(animCtrl, false);
                }
                foreach (var b in pausedDragBehaviours)
                {
                    if (b != null) b.enabled = true;
                }
                pausedDragBehaviours.Clear();
            }
        }

        private IntPtr GetUnityHwnd()
        {
            try
            {
                var tb = FindFirstObjectByType<AvatarTaskbarController>();
                if (tb != null && GetField(tb, "unityHWND") is IntPtr p && p != IntPtr.Zero) return p;
                var wh = FindFirstObjectByType<AvatarWindowHandler>();
                if (wh != null && GetField(wh, "unityHWND") is IntPtr p2 && p2 != IntPtr.Zero) return p2;
                IntPtr mh = Process.GetCurrentProcess().MainWindowHandle;
                if (mh != IntPtr.Zero) return mh;
                return FindWindow("UnityWndClass", null);
            }
            catch { return IntPtr.Zero; }
        }

        private string GetActiveSitClipKey(Animator anim)
        {
            if (anim == null) return "";
            // #COMPASS humanoid animations are always standing/action poses, NEVER sitting!
            if (mainCompassRunner.Active) return "";
            try
            {
                // If user manually locked/played a non-sitting clip via PlayableGraph, she is NOT sitting
                if (mainGraphActive && !string.IsNullOrEmpty(manualAnimClipName))
                {
                    bool manualIsSit =
                        manualAnimClipName.IndexOf("sit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        manualAnimClipName.IndexOf("window_lay", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!manualIsSit) return "";
                    var mChars = manualAnimClipName.Where(c => char.IsLetterOrDigit(c) || c == '_' || c == '-').ToArray();
                    return mChars.Length > 0 ? new string(mChars) : manualAnimClipName;
                }

                bool isSitting = false;
                var wh = FindFirstObjectByType<AvatarWindowHandler>();
                if (wh != null && GetField(wh, "wasSitting") is bool ws && ws)
                    isSitting = true;

                // Read actual active Animator clip name
                string clipName = "";
                var clips = anim.GetCurrentAnimatorClipInfo(0);
                if (clips != null && clips.Length > 0)
                {
                    foreach (var ci in clips)
                    {
                        if (ci.clip != null)
                        {
                            clipName = ci.clip.name;
                            break;
                        }
                    }
                }
                bool clipLooksSit = !string.IsNullOrEmpty(clipName) &&
                    (clipName.IndexOf("sit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     clipName.IndexOf("window_lay", StringComparison.OrdinalIgnoreCase) >= 0);

                if (clipLooksSit)
                    isSitting = true;
                else if (!string.IsNullOrEmpty(clipName))
                {
                    // Standing/idle/action clips are NOT sitting unless AvatarWindowHandler is actively snapped (wasSitting=true)
                    if (clipName.IndexOf("idle", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        clipName.IndexOf("stand", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        clipName.IndexOf("dance", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        clipName.IndexOf("walk", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        clipName.IndexOf("run", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        clipName.IndexOf("drag", StringComparison.OrdinalIgnoreCase) >= 0)
                        isSitting = false;
                }

                if (!isSitting) return "";

                if (!string.IsNullOrEmpty(clipName))
                {
                    var chars = clipName.Where(c => char.IsLetterOrDigit(c) || c == '_' || c == '-').ToArray();
                    if (chars.Length > 0) return new string(chars);
                }

                var st = anim.GetCurrentAnimatorStateInfo(0);
                return $"State_{st.shortNameHash}";
            }
            catch { }
            return "";
        }

        private bool IsAvatarSittingOrDragging(Animator anim)
        {
            if (anim == null) return false;
            try
            {
                if (!string.IsNullOrEmpty(GetActiveSitClipKey(anim))) return true;
                var ctrl = FindFirstObjectByType<AvatarAnimatorController>();
                if (ctrl != null)
                {
                    object dragHash = GetField(ctrl, "isDraggingParam");
                    if (dragHash is int dh && anim.GetBool(dh)) return true;
                }
            }
            catch { }
            return false;
        }

        private float GetActualMonitorTaskbarHeightPx()
        {
            try
            {
                IntPtr hwnd = GetUnityHwnd();
                if (hwnd != IntPtr.Zero)
                {
                    IntPtr hMon = MonitorFromWindow(hwnd, 2);
                    var mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
                    if (GetMonitorInfo(hMon, ref mi))
                    {
                        int tbHeight = mi.rcMonitor.Bottom - mi.rcWork.Bottom;
                        if (tbHeight > 0)
                        {
                            float dpiScale = (float)Screen.height / Mathf.Max(1, mi.rcMonitor.Bottom - mi.rcMonitor.Top);
                            return Mathf.Clamp(tbHeight * dpiScale, 1f, 140f);
                        }
                    }
                }
            }
            catch { }
            return 48f;
        }

        private float lastSeatTopPx = -1f;

        // Top edge of the app window she sits on, in pixels from the bottom of the overlay
        private float GetSeatWindowTopPx(float fallback)
        {
            var whSurf = GetCachedWh();
            IntPtr uHwnd = GetUnityHwnd();
            if (whSurf != null && uHwnd != IntPtr.Zero &&
                GetField(whSurf, "snappedHWND") is IntPtr sh && sh != IntPtr.Zero &&
                GetWindowRect(sh, out RECT sr) && GetWindowRect(uHwnd, out RECT uwr))
            {
                // Maximized or minimized: the edge leaps off her seat a few frames before she falls, and would hide her whole body
                if (lastSeatTopPx > 0f && (IsZoomed(sh) || IsIconic(sh))) return lastSeatTopPx;
                float px = (uwr.Bottom - sr.Top) * (float)Screen.height / Mathf.Max(1, uwr.Bottom - uwr.Top);
                if (px > 2f) return lastSeatTopPx = Mathf.Clamp(px, 2f, Screen.height);
            }
            return fallback;
        }

        private float GetCurrentMonitorTaskbarPixels()
        {
            try
            {
                IntPtr hwnd = IntPtr.Zero;
                var tb = FindFirstObjectByType<AvatarTaskbarController>();
                if (tb != null && GetField(tb, "unityHWND") is IntPtr p && p != IntPtr.Zero) hwnd = p;
                if (hwnd == IntPtr.Zero) hwnd = Process.GetCurrentProcess().MainWindowHandle;
                if (hwnd == IntPtr.Zero) hwnd = FindWindow("UnityWndClass", null);
                if (hwnd == IntPtr.Zero) return 48f;

                IntPtr hMon = MonitorFromWindow(hwnd, 2); // MONITOR_DEFAULTTONEAREST
                var mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
                if (GetMonitorInfo(hMon, ref mi))
                {
                    int tbHeight = mi.rcMonitor.Bottom - mi.rcWork.Bottom;
                    if (GetWindowRect(hwnd, out RECT winRect))
                    {
                        int winH = Mathf.Max(1, winRect.Bottom - winRect.Top);
                        int overlap = winRect.Bottom - mi.rcWork.Bottom;
                        if (overlap > 0)
                        {
                            float dpiScale = (float)Screen.height / winH;
                            return Mathf.Clamp(overlap * dpiScale, 0f, Screen.height);
                        }
                        if (tbHeight > 0)
                        {
                            float dpiScale = (float)Screen.height / Mathf.Max(1, mi.rcMonitor.Bottom - mi.rcMonitor.Top);
                            return tbHeight * dpiScale;
                        }
                    }
                    return tbHeight > 0 ? tbHeight : 0f;
                }
            }
            catch { }
            return 48f;
        }

        private const int StockWindowHeight = 1024;

        private void UpdateCameraHeadroom(GameObject currAvatar)
        {
            var mainCam = Camera.main;
            if (mainCam == null || currAvatar == null) return;
            if (float.IsNaN(origCamPosY))
                origCamPosY = mainCam.transform.position.y;
            if (float.IsNaN(origCamFov))
            {
                origCamFov = mainCam.fieldOfView;
                origScreenHeight = Screen.height;
            }

            // --- Phase 1: expand transparent window to full monitor height (once, BEFORE startup reveal) ---
            if (!expandedWindowHeight && !startupRevealed && origScreenHeight > 200)
            {
                expandedWindowHeight = true;
                IntPtr hwnd = GetUnityHwnd();
                if (hwnd != IntPtr.Zero && GetWindowRect(hwnd, out RECT wr) && GetCurrentMonitorInfoEx(out RECT monR, out _, out _))
                {
                    int monH = monR.Bottom - monR.Top;
                    int monW = monR.Right - monR.Left;
                    int oldW = wr.Right - wr.Left;
                    int oldH = wr.Bottom - wr.Top;
                    int targetH = Mathf.Clamp(monH, oldH, 2160);
                    int targetW = Mathf.Clamp(Mathf.Max(oldW, targetH), 1024, monW);
                    if (targetH > oldH + 16)
                    {
                        int newX = wr.Left - (targetW - oldW) / 2;
                        int newY = monR.Top;
                        MoveWindow(hwnd, newX, newY, targetW, targetH, true);
                        DandadanBootstrap.Log($"Expanded transparent canvas via MoveWindow: {oldW}x{oldH} -> {targetW}x{targetH} at Y={newY} (origFov={origCamFov:F2})");
                    }
                }
            }

            // --- Phase 2: FOV from fixed reference height (1024px) ---
            // Preserves exact stock pixel size while expanding the transparent canvas to full monitor height (e.g. 1440px),
            // eliminating both top and bottom 1024px window clipping without shifting Camera.main.position.y!
            int curScreenH = Screen.height;
            float targetFov = origCamFov;
            if (curScreenH > StockWindowHeight + 8)
            {
                float winRatio = (float)curScreenH / StockWindowHeight;
                targetFov = 2f * Mathf.Atan(Mathf.Tan(origCamFov * 0.5f * 0.0174532925f) * winRatio) * 57.2957795f;
            }
            targetFov = Mathf.Clamp(targetFov, 10f, 150f);
            if (Mathf.Abs(mainCam.fieldOfView - targetFov) > 0.05f)
                mainCam.fieldOfView = targetFov;

            // Keep Camera.main.position.y at stock origCamPosY so standing & sitting base alignment stay 100% exact
            Vector3 cp = mainCam.transform.position;
            if (Mathf.Abs(cp.y - origCamPosY) > 0.0005f)
            {
                cp.y = origCamPosY;
                mainCam.transform.position = cp;
            }
        }

        private struct CoatChain
        {
            public Transform j1, j2, j3;
            public float scale;
            public bool isLeft;
        }
        private int coatCacheAvatarId = 0;
        private List<CoatChain> coatChains = new List<CoatChain>();
        private float smoothCoatPitchL = 0f;
        private float smoothCoatPitchR = 0f;

        private int ikFootAvatarId = 0;
        private int ikLastStateHash = 0;
        private bool footPlantedL = false;
        private bool footPlantedR = false;
        private Vector3 footAnchorLocalL = Vector3.zero;
        private Vector3 footAnchorLocalR = Vector3.zero;
        private float footPlantWeightL = 0f;
        private float footPlantWeightR = 0f;
        private Vector3 ikPrevHipsFwd = Vector3.forward;
        private float ikSmoothYawRate = 0f;

        // Live IK debug telemetry (drawn by DrawIKDebugOverlay when cfgShowIKDebugLines is ON)
        private AvatarWindowHandler _cachedWh = null;
        private AvatarAnimatorController _cachedAnimCtrl = null;
        private AvatarTaskbarController _cachedTbCtrl = null;
        private AvatarWindowHandler GetCachedWh() => _cachedWh != null ? _cachedWh : (_cachedWh = FindFirstObjectByType<AvatarWindowHandler>());
        private AvatarAnimatorController GetCachedAnimCtrl() => _cachedAnimCtrl != null ? _cachedAnimCtrl : (_cachedAnimCtrl = FindFirstObjectByType<AvatarAnimatorController>());
        private AvatarTaskbarController GetCachedTbCtrl() => _cachedTbCtrl != null ? _cachedTbCtrl : (_cachedTbCtrl = FindFirstObjectByType<AvatarTaskbarController>());

        private bool cfgShowStandPulse = true;
        private int cfgTurboMaskMode = 0; // 0 = Full Mask, 1 = Half Mask, 2 = Mask Off
        private bool cfgTurboGrannyBackpack = true;
        private bool prevStandDetected = false;
        private bool prevDragForPulse = false;
        private int prevPulseWinX = 0, prevPulseWinY = 0;
        private float winMovedPulseTimer = 0f;
        private float standPulseTimer = 0f;
        private const float StandPulseDuration = 1.10f;
        private Texture2D standPulseTex = null;
        private AvatarWindowHandler cachedWhPulse = null;

        private bool ikDbgValid = false;
        private bool ikDbgLoggedOnce = false;
        private bool ikErrLoggedOnce = false;
        private int ikRunFrameCount = 0;
        private float ikFloorBiasPx = 0f;
        private float ikDbgFloorWorldY = 0f;
        private Vector3 ikDbgAvatarPos = Vector3.zero;
        private Vector3 ikDbgSoleL = Vector3.zero;
        private Vector3 ikDbgSoleR = Vector3.zero;
        private Vector3 ikDbgAnchorWorldL = Vector3.zero;
        private Vector3 ikDbgAnchorWorldR = Vector3.zero;
        private float ikDbgMeshMinY = 0f;
        private Texture2D ikDbgWhiteTex = null;

        private float GetTaskbarFloorWorldY(GameObject currAvatar)
        {
            var cam = Camera.main;
            IntPtr hwnd = GetUnityHwnd();
            if (cam != null && currAvatar != null && hwnd != IntPtr.Zero &&
                GetWindowRect(hwnd, out RECT wr) &&
                GetCurrentMonitorInfoEx(out RECT mon, out RECT work, out int _))
            {
                int winH = Mathf.Max(1, wr.Bottom - wr.Top);
                float tbScreenY = (wr.Bottom - work.Bottom) * ((float)Screen.height / winH) + ikFloorBiasPx;
                Vector3 avPos = currAvatar.transform.position;
                // Exact binary search solving WorldToScreenPoint(avPos.x, y, avPos.z).y == tbScreenY
                // Guarantees FL == TB to <0.05px regardless of camera pitch, FOV, or viewport!
                float lo = avPos.y - 3.0f;
                float hi = avPos.y + 3.0f;
                for (int i = 0; i < 16; i++)
                {
                    float mid = 0.5f * (lo + hi);
                    float sy = cam.WorldToScreenPoint(new Vector3(avPos.x, mid, avPos.z)).y;
                    if (sy < tbScreenY) lo = mid;
                    else hi = mid;
                }
                return 0.5f * (lo + hi);
            }
            return currAvatar != null ? currAvatar.transform.position.y : 0f;
        }

        private static float GetAvatarLowestMeshY(GameObject currAvatar)
        {
            float minY = float.PositiveInfinity;
            if (currAvatar == null) return minY;
            foreach (var smr in currAvatar.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (smr != null && smr.enabled)
                {
                    smr.updateWhenOffscreen = true;
                    if (smr.bounds.size.sqrMagnitude > 0.0001f && smr.bounds.min.y < minY)
                        minY = smr.bounds.min.y;
                }
            }
            return minY;
        }

        private int footSizeAvatarId = 0;
        private float footAnkle = 0.102f, footToe = 0.014f, footGap = 0.155f;

        // Reads ankle/toe height above the ground from the model's rest pose. -0.008/-0.014 are Momo's hand-tuned values minus her rest heights.
        private void MeasureFootSize(GameObject av, Transform hips, Transform foot, Transform toes)
        {
            float ankle = float.NaN, toe = float.NaN, hip = float.NaN;
            foreach (var smr in av.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || smr.sharedMesh == null) continue;
                var bones = smr.bones;
                var binds = smr.sharedMesh.bindposes;
                for (int i = 0; i < bones.Length && i < binds.Length; i++)
                {
                    if (bones[i] == null) continue;
                    if (bones[i] == foot) ankle = binds[i].inverse.m13;
                    else if (bones[i] == toes) toe = binds[i].inverse.m13;
                    else if (bones[i] == hips) hip = binds[i].inverse.m13;
                }
            }
            if (ankle > 0f && ankle < 0.3f) footAnkle = Mathf.Max(0f, ankle - 0.008f);
            if (toe > 0f && toe < 0.3f) footToe = Mathf.Max(0f, toe - 0.014f);
            if (hip > 0f && hip < 0.5f) footGap = 0.155f * hip / 0.876f; // tiny models (cat) can't stand 15 cm wide
            DandadanBootstrap.Log($"FootSize: rest ankle={ankle:F3} toe={toe:F3} hips={hip:F3} -> ankle={footAnkle:F3} toe={footToe:F3} gap={footGap:F3}");
        }

        private float footStanceAge = 9f; // seconds since the pose changed; for the first 1.2 s planted feet move to the new stance
        private float footIkEase = 1f; // 0 while falling, back to 1 over half a second
        private static readonly HumanBodyBones[] FootIkBones =
        {
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes,
            HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, HumanBodyBones.RightToes
        };

        private void ApplyAutoFootFloorIK(GameObject currAvatar, Animator anim)
        {
            if (currAvatar == null || anim == null || !anim.isHuman || avatarHidden || hiddenByFullscreen) return;
            Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            // Skip standing floor IK whenever the avatar is lying down / horizontal / inverted
            Transform chestOrSpine = anim.GetBoneTransform(HumanBodyBones.Chest) ?? anim.GetBoneTransform(HumanBodyBones.Spine);
            if (hips != null && chestOrSpine != null)
            {
                Vector3 torsoUp = chestOrSpine.position - hips.position;
                if (torsoUp.sqrMagnitude > 1e-5f && torsoUp.normalized.y < 0.65f)
                {
                    footPlantedL = false;
                    footPlantedR = false;
                    footPlantWeightL = 0f;
                    footPlantWeightR = 0f;
                    return;
                }
            }
            float tbFloorY = GetTaskbarFloorWorldY(currAvatar);
            float floorY = Mathf.Max(currAvatar.transform.position.y, tbFloorY);
            float sc = Mathf.Max(0.2f, currAvatar.transform.lossyScale.y);

            int avId = currAvatar.GetInstanceID();
            string curClipTag = "";
            if (mainCompassRunner.Active)
            {
                curClipTag = manualAnimClipName ?? "";
            }
            else
            {
                var cInfos = anim.GetCurrentAnimatorClipInfo(0);
                if (cInfos != null && cInfos.Length > 0 && cInfos[0].clip != null)
                    curClipTag = cInfos[0].clip.name;
            }
            int stateHash = anim.GetCurrentAnimatorStateInfo(0).fullPathHash ^ curClipTag.GetHashCode();
            bool inTransition = anim.IsInTransition(0);
            if (avId != ikFootAvatarId)
            {
                ikFootAvatarId = avId;
                ikLastStateHash = stateHash;
                footPlantedL = false;
                footPlantedR = false;
                footPlantWeightL = 0f;
                footPlantWeightR = 0f;
            }
            else if (stateHash != ikLastStateHash || inTransition)
            {
                // New pose, new stance: planted feet glide there (see ComputeFootIKTarget) instead of jumping
                ikLastStateHash = stateHash;
                if (footStanceAge > 1.2f) footStanceAge = 0f;
            }

            // Use hips forward (projected flat) so turning sideways/spinning in #COMPASS anims never twists her ankles!
            Vector3 refFwd = (hips != null) ? hips.forward : currAvatar.transform.forward;
            refFwd.y = 0f;
            if (refFwd.sqrMagnitude < 1e-5f) refFwd = currAvatar.transform.forward;
            refFwd.y = 0f;
            if (refFwd.sqrMagnitude > 1e-5f) refFwd.Normalize();

            // Measure smooth hips yaw rate (deg/s) so fast twirls/spins release planted-foot anchors instead of spazzing!
            float dtIk = Mathf.Clamp(Time.deltaTime, 0.001f, 0.05f);
            footStanceAge += dtIk;
            float yawDeltaDeg = 0f;
            if (ikPrevHipsFwd.sqrMagnitude > 1e-5f && refFwd.sqrMagnitude > 1e-5f)
            {
                float dotFwd = Mathf.Clamp(Vector3.Dot(ikPrevHipsFwd, refFwd), -1f, 1f);
                yawDeltaDeg = Mathf.Acos(dotFwd) * 57.2957795f;
            }
            ikPrevHipsFwd = refFwd;
            float instYawRate = yawDeltaDeg / dtIk;
            ikSmoothYawRate = Mathf.Lerp(ikSmoothYawRate, instYawRate, Mathf.Clamp01(dtIk * 12f));
            // 1.0 when calm/standing, smoothly fades to 0.0 during fast spins/twirls (>55 deg/s)
            float spinCalmW = 1f - Mathf.InverseLerp(35f, 95f, ikSmoothYawRate);

            Transform lu = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            Transform ll = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            Transform lf = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform lt = anim.GetBoneTransform(HumanBodyBones.LeftToes);

            Transform ru = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            Transform rl = anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            Transform rf = anim.GetBoneTransform(HumanBodyBones.RightFoot);
            Transform rt = anim.GetBoneTransform(HumanBodyBones.RightToes);

            // Calibrated sneaker sole geometry:
            // On Momo's VRM rig, Toes bone sits ~1.4cm above sole bottom and Foot (ankle) sits ~10.2cm above sole bottom
            // (so rest Foot->Toes dy is ~-8.8cm — keeps soles dead-flat instead of pitching toes upward!).
            // Other models have different feet, so their own rest heights are measured (Momo comes out at the same numbers).
            if (avId != footSizeAvatarId)
            {
                footSizeAvatarId = avId;
                footAnkle = 0.102f; footToe = 0.014f; footGap = 0.155f;
                try { MeasureFootSize(currAvatar, hips, anim.GetBoneTransform(HumanBodyBones.LeftFoot), anim.GetBoneTransform(HumanBodyBones.LeftToes)); }
                catch (Exception ex) { DandadanBootstrap.Log($"MeasureFootSize failed, using Momo's: {ex.Message}"); }
            }
            float toeSolePad = footToe * sc;
            float ankleToSole = footAnkle * sc;

            // 1. Rigid floor plane lift: if either shoe sole dips below floorY (taskbar top), lift Hips cleanly BEFORE 2-bone IK
            if (hips != null)
            {
                float lowestY = float.MaxValue;
                if (lt != null) lowestY = Mathf.Min(lowestY, lt.position.y - toeSolePad);
                if (rt != null) lowestY = Mathf.Min(lowestY, rt.position.y - toeSolePad);
                if (lf != null) lowestY = Mathf.Min(lowestY, lf.position.y - ankleToSole);
                if (rf != null) lowestY = Mathf.Min(lowestY, rf.position.y - ankleToSole);
                if (lowestY < floorY)
                {
                    Vector3 hp = hips.position;
                    hp.y += (floorY - lowestY);
                    hips.position = hp;
                }
            }

            // 2. Compute planted/FK targets + enforce minimum horizontal shoe separation ONLY when calm & grounded
            // (during twirls/spins or transitions, release stale floor anchors smoothly so legs never snap!)
            float activeCalmW = inTransition ? 0f : spinCalmW;
            Vector3 targetL = ComputeFootIKTarget(currAvatar.transform, lf, floorY, ankleToSole, sc, activeCalmW, ref footPlantedL, ref footAnchorLocalL, ref footPlantWeightL, out float groundWL);
            Vector3 targetR = ComputeFootIKTarget(currAvatar.transform, rf, floorY, ankleToSole, sc, activeCalmW, ref footPlantedR, ref footAnchorLocalR, ref footPlantWeightR, out float groundWR);

            if (lf != null && rf != null && spinCalmW > 0.35f && groundWL > 0.55f && groundWR > 0.55f)
            {
                Vector3 sep = targetL - targetR;
                sep.y = 0f;
                float minSep = footGap * sc;
                float curSep = sep.magnitude;
                if (curSep < minSep)
                {
                    // Always use body-consistent right axis so crossing feet NEVER flip separation direction 180 deg!
                    Vector3 bodyRight = Vector3.Cross(Vector3.up, refFwd);
                    if (bodyRight.sqrMagnitude < 1e-5f) bodyRight = currAvatar.transform.right;
                    bodyRight.y = 0f;
                    if (bodyRight.sqrMagnitude > 1e-5f)
                    {
                        bodyRight.Normalize();
                        // Left foot goes toward -bodyRight, right foot toward +bodyRight (or preserve current side if clearly separated)
                        Vector3 sepDir = (curSep > 0.04f * sc && Vector3.Dot(sep, -bodyRight) >= 0f) ? (sep / curSep) : -bodyRight;
                        float push = 0.5f * (minSep - curSep) * spinCalmW;
                        targetL += sepDir * push;
                        targetR -= sepDir * push;
                        if (footPlantedL) footAnchorLocalL = currAvatar.transform.InverseTransformPoint(targetL);
                        if (footPlantedR) footAnchorLocalR = currAvatar.transform.InverseTransformPoint(targetR);
                    }
                }
            }

            // Animation holds the hips higher than straight legs reach: lower them, or the toes get pinned down with the heels in the air (tiptoe)
            if (hips != null)
            {
                float drop = Mathf.Max(HipDropToReach(lu, ll, lf, targetL, footPlantWeightL * spinCalmW), HipDropToReach(ru, rl, rf, targetR, footPlantWeightR * spinCalmW));
                if (drop > 0f) hips.position += Vector3.down * Mathf.Min(drop, 0.10f * sc);
            }

            // 3. Analytical 2-bone planted-foot leg IK + geometry-exact flat-sole leveling
            float effGroundWL = groundWL * spinCalmW;
            float effGroundWR = groundWR * spinCalmW;
            ApplyPlantedLegIK(lu, ll, lf, lt, rf, targetL, floorY, toeSolePad, refFwd, effGroundWL, footPlantWeightL * spinCalmW);
            ApplyPlantedLegIK(ru, rl, rf, rt, lf, targetR, floorY, toeSolePad, refFwd, effGroundWR, footPlantWeightR * spinCalmW);

            // 3. Post-IK rigid floor clamp: guarantee neither flattened sole nor toe bone dips below floorY
            if (hips != null)
            {
                float postLow = float.MaxValue;
                if (lt != null) postLow = Mathf.Min(postLow, lt.position.y - toeSolePad);
                if (rt != null) postLow = Mathf.Min(postLow, rt.position.y - toeSolePad);
                if (lf != null) postLow = Mathf.Min(postLow, lf.position.y - ankleToSole);
                if (rf != null) postLow = Mathf.Min(postLow, rf.position.y - ankleToSole);
                if (postLow < floorY)
                {
                    Vector3 hp = hips.position;
                    hp.y += (floorY - postLow);
                    hips.position = hp;
                }
            }

            // Record telemetry for visual IK debug lines
            ikRunFrameCount++;
            ikDbgValid = true;
            ikDbgFloorWorldY = floorY;
            ikDbgAvatarPos = currAvatar.transform.position;
            Vector3 lMid = (lf != null && lt != null) ? 0.5f * (lf.position + lt.position) : (lf != null ? lf.position : currAvatar.transform.position);
            Vector3 rMid = (rf != null && rt != null) ? 0.5f * (rf.position + rt.position) : (rf != null ? rf.position : currAvatar.transform.position);
            ikDbgSoleL = lf != null ? new Vector3(lMid.x, Mathf.Min(lf.position.y - ankleToSole, lt != null ? lt.position.y - toeSolePad : float.MaxValue), lMid.z) : currAvatar.transform.position;
            ikDbgSoleR = rf != null ? new Vector3(rMid.x, Mathf.Min(rf.position.y - ankleToSole, rt != null ? rt.position.y - toeSolePad : float.MaxValue), rMid.z) : currAvatar.transform.position;
            ikDbgAnchorWorldL = currAvatar.transform.TransformPoint(footAnchorLocalL);
            ikDbgAnchorWorldR = currAvatar.transform.TransformPoint(footAnchorLocalR);
            ikDbgMeshMinY = Mathf.Min(ikDbgSoleL.y, ikDbgSoleR.y);
        }

        // The foot planting is worked out fresh each frame and can change its mind abruptly (planting, releasing, sitting down,
        // being picked up). So only its smoothed difference from the animation is applied: legs can never jump because of it.
        private Transform[] legFixBones;
        private Quaternion[] legFix, legSource;
        private Vector3 hipFix, hipSource;
        private int legFixAvatarId;

        private void BeginLegFix(GameObject av, Animator anim)
        {
            if (legFixAvatarId != av.GetInstanceID() || legFixBones == null || legFixBones[0] == null)
            {
                legFixAvatarId = av.GetInstanceID();
                legFixBones = new[] { HumanBodyBones.Hips }.Concat(FootIkBones).Select(b => anim.GetBoneTransform(b)).ToArray();
                legFix = null;
                legSource = new Quaternion[legFixBones.Length];
            }
            for (int i = 1; i < legFixBones.Length; i++) if (legFixBones[i] != null) legSource[i] = legFixBones[i].localRotation;
            if (legFixBones[0] != null) hipSource = legFixBones[0].localPosition;
        }

        // Half-thickness of a leg at 0 (hip) .. 1 (knee) .. 2 (ankle), measured from Momo's model; Okarun's legs are about 1 cm thicker
        private static float LegRadius(float t) => (t < 1f ? Mathf.Lerp(0.074f, 0.046f, Mathf.InverseLerp(0.3f, 0.8f, t)) : Mathf.Lerp(0.046f, 0.036f, (t - 1f) * 2f));

        // When one leg crosses the other, swing the free leg(s) at the hip until they touch instead of passing through each other.
        // ponytail: two planted feet are left alone (measured: they never overlap); swivel the knees if a new pose needs it
        private void KeepLegsApart(GameObject av, bool feetFree)
        {
            var b = legFixBones;
            if (footGap < 0.1f || b[1] == null || b[2] == null || b[3] == null || b[5] == null || b[6] == null || b[7] == null) return; // footGap: the cat's legs are too short to cross
            float freeL = feetFree ? 1f : 1f - Mathf.Clamp01(footPlantWeightL), freeR = feetFree ? 1f : 1f - Mathf.Clamp01(footPlantWeightR);
            float any = Mathf.Max(freeL, freeR), sc = Mathf.Max(0.2f, av.transform.lossyScale.y);
            if (any < 0.01f) return;
            const int N = 17; // points from 0.4 (below the hips, where thighs always touch) to 2
            float extra = IsCurrentAvatarMale() ? 0.012f : 0f;
            for (int i = 0; i < N; i++) legR[i] = (LegRadius(0.4f + 0.1f * i) + extra) * sc;
            for (int pass = 0; pass < 6; pass++)
            {
                float worst = 0f; Vector3 pl = Vector3.zero, pr = Vector3.zero;
                LegPoints(1, legPtL); LegPoints(5, legPtR);
                for (int i = 0; i < N; i++)
                {
                    for (int j = 0; j < N; j++)
                    {
                        float over = legR[i] + legR[j] - Vector3.Distance(legPtL[i], legPtR[j]);
                        if (over > worst) { worst = over; pl = legPtL[i]; pr = legPtR[j]; }
                    }
                }
                if (worst < 0.002f * sc) return;
                Vector3 n = (pl - pr).normalized;
                float push = Mathf.Min(worst, 0.04f * sc) * any / (freeL + freeR);
                SwingLeg(b[1], pl, n * push * freeL); SwingLeg(b[5], pr, n * -push * freeR);
            }
        }
        private readonly float[] legR = new float[17];
        private readonly Vector3[] legPtL = new Vector3[17], legPtR = new Vector3[17];
        private void LegPoints(int hip, Vector3[] o)
        {
            Vector3 h = legFixBones[hip].position, k = legFixBones[hip + 1].position, f = legFixBones[hip + 2].position;
            for (int i = 0; i < o.Length; i++) { float t = 0.4f + 0.1f * i; o[i] = t < 1f ? Vector3.Lerp(h, k, t) : Vector3.Lerp(k, f, t - 1f); }
        }
        private static void SwingLeg(Transform hip, Vector3 p, Vector3 move)
        {
            Vector3 d = p - hip.position;
            hip.rotation = Quaternion.FromToRotation(d, d + move) * hip.rotation;
        }

        private void EndLegFix()
        {
            bool first = legFix == null;
            if (first) legFix = new Quaternion[legFixBones.Length];
            float k = first ? 1f : 1f - Mathf.Exp(-Mathf.Min(Time.deltaTime, 0.05f) / 0.06f);
            for (int i = 1; i < legFixBones.Length; i++)
            {
                var b = legFixBones[i];
                if (b == null) continue;
                Quaternion want = Quaternion.Inverse(legSource[i]) * b.localRotation;
                // Reject an inverted IK solution even on an unknown movement clip.
                want = Quaternion.RotateTowards(Quaternion.identity, want, 45f);
                legFix[i] = first ? want : Quaternion.Slerp(legFix[i], want, k);
                b.localRotation = legSource[i] * legFix[i];
            }
            if (legFixBones[0] == null) return;
            hipFix = Vector3.Lerp(hipFix, legFixBones[0].localPosition - hipSource, k);
            legFixBones[0].localPosition = hipSource + hipFix;
        }

        private static float HipDropToReach(Transform upper, Transform lower, Transform foot, Vector3 target, float plantWeight)
        {
            if (upper == null || lower == null || foot == null) return 0f;
            float reach = 0.995f * (Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, foot.position));
            Vector3 d = upper.position - target;
            float under = reach * reach - d.x * d.x - d.z * d.z;
            return under <= 0f ? 0f : Mathf.Max(0f, d.y - Mathf.Sqrt(under)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(plantWeight));
        }

        private Vector3 ComputeFootIKTarget(
            Transform avRoot, Transform foot, float floorY, float ankleToSole, float sc, float spinCalmW,
            ref bool isPlanted, ref Vector3 anchorLocal, ref float plantWeight, out float groundW)
        {
            groundW = 0f;
            if (foot == null) return Vector3.zero;
            float targetAnkleY = floorY + ankleToSole;
            float heightAbove = foot.position.y - targetAnkleY;

            // Smooth ground weight: 1.0 when planted on/near floor, fades cleanly to 0 when lifting foot to step/kick/jump
            groundW = 1f - Mathf.InverseLerp(0.05f * sc, 0.16f * sc, heightAbove);

            Vector3 fkLocal = avRoot.InverseTransformPoint(foot.position);
            float dt = Mathf.Min(Time.deltaTime, 0.05f);

            if (groundW > 0.55f && spinCalmW > 0.45f)
            {
                if (!isPlanted)
                {
                    if (plantWeight <= 0.001f) anchorLocal = fkLocal;
                    isPlanted = true;
                }
                else if (footStanceAge < 1.2f)
                {
                    anchorLocal = Vector3.Lerp(anchorLocal, fkLocal, Mathf.Clamp01(dt * 8f * Mathf.SmoothStep(0f, 1f, footStanceAge / 0.3f)));
                }
                else
                {
                    // Keep planted during small hip-sway waddles (<8cm), but smoothly re-plant on genuine stance shifts/steps
                    float dx = fkLocal.x - anchorLocal.x;
                    float dz = fkLocal.z - anchorLocal.z;
                    float horizDist = Mathf.Sqrt(dx * dx + dz * dz);
                    if (horizDist > 0.08f)
                        anchorLocal = Vector3.Lerp(anchorLocal, fkLocal, Mathf.Clamp01(dt * 8f));
                }
                plantWeight = Mathf.MoveTowards(plantWeight, 1f, dt * 6f);
            }
            else
            {
                isPlanted = false;
                anchorLocal = Vector3.Lerp(anchorLocal, fkLocal, Mathf.Clamp01(dt * 10f));
                plantWeight = Mathf.MoveTowards(plantWeight, 0f, dt * 7f);
            }

            Vector3 anchorWorld = avRoot.TransformPoint(anchorLocal);
            anchorWorld.y = Mathf.Max(targetAnkleY, Mathf.Lerp(foot.position.y, targetAnkleY, groundW));
            return Vector3.Lerp(foot.position, anchorWorld, plantWeight);
        }

        private void ApplyPlantedLegIK(
            Transform upperLeg, Transform lowerLeg, Transform foot, Transform toes, Transform otherFoot,
            Vector3 targetPos, float floorY, float toeSolePad, Vector3 refFwd, float groundW, float plantWeight)
        {
            if (foot == null) return;
            float targetToeY = floorY + toeSolePad;

            // Preserve world foot orientation across 2-bone leg solve so rotating upper/lower leg never twists the ankle
            Quaternion savedFootRot = foot.rotation;

            // 1. Exact analytical 2-bone leg IK blended smoothly by SmoothStep(plantWeight) (zero knee/ankle pop!)
            float smoothIkW = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(plantWeight));
            if (smoothIkW > 0.001f && upperLeg != null && lowerLeg != null)
            {
                SolveTwoBoneLegIK(upperLeg, lowerLeg, foot, targetPos, refFwd, smoothIkW);
                foot.rotation = Quaternion.Slerp(foot.rotation, savedFootRot, smoothIkW);
            }

            // 2. Geometry-exact flat-sole leveling using actual Foot -> Toes vector (NEVER pitches toes upward!)
            if (groundW > 0.001f && toes != null)
            {
                toes.localRotation = Quaternion.Slerp(toes.localRotation, Quaternion.identity, groundW);

                Vector3 ft = toes.position - foot.position;
                float ftLen = ft.magnitude;
                Vector3 ftHoriz = new Vector3(ft.x, 0f, ft.z);
                if (ftLen > 1e-4f && ftHoriz.sqrMagnitude > 1e-6f)
                {
                    Vector3 fwdDir = ftHoriz.normalized;
                    Vector3 rightAxis = Vector3.Cross(Vector3.up, fwdDir).normalized;

                    // Desired toe height sits flat on floorY + toeSolePad (~1.4cm above sole bottom -> zero upward toe tilt!)
                    float curSin = Mathf.Clamp(ft.y / ftLen, -0.95f, 0.95f);
                    float desiredDy = targetToeY - foot.position.y;
                    float desSin = Mathf.Clamp(desiredDy / ftLen, -0.95f, 0.95f);
                    float pitchDeltaDeg = (Mathf.Asin(curSin) - Mathf.Asin(desSin)) * 57.2957795f;
                    Quaternion pitchedRot = Quaternion.AngleAxis(pitchDeltaDeg * groundW, rightAxis) * foot.rotation;

                    // Also level side-to-side ankle roll so sole doesn't tilt on its inner/outer edge
                    Vector3 curRight = pitchedRot * Vector3.right;
                    Vector3 flatRight = curRight - Vector3.Dot(curRight, fwdDir) * fwdDir;
                    if (flatRight.sqrMagnitude > 1e-5f)
                    {
                        flatRight.Normalize();
                        float rollSin = Mathf.Clamp(flatRight.y, -0.95f, 0.95f);
                        float rollDeg = Mathf.Asin(rollSin) * 57.2957795f;
                        float sign = Vector3.Dot(Vector3.Cross(flatRight, rightAxis), fwdDir) >= 0f ? 1f : -1f;
                        if (Mathf.Abs(rollDeg) < 35f)
                            pitchedRot = Quaternion.AngleAxis(sign * Mathf.Abs(rollDeg) * groundW, fwdDir) * pitchedRot;
                    }
                    foot.rotation = pitchedRot;
                }
            }

            // 3. Geometry-exact anti-pigeon-toe / foot-into-foot yaw clamp (smoothly blended — zero threshold snap!)
            if (groundW > 0.001f && toes != null && otherFoot != null)
            {
                Vector3 toeDir = toes.position - foot.position;
                toeDir.y = 0f;
                Vector3 toOther = otherFoot.position - foot.position;
                toOther.y = 0f;
                if (toeDir.sqrMagnitude > 1e-5f && toOther.sqrMagnitude > 1e-5f && refFwd.sqrMagnitude > 1e-5f)
                {
                    Vector3 td = toeDir.normalized;
                    Vector3 inDir = toOther.normalized;
                    float inDot = Vector3.Dot(td, inDir);
                    float yawBlend = groundW * Mathf.InverseLerp(0.02f, 0.16f, inDot) * Mathf.InverseLerp(0.1f, 0.5f, Mathf.Abs(Vector3.Dot(td, refFwd)));
                    if (yawBlend > 0.001f)
                    {
                        Vector3 safeDir = refFwd;
                        if (Vector3.Dot(safeDir, td) < 0f) safeDir = -safeDir;
                        float fixDeg = Mathf.Atan2(Vector3.Dot(Vector3.Cross(td, safeDir), Vector3.up), Vector3.Dot(td, safeDir)) * 57.2957795f;
                        foot.rotation = Quaternion.AngleAxis(fixDeg * yawBlend, Vector3.up) * foot.rotation;
                    }
                }
            }
        }

        private static void SolveTwoBoneLegIK(Transform upper, Transform lower, Transform foot, Vector3 targetPos, Vector3 refFwd, float weight)
        {
            Quaternion origUpperRot = upper.rotation;
            Quaternion origLowerRot = lower.rotation;
            Vector3 aPos = upper.position;
            Vector3 bPos = lower.position;
            Vector3 cPos = foot.position;

            float ab = Vector3.Distance(aPos, bPos);
            float bc = Vector3.Distance(bPos, cPos);
            if (ab < 1e-4f || bc < 1e-4f) return;

            Vector3 toTarget = targetPos - aPos;
            float dist = toTarget.magnitude;
            if (dist < 1e-4f) return;

            float minDist = Mathf.Abs(ab - bc) + 0.002f;
            float maxDist = (ab + bc) * 0.996f;
            float clampedDist = Mathf.Clamp(dist, minDist, maxDist);
            Vector3 targetDir = toTarget / dist;

            // Current knee bend pole direction (smooth blend with refFwd — no hard step discontinuity during spins!)
            Vector3 curAC = (cPos - aPos);
            Vector3 acDir = curAC.sqrMagnitude > 1e-6f ? curAC.normalized : Vector3.down;
            Vector3 curKneeOff = (bPos - aPos) - acDir * Vector3.Dot(bPos - aPos, acDir);
            Vector3 pole = curKneeOff.sqrMagnitude > 1e-5f ? curKneeOff.normalized : refFwd;
            float fwdDot = Vector3.Dot(pole, refFwd);
            float fwdBlend = 1f - Mathf.InverseLerp(-0.25f, 0.35f, fwdDot);
            if (fwdBlend > 0.001f)
            {
                Vector3 blended = Vector3.Lerp(pole, refFwd, fwdBlend);
                pole = blended.sqrMagnitude > 1e-5f ? blended.normalized : refFwd;
            }
            // Make pole orthogonal to targetDir
            Vector3 bendDir = pole - Vector3.Dot(pole, targetDir) * targetDir;
            if (bendDir.sqrMagnitude < 1e-6f) return;
            bendDir.Normalize();

            // Law of cosines for exact desired knee world position
            float cosAngleA = Mathf.Clamp((ab * ab + clampedDist * clampedDist - bc * bc) / (2f * ab * clampedDist), -1f, 1f);
            float sinAngleA = Mathf.Sqrt(Mathf.Max(0f, 1f - cosAngleA * cosAngleA));
            Vector3 desiredKneePos = aPos + targetDir * (ab * cosAngleA) + bendDir * (ab * sinAngleA);

            // Rotate upper leg smoothly toward desiredKneePos
            Vector3 curUpperDir = (bPos - aPos).normalized;
            Vector3 desUpperDir = (desiredKneePos - aPos).normalized;
            Quaternion solvedUpper = Quaternion.FromToRotation(curUpperDir, desUpperDir) * origUpperRot;
            upper.rotation = Quaternion.Slerp(origUpperRot, solvedUpper, weight);

            // Rotate lower leg smoothly toward targetPos
            Vector3 newBPos = lower.position;
            Vector3 newCPos = foot.position;
            Vector3 curLowerDir = (newCPos - newBPos).normalized;
            Vector3 desLowerDir = (targetPos - newBPos).normalized;
            if (curLowerDir.sqrMagnitude > 1e-6f && desLowerDir.sqrMagnitude > 1e-6f)
            {
                Quaternion curLower = lower.rotation;
                Quaternion solvedLower = Quaternion.FromToRotation(curLowerDir, desLowerDir) * curLower;
                lower.rotation = Quaternion.Slerp(curLower, solvedLower, weight);
            }
        }

        // Maid dress has twelve radial six-joint strips, unlike the short
        // three-joint coat. Keep the waist fixed, wrap the front over raised
        // thighs and flare the sides when a knee moves away from the hips.
        private readonly List<(Transform[] strip, int side, int sector)> maidSkirt =
            new List<(Transform[], int, int)>();

        private void DrapeMaidSkirt(Animator anim)
        {
            var hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            var left = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            var right = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            var lk = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            var rk = anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            if (!hips || !left || !right || !lk || !rk) return;
            Vector3 l = hips.InverseTransformDirection(lk.position - left.position).normalized;
            Vector3 r = hips.InverseTransformDirection(rk.position - right.position).normalized;
            float Pitch(Vector3 v) => Mathf.Clamp(Mathf.Atan2(v.z, -v.y) * 57.2957795f, -95f, 110f);
            float lp = Pitch(l), rp = Pitch(r);
            foreach (var (strip, side, sector) in maidSkirt)
            {
                bool front = sector < 3;
                float near = side < 0 ? lp : rp, far = side < 0 ? rp : lp;
                var leg = side < 0 ? l : r;
                var opposite = side < 0 ? r : l;
                float outward = Mathf.Asin(Mathf.Clamp(leg.x * side, 0f, 1f)) * 57.2957795f;
                // Follow the higher knee across the center seam when legs cross.
                float across = Mathf.InverseLerp(.02f, .3f, opposite.x * side);
                float follow = Mathf.Lerp(.64f, 1f, across);
                float lift = front ? Mathf.Max(near, far * follow) : Mathf.Max(-near, -far * follow);
                if (side == 0) lift = front ? Mathf.Max(lp, rp) : -Mathf.Min(lp, rp);
                float exposure = Mathf.Max(0f, lift - 9f);
                float sideGain = Mathf.Lerp(.55f, 1f, Mathf.InverseLerp(5f, 22f, outward));
                float gain = sector == 3 ? 0f : sector == 2 || sector == 4 ? sideGain : 1f;
                // With a thigh raised above horizontal, the knee can touch
                // the outside frill. Open that panel a few more degrees.
                if (sector == 2) gain += .10f * Mathf.InverseLerp(85f, 105f, lift);
                float angle = exposure * Mathf.Lerp(.54f, .96f, Mathf.InverseLerp(55f, 98f, lift));
                float bend = Mathf.Min(101f, angle) * gain * (front ? -1f : 1f);
                float flare = side * Mathf.Min(42f, 4f + Mathf.Max(0f,outward-8f) * .85f)
                    * (sector == 3 ? 1f : sector == 2 || sector == 4 ? .8f : .35f);
                for (int i=0; i<strip.Length; i++)
                {
                    float weight = i == 0 ? .42f : i == 1 ? .43f : i == 2 ? .15f : 0f;
                    strip[i].localRotation = Quaternion.Euler(bend * weight, 0f, flare * weight);
                }
            }
        }

        private void UpdateCoatLapDrape(GameObject currAvatar, Animator anim)
        {
            if (currAvatar == null || anim == null || !anim.isHuman || avatarHidden || hiddenByFullscreen) return;
            int id = currAvatar.GetInstanceID();
            if (id != coatCacheAvatarId)
            {
                coatCacheAvatarId = id;
                coatChains.Clear();
                maidSkirt.Clear();
                smoothCoatPitchL = 0f;
                smoothCoatPitchR = 0f;

                var map = new Dictionary<string, Transform>(StringComparer.Ordinal);
                foreach (var t in currAvatar.GetComponentsInChildren<Transform>(true))
                {
                    if (!map.ContainsKey(t.name))
                        map[t.name] = t;
                }

                var specs = new (string prefix, float scale, bool isLeft)[]
                {
                    ("Coat_LA", 1.00f, true),
                    ("Coat_LB", 1.00f, true),
                    ("Coat_LC", 0.80f, true),
                    ("Coat_LD", 0.45f, true),
                    ("Coat_RA", 1.00f, false),
                    ("Coat_RB", 1.00f, false),
                    ("Coat_RC", 0.80f, false),
                    ("Coat_RD", 0.45f, false),
                };

                var managedRoots = new HashSet<Transform>();
                foreach (var s in specs)
                {
                    map.TryGetValue(s.prefix + "1", out var j1);
                    map.TryGetValue(s.prefix + "2", out var j2);
                    map.TryGetValue(s.prefix + "3", out var j3);
                    if (j1 != null || j2 != null || j3 != null)
                    {
                        coatChains.Add(new CoatChain { j1 = j1, j2 = j2, j3 = j3, scale = s.scale, isLeft = s.isLeft });
                        if (j1 != null) managedRoots.Add(j1);
                    }
                }

                if (map.ContainsKey("Skirt_Front6") && map.ContainsKey("Skirt_Back6") &&
                    (GetActiveModelKey().IndexOf("Momo_Ayase_02", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     GetActiveModelKey().IndexOf("Momo_Outfit_02", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    for (int sector=0; sector<=6; sector++)
                    {
                        bool center = sector == 0 || sector == 6;
                        for (int side=-1; side<=1; side+=2)
                        {
                            string prefix = center ? (sector == 0 ? "Skirt_Front" : "Skirt_Back")
                                : (side < 0 ? "Skirt_Left" : "Skirt_Right") + (char)('A' + sector - 1);
                            var strip = new Transform[6];
                            for (int i=0; i<6; i++) map.TryGetValue(prefix+(i+1), out strip[i]);
                            if (strip.All(t => t != null))
                            {
                                maidSkirt.Add((strip,center ? 0 : side,sector));
                                managedRoots.Add(strip[0]);
                            }
                            if (center) break;
                        }
                    }
                }

                // Also detach rear coat chains from VRMSpringBone so scroll-scaling never flings the back hem through her shorts
                string[] rearPrefixes = { "Coat_B", "Coat_LE", "Coat_LF", "Coat_RE", "Coat_RF" };
                foreach (var rp in rearPrefixes)
                {
                    if (map.TryGetValue(rp + "1", out var rj1) && rj1 != null)
                    {
                        managedRoots.Add(rj1);
                        rj1.localRotation = Quaternion.identity;
                    }
                    if (map.TryGetValue(rp + "2", out var rj2) && rj2 != null) rj2.localRotation = Quaternion.identity;
                    if (map.TryGetValue(rp + "3", out var rj3) && rj3 != null) rj3.localRotation = Quaternion.identity;
                }

                // Detach these front coat roots from VRMSpringBone so SpringBones don't fight the smooth lap drape
                if (managedRoots.Count > 0)
                {
                    try
                    {
                        foreach (var sb in currAvatar.GetComponentsInChildren<VRM.VRMSpringBone>(true))
                        {
                            if (sb == null || sb.RootBones == null) continue;
                            int removed = sb.RootBones.RemoveAll(r => r != null && managedRoots.Contains(r));
                            if (removed > 0)
                            {
                                var setupM = sb.GetType().GetMethod("Setup", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                                if (setupM != null)
                                {
                                    var ps = setupM.GetParameters();
                                    if (ps.Length == 0) setupM.Invoke(sb, null);
                                    else if (ps.Length == 1 && ps[0].ParameterType == typeof(bool)) setupM.Invoke(sb, new object[] { false });
                                }
                            }
                        }
                    }
                    catch { }
                    DandadanBootstrap.Log($"CoatLapDrape: wired {coatChains.Count} coat and {maidSkirt.Count} skirt chains on {currAvatar.name}");
                }
            }

            if (maidSkirt.Count > 0) DrapeMaidSkirt(anim);
            if (coatChains.Count == 0) return;

            var hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            var lLeg = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            var rLeg = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            if (hips == null || lLeg == null || rLeg == null) return;

            Vector3 lDir = hips.InverseTransformDirection(lLeg.TransformDirection(Vector3.down));
            Vector3 rDir = hips.InverseTransformDirection(rLeg.TransformDirection(Vector3.down));
            float lPitch = Mathf.Atan2(lDir.z, -lDir.y) * 57.2957795f;
            float rPitch = Mathf.Atan2(rDir.z, -rDir.y) * 57.2957795f;

            float targetL = Mathf.Clamp(lPitch - 2f, 0f, 100f);
            float targetR = Mathf.Clamp(rPitch - 2f, 0f, 100f);
            float dt = Mathf.Clamp(Time.deltaTime * 18f, 0.05f, 1f);
            smoothCoatPitchL = Mathf.Lerp(smoothCoatPitchL, targetL, dt);
            smoothCoatPitchR = Mathf.Lerp(smoothCoatPitchR, targetR, dt);

            for (int i = 0; i < coatChains.Count; i++)
            {
                var c = coatChains[i];
                float amt = (c.isLeft ? smoothCoatPitchL : smoothCoatPitchR) * c.scale * Mathf.Clamp(cfgCoatLapLift, 0f, 1.5f);
                // Smooth 3-joint curve: gentle waist tilt (25%) -> upper-thigh lift (44%) -> lap hem clearance (48%)
                if (c.j1 != null) c.j1.localRotation = Quaternion.Euler(-(amt * 0.25f), 0f, 0f);
                if (c.j2 != null) c.j2.localRotation = Quaternion.Euler(-(amt * 0.44f), 0f, 0f);
                if (c.j3 != null) c.j3.localRotation = Quaternion.Euler(-(amt * 0.48f), 0f, 0f);
            }
        }

        private void LateUpdate()
        {
            // Catch async VRM spawns BEFORE frame 0 renders so Baked AO / Rim / Shadows / Husbando NEVER pop in!
            var lateSwapAv = GetCurrentAvatarObject();
            if (lateSwapAv != null && lateSwapAv != lastTrackedAvatar)
                HandleAvatarSwapped(lateSwapAv);

            if (cfgDisableShadows && cachedShadowRenderers.Count > 0)
            {
                for (int i = 0; i < cachedShadowRenderers.Count; i++)
                {
                    var sr = cachedShadowRenderers[i];
                    if (sr != null && sr.enabled) sr.enabled = false;
                }
            }

            var currAvatar = GetCurrentAvatarObject();
            if (currAvatar == null) { UpdateBlackOutline(null); return; }
            // Boot window is hidden via LWA_ALPHA=0 at OS level until startupRevealed,
            // so keeping renderers enabled lets GetCombinedWorldBounds() measure exact bounds during startup.
            UpdateCameraHeadroom(currAvatar);
            UpdateHoverGhostAndPassthrough(currAvatar);
            UpdateBlackOutline(currAvatar);
            KeepOwnMovements(currAvatar);

            var anim = GetCurrentAvatarAnimator();

            // If a restored/held Sit PlayableGraph is active and the user grabs/drags the avatar away,
            // automatically release the PlayableGraph so MateEngineX transitions cleanly to dragging/standing!
            if (mainGraphActive && anim != null && !string.IsNullOrEmpty(manualAnimClipName) &&
                (manualAnimClipName.IndexOf("sit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 manualAnimClipName.IndexOf("lay", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                bool userDragging = false;
                var ctrlDrag = GetCachedAnimCtrl();
                if (ctrlDrag != null && GetField(ctrlDrag, "isDraggingParam") is int dragHash && anim.GetBool(dragHash))
                    userDragging = true;
                if (!userDragging)
                {
                    var whDrag = GetCachedWh();
                    if (whDrag != null && GetField(whDrag, "wasDragging") is bool wd && wd)
                        userDragging = true;
                }
                if (userDragging)
                    StopMainCustomAnim(true);
            }

            // Auto-skip excluded animations if MateEngine's Animator enters one automatically
            if (!mainGraphActive && ActiveExcludedAnims.Count > 0 && anim != null)
            {
                try
                {
                    var clips = anim.GetCurrentAnimatorClipInfo(0);
                    if (clips != null && clips.Length > 0 && clips[0].clip != null && ActiveExcludedAnims.Contains(clips[0].clip.name))
                    {
                        RefreshMateAnimClips(anim);
                        bool isSitClip = clips[0].clip.name.IndexOf("sit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                         clips[0].clip.name.IndexOf("lay", StringComparison.OrdinalIgnoreCase) >= 0;
                        bool isDanceClip = clips[0].clip.name.IndexOf("dance", StringComparison.OrdinalIgnoreCase) >= 0;
                        int cat = isSitClip ? 0 : (isDanceClip ? 2 : 1);
                        var allowed = GetFilteredMateClips(cat, false);
                        if (allowed.Count > 0)
                            PlayClipOnMain(allowed[UnityEngine.Random.Range(0, allowed.Count)], null, false);
                    }
                }
                catch { }
            }

            activeSitClipKey = GetActiveSitClipKey(anim);
            if (UseTaskbarLyingPose(anim)) activeSitClipKey = GetActiveSitClipKey(anim);
            string curModelKeyNow = GetActiveModelKey();
            int curAvatarId = currAvatar.GetInstanceID();
            bool avatarObjSwapped = (curAvatarId != lastAvatarInstanceId);
            if (avatarObjSwapped)
            {
                lastAvatarInstanceId = curAvatarId;
                postAvatarSwapReapplyTimer = 0.30f;  // pass 1 after VRMLoader spawn
                postAvatarSwapReapplyTimer2 = 1.00f; // pass 2 after SaveLoadHandler / AvatarWindowHandler settle
            }
            bool delayedSwapFire = false;
            if (postAvatarSwapReapplyTimer > 0f)
            {
                postAvatarSwapReapplyTimer -= Time.deltaTime;
                if (postAvatarSwapReapplyTimer <= 0f) delayedSwapFire = true;
            }
            if (postAvatarSwapReapplyTimer2 > 0f)
            {
                postAvatarSwapReapplyTimer2 -= Time.deltaTime;
                if (postAvatarSwapReapplyTimer2 <= 0f) delayedSwapFire = true;
            }
            // Make taskbar & window sitting responsive at small avatar scales:
            // Stock MateEngineX requires holding drag for 1.0s AND shrinks probeRadiusPx (24px) by lossyScale (~11px at 0.27 scale!).
            // Compensate probeRadiusPx so effective snap zone is always ~42px and drag hold is a snappy 0.22s!
            var whSnapTune = GetCachedWh();
            if (whSnapTune != null)
            {
                float avScNow = Mathf.Max(0.15f, currAvatar.transform.lossyScale.y);
                float desiredProbe = Mathf.Clamp(42f / (avScNow * 1.732f), 28f, 120f);
                if (Mathf.Abs(whSnapTune.probeRadiusPx - desiredProbe) > 1f)
                    whSnapTune.probeRadiusPx = desiredProbe;
                if (whSnapTune.minDragHoldSecondsToSit > 0.25f)
                    whSnapTune.minDragHoldSecondsToSit = 0.22f;
            }

            // Trigger white horizontal pulse line under feet when avatar lands / detects standing on taskbar or window
            if (standPulseTimer > 0f) standPulseTimer = Mathf.Max(0f, standPulseTimer - Time.deltaTime);
            if (winMovedPulseTimer > 0f) winMovedPulseTimer = Mathf.Max(0f, winMovedPulseTimer - Time.deltaTime);
            if (cachedWhPulse == null) cachedWhPulse = GetCachedWh();
            bool draggingNowPulse = (cachedWhPulse != null && GetField(cachedWhPulse, "wasDragging") is bool wdp && wdp) ||
                                    (!string.IsNullOrEmpty(activeSitClipKey) && activeSitClipKey.IndexOf("DRAGGING", StringComparison.OrdinalIgnoreCase) >= 0);
            IntPtr pulseHwnd = GetUnityHwnd();
            if (pulseHwnd != IntPtr.Zero && GetWindowRect(pulseHwnd, out RECT pwr))
            {
                if (Mathf.Abs(pwr.Left - prevPulseWinX) > 2 || Mathf.Abs(pwr.Top - prevPulseWinY) > 2)
                {
                    prevPulseWinX = pwr.Left;
                    prevPulseWinY = pwr.Top;
                    winMovedPulseTimer = 0.35f;
                }
            }
            if (winMovedPulseTimer > 0f && IsKeyDown(0x01)) draggingNowPulse = true; // LMB held while moving avatar
            bool sittingNowPulse = !string.IsNullOrEmpty(activeSitClipKey) || (cachedWhPulse != null && GetField(cachedWhPulse, "wasSitting") is bool wsp && wsp);
            bool onTaskbarOrWinEdge = false;
            if (currAvatar != null && !sittingNowPulse && !draggingNowPulse && pulseHwnd != IntPtr.Zero &&
                GetWindowRect(pulseHwnd, out RECT edgeWr) &&
                GetCurrentMonitorInfoEx(out RECT _, out RECT edgeWork, out int _) &&
                Camera.main != null)
            {
                float soleWorldY = ikDbgValid ? ikDbgMeshMinY : currAvatar.transform.position.y;
                Vector3 soleSp = Camera.main.WorldToScreenPoint(new Vector3(currAvatar.transform.position.x, soleWorldY, currAvatar.transform.position.z));
                if (soleSp.z > 0.01f)
                {
                    float guiY = Screen.height - soleSp.y;
                    float winH = Mathf.Max(1, edgeWr.Bottom - edgeWr.Top);
                    float desktopFootY = edgeWr.Top + guiY * (winH / Mathf.Max(1f, Screen.height));
                    if (Mathf.Abs(desktopFootY - edgeWork.Bottom) <= 34f)
                        onTaskbarOrWinEdge = true;
                }
            }
            bool standDetectedNow = startupRevealed && !avatarHidden && !hiddenByFullscreen && !sittingNowPulse && !draggingNowPulse && onTaskbarOrWinEdge;
            if (standDetectedNow && (!prevStandDetected || prevDragForPulse))
                standPulseTimer = StandPulseDuration;
            prevStandDetected = standDetectedNow;
            prevDragForPulse = draggingNowPulse;

            // Trigger outer-glow flash when entering (cyan/seafoam) or exiting (warm gold) sit mode
            UpdateSitTransitionGlow(currAvatar, !string.IsNullOrEmpty(activeSitClipKey));

            bool curOnAppWin = !string.IsNullOrEmpty(activeSitClipKey) && IsSittingOnAppWindow();
            // Track app window while sitting on one; if it maximizes, minimizes, or closes -> fall & splat onto taskbar!
            if (cfgFallOnWindowMax && !fallAnimRunning)
            {
                if (curOnAppWin)
                {
                    var whTrack = GetCachedWh();
                    if (whTrack != null && GetField(whTrack, "snappedHWND") is IntPtr sh && sh != IntPtr.Zero)
                        trackedSitAppHwnd = sh;
                }
                else if (trackedSitAppHwnd != IntPtr.Zero)
                {
                    bool vanishedOrMaxed = !IsWindowVisible(trackedSitAppHwnd) || IsZoomed(trackedSitAppHwnd) || IsIconic(trackedSitAppHwnd);
                    trackedSitAppHwnd = IntPtr.Zero;
                    if (vanishedOrMaxed)
                        StartCoroutine(WindowFallAndSplatCo());
                }
                if (trackedSitAppHwnd != IntPtr.Zero && (IsZoomed(trackedSitAppHwnd) || IsIconic(trackedSitAppHwnd) || !IsWindowVisible(trackedSitAppHwnd)))
                {
                    trackedSitAppHwnd = IntPtr.Zero;
                    StartCoroutine(WindowFallAndSplatCo());
                }
            }

            // Pin AvatarWindowHandler.seatLocalAtSnap + seatNormY to each character's exact rest Hips height while sitting
            // (prevents MateEngineX's CalibrateSeatAnchorToDesktopY from drifting between 0.84..0.89 on drag/model swap!)
            if (!string.IsNullOrEmpty(activeSitClipKey))
            {
                float canonicalSeatY = GetCanonicalSeatY(curModelKeyNow);
                foreach (var wh in FindObjectsByType<AvatarWindowHandler>(FindObjectsSortMode.None))
                {
                    if (wh != null && GetField(wh, "wasSitting") is bool wsLock && wsLock)
                    {
                        SetField(wh, "seatLocalAtSnap", movementKind == "cat" ? new Vector3(0f, canonicalSeatY, .054f) : new Vector3(-.08f, canonicalSeatY, -.13f));
                        if (GetField(wh, "boundsMinSnapLocal") is Vector3 bMin &&
                            GetField(wh, "boundsSizeSnapLocal") is Vector3 bSize && bSize.y > 0.1f)
                        {
                            float normY = Mathf.Clamp01((canonicalSeatY - bMin.y) / bSize.y);
                            SetField(wh, "seatNormY", normY);
                        }
                        SetField(wh, "seatCalibrated", true);
                        SetField(wh, "_postSettleRecalib", false);
                    }
                }
            }
            float curScaleNow = currAvatar.transform.localScale.y;
            bool scaleChangedWhileSitting = !string.IsNullOrEmpty(activeSitClipKey) &&
                                            (lastAppliedSitScale < 0f || Mathf.Abs(curScaleNow - lastAppliedSitScale) > 0.003f);
            bool modelOrSitChanged = avatarObjSwapped || delayedSwapFire || (curOnAppWin != lastOnAppWin) || scaleChangedWhileSitting ||
                                     !string.Equals(activeSitClipKey, lastSitClipKey, StringComparison.OrdinalIgnoreCase) ||
                                     !string.Equals(curModelKeyNow, lastActiveModelKey, StringComparison.OrdinalIgnoreCase);
            if (modelOrSitChanged)
            {
                lastSitClipKey = activeSitClipKey;
                lastActiveModelKey = curModelKeyNow;
                lastOnAppWin = curOnAppWin;
                if (!string.IsNullOrEmpty(activeSitClipKey))
                {
                    lastAppliedSitScale = curScaleNow;
                    float poseOff = GetSavedSitYOffset(activeSitClipKey);
                    ApplySitYOffsetDirect(poseOff);
                    sliderTextBufs.Remove("Sit Y-Off");
                    sliderTextBufs.Remove("Sit Spine");
                    sliderTextBufs.Remove("Sit L-Leg");
                    sliderTextBufs.Remove("Sit R-Leg");
                    sliderTextBufs.Remove("Sit L-Arm");
                    sliderTextBufs.Remove("Sit R-Arm");
                    sliderTextBufs.Remove("Taskbar Depth Z");
                    sliderTextBufs.Remove("Taskbar Depth Yaw");
                    try
                    {
                        var wh0 = GetCachedWh();
                        IntPtr h0 = GetUnityHwnd();
                        int wy = (h0 != IntPtr.Zero && GetWindowRect(h0, out RECT r0)) ? r0.Top : -1;
                        object sls = wh0 != null ? GetField(wh0, "seatLocalAtSnap") : null;
                        object ws0 = wh0 != null ? GetField(wh0, "wasSitting") : null;
                        object sop = wh0 != null ? GetField(wh0, "seatOffsetPx") : null;
                        DandadanBootstrap.Log($"SitDiag: mk={curModelKeyNow} pose={activeSitClipKey} poseOff={poseOff:F3} winY={wy} avY={currAvatar.transform.position.y:F3} sc={currAvatar.transform.localScale.y:F3} ws={ws0} seatLocal={sls} seatPx={sop}");
                    }
                    catch { }
                }
            }
            else if (!string.IsNullOrEmpty(activeSitClipKey))
            {
                // Keep both UI Slider (onValueChanged) and AvatarWindowHandler.windowSitYOffset continuously synced
                float poseOff = GetSavedSitYOffset(activeSitClipKey);
                var sld = GetSitYOffsetSlider();
                if (sld != null && Mathf.Abs(sld.value - poseOff) > 0.0005f)
                {
                    ApplySitYOffsetDirect(poseOff);
                }
                else
                {
                    foreach (var wh in FindObjectsByType<AvatarWindowHandler>(FindObjectsSortMode.None))
                    {
                        if (wh != null) SetField(wh, "windowSitYOffset", poseOff);
                    }
                }
            }

            bool sittingOrDrag = IsAvatarSittingOrDragging(anim);
            bool shouldSnap = cfgSnapToTaskbarTop && !sittingOrDrag;

            if (!loggedSnapDiag && currAvatar != null)
            {
                loggedSnapDiag = true;
                var fp = currAvatar.GetComponentInParent<FixedPosition>();
                if (fp == null) fp = FindFirstObjectByType<FixedPosition>();
                float tbDbg = GetCurrentMonitorTaskbarPixels();
                DandadanBootstrap.Log($"SnapDiag: avatar={currAvatar.name} parent={(currAvatar.transform.parent != null ? currAvatar.transform.parent.name : "null")} pos={currAvatar.transform.position} scr={Screen.width}x{Screen.height} tbPx={tbDbg:F1} sitOrDrag={sittingOrDrag} fixedPos={(fp != null ? fp.gameObject.name + ":" + GetField(fp, "fixedPosition") : "none")} cfgSnap={cfgSnapToTaskbarTop}");
            }

            if (shouldSnap)
            {
                var cam = Camera.main;
                if (cam != null)
                {
                    float tbPx = GetActualMonitorTaskbarHeightPx();
                    float depth = Mathf.Abs(currAvatar.transform.position.z - cam.transform.position.z);
                    Vector3 bottomWorld = cam.ScreenToWorldPoint(new Vector3(Screen.width * 0.5f, 0f, depth));
                    Vector3 taskbarWorld = cam.ScreenToWorldPoint(new Vector3(Screen.width * 0.5f, tbPx, depth));
                    float deltaWorldY = taskbarWorld.y - bottomWorld.y;

                    if (!prevSnapApplied || float.IsNaN(origUnsnappedY))
                    {
                        origUnsnappedY = currAvatar.transform.position.y;
                    }

                    float targetY = origUnsnappedY + deltaWorldY + cfgStandYOffset;

                    // Update FixedPosition if it controls this avatar
                    var fp = currAvatar.GetComponentInParent<FixedPosition>();
                    if (fp != null && GetField(fp, "fixedPosition") is Vector3 fpVec)
                    {
                        fpVec.y = targetY;
                        SetField(fp, "fixedPosition", fpVec);
                    }

                    Vector3 pos = currAvatar.transform.position;
                    pos.y = targetY;
                    currAvatar.transform.position = pos;
                    if (avatarPosLocked)
                        lockedAvatarPos.y = targetY;

                    snapAppliedDeltaY = deltaWorldY + cfgStandYOffset;
                    prevSnapApplied = true;
                }
            }
            else if (prevSnapApplied)
            {
                // Restore cleanly when toggled off
                if (!cfgSnapToTaskbarTop && !float.IsNaN(origUnsnappedY))
                {
                    var fp = currAvatar.GetComponentInParent<FixedPosition>();
                    if (fp != null && GetField(fp, "fixedPosition") is Vector3 fpVec)
                    {
                        fpVec.y = origUnsnappedY;
                        SetField(fp, "fixedPosition", fpVec);
                    }
                    Vector3 pos = currAvatar.transform.position;
                    pos.y = origUnsnappedY;
                    currAvatar.transform.position = pos;
                    if (avatarPosLocked)
                        lockedAvatarPos.y = origUnsnappedY;
                }
                prevSnapApplied = false;
                snapAppliedDeltaY = 0f;
                origUnsnappedY = float.NaN;
            }

            // Step #COMPASS humanoid pose player (and smooth anatomical crossfades) for main avatar & tandem Okarun
            if ((mainCompassRunner.Active || mainCompassRunner.IsCrossfading) && anim != null)
            {
                bool wasActive = mainCompassRunner.Active;
                bool stillPlaying = mainCompassRunner.StepAndApply(anim, Time.deltaTime, avatarFrozen);
                if (wasActive && !stillPlaying && !keepTandemVisible && tandemInstance != null)
                    DespawnTandem();
            }
            if (anim != null) mainCompassRunner.RecordPose(anim);
            if (tandemCompassRunner.Active && tandemInstance != null && tandemInstance.Root != null)
            {
                var oAnim = tandemInstance.Root.GetComponentInChildren<Animator>();
                if (oAnim != null)
                    tandemCompassRunner.StepAndApply(oAnim, Time.deltaTime, avatarFrozen);
            }

            // Clip bottom strip below taskbar top edge when sitting (so body tucks cleanly behind taskbar)
            EnsureFlatOpacityEffect();
            bool isSittingNow = !string.IsNullOrEmpty(activeSitClipKey);
            bool clipThisPose = movementKind != "cat" && isSittingNow && GetSavedSitClip(activeSitClipKey);
            if (flatOpacityEffect != null)
            {
                float edgePx = clipThisPose ? GetCurrentMonitorTaskbarPixels() : 0f;
                flatOpacityEffect.ClipBottomPx = clipThisPose && curOnAppWin ? GetSeatWindowTopPx(edgePx) : edgePx;
            }

            // Disable MateEngineX's built-in Occluder quads while sitting so our own precision 3D depth-mask quad controls the slice cleanly.
            occluderScanTimer -= Time.deltaTime;
            if (occluderScanTimer <= 0f)
            {
                occluderScanTimer = 1.0f;
                cachedOccluderRenderers.Clear();
                foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (r == null || (taskbarDepthQuad != null && r.gameObject == taskbarDepthQuad)) continue;
                    string rn = r.gameObject.name;
                    string pn = r.transform.parent != null ? r.transform.parent.name : "";
                    if (rn.IndexOf("Occluder", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        pn.IndexOf("Occluder", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        cachedOccluderRenderers.Add(r);
                    }
                }
            }
            // Always keep MateEngineX's built-in Occluder quads disabled so they never Z-slice the avatar
            // when standing, dancing, or playing #COMPASS anims (our own taskbarDepthQuad handles sitting cleanly).
            for (int i = 0; i < cachedOccluderRenderers.Count; i++)
            {
                var r = cachedOccluderRenderers[i];
                if (r != null && r.enabled) r.enabled = false;
            }

            // Custom precision 3D Depth-Mask Quad (works on BOTH Taskbar AND App Windows!):
            // Writes ONLY to the Z-buffer (Blend Zero One, ZWrite On, queue 1990) across [0..surfaceTopPx].
            // Anything in front of quadZ (knees, shins, shoes, hands) renders OVER the taskbar/window;
            // anything behind quadZ (back skirt, hips, back hair) is hidden BEHIND it!
            bool showDepthQuad = (movementKind != "cat" || _catSitVariant == 2) && isSittingNow && !fallAnimRunning && !mainCompassRunner.Active && !clipThisPose && cfgEnable3DTaskbarDepth && Camera.main != null;
            if (showDepthQuad)
            {
                if (taskbarDepthQuad == null)
                {
                    Shader sh = Shader.Find("Hidden/Internal-Colored");
                    if (sh != null)
                    {
                        taskbarDepthMat = new Material(sh);
                        taskbarDepthMat.hideFlags = HideFlags.HideAndDontSave;
                        taskbarDepthMat.SetInt("_SrcBlend", 0); // BlendMode.Zero
                        taskbarDepthMat.SetInt("_DstBlend", 1); // BlendMode.One
                        taskbarDepthMat.SetInt("_Cull", 0);     // CullMode.Off
                        taskbarDepthMat.SetInt("_ZWrite", 1);
                        taskbarDepthMat.SetInt("_ZTest", 4);    // CompareFunction.LessEqual
                        taskbarDepthMat.renderQueue = 1990;

                        taskbarDepthQuad = new GameObject("DandadanTaskbarDepthQuad");
                        var mf = taskbarDepthQuad.AddComponent<MeshFilter>();
                        var qm = new Mesh { name = "TaskbarDepthQuadMesh" };
                        qm.vertices = new[] {
                            new Vector3(-0.5f, -0.5f, 0f),
                            new Vector3( 0.5f, -0.5f, 0f),
                            new Vector3( 0.5f,  0.5f, 0f),
                            new Vector3(-0.5f,  0.5f, 0f),
                        };
                        qm.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                        qm.RecalculateBounds();
                        mf.sharedMesh = qm;
                        var mr = taskbarDepthQuad.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = taskbarDepthMat;
                        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        mr.receiveShadows = false;
                        DontDestroyOnLoad(taskbarDepthQuad);
                    }
                }
                if (taskbarDepthQuad != null)
                {
                    if (!taskbarDepthQuad.activeSelf) taskbarDepthQuad.SetActive(true);
                    var cam = Camera.main;
                    float tbPx = Mathf.Max(1f, GetCurrentMonitorTaskbarPixels());
                    // When sitting on an app window, align the 3D depth-mask top edge to that app window's top border!
                    if (curOnAppWin) tbPx = GetSeatWindowTopPx(tbPx);
                    float depthZ = GetSavedSitBone(cfgPerSitDepthZ, activeSitClipKey);
                    // Anchor plane depth at the avatar's center distance from camera + user Depth Z slider
                    float baseDist = Vector3.Dot(currAvatar.transform.position - cam.transform.position, cam.transform.forward);
                    float catAutoYaw = 0f;
                    if (movementKind == "cat")
                    {
                        var cAnim = currAvatar.GetComponentInChildren<Animator>();
                        if (cAnim != null && cAnim.isHuman)
                        {
                            var cHips = cAnim.GetBoneTransform(HumanBodyBones.Hips);
                            var cLF = cAnim.GetBoneTransform(HumanBodyBones.LeftFoot);
                            var cRF = cAnim.GetBoneTransform(HumanBodyBones.RightFoot);
                            if (cHips != null && cLF != null && cRF != null)
                            {
                                float hipsDist = Vector3.Dot(cHips.position - cam.transform.position, cam.transform.forward);
                                float lfDist = Vector3.Dot(cLF.position - cam.transform.position, cam.transform.forward);
                                float rfDist = Vector3.Dot(cRF.position - cam.transform.position, cam.transform.forward);
                                float feetDist = 0.5f * (lfDist + rfDist);
                                // Angle the depth plane parallel to both feet so the farther (left) foot stays in front while her butt masks cleanly behind
                                Vector3 footDelta = cLF.position - cRF.position;
                                float fdx = Vector3.Dot(footDelta, cam.transform.right);
                                float fdz = Vector3.Dot(footDelta, cam.transform.forward);
                                if (Mathf.Abs(fdx) > 0.001f)
                                    catAutoYaw = -Mathf.Atan2(fdz, fdx) * 57.29578f;
                                baseDist = Mathf.Lerp(feetDist, hipsDist, 0.40f);
                            }
                        }
                    }
                    float planeDist = Mathf.Max(cam.nearClipPlane + 0.05f, baseDist + depthZ);

                    Vector3 bl = cam.ScreenToWorldPoint(new Vector3(0f, 0f, planeDist));
                    Vector3 tr = cam.ScreenToWorldPoint(new Vector3(Screen.width, tbPx, planeDist));
                    Vector3 br = cam.ScreenToWorldPoint(new Vector3(Screen.width, 0f, planeDist));
                    Vector3 tl = cam.ScreenToWorldPoint(new Vector3(0f, tbPx, planeDist));

                    Vector3 center = 0.25f * (bl + tr + br + tl);
                    float widthW = Vector3.Distance(bl, br) * 1.25f;
                    float heightW = Vector3.Distance(bl, tl);
                    float depthYaw = GetSavedSitBone(cfgPerSitDepthYaw, activeSitClipKey) + catAutoYaw;

                    if (Mathf.Abs(depthYaw) > 0.1f)
                    {
                        Vector3 avScreen = cam.WorldToScreenPoint(currAvatar.transform.position);
                        Vector3 avPivot = cam.ScreenToWorldPoint(new Vector3(avScreen.x, tbPx * 0.5f, planeDist));
                        taskbarDepthQuad.transform.position = avPivot;
                        taskbarDepthQuad.transform.rotation = Quaternion.AngleAxis(depthYaw, cam.transform.up) * cam.transform.rotation;
                    }
                    else
                    {
                        taskbarDepthQuad.transform.position = center;
                        taskbarDepthQuad.transform.rotation = cam.transform.rotation;
                    }
                    taskbarDepthQuad.transform.localScale = new Vector3(widthW, heightW, 1f);
                }
            }
            else if (taskbarDepthQuad != null && taskbarDepthQuad.activeSelf)
            {
                taskbarDepthQuad.SetActive(false);
            }

            // Crisp blink hold cap so MateEngineX doesn't hold eyes shut too long.
            // Start timing as soon as the blink overlay becomes visible (>= 0.45) and keep suppressing
            // across the entire ramp-down (>= 0.10) until MateEngine's own auto-blink resets below 0.10.
            if (!avatarFrozen && movementKind != "cat")
            {
                try
                {
                    var proxy = currAvatar.GetComponentInChildren<VRM.VRMBlendShapeProxy>();
                    if (proxy != null)
                    {
                        var bk = VRM.BlendShapeKey.CreateFromPreset(VRM.BlendShapePreset.Blink);
                        float curBlink = proxy.GetValue(bk);
                        float maxHold = cfgBlinkMaxHold;
                        if (curBlink < 0.10f)
                        {
                            blinkHoldTimer = 0f;
                            blinkSuppressUntilReset = false;
                        }
                        else
                        {
                            if (!blinkSuppressUntilReset && curBlink >= 0.45f)
                            {
                                blinkHoldTimer += Time.deltaTime;
                                if (blinkHoldTimer >= maxHold)
                                    blinkSuppressUntilReset = true;
                            }
                            if (blinkSuppressUntilReset)
                            {
                                proxy.ImmediatelySetValue(bk, 0f);
                                proxy.ImmediatelySetValue(VRM.BlendShapeKey.CreateFromPreset(VRM.BlendShapePreset.Blink_L), 0f);
                                proxy.ImmediatelySetValue(VRM.BlendShapeKey.CreateFromPreset(VRM.BlendShapePreset.Blink_R), 0f);
                            }
                        }
                    }
                }
                catch { }
            }

            // Per-pose sitting bone tilt adjustments (Spine, LeftUpperLeg, RightUpperLeg)
            if (!string.IsNullOrEmpty(activeSitClipKey) && anim != null && Camera.main != null)
            {
                try
                {
                    Vector3 axis = Camera.main.transform.forward;
                    float spDeg = GetSavedSitBone(cfgPerSitSpine, activeSitClipKey);
                    float llDeg = GetSavedSitBone(cfgPerSitLLeg, activeSitClipKey);
                    // On BETA_PET_WINDOW_LAY, relax the top (left) leg slightly downward toward the taskbar by default
                    if (Mathf.Abs(llDeg) < 0.01f &&
                        activeSitClipKey.IndexOf("WINDOW_LAY", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        llDeg = 7.5f;
                    }
                    float rlDeg = GetSavedSitBone(cfgPerSitRLeg, activeSitClipKey);
                    if (Mathf.Abs(spDeg) > 0.01f)
                    {
                        var b = anim.GetBoneTransform(HumanBodyBones.Spine);
                        if (b != null) b.rotation = Quaternion.AngleAxis(spDeg, axis) * b.rotation;
                    }
                    if (Mathf.Abs(llDeg) > 0.01f)
                    {
                        var b = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                        if (b != null) b.rotation = Quaternion.AngleAxis(llDeg, axis) * b.rotation;
                    }
                    if (Mathf.Abs(rlDeg) > 0.01f)
                    {
                        var b = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                        if (b != null) b.rotation = Quaternion.AngleAxis(rlDeg, axis) * b.rotation;
                    }
                    float laDeg = GetSavedSitBone(cfgPerSitLArm, activeSitClipKey);
                    float raDeg = GetSavedSitBone(cfgPerSitRArm, activeSitClipKey);
                    if (Mathf.Abs(laDeg) > 0.01f)
                    {
                        var b = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                        if (b != null) b.rotation = Quaternion.AngleAxis(laDeg, axis) * b.rotation;
                    }
                    if (Mathf.Abs(raDeg) > 0.01f)
                    {
                        var b = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
                        if (b != null) b.rotation = Quaternion.AngleAxis(raDeg, axis) * b.rotation;
                    }
                    // Never latch the standing shins on the first frame of a
                    // transition. The plain male sit has near-horizontal thighs.
                    bool lockSeatedKnees = IsPlainSit(activeSitClipKey) &&
                        (movementKind == "okarun" || movementKind == "turbo");
                    // Per-pose motion locks (stop unnatural head bobbing or foot kicking/twisting on specific sit poses)
                    if (cfgPerSitLockHead.TryGetValue(activeSitClipKey, out bool lockH) && lockH)
                    {
                        var nk = anim.GetBoneTransform(HumanBodyBones.Neck);
                        var hd = anim.GetBoneTransform(HumanBodyBones.Head);
                        if (nk != null) nk.localRotation = Quaternion.identity;
                        if (hd != null) hd.localRotation = Quaternion.identity;
                    }
                    if (cfgPerSitLockLFoot.TryGetValue(activeSitClipKey, out bool lockLF) && lockLF)
                    {
                        var ll = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                        var lf = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                        var lt = anim.GetBoneTransform(HumanBodyBones.LeftToes);
                        if (!string.Equals(lockedLFootPoseKey, activeSitClipKey, StringComparison.OrdinalIgnoreCase) && !anim.IsInTransition(0))
                        {
                            lockedLFootPoseKey = activeSitClipKey;
                            if (ll != null)
                            {
                                // Keep only clean knee-bend pitch (strip sideways shin twist that rotates the foot 90 deg)
                                // PET_SIT_06 was tuned with this bend; the live value depends on when the lock catches it (12 to 49 deg)
                                float bendX = lockSeatedKnees ? 85f : activeSitClipKey == "PET_SIT_06" ? 48.9f : ll.localRotation.eulerAngles.x;
                                lockedLLowerLegRot = Quaternion.Euler(bendX, 0f, 0f);
                            }
                        }
                        if (ll != null && string.Equals(lockedLFootPoseKey, activeSitClipKey, StringComparison.OrdinalIgnoreCase))
                            ll.localRotation = lockedLLowerLegRot;
                        if (lf != null) lf.localRotation = Quaternion.identity;
                        if (lt != null) lt.localRotation = Quaternion.identity;
                    }
                    else if (!string.IsNullOrEmpty(lockedLFootPoseKey))
                    {
                        lockedLFootPoseKey = "";
                    }
                    if (cfgPerSitLockRFoot.TryGetValue(activeSitClipKey, out bool lockRF) && lockRF)
                    {
                        var rl = anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
                        var rf = anim.GetBoneTransform(HumanBodyBones.RightFoot);
                        var rt = anim.GetBoneTransform(HumanBodyBones.RightToes);
                        if (!string.Equals(lockedRFootPoseKey, activeSitClipKey, StringComparison.OrdinalIgnoreCase) && !anim.IsInTransition(0))
                        {
                            lockedRFootPoseKey = activeSitClipKey;
                            if (rl != null)
                            {
                                // Keep only clean knee-bend pitch (strip sideways shin twist that rotates the foot 90 deg)
                                float bendX = lockSeatedKnees ? 85f : rl.localRotation.eulerAngles.x;
                                lockedRLowerLegRot = Quaternion.Euler(bendX, 0f, 0f);
                            }
                        }
                        if (rl != null && string.Equals(lockedRFootPoseKey, activeSitClipKey, StringComparison.OrdinalIgnoreCase))
                            rl.localRotation = lockedRLowerLegRot;
                        if (rf != null) rf.localRotation = Quaternion.identity;
                        if (rt != null) rt.localRotation = Quaternion.identity;
                    }
                    else if (!string.IsNullOrEmpty(lockedRFootPoseKey))
                    {
                        lockedRFootPoseKey = "";
                    }
                }
                catch { }
            }
            else
            {
                if (!string.IsNullOrEmpty(lockedLFootPoseKey)) lockedLFootPoseKey = "";
                if (!string.IsNullOrEmpty(lockedRFootPoseKey)) lockedRFootPoseKey = "";
            }

            // Keep Turbo Okarun's oversized #COMPASS hands scaled down 15% (0.85x) across all 3 Turbo outfits
            if (anim != null && anim.isHuman)
            {
                Vector3 handScale = (movementKind == "turbo") ? new Vector3(0.85f, 0.85f, 0.85f) : Vector3.one;
                var lhBone = anim.GetBoneTransform(HumanBodyBones.LeftHand);
                var rhBone = anim.GetBoneTransform(HumanBodyBones.RightHand);
                if (lhBone != null && (lhBone.localScale - handScale).sqrMagnitude > 1e-5f) lhBone.localScale = handScale;
                if (rhBone != null && (rhBone.localScale - handScale).sqrMagnitude > 1e-5f) rhBone.localScale = handScale;
            }

            // Male arm & posture polish (runs AFTER sit bone overrides & activeSitClipKey detection):
            // 1. Signature brooding hunched posture for Turbo Okarun standing idle.
            // 2. In sit1, rest hands on knees / lean-back / arms-crossed.
            // 3. In standing clasped-hand idle, spread arms slightly so left hand rests cleanly over right hand.
            bool walking = InWalk(anim);
            if (walking)
            {
                footPlantedL = footPlantedR = false;
                footPlantWeightL = footPlantWeightR = footStanceAge = footIkEase = 0f;
                hipFix = Vector3.zero;
                ikDbgValid = false;
                _turboHunchBlend = _maleSitHandsBlend = 0f;
                _wasInMaleSit1 = false;
            }
            else
            {
                ApplyTurboOkarunHunch(currAvatar, anim);
                ApplyMaleSitHandsOnKnees(currAvatar, anim);
            }
            ApplyTurboGrannyBackpackGravity(currAvatar);
            if (!walking && _maleSitHandsBlend <= 0.01f)
                SeparateClaspedHands(currAvatar, anim);

            // Live on-screen guardrail (STANDING ONLY, every 0.25s when not dragging/sitting):
            // While sitting, AvatarWindowHandler.FollowSnapped() owns the window Y cleanly with zero tug-of-war!
            bool guardDragging = false;
            bool guardSitting = !string.IsNullOrEmpty(activeSitClipKey);
            var whGuard = FindFirstObjectByType<AvatarWindowHandler>();
            if (whGuard != null)
            {
                if (GetField(whGuard, "wasDragging") is bool gwd && gwd) guardDragging = true;
                if (GetField(whGuard, "wasSitting") is bool gws && gws) guardSitting = true;
                if (GetField(whGuard, "snappedHWND") is IntPtr gsh && gsh != IntPtr.Zero) guardSitting = true;
            }
            if (startupRevealed && !fallAnimRunning && !avatarHidden && !hiddenByFullscreen && !guardDragging && !guardSitting)
            {
                liveFloorGuardTimer += Time.deltaTime;
                if (liveFloorGuardTimer >= 0.25f)
                {
                    liveFloorGuardTimer = 0f;
                    IntPtr gHwnd = GetUnityHwnd();
                    var gCam = Camera.main;
                    if (gHwnd != IntPtr.Zero && gCam != null && GetWindowRect(gHwnd, out RECT gwr) && GetCurrentMonitorInfoEx(out RECT gMon, out RECT gWork, out int _))
                    {
                        int gWinW = Mathf.Max(1, gwr.Right - gwr.Left);
                        int gWinH = Mathf.Max(1, gwr.Bottom - gwr.Top);
                        int desiredY = gwr.Top;

                        // Check if head is clipped above the top edge of the Unity window
                        if (anim != null && anim.isHuman)
                        {
                            var hd = anim.GetBoneTransform(HumanBodyBones.Head);
                            if (hd != null)
                            {
                                Vector3 hsp = gCam.WorldToScreenPoint(hd.position + Vector3.up * (0.22f * Mathf.Max(0.2f, currAvatar.transform.lossyScale.y)));
                                if (hsp.z > 0.01f && hsp.y > gCam.pixelHeight - 8f && desiredY > gWork.Top)
                                {
                                    float overPx = (hsp.y - (gCam.pixelHeight - 16f)) * ((float)gWinH / Mathf.Max(1, gCam.pixelHeight));
                                    desiredY = Mathf.Max(gWork.Top, Mathf.RoundToInt(desiredY - overPx));
                                }
                            }
                        }

                        // Standing only: keep feet from dropping significantly below the taskbar floor
                        float maxWinY = ComputeStandingMaxWinY(gWinH, gWork.Bottom);
                        if (!float.IsNaN(maxWinY) && desiredY > maxWinY + 40f)
                            desiredY = Mathf.RoundToInt(maxWinY);

                        if (Mathf.Abs(desiredY - gwr.Top) > 12)
                            MoveWindow(gHwnd, gwr.Left, desiredY, gWinW, gWinH, true);
                    }
                }
            }

            // Apply voice-correlated mouth & eye expressions AFTER VRMBlendShapeProxy.LateUpdate()
            // so VRM's MaterialValueBinding doesn't reset _MainTex_ST back to (1,1,0,0) before rendering!
            UpdateVoiceExpressions(currAvatar);

            UpdateTurboGrannyBackpackBlink(currAvatar);
            FixRadialMenuClampAndRotation();

            // Continuously enforce user Min/Max Scale limits so animation changes or MateEngineX reloads never bypass them
            EnforceAvatarScaleLimits();

            // Periodically enforce Disable Groin-Cover Hover Reaction (handles avatar swaps & MateEngineX re-inits)
            if (cfgDisableGroinCover)
            {
                groinCoverCheckTimer += Time.deltaTime;
                if (groinCoverCheckTimer >= 0.5f)
                {
                    groinCoverCheckTimer = 0f;
                    ApplyGroinCoverSetting(anim);
                }
            }

            // Manual Foot pitch adjustment (runs BEFORE Auto Foot Floor IK so FootPitch never tips planted soles into the taskbar!)
            if (!walking && Mathf.Abs(cfgFootPitch) > 0.01f && anim != null && !sittingOrDrag && !cfgAutoFootFloorIK)
            {
                try
                {
                    Transform lf = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                    Transform rf = anim.GetBoneTransform(HumanBodyBones.RightFoot);
                    Quaternion delta = Quaternion.AngleAxis(cfgFootPitch, currAvatar.transform.right);
                    if (lf != null) lf.rotation = delta * lf.rotation;
                    if (rf != null) rf.rotation = delta * rf.rotation;
                }
                catch { }
            }
            // Auto Foot Floor IK (analytical 2-bone planted-foot leg IK + taskbar-aligned floor + sole leveling)
            if (fallAnimRunning) footIkEase = 0f;
            bool legFixOn = !walking && !IsPlainSit(activeSitClipKey) && cfgAutoFootFloorIK && anim != null && anim.isHuman && movementKind != "cat";
            if (legFixOn) BeginLegFix(currAvatar, anim); else legFix = null;
            if (legFixOn && !sittingOrDrag && !fallAnimRunning)
            {
                try
                {
                    // Ease back in after a fall so her whole body doesn't hop a few pixels in one frame
                    if (footIkEase < 1f)
                    {
                        footIkEase = Mathf.Min(1f, footIkEase + Mathf.Min(Time.deltaTime, 0.05f) / 0.5f);
                        var hip = anim.GetBoneTransform(HumanBodyBones.Hips);
                        Vector3 hipPos = hip != null ? hip.localPosition : Vector3.zero;
                        var legs = FootIkBones.Select(b => anim.GetBoneTransform(b)).Where(t => t != null).ToArray();
                        var rots = legs.Select(t => t.localRotation).ToArray();
                        ApplyAutoFootFloorIK(currAvatar, anim);
                        float w = Mathf.SmoothStep(0f, 1f, footIkEase);
                        if (hip != null) hip.localPosition = Vector3.Lerp(hipPos, hip.localPosition, w);
                        for (int i = 0; i < legs.Length; i++) legs[i].localRotation = Quaternion.Slerp(rots[i], legs[i].localRotation, w);
                    }
                    else ApplyAutoFootFloorIK(currAvatar, anim);
                }
                catch (Exception ex)
                {
                    if (!ikErrLoggedOnce)
                    {
                        ikErrLoggedOnce = true;
                        DandadanBootstrap.Log($"ApplyAutoFootFloorIK ERROR: {ex}");
                    }
                }
            }
            if (legFixOn) { KeepLegsApart(currAvatar, sittingOrDrag || fallAnimRunning); EndLegFix(); }

            // Per-model standing arm spread correction (pushes upper arms outward to prevent crossing/clipping into torso)
            if (anim != null && !sittingOrDrag)
            {
                try
                {
                    string mk = GetActiveModelKey();
                    float spread = cfgModelStandArmSpread.TryGetValue(mk, out float sv) ? sv : 0f;
                    if (Mathf.Abs(spread) > 0.01f)
                    {
                        // Rotate upper arms outward around the avatar's own forward axis (positive = arms away from body)
                        Vector3 fwd = currAvatar.transform.forward;
                        Transform la = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                        Transform ra = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
                        if (la != null) la.rotation = Quaternion.AngleAxis(-spread, fwd) * la.rotation;
                        if (ra != null) ra.rotation = Quaternion.AngleAxis(spread, fwd) * ra.rotation;
                    }
                }
                catch { }
            }

            // Per-model Spine/Head/Neck rotation gates + default Head/Body pitch
            if (anim != null)
            {
                try
                {
                    float maxSpineDeg = GetModelSpineMaxRot();
                    if (maxSpineDeg < 89.5f)
                    {
                        Transform sp = anim.GetBoneTransform(HumanBodyBones.Spine);
                        Transform ch = anim.GetBoneTransform(HumanBodyBones.Chest);
                        Transform uch = anim.GetBoneTransform(HumanBodyBones.UpperChest);
                        if (sp != null) sp.localRotation = Quaternion.RotateTowards(Quaternion.identity, sp.localRotation, maxSpineDeg);
                        if (ch != null) ch.localRotation = Quaternion.RotateTowards(Quaternion.identity, ch.localRotation, maxSpineDeg * 0.8f);
                        if (uch != null) uch.localRotation = Quaternion.RotateTowards(Quaternion.identity, uch.localRotation, maxSpineDeg * 0.65f);
                    }
                    float maxHeadDeg = GetModelHeadMaxRot();
                    if (maxHeadDeg < 89.5f)
                    {
                        Transform neck = anim.GetBoneTransform(HumanBodyBones.Neck);
                        Transform head = anim.GetBoneTransform(HumanBodyBones.Head);
                        if (neck != null)
                            neck.localRotation = Quaternion.RotateTowards(Quaternion.identity, neck.localRotation, maxHeadDeg * 0.45f);
                        if (head != null)
                            head.localRotation = Quaternion.RotateTowards(Quaternion.identity, head.localRotation, maxHeadDeg);
                    }
                    float headPitch = GetModelHeadPitch();
                    float headYaw = GetModelHeadYaw();
                    float headRoll = GetModelHeadRoll();
                    if (Mathf.Abs(headPitch) > 0.01f || Mathf.Abs(headYaw) > 0.01f || Mathf.Abs(headRoll) > 0.01f)
                    {
                        Transform head = anim.GetBoneTransform(HumanBodyBones.Head);
                        if (head != null)
                        {
                            Quaternion delta = Quaternion.identity;
                            if (Mathf.Abs(headYaw) > 0.01f)
                                delta = Quaternion.AngleAxis(headYaw, currAvatar.transform.up) * delta;
                            if (Mathf.Abs(headPitch) > 0.01f)
                                delta = Quaternion.AngleAxis(headPitch, currAvatar.transform.right) * delta;
                            if (Mathf.Abs(headRoll) > 0.01f)
                                delta = Quaternion.AngleAxis(headRoll, currAvatar.transform.forward) * delta;
                            head.rotation = delta * head.rotation;
                        }
                    }
                    float bodyPitch = GetModelBodyPitch();
                    if (Mathf.Abs(bodyPitch) > 0.01f)
                    {
                        Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips);
                        if (hips != null)
                            hips.rotation = Quaternion.AngleAxis(bodyPitch, currAvatar.transform.right) * hips.rotation;
                    }
                }
                catch { }
            }
            UpdateCrossedIdle(anim, !walking && !sittingOrDrag && string.IsNullOrEmpty(activeSitClipKey));
            GuardCatLimbs(currAvatar, anim, walking);
            UpdateCatAmbientExpressions(currAvatar);
            KeepFaceOnDrawnRows(currAvatar);
            // Both coats and skirts need the final, corrected thigh positions.
            UpdateCoatLapDrape(currAvatar, anim);
            UpdatePsychicBigHands(currAvatar); // last: the giant hands grow out of her final arm pose
        }

        private void OnGUI()
        {
            if (opaqueBgTex == null)
            {
                opaqueBgTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                opaqueBgTex.SetPixel(0, 0, new Color(0.10f, 0.11f, 0.14f, 1.0f));
                opaqueBgTex.Apply();
            }
            if (headerBgTex == null)
            {
                headerBgTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                headerBgTex.SetPixel(0, 0, new Color(0.06f, 0.09f, 0.14f, 1.0f));
                headerBgTex.Apply();
            }
            if (borderStrokeTex == null)
            {
                borderStrokeTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                borderStrokeTex.SetPixel(0, 0, new Color(0.95f, 0.97f, 1.0f, 0.92f));
                borderStrokeTex.Apply();
            }
            if (dividerTex == null)
            {
                dividerTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                dividerTex.SetPixel(0, 0, new Color(0.60f, 0.72f, 0.88f, 0.38f));
                dividerTex.Apply();
            }

            if (!startupRevealed) // load the bubble's lettering now, or the first line spoken freezes for .2 s
                GUI.skin.label.CalcMinMaxWidth(new GUIContent($"<size={Mathf.Clamp(Mathf.RoundToInt(cfgBubbleFontSize), 10, 36)}><b>Ow! 痛い</b></size>"), out float _, out float _);
            DrawSpeechBubble();
            DrawIKDebugOverlay();
            DrawStandDetectPulse();
            DrawPassthroughIndicator();

            if (!showWindow) return;
            windowRect.width = 500f;
            windowRect.height = Mathf.Min(680f, Mathf.Max(340f, Screen.height - 20f));
            // Sync menu counter-shift right in OnGUI so there is zero 1-frame lag when Unity OS window moves,
            // AND clamp against physical monitor bounds so the grabbable header NEVER goes off-screen!
            float minMenuX = 2f;
            float minMenuY = 2f;
            float maxMenuX = Mathf.Max(2f, Screen.width - windowRect.width - 2f);
            float maxMenuY = Mathf.Max(2f, Screen.height - windowRect.height - 2f);
            IntPtr guiHwnd = GetUnityHwnd();
            if (guiHwnd != IntPtr.Zero && GetWindowRect(guiHwnd, out RECT guiWr))
            {
                float dpiX = (float)Screen.width / Mathf.Max(1, guiWr.Right - guiWr.Left);
                float dpiY = (float)Screen.height / Mathf.Max(1, guiWr.Bottom - guiWr.Top);
                if (hasPrevWinPos && (guiWr.Left != prevWinLeft || guiWr.Top != prevWinTop))
                {
                    windowRect.x -= (guiWr.Left - prevWinLeft) * dpiX;
                    windowRect.y -= (guiWr.Top - prevWinTop) * dpiY;
                }
                prevWinLeft = guiWr.Left;
                prevWinTop = guiWr.Top;
                hasPrevWinPos = true;
                if (GetCurrentMonitorInfoEx(out RECT monR, out RECT workR, out _))
                {
                    float visLeft = Mathf.Max(2f, (workR.Left - guiWr.Left) * dpiX + 6f);
                    float visRight = Mathf.Min(Screen.width - 2f, (workR.Right - guiWr.Left) * dpiX - 6f);
                    float visTop = Mathf.Max(2f, (workR.Top - guiWr.Top) * dpiY + 6f);
                    float visBot = Mathf.Min(Screen.height - 2f, (workR.Bottom - guiWr.Top) * dpiY - 6f);
                    float availH = Mathf.Max(260f, visBot - visTop);
                    windowRect.height = Mathf.Min(680f, availH);
                    minMenuX = visLeft;
                    maxMenuX = Mathf.Max(visLeft, visRight - windowRect.width);
                    minMenuY = visTop;
                    maxMenuY = Mathf.Max(visTop, visBot - windowRect.height);
                }
            }
            windowRect.x = Mathf.Clamp(windowRect.x, minMenuX, Mathf.Max(minMenuX, maxMenuX));
            windowRect.y = Mathf.Clamp(windowRect.y, minMenuY, Mathf.Max(minMenuY, maxMenuY));
            windowRect.x = Mathf.Round(Mathf.Clamp(windowRect.x, minMenuX, Mathf.Max(minMenuX, maxMenuX)));
            windowRect.y = Mathf.Round(Mathf.Clamp(windowRect.y, minMenuY, Mathf.Max(minMenuY, maxMenuY)));
            GUI.DrawTexture(new Rect(windowRect.x - 2f, windowRect.y - 2f, windowRect.width + 4f, windowRect.height + 4f), borderStrokeTex);
            GUI.DrawTexture(windowRect, opaqueBgTex);
            GUI.DrawTexture(new Rect(windowRect.x, windowRect.y, windowRect.width, 36f), headerBgTex);
            windowRect = GUI.Window(88421, windowRect, DrawWindow, "");
            windowRect.x = Mathf.Round(Mathf.Clamp(windowRect.x, minMenuX, Mathf.Max(minMenuX, maxMenuX)));
            windowRect.y = Mathf.Round(Mathf.Clamp(windowRect.y, minMenuY, Mathf.Max(minMenuY, maxMenuY)));
        }

        private Texture2D GetOrCreateSpeechBubbleTex()
        {
            if (speechBubbleTex != null) return speechBubbleTex;
            int w = 256, h = 96;
            speechBubbleTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            speechBubbleTex.wrapMode = TextureWrapMode.Clamp;

            float pad = 16f;        // outer glow margin in pixels
            float radius = 16f;     // rounded corner radius
            float halfW = w * 0.5f - pad - radius;
            float halfH = h * 0.5f - pad - radius;

            for (int y = 0; y < h; y++)
            {
                float py = Mathf.Abs(y - (h - 1) * 0.5f) - halfH;
                for (int x = 0; x < w; x++)
                {
                    float px = Mathf.Abs(x - (w - 1) * 0.5f) - halfW;
                    float qx = Mathf.Max(px, 0f);
                    float qy = Mathf.Max(py, 0f);
                    // Signed distance to rounded rectangle (negative = inside, 0 = border, positive = outside)
                    float dist = Mathf.Sqrt(qx * qx + qy * qy) + Mathf.Min(Mathf.Max(px, py), 0f) - radius;

                    Color col;
                    if (dist <= -1.2f)
                    {
                        // Sleek dark slate interior
                        col = new Color(0.08f, 0.10f, 0.14f, 0.94f);
                    }
                    else if (dist <= 0.8f)
                    {
                        // Soft crisp white rounded border
                        float t = Mathf.Clamp01((dist + 1.2f) / 2.0f);
                        col = Color.Lerp(new Color(0.08f, 0.10f, 0.14f, 0.94f), new Color(1f, 1f, 1f, 0.85f), t);
                    }
                    else
                    {
                        // Smooth soft white outer glow fading to 0 at edges
                        float g = Mathf.Exp(-Mathf.Pow((dist - 0.8f) / 6.5f, 1.8f)) * 0.55f;
                        // Fade to 0 cleanly near texture edge
                        float edgeFade = Mathf.Clamp01(1f - (dist - 0.8f) / (pad - 1f));
                        col = new Color(1f, 1f, 1f, g * edgeFade);
                    }
                    speechBubbleTex.SetPixel(x, y, col);
                }
            }
            speechBubbleTex.Apply();
            return speechBubbleTex;
        }

        private Texture2D GetOrCreateSpeechBubbleTailTex()
        {
            if (speechBubbleTailTex != null) return speechBubbleTailTex;
            int w = 40, h = 28;
            speechBubbleTailTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            speechBubbleTailTex.wrapMode = TextureWrapMode.Clamp;

            // Downward-pointing triangle (in Unity Texture2D y=0 is BOTTOM tip, y=h-1 is TOP base attached to bubble)
            float cx = (w - 1) * 0.5f;
            float tipY = 7f;        // leave 7px bottom glow room
            float topY = h - 1f;    // flush with bubble bottom
            float halfBase = 11f;   // 22px wide base

            for (int y = 0; y < h; y++)
            {
                float t = Mathf.Clamp01((y - tipY) / Mathf.Max(1f, topY - tipY));
                float halfSpan = halfBase * t;
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Abs(x - cx);
                    float nx = (topY - tipY);
                    float ny = -halfBase;
                    float nlen = Mathf.Sqrt(nx * nx + ny * ny);
                    float sideDist = ((dx - halfSpan) * nx) / nlen;
                    float tipDist = tipY - y;
                    float dist = (y < tipY)
                        ? Mathf.Sqrt(dx * dx + tipDist * tipDist)
                        : sideDist;

                    Color col;
                    if (dist <= -1.2f)
                    {
                        col = new Color(0.08f, 0.10f, 0.14f, 0.94f);
                    }
                    else if (dist <= 0.9f)
                    {
                        float bt = Mathf.Clamp01((dist + 1.2f) / 2.1f);
                        col = Color.Lerp(new Color(0.08f, 0.10f, 0.14f, 0.94f), new Color(1f, 1f, 1f, 0.85f), bt);
                    }
                    else
                    {
                        float g = Mathf.Exp(-Mathf.Pow((dist - 0.9f) / 4.5f, 1.8f)) * 0.50f;
                        float edgeFade = Mathf.Clamp01(1f - (dist - 0.9f) / 7f);
                        col = new Color(1f, 1f, 1f, g * edgeFade);
                    }
                    // Blend top rows cleanly into the bubble's dark interior so there is zero seam
                    if (y >= h - 3 && dx < halfBase - 1.5f)
                        col = new Color(0.08f, 0.10f, 0.14f, 0.94f);
                    speechBubbleTailTex.SetPixel(x, y, col);
                }
            }
            speechBubbleTailTex.Apply();
            return speechBubbleTailTex;
        }

        private void DrawIKDebugOverlay()
        {
            if (!startupRevealed || !cfgShowIKDebugLines || !ikDbgValid || avatarHidden || hiddenByFullscreen) return;
            var cam = Camera.main;
            IntPtr hwnd = GetUnityHwnd();
            if (cam == null || hwnd == IntPtr.Zero) return;
            if (!GetWindowRect(hwnd, out RECT wr) || !GetCurrentMonitorInfoEx(out RECT mon, out RECT work, out int _)) return;

            if (ikDbgWhiteTex == null)
            {
                ikDbgWhiteTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                ikDbgWhiteTex.SetPixel(0, 0, Color.white);
                ikDbgWhiteTex.Apply();
            }

            int winH = Mathf.Max(1, wr.Bottom - wr.Top);
            float tbScreenY = (wr.Bottom - work.Bottom) * ((float)Screen.height / winH);
            float tbGuiY = Screen.height - tbScreenY;

            Vector3 avSp = cam.WorldToScreenPoint(ikDbgAvatarPos);
            Vector3 flSp = cam.WorldToScreenPoint(new Vector3(ikDbgAvatarPos.x, ikDbgFloorWorldY, ikDbgAvatarPos.z));
            Vector3 lSp = cam.WorldToScreenPoint(ikDbgSoleL);
            Vector3 rSp = cam.WorldToScreenPoint(ikDbgSoleR);
            Vector3 laSp = cam.WorldToScreenPoint(ikDbgAnchorWorldL);
            Vector3 raSp = cam.WorldToScreenPoint(ikDbgAnchorWorldR);
            Vector3 meshSp = !float.IsPositiveInfinity(ikDbgMeshMinY)
                ? cam.WorldToScreenPoint(new Vector3(ikDbgAvatarPos.x, ikDbgMeshMinY, ikDbgAvatarPos.z))
                : flSp;

            float cx = avSp.x;
            float lineW = 240f;
            float lx = cx - lineW * 0.5f;

            float flGuiY = Screen.height - flSp.y;
            float lGuiY = Screen.height - lSp.y;
            float rGuiY = Screen.height - rSp.y;
            float meshGuiY = Screen.height - meshSp.y;

            // Closed-loop floor calibration: if FL differs from TB (e.g. camera/GUI viewport offset), correct bias cleanly
            if (Event.current != null && Event.current.type == EventType.Repaint)
            {
                float flErr = flGuiY - tbGuiY; // >0 means FL is below TB
                if (Mathf.Abs(flErr) > 0.5f && Mathf.Abs(flErr) < 60f)
                    ikFloorBiasPx = Mathf.Clamp(ikFloorBiasPx + flErr * 0.5f, -40f, 40f);
                if (!ikDbgLoggedOnce)
                {
                    ikDbgLoggedOnce = true;
                    DandadanBootstrap.Log($"IKDbgDiag: scr={Screen.width}x{Screen.height} camPx={cam.pixelWidth}x{cam.pixelHeight} camPos={cam.transform.position} fov={cam.fieldOfView:F2} wr=({wr.Left},{wr.Top},{wr.Right},{wr.Bottom}) workB={work.Bottom} tbScreenY={tbScreenY:F1} tbGuiY={tbGuiY:F1} flSpY={flSp.y:F1} flGuiY={flGuiY:F1} floorY={ikDbgFloorWorldY:F4} avPos={ikDbgAvatarPos} bias={ikFloorBiasPx:F1}");
                }
            }

            Color prevCol = GUI.color;

            // GREEN line = exact Windows Taskbar top edge (work.Bottom)
            GUI.color = new Color(0.1f, 1f, 0.25f, 0.95f);
            GUI.DrawTexture(new Rect(lx, tbGuiY - 1f, lineW, 2f), ikDbgWhiteTex);

            // CYAN line = IK Floor Plane (floorY)
            GUI.color = new Color(0.1f, 0.9f, 1f, 0.90f);
            GUI.DrawTexture(new Rect(lx + 15f, flGuiY - 1f, lineW - 30f, 2f), ikDbgWhiteTex);

            // MAGENTA line = actual lowest rendered mesh Y (shoe bottom)
            bool meshClips = meshGuiY > tbGuiY + 1.5f;
            GUI.color = meshClips ? new Color(1f, 0.15f, 0.15f, 0.95f) : new Color(1f, 0.25f, 0.95f, 0.85f);
            GUI.DrawTexture(new Rect(lx + 30f, meshGuiY - 1f, lineW - 60f, 2f), ikDbgWhiteTex);

            // Left & Right sole markers (RED if clipping below taskbar, YELLOW if clean)
            GUI.color = (lGuiY > tbGuiY + 1.5f) ? Color.red : Color.yellow;
            GUI.DrawTexture(new Rect(lSp.x - 10f, lGuiY - 1.5f, 20f, 3f), ikDbgWhiteTex);
            GUI.color = (rGuiY > tbGuiY + 1.5f) ? Color.red : Color.yellow;
            GUI.DrawTexture(new Rect(rSp.x - 10f, rGuiY - 1.5f, 20f, 3f), ikDbgWhiteTex);

            // Planted anchor vertical ticks (ORANGE)
            GUI.color = new Color(1f, 0.55f, 0.1f, 0.95f);
            if (footPlantedL) GUI.DrawTexture(new Rect(laSp.x - 1f, tbGuiY - 12f, 2f, 24f), ikDbgWhiteTex);
            if (footPlantedR) GUI.DrawTexture(new Rect(raSp.x - 1f, tbGuiY - 12f, 2f, 24f), ikDbgWhiteTex);

            // Compact diagnostic HUD placed cleanly to the upper-left of her legs (never overlaps shoes or debug lines!)
            GUI.color = new Color(0f, 0f, 0f, 0.82f);
            float hudW = 290f;
            float hudH = 42f;
            float hudX = Mathf.Clamp(cx - hudW - 60f, 8f, Mathf.Max(8f, Screen.width - hudW - 8f));
            float hudY = Mathf.Clamp(tbGuiY - 120f, 8f, Mathf.Max(8f, Screen.height - hudH - 8f));
            Rect hudRect = new Rect(hudX, hudY, hudW, hudH);
            GUI.DrawTexture(hudRect, ikDbgWhiteTex);
            GUI.color = Color.white;
            float meshErr = meshGuiY - tbGuiY; // >0 means clipping below taskbar!
            float lErr = lGuiY - tbGuiY;
            float rErr = rGuiY - tbGuiY;
            string hud = $"<size=11><color=#44FF66>TB</color>={tbGuiY:F0} <color=#33EEFF>FL</color>={flGuiY:F0} <color=#FF55EE>MESH</color>={meshErr:+0.0;-0.0}px f={ikRunFrameCount}\nL={lErr:+0.0;-0.0}px(x={lSp.x:F0},p={(footPlantedL ? 1 : 0)}) R={rErr:+0.0;-0.0}px(x={rSp.x:F0},p={(footPlantedR ? 1 : 0)})</size>";
            GUI.Label(new Rect(hudRect.x + 6f, hudRect.y + 3f, hudRect.width - 10f, hudRect.height - 4f), hud);

            GUI.color = prevCol;
        }

        private void DrawSpeechBubble()
        {
            if (!startupRevealed || !cfgShowSpeechBubble || speechBubbleTimer <= 0f || string.IsNullOrEmpty(activeSpeechText) || avatarHidden || hiddenByFullscreen)
                return;
            var currAvatar = GetCurrentAvatarObject();
            var cam = Camera.main;
            if (currAvatar == null || cam == null) return;

            float avSc = Mathf.Max(0.15f, currAvatar.transform.lossyScale.y);
            Vector3 anchorWorld = currAvatar.transform.position + Vector3.up * (1.50f * avSc);
            var anim = GetCurrentAvatarAnimator();
            if (anim != null)
            {
                var head = anim.GetBoneTransform(HumanBodyBones.Head);
                if (head != null) anchorWorld = head.position + Vector3.up * (0.28f * avSc);
            }
            // Never let the bubble clip through hair, hat, or raised arms: raise anchor to at least the top of the avatar's rendered mesh bounds
            float meshMaxY = float.NegativeInfinity;
            foreach (var smr in currAvatar.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (smr != null && smr.enabled && smr.bounds.size.sqrMagnitude > 0.0001f)
                {
                    smr.updateWhenOffscreen = true; // exact per-frame box: the default loose one swings up when bent over
                    if (smr.bounds.max.y > meshMaxY) meshMaxY = smr.bounds.max.y;
                }
            }
            if (!float.IsNegativeInfinity(meshMaxY) && meshMaxY > anchorWorld.y)
                anchorWorld.y = meshMaxY + 0.03f * avSc;

            Vector3 sp = cam.WorldToScreenPoint(anchorWorld);
            if (sp.z <= 0f) return;

            int fSize = Mathf.Clamp(Mathf.RoundToInt(cfgBubbleFontSize), 10, 36);
            string coreTxt = cfgBubbleBold ? $"<b>{activeSpeechText}</b>" : activeSpeechText;
            string sizedTxt = $"<size={fSize}>{coreTxt}</size>";

            // Measure exact rendered pixel width & height via GUIStyle (pixel-perfect symmetric padding on all 4 sides!)
            var gc = new GUIContent(sizedTxt);
            GUI.skin.label.CalcMinMaxWidth(gc, out float _, out float maxW);
            float innerW = Mathf.Min(Mathf.Ceil(maxW) + 2f, 360f);
            float innerH = Mathf.Ceil(GUI.skin.label.CalcHeight(gc, innerW));

            float padX = 18f;
            float padY = 10f;
            float bw = innerW + padX * 2f;
            float bh = innerH + padY * 2f;

            // Match texture's 16px glow margin (out of 256x96 -> 224x64 interior) exactly so interior aligns 1:1 with (bx, by, bw, bh)
            float glowPadX = bw * (16f / 224f);
            float glowPadY = bh * (16f / 64f);
            float tailW = 28f;
            float tailH = 19f;
            float bx = Mathf.Clamp(sp.x - bw * 0.5f, glowPadX + 4f, Mathf.Max(glowPadX + 4f, Screen.width - bw - glowPadX - 4f));
            // Keep bubble + pointer tail strictly above the avatar's head/mesh top (no clipping through the avatar!)
            float avatarTopGuiY = Screen.height - sp.y;
            float maxNonClipBy = avatarTopGuiY - bh - tailH - 4f;
            float desiredBy = avatarTopGuiY - bh - tailH - 6f - Mathf.Max(0f, cfgBubbleYOffset);
            float minBy = glowPadY + 4f;
            float by = Mathf.Clamp(Mathf.Min(desiredBy, maxNonClipBy), minBy, Mathf.Max(minBy, Screen.height - bh - tailH - glowPadY - 4f));

            Rect glowRect = new Rect(bx - glowPadX, by - glowPadY, bw + glowPadX * 2f, bh + glowPadY * 2f);
            GUI.DrawTexture(glowRect, GetOrCreateSpeechBubbleTex());

            // Attached downward triangle pointer aimed directly at the avatar's head
            float tailCenterX = Mathf.Clamp(sp.x, bx + 22f, bx + bw - 22f);
            Rect tailRect = new Rect(tailCenterX - tailW * 0.5f, by + bh - 1f, tailW, tailH);
            GUI.DrawTexture(tailRect, GetOrCreateSpeechBubbleTailTex());

            Rect textRect = new Rect(bx + padX + 2f, by + padY, innerW + 4f, innerH + 6f);

            // Soft multi-tap text shadow with Falloff + Intensity via Rich Text (zero stripped GUIStyle setters!)
            float sInt = Mathf.Clamp01(cfgBubbleShadowIntensity);
            float sFall = Mathf.Clamp(cfgBubbleShadowFalloff, 0f, 6f);
            if (sInt > 0.01f && sFall > 0.05f)
            {
                string outerHex = Mathf.Clamp(Mathf.RoundToInt(sInt * 0.38f * 255f), 0, 255).ToString("X2");
                string innerHex = Mathf.Clamp(Mathf.RoundToInt(sInt * 0.80f * 255f), 0, 255).ToString("X2");
                string outerTxt = $"<color=#000000{outerHex}>{sizedTxt}</color>";
                string innerTxt = $"<color=#000000{innerHex}>{sizedTxt}</color>";

                GUI.Label(new Rect(textRect.x + sFall, textRect.y + sFall, textRect.width, textRect.height), outerTxt);
                GUI.Label(new Rect(textRect.x - sFall * 0.5f, textRect.y + sFall, textRect.width, textRect.height), outerTxt);
                GUI.Label(new Rect(textRect.x + sFall, textRect.y - sFall * 0.5f, textRect.width, textRect.height), outerTxt);
                GUI.Label(new Rect(textRect.x + sFall * 0.5f, textRect.y + sFall * 0.5f, textRect.width, textRect.height), innerTxt);
            }

            GUI.Label(textRect, $"<color=#FFFFFFFF>{sizedTxt}</color>");
        }

        private static void DrawSectionHeader(string title, string hexColor)
        {
            GUILayout.Label($"<color={hexColor}><b>  {title}</b></color>");
        }

        private void DrawStandDetectPulse()
        {
            if (!cfgShowStandPulse || standPulseTimer <= 0.001f || !startupRevealed || avatarHidden || hiddenByFullscreen) return;
            var cam = Camera.main;
            var av = GetCurrentAvatarObject();
            if (cam == null || av == null) return;

            if (standPulseTex == null)
            {
                standPulseTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                standPulseTex.SetPixel(0, 0, Color.white);
                standPulseTex.Apply();
            }

            float p = 1f - Mathf.Clamp01(standPulseTimer / StandPulseDuration); // 0 -> 1 over 1.10s
            float fadeIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(p / 0.08f));
            // Hold full 100% opacity until p=0.58 (~0.55s hold), then fade smoothly to 0
            float fadeOut = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((p - 0.58f) / 0.42f));
            float alpha = fadeIn * fadeOut;
            if (alpha <= 0.01f) return;

            float floorY = ikDbgValid ? ikDbgFloorWorldY : GetTaskbarFloorWorldY(av);
            Vector3 sp = cam.WorldToScreenPoint(new Vector3(av.transform.position.x, floorY, av.transform.position.z));
            if (sp.z <= 0.01f) return;

            float gx = sp.x;
            float gy = Mathf.Min(Screen.height - 4f, Screen.height - sp.y);
            float sc = Mathf.Max(0.2f, av.transform.lossyScale.y);
            float expand = Mathf.SmoothStep(0.35f, 1.0f, Mathf.Clamp01(p / 0.22f));
            float lineW = Mathf.Clamp(260f * sc, 110f, 380f) * expand;
            float x0 = Mathf.Round(gx - lineW * 0.5f);
            float y0 = Mathf.Round(gy) - 1f;

            Color prevCol = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(new Rect(x0, y0, lineW, 2f), standPulseTex);
            GUI.color = prevCol;
        }

        private static Vector2 BeginCleanScrollView(Vector2 scroll, float height)
        {
            Color prev = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.84f, 0.90f, 1.0f, 1.0f); // bright, easy-to-see vertical scrollbar
            Vector2 next = GUILayout.BeginScrollView(scroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUI.skin.scrollView, GUILayout.Height(height));
            GUI.backgroundColor = prev;
            return next;
        }

        private bool DrawTabButton(string label, int tabId, Color activeTint)
        {
            Color prev = GUI.backgroundColor;
            GUI.backgroundColor = (activeTab == tabId) ? activeTint : new Color(0.28f, 0.31f, 0.38f, 1f);
            bool clicked = GUILayout.Button(activeTab == tabId ? $"<b>{label}</b>" : label, GUILayout.Height(26));
            GUI.backgroundColor = prev;
            if (clicked) activeTab = tabId;
            return clicked;
        }

        private bool GetAvatarGuiRect(GameObject currAvatar, Camera cam, out Rect guiRect)
        {
            guiRect = default;
            if (currAvatar == null || cam == null) return false;
            var renderers = currAvatar.GetComponentsInChildren<Renderer>(false);
            if (renderers == null || renderers.Length == 0) return false;
            bool hasBounds = false;
            Bounds total = new Bounds();
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || !r.enabled || IsShadowMesh(r)) continue;
                if (!hasBounds) { total = r.bounds; hasBounds = true; }
                else total.Encapsulate(r.bounds);
            }
            if (!hasBounds) return false;

            Vector3 c = total.center;
            Vector3 e = total.extents;
            float minX = float.MaxValue, maxX = float.MinValue;
            float minY = float.MaxValue, maxY = float.MinValue;
            for (int xi = -1; xi <= 1; xi += 2)
            for (int yi = -1; yi <= 1; yi += 2)
            for (int zi = -1; zi <= 1; zi += 2)
            {
                Vector3 wp = new Vector3(c.x + e.x * xi, c.y + e.y * yi, c.z + e.z * zi);
                Vector3 sp = cam.WorldToScreenPoint(wp);
                if (sp.z <= 0.01f) continue;
                float gx = sp.x;
                float gy = Screen.height - sp.y;
                if (gx < minX) minX = gx;
                if (gx > maxX) maxX = gx;
                if (gy < minY) minY = gy;
                if (gy > maxY) maxY = gy;
            }
            if (minX >= maxX || minY >= maxY) return false;
            float w = maxX - minX;
            float insetX = w * 0.10f;
            guiRect = new Rect(minX + insetX, minY, Mathf.Max(20f, w - insetX * 2f), maxY - minY);
            return true;
        }

        private static readonly HumanBodyBones[] HoverHitBones = new[]
        {
            HumanBodyBones.Head, HumanBodyBones.Chest, HumanBodyBones.Spine, HumanBodyBones.Hips,
            HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm,
            HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm,
            HumanBodyBones.LeftHand, HumanBodyBones.RightHand,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg,
            HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg,
            HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot,
        };

        private bool IsPointOverAvatarTight(GameObject currAvatar, Camera cam, float gx, float gy)
        {
            if (currAvatar == null || cam == null) return false;
            var anim = GetCurrentAvatarAnimator();
            if (anim != null && anim.isHuman)
            {
                float sc = Mathf.Clamp(currAvatar.transform.lossyScale.y, 0.2f, 2.5f);
                float hitRadPx = 42f * sc * (Screen.height / 1024f);
                float hitRadSq = hitRadPx * hitRadPx;
                for (int i = 0; i < HoverHitBones.Length; i++)
                {
                    var b = anim.GetBoneTransform(HoverHitBones[i]);
                    if (b == null) continue;
                    Vector3 sp = cam.WorldToScreenPoint(b.position);
                    if (sp.z <= 0.01f) continue;
                    float dx = gx - sp.x;
                    float dy = gy - (Screen.height - sp.y);
                    float mult = (HoverHitBones[i] == HumanBodyBones.Head || HoverHitBones[i] == HumanBodyBones.Chest || HoverHitBones[i] == HumanBodyBones.Hips) ? 1.45f : 1.0f;
                    if (dx * dx + dy * dy <= hitRadSq * mult * mult)
                        return true;
                }
                return false;
            }
            return GetAvatarGuiRect(currAvatar, cam, out Rect avRect) && avRect.Contains(new Vector2(gx, gy));
        }

        private void EnsureGhostOutlineMaterials()
        {
            if (ghostDepthOnlyMat == null)
            {
                Shader sh = Shader.Find("Hidden/Internal-Colored");
                if (sh != null)
                {
                    ghostDepthOnlyMat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
                    // Pure depth-only pass (true 0% fill opacity); UniWindowController hit-test is
                    // bypassed directly in UpdateHoverGhostAndPassthrough when Click Passthrough is OFF.
                    ghostDepthOnlyMat.SetInt("_SrcBlend", 0); // Zero
                    ghostDepthOnlyMat.SetInt("_DstBlend", 1); // One
                    ghostDepthOnlyMat.SetColor("_Color", Color.clear);
                    ghostDepthOnlyMat.SetInt("_Cull", 2);     // Back
                    ghostDepthOnlyMat.SetInt("_ZWrite", 1);
                    ghostDepthOnlyMat.SetInt("_ZTest", 4);    // LessEqual
                    ghostDepthOnlyMat.renderQueue = 2998;
                }
            }
            if (ghostWhiteOutlineMat == null)
            {
                Shader mtoon = Shader.Find("VRM/MToon");
                if (mtoon != null)
                {
                    ghostWhiteOutlineMat = new Material(mtoon) { hideFlags = HideFlags.HideAndDontSave };
                    ghostWhiteOutlineMat.SetFloat("_BlendMode", 0f);        // Opaque (so outline alpha = 1.0!)
                    ghostWhiteOutlineMat.SetFloat("_SrcBlend", 1f);
                    ghostWhiteOutlineMat.SetFloat("_DstBlend", 0f);
                    ghostWhiteOutlineMat.SetFloat("_ZWrite", 0f);
                    ghostWhiteOutlineMat.SetFloat("_CullMode", 1f);         // Front-culled (interior rejected by 2998 depth!)
                    ghostWhiteOutlineMat.SetColor("_Color", Color.white);
                    ghostWhiteOutlineMat.SetColor("_ShadeColor", Color.white);
                    ghostWhiteOutlineMat.SetColor("_EmissionColor", Color.white);
                    ghostWhiteOutlineMat.SetFloat("_OutlineWidthMode", 2f); // ScreenCoordinates
                    ghostWhiteOutlineMat.SetFloat("_OutlineWidth", Mathf.Clamp(cfgHoverGhostStroke, 0.05f, 1.0f));
                    ghostWhiteOutlineMat.SetFloat("_OutlineColorMode", 0f); // FixedColor
                    ghostWhiteOutlineMat.SetColor("_OutlineColor", Color.white);
                    ghostWhiteOutlineMat.EnableKeyword("MTOON_OUTLINE_WIDTH_SCREEN");
                    ghostWhiteOutlineMat.EnableKeyword("MTOON_OUTLINE_COLOR_FIXED");
                    ghostWhiteOutlineMat.renderQueue = 2999;
                }
            }
        }

        private void ClearGhostOutlineClones()
        {
            for (int i = 0; i < ghostOutlineClones.Count; i++)
                if (ghostOutlineClones[i] != null) Destroy(ghostOutlineClones[i]);
            ghostOutlineClones.Clear();
            ghostCloneAvatarId = 0;
        }

        // Native VRM/MToon black ink outline directly on each character's opaque materials:
        // zero duplicate clone meshes, zero solid-black backface pass z-fighting on double-sided collars/hoods/capes,
        // and crisp ink lines on BOTH outer silhouettes and overlapping limbs/hair/clothing!
        private void UpdateBlackOutline(GameObject currAvatar)
        {
            var partner = tandemInstance != null ? tandemInstance.Root : null;
            bool enable = cfgBlackOutline && startupRevealed && !avatarHidden && !hiddenByFullscreen && !hoverGhostActive;
            float width = Mathf.Clamp(cfgBlackOutlineWidth, 0.05f, 1f);

            // Clean up any legacy outline clones if present
            if (blackOutlineClones.Count > 0)
            {
                foreach (var go in blackOutlineClones) if (go != null) Destroy(go);
                foreach (var m in blackOutlineMeshes) if (m != null) Destroy(m);
                blackOutlineClones.Clear();
                blackOutlineMeshes.Clear();
            }

            if (currAvatar != null) ApplyNativeMToonOutline(currAvatar, enable, width);
            if (partner != null) ApplyNativeMToonOutline(partner, enable, width);
        }

        private static void ApplyNativeMToonOutline(GameObject root, bool enable, float width)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                string rn = r.gameObject.name.ToLowerInvariant();
                if (rn.Contains("ghostoutline") || rn.Contains("sitflash") || rn.Contains("blink") || rn.Contains("shadow")) continue;
                var mats = r.sharedMaterials;
                if (mats == null) continue;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || !m.HasProperty("_OutlineWidthMode")) continue;
                    string mn = m.name.ToLowerInvariant();
                    // Cat face and fur share vertices. Match their lighting before skipping face outlines.
                    if (mn.Contains("turbogranny_cat"))
                    {
                        if (m.HasProperty("_ShadeShift")) m.SetFloat("_ShadeShift", -0.38f);
                        if (m.HasProperty("_ShadeToony")) m.SetFloat("_ShadeToony", 0.30f);
                        if (m.HasProperty("_ShadeColor")) m.SetColor("_ShadeColor", new Color(0.93f, 0.92f, 0.95f, 1f));
                        if (m.HasProperty("_ReceiveShadowRate")) m.SetFloat("_ReceiveShadowRate", 1f);
                    }
                    if (mn.Contains("_translucent") || mn.Contains("_dissolve") || mn.Contains("_face_") || mn.Contains("blink"))
                    {
                        if (m.GetFloat("_OutlineWidthMode") != 0f)
                        {
                            m.SetFloat("_OutlineWidthMode", 0f);
                            m.SetFloat("_OutlineWidth", 0f);
                            m.DisableKeyword("MTOON_OUTLINE_WIDTH_SCREEN");
                            m.DisableKeyword("MTOON_OUTLINE_WIDTH_WORLD");
                        }
                        continue;
                    }
                    if (enable)
                    {
                        m.SetFloat("_OutlineWidthMode", 2f); // ScreenCoordinates
                        m.SetFloat("_OutlineWidth", width);
                        m.SetFloat("_OutlineColorMode", 0f); // FixedColor
                        m.SetColor("_OutlineColor", Color.black);
                        if (m.HasProperty("_OutlineCullMode")) m.SetFloat("_OutlineCullMode", 1f);
                        m.EnableKeyword("MTOON_OUTLINE_WIDTH_SCREEN");
                        m.EnableKeyword("MTOON_OUTLINE_COLOR_FIXED");
                        m.DisableKeyword("MTOON_OUTLINE_WIDTH_WORLD");
                    }
                    else if (m.GetFloat("_OutlineWidthMode") != 0f)
                    {
                        m.SetFloat("_OutlineWidthMode", 0f);
                        m.SetFloat("_OutlineWidth", 0f);
                        m.DisableKeyword("MTOON_OUTLINE_WIDTH_SCREEN");
                        m.DisableKeyword("MTOON_OUTLINE_WIDTH_WORLD");
                    }
                }
            }
        }

        private static Mesh BuildCleanGhostMesh(Mesh src)
        {
            if (src == null) return null;
            try
            {
                var verts = src.vertices;
                if (verts == null || verts.Length == 0) return src;

                // Strip degenerate / origin-collapsed triangles (e.g. hidden props collapsed to (0,0,0))
                // so MToon _OutlineWidth never extrudes them into a stray white dot below the avatar's feet!
                bool hasDegenerate = false;
                for (int s = 0; s < src.subMeshCount && !hasDegenerate; s++)
                {
                    var tris = src.GetTriangles(s);
                    for (int i = 0; i + 2 < tris.Length; i += 3)
                    {
                        Vector3 v0 = verts[tris[i]];
                        Vector3 v1 = verts[tris[i + 1]];
                        Vector3 v2 = verts[tris[i + 2]];
                        if (Vector3.Cross(v1 - v0, v2 - v0).sqrMagnitude < 1e-12f)
                        {
                            hasDegenerate = true;
                            break;
                        }
                    }
                }
                if (!hasDegenerate) return src;

                Mesh clean = UnityEngine.Object.Instantiate(src);
                clean.name = src.name + "_GhostClean";
                for (int s = 0; s < clean.subMeshCount; s++)
                {
                    var tris = src.GetTriangles(s);
                    var kept = new List<int>(tris.Length);
                    for (int i = 0; i + 2 < tris.Length; i += 3)
                    {
                        int i0 = tris[i], i1 = tris[i + 1], i2 = tris[i + 2];
                        Vector3 v0 = verts[i0], v1 = verts[i1], v2 = verts[i2];
                        if (Vector3.Cross(v1 - v0, v2 - v0).sqrMagnitude >= 1e-12f)
                        {
                            kept.Add(i0);
                            kept.Add(i1);
                            kept.Add(i2);
                        }
                    }
                    clean.SetTriangles(kept, s);
                }
                return clean;
            }
            catch { return src; }
        }

        private bool prevSitFlashState = false;
        private bool sitFlashInit = false;
        private float sitFlashTimer = 0f;
        private float sitFlashDuration = 0.50f;
        private bool sitFlashEntered = true;
        private Material sitFlashMat = null;
        private int sitFlashAvatarId = 0;
        private readonly List<GameObject> sitFlashClones = new List<GameObject>();

        private void UpdateSitTransitionGlow(GameObject currAvatar, bool isSittingNow)
        {
            if (currAvatar == null || !startupRevealed || avatarHidden || hiddenByFullscreen) return;

            if (!sitFlashInit)
            {
                sitFlashInit = true;
                prevSitFlashState = isSittingNow;
                return;
            }

            if (isSittingNow != prevSitFlashState)
            {
                prevSitFlashState = isSittingNow;
                sitFlashEntered = isSittingNow;
                sitFlashDuration = isSittingNow ? 0.55f : 0.45f;
                sitFlashTimer = sitFlashDuration;
            }

            if (sitFlashTimer <= 0f)
            {
                for (int i = 0; i < sitFlashClones.Count; i++)
                    if (sitFlashClones[i] != null && sitFlashClones[i].activeSelf)
                        sitFlashClones[i].SetActive(false);
                return;
            }

            sitFlashTimer = Mathf.Max(0f, sitFlashTimer - Time.deltaTime);

            // Build clean GPU-skinned MToon outline clone once per avatar (keeps avatar's real materials untouched!)
            int avId = currAvatar.GetInstanceID();
            if (sitFlashMat == null)
            {
                Shader mtoon = Shader.Find("VRM/MToon");
                if (mtoon == null) return;
                sitFlashMat = new Material(mtoon);
                sitFlashMat.hideFlags = HideFlags.HideAndDontSave;
                sitFlashMat.SetFloat("_BlendMode", 3f); // TransparentWithZWrite / Transparent
                sitFlashMat.SetInt("_SrcBlend", 5);     // SrcAlpha
                sitFlashMat.SetInt("_DstBlend", 10);    // OneMinusSrcAlpha
                sitFlashMat.SetInt("_ZWrite", 0);
                sitFlashMat.SetInt("_CullMode", 1);     // Front-face cull -> only back-face outer glow renders!
                sitFlashMat.SetColor("_Color", new Color(0f, 0f, 0f, 0f));
                sitFlashMat.SetColor("_ShadeColor", new Color(0f, 0f, 0f, 0f));
                sitFlashMat.SetFloat("_OutlineWidthMode", 2f); // ScreenCoordinates
                sitFlashMat.SetFloat("_OutlineColorMode", 0f); // FixedColor
                sitFlashMat.SetFloat("_OutlineLightingMix", 0f);
                sitFlashMat.EnableKeyword("MTOON_OUTLINE_WIDTH_SCREEN");
                sitFlashMat.EnableKeyword("MTOON_OUTLINE_COLOR_FIXED");
                sitFlashMat.renderQueue = 3100;
            }

            if (sitFlashAvatarId != avId || sitFlashClones.Count == 0)
            {
                for (int i = 0; i < sitFlashClones.Count; i++)
                    if (sitFlashClones[i] != null) UnityEngine.Object.Destroy(sitFlashClones[i]);
                sitFlashClones.Clear();
                sitFlashAvatarId = avId;

                int idx = 0;
                foreach (var r in currAvatar.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (r == null || !r.enabled || r.sharedMesh == null) continue;
                    string rn = r.gameObject.name.ToLowerInvariant();
                    if (rn.Contains("ghostoutline") || rn.Contains("sitflash") || rn.Contains("blink")) continue;
                    var orig = r.sharedMaterials;
                    if (orig == null || orig.Length == 0) continue;

                    var go = new GameObject($"DandadanSitFlash_{idx++}");
                    go.transform.SetParent(r.transform.parent, false);
                    go.transform.localPosition = r.transform.localPosition;
                    go.transform.localRotation = r.transform.localRotation;
                    go.transform.localScale = r.transform.localScale;
                    var clone = go.AddComponent<SkinnedMeshRenderer>();
                    clone.sharedMesh = BuildCleanGhostMesh(r.sharedMesh);
                    clone.bones = r.bones;
                    clone.rootBone = r.rootBone;
                    clone.updateWhenOffscreen = true;
                    clone.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    clone.receiveShadows = false;
                    var matArr = new Material[orig.Length];
                    for (int m = 0; m < orig.Length; m++) matArr[m] = sitFlashMat;
                    clone.sharedMaterials = matArr;
                    sitFlashClones.Add(go);
                }
            }

            // Smooth pop-in -> fade-out outer glow pulse (Cyan/Seafoam on Sit ENTER, Warm Gold on Sit EXIT)
            float u = 1f - (sitFlashTimer / Mathf.Max(0.01f, sitFlashDuration));
            float env = (u < 0.18f) ? (u / 0.18f) : Mathf.Pow(1f - ((u - 0.18f) / 0.82f), 1.6f);
            Color glowCol = sitFlashEntered
                ? new Color(0.25f, 1.0f, 0.88f, Mathf.Clamp01(env))
                : new Color(1.0f, 0.82f, 0.35f, Mathf.Clamp01(env));
            sitFlashMat.SetColor("_OutlineColor", glowCol);
            sitFlashMat.SetFloat("_OutlineWidth", Mathf.Lerp(0.05f, 0.95f, env));

            bool show = sitFlashTimer > 0.005f && env > 0.02f;
            for (int i = 0; i < sitFlashClones.Count; i++)
                if (sitFlashClones[i] != null && sitFlashClones[i].activeSelf != show)
                    sitFlashClones[i].SetActive(show);
        }

        private void SetHoverGhostMaterials(GameObject currAvatar, bool enable)
        {
            if (hoverGhostActive == enable && (!enable || savedGhostOrigMats.Count > 0)) return;
            hoverGhostActive = enable;

            if (!enable)
            {
                foreach (var kv in savedGhostOrigMats)
                {
                    if (kv.Key != null && kv.Value != null)
                        kv.Key.sharedMaterials = kv.Value;
                }
                savedGhostOrigMats.Clear();
                for (int i = 0; i < hiddenGhostBlinkRenderers.Count; i++)
                    if (hiddenGhostBlinkRenderers[i] != null) hiddenGhostBlinkRenderers[i].enabled = true;
                hiddenGhostBlinkRenderers.Clear();
                for (int i = 0; i < ghostOutlineClones.Count; i++)
                    if (ghostOutlineClones[i] != null) ghostOutlineClones[i].SetActive(false);
                return;
            }

            if (currAvatar == null) return;
            EnsureGhostOutlineMaterials();
            if (ghostDepthOnlyMat == null || ghostWhiteOutlineMat == null) return;
            ghostWhiteOutlineMat.SetFloat("_OutlineWidth", Mathf.Clamp(cfgHoverGhostStroke, 0.05f, 1.0f));

            int avId = currAvatar.GetInstanceID();
            bool needBuildClones = (ghostCloneAvatarId != avId || ghostOutlineClones.Count == 0);
            if (needBuildClones)
            {
                ClearGhostOutlineClones();
                ghostCloneAvatarId = avId;
            }

            int idx = 0;
            foreach (var r in currAvatar.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || !r.enabled || IsShadowMesh(r)) continue;
                string rn = r.gameObject.name.ToLowerInvariant();
                if (rn.Contains("ghostoutline") || rn.Contains("sitflash")) continue;
                if (rn.Contains("blink"))
                {
                    r.enabled = false;
                    hiddenGhostBlinkRenderers.Add(r);
                    continue;
                }
                var orig = r.sharedMaterials;
                if (orig == null || orig.Length == 0) continue;

                if (!savedGhostOrigMats.ContainsKey(r))
                    savedGhostOrigMats[r] = orig;

                var depthArr = new Material[orig.Length];
                for (int i = 0; i < orig.Length; i++) depthArr[i] = ghostDepthOnlyMat;
                r.sharedMaterials = depthArr;

                if (needBuildClones)
                {
                    var outlineArr = new Material[orig.Length];
                    for (int i = 0; i < orig.Length; i++) outlineArr[i] = ghostWhiteOutlineMat;

                    if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                    {
                        var go = new GameObject($"DandadanGhostOutline_{idx++}");
                        go.transform.SetParent(smr.transform.parent, false);
                        go.transform.localPosition = smr.transform.localPosition;
                        go.transform.localRotation = smr.transform.localRotation;
                        go.transform.localScale = smr.transform.localScale;
                        var clone = go.AddComponent<SkinnedMeshRenderer>();
                        clone.sharedMesh = BuildCleanGhostMesh(smr.sharedMesh);
                        clone.bones = smr.bones;
                        clone.rootBone = smr.rootBone;
                        clone.updateWhenOffscreen = true;
                        clone.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        clone.receiveShadows = false;
                        clone.sharedMaterials = outlineArr;
                        ghostOutlineClones.Add(go);
                    }
                    else if (r is MeshRenderer mrSrc)
                    {
                        var mf = r.GetComponent<MeshFilter>();
                        if (mf != null && mf.sharedMesh != null)
                        {
                            var go = new GameObject($"DandadanGhostOutline_{idx++}");
                            go.transform.SetParent(mrSrc.transform, false);
                            go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                            var clone = go.AddComponent<MeshRenderer>();
                            clone.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                            clone.receiveShadows = false;
                            clone.sharedMaterials = outlineArr;
                            ghostOutlineClones.Add(go);
                        }
                    }
                }
            }

            for (int i = 0; i < ghostOutlineClones.Count; i++)
                if (ghostOutlineClones[i] != null) ghostOutlineClones[i].SetActive(true);
        }

        private object GetUniWindowController()
        {
            if (cachedUwc != null)
            {
                if (cachedUwc is UnityEngine.Object uo && uo == null) cachedUwc = null;
                else return cachedUwc;
            }
            var uwcType = Type.GetType("Kirurobo.UniWindowController, Kirurobo.UniWindowController");
            if (uwcType == null) return null;
            var curProp = uwcType.GetProperty("current", BindingFlags.Public | BindingFlags.Static);
            object inst = curProp?.GetValue(null, null);
            if (inst == null)
            {
                var all = UnityEngine.Object.FindObjectsByType(uwcType, FindObjectsSortMode.None);
                if (all != null && all.Length > 0) inst = all[0];
            }
            if (inst != null)
            {
                cachedUwc = inst;
                uwcIsClickThroughProp = uwcType.GetProperty("isClickThrough", BindingFlags.Public | BindingFlags.Instance);
                uwcIsHitTestField = uwcType.GetField("isHitTestEnabled", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                uwcOnObjectField = uwcType.GetField("onObject", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                uwcOpacityThresholdField = uwcType.GetField("opacityThreshold", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (uwcOpacityThresholdField != null && !uwcSavedOrigThreshold && uwcOpacityThresholdField.GetValue(inst) is float ot)
                {
                    uwcOrigOpacityThreshold = Mathf.Clamp(ot, 0.01f, 0.99f);
                    uwcSavedOrigThreshold = true;
                }
            }
            return cachedUwc;
        }

        private void UpdateHoverGhostAndPassthrough(GameObject currAvatar)
        {
            if (passthroughToastTimer > 0f) passthroughToastTimer -= Time.deltaTime;

            IntPtr hwnd = GetUnityHwnd();
            var cam = Camera.main;
            bool overMenu = false;
            bool overAvatar = false;

            if (hwnd != IntPtr.Zero && GetCursorPos(out POINT pt) && GetWindowRect(hwnd, out RECT wr))
            {
                int winW = Mathf.Max(1, wr.Right - wr.Left);
                int winH = Mathf.Max(1, wr.Bottom - wr.Top);
                float gx = (pt.X - wr.Left) * ((float)Screen.width / winW);
                float gy = (pt.Y - wr.Top) * ((float)Screen.height / winH);

                if (showWindow && windowRect.Contains(new Vector2(gx, gy)))
                    overMenu = true;

                if (startupRevealed && !avatarHidden && !hiddenByFullscreen && !overMenu)
                    overAvatar = IsPointOverAvatarTight(currAvatar, cam, gx, gy);
            }
            bool justHoveredAvatar = overAvatar && !isHoveringAvatarNow;
            isHoveringAvatarNow = overAvatar;
            if (justHoveredAvatar && !fallAnimRunning && cachedScaleCtrl != null && currAvatar != null) // mid-fall the size is squashed by the impact
            {
                // Prevent a stale targetSize / avatarSizeSlider value from jumping scale the instant cursor hovers the avatar
                float curS = currAvatar.transform.localScale.x;
                if (curS > 0.04f)
                {
                    SetField(cachedScaleCtrl, "targetSize", curS);
                    var sl = GetField(cachedScaleCtrl, "avatarSizeSlider") as UnityEngine.UI.Slider;
                    if (sl != null) sl.SetValueWithoutNotify(curS);
                    try
                    {
                        var slh = SaveLoadHandler.Instance;
                        if (slh != null && slh.data != null) slh.data.avatarSize = curS;
                    }
                    catch { }
                }
            }

            // Middle-mouse button click on avatar toggles Click Passthrough ON/OFF (works even while passthrough is ON!)
            bool mDown = (GetAsyncKeyState(VK_MBUTTON) & 0x8000) != 0;
            if (mDown && !prevMButtonDown && overAvatar && !overMenu)
            {
                cfgClickPassthrough = !cfgClickPassthrough;
                passthroughToastText = cfgClickPassthrough ? "CLICK PASSTHROUGH: ON" : "CLICK PASSTHROUGH: OFF";
                passthroughToastTimer = 2.2f;
                SaveConfig();
            }
            prevMButtonDown = mDown;

            // Hover Ghost Silhouette: white stroke + 0% fill while hovering avatar (suppressed while dragging)
            bool draggingNow = false;
            var whDrag = GetCachedWh();
            if (whDrag != null && GetField(whDrag, "wasDragging") is bool wd && wd) draggingNow = true;
            bool wantGhost = cfgHoverGhostOutline && overAvatar && !draggingNow;
            if (wantGhost != hoverGhostActive)
                SetHoverGhostMaterials(currAvatar, wantGhost);

            // Coordinate click-through directly with Kirurobo.UniWindowController via opacityThreshold!
            // NOTE: NEVER set isHitTestEnabled = false, because UniWindowController.UpdateClickThrough()
            // falls into its else branch `SetClickThrough(isTransparent)` -> forces click-through ON!
            // Instead, keep isHitTestEnabled = true and steer opacityThreshold:
            //   -1f => pickedColor.a >= -1f is always TRUE  -> onObject=true  -> isClickThrough=false (scrollable & draggable even on 0% ghost fill!)
            //    2f => pickedColor.a >=  2f is always FALSE -> onObject=false -> isClickThrough=true  (clean Click Passthrough ON!)
            //   orig (0.1f) => normal pixel-accurate hit-testing when cursor leaves the avatar.
            bool wantTransparent = cfgClickPassthrough && !overMenu;
            bool wantSolidGhostHit = wantGhost && !cfgClickPassthrough && !overMenu;
            var uwc = GetUniWindowController();
            if (uwc != null && uwcIsClickThroughProp != null && uwcOpacityThresholdField != null)
            {
                if (uwcIsHitTestField != null) uwcIsHitTestField.SetValue(uwc, true);
                if (wantTransparent)
                {
                    uwcOpacityThresholdField.SetValue(uwc, 2.0f);
                    uwcOnObjectField?.SetValue(uwc, false);
                    uwcIsClickThroughProp.SetValue(uwc, true, null);
                    uwcOverrideActive = true;
                }
                else if (wantSolidGhostHit || overMenu)
                {
                    uwcOpacityThresholdField.SetValue(uwc, -1.0f);
                    uwcOnObjectField?.SetValue(uwc, true);
                    uwcIsClickThroughProp.SetValue(uwc, false, null);
                    uwcOverrideActive = true;
                }
                else if (uwcOverrideActive)
                {
                    uwcOpacityThresholdField.SetValue(uwc, uwcOrigOpacityThreshold);
                    uwcOverrideActive = false;
                }
            }
            else if (hwnd != IntPtr.Zero)
            {
                // Fallback if UniWindowController wasn't found
                long ex = GetWindowLongPtr64(hwnd, GWL_EXSTYLE).ToInt64();
                if (wantTransparent)
                {
                    if ((ex & WS_EX_TRANSPARENT) == 0)
                        SetWindowLongPtr64(hwnd, GWL_EXSTYLE, new IntPtr(ex | WS_EX_TRANSPARENT));
                    appliedPassthroughExStyle = true;
                }
                else if (appliedPassthroughExStyle || (!cfgClickPassthrough && (overAvatar || overMenu) && (ex & WS_EX_TRANSPARENT) != 0))
                {
                    if ((ex & WS_EX_TRANSPARENT) != 0)
                        SetWindowLongPtr64(hwnd, GWL_EXSTYLE, new IntPtr(ex & ~WS_EX_TRANSPARENT));
                    appliedPassthroughExStyle = false;
                }
            }
        }

        private void DrawPassthroughIndicator()
        {
            if (!startupRevealed || avatarHidden || hiddenByFullscreen) return;
            bool showToast = passthroughToastTimer > 0f && !string.IsNullOrEmpty(passthroughToastText);
            bool showHoverBadge = !showToast && cfgClickPassthrough && isHoveringAvatarNow;
            if (!showToast && !showHoverBadge) return;

            var currAvatar = GetCurrentAvatarObject();
            var cam = Camera.main;
            if (currAvatar == null || cam == null) return;

            Vector3 anchor = currAvatar.transform.position + Vector3.up * 1.55f;
            var anim = GetCurrentAvatarAnimator();
            if (anim != null)
            {
                var head = anim.GetBoneTransform(HumanBodyBones.Head);
                if (head != null) anchor = head.position + Vector3.up * 0.28f;
            }
            Vector3 sp = cam.WorldToScreenPoint(anchor);
            if (sp.z <= 0f) return;

            string msg = showToast ? passthroughToastText : "PASSTHROUGH ON (MMB)";
            string hex = cfgClickPassthrough ? "#38BDF8" : "#FBBF24";
            string rich = $"<size=13><color={hex}><b>{msg}</b></color></size>";
            var gc = new GUIContent(rich);
            GUI.skin.label.CalcMinMaxWidth(gc, out _, out float mw);
            float bw = Mathf.Clamp(mw + 24f, 120f, 260f);
            float bh = 28f;
            float bx = Mathf.Clamp(sp.x - bw * 0.5f, 8f, Mathf.Max(8f, Screen.width - bw - 8f));
            float by = Mathf.Clamp((Screen.height - sp.y) - bh - 10f, 8f, Mathf.Max(8f, Screen.height - bh - 8f));

            Color prevC = GUI.color;
            float alpha = showToast ? Mathf.Clamp01(passthroughToastTimer * 1.4f) : 0.85f;
            GUI.color = new Color(0.06f, 0.08f, 0.12f, 0.90f * alpha);
            GUI.DrawTexture(new Rect(bx, by, bw, bh), opaqueBgTex != null ? opaqueBgTex : Texture2D.whiteTexture);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.Label(new Rect(bx + 12f, by + 4f, bw - 20f, bh), rich);
            GUI.color = prevC;
        }

        private readonly Dictionary<string, Texture2D> modelThumbCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private Texture2D GetModelThumbnail(string vrmFileName)
        {
            if (string.IsNullOrEmpty(vrmFileName)) return null;
            if (modelThumbCache.TryGetValue(vrmFileName, out Texture2D cached)) return cached;
            Texture2D tex = null;
            try
            {
                string stem = Path.GetFileNameWithoutExtension(vrmFileName);
                string pngPath = Path.Combine(cfgCompassRoot, "vrm_output", stem + "_preview.png");
                if (File.Exists(pngPath))
                {
                    byte[] bytes = File.ReadAllBytes(pngPath);
                    var icType = Type.GetType("UnityEngine.ImageConversion, UnityEngine.ImageConversionModule");
                    var loadM = icType?.GetMethod("LoadImage", new[] { typeof(Texture2D), typeof(byte[]), typeof(bool) });
                    if (loadM != null)
                    {
                        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
                        if ((bool)loadM.Invoke(null, new object[] { t, bytes, true }))
                        {
                            t.filterMode = FilterMode.Bilinear;
                            t.wrapMode = TextureWrapMode.Clamp;
                            tex = t;
                        }
                        else Destroy(t);
                    }
                }
            }
            catch { tex = null; }
            modelThumbCache[vrmFileName] = tex;
            return tex;
        }

        private void DrawModelSwapCard(string label, string vrmFileName, float cardW, float cardH = 116f)
        {
            string stem = Path.GetFileNameWithoutExtension(vrmFileName);
            bool isActive = string.Equals(GetActiveModelKey(), stem, StringComparison.OrdinalIgnoreCase);
            Texture2D thumb = GetModelThumbnail(vrmFileName);

            Color prevBg = GUI.backgroundColor;
            if (isActive) GUI.backgroundColor = new Color(0.28f, 0.72f, 0.98f, 1f);

            if (thumb != null)
            {
                Rect r = GUILayoutUtility.GetRect(cardW, cardH, GUILayout.Width(cardW), GUILayout.Height(cardH));
                if (GUI.Button(r, new GUIContent(""), GUI.skin.button))
                    SwitchAvatarVrm(vrmFileName);
                Rect imgRect = new Rect(r.x + 4f, r.y + 4f, r.width - 8f, r.height - 28f);
                GUI.DrawTexture(imgRect, thumb, ScaleMode.ScaleToFit, true);
                string capHtml = $"<size=10><b>{label}</b></size>";
                GUI.skin.label.CalcMinMaxWidth(new GUIContent(capHtml), out float _, out float capW);
                float capX = r.x + Mathf.Max(2f, (r.width - capW) * 0.5f);
                GUI.Label(new Rect(capX, r.yMax - 23f, Mathf.Min(r.width - 4f, capW + 4f), 21f), capHtml);
            }
            else
            {
                if (GUILayout.Button(label, GUILayout.Width(cardW)))
                    SwitchAvatarVrm(vrmFileName);
            }

            GUI.backgroundColor = prevBg;
        }

        private void DrawDivider()
        {
            GUILayout.Space(5);
            if (dividerTex != null)
            {
                Rect r = GUILayoutUtility.GetRect(410f, 1f, GUILayout.Height(1f));
                GUI.DrawTexture(r, dividerTex);
            }
            GUILayout.Space(5);
        }

        private static bool DrawToggle(bool val, string label)
        {
            Color prevBg = GUI.backgroundColor;
            GUILayout.BeginHorizontal();
            GUI.backgroundColor = val ? new Color(0.16f, 0.78f, 0.52f, 1f) : new Color(0.18f, 0.21f, 0.28f, 1f);
            bool clicked = GUILayout.Button(val ? "ON" : "OFF", GUILayout.Width(38), GUILayout.Height(19));
            GUI.backgroundColor = prevBg;
            string cleanLbl = label != null ? label.TrimStart() : "";
            GUILayout.Label(val ? $"<color=#FFFFFF><b>{cleanLbl}</b></color>" : $"<color=#E2E8F0>{cleanLbl}</color>");
            GUILayout.EndHorizontal();
            return clicked ? !val : val;
        }

        private void DrawWindow(int id)
        {
            // High-contrast button, toggle, label, and textField styling across the entire panel
            GUI.skin.button.normal.textColor = Color.white;
            GUI.skin.toggle.normal.textColor = new Color(0.95f, 0.97f, 1.0f, 1.0f);
            GUI.skin.label.normal.textColor = new Color(0.95f, 0.97f, 1.0f, 1.0f);
            GUI.skin.textField.normal.textColor = Color.white;
            Color savedWinBg = GUI.backgroundColor;
            Color savedWinContent = GUI.contentColor;
            GUI.contentColor = Color.white;
            GUI.backgroundColor = new Color(0.36f, 0.44f, 0.58f, 1.0f);

            // Draw deep dark header bar ON TOP of Unity's gray window chrome for crisp WCAG AAA contrast
            GUI.DrawTexture(new Rect(2, 2, windowRect.width - 4, 34), headerBgTex);
            GUI.Label(new Rect(12, 8, windowRect.width - 60, 24), $"<size=14><color=#7DD3FC><b>DANDADAN</b></color> <color=#FFFFFF><b>Mate Controls</b></color> <color=#CBD5E1>{hkMenu.FormatParen()}</color></size>");
            Color prevClose = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.85f, 0.25f, 0.30f, 1f);
            if (GUI.Button(new Rect(windowRect.width - 32, 7, 24, 24), new GUIContent("X"), GUI.skin.button)) showWindow = false;
            GUI.backgroundColor = prevClose;

            GUILayout.Space(22);

            GUILayout.BeginHorizontal();
            DrawTabButton("Visuals", 0, new Color(0.22f, 0.74f, 0.97f, 1f));
            DrawTabButton("Models", 4, new Color(0.96f, 0.45f, 0.71f, 1f));
            DrawTabButton("Audio", 1, new Color(0.20f, 0.83f, 0.60f, 1f));
            DrawTabButton("Anims", 2, new Color(0.75f, 0.52f, 0.99f, 1f));
            DrawTabButton("Hotkeys", 3, new Color(0.98f, 0.75f, 0.14f, 1f));
            GUILayout.EndHorizontal();

            GUILayout.Space(6);

            if (activeTab == 0)
            {
                visualsScroll = BeginCleanScrollView(visualsScroll, 555f);

                bool newDev = DrawToggle(cfgShowDevControls, " Advanced / Dev Pose Tuning");
                if (newDev != cfgShowDevControls) { cfgShowDevControls = newDev; SaveConfig(); }

                GUILayout.BeginVertical("box");
                DrawSectionHeader("DISPLAY & QUICK ACTIONS", "#67E8F9");
                bool newShadows = DrawToggle(cfgDisableShadows, " Disable Cast & Floor Shadows (keeps Ultra AA)");
                if (newShadows != cfgDisableShadows) { cfgDisableShadows = newShadows; ApplyShadowSettings(); SaveConfig(); }

                bool newHusbando = DrawToggle(cfgAutoHusbando, " Auto-Husbando for Other Male Models");
                if (newHusbando != cfgAutoHusbando) { cfgAutoHusbando = newHusbando; if (newHusbando) CheckAutoHusbandoFromSettings(); SaveConfig(); }

                GUILayout.BeginHorizontal();
                if (GUILayout.Button(avatarHidden ? $"Show{hkHide.FormatParen()}" : $"Hide{hkHide.FormatParen()}")) ToggleHideAvatar();
                if (GUILayout.Button(avatarFrozen ? $"Unfreeze{hkFreeze.FormatParen()}" : $"Freeze{hkFreeze.FormatParen()}")) ToggleFreezeFrame();
                if (GUILayout.Button("Next Monitor", GUILayout.Width(104))) MoveToNextMonitor();
                GUILayout.EndHorizontal();
                if (DrawSlider("Opacity", ref cfgModelOpacity, 0.05f, 1.0f, 1.0f))
                {
                    ApplyOpacity();
                    SaveConfig();
                }
                DrawDivider();
                bool newGhost = DrawToggle(cfgHoverGhostOutline, " Hover Ghost Silhouette (white stroke, 0% fill)");
                if (newGhost != cfgHoverGhostOutline)
                {
                    cfgHoverGhostOutline = newGhost;
                    if (!cfgHoverGhostOutline && hoverGhostActive) SetHoverGhostMaterials(GetCurrentAvatarObject(), false);
                    SaveConfig();
                }
                if (cfgHoverGhostOutline)
                {
                    if (DrawSlider("Ghost Stroke", ref cfgHoverGhostStroke, 0.05f, 1.0f, 0.22f))
                    {
                        if (ghostWhiteOutlineMat != null)
                            ghostWhiteOutlineMat.SetFloat("_OutlineWidth", Mathf.Clamp(cfgHoverGhostStroke, 0.05f, 1.0f));
                        SaveConfig();
                    }
                }
                bool newPass = DrawToggle(cfgClickPassthrough, " Click Passthrough (MMB on avatar toggles)");
                if (newPass != cfgClickPassthrough)
                {
                    cfgClickPassthrough = newPass;
                    passthroughToastText = cfgClickPassthrough ? "CLICK PASSTHROUGH: ON" : "CLICK PASSTHROUGH: OFF";
                    passthroughToastTimer = 2.2f;
                    SaveConfig();
                }
                if (GetActiveCharacterKey() == "momo")
                {
                    DrawDivider();
                    GUILayout.BeginHorizontal();
                    bool newBH = DrawToggle(cfgShowBigHands, " Psychic Giant Hands");
                    if (newBH != cfgShowBigHands) { cfgShowBigHands = newBH; SaveConfig(); }
                    bool newAutoBH = DrawToggle(cfgAutoBigHands, " Auto on Psychic Anims");
                    if (newAutoBH != cfgAutoBigHands) { cfgAutoBigHands = newAutoBH; SaveConfig(); }
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                    int pIdx = Mathf.Clamp(cfgBigHandPoseMode, 0, PsychicHand.PoseNames.Length - 1);
                    GUILayout.Label("Hand Pose", GUILayout.Width(80));
                    if (GUILayout.Button($"< {PsychicHand.PoseNames[pIdx]} >"))
                    {
                        cfgBigHandPoseMode = (pIdx + 1) % PsychicHand.PoseNames.Length;
                        SaveConfig();
                    }
                    GUILayout.EndHorizontal();
                    bool bhChg = DrawSlider("Hand Size", ref cfgBigHandSize, 0.5f, 1.6f, 1f);
                    bhChg |= DrawSlider("Hand Glow", ref cfgBigHandGlow, 0f, 1f, 0.6f);
                    if (cfgShowDevControls)
                    {
                        bhChg |= DrawSlider("Hand Fill", ref cfgBigHandFill, 0.05f, 0.6f, 0.22f);
                        bhChg |= DrawSlider("Hand Rim", ref cfgBigHandRim, 0f, 1.5f, 0.75f);
                        bhChg |= DrawSlider("Arm Reach", ref cfgBigHandReach, 0.05f, 0.8f, 0.30f);
                        bhChg |= DrawSlider("Arm Follow", ref cfgBigHandFollow, 0f, 1f, 0.6f);
                        bhChg |= DrawSlider("Arm Wrap", ref cfgBigHandWrap, 0.6f, 2f, 1f);
                    }
                    if (bhChg) SaveConfig();
                }
                DrawDivider();
                bool newBlack = DrawToggle(cfgBlackOutline, " Black Outline (all characters)");
                if (newBlack != cfgBlackOutline) { cfgBlackOutline = newBlack; SaveConfig(); }
                if (cfgBlackOutline && DrawSlider("Outline Width", ref cfgBlackOutlineWidth, 0.05f, 1f, 0.204f)) SaveConfig();
                bool scaleLimChg = false;
                if (DrawSlider("Min Scale", ref cfgMinAvatarScale, 0.05f, 1.5f, 0.08f))
                {
                    if (cfgMaxAvatarScale < cfgMinAvatarScale + 0.05f) cfgMaxAvatarScale = cfgMinAvatarScale + 0.05f;
                    scaleLimChg = true;
                }
                if (DrawSlider("Max Scale", ref cfgMaxAvatarScale, 0.3f, 3.0f, 3.0f))
                {
                    if (cfgMinAvatarScale > cfgMaxAvatarScale - 0.05f) cfgMinAvatarScale = Mathf.Max(0.05f, cfgMaxAvatarScale - 0.05f);
                    scaleLimChg = true;
                }
                if (scaleLimChg)
                {
                    UnlockAvatarScaleLimits();
                    SaveConfig();
                }
                GUILayout.EndVertical();

                GUILayout.Space(4);
                GUILayout.BeginVertical("box");
                DrawSectionHeader("SITTING & TASKBAR ALIGNMENT", "#7DD3FC");
                var sitSlider = GetSitYOffsetSlider();
                if (sitSlider != null)
                {
                    if (sitSlider.minValue > -2.0f) sitSlider.minValue = -2.0f;
                    if (sitSlider.maxValue < 2.0f) sitSlider.maxValue = 2.0f;
                    if (!sitOffsetInitialized) { liveSitYOffset = cfgHasSavedSitYOffset ? cfgSitYOffset : sitSlider.value; sitOffsetInitialized = true; }
                    bool hasSitPose = !string.IsNullOrEmpty(activeSitClipKey);
                    bool onAppWin = IsSittingOnAppWindow();
                    GUILayout.Label(hasSitPose
                        ? $"<color=#BAE6FD>Active [{GetResolutionProfileKey()}{(onAppWin ? " | Window" : " | Taskbar")}]: <b>{GetActiveModelKey()}</b> / <b>{activeSitClipKey}</b></color>"
                        : $"<color=#CBD5E1>Sit Pose [{GetResolutionProfileKey()}]: None (default fallback)</color>");
                    if (cfgShowDevControls)
                    {
                        string resKeyNow = GetResolutionProfileKey();
                        float resBias = cfgResSitBias.TryGetValue(resKeyNow, out float rbNow) ? rbNow : 0f;
                        if (DrawSlider("Res Y Bias", ref resBias, -0.5f, 0.5f, 0f))
                        {
                            cfgResSitBias[resKeyNow] = resBias;
                            if (hasSitPose)
                            {
                                ApplySitYOffsetDirect(GetSavedSitYOffset(activeSitClipKey));
                                sliderTextBufs.Remove("Sit Y-Off");
                            }
                            SaveConfig();
                        }
                        if (DrawSlider("Win Sit Bias", ref cfgWinSitBias, -0.35f, 0.35f, 0f))
                        {
                            if (hasSitPose && onAppWin)
                            {
                                ApplySitYOffsetDirect(GetSavedSitYOffset(activeSitClipKey));
                                sliderTextBufs.Remove("Sit Y-Off");
                            }
                            SaveConfig();
                        }
                    }
                    GUILayout.BeginHorizontal();
                    bool newFall = DrawToggle(cfgFallOnWindowMax, " Fall & Splat on Window Maximize");
                    if (newFall != cfgFallOnWindowMax) { cfgFallOnWindowMax = newFall; SaveConfig(); }
                    if (GUILayout.Button("Test Fall", GUILayout.Width(74)) && !fallAnimRunning)
                        StartCoroutine(WindowFallAndSplatCo());
                    GUILayout.EndHorizontal();
                    if (cfgShowDevControls)
                    {
                        float sitVal = GetSavedSitYOffset(activeSitClipKey);
                        if (DrawSlider("Sit Y-Off", ref sitVal, -0.5f, 0.5f, 0f))
                        {
                            ApplySitYOffsetDirect(sitVal);
                            SetSavedSitYOffset(activeSitClipKey, sitVal);
                            SaveConfig();
                        }
                        if (hasSitPose)
                        {
                            float spV = GetSavedSitBone(cfgPerSitSpine, activeSitClipKey);
                            if (DrawSlider("Sit Spine", ref spV, -35f, 35f, 0f)) { SetSavedSitBone(cfgPerSitSpine, activeSitClipKey, spV); SaveConfig(); }
                            float llV = GetSavedSitBone(cfgPerSitLLeg, activeSitClipKey);
                            if (DrawSlider("Sit L-Leg", ref llV, -35f, 35f, 0f)) { SetSavedSitBone(cfgPerSitLLeg, activeSitClipKey, llV); SaveConfig(); }
                            float rlV = GetSavedSitBone(cfgPerSitRLeg, activeSitClipKey);
                            if (DrawSlider("Sit R-Leg", ref rlV, -35f, 35f, 0f)) { SetSavedSitBone(cfgPerSitRLeg, activeSitClipKey, rlV); SaveConfig(); }
                            float laV = GetSavedSitBone(cfgPerSitLArm, activeSitClipKey);
                            if (DrawSlider("Sit L-Arm", ref laV, -45f, 45f, 0f)) { SetSavedSitBone(cfgPerSitLArm, activeSitClipKey, laV); SaveConfig(); }
                            float raV = GetSavedSitBone(cfgPerSitRArm, activeSitClipKey);
                            if (DrawSlider("Sit R-Arm", ref raV, -45f, 45f, 0f)) { SetSavedSitBone(cfgPerSitRArm, activeSitClipKey, raV); SaveConfig(); }

                            GUILayout.BeginHorizontal();
                            bool curLH = cfgPerSitLockHead.TryGetValue(activeSitClipKey, out bool lh0) && lh0;
                            bool newLH = DrawToggle(curLH, " Lock Head");
                            if (newLH != curLH) { cfgPerSitLockHead[activeSitClipKey] = newLH; SaveConfig(); }
                            bool curLLF = cfgPerSitLockLFoot.TryGetValue(activeSitClipKey, out bool llf0) && llf0;
                            bool newLLF = DrawToggle(curLLF, " Lock L-Foot");
                            if (newLLF != curLLF) { cfgPerSitLockLFoot[activeSitClipKey] = newLLF; SaveConfig(); }
                            bool curLRF = cfgPerSitLockRFoot.TryGetValue(activeSitClipKey, out bool lrf0) && lrf0;
                            bool newLRF = DrawToggle(curLRF, " Lock R-Foot");
                            if (newLRF != curLRF) { cfgPerSitLockRFoot[activeSitClipKey] = newLRF; SaveConfig(); }
                            GUILayout.EndHorizontal();
                        }
                    }
                }
                bool clipPose = GetSavedSitClip(activeSitClipKey);
                string clipLbl = string.IsNullOrEmpty(activeSitClipKey) ? " Clip Sitting Model Behind Taskbar" : $" Full 2D Clip Behind Taskbar ({activeSitClipKey})";
                bool newClipTb = DrawToggle(clipPose, clipLbl);
                if (newClipTb != clipPose && !string.IsNullOrEmpty(activeSitClipKey))
                {
                    cfgPerSitClip[activeSitClipKey] = newClipTb;
                    SaveConfig();
                }
                if (!clipPose)
                {
                    bool new3d = DrawToggle(cfgEnable3DTaskbarDepth, " 3D Taskbar Depth Slice (hide back skirt behind taskbar)");
                    if (new3d != cfgEnable3DTaskbarDepth) { cfgEnable3DTaskbarDepth = new3d; SaveConfig(); }
                    if (cfgShowDevControls && cfgEnable3DTaskbarDepth && !string.IsNullOrEmpty(activeSitClipKey))
                    {
                        float dzV = GetSavedSitBone(cfgPerSitDepthZ, activeSitClipKey);
                        if (DrawSlider("Taskbar Depth Z", ref dzV, -0.5f, 0.5f, 0f))
                        {
                            SetSavedSitBone(cfgPerSitDepthZ, activeSitClipKey, dzV);
                            SaveConfig();
                        }
                        float dyV = GetSavedSitBone(cfgPerSitDepthYaw, activeSitClipKey);
                        if (DrawSlider("Taskbar Depth Yaw", ref dyV, -35f, 35f, 0f))
                        {
                            SetSavedSitBone(cfgPerSitDepthYaw, activeSitClipKey, dyV);
                            SaveConfig();
                        }
                    }
                }

                bool newSnap = DrawToggle(cfgSnapToTaskbarTop, " Snap Standing to Taskbar Top (outside sitting)");
                if (newSnap != cfgSnapToTaskbarTop) { cfgSnapToTaskbarTop = newSnap; SaveConfig(); }
                if (cfgSnapToTaskbarTop)
                {
                    if (DrawSlider("Stand Y-Off", ref cfgStandYOffset, -0.5f, 0.5f, 0f))
                        SaveConfig();
                }
                bool newFootIK = DrawToggle(cfgAutoFootFloorIK, " Auto Foot Floor IK (flat soles when grounded)");
                if (newFootIK != cfgAutoFootFloorIK) { cfgAutoFootFloorIK = newFootIK; SaveConfig(); }
                bool newStandPulse = DrawToggle(cfgShowStandPulse, " Foot Landing Pulse Line (taskbar detect)");
                if (newStandPulse != cfgShowStandPulse) { cfgShowStandPulse = newStandPulse; SaveConfig(); }
                if (cfgShowDevControls)
                {
                    bool newIKDbg = DrawToggle(cfgShowIKDebugLines, " Show IK Floor Debug Lines (TB/Floor/Soles)");
                    if (newIKDbg != cfgShowIKDebugLines) { cfgShowIKDebugLines = newIKDbg; SaveConfig(); }
                    if (DrawSlider("Foot Pitch", ref cfgFootPitch, -30f, 30f, 0f))
                        SaveConfig();
                }
                GUILayout.EndVertical();

                GUILayout.Space(4);
                GUILayout.BeginVertical("box");
                string activeMk = GetActiveModelKey();
                bool isCatModel = activeMk.IndexOf("TurboGranny", StringComparison.OrdinalIgnoreCase) >= 0;
                DrawSectionHeader(cfgShowDevControls ? $"MODEL POSE & LIMITS ({activeMk})" : "MOUSE REACTIONS", "#6EE7B7");
                bool newNoHeadTrack = DrawToggle(cfgDisableCursorHeadTracking, " Disable Cursor -> Head Tracking");
                if (newNoHeadTrack != cfgDisableCursorHeadTracking)
                {
                    cfgDisableCursorHeadTracking = newNoHeadTrack;
                    ApplyCursorHeadTracking();
                    SaveConfig();
                }
                bool newNoSpineTrack = DrawToggle(cfgDisableCursorSpineTracking, " Disable Cursor -> Torso Tracking (global)");
                if (newNoSpineTrack != cfgDisableCursorSpineTracking)
                {
                    cfgDisableCursorSpineTracking = newNoSpineTrack;
                    ApplyCursorHeadTracking();
                    SaveConfig();
                }
                bool newDisableGroin = DrawToggle(cfgDisableGroinCover, " Disable Groin-Cover Hover Reaction");
                if (newDisableGroin != cfgDisableGroinCover)
                {
                    cfgDisableGroinCover = newDisableGroin;
                    ApplyGroinCoverSetting(GetCurrentAvatarAnimator());
                    SaveConfig();
                }
                if (cfgShowDevControls)
                {
                    float headMaxRot = GetModelHeadMaxRot();
                    if (DrawSlider("Head Rot Max", ref headMaxRot, 0f, 90f, isCatModel ? 22f : 90f))
                    {
                        cfgModelHeadMaxRot[activeMk] = headMaxRot;
                        SaveConfig();
                    }
                    float spineMaxRot = GetModelSpineMaxRot();
                    if (DrawSlider("Spine Rot Max", ref spineMaxRot, 0f, 90f, isCatModel ? 18f : 90f))
                    {
                        cfgModelSpineMaxRot[activeMk] = spineMaxRot;
                        SaveConfig();
                    }
                    float headPitch = GetModelHeadPitch();
                    if (DrawSlider("Head Pitch", ref headPitch, -45f, 45f, isCatModel ? 12f : 0f))
                    {
                        cfgModelHeadPitch[activeMk] = headPitch;
                        SaveConfig();
                    }
                    float headYaw = GetModelHeadYaw();
                    if (DrawSlider("Head Yaw", ref headYaw, -60f, 60f, 0f))
                    {
                        cfgModelHeadYaw[activeMk] = headYaw;
                        SaveConfig();
                    }
                    float headRoll = GetModelHeadRoll();
                    if (DrawSlider("Head Roll", ref headRoll, -45f, 45f, 0f))
                    {
                        cfgModelHeadRoll[activeMk] = headRoll;
                        SaveConfig();
                    }
                    float bodyPitch = GetModelBodyPitch();
                    if (DrawSlider("Body Pitch", ref bodyPitch, -45f, 45f, 0f))
                    {
                        cfgModelBodyPitch[activeMk] = bodyPitch;
                        SaveConfig();
                    }
                    if (coatChains.Count > 0)
                    {
                        if (DrawSlider("Coat Lap Lift", ref cfgCoatLapLift, 0f, 1.5f, 0.85f))
                            SaveConfig();
                    }
                    float armSpread = cfgModelStandArmSpread.TryGetValue(activeMk, out float asv) ? asv : 0f;
                    if (DrawSlider("Arm Spread", ref armSpread, -30f, 30f, 0f))
                    {
                        cfgModelStandArmSpread[activeMk] = armSpread;
                        SaveConfig();
                    }
                }
                GUILayout.EndVertical();

                if (cfgShowDevControls)
                {
                    GUILayout.Space(4);
                    GUILayout.BeginVertical("box");
                    GUILayout.BeginHorizontal();
                    DrawSectionHeader("FACIAL EXPRESSIONS (16x16)", "#F9A8D4");
                    if (GUILayout.Button(manualEyeRow < 0 && manualMouthRow < 0 ? "[Auto]" : "Auto", GUILayout.Width(56)))
                    {
                        manualEyeRow = -1;
                        manualMouthRow = -1;
                        SetFaceAtlasRows(GetCurrentAvatarObject(), 0, 0);
                    }
                    GUILayout.EndHorizontal();
                    GUILayout.Label($"<size=11><color=#CBD5E1>Eyes ({(manualEyeRow < 0 ? "Auto" : manualEyeRow.ToString())}):</color></size>");
                    for (int r0 = 0; r0 < 16; r0 += 8)
                    {
                        GUILayout.BeginHorizontal();
                        for (int ei = r0; ei < r0 + 8; ei++)
                        {
                            if (GUILayout.Button(manualEyeRow == ei ? $"[{ei}]" : ei.ToString(), GUILayout.Height(22)))
                            {
                                manualEyeRow = (manualEyeRow == ei) ? -1 : ei;
                                SetFaceAtlasRows(GetCurrentAvatarObject(), manualEyeRow < 0 ? 0 : manualEyeRow, manualMouthRow, false);
                            }
                        }
                        GUILayout.EndHorizontal();
                    }
                    GUILayout.Label($"<size=11><color=#CBD5E1>Mouth ({(manualMouthRow < 0 ? "Auto" : manualMouthRow.ToString())}):</color></size>");
                    for (int r0 = 0; r0 < 15; r0 += 8)
                    {
                        GUILayout.BeginHorizontal();
                        for (int mi = r0; mi < Mathf.Min(15, r0 + 8); mi++)
                        {
                            if (GUILayout.Button(manualMouthRow == mi ? $"[{mi}]" : mi.ToString(), GUILayout.Height(22)))
                            {
                                manualMouthRow = (manualMouthRow == mi) ? -1 : mi;
                                SetFaceAtlasRows(GetCurrentAvatarObject(), manualEyeRow, manualMouthRow < 0 ? 0 : manualMouthRow, false);
                            }
                        }
                        GUILayout.EndHorizontal();
                    }
                    GUILayout.EndVertical();
                }

                GUILayout.Space(4);
                GUILayout.BeginVertical("box");
                DrawSectionHeader("COLOR CORRECTION", "#FCD34D");
                bool newCC = DrawToggle(cfgEnableColorGrading, " Enable Color Grading");
                if (newCC != cfgEnableColorGrading) { cfgEnableColorGrading = newCC; ApplyColorCorrection(); SaveConfig(); }

                if (DrawSlider("Exposure", ref cfgExposure, -2f, 2f, 0.066f) |
                    DrawSlider("Gamma", ref cfgGamma, -1f, 1f, -0.055f) |
                    DrawSlider("Contrast", ref cfgContrast, -50f, 50f, 10.989f) |
                    DrawSlider("Saturation", ref cfgSaturation, -100f, 100f, 9.89f) |
                    DrawSlider("Vibrance", ref cfgVibrance, -100f, 100f, -50.549f) |
                    DrawSlider("Temperature", ref cfgTemperature, -50f, 50f, 0f) |
                    DrawSlider("Tint", ref cfgTint, -50f, 50f, 0f) |
                    DrawSlider("Light Mult", ref cfgLightMultiplier, 0f, 2.5f, 1f))
                {
                    ApplyColorCorrection();
                    SaveConfig();
                }
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Reset Defaults"))
                {
                    cfgExposure = 0.066f; cfgGamma = -0.055f; cfgContrast = 10.989f; cfgSaturation = 9.89f;
                    cfgVibrance = -50.549f; cfgTemperature = 0f; cfgTint = 0f; cfgLightMultiplier = 1f;
                    sliderTextBufs.Clear();
                    ApplyColorCorrection();
                    SaveConfig();
                }
                if (GUILayout.Button("Reset to Zero"))
                {
                    cfgExposure = 0f; cfgGamma = 0f; cfgContrast = 0f; cfgSaturation = 0f;
                    cfgVibrance = 0f; cfgTemperature = 0f; cfgTint = 0f; cfgLightMultiplier = 1f;
                    sliderTextBufs.Clear();
                    ApplyColorCorrection();
                    SaveConfig();
                }
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();

                GUILayout.Space(4);
                GUILayout.BeginVertical("box");
                DrawSectionHeader("RIM LIGHT (MTOON)", "#F3E8FF");
                bool newRim = DrawToggle(cfgEnableRimLight, " Enable Rim Light");
                if (newRim != cfgEnableRimLight) { cfgEnableRimLight = newRim; ApplyRimLight(); SaveConfig(); }

                if (DrawSlider("Rim Intens", ref cfgRimIntensity, 0f, 3f, 0.404f) |
                    DrawSlider("Rim Reach", ref cfgRimReach, -0.5f, 1.0f, 0.11f) |
                    DrawSlider("Rim Sharp", ref cfgRimSharpness, 0.5f, 12f, 9.22f) |
                    DrawSlider("Rim LitMix", ref cfgRimLightMix, 0f, 1f, 0.5f) |
                    DrawSlider("Rim Red", ref cfgRimR, 0f, 1f, 0.654f) |
                    DrawSlider("Rim Green", ref cfgRimG, 0f, 1f, 0.874f) |
                    DrawSlider("Rim Blue", ref cfgRimB, 0f, 1f, 1f))
                {
                    ApplyRimLight();
                    SaveConfig();
                }
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Reset Defaults"))
                {
                    cfgRimIntensity = 0.404f; cfgRimReach = 0.11f; cfgRimSharpness = 9.22f;
                    cfgRimLightMix = 0.5f; cfgRimR = 0.654f; cfgRimG = 0.874f; cfgRimB = 1f;
                    sliderTextBufs.Clear();
                    ApplyRimLight();
                    SaveConfig();
                }
                if (GUILayout.Button("Reset to Zero"))
                {
                    cfgRimIntensity = 0f; cfgRimReach = 0f; cfgRimSharpness = 4.0f;
                    cfgRimLightMix = 0f; cfgRimR = 1f; cfgRimG = 1f; cfgRimB = 1f;
                    sliderTextBufs.Clear();
                    ApplyRimLight();
                    SaveConfig();
                }
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();

                GUILayout.Space(4);
                GUILayout.BeginVertical("box");
                DrawSectionHeader("BAKED CREASE AO", "#E0E7FF");
                bool newBakedAO = DrawToggle(cfgEnableBakedAO, " Enable Baked Crease AO (instant, Ultra AA safe)");
                if (newBakedAO != cfgEnableBakedAO) { cfgEnableBakedAO = newBakedAO; ApplyBakedAO(true); SaveConfig(); }
                if (cfgEnableBakedAO)
                {
                    if (DrawSlider("AO Strength", ref cfgBakedAOStrength, 0f, 1f, 0.106f))
                    {
                        ApplyBakedAO(true);
                        SaveConfig();
                    }
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("Reset Default"))
                    {
                        cfgBakedAOStrength = 0.106f;
                        sliderTextBufs.Clear();
                        ApplyBakedAO(true);
                        SaveConfig();
                    }
                    if (GUILayout.Button("Reset to Zero"))
                    {
                        cfgBakedAOStrength = 0f;
                        sliderTextBufs.Clear();
                        ApplyBakedAO(true);
                        SaveConfig();
                    }
                    GUILayout.EndHorizontal();
                }
                GUILayout.EndVertical();

                GUILayout.Space(4);
                GUILayout.BeginVertical("box");
                DrawSectionHeader("ANTI-CHEAT & GAME GUARD", "#FDA4AF");
                bool newAC = DrawToggle(cfgAntiCheatGuard, " Anti-Cheat Guard (auto-disable Window Sitting)");
                if (newAC != cfgAntiCheatGuard) { cfgAntiCheatGuard = newAC; SaveConfig(); }
                bool newAH = DrawToggle(cfgAutoHideDuringGames, " Also Auto-Hide During Games");
                if (newAH != cfgAutoHideDuringGames) { cfgAutoHideDuringGames = newAH; SaveConfig(); }
                bool newFs = DrawToggle(cfgAutoHideOnFullscreen, " Auto-Hide on Fullscreen Video/App (same monitor)");
                if (newFs != cfgAutoHideOnFullscreen) { cfgAutoHideOnFullscreen = newFs; SaveConfig(); }
                if (!string.IsNullOrEmpty(activeDetectedGame))
                    GUILayout.Label($"<color=#FDA4AF>  Active game/AC detected: {activeDetectedGame}</color>");
                GUILayout.EndVertical();

                GUILayout.EndScrollView();
            }
            else if (activeTab == 1)
            {
                audioScroll = BeginCleanScrollView(audioScroll, 555f);

                GUILayout.BeginVertical("box");
                DrawSectionHeader("MODEL AUDIO", "#7DD3FC");
                bool newMuteModels = DrawToggle(cfgMuteModels, " Mute Model(s) Voice & Sounds");
                if (newMuteModels != cfgMuteModels) { cfgMuteModels = newMuteModels; ApplyAudioSettings(); SaveConfig(); }
                if (DrawSlider("Model Volume", ref cfgModelVolume, 0f, 1.0f, 0.45f))
                {
                    ApplyAudioSettings();
                    SaveConfig();
                }
                GUILayout.EndVertical();

                GUILayout.Space(4);
                GUILayout.BeginVertical("box");
                DrawSectionHeader("SPEECH BUBBLE & EXPRESSIONS", "#F9A8D4");
                GUILayout.BeginHorizontal();
                bool newBubble = DrawToggle(cfgShowSpeechBubble, " Show EN Bubble + Expressions");
                if (newBubble != cfgShowSpeechBubble) { cfgShowSpeechBubble = newBubble; SaveConfig(); }
                if (GUILayout.Button("Preview", GUILayout.Width(76)))
                {
                    activeSpeechText = "Hey you! Ever seen an alien? 'Cause I have!";
                    speechBubbleTimer = 8.0f;
                }
                GUILayout.EndHorizontal();

                if (DrawSlider("Bubble Y-Off", ref cfgBubbleYOffset, 0f, 300f, 8f) |
                    DrawSlider("Font Size", ref cfgBubbleFontSize, 10f, 36f, 15f) |
                    DrawSlider("Shadow Intens", ref cfgBubbleShadowIntensity, 0f, 1f, 0.75f) |
                    DrawSlider("Shadow Falloff", ref cfgBubbleShadowFalloff, 0f, 6f, 2f))
                {
                    if (speechBubbleTimer < 3f)
                    {
                        if (string.IsNullOrEmpty(activeSpeechText)) activeSpeechText = "Hey you! Ever seen an alien? 'Cause I have!";
                        speechBubbleTimer = 4.0f;
                    }
                    SaveConfig();
                }
                bool newBold = DrawToggle(cfgBubbleBold, " Bold Text (Heavy Line Weight)");
                if (newBold != cfgBubbleBold) { cfgBubbleBold = newBold; SaveConfig(); }
                GUILayout.EndVertical();

                GUILayout.Space(4);
                GUILayout.BeginVertical("box");
                DrawSectionHeader($"STARTUP SOUND (Active: {GetActiveCharacterKey()})", "#6EE7B7");
                bool newMuteStart = DrawToggle(cfgMuteStartupSound, " Mute Startup Sound");
                if (newMuteStart != cfgMuteStartupSound) { cfgMuteStartupSound = newMuteStart; ApplyAudioSettings(); SaveConfig(); }

                if (DrawSlider("Startup Vol", ref cfgStartupVolume, 0f, 1.0f, 0.40f))
                {
                    ApplyAudioSettings();
                    SaveConfig();
                }

                bool newNoPitch = DrawToggle(cfgDisableStartupPitchVar, " Disable Startup Tone/Pitch Variation (lock 1.0x)");
                if (newNoPitch != cfgDisableStartupPitchVar) { cfgDisableStartupPitchVar = newNoPitch; ApplyAudioSettings(); SaveConfig(); }

                DrawDivider();
                DrawStartupAudioRow("Momo", "#FBCFE8", ref cfgStartupAudioMomo, "vo_hero_dm00_*.wav");
                DrawStartupAudioRow("Okarun", "#93C5FD", ref cfgStartupAudioOkarun, "vo_hero_do00_*.wav");
                DrawStartupAudioRow("Turbo", "#FCA5A5", ref cfgStartupAudioTurbo, "vo_hero_do00_*.wav");
                DrawStartupAudioRow("Granny", "#FDE68A", ref cfgStartupAudioCat, "*.wav");

                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Save Paths")) { ApplyAudioSettings(); SaveConfig(); statusMessage = "Saved per-character startup audio"; }
                if (GUILayout.Button("Test Active")) { TestStartupSound(); }
                if (GUILayout.Button("Reset Defaults"))
                {
                    cfgStartupAudioMomo = Path.Combine(cfgCompassRoot, "dandadan_audio", "vo_hero_dm00_home_start01.wav");
                    cfgStartupAudioOkarun = Path.Combine(cfgCompassRoot, "dandadan_audio", "vo_hero_do00_home_start01.wav");
                    cfgStartupAudioTurbo = Path.Combine(cfgCompassRoot, "dandadan_audio", "vo_hero_do00_taunt01.wav");
                    ApplyAudioSettings(); SaveConfig(); statusMessage = "Reset startup audio to #COMPASS defaults";
                }
                GUILayout.EndHorizontal();

                GUILayout.Space(4);
                GUILayout.Label("<color=#CBD5E1>Turbo Okarun Quick Presets:</color>");
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Bummer (taunt01)"))
                {
                    cfgStartupAudioTurbo = Path.Combine(cfgCompassRoot, "dandadan_audio", "vo_hero_do00_taunt01.wav");
                    ApplyAudioSettings(); SaveConfig(); TestStartupSound(cfgStartupAudioTurbo);
                }
                if (GUILayout.Button("Go Home (start02)"))
                {
                    cfgStartupAudioTurbo = Path.Combine(cfgCompassRoot, "dandadan_audio", "vo_hero_do00_game_start02.wav");
                    ApplyAudioSettings(); SaveConfig(); TestStartupSound(cfgStartupAudioTurbo);
                }
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();

                GUILayout.EndScrollView();
            }
            else if (activeTab == 4)
            {
                modelsScroll = BeginCleanScrollView(modelsScroll, 555f);
                GUILayout.BeginVertical("box");
                DrawSectionHeader("QUICK COSTUME & CHARACTER SWITCH", "#F472B6");
                GUILayout.Label("<color=#F9A8D4><b>Momo Ayase</b></color>");
                GUILayout.BeginHorizontal();
                DrawModelSwapCard("Momo Outfit 1", "Momo_Ayase_00.vrm", 132f);
                DrawModelSwapCard("Momo Outfit 2", "Momo_Ayase_01.vrm", 132f);
                DrawModelSwapCard("Momo Outfit 3", "Momo_Ayase_02.vrm", 132f);
                GUILayout.EndHorizontal();

                DrawDivider();
                GUILayout.Label("<color=#A5B4FC><b>Okarun (Normal)</b></color>");
                GUILayout.BeginHorizontal();
                DrawModelSwapCard("Okarun Outfit 1", "Okarun_Normal_00.vrm", 132f);
                DrawModelSwapCard("Okarun Outfit 2", "Okarun_Normal_01.vrm", 132f);
                DrawModelSwapCard("Okarun Outfit 3", "Okarun_Normal_02.vrm", 132f);
                GUILayout.EndHorizontal();

                DrawDivider();
                GUILayout.Label("<color=#FCA5A5><b>Okarun (Turbo Granny Transformed)</b></color>");
                GUILayout.BeginHorizontal();
                DrawModelSwapCard("Okarun TG Outfit 1", "Okarun_Turbo_00.vrm", 132f);
                DrawModelSwapCard("Okarun TG Outfit 2", "Okarun_Turbo_01.vrm", 132f);
                DrawModelSwapCard("Okarun TG Outfit 3", "Okarun_Turbo_02.vrm", 132f);
                GUILayout.EndHorizontal();

                GUILayout.Space(4);
                GUILayout.BeginHorizontal();
                GUILayout.Label("Turbo Mask:", GUILayout.Width(86));
                int newMaskMode = cfgTurboMaskMode;
                if (GUILayout.Toggle(cfgTurboMaskMode == 0, "Full", "Button") && cfgTurboMaskMode != 0) newMaskMode = 0;
                if (GUILayout.Toggle(cfgTurboMaskMode == 1, "Half", "Button") && cfgTurboMaskMode != 1) newMaskMode = 1;
                if (GUILayout.Toggle(cfgTurboMaskMode == 2, "Off", "Button") && cfgTurboMaskMode != 2) newMaskMode = 2;
                if (newMaskMode != cfgTurboMaskMode)
                {
                    cfgTurboMaskMode = newMaskMode;
                    ApplyTurboOkarunAccessoriesToAll();
                    SaveConfig();
                }
                GUILayout.EndHorizontal();

                bool newBackpack = DrawToggle(cfgTurboGrannyBackpack, " Turbo Granny Backpack");
                if (newBackpack != cfgTurboGrannyBackpack)
                {
                    cfgTurboGrannyBackpack = newBackpack;
                    ApplyTurboOkarunAccessoriesToAll();
                    SaveConfig();
                }

                DrawDivider();
                GUILayout.Label("<color=#FDE68A><b>Turbo Granny</b></color>");
                GUILayout.BeginHorizontal();
                string catVrm = Path.Combine(cfgCompassRoot, "vrm_output", "TurboGranny_Cat.vrm");
                if (File.Exists(catVrm)) DrawModelSwapCard("Turbo Granny", "TurboGranny_Cat.vrm", 132f);
                GUILayout.EndHorizontal();

                if (movementKind == "cat" && cfgShowDevControls)
                {
                    GUILayout.Space(4);
                    GUILayout.BeginHorizontal();
                    _catPreviewGrab = DrawToggle(_catPreviewGrab, " Preview Grab Pose");
                    string grabBtnLabel = (_catGrabVariant == 1) ? "Grab 2: Fight" : "Grab 1: Scruff";
                    if (GUILayout.Button(grabBtnLabel, GUILayout.Width(104))) { _catGrabVariant = (_catGrabVariant + 1) % 2; _catPreviewGrab = true; }
                    if (GUILayout.Button("Reset Rot", GUILayout.Width(72)))
                    {
                        if (_catGrabVariant == 1) { cfgCatGrab1RotX = DefaultCatGrab1X; cfgCatGrab1RotY = DefaultCatGrab1Y; cfgCatGrab1RotZ = DefaultCatGrab1Z; }
                        else { cfgCatGrabRotX = DefaultCatGrabX; cfgCatGrabRotY = DefaultCatGrabY; cfgCatGrabRotZ = DefaultCatGrabZ; }
                        SaveConfig();
                    }
                    GUILayout.EndHorizontal();
                    bool grChg;
                    if (_catGrabVariant == 1)
                    {
                        grChg = DrawSlider("Fight Rot X", ref cfgCatGrab1RotX, -180f, 180f, DefaultCatGrab1X);
                        grChg |= DrawSlider("Fight Rot Y", ref cfgCatGrab1RotY, -180f, 180f, DefaultCatGrab1Y);
                        grChg |= DrawSlider("Fight Rot Z", ref cfgCatGrab1RotZ, -180f, 180f, DefaultCatGrab1Z);
                    }
                    else
                    {
                        grChg = DrawSlider("Scruff Rot X", ref cfgCatGrabRotX, -180f, 180f, DefaultCatGrabX);
                        grChg |= DrawSlider("Scruff Rot Y", ref cfgCatGrabRotY, -180f, 180f, DefaultCatGrabY);
                        grChg |= DrawSlider("Scruff Rot Z", ref cfgCatGrabRotZ, -180f, 180f, DefaultCatGrabZ);
                    }
                    if (grChg) SaveConfig();
                }
                else if (!cfgShowDevControls && _catPreviewGrab)
                {
                    _catPreviewGrab = false;
                }
                GUILayout.EndVertical();

                GUILayout.Space(6);
                GUILayout.BeginVertical("box");
                DrawSectionHeader("ACTIVE MODEL MESH / ACCESSORY TOGGLES", "#5EEAD4");
                var currAv = GetCurrentAvatarObject();
                if (currAv != null)
                {
                    var rends = currAv.GetComponentsInChildren<Renderer>(true)
                        .Where(r => r != null && (r is SkinnedMeshRenderer || r is MeshRenderer) &&
                                    r.gameObject.name.IndexOf("BlinkOverlay", StringComparison.OrdinalIgnoreCase) < 0 &&
                                    r.gameObject.name.IndexOf("DandadanSitFlash", StringComparison.OrdinalIgnoreCase) < 0 &&
                                    r.gameObject.name.IndexOf("GhostOutline", StringComparison.OrdinalIgnoreCase) < 0 &&
                                    r.gameObject.name.IndexOf("DandadanBlackOutline", StringComparison.OrdinalIgnoreCase) < 0 &&
                                    r.gameObject.name.IndexOf("TaskbarDepth", StringComparison.OrdinalIgnoreCase) < 0 &&
                                    r.gameObject.name.IndexOf("shadow", StringComparison.OrdinalIgnoreCase) < 0 &&
                                    r.gameObject.name.IndexOf("particle", StringComparison.OrdinalIgnoreCase) < 0 &&
                                    r.gameObject.name.IndexOf("flare", StringComparison.OrdinalIgnoreCase) < 0 &&
                                    !r.gameObject.name.StartsWith("eff_", StringComparison.OrdinalIgnoreCase))
                        .ToList();
                    GUILayout.BeginHorizontal();
                    GUILayout.Label($"Meshes ({rends.Count}):");
                    if (GUILayout.Button("Show All", GUILayout.Width(80)))
                    {
                        foreach (var r in rends) r.enabled = true;
                    }
                    GUILayout.EndHorizontal();

                    foreach (var r in rends)
                    {
                        bool vis = DrawToggle(r.enabled, " " + r.gameObject.name);
                        if (vis != r.enabled) r.enabled = vis;
                    }
                }
                else
                {
                    GUILayout.Label("No active avatar loaded.");
                }
                GUILayout.EndVertical();
                GUILayout.EndScrollView();
            }
            else if (activeTab == 2)
            {
                var anim = GetCurrentAvatarAnimator();
                RefreshMateAnimClips(anim);

                GUILayout.BeginHorizontal();
                if (GUILayout.Toggle(animFilterTab == 4, "#COMPASS", "Button")) animFilterTab = 4;
                if (GUILayout.Toggle(animFilterTab == 0, "Sit", "Button")) animFilterTab = 0;
                if (GUILayout.Toggle(animFilterTab == 1, "Idle", "Button")) animFilterTab = 1;
                if (GUILayout.Toggle(animFilterTab == 2, "Dance", "Button")) animFilterTab = 2;
                if (GUILayout.Toggle(animFilterTab == 3, "All", "Button")) animFilterTab = 3;
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                manualAnimHold = DrawToggle(manualAnimHold, " Hold / Loop");
                if (GUILayout.Button($"Cycle{hkCycleAnim.FormatParen()}", GUILayout.Width(135))) CycleNextAnimation();
                if (GUILayout.Button("Stop / Auto", GUILayout.Width(85))) StopMainCustomAnim();
                GUILayout.EndHorizontal();

                var activeExcl = ActiveExcludedAnims;
                if (activeExcl.Count > 0)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label($"Excluded ({(IsCurrentAvatarMale() ? "Male" : "Female")}): {activeExcl.Count} (click X)");
                    if (GUILayout.Button("Clear", GUILayout.Width(55))) { activeExcl.Clear(); SaveConfig(); }
                    GUILayout.EndHorizontal();
                }

                if (animFilterTab == 4)
                {
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Toggle(!compassAnimCharOkarun, $"Momo ({momoCompassPoses.Count})", "Button")) compassAnimCharOkarun = false;
                    if (GUILayout.Toggle(compassAnimCharOkarun, $"Okarun ({okarunCompassPoses.Count})", "Button")) compassAnimCharOkarun = true;
                    GUILayout.EndHorizontal();

                    var pool = compassAnimCharOkarun ? okarunCompassPoses : momoCompassPoses;

                    animScroll = BeginCleanScrollView(animScroll, 195f);
                    int cols = 2;
                    for (int i = 0; i < pool.Count; i += cols)
                    {
                        bool oddRow = ((i / cols) % 2) == 1;
                        Color rowTint = oddRow ? new Color(0.62f, 0.72f, 0.88f, 1f) : new Color(0.11f, 0.14f, 0.21f, 1f);
                        GUILayout.BeginHorizontal();
                        for (int j = 0; j < cols; j++)
                        {
                            if (i + j < pool.Count)
                            {
                                var clip = pool[i + j];
                                bool isCur = mainCompassRunner.Active && mainCompassRunner.ActiveClip == clip;
                                bool isExcl = activeExcl.Contains(clip.Name);
                                string btnTxt = (isExcl ? "[X] " : (isCur ? "* " : "")) + clip.Name;
                                Color prevRowBg = GUI.backgroundColor;
                                GUI.backgroundColor = isCur ? new Color(0.25f, 0.72f, 0.98f, 1f) : (isExcl ? new Color(0.18f, 0.20f, 0.25f, 0.9f) : rowTint);
                                if (GUILayout.Button(btnTxt, GUILayout.Width(184)))
                                    PlayCompassPose(clip, GetVoicePatternForCompassAnim(clip.Name, compassAnimCharOkarun), manualAnimHold && cfgAutoAnimMode != 1);
                                if (GUILayout.Button(isExcl ? "+" : "X", GUILayout.Width(24)))
                                {
                                    if (isExcl) activeExcl.Remove(clip.Name);
                                    else activeExcl.Add(clip.Name);
                                    SaveConfig();
                                }
                                GUI.backgroundColor = prevRowBg;
                            }
                            else GUILayout.FlexibleSpace();
                        }
                        GUILayout.EndHorizontal();
                    }
                    GUILayout.EndScrollView();

                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Auto Mode:", GUILayout.Width(72));
                    if (GUILayout.Button(cfgAutoAnimMode == 0 ? "[Off]" : "Off")) { cfgAutoAnimMode = 0; SaveConfig(); }
                    if (GUILayout.Button(cfgAutoAnimMode == 1 ? "[Pool]" : "Pool")) { cfgAutoAnimMode = 1; manualAnimHold = false; cfgLastAnimHold = false; poolIdleTimer = 0f; StopMainCustomAnim(); SaveConfig(); }
                    if (GUILayout.Button(cfgAutoAnimMode == 2 ? "[Single]" : "Single")) { cfgAutoAnimMode = 2; ApplyLockedAnimation(); SaveConfig(); }
                    if (GUILayout.Button("Lock This", GUILayout.Width(72))) LockCurrentAnimation();
                    GUILayout.EndHorizontal();

                    GUILayout.BeginHorizontal();
                    bool newVo = DrawToggle(cfgPlayVoiceWithAnim, " JP Voice + EN Bubble");
                    if (newVo != cfgPlayVoiceWithAnim) { cfgPlayVoiceWithAnim = newVo; SaveConfig(); }
                    if (cfgAutoAnimMode == 2 && !string.IsNullOrEmpty(cfgLockedAnimName))
                        GUILayout.Label($"Locked: {cfgLockedAnimName}");
                    GUILayout.EndHorizontal();

                    if (cfgAutoAnimMode == 1)
                    {
                        if (DrawSlider("Non-Idle Freq", ref cfgNonIdleFreq, 0f, 1f, 0.5f))
                            SaveConfig();
                        float estIdle = Mathf.Lerp(180f, 3f, Mathf.Clamp01(cfgNonIdleFreq));
                        GUILayout.Label($"  Idle ~{estIdle:F0}s -> Unique Pool Anim (use X/+ above to edit pool)");
                    }
                }
                else
                {
                    var filtered = GetFilteredMateClips(animFilterTab, true);
                    animScroll = BeginCleanScrollView(animScroll, 215f);
                    int cols = 2;
                    for (int i = 0; i < filtered.Count; i += cols)
                    {
                        bool oddRow = ((i / cols) % 2) == 1;
                        Color rowTint = oddRow ? new Color(0.62f, 0.72f, 0.88f, 1f) : new Color(0.11f, 0.14f, 0.21f, 1f);
                        GUILayout.BeginHorizontal();
                        for (int j = 0; j < cols; j++)
                        {
                            if (i + j < filtered.Count)
                            {
                                var clip = filtered[i + j];
                                bool isCur = mainGraphActive && string.Equals(manualAnimClipName, clip.name, StringComparison.OrdinalIgnoreCase);
                                bool isExcl = activeExcl.Contains(clip.name);
                                string btnTxt = (isExcl ? "[X] " : (isCur ? "* " : "")) + clip.name;
                                Color prevRowBg = GUI.backgroundColor;
                                GUI.backgroundColor = isCur ? new Color(0.25f, 0.72f, 0.98f, 1f) : (isExcl ? new Color(0.18f, 0.20f, 0.25f, 0.9f) : rowTint);
                                if (GUILayout.Button(btnTxt, GUILayout.Width(184)))
                                    PlayClipOnMain(clip, null, manualAnimHold);
                                if (GUILayout.Button(isExcl ? "+" : "X", GUILayout.Width(24)))
                                {
                                    if (isExcl) activeExcl.Remove(clip.name);
                                    else activeExcl.Add(clip.name);
                                    SaveConfig();
                                }
                                GUI.backgroundColor = prevRowBg;
                            }
                            else GUILayout.FlexibleSpace();
                        }
                        GUILayout.EndHorizontal();
                    }
                    GUILayout.EndScrollView();

                    // Quick live Sit Y-Off calibration right under the grid (active whenever sitting on taskbar OR a window!)
                    var whCheck = FindFirstObjectByType<AvatarWindowHandler>();
                    bool isRealTaskbarSit = whCheck != null && GetField(whCheck, "wasSitting") is bool wsNow && wsNow;
                    if (!isRealTaskbarSit)
                    {
                        var animChk = GetCurrentAvatarAnimator();
                        var tbChk = FindFirstObjectByType<AvatarTaskbarController>();
                        if (animChk != null && tbChk != null && GetField(tbChk, "IsSitting") is int isSitHash && animChk.GetBool(isSitHash))
                            isRealTaskbarSit = true;
                    }
                    bool hasSitPoseA = !string.IsNullOrEmpty(activeSitClipKey);
                    GUILayout.Label(!isRealTaskbarSit
                        ? "<color=#FCD34D>Drag avatar onto taskbar first to calibrate real Sit Y-Off</color>"
                        : (hasSitPoseA
                            ? $"Calibrating: {GetActiveModelKey()} / {activeSitClipKey}"
                            : "Sit Pose: None (pick a Sit anim above while sitting)"));
                    if (isRealTaskbarSit)
                    {
                        float sitValA = GetSavedSitYOffset(activeSitClipKey);
                        if (DrawSlider("Sit Y-Off", ref sitValA, -0.5f, 0.5f, 0f))
                        {
                            ApplySitYOffsetDirect(sitValA);
                            SetSavedSitYOffset(activeSitClipKey, sitValA);
                            SaveConfig();
                        }
                    }
                }

                GUILayout.Space(6);
                DrawDivider();
                DrawSectionHeader("TANDEM MOMO + OKARUN CO-ANIMS", "#F3E8FF");
                GUILayout.BeginHorizontal();
                bool newTurbo = DrawToggle(tandemUseTurbo, " Turbo Okarun");
                if (newTurbo != tandemUseTurbo) { tandemUseTurbo = newTurbo; DespawnTandem(); SaveConfig(); }
                bool newKeep = DrawToggle(keepTandemVisible, " Keep On Screen");
                if (newKeep != keepTandemVisible) { keepTandemVisible = newKeep; SaveConfig(); }
                GUILayout.EndHorizontal();
                if (DrawSlider("Spacing", ref tandemOffsetX, -1.5f, 1.5f, 0.72f)) SaveConfig();

                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Co-Anim 1 (20.7s)")) SpawnAndRunTandemCoAnim(0);
                if (GUILayout.Button("Co-Anim 2 (23.4s)")) SpawnAndRunTandemCoAnim(1);
                if (GUILayout.Button("Despawn", GUILayout.Width(72))) DespawnTandem();
                GUILayout.EndHorizontal();
            }
            else
            {
                bool newHk = DrawToggle(cfgEnableGlobalHotkeys, " Enable Global Hotkeys (uncheck for Tray-only mode)");
                if (newHk != cfgEnableGlobalHotkeys)
                {
                    cfgEnableGlobalHotkeys = newHk;
                    SaveConfig();
                    statusMessage = cfgEnableGlobalHotkeys ? "Global Hotkeys ON" : "Global Hotkeys OFF (Tray-only)";
                }
                GUILayout.Space(6);
                GUILayout.BeginVertical("box");
                DrawSectionHeader("GLOBAL HOTKEYS (CLICK TO REBIND)", "#FCD34D");
                if (capturingHotkey != null)
                {
                    GUILayout.Label($"<color=#FDE047><b>Listening for '{capturingHotkey.Label}'...</b> Press Ctrl/Alt/Shift + Key (or F1-F12). Esc = Cancel.</color>");
                    if (!string.IsNullOrEmpty(captureNotice))
                        GUILayout.Label($"<color=#FB7185>{captureNotice}</color>");
                }
                else
                {
                    GUILayout.Label("<color=#CBD5E1>Click any shortcut button to rebind. Saved automatically to INI.</color>");
                }
                GUILayout.Space(4);

                foreach (var hk in GetAllHotkeys())
                {
                    bool isCap = (capturingHotkey == hk);
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(hk.Label, GUILayout.Width(175));
                    Color prevBg = GUI.backgroundColor;
                    if (isCap) GUI.backgroundColor = new Color(0.95f, 0.72f, 0.15f, 1f);
                    else if (hk.Vk == 0) GUI.backgroundColor = new Color(0.45f, 0.48f, 0.55f, 1f);
                    string btnText = isCap ? ">> Press Keys... <<" : hk.Format();
                    if (GUILayout.Button(btnText, GUILayout.Width(160)))
                        BeginHotkeyCapture(hk);
                    GUI.backgroundColor = prevBg;

                    if (GUILayout.Button("Clear", GUILayout.Width(48)))
                    {
                        if (capturingHotkey == hk) { capturingHotkey = null; captureNotice = ""; }
                        hk.Clear();
                        SaveConfig();
                        statusMessage = $"Unbound '{hk.Label}'";
                    }
                    if (GUILayout.Button("R", GUILayout.Width(24)))
                    {
                        if (capturingHotkey == hk) { capturingHotkey = null; captureNotice = ""; }
                        hk.ResetToDefault();
                        SaveConfig();
                        statusMessage = $"Reset '{hk.Label}' -> {hk.Format()}";
                    }
                    GUILayout.EndHorizontal();
                }

                GUILayout.Space(4);
                if (GUILayout.Button("Reset All Hotkeys to Defaults"))
                {
                    capturingHotkey = null;
                    captureNotice = "";
                    foreach (var hk in GetAllHotkeys()) hk.ResetToDefault();
                    SaveConfig();
                    statusMessage = "All hotkeys reset to defaults";
                }
                GUILayout.EndVertical();

                GUILayout.Space(8);
                GUILayout.BeginVertical("box");
                DrawSectionHeader("QUICK ACTIONS", "#67E8F9");
                if (GUILayout.Button(avatarHidden ? $"Show Avatar{hkHide.FormatParen()}" : $"Hide Avatar{hkHide.FormatParen()}")) ToggleHideAvatar();
                if (GUILayout.Button(avatarFrozen ? $"Unfreeze Frame{hkFreeze.FormatParen()}" : $"Freeze Frame{hkFreeze.FormatParen()}")) ToggleFreezeFrame();
                if (GUILayout.Button($"Cycle Next Animation{hkCycleAnim.FormatParen()}")) CycleNextAnimation();
                if (GUILayout.Button($"Move to Next Monitor{hkNextMon.FormatParen()}")) MoveToNextMonitor();
                if (GUILayout.Button($"Restart MateEngine{hkRestart.FormatParen()}")) RestartApp();
                GUILayout.EndVertical();

                DrawDivider();
                DrawSectionHeader("MATEENGINE BUILT-IN CONTROLS", "#E2E8F0");
                GUILayout.Label("Scroll on character  ->  Scale avatar size");
                GUILayout.Label("Drag character       ->  Move / sit on window");
                GUILayout.Label("Right-click tray     ->  All tray & mod toggles");
            }

            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            GUILayout.Label($"<color=#F1F5F9>{statusMessage}</color>", GUILayout.Width(190));
            GUILayout.FlexibleSpace();
            GUILayout.Label($"<color=#CBD5E1>{PluginVersion}</color>", GUILayout.Width(40));
            if (GUILayout.Button("Config", GUILayout.Width(58))) OpenInNotepad(cfgPath);
            if (GUILayout.Button("Log", GUILayout.Width(42)))
                OpenInNotepad(Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? ".", "DandadanMatePlugin.log"));
            if (GUILayout.Button("Feedback", GUILayout.Width(72)))
            {
                try { Process.Start(new ProcessStartInfo { FileName = "https://github.com/BeyondSmash/mate-engine-ddd/issues", UseShellExecute = true }); }
                catch { }
            }
            GUILayout.EndHorizontal();
            GUI.backgroundColor = savedWinBg;
            GUI.contentColor = savedWinContent;
            GUI.DragWindow(new Rect(0, 0, 10000, 38));
        }

        private void OpenInNotepad(string file)
        {
            try
            {
                if (!File.Exists(file)) { statusMessage = "File not found: " + Path.GetFileName(file); return; }
                Process.Start(new ProcessStartInfo { FileName = Path.Combine(Environment.SystemDirectory, "notepad.exe"), Arguments = $"\"{file}\"" });
            }
            catch (Exception ex) { DandadanBootstrap.Log($"Open file failed: {ex.Message}"); }
        }

        private void DrawStartupAudioRow(string label, string hexColor, ref string path, string wavPattern)
        {
            string shortName = string.IsNullOrEmpty(path) ? "(default)" : Path.GetFileName(path);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"<color={hexColor}><b>{label}:</b></color> {shortName}", GUILayout.Width(310));
            if (GUILayout.Button("<", GUILayout.Width(26)))
                CycleStartupWav(ref path, wavPattern, -1);
            if (GUILayout.Button(">", GUILayout.Width(26)))
                CycleStartupWav(ref path, wavPattern, +1);
            if (GUILayout.Button("Test", GUILayout.Width(48)))
            {
                ApplyAudioSettings();
                SaveConfig();
                TestStartupSound(path);
            }
            GUILayout.EndHorizontal();

            // Display compact relative path (e.g. dandadan_audio\vo_hero_dm00_home_start01.wav) when inside workspace so the full filename is always visible & editable; full absolute paths still work!
            string rootPrefix = cfgCompassRoot.TrimEnd('\\', '/') + "\\";
            string displayPath = path ?? "";
            bool isRel = displayPath.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase);
            if (isRel) displayPath = displayPath.Substring(rootPrefix.Length);

            string edited = GUILayout.TextField(displayPath, GUILayout.Width(415));
            if (edited != displayPath)
            {
                string trimmed = edited.Trim();
                if (!string.IsNullOrEmpty(trimmed) && !Path.IsPathRooted(trimmed))
                    path = Path.Combine(cfgCompassRoot, trimmed);
                else
                    path = trimmed;
            }
            GUILayout.Space(4);
        }

        private void CycleStartupWav(ref string path, string pattern, int dir)
        {
            try
            {
                string audioDir = Path.Combine(cfgCompassRoot, "dandadan_audio");
                if (!Directory.Exists(audioDir)) return;
                var files = Directory.GetFiles(audioDir, pattern).OrderBy(x => x).ToList();
                if (files.Count == 0) return;
                string curPath = path;
                int idx = files.FindIndex(f => string.Equals(f, curPath, StringComparison.OrdinalIgnoreCase));
                int next = idx < 0 ? 0 : (idx + dir + files.Count) % files.Count;
                path = files[next];
                ApplyAudioSettings();
                SaveConfig();
                TestStartupSound(path);
            }
            catch { }
        }

        private bool DrawSlider(string label, ref float val, float min, float max, float defaultVal)
        {
            if (!sliderTextBufs.ContainsKey(label))
                sliderTextBufs[label] = val.ToString("0.###", CultureInfo.InvariantCulture);

            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(88));
            float clamped = Mathf.Clamp(val, min, max);
            Color prevSliderBg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.55f, 0.85f, 1.0f, 1.0f);
            float next = GUILayout.HorizontalSlider(clamped, min, max);
            GUI.backgroundColor = prevSliderBg;
            string buf = sliderTextBufs[label];
            string nextBuf = GUILayout.TextField(buf, GUILayout.Width(58));
            bool reset = GUILayout.Button("R", GUILayout.Width(24));
            GUILayout.EndHorizontal();

            if (reset)
            {
                bool changed = Mathf.Abs(val - defaultVal) > 0.0001f;
                val = defaultVal;
                sliderTextBufs[label] = val.ToString("0.###", CultureInfo.InvariantCulture);
                return changed;
            }
            if (Mathf.Abs(next - clamped) > 0.0005f)
            {
                val = (float)Math.Round(next, 3);
                sliderTextBufs[label] = val.ToString("0.###", CultureInfo.InvariantCulture);
                return true;
            }
            if (nextBuf != buf)
            {
                sliderTextBufs[label] = nextBuf;
                if (float.TryParse(nextBuf, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed))
                {
                    if (Mathf.Abs(parsed - val) > 0.0001f)
                    {
                        val = parsed;
                        return true;
                    }
                }
            }
            return false;
        }
    }

    public class FlatOpacityCameraEffect : MonoBehaviour
    {
        public float Opacity = 1.0f;
        public float ClipBottomPx = 0f;
        public int RenderHits = 0;
        private Material blitMat;
        private bool initTried = false;

        private void EnsureMat()
        {
            if (initTried) return;
            initTried = true;
            var sh = Shader.Find("Sprites/Default");
            if (sh == null) sh = Shader.Find("UI/Default");
            if (sh != null)
            {
                blitMat = new Material(sh);
                blitMat.hideFlags = HideFlags.HideAndDontSave;
                DandadanBootstrap.Log($"FlatOpacityCameraEffect initialized with shader: {sh.name}");
            }
            else
            {
                DandadanBootstrap.Log("FlatOpacityCameraEffect: no Sprites/Default or UI/Default shader found");
            }
        }

        private void OnRenderImage(RenderTexture src, RenderTexture dest)
        {
            RenderHits++;
            bool doOpacity = Opacity < 0.99f;
            bool doClip = ClipBottomPx > 1f;

            if (!doOpacity && !doClip)
            {
                Graphics.Blit(src, dest);
                return;
            }

            if (doOpacity)
            {
                EnsureMat();
                if (blitMat != null)
                {
                    RenderTexture prev = RenderTexture.active;
                    RenderTexture.active = dest;
                    GL.Clear(false, true, Color.clear);
                    RenderTexture.active = prev;
                    blitMat.color = new Color(1f, 1f, 1f, Mathf.Clamp(Opacity, 0.05f, 1f));
                    Graphics.Blit(src, dest, blitMat);
                }
                else
                {
                    Graphics.Blit(src, dest);
                }
            }
            else
            {
                Graphics.Blit(src, dest);
            }

            if (doClip)
            {
                int h = dest != null ? dest.height : Screen.height;
                int w = dest != null ? dest.width : Screen.width;
                int clipH = Mathf.Clamp(Mathf.RoundToInt(ClipBottomPx * ((float)h / Mathf.Max(1, Screen.height))), 0, h);
                if (clipH > 0)
                {
                    RenderTexture prev = RenderTexture.active;
                    RenderTexture.active = dest;
                    GL.Viewport(new Rect(0, 0, w, clipH));
                    GL.Clear(false, true, Color.clear);
                    GL.Viewport(new Rect(0, 0, w, h));
                    RenderTexture.active = prev;
                }
            }
        }

        private void OnDestroy()
        {
            if (blitMat != null) Destroy(blitMat);
        }
    }
}
