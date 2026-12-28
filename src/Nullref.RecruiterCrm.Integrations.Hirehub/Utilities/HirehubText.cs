namespace Nullref.RecruiterCrm.Integrations.Hirehub.Utilities;

/// <summary>Text and time helpers for the mapper. HireHub takes UTC instants and length-capped strings.</summary>
public static class HirehubText
{
    /// <summary>The value trimmed and cut to <paramref name="max"/> characters, or null when nothing is left.</summary>
    public static string? Clip(string? value, int max)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed)) return null;
        return trimmed.Length <= max ? trimmed : trimmed[..max].TrimEnd();
    }

    /// <summary>A database timestamp as the UTC instant HireHub expects.</summary>
    public static DateTimeOffset ToUtc(DateTime value)
    {
        var utc = value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : DateTime.SpecifyKind(value, DateTimeKind.Utc);
        return new DateTimeOffset(utc);
    }

    public static DateTime Latest(params DateTime[] values) => values.Length == 0 ? DateTime.MinValue : values.Max();
}
