using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Xml;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

internal static class WgdotNative
{
    const string Version = "native-preview-105";
    const string HiddenLauncherVersion = "2.0.0.0";
    const int WingetPreflightTimeoutMs = 30000;
    const int CurrentTweakDefaultsVersion = 1;
    const double RawAccelHotkeyWidthRatio = 0.625;
    const double RawAccelHotkeyHeightRatio = 0.825;
    const string RepoFullName = "dillacorn/win-glaze-dots";
    const string RepoUrl = "https://github.com/dillacorn/win-glaze-dots.git";
    const string ApiBase = "https://api.github.com/repos/dillacorn/win-glaze-dots";
    const string StableTagPattern = "^v[0-9]+\\.[0-9]+\\.[0-9]+$";

    static readonly string TestRootOverride = Environment.GetEnvironmentVariable("WGDOT_TEST_ROOT");
    static readonly string InstallRoot = String.IsNullOrWhiteSpace(TestRootOverride)
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "wgdot")
        : Path.Combine(TestRootOverride, "wgdot");
    static readonly string BinRoot = Path.Combine(InstallRoot, "bin");
    static readonly string StateRoot = Path.Combine(InstallRoot, "state");
    static readonly string CacheRoot = Path.Combine(InstallRoot, "cache");
    static readonly string BaselineRoot = Path.Combine(StateRoot, "baseline");
    static readonly string InstallStatePath = Path.Combine(StateRoot, "installation.json");
    static readonly string BootstrapStatePath = Path.Combine(StateRoot, "native-bootstrap.json");
    static readonly string BaselineIndexPath = Path.Combine(BaselineRoot, "index.json");
    static readonly string BackupStatePath = Path.Combine(StateRoot, "backups.json");
    static readonly string ConfigStatePath = Path.Combine(StateRoot, "config.json");
    static readonly string GitStatePath = Path.Combine(StateRoot, "git-testing.json");
    static readonly string TweakStatePath = Path.Combine(StateRoot, "tweaks.json");
    static readonly string GpuStatePath = Path.Combine(StateRoot, "gpu-maintenance.json");
    static readonly string BrowserStatePath = Path.Combine(StateRoot, "browser-management.json");
    static readonly string ThemeStatePath = Path.Combine(StateRoot, "theme.json");
    static readonly string GlazeBindingModeStatePath = Path.Combine(StateRoot, "glazewm-binding-mode.json");
    static readonly string StartupStatePath = Path.Combine(StateRoot, "startup.json");
    static readonly string CursorStatePath = Path.Combine(StateRoot, "cursor.json");
    static readonly string MicSuppressionStatePath = Path.Combine(StateRoot, "mic-suppression.json");
    const string EqualizerApoVersion = "1.4.2";
    const string EqualizerApoInstallerUrl = "https://sourceforge.net/projects/equalizerapo/files/1.4.2/EqualizerAPO-x64-1.4.2.exe/download";
    const string EqualizerApoInstallerSha256 = "7403be7427bbe1936a40dded082829b6e217fc4f5990fee5cba501f0ae055afa";
    const string EqualizerApoPreMixGuid = "{EACD2258-FCAC-4FF4-B36D-419E924A6D79}";
    const string RnnoiseRepo = "werman/noise-suppression-for-voice";
    const string RnnoiseAssetRegex = "^win-rnnoise\\.zip$";
    static readonly string LauncherCachePath = Path.Combine(CacheRoot, "launcher-apps.json");
    static readonly string LauncherFastCachePath = Path.Combine(CacheRoot, "launcher-apps.bin");
    const int LauncherFastCacheMagic = 0x57474C43;
    const int LauncherFastCacheVersion = 1;
    static readonly string LauncherIconCacheRoot = Path.Combine(CacheRoot, "launcher-icons-v1");
    const int LauncherCacheSchemaVersion = 2;
    const int LauncherCacheRefreshSeconds = 120;
    const string LauncherAppsFolderPrefix = @"shell:AppsFolder\";
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 100 };

    static readonly IntPtr HwndBroadcast = new IntPtr(0xffff);
    const uint WmSettingChange = 0x001A;
    const uint SmtoAbortIfHung = 0x0002;

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    static extern IntPtr SendMessageTimeout(
        IntPtr hWnd,
        uint Msg,
        UIntPtr wParam,
        string lParam,
        uint fuFlags,
        uint uTimeout,
        out UIntPtr lpdwResult);

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool SystemParametersInfo(uint uiAction, uint uiParam, IntPtr pvParam, uint fWinIni);

    [DllImport("user32.dll")]
    static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

    [DllImport("user32.dll")]
    static extern short GetAsyncKeyState(int vKey);

    [StructLayout(LayoutKind.Sequential)]
    struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }


    delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int maxCount);

    [DllImport("user32.dll")]
    static extern int GetWindowTextLength(IntPtr hWnd);

    [DllImport("user32.dll")]
    static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);


    [DllImport("user32.dll")]
    static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    static extern bool GetCursorPos(out POINT lpPoint);


    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    static extern int GetClassName(IntPtr hWnd, StringBuilder className, int maxCount);

    [DllImport("user32.dll")]
    static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    static extern bool ShowScrollBar(IntPtr hWnd, int wBar, bool bShow);

    [DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool LockWorkStation();

    const uint TokenAdjustPrivileges = 0x0020;
    const uint TokenQuery = 0x0008;
    const uint SePrivilegeEnabled = 0x00000002;

    [StructLayout(LayoutKind.Sequential)]
    struct LUID
    {
        public uint LowPart;
        public int HighPart;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct LUID_AND_ATTRIBUTES
    {
        public LUID Luid;
        public uint Attributes;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct TOKEN_PRIVILEGES_ONE
    {
        public uint PrivilegeCount;
        public LUID_AND_ATTRIBUTES Privileges;
    }

    [DllImport("kernel32.dll")]
    static extern IntPtr GetCurrentProcess();

    [DllImport("advapi32.dll", SetLastError = true)]
    static extern bool OpenProcessToken(
        IntPtr processHandle,
        uint desiredAccess,
        out IntPtr tokenHandle);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool LookupPrivilegeValue(
        string systemName,
        string name,
        out LUID luid);

    [DllImport("advapi32.dll", SetLastError = true)]
    static extern bool AdjustTokenPrivileges(
        IntPtr tokenHandle,
        bool disableAllPrivileges,
        ref TOKEN_PRIVILEGES_ONE newState,
        uint bufferLength,
        IntPtr previousState,
        IntPtr returnLength);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool CloseHandle(IntPtr handle);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern int RegOpenKeyEx(
        IntPtr hKey,
        string subKey,
        uint options,
        int samDesired,
        out IntPtr result);

    [DllImport("advapi32.dll", SetLastError = true)]
    static extern int RegSetKeySecurity(
        IntPtr hKey,
        int securityInformation,
        IntPtr securityDescriptor);

    [DllImport("advapi32.dll", SetLastError = true)]
    static extern int RegCloseKey(IntPtr hKey);

    const int ErrorSuccess = 0;
    const int KeyWow6464 = 0x0100;
    const int ReadControlRight = 0x00020000;
    const int WriteDacRight = 0x00040000;
    const int WriteOwnerRight = 0x00080000;
    const int OwnerSecurityInformation = 0x00000001;
    const int GroupSecurityInformation = 0x00000002;
    const int DaclSecurityInformation = 0x00000004;
    static readonly IntPtr HkeyLocalMachine =
        new IntPtr(unchecked((int)0x80000002));


    [DllImport("powrprof.dll", SetLastError = true)]
    static extern bool SetSuspendState(bool hibernate, bool forceCritical, bool disableWakeEvent);

    [DllImport("dwmapi.dll")]
    static extern int DwmGetWindowAttribute(IntPtr hWnd, int attribute, out int value, int valueSize);

    const int ErrorMoreData = 234;
    const int RestartManagerSessionKeyLength = 32;

    [StructLayout(LayoutKind.Sequential)]
    struct RM_UNIQUE_PROCESS
    {
        public int dwProcessId;
        public System.Runtime.InteropServices.ComTypes.FILETIME ProcessStartTime;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct RM_PROCESS_INFO
    {
        public RM_UNIQUE_PROCESS Process;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string strAppName;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string strServiceShortName;

        public int ApplicationType;
        public uint AppStatus;
        public uint TSSessionId;

        [MarshalAs(UnmanagedType.Bool)]
        public bool bRestartable;
    }

    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
    static extern int RmStartSession(
        out uint sessionHandle,
        int sessionFlags,
        StringBuilder sessionKey);

    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
    static extern int RmRegisterResources(
        uint sessionHandle,
        uint fileCount,
        string[] fileNames,
        uint applicationCount,
        RM_UNIQUE_PROCESS[] applications,
        uint serviceCount,
        string[] serviceNames);

    [DllImport("rstrtmgr.dll")]
    static extern int RmGetList(
        uint sessionHandle,
        out uint processInfoNeeded,
        ref uint processInfoCount,
        [In, Out] RM_PROCESS_INFO[] affectedApps,
        ref uint rebootReasons);

    [DllImport("rstrtmgr.dll")]
    static extern int RmEndSession(uint sessionHandle);

    const uint WmClose = 0x0010;
    const uint WmNcLButtonDown = 0x00A1;
    const uint WmLButtonUp = 0x0202;
    const int WmLButtonDown = 0x0201;
    const int WmRButtonDown = 0x0204;
    const int WmRButtonUp = 0x0205;
    const int WmMButtonDown = 0x0207;
    const int WmKeyDown = 0x0100;
    const int WmKeyUp = 0x0101;
    const int WmSysKeyDown = 0x0104;
    const int WmSysKeyUp = 0x0105;
    const int HtCaption = 2;
    const int HtTopLeft = 13;
    const int HtTopRight = 14;
    const int HtBottomLeft = 16;
    const int HtBottomRight = 17;
    const int DwmwaCloaked = 14;
    const int SwShowNormal = 1;
    const uint SwpNoSize = 0x0001;
    const uint SwpNoZOrder = 0x0004;
    const uint SwpShowWindow = 0x0040;
    const uint ShgfiIcon = 0x00000100;
    const uint KeyeventfKeyup = 0x0002;
    const uint WmFontChange = 0x001D;
    const int SbVert = 1;

    const string IdleInhibitorMutexName = @"Local\WGDot.IdleInhibitor";
    const string IdleInhibitorStopEventName = @"Local\WGDot.IdleInhibitorStop";

    const string MouseModeMutexName = @"Local\WGDot.MouseModeHook";
    const string MouseModeStopEventName = @"Local\WGDot.MouseModeStop";
    const string SuperLTestMutexName = @"Local\WGDot.SuperLTestHook";
    const string SuperLTestStopEventName = @"Local\WGDot.SuperLTestStop";

    const string DesktopWorkerMutexName = @"Local\WGDot.DesktopWorker";
    const string DesktopWorkerStopEventName = @"Local\WGDot.DesktopWorkerStop";
    const string ClipboardHistoryWindowTitle = "WGDot Clipboard History";

    const byte VkV = 0x56;
    const byte VkLwin = 0x5B;
    const byte VkLmenu = 0xA4;
    const byte VkRwin = 0x5C;
    const byte VkEscape = 0x1B;
    const byte VkMenu = 0x12;

    [DllImport("shell32.dll")]
    static extern void SHChangeNotify(uint wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr ShellExecute(
        IntPtr hwnd,
        string operation,
        string file,
        string parameters,
        string directory,
        int showCommand);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern int AddFontResourceEx(
        string fileName,
        uint flags,
        IntPtr reserved);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool RemoveFontResourceEx(
        string fileName,
        uint flags,
        IntPtr reserved);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct SHFILEINFO
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szDisplayName;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string szTypeName;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr SHGetFileInfo(
        string path,
        uint fileAttributes,
        out SHFILEINFO fileInfo,
        uint fileInfoSize,
        uint flags);

    const uint ShgfiPidl = 0x000000008;
    const uint ClsctxLocalServer = 0x00000004;

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SHParseDisplayName(
        string name, IntPtr bindContext, out IntPtr pidl, uint attributesIn, out uint attributesOut);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr SHGetFileInfo(
        IntPtr pidl, uint fileAttributes, out SHFILEINFO fileInfo, uint fileInfoSize, uint flags);

    [ComImport, Guid("2e941141-7f97-4756-ba1d-9decde894a3d"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IApplicationActivationManager
    {
        [PreserveSig]
        int ActivateApplication(
            [In, MarshalAs(UnmanagedType.LPWStr)] string appUserModelId,
            [In, MarshalAs(UnmanagedType.LPWStr)] string arguments,
            uint options, out uint processId);
    }

    [DllImport("ole32.dll")]
    static extern int CoCreateInstance(
        ref Guid classId, IntPtr outer, uint classContext, ref Guid interfaceId,
        [MarshalAs(UnmanagedType.Interface)] out IApplicationActivationManager manager);

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool DestroyIcon(IntPtr icon);

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool SetWindowPos(
        IntPtr hWnd,
        IntPtr insertAfter,
        int x,
        int y,
        int width,
        int height,
        uint flags);

    [StructLayout(LayoutKind.Sequential)]
    struct SP_DEVINFO_DATA
    {
        public int cbSize;
        public Guid ClassGuid;
        public uint DevInst;
        public IntPtr Reserved;
    }

    [DllImport("setupapi.dll", CharSet = CharSet.Auto, SetLastError = true)]
    static extern IntPtr SetupDiGetClassDevs(
        ref Guid ClassGuid,
        string Enumerator,
        IntPtr hwndParent,
        uint Flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    static extern bool SetupDiEnumDeviceInfo(
        IntPtr DeviceInfoSet,
        uint MemberIndex,
        ref SP_DEVINFO_DATA DeviceInfoData);

    [DllImport("setupapi.dll", CharSet = CharSet.Auto, SetLastError = true)]
    static extern bool SetupDiGetDeviceRegistryProperty(
        IntPtr DeviceInfoSet,
        ref SP_DEVINFO_DATA DeviceInfoData,
        uint Property,
        out uint PropertyRegDataType,
        byte[] PropertyBuffer,
        uint PropertyBufferSize,
        out uint RequiredSize);

    [DllImport("setupapi.dll", SetLastError = true)]
    static extern bool SetupDiDestroyDeviceInfoList(IntPtr DeviceInfoSet);

    const uint DigcfPresent = 0x00000002;
    const uint SpdrpDeviceDesc = 0x00000000;
    const uint SpdrpHardwareId = 0x00000001;
    const uint SpdrpDriver = 0x00000009;
    const uint SpdrpMfg = 0x0000000B;
    const uint SpdrpFriendlyName = 0x0000000C;
    static readonly IntPtr InvalidHandleValue = new IntPtr(-1);

    enum CoreAudioDataFlow
    {
        Render = 0,
        Capture = 1,
        All = 2
    }

    enum CoreAudioRole
    {
        Console = 0,
        Multimedia = 1,
        Communications = 2
    }

    [ComImport]
    [Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    class MMDeviceEnumeratorComObject
    {
    }

    [ComImport]
    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig]
        int EnumAudioEndpoints(CoreAudioDataFlow dataFlow, uint stateMask, out IntPtr devices);

        [PreserveSig]
        int GetDefaultAudioEndpoint(CoreAudioDataFlow dataFlow, CoreAudioRole role, out IMMDevice endpoint);
    }

    [ComImport]
    [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig]
        int Activate(ref Guid iid, uint clsCtx, IntPtr activationParams, out IntPtr interfacePointer);

        [PreserveSig]
        int OpenPropertyStore(uint access, out IntPtr propertyStore);

        [PreserveSig]
        int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [ComImport]
    [Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]
    class PolicyConfigClientComObject
    {
    }

    [ComImport]
    [Guid("F8679F50-850A-41CF-9C72-430F290290C8")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig
    {
        [PreserveSig]
        int GetMixFormat(
            [MarshalAs(UnmanagedType.LPWStr)] string deviceId,
            IntPtr formatPointerPointer);

        [PreserveSig]
        int GetDeviceFormat(
            [MarshalAs(UnmanagedType.LPWStr)] string deviceId,
            [MarshalAs(UnmanagedType.Bool)] bool defaultFormat,
            IntPtr formatPointerPointer);

        [PreserveSig]
        int ResetDeviceFormat(
            [MarshalAs(UnmanagedType.LPWStr)] string deviceId);

        [PreserveSig]
        int SetDeviceFormat(
            [MarshalAs(UnmanagedType.LPWStr)] string deviceId,
            IntPtr endpointFormat,
            IntPtr mixFormat);
    }

    [ComImport]
    [Guid("568B9108-44BF-40B4-9006-86AFE5B5A620")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfigVista
    {
        [PreserveSig]
        int GetMixFormat(
            [MarshalAs(UnmanagedType.LPWStr)] string deviceId,
            IntPtr formatPointerPointer);

        [PreserveSig]
        int GetDeviceFormat(
            [MarshalAs(UnmanagedType.LPWStr)] string deviceId,
            [MarshalAs(UnmanagedType.Bool)] bool defaultFormat,
            IntPtr formatPointerPointer);

        [PreserveSig]
        int SetDeviceFormat(
            [MarshalAs(UnmanagedType.LPWStr)] string deviceId,
            IntPtr endpointFormat,
            IntPtr mixFormat);
    }

    sealed class MicEndpointInfo
    {
        public string EndpointId;
        public string Guid;
        public string DeviceName;
        public string ConnectionName;
        public int SampleRate;
        public int Channels;
        public string RegistryPath;
    }

    sealed class MicFormatAdjustment
    {
        public bool Changed;
        public string EndpointId;
        public string EndpointGuid;
        public int OriginalSampleRate;
        public byte[] OriginalEndpointFormat;
        public byte[] OriginalMixFormat;
    }

    sealed class ChoiceItem
    {
        public string Id;
        public string Label;
        public string Category;
        public bool Selected;
    }

    sealed class InstallationSelection
    {
        public string Scope;
        public string GlazeProfile;
        public List<string> Components = new List<string>();
        public List<string> Packages = new List<string>();
        public List<string> Tweaks = new List<string>();
        public bool TweaksConfigured;
        public int TweakDefaultsVersion = CurrentTweakDefaultsVersion;
        public Dictionary<string, List<string>> BrowserOptions =
            new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        public bool BrowserOptionsConfigured;
    }

    sealed class IniSection
    {
        public string Name;
        public Dictionary<string, string> Values =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    sealed class PlanItem
    {
        public string FileId;
        public string Component;
        public string Destination;
        public string Target;
        public string Baseline;
        public string Status;
        public string Action;
        public bool Merge;
        public bool CommitTargetBaseline;
        public string Validator;
    }

    sealed class ProcResult
    {
        public int ExitCode;
        public string StdOut;
        public string StdErr;
        public bool TimedOut;
    }

    sealed class ObsVulkanLayerSnapshot
    {
        public RegistryHive Hive;
        public RegistryView View;
        public string ValueName;
        public int Value;
    }

    sealed class SourceContext
    {
        public string Mode;
        public string Tag;
        public string Revision;
        public string Branch;
        public string SourceRoot;
        public Dictionary<string, object> Manifest;
    }

    sealed class GpuAdapterInfo
    {
        public string Vendor;
        public string Name;
        public string HardwareId;
        public string Manufacturer;
        public string DriverProvider;
        public string DriverVendor;
        public string DriverVersion;
        public string DriverKey;
    }

    sealed class PowerAction
    {
        public char Key;
        public string Icon;
        public string Label;
        public Action Invoke;

        public PowerAction(char key, string icon, string label, Action invoke)
        {
            Key = key;
            Icon = icon;
            Label = label;
            Invoke = invoke;
        }
    }

    sealed class PowerMenuAnimationState
    {
        public bool AllowClose;
        public bool FadingOut;
        public Action AfterClose;
        public System.Windows.Forms.Timer FadeInTimer;
        public System.Windows.Forms.Timer FadeOutTimer;
    }

    sealed class LauncherApp
    {
        public string Name;
        public string Path;
        public string IconPath;
        public System.Drawing.Image IconImage;
        public volatile bool IconLoaded;
        public volatile bool IconLoading;

        public override string ToString()
        {
            return Name ?? "";
        }
    }

    sealed class LauncherResultsView : System.Windows.Forms.Control
    {
        const int ItemHeight = 40;
        const int ScrollbarWidth = 16;
        const int ScrollbarThumbWidth = 12;
        const int MinThumbHeight = 32;
        const double WheelPixelsPerNotch = 48.0;

        readonly System.Drawing.Color _backgroundColor;
        readonly System.Drawing.Color _foregroundColor;
        readonly System.Drawing.Color _hoverColor;
        readonly System.Drawing.Color _fieldColor;
        readonly System.Drawing.Color _focusColor;
        readonly System.Windows.Forms.Timer _scrollTimer;

        List<LauncherApp> _items = new List<LauncherApp>();
        int _selectedIndex = -1;
        double _scrollOffset;
        double _targetScrollOffset;
        bool _draggingScrollThumb;
        int _scrollDragOffsetY;
        bool _scrollThumbHover;

        public event EventHandler ItemActivated;

        public LauncherResultsView(
            System.Drawing.Color backgroundColor,
            System.Drawing.Color foregroundColor,
            System.Drawing.Color hoverColor,
            System.Drawing.Color fieldColor,
            System.Drawing.Color focusColor)
        {
            _backgroundColor = backgroundColor;
            _foregroundColor = foregroundColor;
            _hoverColor = hoverColor;
            _fieldColor = fieldColor;
            _focusColor = focusColor;

            SetStyle(
                System.Windows.Forms.ControlStyles.AllPaintingInWmPaint |
                System.Windows.Forms.ControlStyles.UserPaint |
                System.Windows.Forms.ControlStyles.OptimizedDoubleBuffer |
                System.Windows.Forms.ControlStyles.ResizeRedraw |
                System.Windows.Forms.ControlStyles.Selectable,
                true);

            BackColor = backgroundColor;
            ForeColor = foregroundColor;
            TabStop = true;
            Cursor = System.Windows.Forms.Cursors.Default;

            _scrollTimer = new System.Windows.Forms.Timer();
            _scrollTimer.Interval = 15;
            _scrollTimer.Tick += delegate
            {
                double distance = _targetScrollOffset - _scrollOffset;
                if (Math.Abs(distance) < 0.5)
                {
                    _scrollOffset = _targetScrollOffset;
                    _scrollTimer.Stop();
                }
                else
                {
                    _scrollOffset += distance * 0.35;
                }

                Invalidate();
            };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _scrollTimer != null)
            {
                _scrollTimer.Stop();
                _scrollTimer.Dispose();
            }

            base.Dispose(disposing);
        }

        public int ItemCount
        {
            get { return _items.Count; }
        }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
        }

        public LauncherApp SelectedApp
        {
            get
            {
                return _selectedIndex >= 0 && _selectedIndex < _items.Count
                    ? _items[_selectedIndex]
                    : null;
            }
        }

        double MaxScrollOffset()
        {
            return Math.Max(0.0, (_items.Count * (double)ItemHeight) - ClientSize.Height);
        }

        double ClampScrollOffset(double value)
        {
            return Math.Max(0.0, Math.Min(MaxScrollOffset(), value));
        }

        bool ScrollbarVisible()
        {
            return MaxScrollOffset() > 0.5 && ClientSize.Width >= ScrollbarWidth;
        }

        System.Drawing.Rectangle ScrollTrackRectangle()
        {
            return new System.Drawing.Rectangle(
                Math.Max(0, ClientSize.Width - ScrollbarWidth),
                0,
                Math.Min(ScrollbarWidth, ClientSize.Width),
                Math.Max(0, ClientSize.Height));
        }

        System.Drawing.Rectangle ScrollThumbRectangle()
        {
            System.Drawing.Rectangle track = ScrollTrackRectangle();
            int innerTop = track.Top + 2;
            int innerHeight = Math.Max(1, track.Height - 4);
            int contentHeight = Math.Max(1, _items.Count * ItemHeight);
            int thumbHeight = Math.Max(
                MinThumbHeight,
                Math.Min(
                    innerHeight,
                    (int)Math.Round(innerHeight * Math.Min(1.0, ClientSize.Height / (double)contentHeight))));
            int travel = Math.Max(0, innerHeight - thumbHeight);
            int top = innerTop;

            double maxScroll = MaxScrollOffset();
            if (travel > 0 && maxScroll > 0.0)
                top += (int)Math.Round(travel * (_scrollOffset / maxScroll));

            int thumbWidth = Math.Min(
                ScrollbarThumbWidth,
                Math.Max(1, track.Width - 4));
            int left = track.Left + Math.Max(0, (track.Width - thumbWidth) / 2);

            return new System.Drawing.Rectangle(
                left,
                top,
                thumbWidth,
                thumbHeight);
        }

        void SetScrollOffset(double value, bool animate)
        {
            _targetScrollOffset = ClampScrollOffset(value);

            if (!animate)
            {
                _scrollTimer.Stop();
                _scrollOffset = _targetScrollOffset;
                Invalidate();
                return;
            }

            if (Math.Abs(_targetScrollOffset - _scrollOffset) < 0.5)
            {
                _scrollOffset = _targetScrollOffset;
                Invalidate();
                return;
            }

            if (!_scrollTimer.Enabled)
                _scrollTimer.Start();
        }

        void EnsureSelectedVisible(bool animate)
        {
            if (_selectedIndex < 0 || _selectedIndex >= _items.Count)
                return;

            double itemTop = _selectedIndex * (double)ItemHeight;
            double itemBottom = itemTop + ItemHeight;
            double viewportTop = _targetScrollOffset;
            double viewportBottom = viewportTop + ClientSize.Height;

            if (itemTop < viewportTop)
                SetScrollOffset(itemTop, animate);
            else if (itemBottom > viewportBottom)
                SetScrollOffset(itemBottom - ClientSize.Height, animate);
        }

        void SetSelectedIndex(int index, bool ensureVisible)
        {
            int next = _items.Count == 0
                ? -1
                : Math.Max(0, Math.Min(_items.Count - 1, index));

            if (_selectedIndex == next)
                return;

            _selectedIndex = next;
            if (ensureVisible)
                EnsureSelectedVisible(true);
            Invalidate();
        }

        public void SetItems(List<LauncherApp> items)
        {
            _items = items == null
                ? new List<LauncherApp>()
                : new List<LauncherApp>(items);
            _selectedIndex = _items.Count > 0 ? 0 : -1;
            _scrollOffset = 0.0;
            _targetScrollOffset = 0.0;
            _scrollTimer.Stop();
            Invalidate();
        }

        public void MoveSelection(int delta)
        {
            if (_items.Count == 0)
                return;

            int current = _selectedIndex < 0 ? 0 : _selectedIndex;
            SetSelectedIndex(current + delta, true);
        }

        public void SelectFirst()
        {
            if (_items.Count > 0)
                SetSelectedIndex(0, true);
        }

        public void SelectLast()
        {
            if (_items.Count > 0)
                SetSelectedIndex(_items.Count - 1, true);
        }

        public void ActivateSelected()
        {
            if (SelectedApp == null)
                return;

            EventHandler handler = ItemActivated;
            if (handler != null)
                handler(this, EventArgs.Empty);
        }

        protected override bool IsInputKey(System.Windows.Forms.Keys keyData)
        {
            System.Windows.Forms.Keys key = keyData & System.Windows.Forms.Keys.KeyCode;
            if (key == System.Windows.Forms.Keys.Up ||
                key == System.Windows.Forms.Keys.Down ||
                key == System.Windows.Forms.Keys.Home ||
                key == System.Windows.Forms.Keys.End ||
                key == System.Windows.Forms.Keys.PageUp ||
                key == System.Windows.Forms.Keys.PageDown)
                return true;

            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(System.Windows.Forms.KeyEventArgs e)
        {
            if (e.KeyCode == System.Windows.Forms.Keys.Down)
            {
                MoveSelection(1);
                e.Handled = true;
            }
            else if (e.KeyCode == System.Windows.Forms.Keys.Up)
            {
                MoveSelection(-1);
                e.Handled = true;
            }
            else if (e.KeyCode == System.Windows.Forms.Keys.Home)
            {
                SelectFirst();
                e.Handled = true;
            }
            else if (e.KeyCode == System.Windows.Forms.Keys.End)
            {
                SelectLast();
                e.Handled = true;
            }
            else if (e.KeyCode == System.Windows.Forms.Keys.PageDown)
            {
                MoveSelection(Math.Max(1, ClientSize.Height / ItemHeight));
                e.Handled = true;
            }
            else if (e.KeyCode == System.Windows.Forms.Keys.PageUp)
            {
                MoveSelection(-Math.Max(1, ClientSize.Height / ItemHeight));
                e.Handled = true;
            }
            else if (e.KeyCode == System.Windows.Forms.Keys.Enter)
            {
                ActivateSelected();
                e.Handled = true;
            }

            base.OnKeyDown(e);
        }

        protected override void OnMouseWheel(System.Windows.Forms.MouseEventArgs e)
        {
            if (e.Delta == 0 || MaxScrollOffset() <= 0.0)
                return;

            double movement =
                -(e.Delta / 120.0) * WheelPixelsPerNotch;
            SetScrollOffset(_targetScrollOffset + movement, true);
        }

        void SetScrollFromThumbTop(int desiredThumbTop)
        {
            if (!ScrollbarVisible())
                return;

            System.Drawing.Rectangle track = ScrollTrackRectangle();
            System.Drawing.Rectangle thumb = ScrollThumbRectangle();
            int innerTop = track.Top + 2;
            int innerHeight = Math.Max(1, track.Height - 4);
            int travel = Math.Max(1, innerHeight - thumb.Height);
            int top = Math.Max(
                innerTop,
                Math.Min(innerTop + travel, desiredThumbTop));
            double ratio = (top - innerTop) / (double)travel;
            SetScrollOffset(MaxScrollOffset() * ratio, false);
        }

        protected override void OnMouseDown(System.Windows.Forms.MouseEventArgs e)
        {
            if (e.Button != System.Windows.Forms.MouseButtons.Left)
            {
                base.OnMouseDown(e);
                return;
            }

            Focus();

            if (ScrollbarVisible() &&
                ScrollTrackRectangle().Contains(e.Location))
            {
                System.Drawing.Rectangle thumb = ScrollThumbRectangle();
                if (thumb.Contains(e.Location))
                {
                    _draggingScrollThumb = true;
                    _scrollDragOffsetY = e.Y - thumb.Top;
                }
                else
                {
                    _scrollDragOffsetY = thumb.Height / 2;
                    SetScrollFromThumbTop(e.Y - _scrollDragOffsetY);
                }

                Capture = true;
                Invalidate();
                return;
            }

            int viewportWidth = ClientSize.Width -
                (ScrollbarVisible() ? ScrollbarWidth : 0);
            if (e.X >= 0 && e.X < viewportWidth)
            {
                int index = (int)Math.Floor(
                    (_scrollOffset + e.Y) / ItemHeight);
                if (index >= 0 && index < _items.Count)
                    SetSelectedIndex(index, false);
            }

            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(System.Windows.Forms.MouseEventArgs e)
        {
            if (_draggingScrollThumb)
            {
                SetScrollFromThumbTop(e.Y - _scrollDragOffsetY);
                return;
            }

            bool hover = ScrollbarVisible() &&
                ScrollThumbRectangle().Contains(e.Location);
            if (_scrollThumbHover != hover)
            {
                _scrollThumbHover = hover;
                Invalidate();
            }

            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(System.Windows.Forms.MouseEventArgs e)
        {
            if (_draggingScrollThumb)
            {
                _draggingScrollThumb = false;
                Capture = false;
                Invalidate();
            }

            base.OnMouseUp(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (!_draggingScrollThumb && _scrollThumbHover)
            {
                _scrollThumbHover = false;
                Invalidate();
            }

            base.OnMouseLeave(e);
        }

        protected override void OnMouseDoubleClick(System.Windows.Forms.MouseEventArgs e)
        {
            if (e.Button == System.Windows.Forms.MouseButtons.Left &&
                (!ScrollbarVisible() ||
                 !ScrollTrackRectangle().Contains(e.Location)))
                ActivateSelected();

            base.OnMouseDoubleClick(e);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            _scrollOffset = ClampScrollOffset(_scrollOffset);
            _targetScrollOffset = ClampScrollOffset(_targetScrollOffset);
            Invalidate();
        }

        protected override void OnPaint(System.Windows.Forms.PaintEventArgs e)
        {
            e.Graphics.Clear(_backgroundColor);

            bool showScrollbar = ScrollbarVisible();
            int viewportWidth = Math.Max(
                0,
                ClientSize.Width - (showScrollbar ? ScrollbarWidth : 0));
            System.Drawing.Rectangle viewport =
                new System.Drawing.Rectangle(
                    0,
                    0,
                    viewportWidth,
                    ClientSize.Height);

            System.Drawing.Drawing2D.GraphicsState state =
                e.Graphics.Save();
            e.Graphics.SetClip(viewport);

            int firstIndex = Math.Max(
                0,
                (int)Math.Floor(_scrollOffset / ItemHeight));
            int y = (int)Math.Round(
                (firstIndex * ItemHeight) - _scrollOffset);

            for (int index = firstIndex;
                 index < _items.Count && y < ClientSize.Height;
                 index++, y += ItemHeight)
            {
                System.Drawing.Rectangle row =
                    new System.Drawing.Rectangle(
                        0,
                        y,
                        viewportWidth,
                        ItemHeight);

                if (index == _selectedIndex)
                {
                    using (var selectedBrush =
                        new System.Drawing.SolidBrush(_hoverColor))
                        e.Graphics.FillRectangle(selectedBrush, row);
                }

                LauncherApp app = _items[index];
                // Never make first paint wait on Windows shell icon extraction.
                // Icon loads are queued off the UI thread whenever results change.
                System.Drawing.Image icon =
                    app != null && app.IconLoaded ? app.IconImage : null;
                // Stable text placement even on the first cache miss.
                int textLeft = row.Left + 44;

                if (icon != null)
                {
                    const int iconSize = 24;
                    int iconY = row.Top +
                        Math.Max(0, (row.Height - iconSize) / 2);
                    e.Graphics.DrawImage(
                        icon,
                        new System.Drawing.Rectangle(
                            row.Left + 10,
                            iconY,
                            iconSize,
                            iconSize));
                }

                System.Drawing.Rectangle textBounds =
                    new System.Drawing.Rectangle(
                        textLeft,
                        row.Top,
                        Math.Max(
                            1,
                            row.Right - textLeft - 12),
                        row.Height);

                System.Windows.Forms.TextRenderer.DrawText(
                    e.Graphics,
                    app == null ? "" : app.Name,
                    Font,
                    textBounds,
                    _foregroundColor,
                    System.Windows.Forms.TextFormatFlags.Left |
                    System.Windows.Forms.TextFormatFlags.VerticalCenter |
                    System.Windows.Forms.TextFormatFlags.EndEllipsis |
                    System.Windows.Forms.TextFormatFlags.NoPadding);
            }

            e.Graphics.Restore(state);

            if (!showScrollbar)
                return;

            System.Drawing.Rectangle track = ScrollTrackRectangle();
            using (var trackBrush =
                new System.Drawing.SolidBrush(_fieldColor))
                e.Graphics.FillRectangle(trackBrush, track);
            using (var trackPen =
                new System.Drawing.Pen(_focusColor))
                e.Graphics.DrawRectangle(
                    trackPen,
                    track.Left,
                    track.Top,
                    Math.Max(0, track.Width - 1),
                    Math.Max(0, track.Height - 1));

            System.Drawing.Rectangle thumb = ScrollThumbRectangle();
            using (var thumbBrush =
                new System.Drawing.SolidBrush(
                    _scrollThumbHover || _draggingScrollThumb
                        ? _focusColor
                        : _foregroundColor))
                e.Graphics.FillRectangle(thumbBrush, thumb);
        }
    }

    // Windows/YASB equivalents of the current Awtarchy theme palettes.
    // GlazeWM is intentionally excluded so applying a theme never reloads the WM.
    sealed class YasbTheme
    {
        public string Id;
        public string Label;
        public string Background;
        public string Foreground;
        public string Hover;
        public string Focus;
        public string Active;
        public string Urgent;
        public string Dark;
        public string Charging;
        public string Critical;
        public string Muted;
        public string MicroColorScheme;

        public YasbTheme(
            string id,
            string label,
            string background,
            string foreground,
            string hover,
            string focus,
            string active,
            string urgent,
            string dark,
            string charging,
            string critical,
            string muted,
            string microColorScheme)
        {
            Id = id;
            Label = label;
            Background = background;
            Foreground = foreground;
            Hover = hover;
            Focus = focus;
            Active = active;
            Urgent = urgent;
            Dark = dark;
            Charging = charging;
            Critical = critical;
            Muted = muted;
            MicroColorScheme = microColorScheme;
        }
    }

    // Windows/YASB equivalents of the current Awtarchy theme palettes.
    // GlazeWM is intentionally excluded so applying a theme never reloads the WM.
    static readonly List<YasbTheme> YasbThemes = new List<YasbTheme>
    {
        new YasbTheme("carbon-night", "Carbon Night", "#353535", "#d0d0d0", "#404040", "#4a4a4a", "#2b2b2b", "#ff5555", "#1a1a1a", "#6a9955", "#ff5555", "#5c5c5c", "geany"),
        new YasbTheme("catppuccin-frappe", "Catppuccin Frappe", "#303446", "#c6d0f5", "#414559", "#535970", "#383c4d", "#e78284", "#232634", "#a6d189", "#ef9f76", "#a5adce", "catppuccin-frappe-transparent"),
        new YasbTheme("crimson-red", "Crimson Red", "#1e1e2e", "#f38ba8", "#352630", "#5a3442", "#292330", "#f38ba8", "#1e1e2e", "#fab387", "#f38ba8", "#9f8994", "zenburn"),
        new YasbTheme("electric-blue", "Electric Blue", "#1e1e2e", "#89b4fa", "#293448", "#34445e", "#252938", "#f38ba8", "#1e1e2e", "#a6e3a1", "#fab387", "#8993a8", "geany"),
        new YasbTheme("gruvbox", "Gruvbox", "#282828", "#ebdbb2", "#4a423c", "#665c4e", "#3c3836", "#b16286", "#fbf1c7", "#98971a", "#cc241d", "#a89984", "gruvbox"),
        new YasbTheme("iron-forge", "Iron Forge", "#0f1113", "#bcd2d2", "#1f2328", "#242a32", "#0d0f12", "#a31717", "#ffffff", "#1f6f6f", "#a31717", "#6a7b86", "gotham"),
        new YasbTheme("obsidian-night", "Obsidian Night", "#0f0f0f", "#cdd6f4", "#1e1e2e", "#313244", "#1a1a1a", "#ff5555", "#1e1e2e", "#6a9955", "#ff5555", "#4b4b4b", "railscast"),
        new YasbTheme("pink", "Pink", "#D297A1", "#2E2E2E", "#B77F91", "#C0AFC0", "#C0AFC0", "#B04155", "#FFFFFF", "#D3D3D3", "#B04155", "#7A7A7A", "catppuccin-mocha-transparent"),
        new YasbTheme("pipboy", "Pip-Boy", "#050805", "#a4ff47", "#1f301f", "#1b281b", "#101810", "#263826", "#050805", "#a4ff47", "#3c1b1b", "#2a3d2a", "cmc-16")
    };

    static readonly string[] CursorThemeIds = new[]
    {
        "bibata-modern-ice", "bibata-modern-classic", "bibata-modern-amber",
        "bibata-original-ice", "bibata-original-classic", "bibata-original-amber",
        "bibata-modern-ice-right", "bibata-modern-classic-right", "bibata-modern-amber-right",
        "bibata-original-ice-right", "bibata-original-classic-right", "bibata-original-amber-right",
        "oops-all-links", "windows-default"
    };

    static readonly Dictionary<string, string> CursorThemeLabels =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "bibata-modern-ice", "Bibata Modern Ice - rounded / normal" },
            { "bibata-modern-classic", "Bibata Modern Classic - rounded / normal" },
            { "bibata-modern-amber", "Bibata Modern Amber - rounded / normal" },
            { "bibata-original-ice", "Bibata Original Ice - sharp / normal" },
            { "bibata-original-classic", "Bibata Original Classic - sharp / normal" },
            { "bibata-original-amber", "Bibata Original Amber - sharp / normal" },
            { "bibata-modern-ice-right", "Bibata Modern Ice - rounded / right hand" },
            { "bibata-modern-classic-right", "Bibata Modern Classic - rounded / right hand" },
            { "bibata-modern-amber-right", "Bibata Modern Amber - rounded / right hand" },
            { "bibata-original-ice-right", "Bibata Original Ice - sharp / right hand" },
            { "bibata-original-classic-right", "Bibata Original Classic - sharp / right hand" },
            { "bibata-original-amber-right", "Bibata Original Amber - sharp / right hand" },
            { "oops-all-links", "Oops all links" },
            { "windows-default", "Windows default / restore pre-WGDot cursor" }
        };

    static readonly Dictionary<string, string> BibataCursorAssets =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "bibata-modern-ice", "Bibata-Modern-Ice" },
            { "bibata-modern-classic", "Bibata-Modern-Classic" },
            { "bibata-modern-amber", "Bibata-Modern-Amber" },
            { "bibata-original-ice", "Bibata-Original-Ice" },
            { "bibata-original-classic", "Bibata-Original-Classic" },
            { "bibata-original-amber", "Bibata-Original-Amber" },
            { "bibata-modern-ice-right", "Bibata-Modern-Ice-Right" },
            { "bibata-modern-classic-right", "Bibata-Modern-Classic-Right" },
            { "bibata-modern-amber-right", "Bibata-Modern-Amber-Right" },
            { "bibata-original-ice-right", "Bibata-Original-Ice-Right" },
            { "bibata-original-classic-right", "Bibata-Original-Classic-Right" },
            { "bibata-original-amber-right", "Bibata-Original-Amber-Right" }
        };

    [STAThread]
    static int Main(string[] args)
    {
        bool stagedRuntime = false;
        string command = args.Length == 0 ? "menu" : args[0].ToLowerInvariant();

        try
        {
            // Launcher hotkeys are local, short-lived UI actions. Avoid the
            // network and directory-initialization paths on every cold open.
            if (command != "launcher")
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                EnsureStateDirectories();
            }
            stagedRuntime = IsStagedRuntimeProcess() && !IsRuntimeSwapInternalCommand(command);

            if (ShouldAutoRefreshRuntime(command) &&
                !String.Equals(Environment.GetEnvironmentVariable("WGDOT_SKIP_RUNTIME_REFRESH"), "1", StringComparison.Ordinal))
            {
                try
                {
                    int refreshedExitCode;
                    if (TryRefreshRuntimeAndRun(args, out refreshedExitCode))
                        return refreshedExitCode;
                }
                catch (Exception ex)
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine("WGDot runtime refresh check failed; continuing installed runtime.");
                    Console.WriteLine(ex.Message);
                    Console.ResetColor();
                    Console.WriteLine();
                }
            }

            if (command == "install") return Install();
            if (command == "ensure-hidden-launcher") { EnsureHiddenLauncher(); return 0; }
            if (command == "status") return Status();
            if (command == "menu") return Menu();
            if (command == "self-test") return SelfTest();
            if (command == "git-review") return GitManagedFromArgs("review", args.Skip(1).ToArray());
            if (command == "git-update") return GitManagedFromArgs("update", args.Skip(1).ToArray());
            if (command == "git-reset") return GitManagedFromArgs("reset", args.Skip(1).ToArray());
            if (command == "apply-tweak") return ApplyTweakFromArgs(args.Skip(1).ToArray());
            if (command == "mic-suppression") return MicSuppressionFromArgs(args.Skip(1).ToArray());
            if (command == "source") return SourceFromArgs(args.Skip(1).ToArray());
            if (command == "private-source-self-test") return PrivateSourceSelfTest(args.Skip(1).ToArray());
            if (command == "ai") return AiFromArgs(args.Skip(1).ToArray());
            if (command == "ai-window-toggle") return AiWindowToggle(true);
            if (command == "ai-window-open") return AiWindowToggle(false);
            if (command == "ai-session") { AiRequireUser(); return AiLaunch(new[]{"--return-menu", "--continue"}); }
            if (command == "restore-clipboard-history") return RestorePrivacySexyClipboardHistory();
            if (command == "restore-screenshot-border-control") return RestorePrivacySexyScreenshotBorderControl();
            if (command == "restore-screenshot-border-control-elevated") return RestorePrivacySexyScreenshotBorderControl();
            if (command == "privacy-compat-repair-elevated") return RestoreDetectedPrivacySexyCompatibility();
            if (command == "migrate-legacy-hotkeys") return MigrateLegacyWindowsShellHotkeys(true);
            if (command == "mark-runtime") return MarkRuntimeFromArgs(args.Skip(1).ToArray());
            if (command == "runtime-swap-stop") return RuntimeSwapStopFromArgs(args.Skip(1).ToArray());
            if (command == "runtime-swap-restore") return RuntimeSwapRestoreFromArgs(args.Skip(1).ToArray());
            if (command == "maintenance-self-test") return MaintenanceSelfTest();
            if (command == "source-self-test") return SourceSelfTestFromArgs(args.Skip(1).ToArray());
            if (command == "dots-only") return DotsOnlyFromArgs(args.Skip(1).ToArray());
            if (command == "software") return SoftwareManager();
            if (command == "bar-font-install") return BarFontInstall();
            if (command == "software-reconcile") return SoftwareReconcile();
            if (command == "software-uninstall") return SoftwareUninstallManager();
            if (command == "startup") return StartupManager();
            if (command == "startup-disable-all") return DisableAllManagedStartup(true);
            if (command == "software-audit") return SoftwareCatalogAuditFromArgs(args.Skip(1).ToArray());
            if (command == "ensure-winget") return EnsureWingetAvailable();
            if (command == "acceptance-audit") return AcceptanceAudit();
            if (command == "software-elevated") return SoftwareElevatedFromArgs(args.Skip(1).ToArray());
            if (command == "cursor") return CursorManagerFromArgs(args.Skip(1).ToArray());
            if (command == "window-audit") return WindowAudit();
            if (command == "bar-autohide-toggle") return BarAutoHideToggle();
            if (command == "glazewm-binding-mode-toggle") return GlazeWmBindingModeToggleFromArgs(args.Skip(1).ToArray());
            if (command == "glazewm-window-behavior-toggle") return GlazeWmWindowBehaviorToggle();
            if (command == "theme") return ThemeManagerFromArgs(args.Skip(1).ToArray());
            if (command == "theme-window-toggle") return ThemeWindowToggle();
            if (command == "clipboard-history-open") return ClipboardHistoryOpen();
            if (command == "eartrumpet-mixer-toggle") return EarTrumpetMixerToggle();
            if (command == "eartrumpet-startup") return EarTrumpetStartup();
            if (command == "glazewm-startup") return GlazeWmStartup();
            if (command == "launcher") return LauncherFromArgs(args.Skip(1).ToArray());
            if (command == "yazi-drag") return YaziDragFromArgs(args.Skip(1).ToArray());
            if (command == "power-menu") return PowerMenu(args.Skip(1).ToArray());
            if (command == "btop-toggle") return BtopToggle();
            if (command == "rawaccel-toggle") return RawAccelToggle();
            if (command == "rawaccel-startup") return RawAccelStartup();
            if (command == "gpu-driver") return GpuDriverMaintenance();
            if (command == "gpu-stage-safe") return GpuStageSafeFromArgs(args.Skip(1).ToArray());
            if (command == "gpu-safe-resume") return GpuSafeResumeFromArgs(args.Skip(1).ToArray());
            if (command == "gpu-install") return GpuInstallFromArgs(args.Skip(1).ToArray());
            if (command == "update") return ManagedOperation("update", ResolveStableSource());
            if (command == "reset") return ManagedOperation("reset", ResolveStableSource());
            if (command == "review") return ManagedOperation("review", ResolveStableSource());

            Console.Error.WriteLine("Unknown WGDot native command: " + command);
            Console.Error.WriteLine("Run wgdot with no arguments for the menu.");
            return 2;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("WGDot native error: " + ex.Message);
            return 1;
        }
        finally
        {
            if (stagedRuntime)
            {
                try
                {
                    ScheduleStagedRuntimeInstall();
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine("WGDot runtime install finalization warning: " + ex.Message);
                }
            }
        }
    }

    static bool ShouldAutoRefreshRuntime(string command)
    {
        return
            String.Equals(command, "menu", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(command, "status", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(command, "git-review", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(command, "git-update", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(command, "git-reset", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(command, "dots-only", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(command, "apply-tweak", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(command, "mic-suppression", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(command, "ai", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(command, "restore-screenshot-border-control", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(command, "window-audit", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(command, "software", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(command, "bar-font-install", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(command, "software-reconcile", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(command, "software-uninstall", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(command, "startup", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(command, "startup-disable-all", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(command, "software-audit", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(command, "acceptance-audit", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(command, "cursor", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(command, "gpu-driver", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(command, "update", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(command, "reset", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(command, "review", StringComparison.OrdinalIgnoreCase);
    }

    static bool IsRuntimeSwapInternalCommand(string command)
    {
        return
            String.Equals(command, "runtime-swap-stop", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(command, "runtime-swap-restore", StringComparison.OrdinalIgnoreCase);
    }

    static bool IsStagedRuntimeProcess()
    {
        if (!String.Equals(
                Environment.GetEnvironmentVariable("WGDOT_SKIP_RUNTIME_REFRESH"),
                "1",
                StringComparison.Ordinal))
            return false;

        string currentExe = Path.GetFullPath(Process.GetCurrentProcess().MainModule.FileName);
        string installedExe = Path.GetFullPath(Path.Combine(BinRoot, "wgdot.exe"));
        return !String.Equals(currentExe, installedExe, StringComparison.OrdinalIgnoreCase);
    }

    static void EnsureStateDirectories()
    {
        Directory.CreateDirectory(InstallRoot);
        Directory.CreateDirectory(BinRoot);
        Directory.CreateDirectory(StateRoot);
        Directory.CreateDirectory(CacheRoot);
        Directory.CreateDirectory(BaselineRoot);
    }

    static void WaitForRuntimeWorkerState(string mutexName, bool expected, string label)
    {
        for (int i = 0; i < 100; i++)
        {
            if (NamedMutexExists(mutexName) == expected)
                return;
            System.Threading.Thread.Sleep(50);
        }

        throw new Exception(
            "WGDot " + label + " worker did not " + (expected ? "start." : "stop."));
    }

    static void StartRuntimeWorkerFrom(string exe, string arguments)
    {
        var psi = new ProcessStartInfo();
        psi.FileName = exe;
        psi.Arguments = arguments;
        psi.UseShellExecute = false;
        psi.CreateNoWindow = true;
        psi.WindowStyle = ProcessWindowStyle.Hidden;
        psi.EnvironmentVariables["WGDOT_SKIP_RUNTIME_REFRESH"] = "1";

        Process process = Process.Start(psi);
        if (process == null)
            throw new Exception("Failed to restart WGDot runtime worker '" + arguments + "'.");
    }

    static void CopyRuntimeWithRetry(string source, string destination)
    {
        Exception last = null;
        for (int i = 0; i < 100; i++)
        {
            try
            {
                File.Copy(source, destination, true);
                return;
            }
            catch (IOException ex)
            {
                last = ex;
            }
            catch (UnauthorizedAccessException ex)
            {
                last = ex;
            }

            System.Threading.Thread.Sleep(50);
        }

        throw new IOException(
            "Could not replace the installed WGDot runtime after waiting for active helpers to release it.",
            last);
    }

    static int Install()
    {
        EnsureStateDirectories();

        string currentExe = Process.GetCurrentProcess().MainModule.FileName;
        string targetExe = Path.Combine(BinRoot, "wgdot.exe");
        string sourceRoot = Environment.GetEnvironmentVariable("WGDOT_SOURCE_ROOT");
        if (String.IsNullOrWhiteSpace(sourceRoot)) sourceRoot = FindRepoRoot(AppDomain.CurrentDomain.BaseDirectory);
        if (!String.IsNullOrWhiteSpace(sourceRoot)) sourceRoot = Path.GetFullPath(sourceRoot);
        string sourceRef = Environment.GetEnvironmentVariable("WGDOT_SOURCE_REF") ?? "";
        string sourceRevision = Environment.GetEnvironmentVariable("WGDOT_SOURCE_REVISION") ?? "";
        bool sourceExplicit = String.Equals(
            Environment.GetEnvironmentVariable("WGDOT_SOURCE_EXPLICIT"),
            "1",
            StringComparison.Ordinal);

        bool localCheckout=String.Equals(Environment.GetEnvironmentVariable("WGDOT_LOCAL_CHECKOUT_ONLY"),"1",StringComparison.Ordinal);
        if(localCheckout)
        {
            if(!sourceExplicit||String.IsNullOrEmpty(sourceRoot)||!Regex.IsMatch(sourceRevision,"^[0-9a-fA-F]{40}$"))
                throw new InvalidOperationException("Private checkout requires an explicit branch and immutable revision.");
            ValidateBranchName(sourceRef);
            var head=RunWithTimeout("git.exe",BuildCommandLine(new[]{"-C",sourceRoot,"rev-parse","HEAD"}),null,15000);
            var currentBranch=RunWithTimeout("git.exe",BuildCommandLine(new[]{"-C",sourceRoot,"branch","--show-current"}),null,15000);
            var changes=RunWithTimeout("git.exe",BuildCommandLine(new[]{"-C",sourceRoot,"status","--porcelain","--untracked-files=no"}),null,15000);
            if(head.ExitCode!=0||currentBranch.ExitCode!=0||changes.ExitCode!=0||!String.Equals(head.StdOut.Trim(),sourceRevision,StringComparison.OrdinalIgnoreCase)||currentBranch.StdOut.Trim()!=sourceRef||!String.IsNullOrWhiteSpace(changes.StdOut))
                throw new InvalidOperationException("Local checkout branch, revision or cleanliness verification failed.");
        }

        bool replacingInstalledRuntime =
            !String.Equals(
                Path.GetFullPath(currentExe),
                Path.GetFullPath(targetExe),
                StringComparison.OrdinalIgnoreCase);

        if (replacingInstalledRuntime && File.Exists(targetExe))
        {
            // Migration cleanup only: stop any workers left behind by an older
            // WGDot desktop-helper build. The management-only runtime never
            // restores these workers after replacement.
            bool idle = NamedMutexExists(IdleInhibitorMutexName);
            bool mouse = NamedMutexExists(MouseModeMutexName);
            bool superL = NamedMutexExists(SuperLTestMutexName);
            bool desktop = NamedMutexExists(DesktopWorkerMutexName);

            IntPtr clipboardWindow = FindTopLevelWindowByExactTitle(ClipboardHistoryWindowTitle);
            if (clipboardWindow != IntPtr.Zero)
                PostMessage(clipboardWindow, WmClose, IntPtr.Zero, IntPtr.Zero);

            if (idle) SignalIdleInhibitorStop();
            if (mouse) SignalMouseModeHookStop();
            if (superL) SignalSuperLTestStop();
            if (desktop) SignalDesktopWorkerStop();

            if (idle) WaitForRuntimeWorkerState(IdleInhibitorMutexName, false, "legacy idle inhibitor");
            if (mouse) WaitForRuntimeWorkerState(MouseModeMutexName, false, "legacy mouse-mode");
            if (superL) WaitForRuntimeWorkerState(SuperLTestMutexName, false, "Super+L test");
            if (desktop) WaitForRuntimeWorkerState(DesktopWorkerMutexName, false, "legacy desktop worker");
        }

        if (replacingInstalledRuntime)
            CopyRuntimeWithRetry(currentExe, targetExe);

        EnsureHiddenLauncher();

        if (String.IsNullOrWhiteSpace(TestRootOverride))
        {
            try
            {
                RefreshLauncherAppCache();
            }
            catch
            {
            }
        }

        string cmd = "@echo off\r\n\"%~dp0wgdot.exe\" %*\r\n";
        File.WriteAllText(Path.Combine(BinRoot, "wgdot.cmd"), cmd, Encoding.ASCII);
        AddUserPath(BinRoot);

        var state = new Dictionary<string, object>();
        state["version"] = Version;
        state["installedAt"] = DateTime.UtcNow.ToString("o");
        state["sourceRoot"] = sourceRoot;
        state["sourceRef"] = sourceRef;
        state["sourceRevision"] = sourceRevision;
        state["sourceExplicit"] = sourceExplicit;
        state["sourceProvider"] = ProviderKey();
        state["localCheckoutOnly"] = localCheckout;
        state["executionPolicyIndependent"] = true;
        WriteJson(BootstrapStatePath, state);

        Console.WriteLine("WGDot installed:");
        Console.WriteLine("  " + BinRoot);
        Console.WriteLine();
        Console.WriteLine("User PATH updated for future terminals.");
        Console.WriteLine("PowerShell execution policy was not changed or bypassed.");
        return 0;
    }

    static int Status()
    {
        Console.WriteLine("WGDot native runtime");
        Console.WriteLine("Version: " + Version);
        Console.WriteLine("Install root: " + InstallRoot);
        Console.WriteLine("Executable: " + Process.GetCurrentProcess().MainModule.FileName);
        Console.WriteLine("PowerShell execution policy required: no");
        Console.WriteLine("Update source: " + SourceLabel());

        var state = ReadJson(BootstrapStatePath);
        if (state != null)
        {
            string sourceRoot = GetString(state, "sourceRoot");
            string sourceRef = GetString(state, "sourceRef");
            string sourceRevision = GetString(state, "sourceRevision");
            if (!String.IsNullOrWhiteSpace(sourceRoot)) Console.WriteLine("Runtime source root: " + sourceRoot);
            if (!String.IsNullOrWhiteSpace(sourceRef)) Console.WriteLine("Runtime source ref: " + sourceRef);
            if (!String.IsNullOrWhiteSpace(sourceRevision)) Console.WriteLine("Runtime source revision: " + sourceRevision);
            if (GetBool(state, "sourceExplicit")) Console.WriteLine("Runtime config source: explicit ref testing");
            if (GetBool(state,"localCheckoutOnly")) Console.WriteLine("Runtime refresh: pinned local checkout (explicit private testing)");
            Console.WriteLine("Installed: " + GetString(state, "installedAt"));
        }

        var config = ReadJson(ConfigStatePath);
        if (config != null)
            Console.WriteLine("Stable config: " + GetString(config, "tag") + " @ " + GetString(config, "revision"));

        var git = ReadJson(GitStatePath);
        if (git != null)
            Console.WriteLine("Git test: " + GetString(git, "branch") + " @ " + GetString(git, "revision"));

        Console.WriteLine("Managed selection: " + (File.Exists(InstallStatePath) ? "configured" : "not configured"));
        Console.WriteLine("Baseline: " + (File.Exists(BaselineIndexPath) ? "present" : "not initialized"));
        Console.WriteLine("Recorded backups: " + CountRecordedBackups().ToString(CultureInfo.InvariantCulture));
        Console.WriteLine("Cursor theme: " + CurrentCursorThemeId());

        var gpuState = ReadJson(GpuStatePath);
        if (gpuState != null)
            Console.WriteLine("GPU maintenance: " + GetString(gpuState, "phase") + " (" + GpuVendorLabel(GetString(gpuState, "targetVendor")) + ")");

        return 0;
    }

    static int Menu()
    {
        if (IsSafeMode() && HasPendingGpuSafeModeCleanup())
            return GpuSafeResume(ReadPendingGpuStateSha256());
        if (ShowGpuPendingNotice()) Pause();

        var items = new List<string> {
            "Update managed dots", "Review changes without applying", "Reset / reconfigure managed dots",
            "Backup manager", "Software / startup manager", "GPU driver maintenance",
            "Cursor theme switcher", "Windows tweaks / integrations", "AI Management",
            "Version / status", "Manual PowerShell fallback", "Development / testing", "Update source (GitHub/Forgejo)", "Exit"
        };
        var groups = new Dictionary<int,string> {{0,"Managed configuration"},{4,"System maintenance"},{9,"Support & development"}};
        while (true)
        {
            int choice = ReadGroupedChoice("maintenance", "Maintenance", items, 0, groups);
            if (choice < 0 || choice == 13) return 0;
            try
            {
                switch (choice)
                {
                    case 0: ManagedOperation("update", ResolveStableSource()); Pause(); break;
                    case 1: ManagedOperation("review", ResolveStableSource()); Pause(); break;
                    case 2: ManagedOperation("reset", ResolveStableSource()); Pause(); break;
                    case 3: BackupManager(); break;
                    case 4: SoftwareManager(); break;
                    case 5: GpuDriverMaintenance(); break;
                    case 6: CursorManager(); break;
                    case 7: TweakManager(); break;
                    case 8: AiMenu(); break;
                    case 9: WriteTitle("Version / status"); Status(); Pause(); break;
                    case 10: ShowManualFallback(); Pause(); break;
                    case 11: ShowDevelopmentMenu(); break;
                    case 12: SourceMenu(); break;
                }
            }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("ERROR: " + ex.Message);
                Console.ResetColor();
                Pause();
            }
        }
    }

    // Optional AI maintenance; no entry in the ordinary software reconcile plan.
    static readonly string AiRoot = Path.Combine(InstallRoot, "ai");
    const string AiOpenCodeId = "Anomaly.OpenCode";
    const string AiLocalEndpoint = "http://127.0.0.1:11434";

    static void AiRequireUser()
    {
        if (IsAdministrator()) throw new InvalidOperationException("Run AI Management in a normal, non-elevated terminal.");
    }

    static bool AiConfirm(string message)
    {
        if (Console.IsInputRedirected) throw new InvalidOperationException("An interactive confirmation is required.");
        Console.Write(message + " [y/N]: ");
        return String.Equals((Console.ReadLine() ?? "").Trim(), "y", StringComparison.OrdinalIgnoreCase);
    }

    static string AiInput(string message)
    {
        if (Console.IsInputRedirected) throw new InvalidOperationException("An interactive terminal is required.");
        Console.Write(message + ": ");
        return (Console.ReadLine() ?? "").Trim();
    }

    static string AiQuote(string value)
    {
        var result = new StringBuilder();
        result.Append('"');
        int slashes = 0;
        foreach (char c in value ?? "")
        {
            if (c == '\\') { slashes++; continue; }
            if (c == '"') result.Append('\\', slashes * 2 + 1);
            else result.Append('\\', slashes);
            slashes = 0;
            result.Append(c);
        }
        result.Append('\\', slashes * 2);
        result.Append('"');
        return result.ToString();
    }

    static string AiArguments(IEnumerable<string> args)
    {
        return String.Join(" ", args.Select(AiQuote).ToArray());
    }

    static int AiRun(string exe, params string[] args)
    {
        if (String.IsNullOrEmpty(exe)) throw new InvalidOperationException("Required executable is not installed.");
        using (Process process = Process.Start(new ProcessStartInfo(exe, AiArguments(args)) {
            UseShellExecute = false, CreateNoWindow = false }))
        {
            if (process == null) throw new InvalidOperationException("Could not start application.");
            process.WaitForExit();
            return process.ExitCode;
        }
    }

    static void AiRequireSuccess(int code)
    {
        if (code != 0) throw new InvalidOperationException("Native command failed (exit " + code + ").");
    }

    static void AiNoReparse(string path)
    {
        for (string current = Path.GetFullPath(path); !String.IsNullOrEmpty(current); current = Path.GetDirectoryName(current))
        {
            if ((File.Exists(current) || Directory.Exists(current)) &&
                (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("Reparse point refused: " + current);
        }
    }

    static string AiPackageRoot(string id)
    {
        if (id != "opencode" && id != "ollama") throw new ArgumentException("Choose opencode or ollama.");
        return Path.Combine(AiRoot, id);
    }

    static string AiReceipt(string id) { return Path.Combine(AiPackageRoot(id), ".wgdot-package.json"); }

    static string AiContained(string root, string relative)
    {
        if (String.IsNullOrWhiteSpace(relative) || Path.IsPathRooted(relative) || relative.IndexOf(':') >= 0)
            throw new InvalidOperationException("Unsafe relative path.");
        string full = Path.GetFullPath(Path.Combine(root, relative));
        if (!full.StartsWith(Path.GetFullPath(root).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Path escapes package root.");
        return full;
    }

    static Dictionary<string, object> AiReadReceipt(string id)
    {
        string root = AiPackageRoot(id);
        if (!Directory.Exists(root)) return null;
        AiNoReparse(root);
        AiNoReparse(AiReceipt(id));
        var receipt = ReadJson(AiReceipt(id));
        if (receipt == null || GetString(receipt, "package") != id)
            throw new InvalidOperationException("Unrecognized package directory; no changes made: " + root);
        return receipt;
    }

    static void AiTree(string root, string directory, Dictionary<string, object> files, bool skipReceipt)
    {
        AiNoReparse(directory);
        foreach (string file in Directory.GetFiles(directory))
        {
            AiNoReparse(file);
            string relative = file.Substring(root.Length + 1);
            if (skipReceipt && relative == ".wgdot-package.json") continue;
            files.Add(relative, Sha256OrNull(file));
        }
        foreach (string child in Directory.GetDirectories(directory))
            AiTree(root, child, files, false);
    }

    static Dictionary<string, object> AiOwned(string id)
    {
        var receipt = AiReadReceipt(id);
        if (receipt == null) return null;
        var expected = GetDictionary(receipt, "files");
        var actual = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        string root = AiPackageRoot(id);
        AiTree(root, root, actual, true);
        if (actual.Count != expected.Count || actual.Any(x => !expected.ContainsKey(x.Key) ||
            !String.Equals(Convert.ToString(x.Value), Convert.ToString(expected[x.Key]), StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Managed files changed; update/removal refused. Preserve or inspect them manually.");
        string exe = AiContained(root, GetString(receipt, "exe"));
        if (!File.Exists(exe) || !String.Equals(Path.GetFileName(exe), id + ".exe", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Managed executable receipt is invalid.");
        return receipt;
    }

    static string AiIndependent(string id)
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string[] known = {
            Path.Combine(home, "." + id, "bin", id + ".exe"),
            Path.Combine(local, "Microsoft", "WinGet", "Links", id + ".exe"),
            Path.Combine(local, "Programs", id, id + ".exe"),
            Path.Combine(programFiles, id, id + ".exe")
        };
        string found = FindRegisteredAppPath(id + ".exe");
        var paths = new List<string>(known);
        if (!String.IsNullOrWhiteSpace(found)) paths.Insert(0, found);
        foreach (string path in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
        {
            if (String.IsNullOrWhiteSpace(path)) continue;
            try {
                string expanded = Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
                if (Path.IsPathRooted(expanded)) paths.Add(Path.Combine(expanded, id + ".exe"));
            } catch (ArgumentException) { }
        }
        string own = AiPackageRoot(id).TrimEnd('\\') + "\\";
        return paths.FirstOrDefault(x => File.Exists(x) &&
            !Path.GetFullPath(x).StartsWith(own, StringComparison.OrdinalIgnoreCase));
    }

    static string AiExecutable(string id)
    {
        var receipt = AiReadReceipt(id);
        if (receipt != null)
        {
            string exe = AiContained(AiPackageRoot(id), GetString(receipt, "exe"));
            if (!File.Exists(exe)) throw new InvalidOperationException("Managed executable is missing.");
            return exe;
        }
        return AiIndependent(id);
    }

    static string AiVersion(string exe)
    {
        if (String.IsNullOrEmpty(exe)) return "";
        var result = RunWithTimeout(exe, "--version", null, 15000);
        if (result.ExitCode != 0 || result.TimedOut) return "";
        Match m = Regex.Match(result.StdOut ?? "", @"(?<![0-9])([0-9]+\.[0-9]+\.[0-9]+)(?![0-9])");
        return m.Success ? m.Groups[1].Value : "";
    }

    static string AiOpenCode()
    {
        string exe = AiExecutable("opencode");
        if (!AiVersion(exe).StartsWith("2.", StringComparison.Ordinal))
            throw new InvalidOperationException("A verified OpenCode v2 executable is required. Existing v1 installations are not migrated by WGDot.");
        return exe;
    }

    static string AiPathReceipt(string id) { return Path.Combine(AiRoot,id+"-path.json"); }

    static void AiRemoveNativePath(string id)
    {
        if(!String.IsNullOrEmpty(TestRootOverride))return;
        string receipt=AiPathReceipt(id);AiNoReparse(receipt);
        var saved=ReadJson(receipt);
        if(saved==null)return;
        string entry=GetString(saved,"entry");
        if(String.IsNullOrEmpty(entry) || !Path.IsPathRooted(entry) ||
            !Path.GetFullPath(entry).StartsWith(AiPackageRoot(id).TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase) &&
            !String.Equals(Path.GetFullPath(entry),AiPackageRoot(id),StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Unrecognized AI PATH receipt.");
        using(var key=Registry.CurrentUser.OpenSubKey("Environment",true))
        {
            if(key!=null)
            {
                string current=Convert.ToString(key.GetValue("Path","",RegistryValueOptions.DoNotExpandEnvironmentNames));
                var parts=current.Split(';').ToList();
                int exact=parts.Count(x=>String.Equals(x,entry,StringComparison.Ordinal));
                if(exact>1)throw new InvalidOperationException("Duplicate managed PATH entries; leave them for manual review.");
                if(exact==1)
                {
                    parts.Remove(entry);
                    key.SetValue("Path",String.Join(";",parts.ToArray()),key.GetValueKind("Path"));
                    BroadcastEnvironmentChange();
                }
            }
        }
        File.Delete(receipt);
    }

    static void AiRegisterNativePath(string id)
    {
        if(!String.IsNullOrEmpty(TestRootOverride))return;
        if(AiReadReceipt(id)==null)return;
        string entry=Path.GetDirectoryName(AiExecutable(id)), receipt=AiPathReceipt(id);
        AiNoReparse(receipt);
        var prior=ReadJson(receipt);
        if(prior!=null && GetString(prior,"entry")!=entry)AiRemoveNativePath(id);
        using(var key=Registry.CurrentUser.CreateSubKey("Environment"))
        {
            string current=Convert.ToString(key.GetValue("Path","",RegistryValueOptions.DoNotExpandEnvironmentNames));
            if(current.Split(';').Any(x=>String.Equals(Environment.ExpandEnvironmentVariables(x.Trim().Trim('"')).TrimEnd('\\'),entry.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase)))return;
            if(!AiConfirm("Add the managed "+id+" directory to your user PATH for future terminals"))return;
            // Re-read after confirmation; never replace an unrelated entry.
            current=Convert.ToString(key.GetValue("Path","",RegistryValueOptions.DoNotExpandEnvironmentNames));
            if(current.Split(';').Any(x=>String.Equals(Environment.ExpandEnvironmentVariables(x.Trim().Trim('"')).TrimEnd('\\'),entry.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase)))return;
            RegistryValueKind kind=key.GetValue("Path",null)!=null?key.GetValueKind("Path"):RegistryValueKind.ExpandString;
            key.SetValue("Path",String.IsNullOrEmpty(current)?entry:current.TrimEnd(';')+";"+entry,kind);
            WriteTextAtomic(receipt,Json.Serialize(new Dictionary<string,object>{{"entry",entry}}));
        }
        BroadcastEnvironmentChange();
        Console.WriteLine("Native "+id+" command available in future terminals.");
    }

    static bool AiIndependentShim(string id)
    {
        string own=AiPackageRoot(id).TrimEnd('\\')+"\\";
        var paths=new List<string>((Environment.GetEnvironmentVariable("PATH")??"").Split(';'));
        paths.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"npm"));
        foreach(string path in paths)
        {
            try
            {
                string expanded=Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
                if(!Path.IsPathRooted(expanded))continue;
                foreach(string ext in new[]{".cmd",".bat"})
                {
                    string candidate=Path.GetFullPath(Path.Combine(expanded,id+ext));
                    if(!candidate.StartsWith(own,StringComparison.OrdinalIgnoreCase)&&File.Exists(candidate))return true;
                }
            }
            catch(ArgumentException){}
        }
        return false;
    }

    static string AiPackageStatus(string id)
    {
        try
        {
            var receipt = AiReadReceipt(id);
            if (receipt != null)
                return File.Exists(AiContained(AiPackageRoot(id), GetString(receipt, "exe"))) ?
                    "managed " + GetString(receipt, "version") : "managed executable missing";
            return !String.IsNullOrEmpty(AiIndependent(id)) ? "independent installation" : AiIndependentShim(id) ? "independent command wrapper (native maintenance)" : "not detected";
        }
        catch (Exception) { return "unrecognized / damaged installation"; }
    }

    static Dictionary<string, object> AiJsonRequest(string address, string method, object body, int timeout)
    {
        var request = (HttpWebRequest)WebRequest.Create(address);
        request.Method = method;
        request.Timeout = timeout;
        request.ReadWriteTimeout = timeout;
        request.AllowAutoRedirect = false;
        request.UserAgent = "WGDot-AI";
        request.Accept = "application/json";
        if (new Uri(address).IsLoopback) request.Proxy = null;
        if (body != null)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(Json.Serialize(body));
            request.ContentType = "application/json";
            request.ContentLength = bytes.Length;
            using (var stream = request.GetRequestStream()) stream.Write(bytes, 0, bytes.Length);
        }
        using (var response = (HttpWebResponse)request.GetResponse())
        {
            if ((int)response.StatusCode < 200 || (int)response.StatusCode >= 300)
                throw new InvalidOperationException("Unexpected HTTP response.");
            using (var reader = new StreamReader(response.GetResponseStream()))
            {
                var output = new StringBuilder();
                char[] buffer = new char[4096];
                int count;
                while ((count = reader.Read(buffer, 0, buffer.Length)) > 0)
                {
                    output.Append(buffer, 0, count);
                    if (output.Length > 16 * 1024 * 1024) throw new InvalidOperationException("JSON response too large.");
                }
                if (method == "DELETE" && output.Length == 0) return new Dictionary<string, object>();
                var parsed = Json.DeserializeObject(output.ToString()) as Dictionary<string, object>;
                if (parsed == null) throw new InvalidOperationException("Invalid JSON object.");
                return parsed;
            }
        }
    }

    static string AiArchitecture()
    {
        string arch = Environment.GetEnvironmentVariable("PROCESSOR_ARCHITEW6432") ??
            Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE") ?? "";
        if (arch.Equals("AMD64", StringComparison.OrdinalIgnoreCase)) return "x64";
        if (arch.Equals("ARM64", StringComparison.OrdinalIgnoreCase)) return "arm64";
        throw new InvalidOperationException("Unsupported Windows architecture: " + arch);
    }

    static void AiExtract(string archive, string root)
    {
        using (var zip = ZipFile.OpenRead(archive))
        {
            foreach (var entry in zip.Entries)
            {
                if (String.IsNullOrEmpty(entry.FullName)) continue;
                string target = AiContained(root, entry.FullName.Replace('/', '\\'));
                if (entry.FullName.EndsWith("/") || entry.FullName.EndsWith("\\"))
                {
                    Directory.CreateDirectory(target);
                    continue;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                using (var input = entry.Open())
                using (var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    input.CopyTo(output);
            }
        }
    }

    static void AiRequireStopped(string id)
    {
        // Do not terminate existing clients, services, or independent installations.
        var processes = Process.GetProcessesByName(id);
        try {
            if (processes.Length != 0) throw new InvalidOperationException("Close " + id + " and its native server before package maintenance.");
        } finally { foreach (var process in processes) process.Dispose(); }
    }

    static int AiPackageChange(string id, string action)
    {
        AiRequireUser();
        string root = AiPackageRoot(id);
        AiNoReparse(AiRoot);
        Directory.CreateDirectory(AiRoot);
        AiNoReparse(Path.Combine(AiRoot, ".maintenance.lock"));
        using (var packageLock = new FileStream(Path.Combine(AiRoot, ".maintenance.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            var previous = AiOwned(id);
            if (action == "install" && (previous != null || !String.IsNullOrEmpty(AiIndependent(id)) || AiIndependentShim(id)))
                throw new InvalidOperationException("Already installed or independently detected; no new installation performed.");
            if (action != "install" && previous == null)
                throw new InvalidOperationException("WGDot does not own this installation.");
            if (action == "uninstall")
            {
                if (!AiConfirm("Remove only verified WGDot-owned " + id + " binaries? Configuration, models and sessions remain")) return 0;
                AiRequireStopped(id);
                AiOwned(id);
                string retired = root + ".removed-" + Guid.NewGuid().ToString("N");
                Directory.Move(root, retired);
                AiRemoveNativePath(id);
                if (id == "opencode") AiRemoveShortcut();
                Console.WriteLine("Uninstalled from WGDot. Retained recovery copy: " + retired);
                return 0;
            }
            if (action != "install" && action != "update") throw new ArgumentException("Invalid package action.");
            string arch = AiArchitecture();
            string upstream = id == "opencode" ? "anomalyco/opencode" : "ollama/ollama";
            if (id == "ollama" && arch != "x64")
                throw new InvalidOperationException("WGDot currently supports the verified x64 Ollama archive only. Use the official Windows installation instructions for other architectures.");
            Console.WriteLine("Checking official release metadata (no installation yet)...");
            var release = AiJsonRequest("https://api.github.com/repos/" + upstream + "/releases/latest", "GET", null, 30000);
            string tag = GetString(release, "tag_name");
            if (!Regex.IsMatch(tag, @"^v[0-9]+\.[0-9]+\.[0-9]+$") ||
                GetBool(release, "draft") || GetBool(release, "prerelease") ||
                (id == "opencode" && !tag.StartsWith("v2.", StringComparison.Ordinal)))
                throw new InvalidOperationException("Latest official release is not a supported stable version.");
            string version = tag.Substring(1);
            bool rocm = id=="ollama" && previous!=null && GetBool(previous,"rocm");
            if(id=="ollama" && !rocm && AiGpus().Any(x=>x.Vendor==0x1002 && x.DedicatedVideo.ToUInt64()>=3UL*1073741824UL))
                rocm=AiConfirm("Include official AMD ROCm libraries? Larger download; use only with a supported driver");
            if (previous != null && new Version(version).CompareTo(new Version(GetString(previous, "version"))) <= 0 &&
                !(rocm && !GetBool(previous,"rocm") && version==GetString(previous,"version")))
            {
                Console.WriteLine("No newer supported official release.");
                if(id=="opencode")AiDefaultPersonality(AiOpenCode());
                return 0;
            }
            string assetName = id == "opencode" ?
                (arch == "x64" ? "opencode-windows-x64-baseline.zip" : "opencode-windows-arm64.zip") :
                "ollama-windows-amd64.zip";
            var asset = GetList(release, "assets").Select(AsDictionary).SingleOrDefault(x => GetString(x, "name") == assetName);
            if (asset == null) throw new InvalidOperationException("Official archive not present: " + assetName);
            string digest = GetString(asset, "digest");
            string url = "https://github.com/" + upstream + "/releases/download/" + tag + "/" + assetName;
            if (!Regex.IsMatch(digest, "^sha256:[a-fA-F0-9]{64}$") || GetString(asset, "browser_download_url") != url)
                throw new InvalidOperationException("Official archive identity or published SHA-256 missing.");
            if (!AiConfirm(action + " " + id + " " + version + " for " + arch + " (software approval required; no model download or service start)")) return 0;
            AiRequireStopped(id);
            string stage = Path.Combine(AiRoot, ".stage-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            try
            {
                string archive = Path.Combine(stage, assetName);
                string winget = FindWingetExe();
                bool downloaded = false;
                if (id == "opencode" && !String.IsNullOrEmpty(winget))
                {
                    string[] exact = { "--id", AiOpenCodeId, "--exact", "--version", version, "--source", "winget", "--architecture", arch, "--disable-interactivity" };
                    var probe = RunWithTimeout(winget, AiArguments(new[] { "show" }.Concat(exact)), null, 30000);
                    if (probe.ExitCode == 0)
                    {
                        Console.WriteLine("Downloading exact WinGet package...");
                        string download = Path.Combine(stage, "winget");
                        Directory.CreateDirectory(download);
                        AiRequireSuccess(AiRun(winget, new[] { "download" }.Concat(exact).Concat(new[] {
                            "--download-directory", download, "--skip-dependencies" }).ToArray()));
                        var allowedDigests=new HashSet<string>(StringComparer.OrdinalIgnoreCase){digest.Substring(7)};
                        if(arch=="x64")
                        {
                            var standard=GetList(release,"assets").Select(AsDictionary).SingleOrDefault(x=>GetString(x,"name")=="opencode-windows-x64.zip");
                            if(standard!=null && GetString(standard,"browser_download_url")=="https://github.com/"+upstream+"/releases/download/"+tag+"/opencode-windows-x64.zip" &&
                                Regex.IsMatch(GetString(standard,"digest"),"^sha256:[a-fA-F0-9]{64}$"))allowedDigests.Add(GetString(standard,"digest").Substring(7));
                        }
                        string[] matches=Directory.GetFiles(download,"*.zip",SearchOption.AllDirectories).Where(x=>allowedDigests.Contains(Sha256OrNull(x))).ToArray();
                        if(matches.Length!=1)throw new InvalidOperationException("WinGet archive did not match an official release digest.");
                        digest="sha256:"+Sha256OrNull(matches[0]);
                        File.Move(matches[0],archive);
                        downloaded = true;
                    }
                    else if (probe.TimedOut || (probe.ExitCode != unchecked((int)0x8A150014) &&
                        probe.ExitCode != unchecked((int)0x8A150017) && probe.ExitCode != unchecked((int)0x8A150010)))
                        throw new InvalidOperationException("WinGet lookup failed ("+probe.ExitCode.ToString("X8")+"); no standalone fallback after an ambiguous error.");
                }
                if (!downloaded)
                {
                    if (!AiConfirm("Download the official standalone archive directly from " + upstream + "? Do not continue if organizational policy requires WinGet")) return 0;
                    using (var client = new WebClient())
                    {
                        client.Headers[HttpRequestHeader.UserAgent] = "WGDot-AI";
                        client.DownloadFile(url, archive);
                    }
                }
                if (!String.Equals(Sha256OrNull(archive), digest.Substring(7), StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Official archive SHA-256 mismatch.");
                string payload = Path.Combine(stage, "payload");
                Directory.CreateDirectory(payload);
                AiExtract(archive, payload);
                if(rocm)
                {
                    string name="ollama-windows-amd64-rocm.zip";
                    var extra=GetList(release,"assets").Select(AsDictionary).SingleOrDefault(x=>GetString(x,"name")==name);
                    string extraUrl="https://github.com/"+upstream+"/releases/download/"+tag+"/"+name;
                    string extraHash=extra==null?"":GetString(extra,"digest");
                    if(extra==null || GetString(extra,"browser_download_url")!=extraUrl || !Regex.IsMatch(extraHash,"^sha256:[0-9a-fA-F]{64}$"))
                        throw new InvalidOperationException("Verified ROCm archive metadata unavailable.");
                    Console.WriteLine("Downloading matching ROCm package...");
                    string extraArchive=Path.Combine(stage,name);
                    using(var client=new WebClient()){client.Headers[HttpRequestHeader.UserAgent]="WGDot-AI";client.DownloadFile(extraUrl,extraArchive);}
                    if(!String.Equals(Sha256OrNull(extraArchive),extraHash.Substring(7),StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("ROCm archive digest mismatch.");
                    AiExtract(extraArchive,payload);
                }
                string exe = Directory.GetFiles(payload, id + ".exe", SearchOption.AllDirectories).Single();
                string relative = exe.Substring(payload.Length + 1);
                var inventory = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                AiTree(payload, payload, inventory, false);
                WriteJson(Path.Combine(payload, ".wgdot-package.json"), new Dictionary<string, object> {
                    {"package", id}, {"version", version}, {"exe", relative}, {"archiveSha256", digest.Substring(7)}, {"rocm",rocm}, {"files", inventory}
                });
                if (!IsWindowsExecutableFile(exe)) throw new InvalidOperationException("Staged executable is not a Windows PE file.");
                if (id == "opencode" && AiVersion(exe) != version)
                    throw new InvalidOperationException("Staged OpenCode version did not match the release.");
                AiRequireStopped(id);
                string backup = null;
                if (previous != null)
                {
                    AiOwned(id);
                    backup = root + ".previous-" + Guid.NewGuid().ToString("N");
                    Directory.Move(root, backup);
                }
                try { Directory.Move(payload, root); }
                catch
                {
                    if (backup != null && !Directory.Exists(root)) Directory.Move(backup, root);
                    throw;
                }
                AiOwned(id);
                Console.WriteLine("Verified package deployed: " + root);
                if (backup != null) Console.WriteLine("Previous version retained at " + backup);
                if (id == "opencode")
                {
                    AiDefaultTheme(AiOpenCode());
                    AiDefaultPersonality(AiOpenCode());
                    AiShortcut();
                }
                AiRegisterNativePath(id);
                return 0;
            }
            finally { SafeDeleteDirectory(stage); }
        }
    }

    static string AiConfigDirectory(string exe)
    {
        if (!String.IsNullOrEmpty(TestRootOverride)) throw new InvalidOperationException("Live OpenCode config access disabled under isolated test root.");
        var result = RunWithTimeout(exe, "debug paths config", null, 15000);
        string path = (result.StdOut ?? "").Trim();
        if (result.ExitCode != 0 || result.TimedOut || path.IndexOfAny(new[] {'\r', '\n'}) >= 0 ||
            !Path.IsPathRooted(path) || String.IsNullOrEmpty(Path.GetDirectoryName(path)))
            throw new InvalidOperationException("Native OpenCode configuration path could not be verified.");
        AiNoReparse(path);
        return path;
    }

    static void AiCreateJson(string file, object data)
    {
        AiNoReparse(file);
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        using (var stream = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        using (var writer = new StreamWriter(stream, new UTF8Encoding(false))) writer.Write(Json.Serialize(data));
    }

    static void AiDefaultTheme(string exe)
    {
        try
        {
            string dir = AiConfigDirectory(exe);
            foreach(string name in new[]{"cli.json","cli.jsonc","tui.json","tui.jsonc","opencode.json","opencode.jsonc"})
            {string path=Path.Combine(dir,name);AiNoReparse(path);if(File.Exists(path))return;}
            AiCreateJson(Path.Combine(dir, "cli.json"), new Dictionary<string, object> {
                {"theme", new Dictionary<string, object> {{"name", "system"}, {"mode", "system"}}}
            });
        }
        catch (Exception ex) { Console.WriteLine("Theme not changed: " + ex.Message + ". Use native /themes."); }
    }

    // The canonical personality is an optional maintenance download, never a
    // launch dependency. Exact installed bytes distinguish managed from user edits.
    const string AiPersonalityUrl = "https://raw.githubusercontent.com/dillacorn/LLM-personality/main/README.md";
    const int AiPersonalityLimit = 65536;
    static readonly UTF8Encoding AiPersonalityUtf8 = new UTF8Encoding(false, true);

    static byte[] AiPersonalityParse(byte[] raw)
    {
        if(raw.Length > AiPersonalityLimit) throw new InvalidOperationException("Personality response too large.");
        string text=AiPersonalityUtf8.GetString(raw).Replace("\r\n","\n");
        if(text.Any(c=>c<32 && c!='\n' && c!='\t')) throw new InvalidOperationException("Unexpected control characters.");
        var counts=Regex.Matches(text,@"^Character count: \*\*([0-9,]+)\*\*$",RegexOptions.Multiline);
        string fence=new string((char)96,3);
        var blocks=Regex.Matches(text,"^"+fence+"text\n(.*?)\n"+fence+"$",RegexOptions.Multiline|RegexOptions.Singleline);
        if(!text.StartsWith("# LLM Personality\n",StringComparison.Ordinal)||counts.Count!=1||blocks.Count!=1)
            throw new InvalidOperationException("Unrecognized LLM-personality README format.");
        string prompt=blocks[0].Groups[1].Value;
        if(!prompt.StartsWith("Purpose:\n",StringComparison.Ordinal)||!prompt.Contains("\nGuardrails:\n")||!prompt.Contains("\nCommunication:\n"))
            throw new InvalidOperationException("Incomplete personality.");
        int expected, length=prompt.Count(c=>!Char.IsLowSurrogate(c));
        if(!Int32.TryParse(counts[0].Groups[1].Value.Replace(",",""),NumberStyles.None,CultureInfo.InvariantCulture,out expected)||
           length<100||length>20000||length!=expected)
            throw new InvalidOperationException("Personality character count mismatch.");
        return AiPersonalityUtf8.GetBytes(prompt+"\n");
    }

    static byte[] AiPersonalityFetch()
    {
        var request=(HttpWebRequest)WebRequest.Create(AiPersonalityUrl);
        request.Method="GET";request.Timeout=10000;request.ReadWriteTimeout=5000;
        request.AllowAutoRedirect=false;request.UserAgent="WGDot-AI";
        var watch=Stopwatch.StartNew();
        using(var response=(HttpWebResponse)request.GetResponse())
        {
            if(response.StatusCode!=HttpStatusCode.OK||response.ContentLength>AiPersonalityLimit)
                throw new InvalidOperationException("Unexpected upstream HTTP response.");
            using(var stream=response.GetResponseStream())
            using(var output=new MemoryStream())
            {
                byte[] buffer=new byte[4096];int count;
                while((count=stream.Read(buffer,0,buffer.Length))>0)
                {
                    if(output.Length+count>AiPersonalityLimit||watch.ElapsedMilliseconds>12000)
                        throw new InvalidOperationException("Personality download exceeded its limit.");
                    output.Write(buffer,0,count);
                }
                return AiPersonalityParse(output.ToArray());
            }
        }
    }

    static byte[] AiPersonalityRead(string path)
    {
        AiNoReparse(path);
        if(Directory.Exists(path)) throw new InvalidOperationException("Instruction path is a directory.");
        if(!File.Exists(path)) return null;
        using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
        {
            if(stream.Length>AiPersonalityLimit) throw new InvalidOperationException("Instruction file too large.");
            byte[] data=new byte[(int)stream.Length];int offset=0;
            while(offset<data.Length)
            {
                int count=stream.Read(data,offset,data.Length-offset);
                if(count==0)throw new IOException("Instruction file changed during read.");
                offset+=count;
            }
            if(stream.ReadByte()!=-1)throw new IOException("Instruction file changed during read.");
            return data;
        }
    }

    static bool AiPersonalitySame(byte[] a,byte[] b)
    {
        return a==null?b==null:b!=null&&a.SequenceEqual(b);
    }

    static string AiPersonalityState(byte[] live,byte[] snapshot)
    {
        return live==null?"Disabled":snapshot!=null&&AiPersonalitySame(live,snapshot)?"Enabled":"User-managed";
    }

    static void AiPersonalityStore(string path,byte[] value,byte[] expected)
    {
        AiNoReparse(path);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        AiNoReparse(path);
        string tmp=path+".wgdot-"+Guid.NewGuid().ToString("N");
        try
        {
            using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {stream.Write(value,0,value.Length);stream.Flush(true);}
            if(!AiPersonalitySame(AiPersonalityRead(path),expected))
                throw new InvalidOperationException("Instructions changed during maintenance; preserved.");
            if(expected==null)File.Move(tmp,path);
            else File.Replace(tmp,path,null);
        }
        finally{SafeDeleteFile(tmp);}
    }

    static string AiPersonalityApply(string action,string dir,string marker,Func<byte[]> fetch)
    {
        string path=Path.Combine(dir,"AGENTS.md");
        byte[] live=AiPersonalityRead(path),snapshot=AiPersonalityRead(marker);
        string state=AiPersonalityState(live,snapshot);
        if(action=="status")return state;
        if(action=="default"&&(state=="User-managed"||(state=="Disabled"&&snapshot!=null)))return state;
        if(action=="toggle")action=state=="Enabled"?"disable":state=="Disabled"?"enable":"protected";
        if(state=="User-managed")throw new InvalidOperationException("Existing global instructions are user-managed and preserved.");
        if(action=="disable"&&state=="Disabled"||action=="enable"&&state=="Enabled")return state;
        if(action=="update"&&state!="Enabled")throw new InvalidOperationException("Enable the managed personality before updating.");
        if(action!="default"&&action!="enable"&&action!="disable"&&action!="update")throw new ArgumentException("Unknown personality action.");
        AiNoReparse(marker);
        Directory.CreateDirectory(Path.GetDirectoryName(marker));
        string lockPath=marker+".lock";AiNoReparse(lockPath);
        using(var guard=new FileStream(lockPath,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))
        {
            if(!AiPersonalitySame(AiPersonalityRead(path),live)||!AiPersonalitySame(AiPersonalityRead(marker),snapshot))
                throw new InvalidOperationException("Instructions changed during maintenance; preserved.");
            if(action=="disable")
            {
                if(!AiPersonalitySame(AiPersonalityRead(path),snapshot))throw new InvalidOperationException("Instructions changed; preserved.");
                File.Delete(path);
                Console.WriteLine("Disabled evidence-first personality; opt-out retained.");
                return "Disabled";
            }
            byte[] value;
            try{value=fetch();}
            catch(Exception ex)
            {
                if(action!="enable"||snapshot==null||snapshot.Length==0)
                    throw new InvalidOperationException("Upstream unavailable or invalid; existing instructions retained.",ex);
                value=snapshot;
                Console.WriteLine("Upstream unavailable; using last installed personality.");
            }
            if(!AiPersonalitySame(AiPersonalityRead(path),live)||!AiPersonalitySame(AiPersonalityRead(marker),snapshot))
                throw new InvalidOperationException("Instructions changed during download; preserved.");
            if(AiPersonalitySame(value,live))
            {
                if(action=="update")Console.WriteLine("Personality is current.");
                return "Enabled";
            }
            AiPersonalityStore(path,value,live);
            try{AiPersonalityStore(marker,value,snapshot);}
            catch(Exception ex){throw new InvalidOperationException("Personality written, but ownership snapshot failed; live file preserved as user-managed.",ex);}
            Console.WriteLine(live==null?"Enabled evidence-first personality.":"Updated evidence-first personality.");
            return "Enabled";
        }
    }

    static string AiPersonality(string action,string exe)
    {
        string dir=AiConfigDirectory(exe);
        string key;
        using(var sha=SHA256.Create())
            key=BitConverter.ToString(sha.ComputeHash(AiPersonalityUtf8.GetBytes(Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar).ToUpperInvariant()))).Replace("-","").ToLowerInvariant();
        return AiPersonalityApply(action,dir,Path.Combine(AiRoot,"opencode-personality-"+key),AiPersonalityFetch);
    }

    static void AiDefaultPersonality(string exe)
    {
        try{AiPersonality("default",exe);}
        catch(Exception ex){Console.WriteLine("Personality not changed: "+ex.Message);}
    }

    // Only ordinary, approved updates call this. Missing, independently
    // installed, opted-out and customized configurations are not adopted.
    static void AiRefreshPersonalityAfterUpdate()
    {
        if(!String.IsNullOrEmpty(TestRootOverride)||IsAdministrator())return;
        try
        {
            string exe=AiExecutable("opencode");
            if(String.IsNullOrEmpty(exe))return;
            if(!AiVersion(exe).StartsWith("2.",StringComparison.Ordinal))
                throw new InvalidOperationException("A verified OpenCode v2 executable is required.");
            AiRefreshPersonalityAfterUpdate(exe,()=>AiOwned("opencode")!=null,AiPersonality);
        }
        catch(Exception ex){Console.WriteLine("Personality refresh not completed: "+ex.Message);}
    }

    static void AiRefreshPersonalityAfterUpdate(string exe,Func<bool> owned,Func<string,string,string> apply)
    {
        if(String.IsNullOrEmpty(exe))return;
        string state=apply("status",exe);
        if(state=="Enabled")apply("update",exe);
        else if(state=="Disabled"&&owned())apply("default",exe);
    }

    static string AiPersonalityLabel()
    {
        try{return AiPersonality("status",AiOpenCode());}
        catch(Exception){return "Unavailable / user-managed";}
    }

    static string AiShortcutPath()
    {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "OpenCode (WGDot).lnk");
    }

    static string AiShortcutReceipt() { return Path.Combine(AiRoot, "shortcut.sha256"); }

    static void AiShortcut()
    {
        string client=AiOpenCode();
        if(!String.IsNullOrEmpty(TestRootOverride)){Console.WriteLine("Start menu registration skipped under isolated test root.");return;}
        string link=AiShortcutPath(), receipt=AiShortcutReceipt();
        AiNoReparse(link);AiNoReparse(receipt);
        string prior=Sha256OrNull(link);
        if(prior!=null && (!File.Exists(receipt)||!String.Equals(File.ReadAllText(receipt).Trim(),prior,StringComparison.OrdinalIgnoreCase)))
        {Console.WriteLine("Existing user Start menu entry preserved: "+link);return;}
        string installed=Path.Combine(BinRoot,"wgdotw.exe");
        if(!File.Exists(installed))throw new InvalidOperationException("Install WGDot runtime before registering a launcher.");
        Directory.CreateDirectory(Path.GetDirectoryName(link));
        string temp=Path.Combine(Path.GetDirectoryName(link),".wgdot-"+Guid.NewGuid().ToString("N")+".lnk");
        object shell=null, shortcut=null;
        try
        {
            shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            shortcut=shell.GetType().InvokeMember("CreateShortcut",System.Reflection.BindingFlags.InvokeMethod,null,shell,new object[]{temp});
            shortcut.GetType().InvokeMember("TargetPath",System.Reflection.BindingFlags.SetProperty,null,shortcut,new object[]{installed});
            shortcut.GetType().InvokeMember("Arguments",System.Reflection.BindingFlags.SetProperty,null,shortcut,new object[]{"ai-window-open"});
            shortcut.GetType().InvokeMember("WorkingDirectory",System.Reflection.BindingFlags.SetProperty,null,shortcut,new object[]{Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)});
            shortcut.GetType().InvokeMember("IconLocation",System.Reflection.BindingFlags.SetProperty,null,shortcut,new object[]{client+",0"});
            shortcut.GetType().InvokeMember("Save",System.Reflection.BindingFlags.InvokeMethod,null,shortcut,new object[0]);
            if(!String.Equals(prior,Sha256OrNull(link),StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Start menu entry changed; preserved.");
            if(prior==null)File.Move(temp,link);else File.Replace(temp,link,null);
            Directory.CreateDirectory(AiRoot);
            WriteTextAtomic(receipt,Sha256OrNull(link));
            Console.WriteLine("Registered "+link);
        }
        finally
        {
            if(shortcut!=null)Marshal.ReleaseComObject(shortcut);
            if(shell!=null)Marshal.ReleaseComObject(shell);
            SafeDeleteFile(temp);
        }
    }

    static void AiRemoveShortcut()
    {
        if (!String.IsNullOrEmpty(TestRootOverride)) return;
        string link = AiShortcutPath(), receipt = AiShortcutReceipt();
        AiNoReparse(link); AiNoReparse(receipt);
        if (File.Exists(link) && File.Exists(receipt) &&
            String.Equals(File.ReadAllText(receipt).Trim(), Sha256OrNull(link), StringComparison.OrdinalIgnoreCase))
        { File.Delete(link); File.Delete(receipt); }
    }

    static string AiEndpoint(string raw)
    {
        Uri uri;
        if (String.IsNullOrWhiteSpace(raw) || raw.Any(Char.IsWhiteSpace) || raw.IndexOf('\\') >= 0 ||
            !Uri.TryCreate(raw, UriKind.Absolute, out uri) ||
            (uri.Scheme != "http" && uri.Scheme != "https") || !String.IsNullOrEmpty(uri.UserInfo) ||
            !String.IsNullOrEmpty(uri.Query) || !String.IsNullOrEmpty(uri.Fragment) ||
            (uri.AbsolutePath != "/" && uri.AbsolutePath != "/v1" && uri.AbsolutePath != "/v1/"))
            throw new ArgumentException("Use an HTTP(S) server origin without credentials, path, query or fragment.");
        return uri.GetLeftPart(UriPartial.Authority);
    }

    static Dictionary<string, object> AiParseConfig(string raw)
    {
        // JavaScriptSerializer accepts duplicate keys. Reject them before rewriting
        // any user-owned file; do not strip comments, JSONC or unknown syntax.
        var scopes = new Stack<HashSet<string>>();
        for (int i=0; i<raw.Length; i++)
        {
            char c=raw[i];
            if (c=='{') scopes.Push(new HashSet<string>(StringComparer.Ordinal));
            else if(c=='[') scopes.Push(null);
            else if(c=='}' || c==']')
            {
                if(scopes.Count==0 || ((c=='}') != (scopes.Peek()!=null))) throw new InvalidOperationException("Invalid JSON nesting.");
                scopes.Pop();
            }
            else if(c=='"')
            {
                int start=i++;
                for(;i<raw.Length && raw[i]!='"';i++) if(raw[i]=='\\') i++;
                if(i>=raw.Length) throw new InvalidOperationException("Invalid JSON string.");
                int after=i+1;
                while(after<raw.Length && Char.IsWhiteSpace(raw[after])) after++;
                if(after<raw.Length && raw[after]==':')
                {
                    if(scopes.Count==0 || scopes.Peek()==null ||
                        !scopes.Peek().Add(Json.Deserialize<string>(raw.Substring(start,i-start+1))))
                        throw new InvalidOperationException("Duplicate or invalid JSON property; configuration preserved.");
                }
            }
            else if(c=='/' || c=='\'') throw new InvalidOperationException("Nonstandard JSON; use native configuration.");
        }
        if(scopes.Count!=0) throw new InvalidOperationException("Incomplete JSON.");
        var parsed=Json.DeserializeObject(raw) as Dictionary<string,object>;
        if(parsed==null) throw new InvalidOperationException("Configuration is not a JSON object.");
        return parsed;
    }

    static Dictionary<string,object> AiMember(Dictionary<string,object> parent,string key)
    {
        object value;
        if(!parent.TryGetValue(key,out value)) return new Dictionary<string,object>();
        var child=value as Dictionary<string,object>;
        if(child==null) throw new InvalidOperationException("Unsupported OpenCode configuration member: "+key);
        return child;
    }

    static string AiConfigPath()
    {
        string dir=AiConfigDirectory(AiOpenCode());
        string json=Path.Combine(dir,"opencode.json"), jsonc=Path.Combine(dir,"opencode.jsonc");
        AiNoReparse(json); AiNoReparse(jsonc);
        if(File.Exists(jsonc)) throw new InvalidOperationException("Existing JSONC configuration preserved; use native OpenCode configuration.");
        return json;
    }

    static Dictionary<string,object> AiReadConfig(string path)
    {
        AiNoReparse(path);
        var data=File.Exists(path) ? AiParseConfig(File.ReadAllText(path,new UTF8Encoding(false,true))) : new Dictionary<string,object>();
        if(data.ContainsKey("provider")) throw new InvalidOperationException("Legacy OpenCode configuration; migrate natively first.");
        return data;
    }

    static string AiEndpointFromConfig(Dictionary<string,object> config, bool requireSimple)
    {
        var ollama=AiMember(AiMember(config,"providers"),"ollama");
        var settings=AiMember(ollama,"settings");
        if(requireSimple && (ollama.Keys.Any(x=>x!="settings") || settings.Keys.Any(x=>x!="baseURL")))
            throw new InvalidOperationException("Custom or authenticated Ollama configuration requires native tooling.");
        object raw;
        if(!settings.TryGetValue("baseURL",out raw)) return AiLocalEndpoint;
        if(!(raw is string)) throw new InvalidOperationException("Custom Ollama endpoint requires native tooling.");
        return AiEndpoint((string)raw);
    }

    static string AiConfiguredEndpoint()
    {
        return AiEndpointFromConfig(AiReadConfig(AiConfigPath()),true);
    }

    static void AiWriteConfig(string path, Dictionary<string,object> data, string priorHash)
    {
        string other=Path.Combine(Path.GetDirectoryName(path),"opencode.jsonc");
        AiNoReparse(path); AiNoReparse(other);
        if(File.Exists(other) || !String.Equals(priorHash,Sha256OrNull(path),StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Configuration changed; no replacement performed.");
        if(priorHash==null) AiCreateJson(path,data);
        else
        {
            string temp=path+".wgdot-"+Guid.NewGuid().ToString("N");
            try
            {
                AiCreateJson(temp,data);
                AiNoReparse(path); AiNoReparse(other);
                if(File.Exists(other) || !String.Equals(priorHash,Sha256OrNull(path),StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Configuration changed; no replacement performed.");
                File.Replace(temp,path,path+".wgdot-backup-"+Guid.NewGuid().ToString("N"));
            }
            finally { SafeDeleteFile(temp); }
        }
    }

    static bool AiConfigure(string endpoint, string model)
    {
        string path=AiConfigPath(), priorHash=Sha256OrNull(path);
        var config=AiReadConfig(path);
        string current=AiEndpointFromConfig(config,true), selected=AiEndpoint(endpoint);
        if(!String.IsNullOrEmpty(model) && current!=selected)
            throw new InvalidOperationException("Ollama endpoint changed while selecting the model; retry.");
        if(String.IsNullOrEmpty(model))
        {
            var providers=AiMember(config,"providers");
            var ollama=AiMember(providers,"ollama");
            var settings=AiMember(ollama,"settings");
            settings["baseURL"]=selected+"/v1";
            ollama["settings"]=settings; providers["ollama"]=ollama; config["providers"]=providers;
        }
        else config["model"]="ollama/"+AiModelName(model);
        if(!AiConfirm(String.IsNullOrEmpty(model) ? "Set global Ollama endpoint to "+selected+"? Remote providers receive project data when used" :
            "Set "+model+" as the global default model?")) return false;
        AiWriteConfig(path,config,priorHash);
        Console.WriteLine("Global configuration updated. Other settings and project/system precedence preserved.");
        return true;
    }

    static string AiModelName(string name)
    {
        if (String.IsNullOrWhiteSpace(name) || name.Length > 240 || !Regex.IsMatch(name, @"^[A-Za-z0-9][A-Za-z0-9._/-]*(:[A-Za-z0-9._-]+)?$") ||
            name.Contains("..") || name.Contains("//") || name.EndsWith("/"))
            throw new ArgumentException("Invalid model name.");
        return name;
    }

    static string AiEndpointForAction()
    {
        string endpoint = AiConfiguredEndpoint();
        if (!new Uri(endpoint).IsLoopback && !AiConfirm("Contact remote Ollama server " + endpoint + " (requires trusted network and approval)"))
            throw new InvalidOperationException("Remote action cancelled.");
        return endpoint;
    }

    static List<Dictionary<string, object>> AiModels(string endpoint)
    {
        return GetList(AiJsonRequest(endpoint + "/api/tags", "GET", null, 15000), "models").Select(AsDictionary).ToList();
    }

    static void AiBrowseModels(string library)
    {
        if(library=="ollama") {OpenUrl("https://ollama.com/library");return;}
        if(library=="huggingface") {OpenUrl("https://huggingface.co/models?library=gguf");return;}
        if(library=="hf-help") {OpenUrl("https://huggingface.co/docs/hub/ollama");return;}
        if(library!="")throw new ArgumentException("Choose ollama, huggingface or hf-help.");
        int choice=ReadGroupedChoice("ai-libraries","Model libraries (remote availability, not downloaded models)",new List<string>{
            "Ollama library","Hugging Face GGUF","Hugging Face / Ollama instructions","Back"},0,null);
        if(choice>=0&&choice<3)AiBrowseModels(new[]{"ollama","huggingface","hf-help"}[choice]);
    }

    static bool AiTestModel(string endpoint,string name,string purpose,int context)
    {
        var info=AiJsonRequest(endpoint+"/api/show","POST",new Dictionary<string,object>{{"model",name}},15000);
        var caps=GetStringList(info,"capabilities");
        if(!caps.Contains("completion") || (purpose=="coding"&&!caps.Contains("tools")) || (purpose=="vision"&&!caps.Contains("vision")))
            throw new InvalidOperationException("Model does not advertise the required capabilities.");
        if(!AiConfirm("Send a fixed synthetic inference test to "+endpoint+" (no project data)"))return false;
        var options=new Dictionary<string,object>{{"num_predict",128}};
        if(context>0)options["num_ctx"]=context;
        Console.WriteLine("Testing exact installed model "+name+"...");
        var response=AiJsonRequest(endpoint+"/api/generate","POST",new Dictionary<string,object>{
            {"model",name},{"prompt","Reply with the word OK."},{"stream",false},{"options",options}},300000);
        if(response.ContainsKey("error") || !GetBool(response,"done") || AiBytes(response,"eval_count")==0 ||
            String.IsNullOrWhiteSpace(GetString(response,"response")))
            throw new InvalidOperationException("Inference did not return a completed conversational response.");
        Console.WriteLine("Inference returned: "+GetString(response,"response"));
        Console.WriteLine("Evaluation count: "+GetString(response,"eval_count"));
        var loaded=GetList(AiJsonRequest(endpoint+"/api/ps","GET",null,15000),"models").Select(AsDictionary)
            .FirstOrDefault(x=>GetString(x,"name")==name);
        if(loaded!=null)
        {
            Console.WriteLine("Observed context: "+GetString(loaded,"context_length")+" | Allocated bytes: "+GetString(loaded,"size")+
                " | VRAM bytes: "+GetString(loaded,"size_vram"));
            if(context>0&&AiBytes(loaded,"context_length")<context)throw new InvalidOperationException("Requested context was not verified.");
        }
        else if(context>0)throw new InvalidOperationException("Loaded-model context/allocation could not be verified.");
        return true;
    }

    static string AiPullModel(string endpoint,string name)
    {
        if(!AiConfirm("Download exact model "+name+" on "+endpoint+"? Check model license and storage first"))return null;
        Console.WriteLine("Downloading; completion is verified against server inventory.");
        var response=AiJsonRequest(endpoint+"/api/pull","POST",new Dictionary<string,object>{{"model",name},{"stream",false}},3600000);
        if(GetString(response,"status")!="success")throw new InvalidOperationException("Model download not confirmed.");
        var exact=AiModels(endpoint).FirstOrDefault(x=>GetString(x,"name")==name||GetString(x,"name")==name+":latest");
        if(exact==null)throw new InvalidOperationException("Download reported success but exact model inventory could not be confirmed.");
        Console.WriteLine("Download confirmed: "+GetString(exact,"name"));
        return GetString(exact,"name");
    }

    static int AiModelAction(string[] args)
    {
        if(args.Length==0){AiModelMenu();return 0;}
        if(args[0]=="browse")
        {
            if(args.Length>2)throw new ArgumentException("Usage: wgdot ai models browse [ollama|huggingface]");
            AiBrowseModels(args.Length==2?args[1]:"");return 0;
        }
        return AiModelActionAt(AiEndpointForAction(),args,false);
    }

    static int AiModelActionAt(string endpoint,string[] args,bool offerDefault)
    {
        if(AiConfiguredEndpoint()!=endpoint)throw new InvalidOperationException("Configured endpoint changed; select the server again.");
        string action=args[0];
        if(action=="loaded")
        {
            if(args.Length!=1)throw new ArgumentException("Usage: wgdot ai models loaded");
            Console.WriteLine(Json.Serialize(AiJsonRequest(endpoint+"/api/ps","GET",null,15000)));return 0;
        }
        var models=AiModels(endpoint);
        if(action=="list")
        {
            if(args.Length!=1)throw new ArgumentException("Usage: wgdot ai models list");
            Console.WriteLine((new Uri(endpoint).IsLoopback?"Locally downloaded":"Downloaded on remote server")+" models at "+endpoint);
            foreach(var item in models)Console.WriteLine(GetString(item,"name")+"  "+GetString(item,"size")+" bytes");
            return 0;
        }
        if(args.Length!=2)throw new ArgumentException("Specify one exact model name.");
        string name=AiModelName(action=="pull-hf"?"hf.co/"+args[1]:args[1]);
        if(action=="pull-hf"&&!Regex.IsMatch(args[1],@"^[A-Za-z0-9][A-Za-z0-9._-]*/[A-Za-z0-9][A-Za-z0-9._-]*:[A-Za-z0-9._-]+$"))
            throw new ArgumentException("Specify an exact Hugging Face OWNER/REPO:QUANTIZATION.");
        if(action=="pull"||action=="pull-hf")
        {
            string downloaded=AiPullModel(endpoint,name);
            if(downloaded!=null&&offerDefault)AiConfigure(endpoint,downloaded);
            return 0;
        }
        if(!models.Any(x=>GetString(x,"name")==name))throw new InvalidOperationException("Model not found in this server's downloaded inventory.");
        if(action=="select"){AiConfigure(endpoint,name);return 0;}
        if(action=="remove")
        {
            if(AiConfirm("Remove exact model "+name+" from "+endpoint))
            {
                AiJsonRequest(endpoint+"/api/delete","DELETE",new Dictionary<string,object>{{"model",name}},60000);
                if(AiModels(endpoint).Any(x=>GetString(x,"name")==name))throw new InvalidOperationException("Removal not confirmed by server inventory.");
                Console.WriteLine("Removal confirmed by server inventory.");
            }
            return 0;
        }
        if(action=="unload")
        {
            if(!AiConfirm("Unload "+name+" from inference memory (downloaded files retained)"))return 0;
            var response=AiJsonRequest(endpoint+"/api/generate","POST",new Dictionary<string,object>{{"model",name},{"keep_alive",0},{"stream",false}},60000);
            if(!GetBool(response,"done"))throw new InvalidOperationException("Unload not confirmed.");
            var loaded=GetList(AiJsonRequest(endpoint+"/api/ps","GET",null,15000),"models").Select(AsDictionary);
            if(loaded.Any(x=>GetString(x,"name")==name))throw new InvalidOperationException("Model remains loaded.");
            Console.WriteLine("Model unloaded.");return 0;
        }
        if(action=="show"){Console.WriteLine(Json.Serialize(AiJsonRequest(endpoint+"/api/show","POST",new Dictionary<string,object>{{"model",name}},15000)));return 0;}
        if(action=="test"){AiTestModel(endpoint,name,"chat",0);return 0;}
        throw new ArgumentException("Unknown model action.");
    }

    static void AiModelMenu()
    {
        while(true)
        {
            int choice=ReadGroupedChoice("ai-models","Manage models",new List<string>{
                "List downloaded models","Browse model libraries","Download Ollama model","Download Hugging Face GGUF",
                "Inspect downloaded model","Select default model","List loaded models","Unload model","Remove downloaded model","Test inference","Back"},0,null);
            if(choice<0||choice==10)return;
            try
            {
                if(choice==1){AiBrowseModels("");continue;}
                string endpoint=AiEndpointForAction();
                string[] actions={"list","browse","pull","pull-hf","show","select","loaded","unload","remove","test"};
                if(choice==0||choice==6)AiModelActionAt(endpoint,new[]{actions[choice]},false);
                else if(choice==2||choice==3)AiModelActionAt(endpoint,new[]{actions[choice],AiInput(choice==3?"OWNER/REPO:QUANT":"Model:tag")},true);
                else
                {
                    var names=AiModels(endpoint).Select(x=>GetString(x,"name")).Where(x=>!String.IsNullOrEmpty(x)).ToList();
                    names.Add("Back");
                    int selected=ReadGroupedChoice(null,"Select downloaded model",names,0,null);
                    if(selected>=0&&selected<names.Count-1)AiModelActionAt(endpoint,new[]{actions[choice],names[selected]},false);
                }
            }
            catch(Exception ex){Console.WriteLine(ex.Message);}
            Pause();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct AiMemoryStatus
    {
        public uint Length, Load;
        public ulong TotalPhysical, AvailablePhysical, TotalPage, AvailablePage, TotalVirtual, AvailableVirtual, AvailableExtended;
    }
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool GlobalMemoryStatusEx(ref AiMemoryStatus buffer);

    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct AiDxgiDescription
    {
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Name;
        public uint Vendor,Device,Subsystem,Revision;
        public UIntPtr DedicatedVideo,DedicatedSystem,SharedSystem;
        public uint LuidLow;
        public int LuidHigh;
        public uint Flags;
    }
    [DllImport("dxgi.dll")]
    static extern int CreateDXGIFactory1(ref Guid iid,out IntPtr factory);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int AiEnumAdapter(IntPtr factory,uint index,out IntPtr adapter);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int AiGetAdapterDesc(IntPtr adapter,out AiDxgiDescription description);

    static IntPtr AiComSlot(IntPtr instance,int slot)
    {
        return Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance),slot*IntPtr.Size);
    }

    static List<AiDxgiDescription> AiGpus()
    {
        var rows=new List<AiDxgiDescription>();
        IntPtr factory=IntPtr.Zero;
        try
        {
            Guid iid=new Guid("770aae78-f26f-4dba-a829-253c83d1b387"); // IDXGIFactory1
            if(CreateDXGIFactory1(ref iid,out factory)<0 || factory==IntPtr.Zero) return rows;
            // IDXGIFactory1::EnumAdapters1, IDXGIAdapter1::GetDesc1.
            var enumerate=(AiEnumAdapter)Marshal.GetDelegateForFunctionPointer(AiComSlot(factory,12),typeof(AiEnumAdapter));
            for(uint index=0;index<64;index++)
            {
                IntPtr adapter;
                if(enumerate(factory,index,out adapter)<0 || adapter==IntPtr.Zero) break;
                try
                {
                    var get=(AiGetAdapterDesc)Marshal.GetDelegateForFunctionPointer(AiComSlot(adapter,10),typeof(AiGetAdapterDesc));
                    AiDxgiDescription desc;
                    if(get(adapter,out desc)>=0 && (desc.Flags&3)==0) rows.Add(desc);
                }
                finally { Marshal.Release(adapter); }
            }
        }
        catch (Exception) { }
        finally { if(factory!=IntPtr.Zero) Marshal.Release(factory); }
        return rows;
    }

    sealed class AiModelEstimate
    {
        public string Name;
        public long Bytes;
        public int Coding,Chat,Vision;
        public bool Installed;
        public int Context;
        public double Required;
        public string Fit;
        public int Score,Tier;
    }

    static List<AiModelEstimate> AiCatalog()
    {
        // Awtarchy v4.6.0 catalog, official Ollama library size estimates.
        return new List<AiModelEstimate> {
            new AiModelEstimate{Name="qwen3.5:0.8b",Bytes=1300000000L,Coding=0,Chat=10,Vision=10},
            new AiModelEstimate{Name="qwen3.5:2b",Bytes=3100000000L,Coding=15,Chat=25,Vision=25},
            new AiModelEstimate{Name="qwen3.5:4b",Bytes=4000000000L,Coding=45,Chat=55,Vision=55},
            new AiModelEstimate{Name="qwen3.5:9b",Bytes=7600000000L,Coding=80,Chat=85,Vision=85},
            new AiModelEstimate{Name="qwen3:1.7b",Bytes=1400000000L,Coding=10,Chat=20},
            new AiModelEstimate{Name="qwen3:4b",Bytes=2500000000L,Coding=35,Chat=45},
            new AiModelEstimate{Name="qwen3:8b",Bytes=5200000000L,Coding=60,Chat=70},
            new AiModelEstimate{Name="qwen3:14b",Bytes=9300000000L,Coding=70,Chat=80},
            new AiModelEstimate{Name="devstral-small-2:24b",Bytes=15000000000L,Coding=100,Chat=55,Vision=60},
            new AiModelEstimate{Name="qwen3-coder:30b",Bytes=19000000000L,Coding=105,Chat=45},
            new AiModelEstimate{Name="qwen3.5:27b",Bytes=20000000000L,Coding=90,Chat=100,Vision=100}
        };
    }

    static long AiBytes(Dictionary<string,object> data,string key)
    {
        long result;
        return Int64.TryParse(GetString(data,key),NumberStyles.Integer,CultureInfo.InvariantCulture,out result) && result>0 ? result : 0;
    }

    static List<AiModelEstimate> AiRecommendations(string purpose,bool inspectLocal)
    {
        const double gib=1073741824.0;
        var mem=new AiMemoryStatus();
        mem.Length=(uint)Marshal.SizeOf(typeof(AiMemoryStatus));
        if(!GlobalMemoryStatusEx(ref mem)) throw new InvalidOperationException("Physical memory could not be detected.");
        double available=mem.AvailablePhysical/gib;
        var gpus=AiGpus();
        double largest=0;
        Console.WriteLine("Available RAM: "+available.ToString("F1",CultureInfo.InvariantCulture)+" GiB");
        foreach(var gpu in gpus)
        {
            double vram=gpu.DedicatedVideo.ToUInt64()/gib;
            Console.WriteLine("  "+gpu.Name+": "+vram.ToString("F1",CultureInfo.InvariantCulture)+" GiB dedicated VRAM");
            if((gpu.Vendor==0x1002 || gpu.Vendor==0x10de || gpu.Vendor==0x8086) && vram>=3) largest=Math.Max(largest,vram);
        }
        if(gpus.Count==0) Console.WriteLine("GPU memory unavailable; CPU-only estimates.");
        double gpuBudget=largest*0.75;
        double ramBudget=Math.Max(0,Math.Min(available/2,available-2));
        Console.WriteLine("Conservative budgets: GPU "+gpuBudget.ToString("F1",CultureInfo.InvariantCulture)+
            " GiB (total VRAM estimate, not free VRAM), CPU "+ramBudget.ToString("F1",CultureInfo.InvariantCulture)+" GiB.");
        Console.WriteLine("No VRAM aggregation; actual backend, speed, KV cache and context require inference testing.");
        var rows=AiCatalog();
        if(inspectLocal)
        {
            string endpoint=AiConfiguredEndpoint();
            if(!new Uri(endpoint).IsLoopback)
                throw new InvalidOperationException("Remote server capacity must be assessed on that server, not this PC.");
            try
            {
                foreach(var model in AiModels(endpoint))
                {
                    string name=GetString(model,"name");
                    long size=AiBytes(model,"size");
                    if(size==0 || String.IsNullOrEmpty(name)) continue;
                    var row=rows.FirstOrDefault(x=>x.Name==name);
                    if(row==null) {row=new AiModelEstimate{Name=name};rows.Add(row);}
                    row.Installed=true;row.Bytes=size;
                    // Inspect actual capabilities, not merely a catalog name.
                    try
                    {
                        var metadata=AiJsonRequest(endpoint+"/api/show","POST",new Dictionary<string,object>{{"model",name}},3000);
                        var caps=GetStringList(metadata,"capabilities");
                        if(!caps.Contains("tools")) row.Coding=0; else if(row.Coding==0) row.Coding=20;
                        if(!caps.Contains("vision")) row.Vision=0; else if(row.Vision==0) row.Vision=20;
                        if(!caps.Contains("completion")) row.Coding=row.Chat=row.Vision=0;
                        else if(row.Chat==0) row.Chat=20;
                    }
                    catch {row.Coding=row.Vision=0;row.Chat=0;}
                }
            }
            catch(WebException) {Console.WriteLine("Local API unavailable; catalog estimates only.");}
        }
        foreach(var row in rows)
        {
            row.Score=purpose=="coding" ? row.Coding : purpose=="vision" ? row.Vision : row.Chat;
            if(purpose=="fast" && row.Score>0) row.Score=Math.Max(1,100-(int)(row.Bytes/gib*8));
            row.Fit="too large / unknown";row.Tier=0;row.Context=0;
            foreach(int context in (purpose=="coding" ? new[]{16384,8192,4096} : purpose=="fast" ? new[]{4096} : new[]{8192,4096}))
            {
                double required=row.Bytes/gib+Math.Max(0.5,row.Bytes/gib*0.1)+context*131072.0/gib+(purpose=="vision"?0.5:0);
                if(row.Tier==0)row.Required=required;
                int tier=required<=gpuBudget && available>=2 ? 2 : required<=ramBudget ? 1 : 0;
                if(tier>row.Tier)
                {
                    row.Required=required;row.Tier=tier;row.Context=context;row.Fit=tier==2?"GPU estimate":"CPU estimate (slower)";
                }
            }
            if(row.Score==0) {row.Tier=0;row.Fit="capability not recommended / verified";}
        }
        return rows.OrderByDescending(x=>x.Tier).ThenByDescending(x=>x.Score).ThenByDescending(x=>x.Installed).ToList();
    }

    static string AiEstimateLabel(AiModelEstimate model)
    {
        return model.Name+" ["+(model.Installed?"downloaded locally":"library")+"] "+
            (model.Bytes/1073741824.0).ToString("F1",CultureInfo.InvariantCulture)+" GiB download | "+model.Required.ToString("F1",CultureInfo.InvariantCulture)+" GiB est. | "+model.Fit+
            (model.Context>0?" | "+model.Context+" ctx":"");
    }

    static void AiRecommendation()
    {
        foreach(var row in AiRecommendations("coding",false).Take(5)) Console.WriteLine(AiEstimateLabel(row));
    }

    static void AiRecommendationMenu()
    {
        int purpose=ReadGroupedChoice("ai-purpose","Recommended setup",new List<string>{"Coding / agents","General chat","Vision / images","Fast / lightweight","Back"},0,null);
        if(purpose<0||purpose==4)return;
        string task=new[]{"coding","chat","vision","fast"}[purpose];
        bool configured=!String.IsNullOrEmpty(AiExecutable("opencode"));
        var rows=AiRecommendations(task,configured);
        var eligible=rows.Where(x=>x.Tier>0).ToList();
        if(eligible.Count==0){Console.WriteLine("No conservative fit found. Browse the libraries or use remote inference.");Pause();return;}
        var labels=eligible.Select(AiEstimateLabel).ToList();labels.Add("Back");
        Pause();
        int selected=ReadGroupedChoice(null,"Recommended models (estimates)",labels,0,null);
        if(selected<0||selected>=eligible.Count)return;
        if(!configured){Console.WriteLine("Run Guided setup to install and configure the selected local backend first.");Pause();return;}
        var model=eligible[selected];
        string endpoint=AiConfiguredEndpoint();
        if(!new Uri(endpoint).IsLoopback)throw new InvalidOperationException("Remote endpoint cannot be sized from this machine.");
        string exact=model.Installed?model.Name:AiPullModel(endpoint,model.Name);
        if(exact==null)return;
        if(AiTestModel(endpoint,exact,task,model.Context))AiConfigure(endpoint,exact);
    }

    static string AiServerReceipt() { return Path.Combine(AiRoot,"ollama-process.json"); }
    static string AiServerPolicy() { return Path.Combine(AiRoot,"ollama-policy.json"); }

    static Process AiManagedServer()
    {
        string path=AiServerReceipt();
        AiNoReparse(path);
        var record=ReadJson(path);
        if(record==null) return null;
        int pid=GetInt(record,"pid");
        long started;
        if(pid<=0 || !Int64.TryParse(GetString(record,"startTicks"),out started)) throw new InvalidOperationException("Invalid Ollama process receipt.");
        Process process;
        try {process=Process.GetProcessById(pid);} catch(ArgumentException) {return null;}
        try
        {
            if(process.HasExited || process.StartTime.ToUniversalTime().Ticks!=started) {process.Dispose();return null;}
            var owned=AiReadReceipt("ollama");
            if(owned==null) throw new InvalidOperationException("Ollama process package ownership unavailable.");
            string expected=AiContained(AiPackageRoot("ollama"),GetString(owned,"exe"));
            if(!String.Equals(expected,GetString(record,"exe"),StringComparison.OrdinalIgnoreCase) ||
                !String.Equals(expected,process.MainModule.FileName,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Ollama process identity changed.");
            return process;
        }
        catch {process.Dispose();throw;}
    }

    static bool AiLoopbackReachable(int timeout)
    {
        try {return !String.IsNullOrEmpty(GetString(AiJsonRequest(AiLocalEndpoint+"/api/version","GET",null,timeout),"version"));}
        catch(Exception) {return false;}
    }

    [DllImport("iphlpapi.dll",SetLastError=true)]
    static extern uint GetExtendedTcpTable(IntPtr table,ref uint size,bool order,int family,int tableClass,uint reserved);

    static bool AiOwnsLoopbackListener(int pid)
    {
        uint bytes=0;
        uint status=GetExtendedTcpTable(IntPtr.Zero,ref bytes,false,2,3,0);
        if(status!=122||bytes<4||bytes>16*1024*1024)return false;
        IntPtr table=Marshal.AllocHGlobal((int)bytes);
        try
        {
            if(GetExtendedTcpTable(table,ref bytes,false,2,3,0)!=0)return false;
            int count=Marshal.ReadInt32(table);
            if(count<0||4L+24L*count>bytes)return false;
            int matches=0;
            for(int i=0;i<count;i++)
            {
                IntPtr row=IntPtr.Add(table,4+i*24);
                int port=(ushort)IPAddress.NetworkToHostOrder((short)(Marshal.ReadInt32(row,8)&0xffff));
                if(port!=11434)continue;
                var address=new IPAddress((long)(uint)Marshal.ReadInt32(row,4));
                if(!IPAddress.IsLoopback(address)||Marshal.ReadInt32(row,20)!=pid)return false;
                matches++;
            }
            return matches>0;
        }
        finally{Marshal.FreeHGlobal(table);}
    }

    static bool AiOllamaPortOccupied()
    {
        return System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(x=>x.Port==11434);
    }

    static string AiLocalStatus()
    {
        try
        {
            using(var process=AiManagedServer())
            {
                bool reachable=AiLoopbackReachable(500);
                if(process!=null) return reachable&&AiOwnsLoopbackListener(process.Id)?"running (WGDot-owned)":"WGDot process running; API identity unavailable";
                if(reachable) return "running (external / unmanaged)";
                if(AiOllamaPortOccupied()) return "port occupied / unknown";
                return AiPackageStatus("ollama")=="not detected"?"not installed":"stopped";
            }
        }
        catch {return "state unknown";}
    }

    static FileStream AiMaintenanceLock()
    {
        AiNoReparse(AiRoot);Directory.CreateDirectory(AiRoot);
        string file=Path.Combine(AiRoot,".maintenance.lock");AiNoReparse(file);
        return new FileStream(file,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
    }

    static void AiApplyServerPolicy(ProcessStartInfo psi)
    {
        psi.EnvironmentVariables["OLLAMA_HOST"]="127.0.0.1:11434";
        psi.EnvironmentVariables["OLLAMA_NO_CLOUD"]="1";
        AiNoReparse(AiServerPolicy());
        var data=ReadJson(AiServerPolicy()) ?? new Dictionary<string,object>();
        int ctx=GetInt(data,"context");
        if(ctx>0) psi.EnvironmentVariables["OLLAMA_CONTEXT_LENGTH"]=ctx.ToString(CultureInfo.InvariantCulture);
    }

    static int AiService(string action)
    {
        if(action=="status") {Console.WriteLine(AiLocalStatus());return 0;}
        if(action!="start" && action!="stop") throw new ArgumentException("Use start, stop or status.");
        if(!String.IsNullOrEmpty(TestRootOverride)) throw new InvalidOperationException("Live service changes disabled under isolated test root.");
        using(var gate=AiMaintenanceLock())
        {
            using(var existing=AiManagedServer())
            {
                if(action=="stop")
                {
                    if(existing==null) throw new InvalidOperationException("No verified WGDot-owned Ollama process; external servers are untouched.");
                    if(!AiConfirm("Terminate the verified WGDot-owned Ollama server? This interrupts active inference")) return 0;
                    using(var checkedProcess=AiManagedServer())
                    {
                        if(checkedProcess==null || checkedProcess.Id!=existing.Id) throw new InvalidOperationException("Process identity changed.");
                        checkedProcess.Kill();
                        if(!checkedProcess.WaitForExit(10000)) throw new InvalidOperationException("Server stop not verified.");
                    }
                    if(AiLoopbackReachable(1000)) throw new InvalidOperationException("WGDot process stopped, but another server is still reachable.");
                    SafeDeleteFile(AiServerReceipt());Console.WriteLine("WGDot Ollama server stopped.");return 0;
                }
                if(existing!=null || AiOllamaPortOccupied()) throw new InvalidOperationException("Ollama or another process already owns port 11434; no second server started.");
            }
            var receipt=AiOwned("ollama");
            if(receipt==null) throw new InvalidOperationException("Install managed Ollama or start your independent installation natively.");
            string exe=AiContained(AiPackageRoot("ollama"),GetString(receipt,"exe"));
            if(!AiConfirm("Start WGDot-owned Ollama in the background (loopback only, cloud disabled)")) return 0;
            if(AiOllamaPortOccupied()) throw new InvalidOperationException("Port 11434 became occupied.");
            var psi=new ProcessStartInfo(exe,"serve"){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(exe)};
            AiApplyServerPolicy(psi);
            Console.WriteLine("Starting local inference server...");
            using(var process=Process.Start(psi))
            {
                if(process==null) throw new InvalidOperationException("Could not start Ollama.");
                try
                {
                    WriteTextAtomic(AiServerReceipt(),Json.Serialize(new Dictionary<string,object>{
                        {"pid",process.Id},{"startTicks",process.StartTime.ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture)},{"exe",exe}}));
                    for(int attempt=0;attempt<30;attempt++)
                    {
                        if(process.HasExited) throw new InvalidOperationException("Ollama exited during startup.");
                        if(AiLoopbackReachable(500))
                        {
                            var listeners=System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Where(x=>x.Port==11434).ToList();
                            if(listeners.Count>0 && listeners.All(x=>IPAddress.IsLoopback(x.Address)) && AiOwnsLoopbackListener(process.Id))
                            {Console.WriteLine("Ollama API is reachable on loopback.");return 0;}
                            throw new InvalidOperationException("Unexpected listener scope.");
                        }
                        System.Threading.Thread.Sleep(300);
                    }
                    throw new InvalidOperationException("Ollama startup timed out.");
                }
                catch
                {
                    // This exact Process object was created by this approved action.
                    try {if(!process.HasExited) {process.Kill();process.WaitForExit(10000);}} catch {}
                    if(process.HasExited) SafeDeleteFile(AiServerReceipt());
                    throw;
                }
            }
        }
    }

    static void AiServiceMenu()
    {
        while(true)
        {
            string state=AiLocalStatus();
            var actions=new List<string>();
            bool owned=false;
            using(var p=AiManagedServer()) owned=p!=null;
            if(owned) actions.Add("Stop local Ollama");
            else if(state=="stopped" && AiReadReceipt("ollama")!=null) actions.Add("Start local Ollama");
            actions.Add("Status / diagnostics");actions.Add("Back");
            int choice=ReadGroupedChoice(null,"Ollama service: "+state,actions,0,null);
            if(choice<0 || choice==actions.Count-1) return;
            if(actions[choice]=="Stop local Ollama") AiService("stop");
            else if(actions[choice]=="Start local Ollama") AiService("start");
            else AiDiagnostics();
            Pause();
        }
    }

    static void AiPerformanceMenu()
    {
        var choices=new List<string>{"Auto (native default)","4096 tokens","8192 tokens","16384 tokens","32768 tokens","65536 tokens","Back"};
        int selected=ReadGroupedChoice(null,"Ollama context (next WGDot-owned server start)",choices,0,null);
        if(selected<0 || selected==6) return;
        int context=new[]{0,4096,8192,16384,32768,65536}[selected];
        if(!AiConfirm("Save context policy? Existing and independent servers are not restarted")) return;
        using(var gate=AiMaintenanceLock())
        {
            AiNoReparse(AiServerPolicy());
            WriteTextAtomic(AiServerPolicy(),Json.Serialize(new Dictionary<string,object>{{"context",context}}));
        }
    }

    static void AiDiagnostics()
    {
        foreach(string id in new[]{"opencode","ollama"})
        {
            Console.WriteLine(id+": "+AiPackageStatus(id));
            string exe=AiExecutable(id);
            if(!String.IsNullOrEmpty(exe)) Console.WriteLine("  "+exe+" ("+AiVersion(exe)+")");
        }
        Console.WriteLine("Ollama service: "+AiLocalStatus());
        if(!String.IsNullOrEmpty(AiExecutable("opencode")))
        {
            try {Console.WriteLine("Global Ollama endpoint: "+AiConfiguredEndpoint());}
            catch {Console.WriteLine("Global Ollama endpoint: custom / unmanaged");}
        }
        AiRecommendation();
    }

    static int AiServeLocal()
    {
        string exe=AiExecutable("ollama");
        if(String.IsNullOrEmpty(exe)) throw new InvalidOperationException("Install Ollama first.");
        if(AiOllamaPortOccupied()) throw new InvalidOperationException("Port 11434 is already occupied.");
        if(!AiConfirm("Run Ollama in this terminal on loopback only? Close the native server to stop it")) return 0;
        var psi=new ProcessStartInfo(exe,"serve"){UseShellExecute=false,CreateNoWindow=false,WorkingDirectory=Path.GetDirectoryName(exe)};
        AiApplyServerPolicy(psi);
        using(var process=Process.Start(psi))
        {
            if(process==null) throw new InvalidOperationException("Could not start Ollama.");
            process.WaitForExit();return process.ExitCode;
        }
    }

    const string AiTerminalTitle = "WGDot OpenCode";
    [DllImport("user32.dll")]
    static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")]
    static extern bool ShowWindowAsync(IntPtr hWnd, int command);

    static IntPtr AiTerminalWindow()
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows(delegate(IntPtr window, IntPtr ignored)
        {
            int length = GetWindowTextLength(window);
            if (length != AiTerminalTitle.Length) return true;
            var title = new StringBuilder(length + 1);
            GetWindowText(window, title, title.Capacity);
            if (title.ToString() != AiTerminalTitle) return true;
            uint pid;
            GetWindowThreadProcessId(window, out pid);
            if (pid == 0) return true;
            try
            {
                using (var process = Process.GetProcessById((int)pid))
                {
                    if (!String.Equals(process.ProcessName, "WindowsTerminal", StringComparison.OrdinalIgnoreCase)) return true;
                }
            }
            catch { return true; }
            found = window;
            return false;
        }, IntPtr.Zero);
        return found;
    }

    static int AiWindowToggle(bool minimizeForeground)
    {
        AiRequireUser();
        if (!String.IsNullOrEmpty(TestRootOverride)) throw new InvalidOperationException("Desktop dispatch is disabled in an isolated test root.");
        using (var gate = new System.Threading.Mutex(false, @"Local\WGDot.AiWindowToggle"))
        {
            bool acquired = false;
            try
            {
                try { acquired = gate.WaitOne(0); } catch (System.Threading.AbandonedMutexException) { acquired = true; }
                if (!acquired) return 0;
                IntPtr window = AiTerminalWindow();
                if (window != IntPtr.Zero)
                {
                    // Never kill the terminal or its native OpenCode service.
                    if (minimizeForeground && GetForegroundWindow() == window && !IsIconic(window))
                        ShowWindowAsync(window, 6); // SW_MINIMIZE
                    else
                    {
                        if (IsDwmCloaked(window)) return 0; // GlazeWM owns workspace visibility.
                        ShowWindowAsync(window, 9); // SW_RESTORE
                        SetForegroundWindow(window);
                    }
                    return 0;
                }
                // An optional, absent client must not trigger install/setup or network access.
                if (String.IsNullOrEmpty(AiExecutable("opencode"))) return 0;
                string installed = Path.Combine(BinRoot,"wgdot.exe");
                string wt = Path.Combine(GetWindowsAppsRoot(),"wt.exe");
                if (!File.Exists(installed) || !File.Exists(wt))
                    throw new InvalidOperationException("Installed WGDot and Windows Terminal are required.");
                var psi = new ProcessStartInfo(wt, AiArguments(new[] {"-w","new","new-tab","--title",AiTerminalTitle,
                    "--suppressApplicationTitle","-d",Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    installed,"ai-session"})) {UseShellExecute=true};
                using (var launch = Process.Start(psi)) { }
                // Bound duplicate opens while the terminal is created.
                for (int attempt = 0; attempt < 40 && AiTerminalWindow() == IntPtr.Zero; attempt++)
                    System.Threading.Thread.Sleep(75);
                return 0;
            }
            finally { if (acquired) gate.ReleaseMutex(); }
        }
    }

    static int AiLaunch(string[] args)
    {
        return AiLaunch(args, AiOpenCode, AiRun, AiMenu);
    }

    // Keep native launch and return-to-menu ordering testable without AI software.
    static int AiLaunch(string[] args, Func<string> resolveClient, Func<string, string[], int> runClient, Func<int> returnToMenu)
    {
        bool menu = args.Contains("--return-menu");
        bool resume = args.Contains("--continue");
        if (args.Any(x => x != "--return-menu" && x != "--continue" && x != "--new") ||
            (resume && args.Contains("--new"))) throw new ArgumentException("Usage: wgdot ai launch [--continue|--new] [--return-menu]");
        string exe = resolveClient();
        int code = runClient(exe, resume ? new[]{"--continue"} : new string[0]);
        if (menu) { if (code != 0) Console.WriteLine("OpenCode exited with code " + code); return returnToMenu(); }
        return code;
    }

    static void AiInstallMenu()
    {
        while (true)
        {
            int choice = ReadGroupedChoice("ai-installations","Manage installations", new List<string> {
                "OpenCode (" + AiPackageStatus("opencode") + ")",
                "Ollama (" + AiPackageStatus("ollama") + ")", "Register OpenCode Start menu shortcut", "Back" }, 0,null);
            if (choice < 0 || choice == 3) return;
            try
            {
                if (choice == 2) AiShortcut();
                else
                {
                    string id = choice == 0 ? "opencode" : "ollama";
                    var actions = new List<string>();
                    if (Directory.Exists(AiPackageRoot(id))) actions.AddRange(new[]{"Update","Uninstall"});
                    else if (String.IsNullOrEmpty(AiIndependent(id)) && !AiIndependentShim(id)) actions.Add("Install");
                    else Console.WriteLine("Independent installation detected. Maintain it using its original installation method.");
                    actions.Add("Back");
                    int selected = ReadSingleChoice(id, actions, 0);
                    if (selected >= 0 && selected < actions.Count - 1) AiPackageChange(id, actions[selected].ToLowerInvariant());
                }
            } catch(Exception ex) { Console.WriteLine(ex.Message); }
            Pause();
        }
    }

    static void AiSetup()
    {
        int choice=ReadGroupedChoice(null,"Guided setup",new List<string>{"OpenCode only","Local Ollama","Remote Ollama","Cloud provider (native sign-in)","Back"},4,null);
        if(choice<0||choice==4)return;
        Console.WriteLine("OpenCode: native conversational client and local tool access.");
        Console.WriteLine("Local inference: no inference account; consumes RAM, VRAM, disk and electricity.");
        Console.WriteLine("Remote/cloud inference: prompts and relevant project data can leave this machine. Accounts, charges and quotas may apply.");
        Console.WriteLine("Only install approved software and use approved providers; WGDot does not collect provider credentials.");
        if(!AiConfirm("Continue setup"))return;
        if(String.IsNullOrEmpty(AiExecutable("opencode")))AiPackageChange("opencode","install");
        if(String.IsNullOrEmpty(AiExecutable("opencode"))){Console.WriteLine("OpenCode installation not completed.");return;}
        string exe=AiOpenCode();
        if(choice==1)
        {
            if(String.IsNullOrEmpty(AiExecutable("ollama")))AiPackageChange("ollama","install");
            if(String.IsNullOrEmpty(AiExecutable("ollama"))){Console.WriteLine("Ollama installation not completed.");return;}
            if(!AiConfigure(AiLocalEndpoint,null))return;
            if(AiReadReceipt("ollama")!=null&&AiLocalStatus()=="stopped")AiService("start");
            if(AiLoopbackReachable(1000))AiModelMenu();
            else Console.WriteLine("Start local Ollama explicitly before downloading models.");
        }
        else if(choice==2)
        {
            if(AiConfigure(AiEndpoint(AiInput("Trusted remote HTTP(S) origin")),null))AiModelMenu();
        }
        else if(choice==3&&AiConfirm("Open native cloud-provider sign-in"))AiRequireSuccess(AiRun(exe,"auth","login"));
        else Console.WriteLine("Use Resume or New session; no provider or model was selected.");
    }

    static void AiPreferencesMenu()
    {
        while(true)
        {
            int choice=ReadGroupedChoice("ai-preferences","OpenCode preferences",new List<string>{
                "Native theme, keybindings and client preferences","List connected accounts","Connect a provider",
                "List available provider models","Open global configuration directory","Native server status","Stop native server for maintenance","Preferences documentation",
                "Evidence-first personality ["+AiPersonalityLabel()+"]","Update personality","Back"},0,null);
            if(choice<0 || choice==10)return;
            string exe=AiOpenCode();
            if(choice==0) {Console.WriteLine("Use /themes and native commands; your custom settings remain intact.");AiRequireSuccess(AiLaunch(new[]{"--new"}));}
            else if(choice==1) AiRequireSuccess(AiRun(exe,"auth","list"));
            else if(choice==2 && AiConfirm("Connect an approved provider through native authentication (provider billing/data policies apply)")) AiRequireSuccess(AiRun(exe,"auth","login"));
            else if(choice==3) AiRequireSuccess(AiRun(exe,"models"));
            else if(choice==4) {string dir=AiConfigDirectory(exe);if(Directory.Exists(dir)) Process.Start("explorer.exe",AiQuote(dir));else Console.WriteLine("Configuration directory does not exist yet.");}
            else if(choice==5) AiRequireSuccess(AiRun(exe,"service","status"));
            else if(choice==6 && AiConfirm("Stop the native OpenCode server? This disconnects active clients")) AiRequireSuccess(AiRun(exe,"service","stop"));
            else if(choice==7) OpenUrl("https://opencode.ai/docs/cli/");
            else if(choice==8||choice==9)
            {
                try{AiPersonality(choice==8?"toggle":"update",exe);}
                catch(Exception ex){Console.WriteLine("Personality not changed: "+ex.Message);}
            }
            Pause();
        }
    }

    static string AiMcpName(string name)
    {
        if(!Regex.IsMatch(name??"", @"^[A-Za-z0-9][A-Za-z0-9_.-]*$"))throw new ArgumentException("Invalid MCP server name.");
        return name;
    }

    static void AiMcpMenu()
    {
        while(true)
        {
            int choice=ReadGroupedChoice("ai-mcp","MCP connections",new List<string>{"List connections and runtime status","Add remote server (global)",
                "Add local server (global)","Manage existing global servers","Authenticate (native OAuth)","Log out a server","MCP registry","OpenCode MCP documentation","Back"},0,null);
            if(choice<0 || choice==8)return;
            string exe=AiOpenCode();
            if(choice==0) AiRequireSuccess(AiRun(exe,"mcp","list"));
            else if(choice==1 || choice==2)
            {
                string name=AiMcpName(AiInput("New global server name"));
                var config=AiReadConfig(AiConfigPath());
                var servers=AiMember(AiMember(config,"mcp"),"servers");
                if(servers.ContainsKey(name)) throw new InvalidOperationException("A global MCP server already exists.");
                if(choice==1)
                {
                    string value=AiInput("Trusted HTTP(S) endpoint (no credentials)");
                    Uri uri;
                    if(!Uri.TryCreate(value,UriKind.Absolute,out uri)||(uri.Scheme!="http"&&uri.Scheme!="https")||
                        !String.IsNullOrEmpty(uri.UserInfo)||!String.IsNullOrEmpty(uri.Query)||!String.IsNullOrEmpty(uri.Fragment)||value.Any(Char.IsWhiteSpace))
                        throw new ArgumentException("Use a valid endpoint without credentials, query or fragment.");
                    if(AiConfirm("Register this remote MCP server? It may receive project data")) AiRequireSuccess(AiRun(exe,"mcp","add",name,"--global","--url",value));
                }
                else
                {
                    string command=AiInput("Absolute trusted executable path (no shell command)");
                    if(!Path.IsPathRooted(command)||!File.Exists(command)||!command.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))
                        throw new ArgumentException("Specify an existing executable.");
                    var args=new List<string>{"mcp","add",name,"--global","--",command};
                    while(true)
                    {
                        string arg=AiInput("One literal argument (blank finishes; no secrets)");
                        if(arg.Length==0)break;
                        args.Add(arg);
                    }
                    if(AiConfirm("Register trusted local MCP executable? It runs code under your account")) AiRequireSuccess(AiRun(exe,args.ToArray()));
                }
            }
            else if(choice==3) AiMcpManage();
            else if(choice==4) AiRequireSuccess(AiRun(exe,"mcp","auth"));
            else if(choice==5)
            {
                string name=AiMcpName(AiInput("MCP server name"));
                if(AiConfirm("Remove stored OAuth credentials for "+name)) AiRequireSuccess(AiRun(exe,"mcp","logout",name));
            }
            else if(choice==6) OpenUrl("https://registry.modelcontextprotocol.io/");
            else if(choice==7) OpenUrl("https://opencode.ai/docs/mcp-servers/");
            Pause();
        }
    }

    static void AiMcpManage()
    {
        string path=AiConfigPath(), hash=Sha256OrNull(path);
        var data=AiReadConfig(path);
        var mcp=AiMember(data,"mcp");
        if(mcp.Keys.Any(x=>x!="servers"&&x!="timeout")) throw new InvalidOperationException("Legacy or custom MCP configuration; use native OpenCode.");
        var servers=AiMember(mcp,"servers");
        var names=servers.Where(x=>{
            var server=x.Value as Dictionary<string,object>;
            return server!=null && (GetString(server,"type")=="local"||GetString(server,"type")=="remote") &&
                (!server.ContainsKey("disabled")||server["disabled"] is bool);
        }).Select(x=>x.Key).OrderBy(x=>x).ToList();
        var labels=names.Select(x=>x+" ["+(GetBool(AiMember(servers,x),"disabled")?"Disabled":"Enabled")+"]").ToList();
        labels.Add("Back");
        int choice=ReadGroupedChoice(null,"Global MCP connections",labels,0,null);
        if(choice<0||choice>=names.Count)return;
        string name=names[choice];var selected=AiMember(servers,name);
        bool disabled=GetBool(selected,"disabled");
        int action=ReadGroupedChoice(null,name,new List<string>{disabled?"Enable":"Disable","Remove configuration (retain credentials)","Back"},2,null);
        if(action<0||action==2)return;
        if(!AiConfirm((action==0?(disabled?"Enable ":"Disable "):"Remove global configuration for ")+name+"?"))return;
        if(action==0)selected["disabled"]=!disabled;else servers.Remove(name);
        AiWriteConfig(path,data,hash);
    }

    static void AiPluginMenu()
    {
        while(true)
        {
            int choice=ReadGroupedChoice("ai-plugins","Native OpenCode plugins",new List<string>{"List installed plugins","Install trusted package plugin",
                "Check for plugin updates","Update package plugins","Remove package plugin","Plugin documentation","Local plugin development","Back"},0,null);
            if(choice<0||choice==7)return;
            string exe=AiOpenCode();
            if(choice==0)AiRequireSuccess(AiRun(exe,"plugin","list"));
            else if(choice==1||choice==4)
            {
                string target=AiInput("Exact package target (prefer pinned version)");
                if(String.IsNullOrWhiteSpace(target)||target.StartsWith("-")||target.Any(Char.IsWhiteSpace))throw new ArgumentException("Invalid package target.");
                if(AiConfirm(choice==1?"Install trusted code under your account?":"Remove this configured plugin?"))
                    AiRequireSuccess(AiRun(exe,"plugin",choice==1?"add":"remove",target));
            }
            else if(choice==2)AiRequireSuccess(AiRun(exe,"plugin","check"));
            else if(choice==3&&AiConfirm("Update configured package plugins?"))AiRequireSuccess(AiRun(exe,"plugin","update"));
            else if(choice==5)OpenUrl("https://opencode.ai/docs/plugins/");
            else if(choice==6)OpenUrl("https://opencode.ai/docs/build/plugins/");
            Pause();
        }
    }

    static string AiRemoteState(string exe)
    {
        var result=RunWithTimeout(exe,"service get remote",null,10000);
        if(result.ExitCode!=0 || result.TimedOut)return "Unknown";
        string raw=(result.StdOut??"").Trim();
        return raw=="true"?"Enabled":raw=="false"?"Disabled":"Unknown";
    }

    static void AiRemoteMenu()
    {
        string exe=AiOpenCode();
        while(true)
        {
            string state=AiRemoteState(exe);
            var choices=new List<string>{"Pair locally (QR)","Pair phone / browser remotely (QR)"};
            if(state=="Enabled")choices.Add("Disable internet access");
            choices.Add("Native server status");choices.Add("Pairing documentation");choices.Add("Back");
            int selected=ReadGroupedChoice("ai-remote","Remote access & sharing | Internet: "+state,choices,0,null);
            if(selected<0||selected==choices.Count-1)return;
            string action=choices[selected];
            if(action=="Pair locally (QR)")AiRequireSuccess(AiRun(exe,"pair"));
            else if(action=="Pair phone / browser remotely (QR)" && AiConfirm("Expose the native OpenCode server through OpenTunnel? Confirm organizational approval"))AiRequireSuccess(AiRun(exe,"pair","--remote"));
            else if(action=="Disable internet access"&&AiConfirm("Disable internet access? Active remote clients may disconnect"))
            {AiRequireSuccess(AiRun(exe,"service","set","remote","false"));if(AiRemoteState(exe)!="Disabled")throw new InvalidOperationException("Remote disable not verified.");}
            else if(action=="Native server status")AiRequireSuccess(AiRun(exe,"service","status"));
            else if(action=="Pairing documentation")OpenUrl("https://opencode.ai/docs/cli/web/");
            Pause();
        }
    }

    static int AiMenu()
    {
        AiRequireUser();
        while(true)
        {
            string client=AiPackageStatus("opencode"), service=AiLocalStatus();
            int choice=ReadGroupedChoice("ai-main","AI Management | OpenCode: "+client+" | Ollama: "+service,new List<string>{
                "Resume session","New session","Preferences","Guided setup","AI provider","Recommended setup","Manage models","Model performance settings",
                "Ollama service ("+service+")","Remote access & sharing","Manage installations","MCP connections","Plugins & extensions",
                "Status & diagnostics","Help & guidance","Back"},client=="not detected"?3:0,
                new Dictionary<int,string>{{0,"OpenCode"},{3,"Setup and local AI"},{10,"Components and integrations"},{13,"Support"}});
            if(choice<0||choice==15)return 0;
            try
            {
                switch(choice)
                {
                    case 0: AiRequireSuccess(AiLaunch(new[]{"--continue"}));continue;
                    case 1: AiRequireSuccess(AiLaunch(new[]{"--new"}));continue;
                    case 2: AiPreferencesMenu();continue;
                    case 3: AiSetup();break;
                    case 4:
                        int provider=ReadGroupedChoice("ai-provider","AI provider",new List<string>{"Local Ollama","Remote Ollama","OpenCode / cloud providers","Back"},0,null);
                        if(provider==0)AiConfigure(AiLocalEndpoint,null);
                        if(provider==1)AiConfigure(AiEndpoint(AiInput("Trusted remote HTTP(S) origin")),null);
                        if(provider==2&&AiConfirm("Open native provider authentication? Use only approved providers"))AiRequireSuccess(AiRun(AiOpenCode(),"auth","login"));
                        break;
                    case 5: AiRecommendationMenu();continue;
                    case 6: AiModelMenu();continue;
                    case 7: AiPerformanceMenu();continue;
                    case 8: AiServiceMenu();continue;
                    case 9: AiRemoteMenu();continue;
                    case 10: AiInstallMenu();continue;
                    case 11: AiMcpMenu();continue;
                    case 12: AiPluginMenu();continue;
                    case 13: AiDiagnostics();break;
                    case 14: OpenUrl("https://opencode.ai/docs/cli/");break;
                }
            }
            catch(Exception ex){Console.WriteLine("AI action failed: "+ex.Message);}
            Pause();
        }
    }

    static void AiLaunchSelfTest()
    {
        // No real executable, provider, model or interactive desktop is required.
        foreach (var args in new[] {
            new string[0], new[]{"--new"}, new[]{"--continue"},
            new[]{"--new", "--return-menu"}, new[]{"--continue", "--return-menu"}
        })
        {
            foreach (int clientCode in new[]{0, 7})
            {
                var calls = new List<string>();
                int result = AiLaunch(args,
                    delegate { calls.Add("resolve"); return "fixture-opencode.exe"; },
                    delegate(string exe, string[] nativeArgs) {
                        if (exe != "fixture-opencode.exe" ||
                            !nativeArgs.SequenceEqual(args.Contains("--continue") ? new[]{"--continue"} : new string[0]))
                            throw new Exception("AI launch argument mismatch.");
                        calls.Add("run");
                        return clientCode;
                    },
                    delegate { calls.Add("menu"); return 42; });
                bool menu = args.Contains("--return-menu");
                if (result != (menu ? 42 : clientCode) ||
                    !calls.SequenceEqual(menu ? new[]{"resolve","run","menu"} : new[]{"resolve","run"}))
                    throw new Exception("AI launch/return-menu ordering failed.");
            }
        }
        foreach (var args in new[] {new[]{"--unknown"}, new[]{"--new","--continue"}})
        {
            bool rejected = false;
            try {
                AiLaunch(args,
                    delegate { throw new Exception("Invalid launch resolved client."); },
                    delegate(string exe, string[] nativeArgs) { throw new Exception("Invalid launch executed client."); },
                    delegate { throw new Exception("Invalid launch opened menu."); });
            } catch (ArgumentException) { rejected = true; }
            if (!rejected) throw new Exception("Invalid AI launch accepted.");
        }
        Console.WriteLine("PASS: AI launch arguments, exit status and return-to-menu ordering (fixture).");
    }

    static void AiPersonalitySelfTest(string temp)
    {
        string dir=Path.Combine(temp,"personality-config"),marker=Path.Combine(temp,"personality-state","snapshot");
        string path=Path.Combine(dir,"AGENTS.md");
        string prompt="Purpose:\nFixture for evidence-first instructions.\n\nGuardrails:\nPreserve user files and validate all required changes.\n\nCommunication:\nBe concise.";
        string fence=new string((char)96,3);
        Func<string,byte[]> readme=value=>AiPersonalityUtf8.GetBytes("# LLM Personality\n\nCharacter count: **"+value.Length.ToString(CultureInfo.InvariantCulture)+"**\n\n"+fence+"text\n"+value+"\n"+fence+"\n");
        byte[] old=AiPersonalityParse(readme(prompt)),next=AiPersonalityParse(readme(prompt+"\nRefreshed guidance."));
        if(!AiPersonalitySame(old,AiPersonalityUtf8.GetBytes(prompt+"\n")))throw new Exception("Personality extraction failed.");
        Func<byte[]> offline=()=>{throw new IOException("fixture offline");};
        bool refused=false;
        try{AiPersonalityApply("default",dir,marker,offline);}catch(InvalidOperationException){refused=true;}
        if(!refused||File.Exists(path)||File.Exists(marker))throw new Exception("Fresh offline personality was installed.");
        if(AiPersonalityApply("default",dir,marker,()=>old)!="Enabled"||!AiPersonalitySame(AiPersonalityRead(path),old))
            throw new Exception("Personality install failed.");
        if(AiPersonalityApply("update",dir,marker,()=>next)!="Enabled"||!AiPersonalitySame(AiPersonalityRead(path),next)||!AiPersonalitySame(AiPersonalityRead(marker),next))
            throw new Exception("Personality refresh failed.");
        foreach(Func<byte[]> bad in new Func<byte[]>[]{offline,()=>AiPersonalityParse(AiPersonalityUtf8.GetBytes("# broken upstream\n"))})
        {
            refused=false;
            try{AiPersonalityApply("update",dir,marker,bad);}catch(InvalidOperationException){refused=true;}
            if(!refused||!AiPersonalitySame(AiPersonalityRead(path),next)||!AiPersonalitySame(AiPersonalityRead(marker),next))
                throw new Exception("Failed refresh changed instructions.");
        }
        AiPersonalityApply("toggle",dir,marker,offline);
        int fetches=0;
        if(AiPersonalityApply("default",dir,marker,()=>{fetches++;return old;})!="Disabled"||fetches!=0||File.Exists(path))
            throw new Exception("Personality opt-out lost.");
        AiPersonalityApply("enable",dir,marker,offline);
        if(!AiPersonalitySame(AiPersonalityRead(path),next))throw new Exception("Offline cached enable failed.");
        File.WriteAllText(path,"custom instructions",AiPersonalityUtf8);
        foreach(string action in new[]{"toggle","update","disable"})
        {
            refused=false;
            try{AiPersonalityApply(action,dir,marker,()=>old);}catch(InvalidOperationException){refused=true;}
            if(!refused||File.ReadAllText(path)!="custom instructions")throw new Exception("User instructions not preserved.");
        }
        if(AiPersonalityApply("default",dir,marker,()=>{fetches++;return old;})!="User-managed"||fetches!=0)
            throw new Exception("User-managed default fetched or changed instructions.");
        // Exercise the normal-maintenance decision with the real filesystem
        // personality transaction, using an isolated verified-client fixture.
        string automaticDir=Path.Combine(temp,"personality-auto-config"),automaticMarker=Path.Combine(temp,"personality-auto-state","snapshot");
        string automaticPath=Path.Combine(automaticDir,"AGENTS.md");
        byte[] upstream=old;
        int autoFetches=0;
        Func<string,string,string> apply=(action,exe)=>AiPersonalityApply(action,automaticDir,automaticMarker,()=>{autoFetches++;return upstream;});
        AiRefreshPersonalityAfterUpdate(null,()=>true,apply);
        AiRefreshPersonalityAfterUpdate("fixture",()=>false,apply);
        if(autoFetches!=0||File.Exists(automaticPath))throw new Exception("Automatic refresh adopted a missing or independent OpenCode install.");
        AiRefreshPersonalityAfterUpdate("fixture",()=>true,apply);
        if(autoFetches!=1||!AiPersonalitySame(AiPersonalityRead(automaticPath),old))throw new Exception("Automatic managed installation failed.");
        upstream=next;
        AiRefreshPersonalityAfterUpdate("fixture",()=>false,apply);
        if(autoFetches!=2||!AiPersonalitySame(AiPersonalityRead(automaticPath),next))throw new Exception("Automatic managed refresh failed.");
        apply("disable","fixture");
        AiRefreshPersonalityAfterUpdate("fixture",()=>true,apply);
        if(autoFetches!=2||File.Exists(automaticPath))throw new Exception("Automatic refresh ignored opt-out.");
        Directory.CreateDirectory(automaticDir);
        File.WriteAllText(automaticPath,"custom instructions",AiPersonalityUtf8);
        AiRefreshPersonalityAfterUpdate("fixture",()=>true,apply);
        if(autoFetches!=2||File.ReadAllText(automaticPath)!="custom instructions")throw new Exception("Automatic refresh ignored user ownership.");
    }

    static void AiSelfTest(string temp)
    {
        AiLaunchSelfTest();
        AiPersonalitySelfTest(temp);
        if (AiEndpoint("http://127.0.0.1:11434/v1") != AiLocalEndpoint)
            throw new Exception("AI endpoint normalization failed.");
        foreach (string invalid in new[] {"file:///tmp", "https://user:password@example.com", "https://example.com?key=secret", "https://example.com/other"})
        {
            bool rejected = false;
            try { AiEndpoint(invalid); } catch (ArgumentException) { rejected = true; }
            if (!rejected) throw new Exception("Unsafe AI endpoint accepted.");
        }
        if (AiModelName("hf.co/owner/repo:Q4_K_M") != "hf.co/owner/repo:Q4_K_M")
            throw new Exception("GGUF model name validation failed.");
        foreach (string invalid in new[] {"--help", "owner/../repo", "x y", "a//b"})
        {
            bool rejected = false;
            try { AiModelName(invalid); } catch (ArgumentException) { rejected = true; }
            if (!rejected) throw new Exception("Unsafe model name accepted.");
        }
        bool escaped = false;
        try { AiContained(temp, @"..\outside.exe"); } catch (InvalidOperationException) { escaped = true; }
        if (!escaped) throw new Exception("AI archive traversal was accepted.");
        if (AiQuote("") != "\"\"" || AiQuote("a b") != "\"a b\"" || AiQuote(@"C:\test\") != "\"C:\\test\\\\\"")
            throw new Exception("AI native argument quoting failed.");
        foreach(string invalid in new[]{"{\"x\":1,\"x\":2}","{\"outer\":{\"x\":1,\"\\u0078\":2}}","{\"x\":1/* comment */}","[]"})
        {
            bool rejected=false;
            try{AiParseConfig(invalid);}catch(Exception){rejected=true;}
            if(!rejected)throw new Exception("Unsafe AI config accepted.");
        }
        string configDir=Path.Combine(temp,"ai-config-fixture");
        Directory.CreateDirectory(configDir);
        string configPath=Path.Combine(configDir,"opencode.json");
        string original="{\"providers\":{\"cloud\":{\"settings\":{\"example\":\"keep\"}},\"ollama\":{\"settings\":{\"baseURL\":\"http://127.0.0.1:11434/v1\"}}},\"plugins\":[\"example\"],\"model\":\"cloud/example\"}";
        File.WriteAllText(configPath,original,new UTF8Encoding(false));
        string before=Sha256OrNull(configPath);
        var config=AiReadConfig(configPath);
        if(AiEndpointFromConfig(config,true)!=AiLocalEndpoint)throw new Exception("AI provider read failed.");
        config["model"]="ollama/qwen3:4b";
        AiWriteConfig(configPath,config,before);
        var result=AiReadConfig(configPath);
        if(GetString(result,"model")!="ollama/qwen3:4b" ||
            GetString(AiMember(AiMember(AiMember(result,"providers"),"cloud"),"settings"),"example")!="keep" ||
            !GetStringList(result,"plugins").Contains("example") ||
            Directory.GetFiles(configDir,"opencode.json.wgdot-backup-*").Length!=1)
            throw new Exception("AI config preservation failed.");
        bool refused=false;
        try{AiWriteConfig(configPath,config,before);}catch(InvalidOperationException){refused=true;}
        if(!refused)throw new Exception("Concurrent config change was not rejected.");
        var authenticated=AiParseConfig("{\"providers\":{\"ollama\":{\"settings\":{\"baseURL\":\"http://127.0.0.1:11434/v1\",\"apiKey\":\"example\"}}}}");
        refused=false;
        try{AiEndpointFromConfig(authenticated,true);}catch(InvalidOperationException){refused=true;}
        if(!refused)throw new Exception("Authenticated endpoint was not protected.");
        string archive=Path.Combine(temp,"ai-archive-fixture.zip");
        using(var zip=ZipFile.Open(archive,ZipArchiveMode.Create))
        {
            var entry=zip.CreateEntry("opencode.exe");
            using(var writer=new StreamWriter(entry.Open()))writer.Write("fixture");
        }
        string payload=Path.Combine(temp,"ai-package-fixture");Directory.CreateDirectory(payload);
        AiExtract(archive,payload);
        var inventory=new Dictionary<string,object>(StringComparer.OrdinalIgnoreCase);
        AiTree(payload,payload,inventory,false);
        if(inventory.Count!=1||GetString(inventory,"opencode.exe")!=Sha256OrNull(Path.Combine(payload,"opencode.exe")))
            throw new Exception("AI package inventory fixture failed.");
        refused=false;
        try{AiExtract(archive,payload);}catch(IOException){refused=true;}
        if(!refused)throw new Exception("AI extraction overwrote an existing file.");
    }

    static int AiFromArgs(string[] args)
    {
        AiRequireUser();
        if (args.Length == 0) return AiMenu();
        string action = args[0];
        string[] rest = args.Skip(1).ToArray();
        if (action == "status" && rest.Length == 0) { AiDiagnostics(); return 0; }
        if (action == "setup" && rest.Length == 0) { AiSetup(); return 0; }
        if (action == "launch") return AiLaunch(rest);
        if (action == "install" || action == "update" || action == "uninstall")
        {
            if(rest.Length != 1) throw new ArgumentException("Specify opencode or ollama.");
            return AiPackageChange(rest[0],action);
        }
        if(action == "configure")
        {
            if(rest.Length==1 && rest[0]=="local") AiConfigure(AiLocalEndpoint,null);
            else if(rest.Length==2 && rest[0]=="remote") AiConfigure(AiEndpoint(rest[1]),null);
            else throw new ArgumentException("Usage: wgdot ai configure local|remote URL");
            return 0;
        }
        if(action == "models") return AiModelAction(rest);
        if(action == "recommend" && rest.Length==0) { AiRecommendationMenu(); return 0; }
        if(action == "service" && rest.Length==1) return AiService(rest[0]);
        if(action == "service" && rest.Length==0) { AiServiceMenu(); return 0; }
        if(action == "preferences" && rest.Length==0) { AiPreferencesMenu(); return 0; }
        if(action == "personality" && rest.Length==1 && new[]{"status","enable","disable","toggle","update"}.Contains(rest[0]))
        {string status=AiPersonality(rest[0],AiOpenCode());if(rest[0]=="status")Console.WriteLine(status);return 0;}
        if(action == "remote" && rest.Length==0) { AiRemoteMenu(); return 0; }
        if(action == "inference" && rest.Length==0) { AiPerformanceMenu(); return 0; }
        if(action == "mcp" && rest.Length==0) { AiMcpMenu(); return 0; }
        if(action == "plugin" && rest.Length==0) { AiPluginMenu(); return 0; }
        if(action == "serve" && rest.Length==0) return AiServeLocal();
        if(action == "shortcut" && rest.Length==0) { AiShortcut(); return 0; }
        // Pass-through to native CLI, never collect, log or store authentication secrets.
        if(action == "mcp" || action == "plugin" || action == "auth")
            return AiRun(AiOpenCode(),new[]{action}.Concat(rest).ToArray());
        if(action == "help" && rest.Length==0)
        {
            Console.WriteLine("wgdot ai [status|setup|launch|install|update|uninstall|configure|models|recommend|service|serve|inference|preferences|personality|remote|shortcut|mcp|plugin|auth]");
            return 0;
        }
        throw new ArgumentException("Unknown AI command. Run wgdot ai help.");
    }

    static void ShowDevelopmentMenu()
    {
        var items = new List<string>
        {
            "Audit all software (no install)",
            "Automated acceptance audit (safe)",
            "Advanced / Git testing",
            "Back"
        };

        while (true)
        {
            int choice = ReadGroupedChoice("development", "Development / testing - maintainer tools", items, 0, null);
            if (choice < 0 || choice == 3) return;

            if (choice == 0)
            {
                SoftwareCatalogAudit();
                Pause();
            }
            else if (choice == 1)
            {
                AcceptanceAudit();
                Pause();
            }
            else if (choice == 2) ShowGitMenu();
        }
    }

    static void AppendRuntimeRefreshDiagnostic(string message)
    {
        try
        {
            Directory.CreateDirectory(StateRoot);
            File.AppendAllText(
                Path.Combine(StateRoot, "runtime-refresh.log"),
                DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) +
                " " + (message ?? "") + Environment.NewLine,
                new UTF8Encoding(false));
        }
        catch
        {
        }
    }

    static bool TryRefreshRuntimeAndRun(string[] originalArgs, out int exitCode)
    {
        exitCode = 0;

        var state = ReadJson(BootstrapStatePath);
        if (state == null) return false;
        if (GetBool(state,"localCheckoutOnly")) return false; // explicit private checkout testing; no GitHub refresh.

        string sourceRef = RuntimeTrackingRef(state);
        ValidateBranchName(sourceRef);

        string installedRevision = GetString(state, "sourceRevision");
        string remoteRevision;
        try
        {
            remoteRevision = CurrentProvider().Private && sourceRef == "main"
                ? GetString(GetStableRelease(),"revision") : ResolveBranchHeadViaApi(sourceRef);
        }
        catch (Exception ex)
        {
            // Some managed/corporate networks allow raw.githubusercontent.com
            // while blocking api.github.com. A refresh check is optional; an
            // already-installed exact runtime must remain usable offline from
            // the API rather than failing every user-facing command.
            AppendRuntimeRefreshDiagnostic(
                "Runtime refresh check skipped for " + sourceRef + ": " + ex.Message);
            return false;
        }

        if (String.Equals(installedRevision, remoteRevision, StringComparison.OrdinalIgnoreCase))
            return false;

        WriteTitle("Runtime refresh");
        Console.WriteLine("New WGDot runtime available from " + sourceRef + ".");
        Console.WriteLine("Installed: " + (String.IsNullOrWhiteSpace(installedRevision) ? "(unknown)" : installedRevision));
        Console.WriteLine("Remote:    " + remoteRevision);
        Console.WriteLine();

        string sourcePath = Path.Combine(CacheRoot, CurrentProvider().CachePrefix + "runtime-" + remoteRevision + ".cs");
        string nextExe = Path.Combine(
            CacheRoot,
            "wgdot-next-" + remoteRevision + "-" + Guid.NewGuid().ToString("N") + ".exe");
        SafeDeleteFile(sourcePath);

        Console.WriteLine("Downloading updated WGDot runtime source from "+SourceLabel()+"...");
        DownloadRuntimeSource(remoteRevision,sourcePath);
        if(File.Exists(UpdateSourcePath)&&!SupportsUpdateProviders(sourcePath))
        {
            Console.WriteLine("Remote runtime predates source selection; retaining the installed source-aware runtime.");
            return false;
        }

        Console.WriteLine("Compiling updated WGDot runtime...");
        CompileNativeSource(sourcePath, nextExe);
        Console.WriteLine("Running updated WGDot self-test...");
        ProcResult test = Run(nextExe, "self-test", null);
        if (test.ExitCode != 0)
            throw new Exception("Refreshed runtime self-test failed: " + LastUsefulLine(test.StdErr));

        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine("Runtime refreshed. Starting the new WGDot runtime...");
        Console.ResetColor();
        Console.WriteLine();

        string stagedArguments =
            originalArgs == null || originalArgs.Length == 0
                ? "menu"
                : BuildCommandLine(originalArgs);

        ProcResult staged = RunInteractiveStagedRuntime(nextExe, stagedArguments);
        exitCode = staged.ExitCode;
        return true;
    }

    static string BuildCommandLine(IEnumerable<string> args)
    {
        if (args == null) return "";
        return String.Join(" ", args.Select(Q).ToArray());
    }

    static string NormalizeRuntimeSwapStatePath(string path)
    {
        if (String.IsNullOrWhiteSpace(path))
            throw new Exception("Runtime-swap worker state path is required.");

        string full = Path.GetFullPath(path);
        string temp = Path.GetFullPath(Path.GetTempPath())
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
            Path.DirectorySeparatorChar;
        string fileName = Path.GetFileName(full);

        if (!full.StartsWith(temp, StringComparison.OrdinalIgnoreCase) ||
            !fileName.StartsWith("wgdot-worker-state-", StringComparison.OrdinalIgnoreCase) ||
            !fileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            throw new Exception("Runtime-swap worker state must stay in the Windows temporary directory.");

        return full;
    }

    static int RuntimeSwapStopFromArgs(string[] args)
    {
        string statePath = NormalizeRuntimeSwapStatePath(GetOption(args, "--state"));

        var state = new Dictionary<string, object>();
        bool idle = NamedMutexExists(IdleInhibitorMutexName);
        bool mouse = NamedMutexExists(MouseModeMutexName);
        bool superL = NamedMutexExists(SuperLTestMutexName);
        bool desktop = NamedMutexExists(DesktopWorkerMutexName);

        // State file is retained only as a staged-swap handoff marker. Legacy
        // desktop workers are stopped below and deliberately never restored.
        state["createdAt"] = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
        WriteJson(statePath, state);

        IntPtr clipboardWindow = FindTopLevelWindowByExactTitle(ClipboardHistoryWindowTitle);
        if (clipboardWindow != IntPtr.Zero)
            PostMessage(clipboardWindow, WmClose, IntPtr.Zero, IntPtr.Zero);

        if (idle) SignalIdleInhibitorStop();
        if (mouse) SignalMouseModeHookStop();
        if (superL) SignalSuperLTestStop();
        if (desktop) SignalDesktopWorkerStop();

        if (idle) WaitForRuntimeWorkerState(IdleInhibitorMutexName, false, "idle inhibitor");
        if (mouse) WaitForRuntimeWorkerState(MouseModeMutexName, false, "mouse-mode");
        if (superL) WaitForRuntimeWorkerState(SuperLTestMutexName, false, "Super+L test");
        if (desktop) WaitForRuntimeWorkerState(DesktopWorkerMutexName, false, "desktop");

        return 0;
    }

    static int RuntimeSwapRestoreFromArgs(string[] args)
    {
        string statePath = NormalizeRuntimeSwapStatePath(GetOption(args, "--state"));
        // Compatibility endpoint for swap helpers created by older runtimes.
        // The management-only architecture never restarts desktop workers.
        SafeDeleteFile(statePath);
        return 0;
    }

    static void ScheduleStagedRuntimeInstall()
    {
        string currentExe = Path.GetFullPath(Process.GetCurrentProcess().MainModule.FileName);
        string fileName = Path.GetFileName(currentExe);
        Match match = Regex.Match(
            fileName ?? "",
            "^wgdot-next-([0-9a-fA-F]{40})(?:-[0-9a-fA-F]{32})?\\.exe$",
            RegexOptions.IgnoreCase);

        if (!match.Success)
            return;

        string revision = match.Groups[1].Value.ToLowerInvariant();
        var state = ReadJson(BootstrapStatePath);
        string pendingRevision = state == null ? "" : GetString(state, "runtimeSyncPendingRevision");

        // A managed Git update may already have staged the exact runtime it
        // wants to install. Do not let this outer auto-refresh process race
        // that helper and overwrite the requested Git-testing revision.
        if (!String.IsNullOrWhiteSpace(pendingRevision))
            return;

        string sourceRef = state == null ? "main" : RuntimeTrackingRef(state);
        ValidateBranchName(sourceRef);

        string installedExe = Path.Combine(BinRoot, "wgdot.exe");
        string workerState = Path.Combine(
            Path.GetTempPath(),
            "wgdot-worker-state-" + Guid.NewGuid().ToString("N") + ".json");
        string helper = CreateRuntimeSwapHelper(
            currentExe,
            installedExe,
            sourceRef,
            revision,
            workerState);

        var helperInfo = new ProcessStartInfo();
        helperInfo.FileName = "cmd.exe";
        helperInfo.Arguments = "/d /c " + Q(helper);
        helperInfo.UseShellExecute = false;
        helperInfo.CreateNoWindow = true;
        Process.Start(helperInfo);
    }

    static int MarkRuntimeFromArgs(string[] args)
    {
        string sourceRef = GetOption(args, "--ref");
        string revision = GetOption(args, "--revision");

        if (String.IsNullOrWhiteSpace(sourceRef))
            sourceRef = "main";
        ValidateBranchName(sourceRef);

        if (!Regex.IsMatch(revision ?? "", "^[0-9a-fA-F]{40}$"))
            throw new Exception("mark-runtime requires a full 40-character revision.");

        var state = ReadJson(BootstrapStatePath) ?? new Dictionary<string, object>();
        state["sourceRef"] = sourceRef;
        state["sourceRevision"] = revision.ToLowerInvariant();
        state["sourceProvider"] = ProviderKey();
        state["refreshedAt"] = DateTime.UtcNow.ToString("o");
        state.Remove("runtimeSyncPendingRevision");
        state.Remove("runtimeSyncScheduledAt");
        WriteJson(BootstrapStatePath, state);

        // The managed update plan runs before the newly compiled runtime is
        // swapped in. Migrate only our exact legacy console-visible Run value
        // after the swap, so first reboot already uses the hidden launch path.
        if (String.IsNullOrWhiteSpace(TestRootOverride))
        {
            try { MigrateLegacyGlazeWmStartupIfOwned(); }
            catch { /* Startup migration must not fail runtime installation. */ }
        }

        // mark-runtime runs from the newly swapped executable during both
        // regular runtime refresh and Git-testing updates. Prewarm its icon
        // catalog here, before the first interactive launcher invocation.
        // This is a one-shot operation, not a resident desktop worker.
        if (String.IsNullOrWhiteSpace(TestRootOverride))
        {
            try
            {
                RefreshLauncherAppCache();
            }
            catch
            {
                // An icon-cache failure must not roll back an installed runtime.
            }
        }
        return 0;
    }

    static void CompileNativeSource(string sourcePath, string outputPath)
    {
        string csc = GetCscPath();
        if (String.IsNullOrWhiteSpace(csc))
            throw new Exception("Windows .NET Framework C# compiler was not found.");

        string args =
            "/nologo /optimize+ /target:exe /out:" + Q(outputPath) +
            " /r:System.Web.Extensions.dll" +
            " /r:System.IO.Compression.dll" +
            " /r:System.IO.Compression.FileSystem.dll" +
            " /r:System.Xml.dll " +
            Q(sourcePath);

        ProcResult compile = Run(csc, args, null);
        if (compile.ExitCode != 0)
            throw new Exception("Runtime compilation failed: " + LastUsefulLine(compile.StdErr + "\n" + compile.StdOut));
    }

    static string HiddenLauncherPath()
    {
        return Path.Combine(BinRoot, "wgdotw.exe");
    }

    static bool HiddenLauncherIsCurrent(string path)
    {
        if (!File.Exists(path))
            return false;

        try
        {
            return String.Equals(
                FileVersionInfo.GetVersionInfo(path).FileVersion,
                HiddenLauncherVersion,
                StringComparison.Ordinal);
        }
        catch
        {
            return false;
        }
    }

    static void EnsureHiddenLauncher()
    {
        string destination = HiddenLauncherPath();
        if (HiddenLauncherIsCurrent(destination))
            return;

        Directory.CreateDirectory(BinRoot);
        Directory.CreateDirectory(CacheRoot);
        string sourcePath = Path.Combine(CacheRoot, "wgdotw-wrapper.cs");
        string candidatePath = Path.Combine(
            CacheRoot,
            "wgdotw-next-" + Guid.NewGuid().ToString("N") + ".exe");
        string source = @"
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;

[assembly: AssemblyFileVersion(""__WGDOTW_VERSION__"")]

class WgdotHidden
{
    static string QuoteForwardedArgument(string value)
    {
        value = value ?? """";
        bool needsQuotes = value.Length == 0;
        foreach (char c in value)
        {
            if (Char.IsWhiteSpace(c) || c == '""')
            {
                needsQuotes = true;
                break;
            }
        }
        if (!needsQuotes)
            return value;

        var quoted = new StringBuilder();
        quoted.Append('""');
        int backslashes = 0;
        foreach (char c in value)
        {
            if (c == '\\')
            {
                backslashes++;
                continue;
            }

            if (c == '""')
            {
                quoted.Append('\\', backslashes * 2 + 1);
                quoted.Append('""');
                backslashes = 0;
                continue;
            }

            quoted.Append('\\', backslashes);
            backslashes = 0;
            quoted.Append(c);
        }
        quoted.Append('\\', backslashes * 2);
        quoted.Append('""');
        return quoted.ToString();
    }

    static string BuildForwardedArguments(string[] args)
    {
        if (args == null || args.Length == 0)
            return """";

        var commandLine = new StringBuilder();
        for (int i = 0; i < args.Length; i++)
        {
            if (i > 0)
                commandLine.Append(' ');
            commandLine.Append(QuoteForwardedArgument(args[i]));
        }
        return commandLine.ToString();
    }

    static int Main(string[] args)
    {
        string exe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ""wgdot.exe"");
        if (!File.Exists(exe))
            return 127;

        var psi = new ProcessStartInfo();
        psi.FileName = exe;
        psi.Arguments = BuildForwardedArguments(args);
        psi.UseShellExecute = false;
        psi.CreateNoWindow = true;

        using (Process process = Process.Start(psi))
        {
            process.WaitForExit();
            return process.ExitCode;
        }
    }
}
".Replace("__WGDOTW_VERSION__", HiddenLauncherVersion);
        File.WriteAllText(sourcePath, source, new UTF8Encoding(false));

        string csc = GetCscPath();
        if (String.IsNullOrWhiteSpace(csc))
            throw new Exception("Windows .NET Framework C# compiler was not found for wgdotw.exe.");

        try
        {
            ProcResult compile = Run(
                csc,
                "/nologo /optimize+ /target:winexe /out:" + Q(candidatePath) + " " + Q(sourcePath),
                null);
            if (compile.ExitCode != 0)
                throw new Exception(
                    "Hidden WGDot launcher compilation failed: " +
                    LastUsefulLine((compile.StdErr ?? "") + "\n" + (compile.StdOut ?? "")));

            CopyRuntimeWithRetry(candidatePath, destination);
            if (!HiddenLauncherIsCurrent(destination))
                throw new Exception("Hidden WGDot launcher update did not produce the expected version.");
        }
        finally
        {
            SafeDeleteFile(candidatePath);
        }
    }

    static string GetCscPath()
    {
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string x64 = Path.Combine(windows, "Microsoft.NET", "Framework64", "v4.0.30319", "csc.exe");
        if (File.Exists(x64)) return x64;

        string x86 = Path.Combine(windows, "Microsoft.NET", "Framework", "v4.0.30319", "csc.exe");
        return File.Exists(x86) ? x86 : "";
    }

    static string CreateRuntimeSwapHelper(string sourceExe, string destinationExe, string sourceRef, string revision, string workerStatePath)
    {
        string helper = Path.Combine(Path.GetTempPath(), "wgdot-swap-" + Guid.NewGuid().ToString("N") + ".cmd");
        var lines = new List<string>();
        lines.Add("@echo off");
        lines.Add("setlocal EnableExtensions");
        lines.Add("set \"SRC=" + sourceExe + "\"");
        lines.Add("set \"DST=" + destinationExe + "\"");
        lines.Add("set \"STATE=" + workerStatePath + "\"");
        lines.Add("set \"WGDOT_SKIP_RUNTIME_REFRESH=1\"");
        lines.Add("\"%SRC%\" runtime-swap-stop --state \"%STATE%\" >nul 2>&1");
        lines.Add("if errorlevel 1 goto failed");
        lines.Add("set /a TRIES=0");
        lines.Add(":retry");
        lines.Add("set /a TRIES+=1");
        lines.Add("copy /Y \"%SRC%\" \"%DST%\" >nul 2>&1");
        lines.Add("if not errorlevel 1 goto copied");
        lines.Add("if %TRIES% GEQ 60 goto failed");
        lines.Add("ping 127.0.0.1 -n 2 >nul");
        lines.Add("goto retry");
        lines.Add(":copied");
        lines.Add("\"%DST%\" ensure-hidden-launcher >nul 2>&1");
        lines.Add("if errorlevel 1 goto failed");
        lines.Add("\"%DST%\" mark-runtime --ref " + Q(sourceRef) + " --revision " + Q(revision) + " >nul 2>&1");
        lines.Add("if errorlevel 1 goto failed");
        lines.Add("\"%DST%\" runtime-swap-restore --state \"%STATE%\" >nul 2>&1");
        lines.Add("if errorlevel 1 goto failed");
        lines.Add("del /q \"%SRC%\" >nul 2>&1");
        lines.Add("del /q \"%~f0\" >nul 2>&1");
        lines.Add("exit /b 0");
        lines.Add(":failed");
        lines.Add("if exist \"%STATE%\" \"%SRC%\" runtime-swap-restore --state \"%STATE%\" >nul 2>&1");
        lines.Add("exit /b 1");
        File.WriteAllLines(helper, lines.ToArray(), Encoding.ASCII);
        return helper;
    }

    static void ShowManualFallback()
    {
        WriteTitle("Manual PowerShell fallback");
        Console.WriteLine("WGDot never changes or bypasses execution policy.");
        Console.WriteLine();
        Console.WriteLine("Paste-only fallback documentation:");
        Console.WriteLine("https://github.com/dillacorn/win-glaze-dots/blob/main/MANUAL_POWERSHELL.md");
        Console.WriteLine();
        Console.WriteLine("Use this path on managed/work machines where native WGDot is unavailable or disallowed.");
    }

    static void ShowGitMenu()
    {
        var operations = new List<string>
        {
            "Review branch / commit without applying",
            "Update from branch / commit",
            "Reset from branch / commit",
            "Back"
        };

        while (true)
        {
            int operation = ReadGroupedChoice("git-testing", "Advanced / Git testing", operations, 0, null);
            if (operation < 0 || operation == 3) return;

            try
            {
                List<string> branches = GetRemoteBranches();
                if (branches.Count == 0) throw new Exception("No remote branches were found.");

                string preferred = GetPreferredGitBranch();
                int initialBranch = branches.FindIndex(x => String.Equals(x, preferred, StringComparison.OrdinalIgnoreCase));
                if (initialBranch < 0) initialBranch = 0;

                int branchIndex = ReadSingleChoice("Select remote branch", branches, initialBranch);
                if (branchIndex < 0) continue;
                string branch = branches[branchIndex];

                int revisionMode = ReadSingleChoice(
                    "Select revision",
                    new List<string>
                    {
                        "Use selected branch head",
                        "Enter exact 40-character commit manually"
                    },
                    0);
                if (revisionMode < 0) continue;

                string requestedRevision = "";
                if (revisionMode == 1)
                {
                    WriteTitle("Exact Git-testing revision");
                    Console.Write("Exact 40-character commit: ");
                    requestedRevision = (Console.ReadLine() ?? "").Trim();
                    if (String.IsNullOrWhiteSpace(requestedRevision)) continue;
                }

                string revision = ResolveGitRevision(branch, requestedRevision);
                string sourceRoot = PrepareGitSource(revision);
                var context = new SourceContext
                {
                    Mode = "git",
                    Branch = branch,
                    Revision = revision,
                    SourceRoot = sourceRoot,
                    Manifest = ReadManifest(sourceRoot)
                };

                if (operation == 0) ManagedOperation("review", context);
                else if (operation == 1) ManagedOperation("update", context);
                else ManagedOperation("reset", context);
            }
            catch (Exception ex)
            {
                Console.WriteLine();
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("ERROR: " + ex.Message);
                Console.ResetColor();
            }

            Pause();
        }
    }

    static int GitManagedFromArgs(string operation, string[] args)
    {
        if (operation != "review" && operation != "update" && operation != "reset")
            throw new Exception("Unsupported Git-testing operation '" + operation + "'.");

        string branch = GetOption(args, "--branch");
        string revision = GetOption(args, "--revision");

        if (String.IsNullOrWhiteSpace(branch))
            throw new Exception("git-" + operation + " requires --branch <remote-branch>.");

        string resolved = ResolveGitRevision(branch, revision);
        string sourceRoot = PrepareGitSource(resolved);
        var context = new SourceContext
        {
            Mode = "git",
            Branch = branch,
            Revision = resolved,
            SourceRoot = sourceRoot,
            Manifest = ReadManifest(sourceRoot)
        };
        return ManagedOperation(operation, context);
    }


    static bool ManagedPlanWritesThemeState(List<PlanItem> plan)
    {
        if (plan == null) return false;

        return plan.Any(item =>
            item != null &&
            (String.Equals(item.FileId, "yasb-theme", StringComparison.OrdinalIgnoreCase) ||
             String.Equals(item.FileId, "terminal-settings", StringComparison.OrdinalIgnoreCase) ||
             item.FileId.StartsWith("micro-theme-", StringComparison.OrdinalIgnoreCase)) &&
            (String.Equals(item.Action, "APPLY", StringComparison.OrdinalIgnoreCase) ||
             String.Equals(item.Action, "REPLACE", StringComparison.OrdinalIgnoreCase) ||
             String.Equals(item.Action, "MERGE", StringComparison.OrdinalIgnoreCase)));
    }

    static void RestoreRememberedThemeAfterManagedApply(List<PlanItem> plan)
    {
        if (!ManagedPlanWritesThemeState(plan))
            return;

        string rememberedTheme = CurrentYasbThemeId();
        int result = ApplyYasbTheme(rememberedTheme);
        if (result != 0)
            throw new Exception("Managed dots were applied, but the selected WGDot theme could not be restored.");

        Console.WriteLine("Preserved selected WGDot theme: " + rememberedTheme);
    }

    static int DotsOnlyFromArgs(string[] args)
    {
        string profile = GetOption(args ?? new string[0], "--profile");
        profile = (profile ?? "").Trim().ToLowerInvariant();
        if (profile != "normal" && profile != "work")
            throw new Exception("dots-only requires --profile normal or --profile work.");

        bool apply = (args ?? new string[0]).Any(
            x => String.Equals(x, "--yes", StringComparison.OrdinalIgnoreCase));

        SourceContext source = ResolveDotsOnlySource();
        InstallationSelection existing = ReadInstallationSelection();
        InstallationSelection selection = BuildDotsOnlySelection(source.Manifest, profile, existing);
        List<PlanItem> plan = GetPlan(source.Manifest, source.SourceRoot, selection, "reset");

        WriteTitle("Dots-only managed configuration");
        Console.WriteLine("Profile: " + (profile == "work" ? "Work PC" : "Normal / personal PC"));
        Console.WriteLine("GlazeWM profile: " + selection.GlazeProfile);
        Console.WriteLine("Software operations: disabled");
        Console.WriteLine("Package, tweak, and browser selection state: " +
            (existing == null ? "left empty" : "preserved"));
        Console.WriteLine();
        ShowPlan(plan);

        if (!apply)
        {
            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.WriteLine("Review only. No managed files, backups, baselines, or selection state were changed.");
            Console.ResetColor();
            return 0;
        }

        ApplyPlan(plan, source.Manifest, selection, source, true);
        SeedUserYaziCustomLua(source, selection);
        RestoreRememberedThemeAfterManagedApply(plan);
        WriteInstallationSelection(selection);
        UpdateSourceStateAfterApply(source);

        Dictionary<string, object> barFont =
            FindPackageById(source.Manifest, "NerdFonts.Noto");
        if (barFont != null &&
            IsOfficialGitHubFontArchivePackage(barFont) &&
            !IsOfficialGitHubFontArchivePackageInstalled(barFont))
        {
            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine(
                "YASB font note: NotoSansM Nerd Font Mono is not installed; " +
                "the bar will use its fallback font.");
            Console.WriteLine(
                "Install only the managed bar font with: wgdot bar-font-install");
            Console.ResetColor();
        }

        WriteYaziRestartNoticeAfterManagedApply(plan);

        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine("WGDot managed dots applied. Software was not installed, upgraded, reconciled, or uninstalled.");
        Console.ResetColor();
        return 0;
    }

    static InstallationSelection BuildDotsOnlySelection(
        Dictionary<string, object> manifest,
        string profile,
        InstallationSelection existing)
    {
        var result = new InstallationSelection();
        result.Scope = profile;
        result.GlazeProfile = profile;

        string defaultKey = profile == "work" ? "defaultWork" : "defaultNormal";
        foreach (object rawComponent in GetList(manifest, "components"))
        {
            Dictionary<string, object> component = AsDictionary(rawComponent);
            if (!GetBool(component, defaultKey))
                continue;

            // Strict dots-only means file-backed managed configuration. Components
            // that exist only to apply registry/system post-actions (for example
            // cursor themes) are deliberately excluded.
            if (GetList(component, "files").Count == 0)
                continue;

            string id = GetString(component, "id");
            if (!String.IsNullOrWhiteSpace(id))
                result.Components.Add(id);
        }

        if (existing != null)
        {
            result.Packages = new List<string>(existing.Packages);
            result.Tweaks = new List<string>(existing.Tweaks);
            result.TweaksConfigured = existing.TweaksConfigured;
            result.BrowserOptionsConfigured = existing.BrowserOptionsConfigured;
            result.BrowserOptions = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, List<string>> pair in existing.BrowserOptions)
                result.BrowserOptions[pair.Key] = new List<string>(pair.Value);
        }

        return result;
    }

    // Update-provider configuration is local user state, never a managed dotfile.
    const int UpdateSourceProtocol = 1;
    static readonly string UpdateSourcePath = Path.Combine(StateRoot, "update-source.json");
    sealed class UpdateProvider
    {
        public string Name, Origin, Username, Token;
        public bool Private { get { return Name == "gitea"; } }
        public string Remote { get { return Private ? Origin + "/" + RepoFullName + ".git" : RepoUrl; } }
        public string CachePrefix { get { return Private ? "gitea-" + Sha256Bytes(Encoding.UTF8.GetBytes(Origin)).Substring(0,16) + "-" : ""; } }
    }
    static UpdateProvider SourceTestOverride;

    static string ValidateGiteaOrigin(string input)
    {
        Uri uri;
        if (!Uri.TryCreate(input,UriKind.Absolute,out uri) || uri.Scheme!=Uri.UriSchemeHttps ||
            !String.IsNullOrEmpty(uri.UserInfo) || uri.AbsolutePath!="/" ||
            !String.IsNullOrEmpty(uri.Query) || !String.IsNullOrEmpty(uri.Fragment) ||
            uri.HostNameType==UriHostNameType.Unknown ||
            uri.Host.Equals("github.com",StringComparison.OrdinalIgnoreCase) ||
            uri.Host.Equals("api.github.com",StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Specify a trusted HTTPS Gitea origin, without a path, credentials, query or fragment.");
        return uri.GetLeftPart(UriPartial.Authority);
    }

    static byte[] SourceEntropy(string origin, string username)
    {
        return Encoding.UTF8.GetBytes("WGDot private repository v1\n"+origin+"\n"+username+"\n"+RepoFullName);
    }

    static Dictionary<string,object> SourceSettings()
    {
        if (!File.Exists(UpdateSourcePath)) return new Dictionary<string,object>{{"provider","github"}};
        AiNoReparse(UpdateSourcePath);
        var data=ReadJson(UpdateSourcePath);
        if (data==null || (GetString(data,"provider")!="github" && GetString(data,"provider")!="gitea"))
            throw new InvalidOperationException("Invalid update source settings; refusing to select a different provider.");
        return data;
    }

    static UpdateProvider PrivateProvider(Dictionary<string,object> data)
    {
        string origin=ValidateGiteaOrigin(GetString(data,"origin")), username=GetString(data,"username");
        if (!Regex.IsMatch(username,@"^[A-Za-z0-9_.-]{1,128}$"))
            throw new InvalidOperationException("Configure a valid Gitea username first.");
        string encoded=GetString(data,"protectedToken");
        if (String.IsNullOrWhiteSpace(encoded)) throw new InvalidOperationException("Configure private Gitea credentials first.");
        string token=Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(encoded),
            SourceEntropy(origin,username),DataProtectionScope.CurrentUser));
        if (!Regex.IsMatch(token,@"^[A-Za-z0-9_-]{16,256}$"))
            throw new InvalidOperationException("Invalid protected Gitea token.");
        return new UpdateProvider{Name="gitea",Origin=origin,Username=username,Token=token};
    }

    static UpdateProvider CurrentProvider()
    {
        if (SourceTestOverride!=null) return SourceTestOverride;
        var data=SourceSettings();
        return GetString(data,"provider")=="gitea" ? PrivateProvider(data) : new UpdateProvider{Name="github"};
    }

    static string SourceLabel()
    {
        var provider=CurrentProvider();
        return provider.Private ? "Forgejo/Gitea ("+provider.Origin+")" : "GitHub";
    }

    static string ProviderKey()
    {
        var p=CurrentProvider();
        return p.Private ? p.Origin : "github";
    }

    static void RequireProviderChangeIdle()
    {
        if (IsAdministrator()) throw new InvalidOperationException("Manage update sources in a non-elevated terminal.");
        if (!String.IsNullOrEmpty(TestRootOverride)) throw new InvalidOperationException("Live source changes disabled under an isolated test root.");
        var bootstrap=ReadJson(BootstrapStatePath);
        if ((bootstrap!=null && !String.IsNullOrEmpty(GetString(bootstrap,"runtimeSyncPendingRevision"))) ||
            File.Exists(GitStatePath) || IsStagedRuntimeProcess())
            throw new InvalidOperationException("Finish pending runtime synchronization and return from Git testing before changing sources. Restart WGDot if runtime refresh is staged.");
    }

    static string ReadSourceToken()
    {
        if (Console.IsInputRedirected) throw new InvalidOperationException("Enter a read-only token in a real terminal.");
        Console.Write("Read-only private repository token (hidden): ");
        var value=new StringBuilder();
        while(true)
        {
            var k=Console.ReadKey(true);
            if(k.Key==ConsoleKey.Enter)break;
            if(k.Key==ConsoleKey.Escape){Console.WriteLine();return "";}
            if(k.Key==ConsoleKey.Backspace){if(value.Length>0)value.Length--;continue;}
            if(!Char.IsControl(k.KeyChar)&&value.Length<256)value.Append(k.KeyChar);
        }
        Console.WriteLine();
        return value.ToString();
    }

    static HttpWebResponse PrivateResponse(UpdateProvider p,string suffix)
    {
        if (!p.Private || String.IsNullOrEmpty(p.Origin) || ValidateGiteaOrigin(p.Origin)!=p.Origin)
            throw new InvalidOperationException("Invalid private update origin.");
        if (String.IsNullOrEmpty(suffix)==false && !suffix.StartsWith("/",StringComparison.Ordinal))
            throw new ArgumentException("Invalid repository API path.");
        var request=(HttpWebRequest)WebRequest.Create(p.Origin+"/api/v1/repos/"+RepoFullName+suffix);
        request.AllowAutoRedirect=false;
        request.Timeout=30000;
        request.ReadWriteTimeout=60000;
        request.UserAgent="WGDot";
        request.Headers[HttpRequestHeader.Authorization]="token "+p.Token;
        var response=(HttpWebResponse)request.GetResponse();
        if(response.StatusCode!=HttpStatusCode.OK){response.Dispose();throw new InvalidOperationException("Private repository returned a non-success response; no fallback.");}
        return response;
    }

    static Dictionary<string,object> PrivateJson(UpdateProvider p,string suffix)
    {
        using(var response=PrivateResponse(p,suffix))
        using(var reader=new StreamReader(response.GetResponseStream(),Encoding.UTF8))
            return AsDictionary(Json.DeserializeObject(reader.ReadToEnd()));
    }

    static void PrivateDownload(UpdateProvider p,string suffix,string destination)
    {
        using(var response=PrivateResponse(p,suffix))
        using(var input=response.GetResponseStream())
        using(var output=new FileStream(destination,FileMode.Create,FileAccess.Write,FileShare.None))
            input.CopyTo(output);
    }

    static void VerifyPrivateRepository(UpdateProvider p)
    {
        var repo=PrivateJson(p,"");
        if (GetString(repo,"full_name")!=RepoFullName || GetBool(repo,"archived"))
            throw new InvalidOperationException("Gitea repository identity did not match WGDot.");
    }

    static void ConfigurePrivateSource(string origin,string username)
    {
        RequireProviderChangeIdle();
        origin=ValidateGiteaOrigin(origin);
        if(!Regex.IsMatch(username,@"^[A-Za-z0-9_.-]{1,128}$"))throw new ArgumentException("Invalid Gitea username.");
        var data=SourceSettings();
        if(GetString(data,"provider")=="gitea" && GetString(data,"origin")!=origin)
            throw new InvalidOperationException("Select GitHub before replacing the active private origin.");
        Console.WriteLine("Repository: "+origin+"/"+RepoFullName);
        if(!AiConfirm("Configure credentials for this trusted repository?"))return;
        string token=ReadSourceToken();
        if(String.IsNullOrEmpty(token))return;
        if(!Regex.IsMatch(token,@"^[A-Za-z0-9_-]{16,256}$"))throw new ArgumentException("Invalid token format.");
        VerifyPrivateRepository(new UpdateProvider{Name="gitea",Origin=origin,Username=username,Token=token});
        data["origin"]=origin;data["username"]=username;
        data["protectedToken"]=Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(token),
            SourceEntropy(origin,username),DataProtectionScope.CurrentUser));
        WriteJson(UpdateSourcePath,data);
        Console.WriteLine("Private credentials verified and protected for this Windows user. Select Forgejo explicitly to use them.");
    }

    static void SelectUpdateSource(string name)
    {
        RequireProviderChangeIdle();
        // Preserve the legacy provider identifier for existing stable runtimes.
        if(name=="forgejo")name="gitea";
        if(name!="github"&&name!="gitea")throw new ArgumentException("Select github or forgejo.");
        var data=SourceSettings();
        if(name=="gitea")VerifyPrivateRepository(PrivateProvider(data));
        data["provider"]=name;
        WriteJson(UpdateSourcePath,data);
        Console.WriteLine("Selected update source: "+SourceLabel()+".");
        Console.WriteLine("Credentials remain available; no managed files were changed.");
    }

    static int SourceFromArgs(string[] args)
    {
        if(args.Length==0){SourceMenu();return 0;}
        if(args.Length==1&&args[0]=="status"){Console.WriteLine("Update source: "+SourceLabel());return 0;}
        if(args.Length==2&&args[0]=="select"){SelectUpdateSource(args[1]);return 0;}
        if(args.Length==3&&(args[0]=="forgejo"||args[0]=="gitea")){ConfigurePrivateSource(args[1],args[2]);return 0;}
        throw new ArgumentException("Usage: wgdot source [status|select github|select forgejo|forgejo HTTPS_ORIGIN USERNAME] (legacy gitea alias supported)");
    }

    static void SourceMenu()
    {
        while(true)
        {
            int choice=ReadGroupedChoice("update-source","Update source: "+SourceLabel(),new List<string>{
                "Select GitHub","Select private Forgejo/Gitea","Configure private credentials","Back"},0,null);
            if(choice<0||choice==3)return;
            try
            {
                if(choice==0)SelectUpdateSource("github");
                if(choice==1)SelectUpdateSource("forgejo");
                if(choice==2)ConfigurePrivateSource(AiInput("Trusted private HTTPS origin"),AiInput("Private repository username"));
            }
            catch(Exception ex){Console.WriteLine("Source change failed: "+ex.Message);}
            Pause();
        }
    }

    static string RuntimeTrackingRef(Dictionary<string,object> state)
    {
        string recorded=GetString(state,"sourceProvider");
        if(String.IsNullOrEmpty(recorded))recorded="github";
        if(recorded!=ProviderKey())return "main";
        string reference=GetString(state,"sourceRef");
        return String.IsNullOrWhiteSpace(reference) ? "main" : reference;
    }

    static bool SupportsUpdateProviders(string path)
    {
        return File.ReadAllText(path).Contains("const int UpdateSourceProtocol = 1;");
    }

    static string VerifyFullRevision(string revision)
    {
        if(!Regex.IsMatch(revision??"","^[0-9a-fA-F]{40}$"))throw new InvalidOperationException("Source did not resolve to a full commit SHA.");
        return revision.ToLowerInvariant();
    }

    static Dictionary<string,object> ResolvePrivateRelease(UpdateProvider p)
    {
        VerifyPrivateRepository(p);
        var release=PrivateJson(p,"/releases/latest");
        string tag=ValidatePrivateReleaseTag(release);
        return ParsePrivateRelease(release,PrivateJson(p,"/tags/"+Uri.EscapeDataString(tag)));
    }

    static string ValidatePrivateReleaseTag(Dictionary<string,object> release)
    {
        string tag=GetString(release,"tag_name");
        if(GetBool(release,"draft")||GetBool(release,"prerelease")||!Regex.IsMatch(tag,StableTagPattern))
            throw new InvalidOperationException("Gitea did not return a published WGDot semantic stable release.");
        return tag;
    }

    static Dictionary<string,object> ParsePrivateRelease(Dictionary<string,object> release,Dictionary<string,object> info)
    {
        string tag=ValidatePrivateReleaseTag(release);
        if(GetString(info,"name")!=tag)throw new InvalidOperationException("Gitea release tag identity mismatch.");
        return new Dictionary<string,object>{{"tag",tag},{"revision",VerifyFullRevision(GetString(GetDictionary(info,"commit"),"sha"))},
            {"publishedAt",GetString(release,"published_at")}};
    }

    static string PrivateRawSuffix(string revision,string relativePath)
    {
        VerifyFullRevision(revision);
        string[] segments=relativePath.Replace('\\','/').Split('/');
        if(segments.Any(x=>String.IsNullOrWhiteSpace(x)||x=="."||x==".."))
            throw new ArgumentException("Unsafe private raw source path.");
        return "/raw/"+String.Join("/",segments.Select(Uri.EscapeDataString).ToArray())+"?ref="+revision;
    }

    static void DownloadRuntimeSource(string revision,string destination)
    {
        var p=CurrentProvider();
        if(p.Private)PrivateDownload(p,PrivateRawSuffix(revision,"wgdot/wgdot-native.cs"),destination);
        else
        {
            using(var client=new WebClient())
            {
                client.Headers[HttpRequestHeader.UserAgent]="wgdot";
                client.DownloadFile(RawRepositoryUrl(revision,"wgdot/wgdot-native.cs"),destination);
            }
        }
    }

    static string RevisionCacheKey(string revision)
    {
        var p=CurrentProvider();
        return p.Private ? "g-"+Sha256Bytes(Encoding.UTF8.GetBytes(p.Origin+"\n"+revision)).Substring(0,32) : revision;
    }

    static string GitVerifyRoot()
    {
        return Path.Combine(CacheRoot,CurrentProvider().CachePrefix+"git-verify");
    }

    static ProcResult RunSourceGit(string args)
    {
        var p=CurrentProvider();
        if(!p.Private)return Run("git.exe",args,null);
        return RunCaptured("git.exe",args,null,180000,p);
    }

    static void VerifyGitRemote(string root)
    {
        var remote=Run("git.exe","-C "+Q(root)+" remote get-url origin",null);
        if(remote.ExitCode!=0||remote.StdOut.Trim()!=CurrentProvider().Remote)
            throw new InvalidOperationException("Git source cache origin mismatch. No fetch or checkout performed.");
    }

    static int PrivateSourceSelfTest(string[] args)
    {
        if(String.IsNullOrWhiteSpace(TestRootOverride))throw new InvalidOperationException("Private source self-test requires an isolated root.");
        string origin=ValidateGiteaOrigin(GetOption(args,"--origin"));
        string token=Environment.GetEnvironmentVariable("WGDOT_SOURCE_TEST_TOKEN");
        if(String.IsNullOrEmpty(token))throw new InvalidOperationException("Private source test credential missing.");
        Environment.SetEnvironmentVariable("WGDOT_SOURCE_TEST_TOKEN",null);
        string branch=GetOption(args,"--branch"), revision=VerifyFullRevision(GetOption(args,"--revision"));
        SourceTestOverride=new UpdateProvider{Name="gitea",Origin=origin,Username="x-access-token",Token=token};
        VerifyPrivateRepository(SourceTestOverride);
        VerifyFullRevision(ResolveBranchHeadViaApi(branch));
        string source=PrepareRevisionArchive(revision);
        if(GetList(ReadManifest(source),"components").Count==0)throw new InvalidOperationException("Missing private archive manifest.");
        string raw=Path.Combine(CacheRoot,"private-source-probe.cs");
        DownloadRuntimeSource(revision,raw);
        if(!SupportsUpdateProviders(raw)||Sha256OrNull(raw)!=Sha256OrNull(Path.Combine(source,"wgdot","wgdot-native.cs")))
            throw new InvalidOperationException("Private runtime raw/archive mismatch.");
        string gitRevision=ResolveGitRevision(branch,revision);
        string gitSource=PrepareGitSource(gitRevision);
        var gitHead=Run("git.exe","-C "+Q(gitSource)+" rev-parse HEAD",null);
        var blob=Run("git.exe","-C "+Q(gitSource)+" rev-parse "+revision+":wgdot/wgdot-native.cs",null);
        var rawBlob=Run("git.exe","-C "+Q(gitSource)+" hash-object --no-filters "+Q(raw),null);
        var checkoutBlob=Run("git.exe","-C "+Q(gitSource)+" hash-object --no-filters "+Q(Path.Combine(gitSource,"wgdot","wgdot-native.cs")),null);
        if(gitRevision!=revision||gitHead.ExitCode!=0||gitHead.StdOut.Trim()!=revision||
            blob.ExitCode!=0||rawBlob.ExitCode!=0||checkoutBlob.ExitCode!=0||
            blob.StdOut.Trim()!=rawBlob.StdOut.Trim()||blob.StdOut.Trim()!=checkoutBlob.StdOut.Trim()||
            Sha256OrNull(Path.Combine(gitSource,"wgdot","wgdot-native.cs"))!=Sha256OrNull(raw))
            throw new InvalidOperationException("Private Git source identity mismatch: expected commit "+revision+
                "; checkout "+gitHead.StdOut.Trim()+"; committed blob "+blob.StdOut.Trim()+
                "; raw blob "+rawBlob.StdOut.Trim()+"; checkout blob "+checkoutBlob.StdOut.Trim()+".");
        // Exercise release/tag validation without requiring a release to exist before publication.
        var tag=PrivateJson(SourceTestOverride,"/tags/v4.9.0");
        var release=new Dictionary<string,object>{{"tag_name","v4.9.0"},{"draft",false},{"prerelease",false}};
        if(GetString(ParsePrivateRelease(release,tag),"revision")!="f3f7442d6cb636c44460e1affee2b4dd57756ea5")
            throw new InvalidOperationException("Known immutable private tag did not resolve to its expected commit.");
        foreach(string flag in new[]{"draft","prerelease"})
        {
            release[flag]=true;
            bool refused=false;
            try{ParsePrivateRelease(release,tag);}catch(InvalidOperationException){refused=true;}
            if(!refused)throw new InvalidOperationException("Unpublished private release accepted.");
            release[flag]=false;
        }
        release["tag_name"]="v4.9.1";
        bool mismatch=false;
        try{ParsePrivateRelease(release,tag);}catch(InvalidOperationException){mismatch=true;}
        if(!mismatch)throw new InvalidOperationException("Wrong private tag accepted.");
        // Verify encryption/decryption with a disposable dummy credential, not the CI token.
        var sample=new Dictionary<string,object>{{"provider","gitea"},{"origin",origin},{"username","fixture"}};
        const string dummy="dummy_readonly_token_fixture";
        sample["protectedToken"]=Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(dummy),
            SourceEntropy(origin,"fixture"),DataProtectionScope.CurrentUser));
        if(PrivateProvider(sample).Token!=dummy)throw new InvalidOperationException("Credential protection roundtrip failed.");
        foreach(string invalid in new[]{"http://example.net","https://user:pass@example.net","https://example.net/path","https://example.net/?key=x","https://github.com"})
        {
            bool rejected=false;
            try{ValidateGiteaOrigin(invalid);}catch(ArgumentException){rejected=true;}
            if(!rejected)throw new InvalidOperationException("Unsafe private origin accepted.");
        }
        Console.WriteLine("PASS: authenticated private repository identity, exact branch, archive, raw runtime and Git ancestry/checkout; release tag validation and credential protection.");
        return 0;
    }

    static SourceContext ResolveDefaultSource()
    {
        return ResolveDotsOnlySource();
    }

    static SourceContext ResolveDotsOnlySource()
    {
        var bootstrap = ReadJson(BootstrapStatePath);
        if (bootstrap != null)
        {
            string sourceRef = RuntimeTrackingRef(bootstrap);
            string recordedProvider=GetString(bootstrap,"sourceProvider");
            if(String.IsNullOrEmpty(recordedProvider))recordedProvider="github";
            bool explicitRefTesting = recordedProvider==ProviderKey() && GetBool(bootstrap, "sourceExplicit");
            bool useRuntimeRef =
                !String.IsNullOrWhiteSpace(sourceRef) &&
                (explicitRefTesting || !String.Equals(sourceRef, "main", StringComparison.OrdinalIgnoreCase));

            if (useRuntimeRef)
            {
                string recordedRevision = GetString(bootstrap, "sourceRevision");
                string revision =
                    explicitRefTesting &&
                    Regex.IsMatch(recordedRevision ?? "", "^[0-9a-fA-F]{40}$")
                        ? recordedRevision.ToLowerInvariant()
                        : ResolveBranchHeadViaApi(sourceRef);

                string sourceRoot = PrepareRevisionArchive(revision);
                return new SourceContext
                {
                    Mode = "git",
                    Branch = sourceRef,
                    Revision = revision,
                    SourceRoot = sourceRoot,
                    Manifest = ReadManifest(sourceRoot)
                };
            }
        }

        return ResolveStableSource();
    }

    static SourceContext ResolveStableSource()
    {
        var release = GetStableRelease();
        string revision = GetString(release, "revision");
        string sourceRoot = PrepareRevisionArchive(revision);
        var manifest = ReadManifest(sourceRoot);

        return new SourceContext
        {
            Mode = "stable",
            Tag = GetString(release, "tag"),
            Revision = revision,
            SourceRoot = sourceRoot,
            Manifest = manifest
        };
    }

    static Dictionary<string, object> GetStableRelease()
    {
        var provider=CurrentProvider();
        if(provider.Private)return ResolvePrivateRelease(provider);
        var release = GetJsonUrl(ApiBase + "/releases/latest");
        if (GetBool(release, "draft") || GetBool(release, "prerelease"))
            throw new Exception("Latest release is not a normal published stable release.");

        string tag = GetString(release, "tag_name");
        if (!Regex.IsMatch(tag, StableTagPattern))
            throw new Exception("Latest published release '" + tag + "' is not a WGDot semantic stable tag.");

        var tagRef = GetJsonUrl(ApiBase + "/git/ref/tags/" + tag);
        var gitObject = GetDictionary(tagRef, "object");
        string revision = ResolveGitObjectToCommit(gitObject);

        var result = new Dictionary<string, object>();
        result["tag"] = tag;
        result["revision"] = revision;
        result["publishedAt"] = GetString(release, "published_at");
        return result;
    }

    static string ResolveGitObjectToCommit(Dictionary<string, object> gitObject)
    {
        Dictionary<string, object> current = gitObject;
        int guard = 0;

        while (String.Equals(GetString(current, "type"), "tag", StringComparison.OrdinalIgnoreCase))
        {
            guard++;
            if (guard > 8) throw new Exception("Tag resolution exceeded safety limit.");

            string sha = GetString(current, "sha");
            var tag = GetJsonUrl(ApiBase + "/git/tags/" + sha);
            current = GetDictionary(tag, "object");
        }

        if (!String.Equals(GetString(current, "type"), "commit", StringComparison.OrdinalIgnoreCase))
            throw new Exception("Git tag did not resolve to a commit.");

        string commit = GetString(current, "sha");
        if (!Regex.IsMatch(commit, "^[0-9a-fA-F]{40}$"))
            throw new Exception("Resolved release commit is not a full SHA.");

        return commit.ToLowerInvariant();
    }

    static string ResolveBranchHeadViaApi(string branch)
    {
        ValidateBranchName(branch);
        var provider=CurrentProvider();
        if(provider.Private)
        {
            var info=PrivateJson(provider,"/branches/"+Uri.EscapeDataString(branch));
            if(GetString(info,"name")!=branch)throw new InvalidOperationException("Gitea branch identity mismatch.");
            return VerifyFullRevision(GetString(GetDictionary(info,"commit"),"id"));
        }
        var reference = GetJsonUrl(ApiBase + "/git/ref/heads/" + branch);
        var obj = GetDictionary(reference, "object");
        string sha = GetString(obj, "sha");
        if (!Regex.IsMatch(sha, "^[0-9a-fA-F]{40}$"))
            throw new Exception("Could not resolve branch '" + branch + "' to a full commit SHA.");
        return sha.ToLowerInvariant();
    }

    static Dictionary<string, object> GetJsonUrl(string url)
    {
        using (var client = new WebClient())
        {
            client.Headers[HttpRequestHeader.UserAgent] = "wgdot";
            client.Headers[HttpRequestHeader.Accept] = "application/vnd.github+json";

            // GitHub-hosted CI shares public egress and can exhaust GitHub's
            // anonymous API quota. Normal installs remain tokenless, but an
            // explicitly supplied token is honored when present.
            string githubToken = Environment.GetEnvironmentVariable("GITHUB_TOKEN");
            if (!String.IsNullOrWhiteSpace(githubToken))
                client.Headers[HttpRequestHeader.Authorization] = "Bearer " + githubToken.Trim();

            string raw = client.DownloadString(url);
            return AsDictionary(Json.DeserializeObject(raw));
        }
    }

    static string RawRepositoryUrl(string revision, string relativePath)
    {
        string normalized = (relativePath ?? "").Replace('\\', '/').Trim('/');
        if (String.IsNullOrWhiteSpace(normalized))
            throw new Exception("Raw repository path is empty.");

        string[] segments = normalized.Split('/');
        if (segments.Any(
                segment =>
                    String.IsNullOrWhiteSpace(segment) ||
                    segment == "." ||
                    segment == ".."))
            throw new Exception("Unsafe raw repository path: " + relativePath);

        string encoded = String.Join(
            "/",
            segments.Select(segment => Uri.EscapeDataString(segment)).ToArray());

        return "https://raw.githubusercontent.com/" +
            RepoFullName + "/" + revision + "/" + encoded;
    }

    static string SafeRawSourceDestination(string root, string relativePath)
    {
        string normalized = (relativePath ?? "").Replace('\\', '/').Trim('/');
        if (String.IsNullOrWhiteSpace(normalized))
            throw new Exception("Managed source path is empty.");

        string fullRoot = Path.GetFullPath(root)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
            Path.DirectorySeparatorChar;
        string destination = Path.GetFullPath(
            Path.Combine(
                root,
                normalized.Replace('/', Path.DirectorySeparatorChar)));

        if (!destination.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
            throw new Exception("Managed source escaped the raw revision cache: " + relativePath);

        return destination;
    }

    static void DownloadRawRevisionFile(
        WebClient client,
        string revision,
        string relativePath,
        string root)
    {
        string destination = SafeRawSourceDestination(root, relativePath);
        string parent = Path.GetDirectoryName(destination);
        if (!String.IsNullOrWhiteSpace(parent))
            Directory.CreateDirectory(parent);

        var p=CurrentProvider();
        if(p.Private)PrivateDownload(p,PrivateRawSuffix(revision,relativePath),destination);
        else client.DownloadFile(RawRepositoryUrl(revision, relativePath),destination);
    }

    static string PrepareRawRevisionSource(string revision)
    {
        string rawRoot = Path.Combine(CacheRoot, "raw-revision-" + RevisionCacheKey(revision));
        string marker = Path.Combine(rawRoot, ".wgdot-raw-source");
        string manifestPath = Path.Combine(rawRoot, "wgdot", "manifest.json");

        if (File.Exists(marker) && File.Exists(manifestPath))
            return rawRoot;

        SafeDeleteDirectory(rawRoot);
        Directory.CreateDirectory(rawRoot);

        try
        {
            using (var client = new WebClient())
            {
                client.Headers[HttpRequestHeader.UserAgent] = "wgdot";
                DownloadRawRevisionFile(
                    client,
                    revision,
                    "wgdot/manifest.json",
                    rawRoot);

                Dictionary<string, object> manifest = ReadManifest(rawRoot);
                var sources = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (object rawComponent in GetList(manifest, "components"))
                {
                    Dictionary<string, object> component = AsDictionary(rawComponent);
                    foreach (object rawFile in GetList(component, "files"))
                    {
                        Dictionary<string, object> file = AsDictionary(rawFile);
                        string source = GetString(file, "source");
                        if (!String.IsNullOrWhiteSpace(source))
                            sources.Add(source);

                        object byProfileRaw;
                        if (file.TryGetValue("sourceByGlazeProfile", out byProfileRaw) &&
                            byProfileRaw != null)
                        {
                            Dictionary<string, object> byProfile = AsDictionary(byProfileRaw);
                            foreach (object value in byProfile.Values)
                            {
                                string profileSource = Convert.ToString(
                                    value,
                                    CultureInfo.InvariantCulture);
                                if (!String.IsNullOrWhiteSpace(profileSource))
                                    sources.Add(profileSource);
                            }
                        }
                    }
                }

                foreach (string source in sources.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                    DownloadRawRevisionFile(client, revision, source, rawRoot);
            }

            File.WriteAllText(
                marker,
                revision + Environment.NewLine,
                Encoding.ASCII);
            return rawRoot;
        }
        catch
        {
            SafeDeleteDirectory(rawRoot);
            throw;
        }
    }

    static int SourceSelfTestFromArgs(string[] args)
    {
        string revision = GetOption(args, "--revision");
        if (!Regex.IsMatch(revision ?? "", "^[0-9a-fA-F]{40}$"))
            throw new Exception("source-self-test requires --revision <full 40-character SHA>.");

        string sourceRoot = PrepareRevisionArchive(revision.ToLowerInvariant());
        Dictionary<string, object> manifest = ReadManifest(sourceRoot);

        int componentCount = GetList(manifest, "components").Count;
        if (componentCount == 0)
            throw new Exception("Source self-test resolved a manifest with no components.");

        Console.WriteLine("WGDot source self-test passed.");
        Console.WriteLine("Revision: " + revision.ToLowerInvariant());
        Console.WriteLine("Source:   " + sourceRoot);
        Console.WriteLine("Components: " + componentCount.ToString(CultureInfo.InvariantCulture));
        return 0;
    }

    static string PrepareRevisionArchive(string revision)
    {
        if (!Regex.IsMatch(revision ?? "", "^[0-9a-fA-F]{40}$"))
            throw new Exception("Source revision must be a full 40-character SHA.");

        revision = revision.ToLowerInvariant();

        if (String.Equals(
                Environment.GetEnvironmentVariable("WGDOT_FORCE_RAW_SOURCE"),
                "1",
                StringComparison.Ordinal))
            return PrepareRawRevisionSource(revision);

        string revisionRoot = Path.Combine(CacheRoot, "revision-" + RevisionCacheKey(revision));
        string marker = Path.Combine(revisionRoot, ".wgdot-source");

        if (File.Exists(marker))
        {
            string cached = File.ReadAllText(marker).Trim();
            if (Directory.Exists(cached) &&
                File.Exists(Path.Combine(cached, "wgdot", "manifest.json")))
                return cached;
        }

        string zipPath = Path.Combine(CacheRoot, RevisionCacheKey(revision) + ".zip");
        string extractRoot = Path.Combine(CacheRoot, "extract-" + RevisionCacheKey(revision));

        SafeDeleteFile(zipPath);
        SafeDeleteDirectory(extractRoot);
        SafeDeleteDirectory(revisionRoot);
        Directory.CreateDirectory(extractRoot);

        Exception archiveFailure = null;
        try
        {
            var provider=CurrentProvider();
            if(provider.Private)PrivateDownload(provider,"/archive/"+revision+".zip",zipPath);
            else
            {
                string url="https://github.com/"+RepoFullName+"/archive/"+revision+".zip";
                using(var client=new WebClient())
                {
                    client.Headers[HttpRequestHeader.UserAgent]="wgdot";
                    client.DownloadFile(url,zipPath);
                }
            }

            ZipFile.ExtractToDirectory(zipPath, extractRoot);
            string[] children = Directory.GetDirectories(extractRoot);
            if (children.Length != 1)
                throw new Exception("Unexpected selected-provider archive layout.");

            string source = children[0];
            if (!File.Exists(Path.Combine(source, "wgdot", "manifest.json")))
                throw new Exception("Revision " + revision + " is not WGDot-compatible.");

            Directory.CreateDirectory(revisionRoot);
            File.WriteAllText(marker, source, Encoding.ASCII);
            SafeDeleteFile(zipPath);
            return source;
        }
        catch (Exception ex)
        {
            archiveFailure = ex;
            SafeDeleteFile(zipPath);
            SafeDeleteDirectory(extractRoot);
            SafeDeleteDirectory(revisionRoot);
        }

        try
        {
            return PrepareRawRevisionSource(revision);
        }
        catch (Exception rawFailure)
        {
            throw new Exception(
                "Could not acquire WGDot revision " + revision +
                " from the selected provider archive or raw endpoint (" + SourceLabel() + "). " +
                "Archive error: " + archiveFailure.Message +
                " Raw error: " + rawFailure.Message);
        }
    }

    static Dictionary<string, object> ReadManifest(string sourceRoot)
    {
        string path = Path.Combine(sourceRoot, "wgdot", "manifest.json");
        if (!File.Exists(path))
            throw new Exception("WGDot manifest not found in source: " + path);

        var manifest = ReadJson(path);
        if (manifest == null || GetInt(manifest, "schemaVersion") != 1)
            throw new Exception("Unsupported or invalid WGDot manifest.");

        return manifest;
    }

    static void LauncherFastCacheSelfTest(string root)
    {
        string path = Path.Combine(root, "launcher-fast-cache-test.bin");
        var sample = new List<LauncherApp>
        {
            new LauncherApp { Name = "Example", Path = @"C:\Example.lnk", IconPath = @"C:\Example.exe" },
            new LauncherApp { Name = "Terminal", Path = @"C:\Terminal.lnk", IconPath = @"C:\Terminal.lnk" }
        };
        WriteLauncherFastCache(path, sample);
        bool refreshRequired;
        List<LauncherApp> restored = ReadLauncherFastCache(path, out refreshRequired);
        if (restored == null || restored.Count != sample.Count ||
            !String.Equals(restored[0].Name, sample[0].Name, StringComparison.Ordinal) ||
            !String.Equals(restored[0].IconPath, sample[0].IconPath, StringComparison.Ordinal) ||
            !String.Equals(restored[1].Path, sample[1].Path, StringComparison.Ordinal))
            throw new Exception("Launcher binary catalog round-trip self-test failed.");

        File.WriteAllBytes(path, new byte[] { 0, 1, 2 });
        if (ReadLauncherFastCache(path, out refreshRequired) != null)
            throw new Exception("Launcher binary catalog truncation self-test failed.");

        WriteLauncherFastCache(path, sample);
        using (var stream = new FileStream(path, FileMode.Open, FileAccess.Write))
        using (var writer = new BinaryWriter(stream))
            writer.Write(0);
        if (ReadLauncherFastCache(path, out refreshRequired) != null)
            throw new Exception("Launcher binary catalog invalid-header self-test failed.");
    }

    static void LauncherIconCacheSelfTest(string root)
    {
        // Called only with WGDOT_TEST_ROOT. The test must not touch the
        // normal user's persistent icon cache or application shortcuts.
        string shortcut = Path.Combine(root, "launcher-icon-test.lnk");
        File.WriteAllText(shortcut, "test icon identity", Encoding.ASCII);
        var app = new LauncherApp
        {
            Name = "Launcher Icon Test",
            Path = shortcut,
            IconPath = shortcut
        };

        string cacheFile = LauncherIconCacheFile(app);
        using (var icon = new System.Drawing.Bitmap(24, 24))
        {
            icon.SetPixel(0, 0, System.Drawing.Color.Magenta);
            SaveLauncherCachedIcon(app, icon);
        }

        if (!File.Exists(cacheFile))
            throw new Exception("Launcher icon disk-cache creation self-test failed.");

        var restored = new LauncherApp
        {
            Name = app.Name,
            Path = shortcut,
            IconPath = shortcut
        };
        if (!TryLoadLauncherCachedIcon(restored))
            throw new Exception("Launcher icon disk-cache restore self-test failed.");

        try
        {
            using (var restoredBitmap = new System.Drawing.Bitmap(restored.IconImage))
            {
                if (restoredBitmap.Width != 24 || restoredBitmap.Height != 24 ||
                    restoredBitmap.GetPixel(0, 0).ToArgb() !=
                        System.Drawing.Color.Magenta.ToArgb())
                    throw new Exception("Launcher icon PNG round-trip self-test failed.");
            }
        }
        finally
        {
            if (restored.IconImage != null)
                restored.IconImage.Dispose();
        }

        File.WriteAllText(cacheFile, "corrupted PNG", Encoding.ASCII);
        var corrupt = new LauncherApp
        {
            Name = app.Name,
            Path = shortcut,
            IconPath = shortcut
        };
        if (TryLoadLauncherCachedIcon(corrupt) || File.Exists(cacheFile))
            throw new Exception("Launcher icon corrupt-cache recovery self-test failed.");

        string previousKey = LauncherIconCacheFile(app);
        File.SetLastWriteTimeUtc(shortcut, DateTime.UtcNow.AddSeconds(-10));
        if (String.Equals(
                previousKey, LauncherIconCacheFile(app),
                StringComparison.OrdinalIgnoreCase))
            throw new Exception("Launcher icon shortcut-update invalidation self-test failed.");
    }

    static int MaintenanceSelfTest()
    {
        if (String.IsNullOrWhiteSpace(TestRootOverride))
            throw new Exception("maintenance-self-test requires WGDOT_TEST_ROOT.");

        string root = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "wgdot-native-maintenance-selftest-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);

        try
        {
            string sourceRoot = Path.Combine(root, "source");
            string liveRoot = Path.Combine(root, "live");
            Directory.CreateDirectory(sourceRoot);
            Directory.CreateDirectory(liveRoot);
            LauncherIconCacheSelfTest(root);
            LauncherFastCacheSelfTest(root);

            string verifiedJsonPath = Path.Combine(root, "verified-plan.json");
            byte[] verifiedJsonBytes = new UTF8Encoding(false).GetBytes("{\"value\":\"original\"}");
            File.WriteAllBytes(verifiedJsonPath, verifiedJsonBytes);
            string verifiedJsonHash = Sha256Bytes(verifiedJsonBytes);
            Dictionary<string, object> verifiedJson = ReadVerifiedJson(verifiedJsonPath, verifiedJsonHash);
            if (!String.Equals(GetString(verifiedJson, "value"), "original", StringComparison.Ordinal))
                throw new Exception("Verified JSON self-test failed.");

            File.WriteAllText(verifiedJsonPath, "{\"value\":\"changed\"}", new UTF8Encoding(false));
            bool tamperRejected = false;
            try
            {
                ReadVerifiedJson(verifiedJsonPath, verifiedJsonHash);
            }
            catch (Exception ex)
            {
                tamperRejected = ex.Message.IndexOf(
                    "changed before elevation",
                    StringComparison.OrdinalIgnoreCase) >= 0;
            }
            if (!tamperRejected)
                throw new Exception("Verified JSON tamper self-test failed.");

            bool malformedDigestRejected = false;
            try
            {
                ReadVerifiedJson(verifiedJsonPath, "not-a-sha256");
            }
            catch (Exception ex)
            {
                malformedDigestRejected = ex.Message.IndexOf(
                    "full SHA-256 digest",
                    StringComparison.OrdinalIgnoreCase) >= 0;
            }
            if (!malformedDigestRejected)
                throw new Exception("Verified JSON digest validation self-test failed.");

            byte[] malformedJsonBytes = new UTF8Encoding(false).GetBytes("{not-json");
            File.WriteAllBytes(verifiedJsonPath, malformedJsonBytes);
            bool malformedJsonRejected = false;
            try
            {
                ReadVerifiedJson(verifiedJsonPath, Sha256Bytes(malformedJsonBytes));
            }
            catch
            {
                malformedJsonRejected = true;
            }
            if (!malformedJsonRejected)
                throw new Exception("Verified malformed JSON self-test failed.");

            string containmentRoot = Path.Combine(root, "WindowsApps");
            string containedPath = Path.Combine(containmentRoot, "winget.exe");
            string siblingPath = Path.Combine(root, "WindowsApps Evil", "winget.exe");
            string escapedPath = Path.Combine(containmentRoot, "..", "winget.exe");
            if (!IsPathWithinRoot(containedPath, containmentRoot) ||
                IsPathWithinRoot(siblingPath, containmentRoot) ||
                IsPathWithinRoot(escapedPath, containmentRoot))
                throw new Exception("Canonical path containment self-test failed.");

            string installedWinget = FindWingetExe();
            if (!String.IsNullOrWhiteSpace(installedWinget) &&
                (!Path.IsPathRooted(installedWinget) ||
                 !File.Exists(installedWinget) ||
                 !IsPathWithinRoot(installedWinget, GetWindowsAppsRoot()) ||
                 String.Equals(installedWinget, "winget.exe", StringComparison.OrdinalIgnoreCase)))
                throw new Exception("Canonical WinGet path self-test failed.");

            string programFilesRoot = Path.Combine(root, "Program Files");
            string protectedDduPath = Path.Combine(
                programFilesRoot,
                "Display Driver Uninstaller",
                "Display Driver Uninstaller.exe");
            string siblingDduPath = Path.Combine(
                root,
                "Program Files Evil",
                "Display Driver Uninstaller.exe");
            string escapedDduPath = Path.Combine(
                programFilesRoot,
                "..",
                "Display Driver Uninstaller.exe");
            if (!IsPathWithinProtectedProgramRoot(protectedDduPath, new[] { programFilesRoot }) ||
                IsPathWithinProtectedProgramRoot(siblingDduPath, new[] { programFilesRoot }) ||
                IsPathWithinProtectedProgramRoot(escapedDduPath, new[] { programFilesRoot }))
                throw new Exception("Protected Program Files path self-test failed.");

            string runOnceDigest = new string('A', 64);
            string parsedRunOnceDigest = ExtractGpuStateSha256FromRunOnce(
                "\"C:\\Program Files\\WGDot\\wgdot.exe\" gpu-safe-resume --state-sha256 \"" +
                runOnceDigest + "\"");
            if (!String.Equals(
                parsedRunOnceDigest,
                runOnceDigest.ToLowerInvariant(),
                StringComparison.Ordinal))
                throw new Exception("GPU RunOnce digest parsing self-test failed.");

            string target = Path.Combine(sourceRoot, "target.txt");
            string live = Path.Combine(liveRoot, "target.txt");
            File.WriteAllText(target, "release-two", new UTF8Encoding(false));
            File.WriteAllText(live, "release-one", new UTF8Encoding(false));

            var file = new Dictionary<string, object>();
            file["id"] = "selftest-file";
            file["source"] = "target.txt";
            file["destination"] = live;
            file["merge"] = true;

            var component = new Dictionary<string, object>();
            component["id"] = "selftest";
            component["name"] = "Self Test";
            component["files"] = new object[] { file };
            component["postActions"] = new object[0];

            var manifest = new Dictionary<string, object>();
            manifest["schemaVersion"] = 1;
            manifest["components"] = new object[] { component };
            manifest["migrations"] = new object[0];
            manifest["packages"] = new object[0];

            var selection = new InstallationSelection();
            selection.Scope = "normal";
            selection.GlazeProfile = "normal";
            selection.Components.Add("selftest");

            List<PlanItem> resetPlan = GetPlan(manifest, sourceRoot, selection, "reset");
            if (resetPlan.Count != 1 || resetPlan[0].Status != "RESET" || resetPlan[0].Action != "REPLACE")
                throw new Exception("Reset planner self-test failed.");

            var context = new SourceContext
            {
                Mode = "git",
                Branch = "selftest",
                Revision = new string('a', 40),
                SourceRoot = sourceRoot,
                Manifest = manifest
            };

            ApplyPlan(resetPlan, manifest, selection, context);

            if (File.ReadAllText(live) != "release-two")
                throw new Exception("Apply self-test did not replace the live file.");

            string adjacentBackup = live + ".wgdot.backup";
            if (!File.Exists(adjacentBackup) || File.ReadAllText(adjacentBackup) != "release-one")
                throw new Exception("Adjacent backup self-test failed.");

            string baseline = GetBaselinePath("selftest-file");
            if (!File.Exists(baseline) || File.ReadAllText(baseline) != "release-two")
                throw new Exception("Baseline self-test failed.");

            string mergeTarget = Path.Combine(sourceRoot, "merge.txt");
            string mergeLive = Path.Combine(liveRoot, "merge.txt");
            File.WriteAllText(mergeTarget, "upstream-one\r\ntwo\r\nthree\r\nfour\r\nfive\r\n", new UTF8Encoding(false));
            File.WriteAllText(mergeLive, "one\r\ntwo\r\nthree\r\nfour\r\nlocal-five\r\n", new UTF8Encoding(false));
            string mergeBaseline = GetBaselinePath("selftest-merge");
            File.WriteAllText(mergeBaseline, "one\r\ntwo\r\nthree\r\nfour\r\nfive\r\n", new UTF8Encoding(false));

            var mergeFile = new Dictionary<string, object>();
            mergeFile["id"] = "selftest-merge";
            mergeFile["source"] = "merge.txt";
            mergeFile["destination"] = mergeLive;
            mergeFile["merge"] = true;

            component["files"] = new object[] { mergeFile };
            List<PlanItem> mergePlan = GetPlan(manifest, sourceRoot, selection, "update");
            PlanItem mergeItem = mergePlan.FirstOrDefault(x => x.FileId == "selftest-merge");
            PlanItem removedItem = mergePlan.FirstOrDefault(x => x.FileId == "selftest-file");
            if (mergeItem == null || mergeItem.Status != "BOTH" || mergeItem.Action != "MERGE")
                throw new Exception("Three-way merge planner self-test failed.");
            if (removedItem == null || removedItem.Status != "REMOVED-UPSTREAM" || removedItem.Action != "PRESERVE")
                throw new Exception("Removed-upstream preservation self-test failed.");

            ApplyPlan(mergePlan, manifest, selection, context);
            string merged = File.ReadAllText(mergeLive);
            if (merged.IndexOf("upstream-one", StringComparison.Ordinal) < 0 ||
                merged.IndexOf("local-five", StringComparison.Ordinal) < 0)
                throw new Exception("Three-way merge application self-test failed.");

            string legacy = Path.Combine(root, "clipboard.yazi");
            Directory.CreateDirectory(Path.Combine(legacy, ".git"));
            File.WriteAllText(
                Path.Combine(legacy, ".git", "config"),
                "[remote \"origin\"]\r\nurl = https://github.com/XYenon/clipboard.yazi.git\r\n",
                new UTF8Encoding(false));

            var migration = new Dictionary<string, object>();
            migration["id"] = "selftest-yazi-legacy";
            migration["component"] = "selftest";
            migration["path"] = legacy;
            migration["type"] = "git-remote-directory";
            migration["expectedRemoteFragment"] = "XYenon/clipboard.yazi";
            manifest["migrations"] = new object[] { migration };
            component["files"] = new object[0];

            ShowMigrations(manifest, selection, false);

            if (Directory.Exists(legacy))
                throw new Exception("Guarded migration self-test did not remove the known legacy directory.");

            string migrationBackup = legacy + ".wgdot.backup";
            if (!Directory.Exists(migrationBackup))
                throw new Exception("Guarded migration self-test did not create an adjacent directory backup.");

            var backupState = ReadJson(BackupStatePath);
            if (backupState == null || GetList(backupState, "records").Count < 3)
                throw new Exception("Backup record self-test failed.");

            string registrySelfTestPath =
                @"Software\WGDot\SelfTest\" + Guid.NewGuid().ToString("N");
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(registrySelfTestPath))
                {
                    if (key == null) throw new Exception("Registry self-test key could not be created.");
                    key.SetValue("Text", "before", RegistryValueKind.String);
                    key.SetValue("Blob", new byte[] { 1, 2, 3 }, RegistryValueKind.Binary);
                }

                SetRegistryValueWithSnapshot(
                    "selftest-registry", "HKCU", registrySelfTestPath,
                    "Text", "after", RegistryValueKind.String);
                SetRegistryValueWithSnapshot(
                    "selftest-registry", "HKCU", registrySelfTestPath,
                    "Blob", new byte[] { 9 }, RegistryValueKind.Binary);
                SetRegistryValueWithSnapshot(
                    "selftest-registry", "HKCU", registrySelfTestPath,
                    "Transient", new byte[0], RegistryValueKind.None);

                RestoreRegistryOriginals("selftest-registry");

                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(registrySelfTestPath, false))
                {
                    if (key == null ||
                        !String.Equals(Convert.ToString(key.GetValue("Text")), "before", StringComparison.Ordinal))
                        throw new Exception("Registry string rollback self-test failed.");

                    byte[] blob = key.GetValue("Blob") as byte[];
                    if (blob == null || !blob.SequenceEqual(new byte[] { 1, 2, 3 }))
                        throw new Exception("Registry binary rollback self-test failed.");

                    if (key.GetValue("Transient", null) != null)
                        throw new Exception("Registry missing-value rollback self-test failed.");
                }

                string transientKey = registrySelfTestPath + @"\TransientKey";
                SetRegistryValueWithSnapshot(
                    "selftest-registry-key", "HKCU", transientKey,
                    "", "owned", RegistryValueKind.String);
                RestoreRegistryOriginals("selftest-registry-key");
                DeleteRegistryKeyIfOriginallyAbsentAndEmpty(
                    "selftest-registry-key", "HKCU", transientKey, "");

                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(transientKey, false))
                {
                    if (key != null)
                        throw new Exception("Registry created-key cleanup self-test failed.");
                }
            }
            finally
            {
                try { Registry.CurrentUser.DeleteSubKeyTree(registrySelfTestPath, false); } catch { }
            }

            if (!IsBrowserOptionsKey(ConsoleKey.E) ||
                !IsBackKey(ConsoleKey.Q) ||
                !IsBackKey(ConsoleKey.Escape))
                throw new Exception("Browser keyboard navigation self-test failed.");

            var firefoxBrowser = new Dictionary<string, object>();
            firefoxBrowser["packageId"] = "Mozilla.Firefox";
            firefoxBrowser["name"] = "Firefox";
            firefoxBrowser["mode"] = "firefox-managed";
            firefoxBrowser["options"] = new object[]
            {
                new Dictionary<string, object>
                {
                    { "id", "betterfox" },
                    { "name", "Betterfox" },
                    { "defaultNormal", true },
                    { "defaultWork", true }
                },
                new Dictionary<string, object>
                {
                    { "id", "dark-reader" },
                    { "name", "Dark Reader" },
                    { "defaultNormal", false },
                    { "defaultWork", false }
                }
            };

            var mullvadBrowser = new Dictionary<string, object>();
            mullvadBrowser["packageId"] = "MullvadVPN.MullvadBrowser";
            mullvadBrowser["name"] = "Mullvad Browser";
            mullvadBrowser["mode"] = "preserve-upstream";
            mullvadBrowser["options"] = new object[0];

            var browserManifest = new Dictionary<string, object>();
            browserManifest["browserOptions"] = new object[]
            {
                firefoxBrowser,
                mullvadBrowser
            };

            Dictionary<string, List<string>> browserDefaults =
                BuildBrowserOptionSelection(browserManifest, "normal", null);
            if (!browserDefaults.ContainsKey("Mozilla.Firefox") ||
                browserDefaults["Mozilla.Firefox"].Count != 1 ||
                !browserDefaults["Mozilla.Firefox"].Contains("betterfox") ||
                !browserDefaults.ContainsKey("MullvadVPN.MullvadBrowser") ||
                browserDefaults["MullvadVPN.MullvadBrowser"].Count != 0)
                throw new Exception("Browser manifest/default self-test failed.");

            var browserSelection = new InstallationSelection();
            browserSelection.Scope = "normal";
            browserSelection.GlazeProfile = "normal";
            browserSelection.Components.Add("selftest");
            browserSelection.Packages.Add("Mozilla.Firefox");
            browserSelection.BrowserOptions = browserDefaults;
            browserSelection.BrowserOptionsConfigured = true;
            WriteInstallationSelection(browserSelection);

            InstallationSelection browserRoundTrip = ReadInstallationSelection();
            if (browserRoundTrip == null ||
                !browserRoundTrip.BrowserOptionsConfigured ||
                !browserRoundTrip.BrowserOptions.ContainsKey("Mozilla.Firefox") ||
                !browserRoundTrip.BrowserOptions["Mozilla.Firefox"].Contains("betterfox") ||
                !browserRoundTrip.BrowserOptions.ContainsKey("MullvadVPN.MullvadBrowser") ||
                browserRoundTrip.BrowserOptions["MullvadVPN.MullvadBrowser"].Count != 0)
                throw new Exception("Browser selection persistence self-test failed.");

            List<string> nextOwned;
            List<string> mergedInstallUrls = MergeManagedFirefoxInstallUrls(
                new[]
                {
                    "https://example.invalid/external.xpi",
                    "https://addons.mozilla.org/old-wgdot.xpi"
                },
                new[] { "https://addons.mozilla.org/old-wgdot.xpi" },
                new[]
                {
                    "https://example.invalid/external.xpi",
                    "https://addons.mozilla.org/new-wgdot.xpi"
                },
                out nextOwned);
            if (mergedInstallUrls.Count != 2 ||
                !mergedInstallUrls.Contains("https://example.invalid/external.xpi") ||
                !mergedInstallUrls.Contains("https://addons.mozilla.org/new-wgdot.xpi") ||
                mergedInstallUrls.Contains("https://addons.mozilla.org/old-wgdot.xpi") ||
                nextOwned.Count != 1 ||
                !nextOwned.Contains("https://addons.mozilla.org/new-wgdot.xpi"))
                throw new Exception("Firefox managed extension policy merge self-test failed.");

            string firefoxTestRoot = Path.Combine(root, "firefox-profile-selftest");
            Directory.CreateDirectory(
                Path.Combine(firefoxTestRoot, "Profiles", "existing.default"));
            File.WriteAllText(
                Path.Combine(firefoxTestRoot, "profiles.ini"),
                "[General]\r\nStartWithLastProfile=1\r\nVersion=2\r\n\r\n" +
                "[Profile0]\r\nName=Existing\r\nIsRelative=1\r\n" +
                "Path=Profiles/existing.default\r\nDefault=1\r\n\r\n" +
                "[InstallABC]\r\nDefault=Profiles/existing.default\r\nLocked=1\r\n",
                new UTF8Encoding(false));
            File.WriteAllText(
                Path.Combine(firefoxTestRoot, "installs.ini"),
                "[ABC]\r\nDefault=Profiles/existing.default\r\nLocked=1\r\n",
                new UTF8Encoding(false));

            string beforeDefault = GetFirefoxDefaultProfilePath(firefoxTestRoot);
            if (!String.Equals(
                beforeDefault,
                "Profiles/existing.default",
                StringComparison.OrdinalIgnoreCase))
                throw new Exception("Firefox default-profile discovery self-test failed.");

            string wgdotProfile = EnsureWgdotFirefoxProfile(firefoxTestRoot);
            if (!Directory.Exists(Path.Combine(
                firefoxTestRoot,
                wgdotProfile.Replace('/', Path.DirectorySeparatorChar))))
                throw new Exception("WGDot Firefox profile creation self-test failed.");

            if (!File.Exists(
                Path.Combine(firefoxTestRoot, "profiles.ini") + ".wgdot.backup"))
                throw new Exception("Firefox profile metadata backup self-test failed.");

            SetFirefoxDefaultProfile(
                firefoxTestRoot,
                wgdotProfile,
                beforeDefault);
            if (!String.Equals(
                GetFirefoxDefaultProfilePath(firefoxTestRoot),
                wgdotProfile,
                StringComparison.OrdinalIgnoreCase))
                throw new Exception("Firefox default-profile set self-test failed.");

            RestoreFirefoxDefaultProfile(
                firefoxTestRoot,
                beforeDefault,
                wgdotProfile);
            if (!String.Equals(
                GetFirefoxDefaultProfilePath(firefoxTestRoot),
                beforeDefault,
                StringComparison.OrdinalIgnoreCase))
                throw new Exception("Firefox default-profile rollback self-test failed.");

            Console.WriteLine("WGDot native maintenance self-test passed.");
            return 0;
        }
        finally
        {
            SafeDeleteDirectory(root);
            SafeDeleteDirectory(InstallRoot);
        }
    }

    static bool ResolveGitHubReleasePackageAsset(
        Dictionary<string, object> package,
        out string assetName,
        out string assetUrl)
    {
        string repo = GetString(package, "fallbackGitHubRepo");
        string assetPattern = GetString(package, "fallbackAssetRegex");
        string name = GetString(package, "name");

        assetName = "";
        assetUrl = "";

        if (!Regex.IsMatch(repo ?? "", "^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$"))
            throw new Exception("Invalid fallback GitHub repository for " + name + ".");
        if (String.IsNullOrWhiteSpace(assetPattern))
            throw new Exception("Missing fallback GitHub asset pattern for " + name + ".");

        Regex assetRegex;
        try
        {
            assetRegex = new Regex(assetPattern, RegexOptions.IgnoreCase);
        }
        catch (ArgumentException ex)
        {
            throw new Exception("Invalid fallback asset regex for " + name + ": " + ex.Message);
        }

        var release = GetJsonUrl("https://api.github.com/repos/" + repo + "/releases/latest");
        foreach (object rawAsset in GetList(release, "assets"))
        {
            var asset = AsDictionary(rawAsset);
            string candidate = GetString(asset, "name");
            if (!assetRegex.IsMatch(candidate ?? ""))
                continue;

            string candidateUrl = GetString(asset, "browser_download_url");
            if (String.IsNullOrWhiteSpace(candidateUrl) ||
                !candidateUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                continue;

            assetName = candidate;
            assetUrl = candidateUrl;
            return true;
        }

        return false;
    }

    static bool IsWindowsExecutableFile(string path)
    {
        if (String.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return false;

        try
        {
            using (FileStream stream = File.OpenRead(path))
            {
                if (stream.Length < 2) return false;
                return stream.ReadByte() == 0x4D && stream.ReadByte() == 0x5A;
            }
        }
        catch
        {
            return false;
        }
    }

    static string DownloadOfficialGitHubPackageAsset(
        Dictionary<string, object> package,
        out string assetName)
    {
        string name = GetString(package, "name");
        string assetUrl;

        if (!ResolveGitHubReleasePackageAsset(package, out assetName, out assetUrl))
            throw new Exception("No matching upstream release asset found for " + name + ".");

        string packageCache = Path.Combine(CacheRoot, "package-fallback");
        Directory.CreateDirectory(packageCache);
        string path = Path.Combine(packageCache, assetName);
        SafeDeleteFile(path);

        using (var client = new WebClient())
        {
            client.Headers[HttpRequestHeader.UserAgent] = "wgdot";
            client.DownloadFile(assetUrl, path);
        }

        if (!File.Exists(path) || new FileInfo(path).Length == 0)
            throw new Exception("Downloaded upstream release asset is empty or missing for " + name + ".");

        if (assetName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
            !IsWindowsExecutableFile(path))
        {
            SafeDeleteFile(path);
            throw new Exception("Downloaded upstream release asset is not a valid Windows executable for " + name + ".");
        }

        return path;
    }

    static string GetPackageProgramDirectory(Dictionary<string, object> package)
    {
        string leaf = GetString(package, "installDirectory");
        if (String.IsNullOrWhiteSpace(leaf) ||
            !String.Equals(Path.GetFileName(leaf), leaf, StringComparison.Ordinal) ||
            leaf == "." ||
            leaf == "..")
            throw new Exception("Invalid package install directory for " + GetString(package, "name") + ".");

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs",
            leaf);
    }

    static string GetPackageProgramFilePath(
        Dictionary<string, object> package,
        string fieldName)
    {
        string fileName = GetString(package, fieldName);
        if (String.IsNullOrWhiteSpace(fileName) ||
            !String.Equals(Path.GetFileName(fileName), fileName, StringComparison.Ordinal))
            throw new Exception("Invalid " + fieldName + " for " + GetString(package, "name") + ".");

        return Path.Combine(GetPackageProgramDirectory(package), fileName);
    }

    static bool IsInstalledService(string serviceName)
    {
        if (String.IsNullOrWhiteSpace(serviceName)) return false;

        try
        {
            using (RegistryKey key = Registry.LocalMachine.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Services\" + serviceName,
                false))
            {
                return key != null;
            }
        }
        catch
        {
            return false;
        }
    }

    static bool IsOfficialGitHubPortablePackageInstalled(Dictionary<string, object> package)
    {
        return File.Exists(GetPackageProgramFilePath(package, "installedFile"));
    }

    static string GetUserFontFilePath(Dictionary<string, object> package)
    {
        string fileName = GetString(package, "fontFile");
        if (String.IsNullOrWhiteSpace(fileName) ||
            !String.Equals(Path.GetFileName(fileName), fileName, StringComparison.Ordinal) ||
            !fileName.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase))
            throw new Exception("Invalid fontFile for " + GetString(package, "name") + ".");

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Microsoft",
            "Windows",
            "Fonts",
            fileName);
    }

    static string GetUserFontRegistryValueName(Dictionary<string, object> package)
    {
        string family = GetString(package, "fontFamily");
        if (String.IsNullOrWhiteSpace(family) ||
            family.IndexOf('\0') >= 0 ||
            family.IndexOf('\\') >= 0 ||
            family.IndexOf('/') >= 0)
            throw new Exception("Invalid fontFamily for " + GetString(package, "name") + ".");

        return family + " (TrueType)";
    }

    static bool IsOfficialGitHubFontArchivePackageInstalled(Dictionary<string, object> package)
    {
        string path = GetUserFontFilePath(package);
        if (!File.Exists(path))
            return false;

        using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
            @"Software\Microsoft\Windows NT\CurrentVersion\Fonts",
            false))
        {
            if (key == null) return false;
            string value = Convert.ToString(
                key.GetValue(
                    GetUserFontRegistryValueName(package),
                    null,
                    RegistryValueOptions.DoNotExpandEnvironmentNames));
            return String.Equals(value, path, StringComparison.OrdinalIgnoreCase);
        }
    }

    static bool IsOfficialGitHubArchiveDriverPackageInstalled(Dictionary<string, object> package)
    {
        string serviceName = GetString(package, "installedService");
        string driverFileName = GetString(package, "driverFileName");
        bool servicePresent = IsInstalledService(serviceName);
        bool appPresent = File.Exists(GetPackageProgramFilePath(package, "installedFile"));

        bool driverPresent = true;
        if (!String.IsNullOrWhiteSpace(driverFileName))
        {
            if (!String.Equals(Path.GetFileName(driverFileName), driverFileName, StringComparison.Ordinal))
                throw new Exception("Invalid driverFileName for " + GetString(package, "name") + ".");

            driverPresent = File.Exists(Path.Combine(
                Environment.SystemDirectory,
                "drivers",
                driverFileName));
        }

        return servicePresent && appPresent && driverPresent;
    }

    static void ExtractZipToDirectorySafe(string archivePath, string destination)
    {
        Directory.CreateDirectory(destination);
        string root = Path.GetFullPath(destination);
        if (!root.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
            root += Path.DirectorySeparatorChar;

        using (ZipArchive archive = ZipFile.OpenRead(archivePath))
        {
            foreach (ZipArchiveEntry entry in archive.Entries)
            {
                string relative = (entry.FullName ?? "").Replace('/', Path.DirectorySeparatorChar);
                if (String.IsNullOrWhiteSpace(relative)) continue;
                if (Path.IsPathRooted(relative) || relative.IndexOf(':') >= 0)
                    throw new Exception("Unsafe path in upstream package archive.");

                string target = Path.GetFullPath(Path.Combine(destination, relative));
                if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                    throw new Exception("Unsafe path in upstream package archive.");

                if (String.IsNullOrEmpty(entry.Name))
                {
                    Directory.CreateDirectory(target);
                    continue;
                }

                string parent = Path.GetDirectoryName(target);
                if (!String.IsNullOrWhiteSpace(parent))
                    Directory.CreateDirectory(parent);
                entry.ExtractToFile(target, true);
            }
        }
    }

    static string FindPackageArchiveFile(string root, string fileName)
    {
        if (String.IsNullOrWhiteSpace(fileName) ||
            !String.Equals(Path.GetFileName(fileName), fileName, StringComparison.Ordinal))
            throw new Exception("Invalid package archive file name.");

        string[] matches = Directory.GetFiles(root, fileName, SearchOption.AllDirectories);
        if (matches.Length == 0)
            throw new Exception("Required file '" + fileName + "' was not found in the upstream package archive.");

        return matches
            .OrderBy(path => path.Length)
            .ThenBy(path => path, StringComparer.OrdinalIgnoreCase)
            .First();
    }

    static bool InstallGitHubPortablePackage(Dictionary<string, object> package)
    {
        string name = GetString(package, "name");
        string assetName;
        string downloaded = DownloadOfficialGitHubPackageAsset(package, out assetName);
        string target = GetPackageProgramFilePath(package, "installedFile");

        Directory.CreateDirectory(Path.GetDirectoryName(target));
        File.Copy(downloaded, target, true);

        if (!File.Exists(target) || !IsWindowsExecutableFile(target))
            throw new Exception(name + " portable executable was not installed correctly.");

        Console.WriteLine("Installed " + name + ": " + target);

        if (GetBool(package, "launchAfterInstall"))
        {
            var psi = new ProcessStartInfo();
            psi.FileName = target;
            psi.UseShellExecute = true;
            Process.Start(psi);
            Console.WriteLine("Started " + name + ".");
        }

        return true;
    }

    static bool InstallGitHubFontArchivePackage(Dictionary<string, object> package)
    {
        string name = GetString(package, "name");
        string target = GetUserFontFilePath(package);
        bool reuseExistingFontFile =
            File.Exists(target) &&
            new FileInfo(target).Length > 0;

        if (!reuseExistingFontFile)
        {
            string assetName;
            string archivePath = DownloadOfficialGitHubPackageAsset(package, out assetName);
            if (!assetName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                throw new Exception(name + " font source must be a ZIP release asset.");

            string staging = Path.Combine(
                CacheRoot,
                "font-extract",
                Guid.NewGuid().ToString("N"));

            try
            {
                ExtractZipToDirectorySafe(archivePath, staging);
                string fontFile = GetString(package, "fontFile");
                string stagedFont = FindPackageArchiveFile(staging, fontFile);

                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.Copy(stagedFont, target, true);
                if (!File.Exists(target) || new FileInfo(target).Length == 0)
                    throw new Exception(name + " font file was not installed correctly.");
            }
            finally
            {
                SafeDeleteDirectory(staging);
            }
        }

        const string fontsKeyPath = @"Software\Microsoft\Windows NT\CurrentVersion\Fonts";
        using (RegistryKey key = Registry.CurrentUser.CreateSubKey(fontsKeyPath))
        {
            if (key == null)
                throw new Exception("Could not open the current-user Windows Fonts registry key.");

            key.SetValue(
                GetUserFontRegistryValueName(package),
                target,
                RegistryValueKind.String);

            // Older WGDot builds registered this Nerd Font using the
            // upstream long family label instead of the TTF's embedded
            // Windows family name. Remove only that exact WGDot-owned
            // alias when migrating the Noto bar font.
            if (String.Equals(
                    GetString(package, "id"),
                    "NerdFonts.Noto",
                    StringComparison.OrdinalIgnoreCase))
            {
                const string legacyValueName =
                    "NotoSansM Nerd Font Mono (TrueType)";
                string legacyValue = Convert.ToString(
                    key.GetValue(
                        legacyValueName,
                        null,
                        RegistryValueOptions.DoNotExpandEnvironmentNames));
                if (String.Equals(
                        legacyValue,
                        target,
                        StringComparison.OrdinalIgnoreCase))
                {
                    key.DeleteValue(legacyValueName, false);
                }
            }
        }

        if (AddFontResourceEx(target, 0, IntPtr.Zero) == 0)
            throw new Exception("Windows did not load the installed font resource.");

        PostMessage(new IntPtr(0xFFFF), WmFontChange, IntPtr.Zero, IntPtr.Zero);
        Console.WriteLine(
            (reuseExistingFontFile ? "Registered existing " : "Installed ") +
            name + ": " + target);
        return true;
    }

    static bool UninstallGitHubFontArchivePackage(Dictionary<string, object> package)
    {
        string target = GetUserFontFilePath(package);
        string valueName = GetUserFontRegistryValueName(package);
        const string fontsKeyPath = @"Software\Microsoft\Windows NT\CurrentVersion\Fonts";

        try { RemoveFontResourceEx(target, 0, IntPtr.Zero); } catch { }

        using (RegistryKey key = Registry.CurrentUser.OpenSubKey(fontsKeyPath, true))
        {
            if (key != null)
            {
                string current = Convert.ToString(
                    key.GetValue(
                        valueName,
                        null,
                        RegistryValueOptions.DoNotExpandEnvironmentNames));
                if (String.Equals(current, target, StringComparison.OrdinalIgnoreCase))
                    key.DeleteValue(valueName, false);
            }
        }

        SafeDeleteFile(target);
        PostMessage(new IntPtr(0xFFFF), WmFontChange, IntPtr.Zero, IntPtr.Zero);
        Console.WriteLine("Uninstalled WGDot-owned font: " + GetString(package, "name"));
        return true;
    }

    static bool InstallGitHubArchiveDriverPackage(Dictionary<string, object> package)
    {
        string name = GetString(package, "name");
        string assetName;
        string archivePath = DownloadOfficialGitHubPackageAsset(package, out assetName);
        if (!assetName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            throw new Exception(name + " archive-driver source must be a ZIP release asset.");

        string staging = Path.Combine(
            CacheRoot,
            "package-extract",
            Guid.NewGuid().ToString("N"));

        try
        {
            ExtractZipToDirectorySafe(archivePath, staging);

            string installerName = GetString(package, "archiveInstaller");
            string stagedInstaller = FindPackageArchiveFile(staging, installerName);
            string stagedRoot = Path.GetDirectoryName(stagedInstaller);
            if (String.IsNullOrWhiteSpace(stagedRoot))
                throw new Exception("Could not determine extracted package root for " + name + ".");

            string installedFileName = GetString(package, "installedFile");
            if (String.IsNullOrWhiteSpace(installedFileName) ||
                !String.Equals(Path.GetFileName(installedFileName), installedFileName, StringComparison.Ordinal) ||
                !File.Exists(Path.Combine(stagedRoot, installedFileName)))
                throw new Exception("Required application file '" + installedFileName + "' was not found beside the driver installer.");

            string targetRoot = GetPackageProgramDirectory(package);
            CopyDirectory(stagedRoot, targetRoot);

            string installer = Path.Combine(targetRoot, installerName);
            if (!File.Exists(installer) || !IsWindowsExecutableFile(installer))
                throw new Exception(name + " installer was not extracted correctly.");

            Console.WriteLine("Launching official upstream driver installer: " + installerName);
            ProcResult result = RunInteractiveInDirectory(installer, "", targetRoot);
            if (result.ExitCode != 0)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine(name + " installer failed with exit " + result.ExitCode.ToString(CultureInfo.InvariantCulture) + ".");
                Console.ResetColor();
                return false;
            }

            if (!IsOfficialGitHubArchiveDriverPackageInstalled(package))
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine(name + " installer closed without a complete driver installation.");
                Console.ResetColor();
                return false;
            }

            return true;
        }
        finally
        {
            SafeDeleteDirectory(staging);
        }
    }

    static bool InstallGitHubReleasePackage(Dictionary<string, object> package)
    {
        string name = GetString(package, "name");
        string assetName;
        string installer;

        try
        {
            installer = DownloadOfficialGitHubPackageAsset(package, out assetName);
        }
        catch (Exception ex)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine(ex.Message);
            Console.ResetColor();
            return false;
        }

        Console.WriteLine("Launching official upstream installer: " + assetName);
        ProcResult result = RunInteractive(installer, "");
        if (result.ExitCode != 0)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine(name + " installer failed with exit " + result.ExitCode.ToString(CultureInfo.InvariantCulture) + ".");
            Console.ResetColor();
            return false;
        }

        return true;
    }

    static void RunPackagePostInstall(Dictionary<string, object> package)
    {
        string action = GetString(package, "postInstallAction");
        if (String.IsNullOrWhiteSpace(action)) return;

        if (String.Equals(action, "rawaccel-restart-notice", StringComparison.OrdinalIgnoreCase))
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("Raw Accel driver installed. Restart Windows before using Raw Accel.");
            Console.ResetColor();
            Console.WriteLine("Raw Accel GUI: " + GetPackageProgramFilePath(package, "installedFile"));
            return;
        }

        if (String.Equals(action, "launch-open-shell", StringComparison.OrdinalIgnoreCase))
        {
            string[] candidates =
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Open-Shell", "StartMenu.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Open-Shell", "StartMenu.exe")
            };

            string exe = candidates.FirstOrDefault(File.Exists);
            if (String.IsNullOrWhiteSpace(exe))
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine("Open-Shell installed, but StartMenu.exe was not found to launch it automatically.");
                Console.ResetColor();
                return;
            }

            var psi = new ProcessStartInfo();
            psi.FileName = exe;
            psi.UseShellExecute = true;
            Process.Start(psi);
            Console.WriteLine("Open-Shell started.");
            return;
        }

        throw new Exception("Unknown package post-install action '" + action + "'.");
    }

    static Dictionary<string, object> FindPackageById(
        Dictionary<string, object> manifest,
        string packageId)
    {
        foreach (object rawPackage in GetList(manifest, "packages"))
        {
            var package = AsDictionary(rawPackage);
            if (String.Equals(
                    GetString(package, "id"),
                    packageId,
                    StringComparison.OrdinalIgnoreCase))
                return package;
        }
        return null;
    }

    static string NormalizeSoftwarePlanPath(string planPath)
    {
        if (String.IsNullOrWhiteSpace(planPath))
            throw new Exception("Missing WGDot elevated software plan path.");

        string full = Path.GetFullPath(planPath);
        string root = Path.GetFullPath(StateRoot);
        string rootPrefix =
            root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
            Path.DirectorySeparatorChar;
        string fileName = Path.GetFileName(full);

        if (!full.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase) ||
            !fileName.StartsWith("software-elevated-", StringComparison.OrdinalIgnoreCase) ||
            !fileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            throw new Exception("Elevated software plans must stay inside the WGDot state directory.");

        return full;
    }

    static int SoftwareElevatedFromArgs(string[] args)
    {
        if (!IsAdministrator())
            throw new Exception("The WGDot software worker requires administrator rights.");

        string planPath = GetOption(args, "--plan");
        string planSha256 = GetOption(args, "--plan-sha256");
        return RunSoftwareElevatedPlan(planPath, planSha256);
    }

    static bool CloseProcessByNameGracefully(string processName, int timeoutMs)
    {
        bool found = false;
        foreach (Process process in Process.GetProcessesByName(processName))
        {
            found = true;
            try
            {
                process.CloseMainWindow();
            }
            catch
            {
            }
            finally
            {
                process.Dispose();
            }
        }

        if (!found) return true;
        return WaitForProcessState(processName, false, timeoutMs);
    }

    static bool PrepareWingetPackageMutation(
        Dictionary<string, object> package,
        out bool restartAfterMutation,
        out string error)
    {
        restartAfterMutation = false;
        error = "";

        var graceful = GetStringList(package, "wingetCloseProcesses")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var force = GetStringList(package, "wingetForceStopProcesses")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (string processName in graceful.Concat(force))
        {
            if (!Regex.IsMatch(processName ?? "", "^[A-Za-z0-9_.-]+$"))
            {
                error = "Invalid WinGet blocking process name in manifest: " + processName;
                return false;
            }
        }

        bool wasRunning = graceful.Concat(force)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Any(ProcessIsRunning);

        foreach (string processName in graceful)
        {
            if (!ProcessIsRunning(processName)) continue;

            Console.WriteLine("Closing " + processName + " before WinGet package maintenance...");
            if (!CloseProcessByNameGracefully(processName, 10000))
            {
                error =
                    processName +
                    " is still running. Close it and retry the software operation.";
                return false;
            }
        }

        foreach (string processName in force)
        {
            if (!ProcessIsRunning(processName)) continue;

            Console.WriteLine("Stopping " + processName + " before WinGet package maintenance...");
            StopProcessesByName(processName);
            if (!WaitForProcessState(processName, false, 5000))
            {
                error =
                    processName +
                    " could not be stopped before WinGet package maintenance.";
                return false;
            }
        }

        restartAfterMutation =
            wasRunning &&
            GetBool(package, "wingetRestartAfterMutation");
        return true;
    }

    static bool IsObsStudioPackage(Dictionary<string, object> package)
    {
        return String.Equals(
            GetString(package, "id"),
            "OBSProject.OBSStudio",
            StringComparison.OrdinalIgnoreCase);
    }

    static List<string> ObsGraphicsHookFiles()
    {
        string hookRoot = ObsHookDirectory();
        var files = new List<string>();
        if (!Directory.Exists(hookRoot))
            return files;

        foreach (string path in Directory.EnumerateFiles(
            hookRoot,
            "*.dll",
            SearchOption.AllDirectories))
        {
            string leaf = Path.GetFileName(path);
            if (!String.Equals(
                    leaf,
                    "graphics-hook64.dll",
                    StringComparison.OrdinalIgnoreCase) &&
                !String.Equals(
                    leaf,
                    "graphics-hook32.dll",
                    StringComparison.OrdinalIgnoreCase))
                continue;

            files.Add(Path.GetFullPath(path));
        }

        return files
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    static Exception RestartManagerFailure(string operation, int error)
    {
        return new System.ComponentModel.Win32Exception(
            error,
            "Windows Restart Manager " + operation + " failed.");
    }

    static List<RM_PROCESS_INFO> FindObsGraphicsHookLockers()
    {
        List<string> files = ObsGraphicsHookFiles();
        if (files.Count == 0)
            return new List<RM_PROCESS_INFO>();

        uint sessionHandle;
        var sessionKey = new StringBuilder(RestartManagerSessionKeyLength + 1);
        int result = RmStartSession(out sessionHandle, 0, sessionKey);
        if (result != 0)
            throw RestartManagerFailure("session start", result);

        try
        {
            result = RmRegisterResources(
                sessionHandle,
                (uint)files.Count,
                files.ToArray(),
                0,
                null,
                0,
                null);
            if (result != 0)
                throw RestartManagerFailure("resource registration", result);

            for (int attempt = 0; attempt < 4; attempt++)
            {
                uint needed = 0;
                uint count = 0;
                uint rebootReasons = 0;
                result = RmGetList(
                    sessionHandle,
                    out needed,
                    ref count,
                    null,
                    ref rebootReasons);

                if (result == 0)
                    return new List<RM_PROCESS_INFO>();
                if (result != ErrorMoreData)
                    throw RestartManagerFailure("lock-holder query", result);
                if (needed == 0)
                    return new List<RM_PROCESS_INFO>();

                var affected = new RM_PROCESS_INFO[checked((int)needed)];
                count = needed;
                result = RmGetList(
                    sessionHandle,
                    out needed,
                    ref count,
                    affected,
                    ref rebootReasons);

                if (result == ErrorMoreData)
                    continue;
                if (result != 0)
                    throw RestartManagerFailure("lock-holder query", result);

                var unique = new Dictionary<int, RM_PROCESS_INFO>();
                int returned = Math.Min(affected.Length, checked((int)count));
                for (int i = 0; i < returned; i++)
                {
                    int pid = affected[i].Process.dwProcessId;
                    if (pid > 0 && !unique.ContainsKey(pid))
                        unique[pid] = affected[i];
                }

                return unique.Values
                    .OrderBy(info => info.Process.dwProcessId)
                    .ToList();
            }

            throw new Exception(
                "Windows Restart Manager lock-holder list changed repeatedly; retry the OBS operation.");
        }
        finally
        {
            RmEndSession(sessionHandle);
        }
    }

    static string FormatObsGraphicsHookLocker(RM_PROCESS_INFO info)
    {
        string name = info.strAppName;
        if (String.IsNullOrWhiteSpace(name))
            name = info.strServiceShortName;
        if (String.IsNullOrWhiteSpace(name))
            name = "Process";

        return name + " (PID " +
            info.Process.dwProcessId.ToString(CultureInfo.InvariantCulture) + ")";
    }

    static List<string> ObsGraphicsHookLockerLabels()
    {
        return FindObsGraphicsHookLockers()
            .Select(FormatObsGraphicsHookLocker)
            .ToList();
    }

    static List<ObsVulkanLayerSnapshot> DisableObsVulkanImplicitLayers()
    {
        var snapshots = new List<ObsVulkanLayerSnapshot>();
        RegistryHive[] hives = { RegistryHive.LocalMachine, RegistryHive.CurrentUser };
        RegistryView[] views = { RegistryView.Registry64, RegistryView.Registry32 };
        const string keyPath = @"SOFTWARE\Khronos\Vulkan\ImplicitLayers";

        foreach (RegistryHive hive in hives)
        {
            foreach (RegistryView view in views)
            {
                try
                {
                    using (RegistryKey root = RegistryKey.OpenBaseKey(hive, view))
                    using (RegistryKey key = root.OpenSubKey(keyPath, true))
                    {
                        if (key == null) continue;

                        foreach (string valueName in key.GetValueNames())
                        {
                            string leaf = Path.GetFileName(valueName ?? "");
                            if (!String.Equals(
                                    leaf,
                                    "obs-vulkan64.json",
                                    StringComparison.OrdinalIgnoreCase) &&
                                !String.Equals(
                                    leaf,
                                    "obs-vulkan32.json",
                                    StringComparison.OrdinalIgnoreCase))
                                continue;

                            object raw = key.GetValue(
                                valueName,
                                null,
                                RegistryValueOptions.DoNotExpandEnvironmentNames);
                            if (raw == null) continue;

                            int oldValue;
                            try
                            {
                                oldValue = Convert.ToInt32(
                                    raw,
                                    CultureInfo.InvariantCulture);
                            }
                            catch
                            {
                                continue;
                            }

                            snapshots.Add(new ObsVulkanLayerSnapshot
                            {
                                Hive = hive,
                                View = view,
                                ValueName = valueName,
                                Value = oldValue
                            });

                            key.SetValue(
                                valueName,
                                1,
                                RegistryValueKind.DWord);
                        }
                    }
                }
                catch (UnauthorizedAccessException)
                {
                    throw new Exception(
                        "WGDot could not temporarily disable the OBS Vulkan capture layer.");
                }
            }
        }

        return snapshots;
    }

    static void RestoreObsVulkanImplicitLayers(
        IEnumerable<ObsVulkanLayerSnapshot> snapshots)
    {
        if (snapshots == null) return;
        const string keyPath = @"SOFTWARE\Khronos\Vulkan\ImplicitLayers";

        foreach (ObsVulkanLayerSnapshot snapshot in snapshots)
        {
            try
            {
                using (RegistryKey root = RegistryKey.OpenBaseKey(
                    snapshot.Hive,
                    snapshot.View))
                using (RegistryKey key = root.OpenSubKey(keyPath, true))
                {
                    if (key == null) continue;
                    key.SetValue(
                        snapshot.ValueName,
                        snapshot.Value,
                        RegistryValueKind.DWord);
                }
            }
            catch
            {
            }
        }
    }

    static string ObsHookDirectory()
    {
        if (!String.IsNullOrWhiteSpace(TestRootOverride))
            return Path.Combine(TestRootOverride, "obs-studio-hook");

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "obs-studio-hook");
    }

    static void RemoveObsVulkanImplicitLayerRegistrations()
    {
        RegistryHive[] hives = { RegistryHive.LocalMachine, RegistryHive.CurrentUser };
        RegistryView[] views = { RegistryView.Registry64, RegistryView.Registry32 };
        const string keyPath = @"SOFTWARE\Khronos\Vulkan\ImplicitLayers";

        foreach (RegistryHive hive in hives)
        {
            foreach (RegistryView view in views)
            {
                try
                {
                    using (RegistryKey root = RegistryKey.OpenBaseKey(hive, view))
                    using (RegistryKey key = root.OpenSubKey(keyPath, true))
                    {
                        if (key == null) continue;

                        foreach (string valueName in key.GetValueNames())
                        {
                            string normalized = (valueName ?? "").Replace('/', '\\');
                            if (normalized.IndexOf(
                                    "\\obs-studio-hook\\",
                                    StringComparison.OrdinalIgnoreCase) < 0)
                                continue;

                            string leaf = Path.GetFileName(normalized);
                            if (!String.Equals(
                                    leaf,
                                    "obs-vulkan64.json",
                                    StringComparison.OrdinalIgnoreCase) &&
                                !String.Equals(
                                    leaf,
                                    "obs-vulkan32.json",
                                    StringComparison.OrdinalIgnoreCase))
                                continue;

                            key.DeleteValue(valueName, false);
                        }
                    }
                }
                catch
                {
                }
            }
        }
    }

    static void CleanupOrphanedObsHookStateForInstall()
    {
        string hookRoot = ObsHookDirectory();
        if (!Directory.Exists(hookRoot))
            return;

        Console.WriteLine(
            "Found stale OBS global capture-hook state from the previous installation.");
        Console.WriteLine(
            "Cleaning " + hookRoot + " before reinstalling OBS...");

        string previousDisable = Environment.GetEnvironmentVariable(
            "DISABLE_VULKAN_OBS_CAPTURE");

        try
        {
            Environment.SetEnvironmentVariable(
                "DISABLE_VULKAN_OBS_CAPTURE",
                "1");
            RemoveObsVulkanImplicitLayerRegistrations();

            Exception last = null;
            for (int i = 0; i < 20; i++)
            {
                try
                {
                    if (Directory.Exists(hookRoot))
                        Directory.Delete(hookRoot, true);

                    if (!Directory.Exists(hookRoot))
                    {
                        Console.WriteLine("Removed stale OBS global capture-hook state.");
                        return;
                    }
                }
                catch (IOException ex)
                {
                    last = ex;
                }
                catch (UnauthorizedAccessException ex)
                {
                    last = ex;
                }

                System.Threading.Thread.Sleep(250);
            }

            if (Directory.Exists(hookRoot))
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine(
                    "Stale OBS hook state is still locked. WGDot will not scan or close unrelated applications.");
                try
                {
                    List<string> lockers = ObsGraphicsHookLockerLabels();
                    if (lockers.Count > 0)
                        Console.WriteLine(
                            "Windows Restart Manager reports the exact OBS hook-file holder(s): " +
                            String.Join(", ", lockers.ToArray()) + ".");
                }
                catch (Exception ex)
                {
                    Console.WriteLine(
                        "Targeted OBS hook-file lock lookup failed: " + ex.Message);
                }
                Console.WriteLine(
                    "The official OBS installer will handle any remaining lock interactively.");
                if (last != null)
                    Console.WriteLine(last.Message);
                Console.ResetColor();
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable(
                "DISABLE_VULKAN_OBS_CAPTURE",
                previousDisable);
        }
    }

    static string MakeWingetInteractiveArguments(string arguments)
    {
        string value = Regex.Replace(
            arguments ?? "",
            @"(?:^|\s)--disable-interactivity(?=\s|$)",
            " ",
            RegexOptions.IgnoreCase);
        value = Regex.Replace(value, @"\s+", " ").Trim();

        if (value.IndexOf("--interactive", StringComparison.OrdinalIgnoreCase) < 0)
            value += " --interactive";

        return value;
    }

    static bool StopAsusFrameworkForObsInstall()
    {
        if (!ProcessIsRunning("asus_framework"))
            return false;

        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine(
            "OBS reports that ASUS NodeJS Web Framework is using its hook files.");
        Console.WriteLine(
            "Stopping ASUS NodeJS Web Framework temporarily for the OBS install...");
        Console.ResetColor();

        ProcResult stop = Run(
            "taskkill.exe",
            "/IM asus_framework.exe /T /F",
            null);

        if (stop.ExitCode != 0 &&
            ProcessIsRunning("asus_framework"))
            throw new Exception(
                "ASUS NodeJS Web Framework could not be stopped: " +
                LastUsefulLine(stop.StdErr + "\n" + stop.StdOut));

        if (!WaitForProcessState("asus_framework", false, 5000))
            throw new Exception(
                "ASUS NodeJS Web Framework is still running after WGDot tried to stop it.");

        Console.WriteLine("ASUS NodeJS Web Framework stopped.");
        return true;
    }

    static void RestartAsusFrameworkAfterObsInstall(bool restartNeeded)
    {
        if (!restartNeeded)
            return;

        const string taskName = @"\ASUS\Framework Service";
        Console.WriteLine("Restarting ASUS NodeJS Web Framework...");

        ProcResult query = Run(
            "schtasks.exe",
            "/Query /TN " + Q(taskName),
            null);
        if (query.ExitCode != 0)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine(
                "ASUS Framework Service startup task was not found; Windows/Armoury Crate can start it again normally.");
            Console.ResetColor();
            return;
        }

        ProcResult start = Run(
            "schtasks.exe",
            "/Run /TN " + Q(taskName),
            null);
        if (start.ExitCode != 0)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine(
                "OBS maintenance finished, but ASUS Framework Service could not be restarted automatically.");
            Console.ResetColor();
            return;
        }

        if (WaitForProcessState("asus_framework", true, 10000))
            Console.WriteLine("ASUS NodeJS Web Framework restarted.");
        else
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine(
                "ASUS Framework Service task was started, but asus_framework.exe has not appeared yet.");
            Console.ResetColor();
        }
    }

    static ProcResult RunWingetMutationWithObsHookRecovery(
        Dictionary<string, object> package,
        string winget,
        string arguments,
        int timeoutMs)
    {
        bool obsRecovery =
            GetBool(package, "wingetObsHookRecovery") &&
            IsObsStudioPackage(package);
        bool restartAsusFramework = false;

        try
        {
            if (obsRecovery)
            {
                restartAsusFramework = StopAsusFrameworkForObsInstall();
                CleanupOrphanedObsHookStateForInstall();
            }

            return RunWingetMutationWithObsHookRecoveryCore(
                package,
                winget,
                arguments,
                timeoutMs);
        }
        finally
        {
            RestartAsusFrameworkAfterObsInstall(restartAsusFramework);
        }
    }

    static ProcResult RunWingetMutationWithObsHookRecoveryCore(
        Dictionary<string, object> package,
        string winget,
        string arguments,
        int timeoutMs)
    {
        ProcResult first = RunInteractiveWithTimeout(
            winget,
            arguments,
            timeoutMs);

        if (first.TimedOut ||
            first.ExitCode != -1978334959 ||
            !GetBool(package, "wingetObsHookRecovery") ||
            !IsObsStudioPackage(package))
            return first;

        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine(
            "OBS install is blocked by another application using OBS graphics-hook files.");
        Console.WriteLine(
            "WGDot will query only the exact OBS hook files and will not scan or close unrelated applications.");
        Console.ResetColor();

        List<ObsVulkanLayerSnapshot> snapshots = null;
        string previousDisable = Environment.GetEnvironmentVariable(
            "DISABLE_VULKAN_OBS_CAPTURE");

        try
        {
            Environment.SetEnvironmentVariable(
                "DISABLE_VULKAN_OBS_CAPTURE",
                "1");
            snapshots = DisableObsVulkanImplicitLayers();

            List<string> lockers = new List<string>();
            try
            {
                lockers = ObsGraphicsHookLockerLabels();
            }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine(
                    "Targeted OBS hook-file lock lookup failed: " + ex.Message);
                Console.ResetColor();
            }

            if (lockers.Count > 0)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine(
                    "Windows Restart Manager reports the exact OBS hook-file holder(s): " +
                    String.Join(", ", lockers.ToArray()) + ".");
                Console.WriteLine(
                    "WGDot will not close those applications automatically.");
                Console.WriteLine(
                    "Opening the official OBS installer interactively so you can close only the application it identifies.");
                Console.ResetColor();

                return RunInteractiveWithTimeout(
                    winget,
                    MakeWingetInteractiveArguments(arguments),
                    timeoutMs);
            }

            ProcResult retry = RunInteractiveWithTimeout(
                winget,
                arguments,
                timeoutMs);

            if (!retry.TimedOut && retry.ExitCode == -1978334959)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine();
                Console.WriteLine(
                    "OBS is still reporting a package-in-use lock after targeted recovery.");
                Console.WriteLine(
                    "Opening the official OBS installer interactively; WGDot will not inspect or terminate unrelated processes.");
                Console.ResetColor();

                return RunInteractiveWithTimeout(
                    winget,
                    MakeWingetInteractiveArguments(arguments),
                    timeoutMs);
            }

            return retry;
        }
        finally
        {
            RestoreObsVulkanImplicitLayers(snapshots);
            Environment.SetEnvironmentVariable(
                "DISABLE_VULKAN_OBS_CAPTURE",
                previousDisable);
        }
    }

    static int GetWingetInstallTimeoutMs(Dictionary<string, object> package)
    {
        int seconds = GetInt(package, "wingetInstallTimeoutSeconds");
        if (seconds <= 0) seconds = 900;
        seconds = Math.Max(30, Math.Min(seconds, 3600));
        return seconds * 1000;
    }

    static bool HasOfficialGitHubFallback(Dictionary<string, object> package)
    {
        return
            !String.IsNullOrWhiteSpace(GetString(package, "fallbackGitHubRepo")) &&
            !String.IsNullOrWhiteSpace(GetString(package, "fallbackAssetRegex"));
    }

    static int RunSoftwareElevatedPlan(string rawPlanPath, string expectedPlanSha256)
    {
        string planPath = NormalizeSoftwarePlanPath(rawPlanPath);
        string resultPath = planPath + ".result";
        var result = new Dictionary<string, object>();
        var installedIds = new List<string>();
        var alreadyIds = new List<string>();
        var unavailableIds = new List<string>();
        var failedIds = new List<string>();
        var upgradedIds = new List<string>();
        var reinstalledIds = new List<string>();
        var restartAfterMutationIds = new List<string>();
        var upgradeFailedIds = new List<string>();
        var adminTweakFailedIds = new List<string>();
        var failureDetails = new List<string>();
        string browserPolicyError = "";
        int failures = 0;

        try
        {
            Dictionary<string, object> plan = ReadVerifiedJson(planPath, expectedPlanSha256);

            SourceContext source = ResolveDefaultSource();
            Dictionary<string, object> manifest = source.Manifest;
            string expectedRevision = GetString(plan, "sourceRevision");
            if (!String.IsNullOrWhiteSpace(expectedRevision) &&
                !String.Equals(expectedRevision, source.Revision, StringComparison.OrdinalIgnoreCase))
                throw new Exception("WGDot software plan source changed before elevation. Re-run software reconciliation.");

            string winget = RequireWingetExe();

            foreach (string id in GetStringList(plan, "packageIds")
                .Distinct(StringComparer.OrdinalIgnoreCase))
            {
                Dictionary<string, object> package = FindPackageById(manifest, id);
                if (package == null)
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine("Package is no longer present in the active WGDot manifest; skipped: " + id);
                    Console.ResetColor();
                    failedIds.Add(id);
                    failureDetails.Add("Package missing from active WGDot manifest: " + id);
                    failures++;
                    continue;
                }

                Console.WriteLine();
                Console.WriteLine("Installing " + id + "...");

                if (IsOfficialGitHubPortablePackage(package) ||
                    IsOfficialGitHubFontArchivePackage(package))
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine("Refusing to install a user-level package inside the elevated worker: " + id);
                    Console.ResetColor();
                    failedIds.Add(id);
                    failureDetails.Add("User-level package was incorrectly sent to the elevated worker: " + id);
                    failures++;
                    continue;
                }

                if (IsOfficialGitHubArchiveDriverPackage(package))
                {
                    Console.WriteLine("Using approved official GitHub driver archive for " + id + ".");
                    if (InstallGitHubArchiveDriverPackage(package))
                        installedIds.Add(id);
                    else
                    {
                        failedIds.Add(id);
                        failureDetails.Add("Official GitHub driver archive install failed: " + id);
                        failures++;
                    }
                    continue;
                }

                if (IsOfficialGitHubPackage(package))
                {
                    Console.WriteLine("Using approved official GitHub source for " + id + ".");
                    if (InstallGitHubReleasePackage(package))
                        installedIds.Add(id);
                    else
                    {
                        failedIds.Add(id);
                        failureDetails.Add("Official GitHub install failed: " + id);
                        failures++;
                    }
                    continue;
                }

                ProcResult show = RunWithTimeout(
                    winget,
                    "show --id " + Q(id) + " --exact --source winget --accept-source-agreements --disable-interactivity",
                    null,
                    WingetPreflightTimeoutMs);
                if (show.TimedOut)
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine("WinGet validation timed out for " + id + "; skipped.");
                    Console.ResetColor();
                    failedIds.Add(id);
                    failureDetails.Add("WinGet validation timed out: " + id);
                    failures++;
                    continue;
                }
                if (show.ExitCode != 0)
                {
                    string fallbackRepo = GetString(package, "fallbackGitHubRepo");
                    string fallbackAssetRegex = GetString(package, "fallbackAssetRegex");
                    if (!String.IsNullOrWhiteSpace(fallbackRepo) &&
                        !String.IsNullOrWhiteSpace(fallbackAssetRegex))
                    {
                        Console.ForegroundColor = ConsoleColor.Yellow;
                        Console.WriteLine("Exact WinGet ID unavailable; using approved upstream GitHub fallback for " + id + ".");
                        Console.ResetColor();

                        if (InstallGitHubReleasePackage(package))
                            installedIds.Add(id);
                        else
                        {
                            failedIds.Add(id);
                            failureDetails.Add("Official GitHub fallback failed: " + id);
                            failures++;
                        }
                        continue;
                    }

                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine("Unavailable by exact WinGet ID; skipped: " + id);
                    Console.ResetColor();
                    unavailableIds.Add(id);
                    continue;
                }

                int installTimeoutMs = GetWingetInstallTimeoutMs(package);
                bool restartAfterInstall;
                string mutationError;
                if (!PrepareWingetPackageMutation(
                        package,
                        out restartAfterInstall,
                        out mutationError))
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine("Install blocked for " + id + ": " + mutationError);
                    Console.ResetColor();
                    failedIds.Add(id);
                    failureDetails.Add("WinGet install blocked: " + id + ": " + mutationError);
                    failures++;
                    continue;
                }

                ProcResult install = RunWingetMutationWithObsHookRecovery(
                    package,
                    winget,
                    "install --id " + Q(id) + " --exact --source winget --accept-source-agreements --accept-package-agreements --disable-interactivity",
                    installTimeoutMs);

                if (install.ExitCode == 0)
                {
                    installedIds.Add(id);
                    if (restartAfterInstall)
                        restartAfterMutationIds.Add(id);
                }
                else if (HasOfficialGitHubFallback(package))
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    if (install.TimedOut)
                        Console.WriteLine("WinGet install timed out for " + id + "; trying the approved official GitHub fallback.");
                    else
                        Console.WriteLine("WinGet install failed for " + id + "; trying the approved official GitHub fallback.");
                    Console.ResetColor();

                    if (InstallGitHubReleasePackage(package))
                        installedIds.Add(id);
                    else
                    {
                        failedIds.Add(id);
                        failureDetails.Add("WinGet failed/timed out and official GitHub fallback also failed: " + id);
                        failures++;
                    }
                }
                else
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    if (install.TimedOut)
                        Console.WriteLine("Install timed out: " + id + ".");
                    else
                        Console.WriteLine("Install failed: " + id + " (exit " + install.ExitCode.ToString(CultureInfo.InvariantCulture) + ")");
                    Console.ResetColor();
                    failedIds.Add(id);
                    failureDetails.Add(
                        install.TimedOut
                            ? "WinGet install timed out: " + id
                            : "WinGet install failed (" + install.ExitCode.ToString(CultureInfo.InvariantCulture) + "): " + id);
                    failures++;
                }
            }

            foreach (string id in GetStringList(plan, "upgradeIds")
                .Distinct(StringComparer.OrdinalIgnoreCase))
            {
                Dictionary<string, object> package = FindPackageById(manifest, id);
                if (package == null)
                {
                    upgradeFailedIds.Add(id);
                    failureDetails.Add("Upgrade package missing from active WGDot manifest: " + id);
                    failures++;
                    continue;
                }

                Console.WriteLine();
                Console.WriteLine("Upgrading " + id + "...");

                bool restartAfterUpgrade;
                string mutationError;
                if (!PrepareWingetPackageMutation(
                        package,
                        out restartAfterUpgrade,
                        out mutationError))
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine("Upgrade blocked for " + id + ": " + mutationError);
                    Console.ResetColor();
                    upgradeFailedIds.Add(id);
                    failureDetails.Add("WinGet upgrade blocked: " + id + ": " + mutationError);
                    failures++;
                    continue;
                }

                ProcResult upgrade = RunWingetMutationWithObsHookRecovery(
                    package,
                    winget,
                    "upgrade --id " + Q(id) + " --exact --source winget --accept-source-agreements --accept-package-agreements --disable-interactivity",
                    GetWingetInstallTimeoutMs(package));

                if (upgrade.ExitCode == 0)
                {
                    upgradedIds.Add(id);
                    if (restartAfterUpgrade)
                        restartAfterMutationIds.Add(id);
                    continue;
                }

                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine(
                    "Upgrade failed: " + id + " (exit " +
                    upgrade.ExitCode.ToString(CultureInfo.InvariantCulture) + ").");
                Console.WriteLine("WGDot will uninstall and reinstall the exact WinGet package.");
                Console.ResetColor();

                int recoveryTimeoutMs = GetWingetInstallTimeoutMs(package);
                ProcResult uninstall = RunInteractiveWithTimeout(
                    winget,
                    "uninstall --id " + Q(id) + " --exact --disable-interactivity",
                    recoveryTimeoutMs);

                if (!uninstall.TimedOut && uninstall.ExitCode == -1978335210)
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine(
                        "WinGet found multiple installed versions of " + id +
                        "; removing all versions before reinstall.");
                    Console.ResetColor();
                    uninstall = RunInteractiveWithTimeout(
                        winget,
                        "uninstall --id " + Q(id) + " --exact --all-versions --disable-interactivity",
                        recoveryTimeoutMs);
                }

                if (uninstall.TimedOut || uninstall.ExitCode != 0)
                {
                    upgradeFailedIds.Add(id);
                    failureDetails.Add(
                        uninstall.TimedOut
                            ? "WinGet upgrade failed (" + upgrade.ExitCode.ToString(CultureInfo.InvariantCulture) +
                              ") and recovery uninstall timed out: " + id
                            : "WinGet upgrade failed (" + upgrade.ExitCode.ToString(CultureInfo.InvariantCulture) +
                              ") and recovery uninstall failed (" +
                              uninstall.ExitCode.ToString(CultureInfo.InvariantCulture) + "): " + id);
                    failures++;
                    continue;
                }

                bool restartAfterReinstall;
                if (!PrepareWingetPackageMutation(
                        package,
                        out restartAfterReinstall,
                        out mutationError))
                {
                    upgradeFailedIds.Add(id);
                    failureDetails.Add(
                        "WinGet upgrade failed (" +
                        upgrade.ExitCode.ToString(CultureInfo.InvariantCulture) +
                        "); package was uninstalled, but reinstall was blocked: " +
                        id + ": " + mutationError);
                    failures++;
                    continue;
                }

                Console.WriteLine("Reinstalling " + id + "...");
                ProcResult reinstall = RunWingetMutationWithObsHookRecovery(
                    package,
                    winget,
                    "install --id " + Q(id) + " --exact --source winget --accept-source-agreements --accept-package-agreements --disable-interactivity",
                    recoveryTimeoutMs);

                if (!reinstall.TimedOut && reinstall.ExitCode == 0)
                {
                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine("Recovered failed upgrade by reinstalling: " + id);
                    Console.ResetColor();
                    reinstalledIds.Add(id);
                    if (restartAfterUpgrade || restartAfterReinstall)
                        restartAfterMutationIds.Add(id);
                    continue;
                }

                upgradeFailedIds.Add(id);
                failureDetails.Add(
                    reinstall.TimedOut
                        ? "WinGet upgrade failed (" + upgrade.ExitCode.ToString(CultureInfo.InvariantCulture) +
                          "); package was uninstalled, but recovery reinstall timed out: " + id
                        : "WinGet upgrade failed (" + upgrade.ExitCode.ToString(CultureInfo.InvariantCulture) +
                          "); package was uninstalled, but recovery reinstall failed (" +
                          reinstall.ExitCode.ToString(CultureInfo.InvariantCulture) + "): " + id);
                failures++;
            }

            if (GetBool(plan, "firefoxPolicyConfigured"))
            {
                try
                {
                    ApplyFirefoxExtensionInstallPolicy(
                        GetStringList(plan, "firefoxInstallUrls"));
                }
                catch (Exception ex)
                {
                    browserPolicyError = ex.Message;
                    failureDetails.Add("Firefox extension policy: " + ex.Message);
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine("Firefox extension policy failed in elevated setup: " + ex.Message);
                    Console.ResetColor();
                    failures++;
                }
            }

            foreach (string id in GetStringList(plan, "adminTweakIds")
                .Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!TweakRunsInElevatedBatch(id))
                {
                    adminTweakFailedIds.Add(id);
                    failureDetails.Add("Unexpected non-elevated tweak in elevated plan: " + id);
                    failures++;
                    continue;
                }

                try
                {
                    Console.WriteLine("Applying elevated setup: " + id + "...");
                    ApplyTweak(id, true, false);
                }
                catch (Exception ex)
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine("Administrator tweak failed: " + id + ": " + ex.Message);
                    Console.ResetColor();
                    adminTweakFailedIds.Add(id);
                    failureDetails.Add("Administrator tweak '" + id + "': " + ex.Message);
                    failures++;
                }
            }
        }
        catch (Exception ex)
        {
            result["fatalError"] = ex.Message;
            failureDetails.Add("Elevated software worker: " + ex.Message);
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("WGDot elevated software worker failed: " + ex.Message);
            Console.ResetColor();
            failures++;
        }
        finally
        {
            result["installedIds"] = installedIds;
            result["alreadyIds"] = alreadyIds;
            result["unavailableIds"] = unavailableIds;
            result["failedIds"] = failedIds;
            result["upgradedIds"] = upgradedIds;
            result["reinstalledIds"] = reinstalledIds;
            result["restartAfterMutationIds"] = restartAfterMutationIds;
            result["upgradeFailedIds"] = upgradeFailedIds;
            result["adminTweakFailedIds"] = adminTweakFailedIds;
            result["browserPolicyError"] = browserPolicyError;
            result["failureDetails"] = failureDetails;
            WriteJson(resultPath, result);
        }

        return failures == 0 ? 0 : 1;
    }

    static bool IsOfficialGitHubPackage(Dictionary<string, object> package)
    {
        string mode = GetString(package, "installMode");
        return
            String.Equals(mode, "official-github", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(mode, "official-github-portable", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(mode, "official-github-font-archive", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(mode, "official-github-archive-driver", StringComparison.OrdinalIgnoreCase);
    }

    static bool IsOfficialGitHubPortablePackage(Dictionary<string, object> package)
    {
        return String.Equals(
            GetString(package, "installMode"),
            "official-github-portable",
            StringComparison.OrdinalIgnoreCase);
    }

    static bool IsOfficialGitHubFontArchivePackage(Dictionary<string, object> package)
    {
        return String.Equals(
            GetString(package, "installMode"),
            "official-github-font-archive",
            StringComparison.OrdinalIgnoreCase);
    }

    static bool IsOfficialGitHubArchiveDriverPackage(Dictionary<string, object> package)
    {
        return String.Equals(
            GetString(package, "installMode"),
            "official-github-archive-driver",
            StringComparison.OrdinalIgnoreCase);
    }

    static bool IsOfficialPagePackage(Dictionary<string, object> package)
    {
        return String.Equals(
            GetString(package, "installMode"),
            "official-page",
            StringComparison.OrdinalIgnoreCase);
    }

    static bool ProbeOfficialHttpsPage(string url, out string error)
    {
        error = "";
        if (String.IsNullOrWhiteSpace(url) ||
            !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            error = "Official page URL must use HTTPS.";
            return false;
        }

        try
        {
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
            request.Method = "GET";
            request.UserAgent = "Mozilla/5.0 WGDot";
            request.AllowAutoRedirect = true;
            request.Timeout = WingetPreflightTimeoutMs;
            request.ReadWriteTimeout = WingetPreflightTimeoutMs;

            using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
            using (Stream stream = response.GetResponseStream())
            {
                int status = (int)response.StatusCode;
                if (status < 200 || status >= 400)
                {
                    error = "HTTP " + status.ToString(CultureInfo.InvariantCulture);
                    return false;
                }

                if (stream != null)
                    stream.ReadByte();
            }

            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    static bool IsKnownPackagePostInstallAction(string action)
    {
        return
            String.IsNullOrWhiteSpace(action) ||
            String.Equals(action, "launch-open-shell", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(action, "rawaccel-restart-notice", StringComparison.OrdinalIgnoreCase);
    }

    static int BarFontInstall()
    {
        SourceContext source = ResolveDefaultSource();
        Dictionary<string, object> package =
            FindPackageById(source.Manifest, "NerdFonts.Noto");

        if (package == null)
            throw new Exception("WGDot manifest is missing the managed Noto bar font.");

        if (!IsOfficialGitHubFontArchivePackage(package))
            throw new Exception("Managed Noto bar font does not use the expected official GitHub font source.");

        WriteTitle("Awtarchy-style YASB font");
        Console.WriteLine("Font: Noto Sans Mono Nerd Font");
        Console.WriteLine("Windows family: NotoSansM NFM");
        Console.WriteLine("Source: official ryanoasis/nerd-fonts Noto archive");
        Console.WriteLine("Scope: current user only");
        Console.WriteLine("No WinGet packages or unrelated software will be reconciled.");
        Console.WriteLine();

        if (IsOfficialGitHubFontArchivePackageInstalled(package))
        {
            Console.WriteLine("Noto bar font is already installed.");
            Console.WriteLine("Restart YASB with: yasbc reload");
            return 0;
        }

        InstallGitHubFontArchivePackage(package);
        Console.WriteLine();
        Console.WriteLine("Noto bar font installed.");
        Console.WriteLine("Restart YASB with: yasbc reload");
        return 0;
    }

    static int SoftwareCatalogAudit()
    {
        return SoftwareCatalogAudit(true, false);
    }

    static int SoftwareCatalogAuditFromArgs(string[] args)
    {
        bool downloadInstallers = false;
        foreach (string arg in args ?? new string[0])
        {
            if (String.Equals(arg, "--download", StringComparison.OrdinalIgnoreCase))
            {
                downloadInstallers = true;
                continue;
            }

            throw new Exception("Unknown software-audit option: " + arg);
        }

        return SoftwareCatalogAudit(!downloadInstallers, downloadInstallers);
    }

    static int SoftwareCatalogAudit(bool askConfirmation)
    {
        return SoftwareCatalogAudit(askConfirmation, false);
    }

    static bool ProbeWingetPackageDownload(
        Dictionary<string, object> package,
        out string error)
    {
        error = "";
        string id = GetString(package, "id");
        string root = Path.Combine(
            Path.GetTempPath(),
            "wgdot-winget-download-" + Guid.NewGuid().ToString("N"));

        try
        {
            Directory.CreateDirectory(root);
            ProcResult download = RunWithTimeout(
                "winget.exe",
                "download --id " + Q(id) +
                " --exact --source winget --accept-source-agreements --accept-package-agreements" +
                " --disable-interactivity --skip-license --download-directory " + Q(root),
                null,
                GetWingetInstallTimeoutMs(package));

            if (download.TimedOut)
            {
                error = "WinGet download timed out.";
                return false;
            }

            if (download.ExitCode != 0)
            {
                error =
                    "WinGet download failed (exit " +
                    download.ExitCode.ToString(CultureInfo.InvariantCulture) +
                    "): " +
                    LastUsefulLine(download.StdErr + "\n" + download.StdOut);
                return false;
            }

            string[] downloadedFiles = Directory.GetFiles(
                root,
                "*",
                SearchOption.AllDirectories);
            if (downloadedFiles.Length == 0)
            {
                error = "WinGet reported success but produced no downloaded installer/dependency files.";
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
        finally
        {
            SafeDeleteDirectory(root);
        }
    }

    static bool ProbeOfficialGitHubPackageDownload(
        Dictionary<string, object> package,
        out string assetName,
        out string error)
    {
        assetName = "";
        error = "";
        string downloaded = "";

        try
        {
            downloaded = DownloadOfficialGitHubPackageAsset(package, out assetName);
            if (assetName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                using (FileStream stream = File.OpenRead(downloaded))
                {
                    if (stream.Length < 2 ||
                        stream.ReadByte() != 0x50 ||
                        stream.ReadByte() != 0x4B)
                    {
                        error = "Downloaded official GitHub asset is not a valid ZIP archive.";
                        return false;
                    }
                }
            }

            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
        finally
        {
            if (!String.IsNullOrWhiteSpace(downloaded))
                SafeDeleteFile(downloaded);
        }
    }

    static int SoftwareCatalogAudit(bool askConfirmation, bool downloadInstallers)
    {
        SourceContext source = ResolveDefaultSource();
        Dictionary<string, object> manifest = source.Manifest;
        List<object> packages = GetList(manifest, "packages");

        WriteTitle(
            downloadInstallers
                ? "Software catalog deep-download audit (no install)"
                : "Software catalog audit (no install)");
        Console.WriteLine("Packages in manifest: " + packages.Count.ToString(CultureInfo.InvariantCulture));
        Console.WriteLine();

        if (downloadInstallers)
        {
            Console.WriteLine("This audit does not install, upgrade, launch apps, change registry settings,");
            Console.WriteLine("or request administrator access.");
            Console.WriteLine("It downloads each real WinGet installer/dependency payload to a temporary");
            Console.WriteLine("directory, lets WinGet verify it, then deletes it before moving on.");
            Console.WriteLine("Official GitHub package assets are also downloaded and validated, then deleted.");
            Console.WriteLine("Publisher-page-only packages can only have their official page checked.");
        }
        else
        {
            Console.WriteLine("This audit does not install, upgrade, download installers, launch apps,");
            Console.WriteLine("change registry settings, or request administrator access.");
            Console.WriteLine("It validates each package's declared source: WinGet, official GitHub, or official publisher page.");
        }
        Console.WriteLine();

        if (askConfirmation &&
            !ReadYesNo(
                downloadInstallers
                    ? "Deep-audit all software downloads now? [y/N]"
                    : "Audit all software now? [y/N]",
                false))
        {
            Console.WriteLine("No audit was run.");
            return 0;
        }

        EnsureWingetAvailable();

        int wingetOk = 0;
        int fallbackOk = 0;
        int officialPageOk = 0;
        int alternateSourceCount = 0;
        int warningCount = 0;
        int installerDownloadsOk = 0;
        int installerDownloadsFailed = 0;
        int failureCount = 0;
        var failureDetails = new List<string>();
        var warningDetails = new List<string>();

        for (int index = 0; index < packages.Count; index++)
        {
            var package = AsDictionary(packages[index]);
            string id = GetString(package, "id");
            string name = GetString(package, "name");
            string postInstallAction = GetString(package, "postInstallAction");
            bool hasFallback = HasOfficialGitHubFallback(package);
            bool officialGitHub = IsOfficialGitHubPackage(package);
            bool officialPage = IsOfficialPagePackage(package);

            Console.Write(
                "[" + (index + 1).ToString(CultureInfo.InvariantCulture) +
                "/" + packages.Count.ToString(CultureInfo.InvariantCulture) + "] " +
                id + " ... ");

            if (String.IsNullOrWhiteSpace(id))
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("FAIL");
                Console.ResetColor();
                failureCount++;
                failureDetails.Add("Manifest package has an empty WinGet ID: " + name);
                continue;
            }

            if (!IsKnownPackagePostInstallAction(postInstallAction))
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("FAIL");
                Console.ResetColor();
                failureCount++;
                failureDetails.Add(
                    "Unknown post-install action '" + postInstallAction + "' for " + id);
                continue;
            }

            if (officialGitHub)
            {
                try
                {
                    string assetName;
                    string assetUrl;
                    if (ResolveGitHubReleasePackageAsset(package, out assetName, out assetUrl))
                    {
                        fallbackOk++;
                        alternateSourceCount++;
                        Console.ForegroundColor = ConsoleColor.Green;
                        Console.Write("official GitHub OK");
                        Console.ResetColor();
                        Console.Write(" (" + assetName + ")");

                        if (downloadInstallers)
                        {
                            string downloadedAsset;
                            string downloadError;
                            if (ProbeOfficialGitHubPackageDownload(
                                    package,
                                    out downloadedAsset,
                                    out downloadError))
                            {
                                installerDownloadsOk++;
                                Console.Write(" | payload ");
                                Console.ForegroundColor = ConsoleColor.Green;
                                Console.Write("OK");
                                Console.ResetColor();
                            }
                            else
                            {
                                installerDownloadsFailed++;
                                failureCount++;
                                Console.Write(" | payload ");
                                Console.ForegroundColor = ConsoleColor.Red;
                                Console.Write("FAIL");
                                Console.ResetColor();
                                failureDetails.Add(
                                    "Official GitHub payload download failed for " +
                                    id + ": " + downloadError);
                            }
                        }

                        Console.WriteLine();
                    }
                    else
                    {
                        failureCount++;
                        Console.ForegroundColor = ConsoleColor.Red;
                        Console.WriteLine("official GitHub FAIL");
                        Console.ResetColor();
                        failureDetails.Add(
                            "Official GitHub source has no matching latest-release asset: " + id);
                    }
                }
                catch (Exception ex)
                {
                    failureCount++;
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine("official GitHub FAIL");
                    Console.ResetColor();
                    failureDetails.Add(
                        "Official GitHub source check failed for " + id + ": " + ex.Message);
                }
                continue;
            }

            if (officialPage)
            {
                string pageUrl = GetString(package, "officialPageUrl");
                string pageError;
                bool pageOk = ProbeOfficialHttpsPage(pageUrl, out pageError);
                if (pageOk)
                {
                    officialPageOk++;
                    alternateSourceCount++;
                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine("official page OK");
                    Console.ResetColor();
                }
                else
                {
                    failureCount++;
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine("official page FAIL");
                    Console.ResetColor();
                    failureDetails.Add(
                        "Official download page check failed for " + id + ": " + pageError);
                }
                continue;
            }

            ProcResult show = RunWithTimeout(
                "winget.exe",
                "show --id " + Q(id) +
                " --exact --source winget --accept-source-agreements --disable-interactivity",
                null,
                WingetPreflightTimeoutMs);

            bool exactOk = !show.TimedOut && show.ExitCode == 0;
            bool wingetDownloadOk = false;
            if (exactOk)
            {
                wingetOk++;
                Console.ForegroundColor = ConsoleColor.Green;
                Console.Write("WinGet OK");
                Console.ResetColor();

                if (downloadInstallers)
                {
                    string downloadError;
                    wingetDownloadOk = ProbeWingetPackageDownload(package, out downloadError);
                    if (wingetDownloadOk)
                    {
                        installerDownloadsOk++;
                        Console.Write(" | payload ");
                        Console.ForegroundColor = ConsoleColor.Green;
                        Console.Write("OK");
                        Console.ResetColor();
                    }
                    else
                    {
                        installerDownloadsFailed++;
                        Console.Write(" | payload ");
                        Console.ForegroundColor = ConsoleColor.Red;
                        Console.Write("FAIL");
                        Console.ResetColor();

                        if (!hasFallback)
                        {
                            failureCount++;
                            failureDetails.Add(
                                "WinGet payload download failed for " + id + ": " + downloadError);
                        }
                        else
                        {
                            warningCount++;
                            warningDetails.Add(
                                "WinGet payload download failed for " + id +
                                "; the declared official GitHub fallback will be tested: " +
                                downloadError);
                        }
                    }
                }
            }
            else
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.Write(show.TimedOut ? "WinGet TIMEOUT" : "WinGet MISSING");
                Console.ResetColor();

                if (!hasFallback)
                {
                    failureCount++;
                    failureDetails.Add(
                        show.TimedOut
                            ? "WinGet exact-ID lookup timed out: " + id
                            : "WinGet exact ID unavailable and no fallback is declared: " + id);
                }
            }

            if (hasFallback)
            {
                try
                {
                    string assetName;
                    string assetUrl;
                    if (ResolveGitHubReleasePackageAsset(package, out assetName, out assetUrl))
                    {
                        fallbackOk++;
                        Console.Write(" | fallback ");
                        Console.ForegroundColor = ConsoleColor.Green;
                        Console.Write("OK");
                        Console.ResetColor();
                        Console.Write(" (" + assetName + ")");

                        if (downloadInstallers)
                        {
                            string downloadedAsset;
                            string fallbackDownloadError;
                            if (ProbeOfficialGitHubPackageDownload(
                                    package,
                                    out downloadedAsset,
                                    out fallbackDownloadError))
                            {
                                installerDownloadsOk++;
                                Console.Write(" | fallback payload ");
                                Console.ForegroundColor = ConsoleColor.Green;
                                Console.Write("OK");
                                Console.ResetColor();
                            }
                            else
                            {
                                installerDownloadsFailed++;
                                failureCount++;
                                Console.Write(" | fallback payload ");
                                Console.ForegroundColor = ConsoleColor.Red;
                                Console.Write("FAIL");
                                Console.ResetColor();
                                failureDetails.Add(
                                    "Official GitHub fallback payload download failed for " +
                                    id + ": " + fallbackDownloadError);
                            }
                        }
                    }
                    else
                    {
                        failureCount++;
                        Console.Write(" | fallback ");
                        Console.ForegroundColor = ConsoleColor.Red;
                        Console.Write("FAIL");
                        Console.ResetColor();
                        failureDetails.Add(
                            "Official GitHub fallback has no matching latest-release asset: " + id);
                    }
                }
                catch (Exception ex)
                {
                    failureCount++;
                    Console.Write(" | fallback ");
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.Write("FAIL");
                    Console.ResetColor();
                    failureDetails.Add(
                        "Official GitHub fallback check failed for " + id + ": " + ex.Message);
                }
            }

            if (!exactOk && hasFallback)
            {
                alternateSourceCount++;
                Console.Write(" | using verified fallback path");
            }

            Console.WriteLine();
        }

        Console.WriteLine();
        Console.WriteLine("Software catalog audit complete.");
        Console.WriteLine("Packages checked: " + packages.Count.ToString(CultureInfo.InvariantCulture));
        Console.WriteLine("Exact WinGet IDs available: " + wingetOk.ToString(CultureInfo.InvariantCulture));
        Console.WriteLine("Official GitHub fallbacks verified: " + fallbackOk.ToString(CultureInfo.InvariantCulture));
        Console.WriteLine("Official download pages verified: " + officialPageOk.ToString(CultureInfo.InvariantCulture));
        Console.WriteLine("Packages using alternate official source: " + alternateSourceCount.ToString(CultureInfo.InvariantCulture));
        if (downloadInstallers)
        {
            Console.WriteLine(
                "Installer/dependency payload downloads verified: " +
                installerDownloadsOk.ToString(CultureInfo.InvariantCulture));
            Console.WriteLine(
                "Installer/dependency payload download failures: " +
                installerDownloadsFailed.ToString(CultureInfo.InvariantCulture));
        }
        Console.WriteLine("Warnings: " + warningCount.ToString(CultureInfo.InvariantCulture));
        Console.WriteLine("Failures: " + failureCount.ToString(CultureInfo.InvariantCulture));

        if (warningDetails.Count > 0)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine();
            Console.WriteLine("Warnings:");
            foreach (string detail in warningDetails.Distinct(StringComparer.OrdinalIgnoreCase))
                Console.WriteLine("  - " + detail);
            Console.ResetColor();
        }

        if (failureDetails.Count > 0)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine();
            Console.WriteLine("Failure details:");
            foreach (string detail in failureDetails.Distinct(StringComparer.OrdinalIgnoreCase))
                Console.WriteLine("  - " + detail);
            Console.ResetColor();
        }

        Console.WriteLine();
        Console.WriteLine(
            downloadInstallers
                ? "Audit scope: catalog metadata plus real installer/dependency payload retrieval. " +
                  "Installers are not executed; installer-side failures still require an isolated Windows Sandbox/VM test."
                : "Audit scope: catalog/fallback/post-install metadata only. " +
                  "Installer execution and application-specific runtime behavior still require an installed app.");

        return failureCount == 0 ? 0 : 1;
    }

    static ProcResult RunIsolatedMaintenanceSelfTest()
    {
        string testRoot = Path.Combine(
            Path.GetTempPath(),
            "wgdot-acceptance-" + Guid.NewGuid().ToString("N"));

        string previousTestRoot = Environment.GetEnvironmentVariable("WGDOT_TEST_ROOT");
        string previousSkipRefresh = Environment.GetEnvironmentVariable("WGDOT_SKIP_RUNTIME_REFRESH");

        try
        {
            Environment.SetEnvironmentVariable("WGDOT_TEST_ROOT", testRoot);
            Environment.SetEnvironmentVariable("WGDOT_SKIP_RUNTIME_REFRESH", "1");

            string currentExe = Process.GetCurrentProcess().MainModule.FileName;
            return Run(currentExe, "maintenance-self-test", null);
        }
        finally
        {
            Environment.SetEnvironmentVariable("WGDOT_TEST_ROOT", previousTestRoot);
            Environment.SetEnvironmentVariable("WGDOT_SKIP_RUNTIME_REFRESH", previousSkipRefresh);
            SafeDeleteDirectory(testRoot);
        }
    }

    static bool ValidateBrowserSelectionState(
        Dictionary<string, object> manifest,
        InstallationSelection selection,
        out string error)
    {
        error = "";
        if (selection == null || !selection.BrowserOptionsConfigured)
            return true;

        var browserByPackage =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.OrdinalIgnoreCase);

        foreach (object rawBrowser in GetList(manifest, "browserOptions"))
        {
            var browser = AsDictionary(rawBrowser);
            string packageId = GetString(browser, "packageId");
            if (String.IsNullOrWhiteSpace(packageId))
            {
                error = "Browser option entry is missing packageId.";
                return false;
            }
            browserByPackage[packageId] = browser;
        }

        foreach (KeyValuePair<string, List<string>> pair in selection.BrowserOptions)
        {
            Dictionary<string, object> browser;
            if (!browserByPackage.TryGetValue(pair.Key, out browser))
            {
                error = "Saved browser options reference unknown package: " + pair.Key;
                return false;
            }

            var knownOptions = new HashSet<string>(
                GetList(browser, "options")
                    .Select(raw => GetString(AsDictionary(raw), "id"))
                    .Where(id => !String.IsNullOrWhiteSpace(id)),
                StringComparer.OrdinalIgnoreCase);

            foreach (string optionId in pair.Value ?? new List<string>())
            {
                if (!knownOptions.Contains(optionId))
                {
                    error =
                        "Saved browser option '" + optionId +
                        "' is no longer declared for " + pair.Key + ".";
                    return false;
                }
            }
        }

        return true;
    }

    static int AcceptanceAudit()
    {
        WriteTitle("Automated acceptance audit (safe)");
        Console.WriteLine(
            "This audit is read-only against your live WGDot/Windows configuration. " +
            "Mutation tests run only inside an isolated temporary WGDot test root.");
        Console.WriteLine("It does not install software, change tweaks, apply managed dots, launch DDU, or modify browser profiles.");
        Console.WriteLine();

        int failures = 0;
        int warnings = 0;
        var failureDetails = new List<string>();
        var warningDetails = new List<string>();

        Console.WriteLine("[1/5] Isolated native mutation/rollback suite...");
        ProcResult isolated = RunIsolatedMaintenanceSelfTest();
        if (isolated.ExitCode == 0)
        {
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine("PASS");
            Console.ResetColor();
        }
        else
        {
            failures++;
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("FAIL");
            Console.ResetColor();
            failureDetails.Add(
                "Isolated maintenance self-test: " +
                LastUsefulLine(
                    String.IsNullOrWhiteSpace(isolated.StdErr)
                        ? isolated.StdOut
                        : isolated.StdErr));
        }

        Console.WriteLine();
        Console.WriteLine("[2/5] Managed configuration planner...");
        try
        {
            SourceContext source = ResolveDefaultSource();
            InstallationSelection selection = ReadInstallationSelection();
            if (selection == null)
            {
                warnings++;
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine("SKIP: no saved installation selection exists yet.");
                Console.ResetColor();
                warningDetails.Add(
                    "Managed-plan audit skipped because installation selection is not configured.");
            }
            else
            {
                bool hasBaseline = File.Exists(BaselineIndexPath);
                string effectiveMode = hasBaseline ? "update" : "reset";
                List<PlanItem> plan = GetPlan(
                    source.Manifest,
                    source.SourceRoot,
                    selection,
                    effectiveMode);

                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine(
                    "PASS: " + plan.Count.ToString(CultureInfo.InvariantCulture) +
                    " managed file plan item(s) resolved with safe destinations and present sources.");
                Console.ResetColor();

                string browserError;
                if (!ValidateBrowserSelectionState(source.Manifest, selection, out browserError))
                {
                    failures++;
                    failureDetails.Add("Browser selection state: " + browserError);
                }
            }
        }
        catch (Exception ex)
        {
            failures++;
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("FAIL");
            Console.ResetColor();
            failureDetails.Add("Managed configuration planner: " + ex.Message);
        }

        Console.WriteLine();
        Console.WriteLine("[3/5] Full software catalog/source audit...");
        int softwareResult = SoftwareCatalogAudit(false);
        if (softwareResult != 0)
        {
            failures++;
            failureDetails.Add("Software catalog/source audit reported one or more failures.");
        }

        Console.WriteLine();
        Console.WriteLine("[4/5] GPU inventory (read-only)...");
        try
        {
            List<GpuAdapterInfo> adapters = DetectGpuAdapters();
            if (adapters.Count == 0)
            {
                warnings++;
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine("WARN: no present display adapters were detected.");
                Console.ResetColor();
                warningDetails.Add("No present display adapters were detected by SetupAPI.");
            }
            else
            {
                foreach (GpuAdapterInfo adapter in adapters)
                {
                    Console.WriteLine(
                        "  " + GpuVendorLabel(adapter.Vendor) +
                        " | " + adapter.Name +
                        " | provider: " + adapter.DriverProvider +
                        " | version: " + adapter.DriverVersion);
                }
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine("PASS: GPU inventory completed without changing drivers.");
                Console.ResetColor();
            }
        }
        catch (Exception ex)
        {
            failures++;
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("FAIL");
            Console.ResetColor();
            failureDetails.Add("GPU inventory: " + ex.Message);
        }

        Console.WriteLine();
        Console.WriteLine("[5/5] Runtime refresh policy...");
        string[] requiredRefreshCommands =
        {
            "menu",
            "status",
            "git-review",
            "git-update",
            "git-reset",
            "dots-only",
            "software",
            "software-reconcile",
            "software-uninstall",
            "startup",
            "startup-disable-all",
            "software-audit",
            "acceptance-audit",
            "cursor",
            "mic-suppression",
            "gpu-driver",
            "update",
            "reset",
            "review"
        };
        List<string> missingRefresh = requiredRefreshCommands
            .Where(command => !ShouldAutoRefreshRuntime(command))
            .ToList();

        if (missingRefresh.Count == 0)
        {
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine("PASS: all normal user-facing maintenance commands refresh before dispatch.");
            Console.ResetColor();
        }
        else
        {
            failures++;
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("FAIL");
            Console.ResetColor();
            failureDetails.Add(
                "Runtime auto-refresh missing for: " +
                String.Join(", ", missingRefresh.ToArray()));
        }

        Console.WriteLine();
        Console.WriteLine("Automated acceptance audit complete.");
        Console.WriteLine("Failures: " + failures.ToString(CultureInfo.InvariantCulture));
        Console.WriteLine("Warnings: " + warnings.ToString(CultureInfo.InvariantCulture));

        if (failureDetails.Count > 0)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine();
            Console.WriteLine("Failure details:");
            foreach (string detail in failureDetails)
                Console.WriteLine("  - " + detail);
            Console.ResetColor();
        }

        if (warningDetails.Count > 0)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine();
            Console.WriteLine("Warnings:");
            foreach (string detail in warningDetails)
                Console.WriteLine("  - " + detail);
            Console.ResetColor();
        }

        Console.WriteLine();
        Console.ForegroundColor = ConsoleColor.DarkGray;
        Console.WriteLine(
            "Still requires real Windows interaction: hotkey behavior, idle-inhibitor/cursor live behavior, " +
            "Windows Terminal live theme reload, actual Firefox/Brave extension consumption, one real managed-dots " +
            "apply/rollback cycle, and any intentionally tested DDU reboot flow.");
        Console.ResetColor();

        return failures == 0 ? 0 : 1;
    }

    static List<Dictionary<string, object>> GetStartupPackages(Dictionary<string, object> manifest)
    {
        return GetList(manifest, "packages")
            .Select(AsDictionary)
            .Where(p => !String.IsNullOrWhiteSpace(GetString(p, "startupHandler")))
            .OrderBy(p => GetString(p, "name"), StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    static bool StartupPackageIsInstalled(Dictionary<string, object> package)
    {
        string handler = GetString(package, "startupHandler");

        if (String.Equals(handler, "glazewm", StringComparison.OrdinalIgnoreCase))
            return !String.IsNullOrWhiteSpace(FindGlazeWmExe());

        if (String.Equals(handler, "altsnap", StringComparison.OrdinalIgnoreCase))
            return !String.IsNullOrWhiteSpace(FindAltSnapExe());

        if (String.Equals(handler, "flameshot", StringComparison.OrdinalIgnoreCase))
            return !String.IsNullOrWhiteSpace(FindFlameshotExe());

        if (String.Equals(handler, "rawaccel", StringComparison.OrdinalIgnoreCase))
            return !String.IsNullOrWhiteSpace(FindRawAccelExe());

        if (String.Equals(handler, "miclocktray", StringComparison.OrdinalIgnoreCase))
            return File.Exists(GetPackageProgramFilePath(package, "installedFile"));

        if (String.Equals(handler, "eartrumpet", StringComparison.OrdinalIgnoreCase))
        {
            if (EarTrumpetProcessRunning()) return true;
            return GetLauncherApps().Any(x =>
                String.Equals(x.Name, "EarTrumpet", StringComparison.OrdinalIgnoreCase));
        }

        return false;
    }

    static Dictionary<string, object> ReadStartupState()
    {
        Dictionary<string, object> state =
            ReadJson(StartupStatePath) ??
            new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        if (!state.ContainsKey("preferences"))
            state["preferences"] = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        return state;
    }

    static bool TryGetStartupPreference(
        Dictionary<string, object> state,
        string packageId,
        out bool enabled)
    {
        Dictionary<string, object> prefs = GetDictionary(state, "preferences");
        object raw;
        if (prefs.TryGetValue(packageId, out raw) && raw != null)
        {
            enabled = Convert.ToBoolean(raw);
            return true;
        }

        enabled = false;
        return false;
    }

    static void SetStartupPreference(string packageId, bool enabled)
    {
        Dictionary<string, object> state = ReadStartupState();
        Dictionary<string, object> prefs = GetDictionary(state, "preferences");
        prefs[packageId] = enabled;
        state["preferences"] = prefs;
        state["updatedAt"] = DateTime.UtcNow.ToString("o");
        WriteJson(StartupStatePath, state);
    }

    static string FindExecutableWithCandidates(
        string fileName,
        IEnumerable<string> candidates)
    {
        string registered = FindRegisteredAppPath(fileName);
        if (!String.IsNullOrWhiteSpace(registered))
            return registered;

        ProcResult where = Run("where.exe", fileName, null);
        if (where.ExitCode == 0)
        {
            foreach (string line in (where.StdOut ?? "").Replace("\r", "").Split('\n'))
            {
                string candidate = line.Trim();
                if (!String.IsNullOrWhiteSpace(candidate) && File.Exists(candidate))
                    return candidate;
            }
        }

        foreach (string candidate in candidates ?? Enumerable.Empty<string>())
            if (!String.IsNullOrWhiteSpace(candidate) && File.Exists(candidate))
                return candidate;

        return "";
    }

    static string FindGlazeWmInstallDir()
    {
        foreach (RegistryView view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            try
            {
                using (RegistryKey root = RegistryKey.OpenBaseKey(
                    RegistryHive.LocalMachine,
                    view))
                using (RegistryKey key = root.OpenSubKey(
                    @"SOFTWARE\glzr.io\GlazeWM",
                    false))
                {
                    if (key == null) continue;

                    string installDir = Convert.ToString(
                        key.GetValue("InstallDir", ""),
                        CultureInfo.InvariantCulture);
                    if (!String.IsNullOrWhiteSpace(installDir) &&
                        Directory.Exists(installDir))
                        return installDir;
                }
            }
            catch
            {
            }
        }

        return "";
    }

    static string FindGlazeWmExe()
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        string registeredInstallDir = FindGlazeWmInstallDir();

        var candidates = new List<string>();
        if (!String.IsNullOrWhiteSpace(registeredInstallDir))
            candidates.Add(Path.Combine(
                registeredInstallDir,
                "cli",
                "glazewm.exe"));

        if (!String.IsNullOrWhiteSpace(programFiles))
            candidates.Add(Path.Combine(
                programFiles,
                "glzr.io",
                "GlazeWM",
                "cli",
                "glazewm.exe"));

        if (!String.IsNullOrWhiteSpace(programFilesX86))
            candidates.Add(Path.Combine(
                programFilesX86,
                "glzr.io",
                "GlazeWM",
                "cli",
                "glazewm.exe"));

        candidates.Add(Path.Combine(
            local,
            "Programs",
            "glzr.io",
            "GlazeWM",
            "cli",
            "glazewm.exe"));

        // Keep the old layouts as compatibility fallbacks for installations
        // created by earlier GlazeWM packages.
        candidates.Add(Path.Combine(
            programFiles,
            "glzr.io",
            "cli",
            "glazewm.exe"));
        candidates.Add(Path.Combine(
            programFilesX86,
            "glzr.io",
            "cli",
            "glazewm.exe"));
        candidates.Add(Path.Combine(
            local,
            "Programs",
            "glzr.io",
            "cli",
            "glazewm.exe"));

        return FindExecutableWithCandidates(
            "glazewm.exe",
            candidates);
    }

    static string RequireGlazeWmExe()
    {
        string exe = FindGlazeWmExe();
        if (String.IsNullOrWhiteSpace(exe))
            throw new Exception("GlazeWM executable could not be found.");
        return exe;
    }

    static string FindAltSnapExe()
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return FindExecutableWithCandidates(
            "AltSnap.exe",
            new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AltSnap", "AltSnap.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "AltSnap", "AltSnap.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "AltSnap", "AltSnap.exe"),
                Path.Combine(local, "Programs", "AltSnap", "AltSnap.exe")
            });
    }

    static string FindFlameshotExe()
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return FindExecutableWithCandidates(
            "flameshot.exe",
            new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Flameshot", "bin", "flameshot.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Flameshot", "bin", "flameshot.exe"),
                Path.Combine(local, "Programs", "Flameshot", "bin", "flameshot.exe"),
                Path.Combine(local, "Programs", "flameshot", "bin", "flameshot.exe")
            });
    }

    static string FindBtopExe()
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);

        var candidates = new List<string>
        {
            Path.Combine(local, "Microsoft", "WinGet", "Links", "btop.exe"),
            Path.Combine(local, "Microsoft", "WinGet", "Links", "btop4win.exe")
        };

        if (!String.IsNullOrWhiteSpace(programFiles))
        {
            candidates.Add(Path.Combine(programFiles, "WinGet", "Links", "btop.exe"));
            candidates.Add(Path.Combine(programFiles, "WinGet", "Links", "btop4win.exe"));
        }
        if (!String.IsNullOrWhiteSpace(programFilesX86))
        {
            candidates.Add(Path.Combine(programFilesX86, "WinGet", "Links", "btop.exe"));
            candidates.Add(Path.Combine(programFilesX86, "WinGet", "Links", "btop4win.exe"));
        }

        string found = FindExecutableWithCandidates("btop.exe", candidates);
        if (!String.IsNullOrWhiteSpace(found))
            return found;

        found = FindExecutableWithCandidates("btop4win.exe", candidates);
        if (!String.IsNullOrWhiteSpace(found))
            return found;

        // Portable WinGet packages normally expose a command link. If that
        // link is missing or stale, inspect only the btop4win package payload.
        string packagesRoot = Path.Combine(local, "Microsoft", "WinGet", "Packages");
        if (!Directory.Exists(packagesRoot))
            return "";

        try
        {
            foreach (string packageDir in Directory.GetDirectories(packagesRoot))
            {
                string packageName = Path.GetFileName(packageDir) ?? "";
                if (!packageName.StartsWith("aristocratos.btop4win", StringComparison.OrdinalIgnoreCase))
                    continue;

                foreach (string fileName in new[] { "btop.exe", "btop4win.exe" })
                {
                    string[] matches = Directory.GetFiles(
                        packageDir,
                        fileName,
                        SearchOption.AllDirectories);
                    if (matches.Length > 0)
                        return matches[0];
                }
            }
        }
        catch
        {
        }

        return "";
    }

    static bool IsRawAccelGuiExecutable(string path)
    {
        if (String.IsNullOrWhiteSpace(path) ||
            !String.Equals(Path.GetFileName(path), "rawaccel.exe", StringComparison.OrdinalIgnoreCase) ||
            !IsWindowsExecutableFile(path))
            return false;

        try
        {
            FileVersionInfo info = FileVersionInfo.GetVersionInfo(path);
            bool productMatches =
                String.Equals(info.ProductName, "Raw Accel", StringComparison.OrdinalIgnoreCase);
            bool descriptionMatches =
                String.Equals(info.FileDescription, "Raw Accel GUI", StringComparison.OrdinalIgnoreCase);
            bool originalMatches =
                String.Equals(info.OriginalFilename, "rawaccel.exe", StringComparison.OrdinalIgnoreCase);
            if (productMatches && descriptionMatches && originalMatches)
                return true;
        }
        catch
        {
        }

        string directory = Path.GetDirectoryName(path);
        return
            !String.IsNullOrWhiteSpace(directory) &&
            File.Exists(Path.Combine(directory, "installer.exe")) &&
            File.Exists(Path.Combine(directory, "writer.exe"));
    }

    static string FindRawAccelExe()
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);

        var candidates = new List<string>
        {
            Path.Combine(local, "Programs", "RawAccel", "rawaccel.exe"),
            Path.Combine(local, "RawAccel", "rawaccel.exe"),
            Path.Combine(local, "Programs", "Raw Accel", "rawaccel.exe"),
            Path.Combine(roaming, "RawAccel", "rawaccel.exe")
        };

        if (!String.IsNullOrWhiteSpace(programFiles))
        {
            candidates.Add(Path.Combine(programFiles, "RawAccel", "rawaccel.exe"));
            candidates.Add(Path.Combine(programFiles, "Raw Accel", "rawaccel.exe"));
        }

        if (!String.IsNullOrWhiteSpace(programFilesX86))
        {
            candidates.Add(Path.Combine(programFilesX86, "RawAccel", "rawaccel.exe"));
            candidates.Add(Path.Combine(programFilesX86, "Raw Accel", "rawaccel.exe"));
        }

        string registered = FindRegisteredAppPath("rawaccel.exe");
        if (!String.IsNullOrWhiteSpace(registered))
            candidates.Add(registered);

        ProcResult where = Run("where.exe", "rawaccel.exe", null);
        if (where.ExitCode == 0)
        {
            foreach (string line in (where.StdOut ?? "").Replace("\r", "").Split('\n'))
            {
                string candidate = line.Trim();
                if (!String.IsNullOrWhiteSpace(candidate))
                    candidates.Add(candidate);
            }
        }

        return candidates
            .Where(path => !String.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(IsRawAccelGuiExecutable) ?? "";
    }

    static Process StartRawAccelGuiProcess()
    {
        return StartRawAccelGuiProcess(false);
    }

    static Process StartRawAccelGuiProcess(bool startMinimized)
    {
        string exe = FindRawAccelExe();
        if (String.IsNullOrWhiteSpace(exe))
            throw new Exception("RawAccel GUI executable was not found.");

        string workingDirectory = Path.GetDirectoryName(exe);
        if (String.IsNullOrWhiteSpace(workingDirectory) || !Directory.Exists(workingDirectory))
            throw new Exception("RawAccel GUI working directory was not found.");

        var psi = new ProcessStartInfo();
        psi.FileName = exe;
        psi.WorkingDirectory = workingDirectory;
        psi.UseShellExecute = true;
        psi.ErrorDialog = false;
        psi.WindowStyle = startMinimized
            ? ProcessWindowStyle.Minimized
            : ProcessWindowStyle.Normal;
        Process started = Process.Start(psi);
        if (started == null)
            throw new Exception("RawAccel GUI did not start.");

        return started;
    }

    static int StartRawAccelGui()
    {
        using (Process started = StartRawAccelGuiProcess())
        {
        }

        return 0;
    }

    static void SizeRawAccelHotkeyWindow(
        Process process,
        System.Windows.Forms.Screen targetScreen)
    {
        if (process == null)
            return;

        try
        {
            process.WaitForInputIdle(2000);
        }
        catch
        {
        }

        IntPtr window = IntPtr.Zero;
        for (int i = 0; i < 120; i++)
        {
            try
            {
                if (process.HasExited)
                    return;

                process.Refresh();
                window = process.MainWindowHandle;
                if (window != IntPtr.Zero && IsWindow(window))
                    break;
            }
            catch
            {
                return;
            }

            System.Threading.Thread.Sleep(25);
        }

        if (window == IntPtr.Zero || !IsWindow(window))
            return;

        System.Windows.Forms.Screen screen =
            targetScreen ??
            System.Windows.Forms.Screen.FromHandle(window) ??
            System.Windows.Forms.Screen.PrimaryScreen;
        if (screen == null)
            return;

        System.Drawing.Rectangle work = screen.WorkingArea;
        int width = Math.Max(
            1,
            Math.Min(
                work.Width - 16,
                (int)Math.Round(work.Width * RawAccelHotkeyWidthRatio)));
        int height = Math.Max(
            1,
            Math.Min(
                work.Height - 16,
                (int)Math.Round(work.Height * RawAccelHotkeyHeightRatio)));
        int x = work.Left + Math.Max(0, (work.Width - width) / 2);
        int y = work.Top + Math.Max(0, (work.Height - height) / 2);

        // Let GlazeWM finish applying its set-floating rule, then make the
        // hotkey-requested geometry authoritative. Reapplying briefly also
        // lets GlazeWM observe the final floating placement instead of racing
        // the first SetWindowPos call.
        System.Threading.Thread.Sleep(300);

        for (int i = 0; i < 8; i++)
        {
            if (!IsWindow(window))
                return;

            SetWindowPos(
                window,
                IntPtr.Zero,
                x,
                y,
                width,
                height,
                SwpNoZOrder | SwpShowWindow);

            System.Threading.Thread.Sleep(75);
        }

        SetForegroundWindow(window);
    }

    static bool TryRunRawAccelStartupWriter()
    {
        string gui = FindRawAccelExe();
        if (String.IsNullOrWhiteSpace(gui))
            throw new Exception("RawAccel GUI executable was not found.");

        string directory = Path.GetDirectoryName(gui);
        if (String.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
            throw new Exception("RawAccel installation directory was not found.");

        string writer = Path.Combine(directory, "writer.exe");
        string settings = Path.Combine(directory, "settings.json");
        if (!IsWindowsExecutableFile(writer) || !File.Exists(settings))
            return false;

        ProcResult result = RunWithTimeout(
            writer,
            Q(settings),
            directory,
            15000);
        if (result.TimedOut)
            throw new Exception("RawAccel writer timed out while applying startup settings.");
        if (result.ExitCode != 0)
            throw new Exception(
                "RawAccel writer failed with exit code " +
                result.ExitCode.ToString(CultureInfo.InvariantCulture) +
                ": " +
                LastUsefulLine(result.StdErr + "\n" + result.StdOut));

        return true;
    }

    static void CompleteRawAccelGuiStartupAndClose(Process process)
    {
        if (process == null)
            return;

        try
        {
            process.WaitForInputIdle(2000);
        }
        catch
        {
        }

        IntPtr window = IntPtr.Zero;
        for (int i = 0; i < 120; i++)
        {
            try
            {
                if (process.HasExited)
                    return;

                process.Refresh();
                window = process.MainWindowHandle;
                if (window != IntPtr.Zero && IsWindow(window))
                    break;
            }
            catch
            {
                return;
            }

            System.Threading.Thread.Sleep(25);
        }

        if (window != IntPtr.Zero && IsWindow(window))
        {
            // The GUI fallback exists only for an incomplete/first-run
            // installation without writer.exe + settings.json. Give RawAccel
            // enough time to finish its startup initialization, then close the
            // GUI normally so login never leaves a taskbar/minimized window.
            System.Threading.Thread.Sleep(2000);
            PostMessage(window, WmClose, IntPtr.Zero, IntPtr.Zero);
        }

        try
        {
            if (!process.WaitForExit(5000) && !process.HasExited)
            {
                process.Kill();
                process.WaitForExit(2000);
            }
        }
        catch
        {
            try
            {
                if (!process.HasExited)
                    process.Kill();
            }
            catch
            {
            }
        }
    }

    static bool IsLegacyYasbStartupCommand(string command)
    {
        string trimmed = (command ?? "").Trim();
        if (trimmed.Length < 3 || trimmed[0] != '"' || trimmed[trimmed.Length - 1] != '"')
            return false;

        string path = trimmed.Substring(1, trimmed.Length - 2);
        if (String.IsNullOrWhiteSpace(path) || path.IndexOf('"') >= 0 || !Path.IsPathRooted(path))
            return false;

        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string[] oldCandidates =
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "YASB", "yasb.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "YASB", "yasb.exe"),
            Path.Combine(local, "Programs", "YASB", "yasb.exe"),
            Path.Combine(local, "yasb", "yasb.exe")
        };

        try
        {
            string normalized = Path.GetFullPath(path);
            return oldCandidates
                .Where(candidate => !String.IsNullOrWhiteSpace(candidate))
                .Any(candidate =>
                    String.Equals(
                        normalized,
                        Path.GetFullPath(candidate),
                        StringComparison.OrdinalIgnoreCase));
        }
        catch
        {
            return false;
        }
    }

    static void RemoveLegacyYasbStartupRegistrationIfOwned()
    {
        const string runPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string valueName = "WGDot.yasb";

        using (RegistryKey key = Registry.CurrentUser.OpenSubKey(runPath, true))
        {
            if (key == null) return;

            object raw = key.GetValue(
                valueName,
                null,
                RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (raw == null) return;

            string command = Convert.ToString(raw);
            if (!IsLegacyYasbStartupCommand(command))
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine(
                    "Legacy WGDot.yasb startup value no longer matches WGDot's old direct YASB command; preserved.");
                Console.ResetColor();
                return;
            }

            key.DeleteValue(valueName, false);
            Console.WriteLine("Removed legacy duplicate WGDot.yasb startup registration.");
        }
    }

    static string StartupRunValueName(Dictionary<string, object> package)
    {
        string handler = GetString(package, "startupHandler");
        if (String.IsNullOrWhiteSpace(handler) ||
            !Regex.IsMatch(handler, "^[A-Za-z0-9-]+$"))
            throw new Exception("Invalid WGDot startup handler for " + GetString(package, "name") + ".");
        return "WGDot." + handler;
    }

    static void MigrateLegacyGlazeWmStartupIfOwned()
    {
        const string runPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        using (RegistryKey key = Registry.CurrentUser.OpenSubKey(runPath, true))
        {
            if (key == null)
                return;

            object raw = key.GetValue(
                "WGDot.glazewm", null,
                RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (raw == null)
                return;

            string exe = FindGlazeWmExe();
            if (String.IsNullOrWhiteSpace(exe))
                return;
            string config = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                ".glzr", "glazewm", "config.yaml");
            string legacyCommand = Q(exe) + " start --config=" + Q(config);

            // Respect disabled startup and user-modified registry commands.
            // Only rewrite the exact Run value produced by older WGDot.
            if (!String.Equals(Convert.ToString(raw), legacyCommand,
                StringComparison.OrdinalIgnoreCase))
                return;

            string helper = HiddenLauncherPath();
            if (!HiddenLauncherIsCurrent(helper))
                return;

            key.SetValue(
                "WGDot.glazewm",
                Q(helper) + " glazewm-startup",
                RegistryValueKind.String);
        }
    }

    static int GlazeWmStartup()
    {
        // WGDot's HKCU Run entry invokes this through the existing
        // windowless wgdotw.exe frontend. Start GlazeWM's console-subsystem
        // CLI without creating a visible console at Windows login.
        string exe = RequireGlazeWmExe();
        string config = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".glzr",
            "glazewm",
            "config.yaml");

        var psi = new ProcessStartInfo();
        psi.FileName = exe;
        psi.Arguments = "start --config=" + Q(config);
        psi.UseShellExecute = false;
        psi.CreateNoWindow = true;
        psi.WindowStyle = ProcessWindowStyle.Hidden;
        psi.WorkingDirectory = Path.GetDirectoryName(exe);
        Process.Start(psi);
        return 0;
    }

    static string BuildStartupCommand(Dictionary<string, object> package)
    {
        string handler = GetString(package, "startupHandler");

        if (String.Equals(handler, "glazewm", StringComparison.OrdinalIgnoreCase))
        {
            if (String.IsNullOrWhiteSpace(FindGlazeWmExe()))
                throw new Exception("GlazeWM is selected for startup, but glazewm.exe could not be found.");

            // Do not start the console-subsystem GlazeWM CLI directly from
            // HKCU Run; its transient console can flash before GlazeWM loads.
            EnsureHiddenLauncher();
            return Q(HiddenLauncherPath()) + " glazewm-startup";
        }

        if (String.Equals(handler, "altsnap", StringComparison.OrdinalIgnoreCase))
        {
            string exe = FindAltSnapExe();
            if (String.IsNullOrWhiteSpace(exe))
                throw new Exception("AltSnap is selected for startup, but AltSnap.exe could not be found.");
            return Q(exe);
        }

        if (String.Equals(handler, "flameshot", StringComparison.OrdinalIgnoreCase))
        {
            string exe = FindFlameshotExe();
            if (String.IsNullOrWhiteSpace(exe))
                throw new Exception("Flameshot is selected for startup, but flameshot.exe could not be found.");
            return Q(exe);
        }

        if (String.Equals(handler, "eartrumpet", StringComparison.OrdinalIgnoreCase))
        {
            if (!StartupPackageIsInstalled(package))
                throw new Exception("EarTrumpet is selected for startup, but its Start Menu application could not be found.");

            EnsureHiddenLauncher();
            return Q(HiddenLauncherPath()) + " eartrumpet-startup";
        }

        if (String.Equals(handler, "rawaccel", StringComparison.OrdinalIgnoreCase))
        {
            string path = FindRawAccelExe();
            if (String.IsNullOrWhiteSpace(path))
                throw new Exception("RawAccel startup was enabled, but its GUI executable could not be found.");

            EnsureHiddenLauncher();
            return Q(HiddenLauncherPath()) + " rawaccel-startup";
        }

        if (String.Equals(handler, "miclocktray", StringComparison.OrdinalIgnoreCase))
        {
            string path = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs",
                "MicLockTray",
                "MicLockTray.exe");
            if (!File.Exists(path))
                throw new Exception("MicLockTray is selected for startup, but its WGDot-managed executable is missing.");
            return Q(path);
        }

        throw new Exception("Unknown WGDot startup handler: " + handler);
    }

    static bool IsStartupRegistrationEnabled(Dictionary<string, object> package)
    {
        string name = StartupRunValueName(package);
        using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
            @"Software\Microsoft\Windows\CurrentVersion\Run",
            false))
        {
            return key != null && key.GetValue(name, null) != null;
        }
    }

    static void SetStartupRegistration(Dictionary<string, object> package, bool enable)
    {
        string name = StartupRunValueName(package);
        const string runPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

        RemoveLegacyYasbStartupRegistrationIfOwned();

        using (RegistryKey key = Registry.CurrentUser.CreateSubKey(runPath))
        {
            if (key == null)
                throw new Exception("Could not open the current-user Windows startup registry key.");

            if (!enable)
            {
                key.DeleteValue(name, false);
                Console.WriteLine("Startup disabled: " + GetString(package, "name"));
                return;
            }

            string command = BuildStartupCommand(package);
            key.SetValue(name, command, RegistryValueKind.String);
            Console.WriteLine("Startup enabled: " + GetString(package, "name"));
        }
    }

    static void ApplyStartupDefaultsForSelection(
        Dictionary<string, object> manifest,
        InstallationSelection selection)
    {
        if (selection == null) return;

        var selected = new HashSet<string>(
            selection.Packages,
            StringComparer.OrdinalIgnoreCase);
        Dictionary<string, object> state = ReadStartupState();
        Dictionary<string, object> prefs = GetDictionary(state, "preferences");
        bool changedState = false;

        foreach (Dictionary<string, object> package in GetStartupPackages(manifest))
        {
            string id = GetString(package, "id");
            bool packageSelected = selected.Contains(id);
            bool packageInstalled = StartupPackageIsInstalled(package);
            bool preferred;
            object rawPreference;
            if (prefs.TryGetValue(id, out rawPreference) && rawPreference != null)
                preferred = Convert.ToBoolean(rawPreference);
            else
            {
                preferred = packageSelected && GetBool(package, "startupDefault");
                prefs[id] = preferred;
                changedState = true;
            }

            bool desired = (packageSelected || packageInstalled) && preferred;
            try
            {
                SetStartupRegistration(package, desired);
            }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine(
                    "Startup integration skipped for " +
                    GetString(package, "name") + ": " + ex.Message);
                Console.ResetColor();
            }
        }

        if (changedState)
        {
            state["preferences"] = prefs;
            state["updatedAt"] = DateTime.UtcNow.ToString("o");
            WriteJson(StartupStatePath, state);
        }
    }

    static int StartupManager()
    {
        SourceContext source = ResolveDefaultSource();
        Dictionary<string, object> manifest = source.Manifest;
        InstallationSelection selection = ReadInstallationSelection();

        var selectedPackages = new HashSet<string>(
            selection == null ? new List<string>() : selection.Packages,
            StringComparer.OrdinalIgnoreCase);
        List<Dictionary<string, object>> packages = GetStartupPackages(manifest)
            .Where(p =>
                selectedPackages.Contains(GetString(p, "id")) ||
                StartupPackageIsInstalled(p))
            .ToList();

        if (packages.Count == 0)
        {
            WriteTitle("Startup applications");
            Console.WriteLine("No selected or installed WGDot-supported applications expose managed startup entries.");
            return 0;
        }

        var choices = new List<ChoiceItem>();
        foreach (Dictionary<string, object> package in packages)
        {
            choices.Add(new ChoiceItem
            {
                Id = GetString(package, "id"),
                Label =
                    (String.Equals(GetString(package, "startupHandler"), "glazewm", StringComparison.OrdinalIgnoreCase)
                        ? "GlazeWM + YASB"
                        : GetString(package, "name")) +
                    " [Windows login]",
                Category = "startup",
                Selected = IsStartupRegistrationEnabled(package)
            });
        }

        List<ChoiceItem> edited = ReadMultiChoice("Startup applications", choices);
        if (edited == null) return 0;

        WriteTitle("Startup applications review");
        foreach (ChoiceItem item in edited)
            Console.WriteLine((item.Selected ? "[ON]  " : "[OFF] ") + item.Label);
        Console.WriteLine();
        Console.WriteLine("WGDot only changes its own HKCU Run entries (WGDot.*).");
        Console.WriteLine("Vendor/user startup entries are left untouched.");
        Console.WriteLine();

        if (!ReadYesNo("Apply this startup selection? [y/N]", false))
        {
            Console.WriteLine("No startup changes were made.");
            return 0;
        }

        foreach (ChoiceItem item in edited)
        {
            Dictionary<string, object> package = FindPackageById(manifest, item.Id);
            if (package == null) continue;

            try
            {
                SetStartupRegistration(package, item.Selected);
                SetStartupPreference(item.Id, item.Selected);
            }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine(
                    "Startup change failed for " +
                    GetString(package, "name") + ": " + ex.Message);
                Console.ResetColor();
            }
        }

        return 0;
    }

    static int DisableAllManagedStartup(bool askConfirmation)
    {
        SourceContext source = ResolveDefaultSource();
        Dictionary<string, object> manifest = source.Manifest;

        WriteTitle("Disable all WGDot startup");
        Console.WriteLine("This keeps applications installed and removes only WGDot-owned startup registrations.");
        Console.WriteLine("Vendor/user startup entries are not touched.");
        Console.WriteLine();

        if (askConfirmation &&
            !ReadYesNo("Disable all WGDot-managed startup applications? [y/N]", false))
        {
            Console.WriteLine("No startup changes were made.");
            return 0;
        }

        foreach (Dictionary<string, object> package in GetStartupPackages(manifest))
        {
            SetStartupRegistration(package, false);
            SetStartupPreference(GetString(package, "id"), false);
        }

        Console.WriteLine("All WGDot-managed startup entries are disabled.");
        return 0;
    }

    static bool PackageLooksInstalled(
        Dictionary<string, object> package,
        string wingetList)
    {
        if (IsOfficialGitHubPortablePackage(package))
            return IsOfficialGitHubPortablePackageInstalled(package);

        if (IsOfficialGitHubFontArchivePackage(package))
            return IsOfficialGitHubFontArchivePackageInstalled(package);

        if (IsOfficialGitHubArchiveDriverPackage(package))
            return IsOfficialGitHubArchiveDriverPackageInstalled(package);

        string id = GetString(package, "id");
        string installedName = GetString(package, "installedName");
        if (!String.IsNullOrWhiteSpace(id) &&
            (wingetList ?? "").IndexOf(id, StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        if (!String.IsNullOrWhiteSpace(installedName) &&
            (wingetList ?? "").IndexOf(installedName, StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        return false;
    }

    static bool UninstallManagedPackage(Dictionary<string, object> package)
    {
        string name = GetString(package, "name");

        if (IsOfficialGitHubArchiveDriverPackage(package))
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine(
                name +
                " includes a kernel driver and is not removed by WGDot's generic application uninstaller.");
            Console.WriteLine("Use its upstream uninstaller/manual driver removal path.");
            Console.ResetColor();
            return false;
        }

        if (IsOfficialGitHubFontArchivePackage(package))
            return UninstallGitHubFontArchivePackage(package);

        if (IsOfficialGitHubPortablePackage(package))
        {
            string installedFile = GetPackageProgramFilePath(package, "installedFile");
            string processName = Path.GetFileNameWithoutExtension(installedFile);
            if (!String.IsNullOrWhiteSpace(processName))
                StopProcessesByName(processName);

            string root = GetPackageProgramDirectory(package);
            if (Directory.Exists(root))
                Directory.Delete(root, true);

            Console.WriteLine("Uninstalled WGDot-owned portable application: " + name);
            return true;
        }

        EnsureWingetAvailable();

        string id = GetString(package, "id");
        string installedName = GetString(package, "installedName");
        string arguments;
        if (!String.IsNullOrWhiteSpace(installedName) &&
            (IsOfficialGitHubPackage(package) || IsOfficialPagePackage(package)))
        {
            arguments =
                "uninstall --name " + Q(installedName) +
                " --exact --disable-interactivity";
        }
        else
        {
            arguments =
                "uninstall --id " + Q(id) +
                " --exact --disable-interactivity";
        }

        ProcResult result = RunInteractive("winget.exe", arguments);
        if (result.ExitCode != 0)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine(
                "Uninstall failed for " + name + " with exit " +
                result.ExitCode.ToString(CultureInfo.InvariantCulture) + ".");
            Console.ResetColor();
            return false;
        }

        Console.WriteLine("Uninstalled: " + name);
        return true;
    }

    static int SoftwareUninstallManager()
    {
        EnsureWingetAvailable();

        SourceContext source = ResolveDefaultSource();
        Dictionary<string, object> manifest = source.Manifest;
        InstallationSelection selection = ReadInstallationSelection();

        WriteTitle("Uninstall applications");
        Console.WriteLine("Reading installed package state...");
        ProcResult list = RunWithTimeout(
            "winget.exe",
            "list --accept-source-agreements --disable-interactivity",
            null,
            WingetPreflightTimeoutMs);
        if (list.TimedOut || list.ExitCode != 0)
            throw new Exception(
                "WinGet could not read installed applications: " +
                LastUsefulLine(list.StdErr + "\n" + list.StdOut));

        var packages = GetList(manifest, "packages")
            .Select(AsDictionary)
            .Where(p => PackageLooksInstalled(p, list.StdOut))
            .ToList();

        if (packages.Count == 0)
        {
            Console.WriteLine("No WGDot catalog applications are currently detected as installed.");
            return 0;
        }

        var choices = packages.Select(p => new ChoiceItem
        {
            Id = GetString(p, "id"),
            Label = GetString(p, "name") + " [" + GetString(p, "category") + "]",
            Category = GetString(p, "category"),
            Selected = false
        }).ToList();

        choices = ReadMultiChoice("Select applications to uninstall", choices);
        if (choices == null) return 0;

        List<string> ids = choices
            .Where(x => x.Selected)
            .Select(x => x.Id)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (ids.Count == 0)
        {
            Console.WriteLine("No applications selected.");
            return 0;
        }

        WriteTitle("Uninstall review");
        foreach (string id in ids)
        {
            Dictionary<string, object> package = FindPackageById(manifest, id);
            if (package != null)
                Console.WriteLine("REMOVE  " + GetString(package, "name") + " (" + id + ")");
        }
        Console.WriteLine();
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine("This removes applications. Managed dotfile backups are unaffected.");
        Console.ResetColor();
        Console.WriteLine();

        if (!ReadYesNo("Uninstall exactly these applications? [y/N]", false))
        {
            Console.WriteLine("No applications were removed.");
            return 0;
        }

        int removed = 0;
        int failed = 0;
        foreach (string id in ids)
        {
            Dictionary<string, object> package = FindPackageById(manifest, id);
            if (package == null) continue;

            try
            {
                SetStartupRegistration(package, false);
            }
            catch
            {
            }
            SetStartupPreference(id, false);

            if (UninstallManagedPackage(package))
            {
                removed++;
                if (selection != null)
                    selection.Packages.RemoveAll(
                        x => String.Equals(x, id, StringComparison.OrdinalIgnoreCase));
            }
            else
            {
                failed++;
            }
        }

        if (selection != null)
            WriteInstallationSelection(selection);

        Console.WriteLine();
        Console.WriteLine("Uninstalled: " + removed.ToString(CultureInfo.InvariantCulture));
        Console.WriteLine("Failed / manual removal required: " + failed.ToString(CultureInfo.InvariantCulture));
        return failed == 0 ? 0 : 1;
    }

    static int SoftwareManager()
    {
        var items = new List<string>
        {
            "Install / reconcile selected software",
            "Startup applications",
            "Uninstall individual applications",
            "Disable all WGDot-managed startup (keep applications)",
            "Back"
        };

        while (true)
        {
            int choice = ReadGroupedChoice("software-startup", "Software / startup manager", items, 0, null);
            if (choice < 0 || choice == 4) return 0;

            if (choice == 0)
            {
                SoftwareReconcile();
                Pause();
            }
            else if (choice == 1)
            {
                StartupManager();
                Pause();
            }
            else if (choice == 2)
            {
                SoftwareUninstallManager();
                Pause();
            }
            else if (choice == 3)
            {
                DisableAllManagedStartup(true);
                Pause();
            }
        }
    }

    static void RestartPackageAfterWingetMutation(
        Dictionary<string, object> package)
    {
        if (package == null) return;

        string handler = GetString(package, "startupHandler");
        if (!String.Equals(handler, "glazewm", StringComparison.OrdinalIgnoreCase))
            return;

        if (ProcessIsRunning("glazewm"))
            return;

        string exe = FindGlazeWmExe();
        if (String.IsNullOrWhiteSpace(exe))
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("GlazeWM was updated, but its executable could not be found for restart.");
            Console.ResetColor();
            return;
        }

        string config = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".glzr",
            "glazewm",
            "config.yaml");
        StartDetachedProcess(exe, "start --config=" + Q(config));
        if (WaitForProcessState("glazewm", true, 5000))
            Console.WriteLine("Restarted GlazeWM after WinGet package maintenance.");
        else
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("GlazeWM package maintenance succeeded, but GlazeWM did not restart.");
            Console.ResetColor();
        }
    }

    static int SoftwareReconcile()
    {
        SourceContext source = ResolveDefaultSource();
        Dictionary<string, object> manifest = source.Manifest;
        InstallationSelection existing = ReadInstallationSelection();
        InstallationSelection selection = existing;

        if (selection == null)
        {
            selection = ConfigureInstallationSelection(manifest, null, true);
            if (selection == null) return 0;
        }
        else
        {
            int action = ReadSingleChoice(
                "Software selection",
                new List<string>
                {
                    "Reconcile current software selection",
                    "Edit software selection",
                    "Back"
                },
                0);
            if (action < 0 || action == 2) return 0;
            if (action == 1)
            {
                selection = ConfigureSoftwareSelection(manifest, existing);
                if (selection == null) return 0;
            }
        }

        int selectedCount = selection.Packages.Count;
        WriteTitle("Software reconciliation review");
        Console.WriteLine("Profile: " + selection.Scope);
        Console.WriteLine("Selected packages: " + selectedCount.ToString(CultureInfo.InvariantCulture));
        Console.WriteLine("Selected setup tweaks: " + selection.Tweaks.Count.ToString(CultureInfo.InvariantCulture));
        Console.WriteLine();
        Console.WriteLine("Only missing packages will be installed.");
        Console.WriteLine("Exact WinGet IDs are validated before install.");
        Console.WriteLine("Package installs and administrator-only setup are grouped behind one elevation request.");
        Console.WriteLine("Browser and user-level configuration returns to the normal unelevated WGDot process.");
        Console.WriteLine("No global upgrade command is used.");
        Console.WriteLine();

        if (!ReadYesNo("Install/reconcile this software selection? [y/N]", false))
        {
            Console.WriteLine("No software changes were made.");
            return 0;
        }

        EnsureWingetAvailable();

        var wanted = new HashSet<string>(selection.Packages, StringComparer.OrdinalIgnoreCase);
        var installIds = new List<string>();
        var installedExistingIds = new List<string>();
        var upgradeIds = new List<string>();
        var officialPagePending = new List<Dictionary<string, object>>();
        var portableGitHubPending = new List<Dictionary<string, object>>();
        var fontGitHubPending = new List<Dictionary<string, object>>();
        int installed = 0;
        int already = 0;
        int unavailable = 0;
        int failed = 0;
        int upgraded = 0;
        int reinstalled = 0;
        var failureDetails = new List<string>();

        Console.WriteLine();
        Console.WriteLine("Reading installed WinGet package state...");
        ProcResult installedSnapshot = RunWithTimeout(
            "winget.exe",
            "list --source winget --accept-source-agreements --disable-interactivity",
            null,
            WingetPreflightTimeoutMs);
        if (installedSnapshot.TimedOut)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("WinGet stopped responding while reading installed packages.");
            Console.WriteLine("WGDot stopped before starting the elevated install batch.");
            Console.ResetColor();
            return 1;
        }
        if (installedSnapshot.ExitCode != 0)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("WinGet could not read installed package state: " + LastUsefulLine(installedSnapshot.StdErr));
            Console.WriteLine("WGDot stopped before starting the elevated install batch.");
            Console.ResetColor();
            return 1;
        }

        foreach (object rawPackage in GetList(manifest, "packages"))
        {
            var package = AsDictionary(rawPackage);
            string id = GetString(package, "id");
            if (!wanted.Contains(id)) continue;

            Console.WriteLine();
            Console.WriteLine("Checking " + id + "...");

            if (IsOfficialGitHubPortablePackage(package))
            {
                if (IsOfficialGitHubPortablePackageInstalled(package))
                {
                    Console.WriteLine("Already installed.");
                    already++;
                }
                else
                {
                    Console.WriteLine("Official GitHub portable source selected.");
                    portableGitHubPending.Add(package);
                }
                continue;
            }

            if (IsOfficialGitHubFontArchivePackage(package))
            {
                if (IsOfficialGitHubFontArchivePackageInstalled(package))
                {
                    Console.WriteLine("Already installed.");
                    already++;
                }
                else
                {
                    Console.WriteLine("Official GitHub font archive selected.");
                    fontGitHubPending.Add(package);
                }
                continue;
            }

            if (IsOfficialGitHubArchiveDriverPackage(package))
            {
                if (IsOfficialGitHubArchiveDriverPackageInstalled(package))
                {
                    Console.WriteLine("Already installed.");
                    already++;
                }
                else
                {
                    Console.WriteLine("Official GitHub driver archive selected.");
                    installIds.Add(id);
                }
                continue;
            }

            if (IsOfficialGitHubPackage(package))
            {
                string installedName = GetString(package, "installedName");
                ProcResult githubList = RunWithTimeout(
                    "winget.exe",
                    "list --name " + Q(installedName) + " --exact --disable-interactivity",
                    null,
                    WingetPreflightTimeoutMs);

                bool githubInstalled =
                    !githubList.TimedOut &&
                    (githubList.StdOut ?? "").IndexOf(installedName, StringComparison.OrdinalIgnoreCase) >= 0;

                if (githubInstalled)
                {
                    Console.WriteLine("Already installed.");
                    already++;
                }
                else
                {
                    Console.WriteLine("Official GitHub source selected.");
                    installIds.Add(id);
                }
                continue;
            }

            if (IsOfficialPagePackage(package))
            {
                string installedName = GetString(package, "installedName");
                ProcResult manualList = RunWithTimeout(
                    "winget.exe",
                    "list --name " + Q(installedName) + " --exact --disable-interactivity",
                    null,
                    WingetPreflightTimeoutMs);

                bool manualInstalled =
                    !manualList.TimedOut &&
                    (manualList.StdOut ?? "").IndexOf(installedName, StringComparison.OrdinalIgnoreCase) >= 0;

                if (manualInstalled)
                {
                    Console.WriteLine("Already installed.");
                    already++;
                }
                else
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine("WinGet cannot install this package; official download page will be offered after reconciliation.");
                    Console.ResetColor();
                    officialPagePending.Add(package);
                }
                continue;
            }

            bool isInstalled =
                (installedSnapshot.StdOut ?? "").IndexOf(id, StringComparison.OrdinalIgnoreCase) >= 0;
            if (isInstalled)
            {
                Console.WriteLine("Already installed.");
                already++;
                installedExistingIds.Add(id);
                continue;
            }

            Console.WriteLine("Validating exact WinGet package ID...");
            ProcResult show = RunWithTimeout(
                "winget.exe",
                "show --id " + Q(id) + " --exact --source winget --accept-source-agreements --disable-interactivity",
                null,
                WingetPreflightTimeoutMs);
            if (show.TimedOut)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine("WinGet stopped responding while validating " + id + ".");
                Console.WriteLine("WGDot stopped before starting the elevated install batch.");
                Console.ResetColor();
                return 1;
            }
            if (show.ExitCode != 0)
            {
                string fallbackRepo = GetString(package, "fallbackGitHubRepo");
                string fallbackAssetRegex = GetString(package, "fallbackAssetRegex");
                if (!String.IsNullOrWhiteSpace(fallbackRepo) &&
                    !String.IsNullOrWhiteSpace(fallbackAssetRegex))
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine("Exact WinGet ID unavailable; approved upstream fallback will be handled in the elevated batch for " + id + ".");
                    Console.ResetColor();
                    installIds.Add(id);
                    continue;
                }

                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine("Unavailable by exact WinGet ID; skipped: " + id);
                Console.ResetColor();
                unavailable++;
                continue;
            }

            installIds.Add(id);
        }

        if (ReadYesNo("Check selected installed packages for upgrades now? [y/N]", false))
        {
            Console.WriteLine();
            Console.WriteLine(
                "Checking " +
                installedExistingIds.Count.ToString(CultureInfo.InvariantCulture) +
                " installed packages for available upgrades...");
            int upgradeCheckIndex = 0;

            foreach (string id in installedExistingIds)
            {
                upgradeCheckIndex++;
                Console.WriteLine(
                    "[" +
                    upgradeCheckIndex.ToString(CultureInfo.InvariantCulture) +
                    "/" +
                    installedExistingIds.Count.ToString(CultureInfo.InvariantCulture) +
                    "] Checking " + id + "...");

                ProcResult upgradeCheck = RunWithTimeout(
                    "winget.exe",
                    "list --id " + Q(id) + " --exact --upgrade-available --source winget --accept-source-agreements --disable-interactivity",
                    null,
                    WingetPreflightTimeoutMs);

                if (upgradeCheck.TimedOut)
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine("WinGet upgrade check timed out for " + id + "; skipping its upgrade check.");
                    Console.ResetColor();
                    continue;
                }

                bool upgradeAvailable = (upgradeCheck.StdOut ?? "").IndexOf(id, StringComparison.OrdinalIgnoreCase) >= 0;
                if (!upgradeAvailable) continue;

                if (ReadYesNo("Upgrade " + id + "? [y/N]", false))
                    upgradeIds.Add(id);
            }
        }

        List<string> adminTweakIds = selection.Tweaks
            .Where(TweakRunsInElevatedBatch)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        bool firefoxPolicyConfigured = selection.BrowserOptionsConfigured;
        List<string> firefoxInstallUrls = firefoxPolicyConfigured
            ? GetDesiredFirefoxExtensionInstallUrls(manifest, selection)
            : new List<string>();
        bool firefoxPolicyNeedsMutation = false;
        if (firefoxPolicyConfigured)
        {
            try
            {
                firefoxPolicyNeedsMutation =
                    FirefoxExtensionInstallPolicyNeedsMutation(firefoxInstallUrls);
            }
            catch (UnauthorizedAccessException)
            {
                // A policy ACL can deny the normal token even for HKCU.
                // Let the already-bounded elevated worker handle it.
                firefoxPolicyNeedsMutation = true;
            }
        }

        if (installIds.Count > 0 || upgradeIds.Count > 0 || adminTweakIds.Count > 0 || firefoxPolicyNeedsMutation)
        {
            string planPath = Path.Combine(
                StateRoot,
                "software-elevated-" + Guid.NewGuid().ToString("N") + ".json");
            string resultPath = planPath + ".result";
            var plan = new Dictionary<string, object>();
            plan["sourceRevision"] = source.Revision;
            plan["packageIds"] = installIds;
            plan["upgradeIds"] = upgradeIds;
            plan["adminTweakIds"] = adminTweakIds;
            plan["firefoxPolicyConfigured"] = firefoxPolicyConfigured;
            plan["firefoxInstallUrls"] = firefoxInstallUrls;
            WriteJson(planPath, plan);
            string planSha256 = NormalizeSha256(
                Sha256OrNull(planPath),
                "WGDot elevated software plan digest");

            Dictionary<string, object> workerResult = null;
            int workerExitCode = 1;
            try
            {
                Console.WriteLine();
                if (!IsAdministrator())
                {
                    Console.ForegroundColor = ConsoleColor.Cyan;
                    Console.WriteLine("WGDot will request administrator approval once for this software batch.");
                    Console.ResetColor();
                }

                Console.WriteLine(
                    "Starting software batch: " +
                    installIds.Count.ToString(CultureInfo.InvariantCulture) +
                    " install(s), " +
                    upgradeIds.Count.ToString(CultureInfo.InvariantCulture) +
                    " upgrade(s), " +
                    adminTweakIds.Count.ToString(CultureInfo.InvariantCulture) +
                    " administrator tweak(s).");
                Console.WriteLine(
                    "Package downloads/installers can take several minutes; WGDot will print each stage as it starts.");

                workerExitCode = IsAdministrator()
                    ? RunSoftwareElevatedPlan(planPath, planSha256)
                    : RunElevatedSelfWithExitCode("software-elevated --plan " + Q(planPath) + " --plan-sha256 " + Q(planSha256));

                Console.WriteLine("Administrator software batch finished. Reading results...");
                workerResult = ReadJson(resultPath);
                if (workerResult == null)
                    throw new Exception("WGDot elevated software worker did not return a result.");
            }
            finally
            {
                SafeDeleteFile(planPath);
                SafeDeleteFile(resultPath);
            }

            List<string> workerInstalled = GetStringList(workerResult, "installedIds");
            installed += workerInstalled.Count;
            already += GetStringList(workerResult, "alreadyIds").Count;
            unavailable += GetStringList(workerResult, "unavailableIds").Count;
            upgraded += GetStringList(workerResult, "upgradedIds").Count;
            reinstalled += GetStringList(workerResult, "reinstalledIds").Count;

            int workerFailures =
                GetStringList(workerResult, "failedIds").Count +
                GetStringList(workerResult, "upgradeFailedIds").Count +
                GetStringList(workerResult, "adminTweakFailedIds").Count;
            if (!String.IsNullOrWhiteSpace(GetString(workerResult, "browserPolicyError")))
                workerFailures++;
            if (!String.IsNullOrWhiteSpace(GetString(workerResult, "fatalError")))
                workerFailures++;
            if (workerExitCode != 0 && workerFailures == 0)
                workerFailures++;
            failed += workerFailures;
            failureDetails.AddRange(GetStringList(workerResult, "failureDetails"));

            foreach (string id in workerInstalled
                .Concat(GetStringList(workerResult, "reinstalledIds"))
                .Distinct(StringComparer.OrdinalIgnoreCase))
            {
                Dictionary<string, object> package = FindPackageById(manifest, id);
                if (package != null)
                    RunPackagePostInstall(package);
            }

            foreach (string id in GetStringList(workerResult, "restartAfterMutationIds")
                .Distinct(StringComparer.OrdinalIgnoreCase))
            {
                Dictionary<string, object> package = FindPackageById(manifest, id);
                RestartPackageAfterWingetMutation(package);
            }
        }

        foreach (Dictionary<string, object> package in portableGitHubPending)
        {
            string id = GetString(package, "id");
            try
            {
                if (InstallGitHubPortablePackage(package))
                {
                    installed++;
                    RunPackagePostInstall(package);
                }
                else
                {
                    failed++;
                    failureDetails.Add("Official GitHub portable install failed: " + id);
                }
            }
            catch (Exception ex)
            {
                failed++;
                failureDetails.Add("Official GitHub portable install failed for " + id + ": " + ex.Message);
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine("Portable install failed for " + id + ": " + ex.Message);
                Console.ResetColor();
            }
        }

        foreach (Dictionary<string, object> package in fontGitHubPending)
        {
            string id = GetString(package, "id");
            try
            {
                if (InstallGitHubFontArchivePackage(package))
                    installed++;
                else
                {
                    failed++;
                    failureDetails.Add("Official GitHub font archive install failed: " + id);
                }
            }
            catch (Exception ex)
            {
                failed++;
                failureDetails.Add("Official GitHub font archive install failed for " + id + ": " + ex.Message);
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine("Font install failed for " + id + ": " + ex.Message);
                Console.ResetColor();
            }
        }

        try
        {
            ApplyBrowserConfiguration(manifest, selection, false);
        }
        catch (Exception ex)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("Browser configuration failed: " + ex.Message);
            Console.ResetColor();
            failureDetails.Add("Browser configuration: " + ex.Message);
            failed++;
        }

        ApplySelectedInstallTweaks(manifest, selection);
        selection.Tweaks = selection.Tweaks
            .Where(id => !IsActionOnlyTweak(manifest, id))
            .ToList();
        selection.TweaksConfigured = true;
        WriteInstallationSelection(selection);
        ApplyStartupDefaultsForSelection(manifest, selection);

        if (officialPagePending.Count > 0)
        {
            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("Manual official-source applications:");
            Console.ResetColor();

            foreach (Dictionary<string, object> package in officialPagePending)
            {
                string name = GetString(package, "name");
                string url = GetString(package, "officialPageUrl");
                Console.WriteLine("  - " + name + ": WinGet installation is unavailable.");

                if (ReadYesNo("Open the official " + name + " download page now? [y/N]", false))
                {
                    var psi = new ProcessStartInfo();
                    psi.FileName = url;
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                }
            }
        }

        Console.WriteLine();
        Console.WriteLine("Software reconciliation complete.");
        Console.WriteLine("Installed: " + installed.ToString(CultureInfo.InvariantCulture));
        Console.WriteLine("Already installed: " + already.ToString(CultureInfo.InvariantCulture));
        Console.WriteLine("Upgraded: " + upgraded.ToString(CultureInfo.InvariantCulture));
        Console.WriteLine("Reinstalled after failed upgrade: " + reinstalled.ToString(CultureInfo.InvariantCulture));
        Console.WriteLine("Unavailable exact IDs: " + unavailable.ToString(CultureInfo.InvariantCulture));
        Console.WriteLine("Install/setup failures: " + failed.ToString(CultureInfo.InvariantCulture));
        Console.WriteLine("Manual official installs pending: " + officialPagePending.Count.ToString(CultureInfo.InvariantCulture));

        if (failureDetails.Count > 0)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine();
            Console.WriteLine("Failure details:");
            foreach (string detail in failureDetails.Distinct(StringComparer.OrdinalIgnoreCase))
                Console.WriteLine("  - " + detail);
            Console.ResetColor();
        }

        OfferGpuDriverRecommendations();

        return failed == 0 ? 0 : 1;
    }

    static bool IsContinueInstallationConfirmationKey(ConsoleKey key)
    {
        return
            key == ConsoleKey.N ||
            key == ConsoleKey.Enter ||
            key == ConsoleKey.UpArrow ||
            key == ConsoleKey.DownArrow ||
            key == ConsoleKey.PageUp ||
            key == ConsoleKey.PageDown ||
            key == ConsoleKey.Home ||
            key == ConsoleKey.End;
    }

    static bool ConfirmQuitInstallationSelection()
    {
        WriteTitle("Installation setup");
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine("Quit the installer and discard the current selection changes?");
        Console.ResetColor();
        Console.WriteLine();
        Console.WriteLine("Y: quit");
        Console.WriteLine("N/Enter: keep configuring");
        Console.WriteLine("Up/Down: keep configuring and return to the current menu");
        Console.WriteLine();

        while (true)
        {
            ConsoleKey key = Console.ReadKey(true).Key;
            if (key == ConsoleKey.Y) return true;
            if (IsContinueInstallationConfirmationKey(key)) return false;

            // Deliberately ignore repeated Q/Esc presses. The user must make
            // an explicit Y/N-style decision after reaching the quit guard.
        }
    }

    static InstallationSelection ConfigureInstallationSelection(
        Dictionary<string, object> manifest,
        InstallationSelection existing,
        bool includePackages)
    {
        int scopeIndex = existing != null &&
            String.Equals(existing.Scope, "work", StringComparison.OrdinalIgnoreCase)
            ? 1
            : 0;
        string scope = scopeIndex == 1 ? "work" : "normal";

        int glazeIndex = existing != null
            ? (String.Equals(existing.GlazeProfile, "work", StringComparison.OrdinalIgnoreCase) ? 1 : 0)
            : (scope == "work" ? 1 : 0);

        List<ChoiceItem> componentChoices = null;
        List<ChoiceItem> packageChoices = null;
        List<ChoiceItem> tweakChoices = null;
        Dictionary<string, List<string>> browserOptions = null;

        int step = 0;
        while (true)
        {
            if (step == 0)
            {
                int nextScopeIndex = ReadSingleChoice(
                    "Choose installation profile",
                    new List<string> { "Normal / personal PC", "Work PC" },
                    scopeIndex);

                if (nextScopeIndex < 0)
                {
                    if (ConfirmQuitInstallationSelection()) return null;
                    continue;
                }

                string nextScope = nextScopeIndex == 1 ? "work" : "normal";
                bool scopeChanged = !String.Equals(
                    scope,
                    nextScope,
                    StringComparison.OrdinalIgnoreCase);

                scopeIndex = nextScopeIndex;
                scope = nextScope;

                if (scopeChanged)
                {
                    componentChoices = null;
                    packageChoices = null;
                    tweakChoices = null;
                    browserOptions = null;

                    if (existing == null)
                        glazeIndex = scope == "work" ? 1 : 0;
                }

                step = 1;
                continue;
            }

            if (step == 1)
            {
                int nextGlazeIndex = ReadSingleChoice(
                    "Which GlazeWM config created by dillacorn do you want to use?",
                    new List<string> { "Normal", "Work" },
                    glazeIndex);

                if (nextGlazeIndex < 0)
                {
                    step = 0;
                    continue;
                }

                glazeIndex = nextGlazeIndex;
                step = 2;
                continue;
            }

            if (step == 2)
            {
                if (componentChoices == null)
                    componentChoices = BuildComponentChoices(manifest, scope, existing);

                List<ChoiceItem> editedComponents =
                    ReadMultiChoice("Managed components", componentChoices);
                if (editedComponents == null)
                {
                    step = 1;
                    continue;
                }

                componentChoices = editedComponents;

                if (!includePackages)
                {
                    var result = new InstallationSelection();
                    result.Scope = scope;
                    result.GlazeProfile = glazeIndex == 1 ? "work" : "normal";
                    result.Components = componentChoices
                        .Where(x => x.Selected)
                        .Select(x => x.Id)
                        .ToList();

                    if (existing != null)
                    {
                        result.Packages = new List<string>(existing.Packages);
                        result.BrowserOptions = new Dictionary<string, List<string>>(
                            existing.BrowserOptions,
                            StringComparer.OrdinalIgnoreCase);
                        result.BrowserOptionsConfigured = existing.BrowserOptionsConfigured;
                        result.Tweaks = existing.TweaksConfigured
                            ? new List<string>(existing.Tweaks)
                            : GetDefaultTweakIds(manifest, scope);
                    }
                    else
                    {
                        foreach (ChoiceItem item in BuildPackageChoices(manifest, scope, null))
                            if (item.Selected) result.Packages.Add(item.Id);
                        result.BrowserOptions = BuildBrowserOptionSelection(manifest, scope, null);
                        result.BrowserOptionsConfigured = false;
                        result.Tweaks = GetDefaultTweakIds(manifest, scope);
                    }

                    result.TweaksConfigured = true;
                    return result;
                }

                step = 3;
                continue;
            }

            if (step == 3)
            {
                if (browserOptions == null)
                    browserOptions = BuildBrowserOptionSelection(manifest, scope, existing);
                if (packageChoices == null)
                    packageChoices = BuildPackageChoices(manifest, scope, existing);

                List<ChoiceItem> editedPackages = ReadPackageChoicesByCategory(
                    "Software to install / reconcile",
                    packageChoices,
                    manifest,
                    scope,
                    browserOptions);

                if (editedPackages == null)
                {
                    step = 2;
                    continue;
                }

                packageChoices = editedPackages;
                step = 4;
                continue;
            }

            if (step == 4)
            {
                if (tweakChoices == null)
                    tweakChoices = BuildTweakChoices(manifest, scope, existing, true);

                List<ChoiceItem> editedTweaks =
                    ReadMultiChoice("Windows tweaks / integrations", tweakChoices);
                if (editedTweaks == null)
                {
                    step = 3;
                    continue;
                }

                tweakChoices = editedTweaks;

                var result = new InstallationSelection();
                result.Scope = scope;
                result.GlazeProfile = glazeIndex == 1 ? "work" : "normal";
                result.Components = componentChoices
                    .Where(x => x.Selected)
                    .Select(x => x.Id)
                    .ToList();
                result.Packages = packageChoices
                    .Where(x => x.Selected)
                    .Select(x => x.Id)
                    .ToList();
                result.BrowserOptions = browserOptions;
                result.BrowserOptionsConfigured = true;
                result.Tweaks = tweakChoices
                    .Where(x => x.Selected)
                    .Select(x => x.Id)
                    .ToList();
                result.TweaksConfigured = true;
                return result;
            }

            throw new Exception("Unknown installation selection step.");
        }
    }

    static InstallationSelection ConfigureSoftwareSelection(
        Dictionary<string, object> manifest,
        InstallationSelection existing)
    {
        var result = new InstallationSelection();
        result.Scope = existing.Scope;
        result.GlazeProfile = existing.GlazeProfile;
        result.Components = new List<string>(existing.Components);
        result.Tweaks = existing.TweaksConfigured
            ? new List<string>(existing.Tweaks)
            : GetDefaultTweakIds(manifest, existing.Scope);
        result.TweaksConfigured = true;

        var browserOptions = BuildBrowserOptionSelection(manifest, existing.Scope, existing);
        var choices = BuildPackageChoices(manifest, existing.Scope, existing);

        while (true)
        {
            List<ChoiceItem> edited = ReadPackageChoicesByCategory(
                "Software to install / reconcile",
                choices,
                manifest,
                existing.Scope,
                browserOptions);

            if (edited != null)
            {
                choices = edited;
                result.Packages = choices
                    .Where(x => x.Selected)
                    .Select(x => x.Id)
                    .ToList();
                result.BrowserOptions = browserOptions;
                result.BrowserOptionsConfigured = true;
                return result;
            }

            if (ConfirmQuitInstallationSelection())
                return null;

            // N/Enter/arrow input at the quit guard means the user wants to
            // continue editing. Reopen the same selection with all changes kept.
        }
    }

    static List<ChoiceItem> BuildComponentChoices(
        Dictionary<string, object> manifest,
        string scope,
        InstallationSelection existing)
    {
        var existingSet = existing == null
            ? null
            : new HashSet<string>(existing.Components, StringComparer.OrdinalIgnoreCase);

        var choices = new List<ChoiceItem>();
        foreach (object raw in GetList(manifest, "components"))
        {
            var component = AsDictionary(raw);
            string id = GetString(component, "id");
            bool selected = existingSet != null
                ? existingSet.Contains(id)
                : (scope == "work" ? GetBool(component, "defaultWork") : GetBool(component, "defaultNormal"));

            choices.Add(new ChoiceItem
            {
                Id = id,
                Label = GetString(component, "name"),
                Selected = selected
            });
        }
        return choices;
    }

    static List<ChoiceItem> BuildPackageChoices(
        Dictionary<string, object> manifest,
        string scope,
        InstallationSelection existing)
    {
        var existingSet = existing == null
            ? null
            : new HashSet<string>(existing.Packages, StringComparer.OrdinalIgnoreCase);

        var choices = new List<ChoiceItem>();
        foreach (object raw in GetList(manifest, "packages"))
        {
            var package = AsDictionary(raw);
            string id = GetString(package, "id");
            bool selected = existingSet != null
                ? existingSet.Contains(id)
                : (scope == "work" ? GetBool(package, "defaultWork") : GetBool(package, "defaultNormal"));

            string category = GetString(package, "category");
            string name = GetString(package, "name");
            choices.Add(new ChoiceItem
            {
                Id = id,
                Label = name,
                Category = category,
                Selected = selected
            });
        }
        return choices;
    }

    static InstallationSelection ReadInstallationSelection()
    {
        var state = ReadJson(InstallStatePath);
        if (state == null) return null;

        var result = new InstallationSelection();
        result.Scope = GetString(state, "scope");
        result.GlazeProfile = GetString(state, "glazewmProfile");
        result.Components = GetStringList(state, "components");
        result.Packages = GetStringList(state, "packages");
        result.Tweaks = GetStringList(state, "tweaks");
        // One-time selection migration from retired software/desktop integrations.
        // Preserve existing installations, but stop carrying retired package/tweak
        // selections forward into the current installer/updater state.
        result.Packages.RemoveAll(x => String.Equals(x, "Flow-Launcher.Flow-Launcher", StringComparison.OrdinalIgnoreCase));
        result.Packages.RemoveAll(x => String.Equals(x, "Alexx2000.DoubleCommander", StringComparison.OrdinalIgnoreCase));
        result.Tweaks.RemoveAll(x => String.Equals(x, "flow-launcher-alt-p", StringComparison.OrdinalIgnoreCase));
        result.Tweaks.RemoveAll(x =>
            String.Equals(x, "eartrumpet-mixer-alt-v", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(x, "eartrumpet-mixer-super-v", StringComparison.OrdinalIgnoreCase));

        // These integrations no longer belong in the interactive setup-tweak
        // menu. Retire stale remembered selections while keeping their runtime
        // implementation available for bounded rollback/migration.
        result.Tweaks.RemoveAll(x =>
            String.Equals(x, "disable-printscreen-snipping", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(x, "disable-windows-shell-hotkeys", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(x, "oops-all-links-cursor", StringComparison.OrdinalIgnoreCase));

        int savedTweakDefaultsVersion = GetInt(state, "tweakDefaultsVersion");
        if (savedTweakDefaultsVersion < CurrentTweakDefaultsVersion)
        {
            // Preference-sensitive items used to be sticky from older WGDot
            // selections. Clear them once so the new default-OFF policy is
            // visible on existing installs. After the migrated selection is
            // saved, users may explicitly re-enable any of them and that
            // choice remains persistent.
            string[] resetOnce =
            {
                "disable-enhanced-pointer-precision",
                "disable-snap-assist",
                "disable-remote-assistance",
                "enable-windows-sudo",
                "reduce-visual-effects",
                "classic-context-menu"
            };
            result.Tweaks.RemoveAll(x =>
                resetOnce.Contains(x, StringComparer.OrdinalIgnoreCase));
        }
        result.TweakDefaultsVersion = CurrentTweakDefaultsVersion;
        result.TweaksConfigured = state.ContainsKey("tweaks");
        result.BrowserOptions = ReadBrowserOptionsState(state);
        result.BrowserOptionsConfigured = state.ContainsKey("browserOptions");

        if (String.IsNullOrWhiteSpace(result.Scope) ||
            String.IsNullOrWhiteSpace(result.GlazeProfile) ||
            result.Components.Count == 0)
            return null;

        return result;
    }

    static void WriteInstallationSelection(InstallationSelection selection)
    {
        var state = new Dictionary<string, object>();
        state["scope"] = selection.Scope;
        state["glazewmProfile"] = selection.GlazeProfile;
        state["components"] = selection.Components.ToArray();
        state["packages"] = selection.Packages.ToArray();
        state["tweaks"] = selection.Tweaks.ToArray();
        state["tweakDefaultsVersion"] = selection.TweakDefaultsVersion;
        if (selection.BrowserOptionsConfigured)
        {
            var browserOptions = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, List<string>> pair in selection.BrowserOptions)
                browserOptions[pair.Key] = pair.Value.ToArray();
            state["browserOptions"] = browserOptions;
        }
        state["configuredAt"] = DateTime.UtcNow.ToString("o");
        WriteJson(InstallStatePath, state);
    }


    static Dictionary<string, List<string>> ReadBrowserOptionsState(Dictionary<string, object> state)
    {
        var result = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        if (state == null || !state.ContainsKey("browserOptions")) return result;

        Dictionary<string, object> map = GetDictionary(state, "browserOptions");
        foreach (KeyValuePair<string, object> pair in map)
        {
            var wrapper = new Dictionary<string, object>();
            wrapper["items"] = pair.Value;
            result[pair.Key] = GetStringList(wrapper, "items");
        }
        return result;
    }

    static Dictionary<string, object> GetBrowserDefinition(
        Dictionary<string, object> manifest,
        string packageId)
    {
        foreach (object raw in GetList(manifest, "browserOptions"))
        {
            var browser = AsDictionary(raw);
            if (String.Equals(GetString(browser, "packageId"), packageId, StringComparison.OrdinalIgnoreCase))
                return browser;
        }
        return null;
    }

    static Dictionary<string, List<string>> BuildBrowserOptionSelection(
        Dictionary<string, object> manifest,
        string scope,
        InstallationSelection existing)
    {
        var result = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        if (existing != null && existing.BrowserOptionsConfigured)
        {
            foreach (KeyValuePair<string, List<string>> pair in existing.BrowserOptions)
                result[pair.Key] = new List<string>(pair.Value);
        }

        foreach (object rawBrowser in GetList(manifest, "browserOptions"))
        {
            var browser = AsDictionary(rawBrowser);
            string packageId = GetString(browser, "packageId");
            if (String.IsNullOrWhiteSpace(packageId) || result.ContainsKey(packageId)) continue;

            var defaults = new List<string>();
            foreach (object rawOption in GetList(browser, "options"))
            {
                var option = AsDictionary(rawOption);
                bool selected = scope == "work"
                    ? GetBool(option, "defaultWork")
                    : GetBool(option, "defaultNormal");
                if (selected) defaults.Add(GetString(option, "id"));
            }
            result[packageId] = defaults;
        }

        return result;
    }

    static List<ChoiceItem> BuildTweakChoices(
        Dictionary<string, object> manifest,
        string scope,
        InstallationSelection existing,
        bool includeActionOnly)
    {
        var existingSet = existing != null && existing.TweaksConfigured
            ? new HashSet<string>(existing.Tweaks, StringComparer.OrdinalIgnoreCase)
            : null;

        var choices = new List<ChoiceItem>();
        foreach (object raw in GetList(manifest, "tweaks"))
        {
            var tweak = AsDictionary(raw);
            string id = GetString(tweak, "id");
            bool actionOnly = GetBool(tweak, "actionOnly");
            bool hiddenFromMenu = GetBool(tweak, "hiddenFromMenu");
            if (hiddenFromMenu) continue;
            if (actionOnly && !includeActionOnly) continue;

            bool selected = actionOnly
                ? false
                : (existingSet != null
                    ? existingSet.Contains(id)
                    : (scope == "work" ? GetBool(tweak, "defaultWork") : GetBool(tweak, "defaultNormal")));

            choices.Add(new ChoiceItem
            {
                Id = id,
                Label = GetString(tweak, "name") + " [" + GetString(tweak, "category") + "]",
                Selected = selected
            });
        }
        return choices;
    }

    static List<string> GetDefaultTweakIds(Dictionary<string, object> manifest, string scope)
    {
        var result = new List<string>();
        foreach (object raw in GetList(manifest, "tweaks"))
        {
            var tweak = AsDictionary(raw);
            if (GetBool(tweak, "actionOnly") || GetBool(tweak, "hiddenFromMenu")) continue;
            bool selected = scope == "work" ? GetBool(tweak, "defaultWork") : GetBool(tweak, "defaultNormal");
            if (selected) result.Add(GetString(tweak, "id"));
        }
        return result;
    }

    static bool IsActionOnlyTweak(Dictionary<string, object> manifest, string id)
    {
        foreach (object raw in GetList(manifest, "tweaks"))
        {
            var tweak = AsDictionary(raw);
            if (String.Equals(GetString(tweak, "id"), id, StringComparison.OrdinalIgnoreCase))
                return GetBool(tweak, "actionOnly");
        }
        return false;
    }


    static bool IsSafeMode()
    {
        return !String.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SAFEBOOT_OPTION"));
    }

    static bool HasPendingGpuSafeModeCleanup()
    {
        var state = ReadJson(GpuStatePath);
        return state != null &&
            String.Equals(GetString(state, "phase"), "safe-mode-pending", StringComparison.OrdinalIgnoreCase);
    }

    static string GpuVendorLabel(string vendor)
    {
        if (String.Equals(vendor, "amd", StringComparison.OrdinalIgnoreCase)) return "AMD";
        if (String.Equals(vendor, "nvidia", StringComparison.OrdinalIgnoreCase)) return "NVIDIA";
        if (String.Equals(vendor, "intel", StringComparison.OrdinalIgnoreCase)) return "Intel";
        return String.IsNullOrWhiteSpace(vendor) ? "Unknown" : vendor;
    }

    static bool IsKnownGpuVendor(string vendor)
    {
        return
            String.Equals(vendor, "amd", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(vendor, "nvidia", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(vendor, "intel", StringComparison.OrdinalIgnoreCase);
    }

    static string ClassifyGpuHardwareVendor(string hardwareId)
    {
        string value = (hardwareId ?? "").ToUpperInvariant();
        if (value.Contains("VEN_1002")) return "amd";
        if (value.Contains("VEN_10DE")) return "nvidia";
        if (value.Contains("VEN_8086")) return "intel";
        return "";
    }

    static string ClassifyGpuDriverProvider(string provider)
    {
        string value = provider ?? "";
        if (value.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0) return "nvidia";
        if (value.IndexOf("Advanced Micro Devices", StringComparison.OrdinalIgnoreCase) >= 0 ||
            Regex.IsMatch(value, @"(^|\W)AMD(\W|$)", RegexOptions.IgnoreCase))
            return "amd";
        if (value.IndexOf("Intel", StringComparison.OrdinalIgnoreCase) >= 0) return "intel";
        if (value.IndexOf("Microsoft", StringComparison.OrdinalIgnoreCase) >= 0) return "microsoft";
        return "";
    }

    static string ReadSetupDeviceProperty(
        IntPtr deviceInfoSet,
        ref SP_DEVINFO_DATA deviceInfo,
        uint property)
    {
        byte[] buffer = new byte[8192];
        uint regType;
        uint required;
        if (!SetupDiGetDeviceRegistryProperty(
                deviceInfoSet,
                ref deviceInfo,
                property,
                out regType,
                buffer,
                (uint)buffer.Length,
                out required))
            return "";

        int length = (int)Math.Min((uint)buffer.Length, required);
        if (length <= 0) return "";
        string value = Encoding.Unicode.GetString(buffer, 0, length).TrimEnd('\0');
        int separator = value.IndexOf('\0');
        if (separator >= 0) value = value.Substring(0, separator);
        return value.Trim();
    }

    static List<GpuAdapterInfo> DetectGpuAdapters()
    {
        var result = new List<GpuAdapterInfo>();
        Guid displayClass = new Guid("4d36e968-e325-11ce-bfc1-08002be10318");
        IntPtr set = SetupDiGetClassDevs(ref displayClass, null, IntPtr.Zero, DigcfPresent);
        if (set == InvalidHandleValue) return result;

        try
        {
            for (uint index = 0; ; index++)
            {
                var info = new SP_DEVINFO_DATA();
                info.cbSize = Marshal.SizeOf(typeof(SP_DEVINFO_DATA));
                if (!SetupDiEnumDeviceInfo(set, index, ref info))
                    break;

                string hardwareId = ReadSetupDeviceProperty(set, ref info, SpdrpHardwareId);
                string vendor = ClassifyGpuHardwareVendor(hardwareId);
                string name = ReadSetupDeviceProperty(set, ref info, SpdrpFriendlyName);
                if (String.IsNullOrWhiteSpace(name))
                    name = ReadSetupDeviceProperty(set, ref info, SpdrpDeviceDesc);

                string manufacturer = ReadSetupDeviceProperty(set, ref info, SpdrpMfg);
                string driverKey = ReadSetupDeviceProperty(set, ref info, SpdrpDriver);
                string provider = "";
                string version = "";
                string driverDesc = "";

                if (!String.IsNullOrWhiteSpace(driverKey))
                {
                    using (RegistryKey key = Registry.LocalMachine.OpenSubKey(
                        @"SYSTEM\CurrentControlSet\Control\Class\" + driverKey,
                        false))
                    {
                        if (key != null)
                        {
                            provider = Convert.ToString(key.GetValue("ProviderName", ""));
                            version = Convert.ToString(key.GetValue("DriverVersion", ""));
                            driverDesc = Convert.ToString(key.GetValue("DriverDesc", ""));
                        }
                    }
                }

                if (String.IsNullOrWhiteSpace(name)) name = driverDesc;
                if (String.IsNullOrWhiteSpace(name)) name = "(unnamed display adapter)";

                result.Add(new GpuAdapterInfo
                {
                    Vendor = vendor,
                    Name = name,
                    HardwareId = hardwareId,
                    Manufacturer = manufacturer,
                    DriverProvider = provider,
                    DriverVendor = ClassifyGpuDriverProvider(provider),
                    DriverVersion = version,
                    DriverKey = driverKey
                });
            }
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(set);
        }

        return result;
    }

    static HashSet<string> GetPhysicalGpuVendors(List<GpuAdapterInfo> adapters)
    {
        return new HashSet<string>(
            adapters
                .Where(x => IsKnownGpuVendor(x.Vendor))
                .Select(x => x.Vendor),
            StringComparer.OrdinalIgnoreCase);
    }

    static HashSet<string> GetInstalledDisplayDriverPackageVendors()
    {
        var vendors = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        ProcResult result = Run("pnputil.exe", "/enum-drivers /class Display", null);
        if (result.ExitCode != 0) return vendors;

        string text = result.StdOut ?? "";
        if (text.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0)
            vendors.Add("nvidia");
        if (text.IndexOf("Advanced Micro Devices", StringComparison.OrdinalIgnoreCase) >= 0)
            vendors.Add("amd");
        if (text.IndexOf("Intel Corporation", StringComparison.OrdinalIgnoreCase) >= 0 ||
            text.IndexOf("Intel(R) Corporation", StringComparison.OrdinalIgnoreCase) >= 0)
            vendors.Add("intel");
        return vendors;
    }

    static HashSet<string> GetGpuCleanupCandidates(List<GpuAdapterInfo> adapters)
    {
        HashSet<string> physical = GetPhysicalGpuVendors(adapters);
        HashSet<string> installed = GetInstalledDisplayDriverPackageVendors();
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (string vendor in installed)
            if (!physical.Contains(vendor))
                result.Add(vendor);

        foreach (GpuAdapterInfo adapter in adapters)
        {
            if (!IsKnownGpuVendor(adapter.Vendor)) continue;
            if (!IsKnownGpuVendor(adapter.DriverVendor)) continue;
            if (!String.Equals(adapter.Vendor, adapter.DriverVendor, StringComparison.OrdinalIgnoreCase))
                result.Add(adapter.DriverVendor);
        }

        return result;
    }

    static bool IsGpuVendorDriverHealthy(string vendor, List<GpuAdapterInfo> adapters)
    {
        return adapters.Any(x =>
            String.Equals(x.Vendor, vendor, StringComparison.OrdinalIgnoreCase) &&
            String.Equals(x.DriverVendor, vendor, StringComparison.OrdinalIgnoreCase));
    }

    static void PrintGpuStatus(List<GpuAdapterInfo> adapters)
    {
        if (adapters.Count == 0)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("No present display adapters were returned by Windows SetupAPI.");
            Console.ResetColor();
            return;
        }

        foreach (GpuAdapterInfo adapter in adapters)
        {
            string hardwareVendor = IsKnownGpuVendor(adapter.Vendor)
                ? GpuVendorLabel(adapter.Vendor)
                : "Other/virtual";
            string driver = String.IsNullOrWhiteSpace(adapter.DriverProvider)
                ? "(no provider reported)"
                : adapter.DriverProvider;

            Console.WriteLine(adapter.Name);
            Console.WriteLine("  Hardware vendor: " + hardwareVendor);
            Console.WriteLine("  Driver provider: " + driver);
            if (!String.IsNullOrWhiteSpace(adapter.DriverVersion))
                Console.WriteLine("  Driver version:  " + adapter.DriverVersion);

            if (IsKnownGpuVendor(adapter.Vendor) &&
                String.Equals(adapter.DriverVendor, adapter.Vendor, StringComparison.OrdinalIgnoreCase))
            {
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine("  Status: vendor driver detected");
                Console.ResetColor();
            }
            else if (IsKnownGpuVendor(adapter.Vendor) &&
                     String.Equals(adapter.DriverVendor, "microsoft", StringComparison.OrdinalIgnoreCase))
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine("  Status: Microsoft/basic driver; vendor driver recommended");
                Console.ResetColor();
            }
            else if (IsKnownGpuVendor(adapter.Vendor) &&
                     IsKnownGpuVendor(adapter.DriverVendor) &&
                     !String.Equals(adapter.DriverVendor, adapter.Vendor, StringComparison.OrdinalIgnoreCase))
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("  Status: driver vendor does not match detected hardware");
                Console.ResetColor();
            }
            else if (IsKnownGpuVendor(adapter.Vendor))
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine("  Status: matching vendor driver was not confirmed");
                Console.ResetColor();
            }

            Console.WriteLine();
        }

        HashSet<string> cleanup = GetGpuCleanupCandidates(adapters);
        if (cleanup.Count > 0)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine(
                "Possible stale/mismatched display-driver vendor packages: " +
                String.Join(", ", cleanup.Select(GpuVendorLabel).ToArray()));
            Console.ResetColor();
            Console.WriteLine();
        }
    }

    static string SelectGpuVendor(IEnumerable<string> vendors, string title)
    {
        List<string> ids = vendors
            .Where(IsKnownGpuVendor)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(GpuVendorLabel)
            .ToList();

        if (ids.Count == 0) return "";
        if (ids.Count == 1) return ids[0];

        var labels = ids.Select(GpuVendorLabel).ToList();
        labels.Add("Back");
        int choice = ReadSingleChoice(title, labels, 0);
        if (choice < 0 || choice >= ids.Count) return "";
        return ids[choice];
    }

    static int GpuDriverMaintenance()
    {
        while (true)
        {
            List<GpuAdapterInfo> adapters = DetectGpuAdapters();

            WriteTitle("GPU driver maintenance");
            PrintGpuStatus(adapters);
            Console.WriteLine("DDU cleanup is never automatic. Safe Mode/reboot changes require explicit approval.");
            Console.WriteLine();
            Pause();

            HashSet<string> physical = GetPhysicalGpuVendors(adapters);
            HashSet<string> cleanup = GetGpuCleanupCandidates(adapters);

            var actions = new List<string>
            {
                "Run official auto-detect / driver assistant for detected GPU(s)",
                "Clean reinstall / refresh detected GPU driver with DDU (Safe Mode)"
            };
            bool hasCleanup = cleanup.Count > 0;
            if (hasCleanup)
                actions.Add("Clean stale / mismatched vendor driver with DDU (Safe Mode)");
            actions.Add("Refresh status");
            actions.Add("Back");

            int action = ReadSingleChoice("GPU driver maintenance", actions, 0);
            if (action < 0 || action == actions.Count - 1) return 0;

            if (action == 0)
            {
                if (physical.Count == 0)
                {
                    WriteTitle("GPU driver maintenance");
                    Console.WriteLine("No AMD, NVIDIA, or Intel display adapter was detected.");
                    Pause();
                    continue;
                }

                foreach (string vendor in physical.OrderBy(GpuVendorLabel))
                {
                    InstallGpuVendorDriver(vendor);
                    Console.WriteLine();
                }
                Pause();
            }
            else if (action == 1)
            {
                string vendor = SelectGpuVendor(physical, "Select GPU driver to clean/reinstall");
                if (String.IsNullOrWhiteSpace(vendor))
                {
                    WriteTitle("GPU driver maintenance");
                    Console.WriteLine("No AMD, NVIDIA, or Intel display adapter was detected.");
                    Pause();
                    continue;
                }
                ScheduleGpuDduCleanup(vendor, "refresh");
                return 0;
            }
            else if (hasCleanup && action == 2)
            {
                string vendor = SelectGpuVendor(cleanup, "Select stale/mismatched driver vendor to clean");
                if (!String.IsNullOrWhiteSpace(vendor))
                {
                    ScheduleGpuDduCleanup(vendor, "mismatch");
                    return 0;
                }
            }
        }
    }

    static void OfferGpuDriverRecommendations()
    {
        List<GpuAdapterInfo> adapters = DetectGpuAdapters();
        HashSet<string> physical = GetPhysicalGpuVendors(adapters);
        if (physical.Count == 0) return;

        var missing = physical
            .Where(vendor => !IsGpuVendorDriverHealthy(vendor, adapters))
            .ToList();

        HashSet<string> cleanup = GetGpuCleanupCandidates(adapters);
        if (missing.Count == 0 && cleanup.Count == 0) return;

        WriteTitle("GPU driver check");
        PrintGpuStatus(adapters);

        foreach (string vendor in missing.OrderBy(GpuVendorLabel))
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine(
                GpuVendorLabel(vendor) +
                " hardware is present but a matching active vendor display driver was not confirmed.");
            Console.WriteLine(
                "Launching the official vendor auto-detect / driver assistant automatically.");
            Console.ResetColor();

            InstallGpuVendorDriver(vendor);
            Console.WriteLine();
        }

        if (cleanup.Count > 0)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("WGDot detected possible stale or mismatched GPU-vendor driver packages.");
            Console.WriteLine("Use GPU driver maintenance for the guarded Safe Mode + DDU cleanup workflow.");
            Console.ResetColor();
        }
    }

    static bool ShowGpuPendingNotice()
    {
        var state = ReadJson(GpuStatePath);
        if (state == null) return false;

        string vendor = GetString(state, "targetVendor");
        string phase = GetString(state, "phase");
        if (!IsKnownGpuVendor(vendor)) return false;

        List<GpuAdapterInfo> adapters = DetectGpuAdapters();
        if (IsGpuVendorDriverHealthy(vendor, adapters))
        {
            SafeDeleteFile(GpuStatePath);
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine(
                "WGDot GPU maintenance complete: a matching " +
                GpuVendorLabel(vendor) + " display driver is active.");
            Console.ResetColor();
            return true;
        }

        if (String.Equals(phase, "driver-needed", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(phase, "driver-install-pending", StringComparison.OrdinalIgnoreCase))
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("GPU DRIVER ACTION REQUIRED");
            Console.ResetColor();
            Console.WriteLine(
                "The " + GpuVendorLabel(vendor) +
                " cleanup/reinstall workflow is not finished.");
            Console.WriteLine(
                "A matching " + GpuVendorLabel(vendor) +
                " display driver is not currently detected.");
            Console.WriteLine("Open GPU driver maintenance and install the recommended vendor driver.");
            return true;
        }

        if (String.Equals(phase, "safe-mode-pending", StringComparison.OrdinalIgnoreCase))
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("GPU driver cleanup is staged for " + GpuVendorLabel(vendor) + ".");
            Console.ResetColor();
            return true;
        }

        return false;
    }

    static string DownloadVendorPageText(string page)
    {
        if (ExecutableExists("curl.exe"))
        {
            ProcResult curl = RunWithTimeout(
                "curl.exe",
                "-fL --retry 2 --connect-timeout 15 --max-time 45 " +
                "-A " + Q("Mozilla/5.0 WGDot") + " " + Q(page),
                null,
                50000);
            if (!curl.TimedOut && curl.ExitCode == 0 && !String.IsNullOrWhiteSpace(curl.StdOut))
                return curl.StdOut;
        }

        using (var client = new WebClient())
        {
            client.Headers[HttpRequestHeader.UserAgent] = "Mozilla/5.0 WGDot";
            client.Headers[HttpRequestHeader.Accept] = "text/html,application/xhtml+xml";
            return client.DownloadString(page);
        }
    }

    static string ResolveOfficialGpuInstallerUrl(string vendor)
    {
        if (String.Equals(vendor, "intel", StringComparison.OrdinalIgnoreCase))
            return "https://dsadata.intel.com/installer";

        string pattern;
        string[] pages;
        if (String.Equals(vendor, "amd", StringComparison.OrdinalIgnoreCase))
        {
            // AMD's current support page exposes one vendor auto-detect web
            // installer for supported Radeon/Ryzen hardware. Keep a second
            // official product-family page as a resolver fallback because AMD
            // periodically changes the generic page markup.
            pages = new[]
            {
                "https://www.amd.com/en/support/download/drivers.html",
                "https://www.amd.com/en/support/downloads/drivers.html/graphics/radeon-rx/radeon-rx-7000-series.html"
            };
            pattern =
                @"https://drivers\.amd\.com/[^""'<>\s]+(?:minimalsetup|installer)[^""'<>\s]*_web\.exe";
        }
        else if (String.Equals(vendor, "nvidia", StringComparison.OrdinalIgnoreCase))
        {
            pages = new[] { "https://www.nvidia.com/en-us/software/nvidia-app/" };
            pattern = @"https://us\.download\.nvidia\.com/nvapp/client/[^""'<>\s]+\.exe";
        }
        else
        {
            throw new Exception("Unsupported GPU vendor: " + vendor);
        }

        foreach (string page in pages)
        {
            try
            {
                string html = DownloadVendorPageText(page);
                // AMD/NVIDIA periodically emit download URLs through JSON/script
                // blobs with escaped slashes rather than literal href values.
                // Normalize both forms before matching the vendor-owned host.
                html = WebUtility.HtmlDecode(html ?? "");
                html = html
                    .Replace(@"\/", "/")
                    .Replace(@"\u002F", "/")
                    .Replace(@"\u002f", "/");

                Match match = Regex.Match(html, pattern, RegexOptions.IgnoreCase);
                if (match.Success)
                    return match.Value;
            }
            catch
            {
            }
        }

        throw new Exception(
            "Could not resolve the current official " +
            GpuVendorLabel(vendor) + " installer URL.");
    }

    static void ValidateOfficialGpuInstallerUrl(string vendor, string url)
    {
        Uri uri;
        if (!Uri.TryCreate(url, UriKind.Absolute, out uri) ||
            !String.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            throw new Exception("GPU installer URL is not valid HTTPS.");

        string host = uri.Host;
        bool valid =
            (String.Equals(vendor, "amd", StringComparison.OrdinalIgnoreCase) &&
             String.Equals(host, "drivers.amd.com", StringComparison.OrdinalIgnoreCase)) ||
            (String.Equals(vendor, "nvidia", StringComparison.OrdinalIgnoreCase) &&
             String.Equals(host, "us.download.nvidia.com", StringComparison.OrdinalIgnoreCase)) ||
            (String.Equals(vendor, "intel", StringComparison.OrdinalIgnoreCase) &&
             String.Equals(host, "dsadata.intel.com", StringComparison.OrdinalIgnoreCase));

        if (!valid)
            throw new Exception("Refusing unexpected " + GpuVendorLabel(vendor) + " installer host: " + host);
    }

    static int InstallGpuVendorDriver(string vendor)
    {
        if (!IsKnownGpuVendor(vendor))
            throw new Exception("Unknown GPU vendor: " + vendor);

        WriteTitle(GpuVendorLabel(vendor) + " driver installer");
        Console.WriteLine("Resolving official vendor installer...");
        string url = ResolveOfficialGpuInstallerUrl(vendor);
        ValidateOfficialGpuInstallerUrl(vendor, url);

        string gpuCache = Path.Combine(CacheRoot, "gpu");
        Directory.CreateDirectory(gpuCache);
        string installer = Path.Combine(
            gpuCache,
            vendor + "-driver-installer.exe");
        SafeDeleteFile(installer);

        Console.WriteLine("Downloading from " + new Uri(url).Host + "...");
        bool downloaded = false;
        if (ExecutableExists("curl.exe"))
        {
            string referer = String.Equals(vendor, "amd", StringComparison.OrdinalIgnoreCase)
                ? "https://www.amd.com/en/support/download/drivers.html"
                : String.Equals(vendor, "nvidia", StringComparison.OrdinalIgnoreCase)
                    ? "https://www.nvidia.com/en-us/software/nvidia-app/"
                    : "";

            string curlArgs =
                "-fL --retry 2 --connect-timeout 15 --max-time 300 " +
                "-A " + Q("Mozilla/5.0 WGDot") + " ";
            if (!String.IsNullOrWhiteSpace(referer))
                curlArgs += "-e " + Q(referer) + " ";
            curlArgs += Q(url) + " -o " + Q(installer);

            ProcResult curl = RunWithTimeout(
                "curl.exe",
                curlArgs,
                null,
                310000);
            downloaded = !curl.TimedOut && curl.ExitCode == 0 && File.Exists(installer);
        }

        if (!downloaded)
        {
            using (var client = new WebClient())
            {
                client.Headers[HttpRequestHeader.UserAgent] = "Mozilla/5.0 WGDot";
                if (String.Equals(vendor, "amd", StringComparison.OrdinalIgnoreCase))
                    client.Headers[HttpRequestHeader.Referer] = "https://www.amd.com/en/support/download/drivers.html";
                client.DownloadFile(url, installer);
            }
        }

        if (!File.Exists(installer) || new FileInfo(installer).Length < 100000)
            throw new Exception("Downloaded GPU installer is unexpectedly small or missing.");

        if (!IsWindowsExecutableFile(installer))
        {
            SafeDeleteFile(installer);

            throw new Exception(
                "Official " + GpuVendorLabel(vendor) +
                " download did not produce a valid Windows executable. " +
                "No third-party fallback was used.");
        }

        var state = ReadJson(GpuStatePath) ?? new Dictionary<string, object>();
        state["phase"] = "driver-install-pending";
        state["targetVendor"] = vendor;
        state["installerUrl"] = url;
        state["installerLaunchedAt"] = DateTime.UtcNow.ToString("o");
        WriteJson(GpuStatePath, state);

        Console.WriteLine("Starting official " + GpuVendorLabel(vendor) + " installer...");
        Console.WriteLine();

        if (String.Equals(vendor, "amd", StringComparison.OrdinalIgnoreCase))
            Console.WriteLine("AMD Auto-Detect will identify the compatible Radeon driver for this PC.");
        else if (String.Equals(vendor, "nvidia", StringComparison.OrdinalIgnoreCase))
            Console.WriteLine("NVIDIA App will identify and install the appropriate Game Ready/Studio driver.");
        else
            Console.WriteLine("Intel Driver & Support Assistant will identify the compatible Intel graphics driver.");

        var psi = new ProcessStartInfo();
        psi.FileName = installer;
        psi.UseShellExecute = true;
        using (Process process = Process.Start(psi))
        {
            if (process != null)
                process.WaitForExit();
        }

        Console.WriteLine();
        Console.WriteLine("WGDot will verify the active display driver on the next run.");
        return 0;
    }

    static int GpuInstallFromArgs(string[] args)
    {
        string vendor = GetOption(args, "--vendor");
        return InstallGpuVendorDriver(vendor);
    }

    static bool IsPathWithinProtectedProgramRoot(string path, IEnumerable<string> roots)
    {
        if (String.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path) || roots == null)
            return false;

        foreach (string root in roots)
        {
            if (!String.IsNullOrWhiteSpace(root) && IsPathWithinRoot(path, root))
                return true;
        }
        return false;
    }

    static bool IsPathWithinProtectedProgramRoot(string path)
    {
        return IsPathWithinProtectedProgramRoot(
            path,
            new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
            });
    }

    static string FindTrustedDduExe()
    {
        var candidates = new List<string>();
        using (RegistryKey key = Registry.LocalMachine.OpenSubKey(
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\Display Driver Uninstaller.exe",
            false))
        {
            if (key != null)
            {
                string path = Convert.ToString(key.GetValue("", ""));
                if (!String.IsNullOrWhiteSpace(path))
                    candidates.Add(path);
            }
        }

        foreach (string programRoot in new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
        })
        {
            if (!String.IsNullOrWhiteSpace(programRoot))
            {
                candidates.Add(Path.Combine(
                    programRoot,
                    "Display Driver Uninstaller",
                    "Display Driver Uninstaller.exe"));
            }
        }

        foreach (string rawCandidate in candidates)
        {
            try
            {
                string candidate = Path.GetFullPath(
                    Environment.ExpandEnvironmentVariables(rawCandidate.Trim().Trim('"')));
                if (IsPathWithinProtectedProgramRoot(candidate) && File.Exists(candidate))
                    return candidate;
            }
            catch
            {
            }
        }
        return "";
    }

    static string EnsureDduInstalled()
    {
        string exe = FindTrustedDduExe();
        if (!String.IsNullOrWhiteSpace(exe)) return exe;

        string winget = RequireWingetExe();
        Console.WriteLine("Installing Display Driver Uninstaller from its exact WinGet package...");
        ProcResult install = RunInteractive(
            winget,
            "install --id Wagnardsoft.DisplayDriverUninstaller --exact --source winget --accept-source-agreements --accept-package-agreements");

        if (install.ExitCode != 0)
            throw new Exception(
                "Display Driver Uninstaller installation failed with exit " +
                install.ExitCode.ToString(CultureInfo.InvariantCulture) + ".");

        exe = FindTrustedDduExe();
        if (String.IsNullOrWhiteSpace(exe))
            throw new Exception("DDU installed, but Display Driver Uninstaller.exe could not be located.");
        return exe;
    }

    static void ScheduleGpuDduCleanup(string vendor, string reason)
    {
        if (!IsKnownGpuVendor(vendor))
            throw new Exception("Unknown GPU vendor: " + vendor);

        WriteTitle("DDU Safe Mode cleanup");
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine("This is an advanced recovery/refresh operation.");
        Console.ResetColor();
        Console.WriteLine();
        Console.WriteLine("Target driver vendor: " + GpuVendorLabel(vendor));
        Console.WriteLine("WGDot will:");
        Console.WriteLine("  1. ensure DDU is installed locally;");
        Console.WriteLine("  2. stage one Safe Mode boot;");
        Console.WriteLine("  3. register a Safe Mode RunOnce handoff;");
        Console.WriteLine("  4. remove forced Safe Mode immediately after login;");
        Console.WriteLine("  5. launch DDU for you to perform the vendor cleanup;");
        Console.WriteLine("  6. remember that the correct vendor driver must be reinstalled.");
        Console.WriteLine();
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine("Before continuing:");
        Console.WriteLine("  - know your Windows account PASSWORD; Safe Mode may not accept Windows Hello/PIN;");
        Console.WriteLine("  - if BitLocker/device encryption is enabled, have the recovery key available;");
        Console.WriteLine("  - disconnect Ethernet/Wi-Fi before DDU and keep it disconnected until the replacement driver is installed;");
        Console.WriteLine("  - close work; WGDot will reboot the PC.");
        Console.ResetColor();
        Console.WriteLine();

        if (!ReadYesNo("Stage DDU cleanup and reboot into Safe Mode? [y/N]", false))
        {
            Console.WriteLine("GPU cleanup cancelled.");
            return;
        }

        EnsureDduInstalled();

        if (!IsAdministrator())
            RunElevatedSelf("gpu-stage-safe --vendor " + vendor + " --reason " + reason);
        else
            StageGpuSafeMode(vendor, reason);
    }

    static int GpuStageSafeFromArgs(string[] args)
    {
        string vendor = GetOption(args, "--vendor");
        string reason = GetOption(args, "--reason");
        if (String.IsNullOrWhiteSpace(reason)) reason = "refresh";

        if (!IsAdministrator())
        {
            RunElevatedSelf("gpu-stage-safe --vendor " + vendor + " --reason " + reason);
            return 0;
        }

        StageGpuSafeMode(vendor, reason);
        return 0;
    }

    static string ExtractGpuStateSha256FromRunOnce(string command)
    {
        Match match = Regex.Match(
            command ?? "",
            @"(?:^|\s)--state-sha256\s+""?([0-9A-Fa-f]{64})""?(?:\s|$)");
        if (!match.Success)
            throw new Exception("WGDot GPU Safe Mode RunOnce handoff is missing its state digest.");
        return NormalizeSha256(match.Groups[1].Value, "WGDot GPU Safe Mode state digest");
    }

    static string ReadPendingGpuStateSha256()
    {
        using (RegistryKey key = Registry.LocalMachine.OpenSubKey(
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce",
            false))
        {
            string command = key == null
                ? ""
                : Convert.ToString(key.GetValue("*WGDotGpuSafeModeResume", ""));
            return ExtractGpuStateSha256FromRunOnce(command);
        }
    }

    static void StageGpuSafeMode(string vendor, string reason)
    {
        if (!IsKnownGpuVendor(vendor))
            throw new Exception("Unknown GPU vendor: " + vendor);

        string ddu = EnsureDduInstalled();
        string installedExe = Path.Combine(BinRoot, "wgdot.exe");
        if (!File.Exists(installedExe))
            installedExe = Process.GetCurrentProcess().MainModule.FileName;

        var state = new Dictionary<string, object>();
        state["phase"] = "safe-mode-pending";
        state["targetVendor"] = vendor;
        state["reason"] = reason;
        state["dduPath"] = ddu;
        state["stagedAt"] = DateTime.UtcNow.ToString("o");
        WriteJson(GpuStatePath, state);
        string stateSha256 = NormalizeSha256(
            Sha256OrNull(GpuStatePath),
            "WGDot GPU Safe Mode state digest");

        string runOncePath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce";
        using (RegistryKey key = Registry.LocalMachine.CreateSubKey(runOncePath))
        {
            if (key == null)
                throw new Exception("Could not create Safe Mode RunOnce handoff.");

            key.SetValue(
                "*WGDotGpuSafeModeResume",
                "\"" + installedExe + "\" gpu-safe-resume --state-sha256 " + Q(stateSha256),
                RegistryValueKind.String);
        }

        ProcResult safeBoot = Run("bcdedit.exe", "/set {current} safeboot minimal", null);
        if (safeBoot.ExitCode != 0)
        {
            using (RegistryKey key = Registry.LocalMachine.OpenSubKey(runOncePath, true))
                if (key != null) key.DeleteValue("*WGDotGpuSafeModeResume", false);
            SafeDeleteFile(GpuStatePath);
            throw new Exception(
                "Could not stage Safe Mode: " +
                LastUsefulLine(safeBoot.StdErr + "\n" + safeBoot.StdOut));
        }

        Console.WriteLine("Safe Mode handoff staged. Rebooting in 15 seconds.");
        Console.WriteLine("Use 'shutdown /a' from an elevated terminal only if you must cancel this reboot.");
        Run("shutdown.exe", "/r /t 15 /c " + Q("WGDot GPU driver cleanup - booting once into Safe Mode"), null);
    }

    static bool RemoveForcedSafeBoot()
    {
        ProcResult current = Run("bcdedit.exe", "/deletevalue {current} safeboot", null);
        if (current.ExitCode == 0) return true;

        ProcResult check = Run("bcdedit.exe", "/enum {current}", null);
        if (check.ExitCode == 0 &&
            (check.StdOut ?? "").IndexOf("safeboot", StringComparison.OrdinalIgnoreCase) < 0)
            return true;

        ProcResult fallback = Run("bcdedit.exe", "/deletevalue {default} safeboot", null);
        if (fallback.ExitCode == 0) return true;

        ProcResult fallbackCheck = Run("bcdedit.exe", "/enum {default}", null);
        return fallbackCheck.ExitCode == 0 &&
            (fallbackCheck.StdOut ?? "").IndexOf("safeboot", StringComparison.OrdinalIgnoreCase) < 0;
    }

    static int GpuSafeResumeFromArgs(string[] args)
    {
        string stateSha256 = NormalizeSha256(
            GetOption(args, "--state-sha256"),
            "WGDot GPU Safe Mode state digest");
        return GpuSafeResume(stateSha256);
    }

    static int GpuSafeResume(string expectedStateSha256)
    {
        if (!IsAdministrator())
        {
            RunElevatedSelf("gpu-safe-resume --state-sha256 " + Q(expectedStateSha256));
            return 0;
        }

        var state = ReadVerifiedJson(GpuStatePath, expectedStateSha256);

        string vendor = GetString(state, "targetVendor");
        if (!IsKnownGpuVendor(vendor))
            throw new Exception("Staged GPU cleanup has an invalid target vendor.");

        // Remove the persistent Safe Mode setting before launching DDU so the
        // next restart returns to normal Windows even if DDU or WGDot is closed.
        if (!RemoveForcedSafeBoot())
            throw new Exception(
                "WGDot could not remove the forced Safe Mode boot flag. DDU was not launched. " +
                "Run 'bcdedit /deletevalue {current} safeboot' from an elevated terminal before rebooting.");

        string ddu = FindTrustedDduExe();
        if (String.IsNullOrWhiteSpace(ddu))
            throw new Exception("Display Driver Uninstaller could not be located in a protected Program Files directory in Safe Mode.");

        state["phase"] = "driver-needed";
        state["safeModeResumedAt"] = DateTime.UtcNow.ToString("o");
        WriteJson(GpuStatePath, state);

        WriteTitle("DDU Safe Mode cleanup");
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine("Forced Safe Mode has already been removed. Your next restart will be normal Windows.");
        Console.ResetColor();
        Console.WriteLine();
        Console.WriteLine("DDU target: " + GpuVendorLabel(vendor));
        Console.WriteLine("Keep the internet disconnected.");
        Console.WriteLine("In DDU, select " + GpuVendorLabel(vendor) + " and use Clean and restart.");
        Console.WriteLine("After normal Windows returns, run 'wgdot'.");
        Console.WriteLine("WGDot will remind you to install the correct " + GpuVendorLabel(vendor) + " driver.");
        Console.WriteLine();

        var psi = new ProcessStartInfo();
        psi.FileName = ddu;
        psi.UseShellExecute = true;
        Process.Start(psi);
        return 0;
    }

    static string GetEqualizerApoInstallPath()
    {
        using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\EqualizerAPO", false))
        {
            string path = key == null ? "" : Convert.ToString(
                key.GetValue("InstallPath", "", RegistryValueOptions.DoNotExpandEnvironmentNames));
            if (!String.IsNullOrWhiteSpace(path)) return path;
        }

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "EqualizerAPO");
    }

    static string GetEqualizerApoConfigPath()
    {
        using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\EqualizerAPO", false))
        {
            string path = key == null ? "" : Convert.ToString(
                key.GetValue("ConfigPath", "", RegistryValueOptions.DoNotExpandEnvironmentNames));
            if (!String.IsNullOrWhiteSpace(path)) return path;
        }

        return Path.Combine(GetEqualizerApoInstallPath(), "config");
    }

    static bool IsEqualizerApoInstalled()
    {
        string root = GetEqualizerApoInstallPath();
        return File.Exists(Path.Combine(root, "EqualizerAPO.dll")) &&
            File.Exists(Path.Combine(root, "DeviceSelector.exe"));
    }

    static void StopEqualizerApoDeviceSelector()
    {
        foreach (Process process in Process.GetProcessesByName("DeviceSelector"))
        {
            try
            {
                if (!process.HasExited)
                {
                    try { process.CloseMainWindow(); } catch { }
                    if (!process.WaitForExit(750))
                        process.Kill();
                }
            }
            catch
            {
            }
            finally
            {
                process.Dispose();
            }
        }
    }

    static void EnsureEqualizerApoInstalled()
    {
        if (IsEqualizerApoInstalled()) return;

        if (!Environment.Is64BitOperatingSystem)
            throw new Exception("WGDot RNNoise setup currently supports x64 Windows only.");

        string cache = Path.Combine(CacheRoot, "equalizer-apo");
        Directory.CreateDirectory(cache);
        string installer = Path.Combine(cache, "EqualizerAPO-x64-" + EqualizerApoVersion + ".exe");
        SafeDeleteFile(installer);

        Console.WriteLine("Downloading official Equalizer APO " + EqualizerApoVersion + "...");
        using (var client = new WebClient())
        {
            client.Headers[HttpRequestHeader.UserAgent] = "wgdot";
            client.DownloadFile(EqualizerApoInstallerUrl, installer);
        }

        if (!IsWindowsExecutableFile(installer))
            throw new Exception("Equalizer APO download is not a valid Windows executable.");

        string digest = NormalizeSha256(
            Sha256OrNull(installer),
            "Equalizer APO installer SHA-256");
        if (!String.Equals(digest, EqualizerApoInstallerSha256, StringComparison.OrdinalIgnoreCase))
            throw new Exception(
                "Equalizer APO installer SHA-256 mismatch. Expected " +
                EqualizerApoInstallerSha256 + ", received " + digest + ".");

        Console.WriteLine("Installing Equalizer APO silently from the verified official installer...");
        var psi = new ProcessStartInfo();
        psi.FileName = installer;
        psi.Arguments = "/S";
        psi.UseShellExecute = false;
        psi.CreateNoWindow = true;

        using (Process installerProcess = Process.Start(psi))
        {
            if (installerProcess == null)
                throw new Exception("Equalizer APO installer did not start.");

            DateTime deadline = DateTime.UtcNow.AddMinutes(3);
            while (!installerProcess.WaitForExit(500))
            {
                StopEqualizerApoDeviceSelector();
                if (DateTime.UtcNow >= deadline)
                {
                    try { installerProcess.Kill(); } catch { }
                    throw new Exception("Equalizer APO silent installation timed out.");
                }
            }

            StopEqualizerApoDeviceSelector();

            if (installerProcess.ExitCode != 0)
                throw new Exception(
                    "Equalizer APO installer failed with exit " +
                    installerProcess.ExitCode.ToString(CultureInfo.InvariantCulture) + ".");
        }

        if (!IsEqualizerApoInstalled())
            throw new Exception("Equalizer APO installer finished, but the expected installation files were not found.");
    }

    static void EnsureRnnoiseVstFiles(out string monoPath, out string stereoPath)
    {
        string installRoot = GetEqualizerApoInstallPath();
        string target = Path.Combine(installRoot, "VSTPlugins", "WGDot-RNNoise");
        monoPath = Path.Combine(target, "rnnoise_mono.dll");
        stereoPath = Path.Combine(target, "rnnoise_stereo.dll");

        if (File.Exists(monoPath) && File.Exists(stereoPath))
            return;

        var package = new Dictionary<string, object>();
        package["name"] = "Werman RNNoise";
        package["fallbackGitHubRepo"] = RnnoiseRepo;
        package["fallbackAssetRegex"] = RnnoiseAssetRegex;

        string assetName;
        string archive = DownloadOfficialGitHubPackageAsset(package, out assetName);
        string staging = Path.Combine(
            CacheRoot,
            "rnnoise-extract",
            Guid.NewGuid().ToString("N"));

        try
        {
            ExtractZipToDirectorySafe(archive, staging);
            string stagedMono = FindPackageArchiveFile(staging, "rnnoise_mono.dll");
            string stagedStereo = FindPackageArchiveFile(staging, "rnnoise_stereo.dll");

            Directory.CreateDirectory(target);
            File.Copy(stagedMono, monoPath, true);
            File.Copy(stagedStereo, stereoPath, true);

            if (!IsWindowsExecutableFile(monoPath) || !IsWindowsExecutableFile(stereoPath))
                throw new Exception("The Werman RNNoise release did not contain valid Windows VST DLLs.");
        }
        finally
        {
            SafeDeleteDirectory(staging);
        }
    }

    static MicEndpointInfo GetDefaultCaptureEndpoint()
    {
        IMMDeviceEnumerator enumerator = null;
        IMMDevice endpoint = null;

        try
        {
            enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            int hr = enumerator.GetDefaultAudioEndpoint(
                CoreAudioDataFlow.Capture,
                CoreAudioRole.Multimedia,
                out endpoint);
            if (hr != 0 || endpoint == null)
                Marshal.ThrowExceptionForHR(hr);

            string endpointId;
            hr = endpoint.GetId(out endpointId);
            if (hr != 0)
                Marshal.ThrowExceptionForHR(hr);

            Match guidMatch = Regex.Match(
                endpointId ?? "",
                @"\{[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12}\}$");
            if (!guidMatch.Success)
                throw new Exception("Windows returned an unexpected default microphone endpoint ID: " + endpointId);

            string guid = guidMatch.Value.ToUpperInvariant();
            string endpointPath =
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Capture\" + guid;
            string propertiesPath = endpointPath + @"\Properties";

            var info = new MicEndpointInfo();
            info.EndpointId = endpointId;
            info.Guid = guid;
            info.RegistryPath = endpointPath;
            info.DeviceName = guid;
            info.ConnectionName = "Default capture device";

            using (RegistryKey properties = Registry.LocalMachine.OpenSubKey(propertiesPath, false))
            {
                if (properties != null)
                {
                    object connection = properties.GetValue(
                        "{a45c254e-df1c-4efd-8020-67d146a850e0},2",
                        null,
                        RegistryValueOptions.DoNotExpandEnvironmentNames);
                    object device = properties.GetValue(
                        "{b3f8fa53-0004-438e-9003-51a46e139bfc},6",
                        null,
                        RegistryValueOptions.DoNotExpandEnvironmentNames);

                    if (connection != null) info.ConnectionName = Convert.ToString(connection);
                    if (device != null) info.DeviceName = Convert.ToString(device);

                    byte[] format = properties.GetValue(
                        "{f19f064d-082c-4e27-bc73-6882a1bb8e4c},0",
                        null,
                        RegistryValueOptions.DoNotExpandEnvironmentNames) as byte[];
                    if (format != null && format.Length >= 16)
                    {
                        info.Channels = BitConverter.ToUInt16(format, 10);
                        info.SampleRate = (int)BitConverter.ToUInt32(format, 12);
                    }
                }
            }

            return info;
        }
        finally
        {
            if (endpoint != null) Marshal.ReleaseComObject(endpoint);
            if (enumerator != null) Marshal.ReleaseComObject(enumerator);
        }
    }

    static byte[] ReadWaveFormatBytes(IntPtr format)
    {
        if (format == IntPtr.Zero)
            throw new Exception("Windows returned an empty audio format.");

        int cbSize = (ushort)Marshal.ReadInt16(format, 16);
        int length = 18 + cbSize;
        if (length < 18 || length > 1024)
            throw new Exception(
                "Windows returned an unexpected audio format size: " +
                length.ToString(CultureInfo.InvariantCulture) + " bytes.");

        byte[] bytes = new byte[length];
        Marshal.Copy(format, bytes, 0, length);
        return bytes;
    }

    static int WaveFormatSampleRate(byte[] format)
    {
        if (format == null || format.Length < 16)
            throw new Exception("Audio format data is incomplete.");
        return BitConverter.ToInt32(format, 4);
    }

    static byte[] WaveFormatAtSampleRate(byte[] original, int sampleRate)
    {
        if (original == null || original.Length < 18)
            throw new Exception("Audio format data is incomplete.");

        byte[] next = (byte[])original.Clone();
        ushort blockAlign = BitConverter.ToUInt16(next, 12);
        if (blockAlign == 0)
            throw new Exception("Audio format has an invalid block alignment.");

        byte[] rate = BitConverter.GetBytes(sampleRate);
        Buffer.BlockCopy(rate, 0, next, 4, rate.Length);

        long avgBytes = (long)sampleRate * blockAlign;
        if (avgBytes <= 0 || avgBytes > UInt32.MaxValue)
            throw new Exception("Audio format average byte rate is invalid.");

        byte[] avg = BitConverter.GetBytes((uint)avgBytes);
        Buffer.BlockCopy(avg, 0, next, 8, avg.Length);
        return next;
    }

    static IntPtr AllocateWaveFormat(byte[] bytes)
    {
        if (bytes == null || bytes.Length < 18)
            throw new Exception("Audio format data is incomplete.");

        IntPtr result = Marshal.AllocCoTaskMem(bytes.Length);
        Marshal.Copy(bytes, 0, result, bytes.Length);
        return result;
    }

    static byte[] ReadPolicyFormat(
        object client,
        string endpointId,
        bool mixFormat)
    {
        IntPtr holder = Marshal.AllocHGlobal(IntPtr.Size);
        IntPtr format = IntPtr.Zero;
        try
        {
            Marshal.WriteIntPtr(holder, IntPtr.Zero);
            int hr;

            IPolicyConfig modern = client as IPolicyConfig;
            if (modern != null)
            {
                hr = mixFormat
                    ? modern.GetMixFormat(endpointId, holder)
                    : modern.GetDeviceFormat(endpointId, false, holder);
            }
            else
            {
                IPolicyConfigVista vista = client as IPolicyConfigVista;
                if (vista == null)
                    throw new Exception("Windows PolicyConfig audio interface is unavailable.");

                hr = mixFormat
                    ? vista.GetMixFormat(endpointId, holder)
                    : vista.GetDeviceFormat(endpointId, false, holder);
            }

            if (hr != 0)
                Marshal.ThrowExceptionForHR(hr);

            format = Marshal.ReadIntPtr(holder);
            return ReadWaveFormatBytes(format);
        }
        finally
        {
            if (format != IntPtr.Zero)
                Marshal.FreeCoTaskMem(format);
            Marshal.FreeHGlobal(holder);
        }
    }

    static void SetPolicyDeviceFormat(
        object client,
        string endpointId,
        byte[] endpointFormat,
        byte[] mixFormat)
    {
        IntPtr endpointPointer = IntPtr.Zero;
        IntPtr mixPointer = IntPtr.Zero;
        try
        {
            endpointPointer = AllocateWaveFormat(endpointFormat);
            mixPointer = AllocateWaveFormat(mixFormat);

            int hr;
            IPolicyConfig modern = client as IPolicyConfig;
            if (modern != null)
            {
                hr = modern.SetDeviceFormat(
                    endpointId,
                    endpointPointer,
                    mixPointer);
            }
            else
            {
                IPolicyConfigVista vista = client as IPolicyConfigVista;
                if (vista == null)
                    throw new Exception("Windows PolicyConfig audio interface is unavailable.");

                hr = vista.SetDeviceFormat(
                    endpointId,
                    endpointPointer,
                    mixPointer);
            }

            if (hr != 0)
                Marshal.ThrowExceptionForHR(hr);
        }
        finally
        {
            if (endpointPointer != IntPtr.Zero)
                Marshal.FreeCoTaskMem(endpointPointer);
            if (mixPointer != IntPtr.Zero)
                Marshal.FreeCoTaskMem(mixPointer);
        }
    }

    static bool TryRestoreMicFormat(
        MicFormatAdjustment adjustment,
        out string error)
    {
        error = "";
        if (adjustment == null ||
            adjustment.OriginalEndpointFormat == null ||
            adjustment.OriginalMixFormat == null ||
            String.IsNullOrWhiteSpace(adjustment.EndpointId))
            return true;

        object client = null;
        try
        {
            client = new PolicyConfigClientComObject();
            SetPolicyDeviceFormat(
                client,
                adjustment.EndpointId,
                adjustment.OriginalEndpointFormat,
                adjustment.OriginalMixFormat);

            System.Threading.Thread.Sleep(250);
            MicEndpointInfo verified = GetDefaultCaptureEndpoint();
            if (!String.Equals(
                    verified.Guid,
                    adjustment.EndpointGuid,
                    StringComparison.OrdinalIgnoreCase))
            {
                error = "the Windows default microphone changed during rollback";
                return false;
            }

            if (verified.SampleRate > 0 &&
                verified.SampleRate != adjustment.OriginalSampleRate)
            {
                error =
                    "Windows still reports " +
                    verified.SampleRate.ToString(CultureInfo.InvariantCulture) +
                    " Hz instead of the original " +
                    adjustment.OriginalSampleRate.ToString(CultureInfo.InvariantCulture) +
                    " Hz";
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
        finally
        {
            if (client != null && Marshal.IsComObject(client))
                Marshal.FinalReleaseComObject(client);
        }
    }

    static MicFormatAdjustment EnsureDefaultCapture48000(MicEndpointInfo endpoint)
    {
        var adjustment = new MicFormatAdjustment();
        adjustment.EndpointId = endpoint.EndpointId;
        adjustment.EndpointGuid = endpoint.Guid;
        adjustment.OriginalSampleRate = endpoint.SampleRate;

        if (endpoint.SampleRate == 48000)
            return adjustment;

        if (String.IsNullOrWhiteSpace(endpoint.EndpointId))
            throw new Exception("Windows did not expose an endpoint ID for the default microphone.");

        object client = null;
        bool formatWriteAttempted = false;
        try
        {
            Console.WriteLine(
                "Default microphone is " +
                endpoint.SampleRate.ToString(CultureInfo.InvariantCulture) +
                " Hz; attempting to switch it to the RNNoise-required 48000 Hz format...");

            client = new PolicyConfigClientComObject();
            adjustment.OriginalEndpointFormat =
                ReadPolicyFormat(client, endpoint.EndpointId, false);
            adjustment.OriginalMixFormat =
                ReadPolicyFormat(client, endpoint.EndpointId, true);

            byte[] endpoint48000 =
                WaveFormatAtSampleRate(adjustment.OriginalEndpointFormat, 48000);
            byte[] mix48000 =
                WaveFormatAtSampleRate(adjustment.OriginalMixFormat, 48000);

            SetPolicyDeviceFormat(
                client,
                endpoint.EndpointId,
                endpoint48000,
                mix48000);
            formatWriteAttempted = true;

            System.Threading.Thread.Sleep(300);
            MicEndpointInfo verified = GetDefaultCaptureEndpoint();
            if (!String.Equals(
                    verified.Guid,
                    endpoint.Guid,
                    StringComparison.OrdinalIgnoreCase))
                throw new Exception(
                    "the Windows default microphone changed while the format was being updated");

            if (verified.SampleRate != 48000)
                throw new Exception(
                    "the audio driver did not accept 48000 Hz; Windows still reports " +
                    verified.SampleRate.ToString(CultureInfo.InvariantCulture) + " Hz");

            adjustment.Changed = true;
            Console.WriteLine("Microphone format changed to 48000 Hz.");
            return adjustment;
        }
        catch (Exception ex)
        {
            string rollbackError = "";
            bool rolledBack = true;
            if (formatWriteAttempted ||
                adjustment.OriginalEndpointFormat != null ||
                adjustment.OriginalMixFormat != null)
                rolledBack = TryRestoreMicFormat(adjustment, out rollbackError);

            if (!rolledBack)
                throw new Exception(
                    "WGDot could not switch the default microphone to 48000 Hz (" +
                    ex.Message +
                    "), and automatic format rollback also failed (" +
                    rollbackError +
                    "). Open Windows Sound > Input > microphone > Format and restore the previous rate manually.");

            throw new Exception(
                "WGDot could not switch the default microphone to 48000 Hz (" +
                ex.Message +
                "). The original microphone format was restored. Set the device to 48000 Hz manually and retry.");
        }
        finally
        {
            if (client != null && Marshal.IsComObject(client))
                Marshal.FinalReleaseComObject(client);
        }
    }

    static void SetProcessPrivilege(string privilegeName, bool enable)
    {
        IntPtr token = IntPtr.Zero;
        try
        {
            if (!OpenProcessToken(
                    GetCurrentProcess(),
                    TokenAdjustPrivileges | TokenQuery,
                    out token))
                throw new Exception(
                    "OpenProcessToken failed while preparing the protected audio endpoint registry: " +
                    new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()).Message);

            LUID luid;
            if (!LookupPrivilegeValue(null, privilegeName, out luid))
                throw new Exception(
                    "LookupPrivilegeValue failed for " +
                    privilegeName +
                    ": " +
                    new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()).Message);

            var privileges = new TOKEN_PRIVILEGES_ONE();
            privileges.PrivilegeCount = 1;
            privileges.Privileges = new LUID_AND_ATTRIBUTES
            {
                Luid = luid,
                Attributes = enable ? SePrivilegeEnabled : 0
            };

            Marshal.GetLastWin32Error();
            if (!AdjustTokenPrivileges(
                    token,
                    false,
                    ref privileges,
                    0,
                    IntPtr.Zero,
                    IntPtr.Zero))
                throw new Exception(
                    "AdjustTokenPrivileges failed for " +
                    privilegeName +
                    ": " +
                    new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()).Message);

            int lastError = Marshal.GetLastWin32Error();
            if (lastError != 0)
                throw new Exception(
                    "Windows did not grant " +
                    privilegeName +
                    ": " +
                    new System.ComponentModel.Win32Exception(lastError).Message);
        }
        finally
        {
            if (token != IntPtr.Zero)
                CloseHandle(token);
        }
    }

    static RegistryKey OpenMachineRegistryKeyNative(
        string path,
        RegistryRights rights)
    {
        IntPtr raw = IntPtr.Zero;
        int status = RegOpenKeyEx(
            HkeyLocalMachine,
            path,
            0,
            ((int)rights) | KeyWow6464,
            out raw);
        if (status != ErrorSuccess || raw == IntPtr.Zero)
            throw new Exception(
                "RegOpenKeyEx failed for HKLM\\" +
                path +
                ": " +
                new System.ComponentModel.Win32Exception(status).Message);

        try
        {
            SafeRegistryHandle safe = new SafeRegistryHandle(raw, true);
            raw = IntPtr.Zero;
            return RegistryKey.FromHandle(safe, RegistryView.Registry64);
        }
        finally
        {
            if (raw != IntPtr.Zero)
                RegCloseKey(raw);
        }
    }

    static void SetMachineRegistrySecurityNative(
        string path,
        RegistryRights openRights,
        int securityInformation,
        byte[] descriptor)
    {
        if (descriptor == null || descriptor.Length == 0)
            throw new Exception("Registry security descriptor is empty.");

        using (RegistryKey key = OpenMachineRegistryKeyNative(path, openRights))
        {
            SafeRegistryHandle safe = key.Handle;
            GCHandle pin = default(GCHandle);
            try
            {
                pin = GCHandle.Alloc(descriptor, GCHandleType.Pinned);
                int status = RegSetKeySecurity(
                    safe.DangerousGetHandle(),
                    securityInformation,
                    pin.AddrOfPinnedObject());
                if (status != ErrorSuccess)
                    throw new Exception(
                        "RegSetKeySecurity failed for HKLM\\" +
                        path +
                        ": " +
                        new System.ComponentModel.Win32Exception(status).Message);
            }
            finally
            {
                if (pin.IsAllocated)
                    pin.Free();
            }
        }
    }

    static byte[] SnapshotMachineRegistrySecurity(string path)
    {
        using (RegistryKey key = OpenMachineRegistryKeyNative(
            path,
            RegistryRights.ReadPermissions))
        {
            RegistrySecurity security = key.GetAccessControl(
                AccessControlSections.Owner |
                AccessControlSections.Group |
                AccessControlSections.Access);
            return security.GetSecurityDescriptorBinaryForm();
        }
    }

    static void TakeOwnershipAndGrantAdministratorsRegistryAccess(
        string path)
    {
        SecurityIdentifier administrators =
            new SecurityIdentifier(
                WellKnownSidType.BuiltinAdministratorsSid,
                null);

        SetProcessPrivilege("SeTakeOwnershipPrivilege", true);
        try
        {
            var ownerSecurity = new RegistrySecurity();
            ownerSecurity.SetOwner(administrators);
            SetMachineRegistrySecurityNative(
                path,
                RegistryRights.TakeOwnership,
                OwnerSecurityInformation,
                ownerSecurity.GetSecurityDescriptorBinaryForm());
        }
        finally
        {
            try
            {
                SetProcessPrivilege(
                    "SeTakeOwnershipPrivilege",
                    false);
            }
            catch
            {
            }
        }

        byte[] current = SnapshotMachineRegistrySecurity(path);
        var writableSecurity = new RegistrySecurity();
        writableSecurity.SetSecurityDescriptorBinaryForm(current);
        writableSecurity.SetAccessRule(
            new RegistryAccessRule(
                administrators,
                RegistryRights.FullControl,
                InheritanceFlags.ContainerInherit |
                InheritanceFlags.ObjectInherit,
                PropagationFlags.None,
                AccessControlType.Allow));

        SetMachineRegistrySecurityNative(
            path,
            RegistryRights.ReadPermissions |
            RegistryRights.ChangePermissions,
            DaclSecurityInformation,
            writableSecurity.GetSecurityDescriptorBinaryForm());
    }

    static bool TryRestoreMachineRegistrySecurity(
        string path,
        byte[] descriptor,
        out string error)
    {
        error = "";
        if (descriptor == null || descriptor.Length == 0)
            return true;

        SecurityIdentifier administrators =
            new SecurityIdentifier(
                WellKnownSidType.BuiltinAdministratorsSid,
                null);

        try
        {
            SetProcessPrivilege("SeTakeOwnershipPrivilege", true);
            try
            {
                var temporaryOwner = new RegistrySecurity();
                temporaryOwner.SetOwner(administrators);
                SetMachineRegistrySecurityNative(
                    path,
                    RegistryRights.TakeOwnership,
                    OwnerSecurityInformation,
                    temporaryOwner.GetSecurityDescriptorBinaryForm());
            }
            finally
            {
                try
                {
                    SetProcessPrivilege(
                        "SeTakeOwnershipPrivilege",
                        false);
                }
                catch
                {
                }
            }

            SetProcessPrivilege("SeRestorePrivilege", true);
            try
            {
                SetMachineRegistrySecurityNative(
                    path,
                    RegistryRights.ReadPermissions |
                    RegistryRights.ChangePermissions |
                    RegistryRights.TakeOwnership,
                    OwnerSecurityInformation |
                    GroupSecurityInformation |
                    DaclSecurityInformation,
                    descriptor);
            }
            finally
            {
                try
                {
                    SetProcessPrivilege(
                        "SeRestorePrivilege",
                        false);
                }
                catch
                {
                }
            }

            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    static RegistryKey OpenWritableMachineKey(string path)
    {
        try
        {
            return OpenMachineRegistryKeyNative(
                path,
                RegistryRights.QueryValues |
                RegistryRights.SetValue |
                RegistryRights.CreateSubKey |
                RegistryRights.EnumerateSubKeys |
                RegistryRights.ReadKey);
        }
        catch
        {
        }

        if (!IsAdministrator())
            throw new UnauthorizedAccessException(
                "Administrator rights are required for the audio endpoint registry.");

        TakeOwnershipAndGrantAdministratorsRegistryAccess(path);

        try
        {
            return OpenMachineRegistryKeyNative(
                path,
                RegistryRights.QueryValues |
                RegistryRights.SetValue |
                RegistryRights.CreateSubKey |
                RegistryRights.EnumerateSubKeys |
                RegistryRights.ReadKey);
        }
        catch (Exception ex)
        {
            throw new Exception(
                "protected registry key remained unwritable after applying Equalizer APO-style permissions: " +
                ex.Message,
                ex);
        }
    }

    static string RegistryStringOrSentinel(RegistryKey key, string name, string sentinel)
    {
        if (key == null) return sentinel;
        object raw = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        if (raw == null) return sentinel;
        string value = Convert.ToString(raw);
        if (String.Equals(value, EqualizerApoPreMixGuid, StringComparison.OrdinalIgnoreCase) ||
            String.Equals(value, "{EC1CC9CE-FAED-4822-828A-82A81A6F018F}", StringComparison.OrdinalIgnoreCase))
            return "!VALUE";
        return value;
    }

    static string RealApoGuidOrEmpty(string value)
    {
        if (String.IsNullOrWhiteSpace(value) ||
            String.Equals(value, "!KEY", StringComparison.Ordinal) ||
            String.Equals(value, "!VALUE", StringComparison.Ordinal))
            return "";
        return value;
    }

    static bool RegisterEqualizerApoOnDefaultCapture(MicEndpointInfo endpoint)
    {
        string[] apoValueNames =
        {
            "{d04e05a6-594b-4fb6-a80d-01af5eed7d1d},1",
            "{d04e05a6-594b-4fb6-a80d-01af5eed7d1d},2",
            "{d04e05a6-594b-4fb6-a80d-01af5eed7d1d},5",
            "{d04e05a6-594b-4fb6-a80d-01af5eed7d1d},6",
            "{d04e05a6-594b-4fb6-a80d-01af5eed7d1d},7"
        };

        string fxPath = endpoint.RegistryPath + @"\FxProperties";
        bool fxExisted = Registry.LocalMachine.OpenSubKey(fxPath, false) != null;
        using (RegistryKey currentFx = Registry.LocalMachine.OpenSubKey(fxPath, false))
        {
            if (currentFx != null)
            {
                string lfx = Convert.ToString(currentFx.GetValue(apoValueNames[0], ""));
                string sfx = Convert.ToString(currentFx.GetValue(apoValueNames[2], ""));
                if (String.Equals(lfx, EqualizerApoPreMixGuid, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(sfx, EqualizerApoPreMixGuid, StringComparison.OrdinalIgnoreCase))
                    return false;
            }
        }

        RegistryKey fx = null;
        try
        {
            if (fxExisted)
            {
                try
                {
                    fx = OpenWritableMachineKey(fxPath);
                }
                catch (Exception ex)
                {
                    throw new Exception(
                        "opening existing microphone FxProperties for write failed: " +
                        ex.Message,
                        ex);
                }
            }
            else
            {
                try
                {
                    using (RegistryKey endpointKey = OpenWritableMachineKey(endpoint.RegistryPath))
                    using (RegistryKey created = endpointKey.CreateSubKey(
                        "FxProperties",
                        RegistryKeyPermissionCheck.ReadWriteSubTree))
                    {
                        if (created == null)
                            throw new Exception("CreateSubKey returned no registry key.");
                    }

                    fx = OpenWritableMachineKey(fxPath);
                }
                catch (Exception ex)
                {
                    throw new Exception(
                        "creating microphone FxProperties failed: " +
                        ex.Message,
                        ex);
                }
            }

            using (fx)
            {
                if (fx == null)
                    throw new Exception("Could not open the default microphone FxProperties registry key.");

                string sentinel = fxExisted ? "!VALUE" : "!KEY";
                string[] originals = apoValueNames
                    .Select(name => RegistryStringOrSentinel(fx, name, sentinel))
                    .ToArray();

                using (RegistryKey childRoot = Registry.LocalMachine.CreateSubKey(
                    @"SOFTWARE\EqualizerAPO\Child APOs",
                    RegistryKeyPermissionCheck.ReadWriteSubTree))
                using (RegistryKey child = childRoot.CreateSubKey(
                    endpoint.Guid,
                    RegistryKeyPermissionCheck.ReadWriteSubTree))
                {
                    for (int i = 0; i < apoValueNames.Length; i++)
                        child.SetValue(apoValueNames[i], originals[i], RegistryValueKind.String);

                    bool onlyLegacy =
                        fxExisted &&
                        (fx.GetValue(apoValueNames[0]) != null || fx.GetValue(apoValueNames[1]) != null) &&
                        fx.GetValue(apoValueNames[2]) == null &&
                        fx.GetValue(apoValueNames[3]) == null &&
                        fx.GetValue(apoValueNames[4]) == null &&
                        fx.GetValue("{d04e05a6-594b-4fb6-a80d-01af5eed7d1d},13") == null &&
                        fx.GetValue("{d04e05a6-594b-4fb6-a80d-01af5eed7d1d},14") == null &&
                        fx.GetValue("{d04e05a6-594b-4fb6-a80d-01af5eed7d1d},15") == null;

                    bool combinedDevice;
                    using (RegistryKey props = Registry.LocalMachine.OpenSubKey(
                        endpoint.RegistryPath + @"\Properties",
                        false))
                    {
                        combinedDevice =
                            props != null &&
                            props.GetValue("{b3f8fa53-0004-438e-9003-51a46e139bfc},41") != null;
                    }

                    bool useLegacy = !fxExisted || onlyLegacy;
                    string preMixChild;
                    if (useLegacy)
                    {
                        preMixChild = originals[0];
                        if (String.Equals(originals[0], "!VALUE", StringComparison.Ordinal) &&
                            String.Equals(originals[1], "!VALUE", StringComparison.Ordinal))
                            preMixChild = originals[2];

                        fx.SetValue(apoValueNames[0], EqualizerApoPreMixGuid, RegistryValueKind.String);
                        fx.DeleteValue(apoValueNames[2], false);
                        fx.DeleteValue(apoValueNames[3], false);
                        fx.DeleteValue(apoValueNames[4], false);
                    }
                    else
                    {
                        preMixChild = originals[2];
                        int pairedIndex = combinedDevice ? 3 : 4;
                        if (String.Equals(originals[2], "!VALUE", StringComparison.Ordinal) &&
                            String.Equals(originals[pairedIndex], "!VALUE", StringComparison.Ordinal))
                            preMixChild = originals[0];

                        fx.DeleteValue(apoValueNames[0], false);
                        fx.DeleteValue(apoValueNames[1], false);
                        fx.SetValue(apoValueNames[2], EqualizerApoPreMixGuid, RegistryValueKind.String);
                        if (fx.GetValue("{d3993a3f-99c2-4402-b5ec-a92a0367664b},5") == null)
                            fx.SetValue(
                                "{d3993a3f-99c2-4402-b5ec-a92a0367664b},5",
                                new string[] { "{C18E2F7E-933D-4965-B7D1-1EEF228D2AF3}" },
                                RegistryValueKind.MultiString);
                    }

                    child.SetValue("PreMixChild", RealApoGuidOrEmpty(preMixChild), RegistryValueKind.String);
                    child.SetValue("PostMixChild", "", RegistryValueKind.String);
                    child.SetValue("AllowSilentBufferModification", "false", RegistryValueKind.String);
                    child.SetValue("Version", "2", RegistryValueKind.String);
                }

                if (!fxExisted)
                    fx.SetValue(
                        "{b725f130-47ef-101a-a5f1-02608c9eebac},10",
                        "Equalizer APO",
                        RegistryValueKind.String);

                fx.DeleteValue("{1da5d803-d492-4edd-8c23-e0c0ffee7f0e},5", false);
            }
        }
        finally
        {
            if (fx != null)
                fx.Dispose();
        }

        return true;
    }

    static bool RegisterEqualizerApoOnDefaultCaptureTransactional(
        MicEndpointInfo endpoint)
    {
        string fxPath = endpoint.RegistryPath + @"\FxProperties";
        bool fxExisted = Registry.LocalMachine.OpenSubKey(fxPath, false) != null;
        byte[] endpointSecurity =
            SnapshotMachineRegistrySecurity(endpoint.RegistryPath);
        byte[] fxSecurity = fxExisted
            ? SnapshotMachineRegistrySecurity(fxPath)
            : null;

        try
        {
            return RegisterEqualizerApoOnDefaultCapture(endpoint);
        }
        catch (Exception ex)
        {
            var rollbackErrors = new List<string>();

            if (fxSecurity != null)
            {
                string fxRollbackError;
                if (!TryRestoreMachineRegistrySecurity(
                        fxPath,
                        fxSecurity,
                        out fxRollbackError))
                    rollbackErrors.Add(
                        "FxProperties security: " + fxRollbackError);
            }

            string endpointRollbackError;
            if (!TryRestoreMachineRegistrySecurity(
                    endpoint.RegistryPath,
                    endpointSecurity,
                    out endpointRollbackError))
                rollbackErrors.Add(
                    "endpoint security: " + endpointRollbackError);

            if (rollbackErrors.Count > 0)
                throw new Exception(
                    "Equalizer APO endpoint registration failed (" +
                    ex.Message +
                    "), and WGDot could not fully restore registry security (" +
                    String.Join("; ", rollbackErrors.ToArray()) +
                    ").",
                    ex);

            throw new Exception(
                "Equalizer APO endpoint registration failed (" +
                ex.Message +
                "). WGDot restored the microphone endpoint registry security.",
                ex);
        }
    }

    static string NormalizeMicSuppressionMode(string mode)
    {
        if (String.Equals(mode, "stereo", StringComparison.OrdinalIgnoreCase))
            return "stereo";
        return "mono";
    }

    static Dictionary<string, object> ReadMicSuppressionState()
    {
        return ReadJson(MicSuppressionStatePath) ?? new Dictionary<string, object>();
    }

    static void WriteMicSuppressionState(
        bool enabled,
        string mode,
        MicEndpointInfo endpoint)
    {
        var state = new Dictionary<string, object>();
        state["enabled"] = enabled;
        state["mode"] = NormalizeMicSuppressionMode(mode);
        if (endpoint != null)
        {
            state["deviceGuid"] = endpoint.Guid;
            state["deviceName"] = endpoint.DeviceName;
            state["connectionName"] = endpoint.ConnectionName;
            state["sampleRate"] = endpoint.SampleRate;
            state["channels"] = endpoint.Channels;
        }
        state["updatedAt"] = DateTime.UtcNow.ToString("o");
        WriteJson(MicSuppressionStatePath, state);
    }

    static void SetMicSuppressionSelection(bool enabled)
    {
        InstallationSelection selection = ReadInstallationSelection();
        if (selection == null) return;

        selection.Tweaks.RemoveAll(
            id => String.Equals(
                id,
                "rnnoise-mic-suppression",
                StringComparison.OrdinalIgnoreCase));
        if (enabled)
            selection.Tweaks.Add("rnnoise-mic-suppression");
        selection.TweaksConfigured = true;
        WriteInstallationSelection(selection);
    }

    static string RemoveWgdotRnnoiseIncludeBlock(string text)
    {
        return Regex.Replace(
            text ?? "",
            @"(?ms)^# WGDot RNNoise microphone suppression BEGIN\r?\n.*?^# WGDot RNNoise microphone suppression END\r?\n?",
            "");
    }

    static void WriteRnnoiseEqualizerConfig(
        bool enabled,
        string mode,
        MicEndpointInfo endpoint,
        string monoPath,
        string stereoPath)
    {
        string configRoot = GetEqualizerApoConfigPath();
        Directory.CreateDirectory(configRoot);
        string managedPath = Path.Combine(configRoot, "wgdot-mic-suppression.txt");
        string mainPath = Path.Combine(configRoot, "config.txt");
        string plugin = String.Equals(mode, "stereo", StringComparison.OrdinalIgnoreCase)
            ? stereoPath
            : monoPath;

        string managed =
            "# Managed by WGDot. Use 'wgdot mic-suppression mono|stereo' to change mode.\r\n" +
            "Device: " + endpoint.Guid + "\r\n" +
            "VSTPlugin: Library \"" + plugin + "\"\r\n" +
            "Device: all\r\n";
        File.WriteAllText(managedPath, managed, new UTF8Encoding(false));

        string main = File.Exists(mainPath)
            ? File.ReadAllText(mainPath)
            : "";
        string clean = RemoveWgdotRnnoiseIncludeBlock(main).TrimEnd('\r', '\n');
        if (enabled)
        {
            if (clean.Length > 0) clean += "\r\n\r\n";
            clean +=
                "# WGDot RNNoise microphone suppression BEGIN\r\n" +
                "Include: wgdot-mic-suppression.txt\r\n" +
                "# WGDot RNNoise microphone suppression END\r\n";
        }
        else if (clean.Length > 0)
        {
            clean += "\r\n";
        }

        File.WriteAllText(mainPath, clean, new UTF8Encoding(false));
    }

    static void ApplyRnnoiseMicSuppression(bool enable, string requestedMode)
    {
        if (!IsAdministrator())
            throw new UnauthorizedAccessException("RNNoise microphone suppression setup requires administrator rights.");

        Dictionary<string, object> prior = ReadMicSuppressionState();
        string mode = NormalizeMicSuppressionMode(
            String.IsNullOrWhiteSpace(requestedMode)
                ? GetString(prior, "mode")
                : requestedMode);

        if (!enable)
        {
            if (IsEqualizerApoInstalled())
            {
                MicEndpointInfo endpoint = GetDefaultCaptureEndpoint();
                string mono = Path.Combine(
                    GetEqualizerApoInstallPath(),
                    "VSTPlugins",
                    "WGDot-RNNoise",
                    "rnnoise_mono.dll");
                string stereo = Path.Combine(
                    GetEqualizerApoInstallPath(),
                    "VSTPlugins",
                    "WGDot-RNNoise",
                    "rnnoise_stereo.dll");
                WriteRnnoiseEqualizerConfig(false, mode, endpoint, mono, stereo);
                WriteMicSuppressionState(false, mode, endpoint);
            }
            else
            {
                WriteMicSuppressionState(false, mode, null);
            }

            Console.WriteLine("RNNoise microphone suppression disabled. Equalizer APO and plugin files were left installed.");
            return;
        }

        MicEndpointInfo current = GetDefaultCaptureEndpoint();
        MicFormatAdjustment formatAdjustment = EnsureDefaultCapture48000(current);
        current = GetDefaultCaptureEndpoint();

        try
        {
            EnsureEqualizerApoInstalled();

            string monoPath;
            string stereoPath;
            EnsureRnnoiseVstFiles(out monoPath, out stereoPath);

            bool endpointRegistrationChanged =
                RegisterEqualizerApoOnDefaultCaptureTransactional(current);
            WriteRnnoiseEqualizerConfig(true, mode, current, monoPath, stereoPath);
            WriteMicSuppressionState(true, mode, current);

            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine("RNNoise microphone suppression enabled.");
            Console.ResetColor();
            Console.WriteLine("Default microphone: " + current.ConnectionName + " | " + current.DeviceName);
            Console.WriteLine("Endpoint: " + current.Guid);
            Console.WriteLine("RNNoise mode: " + mode);
            if (current.SampleRate > 0)
                Console.WriteLine("Microphone format: " + current.SampleRate.ToString(CultureInfo.InvariantCulture) + " Hz, " +
                    current.Channels.ToString(CultureInfo.InvariantCulture) + " channel(s)");
            else
                Console.WriteLine("Microphone sample rate could not be read; verify Windows is set to 48000 Hz.");

            if (endpointRegistrationChanged)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine("Equalizer APO was newly registered on this capture endpoint. Restart Windows once before testing the microphone.");
                Console.ResetColor();
            }
            else
            {
                Console.WriteLine("Equalizer APO was already registered on this capture endpoint; config changes reload automatically.");
            }
        }
        catch (Exception ex)
        {
            if (formatAdjustment != null && formatAdjustment.Changed)
            {
                string rollbackError;
                if (TryRestoreMicFormat(formatAdjustment, out rollbackError))
                    throw new Exception(
                        "RNNoise setup did not complete (" +
                        ex.Message +
                        "). WGDot restored the microphone to " +
                        formatAdjustment.OriginalSampleRate.ToString(CultureInfo.InvariantCulture) +
                        " Hz.",
                        ex);

                throw new Exception(
                    "RNNoise setup did not complete (" +
                    ex.Message +
                    "), and WGDot could not restore the microphone's original " +
                    formatAdjustment.OriginalSampleRate.ToString(CultureInfo.InvariantCulture) +
                    " Hz format (" +
                    rollbackError +
                    "). Restore the microphone format manually in Windows Sound settings.",
                    ex);
            }

            throw;
        }

    }

    static void PrintMicSuppressionStatus()
    {
        Dictionary<string, object> state = ReadMicSuppressionState();
        bool enabled = GetBool(state, "enabled");
        string mode = NormalizeMicSuppressionMode(GetString(state, "mode"));
        MicEndpointInfo current = null;
        try { current = GetDefaultCaptureEndpoint(); } catch { }

        WriteTitle("RNNoise microphone suppression");
        Console.WriteLine("Enabled: " + (enabled ? "yes" : "no"));
        Console.WriteLine("Mode: " + mode);
        Console.WriteLine("Equalizer APO installed: " + (IsEqualizerApoInstalled() ? "yes" : "no"));
        if (current != null)
        {
            Console.WriteLine("Default microphone: " + current.ConnectionName + " | " + current.DeviceName);
            Console.WriteLine("Endpoint: " + current.Guid);
            if (current.SampleRate > 0)
                Console.WriteLine("Format: " + current.SampleRate.ToString(CultureInfo.InvariantCulture) + " Hz, " +
                    current.Channels.ToString(CultureInfo.InvariantCulture) + " channel(s)");
        }

        string configPath = Path.Combine(GetEqualizerApoConfigPath(), "config.txt");
        bool linked = false;
        if (File.Exists(configPath))
        {
            linked = File.ReadAllText(configPath).IndexOf(
                "# WGDot RNNoise microphone suppression BEGIN",
                StringComparison.Ordinal) >= 0;
        }
        Console.WriteLine("WGDot Equalizer APO include active: " + (linked ? "yes" : "no"));
    }

    static string NormalizeMicSuppressionResultPath(string rawPath)
    {
        if (String.IsNullOrWhiteSpace(rawPath))
            throw new Exception("Missing RNNoise elevated result path.");

        string full = Path.GetFullPath(rawPath);
        string root = Path.GetFullPath(StateRoot)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string prefix = root + Path.DirectorySeparatorChar;
        string fileName = Path.GetFileName(full);

        if (!full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
            !Regex.IsMatch(
                fileName ?? "",
                "^mic-suppression-result-[0-9a-f]{32}\\.json$",
                RegexOptions.IgnoreCase))
            throw new Exception("Invalid RNNoise elevated result path.");

        return full;
    }

    static void WriteMicSuppressionElevatedResult(
        string resultPath,
        bool success,
        string error)
    {
        if (String.IsNullOrWhiteSpace(resultPath)) return;

        string normalized = NormalizeMicSuppressionResultPath(resultPath);
        var result = new Dictionary<string, object>();
        result["success"] = success;
        result["error"] = error ?? "";
        WriteJson(normalized, result);
    }

    static int RunMicSuppressionActionElevated(
        string action,
        string resultPath)
    {
        try
        {
            if (action == "enable")
            {
                ApplyRnnoiseMicSuppression(true, null);
                SetMicSuppressionSelection(true);
            }
            else if (action == "disable")
            {
                ApplyRnnoiseMicSuppression(false, null);
                SetMicSuppressionSelection(false);
            }
            else
            {
                Dictionary<string, object> state = ReadMicSuppressionState();
                bool enabled = GetBool(state, "enabled");
                string mode = action;
                if (enabled)
                {
                    ApplyRnnoiseMicSuppression(true, mode);
                }
                else
                {
                    WriteMicSuppressionState(false, mode, null);
                    Console.WriteLine(
                        "RNNoise mode set to " +
                        mode +
                        ". Suppression remains disabled.");
                }
            }

            WriteMicSuppressionElevatedResult(resultPath, true, "");
            return 0;
        }
        catch (Exception ex)
        {
            WriteMicSuppressionElevatedResult(resultPath, false, ex.Message);
            throw;
        }
    }

    static int RunElevatedMicSuppression(string action)
    {
        string resultPath = Path.Combine(
            StateRoot,
            "mic-suppression-result-" +
            Guid.NewGuid().ToString("N") +
            ".json");

        SafeDeleteFile(resultPath);
        try
        {
            int exitCode = RunElevatedSelfWithExitCode(
                "mic-suppression " +
                action +
                " --result " +
                Q(resultPath));

            Dictionary<string, object> result = ReadJson(resultPath);
            if (result != null && !GetBool(result, "success"))
            {
                string error = GetString(result, "error");
                if (!String.IsNullOrWhiteSpace(error))
                    throw new Exception(error);
            }

            if (exitCode != 0)
                throw new Exception(
                    "Elevated RNNoise microphone suppression failed with exit code " +
                    exitCode.ToString(CultureInfo.InvariantCulture) + ".");

            if (result == null || !GetBool(result, "success"))
                throw new Exception(
                    "Elevated RNNoise microphone suppression did not return a success result.");

            return 0;
        }
        finally
        {
            SafeDeleteFile(resultPath);
        }
    }

    static int MicSuppressionFromArgs(string[] args)
    {
        string action = args.Length == 0 ? "status" : args[0].Trim().ToLowerInvariant();
        string resultPath = GetOption(args, "--result");

        if (action == "status")
        {
            PrintMicSuppressionStatus();
            return 0;
        }

        if (action != "enable" &&
            action != "disable" &&
            action != "mono" &&
            action != "stereo")
            throw new Exception("mic-suppression requires enable, disable, mono, stereo, or status.");

        if (!IsAdministrator())
        {
            if (!String.IsNullOrWhiteSpace(resultPath))
                throw new Exception("RNNoise elevated result path is valid only inside the elevated worker.");
            return RunElevatedMicSuppression(action);
        }

        if (!String.IsNullOrWhiteSpace(resultPath))
            resultPath = NormalizeMicSuppressionResultPath(resultPath);

        return RunMicSuppressionActionElevated(action, resultPath);
    }

    static void TweakManager()
    {
        SourceContext source = ResolveDefaultSource();
        Dictionary<string, object> manifest = source.Manifest;
        InstallationSelection existing = ReadInstallationSelection();

        if (existing == null)
        {
            WriteTitle("Windows tweaks / integrations");
            Console.WriteLine("No WGDot install profile exists yet.");
            Console.WriteLine("Run Install / reconcile software first so WGDot can remember Normal/Work defaults.");
            Pause();
            return;
        }

        var oldPersistent = existing.TweaksConfigured
            ? new HashSet<string>(existing.Tweaks.Where(id => !IsActionOnlyTweak(manifest, id)), StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(GetDefaultTweakIds(manifest, existing.Scope), StringComparer.OrdinalIgnoreCase);

        List<ChoiceItem> choices = BuildTweakChoices(manifest, existing.Scope, existing, true);
        choices = ReadMultiChoice("Windows tweaks / integrations", choices);
        if (choices == null) return;

        var requested = new HashSet<string>(
            choices.Where(x => x.Selected).Select(x => x.Id),
            StringComparer.OrdinalIgnoreCase);
        var newPersistent = new HashSet<string>(
            requested.Where(id => !IsActionOnlyTweak(manifest, id)),
            StringComparer.OrdinalIgnoreCase);
        var actions = requested.Where(id => IsActionOnlyTweak(manifest, id)).ToList();

        WriteTitle("Windows tweak review");
        foreach (object raw in GetList(manifest, "tweaks"))
        {
            var tweak = AsDictionary(raw);
            string id = GetString(tweak, "id");
            string name = GetString(tweak, "name");

            if (IsActionOnlyTweak(manifest, id))
            {
                if (actions.Contains(id, StringComparer.OrdinalIgnoreCase))
                    Console.WriteLine("RUN      " + name);
            }
            else if (!oldPersistent.Contains(id) && newPersistent.Contains(id))
            {
                Console.WriteLine("ENABLE   " + name);
            }
            else if (oldPersistent.Contains(id) && !newPersistent.Contains(id))
            {
                Console.WriteLine("DISABLE  " + name);
            }
        }

        if (oldPersistent.SetEquals(newPersistent) && actions.Count == 0)
        {
            Console.WriteLine("No tweak changes selected.");
            Pause();
            return;
        }

        Console.WriteLine();
        if (!ReadYesNo("Apply exactly these tweak changes? [y/N]", false))
            return;

        foreach (string id in oldPersistent.Where(x => !newPersistent.Contains(x)).ToList())
            ApplyTweak(id, false, true);

        foreach (string id in newPersistent.Where(x => !oldPersistent.Contains(x)).ToList())
            ApplyTweak(id, true, true);

        foreach (string id in actions)
            RunActionTweak(id);

        existing.Tweaks = newPersistent.ToList();
        existing.TweaksConfigured = true;
        WriteInstallationSelection(existing);

        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine("WGDot tweak selection applied.");
        Console.ResetColor();
        Pause();
    }

    static void ApplySelectedInstallTweaks(Dictionary<string, object> manifest, InstallationSelection selection)
    {
        if (selection == null || selection.Tweaks == null || selection.Tweaks.Count == 0) return;

        Console.WriteLine();
        Console.WriteLine("Applying selected Windows tweaks / integrations...");

        foreach (string id in selection.Tweaks.ToList())
        {
            if (TweakRunsInElevatedBatch(id))
                continue;

            if (IsActionOnlyTweak(manifest, id))
                RunActionTweak(id);
            else
                ApplyTweak(id, true, true);
        }
    }

    static int ApplyTweakFromArgs(string[] args)
    {
        string id = GetOption(args, "--id");
        string enabled = GetOption(args, "--enable");
        if (String.IsNullOrWhiteSpace(id) || (enabled != "0" && enabled != "1"))
            throw new Exception("apply-tweak requires --id <id> --enable <0|1>.");

        // Direct tweak commands should match the interactive tweak manager: try
        // the user token first, then request UAC only when Windows denies access.
        ApplyTweak(id, enabled == "1", true);
        return 0;
    }

    static bool TweakNeedsAdministrator(string id)
    {
        return
            String.Equals(id, "automatic-time-and-timezone", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(id, "dual-boot-utc-hardware-clock", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(id, "rnnoise-mic-suppression", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(id, "disable-remote-assistance", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(id, "enable-windows-sudo", StringComparison.OrdinalIgnoreCase);
    }

    static bool TweakRunsInElevatedBatch(string id)
    {
        return
            TweakNeedsAdministrator(id) ||
            String.Equals(id, "clean-taskbar-items", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(id, "disable-printscreen-snipping", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(id, "disable-enhanced-pointer-precision", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(id, "communications-do-nothing", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(id, "disable-snap-assist", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(id, "reduce-visual-effects", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(id, "classic-context-menu", StringComparison.OrdinalIgnoreCase);
    }

    static void ApplyTweak(string id, bool enable, bool allowElevation)
    {
        if (String.Equals(id, "rnnoise-mic-suppression", StringComparison.OrdinalIgnoreCase))
        {
            int code = MicSuppressionFromArgs(
                new string[] { enable ? "enable" : "disable" });
            if (code != 0)
                throw new Exception(
                    "RNNoise microphone suppression operation failed with exit code " +
                    code.ToString(CultureInfo.InvariantCulture) + ".");
            return;
        }

        if (TweakNeedsAdministrator(id) && !IsAdministrator())
        {
            if (!allowElevation)
                throw new Exception("Tweak '" + id + "' requires administrator rights.");

            RunElevatedSelf(
                "apply-tweak --id " + Q(id) + " --enable " + (enable ? "1" : "0"));
            return;
        }

        try
        {
            ApplyTweakCore(id, enable);
        }
        catch (UnauthorizedAccessException)
        {
            if (!allowElevation || IsAdministrator())
                throw;

            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("Windows denied normal-user access for tweak '" + id + "'; retrying it once with administrator approval.");
            Console.ResetColor();
            RunElevatedSelf(
                "apply-tweak --id " + Q(id) + " --enable " + (enable ? "1" : "0"));
            return;
        }

        RefreshShellSettings();
    }

    static void ApplyTweakCore(string id, bool enable)
    {
        if (String.Equals(id, "micro-text-defaults", StringComparison.OrdinalIgnoreCase))
            ApplyMicroTextDefaults(enable);
        else if (String.Equals(id, "disable-windows-shell-hotkeys", StringComparison.OrdinalIgnoreCase))
            ApplyWindowsShellHotkeysPolicy(enable);
        else if (String.Equals(id, "clean-taskbar-items", StringComparison.OrdinalIgnoreCase))
            ApplyCleanTaskbar(enable);
        else if (String.Equals(id, "disable-printscreen-snipping", StringComparison.OrdinalIgnoreCase))
            ApplyPrintScreenSnipping(enable);
        else if (String.Equals(id, "disable-enhanced-pointer-precision", StringComparison.OrdinalIgnoreCase))
            ApplyPointerPrecision(enable);
        else if (String.Equals(id, "communications-do-nothing", StringComparison.OrdinalIgnoreCase))
            ApplyCommunicationsDucking(enable);
        else if (String.Equals(id, "rnnoise-mic-suppression", StringComparison.OrdinalIgnoreCase))
            ApplyRnnoiseMicSuppression(enable, null);
        else if (String.Equals(id, "disable-snap-assist", StringComparison.OrdinalIgnoreCase))
            ApplySnapAssist(enable);
        else if (String.Equals(id, "automatic-time-and-timezone", StringComparison.OrdinalIgnoreCase))
            ApplyAutomaticTimeAndTimeZone(enable);
        else if (String.Equals(id, "dual-boot-utc-hardware-clock", StringComparison.OrdinalIgnoreCase))
            ApplyDualBootUtcHardwareClock(enable);
        else if (String.Equals(id, "disable-remote-assistance", StringComparison.OrdinalIgnoreCase))
            ApplyRemoteAssistance(enable);
        else if (String.Equals(id, "enable-windows-sudo", StringComparison.OrdinalIgnoreCase))
            ApplyWindowsSudo(enable);
        else if (String.Equals(id, "reduce-visual-effects", StringComparison.OrdinalIgnoreCase))
            ApplyReducedVisualEffects(enable);
        else if (String.Equals(id, "classic-context-menu", StringComparison.OrdinalIgnoreCase))
            ApplyClassicContextMenu(enable);
        else if (String.Equals(id, "oops-all-links-cursor", StringComparison.OrdinalIgnoreCase))
            ApplyOopsCursor(enable);
        else
            throw new Exception("Unknown WGDot tweak: " + id);
    }

    static void RunActionTweak(string id)
    {
        if (String.Equals(id, "privacy-sexy", StringComparison.OrdinalIgnoreCase))
        {
            RunPrivacySexy();
            return;
        }
        if (String.Equals(id, "restore-clipboard-history", StringComparison.OrdinalIgnoreCase))
        {
            RestorePrivacySexyClipboardHistory();
            return;
        }
        if (String.Equals(id, "restore-screenshot-border-control", StringComparison.OrdinalIgnoreCase))
        {
            int exitCode = RestorePrivacySexyScreenshotBorderControl();
            if (exitCode != 0)
                throw new Exception("Screenshot border control restore stopped because an existing policy was preserved.");
            return;
        }
        throw new Exception("Unknown WGDot action tweak: " + id);
    }

    static string[] GetScreenshotBorderPolicyValueNames()
    {
        return new string[]
        {
            "LetAppsAccessGraphicsCaptureWithoutBorder",
            "LetAppsAccessGraphicsCaptureWithoutBorder_UserInControlOfTheseApps",
            "LetAppsAccessGraphicsCaptureWithoutBorder_ForceAllowTheseApps",
            "LetAppsAccessGraphicsCaptureWithoutBorder_ForceDenyTheseApps"
        };
    }

    static bool HasAnyScreenshotBorderPolicyValue()
    {
        const string path = @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy";
        using (RegistryKey key = Registry.LocalMachine.OpenSubKey(path, false))
        {
            if (key == null) return false;

            var existing = new HashSet<string>(
                key.GetValueNames(),
                StringComparer.OrdinalIgnoreCase);
            return GetScreenshotBorderPolicyValueNames().Any(existing.Contains);
        }
    }

    static string ReadScreenshotBorderConsentValue()
    {
        const string path =
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\graphicsCaptureWithoutBorder";

        using (RegistryKey key = Registry.LocalMachine.OpenSubKey(path, false))
        {
            if (key == null) return "";
            object raw = key.GetValue(
                "Value",
                null,
                RegistryValueOptions.DoNotExpandEnvironmentNames);
            return raw == null ? "" : raw.ToString();
        }
    }

    static bool IsEmptyScreenshotBorderPolicyListValue(object raw)
    {
        if (raw == null) return true;

        string[] values = raw as string[];
        if (values != null)
            return values.All(value =>
                String.IsNullOrWhiteSpace((value ?? "").Trim('\0')));

        string text = raw as string;
        if (text != null)
            return String.IsNullOrWhiteSpace(text.Trim('\0'));

        return false;
    }

    static bool IsKnownPrivacySexyScreenshotBorderPolicy()
    {
        const string path = @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy";
        const string defaultName = "LetAppsAccessGraphicsCaptureWithoutBorder";

        using (RegistryKey key = Registry.LocalMachine.OpenSubKey(path, false))
        {
            if (key == null) return false;

            object rawDefault = key.GetValue(
                defaultName,
                null,
                RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (rawDefault == null) return false;

            try
            {
                if (Convert.ToInt32(rawDefault, CultureInfo.InvariantCulture) != 2)
                    return false;
            }
            catch
            {
                return false;
            }

            string[] names = GetScreenshotBorderPolicyValueNames();
            for (int i = 1; i < names.Length; i++)
            {
                object raw = key.GetValue(
                    names[i],
                    null,
                    RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (raw != null && !IsEmptyScreenshotBorderPolicyListValue(raw))
                    return false;
            }
        }

        return true;
    }

    static bool RemoveKnownPrivacySexyScreenshotBorderPolicy()
    {
        if (!IsKnownPrivacySexyScreenshotBorderPolicy())
            return false;

        const string path = @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy";
        using (RegistryKey key = OpenRegistryKeyForValueWrite("HKLM", path))
        {
            if (key == null)
                throw new Exception("Could not open HKLM\\" + path + " for screenshot border recovery.");

            var existing = new HashSet<string>(
                key.GetValueNames(),
                StringComparer.OrdinalIgnoreCase);
            foreach (string name in GetScreenshotBorderPolicyValueNames())
            {
                if (existing.Contains(name))
                    key.DeleteValue(name, false);
            }
        }

        Console.WriteLine("Removed privacy.sexy's screenshot-border Force Deny policy.");
        return true;
    }

    static bool RestoreScreenshotBorderConsent()
    {
        const string path =
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\graphicsCaptureWithoutBorder";
        string current = ReadScreenshotBorderConsentValue();

        if (String.Equals(current, "Allow", StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine("Screenshot-border access is already allowed.");
            return false;
        }

        if (!String.IsNullOrWhiteSpace(current) &&
            !String.Equals(current, "Deny", StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine(
                "Preserved screenshot-border access because its value is neither Allow nor the privacy.sexy Deny value.");
            return false;
        }

        using (RegistryKey key = OpenRegistryKeyForValueWrite("HKLM", path))
        {
            if (key == null)
                throw new Exception("Could not open HKLM\\" + path + " for screenshot border recovery.");
            key.SetValue("Value", "Allow", RegistryValueKind.String);
        }

        Console.WriteLine("Allowed apps to request borderless screen capture.");
        return true;
    }

    static int RestorePrivacySexyScreenshotBorderControl()
    {
        bool hasPolicy = HasAnyScreenshotBorderPolicyValue();
        bool knownPolicy = IsKnownPrivacySexyScreenshotBorderPolicy();
        string consent = ReadScreenshotBorderConsentValue();

        if (hasPolicy && !knownPolicy)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine();
            Console.WriteLine(
                "Screenshot-border policy was not changed because it does not match privacy.sexy's known Force Deny pattern.");
            Console.WriteLine(
                "This may be an organization or custom policy. WGDot will not override it.");
            Console.ResetColor();
            return 3;
        }

        bool needsRepair =
            knownPolicy ||
            String.Equals(consent, "Deny", StringComparison.OrdinalIgnoreCase);

        if (!needsRepair)
        {
            Console.WriteLine();
            Console.WriteLine("Screenshot border control is not disabled by the known privacy.sexy settings.");
            return 0;
        }

        if (!IsAdministrator())
        {
            Console.WriteLine();
            Console.WriteLine(
                "Restoring screenshot border control needs administrator approval for the Windows policy setting.");
            int exitCode = RunElevatedSelfWithExitCode(
                "restore-screenshot-border-control-elevated");
            if (exitCode != 0)
                throw new Exception(
                    "Elevated screenshot border control restore failed with exit code " +
                    exitCode.ToString(CultureInfo.InvariantCulture) + ".");
            return 0;
        }

        Console.WriteLine();
        Console.WriteLine("Restore screenshot border control");

        bool changed = false;
        if (knownPolicy)
            changed |= RemoveKnownPrivacySexyScreenshotBorderPolicy();

        changed |= RestoreScreenshotBorderConsent();
        RefreshShellSettings();

        Console.WriteLine();
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine(changed
            ? "Windows screenshot border control was restored."
            : "Windows screenshot border control already matched the recovery state.");
        Console.ResetColor();
        Console.WriteLine(
            "Programmatic screen-capture policy and unrelated privacy.sexy settings were not changed.");
        Console.WriteLine(
            "Restart Vesktop/Discord/OBS or reconnect the screen share so the app reloads the policy.");
        return 0;
    }

    static void TryRestoreScreenshotBorderAfterPrivacySexy(
        bool hadPolicyBefore,
        string consentBefore)
    {
        if (hadPolicyBefore ||
            String.Equals(consentBefore, "Deny", StringComparison.OrdinalIgnoreCase))
        {
            if (HasAnyScreenshotBorderPolicyValue() ||
                String.Equals(
                    ReadScreenshotBorderConsentValue(),
                    "Deny",
                    StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine();
                Console.WriteLine(
                    "Screenshot-border policy/control existed before privacy.sexy; WGDot preserved it.");
            }
            return;
        }

        if (!IsKnownPrivacySexyScreenshotBorderPolicy() ||
            !String.Equals(
                ReadScreenshotBorderConsentValue(),
                "Deny",
                StringComparison.OrdinalIgnoreCase))
            return;

        Console.WriteLine();
        Console.WriteLine(
            "privacy.sexy newly disabled borderless screen capture; WGDot is restoring screenshot-border control.");
        Console.WriteLine(
            "Existing organization/custom policies are never overridden by this automatic compatibility repair.");

        try
        {
            int exitCode = RestorePrivacySexyScreenshotBorderControl();
            if (exitCode != 0)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine(
                    "Automatic screenshot-border recovery was skipped because the policy no longer matched the known privacy.sexy state.");
                Console.ResetColor();
            }
        }
        catch (Exception ex)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("Automatic screenshot-border recovery did not complete: " + ex.Message);
            Console.WriteLine(
                "Retry later with: wgdot restore-screenshot-border-control");
            Console.ResetColor();
        }
    }

    static bool HasPrivacySexyClipboardHistoryPolicy()
    {
        const string path = @"SOFTWARE\Policies\Microsoft\Windows\System";
        const string name = "AllowClipboardHistory";

        object current = null;
        using (RegistryKey key = Registry.LocalMachine.OpenSubKey(path, false))
        {
            if (key != null)
                current = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        }

        if (current == null) return false;

        try
        {
            return Convert.ToInt32(current, CultureInfo.InvariantCulture) == 0;
        }
        catch
        {
            return false;
        }
    }

    static bool HasDisabledPrivacySexyClipboardService()
    {
        const string servicesPath = @"SYSTEM\CurrentControlSet\Services";

        using (RegistryKey services = Registry.LocalMachine.OpenSubKey(servicesPath, false))
        {
            if (services == null) return false;

            foreach (string name in services.GetSubKeyNames())
            {
                if (!(String.Equals(name, "cbdhsvc", StringComparison.OrdinalIgnoreCase) ||
                      name.StartsWith("cbdhsvc_", StringComparison.OrdinalIgnoreCase)))
                    continue;

                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(
                    servicesPath + "\\" + name,
                    false))
                {
                    if (key == null) continue;

                    object raw = key.GetValue(
                        "Start",
                        null,
                        RegistryValueOptions.DoNotExpandEnvironmentNames);
                    try
                    {
                        if (raw != null &&
                            Convert.ToInt32(raw, CultureInfo.InvariantCulture) == 4)
                            return true;
                    }
                    catch
                    {
                    }
                }
            }
        }

        return false;
    }

    static bool HasKnownPrivacySexyClipboardHistoryFootprint()
    {
        return
            HasPrivacySexyClipboardHistoryPolicy() ||
            HasDisabledPrivacySexyClipboardService();
    }

    static bool WasPrivacySexyRunByWgdot()
    {
        var state = ReadJson(TweakStatePath);
        return state != null &&
            !String.IsNullOrWhiteSpace(GetString(state, "privacySexyLastClosedAt"));
    }

    static int RestoreDetectedPrivacySexyCompatibility()
    {
        bool restoreClipboard = HasKnownPrivacySexyClipboardHistoryFootprint();
        bool restoreScreenshotBorder = IsKnownPrivacySexyScreenshotBorderPolicy();

        if (!restoreClipboard && !restoreScreenshotBorder)
            return 0;

        if (!IsAdministrator())
        {
            Console.WriteLine();
            Console.WriteLine(
                "WGDot found privacy.sexy compatibility settings to repair and needs administrator approval once.");
            int exitCode = RunElevatedSelfWithExitCode("privacy-compat-repair-elevated");
            if (exitCode != 0)
                throw new Exception(
                    "Elevated privacy.sexy compatibility repair failed with exit code " +
                    exitCode.ToString(CultureInfo.InvariantCulture) + ".");
            return 0;
        }

        if (restoreClipboard)
            RestorePrivacySexyClipboardHistory();

        if (restoreScreenshotBorder)
            RestorePrivacySexyScreenshotBorderControl();

        return 0;
    }

    static void TryRestorePrivacySexyCompatibilityAfterManagedUpdate()
    {
        if (!WasPrivacySexyRunByWgdot())
            return;

        bool restoreClipboard = HasKnownPrivacySexyClipboardHistoryFootprint();
        bool restoreScreenshotBorder = IsKnownPrivacySexyScreenshotBorderPolicy();
        if (!restoreClipboard && !restoreScreenshotBorder)
            return;

        Console.WriteLine();
        Console.WriteLine(
            "WGDot update found known privacy.sexy compatibility changes; restoring Windows behavior automatically.");

        try
        {
            RestoreDetectedPrivacySexyCompatibility();
        }
        catch (Exception ex)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine(
                "Automatic privacy.sexy compatibility recovery did not complete: " + ex.Message);
            Console.WriteLine(
                "The action-only Clipboard History and screenshot-border recovery items remain available under Windows tweaks / integrations.");
            Console.ResetColor();
        }
    }

    static void TryRestoreClipboardHistoryAfterPrivacySexy(
        bool hadKnownFootprintBefore)
    {
        if (hadKnownFootprintBefore)
        {
            if (HasKnownPrivacySexyClipboardHistoryFootprint())
            {
                Console.WriteLine();
                Console.WriteLine(
                    "Clipboard History policy/service state existed before privacy.sexy; WGDot preserved it.");
            }
            return;
        }

        if (!HasKnownPrivacySexyClipboardHistoryFootprint())
            return;

        Console.WriteLine();
        Console.WriteLine(
            "privacy.sexy newly disabled Clipboard History; WGDot is restoring Clipboard History automatically.");

        try
        {
            RestorePrivacySexyClipboardHistory();
        }
        catch (Exception ex)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine(
                "Automatic Clipboard History recovery did not complete: " + ex.Message);
            Console.WriteLine(
                "Retry later from Windows tweaks / integrations: Restore Windows Clipboard History.");
            Console.ResetColor();
        }
    }

    static int RestorePrivacySexyClipboardHistory()
    {
        if (!IsAdministrator())
        {
            Console.WriteLine();
            Console.WriteLine("Restoring Windows Clipboard History needs administrator approval for the Windows policy/service changes.");
            int exitCode = RunElevatedSelfWithExitCode("restore-clipboard-history");
            if (exitCode != 0)
                throw new Exception(
                    "Elevated Clipboard History restore failed with exit code " +
                    exitCode.ToString(CultureInfo.InvariantCulture) + ".");
            return 0;
        }

        WriteTitle("Restore Windows Clipboard History");
        bool changed = false;

        changed |= EnableClipboardHistoryUserSetting();
        changed |= RemovePrivacySexyClipboardHistoryPolicy();
        changed |= RestorePrivacySexyClipboardServices();

        RefreshShellSettings();

        Console.WriteLine();
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine(changed
            ? "Windows Clipboard History settings were restored."
            : "Windows Clipboard History was not currently disabled by the known privacy.sexy settings.");
        Console.ResetColor();
        Console.WriteLine("Cross-device clipboard sync settings were not changed.");
        Console.WriteLine("If Win+V still shows no history in this session, restart Windows once so cbdhsvc is recreated with its restored startup mode.");
        return 0;
    }

    static bool EnableClipboardHistoryUserSetting()
    {
        const string path = @"Software\Microsoft\Clipboard";
        const string name = "EnableClipboardHistory";

        object current = null;
        using (RegistryKey key = Registry.CurrentUser.OpenSubKey(path, false))
        {
            if (key != null)
                current = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        }

        if (current != null)
        {
            try
            {
                if (Convert.ToInt32(current, CultureInfo.InvariantCulture) != 0)
                {
                    Console.WriteLine("Preserved HKCU Clipboard History setting because it is already enabled.");
                    return false;
                }
            }
            catch
            {
                Console.WriteLine("Preserved HKCU Clipboard History setting because it is not the expected privacy.sexy DWORD value.");
                return false;
            }
        }

        using (RegistryKey key = OpenRegistryKeyForValueWrite("HKCU", path))
        {
            if (key == null)
                throw new Exception("Could not open HKCU\\" + path + " for Clipboard History restore.");
            key.SetValue(name, 1, RegistryValueKind.DWord);
        }

        Console.WriteLine("Enabled current-user Clipboard History.");
        return true;
    }

    static bool RemovePrivacySexyClipboardHistoryPolicy()
    {
        const string path = @"SOFTWARE\Policies\Microsoft\Windows\System";
        const string name = "AllowClipboardHistory";

        object current = null;
        using (RegistryKey key = Registry.LocalMachine.OpenSubKey(path, false))
        {
            if (key != null)
                current = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        }

        if (current == null)
        {
            Console.WriteLine("Machine Clipboard History policy is already unset.");
            return false;
        }

        try
        {
            if (Convert.ToInt32(current, CultureInfo.InvariantCulture) != 0)
            {
                Console.WriteLine("Preserved machine Clipboard History policy because its value is not the privacy.sexy disabled value.");
                return false;
            }
        }
        catch
        {
            Console.WriteLine("Preserved machine Clipboard History policy because it is not the expected privacy.sexy DWORD value.");
            return false;
        }

        using (RegistryKey key = OpenRegistryKeyForValueWrite("HKLM", path))
        {
            if (key == null)
                throw new Exception("Could not open HKLM\\" + path + " for Clipboard History restore.");
            key.DeleteValue(name, false);
        }

        Console.WriteLine("Removed privacy.sexy's machine Clipboard History deny policy.");
        return true;
    }

    static bool RestorePrivacySexyClipboardServices()
    {
        const string servicesPath = @"SYSTEM\CurrentControlSet\Services";
        var names = new List<string>();

        using (RegistryKey services = Registry.LocalMachine.OpenSubKey(servicesPath, false))
        {
            if (services == null)
                throw new Exception("Could not inspect Windows services for cbdhsvc.");

            foreach (string name in services.GetSubKeyNames())
            {
                if (String.Equals(name, "cbdhsvc", StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("cbdhsvc_", StringComparison.OrdinalIgnoreCase))
                    names.Add(name);
            }
        }

        if (names.Count == 0)
        {
            Console.WriteLine("Clipboard User Service (cbdhsvc) registry entries were not found.");
            return false;
        }

        bool changed = false;
        foreach (string name in names.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
        {
            string path = servicesPath + "\\" + name;
            using (RegistryKey key = Registry.LocalMachine.OpenSubKey(
                path,
                RegistryKeyPermissionCheck.ReadWriteSubTree,
                RegistryRights.QueryValues | RegistryRights.SetValue))
            {
                if (key == null)
                    throw new Exception("Could not open service registry key: HKLM\\" + path);

                object raw = key.GetValue("Start", null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                int start;
                try
                {
                    start = raw == null ? -1 : Convert.ToInt32(raw, CultureInfo.InvariantCulture);
                }
                catch
                {
                    Console.WriteLine("Preserved " + name + " because its Start value is not a DWORD.");
                    continue;
                }

                if (start != 4)
                {
                    Console.WriteLine("Preserved " + name + " startup mode (not disabled).");
                    continue;
                }

                key.SetValue("Start", 2, RegistryValueKind.DWord);
                Console.WriteLine("Restored " + name + " startup mode from Disabled to Automatic.");
                changed = true;
            }
        }

        return changed;
    }

    static bool IsAdministrator()
    {
        try
        {
            WindowsIdentity identity = WindowsIdentity.GetCurrent();
            WindowsPrincipal principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    static int RunElevatedSelfWithExitCode(string arguments)
    {
        var psi = new ProcessStartInfo();
        psi.FileName = Process.GetCurrentProcess().MainModule.FileName;
        psi.Arguments = arguments;
        psi.UseShellExecute = true;
        psi.Verb = "runas";

        using (Process p = Process.Start(psi))
        {
            p.WaitForExit();
            return p.ExitCode;
        }
    }

    static void RunElevatedSelf(string arguments)
    {
        int exitCode = RunElevatedSelfWithExitCode(arguments);
        if (exitCode != 0)
            throw new Exception("Elevated WGDot operation failed with exit code " + exitCode.ToString(CultureInfo.InvariantCulture) + ".");
    }

    static RegistryKey GetRegistryRoot(string hive, bool writable)
    {
        if (String.Equals(hive, "HKCU", StringComparison.OrdinalIgnoreCase))
            return Registry.CurrentUser;
        if (String.Equals(hive, "HKLM", StringComparison.OrdinalIgnoreCase))
            return Registry.LocalMachine;
        throw new Exception("Unknown registry hive: " + hive);
    }

    static string RegistrySnapshotKey(string tweakId, string hive, string path, string name)
    {
        return tweakId + "|" + hive + "|" + path + "|" + name;
    }

    static RegistryKey OpenRegistryKeyForValueWrite(
        string hive,
        string path)
    {
        RegistryKey root = GetRegistryRoot(hive, true);

        RegistryKey existing = root.OpenSubKey(
            path,
            RegistryKeyPermissionCheck.ReadWriteSubTree,
            RegistryRights.QueryValues | RegistryRights.SetValue);
        if (existing != null)
            return existing;

        return root.CreateSubKey(path);
    }

    static void SetRegistryValueWithSnapshot(
        string tweakId,
        string hive,
        string path,
        string name,
        object value,
        RegistryValueKind kind)
    {
        try
        {
            CaptureRegistryOriginal(tweakId, hive, path, name);

            using (RegistryKey key = OpenRegistryKeyForValueWrite(hive, path))
            {
                if (key == null)
                    throw new Exception("Could not open registry key: " + hive + "\\" + path);
                key.SetValue(name, value, kind);
            }
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new UnauthorizedAccessException(
                "Registry access denied: " + hive + "\\" + path + "\\" + name,
                ex);
        }
        catch (SecurityException ex)
        {
            // Microsoft.Win32 can surface protected registry writes as either
            // UnauthorizedAccessException or SecurityException depending on
            // the key ACL / Windows build. Normalize both so callers can
            // handle access-denied compatibility paths consistently.
            throw new UnauthorizedAccessException(
                "Registry access denied: " + hive + "\\" + path + "\\" + name,
                ex);
        }
    }

    static Dictionary<string, object> GetRegistryOriginal(
        string tweakId,
        string hive,
        string path,
        string name)
    {
        var state = ReadJson(TweakStatePath);
        if (state == null) return null;

        string snapshotKey = RegistrySnapshotKey(tweakId, hive, path, name);
        foreach (object raw in GetList(state, "registryOriginals"))
        {
            var record = AsDictionary(raw);
            if (String.Equals(GetString(record, "key"), snapshotKey, StringComparison.Ordinal))
                return record;
        }
        return null;
    }

    static void CaptureRegistryOriginal(string tweakId, string hive, string path, string name)
    {
        var state = ReadJson(TweakStatePath) ?? new Dictionary<string, object>();
        var records = new List<object>(GetList(state, "registryOriginals"));
        string snapshotKey = RegistrySnapshotKey(tweakId, hive, path, name);

        foreach (object raw in records)
        {
            var record = AsDictionary(raw);
            if (String.Equals(GetString(record, "key"), snapshotKey, StringComparison.Ordinal))
                return;
        }

        bool keyExists = false;
        bool exists = false;
        object value = null;
        RegistryValueKind kind = RegistryValueKind.String;

        RegistryKey root = GetRegistryRoot(hive, false);
        using (RegistryKey key = root.OpenSubKey(path, false))
        {
            if (key != null)
            {
                keyExists = true;
                string[] names = key.GetValueNames();
                exists = names.Any(x => String.Equals(x, name, StringComparison.OrdinalIgnoreCase));
                if (exists)
                {
                    value = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    kind = key.GetValueKind(name);
                }
            }
        }

        string valueEncoding = "text";
        string serializedValue = "";
        if (value != null)
        {
            if ((kind == RegistryValueKind.Binary || kind == RegistryValueKind.None) && value is byte[])
            {
                valueEncoding = "base64-bytes";
                serializedValue = Convert.ToBase64String((byte[])value);
            }
            else if (kind == RegistryValueKind.MultiString && value is string[])
            {
                valueEncoding = "base64-multisz";
                serializedValue = Convert.ToBase64String(
                    Encoding.UTF8.GetBytes(String.Join("\0", (string[])value)));
            }
            else
            {
                serializedValue = Convert.ToString(value, CultureInfo.InvariantCulture);
            }
        }

        var next = new Dictionary<string, object>();
        next["key"] = snapshotKey;
        next["tweakId"] = tweakId;
        next["hive"] = hive;
        next["path"] = path;
        next["name"] = name;
        next["keyExists"] = keyExists;
        next["exists"] = exists;
        next["kind"] = kind.ToString();
        next["valueEncoding"] = valueEncoding;
        next["value"] = serializedValue;
        records.Add(next);

        state["registryOriginals"] = records.ToArray();
        WriteJson(TweakStatePath, state);
    }

    static void DiscardRegistryOriginalSnapshot(
        string tweakId,
        string hive,
        string path,
        string name)
    {
        var state = ReadJson(TweakStatePath);
        if (state == null) return;

        string snapshotKey = RegistrySnapshotKey(tweakId, hive, path, name);
        List<object> records = GetList(state, "registryOriginals")
            .Where(raw =>
            {
                var record = AsDictionary(raw);
                return !String.Equals(
                    GetString(record, "key"),
                    snapshotKey,
                    StringComparison.Ordinal);
            })
            .Cast<object>()
            .ToList();

        state["registryOriginals"] = records.ToArray();
        WriteJson(TweakStatePath, state);
    }

    static void RestoreRegistryOriginals(string tweakId)
    {
        var state = ReadJson(TweakStatePath);
        if (state == null) return;

        foreach (object raw in GetList(state, "registryOriginals"))
        {
            var record = AsDictionary(raw);
            if (!String.Equals(GetString(record, "tweakId"), tweakId, StringComparison.OrdinalIgnoreCase))
                continue;

            string hive = GetString(record, "hive");
            string path = GetString(record, "path");
            string name = GetString(record, "name");
            bool exists = GetBool(record, "exists");

            using (RegistryKey key = OpenRegistryKeyForValueWrite(hive, path))
            {
                if (key == null) continue;

                if (!exists)
                {
                    try { key.DeleteValue(name, false); } catch { }
                    continue;
                }

                RegistryValueKind kind;
                if (!Enum.TryParse(GetString(record, "kind"), out kind))
                    kind = RegistryValueKind.String;

                string text = GetString(record, "value");
                string valueEncoding = record.ContainsKey("valueEncoding")
                    ? GetString(record, "valueEncoding")
                    : "text";
                object value = text;

                if (kind == RegistryValueKind.DWord)
                {
                    int number;
                    if (Int32.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
                        value = number;
                }
                else if (kind == RegistryValueKind.QWord)
                {
                    long number;
                    if (Int64.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
                        value = number;
                }
                else if (kind == RegistryValueKind.Binary || kind == RegistryValueKind.None)
                {
                    if (!String.Equals(valueEncoding, "base64-bytes", StringComparison.Ordinal))
                    {
                        Console.WriteLine("Skipping unsupported legacy binary registry snapshot: " + path + "\\" + name);
                        continue;
                    }
                    value = Convert.FromBase64String(text);
                }
                else if (kind == RegistryValueKind.MultiString)
                {
                    if (!String.Equals(valueEncoding, "base64-multisz", StringComparison.Ordinal))
                    {
                        Console.WriteLine("Skipping unsupported legacy multi-string registry snapshot: " + path + "\\" + name);
                        continue;
                    }

                    string decoded = Encoding.UTF8.GetString(Convert.FromBase64String(text));
                    value = decoded.Length == 0
                        ? new string[0]
                        : decoded.Split(new[] { '\0' }, StringSplitOptions.None);
                }

                key.SetValue(name, value, kind);
            }
        }

        var cleanupPaths = new List<string[]>();
        foreach (object raw in GetList(state, "registryOriginals"))
        {
            var record = AsDictionary(raw);
            if (!String.Equals(GetString(record, "tweakId"), tweakId, StringComparison.OrdinalIgnoreCase) ||
                !record.ContainsKey("keyExists") ||
                GetBool(record, "keyExists"))
                continue;

            string hive = GetString(record, "hive");
            string path = GetString(record, "path");
            if (!cleanupPaths.Any(x =>
                String.Equals(x[0], hive, StringComparison.OrdinalIgnoreCase) &&
                String.Equals(x[1], path, StringComparison.OrdinalIgnoreCase)))
            {
                cleanupPaths.Add(new[] { hive, path });
            }
        }

        foreach (string[] item in cleanupPaths.OrderByDescending(x => x[1].Length))
            DeleteRegistryKeyIfEmpty(item[0], item[1]);
    }

    static bool RegistryKeyWasAbsentInSnapshot(
        string tweakId,
        string hive,
        string path,
        string name)
    {
        var original = GetRegistryOriginal(tweakId, hive, path, name);
        return original != null &&
            original.ContainsKey("keyExists") &&
            !GetBool(original, "keyExists");
    }

    static void DeleteRegistryKeyIfEmpty(string hive, string path)
    {
        int separator = path.LastIndexOf('\\');
        if (separator <= 0 || separator >= path.Length - 1)
            return;

        RegistryKey root = GetRegistryRoot(hive, true);
        using (RegistryKey key = root.OpenSubKey(path, false))
        {
            if (key == null) return;
            if (key.GetValueNames().Length != 0 || key.GetSubKeyNames().Length != 0)
                return;
        }

        string parentPath = path.Substring(0, separator);
        string leaf = path.Substring(separator + 1);
        using (RegistryKey parent = root.OpenSubKey(parentPath, true))
        {
            if (parent == null) return;
            try { parent.DeleteSubKey(leaf, false); } catch { }
        }
    }

    static void DeleteRegistryKeyIfOriginallyAbsentAndEmpty(
        string tweakId,
        string hive,
        string path,
        string name)
    {
        if (RegistryKeyWasAbsentInSnapshot(tweakId, hive, path, name))
            DeleteRegistryKeyIfEmpty(hive, path);
    }

    static void CaptureExternalSettingOriginal(string key, bool exists, string value)
    {
        var state = ReadJson(TweakStatePath) ?? new Dictionary<string, object>();
        var records = new List<object>(GetList(state, "externalOriginals"));

        foreach (object raw in records)
        {
            var record = AsDictionary(raw);
            if (String.Equals(GetString(record, "key"), key, StringComparison.OrdinalIgnoreCase))
                return;
        }

        var next = new Dictionary<string, object>();
        next["key"] = key;
        next["exists"] = exists;
        next["value"] = value ?? "";
        records.Add(next);
        state["externalOriginals"] = records.ToArray();
        WriteJson(TweakStatePath, state);
    }

    static Dictionary<string, object> GetExternalSettingOriginal(string key)
    {
        var state = ReadJson(TweakStatePath);
        if (state == null) return null;

        foreach (object raw in GetList(state, "externalOriginals"))
        {
            var record = AsDictionary(raw);
            if (String.Equals(GetString(record, "key"), key, StringComparison.OrdinalIgnoreCase))
                return record;
        }
        return null;
    }

    static bool ProcessIsRunning(string processName)
    {
        Process[] processes = Process.GetProcessesByName(processName);
        try
        {
            return processes.Length > 0;
        }
        finally
        {
            foreach (Process process in processes)
                process.Dispose();
        }
    }

    static bool ManagedPlanWritesYazi(List<PlanItem> plan)
    {
        if (plan == null) return false;

        return plan.Any(item =>
            item != null &&
            !String.IsNullOrWhiteSpace(item.FileId) &&
            item.FileId.StartsWith("yazi-", StringComparison.OrdinalIgnoreCase) &&
            (String.Equals(item.Action, "APPLY", StringComparison.OrdinalIgnoreCase) ||
             String.Equals(item.Action, "REPLACE", StringComparison.OrdinalIgnoreCase) ||
             String.Equals(item.Action, "MERGE", StringComparison.OrdinalIgnoreCase)));
    }

    static void SeedUserYaziCustomLua(SourceContext source, InstallationSelection selection)
    {
        // custom.lua is a GitHub starter, NOT a WGDot manifest-managed file.
        if (source == null || selection == null || selection.Components == null ||
            !selection.Components.Any(x => String.Equals(x, "yazi", StringComparison.OrdinalIgnoreCase)))
            return;

        string template = Path.Combine(source.SourceRoot, "UserProfile", "AppData",
            "Roaming", "yazi", "config", "custom.lua");
        if (!File.Exists(template))
            return; // Older stable revisions have no template.

        string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (String.IsNullOrWhiteSpace(roaming))
            return;

        string directory = Path.Combine(roaming, "yazi", "config");
        string destination = Path.Combine(directory, "custom.lua");
        if (File.Exists(destination) || Directory.Exists(destination))
            return;

        try
        {
            if ((File.GetAttributes(template) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Refusing a linked Yazi template.");
            Directory.CreateDirectory(directory);
            // overwrite:false is essential even on reset, repeated updates
            // and races with user-created files.
            File.Copy(template, destination, false);
            Console.WriteLine("Created user-owned Yazi custom.lua: " + destination);
        }
        catch (IOException ex)
        {
            // An existing file, directory, or link is always user-owned.
            if (File.Exists(destination) || Directory.Exists(destination))
                return;
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("Could not create optional Yazi custom.lua starter: " + ex.Message);
            Console.ResetColor();
        }
        catch (UnauthorizedAccessException ex)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("Could not create optional Yazi custom.lua starter: " + ex.Message);
            Console.ResetColor();
        }
    }

    static void WriteYaziRestartNoticeAfterManagedApply(List<PlanItem> plan)
    {
        if (!ManagedPlanWritesYazi(plan))
            return;

        Console.WriteLine();
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine("Yazi configuration was updated. Restart any open Yazi sessions to load the new configuration.");
        Console.ResetColor();
    }

    static bool WaitForProcessState(string processName, bool running, int timeoutMs)
    {
        int waited = 0;
        while (waited < timeoutMs)
        {
            if (ProcessIsRunning(processName) == running)
                return true;
            System.Threading.Thread.Sleep(100);
            waited += 100;
        }
        return ProcessIsRunning(processName) == running;
    }

    static void StartDetachedProcess(string fileName, string arguments)
    {
        var psi = new ProcessStartInfo();
        psi.FileName = fileName;
        psi.Arguments = arguments ?? "";
        psi.UseShellExecute = false;
        psi.CreateNoWindow = true;
        Process.Start(psi);
    }

    static string FindYasbExe()
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return FindExecutableWithCandidates(
            "yasb.exe",
            new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "YASB", "yasb.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "YASB", "yasb.exe"),
                Path.Combine(local, "Programs", "YASB", "yasb.exe"),
                Path.Combine(local, "yasb", "yasb.exe")
            });
    }

    static bool ManagedPlanNeedsDesktopRestart(List<PlanItem> plan)
    {
        if (plan == null) return false;

        return plan.Any(item =>
            item != null &&
            (String.Equals(item.Action, "APPLY", StringComparison.OrdinalIgnoreCase) ||
             String.Equals(item.Action, "REPLACE", StringComparison.OrdinalIgnoreCase) ||
             String.Equals(item.Action, "MERGE", StringComparison.OrdinalIgnoreCase)) &&
            !String.Equals(item.FileId, "yasb-theme", StringComparison.OrdinalIgnoreCase) &&
            !String.Equals(item.FileId, "terminal-settings", StringComparison.OrdinalIgnoreCase));
    }

    static void RestartDesktopSessionAfterManagedApply(List<PlanItem> plan)
    {
        if (!ManagedPlanNeedsDesktopRestart(plan))
            return;

        bool glazeWasRunning = ProcessIsRunning("glazewm");
        bool yasbWasRunning = ProcessIsRunning("yasb");
        if (!glazeWasRunning && !yasbWasRunning)
            return;

        Console.WriteLine();
        Console.WriteLine("Restarting managed desktop session...");

        try
        {
            if (glazeWasRunning)
            {
                string glazeExe = RequireGlazeWmExe();
                ProcResult exit = Run(glazeExe, "command wm-exit", null);
                if (exit.ExitCode != 0)
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine("GlazeWM graceful exit failed; forcing the old process closed before restart.");
                    Console.ResetColor();
                    StopProcessesByName("glazewm");
                }

                if (!WaitForProcessState("glazewm", false, 5000))
                    StopProcessesByName("glazewm");
                if (ProcessIsRunning("yasb"))
                    StopProcessesByName("yasb");

                string config = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    ".glzr",
                    "glazewm",
                    "config.yaml");
                StartDetachedProcess(glazeExe, "start --config=" + Q(config));

                if (!WaitForProcessState("glazewm", true, 5000))
                    throw new Exception("GlazeWM did not start again after the managed update.");

                if (!WaitForProcessState("yasb", true, 5000))
                {
                    string yasbExe = FindYasbExe();
                    if (!String.IsNullOrWhiteSpace(yasbExe))
                    {
                        StartDetachedProcess(yasbExe, "");
                        WaitForProcessState("yasb", true, 5000);
                    }
                }

                WriteTrackedGlazeBindingMode("");
                Console.WriteLine(
                    ProcessIsRunning("yasb")
                        ? "Restarted GlazeWM and YASB."
                        : "Restarted GlazeWM; YASB did not report a running process.");
                return;
            }

            if (yasbWasRunning)
            {
                string yasbExe = FindYasbExe();
                StopProcessesByName("yasb");
                if (String.IsNullOrWhiteSpace(yasbExe))
                    throw new Exception("YASB was running, but yasb.exe could not be resolved for restart.");

                StartDetachedProcess(yasbExe, "");
                if (!WaitForProcessState("yasb", true, 5000))
                    throw new Exception("YASB did not start again after the managed update.");
                Console.WriteLine("Restarted YASB; GlazeWM was not running.");
            }
        }
        catch (Exception ex)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("Managed files were applied, but automatic desktop restart failed: " + ex.Message);
            Console.ResetColor();
        }
    }

    static bool StopProcessesByName(string processName)
    {
        bool found = false;
        foreach (Process process in Process.GetProcessesByName(processName))
        {
            found = true;
            try
            {
                process.Kill();
                process.WaitForExit(5000);
            }
            catch
            {
            }
            finally
            {
                process.Dispose();
            }
        }
        return found;
    }

    static YasbTheme FindYasbTheme(string id)
    {
        string normalized = (id ?? "").Trim().Replace("_", "-");
        return YasbThemes.FirstOrDefault(
            x => String.Equals(x.Id, normalized, StringComparison.OrdinalIgnoreCase) ||
                 String.Equals(x.Label, id, StringComparison.OrdinalIgnoreCase));
    }

    static string CurrentYasbThemeId()
    {
        var state = ReadJson(ThemeStatePath);
        string id = state == null ? "" : GetString(state, "id");
        return FindYasbTheme(id) != null ? FindYasbTheme(id).Id : "carbon-night";
    }

    static string YasbThemeCssPath()
    {
        string profileRoot;
        if (!String.IsNullOrWhiteSpace(TestRootOverride))
            profileRoot = Path.Combine(TestRootOverride, "user-profile");
        else
            profileRoot = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        return Path.Combine(profileRoot, ".config", "yasb", "theme.css");
    }

    static string MicroConfigRoot()
    {
        if (!String.IsNullOrWhiteSpace(TestRootOverride))
            return Path.Combine(TestRootOverride, "user-profile", ".config", "micro");

        string microConfigHome = Environment.GetEnvironmentVariable("MICRO_CONFIG_HOME");
        if (!String.IsNullOrWhiteSpace(microConfigHome))
            return Environment.ExpandEnvironmentVariables(microConfigHome);

        string xdgConfigHome = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
        if (!String.IsNullOrWhiteSpace(xdgConfigHome))
            return Path.Combine(Environment.ExpandEnvironmentVariables(xdgConfigHome), "micro");

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".config",
            "micro");
    }

    static string MicroSettingsPath()
    {
        return Path.Combine(MicroConfigRoot(), "settings.json");
    }

    static bool ApplyMicroTheme(YasbTheme theme)
    {
        if (theme == null || String.IsNullOrWhiteSpace(theme.MicroColorScheme))
            return false;

        string root = MicroConfigRoot();
        string settingsPath = MicroSettingsPath();
        string colorschemePath = Path.Combine(
            root,
            "colorschemes",
            theme.MicroColorScheme + ".micro");

        Directory.CreateDirectory(root);
        Dictionary<string, object> settings = ReadJson(settingsPath);
        if (settings == null)
            settings = new Dictionary<string, object>();
        settings["colorscheme"] = theme.MicroColorScheme;
        WriteJson(settingsPath, settings);

        return File.Exists(colorschemePath);
    }

    static int ThemeManagerFromArgs(string[] args)
    {
        if (args == null || args.Length == 0)
            return ThemeManager();

        if (args.Length != 1)
        {
            Console.Error.WriteLine("Usage: wgdot theme [theme-id]");
            return 2;
        }

        return ApplyYasbTheme(args[0]);
    }

    static int ThemeManager()
    {
        while (true)
        {
            string current = CurrentYasbThemeId();
            var items = new List<string>();
            foreach (YasbTheme theme in YasbThemes)
            {
                bool active = String.Equals(theme.Id, current, StringComparison.OrdinalIgnoreCase);
                items.Add((active ? "* " : "  ") + theme.Label);
            }
            items.Add("Back");

            int currentIndex = YasbThemes.FindIndex(
                x => String.Equals(x.Id, current, StringComparison.OrdinalIgnoreCase));
            if (currentIndex < 0) currentIndex = 0;

            int choice = ReadSingleChoice(
                "Themes - YASB + Windows Terminal + Micro; GlazeWM is not reloaded",
                items,
                currentIndex);

            if (choice < 0 || choice >= YasbThemes.Count)
                return 0;

            ApplyYasbTheme(YasbThemes[choice].Id);
        }
    }

    static int ApplyYasbTheme(string id)
    {
        YasbTheme theme = FindYasbTheme(id);
        if (theme == null)
        {
            Console.Error.WriteLine("Unknown YASB theme: " + (id ?? ""));
            Console.Error.WriteLine(
                "Available: " + String.Join(", ", YasbThemes.Select(x => x.Id).ToArray()));
            return 2;
        }

        string cssPath = YasbThemeCssPath();
        WriteTextAtomic(cssPath, BuildYasbThemeCss(theme));

        // YASB v2.0.7 watches imported stylesheets through on_modified.
        // Atomic replacement can surface as a move/create event instead, so
        // finish with a harmless in-place whitespace write to guarantee the
        // live stylesheet watcher sees a modification event.
        File.AppendAllText(cssPath, Environment.NewLine, new UTF8Encoding(false));

        bool terminalSynced = ApplyWindowsTerminalTheme(theme);
        bool microSynced = ApplyMicroTheme(theme);

        var state = new Dictionary<string, object>();
        state["id"] = theme.Id;
        state["label"] = theme.Label;
        state["appliedAt"] = DateTime.UtcNow.ToString("o");
        state["cssPath"] = cssPath;
        state["terminalSynced"] = terminalSynced;
        state["terminalSettingsPath"] = WindowsTerminalSettingsPath();
        state["microColorScheme"] = theme.MicroColorScheme;
        state["microSynced"] = microSynced;
        state["microSettingsPath"] = MicroSettingsPath();
        state["glazewmReloaded"] = false;
        WriteJson(ThemeStatePath, state);

        Console.WriteLine("YASB theme applied: " + theme.Label);
        Console.WriteLine(terminalSynced
            ? "Windows Terminal theme applied: " + theme.Label
            : "Windows Terminal settings were not found; terminal theme sync was skipped.");
        Console.WriteLine(microSynced
            ? "Micro theme applied: " + theme.MicroColorScheme
            : "Micro colorscheme file was not found; settings were updated but theme installation is incomplete.");
        Console.WriteLine("GlazeWM was not reloaded; window tiling/layout state is untouched.");
        return 0;
    }




    static System.Windows.Forms.Screen CurrentInteractionScreen()
    {
        IntPtr foreground = GetForegroundWindow();
        if (foreground != IntPtr.Zero)
            return System.Windows.Forms.Screen.FromHandle(foreground);

        POINT cursor;
        if (GetCursorPos(out cursor))
            return System.Windows.Forms.Screen.FromPoint(
                new System.Drawing.Point(cursor.X, cursor.Y));

        return System.Windows.Forms.Screen.PrimaryScreen;
    }

    static void CenterWindowOnScreen(
        IntPtr window,
        System.Windows.Forms.Screen screen)
    {
        if (window == IntPtr.Zero || screen == null)
            return;

        RECT rect;
        if (!GetWindowRect(window, out rect))
            return;

        int width = Math.Max(1, rect.Right - rect.Left);
        int height = Math.Max(1, rect.Bottom - rect.Top);
        System.Drawing.Rectangle work = screen.WorkingArea;
        int x = work.Left + Math.Max(0, (work.Width - width) / 2);
        int y = work.Top + Math.Max(0, (work.Height - height) / 2);

        SetWindowPos(
            window,
            IntPtr.Zero,
            x,
            y,
            0,
            0,
            SwpNoSize | SwpNoZOrder | SwpShowWindow);
    }

    static int LaunchThemeWindow(System.Windows.Forms.Screen targetScreen)
    {
        var psi = new ProcessStartInfo();
        psi.FileName = "wt.exe";
        psi.Arguments =
            "-w new new-tab --title \"Win Glaze Themes\" " +
            "--suppressApplicationTitle wgdot.exe theme";
        psi.UseShellExecute = true;
        Process.Start(psi);

        if (targetScreen != null)
        {
            for (int i = 0; i < 80; i++)
            {
                IntPtr window = FindTopLevelWindowByExactTitle("Win Glaze Themes");
                if (window != IntPtr.Zero)
                {
                    CenterWindowOnScreen(window, targetScreen);
                    SetForegroundWindow(window);
                    break;
                }

                System.Threading.Thread.Sleep(25);
            }
        }

        return 0;
    }

    static int ThemeWindowToggle()
    {
        System.Windows.Forms.Screen targetScreen = CurrentInteractionScreen();
        IntPtr existing = FindTopLevelWindowByExactTitle("Win Glaze Themes");
        if (existing == IntPtr.Zero)
            return LaunchThemeWindow(targetScreen);

        System.Windows.Forms.Screen existingScreen =
            System.Windows.Forms.Screen.FromHandle(existing);

        bool sameVisibleContext =
            targetScreen != null &&
            existingScreen != null &&
            String.Equals(
                targetScreen.DeviceName,
                existingScreen.DeviceName,
                StringComparison.OrdinalIgnoreCase) &&
            IsWindowVisible(existing) &&
            !IsDwmCloaked(existing);

        PostMessage(existing, WmClose, IntPtr.Zero, IntPtr.Zero);

        if (sameVisibleContext)
            return 0;

        for (int i = 0; i < 20 && IsWindow(existing); i++)
            System.Threading.Thread.Sleep(25);

        return LaunchThemeWindow(targetScreen);
    }

    static int LaunchBtopWindow()
    {
        string btopExe = FindBtopExe();
        if (String.IsNullOrWhiteSpace(btopExe))
            throw new Exception(
                "btop is selected but its installed executable could not be resolved.");

        var psi = new ProcessStartInfo();
        psi.FileName = "wt.exe";
        psi.Arguments =
            "-w new new-tab --title \"btop\" --suppressApplicationTitle " +
            Q(btopExe);
        psi.UseShellExecute = true;
        Process.Start(psi);
        return 0;
    }

    static int BtopToggle()
    {
        IntPtr existing = FindTopLevelWindowByExactTitle("btop");
        if (existing != IntPtr.Zero)
        {
            PostMessage(existing, WmClose, IntPtr.Zero, IntPtr.Zero);
            return 0;
        }

        return LaunchBtopWindow();
    }

    static void SendNativeClipboardHistoryChord()
    {
        keybd_event(VkLwin, 0, 0, UIntPtr.Zero);
        keybd_event(VkV, 0, 0, UIntPtr.Zero);
        keybd_event(VkV, 0, KeyeventfKeyup, UIntPtr.Zero);
        keybd_event(VkLwin, 0, KeyeventfKeyup, UIntPtr.Zero);
    }

    static int ClipboardHistoryOpen()
    {
        // Keyboard Clipboard History stays native on Super+V. This helper exists
        // only for the YASB mouse button, where no user key chord is being held.
        SendNativeClipboardHistoryChord();
        return 0;
    }

    static bool EarTrumpetProcessRunning()
    {
        Process[] processes = Process.GetProcessesByName("EarTrumpet");
        try
        {
            return processes.Length > 0;
        }
        finally
        {
            foreach (Process process in processes)
                process.Dispose();
        }
    }

    static bool StartEarTrumpetFromStartMenu()
    {
        LauncherApp app = GetLauncherApps()
            .FirstOrDefault(x => String.Equals(
                x.Name,
                "EarTrumpet",
                StringComparison.OrdinalIgnoreCase));
        if (app == null || String.IsNullOrWhiteSpace(app.Path))
            return false;

        var psi = new ProcessStartInfo();
        psi.FileName = app.Path;
        psi.UseShellExecute = true;
        psi.ErrorDialog = false;
        Process.Start(psi);

        for (int i = 0; i < 60; i++)
        {
            if (EarTrumpetProcessRunning())
            {
                // Give EarTrumpet time to finish startup and register its
                // application-owned mixer hotkey before we invoke it.
                System.Threading.Thread.Sleep(500);
                return true;
            }

            System.Threading.Thread.Sleep(50);
        }

        return false;
    }

    static void SendEarTrumpetMixerChord()
    {
        keybd_event(VkLmenu, 0, 0, UIntPtr.Zero);
        keybd_event(VkV, 0, 0, UIntPtr.Zero);
        keybd_event(VkV, 0, KeyeventfKeyup, UIntPtr.Zero);
        keybd_event(VkLmenu, 0, KeyeventfKeyup, UIntPtr.Zero);
    }

    static int EarTrumpetStartup()
    {
        if (EarTrumpetProcessRunning())
            return 0;

        if (!StartEarTrumpetFromStartMenu())
            throw new Exception(
                "EarTrumpet startup was enabled, but its Start Menu shortcut could not be started.");

        return 0;
    }

    static int EarTrumpetMixerToggle()
    {
        if (!EarTrumpetProcessRunning() && !StartEarTrumpetFromStartMenu())
            throw new Exception(
                "EarTrumpet is not running and its Start Menu shortcut could not be started.");

        // EarTrumpet owns Alt+V. Its registered mixer hotkey executes
        // WindowHolder.OpenOrClose(), which gives the requested toggle behavior.
        SendEarTrumpetMixerChord();
        return 0;
    }

    static int LauncherFromArgs(string[] args)
    {
        string source = args != null && args.Length > 0
            ? (args[0] ?? "").Trim().ToLowerInvariant()
            : "hotkey";

        if (!(String.Equals(source, "bar", StringComparison.OrdinalIgnoreCase) ||
              String.Equals(source, "hotkey", StringComparison.OrdinalIgnoreCase) ||
              String.Equals(source, "super-d", StringComparison.OrdinalIgnoreCase)))
            throw new Exception("Usage: wgdot launcher [bar|hotkey|super-d]");

        return Launcher(source);
    }

    static bool YasbAutoHideEnabled()
    {
        try
        {
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string path = Path.Combine(profile, ".config", "yasb", "config.yaml");
            if (!File.Exists(path)) return false;
            string text = File.ReadAllText(path);
            return Regex.IsMatch(
                text,
                @"(?m)^\s*auto_hide:\s*true\s*$",
                RegexOptions.IgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    static bool ForegroundWindowFillsScreen(IntPtr window, System.Windows.Forms.Screen screen)
    {
        if (window == IntPtr.Zero || screen == null)
            return false;

        try
        {
            System.Windows.Forms.Screen windowScreen = System.Windows.Forms.Screen.FromHandle(window);
            if (!String.Equals(windowScreen.DeviceName, screen.DeviceName, StringComparison.OrdinalIgnoreCase))
                return false;

            RECT rect;
            if (!GetWindowRect(window, out rect))
                return false;

            System.Drawing.Rectangle bounds = screen.Bounds;
            const int tolerance = 3;
            return
                rect.Left <= bounds.Left + tolerance &&
                rect.Top <= bounds.Top + tolerance &&
                rect.Right >= bounds.Right - tolerance &&
                rect.Bottom >= bounds.Bottom - tolerance;
        }
        catch
        {
            return false;
        }
    }

    static System.Drawing.Point ClampLauncherLocation(
        System.Windows.Forms.Screen screen,
        int x,
        int y,
        int width,
        int height)
    {
        System.Drawing.Rectangle bounds = screen.Bounds;
        int minX = bounds.Left + 8;
        int maxX = Math.Max(minX, bounds.Right - width - 8);
        int minY = bounds.Top + 8;
        int maxY = Math.Max(minY, bounds.Bottom - height - 8);

        return new System.Drawing.Point(
            Math.Max(minX, Math.Min(maxX, x)),
            Math.Max(minY, Math.Min(maxY, y)));
    }

    static System.Drawing.Point LauncherLocation(
        string source,
        System.Windows.Forms.Screen screen,
        IntPtr foreground,
        int width,
        int height)
    {
        const int launcherBarGap = 1;
        int belowBarY = screen.Bounds.Top + 28 + launcherBarGap;

        if (String.Equals(source, "bar", StringComparison.OrdinalIgnoreCase))
        {
            int maxY = Math.Max(
                screen.Bounds.Top,
                screen.Bounds.Bottom - height - 8);
            return new System.Drawing.Point(
                screen.Bounds.Left,
                Math.Max(
                    screen.Bounds.Top,
                    Math.Min(maxY, belowBarY)));
        }

        bool centerScreen =
            YasbAutoHideEnabled() ||
            ForegroundWindowFillsScreen(foreground, screen);

        if (centerScreen)
        {
            return ClampLauncherLocation(
                screen,
                screen.Bounds.Left + ((screen.Bounds.Width - width) / 2),
                screen.Bounds.Top + ((screen.Bounds.Height - height) / 2),
                width,
                height);
        }

        return ClampLauncherLocation(
            screen,
            screen.Bounds.Left + ((screen.Bounds.Width - width) / 2),
            belowBarY,
            width,
            height);
    }

    static string ResolveLauncherShortcutIconPath(string path)
    {
        if (String.IsNullOrWhiteSpace(path))
            return path;

        string extension = Path.GetExtension(path);
        if (String.Equals(extension, ".url", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                foreach (string rawLine in File.ReadAllLines(path))
                {
                    string line = rawLine.Trim();
                    if (!line.StartsWith("IconFile=", StringComparison.OrdinalIgnoreCase))
                        continue;

                    string iconFile = Environment.ExpandEnvironmentVariables(
                        line.Substring("IconFile=".Length).Trim().Trim('"'));
                    if (File.Exists(iconFile))
                        return iconFile;
                }
            }
            catch
            {
            }

            return path;
        }

        if (!String.Equals(extension, ".lnk", StringComparison.OrdinalIgnoreCase))
            return path;

        object shell = null;
        object shortcut = null;
        try
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null)
                return path;

            shell = Activator.CreateInstance(shellType);
            shortcut = shellType.InvokeMember(
                "CreateShortcut",
                System.Reflection.BindingFlags.InvokeMethod,
                null,
                shell,
                new object[] { path });
            if (shortcut == null)
                return path;

            Type shortcutType = shortcut.GetType();
            string targetPath = Convert.ToString(shortcutType.InvokeMember(
                "TargetPath",
                System.Reflection.BindingFlags.GetProperty,
                null,
                shortcut,
                null));
            if (!String.IsNullOrWhiteSpace(targetPath))
            {
                targetPath = Environment.ExpandEnvironmentVariables(
                    targetPath.Trim().Trim('"'));
                if (File.Exists(targetPath) &&
                    !String.Equals(
                        Path.GetFileName(targetPath),
                        "explorer.exe",
                        StringComparison.OrdinalIgnoreCase))
                    return targetPath;
            }

            string iconLocation = Convert.ToString(shortcutType.InvokeMember(
                "IconLocation",
                System.Reflection.BindingFlags.GetProperty,
                null,
                shortcut,
                null));
            if (!String.IsNullOrWhiteSpace(iconLocation))
            {
                int comma = iconLocation.LastIndexOf(',');
                string iconPath = comma > 1
                    ? iconLocation.Substring(0, comma)
                    : iconLocation;
                iconPath = Environment.ExpandEnvironmentVariables(
                    iconPath.Trim().Trim('"'));
                if (File.Exists(iconPath))
                    return iconPath;
            }
        }
        catch
        {
        }
        finally
        {
            if (shortcut != null && Marshal.IsComObject(shortcut))
            {
                try { Marshal.FinalReleaseComObject(shortcut); } catch { }
            }
            if (shell != null && Marshal.IsComObject(shell))
            {
                try { Marshal.FinalReleaseComObject(shell); } catch { }
            }
        }

        return path;
    }

    static void AddLauncherAppsFromFolder(
        string root,
        Dictionary<string, LauncherApp> byName)
    {
        if (String.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
            return;

        string[] files;
        try
        {
            files = Directory.GetFiles(root, "*.*", SearchOption.AllDirectories);
        }
        catch
        {
            return;
        }

        foreach (string path in files)
        {
            string ext = Path.GetExtension(path);
            if (!(String.Equals(ext, ".lnk", StringComparison.OrdinalIgnoreCase) ||
                  String.Equals(ext, ".url", StringComparison.OrdinalIgnoreCase) ||
                  String.Equals(ext, ".appref-ms", StringComparison.OrdinalIgnoreCase)))
                continue;

            if (path.IndexOf(
                    Path.DirectorySeparatorChar + "Startup" + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase) >= 0)
                continue;

            string name = Path.GetFileNameWithoutExtension(path);
            if (String.IsNullOrWhiteSpace(name))
                continue;

            LauncherApp existing;
            if (byName.TryGetValue(name, out existing))
                continue;

            byName[name] = new LauncherApp
            {
                Name = name.Trim(),
                Path = path,
                // Resolve shortcut target/icon metadata only for visible results.
                IconPath = path
            };
        }
    }

    static bool IsLauncherPackagedPath(string path)
    {
        if (String.IsNullOrWhiteSpace(path) ||
            !path.StartsWith(LauncherAppsFolderPrefix, StringComparison.OrdinalIgnoreCase))
            return false;

        string appId = path.Substring(LauncherAppsFolderPrefix.Length);
        return Regex.IsMatch(appId, @"\A[A-Za-z0-9._~-]+![A-Za-z0-9._-]+\z");
    }

    static void ReleaseLauncherComObject(object value)
    {
        if (value != null && Marshal.IsComObject(value))
        {
            try { Marshal.FinalReleaseComObject(value); } catch { }
        }
    }

    static void AddLauncherAppsFromShell(
        Dictionary<string, LauncherApp> byName)
    {
        // The AppsFolder shell namespace includes MSIX/Store apps without .lnk
        // shortcuts. This runs on an STA thread, never on the launcher UI thread.
        object shell = null;
        object folder = null;
        object items = null;
        try
        {
            Type shellType = Type.GetTypeFromProgID("Shell.Application");
            if (shellType == null)
                return;

            shell = Activator.CreateInstance(shellType);
            folder = shellType.InvokeMember(
                "NameSpace",
                System.Reflection.BindingFlags.InvokeMethod,
                null, shell,
                new object[] { "shell:::{4234d49b-0245-4df3-b780-3893943456e1}" });
            if (folder == null)
                return;

            items = folder.GetType().InvokeMember(
                "Items", System.Reflection.BindingFlags.InvokeMethod,
                null, folder, null);
            if (items == null)
                return;

            Type itemsType = items.GetType();
            int count = Convert.ToInt32(itemsType.InvokeMember(
                "Count", System.Reflection.BindingFlags.GetProperty,
                null, items, null));

            for (int i = 0; i < count; i++)
            {
                object item = null;
                try
                {
                    item = itemsType.InvokeMember(
                        "Item", System.Reflection.BindingFlags.InvokeMethod,
                        null, items, new object[] { i });
                    if (item == null)
                        continue;

                    Type itemType = item.GetType();
                    string name = Convert.ToString(itemType.InvokeMember(
                        "Name", System.Reflection.BindingFlags.GetProperty,
                        null, item, null));
                    string appId = Convert.ToString(itemType.InvokeMember(
                        "Path", System.Reflection.BindingFlags.GetProperty,
                        null, item, null));
                    if (String.IsNullOrWhiteSpace(name) ||
                        String.IsNullOrWhiteSpace(appId))
                        continue;

                    string shellPath = LauncherAppsFolderPrefix + appId.Trim();
                    if (!IsLauncherPackagedPath(shellPath))
                        continue;

                    name = name.Trim();
                    if (!byName.ContainsKey(name))
                    {
                        byName[name] = new LauncherApp
                        {
                            Name = name,
                            Path = shellPath,
                            IconPath = shellPath
                        };
                    }
                }
                catch
                {
                    // An inaccessible/stale shell entry must not hide other apps.
                }
                finally
                {
                    ReleaseLauncherComObject(item);
                }
            }
        }
        catch
        {
            // Classic shortcuts remain available when AppsFolder is unavailable.
        }
        finally
        {
            ReleaseLauncherComObject(items);
            ReleaseLauncherComObject(folder);
            ReleaseLauncherComObject(shell);
        }
    }

    static List<LauncherApp> ReadLauncherFastCache(
        string path, out bool refreshRequired)
    {
        refreshRequired = true;
        try
        {
            if (!File.Exists(path))
                return null;

            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.SequentialScan))
            using (var reader = new BinaryReader(stream, Encoding.UTF8))
            {
                // Do not trust potentially truncated or corrupted local caches.
                if (stream.Length < 12 || stream.Length > 16 * 1024 * 1024 ||
                    reader.ReadInt32() != LauncherFastCacheMagic ||
                    reader.ReadInt32() != LauncherFastCacheVersion)
                    return null;

                int count = reader.ReadInt32();
                if (count < 1 || count > 20000)
                    return null;

                var apps = new List<LauncherApp>(count);
                for (int i = 0; i < count; i++)
                {
                    string name = reader.ReadString();
                    string appPath = reader.ReadString();
                    string iconPath = reader.ReadString();
                    if (String.IsNullOrWhiteSpace(name) ||
                        String.IsNullOrWhiteSpace(appPath) ||
                        name.Length > 4096 || appPath.Length > 32768 ||
                        iconPath.Length > 32768)
                        return null;

                    apps.Add(new LauncherApp
                    {
                        Name = name,
                        Path = appPath,
                        IconPath = String.IsNullOrWhiteSpace(iconPath) ? appPath : iconPath
                    });
                }
                if (stream.Position != stream.Length)
                    return null;

                refreshRequired = (DateTime.UtcNow - File.GetLastWriteTimeUtc(path))
                    >= TimeSpan.FromSeconds(LauncherCacheRefreshSeconds);
                return apps;
            }
        }
        catch
        {
            // First-time installs and invalid snapshots use the JSON fallback.
            return null;
        }
    }

    static void WriteLauncherFastCache(string path, List<LauncherApp> apps)
    {
        string temporary = null;
        try
        {
            if (apps == null || apps.Count == 0 || apps.Count > 20000)
                return;

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            using (var stream = new FileStream(temporary, FileMode.CreateNew,
                FileAccess.Write, FileShare.None, 4096))
            using (var writer = new BinaryWriter(stream, Encoding.UTF8))
            {
                writer.Write(LauncherFastCacheMagic);
                writer.Write(LauncherFastCacheVersion);
                writer.Write(apps.Count);
                foreach (LauncherApp app in apps)
                {
                    writer.Write(app.Name);
                    writer.Write(app.Path);
                    writer.Write(String.IsNullOrWhiteSpace(app.IconPath) ? app.Path : app.IconPath);
                }
                writer.Flush();
                stream.Flush(true);
            }

            // Readers see either the previous complete snapshot or the new one.
            if (File.Exists(path))
                File.Replace(temporary, path, null);
            else
                File.Move(temporary, path);
        }
        catch
        {
            // The existing JSON cache remains the authoritative fallback.
        }
        finally
        {
            if (temporary != null)
                SafeDeleteFile(temporary);
        }
    }

    static List<LauncherApp> ReadLauncherAppCache(out bool refreshRequired)
    {
        var result = new List<LauncherApp>();
        refreshRequired = true;

        try
        {
            // Avoid constructing hundreds of JSON dictionaries on each cold
            // launch. Fall back if binary is older than the JSON source.
            if (File.Exists(LauncherFastCachePath) &&
                (!File.Exists(LauncherCachePath) ||
                 File.GetLastWriteTimeUtc(LauncherFastCachePath) >=
                 File.GetLastWriteTimeUtc(LauncherCachePath)))
            {
                bool fastRefreshRequired;
                List<LauncherApp> fast = ReadLauncherFastCache(
                    LauncherFastCachePath, out fastRefreshRequired);
                if (fast != null)
                {
                    refreshRequired = fastRefreshRequired;
                    return fast;
                }
            }

            Dictionary<string, object> root = ReadJson(LauncherCachePath);
            if (root == null)
                return result;

            int schema = GetInt(root, "schemaVersion");
            if (schema != 1 && schema != LauncherCacheSchemaVersion)
                return result;

            refreshRequired =
                schema != LauncherCacheSchemaVersion ||
                (DateTime.UtcNow - File.GetLastWriteTimeUtc(LauncherCachePath))
                    >= TimeSpan.FromSeconds(LauncherCacheRefreshSeconds);

            foreach (object raw in GetList(root, "apps"))
            {
                Dictionary<string, object> item = AsDictionary(raw);
                string name = GetString(item, "name").Trim();
                string path = GetString(item, "path").Trim();
                string iconPath = GetString(item, "iconPath").Trim();

                if (String.IsNullOrWhiteSpace(name) ||
                    String.IsNullOrWhiteSpace(path))
                    continue;

                result.Add(new LauncherApp
                {
                    Name = name,
                    Path = path,
                    IconPath = String.IsNullOrWhiteSpace(iconPath)
                        ? path
                        : iconPath
                });
            }
        }
        catch
        {
            return new List<LauncherApp>();
        }

        if (result.Count == 0)
            refreshRequired = true;

        return result
            .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    static void WriteLauncherAppCache(List<LauncherApp> apps)
    {
        var rows = new List<object>();
        foreach (LauncherApp app in apps ?? new List<LauncherApp>())
        {
            if (app == null ||
                String.IsNullOrWhiteSpace(app.Name) ||
                String.IsNullOrWhiteSpace(app.Path))
                continue;

            var row = new Dictionary<string, object>();
            row["name"] = app.Name;
            row["path"] = app.Path;
            row["iconPath"] = String.IsNullOrWhiteSpace(app.IconPath)
                ? app.Path
                : app.IconPath;
            rows.Add(row);
        }

        var root = new Dictionary<string, object>();
        root["schemaVersion"] = LauncherCacheSchemaVersion;
        root["updatedAt"] = DateTime.UtcNow.ToString("o");
        root["apps"] = rows;
        WriteJson(LauncherCachePath, root);
        WriteLauncherFastCache(LauncherFastCachePath, apps);
    }

    static bool LauncherAppsEquivalent(
        List<LauncherApp> first,
        List<LauncherApp> second)
    {
        first = first ?? new List<LauncherApp>();
        second = second ?? new List<LauncherApp>();

        if (first.Count != second.Count)
            return false;

        for (int i = 0; i < first.Count; i++)
        {
            LauncherApp a = first[i];
            LauncherApp b = second[i];
            if (a == null || b == null)
                return false;

            if (!String.Equals(
                    a.Name,
                    b.Name,
                    StringComparison.OrdinalIgnoreCase) ||
                !String.Equals(
                    a.Path,
                    b.Path,
                    StringComparison.OrdinalIgnoreCase) ||
                !String.Equals(
                    a.IconPath ?? "",
                    b.IconPath ?? "",
                    StringComparison.OrdinalIgnoreCase))
                return false;
        }

        return true;
    }

    static List<LauncherApp> RefreshLauncherAppCache()
    {
        List<LauncherApp> apps = GetLauncherApps();
        WriteLauncherAppCache(apps);
        PrewarmLauncherIcons(apps);
        return apps;
    }

    static List<LauncherApp> GetLauncherApps()
    {
        var byName = new Dictionary<string, LauncherApp>(StringComparer.OrdinalIgnoreCase);

        AddLauncherAppsFromFolder(
            Environment.GetFolderPath(Environment.SpecialFolder.Programs),
            byName);
        AddLauncherAppsFromFolder(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
            byName);
        AddLauncherAppsFromShell(byName);

        return byName.Values
            .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    static int LauncherMatchScore(string name, string query)
    {
        string n = (name ?? "").Trim().ToLowerInvariant();
        string q = (query ?? "").Trim().ToLowerInvariant();

        if (q.Length == 0)
            return 1000 + n.Length;

        if (String.Equals(n, q, StringComparison.OrdinalIgnoreCase))
            return 0;
        if (n.StartsWith(q, StringComparison.OrdinalIgnoreCase))
            return 10 + n.Length;

        string[] tokens = q.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        int score = 100;
        foreach (string token in tokens)
        {
            int index = n.IndexOf(token, StringComparison.OrdinalIgnoreCase);
            if (index < 0)
                return Int32.MaxValue;
            score += index * 5;
        }

        return score + n.Length;
    }

    static List<LauncherApp> FilterLauncherApps(
        List<LauncherApp> apps,
        string query,
        int maxResults)
    {
        return apps
            .Select(x => new
            {
                App = x,
                Score = LauncherMatchScore(x.Name, query)
            })
            .Where(x => x.Score != Int32.MaxValue)
            .OrderBy(x => x.Score)
            .ThenBy(x => x.App.Name, StringComparer.OrdinalIgnoreCase)
            .Take(maxResults)
            .Select(x => x.App)
            .ToList();
    }

    static string LauncherIconCacheFile(LauncherApp app)
    {
        if (app == null || String.IsNullOrWhiteSpace(app.Path))
            return null;

        string identity = app.Path.ToLowerInvariant();
        if (!IsLauncherPackagedPath(app.Path))
        {
            // Changing a shortcut naturally invalidates its cached icon key.
            try
            {
                identity += "|" + File.GetLastWriteTimeUtc(app.Path)
                    .Ticks.ToString(CultureInfo.InvariantCulture);
            }
            catch
            {
            }
        }

        using (SHA256 hash = SHA256.Create())
        {
            byte[] bytes = hash.ComputeHash(Encoding.UTF8.GetBytes(identity));
            return Path.Combine(
                LauncherIconCacheRoot,
                BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant() + ".png");
        }
    }

    static bool TryLoadLauncherCachedIcon(LauncherApp app)
    {
        if (app == null)
            return false;

        lock (app)
        {
            if (app.IconLoaded)
                return app.IconImage != null;
            if (app.IconLoading)
                return false;
        }

        try
        {
            string path = LauncherIconCacheFile(app);
            if (String.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return false;

            System.Drawing.Image image;
            using (System.Drawing.Image cached = System.Drawing.Image.FromFile(path))
                image = new System.Drawing.Bitmap(cached);

            lock (app)
            {
                if (!app.IconLoaded && !app.IconLoading)
                {
                    app.IconImage = image;
                    app.IconLoaded = true;
                    return true;
                }
            }

            image.Dispose();
        }
        catch
        {
            // A corrupt cache entry must not poison future launches.
            // Only its own hashed PNG is affected, never application files.
            try
            {
                string path = LauncherIconCacheFile(app);
                if (!String.IsNullOrWhiteSpace(path) && File.Exists(path))
                    File.Delete(path);
            }
            catch
            {
            }
        }

        return app.IconLoaded && app.IconImage != null;
    }

    static void SaveLauncherCachedIcon(LauncherApp app, System.Drawing.Image image)
    {
        if (app == null || image == null)
            return;

        string temporary = null;
        try
        {
            string destination = LauncherIconCacheFile(app);
            if (String.IsNullOrWhiteSpace(destination) || File.Exists(destination))
                return;

            Directory.CreateDirectory(LauncherIconCacheRoot);
            temporary = Path.Combine(
                LauncherIconCacheRoot, Guid.NewGuid().ToString("N") + ".tmp");
            image.Save(temporary, System.Drawing.Imaging.ImageFormat.Png);
            // Publish only complete images. Concurrent workers may win the
            // same immutable key; an existing cache entry remains intact.
            if (!File.Exists(destination))
                File.Move(temporary, destination);
        }
        catch
        {
            // Cache failures must never prevent launching.
        }
        finally
        {
            if (!String.IsNullOrEmpty(temporary))
            {
                try { if (File.Exists(temporary)) File.Delete(temporary); }
                catch { }
            }
        }
    }

    static void PrewarmLauncherIcons(List<LauncherApp> apps)
    {
        foreach (LauncherApp app in apps ?? new List<LauncherApp>())
        {
            if (app == null)
                continue;

            // Existing PNGs need no decoding during the background index scan.
            // Prepare only missing images, keeping the UI's working set small.
            string path = LauncherIconCacheFile(app);
            if (!String.IsNullOrWhiteSpace(path) && File.Exists(path))
                continue;

            System.Drawing.Image image = GetLauncherAppIcon(app);
            if (image != null)
            {
                // The disk PNG is the persistent cache; the launcher only
                // decodes the few icons matching its current search.
                lock (app)
                {
                    app.IconImage = null;
                    app.IconLoaded = false;
                }
                image.Dispose();
            }
        }
    }

    static System.Drawing.Image GetLauncherAppIcon(LauncherApp app)
    {
        if (app == null)
            return null;

        if (TryLoadLauncherCachedIcon(app))
            return app.IconImage;

        lock (app)
        {
            if (app.IconLoaded)
                return app.IconImage;
            if (app.IconLoading)
                return null;
            app.IconLoading = true;
        }

        System.Drawing.Image loadedImage = null;
        try
        {
            SHFILEINFO info;
            IntPtr result = IntPtr.Zero;
            if (IsLauncherPackagedPath(app.Path))
            {
                IntPtr pidl = IntPtr.Zero;
                uint attributes;
                try
                {
                    if (SHParseDisplayName(
                            app.Path, IntPtr.Zero, out pidl, 0, out attributes) == 0 &&
                        pidl != IntPtr.Zero)
                    {
                        result = SHGetFileInfo(
                            pidl, 0, out info,
                            (uint)Marshal.SizeOf(typeof(SHFILEINFO)),
                            ShgfiIcon | ShgfiPidl);
                    }
                    else
                    {
                        info = new SHFILEINFO();
                    }
                }
                finally
                {
                    if (pidl != IntPtr.Zero)
                        Marshal.FreeCoTaskMem(pidl);
                }
            }
            else
            {
                string iconPath = ResolveLauncherShortcutIconPath(
                    String.IsNullOrWhiteSpace(app.IconPath) ? app.Path : app.IconPath);
                result = SHGetFileInfo(
                    iconPath, 0, out info,
                    (uint)Marshal.SizeOf(typeof(SHFILEINFO)),
                    ShgfiIcon);
            }

            if (result != IntPtr.Zero && info.hIcon != IntPtr.Zero)
            {
                try
                {
                    using (System.Drawing.Icon icon =
                        (System.Drawing.Icon)System.Drawing.Icon.FromHandle(info.hIcon).Clone())
                    {
                        loadedImage = icon.ToBitmap();
                    }
                }
                finally
                {
                    DestroyIcon(info.hIcon);
                }
            }
        }
        catch
        {
            // A broken shell icon must not crash the process or block results.
        }
        finally
        {
            if (loadedImage != null)
                SaveLauncherCachedIcon(app, loadedImage);

            lock (app)
            {
                app.IconImage = loadedImage;
                app.IconLoaded = true;
                app.IconLoading = false;
            }
        }

        return loadedImage;
    }

    static void QueueLauncherIconLoads(
        System.Windows.Forms.Form form,
        LauncherResultsView results,
        List<LauncherApp> apps)
    {
        if (apps == null || apps.Count == 0)
            return;

        List<LauncherApp> pending = apps
            .Where(x => x != null && !x.IconLoaded && !x.IconLoading)
            .ToList();
        if (pending.Count == 0)
            return;

        System.Threading.ThreadPool.QueueUserWorkItem(delegate
        {
            // A new launcher process must not block its first visible frame
            // decoding cached PNGs. Load disk icons first, then handle slow
            // shell icon cache misses without making earlier icons wait.
            bool cachedLoaded = false;
            foreach (LauncherApp app in pending)
            {
                if (TryLoadLauncherCachedIcon(app))
                    cachedLoaded = true;
            }
            if (cachedLoaded)
                InvalidateLauncherIcons(form, results);

            foreach (LauncherApp app in pending)
            {
                if (form.IsDisposed || results.IsDisposed)
                    return;
                if (app.IconLoaded)
                    continue;

                GetLauncherAppIcon(app);
                InvalidateLauncherIcons(form, results);
            }
        });
    }

    static void InvalidateLauncherIcons(
        System.Windows.Forms.Form form,
        LauncherResultsView results)
    {
        if (form.IsDisposed || results.IsDisposed || !form.IsHandleCreated)
            return;

        try
        {
            form.BeginInvoke((Action)delegate
            {
                if (!results.IsDisposed)
                    results.Invalidate();
            });
        }
        catch
        {
            // Ignore window teardown races while the user closes search.
        }
    }

    static bool IsWindowsStartSurfaceWindow(IntPtr window)
    {
        if (window == IntPtr.Zero)
            return false;

        uint processId;
        if (GetWindowThreadProcessId(window, out processId) == 0 || processId == 0)
            return false;

        try
        {
            using (Process process = Process.GetProcessById((int)processId))
            {
                string name = process.ProcessName ?? "";
                return
                    String.Equals(name, "StartMenuExperienceHost", StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(name, "SearchHost", StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(name, "SearchApp", StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(name, "ShellExperienceHost", StringComparison.OrdinalIgnoreCase);
            }
        }
        catch
        {
            return false;
        }
    }

    static bool DismissForegroundStartForLauncher(IntPtr initialForeground)
    {
        // Focus alone can leave the Windows 11 Start XAML surface visible.
        // Dismiss only a recognized, currently foreground Start/Search
        // surface, and only during the explicit launcher hotkey invocation.
        // Do not send an unscoped Escape, kill the shell or intercept Win.
        if (!IsWindowsStartSurfaceWindow(initialForeground))
            return false;

        // Escape with Alt/Win still held can activate another shell shortcut.
        // Allow the triggering chord to finish, but bound the wait.
        for (int i = 0; i < 45; i++)
        {
            if ((GetAsyncKeyState(VkMenu) & 0x8000) == 0 &&
                (GetAsyncKeyState(VkLwin) & 0x8000) == 0 &&
                (GetAsyncKeyState(VkRwin) & 0x8000) == 0)
                break;
            System.Threading.Thread.Sleep(10);
        }
        if ((GetAsyncKeyState(VkMenu) & 0x8000) != 0 ||
            (GetAsyncKeyState(VkLwin) & 0x8000) != 0 ||
            (GetAsyncKeyState(VkRwin) & 0x8000) != 0)
            return false;

        // If another app became active, do not send keys into it.
        if (GetForegroundWindow() != initialForeground ||
            !IsWindowsStartSurfaceWindow(initialForeground))
            return false;

        // One paired Escape goes to the foreground Windows Start/Search,
        // before the WGDot window can receive or swallow that key.
        keybd_event(VkEscape, 0, 0, UIntPtr.Zero);
        keybd_event(VkEscape, 0, KeyeventfKeyup, UIntPtr.Zero);
        return true;
    }

    static void QueueLauncherStartFocusRecovery(
        System.Windows.Forms.Form form,
        System.Windows.Forms.Control focusControl,
        bool superD,
        bool startWasForeground,
        Action completed)
    {
        IntPtr launcherHandle = form.Handle;

        System.Threading.ThreadPool.QueueUserWorkItem(delegate
        {
            // Super+D may reveal Start when the Windows key is released.
            // Alt+P only needs recovery if Start was already in the foreground.
            // Never suppress ordinary Start usage or install an input hook.
            if (superD)
            {
                for (int i = 0; i < 60; i++)
                {
                    bool leftDown = (GetAsyncKeyState(VkLwin) & 0x8000) != 0;
                    bool rightDown = (GetAsyncKeyState(VkRwin) & 0x8000) != 0;
                    if (!leftDown && !rightDown)
                        break;
                    System.Threading.Thread.Sleep(10);
                }
            }

            bool startSurfaceSeen = startWasForeground;
            bool userSwitchedAway = false;
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(250);

            while (!startSurfaceSeen && DateTime.UtcNow < deadline && !form.IsDisposed)
            {
                IntPtr foreground = GetForegroundWindow();
                if (IsWindowsStartSurfaceWindow(foreground))
                {
                    startSurfaceSeen = true;
                    break;
                }

                if (foreground != IntPtr.Zero && foreground != launcherHandle)
                {
                    userSwitchedAway = true;
                    break;
                }

                System.Threading.Thread.Sleep(10);
            }

            if (form.IsDisposed || !form.IsHandleCreated)
                return;

            try
            {
                form.BeginInvoke((Action)delegate
                {
                    if (form.IsDisposed)
                        return;

                    if (startSurfaceSeen)
                    {
                        // Taking focus back from Start dismisses its transient
                        // surface without killing/restarting any Windows shell host.
                        SetForegroundWindow(form.Handle);
                        form.Activate();
                        focusControl.Focus();
                    }
                    else if (userSwitchedAway)
                    {
                        form.Close();
                    }

                    if (completed != null)
                        completed();
                });
            }
            catch
            {
            }
        });
    }

    static void LaunchLauncherApp(
        System.Windows.Forms.Form form,
        LauncherApp app)
    {
        if (app == null || String.IsNullOrWhiteSpace(app.Path))
            return;

        if (IsLauncherPackagedPath(app.Path))
        {
            // Explorer command-line activation can open Documents instead of
            // the app. Activate the app directly through the Windows shell.
            Guid classId = new Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C");
            Guid interfaceId = typeof(IApplicationActivationManager).GUID;
            IApplicationActivationManager manager = null;
            try
            {
                int result = CoCreateInstance(
                    ref classId, IntPtr.Zero, ClsctxLocalServer,
                    ref interfaceId, out manager);
                if (result < 0)
                    Marshal.ThrowExceptionForHR(result);
                if (manager == null)
                    throw new Exception("Windows application activation is unavailable.");

                uint processId;
                result = manager.ActivateApplication(
                    app.Path.Substring(LauncherAppsFolderPrefix.Length),
                    null, 0, out processId);
                if (result < 0)
                    Marshal.ThrowExceptionForHR(result);
            }
            finally
            {
                ReleaseLauncherComObject(manager);
            }
        }
        else
        {
            var psi = new ProcessStartInfo();
            psi.FileName = app.Path;
            psi.UseShellExecute = true;
            psi.ErrorDialog = false;
            Process.Start(psi);
        }

        form.Close();
    }

    static int Launcher(string source)
    {
        const string title = "WGDot Launcher";
        IntPtr existing = FindTopLevelWindowByExactTitle(title);
        if (existing != IntPtr.Zero)
        {
            PostMessage(existing, WmClose, IntPtr.Zero, IntPtr.Zero);
            return 0;
        }

        // Capture the Start surface before the new launcher window takes
        // focus. Alt+P may arrive while Start is already visible.
        IntPtr foreground = GetForegroundWindow();
        bool startWasForeground = IsWindowsStartSurfaceWindow(foreground);

        // An already-open Start menu must close before WGDot takes focus.
        // Never send a global Escape if the foreground is not Windows Start.
        if (startWasForeground &&
            (String.Equals(source, "hotkey", StringComparison.OrdinalIgnoreCase) ||
             String.Equals(source, "super-d", StringComparison.OrdinalIgnoreCase)))
            DismissForegroundStartForLauncher(foreground);

        bool refreshRequired;
        List<LauncherApp> apps = ReadLauncherAppCache(out refreshRequired);
        POINT cursor;
        bool haveCursor = GetCursorPos(out cursor);

        System.Windows.Forms.Screen screen;
        if (String.Equals(source, "bar", StringComparison.OrdinalIgnoreCase) && haveCursor)
            screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(cursor.X, cursor.Y));
        else if (foreground != IntPtr.Zero)
            screen = System.Windows.Forms.Screen.FromHandle(foreground);
        else if (haveCursor)
            screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(cursor.X, cursor.Y));
        else
            screen = System.Windows.Forms.Screen.PrimaryScreen;

        YasbTheme theme = FindYasbTheme(CurrentYasbThemeId()) ?? YasbThemes[0];
        System.Drawing.Color background = WgdotDrawingColor(
            theme.Background,
            System.Drawing.Color.FromArgb(25, 25, 25));
        System.Drawing.Color foregroundColor = WgdotDrawingColor(
            theme.Foreground,
            System.Drawing.Color.Gainsboro);
        System.Drawing.Color field = WgdotDrawingColor(
            theme.Active,
            System.Drawing.Color.FromArgb(43, 43, 43));
        System.Drawing.Color hover = WgdotDrawingColor(
            theme.Hover,
            System.Drawing.Color.FromArgb(64, 64, 64));
        System.Drawing.Color focus = WgdotDrawingColor(
            theme.Focus,
            System.Drawing.Color.FromArgb(74, 74, 74));

        const int width = 380;
        const int height = 450;

        var form = new System.Windows.Forms.Form();
        form.Text = title;
        form.FormBorderStyle = System.Windows.Forms.FormBorderStyle.None;
        form.StartPosition = System.Windows.Forms.FormStartPosition.Manual;
        form.Size = new System.Drawing.Size(width, height);
        form.Location = LauncherLocation(source, screen, foreground, width, height);
        form.BackColor = background;
        form.ForeColor = foregroundColor;
        form.ShowInTaskbar = false;
        form.TopMost = true;
        form.KeyPreview = true;
        // Hide the HWND until the complete themed surface paints once.
        // Shown reveals it immediately; there is no fade/timer delay.
        form.Opacity = 0.0;

        var outer = new System.Windows.Forms.Panel();
        outer.Dock = System.Windows.Forms.DockStyle.Fill;
        outer.Padding = new System.Windows.Forms.Padding(12);
        outer.BackColor = background;

        var searchWrap = new System.Windows.Forms.Panel();
        searchWrap.Dock = System.Windows.Forms.DockStyle.Top;
        searchWrap.Height = 42;
        searchWrap.Padding = new System.Windows.Forms.Padding(10, 7, 10, 6);
        searchWrap.BackColor = field;

        var search = new System.Windows.Forms.TextBox();
        search.Dock = System.Windows.Forms.DockStyle.Fill;
        search.BorderStyle = System.Windows.Forms.BorderStyle.None;
        search.BackColor = field;
        search.ForeColor = foregroundColor;
        search.Font = new System.Drawing.Font(
            "Segoe UI",
            17f,
            System.Drawing.FontStyle.Regular,
            System.Drawing.GraphicsUnit.Pixel);

        var results = new LauncherResultsView(
            background,
            foregroundColor,
            hover,
            field,
            focus);
        results.Dock = System.Windows.Forms.DockStyle.Fill;
        results.Font = new System.Drawing.Font(
            "Segoe UI",
            15f,
            System.Drawing.FontStyle.Regular,
            System.Drawing.GraphicsUnit.Pixel);

        Action refresh = delegate
        {
            List<LauncherApp> filtered =
                FilterLauncherApps(apps, search.Text, 12);
            // Show matching names immediately. Even cached PNG decoding can
            // stall a cold process on a busy disk, so hydrate icons off-thread.
            results.SetItems(filtered);
            QueueLauncherIconLoads(form, results, filtered);
        };

        bool refreshInFlight = false;
        Action refreshAppsAsync = delegate
        {
            if (refreshInFlight)
                return;

            refreshInFlight = true;
            List<LauncherApp> cachedApps = new List<LauncherApp>(apps);
            var worker = new System.Threading.Thread(delegate()
            {
                List<LauncherApp> loadedApps = null;
                bool changed = false;
                try
                {
                    loadedApps = GetLauncherApps();
                    changed = !LauncherAppsEquivalent(cachedApps, loadedApps);
                    // New results must have icons ready before the UI swap.
                    PrewarmLauncherIcons(loadedApps);
                    // Refresh timestamp even if no apps changed.
                    WriteLauncherAppCache(loadedApps);
                }
                catch
                {
                    // Retain the last working index if the scan fails.
                }

                if (form.IsDisposed || !form.IsHandleCreated)
                    return;

                try
                {
                    form.BeginInvoke((Action)delegate
                    {
                        refreshInFlight = false;
                        if (loadedApps != null && (changed || apps.Count == 0))
                        {
                            apps = loadedApps;
                            refresh();
                        }
                    });
                }
                catch
                {
                }
            });
            worker.IsBackground = true;
            worker.SetApartmentState(System.Threading.ApartmentState.STA);
            worker.Start();
        };

        Action launchSelected = delegate
        {
            LauncherApp app = results.SelectedApp;
            if (app == null)
                return;

            try
            {
                LaunchLauncherApp(form, app);
            }
            catch (Exception ex)
            {
                System.Windows.Forms.MessageBox.Show(
                    form,
                    "Could not launch " + app.Name + ".\r\n\r\n" + ex.Message,
                    "WGDot Launcher",
                    System.Windows.Forms.MessageBoxButtons.OK,
                    System.Windows.Forms.MessageBoxIcon.Error);
                search.Focus();
            }
        };

        results.ItemActivated += delegate { launchSelected(); };

        search.TextChanged += delegate { refresh(); };
        search.KeyDown += delegate(
            object sender,
            System.Windows.Forms.KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == System.Windows.Forms.Keys.R)
            {
                refreshAppsAsync();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == System.Windows.Forms.Keys.Down)
            {
                results.MoveSelection(1);
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == System.Windows.Forms.Keys.Up)
            {
                results.MoveSelection(-1);
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == System.Windows.Forms.Keys.Enter)
            {
                launchSelected();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == System.Windows.Forms.Keys.Escape)
            {
                form.Close();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        };

        results.KeyDown += delegate(
            object sender,
            System.Windows.Forms.KeyEventArgs e)
        {
            if (e.KeyCode == System.Windows.Forms.Keys.Escape)
            {
                form.Close();
                e.Handled = true;
            }
        };

        bool superDSource =
            String.Equals(source, "super-d", StringComparison.OrdinalIgnoreCase);
        bool startFocusRecoveryPending =
            superDSource ||
            (String.Equals(source, "hotkey", StringComparison.OrdinalIgnoreCase) &&
             startWasForeground);

        form.Deactivate += delegate
        {
            if (startFocusRecoveryPending)
                return;
            if (!form.IsDisposed)
                form.Close();
        };

        searchWrap.Controls.Add(search);
        outer.Controls.Add(results);
        outer.Controls.Add(searchWrap);
        form.Controls.Add(outer);

        if (apps.Count > 0)
            refresh();

        form.Shown += delegate
        {
            // Paint while transparent so DWM never exposes an unpainted
            // WinForms/default-color frame before the themed launcher.
            // One recursive WinForms paint is sufficient; refreshing all
            // children again synchronously repeats layout and drawing.
            form.Refresh();
            form.Opacity = 0.98;
            search.Focus();

            if (startFocusRecoveryPending)
            {
                QueueLauncherStartFocusRecovery(
                    form,
                    search,
                    superDSource,
                    startWasForeground,
                    delegate { startFocusRecoveryPending = false; });
            }

            if (refreshRequired)
                refreshAppsAsync();
        };

        System.Windows.Forms.Application.Run(form);
        return 0;
    }

    static System.Drawing.Color WgdotDrawingColor(string hex, System.Drawing.Color fallback)
    {
        try
        {
            return System.Drawing.ColorTranslator.FromHtml(hex);
        }
        catch
        {
            return fallback;
        }
    }

    static void StartShutdownCommand(string arguments)
    {
        var psi = new ProcessStartInfo();
        psi.FileName = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.System),
            "shutdown.exe");
        psi.Arguments = arguments;
        psi.UseShellExecute = false;
        psi.CreateNoWindow = true;
        Process.Start(psi);
    }

    static List<PowerAction> BuildPowerActions()
    {
        return new List<PowerAction>
        {
            new PowerAction('l', "", "Lock (L)", delegate
            {
                if (!LockWorkStation())
                    throw new Exception("Windows lock request failed.");
            }),
            new PowerAction('h', "", "Hibernate (H)", delegate
            {
                StartShutdownCommand("/h");
            }),
            new PowerAction('r', "", "Reboot (R)", delegate
            {
                StartShutdownCommand("/r /t 0");
            }),
            new PowerAction('s', "", "Shutdown (S)", delegate
            {
                StartShutdownCommand("/s /t 0");
            }),
            new PowerAction('o', "", "Sign out (O)", delegate
            {
                StartShutdownCommand("/l");
            }),
            new PowerAction('z', "", "Sleep (Z)", delegate
            {
                if (!SetSuspendState(false, false, false))
                    throw new Exception("Windows sleep request failed.");
            })
        };
    }

    static void StopPowerFadeTimer(System.Windows.Forms.Timer timer)
    {
        if (timer == null) return;
        timer.Stop();
        timer.Dispose();
    }

    static void StartPowerMenuFadeIn(
        System.Windows.Forms.Form form,
        PowerMenuAnimationState state)
    {
        if (form == null || form.IsDisposed || state == null) return;

        StopPowerFadeTimer(state.FadeInTimer);
        state.FadeInTimer = new System.Windows.Forms.Timer();
        state.FadeInTimer.Interval = 15;
        state.FadeInTimer.Tick += delegate
        {
            if (form.IsDisposed || state.FadingOut)
            {
                StopPowerFadeTimer(state.FadeInTimer);
                state.FadeInTimer = null;
                return;
            }

            form.Opacity = Math.Min(0.92, form.Opacity + 0.075);
            if (form.Opacity >= 0.919)
            {
                form.Opacity = 0.92;
                StopPowerFadeTimer(state.FadeInTimer);
                state.FadeInTimer = null;
            }
        };
        state.FadeInTimer.Start();
    }

    static void BeginPowerMenuFadeOut(
        System.Windows.Forms.Form form,
        Action afterClose)
    {
        if (form == null || form.IsDisposed)
        {
            if (afterClose != null) afterClose();
            return;
        }

        PowerMenuAnimationState state = form.Tag as PowerMenuAnimationState;
        if (state == null)
        {
            form.Close();
            if (afterClose != null) afterClose();
            return;
        }

        if (afterClose != null && state.AfterClose == null)
            state.AfterClose = afterClose;

        if (state.FadingOut) return;
        state.FadingOut = true;

        StopPowerFadeTimer(state.FadeInTimer);
        state.FadeInTimer = null;

        state.FadeOutTimer = new System.Windows.Forms.Timer();
        state.FadeOutTimer.Interval = 15;
        state.FadeOutTimer.Tick += delegate
        {
            if (form.IsDisposed)
            {
                StopPowerFadeTimer(state.FadeOutTimer);
                state.FadeOutTimer = null;
                return;
            }

            form.Opacity = Math.Max(0.0, form.Opacity - 0.075);
            if (form.Opacity <= 0.001)
            {
                StopPowerFadeTimer(state.FadeOutTimer);
                state.FadeOutTimer = null;
                state.AllowClose = true;
                form.Close();
            }
        };
        state.FadeOutTimer.Start();
    }

    static void InvokePowerAction(
        System.Windows.Forms.Form form,
        PowerAction action)
    {
        BeginPowerMenuFadeOut(
            form,
            action == null ? null : action.Invoke);
    }

    static System.Windows.Forms.Control CreatePowerTile(
        System.Windows.Forms.Form form,
        PowerAction action,
        System.Drawing.Color foreground,
        System.Drawing.Color background,
        System.Drawing.Color hover)
    {
        var tile = new System.Windows.Forms.Panel();
        tile.Dock = System.Windows.Forms.DockStyle.Fill;
        tile.Margin = new System.Windows.Forms.Padding(8);
        tile.BackColor = background;
        tile.Cursor = System.Windows.Forms.Cursors.Hand;

        var grid = new System.Windows.Forms.TableLayoutPanel();
        grid.Dock = System.Windows.Forms.DockStyle.Fill;
        grid.ColumnCount = 1;
        grid.RowCount = 2;
        grid.Margin = new System.Windows.Forms.Padding(0);
        grid.Padding = new System.Windows.Forms.Padding(0);
        grid.BackColor = System.Drawing.Color.Transparent;
        grid.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 65f));
        grid.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 35f));

        var icon = new System.Windows.Forms.Label();
        icon.Text = action.Icon;
        icon.Dock = System.Windows.Forms.DockStyle.Fill;
        icon.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
        icon.ForeColor = foreground;
        icon.BackColor = System.Drawing.Color.Transparent;
        icon.Font = new System.Drawing.Font(
            "JetBrainsMono NFP",
            42f,
            System.Drawing.FontStyle.Regular,
            System.Drawing.GraphicsUnit.Pixel);
        icon.Cursor = System.Windows.Forms.Cursors.Hand;

        var label = new System.Windows.Forms.Label();
        label.Text = action.Label;
        label.Dock = System.Windows.Forms.DockStyle.Fill;
        label.TextAlign = System.Drawing.ContentAlignment.TopCenter;
        label.ForeColor = foreground;
        label.BackColor = System.Drawing.Color.Transparent;
        label.Font = new System.Drawing.Font(
            "JetBrainsMono NFP",
            17f,
            System.Drawing.FontStyle.Regular,
            System.Drawing.GraphicsUnit.Pixel);
        label.Cursor = System.Windows.Forms.Cursors.Hand;

        grid.Controls.Add(icon, 0, 0);
        grid.Controls.Add(label, 0, 1);
        tile.Controls.Add(grid);

        EventHandler enter = delegate { tile.BackColor = hover; };
        EventHandler leave = delegate { tile.BackColor = background; };
        EventHandler click = delegate { InvokePowerAction(form, action); };

        foreach (System.Windows.Forms.Control control in new System.Windows.Forms.Control[] { tile, grid, icon, label })
        {
            control.MouseEnter += enter;
            control.MouseLeave += leave;
            control.Click += click;
        }

        return tile;
    }

    static void QueuePowerMenuStartFocusRecovery(System.Windows.Forms.Form form)
    {
        IntPtr powerHandle = form.Handle;
        System.Threading.ThreadPool.QueueUserWorkItem(delegate
        {
            // The Windows key can open Start on release, after the power menu
            // has already appeared. Observe only this Super+P invocation.
            for (int i = 0; i < 60 && !form.IsDisposed; i++)
            {
                if ((GetAsyncKeyState(VkLwin) & 0x8000) == 0 &&
                    (GetAsyncKeyState(VkRwin) & 0x8000) == 0)
                    break;
                System.Threading.Thread.Sleep(10);
            }

            if (form.IsDisposed ||
                (GetAsyncKeyState(VkLwin) & 0x8000) != 0 ||
                (GetAsyncKeyState(VkRwin) & 0x8000) != 0)
                return;

            DateTime deadline = DateTime.UtcNow.AddMilliseconds(400);
            while (!form.IsDisposed && DateTime.UtcNow < deadline)
            {
                IntPtr foreground = GetForegroundWindow();
                if (IsWindowsStartSurfaceWindow(foreground))
                {
                    // Recheck the exact foreground Start HWND before Escape.
                    // Never send the key to WGDot or an unrelated app.
                    if (!DismissForegroundStartForLauncher(foreground))
                        return;
                    try
                    {
                        form.BeginInvoke((Action)delegate
                        {
                            if (form.IsDisposed)
                                return;
                            SetForegroundWindow(powerHandle);
                            form.Activate();
                        });
                    }
                    catch
                    {
                        // Window teardown raced the one-shot recovery.
                    }
                    return;
                }

                // GlazeWM/Windows may leave the previous app foreground
                // briefly even after Shown. Keep watching for a *verified*
                // Start surface during this bounded window; never inject
                // input into or steal focus from unrelated foreground apps.
                System.Threading.Thread.Sleep(10);
            }
        });
    }

    static int PowerMenu(string[] args)
    {
        bool superP = args != null && args.Length == 1 &&
            String.Equals(args[0], "super-p", StringComparison.OrdinalIgnoreCase);
        if (args != null && args.Length > 0 && !superP)
            throw new Exception("Usage: wgdot power-menu [super-p]");

        const string title = "WGDot Power Menu";
        IntPtr existing = FindTopLevelWindowByExactTitle(title);
        if (existing != IntPtr.Zero)
        {
            PostMessage(existing, WmClose, IntPtr.Zero, IntPtr.Zero);
            return 0;
        }

        System.Windows.Forms.Application.EnableVisualStyles();

        YasbTheme theme = FindYasbTheme(CurrentYasbThemeId()) ?? YasbThemes[0];
        System.Drawing.Color background = WgdotDrawingColor(
            theme.Background,
            System.Drawing.Color.FromArgb(53, 53, 53));
        System.Drawing.Color foreground = WgdotDrawingColor(
            theme.Foreground,
            System.Drawing.Color.Gainsboro);
        System.Drawing.Color tileBackground = WgdotDrawingColor(
            theme.Active,
            System.Drawing.Color.FromArgb(43, 43, 43));
        System.Drawing.Color tileHover = WgdotDrawingColor(
            theme.Hover,
            System.Drawing.Color.FromArgb(64, 64, 64));

        IntPtr foregroundWindow = GetForegroundWindow();
        System.Windows.Forms.Screen screen = foregroundWindow == IntPtr.Zero
            ? System.Windows.Forms.Screen.PrimaryScreen
            : System.Windows.Forms.Screen.FromHandle(foregroundWindow);

        // When Super+P is invoked over an already-open Start menu, close
        // only that verified shell surface before displaying the power UI.
        // The YASB bar button never sends synthetic keys.
        if (superP && IsWindowsStartSurfaceWindow(foregroundWindow))
            DismissForegroundStartForLauncher(foregroundWindow);

        var state = new PowerMenuAnimationState();
        var form = new System.Windows.Forms.Form();
        form.Text = title;
        form.FormBorderStyle = System.Windows.Forms.FormBorderStyle.None;
        form.StartPosition = System.Windows.Forms.FormStartPosition.Manual;
        form.Bounds = screen.Bounds;
        form.TopMost = true;
        form.ShowInTaskbar = false;
        form.KeyPreview = true;
        form.BackColor = background;
        form.Opacity = 0.0;
        form.Cursor = System.Windows.Forms.Cursors.Default;
        form.Tag = state;

        int gridWidth = Math.Min(1000, Math.Max(690, (int)(screen.Bounds.Width * 0.58)));
        int gridHeight = Math.Min(500, Math.Max(360, (int)(screen.Bounds.Height * 0.43)));

        var grid = new System.Windows.Forms.TableLayoutPanel();
        grid.ColumnCount = 3;
        grid.RowCount = 2;
        grid.Size = new System.Drawing.Size(gridWidth, gridHeight);
        grid.Location = new System.Drawing.Point(
            Math.Max(0, (screen.Bounds.Width - gridWidth) / 2),
            Math.Max(0, (screen.Bounds.Height - gridHeight) / 2));
        grid.BackColor = System.Drawing.Color.Transparent;
        grid.Margin = new System.Windows.Forms.Padding(0);
        grid.Padding = new System.Windows.Forms.Padding(0);

        for (int i = 0; i < 3; i++)
            grid.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(
                System.Windows.Forms.SizeType.Percent,
                33.333f));
        for (int i = 0; i < 2; i++)
            grid.RowStyles.Add(new System.Windows.Forms.RowStyle(
                System.Windows.Forms.SizeType.Percent,
                50f));

        List<PowerAction> actions = BuildPowerActions();
        for (int i = 0; i < actions.Count; i++)
            grid.Controls.Add(
                CreatePowerTile(
                    form,
                    actions[i],
                    foreground,
                    tileBackground,
                    tileHover),
                i % 3,
                i / 3);

        form.Controls.Add(grid);

        form.Shown += delegate
        {
            StartPowerMenuFadeIn(form, state);
            if (superP)
                QueuePowerMenuStartFocusRecovery(form);
        };

        form.FormClosing += delegate(
            object sender,
            System.Windows.Forms.FormClosingEventArgs e)
        {
            if (state.AllowClose) return;
            e.Cancel = true;
            BeginPowerMenuFadeOut(form, null);
        };

        form.FormClosed += delegate
        {
            StopPowerFadeTimer(state.FadeInTimer);
            StopPowerFadeTimer(state.FadeOutTimer);
            state.FadeInTimer = null;
            state.FadeOutTimer = null;

            Action afterClose = state.AfterClose;
            state.AfterClose = null;
            if (afterClose != null)
                afterClose();
        };

        form.KeyDown += delegate(
            object sender,
            System.Windows.Forms.KeyEventArgs e)
        {
            if (e.KeyCode == System.Windows.Forms.Keys.Escape)
            {
                form.Close();
                e.Handled = true;
                return;
            }

            char typed = Char.ToLowerInvariant((char)e.KeyValue);
            PowerAction action = actions.FirstOrDefault(x => x.Key == typed);
            if (action != null)
            {
                e.Handled = true;
                InvokePowerAction(form, action);
            }
        };

        form.MouseDown += delegate
        {
            form.Close();
        };

        System.Windows.Forms.Application.Run(form);
        return 0;
    }

    static string BuildYasbThemeCss(YasbTheme theme)
    {
        int red = Int32.Parse(theme.Foreground.Substring(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        int green = Int32.Parse(theme.Foreground.Substring(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        int blue = Int32.Parse(theme.Foreground.Substring(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);

        var lines = new List<string>();
        lines.Add("/* Generated by WGDot. Active YASB theme: " + theme.Label + " */");
        lines.Add(":root {");
        lines.Add("    --background: " + theme.Background + ";");
        lines.Add("    --foreground: " + theme.Foreground + ";");
        lines.Add("    --hover: " + theme.Hover + ";");
        lines.Add("    --focus: " + theme.Focus + ";");
        lines.Add("    --active: " + theme.Active + ";");
        lines.Add("    --urgent: " + theme.Urgent + ";");
        lines.Add("    --dark: " + theme.Dark + ";");
        lines.Add("    --charging: " + theme.Charging + ";");
        lines.Add("    --critical: " + theme.Critical + ";");
        lines.Add("    --muted: " + theme.Muted + ";");
        lines.Add(String.Format(
            CultureInfo.InvariantCulture,
            "    --subtle-hover: rgba({0}, {1}, {2}, 20);",
            red, green, blue));
        lines.Add(String.Format(
            CultureInfo.InvariantCulture,
            "    --subtle-active: rgba({0}, {1}, {2}, 26);",
            red, green, blue));
        lines.Add("    --strong-hover: rgba(115, 121, 148, 64);");
        lines.Add("}");
        lines.Add("");
        return String.Join("\r\n", lines.ToArray());
    }


    static string WindowsTerminalSettingsPath()
    {
        string localAppData = !String.IsNullOrWhiteSpace(TestRootOverride)
            ? Path.Combine(TestRootOverride, "localappdata")
            : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        return Path.Combine(
            localAppData,
            "Packages",
            "Microsoft.WindowsTerminal_8wekyb3d8bbwe",
            "LocalState",
            "settings.json");
    }

    static double TerminalRelativeLuminance(string hex)
    {
        if (String.IsNullOrWhiteSpace(hex) || !Regex.IsMatch(hex, "^#[0-9A-Fa-f]{6}$"))
            return 0.0;

        Func<int, double> channel = delegate(int value)
        {
            double c = value / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        };

        int r = Int32.Parse(hex.Substring(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        int g = Int32.Parse(hex.Substring(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        int b = Int32.Parse(hex.Substring(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return (0.2126 * channel(r)) + (0.7152 * channel(g)) + (0.0722 * channel(b));
    }

    static double TerminalContrastRatio(string a, string b)
    {
        double la = TerminalRelativeLuminance(a);
        double lb = TerminalRelativeLuminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    static string BlendTerminalColor(string background, string foreground, double foregroundWeight)
    {
        Func<string, int, int> part = delegate(string value, int start)
        {
            return Int32.Parse(value.Substring(start, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        };

        double backWeight = 1.0 - foregroundWeight;
        int r = (int)Math.Round((part(background, 1) * backWeight) + (part(foreground, 1) * foregroundWeight));
        int g = (int)Math.Round((part(background, 3) * backWeight) + (part(foreground, 3) * foregroundWeight));
        int b = (int)Math.Round((part(background, 5) * backWeight) + (part(foreground, 5) * foregroundWeight));
        return String.Format(CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}", r, g, b);
    }

    static string ReadableTerminalColor(string candidate, YasbTheme theme, double minimumContrast, double fallbackForegroundWeight)
    {
        return ReadableTerminalColor(candidate, theme, minimumContrast, fallbackForegroundWeight, null);
    }

    static string ReadableTerminalColor(string candidate, YasbTheme theme, double minimumContrast, double fallbackForegroundWeight, string preferredFallback)
    {
        if (TerminalContrastRatio(candidate, theme.Background) >= minimumContrast)
            return candidate;
        if (!String.IsNullOrWhiteSpace(preferredFallback) &&
            TerminalContrastRatio(preferredFallback, theme.Background) >= minimumContrast)
            return preferredFallback;
        return BlendTerminalColor(theme.Background, theme.Foreground, fallbackForegroundWeight);
    }

    static bool IsLightHexColor(string hex)
    {
        if (String.IsNullOrWhiteSpace(hex) ||
            !Regex.IsMatch(hex, "^#[0-9A-Fa-f]{6}$"))
            return false;

        int r = Int32.Parse(hex.Substring(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        int g = Int32.Parse(hex.Substring(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        int b = Int32.Parse(hex.Substring(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return ((0.2126 * r) + (0.7152 * g) + (0.0722 * b)) >= 155.0;
    }

    static bool ApplyWindowsTerminalTheme(YasbTheme theme)
    {
        string path = WindowsTerminalSettingsPath();
        if (!File.Exists(path)) return false;

        Dictionary<string, object> root;
        try
        {
            root = Json.Deserialize<Dictionary<string, object>>(
                File.ReadAllText(path, Encoding.UTF8));
        }
        catch (Exception ex)
        {
            throw new Exception("Windows Terminal settings.json could not be parsed: " + ex.Message);
        }
        if (root == null) throw new Exception("Windows Terminal settings.json is empty.");

        string schemeName = "WGDot " + theme.Label;
        string uiThemeName = schemeName + " UI";

        Dictionary<string, object> profiles = GetDictionary(root, "profiles");
        Dictionary<string, object> defaults = GetDictionary(profiles, "defaults");
        defaults["colorScheme"] = schemeName;
        profiles["defaults"] = defaults;
        root["profiles"] = profiles;

        List<object> schemes = GetList(root, "schemes")
            .Where(raw => !GetString(AsDictionary(raw), "name")
                .StartsWith("WGDot ", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var scheme = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        scheme["name"] = schemeName;
        scheme["background"] = theme.Background;
        scheme["foreground"] = theme.Foreground;
        scheme["cursorColor"] = theme.Foreground;
        scheme["selectionBackground"] = ReadableTerminalColor(theme.Focus, theme, 1.6, 0.45);
        scheme["black"] = theme.Dark;
        scheme["red"] = ReadableTerminalColor(theme.Urgent, theme, 3.0, 0.72, "#705050");
        scheme["green"] = ReadableTerminalColor(theme.Charging, theme, 3.0, 0.72, "#60B48A");
        scheme["yellow"] = ReadableTerminalColor(theme.Critical, theme, 3.0, 0.72, "#DFAF8F");
        scheme["blue"] = ReadableTerminalColor(theme.Focus, theme, 3.0, 0.72, "#9AB8D7");
        scheme["purple"] = ReadableTerminalColor(theme.Active, theme, 3.0, 0.72, "#DC8CC3");
        scheme["cyan"] = ReadableTerminalColor(theme.Hover, theme, 4.5, 0.82, "#8CD0D3");
        scheme["white"] = theme.Foreground;
        scheme["brightBlack"] = ReadableTerminalColor(theme.Muted, theme, 3.0, 0.60, "#709080");
        scheme["brightRed"] = ReadableTerminalColor(theme.Urgent, theme, 4.0, 0.82, "#DCA3A3");
        scheme["brightGreen"] = ReadableTerminalColor(theme.Charging, theme, 4.0, 0.82, "#72D5A3");
        scheme["brightYellow"] = ReadableTerminalColor(theme.Critical, theme, 4.0, 0.82, "#F0DFAF");
        scheme["brightBlue"] = ReadableTerminalColor(theme.Focus, theme, 4.0, 0.82, "#94BFF3");
        scheme["brightPurple"] = ReadableTerminalColor(theme.Active, theme, 4.0, 0.82, "#EC93D3");
        scheme["brightCyan"] = ReadableTerminalColor(theme.Hover, theme, 4.5, 0.90, "#93E0E3");
        scheme["brightWhite"] = theme.Foreground;
        schemes.Add(scheme);
        root["schemes"] = schemes.ToArray();

        List<object> uiThemes = GetList(root, "themes")
            .Where(raw => !GetString(AsDictionary(raw), "name")
                .StartsWith("WGDot ", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var window = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        window["applicationTheme"] = IsLightHexColor(theme.Background) ? "light" : "dark";
        window["useMica"] = false;
        var tab = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        tab["background"] = "terminalBackground";
        tab["unfocusedBackground"] = theme.Background;
        var tabRow = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        tabRow["background"] = theme.Background;
        tabRow["unfocusedBackground"] = theme.Background;
        var uiTheme = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        uiTheme["name"] = uiThemeName;
        uiTheme["window"] = window;
        uiTheme["tab"] = tab;
        uiTheme["tabRow"] = tabRow;
        uiThemes.Add(uiTheme);
        root["themes"] = uiThemes.ToArray();
        root["theme"] = uiThemeName;

        WriteTextAtomic(path, Json.Serialize(root) + Environment.NewLine);
        return true;
    }

    static void SignalIdleInhibitorStop()
    {
        try
        {
            using (var stop = System.Threading.EventWaitHandle.OpenExisting(IdleInhibitorStopEventName))
                stop.Set();
        }
        catch (System.Threading.WaitHandleCannotBeOpenedException) { }
    }

    static int BarAutoHideToggle()
    {
        string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string yasbPath = Path.Combine(profile, ".config", "yasb", "config.yaml");
        string glazePath = Path.Combine(profile, ".glzr", "glazewm", "config.yaml");

        if (!File.Exists(yasbPath))
            throw new Exception("YASB config was not found: " + yasbPath);
        if (!File.Exists(glazePath))
            throw new Exception("GlazeWM config was not found: " + glazePath);

        string yasbOriginal = File.ReadAllText(yasbPath);
        string glazeOriginal = File.ReadAllText(glazePath);

        MatchCollection autoMatches = Regex.Matches(
            yasbOriginal,
            @"(?m)^(\s*)auto_hide:\s*(true|false)\s*$",
            RegexOptions.IgnoreCase);
        if (autoMatches.Count != 1)
            throw new Exception(
                "Expected exactly one YASB auto_hide setting, found " +
                autoMatches.Count.ToString(CultureInfo.InvariantCulture) + ".");

        bool currentAutoHide = String.Equals(
            autoMatches[0].Groups[2].Value,
            "true",
            StringComparison.OrdinalIgnoreCase);
        bool enableAutoHide = !currentAutoHide;

        MatchCollection topGapMatches = Regex.Matches(
            glazeOriginal,
            @"(?m)^(\s*)top:\s*""(5|35)px""\s*$");
        if (topGapMatches.Count != 1)
            throw new Exception(
                "Expected exactly one GlazeWM 5/35 px top gap, found " +
                topGapMatches.Count.ToString(CultureInfo.InvariantCulture) + ".");

        string yasbNext = Regex.Replace(
            yasbOriginal,
            @"(?m)^(\s*)auto_hide:\s*(true|false)\s*$",
            m => m.Groups[1].Value + "auto_hide: " + (enableAutoHide ? "true" : "false"));

        string glazeNext = Regex.Replace(
            glazeOriginal,
            @"(?m)^(\s*)top:\s*""(5|35)px""\s*$",
            m => m.Groups[1].Value + "top: \"" + (enableAutoHide ? "5" : "35") + "px\"");

        try
        {
            WriteTextAtomic(yasbPath, yasbNext);
            WriteTextAtomic(glazePath, glazeNext);

            ProcResult yasbReload = Run("yasbc.exe", "reload -s", null);
            if (yasbReload.ExitCode != 0)
                throw new Exception(
                    "YASB reload failed: " +
                    LastUsefulLine(yasbReload.StdErr + "\n" + yasbReload.StdOut));

            ProcResult glazeReload = Run(RequireGlazeWmExe(), "command wm-reload-config", null);
            if (glazeReload.ExitCode != 0)
                throw new Exception(
                    "GlazeWM reload failed: " +
                    LastUsefulLine(glazeReload.StdErr + "\n" + glazeReload.StdOut));
            // GlazeWM reload clears active binding modes upstream.
            WriteTrackedGlazeBindingMode("");
        }
        catch
        {
            WriteTextAtomic(yasbPath, yasbOriginal);
            WriteTextAtomic(glazePath, glazeOriginal);
            try { Run("yasbc.exe", "reload -s", null); } catch { }
            try { Run("glazewm.exe", "command wm-reload-config", null); } catch { }
            WriteTrackedGlazeBindingMode("");
            throw;
        }

        Console.WriteLine(
            "YASB auto-hide " + (enableAutoHide ? "enabled" : "disabled") +
            "; GlazeWM top gap set to " + (enableAutoHide ? "5px" : "35px") + ".");
        Console.WriteLine("YASB and GlazeWM reloaded.");
        return 0;
    }

    static int RawAccelStartup()
    {
        // RawAccel ships writer.exe specifically to apply settings.json
        // without keeping the GUI resident. Prefer that headless startup path
        // so the login action cannot strand an inaccessible taskbar window.
        if (TryRunRawAccelStartupWriter())
            return 0;

        // First-run/incomplete installations may not have both writer.exe and
        // settings.json yet. Let the GUI initialize once, then close it fully.
        using (Process started = StartRawAccelGuiProcess(true))
        {
            CompleteRawAccelGuiStartupAndClose(started);
        }

        return 0;
    }

    static int RawAccelToggle()
    {
        Process[] running = Process.GetProcessesByName("rawaccel");
        if (running.Length > 0)
        {
            var failures = new List<string>();
            foreach (Process process in running)
            {
                try
                {
                    process.Kill();
                }
                catch (Exception ex)
                {
                    failures.Add(process.Id.ToString(CultureInfo.InvariantCulture) + ": " + ex.Message);
                }
                finally
                {
                    process.Dispose();
                }
            }

            if (failures.Count > 0)
                throw new Exception("Failed to close RawAccel GUI process(es): " + String.Join("; ", failures.ToArray()));

            return 0;
        }

        System.Windows.Forms.Screen targetScreen = CurrentInteractionScreen();
        using (Process started = StartRawAccelGuiProcess())
        {
            SizeRawAccelHotkeyWindow(started, targetScreen);
        }

        return 0;
    }

    sealed class WindowAuditRow
    {
        public string ProcessName;
        public int ProcessId;
        public string Title;
        public string Executable;
    }

    static int WindowAudit()
    {
        var rows = new List<WindowAuditRow>();

        EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
        {
            if (!IsWindowVisible(hWnd) || IsDwmCloaked(hWnd))
                return true;

            int titleLength = GetWindowTextLength(hWnd);
            if (titleLength <= 0)
                return true;

            var title = new StringBuilder(titleLength + 1);
            GetWindowText(hWnd, title, title.Capacity);
            string titleText = title.ToString().Trim();
            if (String.IsNullOrWhiteSpace(titleText))
                return true;

            uint processId;
            GetWindowThreadProcessId(hWnd, out processId);
            if (processId == 0)
                return true;

            try
            {
                using (Process process = Process.GetProcessById((int)processId))
                {
                    string executable = "";
                    try
                    {
                        executable = process.MainModule == null
                            ? ""
                            : process.MainModule.FileName;
                    }
                    catch
                    {
                    }

                    rows.Add(new WindowAuditRow
                    {
                        ProcessName = process.ProcessName ?? "",
                        ProcessId = (int)processId,
                        Title = titleText,
                        Executable = executable
                    });
                }
            }
            catch
            {
            }

            return true;
        }, IntPtr.Zero);

        rows = rows
            .OrderBy(x => x.ProcessName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();

        Console.WriteLine("Visible top-level windows for GlazeWM rule matching");
        Console.WriteLine("GlazeWM window_process should match PROCESS, not the WinGet package ID.");
        Console.WriteLine();

        foreach (WindowAuditRow row in rows)
        {
            Console.WriteLine(
                "PROCESS: " + row.ProcessName +
                "    PID: " + row.ProcessId.ToString(CultureInfo.InvariantCulture));
            Console.WriteLine("TITLE:   " + row.Title);
            if (!String.IsNullOrWhiteSpace(row.Executable))
                Console.WriteLine("EXE:     " + row.Executable);
            Console.WriteLine();
        }

        return 0;
    }

    static void SignalMouseModeHookStop()
    {
        try
        {
            using (var stop = System.Threading.EventWaitHandle.OpenExisting(MouseModeStopEventName))
                stop.Set();
        }
        catch (System.Threading.WaitHandleCannotBeOpenedException)
        {
        }
    }

    static bool NamedMutexExists(string name)
    {
        try
        {
            using (System.Threading.Mutex mutex = System.Threading.Mutex.OpenExisting(name))
                return true;
        }
        catch (System.Threading.WaitHandleCannotBeOpenedException)
        {
            return false;
        }
    }

    static void WriteTrackedGlazeBindingMode(string mode)
    {
        var state = new Dictionary<string, object>();
        state["mode"] = (mode ?? "").Trim().ToLowerInvariant();
        state["updatedAt"] = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
        WriteJson(GlazeBindingModeStatePath, state);
    }

    static string ReadTrackedGlazeBindingMode()
    {
        Dictionary<string, object> state = ReadJson(GlazeBindingModeStatePath);
        return state == null ? "" : GetString(state, "mode").Trim().ToLowerInvariant();
    }

    static string GetActiveGlazeWmBindingMode()
    {
        ProcResult result = Run(RequireGlazeWmExe(), "query binding-modes", null);
        Dictionary<string, object> response =
            RequireGlazeWmSuccess(result, "GlazeWM binding-mode query");

        object dataObject;
        if (!response.TryGetValue("data", out dataObject) || dataObject == null)
            throw new Exception("GlazeWM binding-mode query returned no data.");

        Dictionary<string, object> data = AsDictionary(dataObject);
        object modesObject;
        if (!data.TryGetValue("bindingModes", out modesObject) || modesObject == null)
            throw new Exception("GlazeWM binding-mode query returned no bindingModes list.");

        IEnumerable modes = modesObject as IEnumerable;
        if (modes == null)
            throw new Exception("GlazeWM binding-mode query returned invalid bindingModes data.");

        foreach (object modeObject in modes)
        {
            Dictionary<string, object> mode = AsDictionary(modeObject);
            object modeName;
            if (mode.TryGetValue("name", out modeName))
                return Convert.ToString(modeName) ?? "";
        }

        return "";
    }

    static bool TryGetActiveGlazeWmBindingMode(out string activeMode)
    {
        // GlazeWM's query returns the full active BindingModeConfig including
        // every keybinding. Large modes can make the CLI IPC client fail to
        // receive that response even though command IPC remains healthy.
        // Retry transient failures, then let toggle logic use command behavior
        // to distinguish "same mode" from "different active mode".
        for (int i = 0; i < 5; i++)
        {
            try
            {
                activeMode = GetActiveGlazeWmBindingMode();
                return true;
            }
            catch
            {
                if (i < 4)
                    System.Threading.Thread.Sleep(50);
            }
        }

        activeMode = "";
        return false;
    }

    static void SetGlazeWmBindingMode(string name, bool enabled)
    {
        string verb = enabled ? "wm-enable-binding-mode" : "wm-disable-binding-mode";
        ProcResult result = Run(
            RequireGlazeWmExe(),
            "command " + verb + " --name " + Q(name),
            null);
        RequireGlazeWmSuccess(
            result,
            "GlazeWM binding mode " + (enabled ? "enable" : "disable") + " '" + name + "'");

        if (enabled)
        {
            WriteTrackedGlazeBindingMode(name);
        }
        else if (String.Equals(
                     ReadTrackedGlazeBindingMode(),
                     name,
                     StringComparison.OrdinalIgnoreCase))
        {
            WriteTrackedGlazeBindingMode("");
        }
    }

    static void RetireLegacyMouseMode(bool disableBindingMode)
    {
        SignalMouseModeHookStop();

        if (!disableBindingMode)
            return;

        try
        {
            SetGlazeWmBindingMode("mouse", false);
        }
        catch
        {
            if (String.Equals(
                    ReadTrackedGlazeBindingMode(),
                    "mouse",
                    StringComparison.OrdinalIgnoreCase))
                WriteTrackedGlazeBindingMode("");
        }
    }

    static void ShowWgdotNotification(string title, string message)
    {
        try
        {
            using (var notification = new System.Windows.Forms.NotifyIcon())
            {
                notification.Icon = SystemIcons.Application;
                notification.Visible = true;
                notification.BalloonTipTitle = title;
                notification.BalloonTipText = message;
                notification.BalloonTipIcon = System.Windows.Forms.ToolTipIcon.Info;
                notification.ShowBalloonTip(2500);
                System.Threading.Thread.Sleep(2750);
                notification.Visible = false;
            }
        }
        catch
        {
            // Notification failure must never undo a successful desktop action.
        }
    }

    static int GlazeWmWindowBehaviorToggle()
    {
        string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string glazePath = Path.Combine(profile, ".glzr", "glazewm", "config.yaml");
        if (!File.Exists(glazePath))
            throw new Exception("GlazeWM config was not found: " + glazePath);

        string original = File.ReadAllText(glazePath);
        MatchCollection behaviorMatches = Regex.Matches(
            original,
            @"(?m)^window_behavior:\s*$");
        if (behaviorMatches.Count != 1)
            throw new Exception(
                "Expected exactly one GlazeWM window_behavior block, found " +
                behaviorMatches.Count.ToString(CultureInfo.InvariantCulture) + ".");

        MatchCollection stateMatches = Regex.Matches(
            original,
            @"(?m)^\s{2}initial_state:\s*""(tiling|floating)""\s*$",
            RegexOptions.IgnoreCase);
        if (stateMatches.Count != 1 || stateMatches[0].Index < behaviorMatches[0].Index)
            throw new Exception(
                "Expected exactly one GlazeWM window_behavior.initial_state set to tiling or floating.");

        Match stateMatch = stateMatches[0];
        Group stateGroup = stateMatch.Groups[1];
        string current = stateGroup.Value.ToLowerInvariant();
        string nextState = current == "tiling" ? "floating" : "tiling";
        string next =
            original.Substring(0, stateGroup.Index) +
            nextState +
            original.Substring(stateGroup.Index + stateGroup.Length);

        try
        {
            WriteTextAtomic(glazePath, next);
            ProcResult reload = Run(RequireGlazeWmExe(), "command wm-reload-config", null);
            RequireGlazeWmSuccess(reload, "GlazeWM config reload");
            // GlazeWM reload clears active binding modes upstream.
            WriteTrackedGlazeBindingMode("");
        }
        catch
        {
            WriteTextAtomic(glazePath, original);
            try
            {
                Run(RequireGlazeWmExe(), "command wm-reload-config", null);
            }
            catch { }
            WriteTrackedGlazeBindingMode("");
            throw;
        }

        string summary = "initial_state: \"" + nextState + "\"";
        Console.WriteLine("GlazeWM window_behavior " + summary);
        ShowWgdotNotification("GlazeWM window_behavior", summary);
        return 0;
    }

    static int GlazeWmBindingModeToggleFromArgs(string[] args)
    {
        if (args.Length != 1 ||
            !(String.Equals(args[0], "noalt", StringComparison.OrdinalIgnoreCase) ||
              String.Equals(args[0], "vm", StringComparison.OrdinalIgnoreCase)))
            throw new Exception("glazewm-binding-mode-toggle requires exactly one target: noalt or vm.");

        string mode = args[0].ToLowerInvariant();
        string activeMode;
        if (TryGetActiveGlazeWmBindingMode(out activeMode))
            WriteTrackedGlazeBindingMode(activeMode);
        else
            activeMode = ReadTrackedGlazeBindingMode();

        if (String.Equals(activeMode, mode, StringComparison.OrdinalIgnoreCase))
        {
            SetGlazeWmBindingMode(mode, false);
            return 0;
        }

        RetireLegacyMouseMode(
            String.Equals(activeMode, "mouse", StringComparison.OrdinalIgnoreCase) ||
            NamedMutexExists(MouseModeMutexName));

        SetGlazeWmBindingMode(mode, true);
        return 0;
    }

    static int GlazeWmBindingModeSetFromArgs(string[] args)
    {
        if (args.Length != 1)
            throw new Exception("glazewm-binding-mode-set requires exactly one target: normal, noalt, or vm.");

        string mode = args[0].Trim().ToLowerInvariant();
        if (!(mode == "normal" || mode == "noalt" || mode == "vm"))
            throw new Exception("glazewm-binding-mode-set requires exactly one target: normal, noalt, or vm.");

        string tracked = ReadTrackedGlazeBindingMode();

        if (mode == "normal")
        {
            bool legacyMouse =
                String.Equals(tracked, "mouse", StringComparison.OrdinalIgnoreCase) ||
                NamedMutexExists(MouseModeMutexName);
            RetireLegacyMouseMode(legacyMouse);

            if (!legacyMouse)
            {
                if (String.Equals(tracked, "noalt", StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(tracked, "vm", StringComparison.OrdinalIgnoreCase))
                    SetGlazeWmBindingMode(tracked, false);
                else
                {
                    SetGlazeWmBindingMode("noalt", false);
                    SetGlazeWmBindingMode("vm", false);
                }
            }

            WriteTrackedGlazeBindingMode("");
            return 0;
        }

        RetireLegacyMouseMode(
            String.Equals(tracked, "mouse", StringComparison.OrdinalIgnoreCase) ||
            NamedMutexExists(MouseModeMutexName));

        SetGlazeWmBindingMode(mode, true);
        return 0;
    }

    static Dictionary<string, object> RequireGlazeWmSuccess(
        ProcResult result,
        string operation)
    {
        if (result == null)
            throw new Exception(operation + " failed: no GlazeWM process result.");

        if (result.ExitCode != 0)
        {
            string detail = LastUsefulLine((result.StdErr ?? "") + "\n" + (result.StdOut ?? ""));
            throw new Exception(
                operation + " failed with exit " +
                result.ExitCode.ToString(CultureInfo.InvariantCulture) +
                (String.IsNullOrWhiteSpace(detail) ? "." : ": " + detail));
        }

        if (String.IsNullOrWhiteSpace(result.StdOut))
            throw new Exception(operation + " failed: GlazeWM returned no IPC response.");

        Dictionary<string, object> response;
        try
        {
            response = AsDictionary(Json.DeserializeObject(result.StdOut.Trim()));
        }
        catch (Exception ex)
        {
            throw new Exception(operation + " failed: invalid GlazeWM IPC JSON: " + ex.Message);
        }

        object rawSuccess;
        if (!response.TryGetValue("success", out rawSuccess) || !(rawSuccess is bool))
            throw new Exception(operation + " failed: GlazeWM IPC response is missing a boolean success field.");

        if (!(bool)rawSuccess)
        {
            string error = GetString(response, "error");
            if (String.IsNullOrWhiteSpace(error))
                error = GetString(response, "clientMessage");
            if (String.IsNullOrWhiteSpace(error))
                error = "GlazeWM rejected the request.";
            throw new Exception(operation + " failed: " + error);
        }

        return response;
    }

    static void SignalSuperLTestStop()
    {
        try
        {
            using (var stop = System.Threading.EventWaitHandle.OpenExisting(SuperLTestStopEventName))
                stop.Set();
        }
        catch (System.Threading.WaitHandleCannotBeOpenedException)
        {
        }
    }


    static IntPtr FindTopLevelWindowByExactTitle(string title)
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
        {
            int length = GetWindowTextLength(hWnd);
            if (length <= 0) return true;

            var text = new StringBuilder(length + 1);
            GetWindowText(hWnd, text, text.Capacity);
            if (!String.Equals(text.ToString(), title, StringComparison.Ordinal))
                return true;

            found = hWnd;
            return false;
        }, IntPtr.Zero);
        return found;
    }

    static bool IsDwmCloaked(IntPtr hWnd)
    {
        int cloaked;
        return hWnd != IntPtr.Zero &&
            DwmGetWindowAttribute(hWnd, DwmwaCloaked, out cloaked, sizeof(int)) == 0 &&
            cloaked != 0;
    }

    static string CurrentCursorThemeId()
    {
        Dictionary<string, object> state = ReadJson(CursorStatePath);
        string id = state == null ? "" : GetString(state, "id");
        if (CursorThemeLabels.ContainsKey(id)) return id;

        InstallationSelection selection = ReadInstallationSelection();
        if (selection != null && selection.Tweaks != null &&
            selection.Tweaks.Contains("oops-all-links-cursor", StringComparer.OrdinalIgnoreCase))
            return "oops-all-links";

        return "bibata-modern-ice";
    }

    static void WriteCursorState(string id)
    {
        var state = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        state["id"] = id;
        state["label"] = CursorThemeLabels.ContainsKey(id) ? CursorThemeLabels[id] : id;
        state["appliedAt"] = DateTime.UtcNow.ToString("o");
        WriteJson(CursorStatePath, state);
    }

    static int CursorManagerFromArgs(string[] args)
    {
        if (args == null || args.Length == 0) return CursorManager();
        if (args.Length != 1)
        {
            Console.Error.WriteLine("Usage: wgdot cursor [cursor-id]");
            return 2;
        }
        return ApplyCursorTheme(args[0]);
    }

    static int CursorManager()
    {
        while (true)
        {
            string current = CurrentCursorThemeId();
            var items = new List<string>();
            foreach (string id in CursorThemeIds)
            {
                bool active = String.Equals(id, current, StringComparison.OrdinalIgnoreCase);
                items.Add((active ? "* " : "  ") + CursorThemeLabels[id]);
            }
            items.Add("Back");

            int currentIndex = Array.FindIndex(
                CursorThemeIds,
                x => String.Equals(x, current, StringComparison.OrdinalIgnoreCase));
            if (currentIndex < 0) currentIndex = 0;

            int choice = ReadSingleChoice(
                "Cursor themes - Awtarchy Bibata variants + Oops",
                items,
                currentIndex);
            if (choice < 0 || choice >= CursorThemeIds.Length) return 0;
            ApplyCursorTheme(CursorThemeIds[choice]);
        }
    }

    static Dictionary<string, string> ParseCursorInfStrings(string infPath)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        bool inStrings = false;
        foreach (string rawLine in File.ReadAllLines(infPath))
        {
            string line = rawLine.Trim();
            if (line.StartsWith("[", StringComparison.Ordinal) &&
                line.EndsWith("]", StringComparison.Ordinal))
            {
                inStrings = String.Equals(line, "[Strings]", StringComparison.OrdinalIgnoreCase);
                continue;
            }
            if (!inStrings || line.Length == 0 || line.StartsWith(";", StringComparison.Ordinal))
                continue;

            int equals = line.IndexOf('=');
            if (equals <= 0) continue;
            string key = line.Substring(0, equals).Trim();
            string value = line.Substring(equals + 1).Trim();
            if (value.Length >= 2 && value[0] == '"' && value[value.Length - 1] == '"')
                value = value.Substring(1, value.Length - 2);
            if (!String.IsNullOrWhiteSpace(key) && !String.IsNullOrWhiteSpace(value))
                values[key] = value;
        }
        return values;
    }

    static string EnsureBibataCursorFiles(string cursorId)
    {
        string assetStem;
        if (!BibataCursorAssets.TryGetValue(cursorId, out assetStem))
            throw new Exception("Unknown Bibata cursor id: " + cursorId);

        string regularDirectoryName = assetStem + "-Regular-Windows";
        string cursorRoot = Path.Combine(InstallRoot, "cursors");
        string destination = Path.Combine(cursorRoot, regularDirectoryName);
        if (File.Exists(Path.Combine(destination, "install.inf"))) return destination;

        Directory.CreateDirectory(cursorRoot);
        var package = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        package["name"] = assetStem + " cursor";
        package["fallbackGitHubRepo"] = "ful1e5/Bibata_Cursor";
        package["fallbackAssetRegex"] = "^" + Regex.Escape(assetStem + "-Windows.zip") + "$";

        string assetName;
        string zipPath = DownloadOfficialGitHubPackageAsset(package, out assetName);
        using (FileStream stream = File.OpenRead(zipPath))
        {
            if (stream.ReadByte() != 0x50 || stream.ReadByte() != 0x4B)
                throw new Exception("Bibata release asset was not a valid ZIP archive.");
        }

        string extractRoot = Path.Combine(CacheRoot, "bibata-cursor-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(extractRoot);
        try
        {
            ExtractZipToDirectorySafe(zipPath, extractRoot);
            string extracted = Path.Combine(extractRoot, regularDirectoryName);
            if (!Directory.Exists(extracted) ||
                !File.Exists(Path.Combine(extracted, "install.inf")))
                throw new Exception("Bibata archive is missing the expected regular Windows cursor directory.");
            if (Directory.Exists(destination)) Directory.Delete(destination, true);
            Directory.Move(extracted, destination);
        }
        finally { SafeDeleteDirectory(extractRoot); }

        return destination;
    }

    static int ApplyBibataCursor(string cursorId)
    {
        const string snapshotId = "bibata-cursor-theme";
        RestoreRegistryOriginals("oops-all-links-cursor");
        RestoreRegistryOriginals(snapshotId);

        string themeDir = EnsureBibataCursorFiles(cursorId);
        Dictionary<string, string> inf =
            ParseCursorInfStrings(Path.Combine(themeDir, "install.inf"));

        string[,] mappings = new string[,]
        {
            { "Arrow", "pointer" }, { "Help", "help" }, { "AppStarting", "work" },
            { "Wait", "busy" }, { "Crosshair", "cross" }, { "precisionhair", "cross" },
            { "IBeam", "text" }, { "NWPen", "handwriting" }, { "No", "unavailable" },
            { "SizeNS", "vert" }, { "SizeWE", "horz" }, { "SizeNWSE", "dgn1" },
            { "SizeNESW", "dgn2" }, { "Grab", "move" }, { "SizeAll", "move" },
            { "UpArrow", "alternate" }, { "Hand", "link" }, { "Pin", "pin" },
            { "Person", "person" }, { "Pan", "pan" }, { "Grabbing", "grabbing" },
            { "Zoom-in", "zoom-in" }, { "Zoom-out", "zoom-out" }
        };

        var variables = new[]
        {
            "pointer", "help", "work", "busy", "cross", "text", "handwriting",
            "unavailable", "vert", "horz", "dgn1", "dgn2", "move", "alternate",
            "link", "pin", "person", "pan", "grabbing", "zoom-in", "zoom-out"
        };

        for (int i = 0; i < mappings.GetLength(0); i++)
        {
            string fileName;
            if (!inf.TryGetValue(mappings[i, 1], out fileName) ||
                String.IsNullOrWhiteSpace(fileName))
                throw new Exception("Bibata install.inf is missing cursor mapping '" + mappings[i, 1] + "'.");
            string path = Path.Combine(themeDir, fileName);
            if (!File.Exists(path))
                throw new Exception("Bibata cursor archive is missing expected file: " + fileName);
            SetRegistryValueWithSnapshot(
                snapshotId, "HKCU", @"Control Panel\Cursors",
                mappings[i, 0], path, RegistryValueKind.String);
        }

        var schemePaths = new List<string>();
        foreach (string variable in variables)
        {
            string fileName;
            if (!inf.TryGetValue(variable, out fileName) || String.IsNullOrWhiteSpace(fileName))
                throw new Exception("Bibata install.inf is missing scheme mapping '" + variable + "'.");
            schemePaths.Add(Path.Combine(themeDir, fileName));
        }

        string schemeName;
        if (!inf.TryGetValue("SCHEME_NAME", out schemeName) || String.IsNullOrWhiteSpace(schemeName))
            schemeName = CursorThemeLabels[cursorId];

        SetRegistryValueWithSnapshot(
            snapshotId, "HKCU", @"Control Panel\Cursors",
            "", schemeName, RegistryValueKind.String);
        SetRegistryValueWithSnapshot(
            snapshotId, "HKCU", @"Control Panel\Cursors\Schemes",
            schemeName, String.Join(",", schemePaths.ToArray()), RegistryValueKind.String);

        SystemParametersInfo(0x0057, 0, IntPtr.Zero, 0x01 | 0x02);
        WriteCursorState(cursorId);
        Console.WriteLine("Cursor theme applied: " + CursorThemeLabels[cursorId]);
        return 0;
    }

    static int ApplyCursorTheme(string requestedId)
    {
        string id = (requestedId ?? "").Trim().Replace("_", "-").ToLowerInvariant();
        if (id == "default") id = "windows-default";
        if (!CursorThemeLabels.ContainsKey(id))
        {
            Console.Error.WriteLine("Unknown cursor theme: " + requestedId);
            Console.Error.WriteLine("Run 'wgdot cursor' to choose a supported cursor theme.");
            return 2;
        }

        if (id == "windows-default")
        {
            RestoreRegistryOriginals("bibata-cursor-theme");
            RestoreRegistryOriginals("oops-all-links-cursor");
            SystemParametersInfo(0x0057, 0, IntPtr.Zero, 0x01 | 0x02);
            WriteCursorState(id);
            Console.WriteLine("Cursor registry values restored to their pre-WGDot state.");
            return 0;
        }
        if (id == "oops-all-links")
        {
            ApplyOopsCursor(true);
            return 0;
        }
        return ApplyBibataCursor(id);
    }

    static void EnsureCursorTheme()
    {
        if (ApplyCursorTheme(CurrentCursorThemeId()) != 0)
            throw new Exception("Failed to apply the remembered cursor theme.");
    }

    static void SignalDesktopWorkerStop()
    {
        try
        {
            using (var stop = System.Threading.EventWaitHandle.OpenExisting(DesktopWorkerStopEventName))
                stop.Set();
        }
        catch (System.Threading.WaitHandleCannotBeOpenedException)
        {
        }
    }

    static string FindRegisteredAppPath(string fileName)
    {
        string subKey = @"Software\Microsoft\Windows\CurrentVersion\App Paths\" + fileName;
        foreach (RegistryKey root in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            try
            {
                using (RegistryKey key = root.OpenSubKey(subKey, false))
                {
                    if (key == null) continue;
                    string registered = Convert.ToString(key.GetValue(null, ""));
                    if (!String.IsNullOrWhiteSpace(registered) && File.Exists(registered))
                        return registered;
                }
            }
            catch
            {
            }
        }
        return "";
    }

    static void ApplyCleanTaskbar(bool enable)
    {
        const string id = "clean-taskbar-items";
        if (!enable)
        {
            RestoreRegistryOriginals(id);
            return;
        }

        SetRegistryValueWithSnapshot(id, "HKCU",
            @"Software\Microsoft\Windows\CurrentVersion\Search",
            "SearchboxTaskbarMode", 0, RegistryValueKind.DWord);
        Console.WriteLine("Taskbar Search hidden.");
        SetRegistryValueWithSnapshot(id, "HKCU",
            @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
            "ShowTaskViewButton", 0, RegistryValueKind.DWord);
        const string advancedPath =
            @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
        try
        {
            SetRegistryValueWithSnapshot(
                id,
                "HKCU",
                advancedPath,
                "TaskbarDa",
                0,
                RegistryValueKind.DWord);
        }
        catch (UnauthorizedAccessException)
        {
            // Some current Windows builds protect TaskbarDa even though the
            // surrounding Explorer\Advanced values remain writable. The
            // failed write made no mutation, so do not retain a rollback
            // snapshot for that value. Use Microsoft's machine policy for
            // Widgets as the bounded elevated fallback instead.
            DiscardRegistryOriginalSnapshot(id, "HKCU", advancedPath, "TaskbarDa");

            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine(
                "Windows protected the TaskbarDa Widgets value; " +
                "using the supported Widgets policy fallback.");
            Console.ResetColor();

            const string widgetsPolicyPath =
                @"SOFTWARE\Policies\Microsoft\Dsh";
            const string widgetsPolicyName = "AllowNewsAndInterests";

            try
            {
                SetRegistryValueWithSnapshot(
                    id,
                    "HKLM",
                    widgetsPolicyPath,
                    widgetsPolicyName,
                    0,
                    RegistryValueKind.DWord);
                Console.WriteLine("Taskbar Widgets hidden through Windows policy.");
            }
            catch (UnauthorizedAccessException)
            {
                // A domain, MDM policy, security product, or Windows build can
                // protect both the user setting and the machine policy key.
                // Neither failed write mutated the registry. Do not claim
                // rollback ownership for the machine policy, and do not fail
                // the entire software reconciliation over this one cosmetic
                // taskbar item. Continue applying the other cleanup values.
                DiscardRegistryOriginalSnapshot(
                    id,
                    "HKLM",
                    widgetsPolicyPath,
                    widgetsPolicyName);

                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine(
                    "Windows also protected the Widgets machine policy. " +
                    "Widgets were left unchanged; the remaining taskbar cleanup will continue.");
                Console.ResetColor();
            }
        }
        SetRegistryValueWithSnapshot(id, "HKCU",
            @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
            "TaskbarMn", 0, RegistryValueKind.DWord);
        SetRegistryValueWithSnapshot(id, "HKCU",
            @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
            "ShowCopilotButton", 0, RegistryValueKind.DWord);
    }

    static void ApplyPrintScreenSnipping(bool enable)
    {
        const string id = "disable-printscreen-snipping";
        if (!enable)
        {
            RestoreRegistryOriginals(id);
            return;
        }

        SetRegistryValueWithSnapshot(id, "HKCU",
            @"Control Panel\Keyboard",
            "PrintScreenKeyForSnippingEnabled", 0, RegistryValueKind.DWord);
    }

    static void ApplyPointerPrecision(bool enable)
    {
        const string id = "disable-enhanced-pointer-precision";
        if (!enable)
        {
            RestoreRegistryOriginals(id);
            return;
        }

        SetRegistryValueWithSnapshot(id, "HKCU", @"Control Panel\Mouse", "MouseSpeed", "0", RegistryValueKind.String);
        SetRegistryValueWithSnapshot(id, "HKCU", @"Control Panel\Mouse", "MouseThreshold1", "0", RegistryValueKind.String);
        SetRegistryValueWithSnapshot(id, "HKCU", @"Control Panel\Mouse", "MouseThreshold2", "0", RegistryValueKind.String);
    }

    static void ApplyCommunicationsDucking(bool enable)
    {
        const string id = "communications-do-nothing";
        if (!enable)
        {
            RestoreRegistryOriginals(id);
            return;
        }

        SetRegistryValueWithSnapshot(id, "HKCU",
            @"Software\Microsoft\Multimedia\Audio",
            "UserDuckingPreference", 3, RegistryValueKind.DWord);
    }

    static int MigrateLegacyWindowsShellHotkeys(bool allowElevation)
    {
        const string id = "disable-windows-shell-hotkeys";
        const string legacyPath =
            @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer";
        const string legacyName = "NoWinKeys";

        Dictionary<string, object> original =
            GetRegistryOriginal(id, "HKCU", legacyPath, legacyName);
        if (original == null)
            return 0;

        object currentValue = null;
        bool currentExists = false;
        using (RegistryKey key = Registry.CurrentUser.OpenSubKey(legacyPath, false))
        {
            if (key != null)
            {
                currentExists = key.GetValueNames()
                    .Any(x => String.Equals(x, legacyName, StringComparison.OrdinalIgnoreCase));
                if (currentExists)
                    currentValue = key.GetValue(
                        legacyName,
                        null,
                        RegistryValueOptions.DoNotExpandEnvironmentNames);
            }
        }

        // WGDot's retired implementation wrote exactly DWORD 1. If the value
        // is already gone, just retire the stale ownership snapshot. If it was
        // changed to anything else, preserve the user's newer value and also
        // relinquish WGDot's old ownership instead of overwriting it.
        int currentDword = -1;
        bool isOldManagedValue =
            currentExists &&
            currentValue != null &&
            Int32.TryParse(
                Convert.ToString(currentValue, CultureInfo.InvariantCulture),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out currentDword) &&
            currentDword == 1;

        if (!isOldManagedValue)
        {
            DiscardRegistryOriginalSnapshot(id, "HKCU", legacyPath, legacyName);
            if (currentExists)
                Console.WriteLine("Preserved user-modified legacy NoWinKeys value and retired old WGDot ownership.");
            return 0;
        }

        // The legacy Policies\Explorer key is protected on the Windows build
        // where WGDot originally created NoWinKeys. Once ownership and the
        // exact old value are proven, elevate before opening it for write
        // instead of relying on the registry API's inconsistent access-denied
        // exception type.
        if (!IsAdministrator())
        {
            if (!allowElevation)
                throw new UnauthorizedAccessException(
                    "Administrator approval is required to restore the retired WGDot NoWinKeys policy.");

            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("Removing WGDot's retired NoWinKeys policy requires administrator approval.");
            Console.ResetColor();
            RunElevatedSelf("migrate-legacy-hotkeys");
            return 0;
        }

        try
        {
            using (RegistryKey key = OpenRegistryKeyForValueWrite("HKCU", legacyPath))
            {
                if (key == null)
                    throw new UnauthorizedAccessException(
                        "Registry access denied: HKCU\\\\" + legacyPath + "\\\\" + legacyName);

                if (!GetBool(original, "exists"))
                {
                    key.DeleteValue(legacyName, false);
                }
                else
                {
                    RegistryValueKind kind;
                    if (!Enum.TryParse(GetString(original, "kind"), out kind))
                        kind = RegistryValueKind.DWord;

                    string text = GetString(original, "value");
                    object value = text;
                    if (kind == RegistryValueKind.DWord)
                    {
                        int number;
                        if (!Int32.TryParse(
                            text,
                            NumberStyles.Integer,
                            CultureInfo.InvariantCulture,
                            out number))
                            throw new Exception("Legacy NoWinKeys snapshot contains an invalid DWORD value.");
                        value = number;
                    }
                    else if (kind == RegistryValueKind.QWord)
                    {
                        long number;
                        if (!Int64.TryParse(
                            text,
                            NumberStyles.Integer,
                            CultureInfo.InvariantCulture,
                            out number))
                            throw new Exception("Legacy NoWinKeys snapshot contains an invalid QWORD value.");
                        value = number;
                    }

                    key.SetValue(legacyName, value, kind);
                }
            }
        }
        catch (UnauthorizedAccessException)
        {
            if (!allowElevation || IsAdministrator())
                throw;

            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("Removing WGDot's retired NoWinKeys policy requires administrator approval.");
            Console.ResetColor();
            RunElevatedSelf("migrate-legacy-hotkeys");
            return 0;
        }

        if (original.ContainsKey("keyExists") && !GetBool(original, "keyExists"))
            DeleteRegistryKeyIfEmpty("HKCU", legacyPath);

        DiscardRegistryOriginalSnapshot(id, "HKCU", legacyPath, legacyName);
        RefreshShellSettings();
        Console.WriteLine("Restored the pre-WGDot NoWinKeys value and retired the legacy policy ownership.");
        Console.WriteLine("Sign out and sign back in if Windows shell shortcuts still reflect the old policy.");
        return 0;
    }

    static void ApplyWindowsShellHotkeysPolicy(bool enable)
    {
        const string id = "disable-windows-shell-hotkeys";
        const string advancedPath =
            @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";

        // Before applying the current selective policy, clean up the exact
        // retired NoWinKeys value only when WGDot has an ownership snapshot.
        MigrateLegacyWindowsShellHotkeys(true);

        if (!enable)
        {
            RestoreRegistryOriginals(id);
            Console.WriteLine("Windows shell hotkey filtering restored to its pre-WGDot values.");
            return;
        }

        // NoWinKeys also disables native Win+V and Win+N, which WGDot reuses
        // for Clipboard History and notification-center helpers.
        RestoreRegistryOriginals(id);
        SetRegistryValueWithSnapshot(
            id,
            "HKCU",
            advancedPath,
            "DisabledHotkeys",
            "ABCDEFGHIJKLMOPQRSTUWXYZ0123456789",
            RegistryValueKind.String);

        Console.WriteLine("Selective Windows shell hotkey filtering enabled for the current user.");
        Console.WriteLine("Win+V and Win+N remain available for WGDot helper surfaces.");
        Console.WriteLine("This remains experimental; some Windows shell shortcuts may ignore DisabledHotkeys.");
    }

    static void ApplySnapAssist(bool enable)
    {
        const string id = "disable-snap-assist";
        if (!enable)
        {
            RestoreRegistryOriginals(id);
            return;
        }

        SetRegistryValueWithSnapshot(id, "HKCU",
            @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
            "SnapAssist", 0, RegistryValueKind.DWord);
        SetRegistryValueWithSnapshot(id, "HKCU",
            @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
            "EnableSnapAssistFlyout", 0, RegistryValueKind.DWord);
        SetRegistryValueWithSnapshot(id, "HKCU",
            @"Control Panel\Desktop",
            "WindowArrangementActive", "0", RegistryValueKind.String);
    }

    static void StartWindowsServiceBestEffort(string serviceName)
    {
        ProcResult start = Run("sc.exe", "start " + Q(serviceName), null);
        if (start.ExitCode == 0 || start.ExitCode == 1056)
            return;

        string output = ((start.StdOut ?? "") + " " + (start.StdErr ?? "")).Trim();
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine(
            "Could not start Windows service '" + serviceName + "'" +
            (String.IsNullOrWhiteSpace(output) ? "." : ": " + output));
        Console.ResetColor();
    }

    static void ApplyAutomaticTimeAndTimeZone(bool enable)
    {
        const string id = "automatic-time-and-timezone";
        const string timeServicePath = @"SYSTEM\CurrentControlSet\Services\W32Time";
        const string timeZoneServicePath = @"SYSTEM\CurrentControlSet\Services\tzautoupdate";
        const string locationPath =
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\location";

        if (!enable)
        {
            RestoreRegistryOriginals(id);
            Console.WriteLine(
                "Automatic time/time-zone settings restored to their pre-WGDot values. " +
                "The current clock and selected time zone are not rolled backward.");
            return;
        }

        // Keep Windows' normal trigger/manual time service available, enable
        // automatic time-zone detection, and allow the Windows Location service
        // that Microsoft requires for automatic time-zone selection.
        SetRegistryValueWithSnapshot(
            id, "HKLM", timeServicePath, "Start", 3, RegistryValueKind.DWord);
        SetRegistryValueWithSnapshot(
            id, "HKLM", timeZoneServicePath, "Start", 3, RegistryValueKind.DWord);
        SetRegistryValueWithSnapshot(
            id, "HKLM", locationPath, "Value", "Allow", RegistryValueKind.String);

        StartWindowsServiceBestEffort("lfsvc");
        StartWindowsServiceBestEffort("tzautoupdate");
        StartWindowsServiceBestEffort("w32time");

        ProcResult sync = Run("w32tm.exe", "/resync /rediscover", null);
        if (sync.ExitCode == 0)
        {
            Console.WriteLine("Windows time resync requested successfully.");
        }
        else
        {
            string detail = ((sync.StdOut ?? "") + " " + (sync.StdErr ?? "")).Trim();
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine(
                "Windows automatic time is enabled, but the immediate resync did not complete" +
                (String.IsNullOrWhiteSpace(detail) ? "." : ": " + detail));
            Console.ResetColor();
        }

        ProcResult zone = Run("tzutil.exe", "/g", null);
        if (zone.ExitCode == 0 && !String.IsNullOrWhiteSpace(zone.StdOut))
            Console.WriteLine("Current Windows time zone: " + zone.StdOut.Trim());

        Console.WriteLine(
            "Automatic time-zone detection is enabled through Windows Location services. " +
            "Windows may update the zone after location resolves.");
    }

    static void ApplyDualBootUtcHardwareClock(bool enable)
    {
        const string id = "dual-boot-utc-hardware-clock";
        const string timeZonePath =
            @"SYSTEM\CurrentControlSet\Control\TimeZoneInformation";

        if (!enable)
        {
            RestoreRegistryOriginals(id);
            Console.WriteLine(
                "Windows hardware-clock interpretation was restored to its pre-WGDot value.");
            return;
        }

        SetRegistryValueWithSnapshot(
            id,
            "HKLM",
            timeZonePath,
            "RealTimeIsUniversal",
            1,
            RegistryValueKind.DWord);

        Console.WriteLine(
            "Windows is configured to interpret the hardware clock as UTC for Linux dual boot.");

        ProcResult sync = Run("w32tm.exe", "/resync /rediscover", null);
        if (sync.ExitCode == 0)
        {
            Console.WriteLine("Windows time resync requested successfully.");
        }
        else
        {
            string detail = ((sync.StdOut ?? "") + " " + (sync.StdErr ?? "")).Trim();
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine(
                "UTC hardware-clock mode is enabled, but the immediate Windows time resync did not complete" +
                (String.IsNullOrWhiteSpace(detail) ? "." : ": " + detail));
            Console.ResetColor();
        }

        Console.WriteLine(
            "This changes only Windows RTC interpretation. Linux configuration is not modified.");
    }

    static void ApplyRemoteAssistance(bool enable)
    {
        const string id = "disable-remote-assistance";
        if (!enable)
        {
            RestoreRegistryOriginals(id);
            return;
        }

        SetRegistryValueWithSnapshot(id, "HKLM",
            @"Software\Policies\Microsoft\Windows NT\Terminal Services",
            "fAllowToGetHelp", 0, RegistryValueKind.DWord);
    }

    static void ApplyWindowsSudo(bool enable)
    {
        const string id = "enable-windows-sudo";
        const string path = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Sudo";

        if (!enable)
        {
            RestoreRegistryOriginals(id);
            Console.WriteLine("Windows sudo setting restored to its pre-WGDot value.");
            return;
        }

        string sudo = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "sudo.exe");
        if (!File.Exists(sudo))
            throw new Exception("Windows sudo is unavailable. It requires Windows 11 24H2 or newer.");

        SetRegistryValueWithSnapshot(
            id,
            "HKLM",
            path,
            "Enabled",
            1,
            RegistryValueKind.DWord);

        Console.WriteLine("Windows sudo enabled in force-new-window mode.");
    }

    static void ApplyReducedVisualEffects(bool enable)
    {
        const string id = "reduce-visual-effects";
        if (!enable)
        {
            RestoreRegistryOriginals(id);
            return;
        }

        SetRegistryValueWithSnapshot(id, "HKCU",
            @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
            "EnableTransparency", 0, RegistryValueKind.DWord);
        SetRegistryValueWithSnapshot(id, "HKCU",
            @"Control Panel\Desktop\WindowMetrics",
            "MinAnimate", "0", RegistryValueKind.String);
    }

    static void ApplyClassicContextMenu(bool enable)
    {
        const string id = "classic-context-menu";
        string clsid = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}";
        string path = clsid + @"\InprocServer32";

        if (!enable)
        {
            RestoreRegistryOriginals(id);
            DeleteRegistryKeyIfOriginallyAbsentAndEmpty(id, "HKCU", path, "");
            DeleteRegistryKeyIfOriginallyAbsentAndEmpty(id, "HKCU", clsid, "");
            Console.WriteLine("Context-menu registry state restored to its pre-WGDot values. Explorer restart/sign-out may be required.");
            return;
        }

        CaptureRegistryOriginal(id, "HKCU", clsid, "");
        SetRegistryValueWithSnapshot(id, "HKCU", path, "", "", RegistryValueKind.String);
        Console.WriteLine("Classic Windows 11 context menu enabled. Explorer restart/sign-out may be required.");
    }

    static readonly string[] MicroTextExtensions = new[]
    {
        ".txt", ".md", ".markdown", ".log", ".ini", ".cfg", ".conf",
        ".json", ".jsonc", ".yaml", ".yml", ".toml", ".xml", ".csv", ".tsv",
        ".css", ".scss", ".less", ".html", ".htm",
        ".js", ".mjs", ".cjs", ".ts", ".tsx", ".jsx",
        ".py", ".lua", ".rs", ".go", ".c", ".h", ".cpp", ".hpp",
        ".java", ".kt", ".kts", ".cs", ".sql", ".properties", ".env"
    };

    static void ApplyMicroTextDefaults(bool enable)
    {
        const string id = "micro-text-defaults";
        const string progId = "WGDot.MicroText";
        string launcher = Path.Combine(BinRoot, "open-micro.cmd");
        string handlerPath = @"Software\Classes\" + progId;
        string commandPath = handlerPath + @"\shell\open\command";

        if (!enable)
        {
            bool commandKeyWasAbsent = RegistryKeyWasAbsentInSnapshot(id, "HKCU", commandPath, "");
            RestoreRegistryOriginals(id);

            if (commandKeyWasAbsent)
            {
                DeleteRegistryKeyIfEmpty("HKCU", commandPath);
                DeleteRegistryKeyIfEmpty("HKCU", handlerPath + @"\shell\open");
                DeleteRegistryKeyIfEmpty("HKCU", handlerPath + @"\shell");
            }
            DeleteRegistryKeyIfOriginallyAbsentAndEmpty(id, "HKCU", handlerPath, "");

            SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
            return;
        }

        string command =
            "@echo off\r\n" +
            "start \"\" wt.exe -w new new-tab --title \"Micro\" --suppressApplicationTitle -d \"%~dp1\" micro \"%~1\"\r\n";
        File.WriteAllText(launcher, command, Encoding.ASCII);

        CaptureRegistryOriginal(id, "HKCU", handlerPath, "");
        SetRegistryValueWithSnapshot(
            id,
            "HKCU",
            commandPath,
            "",
            Q(launcher) + " \"%1\"",
            RegistryValueKind.String);

        int protectedDefaults = 0;
        foreach (string extension in MicroTextExtensions)
        {
            SetRegistryValueWithSnapshot(
                id,
                "HKCU",
                @"Software\Classes\" + extension,
                "",
                progId,
                RegistryValueKind.String);

            SetRegistryValueWithSnapshot(
                id,
                "HKCU",
                @"Software\Classes\" + extension + @"\OpenWithProgids",
                progId,
                new byte[0],
                RegistryValueKind.None);

            using (RegistryKey userChoice = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\" + extension + @"\UserChoice",
                false))
            {
                if (userChoice != null) protectedDefaults++;
            }
        }

        SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);

        Console.WriteLine("Registered Windows Terminal + Micro for " + MicroTextExtensions.Length +
            " text/code extensions.");
        if (protectedDefaults > 0)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine(
                protectedDefaults + " extensions already have Windows-protected UserChoice defaults. " +
                "WGDot registered Micro as the handler but did not bypass Windows' default-app protection.");
            Console.ResetColor();
        }
    }

    static void ApplyOopsCursor(bool enable)
    {
        const string id = "oops-all-links-cursor";
        if (!enable)
        {
            string current = CurrentCursorThemeId();
            RestoreRegistryOriginals(id);

            if (current.StartsWith("bibata-", StringComparison.OrdinalIgnoreCase))
            {
                ApplyBibataCursor(current);
                Console.WriteLine("Oops-all-links ownership disabled; retained the active Bibata cursor.");
            }
            else
            {
                WriteCursorState("windows-default");
                SystemParametersInfo(0x0057, 0, IntPtr.Zero, 0x01 | 0x02);
                Console.WriteLine("Cursor registry values were restored to their pre-WGDot values.");
            }
            return;
        }

        RestoreRegistryOriginals("bibata-cursor-theme");

        string tempDir = Path.Combine(CacheRoot, "oops-all-links");
        string zipPath = Path.Combine(tempDir, "OopsAllLinkSelects.zip");
        string cursorDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "Cursors",
            "OopsAllLinkSelects");

        Directory.CreateDirectory(tempDir);
        SafeDeleteFile(zipPath);

        using (var client = new WebClient())
        {
            client.Headers[HttpRequestHeader.UserAgent] = "wgdot";
            client.DownloadFile(
                "https://www.rw-designer.com/cursor-downloadset.php?id=oops-all-link-selects",
                zipPath);
        }

        using (FileStream stream = File.OpenRead(zipPath))
        {
            if (stream.ReadByte() != 0x50 || stream.ReadByte() != 0x4B)
                throw new Exception("Oops-all-links download was not a valid ZIP archive.");
        }

        if (Directory.Exists(cursorDir))
        {
            CreateBackup(cursorDir, "cursor");
            Directory.Delete(cursorDir, true);
        }
        Directory.CreateDirectory(cursorDir);
        ExtractZipToDirectorySafe(zipPath, cursorDir);

        string[,] mappings = new string[,]
        {
            { "Arrow", "default.cur" },
            { "Help", "help.cur" },
            { "AppStarting", "busy.ani" },
            { "Wait", "busy.ani" },
            { "Crosshair", "precision select.cur" },
            { "IBeam", "handwrite.cur" },
            { "NWPen", "handwrite.cur" },
            { "No", "unavailable.ani" },
            { "SizeNS", "resize vertical.cur" },
            { "SizeWE", "resize horizontal.cur" },
            { "SizeNWSE", "resize backslash.cur" },
            { "SizeNESW", "resize slash.cur" },
            { "SizeAll", "move.cur" },
            { "UpArrow", "alt select.cur" },
            { "Hand", "link select.cur" }
        };

        var values = new List<string>();
        for (int i = 0; i < mappings.GetLength(0); i++)
        {
            string name = mappings[i, 0];
            string path = Path.Combine(cursorDir, mappings[i, 1]);
            if (!File.Exists(path))
                throw new Exception("Cursor archive is missing expected file: " + mappings[i, 1]);

            SetRegistryValueWithSnapshot(
                id, "HKCU", @"Control Panel\Cursors", name, path, RegistryValueKind.String);
            values.Add(path);
        }

        SetRegistryValueWithSnapshot(
            id, "HKCU", @"Control Panel\Cursors", "CursorBaseSize", 48, RegistryValueKind.DWord);
        SetRegistryValueWithSnapshot(
            id, "HKCU", @"Control Panel\Cursors", "", "OopsAllLinkSelects", RegistryValueKind.String);

        SetRegistryValueWithSnapshot(
            id,
            "HKCU",
            @"Control Panel\Cursors\Schemes",
            "OopsAllLinkSelects",
            String.Join(",", values.ToArray()),
            RegistryValueKind.String);

        SystemParametersInfo(0x0057, 0, IntPtr.Zero, 0x01 | 0x02);
        WriteCursorState("oops-all-links");
        Console.WriteLine("Oops-all-links cursor theme installed and applied.");
    }

    static void RunPrivacySexy()
    {
        WriteTitle("privacy.sexy");

        int preset = ReadSingleChoice(
            "Preferred privacy.sexy recommendation level",
            new List<string> { "Standard (repo guide default)", "Strict", "Skip" },
            0);
        if (preset < 0 || preset == 2) return;

        string presetName = preset == 1 ? "Strict" : "Standard";
        Console.WriteLine();
        Console.WriteLine("WGDot will install/update the official privacy.sexy desktop app.");
        Console.WriteLine("Selected recommendation level: " + presetName);
        Console.WriteLine();
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine(
            "privacy.sexy does not currently expose a supported headless CLI/API for generating " +
            "and executing that recommendation set. WGDot will not fake one, drive private UI internals, " +
            "or disable antivirus.");
        Console.WriteLine(
            "The official app will open so you can select " + presetName +
            " and approve its generated script/run operation.");
        Console.ResetColor();
        Console.WriteLine();
        Console.WriteLine(
            "WGDot preserves borderless Vesktop/Discord/OBS screen sharing: if privacy.sexy newly " +
            "forces screenshot-border control off, WGDot restores only that setting after privacy.sexy closes.");
        Console.WriteLine(
            "Pre-existing organization/custom screenshot-border policy is never overridden automatically.");
        Console.WriteLine();

        if (!ReadYesNo("Install/update and open official privacy.sexy now? [y/N]", false))
            return;

        bool screenshotBorderPolicyBefore = HasAnyScreenshotBorderPolicyValue();
        string screenshotBorderConsentBefore = ReadScreenshotBorderConsentValue();
        bool clipboardHistoryFootprintBefore =
            HasKnownPrivacySexyClipboardHistoryFootprint();

        var release = GetJsonUrl("https://api.github.com/repos/undergroundwires/privacy.sexy/releases/latest");
        string installerUrl = "";
        string installerName = "";

        foreach (object rawAsset in GetList(release, "assets"))
        {
            var asset = AsDictionary(rawAsset);
            string name = GetString(asset, "name");
            if (Regex.IsMatch(name, "^privacy\\.sexy-Setup-.*\\.exe$", RegexOptions.IgnoreCase))
            {
                installerName = name;
                installerUrl = GetString(asset, "browser_download_url");
                break;
            }
        }

        if (String.IsNullOrWhiteSpace(installerUrl))
            throw new Exception("Could not locate the official privacy.sexy Windows installer in the latest upstream release.");

        string installerPath = Path.Combine(CacheRoot, installerName);
        using (var client = new WebClient())
        {
            client.Headers[HttpRequestHeader.UserAgent] = "wgdot";
            client.DownloadFile(installerUrl, installerPath);
        }

        if (!IsWindowsExecutableFile(installerPath))
        {
            SafeDeleteFile(installerPath);
            throw new Exception("privacy.sexy download did not return a valid Windows executable.");
        }

        ProcResult installed = RunInteractive(installerPath, "");
        if (installed.ExitCode != 0)
            throw new Exception("privacy.sexy installer exited with code " + installed.ExitCode.ToString(CultureInfo.InvariantCulture) + ".");

        string exe = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs",
            "privacy.sexy",
            "privacy.sexy.exe");

        bool appRunning = WaitForProcessToAppear("privacy.sexy", 3000);
        if (!appRunning)
        {
            if (!File.Exists(exe))
                throw new Exception("privacy.sexy installed successfully but its desktop executable was not found.");

            var psi = new ProcessStartInfo();
            psi.FileName = exe;
            psi.UseShellExecute = true;
            Process.Start(psi);

            if (!WaitForProcessToAppear("privacy.sexy", 5000))
                throw new Exception("privacy.sexy did not start after installation.");
        }
        else
        {
            Console.WriteLine("privacy.sexy was already started by its installer; WGDot will not launch a second copy.");
        }

        Console.WriteLine("WGDot will continue after privacy.sexy is closed.");
        WaitForProcessToExit("privacy.sexy");

        TryRestoreScreenshotBorderAfterPrivacySexy(
            screenshotBorderPolicyBefore,
            screenshotBorderConsentBefore);
        TryRestoreClipboardHistoryAfterPrivacySexy(
            clipboardHistoryFootprintBefore);

        var state = ReadJson(TweakStatePath) ?? new Dictionary<string, object>();
        state["privacySexyPreset"] = presetName;
        state["privacySexyLastOpenedAt"] = DateTime.UtcNow.ToString("o");
        state["privacySexyLastClosedAt"] = DateTime.UtcNow.ToString("o");
        WriteJson(TweakStatePath, state);
    }

    static void RefreshShellSettings()
    {
        UIntPtr ignored;
        try
        {
            SendMessageTimeout(
                HwndBroadcast,
                WmSettingChange,
                UIntPtr.Zero,
                null,
                SmtoAbortIfHung,
                2000,
                out ignored);
        }
        catch
        {
        }

        try { SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero); } catch { }
    }


    static string PrepareGitRuntimeSync(SourceContext source)
    {
        if (source == null ||
            !String.Equals(source.Mode, "git", StringComparison.OrdinalIgnoreCase))
            return "";

        ValidateBranchName(source.Branch);
        if (!Regex.IsMatch(source.Revision ?? "", "^[0-9a-fA-F]{40}$"))
            throw new Exception("Git-testing runtime sync requires an exact 40-character revision.");

        var bootstrap = ReadJson(BootstrapStatePath);
        string installedRef = bootstrap == null ? "" : GetString(bootstrap, "sourceRef");
        string installedRevision = bootstrap == null ? "" : GetString(bootstrap, "sourceRevision");
        if (bootstrap!=null && GetString(bootstrap,"sourceProvider")==ProviderKey() && String.Equals(installedRef, source.Branch, StringComparison.OrdinalIgnoreCase) &&
            String.Equals(installedRevision, source.Revision, StringComparison.OrdinalIgnoreCase))
            return "";

        string sourcePath = Path.Combine(
            source.SourceRoot,
            "wgdot",
            "wgdot-native.cs");
        if (!File.Exists(sourcePath))
            throw new Exception("Git-testing runtime source missing: wgdot/wgdot-native.cs");
        if(File.Exists(UpdateSourcePath)&&!SupportsUpdateProviders(sourcePath))
            throw new InvalidOperationException("Selected Git revision predates update source support; no runtime replacement performed.");

        string nextExe = Path.Combine(
            CacheRoot,
            "wgdot-git-next-" + source.Revision.ToLowerInvariant() + "-" +
            Guid.NewGuid().ToString("N") + ".exe");
        CompileNativeSource(sourcePath, nextExe);

        ProcResult test;
        try
        {
            test = Run(nextExe, "self-test", null);
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            // Windows reports error 225 (virus infected) or 226 (virus deleted)
            // when security software blocks or quarantines a staged executable.
            // This does not determine whether the detection is correct.
            if (ex.NativeErrorCode == 225 || ex.NativeErrorCode == 226)
                throw new Exception(
                    "Windows security blocked the Git-testing WGDot executable at " +
                    nextExe + " (error " +
                    ex.NativeErrorCode.ToString(CultureInfo.InvariantCulture) + "). " +
                    "Review Microsoft Defender Protection History and involve your " +
                    "security administrator before retrying. WGDot does not bypass " +
                    "antivirus protection, and the managed-file update was not applied.",
                    ex);
            throw;
        }
        if (test.ExitCode != 0)
            throw new Exception(
                "Git-testing runtime self-test failed: " +
                LastUsefulLine((test.StdErr ?? "") + "\n" + (test.StdOut ?? "")));

        return nextExe;
    }

    static void ScheduleGitRuntimeSync(SourceContext source, string nextExe)
    {
        if (source == null || String.IsNullOrWhiteSpace(nextExe))
            return;

        var bootstrap = ReadJson(BootstrapStatePath) ?? new Dictionary<string, object>();
        bootstrap["sourceRef"] = source.Branch;
        bootstrap["sourceProvider"] = ProviderKey();
        bootstrap["sourceExplicit"] = true;
        bootstrap.Remove("localCheckoutOnly");
        bootstrap["runtimeSyncPendingRevision"] = source.Revision;
        bootstrap["runtimeSyncScheduledAt"] = DateTime.UtcNow.ToString("o");
        WriteJson(BootstrapStatePath, bootstrap);

        string installedExe = Path.Combine(BinRoot, "wgdot.exe");
        string workerState = Path.Combine(
            Path.GetTempPath(),
            "wgdot-worker-state-" + Guid.NewGuid().ToString("N") + ".json");
        string helper = CreateRuntimeSwapHelper(
            nextExe,
            installedExe,
            source.Branch,
            source.Revision,
            workerState);

        var helperInfo = new ProcessStartInfo();
        helperInfo.FileName = "cmd.exe";
        helperInfo.Arguments = "/d /c " + Q(helper);
        helperInfo.UseShellExecute = false;
        helperInfo.CreateNoWindow = true;
        Process.Start(helperInfo);

        Console.WriteLine(
            "WGDot runtime sync scheduled: " +
            source.Branch + " @ " + source.Revision);
    }

    static int ManagedOperation(string mode, SourceContext source)
    {
        if (source == null) throw new Exception("No source was resolved.");
        if (mode != "update" && mode != "reset" && mode != "review")
            throw new Exception("Unknown managed operation mode.");

        InstallationSelection existing = ReadInstallationSelection();
        InstallationSelection selection = existing;
        bool selectionChanged = false;

        if (selection == null || mode == "reset")
        {
            bool includePackages = mode != "review";
            selection = ConfigureInstallationSelection(source.Manifest, existing, includePackages);
            if (selection == null)
            {
                Console.WriteLine("Operation cancelled.");
                return 0;
            }
            selectionChanged = true;
        }

        bool hasBaseline = File.Exists(BaselineIndexPath);
        string effectiveMode = (mode == "reset" || !hasBaseline) ? "reset" : "update";
        List<PlanItem> plan = GetPlan(source.Manifest, source.SourceRoot, selection, effectiveMode);

        Console.WriteLine("Source: "+SourceLabel()+" @ "+source.Revision);
        ShowPlan(plan);
        ShowMigrations(source.Manifest, selection, true);

        bool reviewOnly = mode == "review";
        if (reviewOnly)
        {
            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.WriteLine("Review only. No files, backups, baselines, or selection state were changed.");
            if (!hasBaseline)
                Console.WriteLine("No baseline exists yet, so this first-install review uses reset semantics.");
            Console.ResetColor();
            return 0;
        }

        Console.WriteLine();
        if (!ReadYesNo("Apply exactly this plan? [y/N]", false))
        {
            Console.WriteLine("No changes were applied.");
            return 0;
        }

        string pendingGitRuntime = PrepareGitRuntimeSync(source);
        ApplyPlan(plan, source.Manifest, selection, source);
        SeedUserYaziCustomLua(source, selection);
        RestoreRememberedThemeAfterManagedApply(plan);

        if (selectionChanged)
            WriteInstallationSelection(selection);

        ApplyStartupDefaultsForSelection(source.Manifest, selection);
        UpdateSourceStateAfterApply(source);
        if (String.Equals(mode, "update", StringComparison.OrdinalIgnoreCase))
            TryRestorePrivacySexyCompatibilityAfterManagedUpdate();
        if (String.Equals(mode, "update", StringComparison.OrdinalIgnoreCase))
            AiRefreshPersonalityAfterUpdate();
        ReturnRuntimeSourceToMainAfterStableApply(source);
        RestartDesktopSessionAfterManagedApply(plan);
        ScheduleGitRuntimeSync(source, pendingGitRuntime);
        WriteYaziRestartNoticeAfterManagedApply(plan);
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine("WGDot managed configuration applied.");
        Console.ResetColor();
        return 0;
    }

    static List<PlanItem> GetPlan(
        Dictionary<string, object> manifest,
        string sourceRoot,
        InstallationSelection installation,
        string mode)
    {
        var plan = new List<PlanItem>();
        var selectedIds = new HashSet<string>(installation.Components, StringComparer.OrdinalIgnoreCase);

        foreach (object rawComponent in GetList(manifest, "components"))
        {
            var component = AsDictionary(rawComponent);
            string componentId = GetString(component, "id");
            if (!selectedIds.Contains(componentId)) continue;

            foreach (object rawFile in GetList(component, "files"))
            {
                var file = AsDictionary(rawFile);
                string fileId = GetString(file, "id");
                string relativeSource = GetRelativeSourcePath(file, installation.GlazeProfile);
                string target = Path.Combine(sourceRoot, relativeSource.Replace('/', Path.DirectorySeparatorChar));

                if (!File.Exists(target))
                    throw new Exception("Managed source missing: " + relativeSource);

                string destination = Environment.ExpandEnvironmentVariables(GetString(file, "destination"));
                if (!IsSafeManagedDestination(destination))
                    throw new Exception("Unsafe managed destination: " + destination);

                string baseline = GetBaselinePath(fileId);
                string targetHash = Sha256OrNull(target);
                string liveHash = Sha256OrNull(destination);
                string baselineHash = Sha256OrNull(baseline);

                string status;
                string action;

                if (liveHash == null)
                {
                    status = "NEW";
                    action = "APPLY";
                }
                else if (String.Equals(liveHash, targetHash, StringComparison.OrdinalIgnoreCase))
                {
                    status = "CURRENT";
                    action = "NONE";
                }
                else if (String.Equals(mode, "reset", StringComparison.OrdinalIgnoreCase))
                {
                    status = "RESET";
                    action = "REPLACE";
                }
                else if (baselineHash == null)
                {
                    status = "LEGACY";
                    action = "PRESERVE";
                }
                else if (String.Equals(liveHash, baselineHash, StringComparison.OrdinalIgnoreCase) &&
                         !String.Equals(targetHash, baselineHash, StringComparison.OrdinalIgnoreCase))
                {
                    status = "UPSTREAM";
                    action = "REPLACE";
                }
                else if (!String.Equals(liveHash, baselineHash, StringComparison.OrdinalIgnoreCase) &&
                         String.Equals(targetHash, baselineHash, StringComparison.OrdinalIgnoreCase))
                {
                    status = "USER";
                    action = "PRESERVE";
                }
                else
                {
                    status = "BOTH";
                    action = GetBool(file, "merge") ? "MERGE" : "PRESERVE";
                }

                plan.Add(new PlanItem
                {
                    FileId = fileId,
                    Component = componentId,
                    Destination = destination,
                    Target = target,
                    Baseline = baseline,
                    Status = status,
                    Action = action,
                    Merge = GetBool(file, "merge"),
                    CommitTargetBaseline = new[] { "NEW", "CURRENT", "RESET", "UPSTREAM", "USER" }.Contains(status),
                    Validator = GetString(file, "validator")
                });
            }
        }

        AddRemovedUpstreamItems(plan, selectedIds);
        return plan;
    }

    static void AddRemovedUpstreamItems(List<PlanItem> plan, HashSet<string> selectedComponentIds)
    {
        var oldIndex = ReadJson(BaselineIndexPath);
        if (oldIndex == null) return;

        var currentIds = new HashSet<string>(plan.Select(x => x.FileId), StringComparer.OrdinalIgnoreCase);

        foreach (object raw in GetList(oldIndex, "files"))
        {
            var old = AsDictionary(raw);
            string component = GetString(old, "component");
            string fileId = GetString(old, "fileId");
            string destination = GetString(old, "destination");

            if (!selectedComponentIds.Contains(component) || currentIds.Contains(fileId) || !File.Exists(destination))
                continue;

            plan.Add(new PlanItem
            {
                FileId = fileId,
                Component = component,
                Destination = destination,
                Target = null,
                Baseline = GetBaselinePath(fileId),
                Status = "REMOVED-UPSTREAM",
                Action = "PRESERVE",
                Merge = false,
                CommitTargetBaseline = false,
                Validator = ""
            });
        }
    }

    static void ShowPlan(List<PlanItem> plan)
    {
        Console.WriteLine();
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine("Plan");
        Console.ResetColor();

        foreach (PlanItem item in plan)
        {
            string display = String.Format("{0,-17} {1,-9} {2}", item.Status, item.Action, item.Destination);

            if (item.Action == "PRESERVE" || item.Status == "REMOVED-UPSTREAM")
                Console.ForegroundColor = ConsoleColor.Yellow;
            else if (item.Action == "NONE")
                Console.ForegroundColor = ConsoleColor.DarkGray;

            Console.WriteLine(display);
            Console.ResetColor();
        }

        if (plan.Count == 0) Console.WriteLine("(no managed files selected)");
    }

    static void ApplyPlan(
        List<PlanItem> plan,
        Dictionary<string, object> manifest,
        InstallationSelection selection,
        SourceContext source)
    {
        ApplyPlan(plan, manifest, selection, source, false);
    }

    static void ApplyPlan(
        List<PlanItem> plan,
        Dictionary<string, object> manifest,
        InstallationSelection selection,
        SourceContext source,
        bool dotsOnly)
    {
        foreach (PlanItem item in plan)
        {
            if (item.Action == "NONE" || item.Action == "PRESERVE") continue;

            if (item.Action == "MERGE")
            {
                if (MergeManagedFile(item))
                {
                    item.CommitTargetBaseline = true;
                    Console.WriteLine("Merged: " + item.Destination);
                }
                continue;
            }

            if (item.Action == "REPLACE")
                CreateBackup(item.Destination, "replace");

            AtomicCopy(item.Target, item.Destination, item.Validator);
            Console.WriteLine(
                (item.Action == "REPLACE" ? "Replaced: " : "Applied: ") +
                item.Destination);
        }

        if (!dotsOnly)
            ShowMigrations(manifest, selection, false);
        RunPostActions(manifest, selection, dotsOnly);
        CommitBaseline(plan, source, selection);
    }

    static bool MergeManagedFile(PlanItem item)
    {
        if (!ExecutableExists("git.exe"))
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("Git unavailable; preserving user-modified file: " + item.Destination);
            Console.ResetColor();
            return false;
        }

        if (!File.Exists(item.Baseline))
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("Merge baseline missing; preserving user-modified file: " + item.Destination);
            Console.ResetColor();
            return false;
        }

        string tempRoot = Path.Combine(CacheRoot, "merge-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);

        string local = Path.Combine(tempRoot, "local");
        string baseline = Path.Combine(tempRoot, "base");
        string remote = Path.Combine(tempRoot, "remote");

        try
        {
            File.Copy(item.Destination, local, true);
            File.Copy(item.Baseline, baseline, true);
            File.Copy(item.Target, remote, true);

            ProcResult merge = Run(
                "git.exe",
                "merge-file -- " + Q(local) + " " + Q(baseline) + " " + Q(remote),
                null);

            if (merge.ExitCode != 0)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine("Merge conflict; preserving local file: " + item.Destination);
                Console.ResetColor();
                return false;
            }

            ValidateFile(local, item.Validator);
            CreateBackup(item.Destination, "merge");
            AtomicCopy(local, item.Destination, item.Validator);
            return true;
        }
        catch (Exception ex)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("Merge validation failed; preserving local file: " + item.Destination);
            Console.WriteLine(ex.Message);
            Console.ResetColor();
            return false;
        }
        finally
        {
            SafeDeleteDirectory(tempRoot);
        }
    }

    static void AtomicCopy(string source, string destination, string validator)
    {
        if (String.IsNullOrWhiteSpace(source) || !File.Exists(source))
            throw new Exception("Managed source file is missing: " + source);

        string parent = Path.GetDirectoryName(destination);
        if (String.IsNullOrWhiteSpace(parent)) throw new Exception("Destination has no parent: " + destination);
        Directory.CreateDirectory(parent);

        string temp = Path.Combine(parent, ".wgdot-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            File.Copy(source, temp, true);
            ValidateFile(temp, validator);

            if (File.Exists(destination))
            {
                try
                {
                    File.Replace(temp, destination, null);
                }
                catch
                {
                    File.Copy(temp, destination, true);
                    SafeDeleteFile(temp);
                }
            }
            else
            {
                File.Move(temp, destination);
            }

            string expectedHash = Sha256OrNull(source);
            string actualHash = Sha256OrNull(destination);
            if (String.IsNullOrWhiteSpace(expectedHash) ||
                String.IsNullOrWhiteSpace(actualHash) ||
                !String.Equals(expectedHash, actualHash, StringComparison.OrdinalIgnoreCase))
                throw new Exception("Managed file verification failed after write: " + destination);
        }
        finally
        {
            SafeDeleteFile(temp);
        }
    }

    static void ValidateFile(string path, string validator)
    {
        if (String.IsNullOrWhiteSpace(validator)) return;

        if (String.Equals(validator, "json", StringComparison.OrdinalIgnoreCase))
        {
            Json.DeserializeObject(File.ReadAllText(path));
            return;
        }

        if (String.Equals(validator, "xml", StringComparison.OrdinalIgnoreCase))
        {
            var xml = new XmlDocument();
            xml.Load(path);
            return;
        }

        throw new Exception("Unknown validator '" + validator + "'.");
    }

    static string CreateBackup(string path, string operation)
    {
        if (!File.Exists(path) && !Directory.Exists(path)) return null;

        string backup = path + ".wgdot.backup";
        if (File.Exists(backup) || Directory.Exists(backup))
        {
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            backup = path + ".wgdot.backup." + stamp;
            int n = 1;
            while (File.Exists(backup) || Directory.Exists(backup))
            {
                backup = path + ".wgdot.backup." + stamp + "-" + n.ToString(CultureInfo.InvariantCulture);
                n++;
            }
        }

        if (Directory.Exists(path))
            CopyDirectory(path, backup);
        else
            File.Copy(path, backup);

        AddBackupRecord(path, backup, operation);
        return backup;
    }

    static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);

        foreach (string file in Directory.GetFiles(source))
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), true);

        foreach (string directory in Directory.GetDirectories(source))
            CopyDirectory(directory, Path.Combine(destination, Path.GetFileName(directory)));
    }

    static void AddBackupRecord(string original, string backup, string operation)
    {
        var state = ReadJson(BackupStatePath);
        var records = new List<object>();
        if (state != null) records.AddRange(GetList(state, "records"));

        var record = new Dictionary<string, object>();
        record["original"] = original;
        record["backup"] = backup;
        record["operation"] = operation;
        record["createdAt"] = DateTime.UtcNow.ToString("o");
        records.Add(record);

        var next = new Dictionary<string, object>();
        next["records"] = records.ToArray();
        WriteJson(BackupStatePath, next);
    }

    static int CountRecordedBackups()
    {
        var state = ReadJson(BackupStatePath);
        if (state == null) return 0;
        return GetList(state, "records").Count;
    }

    static void ShowMigrations(
        Dictionary<string, object> manifest,
        InstallationSelection selection,
        bool whatIfOnly)
    {
        var selected = new HashSet<string>(selection.Components, StringComparer.OrdinalIgnoreCase);

        foreach (object rawMigration in GetList(manifest, "migrations"))
        {
            var migration = AsDictionary(rawMigration);
            if (!selected.Contains(GetString(migration, "component"))) continue;

            string path = Environment.ExpandEnvironmentVariables(GetString(migration, "path"));
            if (!File.Exists(path) && !Directory.Exists(path)) continue;

            if (LegacyMigrationMatches(migration))
            {
                Console.WriteLine("MIGRATION matched: " + GetString(migration, "id") + " -> " + path);
                if (!whatIfOnly)
                {
                    string backup = CreateBackup(path, "migration");
                    if (Directory.Exists(path)) Directory.Delete(path, true);
                    else SafeDeleteFile(path);
                    Console.WriteLine("Migration backup: " + backup);
                }
            }
            else
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine("Migration target exists but was not positively identified as WGDot-managed; preserving: " + path);
                Console.ResetColor();
            }
        }
    }

    static bool LegacyMigrationMatches(Dictionary<string, object> migration)
    {
        string path = Environment.ExpandEnvironmentVariables(GetString(migration, "path"));
        if (!Directory.Exists(path)) return false;
        if (!String.Equals(GetString(migration, "type"), "git-remote-directory", StringComparison.OrdinalIgnoreCase))
            return false;

        string config = Path.Combine(path, ".git", "config");
        if (!File.Exists(config)) return false;

        string raw = File.ReadAllText(config);
        string fragment = GetString(migration, "expectedRemoteFragment");
        return raw.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    static bool IsDotsOnlyPostAction(string type)
    {
        // Strict config-only migration copies managed files only. Desktop runtime
        // behavior is implemented by the copied configs/scripts, not WGDot post-actions.
        return false;
    }

    static void RunPostActions(
        Dictionary<string, object> manifest,
        InstallationSelection selection,
        bool dotsOnly)
    {
        var selected = new HashSet<string>(selection.Components, StringComparer.OrdinalIgnoreCase);

        foreach (object rawComponent in GetList(manifest, "components"))
        {
            var component = AsDictionary(rawComponent);
            if (!selected.Contains(GetString(component, "id"))) continue;

            foreach (object rawPost in GetList(component, "postActions"))
            {
                var post = AsDictionary(rawPost);
                string type = GetString(post, "type");

                if (dotsOnly && !IsDotsOnlyPostAction(type))
                {
                    Console.ForegroundColor = ConsoleColor.DarkGray;
                    Console.WriteLine("Dots-only: skipped non-file post-action " + type + ".");
                    Console.ResetColor();
                    continue;
                }

                if (String.Equals(type, "set-yazi-file-one", StringComparison.OrdinalIgnoreCase))
                {
                    string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                    string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                    string[] candidates =
                    {
                        Path.Combine(programFiles, "Git", "usr", "bin", "file.exe"),
                        Path.Combine(userProfile, "scoop", "apps", "git", "current", "usr", "bin", "file.exe")
                    };

                    string fileExe = candidates.FirstOrDefault(File.Exists);
                    if (!String.IsNullOrWhiteSpace(fileExe))
                    {
                        Environment.SetEnvironmentVariable("YAZI_FILE_ONE", fileExe, EnvironmentVariableTarget.User);
                        BroadcastEnvironmentChange();
                        Console.WriteLine("Set YAZI_FILE_ONE=" + fileExe);
                    }
                    else
                    {
                        Console.ForegroundColor = ConsoleColor.Yellow;
                        Console.WriteLine("Git file.exe not found; Yazi MIME detection may be incomplete.");
                        Console.ResetColor();
                    }
                }
                else if (String.Equals(type, "yazi-package-install", StringComparison.OrdinalIgnoreCase))
                {
                    if (ExecutableExists("ya.exe"))
                    {
                        ProcResult ya = RunInteractive("ya.exe", "pkg install");
                        if (ya.ExitCode != 0)
                        {
                            Console.ForegroundColor = ConsoleColor.Yellow;
                            Console.WriteLine("ya pkg install failed.");
                            Console.ResetColor();
                        }
                    }
                    else
                    {
                        Console.ForegroundColor = ConsoleColor.Yellow;
                        Console.WriteLine("Yazi package helper 'ya' not found; run 'ya pkg install' manually after Yazi is installed.");
                        Console.ResetColor();
                    }
                }
                else if (String.Equals(type, "retire-windows-shell-hotkeys", StringComparison.OrdinalIgnoreCase))
                {
                    ApplyTweak("disable-windows-shell-hotkeys", false, true);
                }
                else if (String.Equals(type, "retire-printscreen-snipping", StringComparison.OrdinalIgnoreCase))
                {
                    ApplyTweak("disable-printscreen-snipping", false, true);
                }
                else if (String.Equals(type, "ensure-cursor-theme", StringComparison.OrdinalIgnoreCase))
                {
                    EnsureCursorTheme();
                }
            }
        }
    }

    static void CommitBaseline(
        List<PlanItem> plan,
        SourceContext source,
        InstallationSelection selection)
    {
        Directory.CreateDirectory(BaselineRoot);
        var index = new List<object>();

        foreach (PlanItem item in plan)
        {
            string baseline = GetBaselinePath(item.FileId);

            if (item.Target != null && item.CommitTargetBaseline)
                File.Copy(item.Target, baseline, true);

            if (File.Exists(baseline))
            {
                var record = new Dictionary<string, object>();
                record["fileId"] = item.FileId;
                record["component"] = item.Component;
                record["destination"] = item.Destination;
                record["sha256"] = Sha256OrNull(baseline);
                index.Add(record);
            }
        }

        var baselineState = new Dictionary<string, object>();
        baselineState["files"] = index.ToArray();
        baselineState["generatedAt"] = DateTime.UtcNow.ToString("o");
        WriteJson(BaselineIndexPath, baselineState);

        if (String.Equals(source.Mode, "stable", StringComparison.OrdinalIgnoreCase))
        {
            var config = new Dictionary<string, object>();
            config["mode"] = "stable";
            config["tag"] = source.Tag;
            config["provider"] = ProviderKey();
            config["revision"] = source.Revision;
            config["appliedAt"] = DateTime.UtcNow.ToString("o");
            config["glazewmProfile"] = selection.GlazeProfile;
            WriteJson(ConfigStatePath, config);
        }
    }

    static void UpdateSourceStateAfterApply(SourceContext source)
    {
        if (String.Equals(source.Mode, "git", StringComparison.OrdinalIgnoreCase))
        {
            string previousStable = "";
            var config = ReadJson(ConfigStatePath);
            if (config != null && String.Equals(GetString(config, "mode"), "stable", StringComparison.OrdinalIgnoreCase))
                previousStable = GetString(config, "tag");
            else
            {
                var oldGit = ReadJson(GitStatePath);
                if (oldGit != null) previousStable = GetString(oldGit, "stableRelease");
            }

            var state = new Dictionary<string, object>();
            state["branch"] = source.Branch;
            state["revision"] = source.Revision;
            state["stableRelease"] = previousStable;
            state["provider"] = ProviderKey();
            state["testedAt"] = DateTime.UtcNow.ToString("o");
            WriteJson(GitStatePath, state);
        }
        else
        {
            SafeDeleteFile(GitStatePath);
        }
    }

    static void ReturnRuntimeSourceToMainAfterStableApply(SourceContext source)
    {
        if (source == null ||
            !String.Equals(source.Mode, "stable", StringComparison.OrdinalIgnoreCase))
            return;

        Dictionary<string, object> state =
            ReadJson(BootstrapStatePath) ??
            new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        state["sourceRef"] = "main";
        state["sourceProvider"] = ProviderKey();
        state["sourceExplicit"] = false;
        state.Remove("localCheckoutOnly");
        state.Remove("runtimeSyncPendingRevision");
        state.Remove("runtimeSyncScheduledAt");
        WriteJson(BootstrapStatePath, state);
    }

    static void BackupManager()
    {
        var state = ReadJson(BackupStatePath);
        var allRecords = state == null ? new List<object>() : GetList(state, "records");
        var records = allRecords
            .Select(AsDictionary)
            .Where(r =>
            {
                string path = GetString(r, "backup");
                return File.Exists(path) || Directory.Exists(path);
            })
            .ToList();

        WriteTitle("Backup manager");

        if (records.Count == 0)
        {
            Console.WriteLine("No recorded WGDot backups exist.");
            Pause();
            return;
        }

        Console.Write("Only show backups older than N days (blank = all): ");
        string ageText = (Console.ReadLine() ?? "").Trim();
        if (!String.IsNullOrWhiteSpace(ageText))
        {
            int days;
            if (Int32.TryParse(ageText, out days) && days >= 0)
            {
                DateTime cutoff = DateTime.UtcNow.AddDays(-days);
                records = records.Where(r =>
                {
                    DateTime created;
                    return DateTime.TryParse(
                        GetString(r, "createdAt"),
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.RoundtripKind,
                        out created) && created.ToUniversalTime() < cutoff;
                }).ToList();
            }
            else
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine("Invalid age filter; showing all backups.");
                Console.ResetColor();
            }
        }

        if (records.Count == 0)
        {
            Console.WriteLine("No WGDot backups match that filter.");
            Pause();
            return;
        }

        var choices = new List<ChoiceItem>();
        for (int i = 0; i < records.Count; i++)
        {
            choices.Add(new ChoiceItem
            {
                Id = i.ToString(CultureInfo.InvariantCulture),
                Label = GetString(records[i], "createdAt") + "  " + GetString(records[i], "backup"),
                Selected = false
            });
        }

        choices = ReadMultiChoice("Select WGDot backups to delete", choices);
        if (choices == null) return;

        var selected = choices.Where(x => x.Selected).ToList();
        if (selected.Count == 0) return;

        WriteTitle("Backup cleanup review");
        foreach (ChoiceItem choice in selected)
        {
            int index = Int32.Parse(choice.Id, CultureInfo.InvariantCulture);
            Console.WriteLine("DELETE  " + GetString(records[index], "backup"));
        }

        Console.WriteLine();
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine("Dry-run complete. Nothing has been deleted yet.");
        Console.ResetColor();

        if (!ReadYesNo("Delete exactly these recorded WGDot backups? [y/N]", false))
            return;

        var deleteSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (ChoiceItem choice in selected)
        {
            int index = Int32.Parse(choice.Id, CultureInfo.InvariantCulture);
            string backup = GetString(records[index], "backup");
            deleteSet.Add(backup);

            if (Directory.Exists(backup)) Directory.Delete(backup, true);
            else SafeDeleteFile(backup);
        }

        var remaining = new List<object>();
        foreach (object raw in allRecords)
        {
            var record = AsDictionary(raw);
            if (!deleteSet.Contains(GetString(record, "backup")))
                remaining.Add(record);
        }

        var next = new Dictionary<string, object>();
        next["records"] = remaining.ToArray();
        WriteJson(BackupStatePath, next);

        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine("Selected WGDot backups deleted.");
        Console.ResetColor();
        Pause();
    }

    static List<string> GetRemoteBranches()
    {
        RequireExecutable("git.exe", "Git is required for WGDot Git-testing mode.");

        Directory.CreateDirectory(CacheRoot);
        string verifyRoot = GitVerifyRoot();

        if (!Directory.Exists(Path.Combine(verifyRoot, ".git")))
        {
            if (Directory.Exists(verifyRoot)) Directory.Delete(verifyRoot, true);
            ProcResult clone = RunSourceGit((CurrentProvider().Private ? "clone --config core.autocrlf=false --config core.eol=lf --no-checkout " : "clone --filter=blob:none --no-checkout ") + Q(CurrentProvider().Remote) + " " + Q(verifyRoot));
            if (clone.ExitCode != 0)
                throw new Exception("Could not initialize Git-testing verification clone: " + LastUsefulLine(clone.StdErr));
        }

        VerifyGitRemote(verifyRoot);
        ProcResult fetch = RunSourceGit("-C " + Q(verifyRoot) + " fetch --prune origin \"+refs/heads/*:refs/remotes/origin/*\"");
        if (fetch.ExitCode != 0)
            throw new Exception("Could not fetch remote branches: " + LastUsefulLine(fetch.StdErr));

        ProcResult refs = Run(
            "git.exe",
            "-C " + Q(verifyRoot) + " for-each-ref --format=%(refname:strip=3) refs/remotes/origin",
            null);
        if (refs.ExitCode != 0)
            throw new Exception("Could not list remote branches: " + LastUsefulLine(refs.StdErr));

        return (refs.StdOut ?? "")
            .Replace("\r", "")
            .Split('\n')
            .Select(x => x.Trim())
            .Where(x => !String.IsNullOrWhiteSpace(x) && !String.Equals(x, "HEAD", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => String.Equals(x, GetPreferredGitBranch(), StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    static string GetPreferredGitBranch()
    {
        var state = ReadJson(BootstrapStatePath);
        if (state != null)
        {
            string sourceRef = GetString(state, "sourceRef");
            if (!String.IsNullOrWhiteSpace(sourceRef) &&
                !String.Equals(sourceRef, "main", StringComparison.OrdinalIgnoreCase))
                return sourceRef;
        }

        return "feature/wgdot-maintenance";
    }

    static string ResolveGitRevision(string branch, string requestedRevision)
    {
        ValidateBranchName(branch);
        RequireExecutable("git.exe", "Git is required for WGDot Git-testing mode.");

        Directory.CreateDirectory(CacheRoot);
        string verifyRoot = GitVerifyRoot();

        if (!Directory.Exists(Path.Combine(verifyRoot, ".git")))
        {
            if (Directory.Exists(verifyRoot)) Directory.Delete(verifyRoot, true);
            ProcResult clone = RunSourceGit((CurrentProvider().Private ? "clone --config core.autocrlf=false --config core.eol=lf --no-checkout " : "clone --filter=blob:none --no-checkout ") + Q(CurrentProvider().Remote) + " " + Q(verifyRoot));
            if (clone.ExitCode != 0)
                throw new Exception("Could not initialize Git-testing verification clone: " + LastUsefulLine(clone.StdErr));
        }

        VerifyGitRemote(verifyRoot);
        ProcResult fetch = RunSourceGit("-C " + Q(verifyRoot) + " fetch --prune origin \"+refs/heads/*:refs/remotes/origin/*\"");
        if (fetch.ExitCode != 0)
            throw new Exception("Could not fetch remote branches: " + LastUsefulLine(fetch.StdErr));

        string branchRef = "refs/remotes/origin/" + branch;
        ProcResult head = Run("git.exe", "-C " + Q(verifyRoot) + " rev-parse --verify " + Q(branchRef + "^{commit}"), null);
        string headSha = (head.StdOut ?? "").Trim();

        if (head.ExitCode != 0 || !Regex.IsMatch(headSha, "^[0-9a-fA-F]{40}$"))
            throw new Exception("Remote branch '" + branch + "' was not found.");

        if (String.IsNullOrWhiteSpace(requestedRevision))
            return headSha.ToLowerInvariant();

        if (!Regex.IsMatch(requestedRevision, "^[0-9a-fA-F]{40}$"))
            throw new Exception("Exact Git-testing revision must be a full 40-character SHA.");

        ProcResult exists = Run("git.exe", "-C " + Q(verifyRoot) + " cat-file -e " + Q(requestedRevision + "^{commit}"), null);
        if (exists.ExitCode != 0)
            throw new Exception("Commit '" + requestedRevision + "' is unavailable after fetching the repository.");

        ProcResult ancestor = Run("git.exe", "-C " + Q(verifyRoot) + " merge-base --is-ancestor " + Q(requestedRevision) + " " + Q(branchRef), null);
        if (ancestor.ExitCode != 0)
            throw new Exception("Commit '" + requestedRevision + "' does not belong to branch '" + branch + "'.");

        return requestedRevision.ToLowerInvariant();
    }

    static string PrepareGitSource(string revision)
    {
        string verifyRoot = GitVerifyRoot();
        VerifyGitRemote(verifyRoot);

        ProcResult checkout = Run("git.exe", "-C " + Q(verifyRoot) + " checkout --force --detach " + Q(revision), null);
        if (checkout.ExitCode != 0)
            throw new Exception("Could not check out Git-testing revision: " + LastUsefulLine(checkout.StdErr));

        ProcResult clean = Run("git.exe", "-C " + Q(verifyRoot) + " clean -fdx", null);
        if (clean.ExitCode != 0)
            throw new Exception("Could not clean Git-testing source cache.");

        string manifest = Path.Combine(verifyRoot, "wgdot", "manifest.json");
        if (!File.Exists(manifest))
            throw new Exception("Revision " + revision + " is not WGDot-compatible.");

        return verifyRoot;
    }

    static string GetRelativeSourcePath(Dictionary<string, object> file, string glazeProfile)
    {
        object byProfileRaw;
        if (file.TryGetValue("sourceByGlazeProfile", out byProfileRaw) && byProfileRaw != null)
        {
            var byProfile = AsDictionary(byProfileRaw);
            return glazeProfile == "work" ? GetString(byProfile, "work") : GetString(byProfile, "normal");
        }

        return GetString(file, "source");
    }

    static string GetBaselinePath(string fileId)
    {
        string safe = Regex.Replace(fileId ?? "", "[^A-Za-z0-9._-]", "_");
        return Path.Combine(BaselineRoot, safe);
    }

    static bool IsSafeManagedDestination(string destination)
    {
        string full = Path.GetFullPath(Environment.ExpandEnvironmentVariables(destination));
        var roots = new[]
        {
            Environment.GetEnvironmentVariable("USERPROFILE"),
            Environment.GetEnvironmentVariable("APPDATA"),
            Environment.GetEnvironmentVariable("LOCALAPPDATA")
        }
        .Where(x => !String.IsNullOrWhiteSpace(x))
        .Select(Path.GetFullPath)
        .Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (string root in roots)
        {
            string prefix = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    static bool IsBackKey(ConsoleKey key)
    {
        return key == ConsoleKey.Escape || key == ConsoleKey.Q || key == ConsoleKey.B;
    }

    // All terminal choice screens use one renderer and input state machine.
    // Only fixed action menus opt into remembered selection; transient choices
    // and confirmations continue to use their caller-supplied defaults.
    static readonly Dictionary<string, string> GroupedMenuSelection = new Dictionary<string, string>();

    enum SelectorAction { Stay, Accept, Back, Toggle, All, None, Options }

    sealed class SelectorState
    {
        public int Index;
        public string Number = "", Feedback = "";

        public SelectorState(int initial, int count)
        {
            Index = initial >= 0 && initial < count ? initial : 0;
        }

        public SelectorAction Handle(ConsoleKeyInfo key, int count, int pageSize,
            bool multi, bool bulk, bool options)
        {
            Feedback = "";
            if (IsBackKey(key.Key)) return SelectorAction.Back;
            if (key.KeyChar >= '0' && key.KeyChar <= '9')
            {
                if (Number.Length < 6 && Number != "invalid") Number += key.KeyChar;
                else Number = "invalid";
                return SelectorAction.Stay;
            }
            if (key.Key == ConsoleKey.Backspace)
            {
                Number = Number == "invalid" ? "" :
                    (Number.Length == 0 ? "" : Number.Substring(0,Number.Length-1));
                return SelectorAction.Stay;
            }
            if (key.Key == ConsoleKey.Enter)
            {
                if (Number.Length == 0) return SelectorAction.Accept;
                int chosen;
                bool valid = Int32.TryParse(Number,out chosen) && chosen >= 1 && chosen <= count;
                Number = "";
                if (!valid) { Feedback = "Choose a listed number."; return SelectorAction.Stay; }
                Index = chosen - 1;
                // Number + Enter focuses a checkbox; it never accepts a whole
                // checklist or implicitly enables a package or destructive action.
                return multi ? SelectorAction.Stay : SelectorAction.Accept;
            }

            Number = "";
            switch (key.Key)
            {
                case ConsoleKey.UpArrow: Index = (Index - 1 + count) % count; break;
                case ConsoleKey.DownArrow: Index = (Index + 1) % count; break;
                case ConsoleKey.PageUp: Index = Math.Max(0,Index-Math.Max(1,pageSize)); break;
                case ConsoleKey.PageDown: Index = Math.Min(count-1,Index+Math.Max(1,pageSize)); break;
                case ConsoleKey.Home: Index = 0; break;
                case ConsoleKey.End: Index = count-1; break;
                case ConsoleKey.Spacebar: if (multi) return SelectorAction.Toggle; break;
                case ConsoleKey.A: if (multi && bulk) return SelectorAction.All; break;
                case ConsoleKey.N: if (multi && bulk) return SelectorAction.None; break;
                default: if (multi && options && IsBrowserOptionsKey(key.Key)) return SelectorAction.Options; break;
            }
            return SelectorAction.Stay;
        }
    }

    sealed class SelectorRow
    {
        public string Text;
        public int ActionIndex = -1;
    }

    sealed class SelectorPage
    {
        public List<SelectorRow> Rows = new List<SelectorRow>();
        public int First, Last, VisibleActions;
        public List<string> Header = new List<string>(), Detail = new List<string>(), Footer = new List<string>();
    }

    static List<string> WrapSelectorText(string value, int width)
    {
        var result = new List<string>();
        width = Math.Max(1,width);
        foreach (string original in (value ?? "").Replace("\r","").Split('\n'))
        {
            string remaining = original;
            while (remaining.Length > width)
            {
                int cut = remaining.LastIndexOf(' ',width-1,width);
                if (cut <= 0) cut = width;
                result.Add(remaining.Substring(0,cut));
                remaining = remaining.Substring(cut).TrimStart(' ');
            }
            result.Add(remaining);
        }
        return result;
    }

    static string ClipSelectorText(string value, int width)
    {
        return value.Length <= width ? value : (width > 3 ? value.Substring(0,width-3)+"..." : value.Substring(0,width));
    }

    static SelectorPage BuildSelectorPage(string title, string notice, List<string> labels,
        SelectorState state, Dictionary<int,string> groups, int width, int height, string help,
        string selectionSummary)
    {
        // Match Awtarchy's compact width and keep disclosures/selected labels
        // complete even when an exceptionally short terminal must scroll.
        width = Math.Max(1,Math.Min(100,width-1));
        var page = new SelectorPage();
        page.Header.AddRange(WrapSelectorText(title,width));
        if (!String.IsNullOrWhiteSpace(notice))
        {
            page.Header.Add("");
            page.Header.AddRange(WrapSelectorText(notice,width));
        }
        int digits = labels.Count.ToString(CultureInfo.InvariantCulture).Length;
        int selectedRow = 0;
        for (int i=0;i<labels.Count;i++)
        {
            string heading;
            if (groups!=null && groups.TryGetValue(i,out heading))
            {
                if(i!=0)page.Rows.Add(new SelectorRow{Text=""});
                foreach(string line in WrapSelectorText("  -- "+heading+" --",width))
                    page.Rows.Add(new SelectorRow{Text=line});
            }
            string prefix=(i==state.Index?"> ":"  ")+(i+1).ToString(CultureInfo.InvariantCulture).PadLeft(Math.Max(2,digits))+". ";
            string full=prefix+labels[i];
            if(i==state.Index)
            {
                selectedRow=page.Rows.Count;
                if(full.Length>width)page.Detail.AddRange(WrapSelectorText("Selected: "+labels[i],width));
            }
            page.Rows.Add(new SelectorRow{Text=ClipSelectorText(full,width),ActionIndex=i});
        }
        if(!String.IsNullOrEmpty(selectionSummary))page.Footer.AddRange(WrapSelectorText(selectionSummary,width));
        if(state.Number.Length>0)page.Footer.AddRange(WrapSelectorText("Number: "+state.Number,width));
        else if(state.Feedback.Length>0)page.Footer.AddRange(WrapSelectorText(state.Feedback,width));
        page.Footer.AddRange(WrapSelectorText(help,width));

        // Reserve title, blank lines, and a range indicator. Page by rendered
        // rows (including headings), not by the number of selectable actions.
        int visible=Math.Max(1,Math.Min(page.Rows.Count,height-page.Header.Count-page.Detail.Count-page.Footer.Count-5));
        page.First=selectedRow/visible*visible;
        page.Last=Math.Min(page.Rows.Count,page.First+visible);
        page.First=Math.Max(0,page.Last-visible);
        page.VisibleActions=Math.Max(1,page.Rows.Skip(page.First).Take(page.Last-page.First).Count(r=>r.ActionIndex>=0));
        return page;
    }

    static void DrawSelectorPage(SelectorPage page,int index)
    {
        WriteTitle(null);
        Console.ForegroundColor=ConsoleColor.DarkGray;
        foreach(string line in page.Header)Console.WriteLine(line);
        Console.ResetColor();
        Console.WriteLine();
        for(int i=page.First;i<page.Last;i++)
        {
            var row=page.Rows[i];
            if(row.ActionIndex==index)Console.ForegroundColor=ConsoleColor.Cyan;
            else if(row.ActionIndex<0)Console.ForegroundColor=ConsoleColor.DarkGray;
            Console.WriteLine(row.Text);
            Console.ResetColor();
        }
        Console.ForegroundColor=ConsoleColor.DarkGray;
        if(page.First>0||page.Last<page.Rows.Count)
            Console.WriteLine("Lines "+(page.First+1)+"-"+page.Last+" of "+page.Rows.Count);
        foreach(string line in page.Detail)Console.WriteLine(line);
        Console.WriteLine();
        foreach(string line in page.Footer)Console.WriteLine(line);
        Console.ResetColor();
    }

    static int RunSelector(string title, string notice, Func<List<string>> getLabels,
        int initialIndex, Dictionary<int,string> groups, List<ChoiceItem> checks,
        bool bulk, Action<int> openOptions)
    {
        if(Console.IsInputRedirected)throw new InvalidOperationException("An interactive terminal is required.");
        var labels=getLabels();
        if(labels.Count==0)return -1;
        var state=new SelectorState(initialIndex,labels.Count);
        bool multi=checks!=null;
        string help="Up/Down, PgUp/PgDn, Home/End | Q/B/Esc: back";
        help+=multi ? "\nNumber + Enter: focus | Space: toggle | Enter: accept" :
            "\nNumber + Enter / Enter: select";
        if(multi && bulk)help+=" | A: all | N: none";
        if(openOptions!=null)help+=" | E: extensions/options";

        while(true)
        {
            labels=getLabels();
            if(labels.Count==0)return -1;
            state.Index=Math.Max(0,Math.Min(labels.Count-1,state.Index));
            int width=100,height=24;
            try{width=Console.WindowWidth;height=Console.WindowHeight;}catch{}
            var page=BuildSelectorPage(title,notice,labels,state,groups,width,height,help,
                multi ? "Selected: "+checks.Count(x=>x.Selected)+"/"+checks.Count : "");
            DrawSelectorPage(page,state.Index);
            switch(state.Handle(Console.ReadKey(true),labels.Count,page.VisibleActions,multi,bulk,openOptions!=null))
            {
                case SelectorAction.Accept: return state.Index;
                case SelectorAction.Back: return -1;
                case SelectorAction.Toggle: checks[state.Index].Selected=!checks[state.Index].Selected; break;
                case SelectorAction.All: foreach(var item in checks)item.Selected=true; break;
                case SelectorAction.None: foreach(var item in checks)item.Selected=false; break;
                case SelectorAction.Options: openOptions(state.Index); break;
            }
        }
    }

    static int ReadGroupedChoice(string id,string title,List<string> items,int initialIndex,Dictionary<int,string> groups)
    {
        if(items==null||items.Count==0)return -1;
        string remembered;
        if(!String.IsNullOrEmpty(id)&&GroupedMenuSelection.TryGetValue(id,out remembered))
        {
            int previous=items.IndexOf(remembered);
            if(previous>=0)initialIndex=previous;
        }
        int selected=RunSelector(title,null,()=>items,initialIndex,groups,null,false,null);
        if(selected>=0&&!String.IsNullOrEmpty(id)&&items[selected]!="Back"&&items[selected]!="Exit"&&items[selected]!="Cancel")
            GroupedMenuSelection[id]=items[selected];
        return selected;
    }

    static int ReadSingleChoice(string title,List<string> items,int initialIndex)
    {
        return ReadGroupedChoice(null,title,items,initialIndex,null);
    }

    static List<ChoiceItem> ReadChecklist(string title,string notice,List<ChoiceItem> items,
        bool bulk,Func<ChoiceItem,string> suffix,Action<int> openOptions)
    {
        if(items==null||items.Count==0)return items;
        int selected=RunSelector(title,notice,()=>items.Select(x=>
            (x.Selected?"[x] ":"[ ] ")+x.Label+(suffix==null?"":suffix(x))).ToList(),
            0,null,items,bulk,openOptions);
        // Existing nested package/browser screens intentionally retain edits
        // on Back; their callers still decide whether to commit or discard.
        return selected<0 ? null : items;
    }

    static void SelectorSelfTest()
    {
        var state=new SelectorState(0,14);
        Func<ConsoleKey,char,ConsoleKeyInfo> key=(k,c)=>new ConsoleKeyInfo(c,k,false,false,false);
        Action<bool,string> check=(ok,label)=>{if(!ok)throw new InvalidOperationException("Selector self-test: "+label);};
        check(state.Handle(key(ConsoleKey.UpArrow,'\0'),14,4,false,false,false)==SelectorAction.Stay&&state.Index==13,"up wrap");
        state.Handle(key(ConsoleKey.DownArrow,'\0'),14,4,false,false,false);
        check(state.Index==0,"down wrap");
        state.Handle(key(ConsoleKey.PageDown,'\0'),14,4,false,false,false);
        check(state.Index==4,"page down");
        state.Handle(key(ConsoleKey.PageUp,'\0'),14,4,false,false,false);
        check(state.Index==0,"page up");
        state.Handle(key(ConsoleKey.End,'\0'),14,4,false,false,false);
        check(state.Index==13,"end");
        state.Handle(key(ConsoleKey.Home,'\0'),14,4,false,false,false);
        check(state.Index==0,"home");
        state.Handle(key(ConsoleKey.D1,'1'),14,4,false,false,false);
        state.Handle(key(ConsoleKey.D4,'4'),14,4,false,false,false);
        check(state.Handle(key(ConsoleKey.Enter,'\r'),14,4,false,false,false)==SelectorAction.Accept&&state.Index==13,"number select");
        state.Handle(key(ConsoleKey.D9,'9'),14,4,false,false,false);
        state.Handle(key(ConsoleKey.D9,'9'),14,4,false,false,false);
        check(state.Handle(key(ConsoleKey.Enter,'\r'),14,4,false,false,false)==SelectorAction.Stay&&state.Index==13&&state.Feedback.Length>0,"invalid number does not select");
        state.Handle(key(ConsoleKey.D1,'1'),14,4,true,true,true);
        state.Handle(key(ConsoleKey.D2,'2'),14,4,true,true,true);
        state.Handle(key(ConsoleKey.Backspace,'\b'),14,4,true,true,true);
        check(state.Handle(key(ConsoleKey.Enter,'\r'),14,4,true,true,true)==SelectorAction.Stay&&state.Index==0,"number focuses checkbox without accepting");
        check(state.Handle(key(ConsoleKey.Spacebar,' '),14,4,true,true,true)==SelectorAction.Toggle,"checkbox toggle");
        check(state.Handle(key(ConsoleKey.A,'a'),14,4,true,true,true)==SelectorAction.All,"bulk all");
        check(state.Handle(key(ConsoleKey.N,'n'),14,4,true,true,true)==SelectorAction.None,"bulk none");
        check(state.Handle(key(ConsoleKey.A,'a'),14,4,true,false,true)==SelectorAction.Stay,"no bulk in browser options");
        check(state.Handle(key(ConsoleKey.E,'e'),14,4,true,false,true)==SelectorAction.Options,"browser E");
        check(state.Handle(key(ConsoleKey.E,'e'),14,4,true,true,false)==SelectorAction.Stay,"E disabled on ordinary checklist");
        foreach(var back in new[]{ConsoleKey.Q,ConsoleKey.B,ConsoleKey.Escape})
            check(state.Handle(key(back,'\0'),14,4,true,true,false)==SelectorAction.Back,"back key "+back);
        check(state.Handle(key(ConsoleKey.Enter,'\r'),14,4,true,true,false)==SelectorAction.Accept,"checkbox accept");
        var labels=Enumerable.Range(1,14).Select(i=>"Action "+i).ToList();
        labels[8]=new string('X',120);
        state.Index=8;
        foreach(int width in new[]{20,40,80,140})
        foreach(int height in new[]{8,12,24,60})
        {
            var page=BuildSelectorPage("Title","Important notice",labels,state,
                new Dictionary<int,string>{{0,"First"},{4,"Second"},{8,"Third"}},width,height,"Help","Selected: 0/14");
            check(page.Rows.Count(x=>x.ActionIndex>=0)==14,"groups not selectable");
            check(page.Rows.Skip(page.First).Take(page.Last-page.First).Any(x=>x.ActionIndex==8),"selected row always visible");
            check(page.Rows.All(x=>x.Text.Length<=Math.Min(100,width-1)),"row width");
            check(page.Detail.Count>0&&String.Concat(page.Detail).Contains(new string('X',120)),"full selected label");
            check(page.VisibleActions>=1,"page navigation step");
        }
        Console.WriteLine("WGDot shared selector self-test passed.");
    }

    static string PackageCategoryLabel(string category)
    {
        switch ((category ?? "").ToLowerInvariant())
        {
            case "desktop": return "Desktop / WGDot";
            case "runtime": return "Runtimes";
            case "cli": return "CLI / Yazi helpers";
            case "browsers": return "Browsers";
            case "editors": return "Editors";
            case "utilities": return "General utilities";
            case "system": return "System / diagnostics";
            case "networking": return "Networking / remote";
            case "communication": return "Communication";
            case "media": return "Media";
            case "creative": return "Creative";
            case "3d-printing": return "3D printing";
            case "gaming": return "Gaming";
            case "security": return "Security";
            case "development": return "Development";
            case "virtualization": return "Virtualization";
            case "work": return "Work";
            default: return String.IsNullOrWhiteSpace(category) ? "Other" : category;
        }
    }

    static List<ChoiceItem> ReadPackageChoicesByCategory(
        string title,
        List<ChoiceItem> items,
        Dictionary<string, object> manifest,
        string scope,
        Dictionary<string, List<string>> browserOptions)
    {
        if (items == null || items.Count == 0) return items;

        string[] preferredOrder =
        {
            "desktop", "runtime", "cli", "browsers", "editors", "utilities",
            "system", "networking", "communication", "media", "creative",
            "3d-printing", "gaming", "security", "development", "virtualization", "work"
        };

        var categories = new List<string>();
        foreach (string category in preferredOrder)
            if (items.Any(x => String.Equals(x.Category, category, StringComparison.OrdinalIgnoreCase)))
                categories.Add(category);

        foreach (string category in items.Select(x => x.Category ?? "other").Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x))
            if (!categories.Contains(category, StringComparer.OrdinalIgnoreCase))
                categories.Add(category);

        int index = 0;
        while (true)
        {
            var labels=categories.Select(category=>
            {
                var group=items.Where(x=>String.Equals(x.Category??"other",category,StringComparison.OrdinalIgnoreCase)).ToList();
                return PackageCategoryLabel(category)+"  ["+group.Count(x=>x.Selected)+"/"+group.Count+"]";
            }).ToList();
            labels.Add("Done  ["+items.Count(x=>x.Selected)+"/"+items.Count+" selected]");
            int selected=ReadSingleChoice(title,labels,index);
            if(selected<0)return null;
            if(selected==categories.Count)return items;
            index=selected;
            string current=categories[index];
            var groupItems=items.Where(x=>String.Equals(x.Category??"other",current,StringComparison.OrdinalIgnoreCase)).ToList();
            if(String.Equals(current,"browsers",StringComparison.OrdinalIgnoreCase))
                ReadBrowserPackageChoices(PackageCategoryLabel(current),groupItems,manifest,scope,browserOptions);
            else ReadMultiChoice(PackageCategoryLabel(current),groupItems);
        }
    }

    static bool IsBrowserOptionsKey(ConsoleKey key)
    {
        return key == ConsoleKey.E;
    }

    static string BrowserOptionSummary(
        Dictionary<string, object> manifest,
        string packageId,
        Dictionary<string, List<string>> browserOptions)
    {
        Dictionary<string, object> browser = GetBrowserDefinition(manifest, packageId);
        if (browser == null) return "";

        string mode = GetString(browser, "mode");
        if (String.Equals(mode, "preserve-upstream", StringComparison.OrdinalIgnoreCase))
            return "  [as shipped]";

        int total = GetList(browser, "options").Count;
        List<string> selected;
        if (!browserOptions.TryGetValue(packageId, out selected))
            selected = new List<string>();
        return "  [" + selected.Count.ToString(CultureInfo.InvariantCulture) +
            "/" + total.ToString(CultureInfo.InvariantCulture) + " options]";
    }

    static List<ChoiceItem> ReadBrowserPackageChoices(
        string title,
        List<ChoiceItem> items,
        Dictionary<string, object> manifest,
        string scope,
        Dictionary<string, List<string>> browserOptions)
    {
        return ReadChecklist(title,null,items,false,
            item=>BrowserOptionSummary(manifest,item.Id,browserOptions),
            index=>EditBrowserOptions(manifest,scope,items[index].Id,browserOptions));
    }

    static void EditBrowserOptions(
        Dictionary<string, object> manifest,
        string scope,
        string packageId,
        Dictionary<string, List<string>> browserOptions)
    {
        Dictionary<string, object> browser = GetBrowserDefinition(manifest, packageId);
        if (browser == null) return;

        string browserName = GetString(browser, "name");
        string notice = GetString(browser, "notice");
        List<object> optionDefs = GetList(browser, "options");

        if (optionDefs.Count == 0)
        {
            ShowBrowserNotice(browserName, notice);
            return;
        }

        List<string> selected;
        if (!browserOptions.TryGetValue(packageId, out selected))
        {
            selected = new List<string>();
            foreach (object rawOption in optionDefs)
            {
                var option = AsDictionary(rawOption);
                bool enabled = scope == "work"
                    ? GetBool(option, "defaultWork")
                    : GetBool(option, "defaultNormal");
                if (enabled) selected.Add(GetString(option, "id"));
            }
        }

        var selectedSet = new HashSet<string>(selected, StringComparer.OrdinalIgnoreCase);
        var choices = new List<ChoiceItem>();
        foreach (object rawOption in optionDefs)
        {
            var option = AsDictionary(rawOption);
            string id = GetString(option, "id");
            choices.Add(new ChoiceItem
            {
                Id = id,
                Label = GetString(option, "name"),
                Selected = selectedSet.Contains(id)
            });
        }

        List<ChoiceItem> edited = ReadBrowserOptionChoices(
            browserName + " extensions / options",
            notice,
            choices);

        // Browser-option checkboxes are edited in place. Q/Esc means "back",
        // not "cancel", so preserve the toggles exactly like the package menus do.
        // This matters for default-OFF Firefox options such as Dark Reader and
        // ScrollAnywhere: previously they were silently discarded when the user
        // toggled them and then backed out of the nested options screen.
        if (edited == null) edited = choices;

        browserOptions[packageId] = edited
            .Where(x => x.Selected)
            .Select(x => x.Id)
            .ToList();
    }

    static List<ChoiceItem> ReadBrowserOptionChoices(
        string title,
        string notice,
        List<ChoiceItem> items)
    {
        return ReadChecklist(title,notice,items,false,null,null);
    }

    static void ShowBrowserNotice(string browserName, string notice)
    {
        while (true)
        {
            WriteTitle(browserName + " browser options");
            Console.WriteLine(notice);
            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.WriteLine("Enter/Q/Esc: back");
            Console.ResetColor();

            ConsoleKey key = Console.ReadKey(true).Key;
            if (key == ConsoleKey.Enter || IsBackKey(key)) return;
        }
    }

    static List<ChoiceItem> ReadMultiChoice(string title, List<ChoiceItem> items)
    {
        return ReadChecklist(title,null,items,true,null,null);
    }

    static void ApplyBrowserConfiguration(
        Dictionary<string, object> manifest,
        InstallationSelection selection,
        bool applyFirefoxExtensionPolicy)
    {
        if (selection == null || !selection.BrowserOptionsConfigured)
        {
            Console.WriteLine();
            Console.WriteLine("Browser options are not configured yet; existing browser state is preserved.");
            return;
        }

        var selectedPackages = new HashSet<string>(
            selection.Packages ?? new List<string>(),
            StringComparer.OrdinalIgnoreCase);

        foreach (object rawBrowser in GetList(manifest, "browserOptions"))
        {
            var browser = AsDictionary(rawBrowser);
            string packageId = GetString(browser, "packageId");
            string mode = GetString(browser, "mode");
            bool packageSelected = selectedPackages.Contains(packageId);

            List<string> selectedOptions;
            if (!selection.BrowserOptions.TryGetValue(packageId, out selectedOptions))
                selectedOptions = new List<string>();

            if (String.Equals(mode, "firefox-managed", StringComparison.OrdinalIgnoreCase))
            {
                ApplyFirefoxBrowserOptions(
                    browser,
                    packageSelected ? selectedOptions : new List<string>(),
                    applyFirefoxExtensionPolicy);
            }
            else if (String.Equals(mode, "guided-chrome-web-store", StringComparison.OrdinalIgnoreCase))
            {
                if (packageSelected)
                    ApplyBraveBrowserOptions(browser, selectedOptions);
            }
            else if (String.Equals(mode, "preserve-upstream", StringComparison.OrdinalIgnoreCase))
            {
                if (packageSelected)
                {
                    Console.WriteLine();
                    Console.WriteLine(GetString(browser, "name") + ":");
                    Console.WriteLine(GetString(browser, "notice"));
                }
            }
            else if (!String.IsNullOrWhiteSpace(mode))
            {
                throw new Exception("Unknown browser management mode '" + mode + "'.");
            }
        }
    }

    static void ApplyFirefoxBrowserOptions(
        Dictionary<string, object> browser,
        List<string> selectedOptions,
        bool applyExtensionPolicy)
    {
        var selected = new HashSet<string>(
            selectedOptions ?? new List<string>(),
            StringComparer.OrdinalIgnoreCase);
        var installUrls = new List<string>();
        Dictionary<string, object> betterfoxOption = null;

        foreach (object rawOption in GetList(browser, "options"))
        {
            var option = AsDictionary(rawOption);
            string id = GetString(option, "id");
            string kind = GetString(option, "kind");

            if (String.Equals(kind, "firefox-extension", StringComparison.OrdinalIgnoreCase) &&
                selected.Contains(id))
            {
                string installUrl = GetString(option, "installUrl");
                if (!String.IsNullOrWhiteSpace(installUrl))
                    installUrls.Add(installUrl);
            }
            else if (String.Equals(kind, "betterfox", StringComparison.OrdinalIgnoreCase))
            {
                betterfoxOption = option;
            }
        }

        if (applyExtensionPolicy)
            ApplyFirefoxExtensionInstallPolicy(installUrls);

        bool enableBetterfox =
            betterfoxOption != null &&
            selected.Contains(GetString(betterfoxOption, "id"));
        ApplyBetterfox(betterfoxOption, enableBetterfox, GetFirefoxRoot());
    }

    static List<string> GetDesiredFirefoxExtensionInstallUrls(
        Dictionary<string, object> manifest,
        InstallationSelection selection)
    {
        var result = new List<string>();
        if (selection == null || !selection.BrowserOptionsConfigured)
            return result;

        var selectedPackages = new HashSet<string>(
            selection.Packages ?? new List<string>(),
            StringComparer.OrdinalIgnoreCase);

        foreach (object rawBrowser in GetList(manifest, "browserOptions"))
        {
            var browser = AsDictionary(rawBrowser);
            if (!String.Equals(
                    GetString(browser, "mode"),
                    "firefox-managed",
                    StringComparison.OrdinalIgnoreCase))
                continue;

            string packageId = GetString(browser, "packageId");
            if (!selectedPackages.Contains(packageId))
                return result;

            List<string> selectedOptions;
            if (!selection.BrowserOptions.TryGetValue(packageId, out selectedOptions))
                selectedOptions = new List<string>();

            var selected = new HashSet<string>(
                selectedOptions,
                StringComparer.OrdinalIgnoreCase);

            foreach (object rawOption in GetList(browser, "options"))
            {
                var option = AsDictionary(rawOption);
                if (!String.Equals(
                        GetString(option, "kind"),
                        "firefox-extension",
                        StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!selected.Contains(GetString(option, "id")))
                    continue;

                string url = GetString(option, "installUrl");
                if (!String.IsNullOrWhiteSpace(url) &&
                    !result.Contains(url, StringComparer.OrdinalIgnoreCase))
                    result.Add(url);
            }

            return result;
        }

        return result;
    }

    static string GetFirefoxRoot()
    {
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Mozilla",
            "Firefox");
    }

    static List<string> ReadFirefoxInstallPolicyUrls()
    {
        const string path = @"Software\Policies\Mozilla\Firefox\Extensions\Install";
        var numbered = new List<KeyValuePair<int, string>>();

        using (RegistryKey key = Registry.CurrentUser.OpenSubKey(path, false))
        {
            if (key == null) return new List<string>();

            foreach (string name in key.GetValueNames())
            {
                int number;
                if (!Int32.TryParse(name, NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
                    continue;

                RegistryValueKind kind = key.GetValueKind(name);
                if (kind != RegistryValueKind.String && kind != RegistryValueKind.ExpandString)
                    throw new Exception(
                        "Firefox Extensions.Install policy value '" + name +
                        "' is not a string; WGDot will not rewrite it.");

                object value = key.GetValue(
                    name,
                    null,
                    RegistryValueOptions.DoNotExpandEnvironmentNames);
                string url = value == null ? "" : Convert.ToString(value);
                if (!String.IsNullOrWhiteSpace(url))
                    numbered.Add(new KeyValuePair<int, string>(number, url));
            }
        }

        return numbered
            .OrderBy(x => x.Key)
            .Select(x => x.Value)
            .ToList();
    }

    static List<string> MergeManagedFirefoxInstallUrls(
        IEnumerable<string> current,
        IEnumerable<string> previousOwned,
        IEnumerable<string> desired,
        out List<string> nextOwned)
    {
        var oldOwned = new HashSet<string>(
            previousOwned ?? new string[0],
            StringComparer.OrdinalIgnoreCase);
        var desiredList = (desired ?? new string[0])
            .Where(x => !String.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var external = new List<string>();
        foreach (string url in current ?? new string[0])
        {
            if (String.IsNullOrWhiteSpace(url) || oldOwned.Contains(url)) continue;
            if (!external.Contains(url, StringComparer.OrdinalIgnoreCase))
                external.Add(url);
        }

        var externalSet = new HashSet<string>(external, StringComparer.OrdinalIgnoreCase);
        var merged = new List<string>(external);
        nextOwned = new List<string>();

        foreach (string url in desiredList)
        {
            if (!merged.Contains(url, StringComparer.OrdinalIgnoreCase))
                merged.Add(url);
            if (!externalSet.Contains(url))
                nextOwned.Add(url);
        }

        return merged;
    }

    static bool FirefoxExtensionInstallPolicyNeedsMutation(List<string> desiredUrls)
    {
        Dictionary<string, object> state =
            ReadJson(BrowserStatePath) ??
            new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        List<string> previousOwned = GetStringList(state, "firefoxOwnedInstallUrls");
        List<string> current = ReadFirefoxInstallPolicyUrls();
        List<string> nextOwned;
        List<string> merged = MergeManagedFirefoxInstallUrls(
            current,
            previousOwned,
            desiredUrls,
            out nextOwned);

        return !current.SequenceEqual(merged, StringComparer.OrdinalIgnoreCase);
    }

    static void ApplyFirefoxExtensionInstallPolicy(List<string> desiredUrls)
    {
        const string path = @"Software\Policies\Mozilla\Firefox\Extensions\Install";

        Dictionary<string, object> state =
            ReadJson(BrowserStatePath) ??
            new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        List<string> previousOwned = GetStringList(state, "firefoxOwnedInstallUrls");
        List<string> current = ReadFirefoxInstallPolicyUrls();
        List<string> nextOwned;
        List<string> merged = MergeManagedFirefoxInstallUrls(
            current,
            previousOwned,
            desiredUrls,
            out nextOwned);

        bool same = current.SequenceEqual(merged, StringComparer.OrdinalIgnoreCase);
        if (!same)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(path))
            {
                if (key == null)
                    throw new Exception("Could not open Firefox Extensions.Install policy.");

                foreach (string name in key.GetValueNames())
                {
                    int number;
                    if (Int32.TryParse(name, NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
                        key.DeleteValue(name, false);
                }

                for (int i = 0; i < merged.Count; i++)
                {
                    key.SetValue(
                        (i + 1).ToString(CultureInfo.InvariantCulture),
                        merged[i],
                        RegistryValueKind.String);
                }
            }

            if (merged.Count == 0)
                DeleteRegistryKeyIfEmpty("HKCU", path);
        }

        state["firefoxOwnedInstallUrls"] = nextOwned.ToArray();
        WriteJson(BrowserStatePath, state);

        Console.WriteLine();
        Console.WriteLine(
            "Firefox signed extension install requests: " +
            desiredUrls.Count.ToString(CultureInfo.InvariantCulture) + ".");
        if (previousOwned.Count > 0 && nextOwned.Count == 0)
            Console.WriteLine("WGDot-owned Firefox extension install policy entries were removed.");
    }

    static void ApplyBraveBrowserOptions(
        Dictionary<string, object> browser,
        List<string> selectedOptions)
    {
        var selected = new HashSet<string>(
            selectedOptions ?? new List<string>(),
            StringComparer.OrdinalIgnoreCase);

        Dictionary<string, object> state =
            ReadJson(BrowserStatePath) ??
            new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        var reviewed = new HashSet<string>(
            GetStringList(state, "braveGuidedReviewedOptions"),
            StringComparer.OrdinalIgnoreCase);
        reviewed.IntersectWith(selected);

        var storeOptions = new List<Dictionary<string, object>>();
        var braveSettingsOptions = new List<Dictionary<string, object>>();

        foreach (object rawOption in GetList(browser, "options"))
        {
            var option = AsDictionary(rawOption);
            string id = GetString(option, "id");
            if (!selected.Contains(id) || reviewed.Contains(id)) continue;

            string kind = GetString(option, "kind");
            if (String.Equals(kind, "chrome-web-store", StringComparison.OrdinalIgnoreCase))
                storeOptions.Add(option);
            else if (String.Equals(kind, "brave-mv2-settings", StringComparison.OrdinalIgnoreCase))
                braveSettingsOptions.Add(option);
        }

        if (storeOptions.Count == 0 && braveSettingsOptions.Count == 0)
        {
            state["braveGuidedReviewedOptions"] = reviewed.ToArray();
            WriteJson(BrowserStatePath, state);
            return;
        }

        Console.WriteLine();
        Console.WriteLine(GetString(browser, "notice"));

        if (braveSettingsOptions.Count > 0)
        {
            Console.WriteLine();
            Console.WriteLine("uBlock Origin uses Brave's supported Manifest V2 extension page.");
            if (ReadYesNo(
                "Open Brave's Manifest V2 extension settings for uBlock Origin? [y/N]",
                false))
            {
                foreach (Dictionary<string, object> option in braveSettingsOptions)
                {
                    OpenBraveInternalUrl(GetString(option, "settingsUrl"));
                    reviewed.Add(GetString(option, "id"));
                }
            }
        }

        if (storeOptions.Count > 0)
        {
            Console.WriteLine();
            Console.WriteLine(
                "Selected Brave Chrome Web Store pages: " +
                storeOptions.Count.ToString(CultureInfo.InvariantCulture) + ".");
            if (ReadYesNo(
                "Open the selected official Chrome Web Store pages for manual Add to Brave approval? [y/N]",
                false))
            {
                foreach (Dictionary<string, object> option in storeOptions)
                {
                    OpenUrl(GetString(option, "storeUrl"));
                    reviewed.Add(GetString(option, "id"));
                }
            }
        }

        state["braveGuidedReviewedOptions"] = reviewed.ToArray();
        WriteJson(BrowserStatePath, state);
    }

    static string FindBraveExecutable()
    {
        const string appPath =
            @"Software\Microsoft\Windows\CurrentVersion\App Paths\brave.exe";

        foreach (RegistryKey root in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            try
            {
                using (RegistryKey key = root.OpenSubKey(appPath, false))
                {
                    if (key != null)
                    {
                        string registered = Convert.ToString(key.GetValue(null, ""));
                        if (!String.IsNullOrWhiteSpace(registered) && File.Exists(registered))
                            return registered;
                    }
                }
            }
            catch
            {
            }
        }

        string[] roots =
        {
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
        };

        foreach (string root in roots
            .Where(x => !String.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            string candidate = Path.Combine(
                root,
                "BraveSoftware",
                "Brave-Browser",
                "Application",
                "brave.exe");
            if (File.Exists(candidate)) return candidate;
        }

        return "";
    }

    static void OpenBraveInternalUrl(string url)
    {
        if (!String.Equals(
            url,
            "brave://settings/extensions/v2",
            StringComparison.OrdinalIgnoreCase))
            throw new Exception("Unsupported Brave internal setup URL.");

        string braveExe = FindBraveExecutable();
        if (String.IsNullOrWhiteSpace(braveExe))
        {
            Console.WriteLine(
                "Brave executable was not found. Open brave://settings/extensions/v2 manually and enable uBlock Origin.");
            return;
        }

        var psi = new ProcessStartInfo();
        psi.FileName = braveExe;
        psi.Arguments = "\"" + url + "\"";
        psi.UseShellExecute = true;
        Process.Start(psi);
    }

    static void OpenUrl(string url)
    {
        if (!Uri.IsWellFormedUriString(url, UriKind.Absolute))
            throw new Exception("Invalid browser URL: " + url);

        Uri uri = new Uri(url);
        if (!String.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            throw new Exception("WGDot only opens HTTPS browser setup URLs.");

        var psi = new ProcessStartInfo();
        psi.FileName = url;
        psi.UseShellExecute = true;
        Process.Start(psi);
    }

    static List<IniSection> ReadIniSections(string path)
    {
        var sections = new List<IniSection>();
        IniSection current = null;

        if (!File.Exists(path)) return sections;

        foreach (string rawLine in File.ReadAllLines(path))
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#"))
                continue;

            if (line.StartsWith("[") && line.EndsWith("]") && line.Length > 2)
            {
                current = new IniSection();
                current.Name = line.Substring(1, line.Length - 2);
                sections.Add(current);
                continue;
            }

            int equals = line.IndexOf('=');
            if (current == null || equals <= 0) continue;

            string key = line.Substring(0, equals).Trim();
            string value = line.Substring(equals + 1).Trim();
            current.Values[key] = value;
        }

        return sections;
    }

    static string SerializeIniSections(List<IniSection> sections)
    {
        var sb = new StringBuilder();
        foreach (IniSection section in sections)
        {
            if (String.IsNullOrWhiteSpace(section.Name)) continue;
            sb.Append('[').Append(section.Name).Append("]\r\n");
            foreach (KeyValuePair<string, string> pair in section.Values)
                sb.Append(pair.Key).Append('=').Append(pair.Value ?? "").Append("\r\n");
            sb.Append("\r\n");
        }
        return sb.ToString();
    }

    static void WriteIniSectionsIfChanged(
        string path,
        List<IniSection> sections,
        string operation)
    {
        string next = SerializeIniSections(sections);
        string current = File.Exists(path) ? File.ReadAllText(path) : "";
        if (String.Equals(current, next, StringComparison.Ordinal)) return;

        if (File.Exists(path))
            CreateBackup(path, operation);

        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, next, new UTF8Encoding(false));
    }

    static string GetIniDefaultPath(List<IniSection> sections)
    {
        foreach (IniSection section in sections)
        {
            if (!section.Name.StartsWith("Install", StringComparison.OrdinalIgnoreCase))
                continue;
            string value;
            if (section.Values.TryGetValue("Default", out value) &&
                !String.IsNullOrWhiteSpace(value))
                return value;
        }

        foreach (IniSection section in sections)
        {
            if (!section.Name.StartsWith("Profile", StringComparison.OrdinalIgnoreCase))
                continue;

            string isDefault;
            string path;
            if (section.Values.TryGetValue("Default", out isDefault) &&
                String.Equals(isDefault, "1", StringComparison.OrdinalIgnoreCase) &&
                section.Values.TryGetValue("Path", out path) &&
                !String.IsNullOrWhiteSpace(path))
                return path;
        }

        return "";
    }

    static string GetFirefoxDefaultProfilePath(string firefoxRoot)
    {
        string profilesPath = Path.Combine(firefoxRoot, "profiles.ini");
        string installsPath = Path.Combine(firefoxRoot, "installs.ini");

        List<IniSection> profiles = ReadIniSections(profilesPath);
        string fromProfiles = GetIniDefaultPath(profiles);
        if (!String.IsNullOrWhiteSpace(fromProfiles)) return fromProfiles;

        foreach (IniSection section in ReadIniSections(installsPath))
        {
            string value;
            if (section.Values.TryGetValue("Default", out value) &&
                !String.IsNullOrWhiteSpace(value))
                return value;
        }

        return "";
    }

    static bool FirefoxProfileRegistered(string firefoxRoot, string relativePath)
    {
        string profilesPath = Path.Combine(firefoxRoot, "profiles.ini");
        foreach (IniSection section in ReadIniSections(profilesPath))
        {
            if (!section.Name.StartsWith("Profile", StringComparison.OrdinalIgnoreCase))
                continue;

            string path;
            if (section.Values.TryGetValue("Path", out path) &&
                String.Equals(
                    (path ?? "").Replace('\\', '/'),
                    (relativePath ?? "").Replace('\\', '/'),
                    StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    static bool IsProcessRunning(string processName)
    {
        Process[] processes = Process.GetProcessesByName(processName);
        try
        {
            return processes.Length > 0;
        }
        finally
        {
            foreach (Process process in processes)
                process.Dispose();
        }
    }

    static bool WaitForProcessToAppear(string processName, int timeoutMs)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        do
        {
            if (IsProcessRunning(processName))
                return true;
            System.Threading.Thread.Sleep(200);
        }
        while (stopwatch.ElapsedMilliseconds < timeoutMs);

        return IsProcessRunning(processName);
    }

    static void WaitForProcessToExit(string processName)
    {
        int emptyPasses = 0;
        while (emptyPasses < 4)
        {
            if (IsProcessRunning(processName))
                emptyPasses = 0;
            else
                emptyPasses++;

            System.Threading.Thread.Sleep(500);
        }
    }

    static string EnsureWgdotFirefoxProfile(string firefoxRoot)
    {
        const string relativePath = "Profiles/wgdot.betterfox";
        string profilesPath = Path.Combine(firefoxRoot, "profiles.ini");
        Directory.CreateDirectory(firefoxRoot);
        Directory.CreateDirectory(
            Path.Combine(firefoxRoot, relativePath.Replace('/', Path.DirectorySeparatorChar)));

        List<IniSection> sections = ReadIniSections(profilesPath);
        if (sections.Count == 0)
        {
            var general = new IniSection();
            general.Name = "General";
            general.Values["StartWithLastProfile"] = "1";
            general.Values["Version"] = "2";
            sections.Add(general);
        }

        IniSection profile = sections.FirstOrDefault(x =>
        {
            if (!x.Name.StartsWith("Profile", StringComparison.OrdinalIgnoreCase)) return false;
            string path;
            return x.Values.TryGetValue("Path", out path) &&
                String.Equals(
                    path.Replace('\\', '/'),
                    relativePath,
                    StringComparison.OrdinalIgnoreCase);
        });

        if (profile == null)
        {
            int nextIndex = 0;
            foreach (IniSection section in sections)
            {
                if (!section.Name.StartsWith("Profile", StringComparison.OrdinalIgnoreCase))
                    continue;
                int value;
                if (Int32.TryParse(
                    section.Name.Substring("Profile".Length),
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out value))
                    nextIndex = Math.Max(nextIndex, value + 1);
            }

            profile = new IniSection();
            profile.Name = "Profile" + nextIndex.ToString(CultureInfo.InvariantCulture);
            profile.Values["Name"] = "WGDot Betterfox";
            profile.Values["IsRelative"] = "1";
            profile.Values["Path"] = relativePath;
            sections.Add(profile);
            WriteIniSectionsIfChanged(
                profilesPath,
                sections,
                "browser-firefox-profiles");
        }

        return relativePath;
    }

    static void SetFirefoxDefaultProfile(
        string firefoxRoot,
        string targetRelativePath,
        string previousDefault)
    {
        string profilesPath = Path.Combine(firefoxRoot, "profiles.ini");
        List<IniSection> profiles = ReadIniSections(profilesPath);
        bool foundTarget = false;

        foreach (IniSection section in profiles)
        {
            if (!section.Name.StartsWith("Profile", StringComparison.OrdinalIgnoreCase))
                continue;

            string path;
            bool isTarget =
                section.Values.TryGetValue("Path", out path) &&
                String.Equals(
                    path.Replace('\\', '/'),
                    targetRelativePath.Replace('\\', '/'),
                    StringComparison.OrdinalIgnoreCase);
            if (isTarget)
            {
                section.Values["Default"] = "1";
                foundTarget = true;
            }
            else
            {
                section.Values.Remove("Default");
            }
        }

        if (!foundTarget)
            throw new Exception("WGDot Firefox profile is not registered in profiles.ini.");

        List<IniSection> profileInstalls = profiles
            .Where(x => x.Name.StartsWith("Install", StringComparison.OrdinalIgnoreCase))
            .ToList();
        foreach (IniSection section in profileInstalls)
        {
            string current;
            bool matchesPrevious =
                section.Values.TryGetValue("Default", out current) &&
                String.Equals(
                    (current ?? "").Replace('\\', '/'),
                    (previousDefault ?? "").Replace('\\', '/'),
                    StringComparison.OrdinalIgnoreCase);
            if (profileInstalls.Count == 1 || matchesPrevious)
                section.Values["Default"] = targetRelativePath;
        }
        WriteIniSectionsIfChanged(
            profilesPath,
            profiles,
            "browser-firefox-default");

        string installsPath = Path.Combine(firefoxRoot, "installs.ini");
        if (File.Exists(installsPath))
        {
            List<IniSection> installs = ReadIniSections(installsPath);
            foreach (IniSection section in installs)
            {
                string current;
                bool matchesPrevious =
                    section.Values.TryGetValue("Default", out current) &&
                    String.Equals(
                        (current ?? "").Replace('\\', '/'),
                        (previousDefault ?? "").Replace('\\', '/'),
                        StringComparison.OrdinalIgnoreCase);
                if (installs.Count == 1 || matchesPrevious)
                    section.Values["Default"] = targetRelativePath;
            }
            WriteIniSectionsIfChanged(
                installsPath,
                installs,
                "browser-firefox-default");
        }
    }

    static void RestoreFirefoxDefaultProfile(
        string firefoxRoot,
        string previousDefault,
        string wgdotRelativePath)
    {
        string currentDefault = GetFirefoxDefaultProfilePath(firefoxRoot);
        if (!String.Equals(
            (currentDefault ?? "").Replace('\\', '/'),
            (wgdotRelativePath ?? "").Replace('\\', '/'),
            StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine(
                "Firefox default profile changed outside WGDot; WGDot will not override the user's newer choice.");
            return;
        }

        string profilesPath = Path.Combine(firefoxRoot, "profiles.ini");
        List<IniSection> profiles = ReadIniSections(profilesPath);

        foreach (IniSection section in profiles)
        {
            if (section.Name.StartsWith("Profile", StringComparison.OrdinalIgnoreCase))
            {
                string path;
                bool isPrevious =
                    !String.IsNullOrWhiteSpace(previousDefault) &&
                    section.Values.TryGetValue("Path", out path) &&
                    String.Equals(
                        path.Replace('\\', '/'),
                        previousDefault.Replace('\\', '/'),
                        StringComparison.OrdinalIgnoreCase);
                if (isPrevious)
                    section.Values["Default"] = "1";
                else
                    section.Values.Remove("Default");
            }
            else if (section.Name.StartsWith("Install", StringComparison.OrdinalIgnoreCase))
            {
                string value;
                if (section.Values.TryGetValue("Default", out value) &&
                    String.Equals(
                        (value ?? "").Replace('\\', '/'),
                        wgdotRelativePath.Replace('\\', '/'),
                        StringComparison.OrdinalIgnoreCase))
                {
                    if (String.IsNullOrWhiteSpace(previousDefault))
                        section.Values.Remove("Default");
                    else
                        section.Values["Default"] = previousDefault;
                }
            }
        }

        WriteIniSectionsIfChanged(
            profilesPath,
            profiles,
            "browser-firefox-default-rollback");

        string installsPath = Path.Combine(firefoxRoot, "installs.ini");
        if (File.Exists(installsPath))
        {
            List<IniSection> installs = ReadIniSections(installsPath);
            foreach (IniSection section in installs)
            {
                string value;
                if (!section.Values.TryGetValue("Default", out value) ||
                    !String.Equals(
                        (value ?? "").Replace('\\', '/'),
                        wgdotRelativePath.Replace('\\', '/'),
                        StringComparison.OrdinalIgnoreCase))
                    continue;

                if (String.IsNullOrWhiteSpace(previousDefault))
                    section.Values.Remove("Default");
                else
                    section.Values["Default"] = previousDefault;
            }
            WriteIniSectionsIfChanged(
                installsPath,
                installs,
                "browser-firefox-default-rollback");
        }
    }

    static void ApplyBetterfox(
        Dictionary<string, object> option,
        bool enable,
        string firefoxRoot)
    {
        const string wgdotRelativePath = "Profiles/wgdot.betterfox";
        Dictionary<string, object> state =
            ReadJson(BrowserStatePath) ??
            new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, object> betterfoxState = GetDictionary(state, "betterfox");

        if (!enable)
        {
            if (GetBool(betterfoxState, "defaultChanged"))
            {
                if (IsProcessRunning("firefox"))
                    throw new Exception(
                        "Firefox is running. Close Firefox before WGDot restores the previous default profile.");

                RestoreFirefoxDefaultProfile(
                    firefoxRoot,
                    GetString(betterfoxState, "previousDefaultProfile"),
                    wgdotRelativePath);
                betterfoxState["defaultChanged"] = false;
            }

            string managedProfile = Path.Combine(
                firefoxRoot,
                wgdotRelativePath.Replace('/', Path.DirectorySeparatorChar));
            string managedUserJs = Path.Combine(managedProfile, "user.js");
            string expectedHash = GetString(betterfoxState, "lastUserJsSha256");
            if (File.Exists(managedUserJs) && !String.IsNullOrWhiteSpace(expectedHash))
            {
                string currentHash = Sha256OrNull(managedUserJs);
                if (String.Equals(currentHash, expectedHash, StringComparison.OrdinalIgnoreCase))
                {
                    CreateBackup(managedUserJs, "browser-betterfox-rollback");
                    SafeDeleteFile(managedUserJs);
                    Console.WriteLine("WGDot Betterfox user.js removed; the dedicated profile was preserved.");
                }
                else
                {
                    Console.WriteLine(
                        "WGDot Betterfox user.js was modified after setup; leaving it unchanged.");
                }
            }

            betterfoxState["lastUserJsSha256"] = "";
            betterfoxState["defaultProfileReviewed"] = false;
            state["betterfox"] = betterfoxState;
            WriteJson(BrowserStatePath, state);
            return;
        }

        if (option == null)
            throw new Exception("Betterfox is selected but its manifest definition is missing.");

        string sourceUrl = GetString(option, "sourceUrl");
        Uri sourceUri;
        if (!Uri.TryCreate(sourceUrl, UriKind.Absolute, out sourceUri) ||
            !String.Equals(sourceUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
            !String.Equals(sourceUri.Host, "raw.githubusercontent.com", StringComparison.OrdinalIgnoreCase))
            throw new Exception("Betterfox source must be the approved upstream GitHub HTTPS URL.");

        if (!FirefoxProfileRegistered(firefoxRoot, wgdotRelativePath) &&
            IsProcessRunning("firefox"))
            throw new Exception(
                "Firefox is running. Close Firefox before WGDot creates the dedicated Betterfox profile.");

        string relativePath = EnsureWgdotFirefoxProfile(firefoxRoot);
        string profilePath = Path.Combine(
            firefoxRoot,
            relativePath.Replace('/', Path.DirectorySeparatorChar));
        string userJs = Path.Combine(profilePath, "user.js");
        Directory.CreateDirectory(profilePath);

        string temp = Path.Combine(
            CacheRoot,
            "betterfox-user-" + Guid.NewGuid().ToString("N") + ".js");
        Directory.CreateDirectory(CacheRoot);
        try
        {
            using (var client = new WebClient())
            {
                client.Headers[HttpRequestHeader.UserAgent] = "wgdot";
                client.DownloadFile(sourceUrl, temp);
            }

            string downloadedHash = Sha256OrNull(temp);
            if (String.IsNullOrWhiteSpace(downloadedHash))
                throw new Exception("Downloaded Betterfox user.js is empty or unreadable.");

            if (!String.Equals(
                Sha256OrNull(userJs),
                downloadedHash,
                StringComparison.OrdinalIgnoreCase))
            {
                if (File.Exists(userJs))
                    CreateBackup(userJs, "browser-betterfox-userjs");
                File.Copy(temp, userJs, true);
            }

            betterfoxState["lastUserJsSha256"] = downloadedHash;
            betterfoxState["profilePath"] = relativePath;
        }
        finally
        {
            SafeDeleteFile(temp);
        }

        bool alreadyManagedDefault = GetBool(betterfoxState, "defaultChanged");
        bool defaultProfileReviewed = GetBool(betterfoxState, "defaultProfileReviewed");
        string currentDefault = GetFirefoxDefaultProfilePath(firefoxRoot);
        bool alreadyDefault = String.Equals(
            (currentDefault ?? "").Replace('\\', '/'),
            relativePath.Replace('\\', '/'),
            StringComparison.OrdinalIgnoreCase);

        if (!alreadyDefault && !alreadyManagedDefault && !defaultProfileReviewed)
        {
            WriteTitle("Firefox Betterfox default-profile review");
            Console.WriteLine("Betterfox is installed only in a dedicated WGDot Firefox profile:");
            Console.WriteLine("  " + relativePath);
            Console.WriteLine();
            Console.WriteLine("Existing Firefox profiles are preserved.");
            Console.WriteLine("Current default: " +
                (String.IsNullOrWhiteSpace(currentDefault) ? "(none detected)" : currentDefault));
            Console.WriteLine();
            if (ReadYesNo("Make the WGDot Betterfox profile the Firefox default? [y/N]", false))
            {
                if (IsProcessRunning("firefox"))
                    throw new Exception(
                        "Firefox is running. Close Firefox before WGDot changes the default Firefox profile.");

                betterfoxState["previousDefaultProfile"] = currentDefault ?? "";
                SetFirefoxDefaultProfile(firefoxRoot, relativePath, currentDefault);
                betterfoxState["defaultChanged"] = true;
                Console.WriteLine("WGDot Betterfox profile is now the Firefox default.");
            }
            else
            {
                Console.WriteLine("WGDot Betterfox profile created, but the Firefox default was not changed.");
            }
            betterfoxState["defaultProfileReviewed"] = true;
        }

        state["betterfox"] = betterfoxState;
        WriteJson(BrowserStatePath, state);
        Console.WriteLine("Betterfox user.js configured in the dedicated WGDot Firefox profile.");
    }

    static bool ReadYesNo(string prompt, bool defaultYes)
    {
        Console.Write(prompt + " ");
        string value = (Console.ReadLine() ?? "").Trim();
        if (String.IsNullOrWhiteSpace(value)) return defaultYes;
        return Regex.IsMatch(value, "^[Yy]$");
    }

    static void WriteTitle(string subtitle)
    {
        try
        {
            if (!Console.IsOutputRedirected) Console.Clear();
        }
        catch
        {
        }

        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine("WGDot");
        Console.ResetColor();

        if (!String.IsNullOrWhiteSpace(subtitle))
        {
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.WriteLine(subtitle);
            Console.ResetColor();
        }

        Console.WriteLine();
    }

    static void Pause()
    {
        Console.WriteLine();
        Console.Write("Press any key to continue.");
        try
        {
            if (!Console.IsInputRedirected) Console.ReadKey(true);
        }
        catch
        {
        }
    }

    static void ValidateBranchName(string branch)
    {
        if (String.IsNullOrWhiteSpace(branch) ||
            !Regex.IsMatch(branch, "^[A-Za-z0-9._/-]+$") ||
            branch.Contains("..") ||
            branch.Contains("@{") ||
            branch.StartsWith("/") ||
            branch.EndsWith("/"))
            throw new Exception("Invalid remote branch name.");
    }

    static string GetOption(string[] args, string name)
    {
        for (int i = 0; i < args.Length; i++)
        {
            if (String.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 >= args.Length) throw new Exception("Missing value for " + name + ".");
                return args[i + 1];
            }
        }
        return "";
    }

    static bool ExecutableExists(string name)
    {
        ProcResult where = Run("where.exe", Q(name), null);
        return where.ExitCode == 0;
    }

    static bool IsPathWithinRoot(string path, string root)
    {
        if (String.IsNullOrWhiteSpace(path) || String.IsNullOrWhiteSpace(root))
            return false;

        try
        {
            string fullPath = Path.GetFullPath(path);
            string fullRoot = Path.GetFullPath(root)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string rootPrefix = fullRoot + Path.DirectorySeparatorChar;
            return String.Equals(fullPath, fullRoot, StringComparison.OrdinalIgnoreCase) ||
                fullPath.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    static string GetWindowsAppsRoot()
    {
        return Path.GetFullPath(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Microsoft",
            "WindowsApps"));
    }

    static string FindWingetExe()
    {
        string windowsApps = GetWindowsAppsRoot();
        string alias = Path.GetFullPath(Path.Combine(windowsApps, "winget.exe"));
        return IsPathWithinRoot(alias, windowsApps) && File.Exists(alias) ? alias : "";
    }

    static string RequireWingetExe()
    {
        EnsureWingetAvailable();
        string winget = FindWingetExe();
        if (String.IsNullOrWhiteSpace(winget))
            throw new Exception(
                "Microsoft App Installer is available, but its trusted winget.exe execution alias could not be resolved.");
        return winget;
    }

    static void RegisterCurrentUserAppInstaller()
    {
        ProcResult register = Run(
            "powershell.exe",
            "-NoProfile -Command " + Q(
                "$ErrorActionPreference='SilentlyContinue'; " +
                "Add-AppxPackage -RegisterByFamilyName -MainPackage Microsoft.DesktopAppInstaller_8wekyb3d8bbwe"),
            null);

        // Registration is best-effort here. The subsequent winget probe is
        // authoritative and gives a concrete error if App Installer is absent.
        if (register.ExitCode != 0)
            System.Threading.Thread.Sleep(500);
    }

    static int EnsureWingetAvailable()
    {
        string winget = FindWingetExe();
        if (!String.IsNullOrWhiteSpace(winget))
            return 0;

        WriteTitle("WinGet requirement");
        Console.WriteLine("WinGet is not available. WGDot requires Windows Package Manager.");
        Console.WriteLine("Installing Microsoft's App Installer / WinGet bootstrap automatically...");
        Console.WriteLine();

        if (!IsAdministrator())
        {
            int code = RunElevatedSelfWithExitCode("ensure-winget");
            if (code != 0)
                throw new Exception(
                    "Automatic WinGet bootstrap failed with elevated WGDot exit code " +
                    code.ToString(CultureInfo.InvariantCulture) + ".");

            RegisterCurrentUserAppInstaller();
        }
        else
        {
            string script =
                "$ErrorActionPreference='Stop';" +
                "$ProgressPreference='SilentlyContinue';" +
                "Install-PackageProvider -Name NuGet -Force | Out-Null;" +
                "Install-Module -Name Microsoft.WinGet.Client -Force -Repository PSGallery -Scope AllUsers | Out-Null;" +
                "Import-Module Microsoft.WinGet.Client -Force;" +
                "Repair-WinGetPackageManager -Force -Latest;";

            ProcResult repair = RunInteractive(
                "powershell.exe",
                "-NoProfile -Command " + Q(script));

            if (repair.ExitCode != 0)
                throw new Exception(
                    "Microsoft WinGet bootstrap failed with exit " +
                    repair.ExitCode.ToString(CultureInfo.InvariantCulture) + ".");

            RegisterCurrentUserAppInstaller();
        }

        string windowsApps = GetWindowsAppsRoot();
        string currentPath = Environment.GetEnvironmentVariable("PATH") ?? "";
        if (currentPath.IndexOf(windowsApps, StringComparison.OrdinalIgnoreCase) < 0)
            Environment.SetEnvironmentVariable("PATH", currentPath + ";" + windowsApps);

        for (int i = 0; i < 40; i++)
        {
            winget = FindWingetExe();
            if (!String.IsNullOrWhiteSpace(winget))
            {
                ProcResult version = Run(winget, "--version", null);
                if (version.ExitCode == 0)
                {
                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine(
                        "WinGet ready: " +
                        LastUsefulLine(version.StdOut + "\n" + version.StdErr));
                    Console.ResetColor();
                    return 0;
                }
            }
            System.Threading.Thread.Sleep(250);
        }

        throw new Exception(
            "Microsoft App Installer was repaired, but winget.exe is still unavailable for the current user.");
    }

    static void RequireExecutable(string name, string error)
    {
        if (!ExecutableExists(name)) throw new Exception(error);
    }

    static ProcResult Run(string fileName, string arguments, string workingDirectory)
    {
        return RunCaptured(fileName, arguments, workingDirectory, 0);
    }

    static ProcResult RunWithTimeout(
        string fileName,
        string arguments,
        string workingDirectory,
        int timeoutMs)
    {
        if (timeoutMs <= 0) throw new ArgumentOutOfRangeException("timeoutMs");
        return RunCaptured(fileName, arguments, workingDirectory, timeoutMs);
    }

    static ProcResult RunCaptured(
        string fileName,
        string arguments,
        string workingDirectory,
        int timeoutMs, UpdateProvider privateGit = null)
    {
        var psi = new ProcessStartInfo();
        psi.FileName = fileName;
        psi.Arguments = arguments;
        psi.UseShellExecute = false;
        psi.RedirectStandardOutput = true;
        psi.RedirectStandardError = true;
        psi.CreateNoWindow = true;
        if (!String.IsNullOrWhiteSpace(workingDirectory)) psi.WorkingDirectory = workingDirectory;

        if(privateGit!=null)
        {
            foreach(string key in psi.EnvironmentVariables.Keys.Cast<string>().ToArray())
                if(key.StartsWith("GIT_TRACE",StringComparison.OrdinalIgnoreCase)||key.StartsWith("GIT_CONFIG",StringComparison.OrdinalIgnoreCase)||key=="GIT_CURL_VERBOSE"||key=="GIT_SSL_NO_VERIFY"||key=="GIT_ASKPASS")psi.EnvironmentVariables.Remove(key);
            psi.EnvironmentVariables["GIT_TERMINAL_PROMPT"]="0";
            psi.EnvironmentVariables["GIT_CONFIG_COUNT"]="4";
            psi.EnvironmentVariables["GIT_CONFIG_KEY_0"]="http."+privateGit.Origin+"/.extraheader";
            psi.EnvironmentVariables["GIT_CONFIG_VALUE_0"]="Authorization: Basic "+Convert.ToBase64String(Encoding.UTF8.GetBytes(privateGit.Username+":"+privateGit.Token));
            psi.EnvironmentVariables["GIT_CONFIG_KEY_1"]="http.followRedirects";psi.EnvironmentVariables["GIT_CONFIG_VALUE_1"]="false";
            psi.EnvironmentVariables["GIT_CONFIG_KEY_2"]="http.sslVerify";psi.EnvironmentVariables["GIT_CONFIG_VALUE_2"]="true";
            psi.EnvironmentVariables["GIT_CONFIG_KEY_3"]="credential.helper";psi.EnvironmentVariables["GIT_CONFIG_VALUE_3"]="";
        }
        var stdout = new StringBuilder();
        var stderr = new StringBuilder();
        object stdoutLock = new object();
        object stderrLock = new object();

        using (var p = new Process())
        {
            p.StartInfo = psi;
            p.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
            {
                if (e.Data == null) return;
                lock (stdoutLock) stdout.AppendLine(e.Data);
            };
            p.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
            {
                if (e.Data == null) return;
                lock (stderrLock) stderr.AppendLine(e.Data);
            };

            p.Start();
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();

            bool exited = true;
            if (timeoutMs > 0)
                exited = p.WaitForExit(timeoutMs);
            else
                p.WaitForExit();

            if (!exited)
            {
                try { p.Kill(); } catch { }
                try { p.WaitForExit(5000); } catch { }

                string timedOutStdOut;
                string timedOutStdErr;
                lock (stdoutLock) timedOutStdOut = stdout.ToString();
                lock (stderrLock) timedOutStdErr = stderr.ToString();

                return new ProcResult
                {
                    ExitCode = -1,
                    StdOut = timedOutStdOut,
                    StdErr = timedOutStdErr,
                    TimedOut = true
                };
            }

            // Required by .NET Framework after asynchronous output reads so
            // the final OutputDataReceived/ErrorDataReceived events are flushed.
            p.WaitForExit();

            string capturedStdOut;
            string capturedStdErr;
            lock (stdoutLock) capturedStdOut = stdout.ToString();
            lock (stderrLock) capturedStdErr = stderr.ToString();

            return new ProcResult
            {
                ExitCode = p.ExitCode,
                StdOut = capturedStdOut,
                StdErr = capturedStdErr,
                TimedOut = false
            };
        }
    }

    static ProcResult RunInteractiveStagedRuntime(string fileName, string arguments)
    {
        var psi = new ProcessStartInfo();
        psi.FileName = fileName;
        psi.Arguments = arguments;
        psi.UseShellExecute = false;
        psi.RedirectStandardOutput = false;
        psi.RedirectStandardError = false;
        psi.CreateNoWindow = false;
        psi.EnvironmentVariables["WGDOT_SKIP_RUNTIME_REFRESH"] = "1";

        using (Process p = Process.Start(psi))
        {
            p.WaitForExit();
            return new ProcResult { ExitCode = p.ExitCode, StdOut = "", StdErr = "" };
        }
    }

    static ProcResult RunInteractiveWithTimeout(
        string fileName,
        string arguments,
        int timeoutMs)
    {
        if (timeoutMs <= 0) throw new ArgumentOutOfRangeException("timeoutMs");

        var psi = new ProcessStartInfo();
        psi.FileName = fileName;
        psi.Arguments = arguments;
        psi.UseShellExecute = false;
        psi.RedirectStandardOutput = false;
        psi.RedirectStandardError = false;
        psi.CreateNoWindow = false;

        using (Process p = Process.Start(psi))
        {
            if (p.WaitForExit(timeoutMs))
            {
                return new ProcResult
                {
                    ExitCode = p.ExitCode,
                    StdOut = "",
                    StdErr = "",
                    TimedOut = false
                };
            }

            try
            {
                ProcResult taskkill = Run(
                    "taskkill.exe",
                    "/PID " + p.Id.ToString(CultureInfo.InvariantCulture) + " /T /F",
                    null);
                if (taskkill.ExitCode != 0 && !p.HasExited)
                    p.Kill();
            }
            catch
            {
                try { if (!p.HasExited) p.Kill(); } catch { }
            }

            try { p.WaitForExit(5000); } catch { }

            return new ProcResult
            {
                ExitCode = -1,
                StdOut = "",
                StdErr = "",
                TimedOut = true
            };
        }
    }

    static ProcResult RunInteractiveInDirectory(
        string fileName,
        string arguments,
        string workingDirectory)
    {
        var psi = new ProcessStartInfo();
        psi.FileName = fileName;
        psi.Arguments = arguments;
        psi.WorkingDirectory = workingDirectory;
        psi.UseShellExecute = false;
        psi.RedirectStandardOutput = false;
        psi.RedirectStandardError = false;
        psi.CreateNoWindow = false;

        using (Process p = Process.Start(psi))
        {
            p.WaitForExit();
            return new ProcResult { ExitCode = p.ExitCode, StdOut = "", StdErr = "" };
        }
    }

    static ProcResult RunInteractive(string fileName, string arguments)
    {
        var psi = new ProcessStartInfo();
        psi.FileName = fileName;
        psi.Arguments = arguments;
        psi.UseShellExecute = false;
        psi.RedirectStandardOutput = false;
        psi.RedirectStandardError = false;
        psi.CreateNoWindow = false;

        using (Process p = Process.Start(psi))
        {
            p.WaitForExit();
            return new ProcResult { ExitCode = p.ExitCode, StdOut = "", StdErr = "" };
        }
    }

    static string LastUsefulLine(string value)
    {
        if (String.IsNullOrWhiteSpace(value)) return "unknown error";
        string[] lines = value.Replace("\r", "").Split('\n');
        for (int i = lines.Length - 1; i >= 0; i--)
            if (!String.IsNullOrWhiteSpace(lines[i])) return lines[i].Trim();
        return "unknown error";
    }

    static string Q(string value)
    {
        return "\"" + (value ?? "").Replace("\"", "\\\"") + "\"";
    }

    static int SelfTest()
    {
        SelectorSelfTest();
        string temp = Path.Combine(Path.GetTempPath(), "wgdot-native-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);

        try
        {
            string file = Path.Combine(temp, "x.txt");
            File.WriteAllText(file, "wgdot", Encoding.UTF8);
            string hash = Sha256OrNull(file);
            if (String.IsNullOrWhiteSpace(hash) || hash.Length != 64)
                throw new Exception("SHA-256 self-test failed.");

            string expanded = Environment.ExpandEnvironmentVariables("%LOCALAPPDATA%\\wgdot");
            if (String.IsNullOrWhiteSpace(expanded) || expanded.IndexOf("wgdot", StringComparison.OrdinalIgnoreCase) < 0)
                throw new Exception("Environment expansion self-test failed.");


            string runtimeCopySource = Path.Combine(temp, "runtime-copy-source.bin");
            string runtimeCopyDestination = Path.Combine(temp, "runtime-copy-destination.bin");
            File.WriteAllText(runtimeCopySource, "new-runtime", Encoding.ASCII);
            File.WriteAllText(runtimeCopyDestination, "old-runtime", Encoding.ASCII);
            CopyRuntimeWithRetry(runtimeCopySource, runtimeCopyDestination);
            if (!String.Equals(
                    File.ReadAllText(runtimeCopyDestination, Encoding.ASCII),
                    "new-runtime",
                    StringComparison.Ordinal))
                throw new Exception("Runtime replacement helper self-test failed.");

            if (!String.Equals(ClassifyGpuHardwareVendor(@"PCI\VEN_1002&DEV_0000"), "amd", StringComparison.Ordinal) ||
                !String.Equals(ClassifyGpuHardwareVendor(@"PCI\VEN_10DE&DEV_0000"), "nvidia", StringComparison.Ordinal) ||
                !String.Equals(ClassifyGpuHardwareVendor(@"PCI\VEN_8086&DEV_0000"), "intel", StringComparison.Ordinal))
                throw new Exception("GPU PCI vendor classification self-test failed.");

            if (!String.Equals(ClassifyGpuDriverProvider("Advanced Micro Devices, Inc."), "amd", StringComparison.Ordinal) ||
                !String.Equals(ClassifyGpuDriverProvider("NVIDIA"), "nvidia", StringComparison.Ordinal) ||
                !String.Equals(ClassifyGpuDriverProvider("Intel Corporation"), "intel", StringComparison.Ordinal))
                throw new Exception("GPU driver-provider classification self-test failed.");

            ProcResult timeoutProbe = RunWithTimeout(
                "cmd.exe",
                "/d /c ping -n 3 127.0.0.1 >nul",
                null,
                100);
            if (!timeoutProbe.TimedOut)
                throw new Exception("Process timeout self-test failed.");

            var timeoutPackage = new Dictionary<string, object>();
            timeoutPackage["wingetInstallTimeoutSeconds"] = 45;
            if (GetWingetInstallTimeoutMs(timeoutPackage) != 45000)
                throw new Exception("WinGet install timeout manifest self-test failed.");

            if (!TweakRunsInElevatedBatch("clean-taskbar-items") ||
                !TweakRunsInElevatedBatch("disable-snap-assist") ||
                TweakRunsInElevatedBatch("flow-launcher-alt-p"))
                throw new Exception("Elevated tweak batching self-test failed.");

            if (!IsContinueInstallationConfirmationKey(ConsoleKey.UpArrow) ||
                !IsContinueInstallationConfirmationKey(ConsoleKey.DownArrow) ||
                !IsContinueInstallationConfirmationKey(ConsoleKey.N) ||
                IsContinueInstallationConfirmationKey(ConsoleKey.Y))
                throw new Exception("Installation quit confirmation self-test failed.");

            string discardRegistrySelfTestPath =
                @"Software\WGDot\SelfTest\" + Guid.NewGuid().ToString("N");
            CaptureRegistryOriginal(
                "selftest-discard",
                "HKCU",
                discardRegistrySelfTestPath,
                "DiscardMe");
            DiscardRegistryOriginalSnapshot(
                "selftest-discard",
                "HKCU",
                discardRegistrySelfTestPath,
                "DiscardMe");
            Dictionary<string, object> discardState = ReadJson(TweakStatePath);
            if (GetList(discardState, "registryOriginals").Any(raw =>
                String.Equals(
                    GetString(AsDictionary(raw), "tweakId"),
                    "selftest-discard",
                    StringComparison.OrdinalIgnoreCase)))
                throw new Exception("Registry snapshot discard self-test failed.");

            AiSelfTest(temp);
            Console.WriteLine("WGDot native runtime self-test passed.");
            return 0;
        }
        finally
        {
            SafeDeleteDirectory(temp);
        }
    }

    static void AddUserPath(string path)
    {
        using (RegistryKey key = Registry.CurrentUser.CreateSubKey("Environment"))
        {
            if (key == null) throw new Exception("Could not open HKCU\\Environment.");

            string current = Convert.ToString(key.GetValue("Path", "", RegistryValueOptions.DoNotExpandEnvironmentNames));
            string[] parts = (current ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            bool present = parts.Any(p => String.Equals(p.Trim().TrimEnd('\\'), path.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase));

            if (!present)
            {
                string next = String.IsNullOrWhiteSpace(current) ? path : current.TrimEnd(';') + ";" + path;
                key.SetValue("Path", next, RegistryValueKind.ExpandString);
            }
        }

        BroadcastEnvironmentChange();
    }

    static void BroadcastEnvironmentChange()
    {
        UIntPtr result;
        SendMessageTimeout(
            HwndBroadcast,
            WmSettingChange,
            UIntPtr.Zero,
            "Environment",
            SmtoAbortIfHung,
            5000,
            out result);
    }

    static string FindRepoRoot(string start)
    {
        DirectoryInfo d = new DirectoryInfo(start);
        for (int i = 0; i < 5 && d != null; i++, d = d.Parent)
        {
            if (File.Exists(Path.Combine(d.FullName, "wgdot", "manifest.json"))) return d.FullName;
        }
        return "";
    }

    static Dictionary<string, object> ReadJson(string path)
    {
        if (!File.Exists(path)) return null;
        string raw = File.ReadAllText(path);
        if (String.IsNullOrWhiteSpace(raw)) return null;
        return AsDictionary(Json.DeserializeObject(raw));
    }

    static string NormalizeSha256(string value, string fieldName)
    {
        string normalized = (value ?? "").Trim().ToLowerInvariant();
        if (!Regex.IsMatch(normalized, "^[0-9a-f]{64}$"))
            throw new Exception(fieldName + " must be a full SHA-256 digest.");
        return normalized;
    }

    static string Sha256Bytes(byte[] value)
    {
        using (SHA256 sha = SHA256.Create())
        {
            byte[] hash = sha.ComputeHash(value ?? new byte[0]);
            var result = new StringBuilder(hash.Length * 2);
            foreach (byte b in hash) result.Append(b.ToString("x2"));
            return result.ToString();
        }
    }

    static bool FixedTimeHexEquals(string left, string right)
    {
        if (left == null || right == null || left.Length != right.Length)
            return false;

        int difference = 0;
        for (int i = 0; i < left.Length; i++)
            difference |= left[i] ^ right[i];
        return difference == 0;
    }

    static Dictionary<string, object> ReadVerifiedJson(string path, string expectedSha256)
    {
        string expected = NormalizeSha256(expectedSha256, "Expected JSON digest");
        byte[] bytes = File.ReadAllBytes(path);
        string actual = Sha256Bytes(bytes);
        if (!FixedTimeHexEquals(expected, actual))
            throw new Exception("WGDot elevated handoff changed before elevation. Re-run the operation.");

        string raw = new UTF8Encoding(false, true).GetString(bytes);
        if (String.IsNullOrWhiteSpace(raw))
            throw new Exception("WGDot elevated handoff JSON was empty.");
        return AsDictionary(Json.DeserializeObject(raw));
    }

    static void WriteTextAtomic(string path, string value)
    {
        string parent = Path.GetDirectoryName(path);
        if (String.IsNullOrWhiteSpace(parent))
            throw new Exception("Text destination has no parent: " + path);

        Directory.CreateDirectory(parent);
        string tmp = path + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            File.WriteAllText(tmp, value, new UTF8Encoding(false));
            if (File.Exists(path))
            {
                try
                {
                    File.Replace(tmp, path, null);
                    return;
                }
                catch
                {
                    File.Copy(tmp, path, true);
                    SafeDeleteFile(tmp);
                    return;
                }
            }

            File.Move(tmp, path);
        }
        finally
        {
            SafeDeleteFile(tmp);
        }
    }

    static void WriteJson(string path, object value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, Json.Serialize(value), new UTF8Encoding(false));

        if (File.Exists(path))
        {
            try
            {
                File.Replace(tmp, path, null);
                return;
            }
            catch
            {
                SafeDeleteFile(path);
            }
        }

        File.Move(tmp, path);
    }

    static Dictionary<string, object> AsDictionary(object value)
    {
        var d = value as Dictionary<string, object>;
        return d ?? new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
    }

    static Dictionary<string, object> GetDictionary(Dictionary<string, object> dictionary, string key)
    {
        object value;
        if (!dictionary.TryGetValue(key, out value) || value == null)
            return new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        return AsDictionary(value);
    }

    static List<object> GetList(Dictionary<string, object> dictionary, string key)
    {
        object value;
        if (!dictionary.TryGetValue(key, out value) || value == null)
            return new List<object>();

        var enumerable = value as IEnumerable;
        if (enumerable == null || value is string)
            return new List<object>();

        var result = new List<object>();
        foreach (object item in enumerable) result.Add(item);
        return result;
    }

    static List<string> GetStringList(Dictionary<string, object> dictionary, string key)
    {
        return GetList(dictionary, key)
            .Where(x => x != null)
            .Select(Convert.ToString)
            .Where(x => !String.IsNullOrWhiteSpace(x))
            .ToList();
    }

    static string GetString(Dictionary<string, object> dictionary, string key)
    {
        object value;
        return dictionary.TryGetValue(key, out value) && value != null ? Convert.ToString(value) : "";
    }

    static int GetInt(Dictionary<string, object> dictionary, string key)
    {
        object value;
        if (!dictionary.TryGetValue(key, out value) || value == null) return 0;
        return Convert.ToInt32(value);
    }

    static bool GetBool(Dictionary<string, object> dictionary, string key)
    {
        object value;
        if (!dictionary.TryGetValue(key, out value) || value == null) return false;
        return Convert.ToBoolean(value);
    }

    static string Sha256OrNull(string path)
    {
        if (!File.Exists(path)) return null;

        using (var sha = SHA256.Create())
        using (var stream = File.OpenRead(path))
        {
            byte[] bytes = sha.ComputeHash(stream);
            var sb = new StringBuilder(bytes.Length * 2);
            foreach (byte b in bytes) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
    }

    static string NormalizeYaziDragListPath(string path)
    {
        if (String.IsNullOrWhiteSpace(path))
            throw new Exception("Yazi drag manifest path is required.");

        string full = Path.GetFullPath(path);
        string temp = Path.GetFullPath(Path.GetTempPath())
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
            Path.DirectorySeparatorChar;
        string fileName = Path.GetFileName(full);

        if (!full.StartsWith(temp, StringComparison.OrdinalIgnoreCase) ||
            !fileName.StartsWith("wgdot-yazi-drag-", StringComparison.OrdinalIgnoreCase) ||
            !fileName.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
            throw new Exception("Yazi drag manifest must be a WGDot Yazi temp file.");

        return full;
    }

    static List<string> LoadYaziDragPaths(string manifestPath)
    {
        string manifest = NormalizeYaziDragListPath(manifestPath);
        if (!File.Exists(manifest))
            throw new Exception("Yazi drag manifest does not exist.");

        var info = new FileInfo(manifest);
        if (info.Length > 1024 * 1024)
            throw new Exception("Yazi drag manifest is too large.");

        var files = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (string raw in File.ReadAllLines(manifest, Encoding.UTF8))
        {
            if (String.IsNullOrEmpty(raw))
                continue;
            if (raw.IndexOf('\0') >= 0 || !Path.IsPathRooted(raw))
                throw new Exception("Yazi drag manifest contains an invalid path.");

            string full = Path.GetFullPath(raw);
            if (!File.Exists(full) && !Directory.Exists(full))
                throw new Exception("Yazi drag item no longer exists: " + full);

            if (seen.Add(full))
                files.Add(full);

            if (files.Count > 256)
                throw new Exception("Yazi drag is limited to 256 items.");
        }

        if (files.Count == 0)
            throw new Exception("Yazi drag manifest contains no files.");

        return files;
    }

    sealed class YaziDragSurface : System.Windows.Forms.Form
    {
        readonly List<string> files;
        readonly System.Windows.Forms.Panel surface;
        readonly System.Windows.Forms.Panel dragPanel;
        readonly System.Windows.Forms.Label dragLabel;
        readonly System.Windows.Forms.Label closeLabel;
        readonly System.Drawing.Color dragBackground;
        readonly System.Drawing.Color dragHover;
        readonly System.Windows.Forms.Screen targetScreen;
        bool dragActive;

        internal YaziDragSurface(
            List<string> paths,
            System.Windows.Forms.Screen screen)
        {
            files = new List<string>(paths);
            targetScreen = screen;

            YasbTheme theme = FindYasbTheme(CurrentYasbThemeId()) ?? YasbThemes[0];
            System.Drawing.Color background = WgdotDrawingColor(
                theme.Background,
                System.Drawing.Color.FromArgb(53, 53, 53));
            System.Drawing.Color foreground = WgdotDrawingColor(
                theme.Foreground,
                System.Drawing.Color.Gainsboro);
            System.Drawing.Color border = WgdotDrawingColor(
                theme.Focus,
                System.Drawing.Color.FromArgb(74, 74, 74));
            System.Drawing.Color muted = WgdotDrawingColor(
                theme.Muted,
                System.Drawing.Color.FromArgb(92, 92, 92));
            dragBackground = WgdotDrawingColor(
                theme.Active,
                System.Drawing.Color.FromArgb(43, 43, 43));
            dragHover = WgdotDrawingColor(
                theme.Hover,
                System.Drawing.Color.FromArgb(64, 64, 64));

            Text = "Yazi Drag Out";
            FormBorderStyle = System.Windows.Forms.FormBorderStyle.None;
            StartPosition = System.Windows.Forms.FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            MaximizeBox = false;
            MinimizeBox = false;
            KeyPreview = true;
            ClientSize = new Size(380, 132);
            BackColor = border;
            Padding = new System.Windows.Forms.Padding(1);
            Opacity = 0.0;

            surface = new System.Windows.Forms.Panel();
            surface.Dock = System.Windows.Forms.DockStyle.Fill;
            surface.BackColor = background;
            surface.Padding = new System.Windows.Forms.Padding(10, 7, 10, 10);

            var header = new System.Windows.Forms.Panel();
            header.Dock = System.Windows.Forms.DockStyle.Top;
            header.Height = 26;
            header.BackColor = background;

            var titleLabel = new System.Windows.Forms.Label();
            titleLabel.Dock = System.Windows.Forms.DockStyle.Fill;
            titleLabel.Text = "Yazi Drag Out";
            titleLabel.TextAlign = ContentAlignment.MiddleLeft;
            titleLabel.ForeColor = muted;
            titleLabel.BackColor = System.Drawing.Color.Transparent;
            titleLabel.Font = new System.Drawing.Font(
                "Segoe UI",
                13f,
                System.Drawing.FontStyle.Bold,
                System.Drawing.GraphicsUnit.Pixel);

            closeLabel = new System.Windows.Forms.Label();
            closeLabel.Dock = System.Windows.Forms.DockStyle.Right;
            closeLabel.Width = 28;
            closeLabel.Text = "×";
            closeLabel.TextAlign = ContentAlignment.MiddleCenter;
            closeLabel.ForeColor = foreground;
            closeLabel.BackColor = background;
            closeLabel.Cursor = System.Windows.Forms.Cursors.Hand;
            closeLabel.Font = new System.Drawing.Font(
                "Segoe UI",
                16f,
                System.Drawing.FontStyle.Regular,
                System.Drawing.GraphicsUnit.Pixel);
            closeLabel.Click += delegate { Close(); };
            closeLabel.MouseEnter += delegate { closeLabel.BackColor = dragHover; };
            closeLabel.MouseLeave += delegate { closeLabel.BackColor = background; };

            header.Controls.Add(titleLabel);
            header.Controls.Add(closeLabel);

            dragPanel = new System.Windows.Forms.Panel();
            dragPanel.Dock = System.Windows.Forms.DockStyle.Fill;
            dragPanel.BackColor = dragBackground;
            dragPanel.Cursor = System.Windows.Forms.Cursors.SizeAll;
            dragPanel.Padding = new System.Windows.Forms.Padding(10);

            dragLabel = new System.Windows.Forms.Label();
            dragLabel.Dock = System.Windows.Forms.DockStyle.Fill;
            dragLabel.BorderStyle = System.Windows.Forms.BorderStyle.None;
            dragLabel.TextAlign = ContentAlignment.MiddleCenter;
            dragLabel.AutoEllipsis = true;
            dragLabel.Cursor = System.Windows.Forms.Cursors.SizeAll;
            dragLabel.ForeColor = foreground;
            dragLabel.BackColor = System.Drawing.Color.Transparent;
            dragLabel.Font = new System.Drawing.Font(
                "Segoe UI",
                13f,
                System.Drawing.FontStyle.Regular,
                System.Drawing.GraphicsUnit.Pixel);
            dragLabel.Text = BuildDragSurfaceText(files);

            EventHandler enter = delegate
            {
                if (!dragActive)
                    dragPanel.BackColor = dragHover;
            };
            EventHandler leave = delegate
            {
                if (!dragActive)
                    dragPanel.BackColor = dragBackground;
            };

            dragPanel.MouseEnter += enter;
            dragPanel.MouseLeave += leave;
            dragLabel.MouseEnter += enter;
            dragLabel.MouseLeave += leave;
            dragPanel.MouseDown += BeginFileDrag;
            dragLabel.MouseDown += BeginFileDrag;

            dragPanel.Controls.Add(dragLabel);
            surface.Controls.Add(dragPanel);
            surface.Controls.Add(header);
            Controls.Add(surface);

            Shown += delegate
            {
                CenterOnScreen();
                Refresh();
                surface.Refresh();
                header.Refresh();
                dragPanel.Refresh();
                dragLabel.Refresh();
                closeLabel.Refresh();
                Opacity = 0.98;
                Activate();
            };
            KeyDown += delegate(object sender, System.Windows.Forms.KeyEventArgs e)
            {
                if (e.KeyCode == System.Windows.Forms.Keys.Escape)
                    Close();
            };
        }

        static string BuildDragSurfaceText(List<string> paths)
        {
            if (paths.Count == 1)
            {
                string name = Path.GetFileName(paths[0].TrimEnd(
                    Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar));
                if (String.IsNullOrWhiteSpace(name))
                    name = paths[0];

                return "Drag this item into another app\r\n" +
                       name +
                       "\r\n\r\nHold left mouse and drag this box";
            }

            return "Drag " +
                   paths.Count.ToString(CultureInfo.InvariantCulture) +
                   " selected items into another app\r\n\r\n" +
                   "Hold left mouse and drag this box";
        }

        void CenterOnScreen()
        {
            System.Windows.Forms.Screen screen =
                targetScreen ?? System.Windows.Forms.Screen.PrimaryScreen;
            if (screen == null)
                return;

            Rectangle working = screen.WorkingArea;
            int x = working.Left + Math.Max(0, (working.Width - Width) / 2);
            int y = working.Top + Math.Max(0, (working.Height - Height) / 2);
            Location = new Point(x, y);
        }

        void BeginFileDrag(object sender, System.Windows.Forms.MouseEventArgs e)
        {
            if (e.Button != System.Windows.Forms.MouseButtons.Left || dragActive)
                return;

            dragActive = true;
            dragPanel.BackColor = dragHover;
            try
            {
                var dropList = new System.Collections.Specialized.StringCollection();
                dropList.AddRange(files.ToArray());

                var data = new System.Windows.Forms.DataObject();
                data.SetFileDropList(dropList);

                System.Windows.Forms.DragDropEffects effect = DoDragDrop(
                    data,
                    System.Windows.Forms.DragDropEffects.Copy |
                    System.Windows.Forms.DragDropEffects.Move);

                if (effect != System.Windows.Forms.DragDropEffects.None)
                    Close();
            }
            finally
            {
                dragActive = false;
                if (!IsDisposed)
                    dragPanel.BackColor = dragBackground;
            }
        }
    }

    static int YaziDragFromArgs(string[] args)
    {
        if (args == null || args.Length != 1)
            throw new Exception("Usage: wgdotw.exe yazi-drag <WGDot Yazi drag manifest>");

        string manifest = NormalizeYaziDragListPath(args[0]);
        List<string> files;
        try
        {
            files = LoadYaziDragPaths(manifest);
        }
        finally
        {
            SafeDeleteFile(manifest);
        }

        System.Windows.Forms.Screen targetScreen = CurrentInteractionScreen();
        System.Windows.Forms.Application.EnableVisualStyles();
        System.Windows.Forms.Application.SetCompatibleTextRenderingDefault(false);
        System.Windows.Forms.Application.Run(new YaziDragSurface(files, targetScreen));
        return 0;
    }

    static void SafeDeleteFile(string path)
    {
        try
        {
            if (!String.IsNullOrWhiteSpace(path) && File.Exists(path))
                File.Delete(path);
        }
        catch
        {
        }
    }

    static void SafeDeleteDirectory(string path)
    {
        try
        {
            if (!String.IsNullOrWhiteSpace(path) && Directory.Exists(path))
                Directory.Delete(path, true);
        }
        catch
        {
        }
    }
}
