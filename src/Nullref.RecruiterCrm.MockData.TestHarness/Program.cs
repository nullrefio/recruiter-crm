using System.Data.Common;
using Microsoft.Extensions.Configuration;
using Nullref.EFCore.Extensions;
using Nullref.RecruiterCrm.Infrastructure.ConfigurationProviders;
using Serilog;
using Serilog.Extensions.Logging;

namespace Nullref.RecruiterCrm.MockData.TestHarness;

/// <summary>
/// Purges a PostgreSQL database and reseeds it with the demo dataset. <b>Destructive on purpose.</b> It is a console app you run by hand
/// and is never started by the API. Configuration follows <c>StandardConfig</c>: <c>appsettings.json</c>, command-line arguments
/// (<c>--MockData:SmallTest=true</c>) and environment variables (<c>ConnectionStrings__Default</c>).
/// </summary>
/// <remarks>
/// Exit codes: 0 seeded; 1 failed or misconfigured; 2 not confirmed. The database must already be migrated
/// (run <c>Nullref.RecruiterCrm.DataStorage.Migrations</c> first).
/// </remarks>
public class Program
{
    public static async Task<int> Main(string[] args)
    {
        Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateLogger();

        try
        {
            var configuration = new ConfigurationBuilder().StandardConfig(args).Build();

            Log.Logger = new LoggerConfiguration()
                .ReadFrom.Configuration(configuration)
                .Enrich.FromLogContext()
                .CreateLogger();

            var connectionString = configuration.GetConnectionString("Default");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                Log.Fatal(
                    "No ConnectionStrings:Default value found. Set it in appsettings.development.json " +
                    "or as the ConnectionStrings__Default environment variable.");
                return 1;
            }

            var section = configuration.GetSection("MockData");
            var options = new MockDataOptions
            {
                PurgeData = Flag(section["PurgeData"], true),
                SmallTest = Flag(section["SmallTest"], false),
                ProspectCount = Number(section["ProspectCount"], MockDataSeeder.DefaultProspectCount),
                PublicBaseUrl = Text(section["PublicBaseUrl"], MockDataOptions.DemoPublicBaseUrl),
                UnsubscribeSigningKey = Text(section["UnsubscribeSigningKey"], MockDataOptions.DemoUnsubscribeSigningKey),
            };

            var target = new DbConnectionStringBuilder { ConnectionString = connectionString };
            var host = Value(target, "Host", "Server");
            var database = Value(target, "Database", "Initial Catalog");

            if (!IsLocal(host) && !Flag(section["AllowRemote"], false))
            {
                Log.Fatal(
                    "Refusing to seed '{Database}' on '{Host}': it is not a local server. Pass --MockData:AllowRemote=true if you really mean it.",
                    database, host);
                return 1;
            }

            if (options.PurgeData && !Flag(section["Confirm"], false) && !Confirmed(database, host))
                return 2;

            var dbOptions = new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<DataContext>()
                .UseRecruiterCrmNpgsql(connectionString)
                .Options;

            using var loggerFactory = new SerilogLoggerFactory(Log.Logger);
            var logger = loggerFactory.CreateLogger("MockData");

            Log.Information(
                "Seeding '{Database}' on '{Host}' (purge: {Purge}, small test: {Small}, prospects: {Prospects})",
                database, host, options.PurgeData, options.SmallTest, options.SmallTest ? 0 : options.ProspectCount);

            MockDataSet set;
            await using (var context = new DataContext(new ContextStartup(MockDataSeeder.AuditUser), dbOptions))
            {
                try
                {
                    set = await MockDataSeeder.Seed(context, options, logger);
                }
                catch (Exception exception) when (exception.ToString().Contains("does not exist", StringComparison.OrdinalIgnoreCase))
                {
                    Log.Fatal(exception, "A table is missing. Apply the migrations first: dotnet run --project Nullref.RecruiterCrm.DataStorage.Migrations");
                    return 1;
                }
            }

            Report(set, options);
            return 0;
        }
        catch (Exception exception)
        {
            Log.Fatal(exception, "Seeding failed");
            return 1;
        }
        finally
        {
            await Log.CloseAndFlushAsync();
        }
    }

    private static bool Confirmed(string database, string host)
    {
        if (Console.IsInputRedirected)
        {
            Log.Fatal("This deletes every row in '{Database}'. Input is redirected, so it cannot ask: pass --MockData:Confirm=true to go ahead.", database);
            return false;
        }

        Console.Write($"This DELETES EVERY ROW in database '{database}' on '{host}' and reseeds it.{Environment.NewLine}Type the database name to continue: ");
        if (string.Equals(Console.ReadLine()?.Trim(), database, StringComparison.Ordinal))
            return true;

        Log.Warning("Cancelled: nothing was changed");
        return false;
    }

    private static void Report(MockDataSet set, MockDataOptions options)
    {
        var summary = MockDataSeeder.Summarize(set);
        var w = Console.Out;

        w.WriteLine();
        w.WriteLine("Seeded.");
        w.WriteLine($"  {summary.Users} users, {summary.Teams} teams, {summary.Brands} brands, {summary.Templates} templates, {summary.Sequences} sequences ({summary.Steps} steps)");
        w.WriteLine($"  {summary.Prospects} prospects, {summary.ContactPoints} contact points, {summary.Consents} consent records, {summary.Suppressions} suppressions");
        w.WriteLine($"  {summary.Enrollments} enrolments, {summary.Messages} messages, {summary.Activities} activities, {summary.FollowUps} follow-ups, {summary.Handoffs} hand-offs, {summary.SavedSearches} saved searches");
        w.WriteLine($"  dated relative to {set.UtcNow:yyyy-MM-dd HH:mm} UTC; messages are in the outbox with provider 'LogOnly' (nothing was sent anywhere)");

        w.WriteLine();
        w.WriteLine($"Demo logins (every account shares the password {MockDataOptions.DemoPassword}):");
        foreach (var (email, role, team) in MockDataSeeder.DemoLogins())
            w.WriteLine($"  {email,-30} {role,-9} {(team ?? "(no team)")}");

        w.WriteLine();
        w.WriteLine("Showcase prospects (what each one shows):");
        foreach (var bundle in set.Prospects.Where(x => x.Showcase is not null))
            w.WriteLine($"  {bundle.Prospect.FirstName} {bundle.Prospect.LastName} (NPI {bundle.Prospect.Npi}, stage {bundle.Prospect.Stage}): {bundle.Showcase}");

        var stop = set.Prospects.FirstOrDefault(x => x.Prospect.Npi == MockDataSeeder.ShowcaseNpi(1));
        var phone = stop?.ContactPoints.FirstOrDefault(x => x.Type == ContactPointTypeConstants.Phone);
        var unsubscribe = set.Prospects.FirstOrDefault(x => x.Prospect.Npi == MockDataSeeder.ShowcaseNpi(2));
        var email2 = unsubscribe?.ContactPoints.FirstOrDefault(x => x.Type == ContactPointTypeConstants.Email);

        w.WriteLine();
        w.WriteLine("Exercising the webhooks and the unsubscribe link:");
        if (phone is not null)
            w.WriteLine($"  STOP: post a Twilio inbound webhook with From={phone.Value} and Body=STOP (prospect {stop!.Prospect.FirstName} {stop.Prospect.LastName}).");
        if (email2 is not null)
        {
            w.WriteLine($"  Unsubscribe: {UnsubscribeToken.BuildUrl(options.PublicBaseUrl, options.UnsubscribeSigningKey, email2.Id)}");
            w.WriteLine($"  (prospect {unsubscribe!.Prospect.FirstName} {unsubscribe.Prospect.LastName}, contact point {email2.Id})");
        }

        w.WriteLine("  Any other email contact point: UnsubscribeToken.Create(Messaging:UnsubscribeSigningKey, contactPointId), then GET {Messaging:PublicBaseUrl}/unsubscribe/<token>.");
        w.WriteLine("  The tokens only verify against an API that holds the same key. Run the API with:");
        w.WriteLine($"    Messaging__PublicBaseUrl={options.PublicBaseUrl}");
        w.WriteLine($"    Messaging__UnsubscribeSigningKey={options.UnsubscribeSigningKey}");
        w.WriteLine("    (and leave Messaging__SmsEnabled / Messaging__EmailEnabled off: the log-only sender is used)");
    }

    private static bool IsLocal(string host)
        => host.Length == 0 || host is "localhost" or "127.0.0.1" or "::1" or "[::1]" or "host.docker.internal";

    private static string Value(DbConnectionStringBuilder builder, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (builder.TryGetValue(key, out var value) && value is not null)
                return value.ToString() ?? string.Empty;
        }

        return string.Empty;
    }

    private static bool Flag(string? text, bool fallback)
        => bool.TryParse(text, out var value) ? value : fallback;

    private static int Number(string? text, int fallback)
        => int.TryParse(text, out var value) && value >= 0 ? value : fallback;

    private static string Text(string? text, string fallback)
        => string.IsNullOrWhiteSpace(text) ? fallback : text.Trim();
}
