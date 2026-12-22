using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using WinSmoothPro.Services;

namespace WinSmoothPro;

public partial class MainWindow : Window, IDisposable
{
    private static readonly SolidColorBrush ActiveTabFgBrush = CreateFrozenBrush(0xFF, 0xFF, 0xFF);
    private static readonly Geometry SunIconGeometry = Geometry.Parse(
        "M12,7 A5,5 0 1,0 12,17 A5,5 0 1,0 12,7 Z M12,2 V4 M12,20 V22 M4.9,4.9 L6.3,6.3 M17.7,17.7 L19.1,19.1 M2,12 H4 M20,12 H22 M4.9,19.1 L6.3,17.7 M17.7,6.3 L19.1,4.9");
    private static readonly Geometry MoonIconGeometry = Geometry.Parse(
        "M20.5,14.5 A8.5,8.5 0 1,1 9.5,3.5 A6.8,6.8 0 0,0 20.5,14.5 Z");

    private readonly DispatcherTimer _telemetryTimer;
    private readonly List<BrowserProfileInfo> _browsers;
    private readonly BoundedLogBuffer _runLog = new(500);
    private readonly BoundedLogBuffer _diagnosticLog = new(500);
    private readonly bool _isInitialized;
    private bool _isAdvancedMode;
    private bool _isBusy;
    private bool _isConfirming;
    private int _lastRamPct = -1;
    private int _lastDiskPct = -1;
    private string _lastRamFreeText = string.Empty;
    private string _lastDiskFreeText = string.Empty;
    private string _lastDriveLabel = string.Empty;
    private ScanReport? _lastScan;
    private CancellationTokenSource? _operationCts;
    private RunLogWindow? _runLogWindow;

    public MainWindow()
    {
        InitializeComponent();
        Title = $"{AppInfo.DisplayName} — Windows 10 & 11 Optimizer";
        TxtVersion.Text = AppInfo.VersionTag;
        _isInitialized = true;
        _browsers = CleanupEngine.DetectInstalledBrowsers();
        BtnProfiles.Content = $"Profiles: {_browsers.Count} detected";

        UpdateEditionAndPrivilegeUi();
        UpdateThemeToggleUi();
        SwitchMode(false);
        RefreshTelemetry();

        _telemetryTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _telemetryTimer.Tick += (_, _) => RefreshTelemetry();
        _telemetryTimer.Start();

        ThemeManager.ThemeChanged += OnThemeChanged;
        SourceInitialized += (_, _) => WindowHelper.EnableDarkTitleBar(this);
        PreviewKeyDown += MainWindow_PreviewKeyDown;
    }

    private static SolidColorBrush CreateFrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private void OnThemeChanged(AppTheme _)
    {
        UpdateThemeToggleUi();
    }

    private void UpdateThemeToggleUi()
    {
        if (ThemeManager.IsDark)
        {
            TxtThemeLabel.Text = "Light";
            IconThemeGlyph.Data = SunIconGeometry;
            BtnThemeToggle.ToolTip = "Switch to Light theme";
        }
        else
        {
            TxtThemeLabel.Text = "Dark";
            IconThemeGlyph.Data = MoonIconGeometry;
            BtnThemeToggle.ToolTip = "Switch to Dark theme";
        }
    }

    private void BtnThemeToggle_Click(object sender, RoutedEventArgs e)
    {
        ThemeManager.ToggleTheme();
    }

