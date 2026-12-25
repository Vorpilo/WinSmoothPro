# Architecture Overview

**WinSmooth Pro** is a lightweight, native-feeling Windows 10 & 11 desktop utility built with **C# / .NET 10 WPF** (`net10.0-windows`). It is engineered to avoid UI freezes by running all disk scans, cleanup passes, process shutdowns, and Windows memory API calls asynchronously off the UI thread.

## Project Structure

```text
WinSmoothPro/
├── App.xaml / App.xaml.cs          # WPF application entry point & global exception guard
├── MainWindow.xaml / .xaml.cs      # Fluent Dark & Light Indigo-Purple UI, radial telemetry gauges, Standard/Advanced modes
├── RunLogWindow.xaml / .xaml.cs    # Themed Run Log & Developer Diagnostics viewer
├── ThemedDialog.xaml / .xaml.cs    # Themed confirmation, info, and warning pop-up dialogs
├── app.manifest                    # asInvoker execution level + Windows 10/11 + PerMonitorV2 DPI
├── WinSmoothPro.csproj             # .NET 10 WPF project configuration (Desktop & StoreEdition builds)
├── Themes/
│   ├── DarkTheme.xaml              # Default Indigo + Purple dark Fluent color palette
│   └── LightTheme.xaml             # Pearl-frost Indigo + Purple light Fluent color palette
├── Services/
│   ├── AppCacheLocator.cs          # Finds rebuildable app and developer tool caches by their known layout
│   ├── AppInfo.cs                  # App name and version, read from the build
│   ├── AppRestart.cs               # Restarts as Administrator (compiled out of the Store edition)
│   ├── AppRuntime.cs               # Packaged MSIX & StoreEdition build detection ([LibraryImport])
│   ├── AppWindows.cs               # Lists open windows and asks them to close ([LibraryImport])
│   ├── BoundedLogBuffer.cs         # 500-line capped in-memory log buffer for flat memory usage
│   ├── CleanupEngine.cs            # Safe disk scanner, browser cache detector, & native DNS/cleanup executor
│   ├── DiagnosticLog.cs            # Redacted structured developer diagnostics ([GeneratedRegex])
│   ├── IWindowService.cs           # What the view models need from the window, replaceable in tests
│   ├── NativeMemoryEngine.cs       # Working-set trimming + desktop kernel Standby Memory List purge
│   ├── ProcessManager.cs           # User-session app closer with strict OS process protection
│   ├── RingGeometryHelper.cs       # Frozen StreamGeometry arc builder for live RAM & Disk gauges
│   ├── SafeDelete.cs               # Deletes through a verified handle, so links cannot redirect a delete
│   ├── SystemTelemetry.cs          # RAM & dynamic system drive telemetry + Administrator check
│   ├── ThemeManager.cs             # Live Dark/Light ResourceDictionary switcher & local preference store
│   ├── UpdateManifest.cs           # Checks the signature and contents of update.json
│   ├── UpdatePreference.cs         # Stores whether to check for updates at startup
│   ├── UpdateService.cs            # Downloads, verifies and installs an update
│   ├── WindowService.cs            # Shows the themed dialogs for the view models
│   └── WindowHelper.cs             # Shared Windows 10/11 DWM title bar, border & corner helper ([LibraryImport])
├── ViewModels/                     # MVVM state and commands (CommunityToolkit.Mvvm), result texts and warnings
│   ├── MainViewModel.cs            # Runs the scan, cleanup and memory cleaner; owns the other view models
│   ├── UpdateViewModel.cs          # Update check, download and restart (Lite and Portable)
│   └── ...                         # Options, progress, preview, gauges, log, edition and layout
├── global.json                     # Pins the .NET 10 SDK and selects the test runner
├── tests/                          # xUnit v3 unit test suite (Microsoft.Testing.Platform)
├── docs/                           # Architecture & Code Signing guides
├── samples/                        # PowerShell verification & shortcut helper scripts
└── .github/workflows/              # Automated CI & Release (Build, Sign, Attest, Publish)
```

## Core Design Principles

1. **MVVM:** `MainWindow.xaml.cs` handles only the window itself (size, theme, timer, log window). Everything the window shows is bound to `MainViewModel`, which reaches dialogs only through `IWindowService`, so tests run without a window.
2. **Zero UI Thread Blocking:**
   - Scanning (`CleanupEngine.ScanAsync`), cleaning (`CleanupEngine.ExecuteCleanAsync`), and memory purging (`NativeMemoryEngine.CleanMemoryAsync`) run on background threads via `Task.Run` with `IProgress<(int pct, string msg)>` callbacks.
3. **Least-Privilege by Default (`asInvoker`) & Store Edition:**
   - `app.manifest` requests `asInvoker` instead of forcing `requireAdministrator`. In standalone desktop builds, users can run routine cleanup immediately and optionally elevate for kernel Standby List purging or protected Windows caches (`%SystemRoot%\Prefetch`, `SoftwareDistribution`).
   - Microsoft Store MSIX packages are built with `-p:StoreEdition=true`, which compiles out UAC self-elevation and kernel Standby List purging while keeping working-set trimming and file/browser cleanup under standard user privileges. Newer Windows versions allow the DNS flush only for Administrators, so the Store edition reports it as not done there.
4. **Strict Safety Guardrails:**
   - **OS Process Protection:** `ProcessManager.ProtectedProcesses` explicitly shields Session 0 processes and critical Windows components (`dwm`, `explorer`, `lsass`, `csrss`, `svchost`, `msmpeng`, `winlogon`, etc.).
   - **Closing Apps:** `ProcessManager.CloseUserAppsAsync` finishes before any cleaning starts. It sends `WM_CLOSE` to every app window, asks before stopping apps that keep a window open, and closes only the folder windows of `explorer.exe`.
   - **Cache-Only Browser Cleaning:** `CleanupEngine` targets only known cache subdirectories (`Cache`, `Code Cache`, `GPUCache`, shader and component caches, `Shared Dictionary`, `Service Worker\CacheStorage`, Firefox `cache2`, `startupCache` and `thumbnails`) — never cookies, saved passwords, bookmarks, or history databases.
   - **Known App Caches Only:** `AppCacheLocator` matches app caches by the Chromium profile layout and a fixed list of developer tools, never by the word "cache" alone. Folders such as `Package Cache`, `WebCache` and a Store app's `LocalCache` can hold needed files or logins and are not deleted.
   - **Graceful Locked-File Skipping:** Files currently locked by Windows or active services are skipped cleanly without crashing or interrupting the pass.
