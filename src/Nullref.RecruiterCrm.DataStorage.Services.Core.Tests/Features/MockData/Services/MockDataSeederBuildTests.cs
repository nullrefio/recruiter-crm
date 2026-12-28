using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Message.Utilities;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.MessageTemplate.Utilities;
using Nullref.RecruiterCrm.MockData;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.MockData.Services;

/// <summary>
/// The demo dataset, built in memory (no database). These tests check what the data promises: the counts, the reserved ranges, that
/// it is deterministic, and above all that the history it shows is history the real pipeline could have produced.
/// </summary>
public class MockDataSeederBuildTests : IClassFixture<MockDataFixture>
{
    private static readonly Regex ReservedPhone = new(@"^\+1[2-9]\d\d55501\d\d$", RegexOptions.CultureInvariant);

    private static DateTime Now => MockDataFixture.Now;

    private readonly MockDataSet _full;
    private readonly MockDataSet _small;

    public MockDataSeederBuildTests(MockDataFixture fixture)
    {
        _full = fixture.Full;
        _small = fixture.Small;
    }

    // ------------------------------------------------------------------------------------------ counts

    [Fact]
    public void Build_Default_MakesTheDocumentedReferenceData()
    {
        Assert.Equal(5, _full.Brands.Count);
        Assert.Equal(2, _full.Teams.Count);
        Assert.Equal(12, _full.Users.Count);
        Assert.Equal(1, _full.Users.Count(x => x.Role == UserRoleConstants.Admin));
        Assert.Equal(2, _full.Users.Count(x => x.Role == UserRoleConstants.TeamLead));
        Assert.Equal(8, _full.Users.Count(x => x.Role == UserRoleConstants.Recruiter));
        Assert.Equal(1, _full.Users.Count(x => x.Role == UserRoleConstants.Viewer));
        Assert.Equal(8, _full.Templates.Count);
        Assert.Equal(3, _full.Sequences.Count);
        Assert.Equal(9, _full.Steps.Count);
        Assert.Equal(12, _full.SavedSearches.Count);
        Assert.Equal(5, _full.Suppressions.Count);
    }

    [Fact]
    public void Build_Default_MakesAThousandProspectsOfWhichFifteenAreShowcases()
    {
        Assert.Equal(1000, _full.Prospects.Count);
        Assert.Equal(MockDataSeeder.ShowcaseCount, _full.Prospects.Count(x => x.Showcase is not null));
        Assert.Equal(
            Enumerable.Range(1, MockDataSeeder.ShowcaseCount).Select(MockDataSeeder.ShowcaseNpi).OrderBy(x => x),
            _full.Prospects.Where(x => x.Showcase is not null).Select(x => x.Prospect.Npi!).OrderBy(x => x));
    }

    [Fact]
    public void Build_SmallTest_HasTheReferenceDataAndOnlyTheShowcaseProspects()
    {
        Assert.Equal(MockDataSeeder.ShowcaseCount, _small.Prospects.Count);
        Assert.All(_small.Prospects, x => Assert.NotNull(x.Showcase));
        Assert.Equal(12, _small.Users.Count);
        Assert.Equal(3, _small.Sequences.Count);
    }

    [Fact]
    public void Build_Default_UsesBothTeamsAndEveryBrand()
    {
        var owners = _full.Prospects.Select(x => x.Prospect.OwnerUserId).Distinct().ToList();
        var teams = _full.Users.Where(x => owners.Contains(x.Id)).Select(x => x.TeamId).Distinct().ToList();

        Assert.Equal(2, teams.Count);
        Assert.Equal(10, owners.Count);
        Assert.All(_full.Users.Where(x => owners.Contains(x.Id)), x => Assert.True(x.Role is UserRoleConstants.TeamLead or UserRoleConstants.Recruiter));
        Assert.Equal(_full.Brands.Count, _full.Prospects.Select(x => x.Prospect.BrandId).Distinct().Count());
    }

    // ------------------------------------------------------------------------------------------ determinism

    [Fact]
    public void Build_SameOptions_GivesIdenticalData()
    {
        var first = MockDataSeeder.Build(MockDataFixture.Options(prospects: 80));
        var second = MockDataSeeder.Build(MockDataFixture.Options(prospects: 80));

        Assert.Equal(Signature(first), Signature(second));
    }

    [Fact]
    public void Build_AtAnotherTime_KeepsTheSameIds()
    {
        var later = MockDataFixture.Options(prospects: 80);
        later.UtcNow = Now.AddDays(3);
        var first = MockDataSeeder.Build(MockDataFixture.Options(prospects: 80));
        var second = MockDataSeeder.Build(later);

        Assert.Equal(first.Users.Select(x => x.Id), second.Users.Select(x => x.Id));
        Assert.Equal(first.Sequences.Select(x => x.Id), second.Sequences.Select(x => x.Id));
        Assert.Equal(first.Prospects.Select(x => x.Prospect.Id), second.Prospects.Select(x => x.Prospect.Id));
        Assert.NotEqual(Signature(first), Signature(second));
    }

