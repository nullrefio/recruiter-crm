namespace Nullref.RecruiterCrm.MockData;

/// <summary>
/// Everything a person reads or a reference list: names, specialties, places, template and reply text. Kept apart from the logic so
/// the logic reads as logic. Every name is invented; every street address is fictional.
/// </summary>
public static partial class MockDataSeeder
{
    // ------------------------------------------------------------------------------------------------ brands

    internal sealed record BrandSpec(string Code, string Name, string Website, string PostalAddress, int SortOrder);

    internal static readonly BrandSpec[] BrandSpecs =
    [
        new("PHY", "Demo Physician Search", "https://physicians.example.com", "2500 Demo Parkway, Suite 100, Atlanta, GA 30339", 1),
        new("NUR", "Demo Nursing", "https://nursing.example.com", "2500 Demo Parkway, Suite 200, Atlanta, GA 30339", 2),
        new("THR", "Demo Therapy", "https://therapy.example.com", "2500 Demo Parkway, Suite 300, Atlanta, GA 30339", 3),
        new("ALD", "Demo Allied Staffing", "https://allied.example.com", "2500 Demo Parkway, Suite 400, Atlanta, GA 30339", 4),
        new("LOC", "Demo Locums", "https://locums.example.com", "2500 Demo Parkway, Suite 500, Atlanta, GA 30339", 5),
    ];

    // ------------------------------------------------------------------------------------------------ people

    internal sealed record UserSpec(string First, string Last, UserRoleConstants Role, int Team, string TimeZone);

    /// <summary>Team 0 = none, 1 = the physician team, 2 = the nursing and allied team. The first user of each team is its lead.</summary>
    internal static readonly UserSpec[] UserSpecs =
    [
        new("Morgan", "Hale", UserRoleConstants.Admin, 0, "America/New_York"),
        new("Dana", "Whitfield", UserRoleConstants.TeamLead, 1, "America/New_York"),
        new("Priya", "Raman", UserRoleConstants.Recruiter, 1, "America/New_York"),
        new("Tyler", "Brooks", UserRoleConstants.Recruiter, 1, "America/Chicago"),
        new("Elena", "Vasquez", UserRoleConstants.Recruiter, 1, "America/Denver"),
        new("Jordan", "Lee", UserRoleConstants.Recruiter, 1, "America/Los_Angeles"),
        new("Marcus", "Bell", UserRoleConstants.TeamLead, 2, "America/Chicago"),
        new("Aisha", "Johnson", UserRoleConstants.Recruiter, 2, "America/New_York"),
        new("Ben", "Kowalski", UserRoleConstants.Recruiter, 2, "America/New_York"),
        new("Chloe", "Nguyen", UserRoleConstants.Recruiter, 2, "America/Los_Angeles"),
        new("Sam", "Patel", UserRoleConstants.Recruiter, 2, "America/Chicago"),
        new("Riley", "Chen", UserRoleConstants.Viewer, 1, "America/New_York"),
    ];

    internal static readonly string[] TeamNames = ["Physician Search Team", "Nursing and Allied Team"];

    internal static readonly string[] FirstNames =
    [
        "James", "Maria", "Robert", "Linda", "Michael", "Priya", "David", "Susan", "Wei", "Karen", "Omar", "Nancy", "Daniel", "Aisha",
        "Carlos", "Emily", "Raj", "Jennifer", "Andre", "Olivia", "Samuel", "Hannah", "Victor", "Grace", "Tomas", "Rachel", "Ibrahim",
        "Megan", "Kenji", "Laura", "Anthony", "Sofia", "Ethan", "Natalie", "Hassan", "Brianna", "Marcus", "Katherine", "Luis", "Amanda",
        "Jamal", "Stephanie", "Nikhil", "Rebecca", "Patrick", "Yuki", "Gabriel", "Christine", "Terrence", "Alina", "Benjamin", "Monica",
        "Evan", "Tamara", "Felix", "Diane", "Arjun", "Courtney", "Leonard", "Fatima", "Ryan", "Joanna", "Mateo", "Heather", "Calvin",
        "Elizabeth", "Dmitri", "Erica", "Noah", "Valerie", "Sanjay", "Allison", "Trevor", "Leila", "Gregory", "Danielle", "Isaiah",
        "Whitney", "Jun", "Margaret", "Reggie", "Tanya", "Oscar", "Paula", "Miles", "Renee",
    ];

