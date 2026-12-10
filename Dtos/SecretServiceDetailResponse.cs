namespace ContactTogetherApi.Dtos;

/// <summary>Answer of <c>GET /Admin/Secret/Service</c>: one service with everything saved for it.</summary>
public class SecretServiceDetailResponse
{
    public SecretServiceResponse Service { get; set; } = null!;

    /// <summary>
    /// Every <c>TblContact</c> row that <c>service.contactId</c> or an activity's <c>contactId</c> points at, latest
    /// call first. An id that matches no row is simply missing here (its activity shows <c>contactDetail: null</c>).
    /// </summary>
    public IReadOnlyList<SecretContactResponse> Contacts { get; set; } = [];

    /// <summary>Every <c>TblActivity</c> row of the service, disabled ones included, by <c>Line</c>.</summary>
    public IReadOnlyList<SecretActivityResponse> Activities { get; set; } = [];
}
