namespace Nullref.RecruiterCrm.WebsiteApi.Exceptions;

/// <summary>
/// Thrown when a request is malformed or missing required headers/parameters. Becomes a 400.
/// </summary>
public class BadRequestException : Exception
{
    public BadRequestException(string message) : base(message)
    {
    }
}
