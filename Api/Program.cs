using Api.Features.Tasks;
using Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddValidation();

// The sa login locally (Compose or user secrets); the app's managed identity in Azure (set by Terraform).
var connectionString = builder.Configuration.GetConnectionString("Database")
    ?? throw new InvalidOperationException("Set ConnectionStrings:Database.");
builder.Services.AddDbContext<AppDbContext>(options =>
    // Retries also cover a paused serverless database resuming (error 40613).
    options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure()));

// Registers each class as its matching interface (Foo as IFoo), scoped per request like the DbContext.
builder.Services.Scan(scan => scan
    .FromAssemblyOf<Program>()
    .AddClasses(publicOnly: false)
    .AsMatchingInterface()
    .WithScopedLifetime());

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.MapTasks();

app.Run();
