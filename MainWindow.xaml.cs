using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using WinSmoothPro.Services;

namespace WinSmoothPro
{
    public partial class MainWindow : Window
    {
        private readonly DispatcherTimer _telemetryTimer;
        private readonly List<BrowserProfileInfo> _browsers;
        private bool _isInitialized;
        private bool _isAdvancedMode;
        private bool _isBusy;
        private ScanReport? _lastScan;

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        public MainWindow()
        {
            InitializeComponent();
            _isInitialized = true;
            _browsers = CleanupEngine.DetectInstalledBrowsers();
            BtnProfiles.Content = $"Profiles: {_browsers.Count} detected";

            UpdateAdminBadge();
            SwitchMode(false);
            RefreshTelemetry();

            _telemetryTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _telemetryTimer.Tick += (_, _) => RefreshTelemetry();
            _telemetryTimer.Start();

            SourceInitialized += (_, _) => EnableDarkTitleBar();
        }

        private void EnableDarkTitleBar()
        {
            try
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                int dark = 1;
                // DWMWA_USE_IMMERSIVE_DARK_MODE = 20 (Windows 10 20H1+ & Windows 11)
                _ = DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int));
            }
            catch { }
        }

        private void UpdateAdminBadge()
        {
            bool isAdmin = SystemTelemetry.IsAdministrator();
            if (isAdmin)
            {
                BtnAdminBadge.Content = "Administrator Mode";
                BtnAdminBadge.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#C4B5FD"));
                BtnAdminBadge.IsEnabled = false;
            }
            else
            {
                BtnAdminBadge.Content = "Standard User (Elevate)";
                BtnAdminBadge.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FBBF24"));
            }
        }

        private void RefreshTelemetry()
        {
            var snap = SystemTelemetry.Capture();
            TxtRamPct.Text = $"{snap.RamLoadPercent}% in use";
            BarRam.Value = snap.RamLoadPercent;
            TxtRamFree.Text = $"{SystemTelemetry.FormatBytes(snap.AvailableRamBytes)} free of {SystemTelemetry.FormatBytes(snap.TotalRamBytes)}";

            BarDisk.Value = snap.DiskUsedPercent;
            TxtDiskFree.Text = $"{SystemTelemetry.FormatBytes(snap.FreeDiskBytes)} free";
        }

        private void SwitchMode(bool advanced)
        {
            _isAdvancedMode = advanced;
            PanelAdvancedOptions.Visibility = advanced ? Visibility.Visible : Visibility.Collapsed;
            CardPrivacy.Visibility = advanced ? Visibility.Collapsed : Visibility.Visible;
            ChkQuickRamDns.Visibility = advanced ? Visibility.Collapsed : Visibility.Visible;
            BtnQuickStandby.Visibility = advanced ? Visibility.Visible : Visibility.Collapsed;

            TxtLeftTitle.Text = advanced ? "Advanced cleanup" : "Routine cleanup";
            TxtLeftSub.Text = advanced
                ? "Full system control with Standby Memory Cleaner & Deep OS cleaning"
                : "Safe everyday cleanup for smooth, lag-free Windows";

            var activeBg = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2A1F54"));
            var activeFg = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#C4B5FD"));
            var idleBg = Brushes.Transparent;
            var idleFg = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#94A3B8"));

            BtnTabStandard.Background = !advanced ? activeBg : idleBg;
            BtnTabStandard.Foreground = !advanced ? activeFg : idleFg;
            BtnTabAdvanced.Background = advanced ? activeBg : idleBg;
            BtnTabAdvanced.Foreground = advanced ? activeFg : idleFg;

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
                FlushDns: _isAdvancedMode ? (ChkDnsFlush.IsChecked == true) : (ChkQuickRamDns.IsChecked == true),
                EmptyRecycleBin: _isAdvancedMode && ChkRecycleBin.IsChecked == true,
                RunStandbyMemoryCleaner: _isAdvancedMode && ChkStandbyMemory.IsChecked == true,
                QuickRamTrimOnly: !_isAdvancedMode && ChkQuickRamDns.IsChecked == true,
                Browsers: _browsers);
        }

        private void UpdateSelectedCount()
        {
            if (!_isInitialized) return;

            int count = 0;
            if (ChkKillApps?.IsChecked == true) count++;
            if (ChkNormalTemp?.IsChecked == true) count++;
            if (ChkBrowsers?.IsChecked == true) count++;

            if (_isAdvancedMode)
            {
                if (ChkDetailedSystem?.IsChecked == true) count++;
                if (ChkStandbyMemory?.IsChecked == true) count++;
                if (ChkShaderThumb?.IsChecked == true) count++;
                if (ChkDnsFlush?.IsChecked == true) count++;
                if (ChkRecycleBin?.IsChecked == true) count++;
            }
            else if (ChkQuickRamDns?.IsChecked == true)
            {
                count++;
            }

            if (TxtSelectedCount != null) TxtSelectedCount.Text = $"{count} selected";
            if (BtnScan != null) BtnScan.IsEnabled = !_isBusy && count > 0;
            if (BtnClean != null) BtnClean.IsEnabled = !_isBusy && count > 0;
        }

        private void SetBusy(bool busy, string statusLabel)
        {
            _isBusy = busy;
            BtnQuickStandby.IsEnabled = !busy;
            BtnTabStandard.IsEnabled = !busy;
            BtnTabAdvanced.IsEnabled = !busy;
            PanelProgress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            TxtStatusBadge.Text = statusLabel;
            if (busy)
            {
                BtnScan.IsEnabled = false;
                BtnClean.IsEnabled = false;
            }
            else
            {
                UpdateSelectedCount();
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            _telemetryTimer.Stop();
            base.OnClosed(e);
        }

        private async void BtnScan_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            SetBusy(true, "Scanning...");

            var progress = new Progress<(int pct, string msg)>(p =>
            {
                BarProgress.Value = p.pct;
                TxtProgressPct.Text = $"{p.pct}%";
                TxtProgressStep.Text = p.msg;
            });

            try
            {
                _lastScan = await CleanupEngine.ScanAsync(BuildOptions(), progress);
                TxtPreviewTitle.Text = SystemTelemetry.FormatBytes(_lastScan.TotalBytes);
                TxtPreviewDesc.Text = "Estimated reclaimable space. Nothing has been deleted yet.";
                TxtPreviewDetails.Text =
                    $"• Windows Temp: {SystemTelemetry.FormatBytes(_lastScan.NormalTempBytes)}\n" +
                    $"• Browser Caches: {SystemTelemetry.FormatBytes(_lastScan.BrowserCacheBytes)}\n" +
                    $"• System / Shader: {SystemTelemetry.FormatBytes(_lastScan.DetailedSystemBytes + _lastScan.ShaderThumbBytes)}\n" +
                    $"• Background Apps to Close: {_lastScan.RunningUserApps.Count}";
            }
            finally
            {
                SetBusy(false, "Scan Ready");
            }
        }

        private async void BtnClean_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            var opts = BuildOptions();

            if (opts.KillBackgroundApps)
            {
                var apps = ProcessManager.GetRunningUserAppNames();
                string appList = apps.Count > 0 ? string.Join(", ", apps.Take(10)) : "None detected";
                if (apps.Count > 10) appList += $" (+{apps.Count - 10} more)";

                var confirm = MessageBox.Show(
                    $"Save any open work before proceeding!\n\n" +
                    $"WinSmooth Pro will safely close {apps.Count} running user/background app(s) first:\n{appList}\n\n" +
                    $"Core Windows OS services remain 100% protected.\nContinue with cleanup?",
                    "WinSmooth Pro v1.1.0 — Review & Confirm",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);

                if (confirm != MessageBoxResult.Yes) return;
            }

            SetBusy(true, "Optimizing...");
            var progress = new Progress<(int pct, string msg)>(p =>
            {
                BarProgress.Value = p.pct;
                TxtProgressPct.Text = $"{p.pct}%";
                TxtProgressStep.Text = p.msg;
            });

            try
            {
                var report = await CleanupEngine.ExecuteCleanAsync(opts, progress);
                _lastScan = null;
                RefreshTelemetry();

                string ramLine = report.MemoryResult != null
                    ? $"• RAM Reclaimed: {SystemTelemetry.FormatBytes(report.MemoryResult.BytesReclaimed)} ({report.MemoryResult.RamLoadBefore}% -> {report.MemoryResult.RamLoadAfter}%)"
                    : "• RAM Optimization: Skipped";

                TxtPreviewTitle.Text = "System Optimized!";
                TxtPreviewDesc.Text = "Windows is clean and running smoothly.";
                TxtPreviewDetails.Text =
                    $"• Junk Freed: {SystemTelemetry.FormatBytes(report.TotalBytesFreed)} ({report.FilesDeleted} files)\n" +
                    $"• Background Apps Closed: {report.AppsClosed}\n" +
                    $"{ramLine}\n" +
                    $"• DNS Cache: {(report.DnsFlushed ? "Flushed" : "Skipped")}\n" +
                    $"• Recycle Bin: {(report.RecycleBinEmptied ? "Emptied" : "Skipped")}";
            }
            finally
            {
                SetBusy(false, "Peace Mode Active");
            }
        }

        private async void BtnQuickStandby_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            SetBusy(true, "Cleaning RAM...");
            BarProgress.Value = 65;
            TxtProgressPct.Text = "65%";
            TxtProgressStep.Text = "Running Standby Memory Cleaner...";

            try
            {
                var res = await NativeMemoryEngine.CleanMemoryAsync(includeStandbyPurge: true);
                RefreshTelemetry();

                TxtPreviewTitle.Text = SystemTelemetry.FormatBytes(res.BytesReclaimed);
                TxtPreviewDesc.Text = res.KernelStandbyPurged
                    ? "Standby Memory List & idle working sets purged cleanly."
                    : "Idle working sets trimmed (Elevate to Admin for kernel Standby List purge).";
                TxtPreviewDetails.Text =
                    $"• Processes Trimmed: {res.ProcessesTrimmed}\n" +
                    $"• RAM Load: {res.RamLoadBefore}% -> {res.RamLoadAfter}%";
            }
            finally
            {
                SetBusy(false, "RAM Cleaned");
            }
        }

        private void BtnAdminBadge_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string? exePath = Environment.ProcessPath;
                if (string.IsNullOrEmpty(exePath)) return;
                using var proc = Process.Start(new ProcessStartInfo(exePath)
                {
                    UseShellExecute = true,
                    Verb = "runas"
                });
                if (proc != null)
                {
                    Application.Current.Shutdown();
                }
            }
            catch
            {
                // User cancelled UAC prompt
            }
        }

        private void BtnProfiles_Click(object sender, RoutedEventArgs e)
        {
            string summary = _browsers.Count > 0
                ? string.Join("\n", _browsers.Select(b => $"• {b.Name} ({b.BasePath})"))
                : "No supported browsers detected.";
            MessageBox.Show(
                $"Detected Browser Profiles (Cache Only — Logins & Bookmarks Stay Safe):\n\n{summary}",
                "WinSmooth Pro — Browser Profiles",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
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
            ChkStandbyMemory.IsChecked = true;
            ChkShaderThumb.IsChecked = false;
            ChkDnsFlush.IsChecked = true;
            ChkRecycleBin.IsChecked = false;
            UpdateSelectedCount();
        }
    }
}
