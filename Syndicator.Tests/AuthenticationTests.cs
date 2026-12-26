using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.IdentityModel.Protocols;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Syndicator.Backend;
using Syndicator.Data;

namespace Syndicator.Tests;

// Exercise signed login proofs, challenges, cookies and local policies without network access.
public sealed class AuthenticationTests : IDisposable
{
    private const string Setup = "only-for-local-integration-tests-1234";
    private readonly string file = Path.GetTempFileName();
    private readonly WebApplicationFactory<Program> factory;
    private const string Tenant = "11111111-1111-1111-1111-111111111111";
    private const string Spa = "22222222-2222-2222-2222-222222222222";
    private const string Api = "33333333-3333-3333-3333-333333333333";
    private const string ObjectId = "44444444-4444-4444-4444-444444444444";
    private const string Entra = "https://login.microsoftonline.com/" + Tenant + "/v2.0";
    private const string Google = "https://accounts.google.com";
    private readonly RSA rsa = RSA.Create(2048);

    public AuthenticationTests()
    {
        factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:Sqlite", $"Data Source={file};Pooling=False");
            builder.UseSetting("FeedSync:Enabled", "false");
            builder.UseSetting("Authentication:SetupCode", Setup);
            builder.UseSetting("Authentication:Google:ClientId", "fixture");
            builder.UseSetting("Authentication:Microsoft:ClientId", Spa);
            builder.UseSetting("Authentication:Microsoft:ApiClientId", Api);
            builder.UseSetting("Authentication:Microsoft:TenantId", Tenant);
            builder.ConfigureServices(s => s.AddSingleton<ISigningKeys>(new FixtureKeys(rsa)));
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

    private static async Task<string> Challenge(HttpClient client, string provider)
    {
        var response = await client.PostAsync("/api/auth/challenge/" + provider, null);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("nonce").GetString()!;
    }

    private string Token(string issuer, string audience, string subject, string nonce, string scope = "access_as_user",
        string party = Spa, string oid = ObjectId, string tenant = Tenant, bool expired = false, RSA? signingKey = null)
    {
        var claims = new Dictionary<string, object> { ["sub"] = subject, ["email"] = "same@example.org" };
        if (audience != Api) claims["nonce"] = nonce;
        if (issuer == Entra)
        {
            claims["tid"] = tenant;
            claims["oid"] = oid;
            claims["ver"] = "2.0";
            if (audience == Api)
            {
                claims["scp"] = scope;
                claims["azp"] = party;
            }
        }
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer, Audience = audience, Claims = claims,
            NotBefore = DateTime.UtcNow.AddHours(-2), Expires = DateTime.UtcNow.AddHours(expired ? -1 : 1),
            SigningCredentials = new SigningCredentials(new RsaSecurityKey(signingKey ?? rsa), SecurityAlgorithms.RsaSha256)
        });
    }

    private static LoginRequest Proof(string nonce, string idToken, string? accessToken, string? code)
    {
        var credentials = new Dictionary<string, string> { ["idToken"] = idToken };
        if (accessToken != null) credentials["accessToken"] = accessToken;
        return new(nonce, credentials, code);
    }

    private async Task<string> Login(HttpClient client, string provider, string subject, string code = "", bool link = false)
    {
        await Session(client);
        var nonce = await Challenge(client, provider);
        var path = link ? "link" : "login";
        var proof = provider == "Google"
            ? Proof(nonce, Token(Google, "fixture", subject, nonce), null, code)
            : Proof(nonce, Token(Entra, Spa, subject, nonce), Token(Entra, Api, "api-sub", nonce), code);
        var response = await client.PostAsJsonAsync($"/api/auth/{path}/{provider}", proof);
        response.EnsureSuccessStatusCode();
        var error = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString();
        await Session(client);
        return error == null ? "/" : "/?auth=" + error;
    }

    [Fact]
    public async Task ChallengesAreBrowserAndProviderBoundAndSingleUse()
    {
        using var client = Client();
        using var other = Client();
        await Session(client);
        await Session(other);
        var nonce = await Challenge(client, "Google");
        var proof = Proof(nonce, Token(Google, "fixture", "user", nonce), null, null);
        const string login = "/api/auth/login/Google";
        Assert.Equal(HttpStatusCode.BadRequest, (await other.PostAsJsonAsync(login, proof)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/auth/login/Microsoft", proof)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(login, proof)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(login, proof with { Code = Setup })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync(login, proof with { Nonce = await Challenge(client, "Google") })).StatusCode);
    }

    [Fact]
    public async Task LinkChallengeCannotSurviveSessionReplacementForTheSameAccount()
    {
        using var client = Client();
        Assert.Equal("/", await Login(client, "Google", "one", Setup));
        var csrf = client.DefaultRequestHeaders.GetValues("X-CSRF").Single();
        var nonce = await Challenge(client, "Google");
        var proof = Proof(nonce, Token(Google, "fixture", "two", nonce), null, null);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/auth/logout", null)).StatusCode);
        Assert.Equal("/", await Login(client, "Google", "one"));
        client.DefaultRequestHeaders.Remove("X-CSRF");
        client.DefaultRequestHeaders.Add("X-CSRF", csrf);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/auth/link/Google", proof)).StatusCode);
        Assert.Single((await Session(client)).GetProperty("identities").EnumerateArray());
    }

    [Fact]
    public async Task RejectsInvalidSignaturesClaimsAndMixedMicrosoftProofs()
    {
        using var client = Client();
        using var other = RSA.Create(2048);
        await Session(client);
        async Task Reject(string provider, Func<string, string> id, Func<string, string>? access = null)
        {
            var nonce = await Challenge(client, provider);
            var proof = Proof(nonce, id(nonce), access?.Invoke(nonce), Setup);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/login/" + provider, proof)).StatusCode);
        }
        await Reject("Google", n => Token(Google, "fixture", "one", n, signingKey: other));
        await Reject("Google", n => Token(Google, "wrong", "one", n));
        await Reject("Google", n => Token(Entra, "fixture", "one", n));
        await Reject("Google", n => Token(Google, "fixture", "one", n, expired: true));
        string Id(string n) => Token(Entra, Spa, "one", n);
        await Reject("Microsoft", Id);
        await Reject("Microsoft", Id, Id);
        await Reject("Microsoft", Id, n => Token(Entra, Api, "two", n, scope: "other"));
        await Reject("Microsoft", Id, n => Token(Entra, Api, "two", n, party: Api));
        await Reject("Microsoft", Id, n => Token(Entra, Api, "two", n, tenant: Api));
        await Reject("Microsoft", Id, n => Token(Entra, Api, "two", n, oid: Api));
        await Reject("Microsoft", _ => Id("wrong"), n => Token(Entra, Api, "two", n));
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
        rsa.Dispose();
        File.Delete(file);
    }

    private sealed class FixtureKeys(RSA key) : ISigningKeys
    {
        public IConfigurationManager<OpenIdConnectConfiguration> For(string issuer) =>
            new StaticConfigurationManager<OpenIdConnectConfiguration>(new OpenIdConnectConfiguration
            {
                Issuer = issuer, SigningKeys = { new RsaSecurityKey(key.ExportParameters(false)) }
            });
    }
}
