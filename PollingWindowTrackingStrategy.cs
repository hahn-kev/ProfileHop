using System;
using System.Threading;

namespace ProfileHop
{
    public class PollingWindowTrackingStrategy : IWindowTrackingStrategy
    {
        private Thread? _thread;
        private bool _stopRequested;
        private Action<uint>? _onActiveWindowChanged;

        public void Start(Action<uint> onActiveWindowChanged)
        {
            _onActiveWindowChanged = onActiveWindowChanged;
            _stopRequested = false;
            _thread = new Thread(TrackLoop)
            {
                IsBackground = true,
                Name = "ProfileHopWindowTracker"
            };
            _thread.Start();
            ConfigManager.LogDebug("Started PollingWindowTrackingStrategy.");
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
                            _onActiveWindowChanged?.Invoke(pid);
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
    }
}
