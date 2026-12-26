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
            builder.ConfigureServices(s =>
            {
                s.AddSingleton<ISigningKeys>(new FixtureKeys(rsa));
                s.AddHttpClient("feeds").ConfigurePrimaryHttpMessageHandler(() => new DatabaseTests.FixtureHandler());
                s.AddSingleton<FeedSyncWorker>();
            });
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
    public async Task LiveEventsAreOwnerScopedAndFollowCommittedWebhookRefreshAndReadChanges()
    {
        using var owner = Client();
        using var sender = Client();
        Assert.Equal("/", await Login(owner, "Google", "one", Setup));
        var id = (await Session(owner)).GetProperty("userId").GetString()!;
        var path = $"/api/events?reader={id}";
        Assert.Equal(HttpStatusCode.Unauthorized, (await sender.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await owner.GetAsync("/api/events?reader=other")).StatusCode);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var response = await owner.GetAsync(path, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        response.EnsureSuccessStatusCode();
        Assert.Equal("text/event-stream", response.Content.Headers.ContentType?.MediaType);
        using var stream = new StreamReader(await response.Content.ReadAsStreamAsync(timeout.Token));
        async Task Frame(string expected)
        {
            Assert.Equal(expected, await stream.ReadLineAsync(timeout.Token));
            Assert.Equal("", await stream.ReadLineAsync(timeout.Token));
        }
        await Frame(": connected");
        factory.Services.GetRequiredService<ReaderEvents>().Publish("other");
        var create = await owner.PostAsJsonAsync("/api/webhooks", new { name = "Alerts" });
        var issued = await create.Content.ReadFromJsonAsync<JsonElement>();
        var url = $"/api/webhooks/{issued.GetProperty("id")}/{issued.GetProperty("key")}";
        (await sender.PostAsJsonAsync(url, new { text = "Private message" })).EnsureSuccessStatusCode();
        async Task<int> Arrived(int expectedCount)
        {
            var line = await stream.ReadLineAsync(timeout.Token);
            Assert.NotNull(line);
            Assert.StartsWith("data: {", line);
            Assert.Equal("", await stream.ReadLineAsync(timeout.Token));
            var arrival = JsonSerializer.Deserialize<JsonElement>(line[6..]);
            Assert.Equal(expectedCount, arrival.GetProperty("count").GetInt32());
            var itemId = arrival.GetProperty("itemId").GetInt32();
            var page = await owner.GetFromJsonAsync<JsonElement>($"/api/items?startAt={itemId}");
            Assert.Equal(itemId, page.GetProperty("items")[0].GetProperty("itemId").GetInt32());
            return itemId;
        }
        var webhookId = await Arrived(1);
        var webhook = await owner.GetFromJsonAsync<JsonElement>($"/api/items/{webhookId}");
        Assert.Equal("Private message", webhook.GetProperty("title").GetString());
        var notice = await owner.GetFromJsonAsync<JsonElement>($"/api/items/{webhookId}/notice");
        Assert.Equal("Private message", notice.GetProperty("title").GetString());
        Assert.Equal("Alerts", notice.GetProperty("feedName").GetString());
        Assert.False(notice.TryGetProperty("content", out _));

        var feed = await owner.PostAsJsonAsync("/api/feeds", new { name = "News", url = "https://example.org/feed" });
        feed.EnsureSuccessStatusCode();
        var feedId = (await feed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        (await owner.PostAsJsonAsync("/api/feeds", new { name = "More", url = "https://example.org/more" })).EnsureSuccessStatusCode();
        await factory.Services.GetRequiredService<FeedSyncWorker>().RunOnce(timeout.Token);
        Assert.True(await Arrived(2) > webhookId);
        // A replay inserts nothing: the next frame must be the read-state invalidation below.
        (await owner.PutAsync("/api/sync", null)).EnsureSuccessStatusCode();
        async Task<int> Unread() => (await owner.GetFromJsonAsync<JsonElement>($"/api/feeds/{feedId}")).GetProperty("unreadCount").GetInt32();
        Assert.Equal(1, await Unread());
        var items = await owner.GetFromJsonAsync<JsonElement>($"/api/feeds/{feedId}/items");
        var itemId = items.GetProperty("items")[0].GetProperty("itemId");
        (await owner.PatchAsJsonAsync($"/api/items/{itemId}/mark", new { operation = "Read" })).EnsureSuccessStatusCode();
        await Frame("data: changed");
        Assert.Equal(0, await Unread());
    }

    [Fact]
    public async Task SecretUrlsDefaultToHeaderlessDeliveryAndCanSwitchModes()
    {
        using var owner = Client();
        using var sender = Client();
        Assert.Equal("/", await Login(owner, "Google", "one", Setup));
        var create = await owner.PostAsJsonAsync("/api/webhooks", new { name = "Alerts" });
        create.EnsureSuccessStatusCode();
        var issued = await create.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(issued.GetProperty("secretUrl").GetBoolean());
        var id = issued.GetProperty("id").GetInt32();
        var key = issued.GetProperty("key").GetString()!;
        var path = $"/api/webhooks/{id}";
        var url = $"{path}/{key}";
        var message = new { text = "Alert" };
        (await owner.PatchAsJsonAsync($"/api/feeds/{id}", new { disabled = true })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await sender.PostAsJsonAsync(url, message)).StatusCode);
        (await owner.PatchAsJsonAsync($"/api/feeds/{id}", new { disabled = false })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NoContent, (await sender.PostAsJsonAsync(url, message)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await sender.PostAsJsonAsync(path + "/" + new string('0', 64), message)).StatusCode);
        Assert.DoesNotContain(key, await owner.GetStringAsync("/api/feeds"));
        sender.DefaultRequestHeaders.Authorization = new("Bearer", key);
        Assert.Equal(HttpStatusCode.Unauthorized, (await sender.PostAsJsonAsync(path, message)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await sender.PostAsJsonAsync(url, message)).StatusCode);
        sender.DefaultRequestHeaders.Authorization = null;
        var rotate = await owner.PostAsJsonAsync(path + "/rotate", new { secretUrl = false });
        rotate.EnsureSuccessStatusCode();
        var replacement = await rotate.Content.ReadFromJsonAsync<JsonElement>();
        var newKey = replacement.GetProperty("key").GetString();
        Assert.False(replacement.GetProperty("secretUrl").GetBoolean());
        Assert.Equal(HttpStatusCode.Unauthorized, (await sender.PostAsJsonAsync(url, message)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await sender.PostAsJsonAsync($"{path}/{newKey}", message)).StatusCode);
        sender.DefaultRequestHeaders.Authorization = new("Bearer", newKey);
        Assert.Equal(HttpStatusCode.NoContent, (await sender.PostAsJsonAsync(path, message)).StatusCode);
        var page = await owner.GetFromJsonAsync<JsonElement>($"/api/feeds/{id}/items");
        Assert.Equal(2, page.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task WebhookDeliveryIsWriteOnlyAndScopedToAnActiveOwner()
    {
        using var admin = Client();
        using var owner = Client();
        using var sender = Client();
        Assert.Equal("/", await Login(admin, "Google", "one", Setup));
        var invite = await admin.PostAsync("/api/auth/admin/invitations", null);
        var code = (await invite.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;
        Assert.Equal("/", await Login(owner, "Google", "two", code));
        owner.DefaultRequestHeaders.Remove("X-CSRF");
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync("/api/webhooks", new { name = "Builds" })).StatusCode);
        await Session(owner);
        var create = await owner.PostAsJsonAsync("/api/webhooks", new { name = "Builds", secretUrl = false });
        create.EnsureSuccessStatusCode();
        var issued = await create.Content.ReadFromJsonAsync<JsonElement>();
        var id = issued.GetProperty("id").GetInt32();
        var key = issued.GetProperty("key").GetString();
        var path = $"/api/webhooks/{id}";
        var plain = new { title = "Build", text = "Passed" };
        Assert.Equal(HttpStatusCode.Unauthorized, (await owner.PostAsJsonAsync(path, plain)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync(path + "/rotate", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.PutAsync($"/api/sync/feed/{id}", null)).StatusCode);
        Assert.Equal("[]", await (await owner.PutAsync("/api/sync", null)).Content.ReadAsStringAsync());
        sender.DefaultRequestHeaders.Authorization = new("Bearer", key);
        Assert.Equal(HttpStatusCode.Unauthorized, (await sender.GetAsync("/api/feeds")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await sender.PostAsJsonAsync(path, new { type = "AdaptiveCard" })).StatusCode);
        var card = new
        {
            type = "AdaptiveCard",
            body = new object[] {
                new { type = "TextBlock", text = "<img src=x>", weight = "Bolder" },
                new { type = "FactSet", facts = new[] { new { title = "Build", value = "A&B" } } },
                new { type = "Image", url = "https://example.org/tracker" }
            }
        };
        var wrapped = new { type = "message", attachments = new[] { new { content = card } } };
        Assert.Equal(HttpStatusCode.NoContent, (await sender.PostAsJsonAsync(path, wrapped)).StatusCode);
        var page = await owner.GetFromJsonAsync<JsonElement>($"/api/feeds/{id}/items");
        var item = Assert.Single(page.GetProperty("items").EnumerateArray());
        Assert.True(item.GetProperty("unread").GetBoolean());
        Assert.Equal("<p><strong>&lt;img src=x&gt;</strong></p><p><strong>Build</strong> A&amp;B</p>", item.GetProperty("content").GetString());
        Assert.Empty((await admin.GetFromJsonAsync<JsonElement>("/api/items")).GetProperty("items").EnumerateArray());
        var feeds = await owner.GetStringAsync("/api/feeds");
        Assert.DoesNotContain(key!, feeds);
        Assert.Equal(JsonValueKind.Null, JsonSerializer.Deserialize<JsonElement>(feeds)[0].GetProperty("url").ValueKind);
        var rotate = await owner.PostAsync(path + "/rotate", null);
        rotate.EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await sender.PostAsJsonAsync(path, plain)).StatusCode);
        sender.DefaultRequestHeaders.Authorization = new("Bearer", (await rotate.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("key").GetString());
        Assert.Equal(HttpStatusCode.NoContent, (await sender.PostAsJsonAsync(path, plain)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await sender.PostAsJsonAsync(path, card)).StatusCode);
        var account = (await Session(owner)).GetProperty("userId").GetString();
        (await admin.PutAsync($"/api/auth/admin/accounts/{account}/suspend", null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await sender.PostAsJsonAsync(path, plain)).StatusCode);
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
