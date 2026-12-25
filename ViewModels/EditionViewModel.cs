namespace WinSmoothPro.ViewModels;

/// <summary>Texts and limits that depend on the edition and on Administrator rights.</summary>
public sealed class EditionViewModel(bool isStoreEdition, bool isAdministrator)
{
    public bool IsDesktopEdition => !isStoreEdition;

    public bool CanElevate => !isStoreEdition && !isAdministrator;

    public bool IsProtectedCachesAllowed => !isStoreEdition && isAdministrator;

    public string BadgeText => isStoreEdition ? "Store Edition" : isAdministrator ? "Administrator Mode" : "Standard User (Elevate)";

    public string? BadgeToolTip => isStoreEdition ? "Microsoft Store edition runs with standard user privileges." : null;

    public string AdvancedDescription => isStoreEdition
        ? "Extended cleanup with working-set memory trimming and shader cache tools"
        : "Full system control with Standby Memory Cleaner & deep OS cleaning";

    public string ProtectedCachesDescription => isAdministrator
        ? "Optional. Apps may start slower for a while, and updates may download again. Do not use during an update."
        : "Requires Administrator mode.";

    public string MemoryCleanerTitle => isStoreEdition ? "Working Set Memory Cleaner" : "Standby Memory Cleaner";

    public string MemoryCleanerDescription => isStoreEdition
        ? "Trims idle process working sets cleanly (kernel Standby List purge is disabled in Store mode)."
        : "Trims idle working sets; Administrator mode also purges the kernel Standby List.";

    public string QuickMemoryText => isStoreEdition ? "Trim Idle Working Sets (1-Click)" : "Instant Standby Memory Clean (1-Click)";

    public string QuickMemoryStep => isStoreEdition ? "Trimming idle working sets..." : "Running Standby Memory Cleaner...";
}
