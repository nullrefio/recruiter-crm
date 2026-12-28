using System.Collections.Concurrent;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Resolvers;

public interface IBrandResolver
{
    DbEntity.Brand? Resolve(Guid id);
    DbEntity.Brand? Resolve(Guid? id);
    IReadOnlyCollection<DbEntity.Brand> All { get; }
}

[ScopedLifetime]
public class BrandResolver : ResolverBase<Guid, DbEntity.Brand?>, IBrandResolver
{
    private readonly ConcurrentDictionary<string, List<DbEntity.Brand>> _all = new();

    public BrandResolver(DataContext dataContext) : base(dataContext) { }

    public DbEntity.Brand? Resolve(Guid? id)
        => id is null ? null : Find(id.Value);

    public override DbEntity.Brand? Resolve(Guid id)
        => Find(id);

    // Both overloads go through here. Calling Resolve(id.Value) from the nullable overload binds back to
    // the nullable overload (an override is not a candidate, and a Guid converts to Guid?), which recursed
    // until the stack overflowed and the whole API process died on the first template preview.
    private DbEntity.Brand? Find(Guid id)
        => All.FirstOrDefault(x => x.Id == id);

    public IReadOnlyCollection<DbEntity.Brand> All =>
        _all.GetOrAdd("_", _ => _dataContext.Brand.AsNoTracking().OrderBy(x => x.SortOrder).ThenBy(x => x.Name).ToList());
}
