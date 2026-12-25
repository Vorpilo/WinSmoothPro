# Changelog

All notable changes to **WinSmooth Pro** are documented in this file.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added
- New "App & developer caches" option, on by default: cleans the rebuildable caches of Electron and WebView2 apps (such as Claude, Discord and Teams), NuGet, npm, pip, uv, pnpm and Go.
- Browser cleaning now also covers component, shader and shared-dictionary caches, Opera's second data folder, and Firefox startup and thumbnail caches.
- Shader cleaning now also covers AMD, Intel and more NVIDIA folders.
- The run log now names the apps that were closed or kept running.
- Detailed system cleanup now covers error reports and crash dumps for the whole PC: `ProgramData` WER reports, `Minidump`, `LiveKernelReports` and `MEMORY.DMP`. Administrator mode is needed to clean all of them.
- Temporary folder cleanup now covers `Windows\SystemTemp`.
- The DNS flush now shows how many entries the cache had before and after.

### Changed
- Download files now have short names without a version number: `WinSmooth-Lite.exe`, `WinSmooth-Portable.exe` and `WinSmooth-Store.msix`. v1.4.x releases also carry the old names, so v1.3.x can update itself.
- "Close all apps first" now closes every app before cleaning starts, including tray apps, terminals, editors, Store apps and File Explorer windows. Windows, security, driver, VPN and accessibility programs keep running.
- You are warned to save your work first, and asked again before an app that keeps a window open is stopped. Choosing No cancels the cleanup.
- Once all apps are closed, your Temp folder keeps only files from the last hour instead of 24 hours. The 24-hour limit still applies while an installer is running or waiting for a restart.
- Folders that Windows blocks are now reported, with a note when Administrator mode would help.
- The app now uses the MVVM Community Toolkit inside. It looks and works the same.

### Fixed
- The diagnostics no longer count a successful first DNS flush as a retry.
- The Portable edition no longer tries to delete the files it is running from.
- The DNS flush no longer says "Succeeded" when Windows ignored it. Newer Windows versions allow it only for Administrators, and the app now says so.
- The DNS option no longer mentions a network refresh that never happened.
- The "apps still open" question now highlights No, and Enter chooses it, so unsaved work is not lost by accident.
- "Elevate" no longer interrupts a running scan or cleanup.
- Automatic update checks can now also be turned off while an update is waiting.
- An interrupted update download is removed at the next start.
- The run log shows only the name of a Store app, not its window title, which can contain private details.
- The header fits again at the smallest window size, and the results below "Cleanup preview" can be reached by scrolling.
- The window now fits on small or strongly scaled screens, such as Full HD at 150%.
- Apps are now closed as expected when the Windows account has a name such as "HP" or "Dell".
- A second open copy of WinSmooth Pro is no longer closed during a cleanup.
- An update no longer starts while a cleanup is running.
- The result now says when a step was not completed, and no longer lists the Recycle Bin as skipped when emptying it failed.
- The memory cleaner reports the Standby List as purged only when Windows really purged it.
- The run log hides the Windows account name in every message.
- Options that need Administrator rights now look switched off for a standard user.
- An unexpected error during a scan or cleanup is now also written to the run log.
- Buttons that cannot be used during a cleanup, such as Elevate and Updates, are now switched off instead of doing nothing.
- The layout now adapts to the window: plain numbers replace the gauges on low screens so the results stay readable, header buttons show only icons in a narrow window, and the content stays centered on wide monitors.
- GitHub now builds releases with the .NET 10 SDK. It had switched to the .NET 11 SDK by itself.

## [1.3.1] - 2026-12-24

### Changed
- The Profiles button now has an icon, matching the other header buttons.

## [1.3.0] - 2026-12-24

### Added
- Optional update check for the Lite and Portable editions, with signed downloads that install only after you approve.

## [1.2.2] - 2026-12-23

### Security
- Cleanup now deletes through a verified file handle, so a folder swapped for a link during cleaning cannot cause deletion outside the cleanup folder.

## [1.2.1] - 2026-12-23

### Changed
- Selection, progress and telemetry now use view models and data binding, and the version shown in the app comes from the build.
- Memory trimming is now off by default, and Standard mode has separate DNS and memory options.
- "Select all" no longer ticks Prefetch and Windows Update caches, and cleaning them is blocked while Windows installs updates.
- Prefetch and Windows Update caches moved to a separate Advanced option that is off by default and asks for confirmation.
- Temporary folder cleanup now keeps files and folders created or changed in the last 24 hours.

## [1.2.0] - 2026-12-22

### Highlights
- **Fluent Dark & Light Indigo-Purple UI:** Dynamic `Themes/DarkTheme.xaml` and `Themes/LightTheme.xaml` palettes with a 1-click Light/Dark header toggle, seamless Windows 11 DWM title bar and border tinting across all windows, and local theme persistence (`%LOCALAPPDATA%\WinSmoothPro\theme.txt`).
- **Dual Circular Telemetry Gauges & SettingsCard Controls:** Live RAM and system disk radial arc gauges (`RingGeometryHelper`), Fluent vector icons, ToggleSwitch cleanup cards, and matching `ThemedDialog` and `RunLogWindow` styling.
- **Microsoft Store Edition Isolation (`-p:StoreEdition=true`):** Compile-time and runtime packaged MSIX detection (`AppRuntime`) that compiles out UAC self-elevation (`runas`) and kernel Standby List purging (`NtSetSystemInformation`) in Store MSIX packages while keeping standard-user cleanup and working-set trimming fully functional.
- **Native Windows Cleanup & Safety:** Direct `dnsapi.dll!DnsFlushResolverCache` DNS flushing (no `ipconfig.exe` subprocesses), safe reparse-point-aware temp/browser/shader cleanup, graceful user-app shutdown with core Windows OS protection, and full `CancellationToken` support (`Esc` to cancel).
- **Performance, Accessibility & Quality:** Automatic telemetry pause when minimized (`0%` idle CPU), cached gauge geometry updates, single reusable `RunLogWindow` with persistent `Clear`, `AutomationProperties.Name` screen-reader support, deterministic release builds with path mapping, automated `build.ps1` version-sync and license verification, and 21 xUnit v3 tests.
