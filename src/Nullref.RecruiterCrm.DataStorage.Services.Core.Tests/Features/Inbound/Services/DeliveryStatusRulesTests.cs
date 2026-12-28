using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Inbound.Utilities;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.Inbound.Services;

public class DeliveryStatusRulesTests
{
    [Theory]
    [InlineData(MessageStatusConstants.Queued, MessageStatusConstants.Sent)]
    [InlineData(MessageStatusConstants.Queued, MessageStatusConstants.Delivered)]
    [InlineData(MessageStatusConstants.Queued, MessageStatusConstants.Failed)]
    [InlineData(MessageStatusConstants.Sent, MessageStatusConstants.Delivered)]
    [InlineData(MessageStatusConstants.Sent, MessageStatusConstants.Failed)]
    public void Advances_Forwards_IsTrue(MessageStatusConstants current, MessageStatusConstants incoming)
    {
        Assert.True(DeliveryStatusRules.Advances(current, incoming));
    }

    [Theory]
    [InlineData(MessageStatusConstants.Queued, MessageStatusConstants.Queued)]
    [InlineData(MessageStatusConstants.Sent, MessageStatusConstants.Queued)]
    [InlineData(MessageStatusConstants.Sent, MessageStatusConstants.Sent)]
    [InlineData(MessageStatusConstants.Delivered, MessageStatusConstants.Queued)]
    [InlineData(MessageStatusConstants.Delivered, MessageStatusConstants.Sent)]
    [InlineData(MessageStatusConstants.Delivered, MessageStatusConstants.Delivered)]
    [InlineData(MessageStatusConstants.Delivered, MessageStatusConstants.Failed)]
    [InlineData(MessageStatusConstants.Failed, MessageStatusConstants.Sent)]
    [InlineData(MessageStatusConstants.Failed, MessageStatusConstants.Delivered)]
    [InlineData(MessageStatusConstants.Failed, MessageStatusConstants.Failed)]
    public void Advances_BackwardsOrSideways_IsFalse(MessageStatusConstants current, MessageStatusConstants incoming)
    {
        Assert.False(DeliveryStatusRules.Advances(current, incoming));
    }

    [Theory]
    [InlineData(MessageStatusConstants.Received)]
    [InlineData(MessageStatusConstants.Blocked)]
    [InlineData(MessageStatusConstants.Unknown)]
    public void Advances_FromAStatusNoProviderReportsOn_IsFalse(MessageStatusConstants current)
    {
        Assert.False(DeliveryStatusRules.Advances(current, MessageStatusConstants.Delivered));
    }

    [Theory]
    [InlineData(MessageStatusConstants.Unknown)]
    [InlineData(MessageStatusConstants.Received)]
    [InlineData(MessageStatusConstants.Blocked)]
    public void Advances_ToAStatusThatIsNotAProviderReport_IsFalse(MessageStatusConstants incoming)
    {
        Assert.False(DeliveryStatusRules.Advances(MessageStatusConstants.Sent, incoming));
    }
}
