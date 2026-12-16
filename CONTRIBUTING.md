# Contributing to WinSmooth Pro

Thank you for your interest in contributing to **WinSmooth Pro**! Every bug report, safety improvement, documentation update, and pull request is welcome.

## Code of Conduct

Please read and follow our [Code of Conduct](CODE_OF_CONDUCT.md) in all interactions within this repository.

## Development Workflow

You can develop and test changes either locally (with the **.NET 8 SDK** on Windows) or rely on **GitHub Actions CI** (`.github/workflows/ci.yml`) to build and verify your pull request on `windows-latest`.

1. **Fork & Clone** the repository:
   ```powershell
   git clone https://github.com/Vorpilo/WinSmoothPro.git
   cd WinSmoothPro
   ```
2. **Create a feature branch** from `main`:
   ```powershell
   git checkout -b feat/your-feature-name
   ```
3. **Make your changes** following the coding style rules in [`.editorconfig`](.editorconfig).
4. **Verify build** (locally if `.NET 8 SDK` is installed, or via GitHub Actions on your PR):
   ```powershell
   dotnet build WinSmoothPro.csproj -c Release
   ```
5. **Open a Pull Request** against `main` using the provided PR template.

## Coding Style & Standards

- Follow all formatting and naming conventions defined in [`.editorconfig`](.editorconfig):
  - 4-space indentation for `.cs` files; 2-space indentation for `.xaml`, `.csproj`, `.yml`, and `.json`.
  - Allman brace style (`csharp_new_line_before_open_brace = all`).
  - `_camelCase` for private fields; `PascalCase` for public types and members.
  - Keep `<Nullable>enable</Nullable>` warning-free.
- **Safety First:**
  - Never weaken `ProcessManager.ProtectedProcesses`.
  - Never add browser cookies, login stores, or user documents to `CleanupEngine`.
  - Keep all disk/memory/process work off the WPF UI thread (`Task.Run` + `IProgress<T>`).
- **Never commit** code-signing certificates (`*.pfx`), private keys, or secrets.

## Reporting Bugs & Requesting Features

Please use the structured forms under [GitHub Issues](https://github.com/Vorpilo/WinSmoothPro/issues/new/choose).
