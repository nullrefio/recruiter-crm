namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Inbound.Utilities;

/// <summary>
/// When a provider's delivery report is allowed to change a message's status. <b>Statuses never go backwards</b> and a replayed
/// report changes nothing.
/// </summary>
/// <remarks>
/// Order: Queued, then Sent, then one of the two final states, Delivered or Failed. A message that is already Delivered or Failed
/// is final: a late "sent" cannot undo a delivery, and a later "failed" cannot undo one either (a bounce that arrives after a
/// delivery still suppresses the address through its signal, but the message's status is left alone). A message whose status is
/// Received, Blocked or Unknown never changes (nothing was sent to a provider, so no report is about it).
/// </remarks>
public static class DeliveryStatusRules
{
    public static bool Advances(MessageStatusConstants current, MessageStatusConstants incoming)
    {
        if (incoming is not (MessageStatusConstants.Queued or MessageStatusConstants.Sent or MessageStatusConstants.Delivered or MessageStatusConstants.Failed))
            return false;

        if (current is not (MessageStatusConstants.Queued or MessageStatusConstants.Sent))
            return false;

        return Rank(incoming) > Rank(current);
    }

    private static int Rank(MessageStatusConstants status)
        => status switch
        {
            MessageStatusConstants.Queued => 1,
            MessageStatusConstants.Sent => 2,
            _ => 3, // Delivered and Failed
        };
}
