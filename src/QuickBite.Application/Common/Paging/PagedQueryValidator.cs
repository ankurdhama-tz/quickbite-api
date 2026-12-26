using FluentValidation;

namespace QuickBite.Application.Common.Paging;

/// <summary>Paging rules shared by every list validator, pulled in with Include(new PagedQueryValidator()).</summary>
public sealed class PagedQueryValidator : AbstractValidator<IPagedQuery>
{
    public PagedQueryValidator()
    {
        RuleFor(q => q.Page)
            .GreaterThanOrEqualTo(1);

        RuleFor(q => q.PageSize)
            .InclusiveBetween(1, PagingLimits.MaxPageSize);
    }
}
