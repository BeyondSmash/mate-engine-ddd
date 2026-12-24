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
        private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder lpClassName, int nMaxCount);
        [DllImport("user32.dll")]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);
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

        private const int VK_CONTROL = 0x11;
        private const int VK_MENU = 0x12; // Alt
        private const int VK_M = 0x4D;
        private const int VK_V = 0x56;
        private const int VK_N = 0x4E;
        private const int VK_R = 0x52;
        private const int VK_F = 0x46;
        private const int VK_A = 0x41;

        private bool prevComboM = false;
        private bool prevComboH = false;
        private bool prevComboN = false;
        private bool prevComboR = false;
        private bool prevComboF = false;
        private bool prevComboA = false;
        private bool avatarFrozen = false;
        private float blinkHoldTimer = 0f;
        private bool blinkSuppressUntilReset = false;
        private float cfgBlinkMaxHold = 0.095f; // ~95ms crisp anime blink hold, counted from when the eyes visibly close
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
        private bool cfgEnableColorGrading = false;
        private float cfgExposure = 0f;
        private float cfgGamma = 0f;
        private float cfgContrast = 0f;
        private float cfgSaturation = 0f;
        private float cfgVibrance = 0f;
        private float cfgTemperature = 0f;
        private float cfgTint = 0f;
        private float cfgLightMultiplier = 1f;
        private bool cfgRandomCompassAnims = false;
        private float cfgRandomAnimInterval = 60f;
        private bool cfgPlayVoiceWithAnim = true;
        private string cfgCompassRoot = @"C:\Users\Beyon\OneDrive\Documents\DDD_CompassGame";
        private bool cfgAntiCheatGuard = true;
        private bool cfgAutoHideDuringGames = false;
        private bool cfgAutoHideOnFullscreen = true;
        private bool hiddenByFullscreen = false;
        private float fullscreenCheckTimer = 0f;
        private string cfgExtraGameProcesses = "";

        // Rim Light settings (VRM MToon shader)
        private bool cfgEnableRimLight = false;
        private float cfgRimIntensity = 0.8f;
        private float cfgRimReach = 0.15f;
        private float cfgRimSharpness = 4.0f;
        // Dynamic Ambient Occlusion (PostProcessing SAO — works with Ultra MSAA!)
        private bool cfgEnableBakedAO = true;
        private float cfgBakedAOStrength = 0.55f;
        private readonly Dictionary<Texture2D, Color32[]> origBakedBaseTextures = new Dictionary<Texture2D, Color32[]>();
        private readonly Dictionary<Texture2D, Texture2D> compositeAOTextures = new Dictionary<Texture2D, Texture2D>();
        private readonly Dictionary<string, byte[]> cachedAOMapBytes = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        private string lastAppliedAOModelKey = "";
        private int lastAppliedAOAvatarId = 0;

        private bool cfgEnableDynamicAO = false;
        private int cfgAOMode = 1; // 1 = SAO (MSAA-compatible, default!), 0 = MSVO (non-MSAA only)
        private float cfgAOIntensity = 1.8f;
        private float cfgAOThickness = 2.0f;
        private float cfgAORadius = 0.28f;
        private float cfgAODirectLight = 0.35f;
        private float cfgAOR = 0.14f;
        private float cfgAOG = 0.10f;
        private float cfgAOB = 0.18f;
        private float cfgRimLightMix = 0.5f;
        private float cfgRimR = 1.0f;
        private float cfgRimG = 1.0f;
        private float cfgRimB = 1.0f;
        private float cfgModelOpacity = 1.0f;
        private bool cfgHoverGhostOutline = false;
        private float cfgHoverGhostStroke = 0.22f;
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
        private float cfgCoatLapLift = 0.85f;
        private float cfgMinAvatarScale = 0.08f;
        private float cfgMaxAvatarScale = 3.0f;
        private int cfgOpacityMode = 0; // 0=Flattened 2D (DWM), 1=3D Depth-Sorted, 2=3D Soft Blend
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
        private bool cfgDisableStartupPitchVar = false;
        private string cfgCustomStartupAudio = "";
        private string cfgStartupAudioMomo = @"C:\Users\Beyon\OneDrive\Documents\DDD_CompassGame\dandadan_audio\vo_hero_dm00_home_start01.wav";
        private string cfgStartupAudioOkarun = @"C:\Users\Beyon\OneDrive\Documents\DDD_CompassGame\dandadan_audio\vo_hero_do00_home_start01.wav";
        private string cfgStartupAudioTurbo = @"C:\Users\Beyon\OneDrive\Documents\DDD_CompassGame\dandadan_audio\vo_hero_do00_taunt01.wav";
        private string cfgStartupAudioCat = "";
        private float cfgStartupVolume = 0.40f;
        private bool cfgMuteModels = false;
        private float cfgModelVolume = 0.45f;
        private bool cfgEnableGlobalHotkeys = true;
        private float cfgSitYOffset = 0f;
        private float cfgRefTaskbarWorldY = float.NaN;
        private bool cfgHasSavedSitYOffset = false;
        private Dictionary<string, float> cfgPerSitYOffsets = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, float> cfgResSitBias = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private float cfgWinSitBias = 0f;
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
        private float cfgBigHandFill = 0.22f;  // see-through centre opacity
        private float cfgBigHandGlow = 0.6f;   // halo strength
        private float cfgBigHandRim = 0.75f;   // inner Fresnel rim intensity
        private PsychicHand leftBigHand;
        private PsychicHand rightBigHand;
        private bool bigHandLoadFailed = false;
        private float bigHandShowLerp = 0f;
        private bool cfgShowSpeechBubble = true;
        private float cfgBubbleYOffset = -40f;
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

        private string statusMessage = "Ready (Ctrl+Alt+M: Panel | Ctrl+Alt+V: Hide | Ctrl+Alt+N: Next Monitor)";

        private static readonly string[] MaleKeywords = { "okarun", "evileye", "cm00", "at00", "jiji", "male" };
        private static readonly HashSet<string> DefaultAntiCheatAndGames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "vgc", "VALORANT-Win64-Shipping", "EasyAntiCheat", "EasyAntiCheat_EOS",
            "BEService", "BEDaisy", "EAAntiCheat.GameService", "FaceitService",
            "FortniteClient-Win64-Shipping", "cs2", "r5apex", "Overwatch",
            "League of Legends", "RainbowSix", "TslGame", "helldivers2",
            "Marvel-Win64-Shipping", "ELDENRING", "cod", "ModernWarfare",
        };

        private void Awake()
        {
            Instance = this;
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

        private void LoadConfig()
        {
            try
            {
                if (!File.Exists(cfgPath)) { SaveConfig(); return; }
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
                        case "WinSitBias": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgWinSitBias); break;
                        case "FallOnWindowMax": bool.TryParse(v, out cfgFallOnWindowMax); break;
                        case "FootPitch": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgFootPitch); break;
                        case "AutoFootFloorIK": bool.TryParse(v, out cfgAutoFootFloorIK); break;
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
                        case "BigHandSize": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgBigHandSize); break;
                        case "BigHandFill": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgBigHandFill); break;
                        case "BigHandGlow": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgBigHandGlow); break;
                        case "BigHandRim": float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out cfgBigHandRim); break;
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
                    $"SitYOffset={cfgSitYOffset.ToString(CultureInfo.InvariantCulture)}",
                    $"RefTaskbarWorldY={(float.IsNaN(cfgRefTaskbarWorldY) ? "" : cfgRefTaskbarWorldY.ToString(CultureInfo.InvariantCulture))}",
                    $"SnapToTaskbarTop={cfgSnapToTaskbarTop}",
                    $"ClipBehindTaskbar={cfgClipBehindTaskbar}",
                    $"Enable3DTaskbarDepth={cfgEnable3DTaskbarDepth}",
                    $"StandYOffset={cfgStandYOffset.ToString(CultureInfo.InvariantCulture)}",
                    $"WinSitBias={cfgWinSitBias.ToString(CultureInfo.InvariantCulture)}",
                    $"FallOnWindowMax={cfgFallOnWindowMax}",
                    $"FootPitch={cfgFootPitch.ToString(CultureInfo.InvariantCulture)}",
                    $"AutoFootFloorIK={cfgAutoFootFloorIK}",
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
                    $"BigHandSize={cfgBigHandSize.ToString(CultureInfo.InvariantCulture)}",
                    $"BigHandFill={cfgBigHandFill.ToString(CultureInfo.InvariantCulture)}",
                    $"BigHandGlow={cfgBigHandGlow.ToString(CultureInfo.InvariantCulture)}",
                    $"BigHandRim={cfgBigHandRim.ToString(CultureInfo.InvariantCulture)}",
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
                    var nextMonItem = ("Move to Next Monitor (Ctrl+Alt+N)", (Action)(() => MoveToNextMonitor()));
                    if (mainMonIdx >= 0) list.Insert(mainMonIdx + 1, nextMonItem);
                    else list.Insert(0, nextMonItem);

                    int quitIdx = list.FindIndex(item => item.Item1 != null && item.Item1.IndexOf("Quit", StringComparison.OrdinalIgnoreCase) >= 0);
                    var extras = new List<(string, Action)>
                    {
                        ("Dandadan Controls (Ctrl+Alt+M)", () => showWindow = !showWindow),
                        (avatarHidden ? "Show Avatar (Ctrl+Alt+V)" : "Hide Avatar (Ctrl+Alt+V)", () => ToggleHideAvatar()),
                        (avatarFrozen ? "Unfreeze Frame (Ctrl+Alt+F)" : "Freeze Frame (Ctrl+Alt+F)", () => ToggleFreezeFrame()),
                        ("Cycle Animation (Ctrl+Alt+A)", () => CycleNextAnimation()),
                        (cfgEnableGlobalHotkeys ? "[ON] Global Hotkeys (Click to Disable)" : "[OFF] Global Hotkeys (Click to Enable)", () => { cfgEnableGlobalHotkeys = !cfgEnableGlobalHotkeys; SaveConfig(); statusMessage = cfgEnableGlobalHotkeys ? "Global Hotkeys ON" : "Global Hotkeys OFF (Tray-only)"; }),
                        ("Restart MateEngine (Ctrl+Alt+R)", () => RestartApp()),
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
            if (fallAnimRunning) return;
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
                float curS = mr.localScale.x;
                float clampedS = Mathf.Clamp(curS, lo, hi);
                if (Mathf.Abs(clampedS - curS) > 0.001f)
                    mr.localScale = Vector3.one * clampedS;
                else if (targetClamped > 0.04f && sl != null && Mathf.Abs(sl.value - targetClamped) < 0.01f && Mathf.Abs(curS - targetClamped) > 0.03f)
                    mr.localScale = Vector3.one * targetClamped;

                if (GetField(cachedScaleCtrl, "currentModel") is GameObject cm && cm != null && cm.transform != mr)
                {
                    if (Mathf.Abs(cm.transform.localScale.x - 1f) > 0.001f)
                        cm.transform.localScale = Vector3.one;
                }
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

                // Locate baked AO map for this model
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
                        // Skip eyes/mouth/blink materials so facial expressions stay 100% crisp
                        string mn = m.name.ToLowerInvariant();
                        if (mn.Contains("eye") || mn.Contains("mouth") || mn.Contains("blink") || mn.Contains("glass")) continue;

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
            statusMessage = avatarHidden ? "Avatar Hidden (Ctrl+Alt+V to show)" : "Avatar Visible";
        }

        private void ToggleFreezeFrame()
        {
            avatarFrozen = !avatarFrozen;
            ApplyFreezeState();
            statusMessage = avatarFrozen ? "Frame Frozen (Ctrl+Alt+F to unfreeze)" : "Animation Resumed";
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

        private void PlayCompassPose(CompassPoseClip clip, string optionalWavPattern = null, bool loop = false)
        {
            if (clip == null) return;
            StopMainCustomAnim(false);
            // Recreate HumanPoseHandler cleanly in case a prior PlayableGraph.Destroy() invalidated the native stream
            mainCompassRunner.ResetCache();
            var anim = GetCurrentAvatarAnimator();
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
            StopMainCustomAnim(false);

            mainGraph = PlayableGraph.Create("CompassMainAnim");
            mainGraph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            var output = AnimationPlayableOutput.Create(mainGraph, "AnimOut", anim);
            var playable = AnimationClipPlayable.Create(mainGraph, clip);
            playable.SetApplyFootIK(false);
            output.SetSourcePlayable(playable);
            mainGraph.Play();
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

        private void StopMainCustomAnim(bool clearSavedAnim = true)
        {
            bool destroyedGraph = false;
            if (mainGraphActive && mainGraph.IsValid()) { mainGraph.Destroy(); destroyedGraph = true; }
            mainGraphActive = false;
            mainClipRemaining = 0f;
            manualAnimClipName = "";
            mainCompassRunner.Stop();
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
                string wavPat = compassAnimCharOkarun ? "vo_hero_do00_reaction*.wav" : "vo_hero_dm00_reaction*.wav";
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

        private float GetScaleBaseSitComp(string sitClipKey) => 0f;

        private float GetSavedSitYOffset(string sitClipKey)
        {
            float bias = GetResSitBias() + GetWinYCompensation() + GetScaleBaseSitComp(sitClipKey);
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
                return 0.08f + bias;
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
            float baseVal = val - GetResSitBias() - GetWinYCompensation() - GetScaleBaseSitComp(sitClipKey);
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

        private void SetFaceAtlasRows(GameObject currAvatar, int eyeRow, int mouthRow)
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
                    if (mn.Contains("face_eyes") && !mn.Contains("closed") && eyeRow >= 0)
                    {
                        float offY = -eyeRow / 16f;
                        if (m.HasProperty("_MainTex_ST")) m.SetVector("_MainTex_ST", new Vector4(1f, 1f, 0f, offY));
                        if (m.HasProperty("_ShadeTexture_ST")) m.SetVector("_ShadeTexture_ST", new Vector4(1f, 1f, 0f, offY));
                        if (m.HasProperty("_MainTex")) m.SetTextureOffset("_MainTex", new Vector2(0f, offY));
                        if (m.HasProperty("_ShadeTexture")) m.SetTextureOffset("_ShadeTexture", new Vector2(0f, offY));
                    }
                    else if (mn.Contains("face_mouth") && mouthRow >= 0)
                    {
                        float offY = -mouthRow / 16f;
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
                SetFaceAtlasRows(currAvatar, manualEyeRow, manualMouthRow);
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
            if (isMomo && cfgAutoBigHands && mainCompassRunner != null && mainCompassRunner.Active && !string.IsNullOrEmpty(manualAnimClipName))
            {
                string cn = manualAnimClipName.ToLowerInvariant();
                if (cn.Contains("attack") || cn.Contains("hs") || cn.Contains("skill") || cn.Contains("ability") || cn.Contains("win") || cn.Contains("pose") || cn.Contains("appeal"))
                    psychicAnimPlaying = true;
            }

            bool wantHands = isMomo && startupRevealed && !avatarHidden && !hiddenByFullscreen && (cfgShowBigHands || psychicAnimPlaying);
            float targetLerp = wantHands ? 1f : 0f;
            bigHandShowLerp = Mathf.MoveTowards(bigHandShowLerp, targetLerp, Time.deltaTime * 4.5f);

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
            float smooth = bigHandShowLerp * bigHandShowLerp * (3f - 2f * bigHandShowLerp);
            PsychicHand.SetLook(cfgBigHandFill, cfgBigHandGlow, cfgBigHandRim, smooth, 0.88f + 0.12f * Mathf.Sin(t * 2.6f));
            var anim = GetCurrentAvatarAnimator();
            PlaceBigHand(leftBigHand, currAvatar, anim, HumanBodyBones.LeftUpperArm, -1f, t, smooth, cam);
            PlaceBigHand(rightBigHand, currAvatar, anim, HumanBodyBones.RightUpperArm, 1f, t + 0.7f, smooth, cam);
        }

        // Deliberately not parented to the avatar: the avatar-wide rim/outline/opacity loops would overwrite its materials.
        private void PlaceBigHand(PsychicHand hand, GameObject avatar, Animator anim, HumanBodyBones shoulder, float side, float t, float show, Camera cam)
        {
            if (!hand.Root.activeSelf) hand.Root.SetActive(true);
            var bone = anim != null && anim.isHuman ? anim.GetBoneTransform(shoulder) : null;
            var tr = hand.Root.transform;
            var av = avatar.transform;
            tr.position = bone != null ? bone.position : av.TransformPoint(new Vector3(side * 0.12f, 1.25f, 0f));
            tr.rotation = av.rotation * Quaternion.Euler(Mathf.Sin(t * 1.3f) * 2.5f, Mathf.Sin(t * 0.9f) * 3f, side * Mathf.Sin(t * 1.7f) * 2.5f);
            tr.localScale = Vector3.one * (av.lossyScale.y * cfgBigHandSize * Mathf.Lerp(0.55f, 1f, show));
            hand.AimAt(cam);
        }

        private bool CaptureSessionState()
        {
            if (!sessionRestored) return false;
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
                    if (GetCurrentMonitorInfoEx(out RECT chkMon, out RECT chkWork, out int _))
                    {
                        float maxAllowedY = ComputeMaxAllowedWinY(Mathf.Max(1, wr.Bottom - wr.Top), chkWork.Bottom);
                        if ((!float.IsNaN(maxAllowedY) && wr.Top > maxAllowedY + 14f) || wr.Top > chkWork.Bottom - 200)
                            belowFloor = true;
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
                    if (GetField(sc, "targetSize") is float ts && ts > 0.05f) curS = ts;
                    else if (GetField(sc, "modelRoot") is Transform mr && mr != null && mr.localScale.x > 0.05f) curS = mr.localScale.x;
                    else if (GetCurrentAvatarObject() != null) curS = GetCurrentAvatarObject().transform.localScale.x;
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

        private float ComputeMaxAllowedWinY(int winH, int workBottom)
        {
            var av = GetCurrentAvatarObject();
            var anim = GetCurrentAvatarAnimator();
            var cam = Camera.main;
            if (av == null || anim == null || cam == null) return float.NaN;

            bool isSitting = cfgSavedWasSitting || !string.IsNullOrEmpty(activeSitClipKey);
            if (isSitting)
            {
                string poseName = !string.IsNullOrEmpty(activeSitClipKey) ? activeSitClipKey : cfgSavedSitClipName;
                return ComputeFallTaskbarY(av, anim, winH, workBottom, poseName, float.NaN);
            }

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
            footWorld.y -= 0.04f * sc;
            Vector3 sp = cam.WorldToScreenPoint(footWorld);
            if (sp.z <= 0.01f) return float.NaN;
            float fromTop = (cam.pixelHeight - sp.y) * ((float)winH / Mathf.Max(1, cam.pixelHeight));
            return workBottom - fromTop;
        }

        private void ClampWindowAboveTaskbarFloor(string tag, bool updateSaved)
        {
            IntPtr hwnd = GetUnityHwnd();
            if (hwnd == IntPtr.Zero || !GetWindowRect(hwnd, out RECT wr)) return;
            if (!GetCurrentMonitorInfoEx(out RECT mon, out RECT work, out int mIdx)) return;
            int winW = Mathf.Max(1, wr.Right - wr.Left);
            int winH = Mathf.Max(1, wr.Bottom - wr.Top);
            float maxWinY = ComputeMaxAllowedWinY(winH, work.Bottom);
            if (float.IsNaN(maxWinY)) return;

            if (wr.Top > maxWinY + 4f)
            {
                int clampedY = Mathf.RoundToInt(maxWinY);
                MoveWindow(hwnd, wr.Left, clampedY, winW, winH, true);
                DandadanBootstrap.Log($"StartupFloorClamp[{tag}]: winY {wr.Top} -> {clampedY} (maxWinY={maxWinY:F0}, workBottom={work.Bottom}, sit={cfgSavedWasSitting || !string.IsNullOrEmpty(activeSitClipKey)})");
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

        private float ComputeFallTaskbarY(GameObject av, Animator anim, int winH, int workBottom, string poseName, float fallbackY)
        {
            var cam = Camera.main;
            if (cam == null || av == null || anim == null) return fallbackY;
            Vector3 seatWorld = av.transform.position;
            if (anim.isHuman)
            {
                Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips);
                if (hips != null) seatWorld = hips.position;
            }
            // Shift seat point down from hip center toward actual sitting contact (~9cm * scale),
            // plus pose-specific saved SitYOffset (negative = raise avatar -> lower targetY)
            float sc = Mathf.Max(0.2f, av.transform.lossyScale.y);
            float poseOff = !string.IsNullOrEmpty(poseName) ? GetSavedSitYOffset(poseName) : 0f;
            seatWorld.y -= 0.09f * sc;
            seatWorld.y += poseOff * sc;
            Vector3 screenPt = cam.WorldToScreenPoint(seatWorld);
            if (screenPt.z <= 0.01f) return fallbackY;
            float fromTop = (cam.pixelHeight - screenPt.y) * ((float)winH / Mathf.Max(1, cam.pixelHeight));
            return workBottom - fromTop;
        }

        private IEnumerator WindowFallAndSplatCo()
        {
            if (fallAnimRunning) yield break;
            fallAnimRunning = true;
            var av = GetCurrentAvatarObject();
            var anim = GetCurrentAvatarAnimator();
            IntPtr hwnd = GetUnityHwnd();
            Vector3 origScale = av != null ? av.transform.localScale : Vector3.one;
            string prevSavedAnim = cfgLastAnimName;
            bool prevSavedCompass = cfgLastAnimIsCompass;
            try
            {
                if (av == null || anim == null || hwnd == IntPtr.Zero || !GetWindowRect(hwnd, out RECT wr))
                    yield break;

                // 1. Release window sitting + play surprised reaction voice
                foreach (var wh in FindObjectsByType<AvatarWindowHandler>(FindObjectsSortMode.None))
                {
                    if (wh != null)
                        wh.GetType().GetMethod("ForceExitWindowSitting", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(wh, null);
                }
                if (cfgPlayVoiceWithAnim)
                {
                    string ck = GetActiveCharacterKey();
                    if (ck == "momo") TryPlayWav("vo_hero_dm00_damage*.wav");
                    else if (ck == "okarun" || ck == "turbo") TryPlayWav("vo_hero_do00_damage*.wav");
                }

                RefreshMateAnimClips(anim);
                AnimationClip flailClip = cachedMateClips.FirstOrDefault(c => c != null && c.name.IndexOf("DRAGGING", StringComparison.OrdinalIgnoreCase) >= 0);
                AnimationClip splatClip = cachedMateClips.FirstOrDefault(c => c != null && c.name.IndexOf("WINDOW_LAY", StringComparison.OrdinalIgnoreCase) >= 0)
                                       ?? cachedMateClips.FirstOrDefault(c => c != null && c.name.Equals("PET_SIT_06", StringComparison.OrdinalIgnoreCase));
                AnimationClip recoverSit = cachedMateClips.FirstOrDefault(c => c != null && c.name.Equals("PET_SIT_01", StringComparison.OrdinalIgnoreCase))
                                        ?? cachedMateClips.FirstOrDefault(c => c != null && c.name.IndexOf("PET_SIT", StringComparison.OrdinalIgnoreCase) >= 0);

                if (flailClip != null) PlayClipOnMain(flailClip, null, true);
                cfgLastAnimName = prevSavedAnim;
                cfgLastAnimIsCompass = prevSavedCompass;

                // Set surprised / flailing expression
                var proxy = av.GetComponentInChildren<VRM.VRMBlendShapeProxy>();
                if (proxy != null)
                {
                    proxy.ImmediatelySetValue(VRM.BlendShapeKey.CreateFromPreset(VRM.BlendShapePreset.Sorrow), 1f);
                    proxy.ImmediatelySetValue(VRM.BlendShapeKey.CreateFromPreset(VRM.BlendShapePreset.O), 0.9f);
                }

                // Wait 1 frame so flail pose is active before measuring
                yield return null;
                if (av == null || IsUserDraggingNow()) yield break;

                int winW = wr.Right - wr.Left;
                int winH = wr.Bottom - wr.Top;
                int winX = wr.Left;
                float curY = wr.Top;

                bool hasWork = GetCurrentMonitorInfoEx(out RECT mon, out RECT work, out _);
                float targetY = hasWork
                    ? ComputeFallTaskbarY(av, anim, winH, work.Bottom, splatClip != null ? splatClip.name : "", curY + 280f)
                    : curY + 280f;

                if (hasWork)
                {
                    DandadanBootstrap.Log($"FallTarget: work.Bottom={work.Bottom} winH={winH} targetY={targetY:F0}");
                    if (targetY < curY + 80f)
                    {
                        curY = Mathf.Max(work.Top - winH / 3, targetY - 340f);
                        MoveWindow(hwnd, winX, Mathf.RoundToInt(curY), winW, winH, true);
                    }
                }

                // 2. Gravity freefall down to the taskbar
                float vy = 120f;
                float gravity = 4200f;
                float fallTime = 0f;
                while (curY < targetY && fallTime < 1.2f)
                {
                    if (av == null || IsUserDraggingNow()) yield break;
                    float dt = Mathf.Min(Time.deltaTime, 0.05f);
                    fallTime += dt;
                    vy += gravity * dt;
                    curY = Mathf.Min(targetY, curY + vy * dt);
                    MoveWindow(hwnd, winX, Mathf.RoundToInt(curY), winW, winH, true);
                    yield return null;
                }
                MoveWindow(hwnd, winX, Mathf.RoundToInt(targetY), winW, winH, true);

                // 3. SPLAT on taskbar! Re-measure after splat pose takes effect so she lands cleanly on taskbar top
                if (splatClip != null) PlayClipOnMain(splatClip, null, true);
                cfgLastAnimName = prevSavedAnim;
                cfgLastAnimIsCompass = prevSavedCompass;
                yield return null;
                if (av == null || IsUserDraggingNow()) yield break;
                if (hasWork && splatClip != null)
                {
                    float splatY = ComputeFallTaskbarY(av, anim, winH, work.Bottom, splatClip.name, targetY);
                    MoveWindow(hwnd, winX, Mathf.RoundToInt(splatY), winW, winH, true);
                }

                origScale = av.transform.localScale;
                float splatDur = 0.28f;
                float st = 0f;
                while (st < splatDur)
                {
                    if (av == null || IsUserDraggingNow()) yield break;
                    st += Time.deltaTime;
                    float u = Mathf.Clamp01(st / splatDur);
                    float squash = Mathf.Sin(u * 3.14159265f) * Mathf.Exp(-u * 1.4f);
                    float sx = 1f + 0.28f * squash;
                    float sy = 1f - 0.32f * squash;
                    av.transform.localScale = new Vector3(origScale.x * sx, origScale.y * sy, origScale.z * sx);
                    yield return null;
                }
                av.transform.localScale = origScale;

                // Hold dizzy splat briefly on the taskbar
                float hold = 0f;
                while (hold < 0.75f)
                {
                    if (av == null || IsUserDraggingNow()) yield break;
                    hold += Time.deltaTime;
                    yield return null;
                }

                // 4. Recover into a neat sitting pose on the taskbar + re-align for the sit pose
                if (proxy != null)
                {
                    proxy.ImmediatelySetValue(VRM.BlendShapeKey.CreateFromPreset(VRM.BlendShapePreset.Sorrow), 0f);
                    proxy.ImmediatelySetValue(VRM.BlendShapeKey.CreateFromPreset(VRM.BlendShapePreset.O), 0f);
                }
                if (recoverSit != null)
                {
                    PlayClipOnMain(recoverSit, null, true);
                    yield return null;
                    if (av != null && !IsUserDraggingNow() && hasWork)
                    {
                        float sitY = ComputeFallTaskbarY(av, anim, winH, work.Bottom, recoverSit.name, targetY);
                        MoveWindow(hwnd, winX, Mathf.RoundToInt(sitY), winW, winH, true);
                    }
                }
            }
            finally
            {
                if (av != null) av.transform.localScale = origScale;
                fallAnimRunning = false;
            }
        }

        private IEnumerator RestoreSessionDelayedCo()
        {
            // Wait for avatar to finish spawning
            float waited = 0f;
            while (GetCurrentAvatarObject() == null && waited < 6f)
            {
                yield return new WaitForSeconds(0.25f);
                waited += 0.25f;
            }
            ApplySavedSessionOnce("pass1");
            // Re-apply after MateEngineX's own SaveLoadHandler / window init settles
            yield return new WaitForSeconds(1.8f);
            ApplySavedSessionOnce("pass2");
            sessionRestored = true;
            // Let 2 frames run so LateUpdate (coat drape, pose limits, camera FOV) settles before revealing
            yield return null;
            yield return null;
            // Hard floor guardrail: NEVER reveal the avatar with her hips/feet below the taskbar!
            ClampWindowAboveTaskbarFloor("preReveal", true);
            startupRevealed = true;
            // Bring overlay cleanly back to TOPMOST now that transparent mode, pose, scale & position are 100% ready
            IntPtr revealHwnd = GetUnityHwnd();
            if (revealHwnd != IntPtr.Zero)
                SetWindowPos(revealHwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE);
            var avReveal = GetCurrentAvatarObject();
            if (avReveal != null && !avatarHidden && !hiddenByFullscreen)
                SetRenderersEnabled(avReveal, true);
            // Wait 1 rendered frame so she is 100% visible on-screen before startup sound + speech bubble fire
            yield return null;
            if (!cfgMuteStartupSound)
            {
                string spath = GetEffectiveStartupAudioPath();
                if (!string.IsNullOrEmpty(spath) && File.Exists(spath))
                    StartCoroutine(LoadCustomStartupClipCo(spath, FindFirstObjectByType<MenuAudioHandler>(), true));
            }
            string cams = string.Join(", ", FindObjectsByType<Camera>(FindObjectsSortMode.None).Select(c => $"{c.name}(d={c.depth},en={c.enabled})"));
            DandadanBootstrap.Log($"Restored session: win=({cfgSavedWinX},{cfgSavedWinY}) scale={cfgSavedScale:F2} anim={cfgLastAnimName} flatHits={(flatOpacityEffect != null ? flatOpacityEffect.RenderHits : -1)} cams=[{cams}]");
        }

        private void ApplySavedSessionOnce(string tag)
        {
            try
            {
                if (cfgHasSavedAnchor || cfgHasSavedWinPos)
                {
                    IntPtr hwnd = GetUnityHwnd();
                    if (hwnd != IntPtr.Zero && GetWindowRect(hwnd, out RECT wr))
                    {
                        int w = wr.Right - wr.Left;
                        int h = wr.Bottom - wr.Top;
                        if (w > 100 && h > 100)
                        {
                            int targetX = cfgSavedWinX;
                            int targetY = cfgSavedWinY;
                            if (cfgHasSavedAnchor)
                            {
                                var mons = new List<RECT>();
                                EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hm, IntPtr hdc, ref RECT r, IntPtr d) =>
                                {
                                    var mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
                                    if (GetMonitorInfo(hm, ref mi)) mons.Add(mi.rcWork);
                                    else mons.Add(r);
                                    return true;
                                }, IntPtr.Zero);
                                if (mons.Count > 0)
                                {
                                    int idx = Mathf.Clamp(cfgSavedMonIndex, 0, mons.Count - 1);
                                    RECT work = mons[idx];
                                    int workW = Mathf.Max(1, work.Right - work.Left);
                                    int workH = Mathf.Max(1, work.Bottom - work.Top);
                                    targetX = Mathf.RoundToInt(work.Left + cfgSavedAnchorX * workW - w * 0.5f);
                                    int targetBottom = Mathf.RoundToInt(work.Bottom - cfgSavedAnchorBottom * workH);
                                    targetY = targetBottom - h;
                                    // Always keep avatar center visible on the TARGET monitor's work area!
                                    int minX = work.Left + 100 - w / 2;
                                    int maxX = work.Right - 100 - w / 2;
                                    int minY = work.Top - 80;
                                    int maxY = work.Top + 60;
                                    targetX = Mathf.Clamp(targetX, minX, maxX);
                                    targetY = Mathf.Clamp(targetY, minY, maxY);
                                }
                            }
                            bool ok = MoveWindow(hwnd, targetX, targetY, w, h, true);
                            GetWindowRect(hwnd, out RECT after);
                            DandadanBootstrap.Log($"RestoreWin[{tag}]: res={GetResolutionProfileKey()} before=({wr.Left},{wr.Top},{w}x{h}) req=({targetX},{targetY}) ok={ok} after=({after.Left},{after.Top})");
                        }
                    }
                }
                if (cfgHasSavedScale && cfgSavedScale >= 0.05f)
                {
                    float lo = Mathf.Clamp(cfgMinAvatarScale, 0.05f, 2.9f);
                    float hi = Mathf.Clamp(cfgMaxAvatarScale, lo + 0.05f, 3.0f);
                    float safeScale = Mathf.Clamp(cfgSavedScale, lo, hi);
                    UnlockAvatarScaleLimits();
                    foreach (var sc in FindObjectsByType<AvatarScaleController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    {
                        SetField(sc, "targetSize", safeScale);
                        if (GetField(sc, "modelRoot") is Transform mr && mr != null)
                            mr.localScale = Vector3.one * safeScale;
                        if (GetField(sc, "currentModel") is GameObject cm && cm != null && cm.transform != (GetField(sc, "modelRoot") as Transform))
                            cm.transform.localScale = Vector3.one;
                        var sl = GetField(sc, "avatarSizeSlider") as UnityEngine.UI.Slider;
                        if (sl != null) sl.SetValueWithoutNotify(safeScale);
                    }
                    var sliders = FindFirstObjectByType<SettingsHandlerSliders>(FindObjectsInactive.Include);
                    if (sliders != null)
                    {
                        var sl = GetField(sliders, "avatarSizeSlider") as UnityEngine.UI.Slider;
                        if (sl != null) sl.SetValueWithoutNotify(safeScale);
                    }
                    // Also sync MateEngineX's own SaveLoadHandler.Instance.data.avatarSize so its delayed
                    // ApplyAllSettingsToAllAvatars() (~1-2s after startup) never pops the avatar bigger!
                    try
                    {
                        var slh = SaveLoadHandler.Instance;
                        if (slh != null && slh.data != null)
                            slh.data.avatarSize = safeScale;
                    }
                    catch { }
                }
                // Restore sitting state if avatar was sitting before restart
                if (cfgSavedWasSitting && !mainCompassRunner.Active && !mainGraphActive)
                {
                    try
                    {
                        var anim = GetCurrentAvatarAnimator();
                        var wh = FindFirstObjectByType<AvatarWindowHandler>(FindObjectsInactive.Include);
                        if (wh != null)
                        {
                            var mSnap = typeof(AvatarWindowHandler).GetMethod("TrySnap", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                            if (mSnap != null && mSnap.GetParameters().Length == 0)
                                mSnap.Invoke(wh, null);
                        }
                        if (anim != null && string.IsNullOrEmpty(GetActiveSitClipKey(anim)))
                        {
                            var tb = FindFirstObjectByType<AvatarTaskbarController>(FindObjectsInactive.Include);
                            if (tb != null && GetField(tb, "IsSitting") is int sitHash)
                                anim.SetBool(sitHash, true);
                            if (!string.IsNullOrEmpty(cfgSavedSitClipName))
                            {
                                RefreshMateAnimClips(anim);
                                var sitClip = cachedMateClips.FirstOrDefault(c => string.Equals(c.name, cfgSavedSitClipName, StringComparison.OrdinalIgnoreCase))
                                           ?? cachedMateClips.FirstOrDefault(c => c.name.IndexOf(cfgSavedSitClipName, StringComparison.OrdinalIgnoreCase) >= 0)
                                           ?? cachedMateClips.FirstOrDefault(c => c.name.Equals("PET_SIT_01", StringComparison.OrdinalIgnoreCase))
                                           ?? cachedMateClips.FirstOrDefault(c => c.name.IndexOf("PET_SIT", StringComparison.OrdinalIgnoreCase) >= 0);
                                DandadanBootstrap.Log($"RestoreSit[{tag}]: req='{cfgSavedSitClipName}' resolved='{(sitClip != null ? sitClip.name : "null")}' clipsCount={cachedMateClips.Count}");
                                if (sitClip != null)
                                {
                                    PlayClipOnMain(sitClip, null, true);
                                    activeSitClipKey = sitClip.name;
                                }
                            }
                        }
                        if (!string.IsNullOrEmpty(cfgSavedSitClipName))
                            ApplySitYOffsetDirect(GetSavedSitYOffset(cfgSavedSitClipName));
                    }
                    catch (Exception sex) { DandadanBootstrap.Log($"RestoreSit error: {sex.Message}"); }
                }

                // Re-apply visual settings after MateEngineX finishes spawning/initializing the avatar
                ApplyShadowSettings();
                ApplyColorCorrection();
                ApplyRimLight();
                ApplyGlassesShaderFix();
                ApplyOpacity();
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
            catch (Exception ex) { DandadanBootstrap.Log($"ApplySavedSessionOnce error: {ex.Message}"); }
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

        private void Update()
        {
            if (!trayHooked) HookSystemTray();

            // Detect avatar swap cleanly without Harmony
            var currAvatar = GetCurrentAvatarObject();
            if (currAvatar != null) UpdateCameraHeadroom(currAvatar);
            if (currAvatar != null && currAvatar != lastTrackedAvatar)
            {
                lastTrackedAvatar = currAvatar;
                mainCompassRunner.ResetCache();
                ApplyShadowSettings();
                ApplyColorCorrection();
                ApplyRimLight();
                ApplyGlassesShaderFix();
                ApplyOpacity();
                ApplyBakedAO();
                UnlockAvatarScaleLimits();
                CheckAutoHusbandoFromSettings();
                EnsureHipsAliasBone(currAvatar);
                if (avatarHidden) SetRenderersEnabled(currAvatar, false);
            }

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

            // Global hotkeys (gated by cfgEnableGlobalHotkeys)
            if (cfgEnableGlobalHotkeys)
            {
                bool ctrlAlt = IsKeyDown(VK_CONTROL) && IsKeyDown(VK_MENU);
                bool comboM = ctrlAlt && IsKeyDown(VK_M);
                bool comboH = ctrlAlt && IsKeyDown(VK_V);
                bool comboF = ctrlAlt && IsKeyDown(VK_F);
                bool comboN = ctrlAlt && IsKeyDown(VK_N);
                bool comboR = ctrlAlt && IsKeyDown(VK_R);
                bool comboA = ctrlAlt && IsKeyDown(VK_A);
                if (comboM && !prevComboM) showWindow = !showWindow;
                if (comboH && !prevComboH) ToggleHideAvatar();
                if (comboF && !prevComboF) ToggleFreezeFrame();
                if (comboN && !prevComboN) MoveToNextMonitor();
                if (comboR && !prevComboR) RestartApp();
                if (comboA && !prevComboA) CycleNextAnimation();
                prevComboM = comboM;
                prevComboH = comboH;
                prevComboF = comboF;
                prevComboN = comboN;
                prevComboR = comboR;
                prevComboA = comboA;
            }
            else
            {
                prevComboM = prevComboH = prevComboF = prevComboN = prevComboR = prevComboA = false;
            }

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
                        c.Name.IndexOf("herogacha00_loop", StringComparison.OrdinalIgnoreCase) < 0).ToList();
                    if (uniquePool.Count > 1 && !string.IsNullOrEmpty(lastPoolAnimName))
                        uniquePool = uniquePool.Where(c => !string.Equals(c.Name, lastPoolAnimName, StringComparison.OrdinalIgnoreCase)).ToList();
                    if (uniquePool.Count > 0)
                    {
                        var pick = uniquePool[UnityEngine.Random.Range(0, uniquePool.Count)];
                        lastPoolAnimName = pick.Name;
                        string wavPat = male ? "vo_hero_do00_reaction*.wav" : "vo_hero_dm00_reaction*.wav";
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
                if (!isSitting)
                {
                    var tb = FindFirstObjectByType<AvatarTaskbarController>();
                    if (tb != null && GetField(tb, "IsSitting") is int h && anim.GetBool(h))
                        isSitting = true;
                }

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
                    // If the active clip is explicitly a standing/idle/dance/walk/drag clip,
                    // don't let a stale IsSitting/wasSitting flag keep the 3D taskbar Z-depth quad alive!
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

            // --- Phase 1: expand transparent window to full monitor height (once) ---
            if (!expandedWindowHeight && sessionRestored && origScreenHeight > 200)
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

        private void ApplyAutoFootFloorIK(GameObject currAvatar, Animator anim)
        {
            if (currAvatar == null || anim == null || !anim.isHuman) return;
            float floorY = currAvatar.transform.position.y;
            float sc = Mathf.Max(0.2f, currAvatar.transform.lossyScale.y);
            Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            // Use hips forward (projected flat) so turning sideways/spinning in #COMPASS anims never twists her ankles!
            Vector3 refFwd = (hips != null) ? hips.forward : currAvatar.transform.forward;
            refFwd.y = 0f;
            if (refFwd.sqrMagnitude < 1e-5f) refFwd = currAvatar.transform.forward;
            refFwd.y = 0f;
            if (refFwd.sqrMagnitude > 1e-5f) refFwd.Normalize();

            Transform lf = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform lt = anim.GetBoneTransform(HumanBodyBones.LeftToes);
            Transform rf = anim.GetBoneTransform(HumanBodyBones.RightFoot);
            Transform rt = anim.GetBoneTransform(HumanBodyBones.RightToes);

            SolveSingleFootFloorIK(lf, lt, rf, floorY, sc, refFwd);
            SolveSingleFootFloorIK(rf, rt, lf, floorY, sc, refFwd);

            // Rigid floor plane: if either shoe sole dips below floorY, lift Hips cleanly so feet rest solidly on the floor (zero knee twitch!)
            if (hips != null)
            {
                float solePad = 0.018f * sc;
                float lowestY = float.MaxValue;
                if (lt != null) lowestY = Mathf.Min(lowestY, lt.position.y - solePad);
                if (rt != null) lowestY = Mathf.Min(lowestY, rt.position.y - solePad);
                if (lf != null)
                {
                    float lAnkleH = (lt != null ? Mathf.Abs(lt.localPosition.y) : 0.085f) * sc;
                    lowestY = Mathf.Min(lowestY, lf.position.y - lAnkleH - solePad);
                }
                if (rf != null)
                {
                    float rAnkleH = (rt != null ? Mathf.Abs(rt.localPosition.y) : 0.085f) * sc;
                    lowestY = Mathf.Min(lowestY, rf.position.y - rAnkleH - solePad);
                }
                if (lowestY < floorY)
                {
                    Vector3 hp = hips.position;
                    hp.y += (floorY - lowestY);
                    hips.position = hp;
                }
            }
        }

        private void SolveSingleFootFloorIK(Transform foot, Transform toes, Transform otherFoot, float floorY, float sc, Vector3 refFwd)
        {
            if (foot == null) return;
            float restAnkleH = (toes != null ? Mathf.Abs(toes.localPosition.y) : 0.085f) * sc;
            float targetAnkleY = floorY + restAnkleH + 0.018f * sc;
            float heightAbove = foot.position.y - targetAnkleY;

            // Smooth ground weight: 1.0 when planted on/near floor, fades cleanly to 0 when lifting foot to step/kick/jump
            float w = 1f - Mathf.InverseLerp(0.05f * sc, 0.17f * sc, heightAbove);

            // 1. Pure ankle + toe floor-leveling (twitch-free): flattens shoe sole parallel to horizontal floor
            if (w > 0.001f)
            {
                Quaternion origFootRot = foot.rotation;
                Quaternion flatFootRot = Quaternion.FromToRotation(origFootRot * Vector3.up, Vector3.up) * origFootRot;
                foot.rotation = Quaternion.Slerp(origFootRot, flatFootRot, w);
                if (toes != null)
                    toes.localRotation = Quaternion.Slerp(toes.localRotation, Quaternion.identity, w);
            }

            // 2. Geometry-exact anti-pigeon-toe / foot-into-foot yaw clamp (works at any body facing angle):
            // Uses actual vector toward the other foot so toes NEVER point inward into the other shoe!
            if (toes != null && otherFoot != null)
            {
                Vector3 toeDir = toes.position - foot.position;
                toeDir.y = 0f;
                Vector3 toOther = otherFoot.position - foot.position;
                toOther.y = 0f;
                if (toeDir.sqrMagnitude > 1e-5f && toOther.sqrMagnitude > 1e-5f && refFwd.sqrMagnitude > 1e-5f)
                {
                    Vector3 td = toeDir.normalized;
                    Vector3 inDir = toOther.normalized;
                    // Positive dot means this foot's toes are angled inward toward the other foot
                    if (Vector3.Dot(td, inDir) > 0.05f)
                    {
                        // Project out the inward component so the foot points cleanly forward (or outward)
                        Vector3 safeDir = refFwd;
                        if (Vector3.Dot(safeDir, td) < 0f) safeDir = -safeDir;
                        float fixDeg = Mathf.Atan2(Vector3.Dot(Vector3.Cross(td, safeDir), Vector3.up), Vector3.Dot(td, safeDir)) * 57.2957795f;
                        foot.rotation = Quaternion.AngleAxis(fixDeg, Vector3.up) * foot.rotation;
                    }
                }
            }
        }

        private void UpdateCoatLapDrape(GameObject currAvatar, Animator anim)
        {
            if (currAvatar == null || anim == null || !anim.isHuman) return;
            int id = currAvatar.GetInstanceID();
            if (id != coatCacheAvatarId)
            {
                coatCacheAvatarId = id;
                coatChains.Clear();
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
                    DandadanBootstrap.Log($"CoatLapDrape: wired {coatChains.Count} chains on {currAvatar.name}");
                }
            }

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
            if (cfgDisableShadows && cachedShadowRenderers.Count > 0)
            {
                for (int i = 0; i < cachedShadowRenderers.Count; i++)
                {
                    var sr = cachedShadowRenderers[i];
                    if (sr != null && sr.enabled) sr.enabled = false;
                }
            }

            var currAvatar = GetCurrentAvatarObject();
            if (currAvatar == null) return;
            // Keep avatar hidden until backend startup restore (position, scale, pose, AO) is 100% complete
            if (!startupRevealed)
                SetRenderersEnabled(currAvatar, false);
            UpdateCameraHeadroom(currAvatar);
            UpdateHoverGhostAndPassthrough(currAvatar);
            UpdatePsychicBigHands(currAvatar);

            var anim = GetCurrentAvatarAnimator();

            // If a restored/held Sit PlayableGraph is active and the user grabs/drags the avatar away,
            // automatically release the PlayableGraph so MateEngineX transitions cleanly to dragging/standing!
            if (mainGraphActive && anim != null && !string.IsNullOrEmpty(manualAnimClipName) &&
                (manualAnimClipName.IndexOf("sit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 manualAnimClipName.IndexOf("lay", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                bool userDragging = false;
                var ctrlDrag = FindFirstObjectByType<AvatarAnimatorController>();
                if (ctrlDrag != null && GetField(ctrlDrag, "isDraggingParam") is int dragHash && anim.GetBool(dragHash))
                    userDragging = true;
                if (!userDragging)
                {
                    var whDrag = FindFirstObjectByType<AvatarWindowHandler>();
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
            bool curOnAppWin = !string.IsNullOrEmpty(activeSitClipKey) && IsSittingOnAppWindow();
            // Track app window while sitting on one; if it maximizes, minimizes, or closes -> fall & splat onto taskbar!
            if (cfgFallOnWindowMax && !fallAnimRunning)
            {
                if (curOnAppWin)
                {
                    var whTrack = FindFirstObjectByType<AvatarWindowHandler>();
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

            // Pin AvatarWindowHandler.seatLocalAtSnap to each character's exact rest Hips height while sitting
            // (prevents MateEngineX's CalibrateSeatAnchorToDesktopY from drifting between 0.84..0.89 on drag/model swap!)
            if (!string.IsNullOrEmpty(activeSitClipKey))
            {
                float canonicalSeatY = 0.876f; // Momo_00 / 01 / 02 exact Hips rest Y
                if (curModelKeyNow.IndexOf("TurboGranny", StringComparison.OrdinalIgnoreCase) >= 0) canonicalSeatY = 0.24f;
                else if (curModelKeyNow.IndexOf("Okarun_Turbo", StringComparison.OrdinalIgnoreCase) >= 0) canonicalSeatY = 1.030f;
                else if (curModelKeyNow.IndexOf("Okarun", StringComparison.OrdinalIgnoreCase) >= 0) canonicalSeatY = 0.795f;
                foreach (var wh in FindObjectsByType<AvatarWindowHandler>(FindObjectsSortMode.None))
                {
                    if (wh != null && GetField(wh, "wasSitting") is bool wsLock && wsLock)
                    {
                        SetField(wh, "seatLocalAtSnap", new Vector3(-0.08f, canonicalSeatY, -0.13f));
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
                        var wh0 = FindFirstObjectByType<AvatarWindowHandler>();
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

            // Step #COMPASS humanoid pose player for main avatar & tandem Okarun
            if (mainCompassRunner.Active && anim != null)
            {
                bool stillPlaying = mainCompassRunner.StepAndApply(anim, Time.deltaTime, avatarFrozen);
                if (!stillPlaying && !keepTandemVisible && tandemInstance != null)
                    DespawnTandem();
            }
            if (tandemCompassRunner.Active && tandemInstance != null && tandemInstance.Root != null)
            {
                var oAnim = tandemInstance.Root.GetComponentInChildren<Animator>();
                if (oAnim != null)
                    tandemCompassRunner.StepAndApply(oAnim, Time.deltaTime, avatarFrozen);
            }

            // Clip bottom strip below taskbar top edge when sitting (so body tucks cleanly behind taskbar)
            EnsureFlatOpacityEffect();
            bool isSittingNow = !string.IsNullOrEmpty(activeSitClipKey);
            bool clipThisPose = isSittingNow && GetSavedSitClip(activeSitClipKey);
            if (flatOpacityEffect != null)
            {
                flatOpacityEffect.ClipBottomPx = clipThisPose ? GetCurrentMonitorTaskbarPixels() : 0f;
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
            bool showDepthQuad = isSittingNow && !mainCompassRunner.Active && !clipThisPose && cfgEnable3DTaskbarDepth && Camera.main != null;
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
                    if (curOnAppWin)
                    {
                        var whSurf = FindFirstObjectByType<AvatarWindowHandler>();
                        IntPtr uHwnd = GetUnityHwnd();
                        if (whSurf != null && uHwnd != IntPtr.Zero &&
                            GetField(whSurf, "snappedHWND") is IntPtr sh && sh != IntPtr.Zero &&
                            GetWindowRect(sh, out RECT sr) && GetWindowRect(uHwnd, out RECT uwr))
                        {
                            float dpiY = (float)Screen.height / Mathf.Max(1, uwr.Bottom - uwr.Top);
                            float appTopPx = (uwr.Bottom - sr.Top) * dpiY;
                            if (appTopPx > 2f) tbPx = Mathf.Clamp(appTopPx, 2f, Screen.height);
                        }
                    }
                    float depthZ = GetSavedSitBone(cfgPerSitDepthZ, activeSitClipKey);
                    // Anchor plane depth at the avatar's center distance from camera + user Depth Z slider
                    float baseDist = Vector3.Dot(currAvatar.transform.position - cam.transform.position, cam.transform.forward);
                    float planeDist = Mathf.Max(cam.nearClipPlane + 0.05f, baseDist + depthZ);

                    Vector3 bl = cam.ScreenToWorldPoint(new Vector3(0f, 0f, planeDist));
                    Vector3 tr = cam.ScreenToWorldPoint(new Vector3(Screen.width, tbPx, planeDist));
                    Vector3 br = cam.ScreenToWorldPoint(new Vector3(Screen.width, 0f, planeDist));
                    Vector3 tl = cam.ScreenToWorldPoint(new Vector3(0f, tbPx, planeDist));

                    Vector3 center = 0.25f * (bl + tr + br + tl);
                    float widthW = Vector3.Distance(bl, br) * 1.25f;
                    float heightW = Vector3.Distance(bl, tl);
                    float depthYaw = GetSavedSitBone(cfgPerSitDepthYaw, activeSitClipKey);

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

            // Procedural multi-joint coat lap drape for Momo Outfit 2 (smoothly bends Coat_LA..LD & RA..RD across 3 joints)
            UpdateCoatLapDrape(currAvatar, anim);

            // Crisp blink hold cap (~95ms) so MateEngineX doesn't hold eyes shut too long.
            // BlinkOverlay only clears the open eyes at >= 0.83, so start counting there or the blink is cancelled before it shows.
            if (!avatarFrozen)
            {
                try
                {
                    var proxy = currAvatar.GetComponentInChildren<VRM.VRMBlendShapeProxy>();
                    if (proxy != null)
                    {
                        var bk = VRM.BlendShapeKey.CreateFromPreset(VRM.BlendShapePreset.Blink);
                        float curBlink = proxy.GetValue(bk);
                        if (curBlink >= 0.83f)
                        {
                            if (!blinkSuppressUntilReset)
                            {
                                blinkHoldTimer += Time.deltaTime;
                                if (blinkHoldTimer >= cfgBlinkMaxHold)
                                    blinkSuppressUntilReset = true;
                            }
                            if (blinkSuppressUntilReset)
                            {
                                proxy.ImmediatelySetValue(bk, 0f);
                                proxy.ImmediatelySetValue(VRM.BlendShapeKey.CreateFromPreset(VRM.BlendShapePreset.Blink_L), 0f);
                                proxy.ImmediatelySetValue(VRM.BlendShapeKey.CreateFromPreset(VRM.BlendShapePreset.Blink_R), 0f);
                            }
                        }
                        else if (curBlink < 0.15f)
                        {
                            blinkHoldTimer = 0f;
                            blinkSuppressUntilReset = false;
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
                                float bendX = ll.localRotation.eulerAngles.x;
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
                                float bendX = rl.localRotation.eulerAngles.x;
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

            // Live on-screen guardrail (every 0.25s when not dragging):
            // 1) Never let the top edge of the Unity window chop off her head/torso (slide window top up toward work.Top).
            // 2) Never let her feet/seat sink below the taskbar (work.Bottom).
            bool guardDragging = false;
            var whGuard = FindFirstObjectByType<AvatarWindowHandler>();
            if (whGuard != null && GetField(whGuard, "wasDragging") is bool gwd && gwd) guardDragging = true;
            if (startupRevealed && !fallAnimRunning && !avatarHidden && !hiddenByFullscreen && !guardDragging)
            {
                // Emergency guard only if the overlay window itself got shoved near/onto the taskbar (wr.Top > work.Bottom - 300)
                // Never interfere with normal sitting window heights (e.g. Y = 60..300) or it will tug-of-war with MateEngineX!
                IntPtr fastHwnd = GetUnityHwnd();
                if (fastHwnd != IntPtr.Zero && GetWindowRect(fastHwnd, out RECT fwr) && GetCurrentMonitorInfoEx(out RECT fMon, out RECT fWork, out int _))
                {
                    if (fwr.Top > fWork.Bottom - 300)
                        MoveWindow(fastHwnd, fwr.Left, fWork.Top + 60, Mathf.Max(1, fwr.Right - fwr.Left), Mathf.Max(1, fwr.Bottom - fwr.Top), true);
                }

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

                        // Check if feet/seat are significantly below the taskbar floor (generous 40px deadzone avoids jitter with MateEngineX)
                        float maxWinY = ComputeMaxAllowedWinY(gWinH, gWork.Bottom);
                        if (!float.IsNaN(maxWinY) && desiredY > maxWinY + 40f)
                            desiredY = Mathf.RoundToInt(maxWinY);

                        // Emergency guard only if overlay window top drops near/onto the taskbar (never tug-of-war normal sit Y)
                        int maxOverlayTop = gWork.Bottom - 300;
                        if (desiredY > maxOverlayTop)
                            desiredY = gWork.Top + 60;

                        if (Mathf.Abs(desiredY - gwr.Top) > 12)
                            MoveWindow(gHwnd, gwr.Left, desiredY, gWinW, gWinH, true);
                    }
                }
            }

            // Apply voice-correlated mouth & eye expressions AFTER VRMBlendShapeProxy.LateUpdate()
            // so VRM's MaterialValueBinding doesn't reset _MainTex_ST back to (1,1,0,0) before rendering!
            UpdateVoiceExpressions(currAvatar);

            // Continuously enforce user Min/Max Scale limits so animation changes or MateEngineX reloads never bypass them
            EnforceAvatarScaleLimits();

            // Auto Foot Floor IK (smooth twitch-free sole leveling when grounded, works on both stock and #COMPASS anims)
            if (cfgAutoFootFloorIK && anim != null && anim.isHuman && !sittingOrDrag)
            {
                try
                {
                    ApplyAutoFootFloorIK(currAvatar, anim);
                }
                catch { }
            }
            // Manual Foot pitch adjustment (also applies on top of Auto Foot Floor IK and #COMPASS Dandadan anims!)
            if (Mathf.Abs(cfgFootPitch) > 0.01f && anim != null && !sittingOrDrag)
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

            DrawSpeechBubble();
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
            GUI.DrawTexture(new Rect(windowRect.x - 2f, windowRect.y - 2f, windowRect.width + 4f, windowRect.height + 4f), borderStrokeTex);
            GUI.DrawTexture(windowRect, opaqueBgTex);
            GUI.DrawTexture(new Rect(windowRect.x, windowRect.y, windowRect.width, 36f), headerBgTex);
            windowRect = GUI.Window(88421, windowRect, DrawWindow, "");
            windowRect.x = Mathf.Clamp(windowRect.x, minMenuX, Mathf.Max(minMenuX, maxMenuX));
            windowRect.y = Mathf.Clamp(windowRect.y, minMenuY, Mathf.Max(minMenuY, maxMenuY));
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

        private void DrawSpeechBubble()
        {
            if (!startupRevealed || !cfgShowSpeechBubble || speechBubbleTimer <= 0f || string.IsNullOrEmpty(activeSpeechText) || avatarHidden || hiddenByFullscreen)
                return;
            var currAvatar = GetCurrentAvatarObject();
            var cam = Camera.main;
            if (currAvatar == null || cam == null) return;

            float avSc = Mathf.Max(0.15f, currAvatar.transform.lossyScale.y);
            Vector3 anchorWorld = currAvatar.transform.position + Vector3.up * (1.45f * avSc);
            var anim = GetCurrentAvatarAnimator();
            if (anim != null)
            {
                var head = anim.GetBoneTransform(HumanBodyBones.Head);
                if (head != null) anchorWorld = head.position + Vector3.up * (0.24f * avSc);
            }

            Vector3 sp = cam.WorldToScreenPoint(anchorWorld);
            if (sp.z <= 0f) return;

            int fSize = Mathf.Clamp(Mathf.RoundToInt(cfgBubbleFontSize), 10, 36);
            string coreTxt = cfgBubbleBold ? $"<b>{activeSpeechText}</b>" : activeSpeechText;
            string sizedTxt = $"<size={fSize}>{coreTxt}</size>";

            // Measure exact rendered pixel width & height via GUIStyle (pixel-perfect symmetric padding on all 4 sides!)
            var gc = new GUIContent(sizedTxt);
            GUI.skin.label.CalcMinMaxWidth(gc, out float _, out float maxW);
            float innerW = Mathf.Clamp(Mathf.Ceil(maxW) + 2f, 60f, 360f);
            float innerH = Mathf.Ceil(GUI.skin.label.CalcHeight(gc, innerW));

            float padX = 18f;
            float padY = 10f;
            float bw = innerW + padX * 2f;
            float bh = innerH + padY * 2f;

            // Match texture's 16px glow margin (out of 256x96 -> 224x64 interior) exactly so interior aligns 1:1 with (bx, by, bw, bh)
            float glowPadX = bw * (16f / 224f);
            float glowPadY = bh * (16f / 64f);
            float bx = Mathf.Clamp(sp.x - bw * 0.5f, glowPadX + 4f, Mathf.Max(glowPadX + 4f, Screen.width - bw - glowPadX - 4f));
            // Positive BubbleYOffset moves UP, negative moves DOWN (toward model)
            float by = Mathf.Clamp((Screen.height - sp.y) - bh - cfgBubbleYOffset, glowPadY + 4f, Mathf.Max(glowPadY + 4f, Screen.height - bh - glowPadY - 4f));

            Rect glowRect = new Rect(bx - glowPadX, by - glowPadY, bw + glowPadX * 2f, bh + glowPadY * 2f);
            GUI.DrawTexture(glowRect, GetOrCreateSpeechBubbleTex());

            // Attached downward triangle pointer aimed directly at the avatar's head
            float tailW = 28f;
            float tailH = 19f;
            float tailCenterX = Mathf.Clamp(sp.x, bx + 22f, bx + bw - 22f);
            Rect tailRect = new Rect(tailCenterX - tailW * 0.5f, by + bh - 1f, tailW, tailH);
            GUI.DrawTexture(tailRect, GetOrCreateSpeechBubbleTailTex());

            Rect textRect = new Rect(bx + padX, by + padY, innerW + 4f, innerH + 6f);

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
                if (rn.Contains("ghostoutline")) continue;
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
                        clone.sharedMesh = smr.sharedMesh;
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
            if (justHoveredAvatar && cachedScaleCtrl != null)
            {
                // Prevent a stale targetSize / avatarSizeSlider value from jumping scale the instant cursor hovers the avatar
                if (GetField(cachedScaleCtrl, "modelRoot") is Transform mr && mr != null && mr.localScale.x > 0.04f)
                {
                    float curS = mr.localScale.x;
                    SetField(cachedScaleCtrl, "targetSize", curS);
                    var sl = GetField(cachedScaleCtrl, "avatarSizeSlider") as UnityEngine.UI.Slider;
                    if (sl != null) sl.SetValueWithoutNotify(curS);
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
            var whDrag = FindFirstObjectByType<AvatarWindowHandler>();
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

        private void DrawWindow(int id)
        {
            // Draw deep dark header bar ON TOP of Unity's gray window chrome for crisp WCAG AAA contrast
            GUI.DrawTexture(new Rect(2, 2, windowRect.width - 4, 34), headerBgTex);
            GUI.Label(new Rect(12, 8, windowRect.width - 60, 24), "<size=14><color=#7DD3FC><b>DANDADAN</b></color> <color=#FFFFFF><b>Mate Controls</b></color> <color=#CBD5E1>(Ctrl+Alt+M)</color></size>");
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
                visualsScroll = GUILayout.BeginScrollView(visualsScroll, GUILayout.Height(555));

                GUILayout.BeginVertical("box");
                DrawSectionHeader("DISPLAY & QUICK ACTIONS", "#67E8F9");
                bool newShadows = GUILayout.Toggle(cfgDisableShadows, " Disable Cast & Floor Shadows (keeps Ultra AA)");
                if (newShadows != cfgDisableShadows) { cfgDisableShadows = newShadows; ApplyShadowSettings(); SaveConfig(); }

                bool newHusbando = GUILayout.Toggle(cfgAutoHusbando, " Auto-Husbando for Male Characters");
                if (newHusbando != cfgAutoHusbando) { cfgAutoHusbando = newHusbando; if (newHusbando) CheckAutoHusbandoFromSettings(); SaveConfig(); }

                GUILayout.BeginHorizontal();
                if (GUILayout.Button(avatarHidden ? "Show (Ctrl+Alt+V)" : "Hide (Ctrl+Alt+V)")) ToggleHideAvatar();
                if (GUILayout.Button(avatarFrozen ? "Unfreeze (Ctrl+Alt+F)" : "Freeze (Ctrl+Alt+F)")) ToggleFreezeFrame();
                if (GUILayout.Button("Next Mon", GUILayout.Width(86))) MoveToNextMonitor();
                GUILayout.EndHorizontal();
                if (DrawSlider("Opacity", ref cfgModelOpacity, 0.05f, 1.0f, 1.0f))
                {
                    ApplyOpacity();
                    SaveConfig();
                }
                bool newGhost = GUILayout.Toggle(cfgHoverGhostOutline, " Hover Ghost Silhouette (white stroke, 0% fill)");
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
                bool newPass = GUILayout.Toggle(cfgClickPassthrough, " Click Passthrough (MMB on avatar toggles)");
                if (newPass != cfgClickPassthrough)
                {
                    cfgClickPassthrough = newPass;
                    passthroughToastText = cfgClickPassthrough ? "CLICK PASSTHROUGH: ON" : "CLICK PASSTHROUGH: OFF";
                    passthroughToastTimer = 2.2f;
                    SaveConfig();
                }
                if (GetActiveCharacterKey() == "momo")
                {
                    GUILayout.BeginHorizontal();
                    bool newBH = GUILayout.Toggle(cfgShowBigHands, " Psychic Giant Hands");
                    if (newBH != cfgShowBigHands) { cfgShowBigHands = newBH; SaveConfig(); }
                    bool newAutoBH = GUILayout.Toggle(cfgAutoBigHands, " Auto on Psychic Anims");
                    if (newAutoBH != cfgAutoBigHands) { cfgAutoBigHands = newAutoBH; SaveConfig(); }
                    GUILayout.EndHorizontal();
                    bool bhChg = DrawSlider("Hand Size", ref cfgBigHandSize, 0.5f, 1.6f, 1f);
                    bhChg |= DrawSlider("Hand Fill", ref cfgBigHandFill, 0.05f, 0.6f, 0.22f);
                    bhChg |= DrawSlider("Hand Glow", ref cfgBigHandGlow, 0f, 1f, 0.6f);
                    bhChg |= DrawSlider("Hand Rim", ref cfgBigHandRim, 0f, 1.5f, 0.75f);
                    if (bhChg) SaveConfig();
                }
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
                        : $"<color=#94A3B8>Sit Pose [{GetResolutionProfileKey()}]: None (default fallback)</color>");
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
                    GUILayout.BeginHorizontal();
                    bool newFall = GUILayout.Toggle(cfgFallOnWindowMax, " Fall & Splat on Window Maximize");
                    if (newFall != cfgFallOnWindowMax) { cfgFallOnWindowMax = newFall; SaveConfig(); }
                    if (GUILayout.Button("Test Fall", GUILayout.Width(74)) && !fallAnimRunning)
                        StartCoroutine(WindowFallAndSplatCo());
                    GUILayout.EndHorizontal();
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
                        bool newLH = GUILayout.Toggle(curLH, " Lock Head");
                        if (newLH != curLH) { cfgPerSitLockHead[activeSitClipKey] = newLH; SaveConfig(); }
                        bool curLLF = cfgPerSitLockLFoot.TryGetValue(activeSitClipKey, out bool llf0) && llf0;
                        bool newLLF = GUILayout.Toggle(curLLF, " Lock L-Foot");
                        if (newLLF != curLLF) { cfgPerSitLockLFoot[activeSitClipKey] = newLLF; SaveConfig(); }
                        bool curLRF = cfgPerSitLockRFoot.TryGetValue(activeSitClipKey, out bool lrf0) && lrf0;
                        bool newLRF = GUILayout.Toggle(curLRF, " Lock R-Foot");
                        if (newLRF != curLRF) { cfgPerSitLockRFoot[activeSitClipKey] = newLRF; SaveConfig(); }
                        GUILayout.EndHorizontal();
                    }
                }
                bool clipPose = GetSavedSitClip(activeSitClipKey);
                string clipLbl = string.IsNullOrEmpty(activeSitClipKey) ? " Clip Sitting Model Behind Taskbar" : $" Full 2D Clip Behind Taskbar ({activeSitClipKey})";
                bool newClipTb = GUILayout.Toggle(clipPose, clipLbl);
                if (newClipTb != clipPose && !string.IsNullOrEmpty(activeSitClipKey))
                {
                    cfgPerSitClip[activeSitClipKey] = newClipTb;
                    SaveConfig();
                }
                if (!clipPose)
                {
                    bool new3d = GUILayout.Toggle(cfgEnable3DTaskbarDepth, " 3D Taskbar Depth Slice (hide back skirt behind taskbar)");
                    if (new3d != cfgEnable3DTaskbarDepth) { cfgEnable3DTaskbarDepth = new3d; SaveConfig(); }
                    if (cfgEnable3DTaskbarDepth && !string.IsNullOrEmpty(activeSitClipKey))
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

                bool newSnap = GUILayout.Toggle(cfgSnapToTaskbarTop, " Snap Standing to Taskbar Top (outside sitting)");
                if (newSnap != cfgSnapToTaskbarTop) { cfgSnapToTaskbarTop = newSnap; SaveConfig(); }
                if (cfgSnapToTaskbarTop)
                {
                    if (DrawSlider("Stand Y-Off", ref cfgStandYOffset, -0.5f, 0.5f, 0f))
                        SaveConfig();
                }
                bool newFootIK = GUILayout.Toggle(cfgAutoFootFloorIK, " Auto Foot Floor IK (flat soles when grounded)");
                if (newFootIK != cfgAutoFootFloorIK) { cfgAutoFootFloorIK = newFootIK; SaveConfig(); }
                if (DrawSlider("Foot Pitch", ref cfgFootPitch, -30f, 30f, 0f))
                    SaveConfig();
                GUILayout.EndVertical();

                GUILayout.Space(4);
                GUILayout.BeginVertical("box");
                string activeMk = GetActiveModelKey();
                bool isCatModel = activeMk.IndexOf("TurboGranny", StringComparison.OrdinalIgnoreCase) >= 0;
                DrawSectionHeader($"MODEL POSE & LIMITS ({activeMk})", "#6EE7B7");
                bool newNoHeadTrack = GUILayout.Toggle(cfgDisableCursorHeadTracking, " Disable Cursor -> Head Tracking");
                if (newNoHeadTrack != cfgDisableCursorHeadTracking)
                {
                    cfgDisableCursorHeadTracking = newNoHeadTrack;
                    ApplyCursorHeadTracking();
                    SaveConfig();
                }
                bool newNoSpineTrack = GUILayout.Toggle(cfgDisableCursorSpineTracking, " Disable Cursor -> Torso Tracking (global)");
                if (newNoSpineTrack != cfgDisableCursorSpineTracking)
                {
                    cfgDisableCursorSpineTracking = newNoSpineTrack;
                    ApplyCursorHeadTracking();
                    SaveConfig();
                }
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
                GUILayout.EndVertical();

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
                            SetFaceAtlasRows(GetCurrentAvatarObject(), manualEyeRow < 0 ? 0 : manualEyeRow, manualMouthRow);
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
                            SetFaceAtlasRows(GetCurrentAvatarObject(), manualEyeRow, manualMouthRow < 0 ? 0 : manualMouthRow);
                        }
                    }
                    GUILayout.EndHorizontal();
                }
                GUILayout.EndVertical();

                GUILayout.Space(4);
                GUILayout.BeginVertical("box");
                DrawSectionHeader("COLOR CORRECTION", "#FCD34D");
                bool newCC = GUILayout.Toggle(cfgEnableColorGrading, " Enable Color Grading");
                if (newCC != cfgEnableColorGrading) { cfgEnableColorGrading = newCC; ApplyColorCorrection(); SaveConfig(); }

                if (DrawSlider("Exposure", ref cfgExposure, -2f, 2f, 0f) |
                    DrawSlider("Gamma", ref cfgGamma, -1f, 1f, 0f) |
                    DrawSlider("Contrast", ref cfgContrast, -50f, 50f, 0f) |
                    DrawSlider("Saturation", ref cfgSaturation, -100f, 100f, 0f) |
                    DrawSlider("Vibrance", ref cfgVibrance, -100f, 100f, 0f) |
                    DrawSlider("Temperature", ref cfgTemperature, -50f, 50f, 0f) |
                    DrawSlider("Tint", ref cfgTint, -50f, 50f, 0f) |
                    DrawSlider("Light Mult", ref cfgLightMultiplier, 0f, 2.5f, 1f))
                {
                    ApplyColorCorrection();
                    SaveConfig();
                }
                if (GUILayout.Button("Reset Color Correction"))
                {
                    cfgExposure = 0f; cfgGamma = 0f; cfgContrast = 0f; cfgSaturation = 0f;
                    cfgVibrance = 0f; cfgTemperature = 0f; cfgTint = 0f; cfgLightMultiplier = 1f;
                    sliderTextBufs.Clear();
                    ApplyColorCorrection();
                    SaveConfig();
                }
                GUILayout.EndVertical();

                GUILayout.Space(4);
                GUILayout.BeginVertical("box");
                DrawSectionHeader("RIM LIGHT (MTOON)", "#D8B4FE");
                bool newRim = GUILayout.Toggle(cfgEnableRimLight, " Enable Rim Light");
                if (newRim != cfgEnableRimLight) { cfgEnableRimLight = newRim; ApplyRimLight(); SaveConfig(); }

                if (DrawSlider("Rim Intens", ref cfgRimIntensity, 0f, 3f, 0.8f) |
                    DrawSlider("Rim Reach", ref cfgRimReach, -0.5f, 1.0f, 0.15f) |
                    DrawSlider("Rim Sharp", ref cfgRimSharpness, 0.5f, 12f, 4.0f) |
                    DrawSlider("Rim LitMix", ref cfgRimLightMix, 0f, 1f, 0.5f) |
                    DrawSlider("Rim Red", ref cfgRimR, 0f, 1f, 1f) |
                    DrawSlider("Rim Green", ref cfgRimG, 0f, 1f, 1f) |
                    DrawSlider("Rim Blue", ref cfgRimB, 0f, 1f, 1f))
                {
                    ApplyRimLight();
                    SaveConfig();
                }
                if (GUILayout.Button("Reset Rim Light"))
                {
                    cfgRimIntensity = 0.8f; cfgRimReach = 0.15f; cfgRimSharpness = 4.0f;
                    cfgRimLightMix = 0.5f; cfgRimR = 1f; cfgRimG = 1f; cfgRimB = 1f;
                    sliderTextBufs.Clear();
                    ApplyRimLight();
                    SaveConfig();
                }
                GUILayout.EndVertical();

                GUILayout.Space(4);
                GUILayout.BeginVertical("box");
                DrawSectionHeader("BAKED CREASE AO", "#A5B4FC");
                bool newBakedAO = GUILayout.Toggle(cfgEnableBakedAO, " Enable Baked Crease AO (instant, Ultra AA safe)");
                if (newBakedAO != cfgEnableBakedAO) { cfgEnableBakedAO = newBakedAO; ApplyBakedAO(true); SaveConfig(); }
                if (cfgEnableBakedAO)
                {
                    if (DrawSlider("AO Strength", ref cfgBakedAOStrength, 0f, 1f, 0.55f))
                    {
                        ApplyBakedAO(true);
                        SaveConfig();
                    }
                }
                GUILayout.EndVertical();

                GUILayout.Space(4);
                GUILayout.BeginVertical("box");
                DrawSectionHeader("ANTI-CHEAT & GAME GUARD", "#FDA4AF");
                bool newAC = GUILayout.Toggle(cfgAntiCheatGuard, " Anti-Cheat Guard (auto-disable Window Sitting)");
                if (newAC != cfgAntiCheatGuard) { cfgAntiCheatGuard = newAC; SaveConfig(); }
                bool newAH = GUILayout.Toggle(cfgAutoHideDuringGames, " Also Auto-Hide During Games");
                if (newAH != cfgAutoHideDuringGames) { cfgAutoHideDuringGames = newAH; SaveConfig(); }
                bool newFs = GUILayout.Toggle(cfgAutoHideOnFullscreen, " Auto-Hide on Fullscreen Video/App (same monitor)");
                if (newFs != cfgAutoHideOnFullscreen) { cfgAutoHideOnFullscreen = newFs; SaveConfig(); }
                if (!string.IsNullOrEmpty(activeDetectedGame))
                    GUILayout.Label($"<color=#FDA4AF>  Active game/AC detected: {activeDetectedGame}</color>");
                GUILayout.EndVertical();

                GUILayout.EndScrollView();
            }
            else if (activeTab == 1)
            {
                audioScroll = GUILayout.BeginScrollView(audioScroll, GUILayout.Height(555));

                GUILayout.BeginVertical("box");
                DrawSectionHeader("MODEL AUDIO", "#60A5FA");
                bool newMuteModels = GUILayout.Toggle(cfgMuteModels, " Mute Model(s) Voice & Sounds");
                if (newMuteModels != cfgMuteModels) { cfgMuteModels = newMuteModels; ApplyAudioSettings(); SaveConfig(); }
                if (DrawSlider("Model Volume", ref cfgModelVolume, 0f, 1.0f, 0.45f))
                {
                    ApplyAudioSettings();
                    SaveConfig();
                }
                GUILayout.EndVertical();

                GUILayout.Space(4);
                GUILayout.BeginVertical("box");
                DrawSectionHeader("SPEECH BUBBLE & EXPRESSIONS", "#F472B6");
                GUILayout.BeginHorizontal();
                bool newBubble = GUILayout.Toggle(cfgShowSpeechBubble, " Show EN Bubble + Expressions");
                if (newBubble != cfgShowSpeechBubble) { cfgShowSpeechBubble = newBubble; SaveConfig(); }
                if (GUILayout.Button("Preview", GUILayout.Width(76)))
                {
                    activeSpeechText = "Hey you! Ever seen an alien? 'Cause I have!";
                    speechBubbleTimer = 8.0f;
                }
                GUILayout.EndHorizontal();

                if (DrawSlider("Bubble Y-Off", ref cfgBubbleYOffset, -300f, 300f, -40f) |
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
                bool newBold = GUILayout.Toggle(cfgBubbleBold, " Bold Text (Heavy Line Weight)");
                if (newBold != cfgBubbleBold) { cfgBubbleBold = newBold; SaveConfig(); }
                GUILayout.EndVertical();

                GUILayout.Space(4);
                GUILayout.BeginVertical("box");
                DrawSectionHeader($"STARTUP SOUND (Active: {GetActiveCharacterKey()})", "#34D399");
                bool newMuteStart = GUILayout.Toggle(cfgMuteStartupSound, " Mute Startup Sound");
                if (newMuteStart != cfgMuteStartupSound) { cfgMuteStartupSound = newMuteStart; ApplyAudioSettings(); SaveConfig(); }

                if (DrawSlider("Startup Vol", ref cfgStartupVolume, 0f, 1.0f, 0.40f))
                {
                    ApplyAudioSettings();
                    SaveConfig();
                }

                bool newNoPitch = GUILayout.Toggle(cfgDisableStartupPitchVar, " Disable Startup Tone/Pitch Variation (lock 1.0x)");
                if (newNoPitch != cfgDisableStartupPitchVar) { cfgDisableStartupPitchVar = newNoPitch; ApplyAudioSettings(); SaveConfig(); }

                GUILayout.Space(4);
                DrawStartupAudioRow("Momo", "#F472B6", ref cfgStartupAudioMomo, "vo_hero_dm00_*.wav");
                DrawStartupAudioRow("Okarun", "#818CF8", ref cfgStartupAudioOkarun, "vo_hero_do00_*.wav");
                DrawStartupAudioRow("Turbo", "#F87171", ref cfgStartupAudioTurbo, "vo_hero_do00_*.wav");
                DrawStartupAudioRow("Granny", "#FBBF24", ref cfgStartupAudioCat, "*.wav");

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
                GUILayout.Label("<color=#94A3B8>Turbo Okarun Quick Presets:</color>");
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
                modelsScroll = GUILayout.BeginScrollView(modelsScroll, GUILayout.Height(555));
                GUILayout.BeginVertical("box");
                DrawSectionHeader("QUICK COSTUME & CHARACTER SWITCH", "#F472B6");
                GUILayout.Label("<color=#F9A8D4><b>Momo Ayase</b></color>");
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Outfit 1")) SwitchAvatarVrm("Momo_Ayase_00.vrm");
                if (GUILayout.Button("Outfit 2")) SwitchAvatarVrm("Momo_Ayase_01.vrm");
                if (GUILayout.Button("Outfit 3")) SwitchAvatarVrm("Momo_Ayase_02.vrm");
                if (GUILayout.Button("All+Hands")) SwitchAvatarVrm("Momo_Ayase_AllOutfits.vrm");
                GUILayout.EndHorizontal();

                GUILayout.Space(4);
                GUILayout.Label("<color=#A5B4FC><b>Okarun (Normal)</b></color>");
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Outfit 1")) SwitchAvatarVrm("Okarun_Normal_00.vrm");
                if (GUILayout.Button("Outfit 2")) SwitchAvatarVrm("Okarun_Normal_01.vrm");
                if (GUILayout.Button("Outfit 3")) SwitchAvatarVrm("Okarun_Normal_02.vrm");
                GUILayout.EndHorizontal();

                GUILayout.Space(4);
                GUILayout.Label("<color=#FCA5A5><b>Okarun (Turbo Granny Transformed)</b></color>");
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Turbo 1")) SwitchAvatarVrm("Okarun_Turbo_00.vrm");
                if (GUILayout.Button("Turbo 2")) SwitchAvatarVrm("Okarun_Turbo_01.vrm");
                if (GUILayout.Button("Turbo 3")) SwitchAvatarVrm("Okarun_Turbo_02.vrm");
                if (GUILayout.Button("All Forms")) SwitchAvatarVrm("Okarun_AllForms.vrm");
                GUILayout.EndHorizontal();

                GUILayout.Space(4);
                GUILayout.Label("<color=#FDE68A><b>Turbo Granny & Others</b></color>");
                GUILayout.BeginHorizontal();
                string catVrm = Path.Combine(cfgCompassRoot, "vrm_output", "TurboGranny_Cat.vrm");
                if (File.Exists(catVrm) && GUILayout.Button("Turbo Granny Cat")) SwitchAvatarVrm("TurboGranny_Cat.vrm");
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();

                GUILayout.Space(6);
                GUILayout.BeginVertical("box");
                DrawSectionHeader("ACTIVE MODEL MESH / ACCESSORY TOGGLES", "#5EEAD4");
                var currAv = GetCurrentAvatarObject();
                if (currAv != null)
                {
                    var rends = currAv.GetComponentsInChildren<Renderer>(true)
                        .Where(r => r != null && (r is SkinnedMeshRenderer || r is MeshRenderer) &&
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
                        bool vis = GUILayout.Toggle(r.enabled, " " + r.gameObject.name);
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
                manualAnimHold = GUILayout.Toggle(manualAnimHold, " Hold / Loop");
                if (GUILayout.Button("Cycle (Ctrl+Alt+A)", GUILayout.Width(130))) CycleNextAnimation();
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
                    string wavPat = compassAnimCharOkarun ? "vo_hero_do00_reaction*.wav" : "vo_hero_dm00_reaction*.wav";

                    animScroll = GUILayout.BeginScrollView(animScroll, GUILayout.Height(195));
                    int cols = 2;
                    for (int i = 0; i < pool.Count; i += cols)
                    {
                        GUILayout.BeginHorizontal();
                        for (int j = 0; j < cols; j++)
                        {
                            if (i + j < pool.Count)
                            {
                                var clip = pool[i + j];
                                bool isCur = mainCompassRunner.Active && mainCompassRunner.ActiveClip == clip;
                                bool isExcl = activeExcl.Contains(clip.Name);
                                string btnTxt = (isExcl ? "[X] " : (isCur ? "* " : "")) + clip.Name;
                                if (GUILayout.Button(btnTxt, GUILayout.Width(190)))
                                    PlayCompassPose(clip, wavPat, manualAnimHold && cfgAutoAnimMode != 1);
                                if (GUILayout.Button(isExcl ? "+" : "X", GUILayout.Width(24)))
                                {
                                    if (isExcl) activeExcl.Remove(clip.Name);
                                    else activeExcl.Add(clip.Name);
                                    SaveConfig();
                                }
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
                    bool newVo = GUILayout.Toggle(cfgPlayVoiceWithAnim, " JP Voice + EN Bubble");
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
                    animScroll = GUILayout.BeginScrollView(animScroll, GUILayout.Height(215));
                    int cols = 2;
                    for (int i = 0; i < filtered.Count; i += cols)
                    {
                        GUILayout.BeginHorizontal();
                        for (int j = 0; j < cols; j++)
                        {
                            if (i + j < filtered.Count)
                            {
                                var clip = filtered[i + j];
                                bool isCur = mainGraphActive && string.Equals(manualAnimClipName, clip.name, StringComparison.OrdinalIgnoreCase);
                                bool isExcl = activeExcl.Contains(clip.name);
                                string btnTxt = (isExcl ? "[X] " : (isCur ? "* " : "")) + clip.name;
                                if (GUILayout.Button(btnTxt, GUILayout.Width(190)))
                                    PlayClipOnMain(clip, null, manualAnimHold);
                                if (GUILayout.Button(isExcl ? "+" : "X", GUILayout.Width(24)))
                                {
                                    if (isExcl) activeExcl.Remove(clip.name);
                                    else activeExcl.Add(clip.name);
                                    SaveConfig();
                                }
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
                GUILayout.Label("--- Tandem Momo + Okarun Co-Anims ---");
                GUILayout.BeginHorizontal();
                bool newTurbo = GUILayout.Toggle(tandemUseTurbo, " Turbo Okarun");
                if (newTurbo != tandemUseTurbo) { tandemUseTurbo = newTurbo; DespawnTandem(); SaveConfig(); }
                bool newKeep = GUILayout.Toggle(keepTandemVisible, " Keep On Screen");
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
                bool newHk = GUILayout.Toggle(cfgEnableGlobalHotkeys, " Enable Global Hotkeys (uncheck for Tray-only mode)");
                if (newHk != cfgEnableGlobalHotkeys)
                {
                    cfgEnableGlobalHotkeys = newHk;
                    SaveConfig();
                    statusMessage = cfgEnableGlobalHotkeys ? "Global Hotkeys ON" : "Global Hotkeys OFF (Tray-only)";
                }
                GUILayout.Space(8);
                GUILayout.Label("=== Global Hotkeys ===");
                GUILayout.Space(6);
                GUILayout.Label("Ctrl + Alt + M   ->  Toggle this Controls Panel");
                GUILayout.Label("Ctrl + Alt + V   ->  Hide / Show Avatar");
                GUILayout.Label("Ctrl + Alt + F   ->  Freeze / Unfreeze Frame");
                GUILayout.Label("Ctrl + Alt + A   ->  Cycle Next Animation");
                GUILayout.Label("Ctrl + Alt + N   ->  Move to Next Monitor");
                GUILayout.Label("Ctrl + Alt + R   ->  Restart MateEngine");
                GUILayout.Space(12);
                GUILayout.Label("=== Quick Actions ===");
                if (GUILayout.Button(avatarHidden ? "Show Avatar (Ctrl+Alt+V)" : "Hide Avatar (Ctrl+Alt+V)")) ToggleHideAvatar();
                if (GUILayout.Button(avatarFrozen ? "Unfreeze Frame (Ctrl+Alt+F)" : "Freeze Frame (Ctrl+Alt+F)")) ToggleFreezeFrame();
                if (GUILayout.Button("Cycle Next Animation (Ctrl+Alt+A)")) CycleNextAnimation();
                if (GUILayout.Button("Move to Next Monitor (Ctrl+Alt+N)")) MoveToNextMonitor();
                if (GUILayout.Button("Restart MateEngine (Ctrl+Alt+R)")) RestartApp();
                GUILayout.Space(12);
                GUILayout.Label("=== MateEngine Built-in Controls ===");
                GUILayout.Label("Scroll on character  ->  Scale avatar size");
                GUILayout.Label("Drag character       ->  Move / sit on window");
                GUILayout.Label("Right-click tray     ->  All tray & mod toggles");
            }

            GUILayout.FlexibleSpace();
            GUILayout.Label($"<color=#F1F5F9>{statusMessage}</color>");
            GUI.DragWindow(new Rect(0, 0, 10000, 38));
        }

        private void DrawStartupAudioRow(string label, string hexColor, ref string path, string wavPattern)
        {
            string shortName = string.IsNullOrEmpty(path) ? "(default)" : Path.GetFileName(path);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"<color={hexColor}><b>{label}:</b></color> {shortName}", GUILayout.Width(335));
            if (GUILayout.Button("<", GUILayout.Width(26)))
                CycleStartupWav(ref path, wavPattern, -1);
            if (GUILayout.Button(">", GUILayout.Width(26)))
                CycleStartupWav(ref path, wavPattern, +1);
            if (GUILayout.Button("Test", GUILayout.Width(50)))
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

            string edited = GUILayout.TextField(displayPath, GUILayout.Width(440));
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
            float next = GUILayout.HorizontalSlider(clamped, min, max);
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
