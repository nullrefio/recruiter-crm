using Microsoft.EntityFrameworkCore;
using Nullref.EFCore.Extensions;
using Nullref.EFCore.Extensions.Attributes;
using static Nullref.RecruiterCrm.WebsiteApi.ValidatorTests.Assemblies;

namespace Nullref.RecruiterCrm.WebsiteApi.ValidatorTests;

/// <summary>standards.md §3–§5, enforced.</summary>
public class DataConventionTests
{
    private static IEnumerable<Type> Entities => Data.GetTypes()
        .Where(t => t.IsClass && !t.IsAbstract && t.Namespace == EntityNamespace && typeof(IEntity).IsAssignableFrom(t));

    /// <summary>The MaxLength/Required guards in ContextBase only fire when a model is built.</summary>
    [Fact]
    public void TheContextBuilds()
    {
        var options = new DbContextOptionsBuilder<DataContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        using var context = new DataContext(new ContextStartup(null), options);
        Assert.NotEmpty(context.Model.GetEntityTypes());
    }

    [Fact]
    public void EntityKeys_AreGuids_WithAnInternalSetter()
        => AssertNone(Entities.Select(t => t.GetProperty("Id")).Where(p => p is not null)
                .Where(p => p!.PropertyType != typeof(Guid) || p.SetMethod?.IsPublic == true || p.GetCustomAttribute<KeyAttribute>() is not null)
                .Select(p => Name(p!)),
            "Entity keys that are not Guid, have a public setter or use [Key]");

    [Fact]
    public void EveryEntityString_HasALength()
        => AssertNone(Entities.SelectMany(t => t.GetProperties().Where(p => p.PropertyType == typeof(string) && p.GetCustomAttribute<NotMappedAttribute>() is null
                    && p.GetCustomAttribute<MaxLengthAttribute>() is null && p.GetCustomAttribute<MaxLengthUnboundedAttribute>() is null)
                .Select(Name)),
            "Entity strings without [MaxLength]/[MaxLengthUnbounded]");

    [Fact]
    public void EveryEntityWithStrings_HasItsOwnMaxLengthValues()
        => AssertNone(Entities.Where(t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).Any(p => p.PropertyType == typeof(string) && p.GetCustomAttribute<MaxLengthAttribute>() is not null)
                    && t.GetNestedType("MaxLengthValues") is null)
                .Select(t => t.Name),
            "Entities with bounded strings but no nested MaxLengthValues");

    private static readonly Assembly DomainTypes = typeof(Nullref.RecruiterCrm.Domain.Types.DatabaseConstantValues).Assembly;

    [Fact]
    public void DomainEnums_HaveTheConstantsSuffix()
        => AssertNone(DomainTypes.GetTypes().Where(t => t.IsEnum && t.IsPublic && !t.Name.EndsWith("Constants", StringComparison.Ordinal)).Select(t => t.FullName!),
            "Enums in Domain.Types without the Constants suffix");

    /// <summary>The data layer holds entities, not enums: persisted enums live in Domain.Types so the API, the services and the website share one definition.</summary>
    [Fact]
    public void TheDataLayer_DeclaresNoEnums()
        => AssertNone(Data.GetTypes().Where(t => t.IsEnum).Select(t => t.FullName!),
            "Enums declared in DataStorage (they belong in Domain.Types)");

    [Fact]
    public void DbSets_AreVirtual_WithAProtectedSetter()
        => AssertNone(typeof(DataContext).GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(p => p.PropertyType.IsGenericType && p.PropertyType.GetGenericTypeDefinition() == typeof(DbSet<>))
                .Where(p => p.GetMethod?.IsVirtual != true || p.SetMethod?.IsFamily != true || p.Name != p.PropertyType.GetGenericArguments()[0].Name)
                .Select(p => p.Name),
            "DbSets that are not `public virtual DbSet<X> X { get; protected set; }`");
}
