using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace WinSmoothPro.Services;

public static class UpdateService
{
    private const string LatestDownload = "https://github.com/Vorpilo/WinSmoothPro/releases/latest/download/";
    private const string PublicKeyResource = "WinSmoothPro.update-public.pem";
    private const int MaxListBytes = 64 * 1024;

    private static readonly HttpClient ListClient = new() { Timeout = TimeSpan.FromSeconds(20), MaxResponseContentBufferSize = MaxListBytes };
    private static readonly HttpClient FileClient = new() { Timeout = TimeSpan.FromMinutes(10) };

    public static Uri ReleasesPage { get; } = new("https://github.com/Vorpilo/WinSmoothPro/releases/latest");

    /// <summary>"lite" or "portable" for release builds; null for Store and local builds.</summary>
    public static string? Edition { get; } = typeof(UpdateService).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .FirstOrDefault(attribute => attribute.Key == "UpdateEdition")?.Value;

    public static bool IsSupported => !AppRuntime.IsStoreEdition && Edition is "lite" or "portable";

    public static async Task<UpdateInfo?> CheckAsync(CancellationToken cancellationToken = default)
    {
        byte[] manifest = await ListClient.GetByteArrayAsync(new Uri(LatestDownload + "update.json"), cancellationToken);
        string signature = await ListClient.GetStringAsync(new Uri(LatestDownload + "update.json.sig"), cancellationToken);
        Version assembly = typeof(UpdateService).Assembly.GetName().Version!;
        var current = new Version(assembly.Major, assembly.Minor, assembly.Build);
        return UpdateManifest.Read(manifest, signature, ReadPublicKey(), Edition!, current);
    }

    /// <summary>Downloads, verifies and swaps the EXE. The caller restarts from the same path.</summary>
    public static async Task InstallAsync(UpdateInfo update, string exePath, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(update);
        string newPath = exePath + ".new";
        try
        {
            await DownloadAsync(update, newPath, cancellationToken);
            await VerifyFileAsync(update, newPath, cancellationToken);
            Replace(exePath, newPath);
        }
        finally
        {
            TryDelete(newPath);
        }
    }

    public static async Task VerifyFileAsync(UpdateInfo update, string path, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(update);
        await using FileStream stream = File.OpenRead(path);
        string hash = Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken));
        if (stream.Length != update.Size || !string.Equals(hash, update.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("The downloaded file does not match the signed update list.");
        }
    }

    public static void Replace(string currentPath, string newPath)
    {
        string oldPath = currentPath + ".old";
        File.Delete(oldPath);
        File.Move(currentPath, oldPath);
        try
        {
            File.Move(newPath, currentPath);
        }
        catch
        {
            File.Move(oldPath, currentPath);
            throw;
        }
    }

    /// <summary>Removes the previous version, and a download that was interrupted.</summary>
    public static void RemoveLeftovers()
    {
        if (Environment.ProcessPath is string exePath)
        {
            TryDelete(exePath + ".old");
            TryDelete(exePath + ".new");
        }
    }

    private static async Task DownloadAsync(UpdateInfo update, string path, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await FileClient.GetAsync(update.DownloadUri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        await using Stream source = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using FileStream target = File.Create(path);
        var buffer = new byte[81920];
        long total = 0;
        int read;
        while ((read = await source.ReadAsync(buffer, cancellationToken)) > 0)
        {
            total += read;
            if (total > update.Size)
            {
                throw new InvalidDataException("The download is larger than the signed update list allows.");
            }

            await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }
    }

    private static string ReadPublicKey()
    {
        using Stream stream = typeof(UpdateService).Assembly.GetManifestResourceStream(PublicKeyResource)
            ?? throw new InvalidOperationException("The update public key is missing from this build.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Could not delete {path}: {ex.Message}");
        }
    }
}
