using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactGate.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Message.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.SequenceDispatch.Services;
using Nullref.RecruiterCrm.Integrations.Messaging;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.Message.Services;

/// <summary>
/// Requirement: "No code path can send a message without passing CanContact, proven by tests." A sender can only be reached
/// through a constructor, so this test reads every constructor in Services.Core and fails when anything but the delivery
/// service takes one. If a new class legitimately needs to send, route it through <c>IMessageDeliveryService</c>; do not add it here.
/// </summary>
public class NoCodePathSendsWithoutTheGateTests
{
    private static readonly Type[] SenderTypes = [typeof(IMessageSender), typeof(IMessageSenderSelector)];

    [Fact]
    public void OnlyTheDeliveryServiceTakesASender()
    {
        // Arrange
        var assembly = typeof(MessageDeliveryService).Assembly;

        // Act
        var takers = assembly.GetTypes()
            .Where(t => t.GetConstructors(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Any(c => c.GetParameters().Any(p => SenderTypes.Any(s => s.IsAssignableFrom(p.ParameterType)))))
            .Select(t => t.Name)
            .ToList();

        // Assert
        Assert.Equal(new[] { nameof(MessageDeliveryService) }, takers);
    }

    [Fact]
    public void NoServicesCoreTypeExposesASenderAsAFieldOrProperty()
    {
        var assembly = typeof(MessageDeliveryService).Assembly;
        const System.Reflection.BindingFlags all = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic
            | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.DeclaredOnly;

        var holders = assembly.GetTypes()
            .Where(t => t.GetFields(all).Any(f => SenderTypes.Contains(f.FieldType)) || t.GetProperties(all).Any(p => SenderTypes.Contains(p.PropertyType)))
            .Select(t => OwningClass(t).Name)
            .Distinct()
            .ToList();

        Assert.Equal(new[] { nameof(MessageDeliveryService) }, holders);
    }

    /// <summary>
    /// The compiler keeps the locals of an async method in a hidden nested type, so a sender held during a send shows up there.
    /// It counts as the class that wrote the method; any other class doing the same is still reported under its own name.
    /// </summary>
    private static Type OwningClass(Type type)
    {
        while (type.DeclaringType is not null && type.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute), false))
            type = type.DeclaringType;

        return type;
    }

    [Fact]
    public void TheDeliveryServiceNeedsTheContactGate()
    {
        var constructor = Assert.Single(typeof(MessageDeliveryService).GetConstructors());

        Assert.Contains(constructor.GetParameters(), p => p.ParameterType == typeof(IContactGateService));
    }

    [Fact]
    public void TheDispatcherReachesSendersOnlyThroughTheDeliveryService()
    {
        var constructor = Assert.Single(typeof(SequenceDispatchService).GetConstructors());

        Assert.Contains(constructor.GetParameters(), p => p.ParameterType == typeof(IMessageDeliveryService));
        Assert.DoesNotContain(constructor.GetParameters(), p => SenderTypes.Contains(p.ParameterType));
    }
}
