using Microsoft.EntityFrameworkCore;

namespace TicketFlashSale.Shared.Pagination;

public static class PaginationExtensions
{
    private const int _defaultPageSize = 20;
    private const int _maxPageSize = 100;

    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(
        this IQueryable<T> query,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        (int page, int size) = Normalize(pageNumber, pageSize);

        var totalCount = await query.CountAsync(cancellationToken);

        if (totalCount == 0)
        {
            return new PagedResult<T>([], page, size, 0);
        }

        var items = await query
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(cancellationToken);

        return new PagedResult<T>(items, page, size, totalCount);
    }

    public static PagedResult<T> ToPagedResult<T>(
        this IEnumerable<T> source,
        int pageNumber,
        int pageSize)
    {
        (int page, int size) = Normalize(pageNumber, pageSize);

        var list = source as IReadOnlyList<T> ?? source.ToList();
        var totalCount = list.Count;

        if (totalCount == 0)
        {
            return new PagedResult<T>([], page, size, 0);
        }

        var items = list
            .Skip((page - 1) * size)
            .Take(size)
            .ToList();

        return new PagedResult<T>(items, page, size, totalCount);
    }

    public static async Task<SliceResult<T>> ToSliceResultAsync<T>(
        this IQueryable<T> query,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        (int page, int size) = Normalize(pageNumber, pageSize);

        List<T> items = await query
            .Skip((page - 1) * size)
            .Take(size + 1)
            .ToListAsync(cancellationToken);

        return BuildSlice(items, page, size);
    }

    public static SliceResult<T> ToSliceResult<T>(
        this IEnumerable<T> source,
        int pageNumber,
        int pageSize)
    {
        (int page, int size) = Normalize(pageNumber, pageSize);

        List<T> items = source
            .Skip((page - 1) * size)
            .Take(size + 1)
            .ToList();

        return BuildSlice(items, page, size);
    }

    private static (int PageNumber, int PageSize) Normalize(int pageNumber, int pageSize) =>
        (Math.Max(1, pageNumber), pageSize < 1 ? _defaultPageSize : Math.Min(pageSize, _maxPageSize));

    private static SliceResult<T> BuildSlice<T>(List<T> items, int pageNumber, int pageSize)
    {
        bool hasNextPage = items.Count > pageSize;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        return new SliceResult<T>(items, pageNumber, pageSize, hasNextPage);
    }
}
