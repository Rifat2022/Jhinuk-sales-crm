using Microsoft.EntityFrameworkCore;

namespace Jhinuk.Application.Common.Models;

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => PageSize == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
    public bool HasNext => Page < TotalPages;
}

public abstract record PageQuery
{
    public const int MaxPageSize = 100;
    private readonly int _page = 1;
    private readonly int _pageSize = 20;

    public int Page { get => _page; init => _page = Math.Max(1, value); }
    public int PageSize { get => _pageSize; init => _pageSize = Math.Clamp(value, 1, MaxPageSize); }
    public string? Search { get; init; }
    public string? SortBy { get; init; }
    public bool Descending { get; init; }
}

public static class PagingExtensions
{
    public static async Task<PagedResult<T>> ToPagedAsync<T>(this IQueryable<T> query, int page, int pageSize, CancellationToken ct)
    {
        var total = await query.CountAsync(ct);
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new PagedResult<T>(items, page, pageSize, total);
    }

    public static Task<PagedResult<T>> ToPagedAsync<T>(this IQueryable<T> query, PageQuery request, CancellationToken ct) =>
        query.ToPagedAsync(request.Page, request.PageSize, ct);

    /// <summary>Case-insensitive "contains" that translates to PostgreSQL ILIKE.</summary>
    public static string LikePattern(this string term) =>
        $"%{term.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")}%";
}
