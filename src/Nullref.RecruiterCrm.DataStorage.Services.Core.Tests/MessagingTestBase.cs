using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactGate.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Message.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.SequenceDispatch.Services;
using Nullref.RecruiterCrm.Integrations.Messaging;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests;

/// <summary>
/// <see cref="TestBase"/> plus the messaging pipeline wired with fakes: the real contact gate, the real delivery service and the
/// real dispatcher, with the real sender selector choosing between three <see cref="FakeMessageSender"/>s (one for log-only,
/// one for Twilio, one for the email provider). Both kill switches start off.
/// </summary>
/// <remarks>
/// The clock starts at <see cref="Morning"/>: 10:00 in New York, 09:00 in Chicago, 07:00 in Los Angeles (all standard time), so
/// the same instant is inside the send window for an eastern prospect and inside quiet hours for a western one.
/// </remarks>
public abstract class MessagingTestBase : TestBase
{
    /// <summary>2026-01-15 15:00 UTC.</summary>
    protected static readonly DateTime Morning = new(2026, 1, 15, 15, 0, 0, DateTimeKind.Utc);

    protected readonly FakeMessageSender LogOnlySender = new("LogOnly", "log-only");
    protected readonly FakeMessageSender SmsSender = new("Twilio", "+14045550100");
    protected readonly FakeMessageSender EmailSender = new("SES", "jobs@example.com");

    /// <summary>Configured the way a working deployment would be, with both kill switches off.</summary>
    protected MessagingSettings Settings { get; } = new()
    {
        PublicBaseUrl = "https://crm.example.com",
        UnsubscribeSigningKey = new string('k', 40),
        PostalAddress = "100 Main Street, Atlanta, GA 30301",
    };

    protected MessagingTestBase(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        Now = Morning;
    }

    protected IMessageSenderSelector Selector => new MessageSenderSelector(LogOnlySender, SmsSender, EmailSender);

    protected ContactGateService Gate => GetService<ContactGateService>();

    protected MessageDeliveryService Delivery(IContactGateService? gate = null)
        => GetService<MessageDeliveryService>(gate ?? Gate, Selector, Settings);

    protected SequenceDispatchService Dispatcher(IContactGateService? gate = null)
        => GetService<SequenceDispatchService>(Delivery(gate), Settings);

    /// <summary>A prospect, its contact point, a one-step sequence and an enrolment that is due now.</summary>
    protected sealed record Scenario(
        DbEntity.Prospect Prospect,
        DbEntity.ContactPoint Point,
        DbEntity.Sequence Sequence,
        DbEntity.SequenceStep Step,
        DbEntity.Enrollment Enrollment);

    protected Scenario AddScenario(
        ChannelConstants channel = ChannelConstants.Sms,
        bool consent = true,
        string? timeZoneId = "America/New_York",
        int startHour = 9,
        int endHour = 17,
        ProspectStageConstants stage = ProspectStageConstants.New,
        DbEntity.Brand? brand = null)
    {
        var prospect = AddProspect(RecruiterA1.Id, stage: stage, timeZoneId: timeZoneId);
        if (brand is not null)
        {
            prospect.BrandId = brand.Id;
            context.SaveChanges();
        }

        var point = AddContactPoint(prospect.Id, channel == ChannelConstants.Sms ? ContactPointTypeConstants.Phone : ContactPointTypeConstants.Email);
        if (consent)
            AddConsent(point, channel);

        var sequence = AddSequence(TeamLead.Id);
        var step = AddStep(sequence, AddTemplate(channel), 1, delayHours: 0, startHour, endHour);
        var enrollment = AddEnrollment(prospect.Id, sequence.Id, nextSendTimestamp: Now);

        context.ChangeTracker.Clear();
        return new Scenario(prospect, point, sequence, step, enrollment);
    }

    /// <summary>Another step on the scenario's sequence, after the existing ones.</summary>
    protected DbEntity.SequenceStep AddNextStep(Scenario scenario, ChannelConstants channel, int stepNumber, int delayHours)
    {
        var step = AddStep(scenario.Sequence, AddTemplate(channel), stepNumber, delayHours);
        context.ChangeTracker.Clear();
        return step;
    }

    protected Task<List<DbEntity.Message>> Messages()
        => context.Message.AsNoTracking().OrderBy(x => x.CreatedTimestamp).ToListAsync();

    protected Task<DbEntity.Enrollment> ReloadEnrollment(Guid id)
        => context.Enrollment.AsNoTracking().SingleAsync(x => x.Id == id);
}
