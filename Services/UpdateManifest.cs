using System;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace WinSmoothPro.Services;

public sealed record UpdateInfo(Version Version, string FileName, string Sha256, long Size)
{
    public Uri DownloadUri => new($"https://github.com/Vorpilo/WinSmoothPro/releases/download/v{Version}/{FileName}");
}

public static class UpdateManifest
{
    private const long MaxDownloadBytes = 300L * 1024 * 1024;

    /// <summary>Returns the newer version for this edition, or null when there is none.</summary>
    public static UpdateInfo? Read(byte[] manifest, string signature, string publicKeyPem, string edition, Version currentVersion)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(signature);

        using var key = ECDsa.Create();
        key.ImportFromPem(publicKeyPem);
        if (!key.VerifyData(manifest, Convert.FromBase64String(signature.Trim()), HashAlgorithmName.SHA256))
        {
            throw new CryptographicException("The update list signature is not valid.");
        }

        using JsonDocument document = JsonDocument.Parse(manifest);
        JsonElement root = document.RootElement;
        if (!Version.TryParse(root.GetProperty("version").GetString(), out Version? version) || version.Build < 0 || version.Revision >= 0)
        {
            throw new InvalidDataException("The update list has no valid version.");
        }

        if (version <= currentVersion)
        {
            return null;
        }

        JsonElement file = root.GetProperty("files").GetProperty(edition);
        string? name = file.GetProperty("name").GetString();
        string? sha256 = file.GetProperty("sha256").GetString();
        long size = file.GetProperty("size").GetInt64();

        if (name is null || !IsExpectedName(name, version, edition) || sha256 is not { Length: 64 } || size <= 0 || size > MaxDownloadBytes)
        {
            throw new InvalidDataException("The update list entry is not valid.");
        }

        return new UpdateInfo(version, name, sha256, size);
    }

    // v1.4.x releases list the long name, because v1.3.x accepts nothing else. Later releases list the short one.
    private static bool IsExpectedName(string name, Version version, string edition) =>
        name.Equals($"WinSmooth-{edition}.exe", StringComparison.OrdinalIgnoreCase) ||
        name == $"WinSmoothPro-v{version}-win-x64-{edition}.exe";
}
