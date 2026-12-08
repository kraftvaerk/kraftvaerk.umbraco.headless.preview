# Kraftvaerk.Umbraco.Headless.Preview

[![NuGet](https://img.shields.io/nuget/vpre/Kraftvaerk.Umbraco.Headless.Preview.svg)](https://www.nuget.org/packages/Kraftvaerk.Umbraco.Headless.Preview)
[![Umbraco Marketplace](https://img.shields.io/badge/umbraco-marketplace-3544b1)](https://marketplace.umbraco.com/package/kraftvaerk.umbraco.headless.preview)

**Preview support for headless Umbraco projects.**
This package replaces Umbraco's built-in preview (`/umbraco/preview`) with a secure iframe that points to your
configured frontend application. A short-lived handshake and a time-limited preview token let the frontend fetch
unpublished content from the Delivery API, without exposing a global preview key.

## Compatibility

| Umbraco      | .NET     | Package version  |
|--------------|----------|------------------|
| 19 (RC)      | .NET 11  | 1.3.0-rc.1 ✔     |
| 18           | .NET 10  | 1.3.0-rc.1 ✔     |
| 17 (LTS)     | .NET 10  | 1.3.0-rc.1 ✔ (17.5.0+), 1.1.x for 17.0–17.4 |
| 16           | .NET 9   | 1.1.x            |

One package covers all three: the `net10.0` asset targets Umbraco `[17.5.0, 19.0.0)`, the `net11.0` asset
targets Umbraco `[19.0.0-rc4, 20.0.0)`. While Umbraco 19 is in RC the package carries a prerelease suffix.

## Installation

```bash
dotnet add package Kraftvaerk.Umbraco.Headless.Preview --prerelease
```

The package registers itself through an Umbraco composer; no code changes are needed. Make sure the
Delivery API is enabled (`.AddDeliveryApi()` in `Program.cs`, `Umbraco:CMS:DeliveryApi:Enabled = true`).

## Quick start

1. Point the package at your frontend's preview entry point:

   ```json
   {
     "HeadlessPreview": {
       "Url": "http://localhost:3317/preview"
     }
   }
   ```

2. In the backoffice, open a document and click **Save and preview**. Instead of Umbraco's preview you get
   an iframe (with a desktop / tablet / phone toolbar) that loads:

   ```
   {HeadlessPreview:Url}?id={contentKey}&secret={secret}&uid={backofficeUserId}&culture={culture}&rand={guid}
   ```

   - `id` = Umbraco content key
   - `secret` = short-lived handshake token (valid for 1 minute, single use, tied to the backoffice user)
   - `uid` = current backoffice user id
   - `culture` = the culture being previewed (empty for invariant content)
   - `rand` = random Guid to defeat caching

3. Your frontend app **should** read the query parameters and call back to Umbraco:

   ```http
   GET /api/custompreviewapi/check?key={secret}&id={uid}
   ```

   If the secret is valid, the API responds `200 OK` with a new preview key (a JSON string Guid),
   otherwise `401 Unauthorized`. Your frontend app **should** store this key (e.g. in a cookie).

4. When requesting content from the Delivery API in preview mode, your frontend app **should** send:

   ```http
   GET /umbraco/delivery/api/v2/content/item/{id}
   Api-Key: <your-delivery-key>
   Preview: true
   X-UMB-PREVIEW: <key-from-check>
   ```

5. On the Umbraco side, the package replaces the Delivery API's `IRequestMemberAccessService`: a preview
   request carrying `X-UMB-PREVIEW` is only served when the key is valid (otherwise `403`). Requests without the
   header follow Umbraco's normal public access (member) rules.

A complete, runnable frontend is included in [`example-frontend`](example-frontend) (Node + Vite):

```bash
cd example-frontend
npm install
npm run dev      # http://localhost:3317/preview, proxies /umbraco/* to http://localhost:54317
```

Its defaults (see `example-frontend/.env.example`) match the `sites/v17` dev site; the Delivery API key is
`local-preview-api-key`.

## Configuration

| Key                     | Default | Description |
|-------------------------|---------|-------------|
| `HeadlessPreview:Url`   | –       | Absolute `http`/`https` URL of the frontend preview entry point. An existing query string is kept. If it is missing or invalid the preview page shows a configuration message instead of the iframe. |

Related Umbraco settings: `Umbraco:CMS:DeliveryApi:Enabled` must be `true`; with
`Umbraco:CMS:DeliveryApi:PublicAccess = false` the frontend also needs the `Api-Key` header.

Token lifetimes: handshake secret 1 minute (single use), preview keys 1 hour. Preview keys are single use too:
a key is consumed by the first Delivery API request that uses it (all items in that request, including
expanded pickers, are covered), so exchange a new secret per preview session.

## Extending / API

| Type | Purpose |
|------|---------|
| `IPreviewTokenStore` | Issues/validates handshake secrets and preview keys. The default `MemoryCachePreviewTokenStore` is in-process; register your own implementation (e.g. backed by a distributed cache for load-balanced backoffice/delivery servers) in a composer marked `[ComposeBefore(typeof(kraftvaerk.umbraco.headless.preview.Backend.Composers.Delivery))]`; the default is registered with `TryAdd`. |
| `PreviewUrlBuilder` | Builds the iframe URL (`id`, `secret`, `uid`, `culture`, `rand`). |
| `HeadlessPreviewOptions` | Typed options for the `HeadlessPreview` section. |
| `PreviewAccessChecker` | The `IRequestMemberAccessService` replacement. |

Endpoints:

| Route | Description |
|-------|-------------|
| `GET /umbraco/preview?id={key}&culture={culture}` | Preview page (requires a backoffice session; otherwise a 401 page with a link to the backoffice). |
| `GET /api/custompreviewapi/check?key={secret}&id={uid}` | Handshake: secret → preview key. |

## Security

- Secrets are short-lived, single use and tied to the initiating backoffice user.
- Preview keys are valid for one Delivery API request and expire after a limited TTL.
- All access is validated server-side before unpublished content is returned.
- Query values are URL-encoded and the iframe URL is HTML-encoded.

## Development

```bash
git clone https://github.com/kraftvaerk/kraftvaerk.umbraco.headless.preview
cd kraftvaerk.umbraco.headless.preview
./build.ps1 verify     # build -> unit tests (17/18/19) -> pack -> Playwright e2e on 17/18/19 against the nupkg
```

Requirements: .NET 11 SDK (see `global.json`; it also builds the `net10.0` target) and Node.js 20+ for the example
frontend and Playwright. `build.ps1` runs on Windows PowerShell 5.1 and PowerShell 7.

| Command | What it does |
|---------|--------------|
| `./build.ps1 build` | `dotnet build -c Release` of the package (net10.0 + net11.0), tests and sites |
| `./build.ps1 test` | unit tests on net10.0 @ Umbraco 17.8.3, net10.0 @ 18.3.3 and net11.0 @ 19.0.0-rc4 |
| `./build.ps1 pack` | pack to `artifacts/nupkg` and validate the nupkg (TFMs, dependency ranges, README, icon) |
| `./build.ps1 run -Umbraco 17\|18\|19 [-Package]` | run a site and its example frontend (`-Package`: against the packed nupkg) |
| `./build.ps1 e2e [-Umbraco 17,18,19] [-Package:$false]` | start site + frontend, run Playwright, stop; defaults to the packed nupkg |
| `./build.ps1 verify` | everything above; summary in `artifacts/verify-summary.md` |
| `./build.ps1 clean-sites` | delete the site databases so the next run reinstalls and re-imports uSync |

Dev sites (SQLite, unattended install, seeded by uSync from `sites/uSync`; log in with
**admin@example.com / 1234567890**):

| Site | Umbraco | .NET | Backoffice | HTTP | Example frontend |
|------|---------|------|------------|------|------------------|
| `sites/v17` | 17.8.3 | net10.0 | https://localhost:44317/umbraco | http://localhost:54317 | http://localhost:3317/preview |
| `sites/v18` | 18.3.3 | net10.0 | https://localhost:44318/umbraco | http://localhost:54318 | http://localhost:3318/preview |
| `sites/v19` | 19.0.0-rc4 | net11.0 | https://localhost:44319/umbraco | http://localhost:54319 | http://localhost:3319/preview |

The sites reference `src/` by default; build them with `-p:UseLocalPackage=true` to consume the packed
nupkg from `artifacts/nupkg` instead (that is what `e2e`/`verify` do).

E2E tests live in `tests/e2e` (Playwright, Chromium). To run them against an already running site:

```bash
cd tests/e2e
npm ci && npx playwright install chromium
UMBRACO_URL=https://localhost:44319 FRONTEND_URL=http://localhost:3319 npx playwright test
```

## Changelog

See [CHANGELOG.md](CHANGELOG.md).

## License

[MIT](LICENSE)
