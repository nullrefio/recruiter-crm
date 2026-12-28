namespace Nullref.RecruiterCrm.Integrations.Messaging;

/// <summary>
/// The one seam through which a message leaves the system. The default registration is
/// <see cref="LogOnlyMessageSender"/>, which delivers nothing.
/// </summary>
/// <remarks>
/// <para>
/// <b>A sender is not a gate.</b> It does not know about consent, suppression or quiet hours. Only
/// <c>MessageDeliveryService</c> in Services.Core calls a sender, and only after the contact gate said yes; a test
/// (<c>NoCodePathSendsWithoutTheGateTests</c>) fails if any other Services.Core type takes one in its constructor.
/// </para>
/// <para>Implementations never throw: every failure comes back as <see cref="SendResult.Failure"/>.</para>
/// </remarks>
public interface IMessageSender
{
    /// <summary>Who handled it, stored on the message row: <c>LogOnly</c>, <c>Twilio</c> or <c>Email</c>.</summary>
    string Name { get; }

    /// <summary>The number or address messages on <paramref name="channel"/> come from. Never empty.</summary>
    string FromAddress(ChannelConstants channel);

    Task<SendResult> Send(OutboundMessage message);
}

/// <summary>
/// Chooses the sender for a channel from the kill switch (decision D9). Off means the log-only sender, whatever else is
/// configured; on means the real provider for that channel.
/// </summary>
public interface IMessageSenderSelector
{
    /// <param name="channel">Text message or email.</param>
    /// <param name="enabled">The channel's kill switch (<c>Messaging:SmsEnabled</c> or <c>Messaging:EmailEnabled</c>), read by the caller.</param>
    IMessageSender Select(ChannelConstants channel, bool enabled);
}

/// <summary>The default <see cref="IMessageSenderSelector"/>.</summary>
public sealed class MessageSenderSelector : IMessageSenderSelector
{
    private readonly IMessageSender _logOnly;
    private readonly IMessageSender _sms;
    private readonly IMessageSender _email;

    public MessageSenderSelector(IMessageSender logOnly, IMessageSender sms, IMessageSender email)
    {
        _logOnly = logOnly ?? throw new ArgumentNullException(nameof(logOnly));
        _sms = sms ?? throw new ArgumentNullException(nameof(sms));
        _email = email ?? throw new ArgumentNullException(nameof(email));
    }

    public IMessageSender Select(ChannelConstants channel, bool enabled)
    {
        if (!enabled)
            return _logOnly;

        return channel switch
        {
            ChannelConstants.Sms => _sms,
            ChannelConstants.Email => _email,
            _ => _logOnly,
        };
    }
}
