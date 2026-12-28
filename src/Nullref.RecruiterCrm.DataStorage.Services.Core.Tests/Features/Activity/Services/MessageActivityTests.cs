using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Activity.Utilities;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.Activity.Services;

/// <summary>The rule that every message also writes an activity, as a pure mapping.</summary>
public class MessageActivityTests
{
    private static readonly DateTime Now = new(2026, 3, 10, 17, 0, 0, DateTimeKind.Utc);

    private static DbEntity.Message Message(ChannelConstants channel, DateTime? sent = null)
        => new()
        {
            ProspectId = Guid.NewGuid(),
            Channel = channel,
            Direction = DirectionConstants.Outbound,
            Status = MessageStatusConstants.Sent,
            Subject = channel == ChannelConstants.Email ? "New roles near you" : null,
            Body = "Hello",
            SentTimestamp = sent,
        };

    [Fact]
    public void ToActivity_SentSms_IsATextActivityLinkedToTheMessage()
    {
        // Arrange
        var message = Message(ChannelConstants.Sms, Now.AddMinutes(-1));

        // Act
        var activity = message.ToActivity(Now, "Sent");

        // Assert
        Assert.Equal(ActivityTypeConstants.Text, activity.Type);
        Assert.Equal(DirectionConstants.Outbound, activity.Direction);
        Assert.Equal(message.ProspectId, activity.ProspectId);
        Assert.Equal(message.Id, activity.MessageId);
        Assert.Null(activity.LoggedByUserId);
        Assert.Equal(Now.AddMinutes(-1), activity.OccurredTimestamp);
        Assert.Equal("Hello", activity.Body);
        Assert.Equal("Sent", activity.Outcome);
    }

    [Fact]
    public void ToActivity_EmailWithNoSentTime_UsesNowAndKeepsTheSubject()
    {
        // Arrange
        var message = Message(ChannelConstants.Email);

        // Act
        var activity = message.ToActivity(Now, "Blocked: no consent");

        // Assert
        Assert.Equal(ActivityTypeConstants.Email, activity.Type);
        Assert.Equal("New roles near you", activity.Subject);
        Assert.Equal(Now, activity.OccurredTimestamp);
    }

    [Fact]
    public void ToActivity_LongOutcome_IsCutToTheColumnLength()
    {
        // Arrange
        var message = Message(ChannelConstants.Sms);

        // Act
        var activity = message.ToActivity(Now, new string('x', 500));

        // Assert
        Assert.Equal(DbEntity.Activity.MaxLengthValues.Outcome, activity.Outcome!.Length);
    }
}
