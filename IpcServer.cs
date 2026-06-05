using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;

namespace ProfileHop
{
    public class IpcServer
    {
        private readonly string _pipeName;
        private readonly Func<string> _getActiveBrowserPath;
        private Thread? _thread;
        private bool _stopRequested;

        public IpcServer(Func<string> getActiveBrowserPath)
        {
            _pipeName = $"ProfileHopPipe_{Environment.UserName}";
            _getActiveBrowserPath = getActiveBrowserPath;
        }

        public void Start()
        {
            _stopRequested = false;
            _thread = new Thread(ServerLoop)
            {
                IsBackground = true,
                Name = "ProfileHopIpcServer"
            };
            _thread.Start();
        }

        public void Stop()
        {
            _stopRequested = true;
            try
            {
                // Signal the pipe to unblock WaitForConnection
                using var client = new NamedPipeClientStream(".", _pipeName, PipeDirection.InOut);
                client.Connect(100);
            }
            catch
            {
                // Ignore errors during shutdown
            }
            
            _thread?.Join(1000);
        }

        private void ServerLoop()
        {
            while (!_stopRequested)
            {
                NamedPipeServerStream? serverStream = null;
                try
                {
                    serverStream = new NamedPipeServerStream(
                        _pipeName,
                        PipeDirection.InOut,
                        1, // Max number of server instances
                        PipeTransmissionMode.Byte,
                        PipeOptions.None
                    );

                    serverStream.WaitForConnection();

                    if (_stopRequested)
                    {
                        break;
                    }

                    ConfigManager.LogDebug("IPC Server: Client connected.");

                    ConfigManager.LogDebug("IPC Server: Reading command...");
                    string command = ReadLine(serverStream);
                    ConfigManager.LogDebug($"IPC Server: Command received: '{command}'");

                    if (command == "GET_ACTIVE_BROWSER")
                    {
                        string payload = _getActiveBrowserPath();
                        ConfigManager.LogDebug($"IPC Server: Sending active browser payload: '{payload}'");
                        WriteLine(serverStream, payload);
                        ConfigManager.LogDebug("IPC Server: Response sent successfully.");
                    }
                }
                catch (Exception ex)
                {
                    ConfigManager.LogDebug($"IPC Server loop error: {ex.Message}");
                    Thread.Sleep(500); // Backoff
                }
                finally
                {
                    serverStream?.Dispose();
                }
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