    internal static readonly string[] LastNames =
    [
        "Anderson", "Okafor", "Nguyen", "Patel", "Martinez", "Johnson", "Kim", "Williams", "Singh", "Garcia", "Brown", "Chen", "Davis",
        "Rodriguez", "Lee", "Wilson", "Ahmed", "Thompson", "Hernandez", "Moore", "Khan", "Taylor", "Lopez", "Jackson", "Gupta", "White",
        "Perez", "Harris", "Sharma", "Clark", "Ramirez", "Lewis", "Reddy", "Robinson", "Walker", "Young", "Allen", "King", "Wright",
        "Scott", "Torres", "Hill", "Adeyemi", "Green", "Adams", "Nelson", "Baker", "Hall", "Rivera", "Campbell", "Mitchell", "Carter",
        "Roberts", "Gomez", "Phillips", "Evans", "Turner", "Diaz", "Parker", "Cruz", "Edwards", "Collins", "Reyes", "Stewart", "Morris",
        "Morales", "Murphy", "Cook", "Rogers", "Gutierrez", "Ortiz", "Morgan", "Cooper", "Peterson", "Bailey", "Reed", "Kelly", "Howard",
        "Ramos", "Kowalczyk", "Cox", "Ward", "Richardson", "Watson", "Brooks", "Chavez", "Wood", "James", "Bennett", "Gray", "Mendoza",
        "Ruiz", "Hughes", "Price", "Alvarez", "Castillo", "Sanders", "Patterson", "Fischer", "Okonkwo", "Haddad", "Yamamoto", "Novak",
        "O'Brien", "Abdullah", "Santos", "Vasquez", "Lindqvist", "Mukherjee", "Duarte", "Bianchi", "Tran", "Nakamura", "Petrov", "Osei",
    ];

    // ------------------------------------------------------------------------------------------------ professions

    internal sealed record ProfessionSpec(string Name, double Weight, int Team, (string Specialty, string Taxonomy)[] Specialties);

    /// <summary>NUCC taxonomy codes written from memory; a code that is slightly off changes nothing the demo shows.</summary>
    internal static readonly ProfessionSpec[] Professions =
    [
        new("Physician", 42, 1,
        [
            ("Family Medicine", "207Q00000X"), ("Internal Medicine", "207R00000X"), ("Emergency Medicine", "207P00000X"),
            ("Anesthesiology", "207L00000X"), ("Psychiatry", "2084P0800X"), ("Pediatrics", "208000000X"),
            ("General Surgery", "208600000X"), ("Obstetrics & Gynecology", "207V00000X"), ("Orthopedic Surgery", "207X00000X"),
            ("Cardiology", "207RC0000X"), ("Hospital Medicine", "208M00000X"), ("Neurology", "2084N0400X"),
            ("Diagnostic Radiology", "2085R0202X"), ("Urology", "208800000X"),
        ]),
        new("Nurse Practitioner", 12, 1,
        [
            ("Family", "363LF0000X"), ("Adult-Gerontology", "363LA2200X"), ("Psychiatric and Mental Health", "363LP0808X"), ("Acute Care", "363LA2100X"),
        ]),
        new("Physician Assistant", 8, 1,
        [
            ("Emergency Medicine", "363A00000X"), ("Orthopedic Surgery", "363A00000X"), ("Family Medicine", "363A00000X"), ("Dermatology", "363A00000X"),
        ]),
        new("Nurse Anesthetist (CRNA)", 6, 1, [("Anesthesia", "367500000X")]),
        new("Registered Nurse", 12, 2,
        [
            ("Critical Care", "163WC0200X"), ("Emergency", "163WE0003X"), ("Medical-Surgical", "163WM0705X"), ("Operating Room", "163W00000X"),
        ]),
        new("Physical Therapist", 8, 2, [("Orthopedic", "225100000X"), ("Acute Care", "225100000X"), ("Home Health", "225100000X")]),
        new("Occupational Therapist", 4, 2, [("Skilled Nursing", "225X00000X"), ("Pediatrics", "225X00000X")]),
        new("Speech-Language Pathologist", 4, 2, [("Schools", "235Z00000X"), ("Skilled Nursing", "235Z00000X")]),
    ];

    // ------------------------------------------------------------------------------------------------ places

    internal sealed record CitySpec(string City, string State, string ZipPrefix, string TimeZone, double Weight, int[] AreaCodes);

