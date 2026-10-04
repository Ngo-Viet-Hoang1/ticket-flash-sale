using Microsoft.EntityFrameworkCore;

namespace TicketFlashSale.Shared.Pagination;

public static class PaginationExtensions
{
    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(
        this IQueryable<T> query,
        PaginationParams pagination,
        CancellationToken cancellationToken = default)
    {
        var totalCount = await query.CountAsync(cancellationToken);

        if (totalCount == 0)
        {
            return new PagedResult<T>([], pagination.PageNumber, pagination.PageSize, 0);
        }

        var items = await query
            .Skip((pagination.PageNumber - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<T>(items, pagination.PageNumber, pagination.PageSize, totalCount);
    }

    public static PagedResult<T> ToPagedResult<T>(
        this IEnumerable<T> source,
        PaginationParams pagination)
    {
        var list = source as IReadOnlyList<T> ?? source.ToList();
        var totalCount = list.Count;

        if (totalCount == 0)
        {
            return new PagedResult<T>([], pagination.PageNumber, pagination.PageSize, 0);
        }

        var items = list
            .Skip((pagination.PageNumber - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .ToList();

        return new PagedResult<T>(items, pagination.PageNumber, pagination.PageSize, totalCount);
    }
}
