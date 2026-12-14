using Dem.Anagrafiche.Catalog;

namespace Dem.Anagrafiche.Tests;

public sealed class CatalogRulesTests
{
    [Fact]
    public void WeeklyFridayOnceAtEncodesAgentValues()
    {
        var stored = CatalogRules.EncodeSchedule(new ScheduleForm(
            8, 1, false, false, false, false, true, false, false,
            "day", 1, 1, 1, 8, true, "18:30:00", null, null, null, null,
            "2020-12-24", null, true));

        Assert.Equal(8, stored.FrequencyType);
        Assert.Equal(32, stored.Interval);
        Assert.Equal(1, stored.SubdayType);
        Assert.Equal(0, stored.SubdayInterval);
        Assert.Equal(183000, stored.StartTime);
        Assert.Equal(20201224, stored.StartDate);
        Assert.Equal(99991231, stored.EndDate);
    }

    [Fact]
    public void MonthlyTheThirdFridayUsesAgentRelativeCodes()
    {
        var stored = CatalogRules.EncodeSchedule(new ScheduleForm(
            16, 1, false, false, false, false, false, false, false,
            "the", 1, 1, 4, 6, true, "08:00:00", null, null, null, null,
            "2026-11-11", null, true));

        Assert.Equal(16, stored.FrequencyType);
        Assert.Equal(6, stored.Interval);
        Assert.Equal(4, stored.RelativeInterval);
        Assert.Equal(1, stored.RecurrenceFactor);
    }

    [Fact]
    public void DecodePadsShortTimes()
    {
        var form = CatalogRules.DecodeSchedule(4, 1, 1, 0, 0, 0, 20201224, 99991231, 80000, 0);
        Assert.Equal("08:00:00", form.OnceAt);
        Assert.True(form.NoEndDate);
        Assert.True(form.Once);
    }

    [Fact]
    public void TxKeepsASingleChannelAndDropsOutputZero()
    {
        Assert.Equal(1, CatalogRules.ChannelOf(CatalogRules.DeliveryTx, 5, 1));
        Assert.Null(CatalogRules.OutputIdOf(CatalogRules.DeliveryTx, 0));
        Assert.Equal(5, CatalogRules.OutputIdOf(CatalogRules.DeliveryRx, 5));
    }

    [Fact]
    public void AmbiguousSeparatorsGroupTheDigits()
    {
        var preview = CatalogRules.FormatNumber("1234.5678", 0, ".", ".", "L", null);
        Assert.Equal("12.345.678", preview.Positive);
        Assert.Equal("- 12.345.678", preview.Negative);
    }
}