    /// <summary>
    /// Real cities with real area codes, so a phone reads as plausible; the number itself is always in the reserved 555-01xx range.
    /// <c>TimeZone</c> is the city's true zone: it is used for a prospect only when the state is wholly in one zone (the sourcing rule) or a
    /// recruiter "set it by hand" (drawn); otherwise the prospect's zone is left unknown and texts are withheld.
    /// </summary>
    internal static readonly CitySpec[] Cities =
    [
        new("Atlanta", "GA", "303", "America/New_York", 6, [404, 678, 770]), new("Savannah", "GA", "314", "America/New_York", 1.5, [912]),
        new("Birmingham", "AL", "352", "America/Chicago", 2.5, [205]), new("Montgomery", "AL", "361", "America/Chicago", 1, [334]),
        new("Nashville", "TN", "372", "America/Chicago", 3, [615]), new("Memphis", "TN", "381", "America/Chicago", 1.5, [901]),
        new("Knoxville", "TN", "379", "America/New_York", 1, [865]),
        new("Charlotte", "NC", "282", "America/New_York", 3.5, [704, 980]), new("Raleigh", "NC", "276", "America/New_York", 2.5, [919]),
        new("Columbia", "SC", "292", "America/New_York", 1.5, [803]), new("Charleston", "SC", "294", "America/New_York", 1.5, [843]),
        new("Jacksonville", "FL", "322", "America/New_York", 2.5, [904]), new("Tampa", "FL", "336", "America/New_York", 3, [813]),
        new("Orlando", "FL", "328", "America/New_York", 2.5, [407]), new("Miami", "FL", "331", "America/New_York", 2.5, [305, 786]),
        new("Houston", "TX", "770", "America/Chicago", 3.5, [713, 281]), new("Dallas", "TX", "752", "America/Chicago", 3.5, [214, 972]),
        new("Austin", "TX", "787", "America/Chicago", 2.5, [512]), new("San Antonio", "TX", "782", "America/Chicago", 2, [210]),
        new("New Orleans", "LA", "701", "America/Chicago", 1.5, [504]), new("Baton Rouge", "LA", "708", "America/Chicago", 1, [225]),
        new("Jackson", "MS", "392", "America/Chicago", 1, [601]), new("Little Rock", "AR", "722", "America/Chicago", 1, [501]),
        new("Louisville", "KY", "402", "America/New_York", 1.5, [502]), new("Lexington", "KY", "405", "America/New_York", 1, [859]),
        new("Indianapolis", "IN", "462", "America/New_York", 2, [317]), new("Columbus", "OH", "432", "America/New_York", 2.5, [614]),
        new("Cleveland", "OH", "441", "America/New_York", 2, [216]), new("Pittsburgh", "PA", "152", "America/New_York", 2, [412]),
        new("Philadelphia", "PA", "191", "America/New_York", 2.5, [215, 267]), new("Richmond", "VA", "232", "America/New_York", 1.5, [804]),
        new("Baltimore", "MD", "212", "America/New_York", 2, [410, 443]), new("Boston", "MA", "021", "America/New_York", 2, [617]),
        new("Hartford", "CT", "061", "America/New_York", 1, [860]), new("New York", "NY", "100", "America/New_York", 3, [212, 646]),
        new("Chicago", "IL", "606", "America/Chicago", 3.5, [312, 773]), new("Milwaukee", "WI", "532", "America/Chicago", 1.5, [414]),
        new("Minneapolis", "MN", "554", "America/Chicago", 2, [612]), new("St. Louis", "MO", "631", "America/Chicago", 2, [314]),
        new("Kansas City", "MO", "641", "America/Chicago", 1.5, [816]), new("Oklahoma City", "OK", "731", "America/Chicago", 1.5, [405]),
        new("Denver", "CO", "802", "America/Denver", 2.5, [303, 720]), new("Salt Lake City", "UT", "841", "America/Denver", 1.5, [801]),
        new("Phoenix", "AZ", "850", "America/Phoenix", 2.5, [602, 480]), new("Las Vegas", "NV", "891", "America/Los_Angeles", 1.5, [702]),
        new("Seattle", "WA", "981", "America/Los_Angeles", 2, [206]), new("Portland", "OR", "972", "America/Los_Angeles", 1.5, [503]),
        new("Sacramento", "CA", "958", "America/Los_Angeles", 1.5, [916]), new("Los Angeles", "CA", "900", "America/Los_Angeles", 3, [213, 323]),
        new("San Diego", "CA", "921", "America/Los_Angeles", 2, [619]),
    ];

    // ------------------------------------------------------------------------------------------------ message templates

    internal sealed record TemplateSpec(string Key, string Name, ChannelConstants Channel, string? Subject, string Body);

