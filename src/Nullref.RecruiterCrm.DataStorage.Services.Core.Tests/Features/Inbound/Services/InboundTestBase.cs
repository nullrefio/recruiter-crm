using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Inbound.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Inbound.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Unsubscribe.Services;
using Nullref.RecruiterCrm.Integrations.Messaging.Webhooks;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.Inbound.Services;

/// <summary>
/// <see cref="TestBase"/> plus the inbound services wired the way the host will: the real opt-out, reply, delivery-status, webhook and
/// unsubscribe services, with fake SNS verification (the real verifier is tested in Integrations.Messaging.Tests) and the real Twilio
/// signature check. The clock starts at <see cref="Noon"/>.
/// </summary>
public abstract class InboundTestBase : TestBase
{
    /// <summary>2026-03-10 17:00 UTC.</summary>
    protected static readonly DateTime Noon = new(2026, 3, 10, 17, 0, 0, DateTimeKind.Utc);

    protected const string InboundUrl = "https://crm.example.com/api/v1/webhook/twilio/inbound";
    protected const string StatusUrl = "https://crm.example.com/api/v1/webhook/twilio/status";
    protected const string AuthToken = "twilio-test-auth-token";
    protected const string Topic = "arn:aws:sns:us-east-1:123456789012:crm-email";
    protected const string UnsubscribeKey = "unit-test-unsubscribe-signing-key-0123456789";

    protected readonly FakeSnsMessageVerifier SnsVerifier = new();
    protected readonly FakeSnsSubscriptionConfirmer SnsConfirmer = new();

    protected InboundTestBase(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        Now = Noon;
    }

    protected MessagingSettings Settings { get; } = new()
    {
        PublicBaseUrl = "https://crm.example.com",
        UnsubscribeSigningKey = UnsubscribeKey,
        PostalAddress = "100 Main Street, Atlanta, GA 30301",
        Twilio = { AccountSid = "AC1", AuthToken = AuthToken, InboundUrl = InboundUrl, StatusCallbackUrl = StatusUrl },
        Email = { SnsTopicArn = Topic },
    };

    protected OptOutService OptOut => GetService<OptOutService>();

    protected InboundMessageService InboundMessages => GetService<InboundMessageService>(OptOut);

    protected DeliveryStatusService DeliveryStatus => GetService<DeliveryStatusService>(OptOut);

    protected InboundWebhookService Webhooks
        => GetService<InboundWebhookService>(InboundMessages, DeliveryStatus, SnsVerifier, SnsConfirmer, Settings);

    protected UnsubscribeService Unsubscribe => GetService<UnsubscribeService>(OptOut, Settings);

    // ------------------------------------------------------------------------------- requests

    /// <summary>A Twilio webhook model signed with the test auth token for <paramref name="url"/>.</summary>
    protected static TwilioWebhookModel Signed(string url, params (string Key, string Value)[] fields)
    {
        var model = new TwilioWebhookModel { Form = fields.ToDictionary(f => f.Key, f => new[] { f.Value }) };
        model.Signature = TwilioSignatureVerifier.Compute(
            AuthToken,
            url,
            model.Form.SelectMany(p => p.Value.Select(v => new KeyValuePair<string, string>(p.Key, v))));
        return model;
    }

    protected static TwilioWebhookModel Text(string from, string body, string sid, string to = "+14045550100")
        => Signed(InboundUrl, ("MessageSid", sid), ("From", from), ("To", to), ("Body", body));

    protected static TwilioWebhookModel TwilioStatus(string sid, string status, string? errorCode = null)
        => errorCode is null
            ? Signed(StatusUrl, ("MessageSid", sid), ("MessageStatus", status))
            : Signed(StatusUrl, ("MessageSid", sid), ("MessageStatus", status), ("ErrorCode", errorCode));

    protected static SnsWebhookModel Sns(string body = "{}") => new() { Body = body };

    protected static string SesEvent(string kind, string messageId, string extra = "")
        => "{\"eventType\":\"" + kind + "\",\"mail\":{\"messageId\":\"" + messageId + "\"}" + extra + "}";

    // ------------------------------------------------------------------------------- fixture

