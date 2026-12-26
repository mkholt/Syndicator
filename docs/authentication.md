# Sign in to Syndicator

Use a fresh database. The initial SQLite schema includes accounts, external identities and invitations. User data belongs to a local GUID. External logins are identified by the validated `(issuer, subject)` pair, never by email, name or directory roles.

## Configure the API

Choose one or both providers. Use **web application** registrations (confidential clients), not SPA registrations. Use a separate client for development. For each provider, register the exact redirect URI below, substituting your public origin. For local development replace `https://reader.example.org` with `https://localhost:3000` and [enable Vite HTTPS](../README.md#start-locally).

| Provider | Configuration | Redirect URI |
| --- | --- | --- |
| Google | In Google Cloud configure the OAuth consent audience and test users if applicable. Create a Web application OAuth client. | `https://reader.example.org/api/auth/callback/Google` |
| Microsoft | In Entra App registrations create a single-tenant app. Add a Web redirect URI and create a client secret. Use the secret **value**, application ID and directory tenant GUID. No app roles or custom API scopes. | `https://reader.example.org/api/auth/callback/Microsoft` |

Use API environment variables, .NET user secrets (`:` instead of `__`), or the root-only [systemd environment file](systemd.md). Replace placeholders; omit unused provider blocks entirely. Do not put credentials in Vite, the repository or installer arguments.

```dotenv
Authentication__PublicOrigin=https://reader.example.org
Authentication__SetupCode=REPLACE_WITH_RANDOM_CODE
Authentication__RegistrationMode=InviteOnly
Authentication__Providers__Google__Authority=https://accounts.google.com
Authentication__Providers__Google__ClientId=GOOGLE_CLIENT_ID
Authentication__Providers__Google__ClientSecret=GOOGLE_CLIENT_SECRET
Authentication__Providers__Microsoft__Authority=https://login.microsoftonline.com/TENANT_GUID/v2.0
Authentication__Providers__Microsoft__ClientId=APPLICATION_ID
Authentication__Providers__Microsoft__ClientSecret=SECRET_VALUE
```

For personal Microsoft accounts use a registration allowing personal accounts and `https://login.microsoftonline.com/consumers/v2.0` instead. For both audiences use separate provider keys and callbacks. The implementation expects a concrete issuer, not the `common` or `organizations` multi-tenant issuer template. Keep issuer validation enabled.

For other OIDC providers, substitute a stable provider key (letters, digits, `_`, `-`) throughout, including the matching callback path. Supply an HTTPS discovery authority, client ID and secret. Optional `DisplayName` controls the button. Default scopes are `openid profile email`; additional scopes can be supplied via `Scopes__0`, etc. The provider must support authorization code with PKCE and query callbacks. Profile claims come from the ID token; name and email may be missing. Restart the API after configuration changes. Do not reuse keys for unrelated registrations. Changing issuer or client ID may change the subject; link a backup login before switching.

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

The browser receives a secure HttpOnly local session cookie (12 hours, non-sliding), not provider tokens. `/api/auth/session` supplies sign-in choices and an antiforgery token; writes require `X-CSRF` or the protected login form. Serve UI and API at one HTTPS origin. Keep the HTTP listener private behind the TLS proxy, restrict accepted hosts there, and avoid logging callback query strings. Persist the ASP.NET data protection key ring across releases (`Authentication__KeyDirectory`); restrict access to the service account. Losing keys invalidates cookies and in-progress sign-ins.
