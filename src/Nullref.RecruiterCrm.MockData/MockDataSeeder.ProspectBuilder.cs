namespace Nullref.RecruiterCrm.MockData;

public static partial class MockDataSeeder
{
    /// <summary>
    /// Turns one <see cref="Draft"/> into the rows the real pipeline would have left behind: contact points, consent, enrolments run
    /// step by step through the same checks <c>MessageDeliveryService</c> makes (Sent or Blocked rows, each with its activity), the
    /// effect of a reply, STOP, unsubscribe or bounce, follow-ups, calls, a hand-off. The simulation never touches a database.
    /// </summary>
    internal sealed partial class ProspectBuilder
    {
        /// <summary>Where a text "arrived": a fictional number in the reserved range (it is reserved in the phone allocator).</summary>
        internal const string InboundSmsTo = "+14045550199";

        internal const string InboundEmailTo = "recruiting@example.com";

        /// <summary>What the log-only sender writes as the sender when no from-address is configured.</summary>
        internal const string LogOnlyFrom = "log-only";

        private sealed class PointInfo
        {
            public ContactPoint Point { get; init; } = null!;
            public DateTime CreatedAt { get; init; }
            public bool WasPrimary { get; init; }
            public DateTime? DeactivatedAt { get; set; }
            public List<ConsentRecord> Consents { get; } = [];
        }

        private sealed record Decision(bool Allowed, ContactDecisionReasonConstants Reason, PointInfo? Point, string Message);

        private readonly BuildContext _ctx;
        private readonly Draft _d;
        private readonly SeededRandom _rng;
        private readonly DateTime _now;
        private readonly ProspectBundle _b;
        private readonly Prospect _p;
        private readonly DateTime _sourced;
        private readonly DateTime _firstEnrolledAt;
        private readonly List<PointInfo> _points = [];
        private readonly Dictionary<(ContactPointTypeConstants Type, string Value), DateTime> _suppressedAt = new();
        private readonly Dictionary<string, string?> _values;

        private DateTime? _dncAt;
        private DateTime? _contactedAt;
        private DateTime? _engagedAt;
        private DateTime? _handoffAt;
        private bool _eventDone;
        private int _messageNumber;
        private int _inboundNumber;
        private int _enrollmentNumber;
        private int _sentCount;

        private ProspectBuilder(BuildContext ctx, Draft d)
        {
            _ctx = ctx;
            _d = d;
            _now = ctx.Now;
            _rng = new SeededRandom(SeededRandom.Mix(RandomSeed ^ 0x2545F491, d.Index));

            _firstEnrolledAt = HasEnrollment ? ComputeFirstEnrolledAt() : _now;

            // A prospect is sourced before it is enrolled: when the draft says otherwise the sourcing date moves, not the enrolment.
            var sourced = d.SourcedAt;
            if (HasEnrollment && sourced > _firstEnrolledAt.AddHours(-2))
                sourced = _firstEnrolledAt.AddHours(-_rng.Between(2.0, 40.0));
            _sourced = Sec(sourced);

            _p = new Prospect
            {
                FirstName = d.FirstName,
                LastName = d.LastName,
                Npi = d.Npi,
                TaxonomyCode = d.TaxonomyCode,
                Profession = d.Profession,
                Specialty = d.Specialty,
                City = d.City,
                StateCode = d.StateCode,
                PostalCode = d.PostalCode,
                TimeZoneId = d.TimeZoneId,
                BrandId = d.Brand.Id,
                OwnerUserId = d.Owner.Id,
                Stage = d.Stage,
                StageChangedTimestamp = null,
                Notes = d.Notes,
            }.WithId("prospect", d.Npi);

            _b = new ProspectBundle { Prospect = _p, Showcase = d.Showcase };
            Created(_p, _sourced);

            _values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["first_name"] = d.FirstName,
                ["last_name"] = d.LastName,
                ["full_name"] = $"{d.FirstName} {d.LastName}".Trim(),
                ["profession"] = d.Profession,
                ["specialty"] = d.Specialty,
                ["city"] = d.City,
                ["state"] = d.StateCode,
                ["recruiter_name"] = $"{d.Owner.FirstName} {d.Owner.LastName}".Trim(),
                ["brand_name"] = d.Brand.Name,
            };
        }

        public static ProspectBundle Build(BuildContext ctx, Draft draft)
            => new ProspectBuilder(ctx, draft).Run();

        private bool HasEnrollment => _d.Journey is Journey.Enrolled or Journey.Queued or Journey.DueNow or Journey.Paused;

        // ------------------------------------------------------------------------------------------------ run

