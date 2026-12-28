using System.Collections.Concurrent;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Resolvers;

/// <summary>
/// Base construction for a resolver of any type. A resolver is a short-term cache that transforms
/// a key into some object or value only once for the lifetime of the resolver.
/// </summary>
/// <remarks>
/// Used for the small lookup tables (today only <c>brand</c>), so a request that touches many prospects
/// reads the lookup once instead of once per row. This is a thread-safe object.
/// </remarks>
public abstract class ResolverBase<TKey, TResult>
    where TKey : notnull
{
    protected readonly ConcurrentDictionary<TKey, TResult> _cache = new();
    protected readonly DataContext _dataContext;

    protected ResolverBase(DataContext context)
    {
        _dataContext = context.ThrowIfArgumentNull();
    }

    public abstract TResult Resolve(TKey key);
}
