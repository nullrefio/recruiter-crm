namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Message.Models;

/// <summary>The outbox filters. Newest first unless the caller sorts otherwise.</summary>
public class MessageListQueryModel : PagingCriteriaModel, IModel, IValidatableObject
{
    public MessageListQueryModel()
    {
        PageSize = 25;
    }

    public Guid? ProspectId { get; set; }

    public Guid? EnrollmentId { get; set; }

    public List<ChannelConstants>? ChannelFilter { get; set; }

    public List<MessageStatusConstants>? StatusFilter { get; set; }

    public List<DirectionConstants>? DirectionFilter { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext ctx) => [];
}
