using System;
using System.Windows;
using WinSmoothPro.Services;

namespace WinSmoothPro;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ThemeManager.ApplyTheme(ThemeManager.LoadSavedTheme(), persist: false);
        DispatcherUnhandledException += (_, args) =>
        {
            args.Handled = true;
            try
            {
                string message = FormatUnexpectedErrorMessage(args.Exception);
                Window? owner = MainWindow is { IsLoaded: true } ? MainWindow : null;
                ThemedDialog.ShowWarning(owner, "WinSmooth Pro v1.2.0", message);
            }
            catch
            {
                // Never allow the global error handler itself to throw.
            }
        };
    }

    public static string FormatUnexpectedErrorMessage(Exception? exception)
    {
        Exception? root = exception?.GetBaseException() ?? exception;
        string detail = string.IsNullOrWhiteSpace(root?.Message)
            ? "An unknown error occurred."
            : root.Message;
        return $"An unexpected error occurred:\n{detail}";
    }
}
