# ProfileHop

ProfileHop is a lightweight Windows utility that acts as your default browser and routes links to whichever browser window you were most recently using — including the correct Firefox profile when you have more than one open.

## How it works

ProfileHop runs in two modes:

1. **Link receiver (default)** — When you click a link, ProfileHop asks the background service which browser was last active and opens the URL there.
2. **Background service** — Monitors the foreground window, tracks the active browser (and Firefox profile), and answers requests over a named pipe.

If the background service is not running when a link is opened, ProfileHop starts it automatically.

## Features

- Routes links to Chrome, Edge, Firefox, Brave, Vivaldi, Opera, Zen, and other configured browsers
- Detects **Firefox profiles** (`firefox.exe -p Work`, etc.) from the focused window's process tree
- System tray icon with active-browser indicator
- Auto-detects installed browsers on first run
- Native AOT compiled for fast startup and low memory use

## Setup

### 1. Build

```powershell
dotnet publish -r win-x64 -c Release /p:PublishAot=true
```

The executable is at:

```
bin\Release\net10.0-windows\win-x64\publish\ProfileHop.exe
```

### 2. Register as a browser

```powershell
ProfileHop.exe --register
```

Windows will open **Default apps** settings. Select **ProfileHop** as your default web browser.

> Windows requires you to confirm the default browser in Settings — ProfileHop cannot set this automatically.

### 3. Start the background service

```powershell
ProfileHop.exe --background
```

The tray icon appears in the notification area. Right-click it to see the currently active browser, edit configuration, or exit.

You can add `--background` to your startup folder or Task Scheduler so it runs at login.

## Command-line options

| Option | Description |
|--------|-------------|
| `ProfileHop.exe <url>` | Route a URL to the last active browser |
| `ProfileHop.exe --background` | Start the tray / window-tracking service |
| `ProfileHop.exe --register` | Register ProfileHop as a Windows browser |
| `ProfileHop.exe --unregister` | Remove registry entries |

## Testing

### Clickable test links

With ProfileHop set as your default browser, click these links directly from this file in your editor (preview or Ctrl+click). Focus the browser or Firefox profile you want first — the link should open there.

**Basic**

- [example.com](https://example.com?profilehop=test-basic)
- [Google](https://www.google.com?profilehop=test-google)
- [GitHub](https://github.com?profilehop=test-github)

**Tell browsers apart** — focus one browser, click a link, then switch browser and click another:

- [Test A — example.com](https://example.com?profilehop=test-a)
- [Test B — example.com](https://example.com?profilehop=test-b)
- [Test C — example.com](https://example.com?profilehop=test-c)

**Firefox profiles** — focus your Work (or other named) profile, then click:

- [Firefox profile test](https://example.com?profilehop=test-firefox-profile)

### Command-line test links

After setup, focus a browser window, then run these from PowerShell or Command Prompt:

```powershell
# Basic routing
ProfileHop.exe "https://example.com"
ProfileHop.exe "https://www.google.com"
ProfileHop.exe "https://github.com"

# Useful for telling browsers apart in testing
ProfileHop.exe "https://example.com?via=profilehop-test-1"
ProfileHop.exe "https://example.com?via=profilehop-test-2"
```

Each link should open in the browser (and profile) that was focused when you ran the command.

### Test with multiple browsers

1. Start the background service: `ProfileHop.exe --background`
2. Focus **Chrome** and run: `ProfileHop.exe "https://example.com?browser=chrome"`
3. Focus **Firefox** and run: `ProfileHop.exe "https://example.com?browser=firefox"`
4. Right-click the tray icon — **Active** should match the browser you last focused.

### Test Firefox profiles

1. Launch two Firefox profiles, for example:
   - Default: `firefox.exe`
   - Work: `firefox.exe -p Work`
2. Focus the **Work** profile window.
3. Run: `ProfileHop.exe "https://example.com?profile=work"`
4. The link should open in the Work profile, not the default one.
5. Check the tray menu — it should show something like **Active: Firefox (Work)**.

### Test as default browser

1. Set ProfileHop as the default browser (see Setup).
2. Click any `https://` link in another app (email, chat, etc.).
3. The link should open in your most recently focused browser window.

### Debug log

If something does not route correctly, check:

```
%APPDATA%\ProfileHop\debug.log
```

## Configuration

Config file location:

```
%APPDATA%\ProfileHop\config.json
```

On first run, ProfileHop auto-detects installed browsers and writes a default config. You can edit this file to add or remove browsers. Right-click the tray icon and choose **Edit Configuration** to open it in Notepad.

Example:

```json
{
  "Browsers": [
    {
      "Name": "Chrome",
      "ProcessName": "chrome",
      "ExecutablePath": "C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe"
    },
    {
      "Name": "Firefox",
      "ProcessName": "firefox",
      "ExecutablePath": "C:\\Program Files\\Mozilla Firefox\\firefox.exe"
    }
  ],
  "DefaultBrowser": "chrome"
}
```

`DefaultBrowser` is used when no browser window has been focused yet.

## Requirements

- Windows 10 or later
- .NET 10 SDK (for building from source)

## License

MIT (or add your preferred license here)
