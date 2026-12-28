using Microsoft.Extensions.Logging;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core;

/// <summary>
/// The base every feature service derives from.
/// </summary>
/// <remarks>
/// The calling account is <c>_userContextService.UserId</c>, an <c>AppUser.Id</c>.
/// <c>UserContextMiddleware</c> puts it there once per request from the validated bearer token,
/// which is why a service can trust it without the controller passing anything. Never take the
/// caller as a method argument: a caller id that travels as a parameter is a caller id that a
/// future call site can get wrong, and every authorization check in this layer depends on it
/// being right. An anonymous request leaves it at <see cref="Guid.Empty"/>, which matches no
/// account row; the routes that need a caller are gated by <c>[Authorize]</c>. Code that runs
/// with no caller at all (the sequence dispatcher) must not call the caller-scoped
/// services; it uses the caller-free ones (for example <c>IContactGateService</c>).
/// </remarks>
public abstract class ServiceBase : DatabaseService
{
    protected readonly IServiceConfiguration _serviceConfiguration;
    protected ICacheProvider _localCache => _serviceConfiguration.LocalCache;

    /// <summary>
    /// The clock. Services read the current time from here, never from <c>DateTime.UtcNow</c>
    /// (standards.md section 12), so a test can pin it.
    /// </summary>
    protected IDateService _dateService => _serviceConfiguration.DateService;

    protected ServiceBase(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration.Context, serviceConfiguration.LoggerFactory, serviceConfiguration.UserContextService)
    {
        _serviceConfiguration = serviceConfiguration.ThrowIfArgumentNull();
    }
}

public abstract class DatabaseService : LoggerContainer
{
    protected readonly IUserContextService _userContextService;
    protected readonly DataContext _context;
    private readonly DisposableCollector _collector = new();

    protected DatabaseService(DataContext context, ILoggerFactory loggerFactory, IUserContextService userContextService)
        : base(loggerFactory)
    {
        _context = context.ThrowIfArgumentNull();
        _userContextService = userContextService.ThrowIfArgumentNull();
        _collector.Add(_logger.WithScope(new
        {
            userContextService.ScopeId,
            userContextService.TrackingId,
        }));
    }

    public IUserContextService UserContextService => _userContextService;

    protected override void Dispose(bool disposing)
    {
        (_collector as IDisposable).Dispose();
        base.Dispose(disposing);
    }
}
