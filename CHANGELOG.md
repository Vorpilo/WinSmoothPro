# Changelog

All notable changes to **WinSmooth Pro** will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.1.0] - 2026-12-18

### Changed
- **Upgraded to .NET 10.0 LTS (`net10.0-windows`)** for long-term Microsoft security support through November 2028, faster startup, and latest Windows 11 WPF improvements.
- **Hardened Repository Security & Automation:** Enabled Dependabot Alerts, Automated Security Updates, Secret Scanning + Push Protection, CodeQL C# SAST (`security-extended`), Dependency Review, Roslyn `.NET` Analyzers, and Patch-Only Dependabot with conditional Auto-Merge.
- **Zero-Warning Build:** Resolved Roslyn analyzer suggestions (`CA1859`, `CA1806`) and updated CodeQL Action to `v4`.

## [1.0.4] - 2026-12-17

### Fixed
- Fixed MSIX packaging workflow regex that inadvertently overwrote `TargetDeviceFamily MinVersion="10.0.19041.0"` alongside `Identity Version`, ensuring clean Microsoft Store Partner Center package validation.

## [1.0.3] - 2026-12-17

### Changed
- **Ultra-Compact Lite EXE (`WinSmoothPro-v1.0.3-win-x64-lite.exe`):** Added framework-dependent single-file build (~0.3 MB) for users with .NET 8 Desktop Runtime installed.
- **Size-Optimized Portable EXE & Microsoft Store MSIX:** Stripped debug symbols (`DebugType=none`), unused satellite cultures (`en`-only), and ICU globalization data (`InvariantGlobalization=true`), and switched MSIX to direct loose-file packaging for faster launch and smaller package size.

## [1.0.2] - 2026-12-17

### Added
- **Purple + Indigo Shield App Icon & Microsoft Store Assets** (`Assets/WinSmoothPro.ico`, `StoreIcon300x300.png`, tiles, and splash screen).
- **Microsoft Store MSIX Packaging** (`msix/Package.appxmanifest` for `Vorpilo.WinSmoothPro`) built automatically in GitHub Actions via Windows SDK `makeappx.exe` (`WinSmoothPro-v1.0.2-win-x64.msix`) — ready for free Microsoft Store automatic code signing.

## [1.0.1] - 2026-12-17

### Fixed
- Fixed startup `TargetInvocationException` (`NullReferenceException`) caused by `CheckBox.Checked` (`OptionChanged`) firing during `InitializeComponent()` before sibling controls were constructed.
- Unwrapped inner exceptions in `App.DispatcherUnhandledException` for clearer error reporting.

## [1.0.0] - 2026-12-17

### Added
- **Purple + Indigo WPF UI** built on .NET 8 (`net8.0-windows`) with Windows 10/11 Immersive Dark Title Bar (`DWMWA_USE_IMMERSIVE_DARK_MODE`) and Per-Monitor V2 DPI awareness.
- **Standard & Advanced Cleanup Modes** with live RAM and C: drive telemetry refreshed every 2 seconds.
- **Safe Pre-Clean Background App Shutdown** (`ProcessManager`) that gracefully closes non-essential user-session apps while strictly protecting core Windows OS services.
- **All-Browser Cache Cleaner** (`CleanupEngine`) auto-detecting Chrome, Edge, Brave, Vivaldi, Opera, Opera GX, and Firefox profiles — cleaning caches only while keeping logins, cookies, and bookmarks untouched.
- **Dual Windows Cleanup** supporting user/system Temp, CrashDumps, WER, Prefetch, SoftwareDistribution/DeliveryOptimization caches (when elevated), DirectX/NVIDIA shader caches, DNS flush, and Recycle Bin emptying.
- **Native Standby Memory Cleaner** (`NativeMemoryEngine`) using standard Windows APIs (`EmptyWorkingSet` and `NtSetSystemInformation` `SystemMemoryListInformation`).
- **Standard User (`asInvoker`) Manifest + 1-Click UAC Elevation** for clean SmartScreen behavior and optional Administrator-level kernel standby purge.
- **Automated GitHub Actions CI & Release Pipeline** building self-contained `win-x64` single-file EXE, SHA-256 checksums, Build Provenance Attestation, and optional Microsoft Artifact Signing / PFX Code Signing.
