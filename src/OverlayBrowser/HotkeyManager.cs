using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Threading;
using System.Collections.Generic;

namespace OverlayBrowser
{
    public class FavoriteItem
    {
        public string Title { get; set; }
        public string Url { get; set; }
    }

    public class HotkeyManager : IDisposable
    {
        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll")]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);
        [DllImport("user32.dll", EntryPoint = "SetWindowsHookEx")]
        private static extern IntPtr SetWindowsHookExKeyboard(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);
        [DllImport("user32.dll")]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr ProcessHandle, uint DesiredAccess, out IntPtr TokenHandle);
        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool GetTokenInformation(IntPtr TokenHandle, int TokenInformationClass, IntPtr TokenInformation, int TokenInformationLength, out int ReturnLength);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        private readonly Window _window;
        private readonly Actions _actions;
        private readonly string _configPath;
        private Config _config;
        private uint _toggleVk;
        private uint _seekBackVk;

        private HwndSourceHook _hook;
        private IntPtr _hwnd;
        private IntPtr _mouseHook = IntPtr.Zero;
        private LowLevelMouseProc _mouseProc;
        private IntPtr _keyboardHook = IntPtr.Zero;
        private LowLevelKeyboardProc _keyboardProc;
        private bool _disposed;
        private bool _shownElevationTip;
        private DispatcherTimer _foregroundCheckTimer;

