using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Message.Utilities;
using Nullref.RecruiterCrm.MockData;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests.Features.MockData.Services;

/// <summary>The small pure pieces the seeder is built from: the random source, the NPI check digit, the phone allocator, the ids.</summary>
public class MockDataHelpersTests
{
    // ------------------------------------------------------------------------------------------ SeededRandom

    [Fact]
    public void SeededRandom_SameSeed_GivesTheSameSequence()
    {
        var a = new SeededRandom(42);
        var b = new SeededRandom(42);

        Assert.Equal(Enumerable.Range(0, 50).Select(_ => a.NextDouble()), Enumerable.Range(0, 50).Select(_ => b.NextDouble()));
    }

    [Fact]
    public void SeededRandom_DifferentSeeds_GiveDifferentSequences()
    {
        var a = new SeededRandom(1);
        var b = new SeededRandom(2);

        Assert.NotEqual(Enumerable.Range(0, 10).Select(_ => a.NextDouble()), Enumerable.Range(0, 10).Select(_ => b.NextDouble()));
    }

    [Fact]
    public void SeededRandom_StaysInRange()
    {
        var random = new SeededRandom(7);

        for (var i = 0; i < 2000; i++)
        {
            var d = random.NextDouble();
            Assert.InRange(d, 0d, 0.9999999999);
            Assert.InRange(random.Next(10), 0, 9);
            Assert.InRange(random.Between(3, 5), 3, 5);
            Assert.InRange(random.Between(1.5, 2.5), 1.5, 2.5);
        }
    }

    [Fact]
    public void SeededRandom_Weighted_FollowsTheWeights()
    {
        var random = new SeededRandom(99);
        var heavy = 0;

        for (var i = 0; i < 4000; i++)
        {
            if (random.Weighted(("heavy", 9.0), ("light", 1.0)) == "heavy")
                heavy++;
        }

        Assert.InRange(heavy, 3400, 3800);
    }

    [Fact]
    public void SeededRandom_Shuffle_KeepsEveryItem()
    {
        var random = new SeededRandom(5);
        var list = Enumerable.Range(1, 30).ToList();

        random.Shuffle(list);

        Assert.Equal(Enumerable.Range(1, 30), list.OrderBy(x => x));
        Assert.NotEqual(Enumerable.Range(1, 30), list);
    }

    [Fact]
    public void SeededRandom_Mix_SpreadsNeighbouringIndexes()
    {
        var seeds = Enumerable.Range(0, 1000).Select(i => SeededRandom.Mix(MockDataSeeder.RandomSeed, i)).ToList();

        Assert.Equal(seeds.Count, seeds.Distinct().Count());
        Assert.Equal(SeededRandom.Mix(1, 2), SeededRandom.Mix(1, 2));
        Assert.NotEqual(SeededRandom.Mix(1, 2), SeededRandom.Mix(2, 1));
    }

    // ------------------------------------------------------------------------------------------ SyntheticNpi

    [Theory]
    [InlineData("1234567893")] // the worked example in the NPI specification
    public void SyntheticNpi_IsValid_AcceptsTheDocumentedExample(string npi)
    {
        Assert.True(SyntheticNpi.IsValid(npi));
    }

    [Theory]
    [InlineData("1234567890")]
    [InlineData("123456789")]
    [InlineData("12345678933")]
    [InlineData("12345X7893")]
    [InlineData("")]
    [InlineData(null)]
    public void SyntheticNpi_IsValid_RejectsAWrongCheckDigitOrShape(string? npi)
    {
        Assert.False(SyntheticNpi.IsValid(npi));
    }

    [Fact]
    public void SyntheticNpi_Create_MakesValidDistinctTenDigitNumbers()
    {
        var npis = Enumerable.Range(0, 5000).Select(i => SyntheticNpi.Create(20_000_000L + i * 7L)).ToList();

        Assert.All(npis, x => Assert.True(SyntheticNpi.IsValid(x), x));
        Assert.All(npis, x => Assert.Equal(10, x.Length));
        Assert.All(npis, x => Assert.StartsWith("1", x));
        Assert.Equal(npis.Count, npis.Distinct().Count());
    }

    [Fact]
    public void SyntheticNpi_CheckDigit_ChangesWhenADigitChanges()
    {
        // The Luhn check catches every single-digit mistake.
        for (var position = 0; position < 9; position++)
        {
            var original = "123456789".ToCharArray();
            var changed = "123456789".ToCharArray();
            changed[position] = changed[position] == '0' ? '1' : '0';

            Assert.NotEqual(SyntheticNpi.CheckDigit(new string(original)), SyntheticNpi.CheckDigit(new string(changed)));
        }
    }

    // ------------------------------------------------------------------------------------------ allocators

