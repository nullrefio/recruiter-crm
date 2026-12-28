using Microsoft.Extensions.Logging;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core;

/// <summary>
/// The bundle every <see cref="ServiceBase"/> is built from (standards.md section 8). A shared dependency is added
/// here, never injected into individual services a second time.
/// </summary>
public interface IServiceConfiguration
{
    DataContext Context { get; }
    ILoggerFactory LoggerFactory { get; }
    IUserContextService UserContextService { get; }
    ICacheProvider LocalCache { get; }
    IDateService DateService { get; }
    IBrandResolver BrandResolver { get; }
}
