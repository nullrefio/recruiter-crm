namespace Nullref.RecruiterCrm.MockData;

public static partial class MockDataSeeder
{
    // These are properties, not fields: static initialisers in different files of a partial class run in no defined order, and these
    // read tables from MockDataSeeder.Content.cs.
    private static (ProfessionSpec, double)[] ProfessionChoices => Professions.Select(x => (x, x.Weight)).ToArray();

    private static (CitySpec, double)[] CityChoices => Cities.Select(x => (x, x.Weight)).ToArray();

    // ------------------------------------------------------------------------------------------------ random prospects

    /// <summary>One random prospect, entirely determined by the index. Contact points and consent first, then the outreach that suits the stage.</summary>
    private static Draft RandomDraft(BuildContext ctx, int index)
    {
        var rng = new SeededRandom(SeededRandom.Mix(RandomSeed, index));
        var d = new Draft { Index = index, Npi = SyntheticNpi.Create(20_000_000L + index * 7L) };

        var profession = rng.Weighted(ProfessionChoices);
        var specialty = rng.Pick(profession.Specialties);
        var city = rng.Weighted(CityChoices);

        d.FirstName = rng.Pick(FirstNames);
        d.LastName = rng.Pick(LastNames);
        d.Profession = profession.Name;
        d.Specialty = specialty.Specialty;
        d.TaxonomyCode = specialty.Taxonomy;
        d.City = city.City;
        d.StateCode = city.State;
        d.PostalCode = city.ZipPrefix + rng.Between(0, 99).ToString("D2");
        d.TimeZoneId = UsTimeZones.FromStateCode(city.State);
        d.Brand = ctx.BrandsByCode[BrandCodeFor(profession, rng)];
        d.Notes = rng.Chance(0.2) ? rng.Pick(ProspectNotes) : null;
        d.SourcedAt = Sec(ctx.Now.AddDays(-(0.3 + Math.Pow(rng.NextDouble(), 1.4) * 89.0)));

        var team = rng.Chance(0.9) ? profession.Team : 3 - profession.Team;
        d.Owner = rng.Pick(team == 1 ? ctx.Team1Owners : ctx.Team2Owners);
        d.SequenceNumber = team == 1 ? (rng.Chance(0.8) ? 1 : 3) : (rng.Chance(0.85) ? 2 : 3);

        // Which contact points exist, and whether consent was given for them.
        d.PersonalPhone = rng.Chance(0.82) ? ctx.Phones.Allocate(city.AreaCodes) : null;
        d.PracticePhone = rng.Chance(0.40) ? ctx.Phones.Allocate(city.AreaCodes) : null;
        d.PersonalEmail = rng.Chance(0.78) ? ctx.Emails.Personal(d.FirstName, d.LastName) : null;
        d.PracticeEmail = rng.Chance(0.30) ? ctx.Emails.Practice(d.LastName) : null;
        if (d.PersonalPhone is null && d.PracticePhone is null && d.PersonalEmail is null && d.PracticeEmail is null)
            d.PersonalEmail = ctx.Emails.Personal(d.FirstName, d.LastName);

        d.Sms = d.PersonalPhone is null ? ConsentGrant.None : rng.Weighted((ConsentGrant.Granted, 58.0), (ConsentGrant.None, 30.0), (ConsentGrant.Pending, 12.0));
        d.Email = d.PersonalEmail is null ? ConsentGrant.None : rng.Weighted((ConsentGrant.Granted, 62.0), (ConsentGrant.None, 28.0), (ConsentGrant.Pending, 10.0));
        d.SmsMethod = rng.Weighted(
            (ConsentMethodConstants.WebForm, 60.0), (ConsentMethodConstants.Verbal, 20.0),
            (ConsentMethodConstants.WrittenForm, 10.0), (ConsentMethodConstants.InboundReply, 10.0));
        d.EmailMethod = rng.Weighted(
            (ConsentMethodConstants.WebForm, 65.0), (ConsentMethodConstants.EmailConfirmation, 20.0), (ConsentMethodConstants.Verbal, 15.0));
        d.PracticeEmailConsent = d.PracticeEmail is not null && rng.Chance(0.3);

        d.Stage = rng.Weighted(
            (ProspectStageConstants.New, 22.0), (ProspectStageConstants.Contacted, 28.0), (ProspectStageConstants.Engaged, 15.0),
            (ProspectStageConstants.Interested, 10.0), (ProspectStageConstants.HandedOff, 5.0),
            (ProspectStageConstants.NotInterested, 10.0), (ProspectStageConstants.DoNotContact, 5.0));

        ConfigureOutreach(d, rng);
        ConfigureReachability(ctx, d, city, rng);
        return d;
    }

