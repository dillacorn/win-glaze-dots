// Native console smoke test: sends keyboard input only to its own WGDot child.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;

internal static class AiMenuConsoleTest
{
    [StructLayout(LayoutKind.Sequential)]
    struct Coord { public short X, Y; public Coord(short x, short y) { X=x; Y=y; } }
    [StructLayout(LayoutKind.Sequential)]
    struct Rect { public short Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    struct BufferInfo { public Coord Size, Cursor; public ushort Attributes; public Rect Window; public Coord Maximum; }
    [StructLayout(LayoutKind.Sequential)]
    struct StartupInfo
    {
        public uint Size;
        public IntPtr Reserved, Desktop, Title;
        public uint X, Y, XSize, YSize, XCountChars, YCountChars, FillAttribute, Flags;
        public ushort ShowWindow, Reserved2Size;
        public IntPtr Reserved2, StdInput, StdOutput, StdError;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct ProcessInfo { public IntPtr Process, Thread; public uint ProcessId, ThreadId; }
    [StructLayout(LayoutKind.Explicit, Size=20)]
    struct InputRecord
    {
        [FieldOffset(0)] public ushort EventType;
        [FieldOffset(4)] public int KeyDown;
        [FieldOffset(8)] public ushort RepeatCount;
        [FieldOffset(10)] public ushort VirtualKey;
        [FieldOffset(12)] public ushort ScanCode;
        [FieldOffset(14)] public ushort Character;
        [FieldOffset(16)] public uint ControlState;
    }

    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern bool CreateProcess(string application, StringBuilder command, IntPtr processAttributes,
        IntPtr threadAttributes, bool inheritHandles, uint flags, IntPtr environment, string directory,
        ref StartupInfo startup, out ProcessInfo process);
    [DllImport("kernel32.dll", SetLastError=true)] static extern bool AttachConsole(uint processId);
    [DllImport("kernel32.dll", SetLastError=true)] static extern bool FreeConsole();
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern IntPtr CreateFile(string name, uint access, uint sharing, IntPtr attributes,
        uint disposition, uint flags, IntPtr template);
    [DllImport("kernel32.dll", SetLastError=true)]
    static extern bool GetConsoleScreenBufferInfo(IntPtr output, out BufferInfo info);
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern bool ReadConsoleOutputCharacter(IntPtr output, StringBuilder chars,
        uint length, Coord position, out uint read);
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern bool WriteConsoleInput(IntPtr input, InputRecord[] records, uint length, out uint written);
    [DllImport("kernel32.dll", SetLastError=true)] static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
    [DllImport("kernel32.dll", SetLastError=true)] static extern bool GetExitCodeProcess(IntPtr process, out uint code);
    [DllImport("kernel32.dll", SetLastError=true)] static extern bool TerminateProcess(IntPtr process, uint code);
    [DllImport("kernel32.dll", SetLastError=true)] static extern bool CloseHandle(IntPtr handle);

    static readonly StringBuilder Log = new StringBuilder();
    static IntPtr input, output, child;
    static string lastScreen = "";
    static bool attached;

    static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
    static void Native(bool ok, string message)
    {
        if (!ok)
        {
            int error=Marshal.GetLastWin32Error();
            throw new Win32Exception(error,message+" (Win32 error "+error+")");
        }
    }
    static IntPtr ConsoleHandle(string name)
    {
        IntPtr handle=CreateFile(name, 0xC0000000u, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
        Native(handle != new IntPtr(-1), "Open "+name);
        return handle;
    }
    static string Screen()
    {
        BufferInfo info;
        Native(GetConsoleScreenBufferInfo(output, out info), "Read console dimensions");
        var result=new StringBuilder();
        int width=info.Window.Right-info.Window.Left+1;
        for (int row=info.Window.Top; row<=info.Window.Bottom; row++)
        {
            var line=new StringBuilder(width+1);
            uint count;
            Native(ReadConsoleOutputCharacter(output, line, (uint)width,
                new Coord(info.Window.Left, (short)row), out count), "Read WGDot console");
            result.AppendLine(line.ToString().TrimEnd());
        }
        return result.ToString();
    }
    static void WaitScreen(params string[] expected)
    {
        var watch=Stopwatch.StartNew();
        while (watch.ElapsedMilliseconds<15000)
        {
            Require(WaitForSingleObject(child, 0)==258, "WGDot exited before expected screen: "+String.Join(", ",expected));
            lastScreen=Screen();
            bool found=true;
            foreach (string value in expected)
                if (lastScreen.IndexOf(value,StringComparison.Ordinal)<0) found=false;
            if (found) { Log.AppendLine("PASS: "+String.Join(" | ",expected)); return; }
            Thread.Sleep(100);
        }
        throw new InvalidOperationException("Console screen did not show: "+String.Join(", ",expected));
    }
    static void Key(ushort virtualKey, ushort character)
    {
        var down=new InputRecord { EventType=1, KeyDown=1, RepeatCount=1, VirtualKey=virtualKey, Character=character };
        var up=down; up.KeyDown=0;
        uint written;
        Native(WriteConsoleInput(input,new[]{down,up},2,out written),"Send WGDot console key");
        Require(written==2,"Incomplete console key input");
    }
    static void Select(char number)
    {
        Key(number,number); Key(13,13);
    }

    static void StartConsole(string exe, ref ProcessInfo proc)
    {
        using (var identity=WindowsIdentity.GetCurrent())
            Require(!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator),
                "Run the interactive smoke test in a non-elevated Windows desktop session.");
        Require(Environment.UserInteractive,"An interactive Windows desktop session is required.");
        var startup=new StartupInfo { Size=(uint)Marshal.SizeOf(typeof(StartupInfo)) };
        var command=new StringBuilder("\""+exe+"\"");
        // Same non-elevated user, new console, no inherited handles.
        Native(CreateProcess(exe,command,IntPtr.Zero,IntPtr.Zero,false,0x10,IntPtr.Zero,
            Path.GetDirectoryName(exe),ref startup,out proc),"Create isolated WGDot console");
        child=proc.Process;
    }

