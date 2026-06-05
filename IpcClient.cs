using System;
using System.IO;
using System.IO.Pipes;
using System.Text;

namespace ProfileHop
{
    public static class IpcClient
    {
        public static ActiveBrowserLaunchInfo? GetActiveBrowser(int timeoutMs = 250)
        {
            string? payload = GetActiveBrowserPayload(timeoutMs);
            if (payload == null)
            {
                return null;
            }

            return ActiveBrowserInfo.ParseIpcPayload(payload);
        }

        public static string? GetActiveBrowserPayload(int timeoutMs = 250)
        {
            string pipeName = $"ProfileHopPipe_{Environment.UserName}";
            try
            {
                Console.WriteLine($"IpcClient: Connecting to named pipe '{pipeName}' with timeout {timeoutMs}ms...");
                using var client = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut);
                client.Connect(timeoutMs);

                Console.WriteLine("IpcClient: Connected. Sending command 'GET_ACTIVE_BROWSER'...");
                WriteLine(client, "GET_ACTIVE_BROWSER");

                Console.WriteLine("IpcClient: Command sent. Reading response...");
                string response = ReadLine(client);
                Console.WriteLine($"IpcClient: Response received: '{response}'");
                return response;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"IpcClient: Connection/Query failed: {ex.Message}");
                return null;
            }
        }

        private static void WriteLine(Stream stream, string text)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text + "\n");
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush();
        }

        private static string ReadLine(Stream stream)
        {
            using var ms = new MemoryStream();
            while (true)
            {
                int b = stream.ReadByte();
                if (b == -1 || b == '\n')
                {
                    break;
                }
                if (b != '\r')
                {
                    ms.WriteByte((byte)b);
                }
            }
            return Encoding.UTF8.GetString(ms.ToArray());
        }
    }
}
