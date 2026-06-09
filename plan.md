# Implementation Plan: ProfileHop (Native AOT Browser Router)

ProfileHop is a lightweight, fast, Native AOT compiled C# utility that acts as the Windows default browser. It routes incoming links to the browser window the user was most recently active in.

## Design Overview

To ensure maximum performance and minimal memory footprint, ProfileHop is designed as a single executable compiled with .NET Native AOT. It operates in two main modes:
1. **Link Receiver (Default Mode)**: Fast startup execution when a link is clicked. It queries the background service for the active browser, launches that browser with the link, and exits. If the background service is not running, it starts it first.
2. **Background Service (`--background` flag)**: Runs in the system tray, monitors active window changes, maintains the "most recently active browser" state, and hosts a Named Pipe IPC server.

---

## User Review Required

> [!IMPORTANT]
> **Windows Default Browser Selection**
> Because of modern Windows security restrictions (User Choice hashes), programmatically changing the default browser directly is blocked by the OS. The app will register itself in the Registry (which requires no admin rights since it uses `HKCU`), but the user must manually select it in Windows Settings. 
> To make this seamless, the app will include a "Set as Default Browser" option in the tray menu that registers the app and then automatically opens the Windows Default Apps Settings screen (`ms-settings:defaultapps`).

---

## Proposed Changes

We will create a console application targeting `net10.0-windows`. Since it runs in the background and has a tray icon, we will configure it with `<OutputType>WinExe</OutputType>` to prevent a console window from popping up.

### Project Files

#### [NEW] [ProfileHop.csproj](file:///c:/dev/ProfileHop/ProfileHop.csproj)
The project file configured for .NET 10, Windows target platform, Native AOT compilation, and trimmed optimization.

#### [NEW] [Program.cs](file:///c:/dev/ProfileHop/Program.cs)
The entry point of the application. It parses arguments to delegate tasks:
- `--register`: Registers the app in the Registry.
- `--unregister`: Removes the app registry entries.
- `--background`: Launches the background service (system tray + window tracker + IPC server).
- `<URL>`: Routes the link to the active browser.

#### [NEW] [Config.cs](file:///c:/dev/ProfileHop/Config.cs)
Manages the configuration file stored in `%APPDATA%\ProfileHop\config.json`.
- Features smart auto-detection of common browsers (Chrome, Edge, Firefox, Brave, Vivaldi, Opera, Zen).
- Supports configuring the tracking strategy via `TrackingStrategy` (defaults to `"Hook"`).
- Implements source-generated JSON serialization to be fully compatible with Native AOT compilation.

#### [NEW] [NativeMethods.cs](file:///c:/dev/ProfileHop/NativeMethods.cs)
Contains P/Invoke declarations for Windows APIs used:
- Foreground window tracking (`GetForegroundWindow`, `GetWindowThreadProcessId`, `OpenProcess`, `QueryFullProcessImageName`).
- System tray management (`Shell_NotifyIcon`, `RegisterClassEx`, `CreateWindowEx`, `DefWindowProc`, `PostQuitMessage`, etc.).
- Shell notifications (`SHChangeNotify`).

#### [NEW] [WindowTracker.cs](file:///c:/dev/ProfileHop/WindowTracker.cs)
Performs active window tracking.
- Delegates window tracking to a pluggable tracking strategy (defaults to `HookWindowTrackingStrategy`).
- Checks if the focused window process name matches a configured browser.
- Updates the "most recently active browser" state.

#### [NEW] [IWindowTrackingStrategy.cs](file:///c:/dev/ProfileHop/IWindowTrackingStrategy.cs)
Defines the interface for pluggable window tracking strategies.

#### [NEW] [PollingWindowTrackingStrategy.cs](file:///c:/dev/ProfileHop/PollingWindowTrackingStrategy.cs)
Implements the window tracking strategy by polling the active window in a loop.

#### [NEW] [HookWindowTrackingStrategy.cs](file:///c:/dev/ProfileHop/HookWindowTrackingStrategy.cs)
Implements the active window tracking strategy using `SetWinEventHook` to listen for `EVENT_SYSTEM_FOREGROUND` natively without polling or WPF dependencies.

#### [NEW] [TrayIconManager.cs](file:///c:/dev/ProfileHop/TrayIconManager.cs)
Creates the system tray icon using raw Win32 APIs (fully AOT compatible with no WinForms/WPF overhead).
- Registers a message-only window class.
- Shows a notification icon with a web/globe icon from `shell32.dll`.
- Creates a context menu on right-click allowing the user to see the active browser, open/edit the config, register the app, and exit.

#### [NEW] [IpcServer.cs](file:///c:/dev/ProfileHop/IpcServer.cs)
Hosts a local named pipe server (`ProfileHopPipe`) in the background process.
- Listens for connections.
- Responds with the executable path of the most recently active browser.

#### [NEW] [IpcClient.cs](file:///c:/dev/ProfileHop/IpcClient.cs)
Queries the named pipe server from the Link Receiver.
- Connects with a timeout.
- Starts the background service if the connection fails.
- Retrieves the target browser path.

---

## Verification Plan

### Automated Tests
Since Native AOT relies on platform-specific C++ compilers, we will compile and test the app locally:
1. Run `dotnet publish -r win-x64 -c Release /p:PublishAot=true` to ensure zero compilation or trimming errors.
2. Run the resulting AOT binary in `bin/Release/net10.0-windows/win-x64/publish/ProfileHop.exe` to verify behavior.

### Manual Verification
1. **First-run Auto-detection**: Delete `%APPDATA%\ProfileHop\config.json`, run the executable, and verify a fresh config file is created with all installed browsers auto-detected.
2. **Registration**: Run `ProfileHop.exe --register`. Verify that "ProfileHop" appears in the Windows Default Apps list.
3. **Tray Icon**: Run `ProfileHop.exe --background` and verify that the tray icon appears with a right-click context menu.
4. **Foreground Window Tracking**: 
   - Open Chrome, focus it, and right-click the tray icon to verify it shows "Active Browser: Chrome".
   - Open Firefox, focus it, and right-click the tray icon to verify it changes to "Active Browser: Firefox".
5. **Routing Functionality**:
   - Run `ProfileHop.exe "https://google.com"` while Chrome was last focused. Confirm Chrome opens the link.
   - Run `ProfileHop.exe "https://github.com"` while Firefox was last focused. Confirm Firefox opens the link.
   - Close the background process. Run `ProfileHop.exe "https://example.com"`. Verify that the background process is auto-started, and then the link opens successfully.
