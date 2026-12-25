using System;
using System.Threading.Tasks;

namespace WinSmoothPro.Services;

/// <summary>What the view models need from the window. Tests use a stand-in, so no window has to open.</summary>
public interface IWindowService
{
    /// <summary>Asks a Yes/No question. Set <paramref name="defaultToNo"/> when Yes can lose the user's work.</summary>
    bool Confirm(string title, string message, bool defaultToNo = false);

    void ShowInfo(string title, string message);

    void ShowWarning(string title, string message);

    /// <summary>Runs a question on the window's own thread, so a background task can ask it.</summary>
    Task<bool> AskFromBackgroundAsync(Func<bool> question);

    void CloseApp();
}
