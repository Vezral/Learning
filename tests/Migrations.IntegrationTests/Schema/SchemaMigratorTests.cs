namespace Migrations.IntegrationTests.Schema;

public class SchemaMigratorTests(SqlServerFixture sql)
{
    [Fact]
    public void IsNewOnlyBeforeTheFirstUpgrade()
    {
        var connectionString = sql.CreateDatabase();

        var before = SchemaMigrator.IsNew(connectionString);
        SchemaMigrator.Upgrade(connectionString).Successful.ShouldBeTrue();

        (before, SchemaMigrator.IsNew(connectionString)).ShouldBe((true, false));
    }
}
