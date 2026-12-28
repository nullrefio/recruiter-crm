using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Message.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Message.Services;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.Message.Services;

public class MessageServiceTests : TestBase
{
    private readonly MessageService _sut;

    public MessageServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        Now = new DateTime(2026, 1, 15, 15, 0, 0, DateTimeKind.Utc);
        _sut = GetService<MessageService>(access);
    }

    private DbEntity.Message AddMessage(
        Guid prospectId,
        MessageStatusConstants status = MessageStatusConstants.Sent,
        ChannelConstants channel = ChannelConstants.Sms,
        DirectionConstants direction = DirectionConstants.Outbound)
    {
        var message = new DbEntity.Message
        {
            ProspectId = prospectId,
            Channel = channel,
            Direction = direction,
            Status = status,
            FromAddress = "+14045550100",
            ToAddress = "+14045550123",
            Body = "Hello",
            ProviderName = "LogOnly",
        };
        context.Message.Add(message);
        context.SaveChanges();
        context.ChangeTracker.Clear();
        return message;
    }

    [Fact]
    public async Task Get_TeamLead_SeesTheTeamsMessagesAndNotAnotherTeams()
    {
        // Arrange
        var mine = AddMessage(AddProspect(RecruiterA1.Id).Id);
        var theirs = AddMessage(AddProspect(RecruiterB1.Id).Id);
        SignInAs(TeamLead.Id);

        // Act
        var page = await _sut.Get(new MessageListQueryModel());

        // Assert
        var row = Assert.Single(page.Items);
        Assert.Equal(mine.Id, row.MessageId);
    }

    [Fact]
    public async Task Get_Admin_SeesEverything()
    {
        // Arrange
        AddMessage(AddProspect(RecruiterA1.Id).Id);
        AddMessage(AddProspect(RecruiterB1.Id).Id);
        SignInAs(Admin.Id);

        // Act
        var page = await _sut.Get(new MessageListQueryModel());

        // Assert
        Assert.Equal(2, page.Items.Count());
    }

    [Fact]
    public async Task Get_Viewer_SeesOnlyMessagesOfTheirOwnProspects()
    {
        // Arrange
        AddMessage(AddProspect(RecruiterA1.Id).Id);
        var own = AddMessage(AddProspect(Viewer.Id).Id);
        SignInAs(Viewer.Id);

        // Act
        var page = await _sut.Get(new MessageListQueryModel());

        // Assert
        Assert.Equal(own.Id, Assert.Single(page.Items).MessageId);
    }

    [Fact]
    public async Task Get_Recruiter_IsForbiddenWithoutTheOutboxPermission()
    {
        // Arrange
        SignInAs(RecruiterA1.Id);

        // Act and Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Get(new MessageListQueryModel()));
    }

    [Fact]
    public async Task Get_Anonymous_IsUnauthorized()
    {
        SignOut();

        await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.Get(new MessageListQueryModel()));
    }

    [Fact]
    public async Task Get_FiltersByStatusChannelAndProspect()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id);
        var other = AddProspect(RecruiterA1.Id);
        AddMessage(prospect.Id, MessageStatusConstants.Sent, ChannelConstants.Sms);
        var blocked = AddMessage(prospect.Id, MessageStatusConstants.Blocked, ChannelConstants.Email);
        AddMessage(other.Id, MessageStatusConstants.Blocked, ChannelConstants.Email);
        SignInAs(TeamLead.Id);

        // Act
        var page = await _sut.Get(new MessageListQueryModel
        {
            ProspectId = prospect.Id,
            StatusFilter = [MessageStatusConstants.Blocked],
            ChannelFilter = [ChannelConstants.Email],
        });

        // Assert
        Assert.Equal(blocked.Id, Assert.Single(page.Items).MessageId);
    }

    [Fact]
    public async Task Find_ReturnsTheMessageWithTheProspectName()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id, lastName: "Rivera");
        var message = AddMessage(prospect.Id);
        SignInAs(TeamLead.Id);

        // Act
        var found = await _sut.Get(message.Id);

        // Assert
        Assert.Equal("Pat Rivera", found.ProspectName);
        Assert.Equal("LogOnly", found.ProviderName);
        Assert.Equal("Hello", found.Body);
    }

    [Fact]
    public async Task Find_AMessageOutsideTheScope_IsNotFound()
    {
        // Arrange
        var message = AddMessage(AddProspect(RecruiterB1.Id).Id);
        SignInAs(TeamLead.Id);

        // Act and Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.Get(message.Id));
    }
}
