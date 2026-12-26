using QuickBite.Application.Common.Paging;

namespace QuickBite.UnitTests.Application;

public class PagedResultTests
{
    [Theory]
    [InlineData(0, 20, 0)]      // empty list: zero pages, not one
    [InlineData(1, 20, 1)]
    [InlineData(20, 20, 1)]     // exactly one full page
    [InlineData(21, 20, 2)]     // one item spills onto page 2
    [InlineData(41, 20, 3)]
    [InlineData(100, 10, 10)]
    public void TotalPages_rounds_up(int totalCount, int pageSize, int expectedPages)
    {
        var result = new PagedResult<int>([], page: 1, pageSize, totalCount);

        Assert.Equal(expectedPages, result.TotalPages);
    }

    [Theory]
    [InlineData(1, 45, false, true)]    // first page of 3
    [InlineData(2, 45, true, true)]     // middle
    [InlineData(3, 45, true, false)]    // last
    [InlineData(1, 0, false, false)]    // empty
    public void Previous_and_next_flags(int page, int totalCount, bool hasPrevious, bool hasNext)
    {
        var result = new PagedResult<int>([], page, pageSize: 20, totalCount);

        Assert.Equal(hasPrevious, result.HasPreviousPage);
        Assert.Equal(hasNext, result.HasNextPage);
    }

    [Fact]
    public void Map_converts_items_and_keeps_the_counts()
    {
        var numbers = new PagedResult<int>([1, 2, 3], page: 2, pageSize: 3, totalCount: 8);

        var texts = numbers.Map(n => $"#{n}");

        Assert.Equal(["#1", "#2", "#3"], texts.Items);
        Assert.Equal(2, texts.Page);
        Assert.Equal(3, texts.PageSize);
        Assert.Equal(8, texts.TotalCount);
        Assert.Equal(3, texts.TotalPages);
    }

    [Theory]
    [InlineData(0, 20, 0)]
    [InlineData(1, 0, 0)]
    [InlineData(1, 20, -1)]
    public void Impossible_values_are_refused(int page, int pageSize, int totalCount)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PagedResult<int>([], page, pageSize, totalCount));
    }
}
