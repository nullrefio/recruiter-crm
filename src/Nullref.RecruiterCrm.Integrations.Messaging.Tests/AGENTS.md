# AGENTS.md

## What this is

xunit tests for `Nullref.RecruiterCrm.Integrations.Messaging`: the sender seam, the Twilio sender, the SES transport and its
SigV4 signer. No database and no network: HTTP goes to a stub `HttpMessageHandler` (`HttpTestDoubles.cs`).

## Layout

```
GlobalUsings.cs            xunit, DI, null logger; ExcludeFromCodeCoverage for the assembly
HttpTestDoubles.cs         StubHttpHandler (records requests and bodies, answers as told), StubHttpClientFactory, FakeSender
AwsSigV4Tests.cs           the signer: one recalled AWS vector + structural tests
TwilioSmsSenderTests.cs    request shape, Basic auth, rejection, network failure, nothing leaked
SesEmailTransportTests.cs  signed request, JSON body, error mapping, not-configured sends nothing
EmailMessageSenderTests.cs the checks every email passes (unsubscribe link, no line breaks)
SenderSelectionTests.cs    kill switch off is always the log-only sender
MessagingInstallerTests.cs the DI registration (including the SNS pieces)
Webhooks/                  TwilioSignatureVerifierTests, TwilioWebhookParserTests, SnsUrlsTests, SnsMessageVerifierTests, SnsCertificateProviderTests, SnsSubscriptionConfirmerTests, SesNotificationParserTests, MimeTextTests; SnsTestKit (self-signed RSA certificate, signs and tampers with SNS messages, fake certificate provider)
```

## Known gaps / verification status

- **Nothing here has been compiled, restored or run** (no .NET SDK was available).
- **`AwsSigV4Tests.Sign_MatchesTheAwsGetVanillaVector` uses a signature recalled from memory.** If it is the only failure, check
  the value against AWS's signature test suite before changing the signer. The other signer tests do not depend on it.
- Nothing here talks to Twilio or AWS. The stub handler proves what is sent, not that the providers accept it.
- The step 10 SNS tests sign with a certificate the test creates, so they prove the verifier agrees with itself and with the documented string-to-sign order, not that AWS's real messages verify.