    internal static readonly TemplateSpec[] TemplateSpecs =
    [
        new("phys-text-intro", "Physician intro (text)", ChannelConstants.Sms, null,
            "Hi {{first_name}}, this is {{recruiter_name}} with {{brand_name}}. We are hiring {{specialty}} clinicians near {{city}}, {{state}} with strong pay and flexible schedules. Open to hearing more?"),
        new("phys-text-checkin", "Physician check-in (text)", ChannelConstants.Sms, null,
            "Hi {{first_name}}, {{recruiter_name}} again from {{brand_name}}. Still happy to share details on {{specialty}} roles in {{state}}. Is there a good time to talk this week?"),
        new("phys-email-intro", "Physician intro (email)", ChannelConstants.Email, "{{specialty}} opportunities in {{state}}",
            "Hi {{first_name}},\n\nI am {{recruiter_name}} at {{brand_name}}. We are working with facilities near {{city}} that are looking for a {{profession}} in {{specialty}}, with competitive pay, a clear schedule and help with licensing.\n\nWould a short call this week suit you? Reply here or text me back and I will work around your day.\n\n{{recruiter_name}}\n{{brand_name}}"),
        new("phys-email-followup", "Physician follow-up (email)", ChannelConstants.Email, "Following up on {{specialty}} roles near {{city}}",
            "Hi {{first_name}},\n\nJust following up on my note about {{specialty}} openings in {{state}}. If the timing is not right, tell me when to check back and I will.\n\n{{recruiter_name}}\n{{brand_name}}"),
        new("nurse-email-welcome", "Nurse and allied welcome (email)", ChannelConstants.Email, "New {{profession}} roles in {{state}}",
            "Hi {{first_name}},\n\nI am {{recruiter_name}} with {{brand_name}}. We place {{profession}}s in {{specialty}} across {{state}} and nearby, with weekly pay, travel and per-diem options.\n\nIf you would like to see what is open near {{city}}, just reply and I will send a short list.\n\n{{recruiter_name}}\n{{brand_name}}"),
        new("nurse-text-checkin", "Nurse and allied check-in (text)", ChannelConstants.Sms, null,
            "Hi {{first_name}}, it is {{recruiter_name}} at {{brand_name}}. I have {{specialty}} openings near {{city}}. Want me to send details by text?"),
        new("reengage-email", "Re-engage (email)", ChannelConstants.Email, "Still looking in {{state}}?",
            "Hi {{first_name}},\n\nIt has been a little while since we were in touch. New {{specialty}} positions have opened near {{city}}. If you are curious, reply with the best time for a quick call.\n\n{{recruiter_name}}\n{{brand_name}}"),
        new("reengage-text", "Re-engage (text)", ChannelConstants.Sms, null,
            "Hi {{first_name}}, {{recruiter_name}} from {{brand_name}}. New {{specialty}} roles just opened in {{state}}. Worth a quick chat?"),
    ];

    internal sealed record SequenceSpec(string Name, string Description, int OwnerTeam, (string Template, int DelayHours, int StartHour, int EndHour)[] Steps);

    internal static readonly SequenceSpec[] SequenceSpecs =
    [
        new("Physician outreach: text, email, text, email",
            "Four touches over about a week for physicians, advanced practice clinicians and CRNAs: a text, an email, a check-in text and a follow-up email.", 1,
            [("phys-text-intro", 1, 9, 17), ("phys-email-intro", 48, 8, 18), ("phys-text-checkin", 72, 9, 17), ("phys-email-followup", 120, 8, 18)]),
        new("Nurse and allied welcome: email, text, email",
            "Three touches for nurses and therapists: a welcome email, a text two days later and a re-engagement email.", 2,
            [("nurse-email-welcome", 1, 8, 18), ("nurse-text-checkin", 48, 9, 17), ("reengage-email", 96, 8, 18)]),
        new("Re-engagement after a quiet month",
            "Two light touches for prospects who went quiet: an email and then a text.", 1,
            [("reengage-email", 24, 9, 17), ("reengage-text", 72, 9, 17)]),
    ];

    // ------------------------------------------------------------------------------------------------ consent wording

    internal static string SmsWording(ConsentMethodConstants method, string brandName)
        => method switch
        {
            ConsentMethodConstants.WebForm => $"I agree to receive text messages from {brandName} about job opportunities at the number I entered. Message frequency varies. Message and data rates may apply. Reply STOP to opt out.",
            ConsentMethodConstants.Verbal => $"Recruiter asked on a call: \"May {brandName} text you about openings that match your background?\" The prospect said yes.",
            ConsentMethodConstants.WrittenForm => $"Candidate contact preferences form, signed: \"{brandName} may contact me by text message about job opportunities.\"",
            ConsentMethodConstants.InboundReply => "The prospect texted first and asked to be contacted by text.",
            _ => $"The prospect agreed to receive text messages from {brandName}.",
        };

