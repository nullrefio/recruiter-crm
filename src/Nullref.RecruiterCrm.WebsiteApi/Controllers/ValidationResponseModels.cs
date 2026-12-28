using Nullref.Common.ModelBases.Exceptions;

namespace Nullref.RecruiterCrm.WebsiteApi.Controllers;

/// <summary>Closely aligns with <see cref="Microsoft.AspNetCore.Mvc.ProblemDetails"/>.</summary>
public class ValidationResponseModel
{
    [Required]
    public string? Title { get; set; }
    [Required]
    public int Status { get; set; }
    [Required]
    public string? Type { get; set; }
    [Required]
    public string? TraceId { get; set; }
}

/// <summary>Closely aligns with <see cref="Microsoft.AspNetCore.Mvc.ValidationProblemDetails"/>.</summary>
public class UnprocessableEntityResponseModel : ValidationResponseModel
{
    [Required]
    public IDictionary<string, IEnumerable<FieldErrorModel>> Errors { get; set; }
}

public class ErrorMessageResponseModel : ValidationResponseModel
{
    [Required]
    public string ErrorMessage { get; set; }
}