    private static string BrandCodeFor(ProfessionSpec profession, SeededRandom rng)
        => profession.Name switch
        {
            "Registered Nurse" => rng.Chance(0.8) ? "NUR" : "ALD",
            "Physical Therapist" or "Occupational Therapist" or "Speech-Language Pathologist" => rng.Chance(0.8) ? "THR" : "NUR",
            _ => rng.Weighted(("PHY", 70.0), ("LOC", 20.0), ("ALD", 10.0)),
        };

    /// <summary>What outreach this stage implies, and the event (reply, STOP, ...) that moves it there.</summary>
    private static void ConfigureOutreach(Draft d, SeededRandom rng)
    {
        d.EventAfterSent = rng.Between(1, 2);
        d.EventDelayHours = rng.Between(0.3, 20.0);

        switch (d.Stage)
        {
            case ProspectStageConstants.New:
                d.Journey = rng.Weighted((Journey.Untouched, 78.0), (Journey.Queued, 10.0), (Journey.DueNow, 12.0));
                break;

            case ProspectStageConstants.Contacted:
                d.Journey = rng.Weighted((Journey.Enrolled, 66.0), (Journey.CallsOnly, 22.0), (Journey.Paused, 12.0));
                if (d.Journey == Journey.CallsOnly)
                {
                    d.Calls = rng.Between(1, 3);
                }
                else if (d.Journey == Journey.Enrolled)
                {
                    d.Event = rng.Weighted(
                        (EventKind.None, 58.0), (EventKind.Stop, 12.0), (EventKind.Unsub, 10.0), (EventKind.Bounce, 6.0), (EventKind.Reply, 14.0));
                    d.Sentiment = Sentiment.Neutral;
                    d.SecondEnrollment = d.Event == EventKind.None && d.SequenceNumber != 3 && rng.Chance(0.10);
                }

                break;

            case ProspectStageConstants.Engaged:
                if (rng.Chance(0.8))
                    Replied(d, rng, rng.Chance(0.45) ? Sentiment.Positive : Sentiment.Neutral);
                else
                    SpokeOnly(d, rng);
                d.FollowUpDueToday = rng.Chance(0.15);
                break;

            case ProspectStageConstants.Interested:
                if (rng.Chance(0.7))
                    Replied(d, rng, Sentiment.Positive);
                else
                    SpokeOnly(d, rng);
                d.FollowUpDueToday = rng.Chance(0.15);
                break;

            case ProspectStageConstants.HandedOff:
                if (rng.Chance(0.9))
                    Replied(d, rng, Sentiment.Positive);
                else
                    SpokeOnly(d, rng);
                d.Handoff = rng.Weighted(
                    (HandoffSyncStatusConstants.Synced, 60.0), (HandoffSyncStatusConstants.Queued, 20.0), (HandoffSyncStatusConstants.Failed, 20.0));
                if (d.Handoff == HandoffSyncStatusConstants.Failed)
                    d.HandoffError = rng.Pick(HandoffErrors);
                break;

            case ProspectStageConstants.NotInterested:
                if (rng.Chance(0.65))
                    Replied(d, rng, Sentiment.Negative);
                else
                    SpokeOnly(d, rng);
                break;

            case ProspectStageConstants.DoNotContact:
                if (rng.Chance(0.65))
                {
                    d.Journey = Journey.Enrolled;
                    d.Event = EventKind.ManualDnc;
                }

                break;
        }

        if (d.Journey == Journey.Paused)
            d.Event = EventKind.None;

        if (d.Journey == Journey.Enrolled && d.Event == EventKind.None && d.Calls == 0 && rng.Chance(0.2))
            d.Calls = 1;
    }