    internal static string EmailWording(ConsentMethodConstants method, string brandName)
        => method switch
        {
            ConsentMethodConstants.WebForm => $"I agree to receive emails from {brandName} about job opportunities. I can unsubscribe at any time.",
            ConsentMethodConstants.EmailConfirmation => $"The prospect replied to a confirmation email agreeing to receive job emails from {brandName}.",
            ConsentMethodConstants.Verbal => $"Recruiter asked on a call: \"May {brandName} email you about openings?\" The prospect said yes.",
            _ => $"The prospect agreed to receive emails from {brandName}.",
        };

    // ------------------------------------------------------------------------------------------------ replies, calls, notes

    internal static readonly string[] PositiveSmsReplies =
    [
        "Yes, I'm open to hearing more. Can you call me this afternoon?",
        "Interested. What is the pay rate for that?",
        "Sure, send me the details.",
        "I'd like to learn more. What's the schedule like?",
        "Thanks for reaching out. I'm looking for something closer to home, what do you have?",
    ];

    internal static readonly string[] NeutralSmsReplies =
    [
        "Who is this?",
        "Which hospital is this at?",
        "Is this locums or permanent?",
        "How did you get my number?",
        "What kind of hours are we talking about?",
    ];

    internal static readonly string[] NegativeSmsReplies =
    [
        "Not interested, thanks.",
        "I'm happy where I am right now. Thanks anyway.",
        "No thank you, I just signed a new contract.",
    ];

    internal static readonly string[] StopReplies = ["STOP", "Stop", "stop", "UNSUBSCRIBE", "STOPALL", "Quit"];

    internal static readonly string[] PositiveEmailReplies =
    [
        "Hi, thanks for the note. I'd be glad to talk. I am free Thursday after 2 pm. What numbers should I call?",
        "This looks interesting. Could you send the pay range and the call schedule?",
        "Yes, please send details. I'm open to a move in the next few months.",
    ];

    internal static readonly string[] NeutralEmailReplies =
    [
        "Thanks. Can you tell me which facility this is and whether it is employed or contract?",
        "What states do you need me licensed in?",
        "Interesting, but I'm not sure about the timing. What is the typical start date?",
    ];

    internal static readonly string[] NegativeEmailReplies =
    [
        "Thank you, but I'm not looking right now.",
        "Appreciate the note. I'm committed to my current group for at least another year.",
    ];

    internal static readonly (string Outcome, int Seconds)[] CallNoContactOutcomes =
    [
        ("No answer", 0), ("Left voicemail", 38), ("Left voicemail", 45), ("No answer", 0), ("Number not in service", 0),
    ];

    internal static readonly string[] CallSpokeBodies =
    [
        "Spoke for a few minutes about schedule and pay. Wants the details by email.",
        "Good conversation. Looking for fewer nights and a shorter commute.",
        "Asked about malpractice coverage and licensing help. Sending a summary.",
        "Open to locums first, permanent later. Prefers the Southeast.",
    ];

    internal static readonly string[] NoteBodies =
    [
        "Prefers texts after 6 pm local time.",
        "Licensed in two states already; would need a third for most roles.",
        "Mentioned a spouse who also works in healthcare. Ask about both.",
        "Contract ends in the spring. Check in again in March.",
        "Gave a referral to a colleague in the same group.",
        "Wants to avoid call shifts if possible.",
    ];

    internal static readonly string[] PlannedFollowUpTitles =
    [
        "Call {first} again",
        "Send {brand} job list for {specialty}",
        "Check in after the intro call",
        "Ask for an updated CV",
        "Confirm licensure states",
    ];

    internal static readonly string[] ProspectNotes =
    [
        "Prefers evenings. Spouse is also a clinician.",
        "Referred by a current candidate.",
        "Interested in locums first.",
        "Wants a 4-day week.",
        "Open to relocating for the right role.",
        "Board certification renewal due this year.",
    ];

    internal static readonly string[] SavedSearchNames =
    [
        "Family Medicine, Southeast", "Hospitalists, Carolinas", "Psychiatry NPs, Midwest", "CRNAs, Mountain West", "ICU nurses, Texas",
        "Physical therapists, Florida", "Emergency physicians, Gulf Coast", "Occupational therapists, Pacific Northwest", "Anesthesiologists, Ohio Valley",
        "Orthopedic PAs, Mid-Atlantic", "Speech-language pathologists, Georgia", "Pediatricians, Texas triangle",
    ];
}
