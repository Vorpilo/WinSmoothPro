using CommunityToolkit.Mvvm.ComponentModel;

namespace WinSmoothPro.ViewModels;

/// <summary>Status and progress of the running scan, cleanup or update.</summary>
public sealed partial class OperationViewModel : ObservableObject
{
    [ObservableProperty]
    public partial bool IsBusy { get; private set; }

    /// <summary>True while the review question is open.</summary>
    [ObservableProperty]
    public partial bool IsConfirming { get; set; }

    /// <summary>True from the first operation on, which gives the status dot its color.</summary>
    [ObservableProperty]
    public partial bool HasRun { get; private set; }

    [ObservableProperty]
    public partial string StatusText { get; private set; } = "Idle";

    [ObservableProperty]
    public partial double ProgressValue { get; private set; }

    [ObservableProperty]
    public partial bool IsIndeterminate { get; private set; }

    [ObservableProperty]
    public partial string PercentText { get; private set; } = "0%";

    [ObservableProperty]
    public partial string StepText { get; private set; } = "Working...";

    [ObservableProperty]
    public partial bool CanCancel { get; private set; }

    public bool IsFree => !IsBusy && !IsConfirming;

    /// <summary>Starts with a percentage, or with a moving bar when <paramref name="hasPercent"/> is false.</summary>
    public void Begin(string status, string step, bool hasPercent, bool canCancel)
    {
        Report(0, step);
        if (!hasPercent)
        {
            PercentText = string.Empty;
        }

        IsIndeterminate = !hasPercent;
        StatusText = status;
        CanCancel = canCancel;
        HasRun = true;
        IsBusy = true;
    }

    public void Report(int percent, string step)
    {
        ProgressValue = percent;
        PercentText = $"{percent}%";
        StepText = step;
    }

    public void ShowCancelling()
    {
        CanCancel = false;
        StepText = "Cancelling...";
    }

    public void End()
    {
        IsIndeterminate = false;
        CanCancel = false;
        StatusText = "Ready";
        IsBusy = false;
    }
}
