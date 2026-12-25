using System.Reflection;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using MiniPlm.Api.Data;
using MiniPlm.Api.Middleware;
using MiniPlm.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// Controllers with clean string enum serialization (e.g., "Released" instead of 2)
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

// SQLite EF Core Database (zero external server setup; easily swappable to SQL Server)
builder.Services.AddDbContext<PlmDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("PlmDatabase") ?? "Data Source=plm.db"));

// Dependency Injection (SOLID — Repository & Service Layer)
builder.Services.AddScoped<IPlmRepository, EfPlmRepository>();
builder.Services.AddScoped<PartService>();
builder.Services.AddScoped<BomService>();
builder.Services.AddScoped<ChangeRequestService>();

// Swagger / OpenAPI documentation
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Mini-PLM & BOM Manager API",
        Version = "v1",
        Description = "Fresher-friendly Product Lifecycle Management API built with ASP.NET Core 8, EF Core SQLite, State & Factory Patterns, 3-Color DFS Cycle Detection, Memoized Cost Roll-up, and ACID ECR Workflows."
    });

    var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (File.Exists(xmlPath))
    {
        c.IncludeXmlComments(xmlPath);
    }
});

var app = builder.Build();

// Ensure DB created and seeded on startup
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<PlmDbContext>();
    await DbSeeder.SeedAsync(db);
}

app.UseMiddleware<GlobalExceptionMiddleware>();

// Keep Swagger always enabled so recruiters can inspect API docs effortlessly
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "Mini-PLM & BOM Manager API v1");
    c.RoutePrefix = "swagger";
});

// Serve the built-in interactive PLM Web Dashboard from wwwroot/
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapControllers();

app.Run();