    static int Main(string[] args)
    {
        if (args.Length!=3) return 2;
        int result=1;
        ProcessInfo proc=new ProcessInfo();
        try
        {
            string exe=Path.GetFullPath(args[0]), root=Path.GetFullPath(args[2]);
            Require(File.Exists(exe),"Compiled WGDot executable missing");
            Require(!Directory.Exists(root) && !File.Exists(root),"Menu fixture must be new");
            Environment.SetEnvironmentVariable("WGDOT_TEST_ROOT",root);
            Environment.SetEnvironmentVariable("WGDOT_SKIP_RUNTIME_REFRESH","1");
            StartConsole(exe,ref proc);
            Native(FreeConsole(),"Detach harness from original console");
            // A new child can exist before its new console is initialized.
            // Retry only ERROR_INVALID_HANDLE while the exact child is alive.
            var attachWatch=Stopwatch.StartNew();
            while (!AttachConsole(proc.ProcessId))
            {
                int error=Marshal.GetLastWin32Error();
                if (error!=6 || attachWatch.ElapsedMilliseconds>=10000)
                    throw new Win32Exception(error,"Attach to test-owned WGDot console (Win32 error "+error+")");
                uint state=WaitForSingleObject(child,0);
                if (state==0)
                {
                    uint earlyCode;
                    Native(GetExitCodeProcess(child,out earlyCode),"Read early WGDot exit code");
                    throw new InvalidOperationException("WGDot exited before console initialization with code "+earlyCode);
                }
                Require(state==258,"Could not verify child remains alive during console initialization");
                Thread.Sleep(100);
            }
            attached=true;
            Log.AppendLine("PASS: attached to test-owned console after "+attachWatch.ElapsedMilliseconds+" ms.");
            input=ConsoleHandle("CONIN$"); output=ConsoleHandle("CONOUT$");

            WaitScreen("Maintenance",">  1. Update managed dots");
            Key(38,0); WaitScreen("> 14. Exit");
            Key(40,0); WaitScreen(">  1. Update managed dots");
            Select('9'); WaitScreen("AI Management |","Guided setup");
            Select('4'); WaitScreen("Guided setup","OpenCode only","Local Ollama");
            Select('1'); WaitScreen("Continue setup [y/N]:");
            Key(78,'n'); Key(13,13);
            WaitScreen("Press any key to continue.");
            Key(32,32); WaitScreen("AI Management |",">  4. Guided setup");
            Key(27,27); WaitScreen("Maintenance",">  9. AI Management");
            Key(81,'q');
            Require(WaitForSingleObject(child,15000)==0,"WGDot did not return after Q");
            uint code;
            Native(GetExitCodeProcess(child,out code),"Read WGDot exit code");
            Require(code==0,"WGDot exited with code "+code);
            Require(!Directory.Exists(Path.Combine(root,"wgdot","ai")),"Canceled setup created AI state");
            Log.AppendLine("PASS: real console navigation, cancellation, remembered selection, and clean return; no AI state created.");
            result=0;
        }
        catch(Exception ex)
        {
            Log.AppendLine("FAIL: "+ex);
            Log.AppendLine("Last test-owned console screen:");
            Log.AppendLine(lastScreen);
        }
        finally
        {
            if (child!=IntPtr.Zero)
            {
                if (WaitForSingleObject(child,0)==258)
                {
                    TerminateProcess(child,1);
                    WaitForSingleObject(child,5000);
                }
                CloseHandle(child);
            }
            if(proc.Thread!=IntPtr.Zero) CloseHandle(proc.Thread);
            if(input!=IntPtr.Zero && input!=new IntPtr(-1)) CloseHandle(input);
            if(output!=IntPtr.Zero && output!=new IntPtr(-1)) CloseHandle(output);
            if(attached) FreeConsole();
            File.WriteAllText(args[1],Log.ToString(),new UTF8Encoding(false));
        }
        return result;
    }
}
