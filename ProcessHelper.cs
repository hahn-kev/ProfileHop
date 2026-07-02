using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace ProfileHop
{
    internal static class ProcessHelper
    {
        private const int ProcessBasicInformationClass = 0;
        private const int ProcessCommandLineInformationClass = 60;
        private const uint ProcessQueryLimitedInformation = 0x1000;
        private const uint ProcessQueryInformation = 0x0400;
        private const uint ProcessVmRead = 0x0010;

        [StructLayout(LayoutKind.Sequential)]
        private struct ProcessBasicInformationData
        {
            public IntPtr Reserved1;
            public IntPtr PebBaseAddress;
            public IntPtr Reserved2_0;
            public IntPtr Reserved2_1;
            public IntPtr UniqueProcessId;
            public IntPtr InheritedFromUniqueProcessId;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct UnicodeString
        {
            public ushort Length;
            public ushort MaximumLength;
            public IntPtr Buffer;
        }

        [DllImport("ntdll.dll")]
        private static extern int NtQueryInformationProcess(
            IntPtr processHandle,
            int processInformationClass,
            IntPtr processInformation,
            int processInformationLength,
            out int returnLength);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ReadProcessMemory(
            IntPtr hProcess,
            IntPtr lpBaseAddress,
            byte[] lpBuffer,
            int dwSize,
            out int lpNumberOfBytesRead);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool IsWow64Process(IntPtr hProcess, out bool wow64Process);

        public static string? GetProcessName(uint pid)
        {
            IntPtr hProcess = NativeMethods.OpenProcess(ProcessQueryLimitedInformation, false, pid);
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
                    return Path.GetFileNameWithoutExtension(sb.ToString());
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

        public static string? GetCommandLine(uint pid)
        {
            IntPtr hProcess = NativeMethods.OpenProcess(
                ProcessQueryInformation | ProcessVmRead,
                false,
                pid);

            if (hProcess == IntPtr.Zero)
            {
                hProcess = NativeMethods.OpenProcess(
                    ProcessQueryLimitedInformation | ProcessVmRead,
                    false,
                    pid);
            }

            if (hProcess == IntPtr.Zero)
            {
                ConfigManager.LogDebug($"GetCommandLine: OpenProcess failed for PID {pid}");
                return null;
            }

            try
            {
                string? commandLine = GetCommandLineFromPeb(hProcess);
                if (!string.IsNullOrEmpty(commandLine))
                {
                    return commandLine;
                }

                return GetCommandLineFromNtQuery(hProcess);
            }
            catch (Exception ex)
            {
                ConfigManager.LogDebug($"GetCommandLine error for PID {pid}: {ex.Message}");
            }
            finally
            {
                NativeMethods.CloseHandle(hProcess);
            }

            return null;
        }

        public static string ResolveFirefoxLaunchArguments(uint pid)
        {
            uint currentPid = pid;
            var checkedPids = new HashSet<uint>();

            while (currentPid != 0)
            {
                if (!checkedPids.Add(currentPid))
                {
                    break;
                }

                string? name = GetProcessName(currentPid);
                if (!string.Equals(name, "firefox", StringComparison.OrdinalIgnoreCase))
                {
                    break;
                }

                string? commandLine = GetCommandLine(currentPid);
                string launchArgs = ExtractFirefoxLaunchArguments(commandLine);
                if (!string.IsNullOrEmpty(launchArgs))
                {
                    return launchArgs;
                }

                uint parentPid = GetParentProcessId(currentPid);
                if (parentPid == 0 || parentPid == currentPid)
                {
                    break;
                }

                currentPid = parentPid;
            }

            return string.Empty;
        }

        public static uint GetParentProcessId(uint pid)
        {
            IntPtr hProcess = NativeMethods.OpenProcess(ProcessQueryLimitedInformation, false, pid);
            if (hProcess == IntPtr.Zero)
            {
                return 0;
            }

            try
            {
                if (!TryGetProcessBasicInformation(hProcess, out ProcessBasicInformationData info))
                {
                    return 0;
                }

                return (uint)info.InheritedFromUniqueProcessId.ToInt64();
            }
            catch (Exception ex)
            {
                ConfigManager.LogDebug($"GetParentProcessId error for PID {pid}: {ex.Message}");
            }
            finally
            {
                NativeMethods.CloseHandle(hProcess);
            }

            return 0;
        }

        public static string ExtractFirefoxLaunchArguments(string? commandLine)
        {
            if (string.IsNullOrWhiteSpace(commandLine))
            {
                return string.Empty;
            }

            string[] args = SplitCommandLine(commandLine);
            var launchArgs = new StringBuilder();

            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i];
                if (string.Equals(arg, "-p", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(arg, "--profile", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(arg, "-profile", StringComparison.OrdinalIgnoreCase))
                {
                    if (launchArgs.Length > 0)
                    {
                        launchArgs.Append(' ');
                    }

                    launchArgs.Append(arg);

                    if (i + 1 < args.Length)
                    {
                        launchArgs.Append(' ');
                        launchArgs.Append(args[i + 1]);
                        i++;
                    }

                    break;
                }
            }

            return launchArgs.ToString();
        }

        public static string BuildDisplayName(string browserName, string launchArguments)
        {
            if (string.IsNullOrWhiteSpace(launchArguments))
            {
                return browserName;
            }

            string[] args = SplitCommandLine(launchArguments, isFullCommandLine: false);
            for (int i = 0; i < args.Length; i++)
            {
                if ((string.Equals(args[i], "-p", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(args[i], "--profile", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(args[i], "-profile", StringComparison.OrdinalIgnoreCase))
                    && i + 1 < args.Length)
                {
                    string profile = args[i + 1];
                    if (profile.Contains('\\') || profile.Contains('/'))
                    {
                        profile = Path.GetFileName(profile.TrimEnd('\\', '/'));
                    }

                    return $"{browserName} ({profile})";
                }
            }

            return browserName;
        }

        private static string? GetCommandLineFromNtQuery(IntPtr hProcess)
        {
            int unicodeStringSize = Marshal.SizeOf<UnicodeString>();
            IntPtr buffer = Marshal.AllocHGlobal(unicodeStringSize);
            try
            {
                int status = NtQueryInformationProcess(
                    hProcess,
                    ProcessCommandLineInformationClass,
                    buffer,
                    unicodeStringSize,
                    out _);

                if (status != 0)
                {
                    return null;
                }

                var unicodeString = Marshal.PtrToStructure<UnicodeString>(buffer);
                return ReadRemoteUnicodeString(hProcess, unicodeString);
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        private static string? GetCommandLineFromPeb(IntPtr hProcess)
        {
            if (!TryGetProcessBasicInformation(hProcess, out ProcessBasicInformationData info))
            {
                return null;
            }

            if (info.PebBaseAddress == IntPtr.Zero)
            {
                return null;
            }

            bool targetIs64Bit = IsTarget64Bit(hProcess);
            int processParametersOffset = targetIs64Bit ? 0x20 : 0x10;
            int commandLineOffset = targetIs64Bit ? 0x70 : 0x40;
            int pointerSize = targetIs64Bit ? 8 : 4;

            IntPtr processParameters = ReadPointer(hProcess, info.PebBaseAddress + processParametersOffset, pointerSize);
            if (processParameters == IntPtr.Zero)
            {
                return null;
            }

            if (!TryReadUnicodeString(hProcess, processParameters + commandLineOffset, out UnicodeString commandLine))
            {
                return null;
            }

            return ReadRemoteUnicodeString(hProcess, commandLine);
        }

        private static bool TryGetProcessBasicInformation(IntPtr hProcess, out ProcessBasicInformationData info)
        {
            info = default;
            int infoSize = Marshal.SizeOf<ProcessBasicInformationData>();
            IntPtr buffer = Marshal.AllocHGlobal(infoSize);
            try
            {
                int status = NtQueryInformationProcess(
                    hProcess,
                    ProcessBasicInformationClass,
                    buffer,
                    infoSize,
                    out _);

                if (status != 0)
                {
                    return false;
                }

                info = Marshal.PtrToStructure<ProcessBasicInformationData>(buffer);
                return true;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        private static bool IsTarget64Bit(IntPtr hProcess)
        {
            if (!Environment.Is64BitOperatingSystem)
            {
                return false;
            }

            if (!IsWow64Process(hProcess, out bool wow64))
            {
                return Environment.Is64BitProcess;
            }

            return !wow64;
        }

        private static IntPtr ReadPointer(IntPtr hProcess, IntPtr address, int pointerSize)
        {
            byte[] buffer = new byte[pointerSize];
            if (!ReadProcessMemory(hProcess, address, buffer, buffer.Length, out _))
            {
                return IntPtr.Zero;
            }

            return pointerSize == 8
                ? new IntPtr(BitConverter.ToInt64(buffer, 0))
                : new IntPtr(BitConverter.ToInt32(buffer, 0));
        }

        private static bool TryReadUnicodeString(IntPtr hProcess, IntPtr address, out UnicodeString value)
        {
            value = default;
            int size = Marshal.SizeOf<UnicodeString>();
            byte[] buffer = new byte[size];
            if (!ReadProcessMemory(hProcess, address, buffer, buffer.Length, out _))
            {
                return false;
            }

            GCHandle handle = GCHandle.Alloc(buffer, GCHandleType.Pinned);
            try
            {
                value = Marshal.PtrToStructure<UnicodeString>(handle.AddrOfPinnedObject());
                return true;
            }
            finally
            {
                handle.Free();
            }
        }

        private static string? ReadRemoteUnicodeString(IntPtr hProcess, UnicodeString unicodeString)
        {
            if (unicodeString.Buffer == IntPtr.Zero || unicodeString.Length == 0)
            {
                return null;
            }

            byte[] commandLineBytes = new byte[unicodeString.Length];
            if (!ReadProcessMemory(hProcess, unicodeString.Buffer, commandLineBytes, commandLineBytes.Length, out _))
            {
                return null;
            }

            return Encoding.Unicode.GetString(commandLineBytes);
        }

        internal static string[] SplitCommandLine(string commandLine, bool isFullCommandLine = true)
        {
            var args = new System.Collections.Generic.List<string>();
            var current = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < commandLine.Length; i++)
            {
                char c = commandLine[i];
                if (c == '"')
                {
                    inQuotes = !inQuotes;
                    continue;
                }

                if (char.IsWhiteSpace(c) && !inQuotes)
                {
                    if (current.Length > 0)
                    {
                        args.Add(current.ToString());
                        current.Clear();
                    }

                    continue;
                }

                current.Append(c);
            }

            if (current.Length > 0)
            {
                args.Add(current.ToString());
            }

            if (isFullCommandLine && args.Count > 0)
            {
                args.RemoveAt(0);
            }

            return args.ToArray();
        }
    }
}