    private static readonly string[] HandoffErrors =
    [
        "HireHub returned 503 Service Unavailable.",
        "HireHub rejected the candidate: a candidate with this email already exists.",
        "The request to HireHub timed out after 30 seconds.",
    ];

    private static void Replied(Draft d, SeededRandom rng, Sentiment sentiment)
    {
        d.Journey = Journey.Enrolled;
        d.Event = EventKind.Reply;
        d.Sentiment = sentiment;
    }

    private static void SpokeOnly(Draft d, SeededRandom rng)
    {
        d.Journey = Journey.CallsOnly;
        d.Calls = rng.Between(1, 3);
        d.CallsSpoke = true;
    }

    /// <summary>
    /// Makes sure the contact points and consent the outreach needs exist: a reply needs a message that was sent, so the channels must be
    /// reachable; a hand-off needs an email address. Other enrolled prospects are mostly reachable, and a few are not (they show the
    /// refusals in the outbox).
    /// </summary>
    private static void ConfigureReachability(BuildContext ctx, Draft d, CitySpec city, SeededRandom rng)
    {
        var needsSms = d.Event is EventKind.Reply or EventKind.Stop;
        var needsEmail = d.Event is EventKind.Reply or EventKind.Unsub or EventKind.Bounce || d.Stage == ProspectStageConstants.HandedOff;
        var enrolled = d.Journey is Journey.Enrolled or Journey.Paused or Journey.Queued or Journey.DueNow;
        var mostlyReachable = enrolled && d.Event == EventKind.None && rng.Chance(0.85);

        if (needsSms || mostlyReachable)
        {
            d.PersonalPhone ??= ctx.Phones.Allocate(city.AreaCodes);
            d.Sms = ConsentGrant.Granted;
            d.TimeZoneId ??= city.TimeZone;
        }

        if (needsEmail || mostlyReachable)
        {
            d.PersonalEmail ??= ctx.Emails.Personal(d.FirstName, d.LastName);
            d.Email = ConsentGrant.Granted;
        }

        // Where the prospect has no known time zone a recruiter sometimes sets it by hand.
        if (d.TimeZoneId is null && rng.Chance(0.4))
            d.TimeZoneId = city.TimeZone;

        d.LateConsent = enrolled && d.Journey == Journey.Enrolled && d.Event == EventKind.None && !d.SecondEnrollment && rng.Chance(0.06);
    }

    // ------------------------------------------------------------------------------------------------ showcase prospects

