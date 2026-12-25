using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinSmoothPro.Services;

namespace WinSmoothPro.ViewModels;

/// <summary>Runs the scan, the cleanup and the memory cleaner, and holds everything the main window shows.</summary>
public sealed partial class MainViewModel : ObservableObject
{
    private readonly IWindowService _window;
    private readonly List<BrowserProfileInfo> _browsers;
    private CancellationTokenSource? _cancellation;
    private ScanReport? _lastScan;

    public MainViewModel(IWindowService window)
    {
        _window = window;
        _browsers = CleanupEngine.DetectInstalledBrowsers();
        Update = new UpdateViewModel(window, Operation, Log);
        Selection.IsProtectedCachesAllowed = Edition.IsProtectedCachesAllowed;
        Selection.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Selection.IsAdvancedMode))
            {
                OnPropertyChanged(nameof(ModeTitle));
                OnPropertyChanged(nameof(ModeDescription));
            }

            UpdateCommands();
        };
        Operation.PropertyChanged += (_, _) => UpdateCommands();
        RefreshTelemetry();
    }

    public string WindowTitle { get; } = $"{AppInfo.DisplayName} — Windows 10 & 11 Optimizer";

    public string VersionTag { get; } = AppInfo.VersionTag;

    public string ProfilesText => $"Profiles: {_browsers.Count}";

    public string ModeTitle => Selection.IsAdvancedMode ? "Advanced cleanup" : "Routine cleanup";

    public string ModeDescription => Selection.IsAdvancedMode
        ? Edition.AdvancedDescription
        : "Safe everyday cleanup for smooth, responsive Windows";

    public EditionViewModel Edition { get; } = new(AppRuntime.IsStoreEdition, SystemTelemetry.IsAdministrator());

    public TelemetryViewModel Telemetry { get; } = new();

    public CleanupSelectionViewModel Selection { get; } = new();

    public OperationViewModel Operation { get; } = new();

    public PreviewViewModel Preview { get; } = new();

    public RunLogViewModel Log { get; } = new();

    public LayoutViewModel Layout { get; } = new();

    public UpdateViewModel Update { get; }

    private bool IsFree => Operation.IsFree;

    private bool CanRun => IsFree && Selection.SelectedCount > 0;

    private bool CanCancel => Operation.CanCancel;

    private bool CanElevate => IsFree && Edition.CanElevate;

    public void RefreshTelemetry() => Telemetry.Update(SystemTelemetry.Capture());

    /// <summary>Stops a running operation because the window is closing.</summary>
    public void Stop() => _cancellation?.Cancel();

    [RelayCommand(CanExecute = nameof(CanRun))]
    private Task ScanAsync() => RunAsync(
        "Scan",
        "Scanning...",
        "Starting the scan...",
        "Measuring the selected items. Nothing is deleted.",
        hasPercent: true,
        async token =>
        {
            Log.Add($"Scan started: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            _lastScan = await CleanupEngine.ScanAsync(Selection.BuildOptions(_browsers), ShowProgress(), token);
            ScanSummary summary = ScanSummary.From(_lastScan);
            Preview.Show(summary.Title, summary.Description, summary.Details);
            Log.Add(summary.LogMessage);
        },
        whenCancelled: () => Preview.Show(
            "Scan cancelled",
            "The scan was stopped before completion. Nothing was deleted.",
            "Run Scan selected again to see the results."));

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task CleanAsync()
    {
        CleanupOptions options = Selection.BuildOptions(_browsers);
        if (options.CleanProtectedCaches && CleanupEngine.IsWindowsUpdateInstalling())
        {
            _window.ShowWarning(AppInfo.DisplayName,
                "Windows appears to be installing updates. Untick \"Prefetch & Windows Update cache\" or try again later.");
            return;
        }

        if (CleanupConfirmation.IsRequired(options) && !ConfirmCleanup(options))
        {
            return;
        }

        await RunAsync(
            "Cleanup",
            "Optimizing...",
            "Starting the cleanup...",
            "Cleaning the selected items. You can cancel at any time.",
            hasPercent: true,
            async token =>
            {
                Log.Add($"Cleanup started: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
                CleanReport report = await CleanupEngine.ExecuteCleanAsync(
                    options, ShowProgress(), _lastScan?.TotalBytes ?? 0, ConfirmForceCloseAsync, token);
                _lastScan = null;
                CleanSummary summary = CleanSummary.From(report);
                Preview.Show(summary.Title, summary.Description, summary.Details);
                AddToLog(report);
            },
            whenCancelled: () => Preview.Show(
                "Cleanup cancelled",
                "The cleanup was stopped. Apps already closed and files already deleted stay that way.",
                "Run Scan selected to see what is left."));
    }

    [RelayCommand(CanExecute = nameof(IsFree))]
    private Task QuickMemoryAsync() => RunAsync(
        "Memory cleanup",
        "Cleaning RAM...",
        Edition.QuickMemoryStep,
        "Freeing memory that idle apps do not need.",
        hasPercent: false,
        async token =>
        {
            MemoryCleanResult result = await NativeMemoryEngine.CleanMemoryAsync(Edition.IsDesktopEdition, token);
            QuickStandbySummary summary = QuickStandbySummary.From(result, !Edition.IsDesktopEdition);
            Preview.Show(summary.Title, summary.Description, summary.Details);
            Log.Add(summary.LogMessage);
        },
        whenCancelled: () => Preview.Show(
            "Memory cleanup cancelled",
            "Memory cleanup was stopped before completion.",
            "Memory that was already freed stays free. No files were changed."));

    [RelayCommand(CanExecute = nameof(CanCancel))]
    private void Cancel()
    {
        _cancellation?.Cancel();
        Operation.ShowCancelling();
    }

    [RelayCommand(CanExecute = nameof(IsFree))]
    private void ShowStandard() => Selection.IsAdvancedMode = false;

    [RelayCommand(CanExecute = nameof(IsFree))]
    private void ShowAdvanced() => Selection.IsAdvancedMode = true;

    [RelayCommand(CanExecute = nameof(CanElevate))]
    private void Elevate()
    {
        if (AppRestart.TryStartAsAdministrator())
        {
            _window.CloseApp();
        }
    }

    [RelayCommand]
    private void SelectAll() => Selection.SelectAll();

    [RelayCommand]
    private void ClearAll() => Selection.ClearAll();

    [RelayCommand]
    private void ResetDefaults() => Selection.ResetDefaults();

    [RelayCommand]
    private void ShowAbout() => _window.ShowInfo(
        "About WinSmooth Pro",
        $"{AppInfo.DisplayName} ({(Edition.IsDesktopEdition ? "Desktop Edition" : "Microsoft Store Edition")})\n" +
        "Built on .NET 10.0 LTS (WPF) for Windows 10 & 11\n\n" +
        "Copyright (C) 2026 Vorpilo\n\n" +
        "This program comes with ABSOLUTELY NO WARRANTY. It is free software under the GNU GPL v3.\n\n" +
        "Source code: https://github.com/Vorpilo/WinSmoothPro\n" +
        "Privacy policy: https://github.com/Vorpilo/WinSmoothPro/blob/main/PRIVACY.md\n" +
        "Third-party licenses: https://github.com/Vorpilo/WinSmoothPro/blob/main/THIRD-PARTY-LICENSES.md");

    [RelayCommand]
    private void ShowProfiles()
    {
        string profiles = _browsers.Count > 0
            ? string.Join("\n", _browsers.Select(browser => $"• {browser.Name} ({browser.BasePath})"))
            : "No supported browsers detected.";
        _window.ShowInfo(
            "WinSmooth Pro — Browser Profiles",
            $"Detected Browser Profiles (Cache Only — Logins & Bookmarks Stay Safe):\n\n{profiles}");
    }

    /// <summary>Runs one operation at a time, and handles cancelling and unexpected errors the same way for all.</summary>
    private async Task RunAsync(string name, string status, string firstStep, string description, bool hasPercent, Func<CancellationToken, Task> work, Action whenCancelled)
    {
        if (!IsFree)
        {
            return;
        }

        Exception? error = null;
        using var cancellation = new CancellationTokenSource();
        _cancellation = cancellation;
        Operation.Begin(status, firstStep, hasPercent, canCancel: true);
        Preview.Show(status, description, "The result appears here when it is finished.");
        try
        {
            await work(cancellation.Token);
        }
        catch (OperationCanceledException)
        {
            whenCancelled();
            Log.Add($"{name} cancelled by user.");
        }
        catch (Exception ex)
        {
            error = ex;
            Preview.Show($"{name} did not finish", "An unexpected error stopped it.", "The run log has the details.");
            Log.Add($"{name} failed: {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            _cancellation = null;
            Operation.End();
            RefreshTelemetry();
        }

        if (error is not null)
        {
            _window.ShowWarning(AppInfo.DisplayName, App.FormatUnexpectedErrorMessage(error));
        }
    }

    private Progress<(int pct, string msg)> ShowProgress() => new(step =>
    {
        // A late report must not overwrite "Cancelling..." or the finished state.
        if (Operation.CanCancel)
        {
            Operation.Report(step.pct, step.msg);
        }
    });

    private bool ConfirmCleanup(CleanupOptions options)
    {
        Operation.IsConfirming = true;
        try
        {
            return _window.Confirm($"{AppInfo.DisplayName} — Review & Confirm", CleanupConfirmation.BuildPrompt(options));
        }
        finally
        {
            Operation.IsConfirming = false;
        }
    }

    private Task<bool> ConfirmForceCloseAsync(IReadOnlyList<string> openApps) => _window.AskFromBackgroundAsync(() =>
    {
        Log.Add($"Still open after being asked to close: {string.Join(", ", openApps)}");
        return _window.Confirm($"{AppInfo.DisplayName} — Apps Still Open", CleanupConfirmation.ForceClosePrompt, defaultToNo: true);
    });

    private void AddToLog(CleanReport report)
    {
        foreach (CleanupOperationResult operation in report.Operations)
        {
            bool isDns = operation.Operation == "DNS Flush";
            Log.Add($"{operation.Operation}: {operation.Status} — {operation.Detail}");
            Log.Add($"{operation.Operation} duration: {operation.Duration.TotalMilliseconds:0} ms");
            Log.AddDiagnostic(
                operation.Operation,
                operation.Status,
                operation.Detail,
                operation.Duration,
                retryCount: isDns ? Math.Max(0, report.DnsAttempts - 1) : 0,
                remediation: isDns && operation.Status == "Failed"
                    ? "Check that the Windows DNS Client service is running and try again."
                    : null);
        }

        foreach (SkippedCleanupItem item in report.SkippedItems.Take(20))
        {
            Log.AddDiagnostic("Skipped item", "Skipped", $"{item.Path} — reason: {item.Reason}");
        }

        Log.Add($"Cleanup completed in {report.Duration.TotalSeconds:0.0} seconds.");
    }

    private void UpdateCommands()
    {
        ScanCommand.NotifyCanExecuteChanged();
        CleanCommand.NotifyCanExecuteChanged();
        QuickMemoryCommand.NotifyCanExecuteChanged();
        CancelCommand.NotifyCanExecuteChanged();
        ShowStandardCommand.NotifyCanExecuteChanged();
        ShowAdvancedCommand.NotifyCanExecuteChanged();
        ElevateCommand.NotifyCanExecuteChanged();
        Update.UpdateCommand.NotifyCanExecuteChanged();
    }
}
