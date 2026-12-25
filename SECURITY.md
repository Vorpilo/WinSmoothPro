# Security Policy

## Supported Versions

Only the latest stable release of **WinSmooth Pro** (`.NET 10.0 LTS`) receives security updates and fixes:

| Version | Supported          |
| ------- | ------------------ |
| 1.3.x   | :white_check_mark: |
| < 1.3   | :x:                |

## Transparency & System Safety

Because **WinSmooth Pro** interacts with Windows processes, temporary folders, and native memory APIs, we enforce strict safety boundaries:

- **No Telemetry:** WinSmooth Pro runs locally and does not collect analytics or upload system information. The only network use is the optional update check in the Lite and Portable editions, which downloads signed updates from GitHub. See [PRIVACY.md](PRIVACY.md).
- **Standard User by Default (`asInvoker`) & Store Isolation:** The application manifest uses `asInvoker`. In standalone desktop builds, elevation (`runas`) is strictly opt-in via the in-app **Standard User (Elevate)** button. In the Microsoft Store MSIX build (`-p:StoreEdition=true`), in-app UAC self-elevation and kernel Standby List purging are compiled out completely.
- **Zero Child-Process Spawning for Cleanup:** DNS resolver cache flushing uses native `dnsapi.dll!DnsFlushResolverCache` instead of spawning `ipconfig.exe`.
- **Least-Privilege Native Interop:** `Services/NativeMemoryEngine.cs` uses `.NET 10` `[LibraryImport]` with minimal process permissions (`PROCESS_QUERY_LIMITED_INFORMATION | PROCESS_SET_QUOTA`), closes all native handles in `finally`, and reverts elevated privileges (`SeProfileSingleProcessPrivilege`, `SeIncreaseQuotaPrivilege`) immediately after desktop standby list purge finishes.
- **Protected OS Process List:** `Services/ProcessManager.cs` protects Session 0 and critical Windows processes (`csrss`, `dwm`, `explorer`, `lsass`, `msmpeng`, `svchost`, `winlogon`, etc.) as well as security, driver, VPN and accessibility software. After you confirm, open apps are asked to close, and apps left in the background are stopped. An app that keeps a window open is stopped only if you confirm a second time; otherwise the cleanup is cancelled.
- **Symlink & Reparse-Point Safety:** `Services/CleanupEngine.cs` skips reparse points/symlinks and caps directory traversal depth so cleanup cannot escape intended cache/temp folders.
- **Cache-Only Browser Cleaning:** Only targets browser cache folders and never touches saved passwords, cookies, sessions, or bookmarks.
- **Automated Security & Verifiable Builds:** GitHub Actions runs **CodeQL**, **Gitleaks** full-history secret scanning, **Dependency Review**, **Dependabot**, and third-party **GPL-3.0-only** license checks. Every official release includes `SHA256SUMS.txt` and **GitHub Build Provenance Attestation**.

## Reporting a Vulnerability

If you discover a security vulnerability (for example, unsafe file deletion, symlink/junction traversal, privilege escalation, or process-handling issues), **please do not open a public GitHub issue**.

Instead:
1. Report it privately using **GitHub Security Advisories**:
   https://github.com/Vorpilo/WinSmoothPro/security/advisories/new
2. Include clear reproduction steps, affected Windows version (10 or 11), app version, execution mode (Standard vs Administrator), and any suggested mitigation.

We aim to acknowledge reports within **48 hours** and release a fix as promptly as possible.

## What to Do If a Signing Key or Secret Leaks

Deleting a secret from a file does **not** remove it from Git history. If a code-signing certificate (`CERT_BASE64` / `CERT_PASSWORD`), Azure Trusted Signing credential, or GitHub token is ever exposed:

1. **Revoke and rotate immediately:** Revoke the leaked certificate with your Certificate Authority (or rotate the Azure OIDC / GitHub token) right away.
2. **Replace GitHub Secrets:** Update the repository's **Settings → Secrets and variables → Actions** with the new rotated credentials.
3. **If the update key leaks** (`UPDATE_SIGNING_KEY` / `UPDATE_SIGNING_KEY_PASSWORD`): Create a new key, replace both secrets and `Assets/update-public.pem`, and publish a new version. Installed versions trust only the old key, so ask users to download that version by hand once. An attacker would also need write access to this repository's releases to misuse the key.
4. **Audit releases & history:** Check recent GitHub Releases and workflow logs for unauthorized use, and run the **Gitleaks** history scan (`.github/workflows/history.yml`) to confirm no secrets remain in tracked files.
