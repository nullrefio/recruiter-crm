using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.MessageTemplate.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.MessageTemplate.Utilities;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.MessageTemplate.Services;

public interface IMessageTemplateService
{
    [QueryMethod]
    Task<PaginatedResponseModel<MessageTemplateListModel>> Get(MessageTemplateListQueryModel query);

    [QueryMethod("Find")]
    Task<MessageTemplateModel> Get(Guid messageTemplateId);

    /// <summary>The merge fields a template may use, with examples and fallbacks, for the editor.</summary>
    [QueryMethod]
    Task<ListItemsModel<MergeFieldModel>> GetMergeFields();

    /// <summary>Renders unsaved text with a prospect's values (or samples). Writes nothing.</summary>
    [QueryMethod]
    Task<MessageTemplatePreviewModel> Preview(PreviewMessageTemplateModel model);

    [CommandMethod]
    Task<MessageTemplateModel> Create(CreateMessageTemplateModel model);

    [CommandMethod]
    Task<MessageTemplateModel> Update(Guid messageTemplateId, UpdateMessageTemplateModel model);
}

/// <summary>
/// Message templates: the text of a text message or an email, with <c>{{merge_fields}}</c>.
/// </summary>
/// <remarks>
/// <para>
/// <b>A stored template always renders.</b> The model's <c>Validate()</c> checks the subject and body against the merge-field
/// language in Infrastructure (<see cref="MergeFields"/>): unknown fields, stray braces and, for a text message, the
/// email-only fields are all refused at save. An email needs a subject; a text message has none.
/// </para>
/// <para>
/// <b>The channel is fixed once created</b> because sequence steps are written for one channel. <b>There is no delete:</b>
/// steps and messages point at templates, so a template is made inactive instead, which hides it from new steps. Making a
/// template inactive is refused while a step of an <i>active</i> sequence uses it (the message names the sequence), so an
/// active sequence cannot be left holding a template it may not send.
/// </para>
/// <para>
/// <b>What a template does not contain.</b> Every email gets its unsubscribe link and postal address from the sender, and every
/// text message gets its opt-out line, whether or not the template mentions them (step 9). The preview shows the
/// template's own text only.
/// </para>
/// <para>
/// Reading needs <see cref="PermissionConstants.ViewTemplates"/>, writing <see cref="PermissionConstants.ManageTemplates"/>
/// (team leads and admins). Templates are shared by everyone who can see them; they hold no prospect data.
/// </para>
/// </remarks>
[ScopedLifetime]
public class MessageTemplateService : ServiceBase, IMessageTemplateService
{
    private readonly IAccessService _accessService;

    public MessageTemplateService(IServiceConfiguration serviceConfiguration, IAccessService accessService)
        : base(serviceConfiguration)
    {
        _accessService = accessService.ThrowIfArgumentNull();
    }

    public async Task<PaginatedResponseModel<MessageTemplateListModel>> Get(MessageTemplateListQueryModel query)
    {
        query.Validate();

        await _accessService.Require(PermissionConstants.ViewTemplates);

        return await _context.MessageTemplate
            .AsNoTracking()
            .WhereAnyMatch(query.ChannelFilter, x => x.Channel)
            .WhereAnyMatch(query.BrandFilter, x => x.BrandId)
            .WhereNotNull(query.IsActive, v => x => x.IsActive == v)
            .WhereContainsCi(query.Search, x => x.Name)
            .Mapper(query, x => x.ToListModel())
            .ApplySort()
            .ToPagedModel();
    }

    public async Task<MessageTemplateModel> Get(Guid messageTemplateId)
    {
        await _accessService.Require(PermissionConstants.ViewTemplates);

        var entity = await _context.MessageTemplate
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == messageTemplateId)
            .ThrowIfNotFoundAsync(nameof(_context.MessageTemplate));

