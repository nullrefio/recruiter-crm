using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Unsubscribe.Models;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Unsubscribe.Utilities;

public static class Extensions
{
    public const string InfoMessage = "Confirm that you want to stop receiving email from us.";

    public const string ResultMessage = "Thank you. If the link was valid, this address will receive no more email from us.";

    /// <summary>The one page text every token gets.</summary>
    public static UnsubscribeInfoModel ToInfoModel() => new() { Message = InfoMessage };

    /// <summary>The one answer every token gets.</summary>
    public static UnsubscribeResultModel ToResultModel() => new() { Message = ResultMessage };
}
