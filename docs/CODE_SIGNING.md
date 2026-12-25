# Code Signing Guide for WinSmooth Pro

Every release has **GitHub Build Provenance Attestation** and **SHA-256 checksums** (`SHA256SUMS.txt`), which need no setup. Releases also need the update key described below. To eliminate Windows SmartScreen "Unknown Publisher" warnings for end users, choose one of the three signing options below — all automated via GitHub Actions with **no local build required**.

---

## Update Key (Required for Every Release)

The Lite and Portable editions install an update only if `update.json` is signed with the project's own key. This key is free and is not a Windows certificate, so it does not affect SmartScreen.

- **Repository Secrets:** `UPDATE_SIGNING_KEY` (the whole password-protected private key file) and `UPDATE_SIGNING_KEY_PASSWORD`.
- **Public key:** `Assets/update-public.pem`, which is built into the app. `release.yml` stops if the two do not match.
- **Backup:** Keep the private key and its password somewhere safe outside the repository. Without them, installed versions cannot accept new updates.

---

## Option 1: Microsoft Store Distribution (Free Automatic Microsoft Signing)

If you distribute WinSmooth Pro as an **MSIX** package through the **Microsoft Store**, Microsoft **automatically signs your package for free** with Microsoft's trusted Store certificate during certification — no paid code-signing certificate required.

### How it works
1. Register a developer account in [Microsoft Partner Center](https://partner.microsoft.com/dashboard).
2. Create an app reservation for **WinSmooth Pro** and note your Store App ID.
3. Package the published WPF output as an `.msix` via Windows SDK `makeappx.exe` (`.\build.ps1 -Release` or GitHub Actions `release.yml`). Upload the unsigned `.msix` directly to Partner Center — Microsoft signs it automatically with Microsoft's official Store certificate during certification.
4. Repeat the upload in Partner Center for every new version. The release workflow does not submit to the Store.

> **Note:** As a packaged Win32 `.NET 10` WPF desktop app, the MSIX manifest declares `runFullTrust`. The Store package is built with `-p:StoreEdition=true`, which compiles out UAC self-elevation (`runas`) and kernel Standby List purging (`NtSetSystemInformation`) so it runs strictly with standard user privileges.

---

## Option 2: Microsoft Artifact Signing (Trusted Signing) in GitHub Actions (Recommended for Direct `.exe`)

WinSmooth Pro's `.github/workflows/release.yml` already includes built-in support for **Microsoft Artifact Signing** (formerly *Azure Trusted Signing*) via `azure/artifact-signing-action@v2` using keyless **Azure OIDC**.

### Setup Steps
1. In the Azure Portal, create an **Artifact Signing Account** and complete Identity Validation.
2. Create a **Public Trust Certificate Profile** under that account.
3. Create a Microsoft Entra App Registration with a **Federated Credential** for your GitHub repository and assign it the **Trusted Signing Certificate Profile Signer** role.
4. In your GitHub repository, go to **Settings → Secrets and variables → Actions**:
   - Add **Repository Secrets**:
     - `AZURE_CLIENT_ID`
     - `AZURE_TENANT_ID`
     - `AZURE_SUBSCRIPTION_ID`
   - Add **Repository Variables**:
     - `SIGNING_ENDPOINT` (e.g., `https://eus.codesigning.azure.net/`)
     - `SIGNING_ACCOUNT_NAME`
     - `SIGNING_CERT_PROFILE`
5. Push a version tag (for example `v1.4.0`). GitHub Actions automatically builds, signs with Microsoft Artifact Signing, timestamps via `http://timestamp.acs.microsoft.com`, generates `SHA256SUMS.txt`, and publishes the GitHub Release.

---

## Option 3: Traditional OV / EV Code Signing Certificate (`.pfx`)

If you already own a `.pfx` code-signing certificate:

1. Convert your `.pfx` file to Base64:
   ```powershell
   [Convert]::ToBase64String([IO.File]::ReadAllBytes("your-cert.pfx")) | Set-Clipboard
   ```
2. In your GitHub repository, go to **Settings → Secrets and variables → Actions → New repository secret** and add:
   - `CERT_BASE64`: The Base64 string of your `.pfx` file.
   - `CERT_PASSWORD`: Your certificate password.
3. Push a tag (for example `v1.4.0`). `release.yml` automatically detects the secrets, signs the `.exe` and `.msix` files with `signtool.exe` (SHA-256 + DigiCert RFC 3161 timestamp), and deletes the temporary certificate immediately after signing.
