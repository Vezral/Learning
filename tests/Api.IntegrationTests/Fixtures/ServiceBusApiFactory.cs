using Microsoft.AspNetCore.Hosting;
using Testcontainers.ServiceBus;

namespace Api.IntegrationTests.Fixtures;

/// <summary>The API against a new database and its own Service Bus emulator, with compose.yaml's image and queues.</summary>
public class ServiceBusApiFactory(SqlServerFixture sql) : ApiFactory(sql)
{
    private readonly ServiceBusContainer _serviceBus =
        new ServiceBusBuilder("mcr.microsoft.com/azure-messaging/servicebus-emulator:2.0.1")
            .WithAcceptLicenseAgreement(true)
            .WithConfig(Path.Combine(AppContext.BaseDirectory, "servicebus-emulator.json"))
            .Build();

    /// <summary>For the test's own client, e.g. to receive what the API sent.</summary>
    public string ServiceBusConnectionString => _serviceBus.GetConnectionString();

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        await _serviceBus.StartAsync(TestContext.Current.CancellationToken);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("ServiceBus:connectionString", ServiceBusConnectionString);
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _serviceBus.DisposeAsync();
    }
}
