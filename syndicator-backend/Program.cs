using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Identity.Web;
using Microsoft.OpenApi.Models;
using Syndicator.Backend;
using Syndicator.Data;
using Syndicator.Services.Security;
using System.Reflection;
using System.Text.Json.Serialization;

var migrate = args is ["--migrate"];
var builder = WebApplication.CreateBuilder(migrate ? [] : args);

// Add services to the container.
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddMicrosoftIdentityWebApi(builder.Configuration.GetSection("AzureAd"));

// Adding authorization policies that enforce authorization using Azure AD roles.
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(AuthorizationPolicies.AdministratorRequired, policy => policy.RequireRole(AppRole.Administrators));
    options.AddPolicy(AuthorizationPolicies.UserRequired, policy => policy.RequireRole(AppRole.User));
});

builder.Services.AddControllers().AddJsonOptions(o =>
{
    o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    var xmlFilename = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
    options.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, xmlFilename));

    options.AddSecurityDefinition("Bearer", new()
    {
        Name = "Authorization",
        Description = "Enter the Bearer Authorization string as following: `Bearer Generated-JWT-Token`",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement()
    {
        {
            new OpenApiSecurityScheme()
            {
                Name = "Bearer",
                In = ParameterLocation.Header,
                Reference = new()
                {
                    Id = "Bearer",
                    Type = ReferenceType.SecurityScheme
                }
            },
            new List<string>()
        }
    });
});

builder.Services.AddDbContext<SyndicatorContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Sqlite") ?? "Data Source=syndicator.db"));
builder.Services.AddSyndicatorServices();
if (builder.Configuration.GetValue("FeedSync:Enabled", true))
    builder.Services.AddHostedService<FeedSyncWorker>();

var app = builder.Build();

// The installer runs this command with the service stopped, before switching releases.
// Do not start the web server or scheduled feed refreshes in migration mode.
if (migrate)
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<SyndicatorContext>();
    await db.Database.MigrateAsync();
    return;
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
    app.UseHttpsRedirection();
}

// Production listens on loopback behind a TLS-terminating reverse proxy.
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapGet("/healthz", async (SyndicatorContext db, CancellationToken token) =>
{
    // Also verify the view and the database path configured for the running service.
    await db.FeedStatuses.Select(f => f.FeedId).Take(1).ToListAsync(token);
    return Results.Text("ready");
});
app.MapGet("/api/client-config", (IConfiguration config) => new
{
    tenantId = config["AzureAd:TenantId"],
    clientId = config["Spa:ClientId"],
    scope = $"api://{config["AzureAd:ClientId"]}/{config["AzureAd:Scopes"]}"
});
app.MapFallback("/api/{**path}", () => Results.NotFound());
app.MapFallbackToFile("index.html");

app.Run();