    private void UpdateEditionAndPrivilegeUi()
    {
        if (AppRuntime.IsStoreEdition)
        {
            BtnAdminBadge.Content = "Store Edition";
            BtnAdminBadge.SetResourceReference(Control.ForegroundProperty, "AccentLavenderBrush");
            BtnAdminBadge.IsEnabled = false;
            BtnAdminBadge.ToolTip = "Microsoft Store edition runs with standard user privileges.";
            ChkProtectedCaches.IsChecked = false;
            ChkProtectedCaches.Visibility = Visibility.Collapsed;
            TxtStandbyTitle.Text = "Working Set Memory Cleaner";
            TxtStandbyDesc.Text = "Trims idle process working sets cleanly (kernel Standby List purge is disabled in Store mode).";
            BtnQuickStandby.Content = "Trim Idle Working Sets (1-Click)";
            return;
        }

        if (SystemTelemetry.IsAdministrator())
        {
            BtnAdminBadge.Content = "Administrator Mode";
            BtnAdminBadge.SetResourceReference(Control.ForegroundProperty, "AccentLavenderBrush");
            BtnAdminBadge.IsEnabled = false;
        }
        else
        {
            BtnAdminBadge.Content = "Standard User (Elevate)";
            BtnAdminBadge.SetResourceReference(Control.ForegroundProperty, "StatusWarnTextBrush");
            BtnAdminBadge.IsEnabled = true;
            ChkProtectedCaches.IsEnabled = false;
            TxtProtectedCachesDesc.Text = "Requires Administrator mode.";
        }
    }

    private void RefreshTelemetry()
    {
        TelemetrySnapshot snap = SystemTelemetry.Capture();
        int ramPct = (int)Math.Min(snap.RamLoadPercent, 100u);
        if (ramPct != _lastRamPct)
        {
            _lastRamPct = ramPct;
            TxtRamPct.Text = $"{ramPct}%";
            ArcRam.Data = RingGeometryHelper.CreateArc(ramPct);
            ArcRam.SetResourceReference(Shape.StrokeProperty, ramPct >= 85 ? "WarnRingGradient" : "RamRingGradient");
        }

        string ramFreeText = $"{SystemTelemetry.FormatBytes(snap.AvailableRamBytes)} free of {SystemTelemetry.FormatBytes(snap.TotalRamBytes)}";
        if (!string.Equals(ramFreeText, _lastRamFreeText, StringComparison.Ordinal))
        {
            _lastRamFreeText = ramFreeText;
            TxtRamFree.Text = ramFreeText;
        }

        int diskPct = (int)Math.Round(Math.Clamp(snap.DiskUsedPercent, 0.0, 100.0));
        if (diskPct != _lastDiskPct)
        {
            _lastDiskPct = diskPct;
            TxtDiskPct.Text = $"{diskPct}%";
            ArcDisk.Data = RingGeometryHelper.CreateArc(snap.DiskUsedPercent);
            ArcDisk.SetResourceReference(Shape.StrokeProperty, diskPct >= 85 ? "WarnRingGradient" : "DiskRingGradient");
        }

        if (!string.Equals(snap.DriveLabel, _lastDriveLabel, StringComparison.Ordinal))
        {
            _lastDriveLabel = snap.DriveLabel;
            TxtDiskDriveCode.Text = snap.DriveLabel;
            TxtDiskLabel.Text = $"System Disk ({snap.DriveLabel})";
        }

        string diskFreeText = $"{SystemTelemetry.FormatBytes(snap.FreeDiskBytes)} free";
        if (!string.Equals(diskFreeText, _lastDiskFreeText, StringComparison.Ordinal))
        {
            _lastDiskFreeText = diskFreeText;
            TxtDiskFree.Text = diskFreeText;
        }
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        if (WindowState == WindowState.Minimized)
        {
            _telemetryTimer.Stop();
        }
        else if (!_telemetryTimer.IsEnabled)
        {
            RefreshTelemetry();
            _telemetryTimer.Start();
        }
    }

