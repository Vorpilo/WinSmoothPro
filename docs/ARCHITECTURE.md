# Architecture Overview

**WinSmooth Pro** is a lightweight, native-feeling Windows 10 & 11 desktop utility built with **C# / .NET 8 WPF** (`net8.0-windows`). It is engineered to avoid UI freezes by running all disk scans, cleanup passes, process shutdowns, and Windows memory API calls asynchronously off the UI thread.

## Project Structure

```text
WinSmoothPro/
├── App.xaml / App.xaml.cs          # WPF application entry point & global exception guard
├── MainWindow.xaml / .xaml.cs      # Purple + Indigo UI, live telemetry timer, Standard/Advanced modes
├── app.manifest                    # asInvoker execution level + Windows 10/11 + PerMonitorV2 DPI
├── WinSmoothPro.csproj             # .NET 8 WPF single-file self-contained project configuration
├── Services/
│   ├── CleanupEngine.cs            # Safe disk scanner, browser cache detector, & cleanup executor
│   ├── NativeMemoryEngine.cs       # Working-set trimming + kernel Standby Memory List purge
│   ├── ProcessManager.cs           # User-session app closer with strict OS process protection
│   └── SystemTelemetry.cs          # RAM & C: drive telemetry + Administrator privilege check
├── docs/                           # Architecture & Code Signing guides
├── samples/                        # PowerShell verification & shortcut helper scripts
└── .github/workflows/              # Automated CI & Release (Build, Sign, Attest, Publish)
```

## Core Design Principles

1. **Zero UI Thread Blocking:**
   - Scanning (`CleanupEngine.ScanAsync`), cleaning (`CleanupEngine.ExecuteCleanAsync`), and memory purging (`NativeMemoryEngine.CleanMemoryAsync`) run on background threads via `Task.Run` with `IProgress<(int pct, string msg)>` callbacks.
2. **Least-Privilege by Default (`asInvoker`):**
   - `app.manifest` requests `asInvoker` instead of forcing `requireAdministrator`. Standard users can run routine cleanup immediately, and click **Standard User (Elevate)** whenever they want kernel-level Standby Memory purging or elevated system cache cleanup (`C:\Windows\Prefetch`, `SoftwareDistribution`).
3. **Strict Safety Guardrails:**
   - **OS Process Protection:** `ProcessManager.ProtectedProcesses` explicitly shields Session 0 processes and critical Windows components (`dwm`, `explorer`, `lsass`, `csrss`, `svchost`, `msmpeng`, `winlogon`, etc.).
   - **Cache-Only Browser Cleaning:** `CleanupEngine` targets only known cache subdirectories (`Cache_Data`, `Code Cache`, `GPUCache`, `ShaderCache`, `Service Worker\CacheStorage`, Firefox `cache2`) — never cookies, saved passwords, bookmarks, or history databases.
   - **Graceful Locked-File Skipping:** Files currently locked by Windows or active services are skipped cleanly without crashing or interrupting the pass.
