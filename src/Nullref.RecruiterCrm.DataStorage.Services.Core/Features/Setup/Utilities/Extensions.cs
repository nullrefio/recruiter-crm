using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Setup.Models;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Setup.Utilities;

public static class Extensions
{
    public static SeededAdminModel ToModel(this DbEntity.AppUser item)
        => new()
        {
            UserId = item.Id,
            Email = item.Email,
        };
}