    /// <summary>
    /// The 15 hand-built prospects: each one is there to show something specific (a refusal reason, a reply that arrived today, a
    /// hand-off that failed, a prospect to send a STOP for). They are the whole dataset when <see cref="MockDataOptions.SmallTest"/> is set.
    /// </summary>
    private static List<Draft> ShowcaseDrafts(BuildContext ctx)
    {
        var now = ctx.Now;
        var list = new List<Draft>();

        // 1. Clean prospect for the STOP webhook exercise: a phone with granted SMS consent.
        var s1 = Show(ctx, 1, "Casey", "Alder", "Physician", "Family Medicine", "Atlanta", "Priya", "PHY", ProspectStageConstants.New, 3,
            "A prospect with nothing sent yet, a personal phone with granted SMS consent and a personal email with granted email consent. " +
            "Post a Twilio inbound webhook with the body STOP from this phone to see the opt-out: consent withdrawn, number suppressed, sequences stopped.");
        list.Add(s1);

        // 2. Clean prospect for the unsubscribe-link exercise.
        var s2 = Show(ctx, 2, "Devon", "Pruitt", "Nurse Practitioner", "Family", "Charlotte", "Tyler", "PHY", ProspectStageConstants.New, 4,
            "Same as the first, for the email side: open the unsubscribe link built from this prospect's email contact point id " +
            "(the harness prints how to make the token) to see the address suppressed and email consent withdrawn.");
        list.Add(s2);

        // 3. No consent.
        var s3 = Show(ctx, 3, "Harper", "Quill", "Physician", "Hospital Medicine", "Nashville", "Elena", "PHY", ProspectStageConstants.New, 5,
            "A personal phone and email with no consent record at all: the contact check says No consent for both channels. " +
            "It was enrolled five days ago, so every step was blocked and the outbox shows why.");
        s3.Sms = ConsentGrant.None;
        s3.Email = ConsentGrant.None;
        s3.Journey = Journey.Enrolled;
        s3.SequenceNumber = 1;
        s3.EnrolledAt = now.AddDays(-5);
        list.Add(s3);

        // 4. Suppressed (and not interested).
        var s4 = Show(ctx, 4, "Rowan", "Sable", "Physician", "Psychiatry", "Denver", "Jordan", "PHY", ProspectStageConstants.NotInterested, 20,
            "Consent is on file for both channels, but a recruiter put the phone and the email on the suppression list after the prospect " +
            "declined on a call: the contact check says Suppressed, which beats consent.");
        s4.Journey = Journey.CallsOnly;
        s4.Calls = 1;
        s4.CallsSpoke = true;
        s4.ManualPhoneSuppression = true;
        s4.ManualEmailSuppression = true;
        list.Add(s4);

        // 5. Practice line only.
        var s5 = Show(ctx, 5, "Sage", "Whitlock", "Physician Assistant", "Family Medicine", "Dallas", "Tyler", "PHY", ProspectStageConstants.New, 6,
            "Only an office phone (with SMS consent on file) and an office email (with email consent). A practice line is never texted, " +
            "so SMS is refused (the text step was blocked); the email is allowed (the email step went to the office address).");
        s5.Journey = Journey.Enrolled;
        s5.SequenceNumber = 1;
        s5.EnrolledAt = now.AddDays(-5);
        s5.PersonalPhone = null;
        s5.PersonalEmail = null;
        s5.PracticePhone = ctx.Phones.Allocate(Cities.First(x => x.City == "Dallas").AreaCodes);
        s5.PracticeEmail = ctx.Emails.Practice(s5.LastName);
        s5.Sms = ConsentGrant.None;
        s5.Email = ConsentGrant.None;
        s5.PracticePhoneSmsConsent = true;
        s5.PracticeEmailConsent = true;
        list.Add(s5);

        // 6. Unknown time zone.
        var s6 = Show(ctx, 6, "Blair", "Hensley", "Physician", "Anesthesiology", "Houston", "Tyler", "PHY", ProspectStageConstants.New, 7,
            "Consent for both channels, but no time zone (Texas spans two): texts are withheld because quiet hours cannot be checked. " +
            "Email is allowed. Setting the time zone makes the text allowed. It was enrolled five days ago: the first text was blocked " +
            "for the missing time zone and the later email went out.");
        s6.TimeZoneId = null;
        s6.Journey = Journey.Enrolled;
        s6.SequenceNumber = 1;
        s6.EnrolledAt = now.AddDays(-5);
        list.Add(s6);

        // 7. Consent withdrawn by STOP.
        var s7 = Show(ctx, 7, "Morgan", "Fenwick", "Nurse Practitioner", "Adult-Gerontology", "Charlotte", "Dana", "PHY", ProspectStageConstants.Contacted, 16,
            "Texted by the physician sequence, replied STOP: SMS consent withdrawn, the number suppressed, the sequence stopped by opt-out. " +
            "Email is still allowed.");
        s7.Journey = Journey.Enrolled;
        s7.SequenceNumber = 1;
        s7.EnrolledAt = now.AddDays(-12);
        s7.Event = EventKind.Stop;
        s7.EventAfterSent = 1;
        s7.EventDelayHours = 2;
        list.Add(s7);

        // 8. Do not contact.
        var s8 = Show(ctx, 8, "Ellis", "Kendrick", "Physician", "Cardiology", "Philadelphia", "Dana", "ALD", ProspectStageConstants.DoNotContact, 14,
            "Marked do not contact after the first text. Every contact point is suppressed and the next step was blocked, which ended " +
            "the enrolment as stopped by opt-out.");
        s8.Journey = Journey.Enrolled;
        s8.SequenceNumber = 1;
        s8.EnrolledAt = now.AddDays(-9);
        s8.Event = EventKind.ManualDnc;
        s8.EventAfterSent = 1;
        s8.EventDelayHours = 5;
        list.Add(s8);

        // 9. Positive text reply this morning.
        var s9 = Show(ctx, 9, "Reese", "Calloway", "Physician", "Emergency Medicine", "Atlanta", "Priya", "PHY", ProspectStageConstants.Engaged, 2,
            "Replied to the first text about 95 minutes ago: the sequence stopped by reply and a follow-up for the owner is due now. " +
            "Today's replies and today's follow-ups on the home page come from prospects like this.");
        s9.Journey = Journey.Enrolled;
        s9.SequenceNumber = 1;
        s9.EnrolledAt = now.AddHours(-30);
        s9.Event = EventKind.Reply;
        s9.EventAfterSent = 1;
        s9.EventAt = now.AddMinutes(-95);
        s9.Sentiment = Sentiment.Positive;
        s9.KeepReplyFollowUpOpen = true;
        list.Add(s9);

        // 10. Neutral email reply this morning.
        var s10 = Show(ctx, 10, "Rory", "Whitcombe", "Registered Nurse", "Critical Care", "Columbus", "Aisha", "NUR", ProspectStageConstants.Engaged, 2,
            "Replied by email 40 minutes ago with a question. The nursing sequence stopped by reply and the owner has an open follow-up.");
        s10.Journey = Journey.Enrolled;
        s10.SequenceNumber = 2;
        s10.EnrolledAt = now.AddHours(-30);
        s10.Event = EventKind.Reply;
        s10.EventAfterSent = 1;
        s10.EventAt = now.AddMinutes(-40);
        s10.Sentiment = Sentiment.Neutral;
        s10.KeepReplyFollowUpOpen = true;
        list.Add(s10);

        // 11. Paused enrolment, overdue and due-today follow-ups.
        var s11 = Show(ctx, 11, "Skyler", "Brandt", "Occupational Therapist", "Skilled Nursing", "Minneapolis", "Marcus", "THR", ProspectStageConstants.Interested, 8,
            "A paused enrolment, a real conversation on a call, one follow-up overdue by three days and another due later today.");
        s11.Journey = Journey.Paused;
        s11.SequenceNumber = 2;
        s11.EnrolledAt = now.AddDays(-6);
        s11.Calls = 1;
        s11.CallsSpoke = true;
        s11.FollowUpDueToday = true;
        s11.OverdueFollowUpDays = 3;
        list.Add(s11);

        // 12. A step due and not yet dispatched.
        var s12 = Show(ctx, 12, "Emery", "Castellano", "Physician", "Hospital Medicine", "Raleigh", "Jordan", "LOC", ProspectStageConstants.New, 1,
            "Enrolled an hour ago: the first text fell due a few minutes ago and has not been dispatched. Run the dispatcher " +
            "(or wait for its next interval) and the log-only sender will 'send' it into the outbox.");
        s12.Journey = Journey.DueNow;
        s12.SequenceNumber = 1;
        list.Add(s12);

        // 13. Handed off and synced.
        var s13 = Show(ctx, 13, "Lane", "Pemberton", "Physician", "Internal Medicine", "Baltimore", "Dana", "PHY", ProspectStageConstants.HandedOff, 14,
            "Replied to the first text and was handed off; HireHub accepted the candidate (synced).");
        s13.Journey = Journey.Enrolled;
        s13.SequenceNumber = 1;
        s13.EnrolledAt = now.AddDays(-14);
        s13.Event = EventKind.Reply;
        s13.EventAfterSent = 1;
        s13.EventDelayHours = 3;
        s13.Sentiment = Sentiment.Positive;
        s13.Handoff = HandoffSyncStatusConstants.Synced;
        list.Add(s13);

        // 14. Handed off, push failed.
        var s14 = Show(ctx, 14, "Tatum", "Orsini", "Nurse Anesthetist (CRNA)", "Anesthesia", "Seattle", "Elena", "PHY", ProspectStageConstants.HandedOff, 10,
            "Handed off, but the push to HireHub failed three times. Use it to try the retry button and the failed badge.");
        s14.Journey = Journey.Enrolled;
        s14.SequenceNumber = 1;
        s14.EnrolledAt = now.AddDays(-10);
        s14.Event = EventKind.Reply;
        s14.EventAfterSent = 1;
        s14.EventDelayHours = 4;
        s14.Sentiment = Sentiment.Positive;
        s14.Handoff = HandoffSyncStatusConstants.Failed;
        s14.HandoffError = "HireHub returned 503 Service Unavailable.";
        list.Add(s14);

        // 15. Hard bounce.
        var s15 = Show(ctx, 15, "Wren", "Delacroix", "Speech-Language Pathologist", "Schools", "Atlanta", "Ben", "THR", ProspectStageConstants.Contacted, 10,
            "The first email hard-bounced: the address is suppressed and its contact point marked inactive, so the later email step was " +
            "blocked. The text step still went out.");
        s15.Journey = Journey.Enrolled;
        s15.SequenceNumber = 2;
        s15.EnrolledAt = now.AddDays(-10);
        s15.Event = EventKind.Bounce;
        s15.EventAfterSent = 1;
        s15.EventDelayHours = 6;
        list.Add(s15);

        return list;
    }

