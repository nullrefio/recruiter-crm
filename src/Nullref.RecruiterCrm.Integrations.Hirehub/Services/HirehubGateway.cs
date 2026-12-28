namespace Nullref.RecruiterCrm.Integrations.Hirehub.Services;

/// <summary>
/// The only door to HireHub. Takes candidates already mapped, returns one result per candidate in order, and <b>never throws</b>.
/// Everything above it (the sync, the tests) sees this interface, never the generated client.
/// </summary>
public interface IHirehubGateway
{
    /// <summary>
    /// Upserts <paramref name="candidates"/> as ONE <c>POST /candidates:batch</c> (HireHub has no single-item write; a push of one
    /// is a batch of one). At most <see cref="HirehubSettings.MaxBatchSize"/> in a call. Off, unconfigured: every result is Skipped
    /// and nothing is sent. A request that fails as a whole fails every candidate in it with the same reason.
    /// </summary>
    Task<IReadOnlyList<HirehubPushResult>> PushCandidates(IReadOnlyList<HirehubCandidate> candidates);
}

[ScopedLifetime]
public sealed class HirehubGateway : LoggerContainer, IHirehubGateway
{
    private static readonly HashSet<string> s_fatalCodes =
    [
        "token_not_bound_to_client",
        "integration_client_inactive",
        "too_many_failed_authentications",
        "rate_limit_exceeded",
    ];

    private readonly HirehubSettings _settings;
    private readonly IHireHubIntegrationClient _client;

    public HirehubGateway(ILoggerFactory loggerFactory, HirehubSettings settings, IHireHubIntegrationClient client)
        : base(loggerFactory)
    {
        _settings = settings.ThrowIfArgumentNull();
        _client = client.ThrowIfArgumentNull();
    }

    public async Task<IReadOnlyList<HirehubPushResult>> PushCandidates(IReadOnlyList<HirehubCandidate> candidates)
    {
        candidates.ThrowIfArgumentNull();
        if (candidates.Count == 0) return [];

        if (!_settings.IsConfigured)
        {
            return ForEach(candidates, c => HirehubPushResult.Skipped(c.HandoffId, c.ExternalId, "The HireHub integration is disabled or not configured."));
        }

        if (candidates.Count > HirehubSettings.MaxBatchSize)
        {
            return ForEach(candidates, c => HirehubPushResult.Failed(c.HandoffId, c.ExternalId, "The batch is larger than HireHub accepts.", "batch_too_large"));
        }

        try
        {
            var response = await _client.Candidates.UpsertBatchAsync(
                null,
                new BatchUpsertIntegrationCandidatesModel
                {
                    Items = new Collection<BatchIntegrationCandidateItemModel>(candidates.Select(x => x.ToHirehubModel()).ToList()),
                });

            var answers = new Dictionary<string, IntegrationCandidateBatchItemResultModel>(StringComparer.Ordinal);
            foreach (var answer in response.Items)
            {
                answers.TryAdd(answer.ExternalId, answer);
            }

            return candidates.Select(c =>
                answers.TryGetValue(c.ExternalId, out var answer)
                    ? ToResult(c, answer)
                    : HirehubPushResult.Failed(c.HandoffId, c.ExternalId, "HireHub's batch answer had no result for this candidate.", "missing_batch_result")).ToList();
        }
        catch (ApiException<IntegrationProblem> exception)
        {
            var problem = exception.Result;
            var message = $"{problem?.Code ?? exception.StatusCode.ToString()}: {problem?.Detail ?? problem?.Title ?? exception.Message}";
            _logger.LogWarning("HireHub refused a batch of {Count} candidates ({Status} {Code})", candidates.Count, exception.StatusCode, problem?.Code);
            var fatal = IsFatal(exception.StatusCode, problem?.Code);
            return ForEach(candidates, c => HirehubPushResult.Failed(c.HandoffId, c.ExternalId, message, problem?.Code ?? (exception.StatusCode == 401 ? "unauthorized" : null), fatal));
        }
        catch (ApiException exception)
        {
            _logger.LogWarning("HireHub failed a batch of {Count} candidates ({Status})", candidates.Count, exception.StatusCode);
            var fatal = IsFatal(exception.StatusCode, null);
            return ForEach(candidates, c => HirehubPushResult.Failed(c.HandoffId, c.ExternalId, $"HireHub answered {exception.StatusCode}.", exception.StatusCode == 401 ? "unauthorized" : null, fatal));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The exception's text can carry a URL; log the type only, store a fixed sentence.
            _logger.LogWarning("HireHub could not be reached for a batch of {Count} candidates ({Type})", candidates.Count, exception.GetType().Name);
            return ForEach(candidates, c => HirehubPushResult.Failed(c.HandoffId, c.ExternalId, "HireHub could not be reached.", "unreachable"));
        }
    }

    private static HirehubPushResult ToResult(HirehubCandidate candidate, IntegrationCandidateBatchItemResultModel answer)
        => answer.Status switch
        {
            IntegrationBatchItemStatusConstants.Created => HirehubPushResult.Sent(candidate.HandoffId, candidate.ExternalId, answer.Candidate?.CandidateId, created: true, applied: true),
            IntegrationBatchItemStatusConstants.Updated => HirehubPushResult.Sent(candidate.HandoffId, candidate.ExternalId, answer.Candidate?.CandidateId, created: false, applied: true),
            IntegrationBatchItemStatusConstants.Ignored => HirehubPushResult.Sent(candidate.HandoffId, candidate.ExternalId, answer.Candidate?.CandidateId, created: false, applied: false),
            _ => HirehubPushResult.Failed(
                candidate.HandoffId,
                candidate.ExternalId,
                $"{answer.Error?.Code ?? "failed"}: {answer.Error?.Message}",
                answer.Error?.Code,
                IsFatal(answer.Error?.Status ?? 0, answer.Error?.Code)),
        };

    /// <summary>Whether a failure would hit every record the same way (bad token, inactive client, rate limit).</summary>
    public static bool IsFatal(int status, string? code)
        => status is 401 or 429 || (code is not null && s_fatalCodes.Contains(code));

    private static List<HirehubPushResult> ForEach(IReadOnlyList<HirehubCandidate> candidates, Func<HirehubCandidate, HirehubPushResult> make)
        => candidates.Select(make).ToList();
}