        private ProspectBundle Run()
        {
            SetupContacts();

            if (HasEnrollment)
                SimulateEnrollments();

            AddCalls();
            AddNotes();
            EnsureEvidence();

            if (_d.Stage == ProspectStageConstants.DoNotContact && _dncAt is null)
                ApplyDnc(FallbackDncTime());

            if (_d.Stage == ProspectStageConstants.HandedOff)
                AddHandoff();

            AddPlannedFollowUps();
            FinishStage();
            Seal();
            return _b;
        }

        // ------------------------------------------------------------------------------------------------ contacts and consent

        private void SetupContacts()
        {
            PointInfo? personalPhone = null;
            PointInfo? practicePhone = null;
            PointInfo? personalEmail = null;
            PointInfo? practiceEmail = null;

            if (_d.PersonalPhone is { } pp)
                personalPhone = AddPoint(ContactPointTypeConstants.Phone, ContactPointKindConstants.Personal, pp,
                    _rng.Chance(0.7) ? ContactPointSourceConstants.ProvidedByProspect : ContactPointSourceConstants.Entered, true, PhoneAllocator.Display(pp));

            if (_d.PracticePhone is { } xp)
                practicePhone = AddPoint(ContactPointTypeConstants.Phone, ContactPointKindConstants.Practice, xp,
                    ContactPointSourceConstants.Nppes, personalPhone is null, PhoneAllocator.Display(xp));

            if (_d.PersonalEmail is { } pe)
                personalEmail = AddPoint(ContactPointTypeConstants.Email, ContactPointKindConstants.Personal, pe,
                    _rng.Chance(0.7) ? ContactPointSourceConstants.ProvidedByProspect : ContactPointSourceConstants.Entered, true, null);

            if (_d.PracticeEmail is { } xe)
                practiceEmail = AddPoint(ContactPointTypeConstants.Email, ContactPointKindConstants.Practice, xe,
                    ContactPointSourceConstants.Import, personalEmail is null, null);

            var firstChannel = HasEnrollment ? _ctx.Sequences[_d.SequenceNumber - 1].Steps[0].Step.Channel : ChannelConstants.Unknown;

            AddPersonalConsent(personalPhone, ChannelConstants.Sms, _d.Sms, _d.SmsMethod, firstChannel);
            AddPersonalConsent(personalEmail, ChannelConstants.Email, _d.Email, _d.EmailMethod, firstChannel);

            if (_d.PracticePhoneSmsConsent && practicePhone is not null)
                AddConsent(practicePhone, ChannelConstants.Sms, ConsentStatusConstants.Granted, ConsentMethodConstants.Verbal, NormalConsentTime());
            if (_d.PracticeEmailConsent && practiceEmail is not null)
                AddConsent(practiceEmail, ChannelConstants.Email, ConsentStatusConstants.Granted, ConsentMethodConstants.Verbal, NormalConsentTime());

            if (_d.ManualPhoneSuppression && personalPhone is not null)
                AddSuppression(ContactPointTypeConstants.Phone, personalPhone.Point.Value, SuppressionReasonConstants.Manual,
                    "A recruiter blocked this number at the prospect's request.", Sec(_sourced.AddHours(_rng.Between(6.0, 30.0))), _d.Owner.Id);
            if (_d.ManualEmailSuppression && personalEmail is not null)
                AddSuppression(ContactPointTypeConstants.Email, personalEmail.Point.Value, SuppressionReasonConstants.Manual,
                    "A recruiter blocked this address at the prospect's request.", Sec(_sourced.AddHours(_rng.Between(6.0, 30.0))), _d.Owner.Id);
        }

        private PointInfo AddPoint(ContactPointTypeConstants type, ContactPointKindConstants kind, string value, ContactPointSourceConstants source, bool primary, string? entered)
        {
            var at = Sec(_sourced.AddMinutes(_rng.Between(0, 30)));
            var point = new ContactPoint
            {
                ProspectId = _p.Id,
                Type = type,
                Kind = kind,
                Value = value,
                EnteredValue = entered,
                Source = source,
                IsVerified = false,
                IsPrimary = primary,
                IsActive = true,
            }.WithId("contactpoint", $"{_d.Npi}|{type}|{kind}");

            var info = new PointInfo { Point = point, CreatedAt = at, WasPrimary = primary };
            _points.Add(info);
            _b.ContactPoints.Add(point);
            Created(point, at);
            return info;
        }

