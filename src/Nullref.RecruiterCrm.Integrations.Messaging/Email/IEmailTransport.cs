namespace Nullref.RecruiterCrm.Integrations.Messaging.Email;

/// <summary>
/// The wire to an email provider (decision D3 assumed Amazon SES; Postmark or SendGrid would be a second implementation of
/// this and nothing else). <see cref="EmailMessageSender"/> adds the checks every email must pass and delegates here.
/// </summary>
/// <remarks>Never throws: a failure is <see cref="SendResult.Failure"/>.</remarks>
public interface IEmailTransport
{
    /// <summary>Name stored on the message row's provider column, for example <c>SES</c>.</summary>
    string Name { get; }

    /// <summary>Whether the transport has everything it needs to try a real send.</summary>
    bool IsConfigured { get; }

    Task<SendResult> Send(OutboundMessage message);
}
