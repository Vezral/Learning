namespace Api.IntegrationTests.Fixtures;

/// <summary>An <see cref="ApiFactory"/> whose new database holds the local dev data (src/Migrations/DevData), loaded
/// as the Migrations app loads it. Only for <c>GetEndpointsTests</c>: other tests insert the rows they need.</summary>
public class SeededApiFactory(SqlServerFixture sql) : ApiFactory(sql)
{
    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        await Migrations.DevData.LoadAsync(ConnectionString, TestContext.Current.CancellationToken);
    }
}
