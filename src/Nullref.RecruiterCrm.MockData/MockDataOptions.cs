namespace Nullref.RecruiterCrm.MockData;

/// <summary>What <see cref="MockDataSeeder"/> builds and how.</summary>
public sealed class MockDataOptions
{
    /// <summary>The one password every seeded account shares. It meets <see cref="PasswordPolicy"/>.</summary>
    public const string DemoPassword = "Demo-password-1";

    /// <summary>
    /// Where the unsubscribe links written into seeded email bodies point, and the key their tokens are signed with. A token is only valid
    /// against the API that holds the same key, so run the API with <c>Messaging:UnsubscribeSigningKey</c> set to this value (or pass the
    /// API's own key in <see cref="UnsubscribeSigningKey"/> when seeding). The key is a demo value, not a secret.
    /// </summary>
    public const string DemoPublicBaseUrl = "http://localhost:6270";

    public const string DemoUnsubscribeSigningKey = "demo-unsubscribe-signing-key-0123456789abcdef";

    /// <summary>Delete every row first. The default, because the demo set is only consistent when it is the whole database.</summary>
    public bool PurgeData { get; set; } = true;

    /// <summary>
    /// The minimal fixture the test projects use: the reference data (brands, teams, users, templates, sequences) and the 15 hand-built
    /// showcase prospects, and no random ones.
    /// </summary>
    public bool SmallTest { get; set; }

    /// <summary>How many random prospects to add after the showcase ones. Ignored when <see cref="SmallTest"/> is set.</summary>
    public int ProspectCount { get; set; } = MockDataSeeder.DefaultProspectCount;

    public string PublicBaseUrl { get; set; } = DemoPublicBaseUrl;

    public string UnsubscribeSigningKey { get; set; } = DemoUnsubscribeSigningKey;

    /// <summary>
    /// The password hash every seeded user gets. Null hashes <see cref="DemoPassword"/> once (PBKDF2 is slow on purpose). Tests pass a
    /// fixed string here so two builds can be compared byte for byte.
    /// </summary>
    public string? PasswordHash { get; set; }

    /// <summary>"Now". Null means the real UTC clock. Everything is dated relative to it, so a fixed value gives the identical dataset.</summary>
    public DateTime? UtcNow { get; set; }
}
