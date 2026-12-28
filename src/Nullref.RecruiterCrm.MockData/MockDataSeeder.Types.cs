namespace Nullref.RecruiterCrm.MockData;

public static partial class MockDataSeeder
{
    internal enum ConsentGrant
    {
        None = 0,
        Granted = 1,
        Pending = 2,
    }

    /// <summary>What the prospect's outreach looks like. What actually happens (sent, blocked, completed, still waiting) is worked out by the simulation.</summary>
    internal enum Journey
    {
        /// <summary>No sequence, no calls: a lead nobody has touched.</summary>
        Untouched = 0,

        /// <summary>Enrolled in a sequence some time ago; the simulation runs it to now.</summary>
        Enrolled = 1,

        /// <summary>Enrolled a moment ago; the first step is not due yet.</summary>
        Queued = 2,

        /// <summary>Enrolled with the first step due minutes ago and not yet dispatched.</summary>
        DueNow = 3,

        /// <summary>Only phone calls (no answer, voicemail).</summary>
        CallsOnly = 4,

        /// <summary>Enrolled, then paused by the recruiter before step 2 or 3.</summary>
        Paused = 5,
    }

    internal enum EventKind
    {
        None = 0,

        /// <summary>The prospect replies to the Nth message; the sequence stops and the owner gets a follow-up.</summary>
        Reply = 1,

        /// <summary>The prospect texts STOP: consent withdrawn, number suppressed, sequence stopped.</summary>
        Stop = 2,

        /// <summary>The prospect uses the email unsubscribe link: email consent withdrawn, address suppressed, the sequence goes on.</summary>
        Unsub = 3,

        /// <summary>An email hard-bounces: the message fails, the address is suppressed.</summary>
        Bounce = 4,

        /// <summary>A recruiter moves the prospect to Do not contact.</summary>
        ManualDnc = 5,
    }

    internal enum Sentiment
    {
        Positive = 0,
        Neutral = 1,
        Negative = 2,
    }

    /// <summary>The decisions about one prospect. The random draw fills one in; a showcase prospect is written out by hand. <see cref="ProspectBuilder"/> turns it into rows.</summary>
    internal sealed class Draft
    {
        public int Index { get; set; }
        public string Npi { get; set; } = string.Empty;
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Profession { get; set; } = string.Empty;
        public string Specialty { get; set; } = string.Empty;
        public string TaxonomyCode { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public string StateCode { get; set; } = string.Empty;
        public string PostalCode { get; set; } = string.Empty;

        /// <summary>Null = unknown, so texts are withheld.</summary>
        public string? TimeZoneId { get; set; }

        public string? Notes { get; set; }
        public string? Showcase { get; set; }

        public AppUser Owner { get; set; } = null!;
        public Brand Brand { get; set; } = null!;
        public ProspectStageConstants Stage { get; set; } = ProspectStageConstants.New;
        public DateTime SourcedAt { get; set; }

        /// <summary>E.164 phone numbers (always +1AAA55501xx) and example.com email addresses; null = none.</summary>
        public string? PersonalPhone { get; set; }
        public string? PracticePhone { get; set; }
        public string? PersonalEmail { get; set; }
        public string? PracticeEmail { get; set; }

        public ConsentGrant Sms { get; set; }
        public ConsentGrant Email { get; set; }
        public ConsentMethodConstants SmsMethod { get; set; } = ConsentMethodConstants.WebForm;
        public ConsentMethodConstants EmailMethod { get; set; } = ConsentMethodConstants.WebForm;

        /// <summary>Consent arrives after the first step was already due, so that step is blocked (NoConsent) and a later one goes out.</summary>
        public bool LateConsent { get; set; }

        /// <summary>A recruiter put the phone on the suppression list although SMS consent is still granted.</summary>
        public bool ManualPhoneSuppression { get; set; }

        public Journey Journey { get; set; }
        public int SequenceNumber { get; set; } = 1;
        public bool SecondEnrollment { get; set; }
        public int Calls { get; set; }

        public EventKind Event { get; set; }
        public int EventAfterSent { get; set; } = 1;
        public double EventDelayHours { get; set; } = 4;
        public Sentiment Sentiment { get; set; }

        /// <summary>Exact time of the event, overriding "after the Nth message plus a delay" (showcase prospects only).</summary>
        public DateTime? EventAt { get; set; }

        /// <summary>The reply's follow-up stays open even though it is old (showcase prospects only).</summary>
        public bool KeepReplyFollowUpOpen { get; set; }

        /// <summary>An extra open follow-up due later today in the owner's day.</summary>
        public bool FollowUpDueToday { get; set; }

        public HandoffSyncStatusConstants? Handoff { get; set; }

        /// <summary>Why the hand-off failed (only when <see cref="Handoff"/> is Failed).</summary>
        public string? HandoffError { get; set; }

        /// <summary>The practice phone also has SMS consent on file. The gate still refuses to text it (a practice line is never texted).</summary>
        public bool PracticePhoneSmsConsent { get; set; }

        public bool PracticeEmailConsent { get; set; }

        /// <summary>A recruiter put the personal email on the suppression list although email consent is still granted.</summary>
        public bool ManualEmailSuppression { get; set; }

        /// <summary>When the first enrollment started. Null = worked out from the journey.</summary>
        public DateTime? EnrolledAt { get; set; }

        /// <summary>Adds an open follow-up that fell due this many days ago (0 = none).</summary>
        public int OverdueFollowUpDays { get; set; }

        /// <summary>The last logged call was a real conversation.</summary>
        public bool CallsSpoke { get; set; }
    }

