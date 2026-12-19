# Launch-Readiness Audit & Hardening Summary

This document explains, in plain everyday language, the improvements made to **WinSmooth Pro** before launch to keep the app responsive, reliable, and safe on Windows 10 and Windows 11.

---

## 1. Preventing the App Window from Freezing While Closing Background Apps
- **What the problem was:** When closing background apps, the program scanned and closed them on the same lane that draws the app window. It also did not formally release a small system reference to itself afterward.
- **Why this could be harmful:** On a busy PC, the WinSmooth Pro window could temporarily freeze or show "(Not Responding)" while waiting for other apps to close, and leaving system references open wastes small amounts of memory.
- **What changed & where:** Moved the entire app-closing routine onto a background worker thread and ensured the app's own process reference is always released right away in `Services/ProcessManager.cs`.
- **How it was confirmed:** Verified through GitHub's automated Release build (with .NET code analyzers enabled) and CodeQL security analysis.

## 2. Using Minimum Required Windows Permissions When Cleaning Memory
- **What the problem was:** When trimming memory from other apps, WinSmooth Pro requested broader access to those apps than needed. When clearing Windows standby memory as an administrator, it turned on two special Windows privileges and left them turned on for the rest of the session. It also did not formally release its own process reference.
- **Why this could be harmful:** Security best practice ("least privilege") is to ask Windows for only the exact permission needed and to turn off elevated privileges as soon as the task finishes, reducing risk if anything unexpected happens later.
- **What changed & where:** Narrowed process access to limited query + memory-quota permissions, guaranteed the app's own process handle is released, and added a cleanup block that automatically turns the special Windows privileges back off as soon as standby memory cleanup finishes in `Services/NativeMemoryEngine.cs`.
- **How it was confirmed:** Verified through GitHub's automated Release build and CodeQL security analysis.

