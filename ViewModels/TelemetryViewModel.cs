using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using WinSmoothPro.Services;

namespace WinSmoothPro.ViewModels;

public sealed class TelemetryViewModel : INotifyPropertyChanged
{
    private string _ramPercentText = "0%";
    private string _ramFreeText = "Measuring RAM...";
    private Geometry _ramArc = Geometry.Empty;
    private bool _isRamHigh;
    private string _diskPercentText = "0%";
    private string _diskFreeText = "Measuring...";
    private string _diskLabel = "System Disk";
    private string _driveCode = "C:";
    private Geometry _diskArc = Geometry.Empty;
    private bool _isDiskHigh;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string RamPercentText { get => _ramPercentText; private set => Set(ref _ramPercentText, value); }
    public string RamFreeText { get => _ramFreeText; private set => Set(ref _ramFreeText, value); }
    public Geometry RamArc { get => _ramArc; private set => Set(ref _ramArc, value); }
    public bool IsRamHigh { get => _isRamHigh; private set => Set(ref _isRamHigh, value); }
    public string DiskPercentText { get => _diskPercentText; private set => Set(ref _diskPercentText, value); }
    public string DiskFreeText { get => _diskFreeText; private set => Set(ref _diskFreeText, value); }
    public string DiskLabel { get => _diskLabel; private set => Set(ref _diskLabel, value); }
    public string DriveCode { get => _driveCode; private set => Set(ref _driveCode, value); }
    public Geometry DiskArc { get => _diskArc; private set => Set(ref _diskArc, value); }
    public bool IsDiskHigh { get => _isDiskHigh; private set => Set(ref _isDiskHigh, value); }

    public void Update(TelemetrySnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        int ramPct = (int)Math.Min(snapshot.RamLoadPercent, 100u);
        string ramText = $"{ramPct}%";
        if (ramText != RamPercentText)
        {
            RamPercentText = ramText;
            RamArc = RingGeometryHelper.CreateArc(ramPct);
            IsRamHigh = ramPct >= 85;
        }

        RamFreeText = $"{SystemTelemetry.FormatBytes(snapshot.AvailableRamBytes)} free of {SystemTelemetry.FormatBytes(snapshot.TotalRamBytes)}";

        int diskPct = (int)Math.Round(Math.Clamp(snapshot.DiskUsedPercent, 0.0, 100.0));
        string diskText = $"{diskPct}%";
        if (diskText != DiskPercentText)
        {
            DiskPercentText = diskText;
            DiskArc = RingGeometryHelper.CreateArc(snapshot.DiskUsedPercent);
            IsDiskHigh = diskPct >= 85;
        }

        DriveCode = snapshot.DriveLabel;
        DiskLabel = $"System Disk ({snapshot.DriveLabel})";
        DiskFreeText = $"{SystemTelemetry.FormatBytes(snapshot.FreeDiskBytes)} free";
    }

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (!Equals(field, value))
        {
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }
}
