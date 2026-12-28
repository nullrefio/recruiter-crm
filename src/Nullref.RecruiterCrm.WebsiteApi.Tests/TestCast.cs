namespace Nullref.RecruiterCrm.WebsiteApi.Tests;

/// <summary>
/// The people and rows <see cref="CustomWebApplicationFactory"/> puts in the database before a test runs, so a test can sign in as
/// someone and know what that person may see. Same shape as the service tests' cast: team A has a team lead, a recruiter and a viewer;
/// team B has a recruiter; one admin has no team. Everyone's password is <see cref="CustomWebApplicationFactory.TestPassword"/>.
/// </summary>
public sealed class TestCast
{
    public const string AdminEmail = "admin@example.com";
    public const string TeamLeadEmail = "lead.a@example.com";
    public const string RecruiterAEmail = "recruiter.a1@example.com";
    public const string RecruiterBEmail = "recruiter.b1@example.com";
    public const string ViewerEmail = "viewer.a@example.com";

    /// <summary>The phone number on <see cref="ProspectAId"/>, with text consent: what a STOP from the webhook test must opt out.</summary>
    public const string ProspectAPhone = "+14045550123";

    /// <summary>The email address on <see cref="ProspectAId"/>, with email consent: what the unsubscribe link must opt out.</summary>
    public const string ProspectAEmail = "pat.a@example.com";

    public const string ProspectASecondEmail = "pat.a.second@example.com";

    public Guid TeamAId { get; init; }
    public Guid TeamBId { get; init; }
    public Guid AdminId { get; init; }
    public Guid TeamLeadId { get; init; }
    public Guid RecruiterAId { get; init; }
    public Guid RecruiterBId { get; init; }
    public Guid ViewerId { get; init; }

    /// <summary>Owned by recruiter A: visible to recruiter A, the team lead and the admin; a 404 for recruiter B.</summary>
    public Guid ProspectAId { get; init; }

    /// <summary>Owned by recruiter B: team B, so not visible to team A's lead.</summary>
    public Guid ProspectBId { get; init; }

    public Guid PhoneContactPointAId { get; init; }
    public Guid EmailContactPointAId { get; init; }

    /// <summary>A second address on <see cref="ProspectAId"/>, used only by the test that proves a GET of the unsubscribe link changes nothing.</summary>
    public Guid SecondEmailContactPointAId { get; init; }
}
