using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;

namespace ProfileHop
{
    internal static class Program
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern int MessageBox(IntPtr hWnd, string text, string caption, uint type);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AttachConsole(int dwProcessId);
        private const int ATTACH_PARENT_PROCESS = -1;

        [STAThread]
        private static void Main(string[] args)
        {
            try
            {
                if (args.Length == 0)
                {
                    ShowUsageDialog();
                    return;
                }

                string firstArg = args[0];

                if (string.Equals(firstArg, "--background", StringComparison.OrdinalIgnoreCase))
                {
                    RunBackgroundService();
                }
                else if (string.Equals(firstArg, "--register", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        RegisterApp();
                        MessageBox(IntPtr.Zero, "ProfileHop has been successfully registered!\n\nWindows Default Apps settings will now open. Please select ProfileHop as your Default Web Browser.", "ProfileHop Registration", 0x40);
                        Process.Start(new ProcessStartInfo("ms-settings:defaultapps") { UseShellExecute = true });
                    }
                    catch (Exception ex)
                    {
                        MessageBox(IntPtr.Zero, $"Failed to register: {ex.Message}", "ProfileHop Error", 0x10);
                    }
                }
                else if (string.Equals(firstArg, "--unregister", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        UnregisterApp();
                        MessageBox(IntPtr.Zero, "ProfileHop has been successfully unregistered.", "ProfileHop Unregistration", 0x40);
                    }
                    catch (Exception ex)
                    {
                        MessageBox(IntPtr.Zero, $"Failed to unregister: {ex.Message}", "ProfileHop Error", 0x10);
                    }
                }
                else
                {
                    // Treat the argument as a URL
                    RouteUrl(firstArg);
                }
            }
            catch (Exception ex)
            {
                ConfigManager.LogDebug($"CRITICAL UNHANDLED EXCEPTION in Main: {ex}");
            }
        }

        private static void ShowUsageDialog()
        {
            MessageBox(
                IntPtr.Zero,
                "ProfileHop: Smart Browser Router\n\n" +
                "Routes links to the browser window you were active in most recently.\n\n" +
                "Command Line Options:\n" +
                "  --background   : Launches the background window-monitoring service\n" +
                "  --register         : Registers the app as a Windows web browser\n" +
                "  --unregister     : Removes registry registrations\n\n" +
                "Setup Instructions:\n" +
                "1. Run ProfileHop with --register.\n" +
                "2. Choose ProfileHop as the default browser in Windows settings.\n" +
                "3. Links will automatically trigger the background service and route to your active browser.",
                "ProfileHop",
                0x40
            );
        }