    /// <summary>A showcase prospect with a personal phone and email, both with granted consent, owned by the named recruiter.</summary>
    private static Draft Show(
        BuildContext ctx,
        int number,
        string first,
        string last,
        string profession,
        string specialty,
        string cityName,
        string ownerFirstName,
        string brandCode,
        ProspectStageConstants stage,
        int daysSinceSourced,
        string description)
    {
        var professionSpec = Professions.First(x => x.Name == profession);
        var specialtySpec = professionSpec.Specialties.First(x => x.Specialty == specialty);
        var city = Cities.First(x => x.City == cityName);

        return new Draft
        {
            Index = 1_000_000 + number,
            Npi = ShowcaseNpi(number),
            FirstName = first,
            LastName = last,
            Profession = profession,
            Specialty = specialty,
            TaxonomyCode = specialtySpec.Taxonomy,
            City = city.City,
            StateCode = city.State,
            PostalCode = city.ZipPrefix + "01",
            TimeZoneId = UsTimeZones.FromStateCode(city.State) ?? city.TimeZone,
            Owner = ctx.Owners.First(x => x.FirstName == ownerFirstName),
            Brand = ctx.BrandsByCode[brandCode],
            Stage = stage,
            SourcedAt = Sec(ctx.Now.AddDays(-daysSinceSourced)),
            Showcase = description,
            PersonalPhone = ctx.Phones.Allocate(city.AreaCodes),
            PersonalEmail = ctx.Emails.Personal(first, last),
            Sms = ConsentGrant.Granted,
            Email = ConsentGrant.Granted,
            SmsMethod = ConsentMethodConstants.WebForm,
            EmailMethod = ConsentMethodConstants.WebForm,
            Journey = Journey.Untouched,
            Event = EventKind.None,
            EventAfterSent = 1,
            EventDelayHours = 4,
        };
    }
}
