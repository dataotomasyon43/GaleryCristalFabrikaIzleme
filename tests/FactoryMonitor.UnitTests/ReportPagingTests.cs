using FactoryMonitor.Reporting;

namespace FactoryMonitor.UnitTests;

public class ReportPagingTests
{
    private static void AssertWholeRowsCovered(IReadOnlyList<double> heights, IReadOnlyList<ReportPageSlice> pages)
    {
        var next = 0;
        foreach (var page in pages)
        {
            Assert.Equal(next, page.Start);
            next += page.Count;
        }
        Assert.Equal(heights.Count, next);
    }

    [Fact]
    public void Two_hundred_rows_are_split_without_cutting_a_row()
    {
        var heights = Enumerable.Repeat(20.0, 200).ToList();

        var pages = ReportPaging.Split(heights, firstPageCapacity: 880, pageCapacity: 1000);

        AssertWholeRowsCovered(heights, pages);
        Assert.Equal([44, 50, 50, 50, 6], pages.Select(p => p.Count).ToArray());
        Assert.All(pages, p => Assert.True(p.Count * 20.0 <= 1000));
    }

    [Fact]
    public void Row_that_does_not_fit_starts_the_next_page()
    {
        double[] heights = [30, 30, 30];

        var pages = ReportPaging.Split(heights, firstPageCapacity: 70, pageCapacity: 70);

        AssertWholeRowsCovered(heights, pages);
        Assert.Equal([new ReportPageSlice(0, 2), new ReportPageSlice(2, 1)], pages);
    }

    [Fact]
    public void Row_taller_than_a_page_gets_its_own_page_and_is_not_split()
    {
        double[] heights = [10, 500, 10];

        var pages = ReportPaging.Split(heights, firstPageCapacity: 100, pageCapacity: 100);

        AssertWholeRowsCovered(heights, pages);
        Assert.Equal([new ReportPageSlice(0, 1), new ReportPageSlice(1, 1), new ReportPageSlice(2, 1)], pages);
    }

    [Fact]
    public void Empty_report_still_has_one_page()
    {
        var pages = ReportPaging.Split([], firstPageCapacity: 100, pageCapacity: 100);

        Assert.Equal([new ReportPageSlice(0, 0)], pages);
    }

    [Fact]
    public void Non_positive_capacity_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ReportPaging.Split([10], firstPageCapacity: 0, pageCapacity: 100));
        Assert.Throws<ArgumentOutOfRangeException>(() => ReportPaging.Split([10], firstPageCapacity: 100, pageCapacity: -1));
    }
}
