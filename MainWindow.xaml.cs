using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using WinSmoothPro.Services;
using WinSmoothPro.ViewModels;

namespace WinSmoothPro;

/// <summary>Handles only the window itself: size, theme, timer and the log window. The logic is in the view models.</summary>
public partial class MainWindow : Window
{
    private static readonly Geometry SunIconGeometry = Geometry.Parse(
        "M12,7 A5,5 0 1,0 12,17 A5,5 0 1,0 12,7 Z M12,2 V4 M12,20 V22 M4.9,4.9 L6.3,6.3 M17.7,17.7 L19.1,19.1 M2,12 H4 M20,12 H22 M4.9,19.1 L6.3,17.7 M17.7,6.3 L19.1,4.9");
    private static readonly Geometry MoonIconGeometry = Geometry.Parse(
        "M20.5,14.5 A8.5,8.5 0 1,1 9.5,3.5 A6.8,6.8 0 0,0 20.5,14.5 Z");

    private readonly MainViewModel _viewModel;
    private readonly DispatcherTimer _telemetryTimer;
    private RunLogWindow? _runLogWindow;

    public MainWindow()
    {
        InitializeComponent();
        FitToScreen();
        _viewModel = new MainViewModel(new WindowService(this));
        DataContext = _viewModel;
        ShowThemeButton();

        _telemetryTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _telemetryTimer.Tick += (_, _) => _viewModel.RefreshTelemetry();
        _telemetryTimer.Start();

        ThemeManager.ThemeChanged += OnThemeChanged;
        SizeChanged += (_, e) => _viewModel.Layout.Update(e.NewSize.Width, e.NewSize.Height);
        SourceInitialized += (_, _) => WindowHelper.EnableDarkTitleBar(this);
        ContentRendered += async (_, _) => await _viewModel.Update.CheckOnStartupAsync();
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        if (WindowState == WindowState.Minimized)
        {
            _telemetryTimer.Stop();
        }
        else if (!_telemetryTimer.IsEnabled)
        {
            _viewModel.RefreshTelemetry();
            _telemetryTimer.Start();
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        ThemeManager.ThemeChanged -= OnThemeChanged;
        _telemetryTimer.Stop();
        _viewModel.Stop();
        _runLogWindow?.Close();
        base.OnClosed(e);
    }

    // A small or strongly scaled screen can be lower than the normal window, which would hide the buttons.
    private void FitToScreen()
    {
        Rect screen = SystemParameters.WorkArea;
        MinWidth = Math.Min(MinWidth, screen.Width);
        MinHeight = Math.Min(MinHeight, screen.Height);
        Width = Math.Min(Width, screen.Width);
        Height = Math.Min(Height, screen.Height);
    }

    private void OnThemeChanged(AppTheme theme) => ShowThemeButton();

    // The button offers the other theme.
    private void ShowThemeButton()
    {
        string other = ThemeManager.IsDark ? "Light" : "Dark";
        TxtThemeLabel.Text = other;
        IconThemeGlyph.Data = ThemeManager.IsDark ? SunIconGeometry : MoonIconGeometry;
        BtnThemeToggle.ToolTip = $"Switch to {other} theme";
    }

    private void BtnThemeToggle_Click(object sender, RoutedEventArgs e) => ThemeManager.ToggleTheme();

    private void BtnViewLog_Click(object sender, RoutedEventArgs e)
    {
        if (_runLogWindow is not null)
        {
            if (_runLogWindow.WindowState == WindowState.Minimized)
            {
                _runLogWindow.WindowState = WindowState.Normal;
            }

            _runLogWindow.Activate();
            return;
        }

        _runLogWindow = new RunLogWindow(_viewModel.Log) { Owner = this };
        _runLogWindow.Closed += (_, _) => _runLogWindow = null;
        _runLogWindow.Show();
    }
}