    /// <summary>A prospect with a phone number that has granted text consent.</summary>
    protected sealed record Texted(DbEntity.Prospect Prospect, DbEntity.ContactPoint Point, DbEntity.ConsentRecord Consent);

    protected Texted AddTexted(Guid ownerId, string phone = "+14045550123", ProspectStageConstants stage = ProspectStageConstants.New)
    {
        var prospect = AddProspect(ownerId, stage: stage);
        var point = AddContactPoint(prospect.Id, ContactPointTypeConstants.Phone, phone);
        var consent = AddConsent(point, ChannelConstants.Sms);
        return new Texted(prospect, point, consent);
    }

    /// <summary>A prospect with an email address that has granted email consent.</summary>
    protected Texted AddEmailed(Guid ownerId, string email = "pat@example.com", ProspectStageConstants stage = ProspectStageConstants.New)
    {
        var prospect = AddProspect(ownerId, stage: stage);
        var point = AddContactPoint(prospect.Id, ContactPointTypeConstants.Email, email);
        var consent = AddConsent(point, ChannelConstants.Email);
        return new Texted(prospect, point, consent);
    }

    /// <summary>An enrolment of the prospect in a new one-step text sequence.</summary>
    protected DbEntity.Enrollment AddEnrolment(Guid prospectId, EnrollmentStatusConstants status = EnrollmentStatusConstants.Active, ChannelConstants channel = ChannelConstants.Sms)
    {
        var sequence = AddSequence(TeamLead.Id);
        AddStep(sequence, AddTemplate(channel), 1);
        return AddEnrollment(prospectId, sequence.Id, status, nextSendTimestamp: Now.AddHours(1));
    }

    /// <summary>A message we sent to a contact point, as the delivery path leaves it (Sent, with the provider's id).</summary>
    protected DbEntity.Message AddOutbound(
        DbEntity.ContactPoint point,
        string providerName,
        string providerMessageId,
        ChannelConstants channel = ChannelConstants.Sms,
        MessageStatusConstants status = MessageStatusConstants.Sent,
        Guid? enrollmentId = null,
        DateTime? sentTimestamp = null)
    {
        var message = new DbEntity.Message
        {
            ProspectId = point.ProspectId,
            ContactPointId = point.Id,
            EnrollmentId = enrollmentId,
            Channel = channel,
            Direction = DirectionConstants.Outbound,
            Status = status,
            FromAddress = "+14045550100",
            ToAddress = point.Value,
            Body = "Hi Pat. Reply STOP to opt out.",
            ProviderName = providerName,
            ProviderMessageId = providerMessageId,
            SentTimestamp = sentTimestamp ?? Now,
        };
        context.Message.Add(message);
        context.SaveChanges();
        return message;
    }

    // ------------------------------------------------------------------------------- reads (always fresh from the store)

    protected Task<List<DbEntity.Message>> Messages() => context.Message.AsNoTracking().OrderBy(x => x.CreatedTimestamp).ToListAsync();

    protected Task<List<DbEntity.Activity>> Activities() => context.Activity.AsNoTracking().ToListAsync();

    protected Task<List<DbEntity.FollowUpTask>> FollowUps() => context.FollowUpTask.AsNoTracking().ToListAsync();

    protected Task<List<DbEntity.Suppression>> Suppressions() => context.Suppression.AsNoTracking().ToListAsync();

    protected Task<DbEntity.Enrollment> Reload(DbEntity.Enrollment enrollment) => context.Enrollment.AsNoTracking().SingleAsync(x => x.Id == enrollment.Id);

    protected Task<DbEntity.ConsentRecord> Reload(DbEntity.ConsentRecord consent) => context.ConsentRecord.AsNoTracking().SingleAsync(x => x.Id == consent.Id);

    protected Task<DbEntity.Message> Reload(DbEntity.Message message) => context.Message.AsNoTracking().SingleAsync(x => x.Id == message.Id);

    protected Task<DbEntity.ContactPoint> Reload(DbEntity.ContactPoint point) => context.ContactPoint.AsNoTracking().SingleAsync(x => x.Id == point.Id);
}
