using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.MessageTemplate.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.MessageTemplate.Services;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.MessageTemplate.Services;

public class MessageTemplateServiceTests : TestBase
{
    private readonly MessageTemplateService _sut;

    public MessageTemplateServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = GetService<MessageTemplateService>(access);
    }

    private static CreateMessageTemplateModel NewSms(string name = "Intro text")
        => new()
        {
            Name = name,
            Channel = ChannelConstants.Sms,
            Body = "Hi {{first_name}}, it is {{recruiter_name}}. Reply STOP to opt out.",
        };

    private static CreateMessageTemplateModel NewEmail(string name = "Intro email")
        => new()
        {
            Name = name,
            Channel = ChannelConstants.Email,
            Subject = "Roles in {{state}}, {{first_name}}",
            Body = "Hi {{first_name}},\n\nWe have {{specialty}} roles near {{city}}.\n\n{{recruiter_name}}",
        };

    // ------------------------------------------------------------------------------------------ Create

    [Fact]
    public async Task Create_ValidText_IsStoredActiveWithItsMergeFields()
    {
        // Arrange
        SignInAs(TeamLead.Id);

        // Act
        var result = await _sut.Create(NewSms());

        // Assert
        Assert.True(result.IsActive);
        Assert.Equal(ChannelConstants.Sms, result.Channel);
        Assert.Null(result.Subject);
        Assert.Equal(new[] { "first_name", "recruiter_name" }, result.MergeFieldNames.ToArray());
        Assert.Single(await context.MessageTemplate.ToListAsync());
    }

    [Fact]
    public async Task Create_ValidEmail_KeepsTheSubject()
    {
        // Arrange
        SignInAs(TeamLead.Id);

        // Act
        var result = await _sut.Create(NewEmail());

        // Assert
        Assert.Equal("Roles in {{state}}, {{first_name}}", result.Subject);
        Assert.Contains("state", result.MergeFieldNames);
    }

    [Fact]
    public async Task Create_UnknownMergeField_ThrowsAndStoresNothing()
    {
        // Arrange
        SignInAs(TeamLead.Id);
        var model = NewSms();
        model.Body = "Hi {{nickname}}";

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(model));
        Assert.Empty(await context.MessageTemplate.ToListAsync());
    }

    [Fact]
    public async Task Create_UnknownMergeFieldInTheSubject_Throws()
    {
        // Arrange
        SignInAs(TeamLead.Id);
        var model = NewEmail();
        model.Subject = "About your {{salary}}";

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(model));
    }

    [Fact]
    public async Task Create_StrayBraces_Throws()
    {
        // Arrange
        SignInAs(TeamLead.Id);
        var model = NewSms();
        model.Body = "Hi {{first_name";

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(model));
    }

    [Fact]
    public async Task Create_EmailOnlyFieldInAText_Throws()
    {
        // Arrange
        SignInAs(TeamLead.Id);
        var model = NewSms();
        model.Body = "Opt out here {{unsubscribe_url}}";

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(model));
    }

    [Fact]
    public async Task Create_EmailWithoutASubject_Throws()
    {
        // Arrange
        SignInAs(TeamLead.Id);
        var model = NewEmail();
        model.Subject = "  ";

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(model));
    }

    [Fact]
    public async Task Create_TextWithASubject_Throws()
    {
        // Arrange
        SignInAs(TeamLead.Id);
        var model = NewSms();
        model.Subject = "Hello";

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(model));
    }

    [Fact]
    public async Task Create_TextLongerThanTheLimit_Throws()
    {
        // Arrange
        SignInAs(TeamLead.Id);
        var model = NewSms();
        model.Body = new string('a', WriteMessageTemplateModelBase.MaxSmsBodyLength + 1);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(model));
    }

    [Fact]
    public async Task Create_DuplicateName_ThrowsEntityExists()
    {
        // Arrange
        AddTemplate(name: "Intro text");
        SignInAs(TeamLead.Id);

        // Act / Assert
        await Assert.ThrowsAsync<EntityExistsException>(() => _sut.Create(NewSms("Intro text")));
    }

    [Fact]
    public async Task Create_InactiveBrand_Throws()
    {
        // Arrange
        var brand = AddBrand();
        brand.IsActive = false;
        context.SaveChanges();
        context.ChangeTracker.Clear();
        SignInAs(TeamLead.Id);
        var model = NewSms();
        model.BrandId = brand.Id;

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(model));
    }

    [Fact]
    public async Task Create_Recruiter_IsForbidden()
    {
        // Arrange
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Create(NewSms()));
    }

    // ------------------------------------------------------------------------------------------ Update

    [Fact]
    public async Task Update_ChangingTheChannel_Throws()
    {
        // Arrange
        var template = AddTemplate(ChannelConstants.Sms);
        SignInAs(TeamLead.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Update(template.Id, new UpdateMessageTemplateModel
        {
            Name = template.Name,
            Channel = ChannelConstants.Email,
            Subject = "Hello",
            Body = "Hi",
            IsActive = true,
        }));
    }

    [Fact]
    public async Task Update_ChangesTheText()
    {
        // Arrange
        var template = AddTemplate(ChannelConstants.Sms);
        SignInAs(TeamLead.Id);

        // Act
        var result = await _sut.Update(template.Id, new UpdateMessageTemplateModel
        {
            Name = "Renamed",
            Channel = ChannelConstants.Sms,
            Body = "New text for {{first_name}}",
            IsActive = true,
        });

        // Assert
        Assert.Equal("Renamed", result.Name);
        Assert.Equal("New text for {{first_name}}", result.Body);
    }

    [Fact]
    public async Task Update_NameOfAnotherTemplate_ThrowsEntityExists()
    {
        // Arrange
        AddTemplate(name: "Taken");
        var template = AddTemplate(name: "Mine");
        SignInAs(TeamLead.Id);

        // Act / Assert
        await Assert.ThrowsAsync<EntityExistsException>(() => _sut.Update(template.Id, new UpdateMessageTemplateModel
        {
            Name = "Taken",
            Channel = ChannelConstants.Sms,
            Body = "Hi",
            IsActive = true,
        }));
    }

    [Fact]
    public async Task Update_SwitchOffWhileAnActiveSequenceUsesIt_ThrowsNamingTheSequence()
    {
        // Arrange
        var template = AddTemplate(ChannelConstants.Sms);
        var sequence = AddSequence(TeamLead.Id, name: "Cold outreach");
        AddStep(sequence, template, 1);
        SignInAs(TeamLead.Id);

        // Act
        var ex = await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Update(template.Id, new UpdateMessageTemplateModel
        {
            Name = template.Name,
            Channel = ChannelConstants.Sms,
            Body = template.Body,
            IsActive = false,
        }));

        // Assert
        Assert.Contains("Cold outreach", string.Join(" ", ex.Errors.Values.SelectMany(x => x).Select(x => x.Message)));
        Assert.True((await context.MessageTemplate.AsNoTracking().SingleAsync()).IsActive);
    }

    [Fact]
    public async Task Update_SwitchOffWhenOnlyAnInactiveSequenceUsesIt_Works()
    {
        // Arrange
        var template = AddTemplate(ChannelConstants.Sms);
        var sequence = AddSequence(TeamLead.Id, isActive: false);
        AddStep(sequence, template, 1);
        SignInAs(TeamLead.Id);

        // Act
        var result = await _sut.Update(template.Id, new UpdateMessageTemplateModel
        {
            Name = template.Name,
            Channel = ChannelConstants.Sms,
            Body = template.Body,
            IsActive = false,
        });

        // Assert
        Assert.False(result.IsActive);
    }

    // ------------------------------------------------------------------------------------------ Get, Preview

    [Fact]
    public async Task Get_Viewer_CanListTemplates()
    {
        // Arrange
        AddTemplate(name: "A");
        AddTemplate(ChannelConstants.Email, name: "B");
        SignInAs(Viewer.Id);

        // Act
        var result = await _sut.Get(new MessageTemplateListQueryModel());

        // Assert
        Assert.Equal(new[] { "A", "B" }, result.Items.Select(x => x.Name).ToArray());
    }

    [Fact]
    public async Task Get_ChannelAndActiveFilters_Narrow()
    {
        // Arrange
        AddTemplate(name: "Sms on");
        AddTemplate(name: "Sms off", isActive: false);
        AddTemplate(ChannelConstants.Email, name: "Email on");
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Get(new MessageTemplateListQueryModel { ChannelFilter = [ChannelConstants.Sms], IsActive = true });

        // Assert
        Assert.Equal(new[] { "Sms on" }, result.Items.Select(x => x.Name).ToArray());
    }

    [Fact]
    public async Task Find_UnknownId_IsNotFound()
    {
        // Arrange
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.Get(Guid.NewGuid()));
    }

    [Fact]
    public async Task GetMergeFields_ListsEveryKnownField()
    {
        // Arrange
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.GetMergeFields();

        // Assert
        Assert.Equal(MergeFields.All.Select(x => x.Name).ToArray(), result.Items.Select(x => x.Name).ToArray());
    }

    [Fact]
    public async Task Preview_WithNoProspect_UsesTheSampleValues()
    {
        // Arrange
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Preview(new PreviewMessageTemplateModel
        {
            Channel = ChannelConstants.Email,
            Subject = "Hi {{first_name}}",
            Body = "Roles in {{city}}",
        });

        // Assert
        Assert.False(result.UsedProspect);
        Assert.Equal("Hi Alex", result.Subject);
        Assert.Equal("Roles in Atlanta", result.Body);
    }

    [Fact]
    public async Task Preview_WithAVisibleProspect_UsesTheirValues()
    {
        // Arrange
        var prospect = AddProspect(RecruiterA1.Id, lastName: "Alvarez");
        prospect.City = "Macon";
        context.SaveChanges();
        context.ChangeTracker.Clear();
        SignInAs(RecruiterA1.Id);

        // Act
        var result = await _sut.Preview(new PreviewMessageTemplateModel
        {
            Channel = ChannelConstants.Sms,
            Body = "{{full_name}} in {{city}} from {{recruiter_name}}",
            ProspectId = prospect.Id,
        });

        // Assert
        Assert.True(result.UsedProspect);
        Assert.Null(result.Subject);
        Assert.Equal($"Pat Alvarez in Macon from {RecruiterA1.FirstName} {RecruiterA1.LastName}", result.Body);
    }

    [Fact]
    public async Task Preview_ProspectOfAnotherTeam_IsNotFound()
    {
        // Arrange
        var prospect = AddProspect(RecruiterB1.Id);
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.Preview(new PreviewMessageTemplateModel
        {
            Channel = ChannelConstants.Sms,
            Body = "Hi {{first_name}}",
            ProspectId = prospect.Id,
        }));
    }

    [Fact]
    public async Task Preview_UnknownField_Throws()
    {
        // Arrange
        SignInAs(RecruiterA1.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Preview(new PreviewMessageTemplateModel
        {
            Channel = ChannelConstants.Sms,
            Body = "Hi {{nope}}",
        }));
    }
}
