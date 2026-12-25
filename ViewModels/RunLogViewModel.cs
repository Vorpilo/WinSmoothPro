using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinSmoothPro.Services;

namespace WinSmoothPro.ViewModels;

/// <summary>The run log and the developer diagnostics. Both stay in memory and hide the Windows account name.</summary>
public sealed partial class RunLogViewModel : ObservableObject
{
    private readonly BoundedLogBuffer _log = new(500);
    private readonly BoundedLogBuffer _diagnostics = new(500);

    public string Text => _log.Count == 0 ? "No run activity recorded yet." : _log.ToString();

    public string Diagnostics => _diagnostics.Count == 0 ? "No developer diagnostics recorded yet." : _diagnostics.ToString();

    public string ExportText => $"RUN LOG\n{Text}\nDEVELOPER DIAGNOSTICS\n{Diagnostics}";

    public void Add(string message)
    {
        _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] {DiagnosticLog.Redact(message)}");
        OnPropertyChanged(nameof(Text));
    }

    public void AddDiagnostic(string operation, string status, string detail, TimeSpan? duration = null, int retryCount = 0, string? remediation = null)
    {
        _diagnostics.AppendLine(DiagnosticLog.Event(operation, status, detail, duration, retryCount, remediation));
        OnPropertyChanged(nameof(Diagnostics));
    }

    [RelayCommand]
    private void Clear()
    {
        _log.Clear();
        _diagnostics.Clear();
        OnPropertyChanged(nameof(Text));
        OnPropertyChanged(nameof(Diagnostics));
    }
}
