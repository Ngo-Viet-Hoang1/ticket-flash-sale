namespace TicketFlashSale.Shared.Pagination;

public record PaginationParams
{
    private const int _maxPageSize = 100;
    private const int _defaultPageSize = 20;

    private int _pageSize = _defaultPageSize;
    private int _pageNumber = 1;

    public int PageNumber
    {
        get => _pageNumber;
        init => _pageNumber = value < 1 ? 1 : value;
    }

    public int PageSize
    {
        get => _pageSize;
        init => _pageSize = value > _maxPageSize ? _maxPageSize : (value < 1 ? _defaultPageSize : value);
    }
}
