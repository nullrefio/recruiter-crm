using Nullref.Common.ModelBases.Exceptions;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Setup.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Setup.Services;

namespace Nullref.RecruiterCrm.WebsiteApi.Commands;

/// <summary>
/// The only way to create the first administrator: an explicit operator command, <c>dotnet run --project Nullref.RecruiterCrm.WebsiteApi -- seed-first-admin</c>
/// (or the same argument on the published binary), with the account described by configuration. The API never does this itself at
/// startup (standards.md appendix A: no seeding from API startup) and there is no endpoint for it.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why a command and not an endpoint.</b> An anonymous "create the first admin" endpoint is a race anyone on the network can win on
/// a fresh deployment, and <c>SetupService</c>'s "is the user table empty" guard is a read followed by a write (not atomic). As a
/// command run by whoever has the deployment's environment, neither problem exists. The service's guard still applies, so running it
/// against a database that already has users changes nothing and exits non-zero.
/// </para>
/// <para>
/// <b>Configuration</b> (environment variables, double underscore; the password is never on the command line, where shell history
/// keeps it): <c>SeedAdmin__Email</c>, <c>SeedAdmin__Password</c> (must meet <c>PasswordPolicy</c>), <c>SeedAdmin__FirstName</c>,
/// <c>SeedAdmin__LastName</c>, optionally <c>SeedAdmin__TimeZoneId</c>. It builds the host (so it uses the API's own database
/// connection) but never starts it: no request is served and no recurring job runs. The password is never logged.
/// </para>
/// <para>Exit codes: 0 created; 2 users already exist; 3 the account details were refused (the field names are logged, not the values); 1 anything else.</para>
/// </remarks>
public static class SeedFirstAdminCommand
{
    public const string Name = "seed-first-admin";

    public const string ConfigurationSection = "SeedAdmin";

    public static async Task<int> Run(IServiceProvider services, IConfiguration configuration)
    {
        using var scope = services.CreateScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(SeedFirstAdminCommand));

        var section = configuration.GetSection(ConfigurationSection);
        var model = new SeedFirstAdminModel
        {
            Email = section["Email"] ?? string.Empty,
            Password = section["Password"] ?? string.Empty,
            FirstName = section["FirstName"] ?? string.Empty,
            LastName = section["LastName"] ?? string.Empty,
            TimeZoneId = section["TimeZoneId"],
        };

        try
        {
            var setup = scope.ServiceProvider.GetRequiredService<ISetupService>();
            var admin = await setup.SeedFirstAdmin(model);
            logger.LogInformation("The first administrator {Email} was created.", admin.Email);
            return 0;
        }
        catch (EntityExistsException)
        {
            logger.LogError("Users already exist, so no administrator was created. This command only works on an empty user table.");
            return 2;
        }
        catch (RequestValidationException e)
        {
            logger.LogError("The administrator details were refused. Check: {Fields}", string.Join(", ", e.Errors.Keys));
            return 3;
        }
        catch (Exception e)
        {
            logger.LogError(e, "The first administrator could not be created");
            return 1;
        }
    }
}
