using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Time;
using FactoryMonitor.Reporting;

namespace FactoryMonitor.UnitTests;

public class BuiltInReportTemplatesTests
{
    private static readonly FactoryCalendar Calendar = FactoryCalendar.Istanbul;

    // 2026-12-16 Çarşamba 12:00 İstanbul (UTC+3) = 09:00 UTC.
    private static readonly DateTime NowUtc = new(2026, 12, 16, 9, 0, 0, DateTimeKind.Utc);

    private static readonly IReadOnlyList<ReportMachine> Machines = [new(1, "Feldspat"), new(2, "Kaolin")];

    [Fact]
    public void Every_builtin_produces_a_valid_request_with_its_name_as_title()
    {
        Assert.NotEmpty(BuiltInReportTemplates.All);
        Assert.Equal(BuiltInReportTemplates.All.Count, BuiltInReportTemplates.All.Select(t => t.Id).Distinct().Count());
        foreach (var t in BuiltInReportTemplates.All)
        {
            Assert.NotNull(t.Definition);
            var request = t.ToRequest(Machines);
            Assert.NotNull(request);
            Assert.Equal(t.Name, request!.Title);
            Assert.Equal(2, request.Machines.Count);
            var period = ReportService.ResolvePeriod(t.Definition!, request, NowUtc);
            Assert.True(period.EndUtc > period.StartUtc);
        }
    }

    [Fact]
    public void Builtin_without_machines_gives_no_request()
    {
        Assert.Null(BuiltInReportTemplates.All[0].ToRequest([]));
    }

    [Fact]
    public void Date_rules_resolve_against_the_fixed_clock()
    {
        var today = new DateTime(2026, 12, 16);
        Assert.Equal((today, today), Find("gunluk-enerji").ResolveLocalDates(Calendar, NowUtc));
        Assert.Equal((today.AddDays(-1), today.AddDays(-1)), Find("dun-enerji").ResolveLocalDates(Calendar, NowUtc));
        Assert.Equal((today.AddDays(-1), today.AddDays(-1)), Find("calisma-durus").ResolveLocalDates(Calendar, NowUtc));
        Assert.Equal((new DateTime(2026, 12, 14), new DateTime(2026, 12, 20)), Find("haftalik-enerji").ResolveLocalDates(Calendar, NowUtc));
        Assert.Equal((new DateTime(2026, 11, 1), new DateTime(2026, 11, 30)), Find("aylik-enerji-maliyet").ResolveLocalDates(Calendar, NowUtc));
    }

    [Fact]
    public void Builtins_are_listed_first_and_cannot_be_deleted()
    {
        var stored = new ReportTemplate { Id = 5, Name = "Benim şablonum", ReportType = "gas.today", DefinitionJson = "{}" };
        var items = ReportTemplateItem.Build([stored]);
        Assert.Equal(BuiltInReportTemplates.All.Count + 1, items.Count);
        Assert.All(items.Take(BuiltInReportTemplates.All.Count), i => { Assert.True(i.IsBuiltIn); Assert.False(i.CanDelete); });
        var user = items[^1];
        Assert.False(user.IsBuiltIn);
        Assert.True(user.CanDelete);
        Assert.Equal("Benim şablonum", user.DisplayName);
        Assert.True(BuiltInReportTemplates.IsBuiltInName(" günlük enerji raporu "));
        Assert.False(BuiltInReportTemplates.IsBuiltInName("Benim şablonum"));
    }

    private static BuiltInReportTemplate Find(string id) => BuiltInReportTemplates.All.Single(t => t.Id == id);
}
