namespace HospitalPlatform.Api.Infrastructure.Http;

public class PagedResponse<T>
{
    public required List<T> Items { get; set; }
    public required int Page { get; set; }
    public required int PageSize { get; set; }
    public required int TotalCount { get; set; }
    public int TotalPages => (int)((TotalCount + (long)PageSize - 1) / PageSize);
}