    [Fact]
    public void PhoneAllocator_HandsOutUniqueNumbersInTheReservedRange()
    {
        var allocator = new MockDataSeeder.PhoneAllocator();
        var numbers = Enumerable.Range(0, 400).Select(_ => allocator.Allocate([404, 678, 770])).ToList();

        Assert.Equal(numbers.Count, numbers.Distinct().Count());
        Assert.All(numbers, x => Assert.Matches(@"^\+1[2-9]\d\d55501\d\d$", x));
        Assert.All(numbers, x => Assert.True(PhoneNumberNormalizer.TryNormalize(x, out var e164) && e164 == x));
        Assert.Contains(numbers, x => x.StartsWith("+1404", StringComparison.Ordinal));
    }

    [Fact]
    public void PhoneAllocator_NeverReusesAReservedNumber()
    {
        var allocator = new MockDataSeeder.PhoneAllocator();
        allocator.Reserve(MockDataSeeder.ProspectBuilder.InboundSmsTo);
        var numbers = Enumerable.Range(0, 100).Select(_ => allocator.Allocate([404])).ToList();

        Assert.DoesNotContain(MockDataSeeder.ProspectBuilder.InboundSmsTo, numbers);
        Assert.True(allocator.IsUsed(MockDataSeeder.ProspectBuilder.InboundSmsTo));
    }

    [Fact]
    public void PhoneAllocator_WhenAnAreaCodeRunsOut_FallsThroughToAnother()
    {
        var allocator = new MockDataSeeder.PhoneAllocator();
        var numbers = Enumerable.Range(0, 150).Select(_ => allocator.Allocate([404])).ToList();

        Assert.Equal(150, numbers.Distinct().Count());
        Assert.Equal(100, numbers.Count(x => x.StartsWith("+1404", StringComparison.Ordinal)));
    }

    [Fact]
    public void EmailAllocator_MakesUniqueLowerCaseAddresses()
    {
        var allocator = new MockDataSeeder.EmailAllocator();
        var a = allocator.Personal("Mary-Ann", "O'Brien");
        var b = allocator.Personal("Mary-Ann", "O'Brien");

        Assert.Equal("maryann.obrien@example.com", a);
        Assert.Equal("maryann.obrien2@example.com", b);
        Assert.Equal("frontdesk.obrien@example.com", allocator.Practice("O'Brien"));
        Assert.NotEqual(allocator.Practice("O'Brien"), allocator.Practice("O'Brien"));
    }

    // ------------------------------------------------------------------------------------------ ids

    [Fact]
    public void MockIds_For_IsStableAndDependsOnKindAndKey()
    {
        Assert.Equal(MockIds.For("prospect", "1234567893"), MockIds.For("prospect", "1234567893"));
        Assert.NotEqual(MockIds.For("prospect", "1234567893"), MockIds.For("user", "1234567893"));
        Assert.NotEqual(MockIds.For("prospect", "1"), MockIds.For("prospect", "2"));
        Assert.NotEqual(Guid.Empty, MockIds.For("a", "b"));
    }

    [Fact]
    public void MockIds_WithId_SetsTheInternalId()
    {
        var brand = new DbEntity.Brand { Code = "X", Name = "X" }.WithId("brand", "X");

        Assert.Equal(MockIds.For("brand", "X"), brand.Id);
    }

    [Fact]
    public void MockIds_Hex_HasTheRequestedLengthAndIsLowerCaseHex()
    {
        var hex = MockIds.Hex("kind", "key", 32);

        Assert.Equal(32, hex.Length);
        Assert.Matches("^[0-9a-f]{32}$", hex);
        Assert.Equal(hex, MockIds.Hex("kind", "key", 32));
    }

    // ------------------------------------------------------------------------------------------ the demo constants

    [Fact]
    public void DemoOptions_AreUsableAsTheyStand()
    {
        Assert.Null(PasswordPolicy.Validate(MockDataOptions.DemoPassword));
        Assert.True(MockDataOptions.DemoUnsubscribeSigningKey.Length >= UnsubscribeToken.MinKeyLength);
        Assert.True(Uri.TryCreate(MockDataOptions.DemoPublicBaseUrl, UriKind.Absolute, out _));
        Assert.Equal(1000, MockDataSeeder.DefaultProspectCount + MockDataSeeder.ShowcaseCount);
    }

    [Fact]
    public void Build_WithAShortSigningKey_Refuses()
    {
        var options = MockDataFixture.Options(small: true);
        options.UnsubscribeSigningKey = "too-short";

        Assert.Throws<ArgumentException>(() => MockDataSeeder.Build(options));
    }

    [Fact]
    public void MockMessageText_MatchesTheRealComposerForTheSameInput()
    {
        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase) { ["first_name"] = "Pat", ["state"] = "GA" };
        const string url = "https://crm.example.com/unsubscribe/abc.def";
        const string address = "100 Main Street, Atlanta, GA 30301";

        Assert.Equal(
            MessageComposer.ComposeSms("Hi {{first_name}} in {{state}}.", values),
            MockMessageText.ComposeSms("Hi {{first_name}} in {{state}}.", values));
        Assert.Equal(
            MessageComposer.ComposeEmail("Hello {{first_name}}", "Body for {{first_name}}", values, url, address),
            MockMessageText.ComposeEmail("Hello {{first_name}}", "Body for {{first_name}}", values, url, address));
    }
}