        private void AddPersonalConsent(PointInfo? point, ChannelConstants channel, ConsentGrant grant, ConsentMethodConstants method, ChannelConstants firstStepChannel)
        {
            if (point is null || grant == ConsentGrant.None)
                return;

            var late = _d.LateConsent && channel == firstStepChannel && grant == ConsentGrant.Granted;
            var at = late ? LateConsentTime() : NormalConsentTime();
            var record = AddConsent(point, channel,
                grant == ConsentGrant.Granted ? ConsentStatusConstants.Granted : ConsentStatusConstants.Pending, method, at);

            if (grant == ConsentGrant.Granted && !point.Point.IsVerified && _rng.Chance(0.35))
            {
                point.Point.IsVerified = true;
                point.Point.VerifiedTimestamp = Sec(record.ConsentTimestamp.AddMinutes(_rng.Between(1, 600)));
            }
        }

        private ConsentRecord AddConsent(PointInfo point, ChannelConstants channel, ConsentStatusConstants status, ConsentMethodConstants method, DateTime at)
        {
            var key = $"{_d.Npi}|{point.Point.Type}|{point.Point.Kind}|{channel}|{point.Consents.Count}";
            var hex = MockIds.Hex("consent-evidence", key, 12);
            var wording = channel == ChannelConstants.Sms ? SmsWording(method, _d.Brand.Name) : EmailWording(method, _d.Brand.Name);
            var evidence = method switch
            {
                ConsentMethodConstants.WebForm => $"https://forms.example.com/consent/{hex}",
                ConsentMethodConstants.WrittenForm => $"scan-{hex}.pdf",
                ConsentMethodConstants.Verbal => "Recorded by the recruiter during the call",
                ConsentMethodConstants.EmailConfirmation => $"confirmation-email-{hex}",
                ConsentMethodConstants.InboundReply => $"inbound-text-{hex}",
                _ => null,
            };

            var record = new ConsentRecord
            {
                ProspectId = _p.Id,
                ContactPointId = point.Point.Id,
                Channel = channel,
                Status = status,
                Method = method,
                WordingShown = wording,
                EvidenceReference = evidence,
                ConsentTimestamp = at,
                WithdrawnTimestamp = null,
                WithdrawnReason = null,
                CapturedByUserId = method is ConsentMethodConstants.Verbal or ConsentMethodConstants.WrittenForm ? _d.Owner.Id : null,
            }.WithId("consent", key);

            point.Consents.Add(record);
            _b.Consents.Add(record);
            Created(record, at);
            return record;
        }

        /// <summary>Consent is given some hours after sourcing, and (unless the draft says it is late) before the first step is due.</summary>
        private DateTime NormalConsentTime()
        {
            var at = _sourced.AddHours(_rng.Between(1.0, 40.0));
            if (HasEnrollment && at > _firstEnrolledAt.AddMinutes(-20))
                at = _firstEnrolledAt.AddMinutes(-20);
            if (at > _now.AddMinutes(-30))
                at = _now.AddMinutes(-30);
            if (at < _sourced.AddMinutes(5))
                at = _sourced.AddMinutes(5);
            return Sec(at);
        }

        /// <summary>Consent that arrives after the first step was already due, so that step is blocked for lack of it.</summary>
        private DateTime LateConsentTime()
        {
            var step = _ctx.Sequences[_d.SequenceNumber - 1].Steps[0].Step;
            var at = _firstEnrolledAt.AddHours(step.DelayHours + _rng.Between(3.0, 30.0));
            if (at > _now.AddMinutes(-30))
                at = _now.AddMinutes(-30);
            return Sec(at);
        }

        private Suppression AddSuppression(ContactPointTypeConstants type, string value, SuppressionReasonConstants reason, string detail, DateTime at, Guid? addedBy)
        {
            if (_suppressedAt.ContainsKey((type, value)))
                return _b.Suppressions.First(x => x.Type == type && x.NormalizedValue == value);

            var suppression = new Suppression
            {
                Type = type,
                NormalizedValue = value,
                Reason = reason,
                Detail = Cut(detail, Suppression.MaxLengthValues.Detail),
                ProspectId = _p.Id,
                AddedByUserId = addedBy,
            }.WithId("suppression", $"{type}|{value}");

            _suppressedAt[(type, value)] = at;
            _b.Suppressions.Add(suppression);
            Created(suppression, at);
            return suppression;
        }

        private void WithdrawConsent(string value, ChannelConstants channel, DateTime at, string reason)
        {
            foreach (var info in _points.Where(x => x.Point.Value == value))
            {
                foreach (var consent in info.Consents.Where(x => x.Channel == channel && x.WithdrawnTimestamp is null && x.Status != ConsentStatusConstants.Withdrawn))
                {
                    consent.Status = ConsentStatusConstants.Withdrawn;
                    consent.WithdrawnTimestamp = at;
                    consent.WithdrawnReason = Cut(reason, ConsentRecord.MaxLengthValues.WithdrawnReason);
                }
            }
        }

        // ------------------------------------------------------------------------------------------------ the contact check, as of a moment

