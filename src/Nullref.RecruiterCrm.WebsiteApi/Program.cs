using System.Globalization;
using Nullref.RecruiterCrm.WebsiteApi.Commands;
using Serilog;

namespace Nullref.RecruiterCrm.WebsiteApi;

public class Program
{
    public static void Main(string[] args)
    {
        // Bootstrap logger: active during startup until the configured logger is built.
        Log.Logger = new LoggerConfiguration()
            .WriteTo.Console()
            .CreateBootstrapLogger();

        try
        {
            // Money, dates and number formatting never depend on the host's locale (standards.md section 18).
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("en-US");
            CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("en-US");

            var builder = WebApplication.CreateBuilder(args);

            // Configuration is WebApplication's own default chain (appsettings.json, appsettings.{Environment}.json, user secrets in
            // Development, environment variables, command line), not StandardConfig: StandardConfig clears the sources, which would
            // also discard the settings WebApplicationFactory injects for the integration tests. The console runnables (migrations,
            // TestHarness) do use StandardConfig. Deliberate and the same call the reference app makes; see AGENTS.md. Secrets still come
            // from environment variables (ConnectionStrings__Default, Jwt__SigningKey, ...), and the committed appsettings.json
            // holds none.

            builder.Host.UseSerilog((context, services, configuration) => configuration
                .ReadFrom.Configuration(context.Configuration)
                .ReadFrom.Services(services)
                .Enrich.FromLogContext(), preserveStaticLogger: true);

            var startup = new Startup(builder.Configuration, builder.Environment);
            startup.ConfigureServices(builder.Services);

            var app = builder.Build();

            // An explicit operator command, never something the running API does: "dotnet run --project ... -- seed-first-admin".
            // It builds the host (so it uses the same configuration and database as the API) but never starts it, so no request is
            // served and no recurring job runs. See SeedFirstAdminCommand.
            if (args.Length > 0 && string.Equals(args[0], SeedFirstAdminCommand.Name, StringComparison.OrdinalIgnoreCase))
            {
                Environment.ExitCode = SeedFirstAdminCommand.Run(app.Services, builder.Configuration).GetAwaiter().GetResult();
                return;
            }

            startup.Configure(app);
            app.Run();
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Application terminated unexpectedly");
            Environment.ExitCode = 1;
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }
}
