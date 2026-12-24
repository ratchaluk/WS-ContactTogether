using System.ComponentModel.DataAnnotations;

namespace ContactTogetherApi.Dtos;

/// <summary>Body of <c>POST /Services/CancelServices</c>.</summary>
public class CancelServicesRequest
{
    /// <summary><c>TblService.Code</c>s (11 digits). Blank entries and repeats are dropped.</summary>
    [Required]
    public List<string?>? Codes { get; set; }
}

/// <summary>What happened to each code sent. Every code is in exactly one of the three lists.</summary>
public class CancelServicesResponse
{
    /// <summary>Thai text that can be shown to the user.</summary>
    public string Message { get; set; } = string.Empty;

    public List<string> CancelledCodes { get; set; } = [];

    /// <summary>No enabled service has the code.</summary>
    public List<string> NotFoundCodes { get; set; } = [];

    public List<SkippedServiceResponse> SkippedCodes { get; set; } = [];
}

/// <summary>A code that exists but was not cancelled.</summary>
public class SkippedServiceResponse
{
    public string Code { get; set; } = string.Empty;

    /// <summary>Thai text that can be shown to the user.</summary>
    public string Reason { get; set; } = string.Empty;
}
