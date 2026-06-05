using System;

namespace ProfileHop
{
    public sealed class ActiveBrowserInfo
    {
        public string ProcessName { get; init; } = string.Empty;
        public string DisplayName { get; init; } = string.Empty;
        public string ExecutablePath { get; init; } = string.Empty;
        public string LaunchArguments { get; init; } = string.Empty;

        public bool Matches(ActiveBrowserInfo? other)
        {
            if (other is null)
            {
                return false;
            }

            return string.Equals(ProcessName, other.ProcessName, StringComparison.OrdinalIgnoreCase)
                && string.Equals(LaunchArguments, other.LaunchArguments, StringComparison.OrdinalIgnoreCase);
        }

        public string ToIpcPayload()
        {
            return string.IsNullOrEmpty(LaunchArguments)
                ? ExecutablePath
                : $"{ExecutablePath}\x1F{LaunchArguments}";
        }

        public static ActiveBrowserLaunchInfo ParseIpcPayload(string payload)
        {
            if (string.IsNullOrWhiteSpace(payload))
            {
                return new ActiveBrowserLaunchInfo(string.Empty, string.Empty);
            }

            int separatorIndex = payload.IndexOf('\x1F');
            if (separatorIndex < 0)
            {
                return new ActiveBrowserLaunchInfo(payload, string.Empty);
            }

            string path = payload[..separatorIndex];
            string args = payload[(separatorIndex + 1)..];
            return new ActiveBrowserLaunchInfo(path, args);
        }
    }

    public readonly struct ActiveBrowserLaunchInfo
    {
        public ActiveBrowserLaunchInfo(string executablePath, string launchArguments)
        {
            ExecutablePath = executablePath;
            LaunchArguments = launchArguments;
        }

        public string ExecutablePath { get; }
        public string LaunchArguments { get; }
    }
}
