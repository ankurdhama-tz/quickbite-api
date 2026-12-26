namespace QuickBite.Application.Common.Paging;

/// <summary>Every list request has these two; <see cref="PagedQueryValidator"/> checks them once for all.</summary>
public interface IPagedQuery
{
    int Page { get; }
    int PageSize { get; }
}
