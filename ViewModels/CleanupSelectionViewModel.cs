using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using WinSmoothPro.Services;

namespace WinSmoothPro.ViewModels;

/// <summary>The cleanup options the user has switched on.</summary>
public sealed partial class CleanupSelectionViewModel : ObservableObject
{
    [ObservableProperty]
    public partial bool KillApps { get; set; } = true;

    [ObservableProperty]
    public partial bool NormalTemp { get; set; } = true;

    [ObservableProperty]
    public partial bool Browsers { get; set; } = true;

    [ObservableProperty]
    public partial bool AppCaches { get; set; } = true;

    [ObservableProperty]
    public partial bool QuickDns { get; set; } = true;

    [ObservableProperty]
    public partial bool QuickRam { get; set; }

    [ObservableProperty]
    public partial bool DetailedSystem { get; set; } = true;

    [ObservableProperty]
    public partial bool StandbyMemory { get; set; }

    [ObservableProperty]
    public partial bool ShaderThumb { get; set; }

    [ObservableProperty]
    public partial bool DnsFlush { get; set; } = true;

    [ObservableProperty]
    public partial bool RecycleBin { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStandardMode))]
    public partial bool IsAdvancedMode { get; set; }

    public bool IsStandardMode => !IsAdvancedMode;

    [ObservableProperty]
    public partial bool IsProtectedCachesAllowed { get; set; } = true;

    /// <summary>Stays off while the app does not run as Administrator.</summary>
    public bool ProtectedCaches { get; set => SetProperty(ref field, value && IsProtectedCachesAllowed); }

    public int SelectedCount => new[] { KillApps, NormalTemp, Browsers, AppCaches }
        .Concat(IsAdvancedMode
            ? new[] { DetailedSystem, ProtectedCaches, StandbyMemory, ShaderThumb, DnsFlush, RecycleBin }
            : new[] { QuickDns, QuickRam })
        .Count(selected => selected);

    public string SelectedCountText => $"{SelectedCount} selected";

    public void SelectAll()
    {
        KillApps = true;
        NormalTemp = true;
        Browsers = true;
        AppCaches = true;
        DetailedSystem = true;
        StandbyMemory = true;
        ShaderThumb = true;
        DnsFlush = true;
        RecycleBin = true;
    }

    public void ClearAll()
    {
        KillApps = false;
        NormalTemp = false;
        Browsers = false;
        AppCaches = false;
        DetailedSystem = false;
        ProtectedCaches = false;
        StandbyMemory = false;
        ShaderThumb = false;
        DnsFlush = false;
        RecycleBin = false;
    }

    public void ResetDefaults()
    {
        KillApps = true;
        NormalTemp = true;
        Browsers = true;
        AppCaches = true;
        DetailedSystem = true;
        ProtectedCaches = false;
        StandbyMemory = false;
        ShaderThumb = false;
        DnsFlush = true;
        RecycleBin = false;
    }

    public CleanupOptions BuildOptions(List<BrowserProfileInfo> browsers) => new(
        KillBackgroundApps: KillApps,
        CleanNormalTemp: NormalTemp,
        CleanBrowsers: Browsers,
        CleanDetailedSystem: IsAdvancedMode && DetailedSystem,
        CleanShaderAndThumbnails: IsAdvancedMode && ShaderThumb,
        FlushDns: IsAdvancedMode ? DnsFlush : QuickDns,
        EmptyRecycleBin: IsAdvancedMode && RecycleBin,
        RunStandbyMemoryCleaner: IsAdvancedMode && StandbyMemory,
        QuickRamTrimOnly: !IsAdvancedMode && QuickRam,
        Browsers: browsers,
        CleanProtectedCaches: IsAdvancedMode && ProtectedCaches,
        CleanAppCaches: AppCaches);

    partial void OnIsProtectedCachesAllowedChanged(bool value)
    {
        if (!value)
        {
            ProtectedCaches = false;
        }
    }

    // Every switch, and the mode, changes how many options are selected.
    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is not (nameof(SelectedCount) or nameof(SelectedCountText)))
        {
            OnPropertyChanged(nameof(SelectedCount));
            OnPropertyChanged(nameof(SelectedCountText));
        }
    }
}
