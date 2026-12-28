using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Message.Models;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Message.Services;

public interface IMessagingStatusService
{
    /// <summary>The kill switches and whether each provider is set up. Any signed-in user may read it (every page footer shows it).</summary>
    [QueryMethod]
    Task<MessagingStatusModel> GetStatus();
}

/// <summary>
/// Exposes the D9 kill switches (<c>Messaging:SmsEnabled</c>, <c>Messaging:EmailEnabled</c>) to the UI. Read-only: the switches
/// are configuration, changed by the operator in the environment and a restart, never by a button.
/// </summary>
/// <remarks>Holds no secret: the model has yes/no answers and a sentence only.</remarks>
[ScopedLifetime]
public class MessagingStatusService : ServiceBase, IMessagingStatusService
{
    private readonly IAccessService _accessService;
    private readonly MessagingSettings _settings;

    public MessagingStatusService(IServiceConfiguration serviceConfiguration, IAccessService accessService, MessagingSettings settings)
        : base(serviceConfiguration)
    {
        _accessService = accessService.ThrowIfArgumentNull();
        _settings = settings.ThrowIfArgumentNull();
    }

    public async Task<MessagingStatusModel> GetStatus()
    {
        await _accessService.GetCaller();

        return new MessagingStatusModel
        {
            SmsEnabled = _settings.SmsEnabled,
            EmailEnabled = _settings.EmailEnabled,
            SmsProvider = _settings.SmsEnabled ? "Twilio" : LogOnly,
            EmailProvider = _settings.EmailEnabled ? "Email provider" : LogOnly,
            SmsProviderConfigured = _settings.Twilio.IsConfigured,
            EmailProviderConfigured = _settings.Email.IsConfigured,
            UnsubscribeConfigured = _settings.CanBuildUnsubscribeLink,
            PostalAddressConfigured = !string.IsNullOrWhiteSpace(_settings.PostalAddress),
            Notice = Notice(_settings.SmsEnabled, _settings.EmailEnabled),
        };
    }

    private const string LogOnly = "Log only";

    private static string Notice(bool sms, bool email)
        => (sms, email) switch
        {
            (false, false) => "Proof of concept: messages are recorded in the outbox and nothing is sent.",
            (true, true) => "Text messages and email are being sent to real people.",
            (true, false) => "Text messages are being sent to real people. Email is recorded in the outbox and not sent.",
            (false, true) => "Email is being sent to real people. Text messages are recorded in the outbox and not sent.",
        };
}
