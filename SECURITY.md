# Security Policy

## Supported Versions

Only the latest stable release of **WinSmooth Pro** receives security updates and fixes:

| Version | Supported          |
| ------- | ------------------ |
| 1.0.x   | :white_check_mark: |

## Transparency & System Safety

Because **WinSmooth Pro** interacts with Windows processes, temporary folders, and native memory APIs, we maintain strict transparency:

- **No Telemetry or Network Calls:** WinSmooth Pro runs 100% offline. It does not phone home, collect analytics, or upload system information.
- **Standard User by Default (`asInvoker`):** The application manifest uses `asInvoker`. Elevation (`runas`) is strictly opt-in via the in-app **Standard User (Elevate)** button.
- **Protected OS Process List:** `Services/ProcessManager.cs` explicitly protects Session 0 and critical Windows processes (`csrss`, `dwm`, `explorer`, `lsass`, `msmpeng`, `svchost`, `winlogon`, etc.) from being closed.
- **Cache-Only Browser Cleaning:** `Services/CleanupEngine.cs` only targets browser cache folders and never touches saved passwords, cookies, sessions, or bookmarks.
- **Verifiable Builds:** Every official release includes `SHA256SUMS.txt` and cryptographic **GitHub Build Provenance Attestation** generated directly by GitHub Actions.

## Reporting a Vulnerability

If you discover a security vulnerability (for example, unsafe file deletion, symlink/junction traversal, privilege escalation, or process-handling issues), **please do not open a public GitHub issue**.

Instead:
1. Report it privately using **GitHub Security Advisories**:
   https://github.com/Vorpilo/WinSmoothPro/security/advisories/new
2. Include clear reproduction steps, affected Windows version, execution mode (Standard vs Administrator), and any suggested mitigation.

We aim to acknowledge reports within **48 hours** and release a fix as promptly as possible.