    internal sealed class StepInfo
    {
        public SequenceStep Step { get; init; } = null!;
        public MessageTemplate Template { get; init; } = null!;
    }

    internal sealed class SequenceInfo
    {
        public Sequence Sequence { get; init; } = null!;
        public List<StepInfo> Steps { get; } = [];
    }

    /// <summary>Hands out unique phone numbers, all in the reserved fictional range +1 AAA 555 0100 to 0199.</summary>
    internal sealed class PhoneAllocator
    {
        private readonly HashSet<string> _used = new(StringComparer.Ordinal);
        private readonly Dictionary<int, int> _cursor = new();
        private readonly int[] _allCodes;

        public PhoneAllocator()
        {
            _allCodes = Cities.SelectMany(x => x.AreaCodes).Distinct().OrderBy(x => x).ToArray();
        }

        public static string Format(int areaCode, int suffix) => $"+1{areaCode}55501{suffix:D2}";

        public static string Display(string e164) => $"({e164.Substring(2, 3)}) {e164.Substring(5, 3)}-{e164.Substring(8, 4)}";

        public void Reserve(string e164) => _used.Add(e164);

        public bool IsUsed(string e164) => _used.Contains(e164);

        /// <summary>The next free number in one of the preferred area codes, else in any area code.</summary>
        public string Allocate(IEnumerable<int> preferredAreaCodes)
        {
            foreach (var code in preferredAreaCodes.Concat(_allCodes))
            {
                var number = Next(code);
                if (number is not null)
                    return number;
            }

            throw new InvalidOperationException("Every reserved 555-01xx number is in use. Reduce the prospect count.");
        }

        private string? Next(int areaCode)
        {
            var k = _cursor.GetValueOrDefault(areaCode);
            while (k < 100)
            {
                // 37 is coprime with 100, so k = 0..99 visits every suffix once, in a scattered order.
                var candidate = Format(areaCode, (k * 37 + 11) % 100);
                k++;
                if (_used.Add(candidate))
                {
                    _cursor[areaCode] = k;
                    return candidate;
                }
            }

            _cursor[areaCode] = k;
            return null;
        }
    }

    /// <summary>Hands out unique example.com addresses.</summary>
    internal sealed class EmailAllocator
    {
        private readonly HashSet<string> _used = new(StringComparer.OrdinalIgnoreCase);

        public void Reserve(string email) => _used.Add(email);

        public string Personal(string first, string last) => Unique($"{Clean(first)}.{Clean(last)}");

        public string Practice(string last) => Unique($"frontdesk.{Clean(last)}");

        private string Unique(string local)
        {
            var candidate = $"{local}@example.com";
            for (var n = 2; !_used.Add(candidate); n++)
                candidate = $"{local}{n}@example.com";
            return candidate;
        }

        public static string Clean(string name)
            => new(name.ToLowerInvariant().Where(c => c is >= 'a' and <= 'z' or >= '0' and <= '9').ToArray());
    }

    /// <summary>The state shared by every prospect build: the reference rows and the allocators.</summary>
    internal sealed class BuildContext
    {
        public DateTime Now { get; init; }
        public MockDataSet Set { get; init; } = null!;
        public MockDataOptions Options { get; init; } = null!;
        public Dictionary<string, Brand> BrandsByCode { get; } = new(StringComparer.Ordinal);
        public Dictionary<Guid, AppUser> UsersById { get; } = new();
        public List<AppUser> Team1Owners { get; } = [];
        public List<AppUser> Team2Owners { get; } = [];
        public List<SequenceInfo> Sequences { get; } = [];
        public PhoneAllocator Phones { get; } = new();
        public EmailAllocator Emails { get; } = new();

        public IEnumerable<AppUser> Owners => Team1Owners.Concat(Team2Owners);
    }
}
