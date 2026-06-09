using System;
using System.Runtime.InteropServices;

namespace ProfileHop
{
    public class HookWindowTrackingStrategy : IWindowTrackingStrategy
    {
        private NativeMethods.WinEventProc? _hookDelegate;
        private IntPtr _hookId = IntPtr.Zero;
        private Action<uint>? _onActiveWindowChanged;

        public void Start(Action<uint> onActiveWindowChanged)
        {
            _onActiveWindowChanged = onActiveWindowChanged;

            // Keep the delegate alive to prevent garbage collection
            _hookDelegate = WinEventCallback;

            _hookId = NativeMethods.SetWinEventHook(
                NativeMethods.EVENT_SYSTEM_FOREGROUND,
                NativeMethods.EVENT_SYSTEM_FOREGROUND,
                IntPtr.Zero,
                _hookDelegate,
                0,
                0,
                NativeMethods.WINEVENT_OUTOFCONTEXT
            );

            if (_hookId == IntPtr.Zero)
            {
                ConfigManager.LogDebug("Failed to install SetWinEventHook.");
            }
            else
            {
                ConfigManager.LogDebug("Installed SetWinEventHook successfully.");
            }

            // Also trigger the initial active window check
            IntPtr hwnd = NativeMethods.GetForegroundWindow();
            if (hwnd != IntPtr.Zero)
            {
                NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
                if (pid != 0)
                {
                    _onActiveWindowChanged?.Invoke(pid);
                }
            }
            ConfigManager.LogDebug("Started HookWindowTrackingStrategy.");
        }

        public void Stop()
        {
            if (_hookId != IntPtr.Zero)
            {
                NativeMethods.UnhookWinEvent(_hookId);
                _hookId = IntPtr.Zero;
            }
            _hookDelegate = null;
        }

        private void WinEventCallback(
            IntPtr hWinEventHook,
            uint eventType,
            IntPtr hwnd,
            int idObject,
            int idChild,
            uint dwEventThread,
            uint dwmsEventTime)
        {
            try
            {
                if (eventType == NativeMethods.EVENT_SYSTEM_FOREGROUND && hwnd != IntPtr.Zero)
                {
                    NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
                    if (pid != 0)
                    {
                        _onActiveWindowChanged?.Invoke(pid);
                    }
                }
            }
            catch (Exception ex)
            {
                ConfigManager.LogDebug($"Error in HookWindowTrackingStrategy callback: {ex.Message}");
            }
        }
    }
}
