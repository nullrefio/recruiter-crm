namespace Nullref.RecruiterCrm.WebsiteApi.Attributes;

/// <summary>
/// Marks an endpoint whose error responses carry <b>no body</b>: <c>ExceptionHandlerMiddleware</c> sets the status code (403 for a bad
/// signature, 429 comes from the rate limiter) and writes nothing. Used on the anonymous provider webhooks, where a response that
/// says anything is a response a prober can learn from ("never any detail in a response").
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class NoErrorBodyAttribute : Attribute
{
}
