using System;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using WinSmoothPro.Services;

namespace WinSmoothPro.ViewModels;

/// <summary>Live memory and system disk values for the two gauges.</summary>
public sealed partial class TelemetryViewModel : ObservableObject
{
    [ObservableProperty]
    public partial string RamPercentText { get; private set; } = "0%";

    [ObservableProperty]
    public partial string RamFreeText { get; private set; } = "Measuring RAM...";

    [ObservableProperty]
    public partial Geometry RamArc { get; private set; } = Geometry.Empty;

    [ObservableProperty]
    public partial bool IsRamHigh { get; private set; }

    [ObservableProperty]
    public partial string DiskPercentText { get; private set; } = "0%";

    [ObservableProperty]
    public partial string DiskFreeText { get; private set; } = "Measuring...";

    [ObservableProperty]
    public partial string DiskLabel { get; private set; } = "System Disk";

    [ObservableProperty]
    public partial string DriveCode { get; private set; } = "C:";

    [ObservableProperty]
    public partial Geometry DiskArc { get; private set; } = Geometry.Empty;

    [ObservableProperty]
    public partial bool IsDiskHigh { get; private set; }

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
}
