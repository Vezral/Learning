using System.Data.SqlTypes;
using Api.Common;

namespace Api.Tests.Common;

public class SqlServerGuidTests
{
    [Fact]
    public void GuidsSortByTimeInSqlServerOrder()
    {
        var start = new DateTimeOffset(2026, 11, 6, 0, 0, 0, TimeSpan.Zero);
        TimeSpan[] offsets =
            [TimeSpan.Zero, TimeSpan.FromMilliseconds(1), TimeSpan.FromSeconds(1), TimeSpan.FromDays(400)];
        var guids = offsets.Select(offset => SqlServerGuid.NewGuid(start + offset)).ToList();

        // SqlGuid compares the way SQL Server compares UNIQUEIDENTIFIER.
        var sorted = guids.OrderByDescending(guid => guid).OrderBy(guid => new SqlGuid(guid)).ToList();

        sorted.ShouldBe(guids);
    }

    [Fact]
    public void GuidsKeepVersion7()
    {
        SqlServerGuid.NewGuid(DateTimeOffset.UtcNow).Version.ShouldBe(7);
    }

    [Fact]
    public void GuidsForTheSameTimeAreUnique()
    {
        var now = DateTimeOffset.UtcNow;

        SqlServerGuid.NewGuid(now).ShouldNotBe(SqlServerGuid.NewGuid(now));
    }
}
