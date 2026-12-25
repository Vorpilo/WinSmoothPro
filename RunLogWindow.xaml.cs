using System.IO;
using System.Windows;
using Microsoft.Win32;
using WinSmoothPro.Services;
using WinSmoothPro.ViewModels;

namespace WinSmoothPro;

public partial class RunLogWindow : Window
{
    private readonly RunLogViewModel _log;

    public RunLogWindow(RunLogViewModel log)
    {
        InitializeComponent();
        _log = log;
        DataContext = log;
        SourceInitialized += (_, _) => WindowHelper.EnableDarkTitleBar(this);
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(_log.ExportText);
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
                File.WriteAllText(dialog.FileName, _log.ExportText);
            }
        }
        catch
        {
            ShowSafeNotice("Could not save the log file. Please choose another location and try again.");
        }
    }

    private void ShowSafeNotice(string message)
    {
        try
        {
            ThemedDialog.ShowWarning(this, AppInfo.DisplayName, message);
        }
        catch
        {
            // Never allow a UI notice in RunLogWindow to throw.
        }
    }
}
