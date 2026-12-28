using System.Linq.Expressions;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core;

public static class DbExtensions
{
    private const string QueryCountCachePrefix = "query-count";

    /// <summary>
    /// Returns a cache object used to cache paginated counts so the total does not have to be
    /// recalculated on every page. With a ~20,000-row job catalog and a search page that offers
    /// 25/50/100 per page, the <c>COUNT(*)</c> behind "1 - 25 of 1,482" is the most expensive part
    /// of a results request and the part that changes least often.
    /// </summary>
    public static CountCacheHandler GetQueryCountCache<T>(this IQueryable<T> source, IServiceConfiguration serviceConfiguration)
    {
        var cache = new CountCacheHandler
        {
            TryGetCount = key => serviceConfiguration.LocalCache.TryGet(QueryCountCachePrefix + key, out int count) ? count : null,
            SetCount = (key, count) =>
            {
                serviceConfiguration.LocalCache.GetOrAdd(QueryCountCachePrefix + key, count, TimeSpan.FromMinutes(3));
            }
        };
        return cache;
    }

    public static void InvalidateQueryCountCache(this IServiceConfiguration serviceConfiguration)
        => serviceConfiguration.LocalCache.InvalidateWithPrefix(QueryCountCachePrefix);

    /// <summary>
    /// Case-insensitive "contains", OR'd across one or more string columns, for use inside EF
    /// Core queries. Postgres refuses <c>ILIKE</c> against columns using the database's default
    /// nondeterministic ICU collation (<c>0A000: nondeterministic collations are not supported
    /// for LIKE</c>), so each column is re-collated to the deterministic <c>C</c> collation just
    /// for the comparison. Built as a single expression tree via <see cref="Expression"/> rather
    /// than a plain string extension method, because EF Core can translate <c>EF.Functions</c>
    /// calls embedded directly in a query but cannot translate a call out to an ordinary C#
    /// method — see <c>ContainsCi</c> in git history for the version that failed with
    /// "Translation of method ... failed".
    /// </summary>
    public static IQueryable<T> WhereContainsCi<T>(this IQueryable<T> source, string? term, params Expression<Func<T, string?>>[] selectors)
    {
        if (string.IsNullOrEmpty(term))
            return source;

        var parameter = Expression.Parameter(typeof(T), "x");
        var termConstant = Expression.Constant($"%{term}%");

        Expression? body = null;
        foreach (var selector in selectors)
        {
            var member = new ParameterReplacer(selector.Parameters[0], parameter).Visit(selector.Body)!;

            var collated = Expression.Call(
                typeof(RelationalDbFunctionsExtensions),
                nameof(RelationalDbFunctionsExtensions.Collate),
                new[] { typeof(string) },
                Expression.Constant(EF.Functions),
                member,
                Expression.Constant("C"));
            var ilike = Expression.Call(
                typeof(NpgsqlDbFunctionsExtensions),
                nameof(NpgsqlDbFunctionsExtensions.ILike),
                Type.EmptyTypes,
                Expression.Constant(EF.Functions),
                collated,
                termConstant);
            var notNull = Expression.NotEqual(member, Expression.Constant(null, typeof(string)));
            var clause = Expression.AndAlso(notNull, ilike);

            body = body == null ? clause : Expression.OrElse(body, clause);
        }

        var predicate = Expression.Lambda<Func<T, bool>>(body!, parameter);
        return source.Where(predicate);
    }

    /// <summary>
    /// Splits <paramref name="search"/> on whitespace and requires every word to match at least one of the
    /// selectors (case-insensitive contains), so "ibrahim abdull" finds Ibrahim Abdullah while a single word
    /// still matches either column. <c>ApplySearch()</c> in the shared package returns the query unchanged in
    /// the versions this repo uses, so list endpoints that offer a search box call this instead.
    /// </summary>
    public static IQueryable<T> WhereSearchCi<T>(this IQueryable<T> source, string? search, params Expression<Func<T, string?>>[] selectors)
    {
        if (string.IsNullOrWhiteSpace(search))
            return source;

        foreach (var word in search.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            source = source.WhereContainsCi(word, selectors);

        return source;
    }

    private sealed class ParameterReplacer(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : base.VisitParameter(node);
    }
}
