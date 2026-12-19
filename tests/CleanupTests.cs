using System.IO;
using WinSmoothPro.Services;
using Xunit;

namespace WinSmoothPro.Tests;

public sealed class CleanupTests
{
    [Fact]
    public void RepeatedTempFolderCountsOnce()
    {
        var folders = CleanupEngine.UniqueFolders([@"C:\Windows\Temp\", @"C:\WINDOWS\Temp", @"D:\Temp"]);
        Assert.Equal(new[] { @"C:\Windows\Temp", @"D:\Temp" }, folders);
    }

    [Fact]
    public async Task ScanCountsEachCacheOnceAndLeavesTheFilesAlone()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            string cache = root.CreateSubdirectory("Default/Cache").FullName;
            string sample = Path.Combine(cache, "sample.bin");
            File.WriteAllBytes(sample, [1, 2, 3]);
            File.WriteAllBytes(Path.Combine(root.FullName, "Default", "Cookies"), [4, 5]);
            var browser = new BrowserProfileInfo { BasePath = root.FullName };
            var options = new CleanupOptions(false, false, true, false, false, false, false, false, false,
                [browser, browser]);

            var report = await CleanupEngine.ScanAsync(options);
            Assert.Equal(3L, report.BrowserCacheBytes);
            Assert.Equal(3L, report.TotalBytes);
            Assert.True(File.Exists(sample));

            browser.Enabled = false;
            Assert.Equal(0L, (await CleanupEngine.ScanAsync(options)).TotalBytes);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }
}