        private delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);
        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        public HotkeyManager(Window window, Actions actions, string configPath)
        {
            _window = window;
            _actions = actions;
            _configPath = configPath;
            _config = Config.Load(configPath);
            ApplyConfig(_config, registerHotkeys: false);
            var source = (System.Windows.Interop.HwndSource)System.Windows.Interop.HwndSource.FromVisual(_window);
            _hwnd = source.Handle;
            _hook = new HwndSourceHook(WndProc);
            source.AddHook(_hook);
            RegisterDefaults();
            _mouseProc = MouseProc;
            _mouseHook = SetWindowsHookEx(14, _mouseProc, GetModuleHandle(null), 0);
            _keyboardProc = KeyboardProc;
            _keyboardHook = SetWindowsHookExKeyboard(13, _keyboardProc, GetModuleHandle(null), 0);
            _foregroundCheckTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _foregroundCheckTimer.Tick += (_, __) => MaybeShowElevationTip();
            _foregroundCheckTimer.Start();
        }

        private void RegisterDefaults()
        {
            RegisterHotKey(_hwnd, 1, 0x4000, _toggleVk);
            RegisterHotKey(_hwnd, 2, 0x4000, _seekBackVk);
        }

        public void ReloadFromConfig()
        {
            ApplyConfig(Config.Load(_configPath), registerHotkeys: true);
        }

        private void ApplyConfig(Config cfg, bool registerHotkeys)
        {
            _config = cfg ?? new Config();
            _toggleVk = ParseVk(_config.TogglePlayPauseKey, 0xC0);
            _seekBackVk = ParseVk(_config.SeekBackKey, 0x30);
            
            if (!registerHotkeys) return;

            try { UnregisterHotKey(_hwnd, 1); } catch { }
            try { UnregisterHotKey(_hwnd, 2); } catch { }
            try { RegisterHotKey(_hwnd, 1, 0x4000, _toggleVk); } catch { }
            try { RegisterHotKey(_hwnd, 2, 0x4000, _seekBackVk); } catch { }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            const int WM_HOTKEY = 0x0312;
            if (msg == WM_HOTKEY)
            {
                int id = wParam.ToInt32();
                if (id == 1) _actions.TogglePlayPause();
                else if (id == 2) _actions.SeekSeconds(_config.SeekStepSeconds * -1);
                handled = true;
            }
            return IntPtr.Zero;
        }

        private IntPtr MouseProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            const int WM_XBUTTONDOWN = 0x020B;
            const int WM_XBUTTONUP = 0x020C;
            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();
                if (msg == WM_XBUTTONDOWN)
                {
                    var data = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
                    int xbtn = (data.mouseData >> 16) & 0xFFFF;
                    
                    // Determine which key to map to based on XButton
                    string targetKey = xbtn == 1 ? _config.MouseX1TargetKey : _config.MouseX2TargetKey;
                    
                    if (!string.IsNullOrEmpty(targetKey))
                    {
                        if (string.Equals(targetKey, _config.TogglePlayPauseKey, StringComparison.OrdinalIgnoreCase))
                        {
                            _actions.TogglePlayPause();
                        }
                        else if (string.Equals(targetKey, _config.SeekBackKey, StringComparison.OrdinalIgnoreCase))
                        {
                            _actions.SeekSeconds(_config.SeekStepSeconds * -1);
                        }
                    }

                    return _config.SwallowMouseXButtons ? new IntPtr(1) : CallNextHookEx(_mouseHook, nCode, wParam, lParam);
                }
                if (msg == WM_XBUTTONUP)
                {
                    return _config.SwallowMouseXButtons ? new IntPtr(1) : CallNextHookEx(_mouseHook, nCode, wParam, lParam);
                }
            }
            return CallNextHookEx(_mouseHook, nCode, wParam, lParam);
        }

        private IntPtr KeyboardProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            const int WM_KEYDOWN = 0x0100;
            const int WM_SYSKEYDOWN = 0x0104;
            const int WM_KEYUP = 0x0101;
            const int WM_SYSKEYUP = 0x0105;

            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();
                if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN)
                {
                    var data = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
                    if (data.vkCode == _toggleVk)
                    {
                        _actions.TogglePlayPause();
                        return _config.SwallowKeyboardKeys ? new IntPtr(1) : CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
                    }
                    if (data.vkCode == _seekBackVk)
                    {
                        _actions.SeekSeconds(_config.SeekStepSeconds * -1);
                        return _config.SwallowKeyboardKeys ? new IntPtr(1) : CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
                    }
                }
                if (msg == WM_KEYUP || msg == WM_SYSKEYUP)
                {
                    if (_config.SwallowKeyboardKeys)
                    {
                        var data = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
                        if (data.vkCode == _toggleVk || data.vkCode == _seekBackVk) return new IntPtr(1);
                    }
                }
            }

            return CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
        }

        private void MaybeShowElevationTip()
        {
            if (_shownElevationTip) return;
            if (IsProcessElevated(GetCurrentProcessHandle())) return;

            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == _hwnd) return;
            GetWindowThreadProcessId(fg, out uint pid);
            if (pid == 0) return;

            const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
            IntPtr hProc = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (hProc == IntPtr.Zero) return;
            try
            {
                if (IsProcessElevated(hProc))
                {
                    _shownElevationTip = true;
                    MessageBox.Show($"检测到前台窗口以管理员权限运行：当前程序可能无法在游戏内接收 {FormatKeyForDisplay(_config.TogglePlayPauseKey)} / {FormatKeyForDisplay(_config.SeekBackKey)} / 鼠标侧键。\n建议以管理员运行本程序，或将游戏切到无边框/窗口模式。", "热键提示", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            finally
            {
                CloseHandle(hProc);
            }
        }

        private static IntPtr GetCurrentProcessHandle()
        {
            return System.Diagnostics.Process.GetCurrentProcess().Handle;
        }

        private static bool IsProcessElevated(IntPtr processHandle)
        {
            const uint TOKEN_QUERY = 0x0008;
            const int TokenElevation = 20;

            if (!OpenProcessToken(processHandle, TOKEN_QUERY, out IntPtr token)) return false;
            try
            {
                int size = Marshal.SizeOf<int>();
                IntPtr elevationPtr = Marshal.AllocHGlobal(size);
                try
                {
                    if (!GetTokenInformation(token, TokenElevation, elevationPtr, size, out _)) return false;
                    int elevation = Marshal.ReadInt32(elevationPtr);
                    return elevation != 0;
                }
                finally
                {
                    Marshal.FreeHGlobal(elevationPtr);
                }
            }
            finally
            {
                CloseHandle(token);
            }
        }

        public static string FormatKeyForDisplay(string key)
        {
            string k = (key ?? "").Trim();
            if (k.Length == 0) return "?";

            string upper = k.ToUpperInvariant();
            if (upper is "~" or "`" or "OEM3" or "OEM_3" or "VK_OEM_3" or "OEM3KEY" or "OEM3KEYS" or "OEM_3KEY") return "~";

            if (upper == "D0") return "0";
            if (upper == "D1") return "1";
            if (upper == "D2") return "2";
            if (upper == "D3") return "3";
            if (upper == "D4") return "4";
            if (upper == "D5") return "5";
            if (upper == "D6") return "6";
            if (upper == "D7") return "7";
            if (upper == "D8") return "8";
            if (upper == "D9") return "9";

            if (upper == "OEMMINUS" || upper == "OEM_MINUS") return "-";
            if (upper == "OEMPLUS" || upper == "OEM_PLUS") return "=";
            if (upper == "OEMOPENBRACKETS" || upper == "OEM_OPENBRACKETS") return "[";
            if (upper == "OEM6") return "]";
            if (upper == "OEM5") return "\\";
            if (upper == "OEM1") return ";";
            if (upper == "OEM7") return "'";
            if (upper == "OEMCOMMA" || upper == "OEM_COMMA") return ",";
            if (upper == "OEMPERIOD" || upper == "OEM_PERIOD") return ".";
            if (upper == "OEM2") return "/";

            return k;
        }

        private static uint ParseVk(string key, uint fallback)
        {
            string k = (key ?? "").Trim();
            if (k.Length == 0) return fallback;

            string upper = k.ToUpperInvariant();
            if (upper is "~" or "`" or "OEM3" or "OEM_3" or "VK_OEM_3") return 0xC0;

            if (upper.Length == 1 && char.IsDigit(upper[0]))
            {
                return (uint)(0x30 + (upper[0] - '0'));
            }

            if (upper.Length == 2 && upper[0] == 'D' && char.IsDigit(upper[1]))
            {
                return (uint)(0x30 + (upper[1] - '0'));
            }

            if (upper.Length == 1 && upper[0] >= 'A' && upper[0] <= 'Z')
            {
                return (uint)(0x41 + (upper[0] - 'A'));
            }

            if (upper.Length >= 2 && upper[0] == 'F' && int.TryParse(upper.Substring(1), out int fn) && fn >= 1 && fn <= 24)
            {
                return (uint)(0x70 + (fn - 1));
            }

            if (Enum.TryParse<Key>(k, true, out var parsedKey) && parsedKey != Key.None)
            {
                try
                {
                    int vk = KeyInterop.VirtualKeyFromKey(parsedKey);
                    if (vk > 0) return (uint)vk;
                }
                catch { }
            }

            return fallback;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { _foregroundCheckTimer?.Stop(); } catch { }
            try { UnregisterHotKey(_hwnd, 1); } catch { }
            try { UnregisterHotKey(_hwnd, 2); } catch { }
            try { if (_mouseHook != IntPtr.Zero) UnhookWindowsHookEx(_mouseHook); } catch { }
            try { if (_keyboardHook != IntPtr.Zero) UnhookWindowsHookEx(_keyboardHook); } catch { }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSLLHOOKSTRUCT
        {
            public POINT pt;
            public int mouseData;
            public int flags;
            public int time;
            public IntPtr dwExtraInfo;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int x; public int y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct KBDLLHOOKSTRUCT
        {
            public uint vkCode;
            public uint scanCode;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }
    }

    public class Config
    {
        public int SeekStepSeconds { get; set; } = 5;
        public bool SwallowMouseXButtons { get; set; } = true;
        public bool SwallowKeyboardKeys { get; set; } = false;
        public string TogglePlayPauseKey { get; set; } = "~";
        public string SeekBackKey { get; set; } = "0";
        public bool AutoFullscreen { get; set; } = true;

        public string MouseX1TargetKey { get; set; } = "~"; // Default: Map Back button to Toggle
        public string MouseX2TargetKey { get; set; } = "0"; // Default: Map Forward button to SeekBack

        public List<FavoriteItem> Favorites { get; set; } = new List<FavoriteItem>();

        // 新增：记住上次的 URL 和窗口状态
        public string LastUrl { get; set; } = "https://www.bilibili.com";
        public double WindowWidth { get; set; } = 800;
        public double WindowHeight { get; set; } = 480;
        public double WindowLeft { get; set; } = -1; // -1 表示未设置，使用默认
        public double WindowTop { get; set; } = -1;

        public static void Save(string path, Config cfg)
        {
            var json = JsonSerializer.Serialize(cfg ?? new Config(), new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(path, json);
        }

        public static Config Load(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    var json = File.ReadAllText(path);
                    return JsonSerializer.Deserialize<Config>(json) ?? new Config();
                }
            }
            catch { }
            return new Config();
        }
    }
}
