# Phase 5 — Passkey-based local accounts (planned)

**Goal:** a self-hoster can install Syndicator and register the first administrator without Google, Microsoft, email delivery or passwords. Existing OIDC users can add passkeys to the same local account. No second ownership model, external service or database server.

## 1. Establish the relying party and storage

- [ ] Evaluate ASP.NET Core Identity passkey support with a SQLite store against the existing `Account` model. Use a maintained WebAuthn implementation, not custom verification code.
- [ ] Require a configured HTTPS origin and stable relying party ID. Document localhost testing, reverse proxies and the effect of a domain change. Never derive trust from incoming host headers.
- [ ] Add an additive migration for unique credential IDs, account references, public credential data, user handles, device labels and usage metadata. No private keys. Keep OIDC-only installations unchanged behind a feature flag.

## 2. Registration and sign-in

- [ ] Extract shared admission and session issuance from OIDC. Apply the same first-admin code, invitation transaction, approval, suspension, local roles, ownership filters and cookie policies to both paths.
- [ ] Add protected registration and assertion start/finish endpoints. Use short-lived, single-use, ceremony-specific challenges bound to the browser and intended account. Require user verification and support discoverable credentials. Rate-limit attempts and avoid disclosing account existence.
- [ ] Offer **Create account with a passkey** and **Sign in with a passkey** on supported browsers. Explain cancellation and unsupported devices. Do not require an email or match accounts by email.

## 3. Management and recovery

- [ ] Require recent authentication to add, rename or revoke credentials. Support multiple devices, display last use and prevent removal of the last usable sign-in method across OIDC and passkeys.
- [ ] Encourage a second passkey; design single-use hashed recovery codes and an audited, host-local administrator recovery procedure. Revoke sessions after recovery. Do not ship passkey-only mode before recovery is tested.

## 4. Release gates

- [ ] Test fresh passkey-only setup, OIDC coexistence, duplicate credentials, expired or reused challenges, wrong origin, denied verification, cancellation, approval and suspension with a virtual authenticator and disposable SQLite.
- [ ] Verify two owners remain isolated after login changes. Test real platform and roaming authenticators on desktop and mobile, backup/restore, and recovery without an external provider.
- [ ] Document HTTPS and domain prerequisites in the installer. Before disabling the feature or rolling back, verify every affected account has another working login; retain credential records and backups.
