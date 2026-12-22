using System;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using WinSmoothPro.Services;

namespace WinSmoothPro;

public partial class RunLogWindow : Window
{
    private const string EmptyLogText = "No run activity recorded yet.";
    private const string EmptyDiagnosticsText = "No developer diagnostics recorded yet.";

    private readonly Action? _onClear;

    public RunLogWindow(string log, string diagnostics, Action? onClear = null)
    {
        InitializeComponent();
        _onClear = onClear;
        UpdateContent(log, diagnostics);
        SourceInitialized += (_, _) => WindowHelper.EnableDarkTitleBar(this);
    }

    public void UpdateContent(string log, string diagnostics)
    {
        TxtLog.Text = string.IsNullOrWhiteSpace(log) ? EmptyLogText : log;
        TxtDiagnostics.Text = string.IsNullOrWhiteSpace(diagnostics) ? EmptyDiagnosticsText : diagnostics;
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(BuildExportText());
        }
        catch
        {
            ShowSafeNotice("Could not copy the log to the clipboard. Another app may be using it.");
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dialog = new SaveFileDialog { Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*", FileName = "winsmooth-run-log.txt" };
            if (dialog.ShowDialog(this) == true)
            {
                File.WriteAllText(dialog.FileName, BuildExportText());
            }
        }
        catch
        {
            ShowSafeNotice("Could not save the log file. Please choose another location and try again.");
        }
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _onClear?.Invoke();
            TxtLog.Text = EmptyLogText;
            TxtDiagnostics.Text = EmptyDiagnosticsText;
        }
        catch
        {
            // Never allow clearing the log window to throw.
        }
    }

    private string BuildExportText() => $"RUN LOG\n{TxtLog.Text}\nDEVELOPER DIAGNOSTICS\n{TxtDiagnostics.Text}";

    private void ShowSafeNotice(string message)
    {
        try
        {
            ThemedDialog.ShowWarning(this, "WinSmooth Pro v1.2.0", message);
        }
        catch
        {
            // Never allow a UI notice in RunLogWindow to throw.
        }
    }
}