        private static void RunBackgroundService()
        {
            // Named Mutex to ensure only one instance of the background service runs per user
            using var mutex = new Mutex(true, "ProfileHopMutex_" + Environment.UserName, out bool createdNew);
            if (!createdNew)
            {
                return;
            }

            var config = ConfigManager.LoadOrCreate();
            ConfigManager.LogDebug($"Background service started. User: '{Environment.UserName}', Pipe: 'ProfileHopPipe_{Environment.UserName}'");

            WindowTracker? tracker = null;
            IpcServer? server = null;
            TrayIconManager? trayIcon = null;

            tracker = new WindowTracker(config, (activeBrowser) =>
            {
                ConfigManager.LogDebug($"Active browser changed to: {activeBrowser}");
            });

            server = new IpcServer(() =>
            {
                // Fetch current active browser executable path
                string activeName = tracker.CurrentActiveBrowser;
                BrowserInfo? activeBrowser = null;

                if (!string.IsNullOrEmpty(activeName))
                {
                    activeBrowser = config.Browsers.Find(b => string.Equals(b.ProcessName, activeName, StringComparison.OrdinalIgnoreCase));
                }

                if (activeBrowser == null && !string.IsNullOrEmpty(config.DefaultBrowser))
                {
                    activeBrowser = config.Browsers.Find(b => string.Equals(b.ProcessName, config.DefaultBrowser, StringComparison.OrdinalIgnoreCase));
                }

                if (activeBrowser == null && config.Browsers.Count > 0)
                {
                    activeBrowser = config.Browsers[0];
                }

                if (activeBrowser != null)
                {
                    if (File.Exists(activeBrowser.ExecutablePath))
                    {
                        return activeBrowser.ExecutablePath;
                    }

                    // Fallback to first available browser that exists on disk
                    foreach (var b in config.Browsers)
                    {
                        if (File.Exists(b.ExecutablePath))
                        {
                            return b.ExecutablePath;
                        }
                    }
                }

                // Ultimate fallback
                return Environment.ExpandEnvironmentVariables(@"%ProgramFiles(x86)%\Microsoft\Edge\Application\msedge.exe");
            });

            trayIcon = new TrayIconManager(tracker, () =>
            {
                ConfigManager.LogDebug("Exiting background service...");
                server?.Stop();
                tracker?.Stop();
                trayIcon?.Stop(); // Cleans up tray and calls PostQuitMessage
            });

            try
            {
                tracker.Start();
                server.Start();
                trayIcon.Start();

                // Blocks the main thread running the Win32 message loop
                trayIcon.RunMessageLoop();
            }
            catch (Exception ex)
            {
                ConfigManager.LogDebug($"Critical error in background service: {ex.Message}");
            }
            finally
            {
                server?.Stop();
                tracker?.Stop();
                trayIcon?.Stop();
            }

            // Keep the components alive during the message loop execution
            GC.KeepAlive(tracker);
            GC.KeepAlive(server);
            GC.KeepAlive(trayIcon);
            GC.KeepAlive(mutex);

            ConfigManager.LogDebug("Background service stopped.");
        }

        private static void RouteUrl(string url)
        {
            // Attach to the parent console if launched from one, so Console.WriteLine outputs to the command prompt
            if (AttachConsole(ATTACH_PARENT_PROCESS))
            {
                // Reinitialize standard output stream to point to the attached console
                var standardOutput = new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true };
                Console.SetOut(standardOutput);
            }

            Console.WriteLine($"ProfileHop: Routing URL '{url}'");
            Console.WriteLine("ProfileHop: Querying active browser via Named Pipe IPC...");

            string? browserPath = IpcClient.GetActiveBrowserPath(150);

            if (browserPath == null)
            {
                Console.WriteLine("ProfileHop: IPC query timed out or background service is not running.");
                // Background service is not running. Let's start it.
                string exePath = Process.GetCurrentProcess().MainModule?.FileName 
                    ?? Path.Combine(AppContext.BaseDirectory, "ProfileHop.exe");

                try
                {
                    Console.WriteLine("ProfileHop: Starting background service...");
                    Process.Start(new ProcessStartInfo(exePath, "--background") { UseShellExecute = true });
                    
                    // Poll the pipe for a short moment while it starts
                    for (int i = 0; i < 10; i++)
                    {
                        Thread.Sleep(100);
                        browserPath = IpcClient.GetActiveBrowserPath(100);
                        if (browserPath != null)
                        {
                            Console.WriteLine($"ProfileHop: Connected to newly started background service after {i + 1} attempts.");
                            break;
                        }
                    }
                }
                catch (Exception ex)
                {
                    string err = $"Failed to auto-start background service: {ex.Message}";
                    Console.WriteLine($"ProfileHop: Error: {err}");
                    ConfigManager.LogDebug(err);
                }
            }
            else
            {
                Console.WriteLine($"ProfileHop: IPC Success. Received active browser path: '{browserPath}'");
            }

