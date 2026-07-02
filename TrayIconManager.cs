using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace ProfileHop
{
    public class TrayIconManager
    {
        private const string ClassName = "ProfileHopTrayWindowClass";
        
        private IntPtr _hWnd;
        private IntPtr _hIcon;
        private static NativeMethods.WndProc? _staticWndProc;
        private readonly WindowTracker _tracker;
        private readonly Action _onExit;

        // Menu IDs
        private const int ID_TITLE = 1000;
        private const int ID_ACTIVE_BROWSER = 1001;
        private const int ID_EDIT_CONFIG = 1002;
        private const int ID_OPEN_LOG = 1003;
        private const int ID_REGISTER = 1004;
        private const int ID_UNREGISTER = 1005;
        private const int ID_EXIT = 1006;
        private const int ID_REGISTER_STARTUP = 1007;
        private const int ID_UNREGISTER_STARTUP = 1008;

        public TrayIconManager(WindowTracker tracker, Action onExit)
        {
            _tracker = tracker;
            _onExit = onExit;
        }

        public void Start()
        {
            // Keep delegate alive to prevent garbage collection
            _staticWndProc = WndProc;
            IntPtr wndProcPtr = Marshal.GetFunctionPointerForDelegate(_staticWndProc);

            var wndClass = new NativeMethods.WNDCLASSEX
            {
                cbSize = (uint)Marshal.SizeOf<NativeMethods.WNDCLASSEX>(),
                style = 0,
                lpfnWndProc = wndProcPtr,
                cbClsExtra = 0,
                cbWndExtra = 0,
                hInstance = Process.GetCurrentProcess().Handle,
                hIcon = IntPtr.Zero,
                hCursor = IntPtr.Zero,
                hbrBackground = IntPtr.Zero,
                lpszMenuName = null,
                lpszClassName = ClassName,
                hIconSm = IntPtr.Zero
            };

            ushort classAtom = NativeMethods.RegisterClassEx(ref wndClass);
            if (classAtom == 0)
            {
                throw new Exception("Failed to register window class.");
            }

            _hWnd = NativeMethods.CreateWindowEx(
                0,
                ClassName,
                "ProfileHop Tray Monitor",
                0,
                0, 0, 0, 0,
                IntPtr.Zero,
                IntPtr.Zero,
                wndClass.hInstance,
                IntPtr.Zero
            );

            if (_hWnd == IntPtr.Zero)
            {
                throw new Exception("Failed to create message window.");
            }

            // Extract the globe icon from shell32.dll (index 14 is the classic web/globe icon on Windows)
            _hIcon = NativeMethods.ExtractIcon(IntPtr.Zero, "shell32.dll", 14);
            if (_hIcon == IntPtr.Zero)
            {
                // Fallback to index 0 (generic application)
                _hIcon = NativeMethods.ExtractIcon(IntPtr.Zero, "shell32.dll", 0);
            }

            // Add the tray icon
            ActiveBrowserInfo activeBrowser = _tracker.CurrentActiveBrowser;
            string activeText;
            if (string.IsNullOrEmpty(activeBrowser.DisplayName))
            {
                activeText = "None (Fallback)";
            }
            else
            {
                activeText = activeBrowser.DisplayName.Contains('(')
                    ? activeBrowser.DisplayName
                    : $"{activeBrowser.DisplayName} (default)";
            }

            string tipText = $"ProfileHop Browser Router - {activeText}";
            if (tipText.Length >= 128)
            {
                tipText = tipText.Substring(0, 127);
            }

            var nid = new NativeMethods.NOTIFYICONDATA
            {
                cbSize = (uint)Marshal.SizeOf<NativeMethods.NOTIFYICONDATA>(),
                hWnd = _hWnd,
                uID = 1,
                uFlags = NativeMethods.NIF_MESSAGE | NativeMethods.NIF_ICON | NativeMethods.NIF_TIP,
                uCallbackMessage = NativeMethods.WM_TRAYICON,
                hIcon = _hIcon,
                szTip = tipText
            };

            NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_ADD, ref nid);
        }

        public void RunMessageLoop()
        {
            NativeMethods.MSG msg;
            while (NativeMethods.GetMessage(out msg, IntPtr.Zero, 0, 0))
            {
                NativeMethods.TranslateMessage(ref msg);
                NativeMethods.DispatchMessage(ref msg);
            }
        }

        public void Stop()
        {
            if (_hWnd != IntPtr.Zero)
            {
                var nid = new NativeMethods.NOTIFYICONDATA
                {
                    cbSize = (uint)Marshal.SizeOf<NativeMethods.NOTIFYICONDATA>(),
                    hWnd = _hWnd,
                    uID = 1
                };
                NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_DELETE, ref nid);
                NativeMethods.DestroyWindow(_hWnd);
                _hWnd = IntPtr.Zero;
            }

            if (_hIcon != IntPtr.Zero)
            {
                // Technically we could call DestroyIcon, but it is a system-extracted icon and exiting anyway
                _hIcon = IntPtr.Zero;
            }

            NativeMethods.UnregisterClass(ClassName, Process.GetCurrentProcess().Handle);
        }

        private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                switch (msg)
                {
                    case NativeMethods.WM_TRAYICON:
                        uint mouseMsg = (uint)lParam.ToInt64();
                        if (mouseMsg == NativeMethods.WM_RBUTTONUP)
                        {
                            ShowContextMenu();
                        }
                        else if (mouseMsg == NativeMethods.WM_LBUTTONDBLCLK)
                        {
                            OpenConfigFile();
                        }
                        break;

                    case NativeMethods.WM_DESTROY:
                        NativeMethods.PostQuitMessage(0);
                        break;
                }
            }
            catch (Exception ex)
            {
                ConfigManager.LogDebug($"Exception in WndProc message {msg}: {ex}");
            }

            return NativeMethods.DefWindowProc(hWnd, msg, wParam, lParam);
        }

        private void ShowContextMenu()
        {
            IntPtr hMenu = NativeMethods.CreatePopupMenu();
            if (hMenu == IntPtr.Zero) return;

            // Title
            NativeMethods.AppendMenu(hMenu, NativeMethods.MF_STRING | NativeMethods.MF_DISABLED, (IntPtr)ID_TITLE, "ProfileHop Browser Router");
            
            // Active Browser Indicator
            ActiveBrowserInfo activeBrowser = _tracker.CurrentActiveBrowser;
            string activeText;
            if (string.IsNullOrEmpty(activeBrowser.DisplayName))
            {
                activeText = "None (Fallback)";
            }
            else
            {
                activeText = activeBrowser.DisplayName.Contains('(')
                    ? activeBrowser.DisplayName
                    : $"{activeBrowser.DisplayName} (default)";
            }
            NativeMethods.AppendMenu(hMenu, NativeMethods.MF_STRING | NativeMethods.MF_DISABLED, (IntPtr)ID_ACTIVE_BROWSER, $"Active: {activeText}");
            
            NativeMethods.AppendMenu(hMenu, NativeMethods.MF_SEPARATOR, IntPtr.Zero, "");

            // Actions
            NativeMethods.AppendMenu(hMenu, NativeMethods.MF_STRING, (IntPtr)ID_EDIT_CONFIG, "Edit Configuration");
            NativeMethods.AppendMenu(hMenu, NativeMethods.MF_STRING, (IntPtr)ID_OPEN_LOG, "View Debug Log");
            NativeMethods.AppendMenu(hMenu, NativeMethods.MF_STRING, (IntPtr)ID_REGISTER, "Register Default App Capability");
            NativeMethods.AppendMenu(hMenu, NativeMethods.MF_STRING, (IntPtr)ID_UNREGISTER, "Unregister Capability");
            NativeMethods.AppendMenu(hMenu, NativeMethods.MF_STRING, (IntPtr)ID_REGISTER_STARTUP, "Launch at Startup");
            NativeMethods.AppendMenu(hMenu, NativeMethods.MF_STRING, (IntPtr)ID_UNREGISTER_STARTUP, "Disable Startup");
            
            NativeMethods.AppendMenu(hMenu, NativeMethods.MF_SEPARATOR, IntPtr.Zero, "");
            NativeMethods.AppendMenu(hMenu, NativeMethods.MF_STRING, (IntPtr)ID_EXIT, "Exit");

            // Show and track popup menu
            NativeMethods.POINT pt;
            NativeMethods.GetCursorPos(out pt);

            // Set foreground window before tracking popup menu, which is required by Win32
            // so clicking outside the menu will close it.
            NativeMethods.SetForegroundWindow(_hWnd);

            int selectedId = NativeMethods.TrackPopupMenu(
                hMenu,
                NativeMethods.TPM_RETURNCMD | NativeMethods.TPM_RIGHTBUTTON,
                pt.X,
                pt.Y,
                0,
                _hWnd,
                IntPtr.Zero
            );

            NativeMethods.DestroyMenu(hMenu);

            HandleMenuCommand(selectedId);
        }

        private void HandleMenuCommand(int id)
        {
            switch (id)
            {
                case ID_EDIT_CONFIG:
                    OpenConfigFile();
                    break;

                case ID_OPEN_LOG:
                    OpenLogFile();
                    break;

                case ID_REGISTER:
                    try
                    {
                        Program.RegisterApp();
                        ShowBalloonNotification("ProfileHop Registered", "Successfully registered! Opening Default Apps settings...");
                        
                        // Open Windows default apps settings
                        Process.Start(new ProcessStartInfo("ms-settings:defaultapps") { UseShellExecute = true });
                    }
                    catch (Exception ex)
                    {
                        ShowBalloonNotification("Registration Error", ex.Message);
                    }
                    break;

                case ID_UNREGISTER:
                    try
                    {
                        Program.UnregisterApp();
                        ShowBalloonNotification("ProfileHop Unregistered", "Successfully removed association registry entries.");
                    }
                    catch (Exception ex)
                    {
                        ShowBalloonNotification("Unregistration Error", ex.Message);
                    }
                    break;

                case ID_REGISTER_STARTUP:
                    Program.RegisterStartup();
                    ShowBalloonNotification("ProfileHop Startup", "Registered to launch at startup.");
                    break;

                case ID_UNREGISTER_STARTUP:
                    Program.UnregisterStartup();
                    ShowBalloonNotification("ProfileHop Startup", "Unregistered from startup.");
                    break;

                case ID_EXIT:
                    _onExit();
                    break;
            }
        }

        private void OpenConfigFile()
        {
            try
            {
                ConfigManager.LoadOrCreate();
                Process.Start(new ProcessStartInfo("notepad.exe", $"\"{ConfigManager.ConfigPath}\"") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                ConfigManager.LogDebug($"Failed to open config file: {ex.Message}");
            }
        }

        private void OpenLogFile()
        {
            try
            {
                string logPath = Path.Combine(Path.GetDirectoryName(ConfigManager.ConfigPath) ?? "", "debug.log");
                if (File.Exists(logPath))
                {
                    Process.Start(new ProcessStartInfo("notepad.exe", $"\"{logPath}\"") { UseShellExecute = true });
                }
            }
            catch (Exception ex)
            {
                ConfigManager.LogDebug($"Failed to open log file: {ex.Message}");
            }
        }

        public void ShowBalloonNotification(string title, string text)
        {
            if (_hWnd == IntPtr.Zero) return;

            var nid = new NativeMethods.NOTIFYICONDATA
            {
                cbSize = (uint)Marshal.SizeOf<NativeMethods.NOTIFYICONDATA>(),
                hWnd = _hWnd,
                uID = 1,
                uFlags = 0x00000010, // NIF_INFO
                szInfo = text,
                szInfoTitle = title,
                dwInfoFlags = 0x00000001 // NIIF_INFO
            };

            NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_MODIFY, ref nid);
        }

        public void UpdateActiveBrowser(ActiveBrowserInfo activeBrowser)
        {
            if (_hWnd == IntPtr.Zero) return;

            string activeText;
            if (string.IsNullOrEmpty(activeBrowser.DisplayName))
            {
                activeText = "None (Fallback)";
            }
            else
            {
                activeText = activeBrowser.DisplayName.Contains('(')
                    ? activeBrowser.DisplayName
                    : $"{activeBrowser.DisplayName} (default)";
            }

            string tipText = $"ProfileHop Browser Router - {activeText}";
            if (tipText.Length >= 128)
            {
                tipText = tipText.Substring(0, 127);
            }

            var nid = new NativeMethods.NOTIFYICONDATA
            {
                cbSize = (uint)Marshal.SizeOf<NativeMethods.NOTIFYICONDATA>(),
                hWnd = _hWnd,
                uID = 1,
                uFlags = NativeMethods.NIF_TIP,
                szTip = tipText
            };

            NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_MODIFY, ref nid);
        }
    }
}
