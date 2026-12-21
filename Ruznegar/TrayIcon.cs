using System.Runtime.InteropServices;

namespace Ruznegar;

// Keep the WinUI dispatcher as the only message loop.
internal sealed class TrayIcon : IDisposable
{
    const uint Callback = 0x8000 + 73;
    const uint Add = 0, Delete = 2, SetVersion = 4;
    readonly uint taskbarCreated = RegisterWindowMessage("TaskbarCreated");
    readonly SubclassProc callback;
    readonly Action open, mini, exit;
    IconData data;
    bool attached;
    public bool Available { get; private set; }
    public bool EndingSession { get; private set; }

    public TrayIcon(nint hwnd, string iconPath, Action open, Action mini, Action exit)
    {
        this.open = open;
        this.mini = mini;
        this.exit = exit;
        callback = Handle;
        data = new IconData
        {
            Size = (uint)Marshal.SizeOf<IconData>(), Window = hwnd, Id = 1,
            Flags = 1 | 2 | 4 | 0x80, Message = Callback, Version = 4,
            Icon = LoadImage(0, iconPath, 1, 0, 0, 0x10 | 0x40),
            Tip = "Ruznegar · Open calendar", Info = "", InfoTitle = ""
        };
        attached = data.Icon != 0 && SetWindowSubclass(hwnd, callback, 73, 0);
        if (attached) Install();
    }

    void Install()
    {
        Available = Shell_NotifyIcon(Add, ref data);
        if (Available) Shell_NotifyIcon(SetVersion, ref data);
    }

    nint Handle(nint hwnd, uint message, nuint w, nint l, nuint id, nuint context)
    {
        try
        {
            if (message == Callback)
            {
                switch ((uint)l & 0xFFFF)
                {
                    case 0x400: // NIN_SELECT
                    case 0x401: // NIN_KEYSELECT
                    case 0x202: // legacy WM_LBUTTONUP
                        open();
                        break;
                    case 0x7B: // WM_CONTEXTMENU
                    case 0x205:
                        Menu(hwnd);
                        break;
                }
                return 0;
            }
            if (message == taskbarCreated && taskbarCreated != 0)
            {
                Install();
                if (!Available) open();
            }
            if (message == 0x11) EndingSession = true; // WM_QUERYENDSESSION
            if (message == 0x16) EndingSession = w != 0;
        }
        catch (Exception ex) { App.Log(ex); }
        return DefSubclassProc(hwnd, message, w, l);
    }

    void Menu(nint hwnd)
    {
        var menu = CreatePopupMenu();
        if (menu == 0) return;
        try
        {
            AppendMenu(menu, 0, 1, "Open Ruznegar");
            AppendMenu(menu, 0, 3, "Open mini panel");
            AppendMenu(menu, 0x800, 0, null);
            AppendMenu(menu, 0, 2, "Exit");
            GetCursorPos(out var point);
            SetForegroundWindow(hwnd);
            var command = TrackPopupMenu(menu, 0x102, point.X, point.Y, 0, hwnd, 0);
            PostMessage(hwnd, 0, 0, 0);
            if (command == 1) open();
            if (command == 3) mini();
            if (command == 2) exit();
        }
        finally { DestroyMenu(menu); }
    }

    public void Dispose()
    {
        if (Available) Shell_NotifyIcon(Delete, ref data);
        if (attached) RemoveWindowSubclass(data.Window, callback, 73);
        if (data.Icon != 0) DestroyIcon(data.Icon);
        data.Icon = 0;
        Available = attached = false;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct IconData
    {
        public uint Size;
        public nint Window;
        public uint Id, Flags, Message;
        public nint Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
        public uint State, StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
        public uint Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string InfoTitle;
        public uint InfoFlags;
        public Guid Guid;
        public nint BalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Point { public int X, Y; }
    delegate nint SubclassProc(nint hwnd, uint message, nuint w, nint l, nuint id, nuint context);
    [DllImport("comctl32.dll")] static extern bool SetWindowSubclass(nint hwnd, SubclassProc proc, nuint id, nuint context);
    [DllImport("comctl32.dll")] static extern bool RemoveWindowSubclass(nint hwnd, SubclassProc proc, nuint id);
    [DllImport("comctl32.dll")] static extern nint DefSubclassProc(nint hwnd, uint msg, nuint w, nint l);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern bool Shell_NotifyIcon(uint action, ref IconData data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint LoadImage(nint instance, string name, uint type, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern bool DestroyIcon(nint icon);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")] static extern nint CreatePopupMenu();
    [DllImport("user32.dll")] static extern bool DestroyMenu(nint menu);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool AppendMenu(nint menu, uint flags, nuint id, string? text);
    [DllImport("user32.dll")] static extern int TrackPopupMenu(nint menu, uint flags, int x, int y, int reserved, nint hwnd, nint rect);
    [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool PostMessage(nint hwnd, uint msg, nuint w, nint l);
}
