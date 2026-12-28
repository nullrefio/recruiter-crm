# AGENTS.md

## What this is

The bottom of the dependency order: every enum the platform stores and the database-wide names more
than one layer must agree on. **No project or package dependencies.** Every project's `GlobalUsings.cs`
carries `global using Nullref.RecruiterCrm.Domain.Types;`.

## Layout

```
DatabaseConstantValues.cs        CollationName = "ci_collation"
ProspectStageConstants.cs        New, Contacted, Engaged, Interested, HandedOff, NotInterested, DoNotContact
ChannelConstants.cs              Sms, Email (the unit consent and sending are per; calls are activities, not channels)
ConsentStatusConstants.cs        Granted, Withdrawn, Pending
ConsentMethodConstants.cs        WebForm, WrittenForm, Verbal, InboundReply, EmailConfirmation
ActivityTypeConstants.cs         Call, Email, Text, Note, Meeting
DirectionConstants.cs            Outbound, Inbound (Unknown = not applicable, e.g. a note)
EnrollmentStatusConstants.cs     Active, Paused, Completed, StoppedByReply, StoppedByOptOut
MessageStatusConstants.cs        Queued, Sent, Delivered, Failed, Received, Blocked
UserRoleConstants.cs             Admin, TeamLead, Recruiter, Viewer
PermissionConstants.cs           20 permissions (Display/Description on each)
PermissionCategories.cs          GetCategoryForPermission(PermissionConstants), a static class, not an enum
ContactPointTypeConstants.cs     Email, Phone (also the key type of a suppression)
ContactPointKindConstants.cs     Personal, Practice (a practice line is never texted)
ContactPointSourceConstants.cs   Entered, ProvidedByProspect, Nppes, Import
SuppressionReasonConstants.cs    OptOut, Unsubscribed, Bounced, Complaint, Manual
HandoffSyncStatusConstants.cs    Queued, Synced, Failed
ContactDecisionReasonConstants.cs  why the CanContact gate answered as it did (Allowed, DoNotContactStage, NoContactPoint, ContactPointInactive, PracticeLineNotTextable, Suppressed, NoConsent, ConsentWithdrawn, TimeZoneUnknown, QuietHours, UnsupportedChannel); not stored, only returned
FollowUpTaskViewConstants.cs     Open, DueToday, Overdue, Done, All: a follow-up list filter only; not stored, so no database constraint
GlobalUsings.cs
```

Nine of these were in the original design (`ProspectStage`, `Channel`, `ConsentStatus`, `ActivityType`, `EnrollmentStatus`,
`MessageStatus`, `UserRole`, `Permission`, `DatabaseConstantValues`). The other seven were added because the
plan's own data model needs them: a contact point's email/phone type, personal/practice kind and source, a consent
method, a message direction, a suppression reason and a hand-off sync status. That is additive, not a conflict.

## Conventions

- Every enum lives here, ends in `Constants`, is `int`-backed with **explicit values never renumbered or reused**
  (only append), and starts with **`Unknown = 0`** (standards §3). This differs from the reference app, whose stored
  enums predate the rule; there is nothing to protect here, so the standard is followed.
- Every enum member has `[Display(Name = ...)]` and `[Description(...)]`: all of them are user-visible or seeded.
- `EnrollmentStatusConstants.Active = 1` is written into the filter of the partial unique index on `enrollment`
  (`status = 1`). Renumbering it would silently break that index.
- `PermissionConstants`: adding a permission takes an enum value and a case in `PermissionCategories`.
  Which role holds which permission is not decided here.
- Adding an enum: put it here with the suffix, give the entity property `[EnumConstraint(typeof(XConstants))]`
  and the model property `[EnumDataType(typeof(XConstants))]`.

## Tests

None of its own. `WebsiteApi.ValidatorTests` guards the enum rules once it has content.

## Known gaps / verification status

- **Nothing here has been compiled, restored or run** (no .NET SDK was available). The files were generated from one scratch model description and read back, not compiled.
- Which permissions each `UserRoleConstants` member holds is not defined yet.
- Step 10 added `WebhookOutcomeConstants` (Processed, Duplicate, Unmatched, Ignored, Confirmed) and `DeliverySignalConstants` (OptedOut, Complaint, HardBounce). Neither is stored in a column. Uncompiled.
