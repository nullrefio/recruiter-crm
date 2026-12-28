namespace Nullref.RecruiterCrm.MockData;

/// <summary>
/// The one random source the seeder uses: mulberry32, seeded, so a reseeded database has the same content (standards.md section 23).
/// <c>Random.Shared</c> and <c>DateTime.Now</c> are never used for a seeded value.
/// </summary>
public sealed class SeededRandom
{
    private uint _state;

    public SeededRandom(int seed)
    {
        _state = unchecked((uint)seed);
    }

    /// <summary>Combines two ints into one well-spread seed, so each prospect gets its own stream (<c>Mix(seed, index)</c>).</summary>
    public static int Mix(int a, int b)
    {
        unchecked
        {
            var h = ((uint)a * 2654435761u) ^ ((uint)b * 2246822519u);
            h ^= h >> 15;
            h *= 2246822519u;
            h ^= h >> 13;
            h *= 3266489917u;
            h ^= h >> 16;
            return (int)h;
        }
    }

    /// <summary>A double in [0, 1).</summary>
    public double NextDouble()
    {
        unchecked
        {
            _state += 0x6D2B79F5u;
            var t = _state;
            t = (t ^ (t >> 15)) * (t | 1u);
            t ^= t + (t ^ (t >> 7)) * (t | 61u);
            return (t ^ (t >> 14)) / 4294967296.0;
        }
    }

    /// <summary>An int in [0, <paramref name="maxExclusive"/>).</summary>
    public int Next(int maxExclusive)
        => maxExclusive <= 0 ? 0 : (int)(NextDouble() * maxExclusive);

    /// <summary>An int in [<paramref name="min"/>, <paramref name="max"/>], both inclusive.</summary>
    public int Between(int min, int max)
        => min + Next(max - min + 1);

    /// <summary>A double in [<paramref name="min"/>, <paramref name="max"/>).</summary>
    public double Between(double min, double max)
        => min + NextDouble() * (max - min);

    public bool Chance(double probability)
        => NextDouble() < probability;

    public T Pick<T>(IReadOnlyList<T> items)
        => items[Next(items.Count)];

    /// <summary>Picks one option with probability proportional to its weight.</summary>
    public T Weighted<T>(params (T Item, double Weight)[] options)
    {
        var total = 0d;
        foreach (var option in options)
            total += option.Weight;

        var roll = NextDouble() * total;
        foreach (var option in options)
        {
            roll -= option.Weight;
            if (roll < 0)
                return option.Item;
        }

        return options[^1].Item;
    }

    /// <summary>A Fisher-Yates shuffle, in place.</summary>
    public void Shuffle<T>(IList<T> list)
    {
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}
