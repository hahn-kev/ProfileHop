using System;
using System.IO;
using System.Text;
using System.Threading;

namespace ProfileHop
{
    public class WindowTracker
    {
        private readonly AppConfig _config;
        private readonly Action<string> _onActiveBrowserChanged;
        private string _currentActiveBrowser;
        private Thread? _thread;
        private bool _stopRequested;

        public WindowTracker(AppConfig config, Action<string> onActiveBrowserChanged)
        {
            _config = config;
            _onActiveBrowserChanged = onActiveBrowserChanged;
            _currentActiveBrowser = config.DefaultBrowser;
        }

        public string CurrentActiveBrowser => _currentActiveBrowser;

        public void Start()
        {
            _stopRequested = false;
            _thread = new Thread(TrackLoop)
            {
                IsBackground = true,
                Name = "ProfileHopWindowTracker"
            };
            _thread.Start();
        }

        public void Stop()
        {
            _stopRequested = true;
            _thread?.Join(1000);
        }

        private void TrackLoop()
        {
            while (!_stopRequested)
            {
                try
                {
                    IntPtr hwnd = NativeMethods.GetForegroundWindow();
                    if (hwnd != IntPtr.Zero)
                    {
                        uint pid;
                        NativeMethods.GetWindowThreadProcessId(hwnd, out pid);
                        if (pid != 0)
                        {
                            string? processName = GetProcessName(pid);
                            if (!string.IsNullOrEmpty(processName))
                            {
                                // Check if this matches one of our configured browsers
                                foreach (var browser in _config.Browsers)
                                {
                                    if (string.Equals(browser.ProcessName, processName, StringComparison.OrdinalIgnoreCase))
                                    {
                                        if (!string.Equals(_currentActiveBrowser, browser.ProcessName, StringComparison.OrdinalIgnoreCase))
                                        {
                                            _currentActiveBrowser = browser.ProcessName;
                                            _onActiveBrowserChanged(_currentActiveBrowser);
                                        }
                                        break;
                                    }
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    ConfigManager.LogDebug($"WindowTracker loop error: {ex.Message}");
                }

                Thread.Sleep(200); // Poll every 200ms
            }
        }

        private string? GetProcessName(uint pid)
        {
            IntPtr hProcess = NativeMethods.OpenProcess(NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (hProcess == IntPtr.Zero)
            {
                return null;
            }

            try
            {
                var sb = new StringBuilder(1024);
                uint size = (uint)sb.Capacity;
                if (NativeMethods.QueryFullProcessImageName(hProcess, 0, sb, ref size))
                {
                    string fullPath = sb.ToString();
                    return Path.GetFileNameWithoutExtension(fullPath);
                }
            }
            catch (Exception ex)
            {
                ConfigManager.LogDebug($"GetProcessName error for PID {pid}: {ex.Message}");
            }
            finally
            {
                NativeMethods.CloseHandle(hProcess);
            }

            return null;
        }
    }
}
