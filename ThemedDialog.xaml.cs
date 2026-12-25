using System.Windows;
using System.Windows.Controls;
using WinSmoothPro.Services;

namespace WinSmoothPro;

public partial class ThemedDialog : Window
{
    private ThemedDialog(Window? owner, string title, string message, bool isWarning, bool isConfirm, bool defaultToNo = false)
    {
        InitializeComponent();
        Title = title;
        TxtHeading.Text = title;
        TxtBody.Text = message;

        if (owner is { IsLoaded: true })
        {
            Owner = owner;
        }
        else
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        if (isWarning)
        {
            IconBadge.SetResourceReference(Border.BackgroundProperty, "BadgeWarnBgBrush");
            IconBadge.SetResourceReference(Border.BorderBrushProperty, "BadgeWarnBorderBrush");
            TxtIcon.Text = "!";
            TxtIcon.SetResourceReference(TextBlock.ForegroundProperty, "BadgeWarnFgBrush");
        }

        if (isConfirm)
        {
            BtnPrimary.Content = "Yes";
            BtnSecondary.Content = "No";
            BtnSecondary.Visibility = Visibility.Visible;
            BtnPrimary.IsDefault = !defaultToNo;
            BtnSecondary.IsDefault = defaultToNo;
            if (defaultToNo)
            {
                // The highlighted button must be the one that Enter chooses.
                (BtnPrimary.Style, BtnSecondary.Style) = (BtnSecondary.Style, BtnPrimary.Style);
            }
        }
        else
        {
            BtnPrimary.Content = "OK";
            BtnPrimary.IsCancel = true;
        }

        SourceInitialized += (_, _) => WindowHelper.EnableDarkTitleBar(this);
    }

    private void BtnPrimary_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void BtnSecondary_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    /// <summary>Asks a Yes/No question. Set <paramref name="defaultToNo"/> when Yes can lose the user's work.</summary>
    public static bool Confirm(Window? owner, string title, string message, bool defaultToNo = false)
    {
        var dialog = new ThemedDialog(owner, title, message, isWarning: true, isConfirm: true, defaultToNo);
        return dialog.ShowDialog() == true;
    }

    public static void ShowInfo(Window? owner, string title, string message)
    {
        var dialog = new ThemedDialog(owner, title, message, isWarning: false, isConfirm: false);
        _ = dialog.ShowDialog();
    }

    public static void ShowWarning(Window? owner, string title, string message)
    {
        var dialog = new ThemedDialog(owner, title, message, isWarning: true, isConfirm: false);
        _ = dialog.ShowDialog();
    }
}