    private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _isBusy && BtnCancel.IsEnabled)
        {
            BtnCancel_Click(sender, e);
            e.Handled = true;
        }
    }

    private void SwitchMode(bool advanced)
    {
        _isAdvancedMode = advanced;
        BtnTabStandard.Tag = advanced ? "Tab" : "Selected";
        BtnTabAdvanced.Tag = advanced ? "Selected" : "Tab";
        PanelAdvancedOptions.Visibility = advanced ? Visibility.Visible : Visibility.Collapsed;
        CardPrivacy.Visibility = advanced ? Visibility.Collapsed : Visibility.Visible;
        ChkQuickDns.Visibility = advanced ? Visibility.Collapsed : Visibility.Visible;
        ChkQuickRam.Visibility = advanced ? Visibility.Collapsed : Visibility.Visible;
        BtnQuickStandby.Visibility = advanced ? Visibility.Visible : Visibility.Collapsed;

        TxtLeftTitle.Text = advanced ? "Advanced cleanup" : "Routine cleanup";
        TxtLeftSub.Text = advanced
            ? (AppRuntime.IsStoreEdition
                ? "Extended cleanup with working-set memory trimming and shader cache tools"
                : "Full system control with Standby Memory Cleaner & deep OS cleaning")
            : "Safe everyday cleanup for smooth, responsive Windows";

        if (advanced)
        {
            BtnTabStandard.Background = Brushes.Transparent;
            BtnTabStandard.SetResourceReference(Control.ForegroundProperty, "TextMutedBrush");
            BtnTabAdvanced.SetResourceReference(Control.BackgroundProperty, "PrimaryMintGradient");
            BtnTabAdvanced.Foreground = ActiveTabFgBrush;
        }
        else
        {
            BtnTabStandard.SetResourceReference(Control.BackgroundProperty, "PrimaryMintGradient");
            BtnTabStandard.Foreground = ActiveTabFgBrush;
            BtnTabAdvanced.Background = Brushes.Transparent;
            BtnTabAdvanced.SetResourceReference(Control.ForegroundProperty, "TextMutedBrush");
        }

        UpdateSelectedCount();
    }

    private CleanupOptions BuildOptions()
    {
        return new CleanupOptions(
            KillBackgroundApps: ChkKillApps.IsChecked == true,
            CleanNormalTemp: ChkNormalTemp.IsChecked == true,
            CleanBrowsers: ChkBrowsers.IsChecked == true,
            CleanDetailedSystem: _isAdvancedMode && ChkDetailedSystem.IsChecked == true,
            CleanShaderAndThumbnails: _isAdvancedMode && ChkShaderThumb.IsChecked == true,
            FlushDns: _isAdvancedMode ? (ChkDnsFlush.IsChecked == true) : (ChkQuickDns.IsChecked == true),
            EmptyRecycleBin: _isAdvancedMode && ChkRecycleBin.IsChecked == true,
            RunStandbyMemoryCleaner: _isAdvancedMode && ChkStandbyMemory.IsChecked == true,
            QuickRamTrimOnly: !_isAdvancedMode && ChkQuickRam.IsChecked == true,
            Browsers: _browsers,
            CleanProtectedCaches: _isAdvancedMode && ChkProtectedCaches.IsChecked == true);
    }

    private void UpdateSelectedCount()
    {
        if (!_isInitialized)
        {
            return;
        }

        int count = 0;
        if (ChkKillApps?.IsChecked == true) count++;
        if (ChkNormalTemp?.IsChecked == true) count++;
        if (ChkBrowsers?.IsChecked == true) count++;

        if (_isAdvancedMode)
        {
            if (ChkDetailedSystem?.IsChecked == true) count++;
            if (ChkProtectedCaches?.IsChecked == true) count++;
            if (ChkStandbyMemory?.IsChecked == true) count++;
            if (ChkShaderThumb?.IsChecked == true) count++;
            if (ChkDnsFlush?.IsChecked == true) count++;
            if (ChkRecycleBin?.IsChecked == true) count++;
        }
        else
        {
            if (ChkQuickDns?.IsChecked == true) count++;
            if (ChkQuickRam?.IsChecked == true) count++;
        }

        if (TxtSelectedCount is not null) TxtSelectedCount.Text = $"{count} selected";
        if (BtnScan is not null) BtnScan.IsEnabled = !_isBusy && !_isConfirming && count > 0;
        if (BtnClean is not null) BtnClean.IsEnabled = !_isBusy && !_isConfirming && count > 0;
    }

    private void SetBusy(bool busy, string statusLabel)
    {
        _isBusy = busy;
        BtnQuickStandby.IsEnabled = !busy;
        BtnTabStandard.IsEnabled = !busy;
        BtnTabAdvanced.IsEnabled = !busy;
        PanelProgress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        TxtStatusBadge.Text = statusLabel;
        DotStatus.SetResourceReference(Shape.FillProperty, busy ? "StatusDotBusyBrush" : "StatusDotReadyBrush");
        if (!busy)
        {
            BarProgress.IsIndeterminate = false;
            UpdateSelectedCount();
        }
        else
        {
            BtnScan.IsEnabled = false;
            BtnClean.IsEnabled = false;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        ThemeManager.ThemeChanged -= OnThemeChanged;
        _telemetryTimer.Stop();
        _operationCts?.Cancel();
        if (_runLogWindow is not null)
        {
            _runLogWindow.Close();
            _runLogWindow = null;
        }

        Dispose();
        base.OnClosed(e);
    }

    public void Dispose()
    {
        _operationCts?.Dispose();
        _operationCts = null;
        GC.SuppressFinalize(this);
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e)
    {
        _operationCts?.Cancel();
        BtnCancel.IsEnabled = false;
        TxtProgressStep.Text = "Cancelling...";
    }

    private async void BtnScan_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy || _isConfirming)
        {
            return;
        }

        SetBusy(true, "Scanning...");
        BtnCancel.IsEnabled = true;
        _operationCts?.Dispose();
        _operationCts = new CancellationTokenSource();

        var progress = new Progress<(int pct, string msg)>(p =>
        {
            BarProgress.Value = p.pct;
            TxtProgressPct.Text = $"{p.pct}%";
            TxtProgressStep.Text = p.msg;
        });

        try
        {
            AppendLog($"Scan started: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            _lastScan = await CleanupEngine.ScanAsync(BuildOptions(), progress, _operationCts.Token);
            TxtPreviewTitle.Text = SystemTelemetry.FormatBytes(_lastScan.TotalBytes);
            TxtPreviewDesc.Text = "Measured reclaimable space on this PC. Nothing has been deleted yet.";
            TxtPreviewDetails.Text =
                $"• Windows Temp: {SystemTelemetry.FormatBytes(_lastScan.NormalTempBytes)}\n" +
                $"• Browser Caches: {SystemTelemetry.FormatBytes(_lastScan.BrowserCacheBytes)}\n" +
                $"• System / Shader: {SystemTelemetry.FormatBytes(_lastScan.DetailedSystemBytes + _lastScan.ShaderThumbBytes)}\n" +
                $"• Visible User Apps to Close: {_lastScan.RunningUserApps.Count}";
            AppendLog($"Scan completed: {SystemTelemetry.FormatBytes(_lastScan.TotalBytes)} measured; {_lastScan.RunningUserApps.Count} visible apps detected.");
        }
        catch (OperationCanceledException)
        {
            TxtPreviewTitle.Text = "Scan cancelled";
            TxtPreviewDesc.Text = "The scan was stopped before completion. Nothing was deleted.";
            AppendLog("Scan cancelled by user.");
        }
        finally
        {
            SetBusy(false, "Scan Ready");
        }
    }

    private async void BtnClean_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy || _isConfirming)
        {
            return;
        }

        CleanupOptions opts = BuildOptions();

        if (opts.CleanProtectedCaches && CleanupEngine.IsWindowsUpdateInstalling())
        {
            ThemedDialog.ShowWarning(this, AppInfo.DisplayName,
                "Windows appears to be installing updates. Untick \"Prefetch & Windows Update cache\" or try again later.");
            return;
        }

        if (opts.KillBackgroundApps || opts.EmptyRecycleBin || opts.CleanProtectedCaches)
        {
            _isConfirming = true;
            UpdateSelectedCount();
            bool confirmed;
            try
            {
                var prompt = new StringBuilder("Review before proceeding:\n\n");
                if (opts.KillBackgroundApps)
                {
                    List<string> apps = await Task.Run(ProcessManager.GetRunningUserAppNames);
                    string appList = apps.Count > 0 ? string.Join(", ", apps.Take(10)) : "None detected";
                    if (apps.Count > 10)
                    {
                        appList += $" (+{apps.Count - 10} more)";
                    }

                    prompt.AppendLine(CultureInfo.CurrentCulture,
                        $"• Save open work: WinSmooth Pro will gracefully close {apps.Count} visible user app(s): {appList}.");
                }

                if (opts.EmptyRecycleBin)
                {
                    prompt.AppendLine("• Recycle Bin: Items in the Recycle Bin will be permanently deleted across all drives.");
                }

                if (opts.CleanProtectedCaches)
                {
                    prompt.AppendLine("• Prefetch & Windows Update cache: Apps may start slower for a while and updates may download again. Do not continue while Windows is updating.");
                }

                prompt.Append("\nCore Windows OS services remain protected.\nContinue with cleanup?");
                confirmed = ThemedDialog.Confirm(this, $"{AppInfo.DisplayName} — Review & Confirm", prompt.ToString());
            }
            finally
            {
                _isConfirming = false;
                UpdateSelectedCount();
            }

            if (!confirmed)
            {
                return;
            }
        }

        SetBusy(true, "Optimizing...");
        BtnCancel.IsEnabled = true;
        _operationCts?.Dispose();
        _operationCts = new CancellationTokenSource();

        var progress = new Progress<(int pct, string msg)>(p =>
        {
            BarProgress.Value = p.pct;
            TxtProgressPct.Text = $"{p.pct}%";
            TxtProgressStep.Text = p.msg;
        });

        try
        {
            AppendLog($"Cleanup started: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            long estimatedBytes = _lastScan?.TotalBytes ?? 0;
            CleanReport report = await CleanupEngine.ExecuteCleanAsync(opts, progress, estimatedBytes, _operationCts.Token);
            _lastScan = null;
            RefreshTelemetry();

            string ramLine = report.MemoryResult is not null
                ? $"• RAM Cleanup Measurement: {SystemTelemetry.FormatBytes(report.MemoryResult.BytesReclaimed)} available change ({report.MemoryResult.RamLoadBefore}% -> {report.MemoryResult.RamLoadAfter}% at cleanup time)\n" +
                  $"• RAM After Cleanup: {SystemTelemetry.FormatBytes(report.MemoryResult.AvailableRamAfter)} available; dashboard remains live"
                : "• RAM Optimization: Skipped";

            TxtPreviewTitle.Text = report.FilesSkipped > 0 ? "Cleanup completed with warnings" : "Cleanup completed";
            TxtPreviewDesc.Text = report.FilesSkipped > 0
                ? "Some files could not be removed because they were locked or inaccessible."
                : "Selected cleanup operations completed.";
            TxtPreviewDetails.Text =
                $"• Junk Freed: {SystemTelemetry.FormatBytes(report.TotalBytesFreed)} ({report.FilesDeleted} files)\n" +
                $"• Files Skipped: {report.FilesSkipped}\n" +
                $"• Background Apps Closed: {report.AppsClosed}\n" +
                $"• Background Apps Still Open: {(report.AppsNotClosed.Count == 0 ? "None" : string.Join(", ", report.AppsNotClosed))}\n" +
                $"{ramLine}\n" +
                $"• DNS Cache: {(report.DnsFlushed ? "Flushed" : "Skipped")}\n" +
                $"• DNS Attempts: {report.DnsAttempts}\n" +
                $"• Skipped Items: {report.SkippedItems.Count}\n" +
                $"• Recycle Bin: {(report.RecycleBinEmptied ? "Emptied" : "Skipped")}\n" +
                $"• Scan estimate: {SystemTelemetry.FormatBytes(report.EstimatedBytes)}\n" +
                $"• Cleanup duration: {report.Duration.TotalSeconds:0.0} seconds\n" +
                string.Join("\n", report.Operations.Select(op => $"• {op.Operation}: {op.Status} ({op.Detail})"));

            foreach (CleanupOperationResult operation in report.Operations)
            {
                AppendLog($"{operation.Operation}: {operation.Status} — {operation.Detail}");
                AppendLog($"{operation.Operation} duration: {operation.Duration.TotalMilliseconds:0} ms");
                AppendDiagnostic(
                    operation.Operation,
                    operation.Status,
                    operation.Detail,
                    operation.Duration,
                    retryCount: operation.Operation == "DNS Flush" ? report.DnsAttempts : 0,
                    remediation: operation.Operation == "DNS Flush" && operation.Status == "Failed"
                        ? "Check that the Windows DNS Client service is running and try again."
                        : null);
            }

            foreach (SkippedCleanupItem item in report.SkippedItems.Take(20))
            {
                AppendDiagnostic("Skipped item", "Skipped", $"{DiagnosticLog.Redact(item.Path)} — reason: {item.Reason}");
            }

            AppendLog($"Cleanup completed in {report.Duration.TotalSeconds:0.0} seconds.");
        }
        catch (OperationCanceledException)
        {
            TxtPreviewTitle.Text = "Cleanup cancelled";
            TxtPreviewDesc.Text = "Cleanup was stopped by user. Refreshing live system telemetry.";
            RefreshTelemetry();
            AppendLog("Cleanup cancelled by user.");
        }
        finally
        {
            SetBusy(false, "Ready");
        }
    }

    private async void BtnQuickStandby_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy || _isConfirming)
        {
            return;
        }

        SetBusy(true, "Cleaning RAM...");
        BtnCancel.IsEnabled = true;
        BarProgress.IsIndeterminate = true;
        TxtProgressPct.Text = string.Empty;
        TxtProgressStep.Text = AppRuntime.IsStoreEdition
            ? "Trimming idle working sets..."
            : "Running Standby Memory Cleaner...";

        _operationCts?.Dispose();
        _operationCts = new CancellationTokenSource();

        try
        {
            bool includeStandby = !AppRuntime.IsStoreEdition;
            MemoryCleanResult res = await NativeMemoryEngine.CleanMemoryAsync(includeStandby, _operationCts.Token);
            RefreshTelemetry();

            TxtPreviewTitle.Text = SystemTelemetry.FormatBytes(res.BytesReclaimed);
            TxtPreviewDesc.Text = res.KernelStandbyPurged
                ? "Standby Memory List and idle working sets purged cleanly."
                : AppRuntime.IsStoreEdition
                    ? "Idle process working sets trimmed."
                    : "Idle working sets trimmed (Administrator mode adds kernel Standby List purge).";
            TxtPreviewDetails.Text =
                $"• Processes Trimmed: {res.ProcessesTrimmed}\n" +
                $"• RAM Load at cleanup: {res.RamLoadBefore}% -> {res.RamLoadAfter}%\n" +
                $"• Available RAM after cleanup: {SystemTelemetry.FormatBytes(res.AvailableRamAfter)}\n" +
                "• The dashboard continues showing the current live value.";
            AppendLog($"Memory cleanup completed: {res.ProcessesTrimmed} processes trimmed, {SystemTelemetry.FormatBytes(res.BytesReclaimed)} available change.");
        }
        catch (OperationCanceledException)
        {
            TxtPreviewTitle.Text = "Memory cleanup cancelled";
            TxtPreviewDesc.Text = "Memory cleanup was stopped before completion.";
            RefreshTelemetry();
            AppendLog("Memory cleanup cancelled by user.");
        }
        finally
        {
            SetBusy(false, "Ready");
        }
    }

    private void BtnAdminBadge_Click(object sender, RoutedEventArgs e)
    {
#if !STORE_EDITION
        if (AppRuntime.IsStoreEdition)
        {
            return;
        }

        try
        {
            string? exePath = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exePath))
            {
                return;
            }

            using System.Diagnostics.Process? proc = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exePath)
            {
                UseShellExecute = true,
                Verb = "runas"
            });
            if (proc is not null)
            {
                Application.Current.Shutdown();
            }
        }
        catch
        {
            // User cancelled the UAC elevation prompt.
        }
