using System;
using System.Runtime.InteropServices;
using eDonkeyEgg.Core;

namespace eDonkeyEgg
{
    /// <summary>
    /// Win32 托盘图标（WinUI 3 没有内置托盘）：右键弹出“打开主界面 / 退出程序”，
    /// 左键单击或双击直接打开主界面。
    /// </summary>
    internal sealed class TrayIcon : IDisposable
    {
        private const int TrayCallbackMessage = 0x8001; // WM_APP + 1
        private const int WmLButtonUp = 0x0202;
        private const int WmLButtonDblClk = 0x0203;
        private const int WmRButtonUp = 0x0205;
        private const int WmNull = 0x0000;

        // 用户点了托盘气泡（下载完成通知）时，系统会发这个消息。
        private const int NinBalloonUserClick = 0x0405;

        private const uint NifMessage = 0x1;
        private const uint NifIcon = 0x2;
        private const uint NifTip = 0x4;
        private const uint NimAdd = 0x0;
        private const uint NimDelete = 0x2;

        private const uint ImageIcon = 1;
        private const uint LrLoadFromFile = 0x00000010;
        private const int SmCxSmIcon = 49;
        private const int SmCySmIcon = 50;

        private const uint MfString = 0x00000000;
        private const uint MfSeparator = 0x00000800;
        private const uint TpmRightButton = 0x0002;
        private const uint TpmReturnCmd = 0x0100;
        private const uint TpmNoNotify = 0x0080;

        private const int MenuOpen = 1;
        private const int MenuExit = 2;

        private delegate IntPtr WndProcDelegate(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

        private readonly Action _onOpen;
        private readonly Action _onExit;
        private readonly string _tip;
        private readonly string _iconPath;

        private WndProcDelegate _wndProc;
        private readonly string _className;
        private IntPtr _hwnd;
        private IntPtr _hIcon;
        private uint _taskbarCreatedMessage;
        private System.Threading.Timer _retryTimer;
        private int _retries;
        private bool _disposed;

        public TrayIcon(string iconPath, string tip, Action onOpen, Action onExit)
        {
            _iconPath = iconPath;
            _tip = string.IsNullOrEmpty(tip) ? "电驴蛋" : tip;
            _onOpen = onOpen;
            _onExit = onExit;
            _className = "eDonkeyEggTray_" + Environment.ProcessId.ToString("X");
        }

        public bool Available
        {
            get { return _hwnd != IntPtr.Zero && _hIcon != IntPtr.Zero; }
        }

        /// <summary>创建隐藏的消息窗口并添加托盘图标；失败时返回 false（调用方应退化为不隐藏窗口）。</summary>
        public bool Create()
        {
            if (_hwnd != IntPtr.Zero) return true;
            try
            {
                _wndProc = WindowProc;
                IntPtr instance = GetModuleHandleW(null);

                WNDCLASSEX wc = new WNDCLASSEX();
                wc.cbSize = (uint)Marshal.SizeOf(typeof(WNDCLASSEX));
                wc.lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc);
                wc.hInstance = instance;
                wc.lpszClassName = _className;
                if (RegisterClassExW(ref wc) == 0)
                {
                    int error = Marshal.GetLastWin32Error();
                    // 1410 = 类已注册，可以直接用。
                    if (error != 1410)
                    {
                        Log.Error("注册托盘窗口类失败（" + error + "）", null);
                        return false;
                    }
                }

                _hwnd = CreateWindowExW(0, _className, "eDonkeyEggTray", 0,
                    0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, instance, IntPtr.Zero);
                if (_hwnd == IntPtr.Zero)
                {
                    Log.Error("创建托盘消息窗口失败（" + Marshal.GetLastWin32Error() + "）", null);
                    return false;
                }

                _taskbarCreatedMessage = RegisterWindowMessageW("TaskbarCreated");
                _hIcon = LoadTrayIcon();
                if (_hIcon == IntPtr.Zero)
                {
                    Log.Error("加载托盘图标失败：" + _iconPath, null);
                }

                if (AddIcon())
                {
                    Log.Info("托盘图标已添加");
                    return true;
                }

                // 开机自启动时资源管理器可能还没就绪，稍后重试。
                StartRetry();
                return true;
            }
            catch (Exception ex)
            {
                Log.Error("创建托盘图标失败", ex);
                return false;
            }
        }

        private IntPtr LoadTrayIcon()
        {
            IntPtr icon = IntPtr.Zero;
            try
            {
                if (!string.IsNullOrEmpty(_iconPath) && System.IO.File.Exists(_iconPath))
                {
                    int cx = GetSystemMetrics(SmCxSmIcon);
                    int cy = GetSystemMetrics(SmCySmIcon);
                    icon = LoadImageW(IntPtr.Zero, _iconPath, ImageIcon, cx, cy, LrLoadFromFile);
                }
            }
            catch
            {
            }
            if (icon == IntPtr.Zero)
            {
                icon = LoadIconW(IntPtr.Zero, (IntPtr)32512); // IDI_APPLICATION
            }
            return icon;
        }

