using DoctorX.API.Configuration;
using DoctorX.API.Services;
using DoctorX.Data.Context;
using DoctorX.Data.Repositories;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection("JWT"));
builder.Services.Configure<ExternalServicesSettings>(options =>
{
    builder.Configuration.GetSection("ExternalServices").Bind(options);
    options.AiServiceBaseUrl = Environment.GetEnvironmentVariable("AI_SERVICE_BASE_URL") ?? options.AiServiceBaseUrl;
    options.AiServiceInternalToken = Environment.GetEnvironmentVariable("AI_SERVICE_INTERNAL_TOKEN") ?? options.AiServiceInternalToken;
    options.GoogleMapsApiKey = Environment.GetEnvironmentVariable("GOOGLE_MAPS_API_KEY") ?? options.GoogleMapsApiKey;
    options.GoogleSearchApiKey = Environment.GetEnvironmentVariable("GOOGLE_SEARCH_API_KEY") ?? options.GoogleSearchApiKey;
    options.GoogleSearchCx = Environment.GetEnvironmentVariable("GOOGLE_SEARCH_CX") ?? options.GoogleSearchCx;
});

var useInMemory = builder.Configuration.GetValue<bool>("UseInMemoryDatabase");
var connString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
                 ?? builder.Configuration.GetConnectionString("DefaultConnection")
                 ?? "Server=(localdb)\\MSSQLLocalDB;Database=DoctorXDb;Trusted_Connection=True;TrustServerCertificate=True;";

builder.Services.AddDbContext<DoctorXDbContext>(options =>
{
    if (useInMemory)
    {
        options.UseInMemoryDatabase(builder.Configuration["InMemoryDbName"] ?? "DoctorXDevDb");
    }
    else
    {
        options.UseSqlServer(connString);
    }
});

builder.Services.AddSingleton<JwtTokenService>();
builder.Services.AddAuthentication(JwtAuthenticationHandler.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, JwtAuthenticationHandler>(JwtAuthenticationHandler.SchemeName, _ => { });
builder.Services.AddAuthorization();

builder.Services.AddScoped<AuditService>();
builder.Services.AddHttpClient<AiServiceClient>();
builder.Services.AddHttpClient<GooglePlacesService>();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<DoctorXDbContext>();
    await db.Database.EnsureCreatedAsync();
    await DbSeeder.SeedAsync(db);
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

// Expose Program class for ASP.NET Core integration tests
public partial class Program { }