#endif
    }

    private void BtnAbout_Click(object sender, RoutedEventArgs e)
    {
        string edition = AppRuntime.IsStoreEdition ? "Microsoft Store Edition" : "Desktop Edition";
        ThemedDialog.ShowInfo(
            this,
            "About WinSmooth Pro",
            $"{AppInfo.DisplayName} ({edition})\n" +
            "Built on .NET 10.0 LTS (WPF) for Windows 10 & 11\n\n" +
            "Copyright (C) 2026 Vorpilo\n\n" +
            "This program comes with ABSOLUTELY NO WARRANTY. It is free software under the GNU GPL v3.\n\n" +
            "Source code: https://github.com/Vorpilo/WinSmoothPro\n" +
            "Privacy policy: https://github.com/Vorpilo/WinSmoothPro/blob/main/PRIVACY.md");
    }

    private void BtnProfiles_Click(object sender, RoutedEventArgs e)
    {
        string summary = _browsers.Count > 0
            ? string.Join("\n", _browsers.Select(b => $"• {b.Name} ({b.BasePath})"))
            : "No supported browsers detected.";
        ThemedDialog.ShowInfo(
            this,
            "WinSmooth Pro — Browser Profiles",
            $"Detected Browser Profiles (Cache Only — Logins & Bookmarks Stay Safe):\n\n{summary}");
    }

    private void AppendLog(string message)
    {
        _runLog.AppendLine(string.Create(CultureInfo.CurrentCulture, $"[{DateTime.Now:HH:mm:ss}] {message}"));
        _runLogWindow?.UpdateContent(_runLog.ToString(), _diagnosticLog.ToString());
    }

    private void AppendDiagnostic(string operation, string status, string detail, TimeSpan? duration = null, int retryCount = 0, string? remediation = null)
    {
        _diagnosticLog.AppendLine(DiagnosticLog.Event(operation, status, detail, duration, retryCount, remediation));
        _runLogWindow?.UpdateContent(_runLog.ToString(), _diagnosticLog.ToString());
    }

    private void ClearLogs()
    {
        _runLog.Clear();
        _diagnosticLog.Clear();
    }

    private void BtnViewLog_Click(object sender, RoutedEventArgs e)
    {
        if (_runLogWindow is not null)
        {
            _runLogWindow.UpdateContent(_runLog.ToString(), _diagnosticLog.ToString());
            if (_runLogWindow.WindowState == WindowState.Minimized)
            {
                _runLogWindow.WindowState = WindowState.Normal;
            }

            _runLogWindow.Activate();
            return;
        }

        _runLogWindow = new RunLogWindow(_runLog.ToString(), _diagnosticLog.ToString(), ClearLogs) { Owner = this };
        _runLogWindow.Closed += (_, _) => _runLogWindow = null;
        _runLogWindow.Show();
    }

    private void BtnTabStandard_Click(object sender, RoutedEventArgs e) => SwitchMode(false);
    private void BtnTabAdvanced_Click(object sender, RoutedEventArgs e) => SwitchMode(true);
    private void OptionChanged(object sender, RoutedEventArgs e) => UpdateSelectedCount();

    private void BtnSelectAll_Click(object sender, RoutedEventArgs e)
    {
        ChkKillApps.IsChecked = true;
        ChkNormalTemp.IsChecked = true;
        ChkBrowsers.IsChecked = true;
        ChkDetailedSystem.IsChecked = true;
        ChkStandbyMemory.IsChecked = true;
        ChkShaderThumb.IsChecked = true;
        ChkDnsFlush.IsChecked = true;
        ChkRecycleBin.IsChecked = true;
        UpdateSelectedCount();
    }

    private void BtnClearAll_Click(object sender, RoutedEventArgs e)
    {
        ChkKillApps.IsChecked = false;
        ChkNormalTemp.IsChecked = false;
        ChkBrowsers.IsChecked = false;
        ChkDetailedSystem.IsChecked = false;
        ChkProtectedCaches.IsChecked = false;
        ChkStandbyMemory.IsChecked = false;
        ChkShaderThumb.IsChecked = false;
        ChkDnsFlush.IsChecked = false;
        ChkRecycleBin.IsChecked = false;
        UpdateSelectedCount();
    }

    private void BtnResetDefaults_Click(object sender, RoutedEventArgs e)
    {
        ChkKillApps.IsChecked = true;
        ChkNormalTemp.IsChecked = true;
        ChkBrowsers.IsChecked = true;
        ChkDetailedSystem.IsChecked = true;
        ChkProtectedCaches.IsChecked = false;
        ChkStandbyMemory.IsChecked = false;
        ChkShaderThumb.IsChecked = false;
        ChkDnsFlush.IsChecked = true;
        ChkRecycleBin.IsChecked = false;
        UpdateSelectedCount();
    }
}
