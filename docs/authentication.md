# Sign in to Syndicator

Use a fresh database. The initial SQLite schema includes accounts, external identities and invitations. User data belongs to a local GUID. External logins are identified by the validated `(issuer, subject)` pair, never by email, name or directory roles.

## Configure the API

Choose either provider or both. **No client secret or certificate is required.** Use separate registrations for development. Substitute your HTTPS origin for `https://reader.example.org`; locally use `https://localhost:3000` with [Vite HTTPS](../README.md#start-locally).

### Google

In Google Cloud configure the consent audience and test users if needed. Create a **Web application** OAuth client. Add `https://reader.example.org` as an **Authorized JavaScript origin** (no path). Copy only the client ID. Google Identity Services renders the sign-in button and returns a signed ID token through a popup; no redirect URI or Google API permission is needed.

### Microsoft Entra

Create two **single-tenant** app registrations in the same directory. This integration targets work or school accounts in that tenant, not personal Microsoft accounts.

1. **API:** Under Expose an API, set the application ID URI to `api://<API_APPLICATION_ID>` and add the delegated scope `access_as_user`. In the manifest set `api.requestedAccessTokenVersion` to `2`. The API needs no redirect URI.
2. **SPA:** Under Authentication add the **Single-page application** platform with the exact redirect `https://reader.example.org/microsoft.html`. Leave implicit grants off. Under API permissions add the delegated `access_as_user` permission from the API registration. Grant consent as required by your tenant. No Graph permission is needed.
3. Copy the directory ID and both application (client) IDs, not object IDs. MSAL uses a popup with authorization code + PKCE. Serve the bundled `microsoft.html` callback as a static file, not the SPA fallback.

### Server configuration

Use API environment variables, .NET user secrets (`:` in place of `__`), or the root-only [systemd environment file](systemd.md). Omit unused providers entirely. The client IDs and tenant ID are public; the setup code is private. Restart the API after configuration changes.

```dotenv
Authentication__PublicOrigin=https://reader.example.org
Authentication__SetupCode=REPLACE_WITH_RANDOM_CODE
Authentication__RegistrationMode=InviteOnly
Authentication__Google__ClientId=GOOGLE_CLIENT_ID
Authentication__Microsoft__TenantId=DIRECTORY_GUID
Authentication__Microsoft__ClientId=SPA_APPLICATION_ID
Authentication__Microsoft__ApiClientId=API_APPLICATION_ID
```

Changing a registration may change the user's subject. Link and verify a backup login before switching.

## First administrator and access

1. Generate a private random setup code (e.g. `openssl rand -hex 32`, minimum 32 characters), set `Authentication__SetupCode`, then start or restart the API. With no administrator, all registration modes require this code. There is no default administrator.
2. Enter the code in the sign-in form and choose a provider. The first successful setup creates the administrator. Remove the code from configuration and restart. Later logins need no code.
3. Use **Settings → Account → Manage access**. Administrators manage membership, not other people's feeds. Verify a person's identity separately before approving or promoting them; displayed profile information is not proof of identity.

| Registration mode | New accounts after setup |
| --- | --- |
| `InviteOnly` (default) | Create an invitation and privately send its bearer code. Whoever redeems it first gets access. Single use; expires in 24 hours. |
| `ApprovalRequired` | New users remain pending until activated by an administrator, then sign in again. |
| `Open` | Anyone authenticated by a configured provider can create an account. Consider resource limits before enabling. |
| `Disabled` | Existing accounts only. |

Suspension and role changes invalidate existing sessions. An administrator cannot edit their own access. Keep a second administrator or a backup login for recovery. Signing out ends the local browser session, not the Google or Microsoft session.

## Link and verify

Sign in, add a feed, then choose **Settings → Account → Link** for a second provider. Complete the provider sign-in in the same browser session. Sign out and use the other login; confirm the same feed and reading state appear. Matching emails never merge accounts. A login owned by another user cannot be linked. Unlinking requires another configured login and signs out all sessions. Verify the replacement works before unlinking or removing a provider.

Test a second user in a private window: check invitation redemption, separate subscriptions, approval and suspension. Automated tests use simulated OIDC responses, not live registrations.

## Security and provider extensions

The browser posts the provider proof to the API once. The API validates signatures using discovery keys, issuer, audience, lifetime and a single-use ID-token nonce. Microsoft also requires a v2 delegated access token for the API, issued to the configured SPA with the expected scope, tenant and matching user object ID. Tokens aren't saved in the database or session cookie. The local session uses a secure HttpOnly cookie (12 hours, non-sliding).

`/api/auth/session` returns public provider settings and an antiforgery token. Reader writes require `X-CSRF`. Only webhook delivery accepts a feed-specific key instead, either via `POST /api/webhooks/{id}/{key}` or a Bearer header on `POST /api/webhooks/{id}`; it cannot read data or manage subscriptions. Keep webhook URLs, Authorization headers and key issuance responses out of logs. Challenges are bound to that token, provider and local session. They expire after 15 minutes or a server restart; reload to retry. Run one API instance. Serve UI and API at one HTTPS origin. Keep the HTTP listener private behind the TLS proxy, restrict accepted hosts and avoid logging authentication bodies. Persist the ASP.NET data protection key ring across releases (`Authentication__KeyDirectory`); restrict access to the service account. Losing keys invalidates cookies.

To add a provider, implement `IIdentityProvider` in `syndicator-backend/Auth/Providers` and register it in `ReaderAuthentication`. Expose only public browser settings. Return a `Profile` only after validating the proof and binding it to the challenge. Add a `ProviderProps` component under `syndicator-frontend/src/auth` and register the same stable ID in `SignInButton`. Test signed proofs and failure cases in `AuthenticationTests` and mock the browser SDK in `browser/reader.cjs`. Admission, linking, roles and cookie issuance stay in the shared backend.
