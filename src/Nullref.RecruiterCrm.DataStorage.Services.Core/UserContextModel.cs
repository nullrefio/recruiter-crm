namespace Nullref.RecruiterCrm.DataStorage.Services.Core;

/// <remarks>
/// Deliberately <b>not</b> <c>[ScopedLifetime]</c>. The API registers it by hand, once, and
/// forwards <c>IUserContextService</c> to that same instance (standards.md section 13). An attribute here
/// made <c>InstallServicesAllAssemblies</c> register it a second time, so the middleware wrote the
/// caller onto one object and every service read an empty id off another.
/// </remarks>
public class UserContextModel : BaseUserContextService
{
    public override bool HasUserValue => UserId != Guid.Empty;
}
