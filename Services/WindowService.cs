using System;
using System.Threading.Tasks;
using System.Windows;

namespace WinSmoothPro.Services;

/// <summary>Shows the themed dialogs on top of the main window.</summary>
public sealed class WindowService(Window owner) : IWindowService
{
    public bool Confirm(string title, string message, bool defaultToNo = false) =>
        ThemedDialog.Confirm(owner, title, message, defaultToNo);

    public void ShowInfo(string title, string message) => ThemedDialog.ShowInfo(owner, title, message);

    public void ShowWarning(string title, string message) => ThemedDialog.ShowWarning(owner, title, message);

    public Task<bool> AskFromBackgroundAsync(Func<bool> question) => owner.Dispatcher.InvokeAsync(question).Task;

    public void CloseApp() => Application.Current.Shutdown();
}
