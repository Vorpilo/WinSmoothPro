using CommunityToolkit.Mvvm.ComponentModel;

namespace WinSmoothPro.ViewModels;

/// <summary>Tells the window which parts to reduce, so that everything fits on a small or strongly scaled screen.</summary>
public sealed partial class LayoutViewModel : ObservableObject
{
    // Full HD at 150% leaves about 672 units above the taskbar.
    private const double LowHeight = 700;
    private const double NarrowWidth = 1060;

    [ObservableProperty]
    public partial bool IsLow { get; private set; }

    [ObservableProperty]
    public partial bool IsNarrow { get; private set; }

    public void Update(double width, double height)
    {
        IsNarrow = width < NarrowWidth;
        IsLow = height < LowHeight;
    }
}
