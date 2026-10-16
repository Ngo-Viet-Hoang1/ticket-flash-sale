namespace TicketFlashSale.Shared.Pagination;

public record SliceResult<T>(
    IReadOnlyList<T> Items,
    int PageNumber,
    int PageSize,
    bool HasNextPage)
{
    public bool HasPreviousPage => PageNumber > 1;
}
