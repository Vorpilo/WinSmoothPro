using System.Threading;
using System.Threading.Tasks;
using WinSmoothPro.Services;

namespace WinSmoothPro.ViewModels;

public sealed class MainViewModel
{
    public MainViewModel()
    {
        SelectAllCommand = new RelayCommand(() => Selection.SelectAll(), () => true);
        ClearAllCommand = new RelayCommand(() => Selection.ClearAll(), () => true);
        ResetDefaultsCommand = new RelayCommand(() => Selection.ResetDefaults(), () => true);
    }

    public TelemetryViewModel Telemetry { get; } = new();

    public CleanupSelectionViewModel Selection { get; } = new();

    public OperationViewModel Operation { get; } = new();

    public RelayCommand? ScanCommand { get; set; }

    public RelayCommand? CleanCommand { get; set; }

    public RelayCommand? CancelCommand { get; set; }

    public RelayCommand SelectAllCommand { get; }

    public RelayCommand ClearAllCommand { get; }

    public RelayCommand ResetDefaultsCommand { get; }

    public static async Task<QuickStandbySummary> RunQuickStandbyAsync(CancellationToken cancellationToken)
    {
        bool includeStandby = !AppRuntime.IsStoreEdition;
        MemoryCleanResult result = await NativeMemoryEngine.CleanMemoryAsync(includeStandby, cancellationToken);
        return QuickStandbySummary.From(result, AppRuntime.IsStoreEdition);
    }
}
