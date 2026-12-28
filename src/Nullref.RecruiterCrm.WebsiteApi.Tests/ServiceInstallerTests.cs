using Nullref.Common.ModelBases;
using Nullref.RecruiterCrm.DataStorage.Services.Core;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Activity.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Auth.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Consent.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactGate.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactPoint.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Enrollment.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.FollowUpTask.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Handoff.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Inbound.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Message.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.MessageTemplate.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Prospect.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sequence.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.SequenceDispatch.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Setup.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Gateway;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Suppression.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Unsubscribe.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.RecurringJobs;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Resolvers;
using Nullref.RecruiterCrm.Infrastructure;
using Nullref.RecruiterCrm.Integrations.Hirehub.Services;
using Nullref.RecruiterCrm.Integrations.Messaging;
using Nullref.RecruiterCrm.Integrations.Messaging.Webhooks;

namespace Nullref.RecruiterCrm.WebsiteApi.Tests;

/// <summary>
/// Composition-root checks: every service a controller, a job or a webhook asks for can actually be built.
/// </summary>
/// <remarks>
/// Registration here is by attribute (<c>[ScopedLifetime]</c>, discovered by <c>InstallServicesAllAssemblies</c>), which means a missing
/// attribute on a new service is not a compile error. It is a runtime failure on the first request that touches it, in production, when nobody
/// is looking at the logs. Resolving each one at test time turns that into a red build.
/// </remarks>
public class ServiceInstallerTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public ServiceInstallerTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    public static TheoryData<Type> RegisteredServices =>
    [
        typeof(IServiceConfiguration),
        typeof(IBrandResolver),
        typeof(ITokenService),
        typeof(IAuthService),
        typeof(IAccessService),
        typeof(ISetupService),
        typeof(IProspectService),
        typeof(IContactPointService),
        typeof(IConsentService),
        typeof(ISuppressionService),
        typeof(IContactGateService),
        typeof(IActivityService),
        typeof(IFollowUpTaskService),
        typeof(IMessageTemplateService),
        typeof(ISequenceService),
        typeof(IEnrollmentService),
        typeof(IMessageService),
        typeof(IMessagingStatusService),
        typeof(IMessageDeliveryService),
        typeof(ISequenceDispatchService),
        typeof(ISourcingService),
        typeof(ISavedSearchService),
        typeof(INpiDataGateway),
        typeof(IOptOutService),
        typeof(IInboundMessageService),
        typeof(IDeliveryStatusService),
        typeof(IInboundWebhookService),
        typeof(IUnsubscribeService),
        typeof(IHandoffService),
    ];

    [Theory]
    [MemberData(nameof(RegisteredServices))]
    public void EveryServiceResolves(Type serviceType)
    {
        using var scope = _factory.Services.CreateScope();

        var resolved = scope.ServiceProvider.GetService(serviceType);

        Assert.NotNull(resolved);
    }

    /// <summary>
    /// The messaging integration: the kill switches are off in the shipped configuration, and the pieces the webhooks need are present.
    /// <c>Include&lt;MessagingInstaller&gt;()</c> is what brings the assembly in.
    /// </summary>
    [Fact]
    public void TheMessagingIntegrationResolves_AndNothingIsSentByDefault()
    {
        using var scope = _factory.Services.CreateScope();
        var provider = scope.ServiceProvider;

        Assert.NotNull(provider.GetRequiredService<IMessageSender>());
        Assert.NotNull(provider.GetRequiredService<ISnsMessageVerifier>());
        Assert.NotNull(provider.GetRequiredService<ISnsSubscriptionConfirmer>());

        var settings = provider.GetRequiredService<MessagingSettings>();
        Assert.False(settings.SmsEnabled);
        Assert.False(settings.EmailEnabled);
    }

    /// <summary>The HireHub integration is registered and off until a token is saved and <c>Hirehub:Enabled</c> is set.</summary>
    [Fact]
    public void TheHirehubIntegrationResolves_AndIsOffByDefault()
    {
        using var scope = _factory.Services.CreateScope();
        var provider = scope.ServiceProvider;

        Assert.NotNull(provider.GetRequiredService<IHirehubGateway>());
        Assert.NotNull(provider.GetRequiredService<IHirehubHandoffSyncService>());
        Assert.False(provider.GetRequiredService<HirehubSettings>().Enabled);
    }

    /// <summary>The recurring jobs are registered (the worker is on its own switch, which the factory turns off).</summary>
    [Fact]
    public void TheRecurringJobsAreRegistered()
    {
        using var scope = _factory.Services.CreateScope();

        var jobs = scope.ServiceProvider.GetServices<IRecurringJob>().ToList();

        // Exactly these two, once each: a second copy of a job sends every due message twice.
        Assert.Equal(new[] { "HirehubHandoffSync", "SequenceDispatch" }, jobs.Select(j => j.Name).OrderBy(n => n, StringComparer.Ordinal));
    }

    /// <summary>
    /// The caller context has to be one object per request under both of its shapes. Two registrations would hand out two instances, the
    /// middleware would write the user id on one, every service would read the other, and every authenticated request would look anonymous,
    /// silently, and only in production.
    /// </summary>
    [Fact]
    public void TheUserContextIsOneInstancePerScope_UnderBothShapes()
    {
        using var scope = _factory.Services.CreateScope();

        var concrete = scope.ServiceProvider.GetRequiredService<UserContextModel>();
        var byInterface = scope.ServiceProvider.GetRequiredService<IUserContextService>();

        Assert.Same(concrete, byInterface);
    }

    [Fact]
    public void EachScopeGetsItsOwnUserContext()
    {
        using var first = _factory.Services.CreateScope();
        using var second = _factory.Services.CreateScope();

        Assert.NotSame(
            first.ServiceProvider.GetRequiredService<IUserContextService>(),
            second.ServiceProvider.GetRequiredService<IUserContextService>());
    }

    [Fact]
    public void TheSettingsAreSingletons_ReadFromConfiguration()
    {
        var jwt = _factory.Services.GetRequiredService<JwtSettings>();

        Assert.Same(jwt, _factory.Services.GetRequiredService<JwtSettings>());
        Assert.Equal(CustomWebApplicationFactory.TestIssuer, jwt.Issuer);
        Assert.Equal(CustomWebApplicationFactory.TestAudience, jwt.Audience);

        var messaging = _factory.Services.GetRequiredService<MessagingSettings>();
        Assert.Equal(CustomWebApplicationFactory.UnsubscribeSigningKey, messaging.UnsubscribeSigningKey);
        Assert.Equal(CustomWebApplicationFactory.TwilioInboundUrl, messaging.Twilio.InboundUrl);
    }
}
