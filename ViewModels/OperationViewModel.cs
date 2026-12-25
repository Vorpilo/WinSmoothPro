using CommunityToolkit.Mvvm.ComponentModel;

namespace WinSmoothPro.ViewModels;

/// <summary>Progress of the running scan, cleanup or update.</summary>
public sealed partial class OperationViewModel : ObservableObject
{
    [ObservableProperty]
    public partial double ProgressValue { get; private set; }

    [ObservableProperty]
    public partial bool IsIndeterminate { get; set; }

    [ObservableProperty]
    public partial string PercentText { get; set; } = "0%";

    [ObservableProperty]
    public partial string StepText { get; set; } = "Working...";

    [ObservableProperty]
    public partial bool CanCancel { get; set; }

    public void Report(int percent, string step)
    {
        ProgressValue = percent;
        PercentText = $"{percent}%";
        StepText = step;
    }
}
