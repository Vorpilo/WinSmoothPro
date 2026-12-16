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
                var root = args.Exception.InnerException ?? args.Exception;
                MessageBox.Show(
                    $"An unexpected error occurred:\n{root.Message}",
                    "WinSmooth Pro v1.0.3",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                args.Handled = true;
            };
        }
    }
}
