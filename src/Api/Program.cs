using Api.Common;
using Api.Infrastructure;
using Azure.Messaging.ServiceBus;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Azure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddValidation();

// Container Apps ingress terminates TLS and is the only way in; its X-Forwarded-Proto makes generated URLs https.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// The sa login locally (Compose or user secrets); the app's managed identity in Azure (set by Terraform).
var connectionString = builder.Configuration.GetConnectionString("Database")
    ?? throw new InvalidOperationException("Set ConnectionStrings:Database.");
builder.Services.AddDbContext<AppDbContext>(options => options
    // Retries also cover a paused serverless database resuming (error 40613).
    .UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure())
    .AddInterceptors(new UpdatedDateInterceptor()));

// Registers each class as its matching interface (Foo as IFoo), scoped per request like the DbContext.
builder.Services.Scan(scan => scan
    .FromAssemblyOf<Program>()
    .AddClasses(publicOnly: false)
    .AsMatchingInterface()
    .WithScopedLifetime());

var heartbeatQueue = builder.Configuration["HeartbeatQueue"]
    ?? throw new InvalidOperationException("Set HeartbeatQueue.");
// The emulator's connection string locally; in Azure the namespace and the app identity (set by Terraform).
builder.Services.AddAzureClients(clients =>
{
    clients.AddServiceBusClient(builder.Configuration.GetSection("ServiceBus"));
    clients.AddClient<ServiceBusSender, ServiceBusClientOptions>(
        (_, _, services) => services.GetRequiredService<ServiceBusClient>().CreateSender(heartbeatQueue));
});

var app = builder.Build();

app.UseForwardedHeaders();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapEndpoints();

app.Run();
