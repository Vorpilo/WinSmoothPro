using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using WinSmoothPro.Services;

namespace WinSmoothPro;

public partial class MainWindow
{
    private const string UpdateTitle = "WinSmooth Pro — Updates";
    private UpdateInfo? _availableUpdate;

    private void InitializeUpdates()
    {
        if (!UpdateService.IsSupported)
        {
            return;
        }

        UpdateService.RemoveLeftovers();
        BtnUpdates.Visibility = Visibility.Visible;
        ContentRendered += async (_, _) => await CheckOnStartupAsync();
    }

    private async Task CheckOnStartupAsync()
    {
        bool? enabled = UpdatePreference.Load();
        if (enabled is null)
        {
            enabled = ThemedDialog.Confirm(this, UpdateTitle,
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
                AppendLog($"Update check failed: {ex.Message}");
            }
        }
    }

    private async Task FindUpdateAsync()
    {
        _availableUpdate = await UpdateService.CheckAsync();
        if (_availableUpdate is not null)
        {
            string label = $"Update to v{_availableUpdate.Version}";
            TxtUpdatesLabel.Text = label;
            AutomationProperties.SetName(BtnUpdates, label);
            BtnUpdates.ToolTip = label;
            AppendLog($"Update available: v{_availableUpdate.Version}");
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
            AppendLog("Update check: the latest release has no update information.");
            ThemedDialog.ShowInfo(this, UpdateTitle,
                $"No update is available through the app yet.\n\nYou are using {AppInfo.VersionTag}.");
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            AppendLog($"Update check failed: {ex.Message}");
            ThemedDialog.ShowWarning(this, UpdateTitle,
                "Could not reach GitHub to check for updates.\n\nCheck your internet connection and try again.");
        }

        return false;
    }

    private async void BtnUpdates_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy || _isConfirming)
        {
            return;
        }

        BtnUpdates.IsEnabled = false;
        try
        {
            if (_availableUpdate is null && !await TryFindUpdateAsync())
            {
                return;
            }

            if (_availableUpdate is null)
            {
                AskAboutStartupCheck($"You have the latest version ({AppInfo.VersionTag}).");
            }
            else
            {
                await InstallUpdateAsync(_availableUpdate);
            }
        }
        catch (Exception ex)
        {
            AppendLog($"Update failed: {ex.Message}");
            bool openPage = ThemedDialog.Confirm(this, UpdateTitle,
                $"The update did not complete:\n{ex.Message}\n\nOpen the download page?");
            if (openPage)
            {
                _ = Process.Start(new ProcessStartInfo(UpdateService.ReleasesPage.AbsoluteUri) { UseShellExecute = true });
            }
        }
        finally
        {
            BtnUpdates.IsEnabled = true;
        }
    }

    private void AskAboutStartupCheck(string intro) =>
        UpdatePreference.Save(ThemedDialog.Confirm(this, UpdateTitle, $"{intro}\n\nCheck automatically each time the app starts?"));

    private async Task InstallUpdateAsync(UpdateInfo update)
    {
        // A cleanup can start while the app waits for GitHub, and a restart would stop it halfway.
        if (_isBusy || _isConfirming)
        {
            return;
        }

        if (!ThemedDialog.Confirm(this, UpdateTitle,
            $"Download and install v{update.Version}?\n\nWinSmooth Pro will restart."))
        {
            AskAboutStartupCheck($"v{update.Version} was not installed.");
            return;
        }

        string exePath = Environment.ProcessPath ?? throw new FileNotFoundException("The app's own file was not found.");

        // Load everything needed for the restart before the EXE on disk is swapped.
        using Process current = Process.GetCurrentProcess();
        var restart = new ProcessStartInfo(exePath) { UseShellExecute = true };

        SetBusy(true, "Updating...");
        _viewModel.Operation.IsIndeterminate = true;
        _viewModel.Operation.PercentText = string.Empty;
        _viewModel.Operation.StepText = "Downloading and checking the update...";
        try
        {
            await UpdateService.InstallAsync(update, exePath);
            _ = Process.Start(restart);
            Application.Current.Shutdown();
        }
        finally
        {
            SetBusy(false, "Ready");
        }
    }
}
