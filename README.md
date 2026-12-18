# WinSmooth Pro

[![Microsoft Store](https://img.shields.io/badge/Microsoft%20Store-Get%20it%20from%20Microsoft-0078D4?logo=microsoft&logoColor=white)](https://apps.microsoft.com/detail/9NSCMGBHTMNJ)
[![CI — Build & Verify](https://github.com/Vorpilo/WinSmoothPro/actions/workflows/ci.yml/badge.svg)](https://github.com/Vorpilo/WinSmoothPro/actions/workflows/ci.yml)
[![Build, Sign & Release](https://github.com/Vorpilo/WinSmoothPro/actions/workflows/release.yml/badge.svg)](https://github.com/Vorpilo/WinSmoothPro/actions/workflows/release.yml)
[![Release](https://img.shields.io/github/v/release/Vorpilo/WinSmoothPro?color=8B5CF6)](https://github.com/Vorpilo/WinSmoothPro/releases/latest)
[![License: MIT](https://img.shields.io/badge/License-MIT-6366F1.svg)](LICENSE)
[![Platform: Windows 10 & 11](https://img.shields.io/badge/Platform-Windows%2010%20%26%2011%20(x64)-0078D6.svg)](#requirements)
[![.NET 8 WPF](https://img.shields.io/badge/.NET-8.0%20WPF-512BD4.svg)](#architecture)

**WinSmooth Pro** (Purple + Indigo Edition) is a compact, zero-hang **Windows 10 & 11** performance and cleanup utility built with **C# / .NET 8 WPF**. It features Standard & Advanced modes, Safe Pre-Clean Background App Shutdown, an All-Browser Cache Cleaner, Dual Windows Cleanup, and a Native Standby Memory Cleaner.

---

## Key Features

- **Zero-Hang Async UI:** All disk scans, cleanups, process shutdowns, and RAM trims execute asynchronously off the UI thread with live progress reporting.
- **Live System Telemetry:** Real-time RAM load and `C:` drive free-space monitoring refreshed every 2 seconds.
- **Standard & Advanced Modes:**
  - **Standard Mode:** Everyday safe cleanup (`%TEMP%`, `C:\Windows\Temp`, browser caches, quick RAM trim & DNS flush).
  - **Advanced Mode:** Full system control including CrashDumps, WER, Prefetch, Windows Update / Delivery Optimization caches (when elevated), DirectX & NVIDIA shader caches, Recycle Bin, and Kernel Standby Memory List purge.
- **Safe Pre-Clean Background App Shutdown:** Gracefully closes non-essential user-session apps before cleaning while strictly protecting core Windows OS services (`dwm`, `explorer`, `lsass`, `svchost`, `msmpeng`, etc.).
- **All-Browser Cache Cleaner:** Auto-detects **Google Chrome, Microsoft Edge, Brave, Vivaldi, Opera, Opera GX, and Mozilla Firefox** profiles — cleans caches only while keeping logins, cookies, and bookmarks 100% untouched.
- **Native Standby Memory Cleaner:** Uses official Windows APIs (`EmptyWorkingSet` and `NtSetSystemInformation` `SystemMemoryListInformation`).
- **Least-Privilege (`asInvoker`) + 1-Click Elevation:** Runs cleanly as a standard user with a single-click UAC elevation button when Administrator features are needed.

---

## Download & Install

### Option 1: Microsoft Store (Recommended — Officially Signed by Microsoft)

Install the officially Microsoft-signed version with automatic updates and zero SmartScreen warnings:

- **Microsoft Store Web:** [Get WinSmooth Pro on Microsoft Store](https://apps.microsoft.com/detail/9NSCMGBHTMNJ)
- **Windows Terminal (`winget`):**
  ```powershell
  winget install 9NSCMGBHTMNJ
  ```

### Option 2: Direct Download from GitHub Releases

1. Go to the [Latest Release](https://github.com/Vorpilo/WinSmoothPro/releases/latest).
2. Choose your preferred build:
   - **`WinSmoothPro-v1.0.4-win-x64-lite.exe`** (~254 KB — ultra-compact, requires .NET 8 Desktop Runtime)
   - **`WinSmoothPro-v1.0.4-win-x64-portable.exe`** (~63 MB — self-contained, zero runtime required)
3. *(Recommended)* Verify the file integrity using `SHA256SUMS.txt` and the included sample script:
   ```powershell
   .\samples\verify-checksum.ps1 -ExePath ".\WinSmoothPro-v1.0.4-win-x64-lite.exe" -ChecksumFile ".\SHA256SUMS.txt"
   ```

---

## Requirements

- **OS:** Windows 10 (20H1 / 2004+) or Windows 11 (64-bit `x64`)
- **Runtime:** None required for release binaries (self-contained `.NET 8` single-file EXE)
- **Privileges:** Standard user for routine cleanup; optional 1-click Administrator elevation for Kernel Standby Memory List purge and protected Windows caches

---

## Automated Build, Code Signing & Release (GitHub Actions)

WinSmooth Pro is designed to be built, signed, attested, and released **100% in GitHub Actions** (`windows-latest`) — no local Visual Studio or .NET SDK installation required.

- **CI Workflow (`.github/workflows/ci.yml`):** Automatically restores, builds, and verifies a single-file Release publish on every push and pull request to `main`.
- **Release Workflow (`.github/workflows/release.yml`):** Triggered automatically when pushing a semantic version tag (`v*.*.*`):
  1. Publishes the self-contained single-file `WinSmoothPro-<tag>-win-x64.exe`.
  2. Automatically code-signs the binary if **Microsoft Artifact Signing (Trusted Signing)** or **PFX Certificate** secrets are configured.
  3. Generates `SHA256SUMS.txt` and **GitHub Build Provenance Attestation** (`actions/attest-build-provenance`).
  4. Publishes a GitHub Release with auto-generated release notes and attaches the EXE + checksums.

For complete instructions on **Microsoft Store free automatic signing**, **Microsoft Artifact Signing (OIDC)**, and **PFX code signing**, see [docs/CODE_SIGNING.md](docs/CODE_SIGNING.md).

---

## Documentation & Samples

- [Architecture & Safety Design](docs/ARCHITECTURE.md)
- [Code Signing & Microsoft Store Guide](docs/CODE_SIGNING.md)
- [Changelog](CHANGELOG.md)
- [Security Policy](SECURITY.md)
- [Contributing Guide](CONTRIBUTING.md)
- [Sample: Verify SHA-256 Checksum (`samples/verify-checksum.ps1`)](samples/verify-checksum.ps1)
- [Sample: Create Desktop Shortcut (`samples/create-desktop-shortcut.ps1`)](samples/create-desktop-shortcut.ps1)

---

## License

This project is licensed under the **MIT License** — see the [LICENSE](LICENSE) file for details.
