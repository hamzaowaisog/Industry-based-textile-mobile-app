using Microsoft.EntityFrameworkCore;

namespace HamzaTex.Api.Helpers;

public class PagedList<T>
{
    public List<T> Items {get;}
    public int Page {get;}
    public int PageSize {get;}
    public int TotalCount {get;}
    public bool HasNextPage => Page * PageSize < TotalCount;
    public bool HasPreviousPage => Page > 1;

    public PagedList(List<T> items, int page, int pageSize, int totalCount)
    {
        Items = items;
        Page = page;
        PageSize = pageSize;
        TotalCount = totalCount;
    }

    /// <summary>
    /// Pages <paramref name="query"/>. Out-of-range input is clamped (page ≥ 1, 1 ≤ pageSize ≤ <paramref name="maxPageSize"/>)
    /// instead of throwing or returning unbounded results. The query must have a deterministic ORDER BY
    /// (end with a unique key such as Id) or rows can repeat/skip between pages.
    /// </summary>
    public static async Task<PagedList<T>> CreateAsync (IQueryable<T> query , int page, int pageSize, int maxPageSize = 100)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, maxPageSize);
        var totalCount = await query.CountAsync();
        var items = await query.Skip((page-1) * pageSize).Take(pageSize).ToListAsync();
        return new PagedList<T>(items, page, pageSize, totalCount);
    }
}