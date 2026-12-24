using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using WinSmoothPro.Services;

namespace WinSmoothPro.ViewModels;

public sealed class CleanupSelectionViewModel : INotifyPropertyChanged
{
    private bool _killApps = true;
    private bool _normalTemp = true;
    private bool _browsers = true;
    private bool _appCaches = true;
    private bool _quickDns = true;
    private bool _quickRam;
    private bool _detailedSystem = true;
    private bool _protectedCaches;
    private bool _standbyMemory;
    private bool _shaderThumb;
    private bool _dnsFlush = true;
    private bool _recycleBin;
    private bool _isAdvancedMode;
    private bool _isProtectedCachesAllowed = true;

    public event PropertyChangedEventHandler? PropertyChanged;

    public bool KillApps { get => _killApps; set => Set(ref _killApps, value); }
    public bool NormalTemp { get => _normalTemp; set => Set(ref _normalTemp, value); }
    public bool Browsers { get => _browsers; set => Set(ref _browsers, value); }
    public bool AppCaches { get => _appCaches; set => Set(ref _appCaches, value); }
    public bool QuickDns { get => _quickDns; set => Set(ref _quickDns, value); }
    public bool QuickRam { get => _quickRam; set => Set(ref _quickRam, value); }
    public bool DetailedSystem { get => _detailedSystem; set => Set(ref _detailedSystem, value); }
    public bool StandbyMemory { get => _standbyMemory; set => Set(ref _standbyMemory, value); }
    public bool ShaderThumb { get => _shaderThumb; set => Set(ref _shaderThumb, value); }
    public bool DnsFlush { get => _dnsFlush; set => Set(ref _dnsFlush, value); }
    public bool RecycleBin { get => _recycleBin; set => Set(ref _recycleBin, value); }

    public bool ProtectedCaches { get => _protectedCaches; set => Set(ref _protectedCaches, value && _isProtectedCachesAllowed); }

    public bool IsAdvancedMode { get => _isAdvancedMode; set => Set(ref _isAdvancedMode, value); }

    public bool IsProtectedCachesAllowed
    {
        get => _isProtectedCachesAllowed;
        set
        {
            Set(ref _isProtectedCachesAllowed, value);
            if (!value)
            {
                ProtectedCaches = false;
            }
        }
    }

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

    private void Set(ref bool field, bool value, [CallerMemberName] string? name = null)
    {
        if (field != value)
        {
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedCount)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedCountText)));
        }
    }
}
