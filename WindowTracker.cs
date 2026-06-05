using System;
using System.Threading;

namespace ProfileHop
{
    public class WindowTracker
    {
        private readonly AppConfig _config;
        private readonly Action<ActiveBrowserInfo> _onActiveBrowserChanged;
        private ActiveBrowserInfo _currentActiveBrowser;
        private Thread? _thread;
        private bool _stopRequested;

        public WindowTracker(AppConfig config, Action<ActiveBrowserInfo> onActiveBrowserChanged)
        {
            _config = config;
            _onActiveBrowserChanged = onActiveBrowserChanged;

            var defaultBrowser = config.Browsers.Find(b =>
                string.Equals(b.ProcessName, config.DefaultBrowser, StringComparison.OrdinalIgnoreCase))
                ?? (config.Browsers.Count > 0 ? config.Browsers[0] : null);

            _currentActiveBrowser = defaultBrowser != null
                ? CreateBrowserInfo(defaultBrowser, string.Empty)
                : new ActiveBrowserInfo();
        }

        public ActiveBrowserInfo CurrentActiveBrowser => _currentActiveBrowser;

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
                        NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
                        if (pid != 0)
                        {
                            UpdateFromProcess(pid);
                        }
                    }
                }
                catch (Exception ex)
                {
                    ConfigManager.LogDebug($"WindowTracker loop error: {ex.Message}");
                }

                Thread.Sleep(200);
            }
        }

        private void UpdateFromProcess(uint pid)
        {
            string? processName = ProcessHelper.GetProcessName(pid);
            if (string.IsNullOrEmpty(processName))
            {
                return;
            }

            foreach (var browser in _config.Browsers)
            {
                if (!string.Equals(browser.ProcessName, processName, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string launchArguments = ResolveLaunchArguments(pid, browser.ProcessName);
                var activeBrowser = CreateBrowserInfo(browser, launchArguments);

                if (!_currentActiveBrowser.Matches(activeBrowser))
                {
                    _currentActiveBrowser = activeBrowser;
                    _onActiveBrowserChanged(_currentActiveBrowser);
                }

                return;
            }
        }

        private static string ResolveLaunchArguments(uint pid, string processName)
        {
            if (!string.Equals(processName, "firefox", StringComparison.OrdinalIgnoreCase))
            {
                return string.Empty;
            }

            return ProcessHelper.ResolveFirefoxLaunchArguments(pid);
        }

        private static ActiveBrowserInfo CreateBrowserInfo(BrowserInfo browser, string launchArguments)
        {
            return new ActiveBrowserInfo
            {
                ProcessName = browser.ProcessName,
                ExecutablePath = browser.ExecutablePath,
                LaunchArguments = launchArguments,
                DisplayName = ProcessHelper.BuildDisplayName(browser.Name, launchArguments)
            };
        }
    }
}
