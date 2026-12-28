using NodaTime;
using Nullref.Common.ModelBases.Attributes;
using Nullref.Common.ModelBases.Models;
using Nullref.RecruiterCrm.Infrastructure;
using static Nullref.RecruiterCrm.WebsiteApi.ValidatorTests.Assemblies;

namespace Nullref.RecruiterCrm.WebsiteApi.ValidatorTests;

/// <summary>standards.md §9 and §18, enforced over every <c>IModel</c>.</summary>
public class ModelConventionTests
{
    private static IEnumerable<PropertyInfo> Props(Type t) => t.GetProperties(BindingFlags.Instance | BindingFlags.Public);

    private static bool References(Type type, Func<Type, bool> predicate, HashSet<Type>? seen = null)
    {
        seen ??= [];
        if (!seen.Add(type)) return false;
        if (predicate(type)) return true;
        if (type.IsGenericType && type.GetGenericArguments().Any(a => References(a, predicate, seen))) return true;
        if (type.IsArray && References(type.GetElementType()!, predicate, seen)) return true;
        return false;
    }

    [Fact]
    public void NoModel_ReferencesAnEntity()
        => AssertNone(Models.SelectMany(t => Props(t)
                .Where(p => References(p.PropertyType, x => x.Namespace == EntityNamespace))
                .Select(Name)),
            "IModel properties typed as a database entity (FrameworkValidateUiEfModels)");

    [Fact]
    public void AllQueryModels_AreModels()
        => AssertNone(Services.GetTypes().Where(t => t.IsClass && !t.IsAbstract && typeof(ISearchCriteria).IsAssignableFrom(t) && !typeof(IModel).IsAssignableFrom(t)).Select(t => t.Name),
            "ISearchCriteria types that are not IModel");

    [Fact]
    public void EveryModelString_HasAMaxLength()
        => AssertNone(Models.SelectMany(t => Props(t)
                .Where(p => p.PropertyType == typeof(string) && p.GetCustomAttribute<MaxLengthAttribute>() is null && p.GetCustomAttribute<StringLengthAttribute>() is null)
                .Select(Name)),
            "Model strings without [MaxLength] (TestModelStrings)");

    [Fact]
    public void EnumProperties_CarryEnumDataType()
        => AssertNone(Models.SelectMany(t => Props(t)
                .Where(p => (Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType).IsEnum && p.GetCustomAttribute<EnumDataTypeAttribute>() is null)
                .Select(Name)),
            "Enum properties without [EnumDataType] (TestModelsEnums)");

    [Fact]
    public void EnumTypeNames_AreUnique()
        => AssertNone(Services.GetTypes().Concat(typeof(Nullref.RecruiterCrm.Domain.Types.DatabaseConstantValues).Assembly.GetTypes()).Concat(Api.GetTypes())
                .Where(t => t.IsEnum && t.IsPublic).GroupBy(t => t.Name).Where(g => g.Count() > 1).Select(g => g.Key),
            "Enum names used twice (NoDuplicateEnumNames)");

    /// <summary>
    /// A model's enum comes from Domain.Types (the Constants enums), never from the service layer, so the OpenAPI document names each enum once
    /// and the website has one definition of it. (Internal result codes such as <c>DeliveryOutcome</c> are not models and may live in the service layer.)
    /// </summary>
    [Fact]
    public void ModelEnums_LiveInDomainTypes()
        => AssertNone(Models.SelectMany(t => Props(t)
                .Where(p => References(p.PropertyType, x => x.IsEnum && x.Assembly != typeof(Nullref.RecruiterCrm.Domain.Types.DatabaseConstantValues).Assembly))
                .Select(Name)),
            "Model properties typed with an enum declared outside Domain.Types");

    [Fact]
    public void NoModel_ExposesADateTime()
        => AssertNone(Models.SelectMany(t => Props(t)
                .Where(p => References(p.PropertyType, x => x == typeof(DateTime) || x == typeof(DateTimeOffset)))
                .Select(Name)),
            "Model properties typed DateTime (use NodaTime LocalDate/LocalDateTime)");

    [Fact]
    public void NodaTimeProperties_CarryARange()
        => AssertNone(Models.SelectMany(t => Props(t)
                .Where(p => (Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType) is var u
                    && ((u == typeof(LocalDate) && p.GetCustomAttribute<LocalDateRangeAttribute>() is null)
                     || (u == typeof(LocalDateTime) && p.GetCustomAttribute<LocalDateTimeRangeAttribute>() is null)))
                .Select(Name)),
            "LocalDate/LocalDateTime properties without [LocalDateRange]/[LocalDateTimeRange] (TestLocalDateRangeAttribute)");

    [Fact]
    public void NonNullableValueTypes_AreRequired()
        => AssertNone(Models.Where(t => !typeof(ISearchCriteria).IsAssignableFrom(t)).SelectMany(t => Props(t)
                .Where(p => p.PropertyType.IsValueType && Nullable.GetUnderlyingType(p.PropertyType) is null && p.CanWrite
                    && p.GetCustomAttribute<RequiredAttribute>() is null)
                .Select(Name)),
            "Non-nullable value-type model properties without [Required]");

    [Fact]
    public void AutoTrim_IsOnlyUsedOnValidatableTypes()
        => AssertNone(Models.SelectMany(t => Props(t)
                .Where(p => p.GetCustomAttribute<AutoTrimAttribute>() is not null && !typeof(IValidatableObject).IsAssignableFrom(t))
                .Select(Name)),
            "[AutoTrim] on a type that is not IValidatableObject");

    [Fact]
    public void ReadOnlyModels_AreNeverAcceptedAsInput()
        => AssertNone(Actions.SelectMany(m => m.GetParameters()
                .Where(p => p.ParameterType.GetCustomAttribute<ReadOnlyAttribute>()?.IsReadOnly == true)
                .Select(p => $"{Name(m)}({p.ParameterType.Name})")),
            "[ReadOnly] output models accepted as input (FrameworkReadonlyClassesNotUsedForInput)");

    [Fact]
    public void ReadOnlyModels_HaveNoPublicSetters()
        => AssertNone(Models.Where(t => t.GetCustomAttribute<ReadOnlyAttribute>()?.IsReadOnly == true)
                .SelectMany(t => Props(t).Where(p => p.SetMethod?.IsPublic == true).Select(Name)),
            "[ReadOnly] models with public setters (FrameworkReadOnlyAttributeValidation)");
}