    private static string Signature(MockDataSet set)
    {
        var text = new StringBuilder();
        foreach (var bundle in set.Prospects)
        {
            var p = bundle.Prospect;
            text.Append(p.Id).Append('|').Append(p.Npi).Append('|').Append(p.Stage).Append('|').Append(p.StageChangedTimestamp?.Ticks).Append('|').Append(p.OwnerUserId).AppendLine();
            foreach (var x in bundle.ContactPoints)
                text.Append(x.Id).Append('|').Append(x.Value).Append('|').Append(x.IsActive).AppendLine();
            foreach (var x in bundle.Consents)
                text.Append(x.Id).Append('|').Append(x.Status).Append('|').Append(x.ConsentTimestamp.Ticks).Append('|').Append(x.WithdrawnTimestamp?.Ticks).AppendLine();
            foreach (var x in bundle.Enrollments)
                text.Append(x.Id).Append('|').Append(x.Status).Append('|').Append(x.CurrentStepNumber).Append('|').Append(x.NextSendTimestamp?.Ticks).AppendLine();
            foreach (var x in bundle.Messages)
                text.Append(x.Id).Append('|').Append(x.Status).Append('|').Append(x.Body).Append('|').Append(x.ProviderMessageId).AppendLine();
            foreach (var x in bundle.Activities)
                text.Append(x.Id).Append('|').Append(x.Outcome).Append('|').Append(x.OccurredTimestamp.Ticks).AppendLine();
            foreach (var x in bundle.FollowUps)
                text.Append(x.Id).Append('|').Append(x.Title).Append('|').Append(x.IsDone).Append('|').Append(x.DueTimestamp.Ticks).AppendLine();
            foreach (var x in bundle.Suppressions)
                text.Append(x.Id).Append('|').Append(x.NormalizedValue).Append('|').Append(x.Reason).AppendLine();
            if (bundle.Handoff is { } h)
                text.Append(h.Id).Append('|').Append(h.SyncStatus).Append('|').Append(h.HirehubCandidateId).AppendLine();
        }

        foreach (var x in set.SavedSearches)
            text.Append(x.Id).Append('|').Append(x.CriteriaJson).Append('|').Append(x.LastResultCount).AppendLine();

        return text.ToString();
    }

    // ------------------------------------------------------------------------------------------ reserved ranges

    /// <summary>Not the log-only sender, and not the "(none)" the product writes on a blocked message with nowhere to go.</summary>
    private static bool IsRealAddress(string value) => value is not ("log-only" or "(none)");

    [Fact]
    public void Build_Default_EveryPhoneNumberIsInTheReservedFictionalRange()
    {
        var phones = _full.AllContactPoints.Where(x => x.Type == ContactPointTypeConstants.Phone).Select(x => x.Value)
            .Concat(_full.AllSuppressions.Where(x => x.Type == ContactPointTypeConstants.Phone).Select(x => x.NormalizedValue))
            .Concat(_full.AllMessages.Where(x => x.Channel == ChannelConstants.Sms).SelectMany(x => new[] { x.FromAddress, x.ToAddress }).Where(IsRealAddress))
            .ToList();

        Assert.NotEmpty(phones);
        Assert.All(phones, x => Assert.Matches(ReservedPhone, x));
    }

    [Fact]
    public void Build_Default_EveryEmailAddressIsAtExampleDotCom()
    {
        var emails = _full.AllContactPoints.Where(x => x.Type == ContactPointTypeConstants.Email).Select(x => x.Value)
            .Concat(_full.AllSuppressions.Where(x => x.Type == ContactPointTypeConstants.Email).Select(x => x.NormalizedValue))
            .Concat(_full.Users.Select(x => x.Email))
            .Concat(_full.AllMessages.Where(x => x.Channel == ChannelConstants.Email).SelectMany(x => new[] { x.FromAddress, x.ToAddress }).Where(IsRealAddress))
            .ToList();

        Assert.NotEmpty(emails);
        Assert.All(emails, x => Assert.EndsWith("@example.com", x));
        Assert.All(emails, x => Assert.Equal(x.ToLowerInvariant(), x));
    }

    [Fact]
    public void Build_Default_ContactValuesAreAlreadyNormalised()
    {
        Assert.All(_full.AllContactPoints, x =>
        {
            Assert.True(ContactValueNormalizer.TryNormalize(x.Type, x.Value, out var normalized));
            Assert.Equal(x.Value, normalized);
        });
    }

    [Fact]
    public void Build_Default_EveryNpiIsValidAndUnique()
    {
        var npis = _full.Prospects.Select(x => x.Prospect.Npi).ToList();

        Assert.All(npis, x => Assert.True(SyntheticNpi.IsValid(x), x));
        Assert.Equal(npis.Count, npis.Distinct().Count());
    }

    [Fact]
    public void Build_Default_NoValueIsSharedBetweenTwoProspects()
    {
        var points = _full.AllContactPoints.Select(x => (x.Type, x.Value)).ToList();

        Assert.Equal(points.Count, points.Distinct().Count());
    }

    // ------------------------------------------------------------------------------------------ ids and dates

