using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Syndicator.Backend;
using Syndicator.Data;

namespace Syndicator.Tests;

// Exercise the real code flow, nonce, state, cookies and local policies without network access.
public sealed class AuthenticationTests : IDisposable
{
    private const string Setup = "only-for-local-integration-tests-1234";
    private readonly string file = Path.GetTempFileName();
    private readonly WebApplicationFactory<Program> factory;
    private readonly TokenEndpoint tokens = new();

    public AuthenticationTests()
    {
        factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:Sqlite", $"Data Source={file};Pooling=False");
            builder.UseSetting("FeedSync:Enabled", "false");
            builder.UseSetting("Authentication:SetupCode", Setup);
            foreach (var provider in new[] { "Microsoft", "Google" })
            {
                var prefix = "Authentication:Providers:" + provider;
                var issuer = "https://" + provider.ToLowerInvariant() + ".example";
                builder.UseSetting(prefix + ":Authority", issuer);
                builder.UseSetting(prefix + ":ClientId", "fixture");
                builder.UseSetting(prefix + ":ClientSecret", "not-a-real-secret");
                builder.ConfigureServices(s => s.Configure<OpenIdConnectOptions>("oidc-" + provider, o =>
                {
                    o.Configuration = new OpenIdConnectConfiguration
                    {
                        Issuer = issuer, AuthorizationEndpoint = issuer + "/authorize", TokenEndpoint = issuer + "/token",
                        SigningKeys = { tokens.Key }
                    };
                    o.Backchannel = new HttpClient(tokens, false);
                }));
            }
        });
        using var scope = factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<SyndicatorContext>().Database.Migrate();
    }

    private HttpClient Client() => factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://reader.example"), AllowAutoRedirect = false
    });

    private static async Task<JsonElement> Session(HttpClient client)
    {
        var session = await client.GetFromJsonAsync<JsonElement>("/api/auth/session");
        client.DefaultRequestHeaders.Remove("X-CSRF");
        client.DefaultRequestHeaders.Add("X-CSRF", session.GetProperty("csrf").GetString());
        return session;
    }

    private async Task<string> Login(HttpClient client, string provider, string subject, string code = "", bool link = false)
    {
        var session = await Session(client);
        client.DefaultRequestHeaders.Remove("X-CSRF");
        var path = link ? "link" : "login";
        var start = await client.PostAsync($"/api/auth/{path}/{provider}", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["code"] = code, ["__RequestVerificationToken"] = session.GetProperty("csrf").GetString()!
        }));
        Assert.Equal(HttpStatusCode.Redirect, start.StatusCode);
        var query = QueryHelpers.ParseQuery(start.Headers.Location!.Query);
        Assert.True(query.ContainsKey("code_challenge"));
        tokens.Nonce = query["nonce"].ToString();
        tokens.Subject = subject;
        var callback = QueryHelpers.AddQueryString(query["redirect_uri"].ToString(), "state", query["state"].ToString());
        var response = await client.GetAsync(callback + "&code=fixture");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await Session(client);
        return response.Headers.Location!.ToString();
    }

    [Fact]
    public async Task LocalAccountsAndSessionBoundLinking()
    {
        using var admin = Client();
        Assert.Equal(HttpStatusCode.Unauthorized, (await admin.GetAsync("/api/feeds")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync("/api/auth/login/Google", null)).StatusCode);
        Assert.Equal("/?auth=setup", await Login(admin, "Google", "one"));
        Assert.Equal("/", await Login(admin, "Google", "one", Setup));
        var id = (await Session(admin)).GetProperty("userId").GetString();
        Assert.True(Guid.TryParse(id, out _));
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/feeds")).StatusCode);
        Assert.Equal("/", await Login(admin, "Microsoft", "one", link: true));
        var identities = (await Session(admin)).GetProperty("identities");
        Assert.Equal(2, identities.GetArrayLength());
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync("/api/auth/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await admin.GetAsync("/api/feeds")).StatusCode);
        Assert.Equal("/", await Login(admin, "Microsoft", "one"));
        Assert.Equal(id, (await Session(admin)).GetProperty("userId").GetString());
        var google = identities.EnumerateArray().Single(i => i.GetProperty("provider").GetString() == "Google");
        Assert.True((await admin.DeleteAsync("/api/auth/identities/" + google.GetProperty("id"))).IsSuccessStatusCode);
        Assert.Equal("/", await Login(admin, "Microsoft", "one"));
        var last = (await Session(admin)).GetProperty("identities")[0].GetProperty("id");
        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync("/api/auth/identities/" + last)).StatusCode);
    }

    [Fact]
    public async Task InvitationApprovalAndSuspension()
    {
        using var admin = Client();
        using var other = Client();
        using var third = Client();
        Assert.Equal("/", await Login(admin, "Google", "one", Setup));
        Assert.Equal("/?auth=invite", await Login(other, "Microsoft", "one", Setup));
        var invite = await admin.PostAsync("/api/auth/admin/invitations", null);
        var code = (await invite.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;
        Assert.Equal("/", await Login(other, "Microsoft", "one", code));
        Assert.Equal("/?auth=invite", await Login(third, "Google", "three", code));
        Assert.Equal("/?auth=linked", await Login(other, "Google", "one", link: true));
        const string accounts = "/api/auth/admin/accounts";
        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync(accounts)).StatusCode);
        var id = (await Session(other)).GetProperty("userId").GetString();
        Assert.True((await admin.PutAsync($"{accounts}/{id}/suspend", null)).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await other.GetAsync("/api/feeds")).StatusCode);
        Assert.Equal("/?auth=denied", await Login(other, "Microsoft", "one"));
        var settings = factory.Services.GetRequiredService<LoginSettings>();
        settings.RegistrationMode = RegistrationMode.Disabled;
        Assert.Equal("/?auth=closed", await Login(third, "Google", "three"));
        settings.RegistrationMode = RegistrationMode.ApprovalRequired;
        Assert.Equal("/?auth=pending", await Login(third, "Google", "three"));
        var pending = (await admin.GetFromJsonAsync<JsonElement>(accounts)).EnumerateArray().Single(a => a.GetProperty("status").GetString() == "Pending");
        Assert.True((await admin.PutAsync($"{accounts}/{pending.GetProperty("id")}/activate", null)).IsSuccessStatusCode);
        Assert.Equal("/", await Login(third, "Google", "three"));
    }

    [Fact]
    public async Task OpenRegistrationKeepsReaderDataSeparateAndUsesLocalRoles()
    {
        factory.Services.GetRequiredService<LoginSettings>().RegistrationMode = RegistrationMode.Open;
        using var admin = Client();
        using var reader = Client();
        Assert.Equal("/", await Login(admin, "Microsoft", "a", Setup));
        Assert.Equal("/", await Login(reader, "Google", "b"));
        var id = (await Session(reader)).GetProperty("userId").GetString();
        reader.DefaultRequestHeaders.Remove("X-CSRF");
        var tag = new { name = "My label" };
        Assert.Equal(HttpStatusCode.BadRequest, (await reader.PostAsJsonAsync("/api/tags", tag)).StatusCode);
        await Session(reader);
        Assert.Equal(HttpStatusCode.Created, (await reader.PostAsJsonAsync("/api/tags", tag)).StatusCode);
        Assert.Empty((await admin.GetFromJsonAsync<JsonElement>("/api/tags")).EnumerateArray());
        Assert.True((await admin.PutAsync($"/api/auth/admin/accounts/{id}/promote", null)).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await reader.GetAsync("/api/tags")).StatusCode);
        Assert.Equal("/", await Login(reader, "Google", "b"));
        Assert.True((await Session(reader)).GetProperty("administrator").GetBoolean());
        Assert.Single((await reader.GetFromJsonAsync<JsonElement>("/api/tags")).EnumerateArray());
    }

    public void Dispose()
    {
        factory.Dispose();
        tokens.Dispose();
        File.Delete(file);
    }

    private sealed class TokenEndpoint : HttpMessageHandler
    {
        public SymmetricSecurityKey Key { get; } = new(RandomNumberGenerator.GetBytes(32));
        public string? Nonce { get; set; }
        public string? Subject { get; set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
            {
                Issuer = request.RequestUri!.GetLeftPart(UriPartial.Authority), Audience = "fixture",
                SigningCredentials = new SigningCredentials(Key, SecurityAlgorithms.HmacSha256),
                Claims = new Dictionary<string, object> { ["nonce"] = Nonce!, ["sub"] = Subject!, ["email"] = "same@example.org" }
            });
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { id_token = token, access_token = "fixture", token_type = "Bearer" })
            });
        }
    }
}
