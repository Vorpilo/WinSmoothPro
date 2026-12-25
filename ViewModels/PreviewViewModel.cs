using CommunityToolkit.Mvvm.ComponentModel;

namespace WinSmoothPro.ViewModels;

/// <summary>The result shown below "Cleanup preview".</summary>
public sealed partial class PreviewViewModel : ObservableObject
{
    [ObservableProperty]
    public partial string Title { get; private set; } = "Ready to scan";

    [ObservableProperty]
    public partial string Description { get; private set; } = "Scanning measures reclaimable space without deleting files or closing apps.";

    [ObservableProperty]
    public partial string Details { get; private set; } =
        "1. Toggle cleanup and memory options on the left.\n" +
        "2. Run Scan selected to inspect reclaimable space.\n" +
        "3. Review and clean safely with full run logging.";

    public void Show(string title, string description, string details)
    {
        Title = title;
        Description = description;
        Details = details;
    }
}
