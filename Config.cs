using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ProfileHop
{
    public class BrowserInfo
    {
        public string Name { get; set; } = string.Empty;
        public string ProcessName { get; set; } = string.Empty;
        public string ExecutablePath { get; set; } = string.Empty;
    }

    public class AppConfig
    {
        public List<BrowserInfo> Browsers { get; set; } = new();
        public string DefaultBrowser { get; set; } = string.Empty;
        public string TrackingStrategy { get; set; } = "Hook";
    }

    [JsonSourceGenerationOptions(WriteIndented = true)]
    [JsonSerializable(typeof(AppConfig))]
    internal partial class AppConfigJsonContext : JsonSerializerContext
    {
    }

    public static class ConfigManager
    {
        private static readonly string AppDataFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "ProfileHop"
        );

        public static string ConfigPath => Path.Combine(AppDataFolder, "config.json");

        public static AppConfig LoadOrCreate()
        {
            try
            {
                if (!Directory.Exists(AppDataFolder))
                {
                    Directory.CreateDirectory(AppDataFolder);
                }

                if (File.Exists(ConfigPath))
                {
                    string json = File.ReadAllText(ConfigPath);
                    var config = JsonSerializer.Deserialize(json, AppConfigJsonContext.Default.AppConfig);
                    if (config != null && config.Browsers.Count > 0)
                    {
                        return config;
                    }
                }
            }
            catch (Exception ex)
            {
                LogDebug($"Error loading config: {ex.Message}");
            }

            // Create default configuration if loading fails or file doesn't exist
            var defaultConfig = CreateDefaultConfig();
            Save(defaultConfig);
            return defaultConfig;
        }

        public static void Save(AppConfig config)
        {
            try
            {
                if (!Directory.Exists(AppDataFolder))
                {
                    Directory.CreateDirectory(AppDataFolder);
                }

                string json = JsonSerializer.Serialize(config, AppConfigJsonContext.Default.AppConfig);
                File.WriteAllText(ConfigPath, json);
            }
            catch (Exception ex)
            {
                LogDebug($"Error saving config: {ex.Message}");
            }
        }

        private static AppConfig CreateDefaultConfig()
        {
            var config = new AppConfig();
            
            // List of candidate browsers with their potential paths
            var candidates = new[]
            {
                new { Name = "Chrome", Process = "chrome", Paths = new[] {
                    @"%ProgramFiles%\Google\Chrome\Application\chrome.exe",
                    @"%ProgramFiles(x86)%\Google\Chrome\Application\chrome.exe",
                    @"%LocalAppData%\Google\Chrome\Application\chrome.exe"
                }},
                new { Name = "Edge", Process = "msedge", Paths = new[] {
                    @"%ProgramFiles(x86)%\Microsoft\Edge\Application\msedge.exe",
                    @"%ProgramFiles%\Microsoft\Edge\Application\msedge.exe"
                }},
                new { Name = "Firefox", Process = "firefox", Paths = new[] {
                    @"%ProgramFiles%\Mozilla Firefox\firefox.exe",
                    @"%ProgramFiles(x86)%\Mozilla Firefox\firefox.exe",
                    @"%LocalAppData%\Mozilla Firefox\firefox.exe"
                }},
                new { Name = "Brave", Process = "brave", Paths = new[] {
                    @"%ProgramFiles%\BraveSoftware\Brave-Browser\Application\brave.exe",
                    @"%LocalAppData%\BraveSoftware\Brave-Browser\Application\brave.exe"
                }},
                new { Name = "Vivaldi", Process = "vivaldi", Paths = new[] {
                    @"%ProgramFiles%\Vivaldi\Application\vivaldi.exe",
                    @"%LocalAppData%\Vivaldi\Application\vivaldi.exe"
                }},
                new { Name = "Opera", Process = "opera", Paths = new[] {
                    @"%ProgramFiles%\Opera\launcher.exe",
                    @"%LocalAppData%\Programs\Opera\launcher.exe"
                }},
                new { Name = "Zen", Process = "zen", Paths = new[] {
                    @"%LocalAppData%\Zen\zen.exe"
                }}
            };

            foreach (var cand in candidates)
            {
                foreach (var pathTemplate in cand.Paths)
                {
                    string expanded = Environment.ExpandEnvironmentVariables(pathTemplate);
                    if (File.Exists(expanded))
                    {
                        config.Browsers.Add(new BrowserInfo
                        {
                            Name = cand.Name,
                            ProcessName = cand.Process,
                            ExecutablePath = expanded
                        });
                        break; // Found this browser, move to the next candidate
                    }
                }
            }

            // If we didn't find any browsers, add Edge as a default fallback since it is built into Windows
            if (config.Browsers.Count == 0)
            {
                string edgePath = Environment.ExpandEnvironmentVariables(@"%ProgramFiles(x86)%\Microsoft\Edge\Application\msedge.exe");
                config.Browsers.Add(new BrowserInfo
                {
                    Name = "Edge",
                    ProcessName = "msedge",
                    ExecutablePath = edgePath
                });
            }

            // Set Default Browser to the first detected browser
            config.DefaultBrowser = config.Browsers[0].ProcessName;

            return config;
        }

        public static void LogDebug(string message)
        {
            try
            {
                string logPath = Path.Combine(AppDataFolder, "debug.log");
                string logLine = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}";
                File.AppendAllText(logPath, logLine);
            }
            catch
            {
                // Ignore log errors
            }
        }
    }
}
