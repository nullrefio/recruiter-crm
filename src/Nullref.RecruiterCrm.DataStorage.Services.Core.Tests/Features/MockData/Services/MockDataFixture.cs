using Nullref.RecruiterCrm.MockData;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.MockData.Services;

/// <summary>
/// Builds the demo dataset once per test class (it takes a moment and the tests only read it). The clock is fixed at 17:00 UTC on
/// 10 March 2026 (13:00 in New York, 10:00 in Los Angeles), so texts are inside quiet hours everywhere in the US, and the password
/// hash is a fixed string because real hashing is slow on purpose.
/// </summary>
public sealed class MockDataFixture
{
    public static readonly DateTime Now = new(2026, 3, 10, 17, 0, 0, DateTimeKind.Utc);

    public const string FakeHash = "fixed-test-hash";

    public MockDataSet Full { get; }

    public MockDataSet Small { get; }

    public MockDataFixture()
    {
        Full = MockDataSeeder.Build(Options());
        Small = MockDataSeeder.Build(Options(small: true));
    }

    public static MockDataOptions Options(bool small = false, int? prospects = null, string? passwordHash = FakeHash)
        => new()
        {
            UtcNow = Now,
            PasswordHash = passwordHash,
            SmallTest = small,
            ProspectCount = prospects ?? MockDataSeeder.DefaultProspectCount,
        };
}
