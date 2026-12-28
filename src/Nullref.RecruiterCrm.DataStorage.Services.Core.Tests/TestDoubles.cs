using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactGate.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactGate.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Gateway;
using Nullref.RecruiterCrm.Integrations.Hirehub.Models;
using Nullref.RecruiterCrm.Integrations.Hirehub.Services;
using Nullref.RecruiterCrm.Integrations.Messaging;
using Nullref.RecruiterCrm.Integrations.Messaging.Webhooks;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests;

/// <summary>
/// Hand-written fakes for the vendor seams (standards.md section 24: prefer real collaborators and fakes over mocks). Each
/// one records what it was asked and never throws, the same contract the real seam implementations keep.
/// </summary>
public sealed class FakeNpiDataGateway : INpiDataGateway
{
    /// <summary>Everything NpiData "knows". Search and Find filter this list.</summary>
    public List<NpiProviderSummary> Providers { get; } = [];

    /// <summary>When true every call fails with <see cref="FailureMessage"/>, like an unreachable NpiData.</summary>
    public bool Fail { get; set; }

    public string FailureMessage { get; set; } = "NpiData is down.";

    public List<NpiSearchCriteria> SearchCalls { get; } = [];

    public List<IReadOnlyCollection<string>> FindCalls { get; } = [];

    public static NpiProviderSummary Provider(
        string npi,
        string lastName,
        string firstName = "Alex",
        string state = "GA",
        string? phone = null,
        string city = "Atlanta")
        => new()
        {
            Npi = npi,
            FirstName = firstName,
            LastName = lastName,
            Credential = "MD",
            PrimaryTaxonomyCode = "207Q00000X",
            PrimaryTaxonomy = "Family Medicine",
            PracticeCity = city,
            PracticeState = state,
            PracticePostalCode = "30301",
            PracticePhone = phone,
        };

