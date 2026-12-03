# The plugin

> **Required:** every member documented, every block braced, every change tested.
> [documentation.md](documentation.md) · [code-style.md](code-style.md) · [testing.md](testing.md)

This repository holds one Hostpanel provisioning plugin for Sectigo TLS certificates, published by Innovayse. The plugin
contract is the `Hostpanel.Sdk` NuGet package, pinned to one released version in `Directory.Packages.props`. Move the pin
deliberately, with a `CHANGELOG.md` entry.

## Layout

```
src/Innovayse.Hostpanel.Plugins.Sectigo/
  plugin.json                  the manifest the host reads
  Domain/                      pure rules and value types: status codes, refusals, terms, names, CSR, validation token, catalogue, statuses, steps
    Enums/                     the enums, with explicit values
    Exceptions/                the one exception for an answer that leaves the outcome unknown
  Application/                 the entry point (SectigoProvisioningProvider) and the behaviour it orchestrates
    Interfaces/                ports: the calls to the reseller API (ISectigoApi) and the order records (ISectigoOrders)
  Infrastructure/              everything that touches the outside world
    Configuration/             the endpoint and login, paths, field names, operation labels and read limits
    Dtos/                      the JSON shapes of getAvailableProducts, mapped to Domain types before they leave
    Storage/                   the records of open orders in the host's plugin store
tests/Innovayse.Hostpanel.Plugins.Sectigo.Tests/   mirrors src/, plus Architecture/ and Support/
```

Dependencies point inward only: Infrastructure may use Application and Domain, Application may use Domain, Domain uses
nothing of ours. The entry point is the one Application class allowed to build the Infrastructure client, because the host
creates the plugin and the plugin has to compose itself. `Architecture/LayerDependencyTests` enforces this.

## The manifest (`plugin.json`)

- `id` is the plugin id: lower case, digits and single hyphens, never changed after release.
- `author` is `Innovayse`. `type` is `Provisioning`. `capabilities` lists `certificate` and `certificateRevoke`
  (AutoRevokeSSL revokes an issued certificate). `serverModules` lists `sectigo`. `minHostVersion` is 0.12.0, the first host that ships SDK 3.19.0.
- `entryPoint` is the full name of the provider class and must be updated if the class moves.
- `version` equals `<Version>` in the project file and the release tag, without the `v`.

## What a plugin may and may not do

- **Never carry the host's assemblies.** The SDK is referenced with `ExcludeAssets="runtime"`: the host already loads it.
- **Reach Sectigo only through `IPanelTransport`.** The plugin never creates its own `HttpClient`.
- **The login goes only to the API's own host and port**, `secure.trust-provider.com` on 443, in a POST body. A server
  record that names another host or port, or is saved without SSL, gets no endpoint. An answer from another address and a
  redirect are thrown.
- **A transport fault is wrapped, never passed on.** Every fault of `PluginHttp` becomes a `SectigoApiException` with a
  kind and without the inner exception, because the message of a fault names the host and the port.
- **Decide from the numeric status code only.** Sectigo's `errorMessage` is never read, returned or logged.
- **Never accept a private key.** A CSR text with `PRIVATE KEY` in it is refused before anything is stored or sent.
- **Never log the CSR, an approver address, an organization contact, the password or a response body.** Records that
  carry them override `ToString`.
- **An order is never bought twice.** It is looked up by its foreign order number before it is sent and after it failed,
  and sent with `checkFONIsUnique=Y`.
- **An unknown outcome is thrown**, never reported as issued or refused: a call limit, an internal error, an unknown code,
  a service that cannot be reached.
- **Revoke never rejects, cancel never revokes.** The state is read before AutoRevokeSSL is sent.
- **Every read of an answer is bounded** by a size and a deadline.
- **Time is the injected `TimeProvider`.**
- **A vendor word is read by its exact name** (a `switch` on constants), never with `Enum.TryParse`.
- **No external product names, internal system names or real account data** in code, comments, fixtures or documentation.

## Signing and release

An uploaded package carries a detached Ed25519 signature, `plugin.sig`, at its root, made by the release workflow in the
protected `release` environment. The private key never enters this repository.

1. Bump `<Version>` in the project file, `version` in `plugin.json`, and add a `CHANGELOG.md` section headed `## [X.Y.Z]`
   with at least 10 characters of notes.
2. Merge to `main`; `ci.yml` must be green.
3. Push the tag `vX.Y.Z`. `release.yml` verifies the versions, builds and tests, then stops at the `release` environment,
   signs the package and uploads it to the plugin marketplace.