            // Fallback: If it's still null, load config and find a default browser locally
            if (browserPath == null)
            {
                Console.WriteLine("ProfileHop: Could not connect to background service. Falling back to local configuration...");
                var config = ConfigManager.LoadOrCreate();
                BrowserInfo? fallback = config.Browsers.Find(b => string.Equals(b.ProcessName, config.DefaultBrowser, StringComparison.OrdinalIgnoreCase));
                
                if (fallback == null && config.Browsers.Count > 0)
                {
                    fallback = config.Browsers[0];
                }

                if (fallback != null && File.Exists(fallback.ExecutablePath))
                {
                    browserPath = fallback.ExecutablePath;
                }
                else
                {
                    // Scan list for any existing browser
                    foreach (var b in config.Browsers)
                    {
                        if (File.Exists(b.ExecutablePath))
                        {
                            browserPath = b.ExecutablePath;
                            break;
                        }
                    }
                }

                if (browserPath == null)
                {
                    // Absolute fallback to MS Edge
                    browserPath = Environment.ExpandEnvironmentVariables(@"%ProgramFiles(x86)%\Microsoft\Edge\Application\msedge.exe");
                }
                
                Console.WriteLine($"ProfileHop: Local fallback resolved browser path to: '{browserPath}'");
            }

            // Launch the browser with the URL
            try
            {
                Console.WriteLine($"ProfileHop: Launching: '{browserPath}' with URL: '{url}'");
                Process.Start(new ProcessStartInfo(browserPath, $"\"{url}\"") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                string err = $"Failed to open URL in browser '{browserPath}': {ex.Message}";
                Console.WriteLine($"ProfileHop: Error: {err}");
                ConfigManager.LogDebug(err);
                
                // Last ditch effort: let the shell handle the URL directly
                try
                {
                    Console.WriteLine($"ProfileHop: Attempting shell default route for URL: '{url}'");
                    Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                }
                catch
                {
                    // Ignore
                }
            }
        }

        public static void RegisterApp()
        {
            string exePath = Process.GetCurrentProcess().MainModule?.FileName 
                ?? Path.Combine(AppContext.BaseDirectory, "ProfileHop.exe");

            // 1. Create StartMenuInternet keys (User-level)
            using (var key = Registry.CurrentUser.CreateSubKey(@"Software\Clients\StartMenuInternet\ProfileHop"))
            {
                key.SetValue("", "ProfileHop");
                using (var capabilities = key.CreateSubKey("Capabilities"))
                {
                    capabilities.SetValue("ApplicationDescription", "ProfileHop Default Browser Router");
                    capabilities.SetValue("ApplicationIcon", $"\"{exePath}\",0");
                    capabilities.SetValue("ApplicationName", "ProfileHop");
                    using (var urlAssoc = capabilities.CreateSubKey("URLAssociations"))
                    {
                        urlAssoc.SetValue("http", "ProfileHopURL");
                        urlAssoc.SetValue("https", "ProfileHopURL");
                    }
                }
            }

            // 2. Create ProgID key
            using (var key = Registry.CurrentUser.CreateSubKey(@"Software\Classes\ProfileHopURL"))
            {
                key.SetValue("", "ProfileHop URL");
                key.SetValue("FriendlyTypeName", "ProfileHop URL");
                using (var shell = key.CreateSubKey(@"shell\open\command"))
                {
                    shell.SetValue("", $"\"{exePath}\" \"%1\"");
                }
            }

            // 3. Register Application
            using (var key = Registry.CurrentUser.CreateSubKey(@"Software\RegisteredApplications"))
            {
                key.SetValue("ProfileHop", @"Software\Clients\StartMenuInternet\ProfileHop\Capabilities");
            }

            // Notify shell that associations have changed
            NativeMethods.SHChangeNotify(NativeMethods.SHCNE_ASSOCCHANGED, NativeMethods.SHCNF_FLUSH, IntPtr.Zero, IntPtr.Zero);
        }

        public static void UnregisterApp()
        {
            Registry.CurrentUser.DeleteSubKeyTree(@"Software\Clients\StartMenuInternet\ProfileHop", false);
            Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\ProfileHopURL", false);
            using (var key = Registry.CurrentUser.OpenSubKey(@"Software\RegisteredApplications", true))
            {
                key?.DeleteValue("ProfileHop", false);
            }

            // Notify shell that associations have changed
            NativeMethods.SHChangeNotify(NativeMethods.SHCNE_ASSOCCHANGED, NativeMethods.SHCNF_FLUSH, IntPtr.Zero, IntPtr.Zero);
        }
    }
}
