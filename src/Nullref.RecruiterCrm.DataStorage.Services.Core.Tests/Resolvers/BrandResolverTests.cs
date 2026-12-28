namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Resolvers;

public class BrandResolverTests : TestBase
{
    public BrandResolverTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
    }

    [Fact]
    public void Resolve_with_a_nullable_id_finds_the_brand()
    {
        // Regression: Resolve(Guid?) called Resolve(id.Value), which bound back to itself (the Guid overload is
        // an override, so it is not a candidate) and recursed until the stack overflowed. On a real server that
        // killed the whole process on the first template preview. A stack overflow cannot be caught, so if this
        // regresses the test host itself crashes.
        var brand = AddBrand();
        Guid? id = brand.Id;

        var found = brandResolver.Resolve(id);

        Assert.NotNull(found);
        Assert.Equal(brand.Id, found.Id);
    }

    [Fact]
    public void Resolve_with_a_plain_id_finds_the_brand()
    {
        var brand = AddBrand();

        var found = brandResolver.Resolve(brand.Id);

        Assert.NotNull(found);
        Assert.Equal(brand.Id, found.Id);
    }

    [Fact]
    public void Resolve_with_no_id_or_an_unknown_id_finds_nothing()
    {
        AddBrand();

        Assert.Null(brandResolver.Resolve((Guid?)null));
        Assert.Null(brandResolver.Resolve(Guid.NewGuid()));
        Assert.Null(brandResolver.Resolve((Guid?)Guid.NewGuid()));
    }
}
