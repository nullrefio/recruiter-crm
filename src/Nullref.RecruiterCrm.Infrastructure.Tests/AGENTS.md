# AGENTS.md

## What this is

xunit tests for `Nullref.RecruiterCrm.Infrastructure`: pure functions only, no database, no seed data.

## Layout

```
GlobalUsings.cs   xunit, NodaTime, ModelBases.Exceptions; ExcludeFromCodeCoverage for the assembly
```

## Known gaps / verification status

- **Nothing here has been compiled, restored or run** (no .NET SDK was available).
- Tests so far: `PasswordHasherTests`, `PasswordPolicyTests` (step 4); `PhoneNumberNormalizerTests`, `UsTimeZonesTests` (step 5); `EmailAddressNormalizerTests`, `ContactValueNormalizerTests`, `QuietHoursTests` (step 6); `LocalDayTests` (step 7); `MergeFieldsTests` (step 8); `SendWindowTests`, `UnsubscribeTokenTests`, `MessagingSettingsTests` (step 9).
- Step 10 tests: `OptOutKeywordsTests`, and the webhook settings in `MessagingSettingsTests`. Uncompiled.
- Step 11 test: `HirehubSettingsTests`. Uncompiled.
