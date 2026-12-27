using Microsoft.AspNetCore.Antiforgery;
using Microsoft.EntityFrameworkCore;
using Syndicator.Backend;
using Syndicator.Data;
using Syndicator.Services.Security;
using System.Reflection;
using System.Security.Claims;
using System.Text.Json.Serialization;

var migrate = args is ["--migrate"];
var builder = WebApplication.CreateBuilder(migrate ? [] : args);

// Hosting diagnostics can log the original URL before any middleware can redact it.
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.None);

var login = builder.Services.AddReaderAuthentication(builder.Configuration);

// Adding authorization policies that enforce authorization using local roles.
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(AuthorizationPolicies.AdministratorRequired, policy => policy.RequireRole(AppRole.Administrators));
    options.AddPolicy(AuthorizationPolicies.UserRequired, policy => policy.RequireRole(AppRole.User));
});

builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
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
});

builder.Services.AddDbContext<SyndicatorContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Sqlite") ?? "Data Source=syndicator.db"));
builder.Services.AddSyndicatorServices(builder.Configuration);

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

app.Use(WebhooksController.StripSecret);
app.UseRouting();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
    app.UseHttpsRedirection();
}

// Production listens on loopback behind a TLS-terminating reverse proxy.
app.Use(async (context, next) =>
{
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    await next();
});
app.UseStaticFiles();
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api"))
    {
        context.Response.Headers.CacheControl = "no-store";
        // Canonical external origin for redirects behind the local TLS proxy.
        if (login.PublicOrigin is { } origin)
        {
            context.Request.Scheme = origin.Scheme;
            context.Request.Host = HostString.FromUriComponent(origin);
        }
    }
    await next();
});
app.UseAuthentication();
app.UseAuthorization();
app.Use(async (context, next) =>
{
    var request = context.Request;
    // A second tab may have switched accounts while this tab still has cached reader data.
    if (request.Headers.TryGetValue("X-Reader", out var reader) && reader != context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return;
    }
    if (request.Path.StartsWithSegments("/api") && request.Method is not ("GET" or "HEAD" or "OPTIONS")
        && context.GetEndpoint()?.Metadata.GetMetadata<WebhookDeliveryAttribute>() == null)
    {
        var csrf = context.RequestServices.GetRequiredService<IAntiforgery>();
        if (!await csrf.IsRequestValidAsync(context))
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }
    }
    await next();
});

app.MapControllers();
app.MapGet("/api/events", (HttpContext http, SyndicatorContext db, ReaderEvents events, IHostApplicationLifetime lifetime) =>
    events.Stream(http, db, lifetime)).RequireAuthorization(AuthorizationPolicies.UserRequired);
app.MapGet("/healthz", async (SyndicatorContext db, CancellationToken token) =>
{
    // Also verify the view and the database path configured for the running service.
    await db.FeedStatuses.Select(f => f.FeedId).Take(1).ToListAsync(token);
    return Results.Text("ready");
});
app.MapReaderAuthentication(login);
app.MapFallback("/api/{**path}", () => Results.NotFound());
app.MapFallbackToFile("index.html");

app.Run();

public partial class Program;