## 3. Detecting the Windows Drive Automatically Instead of Assuming `C:`
- **What the problem was:** The disk-space monitor was hardcoded to always look at drive `C:`.
- **Why this could be harmful:** On PCs where Windows is installed on another drive letter (such as `D:` or `E:`), the disk usage readout would show the wrong drive or fail to read disk space.
- **What changed & where:** Updated the telemetry reader to automatically ask Windows which drive it is installed on (falling back to `C:\` only if needed) in `Services/SystemTelemetry.cs`.
- **How it was confirmed:** Verified through GitHub's automated Release build and CodeQL security analysis.

## 4. Tightening File Verification in the Download Checksum Script
- **What the problem was:** The helper script that verifies downloaded `.exe` files searched `SHA256SUMS.txt` using a loose filename search instead of checking the full line format.
- **Why this could be harmful:** A loose search could accidentally match a similarly named file or a malformed line instead of a genuine 64-character SHA-256 fingerprint for that exact file.
- **What changed & where:** Anchored the matching rule so the line must start with a valid 64-character SHA-256 hash followed by whitespace and end with the exact executable filename in `samples/verify-checksum.ps1`.
- **How it was confirmed:** Reviewed the anchored pattern against the `SHA256SUMS.txt` format produced by the release pipeline and verified via GitHub Actions checks.

## 5. Hardening the Automated Release & Code-Signing Pipeline
- **What the problem was:** The release workflow inserted manual version inputs directly into a script, did not check if the version tag had a valid format, did not check whether `signtool.exe` succeeded when signing with a certificate file, could leave the temporary `cert.pfx` file behind if signing failed, and had an outdated ".NET 8" label in a step name.
- **Why this could be harmful:** Directly inserting user inputs into scripts is a well-known automation security risk; silent signing failures could publish an unsigned installer; and leaving a temporary signing certificate on disk after an error is unsafe.
- **What changed & where:** Passed the version input safely through an environment variable, added strict `vX.Y.Z` tag validation, checked the exit code of `signtool.exe`, wrapped `cert.pfx` deletion in a guaranteed cleanup block, and updated the step label to `.NET 10` in `.github/workflows/release.yml`.
- **How it was confirmed:** Validated workflow YAML structure and verified all automated GitHub checks on the pull request.

## 6. Keeping Debug Information Available During Development Only
- **What the problem was:** The project file turned off debugging symbols for every build, including local Debug builds.
- **Why this could be harmful:** Developers debugging issues need debug symbols to see exact line numbers, while end-user Release builds should stay small and clean.
- **What changed & where:** Scoped `<DebugType>none</DebugType>` and `<DebugSymbols>false</DebugSymbols>` to `Release` builds only in `WinSmoothPro.csproj`.
- **How it was confirmed:** Verified that GitHub CI still compiles and publishes the compact Release single-file executable cleanly.

## 7. Automated Security & Dependency Safeguards
- **What the problem was:** The CI workflow built and verified the app, but did not run an automated check to catch accidentally committed private keys or access tokens.
- **Why this could be harmful:** Accidentally committing a secret to a public repository can expose accounts or signing credentials immediately.
- **What changed & where:** Added a lightweight secret-scan step to `.github/workflows/ci.yml` that checks tracked text files for private keys and common API token formats before building. Also verified that `codeql.yml`, `dependabot.yml`, `dependabot-automerge.yml`, and `dependency-review.yml` are all clean and on current action versions.
- **How it was confirmed:** Confirmed the secret scan, .NET 10 build, CodeQL security analysis, and Dependency Review checks all ran and passed on GitHub Actions.

## Build checks on every push

The build previously missed pushes to branches other than main. Its tools could change without a review. In `.github/workflows/ci.yml`, the build now runs on every push and uses exact release commits for checkout, .NET setup and artifact upload. This helps catch broken builds before a pull request opens.

I checked the three commit IDs against the official release tags. Both Windows builds passed on 623f6d9, including the executable check.

## Avoid counting the same folder twice

When Windows and the user share a temporary folder, the scan could report more space than cleanup could free. Repeated browser profiles had the same problem. `Services/CleanupEngine.cs` now visits each matching folder once during scans and cleanup.

`tests/CleanupTests.cs` checks repeated paths, disabled profiles, scan totals and a sample cache file. The test uses a temporary folder. The separate test project runs in `.github/workflows/ci.yml`, and `WinSmoothPro.csproj` excludes test source from the app. Results are pending on GitHub.

## Not fixed

A full review of the other workflows and direct tests of process shutdown are pending.

## Remaining risks

A successful build alone cannot confirm that cleanup works safely on a real Windows machine. Security alert reports have not been verified.

## Audit checkpoint on the maintenance branch

The Windows build and cleanup tests passed in run 50473678696. CodeQL passed in 50473677439. Dependency review passed in 50473677452. Added the tests folder to NuGet updates so its packages are checked too.

Short scans of current files can miss older credentials. The full history scan in `.github/workflows/history.yml` passed on 6a33ab3. It checks the scanner checksum and suppresses matching values. The three available alert lists reported zero open alerts.

Floating action tags could change builds unexpectedly. Pinned actions by commit in `.github/workflows/codeql.yml`, `.github/workflows/dependabot-automerge.yml`, `.github/workflows/dependency-review.yml`, `.github/workflows/release.yml`. The weekly workflow in `.github/workflows/tool-updates.yml` checks Gitleaks and the .NET LTS channel against official releases and proposes updates to `.github/tools/`. The comparison runs on this PR. Publishing an update PR requires repository support and is restricted to the default branch outside pull requests.

## Dependabot merge checks

An update could request merging before the builds finished. `.github/workflows/dependabot-automerge.yml` checks the PR author and update type, waits for the required workflows on the exact commit, and leaves larger updates open. It never runs code from the proposed change. A push test checks the decision with successful, missing, unfinished, skipped and failed results. The actual merge path needs a real eligible bot PR and remains unverified. No repository settings were changed.

### Not fixed

Review outstanding language-specific checks, runtime coverage, branch rules for automatic updates, accessibility and release evidence before merging.

### Remaining risks

Test process shutdown, high DPI, keyboard use, sustained CPU and memory use on Windows 10 and 11. Signing and publication were not exercised. A clean scan cannot rule out past disclosure. The weekly proposal step and release-only steps have not been run.
