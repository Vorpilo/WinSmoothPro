using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinSmoothPro.Services;

namespace WinSmoothPro.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    public TelemetryViewModel Telemetry { get; } = new();

    public CleanupSelectionViewModel Selection { get; } = new();

    public OperationViewModel Operation { get; } = new();

    public LayoutViewModel Layout { get; } = new();

    public RelayCommand? ScanCommand { get; set; }

    public RelayCommand? CleanCommand { get; set; }

    public RelayCommand? CancelCommand { get; set; }

    [RelayCommand]
    private void SelectAll() => Selection.SelectAll();

    [RelayCommand]
    private void ClearAll() => Selection.ClearAll();

    [RelayCommand]
    private void ResetDefaults() => Selection.ResetDefaults();

    public static async Task<QuickStandbySummary> RunQuickStandbyAsync(CancellationToken cancellationToken)
    {
        bool includeStandby = !AppRuntime.IsStoreEdition;
        MemoryCleanResult result = await NativeMemoryEngine.CleanMemoryAsync(includeStandby, cancellationToken);
        return QuickStandbySummary.From(result, AppRuntime.IsStoreEdition);
    }
}