        return entity.ToModel();
    }

    public async Task<ListItemsModel<MergeFieldModel>> GetMergeFields()
    {
        await _accessService.Require(PermissionConstants.ViewTemplates);

        return MergeFields.All.Select(x => x.ToModel()).ToListModel();
    }

    public async Task<MessageTemplatePreviewModel> Preview(PreviewMessageTemplateModel model)
    {
        model.Validate();

        var caller = await _accessService.Require(PermissionConstants.ViewTemplates);

        IReadOnlyDictionary<string, string?> values = MergeValueBuilder.Sample();
        if (model.ProspectId is { } prospectId)
        {
            var prospect = await _accessService.ReadProspect(caller, prospectId);
            var owner = await _context.AppUser.AsNoTracking().FirstOrDefaultAsync(x => x.Id == prospect.OwnerUserId);
            var brand = _serviceConfiguration.BrandResolver.Resolve(prospect.BrandId);
            values = MergeValueBuilder.ForProspect(prospect, owner, brand);
        }

        return new MessageTemplatePreviewModel
        {
            Subject = model.Channel == ChannelConstants.Email ? MergeFields.RenderSingleLine(model.Subject, values) : null,
            Body = MergeFields.Render(model.Body, values),
            UsedProspect = model.ProspectId is not null,
        };
    }

    public async Task<MessageTemplateModel> Create(CreateMessageTemplateModel model)
    {
        model.Validate();

        await _accessService.Require(PermissionConstants.ManageTemplates);

        if (model.BrandId is { } brandId)
            ThrowIfBrandUnusable(brandId);

        await _context.MessageTemplate
            .AsNoTracking()
            .AnyAsync(x => x.Name == model.Name)
            .ThrowIfExistsAsync($"A template named \"{model.Name}\" already exists.");

        var entity = new DbEntity.MessageTemplate
        {
            Name = model.Name,
            Channel = model.Channel,
            Subject = model.Channel == ChannelConstants.Email ? model.Subject : null,
            Body = model.Body,
            BrandId = model.BrandId,
            IsActive = true,
        };
        _context.MessageTemplate.Add(entity);
        await _context.SaveChangesAsync();

        return entity.ToModel();
    }

    public async Task<MessageTemplateModel> Update(Guid messageTemplateId, UpdateMessageTemplateModel model)
    {
        model.Validate();

        await _accessService.Require(PermissionConstants.ManageTemplates);

        var entity = await _context.MessageTemplate
            .FirstOrDefaultAsync(x => x.Id == messageTemplateId)
            .ThrowIfNotFoundAsync(nameof(_context.MessageTemplate));

        if (entity.Channel != model.Channel)
            throw ModelErrorCollection.ThrowError("A template's channel cannot be changed. Create a new template for the other channel.");

        if (model.BrandId is { } brandId && brandId != entity.BrandId)
            ThrowIfBrandUnusable(brandId);

        await _context.MessageTemplate
            .AsNoTracking()
            .AnyAsync(x => x.Name == model.Name && x.Id != messageTemplateId)
            .ThrowIfExistsAsync($"A template named \"{model.Name}\" already exists.");

        if (entity.IsActive && !model.IsActive)
            await ThrowIfUsedByActiveSequence(messageTemplateId);

        entity.Name = model.Name;
        entity.Subject = entity.Channel == ChannelConstants.Email ? model.Subject : null;
        entity.Body = model.Body;
        entity.BrandId = model.BrandId;
        entity.IsActive = model.IsActive;
        await _context.SaveChangesAsync();

        return entity.ToModel();
    }

    private void ThrowIfBrandUnusable(Guid brandId)
    {
        var brand = _serviceConfiguration.BrandResolver.Resolve(brandId).ThrowIfNotFound(nameof(_context.Brand));
        if (!brand.IsActive)
            throw ModelErrorCollection.ThrowError("That brand is no longer active.");
    }

    private async Task ThrowIfUsedByActiveSequence(Guid messageTemplateId)
    {
        var names = await _context.SequenceStep
            .AsNoTracking()
            .Where(x => x.MessageTemplateId == messageTemplateId && x.Sequence.IsActive)
            .Select(x => x.Sequence.Name)
            .Distinct()
            .ToListAsync();

        if (names.Count > 0)
            throw ModelErrorCollection.ThrowError(
                $"This template is used by the active sequence {string.Join(", ", names.Select(x => $"\"{x}\""))}. Change or deactivate that sequence first.");
    }
}
