using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace Nullref.RecruiterCrm.MockData;

/// <summary>
/// Deterministic ids. Every seeded row's <c>Guid</c> is derived from its kind and natural key, so a reseeded database has the
/// same ids (a link to a prospect survives a reseed), and re-running the seeder against a seeded database finds the same rows.
/// </summary>
internal static class MockIds
{
    private static readonly Dictionary<Type, MethodInfo> IdSetters = new();

    public static Guid For(string kind, string key)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"recruitercrm-mock|{kind}|{key}"));
        return new Guid(bytes.AsSpan(0, 16));
    }

    /// <summary>Lower-case hex of the given length, derived from the same inputs. For provider ids and references.</summary>
    public static string Hex(string kind, string key, int length)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"recruitercrm-mock-hex|{kind}|{key}"));
        return Convert.ToHexString(bytes).ToLowerInvariant()[..length];
    }

    /// <summary>
    /// Sets <c>Id</c> on an entity. The setter is <c>internal</c> to DataStorage (entities generate their own ids), so it is reached by
    /// reflection; the entity's initial <c>Guid.NewGuid()</c> is replaced before the entity is ever tracked.
    /// </summary>
    public static T WithId<T>(this T entity, string kind, string key)
        where T : class
    {
        MethodInfo? setter;
        lock (IdSetters)
        {
            if (!IdSetters.TryGetValue(typeof(T), out setter))
            {
                setter = typeof(T).GetProperty("Id", BindingFlags.Instance | BindingFlags.Public)?.GetSetMethod(nonPublic: true)
                         ?? throw new InvalidOperationException($"{typeof(T).Name} has no settable Id.");
                IdSetters[typeof(T)] = setter;
            }
        }

        setter.Invoke(entity, [For(kind, key)]);
        return entity;
    }
}
