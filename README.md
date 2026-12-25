# WinSmooth Pro

<p>
  <a href="https://apps.microsoft.com/detail/9NSCMGBHTMNJ"><img src="Assets/badges/microsoft-store.svg" alt="Microsoft Store" height="22"></a>&nbsp;
  <a href="https://github.com/Vorpilo/WinSmoothPro/actions/workflows/ci.yml"><img src="https://img.shields.io/github/actions/workflow/status/Vorpilo/WinSmoothPro/ci.yml?style=flat&logo=githubactions&logoColor=34D399&label=CI&labelColor=181B32&color=10B981" alt="CI Build" height="22"></a>&nbsp;
  <a href="https://github.com/Vorpilo/WinSmoothPro/releases/latest"><img src="https://img.shields.io/github/v/release/Vorpilo/WinSmoothPro?style=flat&logo=github&logoColor=C4B5FD&label=Release&labelColor=181B32&color=7C3AED" alt="Release" height="22"></a>&nbsp;
  <a href="LICENSE"><img src="Assets/badges/license-gplv3.svg" alt="License: GPL v3" height="22"></a>&nbsp;
  <a href="#requirements"><img src="Assets/badges/dotnet-wpf.svg" alt=".NET 10 WPF x64" height="22"></a>
</p>

**WinSmooth Pro** is a lightweight, native **Windows 10 & 11** cleanup and memory utility built with **C# / .NET 10 WPF**. It runs locally with zero telemetry (the only network use is an optional update check in the Lite and Portable editions), offering Fluent Dark & Light themes, live RAM and system disk gauges, multi-browser cache cleanup, native DNS flushing, and safe memory trimming.

## Features

- **Fluent Dark & Light Themes:** Indigo-Purple Windows 11 design with matching native title bars, dual circular RAM/disk telemetry gauges, and a 1-click Light/Dark switch.
- **Responsive Async Engine:** Scans, cleanups, graceful app closures, and memory trims run off the UI thread with `Esc` cancel support and automatic telemetry pause (`0%` CPU) when minimized.
- **Standard & Advanced Modes:**
  - **Standard:** `%TEMP%` (items older than 24 hours, or 1 hour once all apps are closed), `%SystemRoot%\Temp` and `SystemTemp` (items older than 24 hours), browser caches, app and developer caches (Electron and WebView2 apps, NuGet, npm, pip, uv, pnpm, Go), optional working-set trim (off by default), and native DNS cache flush (Administrator mode on newer Windows versions).
  - **Advanced:** Adds crash dumps and Windows Error Reporting (WER) files for your account and the whole PC, DirectX, NVIDIA, AMD and Intel shader caches, Recycle Bin, and (when elevated in desktop EXEs) kernel Standby List purging, plus Prefetch and Windows Update caches as a separate option that is off by default.
- **Safe App & Browser Handling:** After a "save your work" warning, asks every open app to close and stops the ones left in the background, while shielding Windows, security, driver and accessibility programs; clears browser caches only (**Chrome, Edge, Brave, Vivaldi, Opera, Opera GX, Firefox**) without touching passwords, cookies, or bookmarks.
- **Native Windows APIs & Store Isolation:** Uses `EmptyWorkingSet` and `dnsapi.dll!DnsFlushResolverCache` directly (no hidden `ipconfig.exe` child processes). Microsoft Store MSIX builds (`-p:StoreEdition=true`) compile out UAC self-elevation and kernel standby purging completely.

## Download & Install

### Microsoft Store (Recommended)

- **Store Page:** [Get WinSmooth Pro on Microsoft Store](https://apps.microsoft.com/detail/9NSCMGBHTMNJ)
- **Winget:**
  ```powershell
  winget install 9NSCMGBHTMNJ
  ```

### GitHub Releases

1. Download from the [Latest Release](https://github.com/Vorpilo/WinSmoothPro/releases/latest):
   - `WinSmooth-Portable.exe` — self-contained `.NET 10` EXE (no runtime required)
   - `WinSmooth-Lite.exe` — compact EXE (requires `.NET 10` Desktop Runtime)
   - `WinSmooth-Store.msix` — package for the Microsoft Store
2. *(Optional)* Verify SHA-256 against `SHA256SUMS.txt`:
   ```powershell
   .\samples\verify-checksum.ps1 -ExePath ".\WinSmooth-Portable.exe" -ChecksumFile ".\SHA256SUMS.txt"
   ```

## Requirements

- **OS:** Windows 10 (2004 / build 19041+) or Windows 11 (64-bit `x64`)
- **Runtime:** Built into the Store MSIX and Portable EXE; `.NET 10` Desktop Runtime needed only for the Lite EXE
- **Privileges:** Standard user by default (`asInvoker`); optional elevation in standalone desktop EXEs only

## Build Locally

Requirements: [Git](https://git-scm.com/) and [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (plus Windows SDK only if packing `.msix`). Visual Studio IDE is not required.

```powershell
git clone https://github.com/Vorpilo/WinSmoothPro.git
cd WinSmoothPro
.\build.ps1           # version sync, license/vulnerability check, format check, Store & Desktop builds, tests
.\build.ps1 -Release  # build Lite EXE, Portable EXE, Store MSIX, and SHA256SUMS.txt
```

## Build Toolchain

- **SDK & Runtime:** `.NET 10.0 LTS` (`net10.0-windows`, pinned in `global.json`, so every PC and GitHub build with the same SDK version line)
- **UI Framework:** Windows Presentation Foundation (WPF) with the MVVM Community Toolkit
- **Tests:** `xUnit v3` on `Microsoft.Testing.Platform` (`global.json`)
- **CI / Security:** GitHub Actions (`windows-latest`), CodeQL, Gitleaks, Dependabot

## Documentation

- [Architecture & Safety](docs/ARCHITECTURE.md)
- [Code Signing & Store Packaging](docs/CODE_SIGNING.md)
- [Privacy Policy](PRIVACY.md)
- [Security Policy](SECURITY.md)
- [Changelog](CHANGELOG.md)
- [Third-Party Licenses](THIRD-PARTY-LICENSES.md)

## License

Copyright (C) 2026 Vorpilo

[![GNU GPLv3 logo](Assets/gplv3-127x51.png)](LICENSE)

This program is free software: you can redistribute it and/or modify it under the terms of the GNU General Public License as published by the Free Software Foundation, version 3 only. See [LICENSE](LICENSE) for details.

This program comes with ABSOLUTELY NO WARRANTY. It is free software under the GNU GPL v3.
