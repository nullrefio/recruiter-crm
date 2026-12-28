using Microsoft.Extensions.Logging;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core;

[ScopedLifetime]
public class ServiceConfiguration : IServiceConfiguration
{
    private readonly DataContext _context;
    private readonly ILoggerFactory _loggerFactory;
    private readonly IUserContextService _userContextService;
    private readonly ICacheProvider _localCache;
    private readonly IDateService _dateService;
    private readonly IBrandResolver _brandResolver;

    public ServiceConfiguration(
        DataContext context,
        ILoggerFactory loggerFactory,
        IUserContextService userContextService,
        ICacheProvider localCache,
        IDateService dateService,
        IBrandResolver brandResolver)
    {
        _context = context;
        _loggerFactory = loggerFactory;
        _userContextService = userContextService;
        _localCache = localCache;
        _dateService = dateService;
        _brandResolver = brandResolver;
    }

    public DataContext Context => _context;
    public ILoggerFactory LoggerFactory => _loggerFactory;
    public IUserContextService UserContextService => _userContextService;
    public ICacheProvider LocalCache => _localCache;
    public IDateService DateService => _dateService;
    public IBrandResolver BrandResolver => _brandResolver;
}