        private bool AddIcon()
        {
            if (_hwnd == IntPtr.Zero) return false;
            try
            {
                NOTIFYICONDATA data = new NOTIFYICONDATA();
                data.cbSize = (uint)Marshal.SizeOf(typeof(NOTIFYICONDATA));
                data.hWnd = _hwnd;
                data.uID = 1;
                data.uFlags = NifIcon | NifTip | NifMessage;
                data.uCallbackMessage = TrayCallbackMessage;
                data.hIcon = _hIcon;
                data.szTip = _tip;

                IntPtr ptr = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(NOTIFYICONDATA)));
                try
                {
                    Marshal.StructureToPtr(data, ptr, false);
                    return Shell_NotifyIconW(NimAdd, ptr);
                }
                finally
                {
                    Marshal.FreeHGlobal(ptr);
                }
            }
            catch (Exception ex)
            {
                Log.Error("Shell_NotifyIcon 失败", ex);
                return false;
            }
        }

        private void StartRetry()
        {
            if (_retryTimer != null) return;
            _retryTimer = new System.Threading.Timer(state =>
            {
                try
                {
                    if (_disposed) return;
                    _retries++;
                    if (AddIcon() || _retries > 30)
                    {
                        System.Threading.Timer timer = _retryTimer;
                        _retryTimer = null;
                        if (timer != null) timer.Dispose();
                        if (_retries <= 30) Log.Info("托盘图标在重试后添加成功");
                    }
                }
                catch
                {
                }
            }, null, 2000, 2000);
        }

        private void RemoveIcon()
        {
            if (_hwnd == IntPtr.Zero) return;
            try
            {
                NOTIFYICONDATA data = new NOTIFYICONDATA();
                data.cbSize = (uint)Marshal.SizeOf(typeof(NOTIFYICONDATA));
                data.hWnd = _hwnd;
                data.uID = 1;
                IntPtr ptr = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(NOTIFYICONDATA)));
                try
                {
                    Marshal.StructureToPtr(data, ptr, false);
                    Shell_NotifyIconW(NimDelete, ptr);
                }
                finally
                {
                    Marshal.FreeHGlobal(ptr);
                }
            }
            catch
            {
            }
        }

        private IntPtr WindowProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                if (msg == (uint)TrayCallbackMessage)
                {
                    int mouse = (int)((long)lParam & 0xFFFF);
                    if (mouse == WmLButtonUp || mouse == WmLButtonDblClk || mouse == NinBalloonUserClick)
                    {
                        Invoke(_onOpen);
                        return IntPtr.Zero;
                    }
                    if (mouse == WmRButtonUp)
                    {
                        ShowContextMenu();
                        return IntPtr.Zero;
                    }
                }
                else if (_taskbarCreatedMessage != 0 && msg == _taskbarCreatedMessage)
                {
                    // 资源管理器重启了，重新挂上图标。
                    AddIcon();
                    return IntPtr.Zero;
                }
            }
            catch (Exception ex)
            {
                Log.Error("托盘消息处理失败", ex);
            }
            return DefWindowProcW(hwnd, msg, wParam, lParam);
        }

        private static void Invoke(Action action)
        {
            if (action == null) return;
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Log.Error("托盘菜单动作失败", ex);
            }
        }

        private void ShowContextMenu()
        {
            IntPtr menu = CreatePopupMenu();
            if (menu == IntPtr.Zero) return;
            try
            {
                AppendMenuW(menu, MfString, MenuOpen, "打开主界面");
                AppendMenuW(menu, MfSeparator, 0, null);
                AppendMenuW(menu, MfString, MenuExit, "退出程序");

                POINT point;
                GetCursorPos(out point);
                // 弹出菜单前必须把消息窗口调到前台，否则点旁边菜单不会消失。
                SetForegroundWindow(_hwnd);
                int command = TrackPopupMenuEx(menu, TpmRightButton | TpmReturnCmd | TpmNoNotify,
                    point.X, point.Y, _hwnd, IntPtr.Zero);
                PostMessageW(_hwnd, WmNull, IntPtr.Zero, IntPtr.Zero);

                if (command == MenuOpen) Invoke(_onOpen);
                else if (command == MenuExit) Invoke(_onExit);
            }
            finally
            {
                DestroyMenu(menu);
            }
        }

        /// <summary>托盘气泡通知（系统通知不可用时的兜底）。</summary>
        public void ShowBalloon(string title, string message)
        {
            if (!Available) return;
            try
            {
                NOTIFYICONDATA data = new NOTIFYICONDATA();
                data.cbSize = (uint)Marshal.SizeOf(typeof(NOTIFYICONDATA));
                data.hWnd = _hwnd;
                data.uID = 1;
                data.uFlags = 0x10; // NIF_INFO
                data.szInfoTitle = Truncate(title, 63);
                data.szInfo = Truncate(message, 255);
                data.dwInfoFlags = 0x1 | 0x20 | 0x80; // NIIF_INFO | NIIF_LARGE_ICON | NIIF_RESPECT_QUIET_TIME
                IntPtr ptr = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(NOTIFYICONDATA)));
                try
                {
                    Marshal.StructureToPtr(data, ptr, false);
                    Shell_NotifyIconW(0x1 /* NIM_MODIFY */, ptr);
                }
                finally
                {
                    Marshal.FreeHGlobal(ptr);
                }
            }
            catch (Exception ex)
            {
                Log.Error("显示托盘气泡失败", ex);
            }
        }

        private static string Truncate(string text, int max)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string flat = text.Replace("\r", " ").Replace("\n", " ");
            return flat.Length <= max ? flat : flat.Substring(0, max);
        }

        /// <summary>更新气泡提示（下载中时显示速度）。</summary>
        public void SetTip(string tip)
        {
            if (!Available) return;
            try
            {
                NOTIFYICONDATA data = new NOTIFYICONDATA();
                data.cbSize = (uint)Marshal.SizeOf(typeof(NOTIFYICONDATA));
                data.hWnd = _hwnd;
                data.uID = 1;
                data.uFlags = NifTip;
                data.szTip = string.IsNullOrEmpty(tip) ? _tip : tip;
                IntPtr ptr = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(NOTIFYICONDATA)));
                try
                {
                    Marshal.StructureToPtr(data, ptr, false);
                    Shell_NotifyIconW(0x1 /* NIM_MODIFY */, ptr);
                }
                finally
                {
                    Marshal.FreeHGlobal(ptr);
                }
            }
            catch
            {
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try
            {
                System.Threading.Timer timer = _retryTimer;
                _retryTimer = null;
                if (timer != null) timer.Dispose();
            }
            catch
            {
            }
            RemoveIcon();
            if (_hwnd != IntPtr.Zero)
            {
                try
                {
                    DestroyWindow(_hwnd);
                }
                catch
                {
                }
                _hwnd = IntPtr.Zero;
            }
            if (_hIcon != IntPtr.Zero)
            {
                try
                {
                    DestroyIcon(_hIcon);
                }
                catch
                {
                }
                _hIcon = IntPtr.Zero;
            }
        }

        // ---------- Win32 ----------

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WNDCLASSEX
        {
            public uint cbSize;
            public uint style;
            public IntPtr lpfnWndProc;
            public int cbClsExtra;
            public int cbWndExtra;
            public IntPtr hInstance;
            public IntPtr hIcon;
            public IntPtr hCursor;
            public IntPtr hbrBackground;
            public string lpszMenuName;
            public string lpszClassName;
            public IntPtr hIconSm;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct NOTIFYICONDATA
        {
            public uint cbSize;
            public IntPtr hWnd;
            public uint uID;
            public uint uFlags;
            public uint uCallbackMessage;
            public IntPtr hIcon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string szTip;
            public uint dwState;
            public uint dwStateMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string szInfo;
            public uint uTimeoutOrVersion;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
            public string szInfoTitle;
            public uint dwInfoFlags;
            public Guid guidItem;
            public IntPtr hBalloonIcon;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern ushort RegisterClassExW(ref WNDCLASSEX lpwcx);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateWindowExW(uint exStyle, string className, string windowName,
            uint style, int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr DefWindowProcW(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool DestroyWindow(IntPtr hwnd);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandleW(string name);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern uint RegisterWindowMessageW(string name);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr LoadImageW(IntPtr instance, string name, uint type, int cx, int cy, uint load);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr LoadIconW(IntPtr instance, IntPtr name);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr icon);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int index);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern bool Shell_NotifyIconW(uint message, IntPtr data);

        [DllImport("user32.dll")]
        private static extern IntPtr CreatePopupMenu();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool AppendMenuW(IntPtr menu, uint flags, int id, string text);

        [DllImport("user32.dll")]
        private static extern bool DestroyMenu(IntPtr menu);

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT point);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern int TrackPopupMenuEx(IntPtr menu, uint flags, int x, int y, IntPtr hwnd, IntPtr param);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool PostMessageW(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
    }
}