        private Decision Gate(ChannelConstants channel, DateTime t)
        {
            if (_dncAt is { } dnc && dnc <= t)
                return Deny(ContactDecisionReasonConstants.DoNotContactStage, null, "This prospect is marked do not contact.");

            var type = channel == ChannelConstants.Sms ? ContactPointTypeConstants.Phone : ContactPointTypeConstants.Email;
            var typeName = channel == ChannelConstants.Sms ? "phone number" : "email address";

            var candidates = _points
                .Where(x => x.Point.Type == type && x.CreatedAt <= t)
                .OrderBy(x => x.Point.Kind == ContactPointKindConstants.Practice)
                .ThenByDescending(x => x.WasPrimary)
                .ThenBy(x => x.CreatedAt)
                .ThenBy(x => x.Point.Id)
                .ToList();

            if (candidates.Count == 0)
                return Deny(ContactDecisionReasonConstants.NoContactPoint, null, $"This prospect has no {typeName}.");

            Decision? firstDenial = null;
            foreach (var candidate in candidates)
            {
                var denial = CheckPoint(candidate, channel, t);
                if (denial is not null)
                {
                    firstDenial ??= denial;
                    continue;
                }

                if (channel == ChannelConstants.Sms)
                {
                    var hours = QuietHours.Check(_d.TimeZoneId, t);
                    if (hours == QuietHoursState.ZoneUnknown)
                        return Deny(ContactDecisionReasonConstants.TimeZoneUnknown, candidate,
                            "The prospect's time zone is not set, so quiet hours cannot be checked. Set it before texting.");
                    if (hours == QuietHoursState.Quiet)
                        return Deny(ContactDecisionReasonConstants.QuietHours, candidate,
                            $"It is outside {QuietHours.FirstAllowedHour}:00 to {QuietHours.FirstQuietHour}:00 in the prospect's time zone.");
                }

                return new Decision(true, ContactDecisionReasonConstants.Allowed, candidate, "Allowed.");
            }

            return firstDenial!;
        }

        private Decision? CheckPoint(PointInfo info, ChannelConstants channel, DateTime t)
        {
            var point = info.Point;
            if (info.DeactivatedAt is { } off && off <= t)
                return Deny(ContactDecisionReasonConstants.ContactPointInactive, info, "This contact point is marked inactive.");

            if (channel == ChannelConstants.Sms && point.Kind == ContactPointKindConstants.Practice)
                return Deny(ContactDecisionReasonConstants.PracticeLineNotTextable, info, "A practice line is never texted.");

            if (_suppressedAt.TryGetValue((point.Type, point.Value), out var suppressedAt) && suppressedAt <= t)
                return Deny(ContactDecisionReasonConstants.Suppressed, info, "This address or number is on the do-not-contact list.");

            var forChannel = info.Consents.Where(x => x.Channel == channel && x.ConsentTimestamp <= t).ToList();
            if (forChannel.Any(x => x.Status != ConsentStatusConstants.Pending && (x.WithdrawnTimestamp is null || x.WithdrawnTimestamp > t)))
                return null;

            return forChannel.Any(x => x.WithdrawnTimestamp is { } w && w <= t)
                ? Deny(ContactDecisionReasonConstants.ConsentWithdrawn, info, "Consent for this contact point was withdrawn.")
                : Deny(ContactDecisionReasonConstants.NoConsent, info, "No consent is recorded for this contact point on this channel.");
        }

        private static Decision Deny(ContactDecisionReasonConstants reason, PointInfo? point, string message)
            => new(false, reason, point, message);

        // ------------------------------------------------------------------------------------------------ small helpers

        private void Created(object entity, DateTime at)
            => _ctx.Set.CreatedAt[entity] = at;

        private DateTime RandomMoment(double fromFraction, double toFraction)
        {
            var span = (_now.AddMinutes(-30) - _sourced).TotalMinutes;
            var at = _sourced.AddMinutes(span * _rng.Between(fromFraction, toFraction));
            return Sec(at < _sourced.AddMinutes(10) ? _sourced.AddMinutes(10) : at);
        }

        /// <summary>
        /// When a prospect with no do-not-contact event of its own was marked: somewhere in its life, but after the last message it was
        /// sent or received, so nothing is ever sent to a prospect that was already marked.
        /// </summary>
        private DateTime FallbackDncTime()
        {
            var at = RandomMoment(0.3, 0.9);
            var last = _b.Messages.Select(x => x.SentTimestamp ?? x.ReceivedTimestamp ?? _sourced).DefaultIfEmpty(_sourced).Max();
            if (at <= last)
                at = Sec(last.AddMinutes(_rng.Between(5, 600)));
            return at > _now ? _now : at;
        }

        private static string OneLine(string text)
            => string.Join(' ', text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0));
    }
}
