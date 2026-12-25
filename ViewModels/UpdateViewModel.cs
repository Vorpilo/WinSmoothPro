using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinSmoothPro.Services;

namespace WinSmoothPro.ViewModels;

/// <summary>The update check and installation in the Lite and Portable editions.</summary>
public sealed partial class UpdateViewModel(IWindowService window, OperationViewModel operation, RunLogViewModel log) : ObservableObject
{
    private const string DialogTitle = "WinSmooth Pro — Updates";
    private UpdateInfo? _available;

    public bool IsSupported { get; } = UpdateService.IsSupported;

    private bool CanUpdate => operation.IsFree;

    [ObservableProperty]
    public partial string ButtonText { get; private set; } = "Updates";

    [ObservableProperty]
    public partial string ButtonDescription { get; private set; } = "Check for updates";

    public async Task CheckOnStartupAsync()
    {
        if (!IsSupported)
        {
            return;
        }

        UpdateService.RemoveLeftovers();
        bool? enabled = UpdatePreference.Load();
        if (enabled is null)
        {
            enabled = window.Confirm(DialogTitle,
                "Check GitHub for a new version each time WinSmooth Pro starts?\n\nNothing is installed without your approval.");
            UpdatePreference.Save(enabled.Value);
        }

        if (enabled == true)
        {
            try
            {
                await FindUpdateAsync();
            }
            catch (Exception ex)
            {
                log.Add($"Update check failed: {ex.Message}");
            }
        }
    }

    [RelayCommand(CanExecute = nameof(CanUpdate))]
    private async Task UpdateAsync()
    {
        try
        {
            if (_available is null && !await TryFindUpdateAsync())
            {
                return;
            }

            if (_available is null)
            {
                AskAboutStartupCheck($"You have the latest version ({AppInfo.VersionTag}).");
            }
            else
            {
                await InstallAsync(_available);
            }
        }
        catch (Exception ex)
        {
            log.Add($"Update failed: {ex.Message}");
            if (window.Confirm(DialogTitle, $"The update did not complete:\n{ex.Message}\n\nOpen the download page?"))
            {
                _ = Process.Start(new ProcessStartInfo(UpdateService.ReleasesPage.AbsoluteUri) { UseShellExecute = true });
            }
        }
    }

    private async Task FindUpdateAsync()
    {
        _available = await UpdateService.CheckAsync();
        if (_available is not null)
        {
            ButtonText = $"Update to v{_available.Version}";
            ButtonDescription = ButtonText;
            log.Add($"Update available: v{_available.Version}");
        }
    }

    private async Task<bool> TryFindUpdateAsync()
    {
        try
        {
            await FindUpdateAsync();
            return true;
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            log.Add("Update check: the latest release has no update information.");
            window.ShowInfo(DialogTitle, $"No update is available through the app yet.\n\nYou are using {AppInfo.VersionTag}.");
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            log.Add($"Update check failed: {ex.Message}");
            window.ShowWarning(DialogTitle, "Could not reach GitHub to check for updates.\n\nCheck your internet connection and try again.");
        }

        return false;
    }

    private void AskAboutStartupCheck(string intro) =>
        UpdatePreference.Save(window.Confirm(DialogTitle, $"{intro}\n\nCheck automatically each time the app starts?"));

    private async Task InstallAsync(UpdateInfo update)
    {
        // A cleanup can start while the app waits for GitHub, and a restart would stop it halfway.
        if (!operation.IsFree)
        {
            return;
        }

        if (!window.Confirm(DialogTitle, $"Download and install v{update.Version}?\n\nWinSmooth Pro will restart."))
        {
            AskAboutStartupCheck($"v{update.Version} was not installed.");
            return;
        }

        string exePath = Environment.ProcessPath ?? throw new FileNotFoundException("The app's own file was not found.");

        // Load everything needed for the restart before the EXE on disk is swapped.
        using Process current = Process.GetCurrentProcess();
        var restart = new ProcessStartInfo(exePath) { UseShellExecute = true };

        operation.Begin("Updating...", "Downloading and checking the update...", hasPercent: false, canCancel: false);
        try
        {
            await UpdateService.InstallAsync(update, exePath);
            _ = Process.Start(restart);
            window.CloseApp();
        }
        finally
        {
            operation.End();
        }
    }
}