    public Task<NpiSearchOutcome> Search(NpiSearchCriteria criteria)
    {
        SearchCalls.Add(criteria);
        if (Fail) return Task.FromResult(NpiSearchOutcome.Failure(FailureMessage));

        var matches = Providers
            .Where(x => string.IsNullOrEmpty(criteria.LastName) || x.LastName.StartsWith(criteria.LastName, StringComparison.OrdinalIgnoreCase))
            .Where(x => string.IsNullOrEmpty(criteria.FirstName) || x.FirstName.StartsWith(criteria.FirstName, StringComparison.OrdinalIgnoreCase))
            .Where(x => criteria.States.Count == 0 || criteria.States.Contains(x.PracticeState ?? string.Empty, StringComparer.OrdinalIgnoreCase))
            .Where(x => string.IsNullOrEmpty(criteria.City) || string.Equals(x.PracticeCity, criteria.City, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var page = matches
            .Skip((criteria.PageNumber - 1) * criteria.PageSize)
            .Take(criteria.PageSize)
            .ToList();

        return Task.FromResult(NpiSearchOutcome.Success(page, matches.Count, criteria.PageNumber, criteria.PageSize));
    }

    public Task<NpiSearchOutcome> Find(IReadOnlyCollection<string> npis)
    {
        FindCalls.Add(npis.ToList());
        if (Fail) return Task.FromResult(NpiSearchOutcome.Failure(FailureMessage));

        var matches = Providers.Where(x => npis.Contains(x.Npi)).ToList();
        return Task.FromResult(NpiSearchOutcome.Success(matches, matches.Count, 1, Math.Max(1, npis.Count)));
    }
}

/// <summary>
/// A sender that records every message it is asked to send and never leaves the process. One instance stands in for each real
/// provider, so a test can assert which one was used (and, for the kill switch, that the real one was not).
/// </summary>
public sealed class FakeMessageSender : IMessageSender
{
    private readonly string _from;

    public FakeMessageSender(string name, string from = "+14045550100")
    {
        Name = name;
        _from = from;
    }

    public string Name { get; }

    public List<OutboundMessage> Sent { get; } = [];

    /// <summary>When true every send fails with <see cref="FailureCode"/>, like a provider that rejects the message.</summary>
    public bool Fail { get; set; }

    public string FailureCode { get; set; } = "FakeFailure";

    /// <summary>When set the send throws it, like a sender that breaks its never-throw contract.</summary>
    public Exception? Throw { get; set; }

    public string FromAddress(ChannelConstants channel) => _from;

    public Task<SendResult> Send(OutboundMessage message)
    {
        Sent.Add(message);

        if (Throw is not null)
            throw Throw;

        return Task.FromResult(Fail
            ? SendResult.Failure(FailureCode, "The fake provider rejected the message.")
            : SendResult.Success($"{Name}-{Sent.Count}"));
    }
}

/// <summary>
/// Wraps a real contact gate and lets a test change its answer after the first call, to prove the gate is asked again at the
/// moment of sending and that the second answer wins.
/// </summary>
public sealed class FlippingContactGate : IContactGateService
{
    private readonly IContactGateService _inner;
    private readonly ContactDecisionReasonConstants _afterFirstCall;

    public FlippingContactGate(IContactGateService inner, ContactDecisionReasonConstants afterFirstCall)
    {
        _inner = inner;
        _afterFirstCall = afterFirstCall;
    }

    public int Calls { get; private set; }

    public async Task<ContactDecisionModel> CanContact(Guid prospectId, ChannelConstants channel)
        => await Answer(await _inner.CanContact(prospectId, channel), channel);

    public async Task<ContactDecisionModel> CanContact(Guid prospectId, Guid contactPointId, ChannelConstants channel)
        => await Answer(await _inner.CanContact(prospectId, contactPointId, channel), channel);

    private Task<ContactDecisionModel> Answer(ContactDecisionModel real, ChannelConstants channel)
    {
        Calls++;
        if (Calls == 1)
            return Task.FromResult(real);

        return Task.FromResult(new ContactDecisionModel
        {
            Allowed = false,
            Reason = _afterFirstCall,
            Channel = channel,
            ContactPointId = real.ContactPointId,
            Message = "Changed after the first check.",
        });
    }
}

/// <summary>
/// An <see cref="ISnsMessageVerifier"/> that answers what the test set up and records what it was asked, so the webhook service can be
/// tested without a certificate. The real verifier has its own tests in Integrations.Messaging.Tests.
/// </summary>
public sealed class FakeSnsMessageVerifier : ISnsMessageVerifier
{
    public SnsVerification Result { get; set; } = SnsVerification.Invalid("The fake was not told to accept anything.");

    public List<(string? Body, string? ExpectedTopicArn)> Calls { get; } = [];

    public Task<SnsVerification> Verify(string? rawBody, string? expectedTopicArn)
    {
        Calls.Add((rawBody, expectedTopicArn));
        return Task.FromResult(Result);
    }

    public static SnsVerification Notification(string message, string topicArn)
        => new() { IsValid = true, Type = "Notification", MessageId = Guid.NewGuid().ToString(), TopicArn = topicArn, Message = message };

    public static SnsVerification Confirmation(string topicArn)
        => new()
        {
            IsValid = true,
            Type = "SubscriptionConfirmation",
            MessageId = Guid.NewGuid().ToString(),
            TopicArn = topicArn,
            Message = "confirm",
            SubscribeUrl = "https://sns.us-east-1.amazonaws.com/?Action=ConfirmSubscription&Token=t",
        };
}

/// <summary>An <see cref="ISnsSubscriptionConfirmer"/> that records the confirmations it was asked for.</summary>
public sealed class FakeSnsSubscriptionConfirmer : ISnsSubscriptionConfirmer
{
    public bool Result { get; set; } = true;

    public List<SnsVerification> Calls { get; } = [];

    public Task<bool> Confirm(SnsVerification verified)
    {
        Calls.Add(verified);
        return Task.FromResult(Result);
    }
}

/// <summary>
/// An <see cref="IHirehubGateway"/> that answers what the test set up and records every batch it was given. It behaves like HireHub
/// in the one way the hand-off depends on: a candidate it already holds, sent again with the same <c>SourceUpdated</c>, comes back
/// Unchanged; with a newer one, Updated; a new one, Created. The real gateway has no test here (see the AGENTS.md known gaps).
/// </summary>
public sealed class FakeHirehubGateway : IHirehubGateway
{
    private readonly Dictionary<string, (Guid HirehubId, DateTime SourceUpdated)> _held = new();

    /// <summary>Every batch, in order.</summary>
    public List<IReadOnlyList<HirehubCandidate>> Batches { get; } = [];

    /// <summary>When set, every candidate fails with this (HireHub's code), and it is fatal when <see cref="Fatal"/> is true.</summary>
    public string? FailWithCode { get; set; }

    public bool Fatal { get; set; }

    /// <summary>When true every result is Skipped, as the real gateway answers while the integration is off.</summary>
    public bool Off { get; set; }

    public IEnumerable<HirehubCandidate> Sent => Batches.SelectMany(x => x);

    public Task<IReadOnlyList<HirehubPushResult>> PushCandidates(IReadOnlyList<HirehubCandidate> candidates)
    {
        Batches.Add(candidates.ToList());

        var results = new List<HirehubPushResult>();
        foreach (var c in candidates)
        {
            if (Off)
            {
                results.Add(HirehubPushResult.Skipped(c.HandoffId, c.ExternalId, "off"));
            }
            else if (FailWithCode is not null)
            {
                results.Add(HirehubPushResult.Failed(c.HandoffId, c.ExternalId, $"{FailWithCode}: refused", FailWithCode, Fatal));
            }
            else if (_held.TryGetValue(c.ExternalId, out var held))
            {
                var newer = c.SourceUpdated > held.SourceUpdated;
                if (newer) _held[c.ExternalId] = (held.HirehubId, c.SourceUpdated);
                results.Add(HirehubPushResult.Sent(c.HandoffId, c.ExternalId, held.HirehubId, created: false, applied: newer));
            }
            else
            {
                var id = Guid.NewGuid();
                _held[c.ExternalId] = (id, c.SourceUpdated);
                results.Add(HirehubPushResult.Sent(c.HandoffId, c.ExternalId, id, created: true, applied: true));
            }
        }

        return Task.FromResult<IReadOnlyList<HirehubPushResult>>(results);
    }
}
