using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace WinSmoothPro.ViewModels;

public sealed class OperationViewModel : INotifyPropertyChanged
{
    private double _progressValue;
    private bool _isIndeterminate;
    private string _percentText = "0%";
    private string _stepText = "Working...";
    private bool _canCancel;

    public event PropertyChangedEventHandler? PropertyChanged;

    public double ProgressValue { get => _progressValue; private set => Set(ref _progressValue, value); }
    public bool IsIndeterminate { get => _isIndeterminate; set => Set(ref _isIndeterminate, value); }
    public string PercentText { get => _percentText; set => Set(ref _percentText, value); }
    public string StepText { get => _stepText; set => Set(ref _stepText, value); }
    public bool CanCancel { get => _canCancel; set => Set(ref _canCancel, value); }

    public void Report(int percent, string step)
    {
        ProgressValue = percent;
        PercentText = $"{percent}%";
        StepText = step;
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