    [Fact]
    public void Build_Default_EveryIdIsSetAndUnique()
    {
        var ids = new List<Guid>();
        ids.AddRange(_full.Brands.Select(x => x.Id));
        ids.AddRange(_full.Teams.Select(x => x.Id));
        ids.AddRange(_full.Users.Select(x => x.Id));
        ids.AddRange(_full.Templates.Select(x => x.Id));
        ids.AddRange(_full.Sequences.Select(x => x.Id));
        ids.AddRange(_full.Steps.Select(x => x.Id));
        ids.AddRange(_full.SavedSearches.Select(x => x.Id));
        ids.AddRange(_full.AllSuppressions.Select(x => x.Id));
        ids.AddRange(_full.Prospects.Select(x => x.Prospect.Id));
        ids.AddRange(_full.AllContactPoints.Select(x => x.Id));
        ids.AddRange(_full.AllConsents.Select(x => x.Id));
        ids.AddRange(_full.AllEnrollments.Select(x => x.Id));
        ids.AddRange(_full.AllMessages.Select(x => x.Id));
        ids.AddRange(_full.AllActivities.Select(x => x.Id));
        ids.AddRange(_full.AllFollowUps.Select(x => x.Id));
        ids.AddRange(_full.Prospects.Where(x => x.Handoff is not null).Select(x => x.Handoff!.Id));

        Assert.DoesNotContain(Guid.Empty, ids);
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Fact]
    public void Build_Default_EveryDateIsUtcAndSet()
    {
        var rows = new List<object>();
        rows.AddRange(_full.Prospects.Select(x => x.Prospect));
        rows.AddRange(_full.AllContactPoints);
        rows.AddRange(_full.AllConsents);
        rows.AddRange(_full.AllEnrollments);
        rows.AddRange(_full.AllMessages);
        rows.AddRange(_full.AllActivities);
        rows.AddRange(_full.AllFollowUps);
        rows.AddRange(_full.Prospects.Where(x => x.Handoff is not null).Select(x => x.Handoff!));
        rows.AddRange(_full.SavedSearches);

        foreach (var row in rows)
        {
            foreach (var property in row.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public))
            {
                if (property.Name is "CreatedTimestamp" or "ModifiedTimestamp")
                    continue; // stamped by Persist, not by Build

                if (property.PropertyType == typeof(DateTime))
                {
                    var value = (DateTime)property.GetValue(row)!;
                    Assert.True(value.Kind == DateTimeKind.Utc && value != default, $"{row.GetType().Name}.{property.Name} = {value:O}");
                }
                else if (property.PropertyType == typeof(DateTime?) && property.GetValue(row) is DateTime nullable)
                {
                    Assert.True(nullable.Kind == DateTimeKind.Utc && nullable != default, $"{row.GetType().Name}.{property.Name} = {nullable:O}");
                }
            }
        }
    }

    [Fact]
    public void Build_Default_NothingHappenedInTheFuture()
    {
        Assert.All(_full.AllMessages, x => Assert.True((x.SentTimestamp ?? x.ReceivedTimestamp ?? Now) <= Now));
        Assert.All(_full.AllMessages, x => Assert.True((x.DeliveredTimestamp ?? Now) <= Now));
        Assert.All(_full.AllActivities, x => Assert.True(x.OccurredTimestamp <= Now));
        Assert.All(_full.AllConsents, x => Assert.True(x.ConsentTimestamp <= Now && (x.WithdrawnTimestamp ?? Now) <= Now));
        Assert.All(_full.AllEnrollments, x => Assert.True(x.EnrolledTimestamp <= Now && (x.CompletedTimestamp ?? Now) <= Now));
        Assert.All(_full.AllFollowUps, x => Assert.True((x.CompletedTimestamp ?? Now) <= Now));
        Assert.All(_full.Prospects, x => Assert.True((x.Prospect.StageChangedTimestamp ?? Now) <= Now));
        Assert.All(_full.AllSuppressions, x => Assert.True(_full.SuppressedAt[(x.Type, x.NormalizedValue)] <= Now));
        Assert.All(_full.Prospects.Where(x => x.Handoff is not null), x => Assert.True(x.Handoff!.HandedOffTimestamp <= Now));
    }

    [Fact]
    public void Build_Default_TheHistoryCoversAboutNinetyDays()
    {
        var earliest = _full.AllActivities.Min(x => x.OccurredTimestamp);
        var latest = _full.AllActivities.Max(x => x.OccurredTimestamp);

        Assert.True(earliest < Now.AddDays(-60), earliest.ToString("O"));
        Assert.True(earliest > Now.AddDays(-92), earliest.ToString("O"));
        Assert.True(latest > Now.AddDays(-1), latest.ToString("O"));
    }

    [Fact]
    public void Build_Default_EveryRowHasTheTimeItShouldReadAsCreated()
    {
        Assert.All(_full.Prospects, x => Assert.True(_full.CreatedAt.ContainsKey(x.Prospect)));
        Assert.All(_full.AllMessages, x => Assert.True(_full.CreatedAt.ContainsKey(x)));
        Assert.All(_full.AllActivities, x => Assert.Equal(x.OccurredTimestamp, _full.CreatedAt[x]));
        Assert.All(_full.AllConsents, x => Assert.Equal(x.ConsentTimestamp, _full.CreatedAt[x]));
        Assert.All(_full.AllEnrollments, x => Assert.Equal(x.EnrolledTimestamp, _full.CreatedAt[x]));
        Assert.All(_full.Prospects, x => Assert.True(_full.CreatedAt[x.Prospect] <= x.Prospect.StageChangedTimestamp.GetValueOrDefault(Now)));
    }

    // ------------------------------------------------------------------------------------------ users

    [Fact]
    public void Build_Default_UsersAreUniqueLowerCaseAndShareOnePolicyCompliantPassword()
    {
        Assert.Equal(_full.Users.Count, _full.Users.Select(x => x.Email).Distinct().Count());
        Assert.All(_full.Users, x => Assert.Equal(x.Email.ToLowerInvariant(), x.Email));
        Assert.All(_full.Users, x => Assert.Equal(MockDataFixture.FakeHash, x.PasswordHash));
        Assert.All(_full.Users, x => Assert.True(UsTimeZones.IsKnown(x.TimeZoneId), x.TimeZoneId));
        Assert.Null(PasswordPolicy.Validate(MockDataOptions.DemoPassword));
    }

    [Fact]
    public void Build_Default_EachTeamHasItsLeadAndTheAdminHasNoTeam()
    {
        foreach (var team in _full.Teams)
        {
            var lead = Assert.Single(_full.Users, x => x.TeamId == team.Id && x.Role == UserRoleConstants.TeamLead);
            Assert.Equal(lead.Id, team.LeadUserId);
        }

        Assert.Null(Assert.Single(_full.Users, x => x.Role == UserRoleConstants.Admin).TeamId);
        Assert.All(_full.Users.Where(x => x.Role != UserRoleConstants.Admin), x => Assert.NotNull(x.TeamId));
    }

    [Fact]
    public void DemoLogins_ListsEveryUserWithTheirEmail()
    {
        var logins = MockDataSeeder.DemoLogins();

        Assert.Equal(_full.Users.Select(x => x.Email).OrderBy(x => x), logins.Select(x => x.Email).OrderBy(x => x));
    }

    // ------------------------------------------------------------------------------------------ coverage

    [Fact]
    public void Build_Default_ShowsProspectsAtEveryStage()
    {
        foreach (var stage in new[]
                 {
                     ProspectStageConstants.New, ProspectStageConstants.Contacted, ProspectStageConstants.Engaged, ProspectStageConstants.Interested,
                     ProspectStageConstants.HandedOff, ProspectStageConstants.NotInterested, ProspectStageConstants.DoNotContact,
                 })
        {
            Assert.True(_full.Prospects.Count(x => x.Prospect.Stage == stage) >= 10, stage.ToString());
            Assert.Contains(_small.Prospects, x => x.Prospect.Stage == stage);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Build_Data_HasEnrollmentsInEveryStatus(bool small)
    {
        var set = small ? _small : _full;

        foreach (var status in new[]
                 {
                     EnrollmentStatusConstants.Active, EnrollmentStatusConstants.Paused, EnrollmentStatusConstants.Completed,
                     EnrollmentStatusConstants.StoppedByReply, EnrollmentStatusConstants.StoppedByOptOut,
                 })
        {
            Assert.Contains(set.AllEnrollments, x => x.Status == status);
        }
    }

    [Fact]
    public void Build_Default_HasMessagesInEveryOutboxStatusAndBothChannels()
    {
        foreach (var status in new[]
                 {
                     MessageStatusConstants.Sent, MessageStatusConstants.Delivered, MessageStatusConstants.Failed,
                     MessageStatusConstants.Received, MessageStatusConstants.Blocked,
                 })
        {
            Assert.Contains(_full.AllMessages, x => x.Status == status);
        }

        Assert.DoesNotContain(_full.AllMessages, x => x.Status == MessageStatusConstants.Queued);
        Assert.Contains(_full.AllMessages, x => x.Channel == ChannelConstants.Sms && x.Direction == DirectionConstants.Outbound);
        Assert.Contains(_full.AllMessages, x => x.Channel == ChannelConstants.Email && x.Direction == DirectionConstants.Outbound);
        Assert.Contains(_full.AllMessages, x => x.Channel == ChannelConstants.Sms && x.Direction == DirectionConstants.Inbound);
        Assert.Contains(_full.AllMessages, x => x.Channel == ChannelConstants.Email && x.Direction == DirectionConstants.Inbound);
    }

    [Fact]
    public void Build_Default_HasConsentGrantedWithdrawnAndPendingAndSomeSuppressions()
    {
        Assert.Contains(_full.AllConsents, x => x.Status == ConsentStatusConstants.Granted && x.WithdrawnTimestamp is null);
        Assert.Contains(_full.AllConsents, x => x.Status == ConsentStatusConstants.Withdrawn && x.WithdrawnTimestamp is not null);
        Assert.Contains(_full.AllConsents, x => x.Status == ConsentStatusConstants.Pending);
        Assert.Contains(_full.AllConsents, x => x.Channel == ChannelConstants.Email);
        Assert.Contains(_full.AllConsents, x => x.Channel == ChannelConstants.Sms);

        foreach (var reason in new[]
                 {
                     SuppressionReasonConstants.OptOut, SuppressionReasonConstants.Unsubscribed,
                     SuppressionReasonConstants.Bounced, SuppressionReasonConstants.Manual,
                 })
        {
            Assert.Contains(_full.AllSuppressions, x => x.Reason == reason);
        }
    }

    [Fact]
    public void Build_Default_HasPersonalAndPracticeContactPointsOfBothTypes()
    {
        foreach (var type in new[] { ContactPointTypeConstants.Phone, ContactPointTypeConstants.Email })
        {
            Assert.Contains(_full.AllContactPoints, x => x.Type == type && x.Kind == ContactPointKindConstants.Personal);
            Assert.Contains(_full.AllContactPoints, x => x.Type == type && x.Kind == ContactPointKindConstants.Practice);
        }

        Assert.All(_full.Prospects, x => Assert.NotEmpty(x.ContactPoints));
        foreach (var bundle in _full.Prospects)
        {
            foreach (var group in bundle.ContactPoints.GroupBy(x => x.Type))
                Assert.True(group.Count(x => x.IsPrimary && x.IsActive) <= 1, bundle.Prospect.Npi);
        }
    }

    [Fact]
    public void Build_Default_HandoffsExistExactlyForHandedOffProspects()
    {
        foreach (var bundle in _full.Prospects)
        {
            var handedOff = bundle.Prospect.Stage == ProspectStageConstants.HandedOff;
            Assert.Equal(handedOff, bundle.Handoff is not null);
            if (!handedOff)
                continue;

            Assert.Contains(bundle.ContactPoints, x => x.Type == ContactPointTypeConstants.Email);
            var handoff = bundle.Handoff!;
            Assert.Equal(bundle.Prospect.OwnerUserId, handoff.HandedOffByUserId);
            Assert.Equal(bundle.Prospect.StageChangedTimestamp, handoff.HandedOffTimestamp);
            switch (handoff.SyncStatus)
            {
                case HandoffSyncStatusConstants.Synced:
                    Assert.NotNull(handoff.HirehubCandidateId);
                    Assert.NotNull(handoff.SyncedTimestamp);
                    Assert.True(handoff.SyncAttemptCount >= 1);
                    break;
                case HandoffSyncStatusConstants.Failed:
                    Assert.False(string.IsNullOrWhiteSpace(handoff.LastError));
                    Assert.Null(handoff.SyncedTimestamp);
                    break;
                case HandoffSyncStatusConstants.Queued:
                    Assert.Equal(0, handoff.SyncAttemptCount);
                    Assert.Null(handoff.HirehubCandidateId);
                    break;
            }
        }

        foreach (var status in new[] { HandoffSyncStatusConstants.Synced, HandoffSyncStatusConstants.Queued, HandoffSyncStatusConstants.Failed })
            Assert.Contains(_full.Prospects, x => x.Handoff?.SyncStatus == status);
    }

    [Fact]
    public void Build_Default_AStageBeyondNewIsBackedByWhatHappened()
    {
        foreach (var bundle in _full.Prospects)
        {
            var stage = bundle.Prospect.Stage;
            var talked = bundle.Messages.Any(x => x.Direction == DirectionConstants.Inbound)
                         || bundle.Activities.Any(x => x.Type == ActivityTypeConstants.Call && x.Outcome == "Spoke");
            var reached = bundle.Messages.Any(x => x.SentTimestamp is not null) || bundle.Activities.Any(x => x.Type == ActivityTypeConstants.Call);

            if (stage is ProspectStageConstants.Engaged or ProspectStageConstants.Interested
                or ProspectStageConstants.NotInterested or ProspectStageConstants.HandedOff)
            {
                Assert.True(talked, $"{stage} {bundle.Prospect.Npi} has no reply and no conversation");
            }

            if (stage == ProspectStageConstants.Contacted)
                Assert.True(reached, $"Contacted {bundle.Prospect.Npi} was never contacted");

            if (stage == ProspectStageConstants.New)
                Assert.Null(bundle.Prospect.StageChangedTimestamp);
            else
                Assert.NotNull(bundle.Prospect.StageChangedTimestamp);
        }
    }

    // ------------------------------------------------------------------------------------------ the contact check

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Build_Data_EverySentMessagePassedTheContactCheckWhenItWasSent(bool small)
    {
        var set = small ? _small : _full;
        var steps = set.Steps.ToDictionary(x => x.Id);

        foreach (var bundle in set.Prospects)
        {
            var prospect = bundle.Prospect;
            foreach (var message in bundle.Messages.Where(x => x.Direction == DirectionConstants.Outbound && x.SentTimestamp is not null))
            {
                var sent = message.SentTimestamp!.Value;
                var label = $"{prospect.Npi} {message.Channel} {sent:O}";

                // The prospect was not marked do not contact yet.
                Assert.True(prospect.Stage != ProspectStageConstants.DoNotContact || prospect.StageChangedTimestamp > sent, label);

                var point = Assert.Single(bundle.ContactPoints, x => x.Id == message.ContactPointId);
                Assert.Equal(message.ToAddress, point.Value);
                if (message.Channel == ChannelConstants.Sms)
                {
                    Assert.Equal(ContactPointTypeConstants.Phone, point.Type);
                    Assert.Equal(ContactPointKindConstants.Personal, point.Kind);
                    Assert.Equal(QuietHoursState.Allowed, QuietHours.Check(prospect.TimeZoneId, sent));
                }
                else
                {
                    Assert.Equal(ContactPointTypeConstants.Email, point.Type);
                }

                // Not on the suppression list at the time.
                if (set.SuppressedAt.TryGetValue((point.Type, point.Value), out var suppressedAt))
                    Assert.True(suppressedAt > sent, label);

                // Consent on file, not withdrawn yet.
                Assert.Contains(bundle.Consents, c =>
                    c.ContactPointId == point.Id
                    && c.Channel == message.Channel
                    && c.Status != ConsentStatusConstants.Pending
                    && c.ConsentTimestamp <= sent
                    && (c.WithdrawnTimestamp is null || c.WithdrawnTimestamp > sent));

                // Inside the step's send window, in the prospect's zone.
                var step = steps[message.SequenceStepId!.Value];
                Assert.True(SendWindow.IsOpen(prospect.TimeZoneId, step.SendWindowStartHour, step.SendWindowEndHour, sent), label);
            }
        }
    }

    [Fact]
    public void Build_Default_EveryBlockedMessageNamesARefusalTheGateCanGive()
    {
        var blocked = _full.AllMessages.Where(x => x.Status == MessageStatusConstants.Blocked).ToList();

        Assert.NotEmpty(blocked);
        foreach (var message in blocked)
        {
            Assert.True(Enum.TryParse<ContactDecisionReasonConstants>(message.ErrorCode, out var reason), message.ErrorCode);
            Assert.NotEqual(ContactDecisionReasonConstants.Allowed, reason);
            Assert.NotEqual(ContactDecisionReasonConstants.Unknown, reason);
            Assert.NotEqual(ContactDecisionReasonConstants.QuietHours, reason); // quiet hours defer; they never block
            Assert.False(string.IsNullOrWhiteSpace(message.ErrorMessage));
            Assert.Null(message.SentTimestamp);
            Assert.Null(message.ProviderName);
            Assert.Equal(DirectionConstants.Outbound, message.Direction);
        }

        Assert.Contains(blocked, x => x.ErrorCode == nameof(ContactDecisionReasonConstants.NoConsent));
        Assert.Contains(blocked, x => x.ErrorCode == nameof(ContactDecisionReasonConstants.TimeZoneUnknown));
        Assert.Contains(blocked, x => x.ErrorCode == nameof(ContactDecisionReasonConstants.Suppressed));
        Assert.Contains(blocked, x => x.ErrorCode == nameof(ContactDecisionReasonConstants.DoNotContactStage));
    }

    [Fact]
    public void Build_Default_SentMessagesLookLikeTheLogOnlySenderWroteThem()
    {
        var outbound = _full.AllMessages.Where(x => x.Direction == DirectionConstants.Outbound && x.SentTimestamp is not null).ToList();

        Assert.NotEmpty(outbound);
        Assert.All(outbound, x => Assert.Equal("LogOnly", x.ProviderName));
        Assert.All(outbound, x => Assert.Equal($"logonly-{x.Id:N}", x.ProviderMessageId));
        Assert.All(outbound, x => Assert.Equal("log-only", x.FromAddress));
        Assert.All(outbound, x => Assert.Contains(x.Status, new[] { MessageStatusConstants.Sent, MessageStatusConstants.Delivered, MessageStatusConstants.Failed }));
    }

    [Fact]
    public void Build_Default_EveryMessageHasExactlyOneActivityOnTheSameProspect()
    {
        foreach (var bundle in _full.Prospects)
        {
            foreach (var message in bundle.Messages)
            {
                var activity = Assert.Single(bundle.Activities, x => x.MessageId == message.Id);
                Assert.Equal(message.Channel == ChannelConstants.Sms ? ActivityTypeConstants.Text : ActivityTypeConstants.Email, activity.Type);
                Assert.Equal(message.Direction, activity.Direction);
                Assert.Equal(message.Body, activity.Body);
                Assert.Equal(message.SentTimestamp ?? message.ReceivedTimestamp ?? activity.OccurredTimestamp, activity.OccurredTimestamp);
            }

            Assert.All(bundle.Activities, a => Assert.Equal(bundle.Prospect.Id, a.ProspectId));
            Assert.All(bundle.Activities.Where(a => a.MessageId is not null), a => Assert.Contains(bundle.Messages, m => m.Id == a.MessageId));
        }
    }

    [Fact]
    public void Build_Default_EveryReplyAnswersAMessageThatWasSent()
    {
        var inbound = 0;
        foreach (var bundle in _full.Prospects)
        {
            foreach (var reply in bundle.Messages.Where(x => x.Direction == DirectionConstants.Inbound))
            {
                inbound++;
                Assert.Equal(MessageStatusConstants.Received, reply.Status);
                Assert.Contains(bundle.Messages, m =>
                    m.Direction == DirectionConstants.Outbound
                    && m.ContactPointId == reply.ContactPointId
                    && m.SentTimestamp < reply.ReceivedTimestamp);
                Assert.True(reply.ProviderName is "Twilio" or "SES");
                Assert.False(string.IsNullOrWhiteSpace(reply.ProviderMessageId));
            }
        }

        Assert.True(inbound > 50, inbound.ToString());
    }

    [Fact]
    public void Build_Default_AStopReplyWithdrewConsentSuppressedTheNumberAndStoppedTheEnrolments()
    {
        var stops = 0;
        var stoppedSequences = 0;
        foreach (var bundle in _full.Prospects)
        {
            var optOuts = bundle.Activities.Where(x => x.Outcome == "Opt-out received").ToList();
            foreach (var activity in optOuts)
            {
                stops++;
                var message = bundle.Messages.Single(x => x.Id == activity.MessageId);
                Assert.True(OptOutKeywords.IsOptOut(message.Body), message.Body);
                Assert.Equal(ChannelConstants.Sms, message.Channel);

                var suppression = Assert.Single(bundle.Suppressions, x => x.Type == ContactPointTypeConstants.Phone && x.NormalizedValue == message.FromAddress);
                Assert.Equal(SuppressionReasonConstants.OptOut, suppression.Reason);
                Assert.Equal(message.ReceivedTimestamp, _full.SuppressedAt[(suppression.Type, suppression.NormalizedValue)]);

                Assert.All(
                    bundle.Consents.Where(c => c.Channel == ChannelConstants.Sms && bundle.ContactPoints.Any(p => p.Id == c.ContactPointId && p.Value == message.FromAddress)),
                    c =>
                    {
                        Assert.Equal(ConsentStatusConstants.Withdrawn, c.Status);
                        Assert.Equal(message.ReceivedTimestamp, c.WithdrawnTimestamp);
                    });

                Assert.DoesNotContain(bundle.Enrollments, e => e.Status is EnrollmentStatusConstants.Active or EnrollmentStatusConstants.Paused);
                // A sequence that had already finished stays finished; one still running at the STOP is stopped by it.
                Assert.All(bundle.Enrollments.Where(e => e.CompletedTimestamp >= message.ReceivedTimestamp),
                    e => Assert.Equal(EnrollmentStatusConstants.StoppedByOptOut, e.Status));
                stoppedSequences += bundle.Enrollments.Count(e => e.Status == EnrollmentStatusConstants.StoppedByOptOut);
            }
        }

        Assert.True(stops >= 5, stops.ToString());
        Assert.True(stoppedSequences > 0);
    }

    [Fact]
    public void Build_Default_AReplyStoppedTheSequenceAndLeftAFollowUpForTheOwner()
    {
        var replies = 0;
        foreach (var bundle in _full.Prospects)
        {
            foreach (var activity in bundle.Activities.Where(x => x.Outcome == "Reply received"))
            {
                replies++;
                var task = bundle.FollowUps.SingleOrDefault(x => x.Title == $"Reply from {bundle.Prospect.FirstName} {bundle.Prospect.LastName} - follow up");
                Assert.NotNull(task);
                Assert.Equal(bundle.Prospect.OwnerUserId, task!.AssignedUserId);
                Assert.Equal(activity.OccurredTimestamp, task.DueTimestamp);
                Assert.Contains("They replied by", task.Notes);
                Assert.DoesNotContain(bundle.Enrollments, e => e.Status is EnrollmentStatusConstants.Active or EnrollmentStatusConstants.Paused);
            }
        }

        Assert.True(replies > 50, replies.ToString());
    }

    // ------------------------------------------------------------------------------------------ enrolments

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Build_Data_EnrolmentsAreInternallyConsistent(bool small)
    {
        var set = small ? _small : _full;
        var stepCounts = set.Steps.GroupBy(x => x.SequenceId).ToDictionary(x => x.Key, x => x.Count());

        foreach (var bundle in set.Prospects)
        {
            foreach (var enrollment in bundle.Enrollments)
            {
                var label = $"{bundle.Prospect.Npi} {enrollment.Status}";
                if (enrollment.Status is EnrollmentStatusConstants.Active or EnrollmentStatusConstants.Paused)
                {
                    Assert.NotNull(enrollment.NextSendTimestamp);
                    Assert.Null(enrollment.CompletedTimestamp);
                }
                else
                {
                    Assert.Null(enrollment.NextSendTimestamp);
                    Assert.NotNull(enrollment.CompletedTimestamp);
                    Assert.True(enrollment.CompletedTimestamp >= enrollment.EnrolledTimestamp, label);
                }

                Assert.Equal(bundle.Prospect.OwnerUserId, enrollment.EnrolledByUserId);
                Assert.InRange(enrollment.CurrentStepNumber, 0, stepCounts[enrollment.SequenceId]);

                var mine = bundle.Messages.Where(x => x.EnrollmentId == enrollment.Id && x.Direction == DirectionConstants.Outbound).ToList();
                Assert.True(mine.Count <= stepCounts[enrollment.SequenceId], label);
                Assert.Equal(mine.Count, mine.Select(x => x.SequenceStepId).Distinct().Count());
                Assert.All(mine, x => Assert.True(x.SentTimestamp is null ? true : x.SentTimestamp >= enrollment.EnrolledTimestamp, label));
            }
        }
    }

    [Fact]
    public void Build_Default_ReEnrolmentsStartAfterTheEarlierOneEnded()
    {
        var twice = _full.Prospects.Where(x => x.Enrollments.Count > 1).ToList();

        Assert.NotEmpty(twice);
        foreach (var bundle in twice)
        {
            var ordered = bundle.Enrollments.OrderBy(x => x.EnrolledTimestamp).ToList();
            for (var i = 1; i < ordered.Count; i++)
                Assert.True(ordered[i].EnrolledTimestamp > ordered[i - 1].CompletedTimestamp, bundle.Prospect.Npi);
        }
    }

    // ------------------------------------------------------------------------------------------ the real composer

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Build_Data_SentBodiesAreWhatTheRealComposerWrites(bool small)
    {
        var set = small ? _small : _full;
        var steps = set.Steps.ToDictionary(x => x.Id);
        var templates = set.Templates.ToDictionary(x => x.Id);
        var users = set.Users.ToDictionary(x => x.Id);
        var brands = set.Brands.ToDictionary(x => x.Id);

        var checkedSms = 0;
        var checkedEmail = 0;
        foreach (var bundle in set.Prospects)
        {
            var prospect = bundle.Prospect;
            var brand = brands[prospect.BrandId!.Value];
            var values = MergeValueBuilder.ForProspect(prospect, users[prospect.OwnerUserId], brand);

            foreach (var message in bundle.Messages.Where(x => x.Direction == DirectionConstants.Outbound))
            {
                var template = templates[steps[message.SequenceStepId!.Value].MessageTemplateId];

                if (message.Status == MessageStatusConstants.Blocked)
                {
                    Assert.Equal(MergeFields.Render(template.Body, values), message.Body);
                    continue;
                }

                if (message.Channel == ChannelConstants.Sms)
                {
                    Assert.Equal(MessageComposer.ComposeSms(template.Body, values), message.Body);
                    Assert.EndsWith(MessageComposer.SmsOptOutLine, message.Body);
                    checkedSms++;
                    continue;
                }

                var url = UnsubscribeToken.BuildUrl(MockDataOptions.DemoPublicBaseUrl, MockDataOptions.DemoUnsubscribeSigningKey, message.ContactPointId!.Value);
                values["unsubscribe_url"] = url;
                values["postal_address"] = brand.PostalAddress;
                var (subject, body) = MessageComposer.ComposeEmail(template.Subject, template.Body, values, url, brand.PostalAddress!);
                Assert.Equal(subject, message.Subject);
                Assert.Equal(body, message.Body);
                Assert.Contains(brand.PostalAddress!, message.Body);
                checkedEmail++;
            }
        }

        Assert.True(checkedSms > 0 && checkedEmail > 0);
    }

    [Fact]
    public void Build_Default_EmailUnsubscribeLinksVerifyAgainstTheSigningKey()
    {
        var emails = _full.AllMessages.Where(x => x.Direction == DirectionConstants.Outbound && x.Channel == ChannelConstants.Email && x.Status != MessageStatusConstants.Blocked).ToList();

        Assert.NotEmpty(emails);
        foreach (var message in emails)
        {
            var match = Regex.Match(message.Body, @"/unsubscribe/(?<token>[A-Za-z0-9_\-\.]+)");
            Assert.True(match.Success, message.Body);
            Assert.True(UnsubscribeToken.TryVerify(MockDataOptions.DemoUnsubscribeSigningKey, match.Groups["token"].Value, out var contactPointId));
            Assert.Equal(message.ContactPointId, contactPointId);
        }
    }

    // ------------------------------------------------------------------------------------------ what the demo needs to show

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Build_Data_HasWorkForToday(bool small)
    {
        var set = small ? _small : _full;
        var owners = set.Users.ToDictionary(x => x.Id);

        bool DueToday(DbEntity.FollowUpTask task)
        {
            var (start, end) = LocalDay.BoundsUtc(owners[task.AssignedUserId].TimeZoneId, Now);
            return !task.IsDone && task.DueTimestamp >= start && task.DueTimestamp < end;
        }

        bool Overdue(DbEntity.FollowUpTask task)
            => !task.IsDone && task.DueTimestamp < LocalDay.BoundsUtc(owners[task.AssignedUserId].TimeZoneId, Now).StartUtc;

        Assert.Contains(set.AllFollowUps, DueToday);
        Assert.Contains(set.AllFollowUps, Overdue);
        if (!small)
        {
            Assert.Contains(set.AllFollowUps, x => x.IsDone);
            Assert.Contains(set.AllFollowUps, x => !x.IsDone && x.DueTimestamp > Now);
        }

        Assert.Contains(set.AllMessages, x => x.Direction == DirectionConstants.Inbound && x.ReceivedTimestamp > Now.AddHours(-24));
        Assert.All(set.AllFollowUps.Where(x => x.IsDone), x => Assert.NotNull(x.CompletedTimestamp));
        Assert.All(set.AllFollowUps.Where(x => !x.IsDone), x => Assert.Null(x.CompletedTimestamp));
    }

    [Fact]
    public void Build_SmallTest_HasAStepDueAndNotYetDispatched()
    {
        var waiting = _small.AllEnrollments.Where(x => x.Status == EnrollmentStatusConstants.Active && x.NextSendTimestamp <= Now).ToList();

        var enrollment = Assert.Single(waiting);
        Assert.DoesNotContain(_small.AllMessages, x => x.EnrollmentId == enrollment.Id);
        Assert.Equal(0, enrollment.CurrentStepNumber);
    }

    [Fact]
    public void Build_SmallTest_HasAPhoneAndAnEmailReadyForTheWebhookAndUnsubscribeExercises()
    {
        var stop = _small.Prospects.Single(x => x.Prospect.Npi == MockDataSeeder.ShowcaseNpi(1));
        var phone = Assert.Single(stop.ContactPoints, x => x.Type == ContactPointTypeConstants.Phone);
        Assert.Equal(ContactPointKindConstants.Personal, phone.Kind);
        Assert.Contains(stop.Consents, x => x.ContactPointId == phone.Id && x.Channel == ChannelConstants.Sms && x.Status == ConsentStatusConstants.Granted);
        Assert.Empty(stop.Messages);

        var unsubscribe = _small.Prospects.Single(x => x.Prospect.Npi == MockDataSeeder.ShowcaseNpi(2));
        var email = Assert.Single(unsubscribe.ContactPoints, x => x.Type == ContactPointTypeConstants.Email);
        Assert.Contains(unsubscribe.Consents, x => x.ContactPointId == email.Id && x.Channel == ChannelConstants.Email && x.Status == ConsentStatusConstants.Granted);

        var url = UnsubscribeToken.BuildUrl(MockDataOptions.DemoPublicBaseUrl, MockDataOptions.DemoUnsubscribeSigningKey, email.Id);
        var token = url[(url.LastIndexOf('/') + 1)..];
        Assert.True(UnsubscribeToken.TryVerify(MockDataOptions.DemoUnsubscribeSigningKey, token, out var id));
        Assert.Equal(email.Id, id);
    }

    [Fact]
    public void Build_Default_SavedSearchesHoldCriteriaTheSourcingSearchUnderstands()
    {
        var owners = _full.Users.Select(x => x.Id).ToHashSet();

        Assert.All(_full.SavedSearches, x => Assert.Contains(x.OwnerUserId, owners));
        foreach (var search in _full.SavedSearches)
        {
            using var document = JsonDocument.Parse(search.CriteriaJson);
            Assert.True(document.RootElement.TryGetProperty("stateFilter", out var states));
            Assert.True(states.GetArrayLength() > 0);
            Assert.Equal(search.LastRunTimestamp is null, search.LastResultCount is null);
        }
    }

    [Fact]
    public void Build_Default_EverySuppressionIsUniqueAndBelongsToARealProspectOrNone()
    {
        var values = _full.AllSuppressions.Select(x => (x.Type, x.NormalizedValue)).ToList();
        var prospects = _full.Prospects.Select(x => x.Prospect.Id).ToHashSet();

        Assert.Equal(values.Count, values.Distinct().Count());
        Assert.All(_full.AllSuppressions.Where(x => x.ProspectId is not null), x => Assert.Contains(x.ProspectId!.Value, prospects));
        Assert.Equal(3, _full.Suppressions.Count(x => x.Type == ContactPointTypeConstants.Phone));
        Assert.Equal(2, _full.Suppressions.Count(x => x.Type == ContactPointTypeConstants.Email));
        Assert.All(_full.Suppressions, x => Assert.Null(x.ProspectId));
    }

    [Fact]
    public void Build_Default_TemplatesAndSequencesCoverSmsAndEmail()
    {
        Assert.Contains(_full.Templates, x => x.Channel == ChannelConstants.Sms);
        Assert.Contains(_full.Templates, x => x.Channel == ChannelConstants.Email);
        Assert.All(_full.Templates, x => Assert.Empty(MergeFields.Problems(x.Body, x.Channel, x.Name)));
        Assert.All(_full.Templates.Where(x => x.Channel == ChannelConstants.Email), x => Assert.False(string.IsNullOrWhiteSpace(x.Subject)));

        foreach (var sequence in _full.Sequences)
        {
            var steps = _full.Steps.Where(x => x.SequenceId == sequence.Id).OrderBy(x => x.StepNumber).ToList();
            Assert.Equal(Enumerable.Range(1, steps.Count), steps.Select(x => x.StepNumber));
            Assert.All(steps, x => Assert.Equal(_full.Templates.Single(t => t.Id == x.MessageTemplateId).Channel, x.Channel));
            Assert.True(steps.Select(x => x.Channel).Distinct().Count() == 2 || sequence.Name.StartsWith("Re-engagement"), sequence.Name);
        }
    }

    [Fact]
    public void Build_Default_ADoNotContactProspectHasEveryPointSuppressedAndNothingSentAfterwards()
    {
        // A do-not-contact prospect has every contact point suppressed, and nothing was sent after it was marked.
        foreach (var bundle in _full.Prospects.Where(x => x.Prospect.Stage == ProspectStageConstants.DoNotContact))
        {
            var markedAt = bundle.Prospect.StageChangedTimestamp!.Value;
            foreach (var point in bundle.ContactPoints)
                Assert.True(_full.SuppressedAt.ContainsKey((point.Type, point.Value)), bundle.Prospect.Npi);
            Assert.All(bundle.Messages.Where(x => x.Direction == DirectionConstants.Outbound && x.Status != MessageStatusConstants.Blocked),
                x => Assert.True(x.SentTimestamp < markedAt, bundle.Prospect.Npi));
        }
    }
}
