using System;
using System.Windows;

namespace WinSmoothPro
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            DispatcherUnhandledException += (_, args) =>
            {
                MessageBox.Show(
                    $"An unexpected error occurred:\n{args.Exception.Message}",
                    "WinSmooth Pro v1.0.0",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                args.Handled = true;
            };
        }
    }
}
