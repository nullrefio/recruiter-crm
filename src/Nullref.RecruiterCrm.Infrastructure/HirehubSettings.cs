namespace Nullref.RecruiterCrm.Infrastructure;

/// <summary>
/// Bound from the <c>Hirehub</c> configuration section. Points <c>Nullref.RecruiterCrm.Integrations.Hirehub</c> at the HireHub
/// Integration API, where a handed-off prospect becomes a candidate.
/// </summary>
/// <remarks>
/// <para>
/// <b>Off by default.</b> <see cref="Enabled"/> is the kill switch: until it is true and <see cref="ApiToken"/> is set, the
/// gateway sends nothing and a hand-off stays queued. The token (<c>hh_...</c>) is created for the integration client in HireHub
/// (Admin &gt; Integrations); it is never committed. A deployment supplies it as <c>Hirehub__ApiToken</c>.
/// </para>
/// <para>
/// <b>Difference from the reference app:</b> there the token can also be saved encrypted on an admin screen. This system has no such screen
/// or table, so the token comes from configuration only and the encrypted store (<c>ISecretProtector</c>) was not copied.
/// </para>
/// </remarks>
public class HirehubSettings
{
    public const string DefaultBaseUrl = "https://integration.hirehub.cc";

    /// <summary>HireHub accepts at most this many candidates in one <c>:batch</c> request.</summary>
    public const int MaxBatchSize = 250;

    public const int MaxAttemptsLimit = 20;

    /// <summary>The kill switch. While false nothing leaves the building.</summary>
    public bool Enabled { get; set; }

    /// <summary>The API host only: the client's paths already carry <c>/api/v1</c>.</summary>
    public string BaseUrl { get; set; } = DefaultBaseUrl;

    /// <summary>The integration client's API token (<c>hh_...</c>). Empty in every committed file.</summary>
    public string ApiToken { get; set; } = string.Empty;

    /// <summary>Hand-offs sent per <c>:batch</c> request; clamped to 1 to <see cref="MaxBatchSize"/>.</summary>
    public int SyncBatchSize { get; set; } = 100;

    /// <summary>How often, in minutes, the background job looks for queued hand-offs. Clamped to 1 to 60.</summary>
    public int SyncIntervalMinutes { get; set; } = 5;

    /// <summary>A failed hand-off is tried again until it has failed this many times. Clamped to 1 to <see cref="MaxAttemptsLimit"/>.</summary>
    public int MaxAttempts { get; set; } = 5;

    /// <summary>Minutes a failed hand-off waits before the next try.</summary>
    public int RetryDelayMinutes { get; set; } = 15;

    /// <summary>True when a call to HireHub can actually be made.</summary>
    public bool IsConfigured =>
        Enabled
        && !string.IsNullOrWhiteSpace(ApiToken)
        && Uri.TryCreate(BaseUrl, UriKind.Absolute, out _);

    public int EffectiveBatchSize => Math.Clamp(SyncBatchSize, 1, MaxBatchSize);

    public int EffectiveIntervalMinutes => Math.Clamp(SyncIntervalMinutes, 1, 60);

    public int EffectiveMaxAttempts => Math.Clamp(MaxAttempts, 1, MaxAttemptsLimit);

    public int EffectiveRetryDelayMinutes => Math.Clamp(RetryDelayMinutes, 0, 24 * 60);
}
