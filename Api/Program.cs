using Api.Features.Tasks;
using Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();
builder.Services.AddValidation();

// Locally: a SQL login on the SQL Server container (user secrets). In Azure: the app's managed identity, set by
// Terraform as ConnectionStrings__Database (infra/modules/app-region).
var connectionString = builder.Configuration.GetConnectionString("Database")
    ?? throw new InvalidOperationException("Set ConnectionStrings:Database.");
builder.Services.AddDbContext<AppDbContext>(options =>
    // Retries also cover a paused serverless database resuming (error 40613).
    options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure()));

// Registers every class under its matching interface (AppDbContext as IAppDbContext, Foo as IFoo), scoped per
// request like the DbContext. Classes without one are skipped. AddDbContext above still provides its options.
builder.Services.Scan(scan => scan
    .FromAssemblyOf<Program>()
    .AddClasses(publicOnly: false)
    .AsMatchingInterface()
    .WithScopedLifetime());

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.MapTasks();

app.Run();
