using System;

namespace ProfileHop
{
    public class WindowTracker
    {
        private readonly AppConfig _config;
        private readonly Action<ActiveBrowserInfo> _onActiveBrowserChanged;
        private ActiveBrowserInfo _currentActiveBrowser;
        private readonly IWindowTrackingStrategy _trackingStrategy;

        public WindowTracker(AppConfig config, Action<ActiveBrowserInfo> onActiveBrowserChanged, IWindowTrackingStrategy? trackingStrategy = null)
        {
            _config = config;
            _onActiveBrowserChanged = onActiveBrowserChanged;
            
            if (trackingStrategy != null)
            {
                _trackingStrategy = trackingStrategy;
            }
            else if (string.Equals(config.TrackingStrategy, "Polling", StringComparison.OrdinalIgnoreCase))
            {
                _trackingStrategy = new PollingWindowTrackingStrategy();
            }
            else
            {
                _trackingStrategy = new HookWindowTrackingStrategy();
            }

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
            _trackingStrategy.Start((pid) => Task.Run(() => UpdateFromProcess(pid)));
        }

        public void Stop()
        {
            _trackingStrategy.Stop();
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
