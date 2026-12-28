using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Utilities;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Message.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Message.Utilities;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Message.Services;

public interface IMessageService
{
    /// <summary>The outbox: messages of the prospects the caller may see, newest first.</summary>
    [QueryMethod]
    Task<PaginatedResponseModel<MessageModel>> Get(MessageListQueryModel query);

    [QueryMethod("Find")]
    Task<MessageModel> Get(Guid messageId);
}

/// <summary>
/// Reads the outbox. Read-only: messages are written by <see cref="IMessageDeliveryService"/> (outbound) and
/// the inbound webhooks (step 10), never through the API.
/// </summary>
/// <remarks>
/// Needs <see cref="PermissionConstants.ViewOutbox"/> and is scoped to the prospects the caller may see, so a recruiter reads
/// their own prospects' messages and a team lead the team's. A message of a prospect outside the scope is a 404.
/// </remarks>
[ScopedLifetime]
public class MessageService : ServiceBase, IMessageService
{
    private readonly IAccessService _accessService;

    public MessageService(IServiceConfiguration serviceConfiguration, IAccessService accessService)
        : base(serviceConfiguration)
    {
        _accessService = accessService.ThrowIfArgumentNull();
    }

    public async Task<PaginatedResponseModel<MessageModel>> Get(MessageListQueryModel query)
    {
        query.Validate();

        var caller = await _accessService.Require(PermissionConstants.ViewOutbox);

        return await Visible(caller)
            .AsNoTracking()
            .WithMessageIncludes()
            .WhereNotNull(query.ProspectId, v => x => x.ProspectId == v)
            .WhereNotNull(query.EnrollmentId, v => x => x.EnrollmentId == v)
            .WhereAnyMatch(query.ChannelFilter, x => x.Channel)
            .WhereAnyMatch(query.StatusFilter, x => x.Status)
            .WhereAnyMatch(query.DirectionFilter, x => x.Direction)
            .Mapper(query, x => x.ToModel())
            .ApplySort()
            .ToPagedModel();
    }

    public async Task<MessageModel> Get(Guid messageId)
    {
        var caller = await _accessService.Require(PermissionConstants.ViewOutbox);

        var entity = await Visible(caller)
            .AsNoTracking()
            .WithMessageIncludes()
            .FirstOrDefaultAsync(x => x.Id == messageId)
            .ThrowIfNotFoundAsync(nameof(_context.Message));

        return entity.ToModel();
    }

    /// <summary>Every message of a prospect the caller may see. Reads start here.</summary>
    private IQueryable<DbEntity.Message> Visible(CallerSeat caller)
    {
        var visibleProspectIds = _accessService.VisibleProspects(caller).Select(p => p.Id);
        return _context.Message.Where(x => visibleProspectIds.Contains(x.ProspectId));
    }
}
