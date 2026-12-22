using System.Text.RegularExpressions;

namespace WinSmoothPro.Services;

public static partial class DiagnosticLog
{
    [GeneratedRegex(@"([A-Za-z]:\\Users\\)[^\\]+", RegexOptions.IgnoreCase)]
    private static partial Regex UserPathRegex();

    public static string Redact(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return value;
        return UserPathRegex().Replace(value, "$1<user>");
    }

    public static string Event(string operation, string status, string detail, TimeSpan? duration = null, int retryCount = 0, string? remediation = null)
    {
        string id = Guid.NewGuid().ToString("N")[..12];
        string durationText = duration.HasValue ? $" duration_ms={duration.Value.TotalMilliseconds:0}" : string.Empty;
        string remedy = string.IsNullOrWhiteSpace(remediation) ? string.Empty : $" remediation=\"{Redact(remediation)}\"";
        return $"[diagnostic] correlation_id={id} operation=\"{Redact(operation)}\" status=\"{Redact(status)}\" retries={retryCount}{durationText} detail=\"{Redact(detail)}\"{remedy}";
    }
}
