# Hostpanel Sectigo plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/)

A certificate plugin for [Hostpanel](https://github.com/innovayse/hostpanel) that sells Sectigo TLS certificates through
a Sectigo reseller account. It is owned and published by Innovayse. It is an external plugin: a separate .NET class
library that references only the published `Hostpanel.Sdk` package and implements `IProvisioningCertificatePlugin`.

- Plugin id: `sectigo`, type `Provisioning`, capabilities `certificate` and `certificateRevoke`, server module
  `sectigo`, manifest version 2.
- SDK: `Hostpanel.Sdk` **3.19.0**, pinned in `Directory.Packages.props`. **3.19.0 is the next SDK release and is not on
  nuget.org yet**: until it is, build against a packed build of the SDK branch `release/3.19.0` through the local feed in
  `nuget.config`. If that release gets another number, the pin, `minHostVersion` and the changelog move together.
- Minimum host version: `0.12.0`, the first Hostpanel release that ships SDK 3.19.0 and calls the certificate contract.
- Target: `net8.0`.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## Which Sectigo API, and why

Sectigo offers two APIs that can issue certificates:

| | Sectigo Certificate Manager (SCM) REST API | Sectigo reseller (partner) API |
|---|---|---|
| Meant for | an enterprise managing its own certificates | a partner who resells certificates to its customers |
| Address | `https://cert-manager.com/api/…` or a tenant host | `https://secure.trust-provider.com/products/…` |
| Authentication | `login`, `password` and `customerUri` headers (or OAuth client credentials) | `loginName` and `loginPassword` form fields |
| Billing | the enterprise's SCM contract; no per order price | each order is debited from the reseller account at the reseller's price band |
| Product list with prices | no | `getAvailableProducts` |
| Reseller order reference | no | `foreignOrderNumber`, kept unique with `checkFONIsUnique=Y`, searchable in `WebHostReport` |
| Refund | no | `AutoRefund` |

A hosting company sells certificates to its clients at its own prices, out of a prepaid reseller balance, and needs the
price list and a reference it can find an order by. That is the reseller API. SCM is an enterprise certificate lifecycle
tool: its accounts belong to one organization, it has no reseller price list and no order reference of a reseller, and
Sectigo sells it on a separate enterprise contract. **This plugin therefore uses the reseller API**, documented at
<https://docs.sectigo.com/sps/home/>, not the SCM API the issue named (see "Changes to the issue" in the report of this
change).

## What it does

One plugin instance serves every reseller account. The host sends the server record with each call. The provisioning
reference of a certificate service is Sectigo's order number.

| Host operation | Sectigo call | Notes |
|---|---|---|
| List products | `!getAvailableProducts` | JSON. Only products whose `productType` is `DV`, `OV` or `EV` and that have a documented term (30, 90, 365, 730, 1095, 1461 or 1826 days) are listed. More than one seat is multi-domain; a name with `Wildcard` is a wildcard. `MaxSans` is the largest `maxSeats`. The cost is the price of the shortest term at its smallest seat count, in `pricingBandCurrency`. |
| Order | `!WebHostReport` (by `foreignOrderNumber`), then `!AutoApplyOrder` | See Idempotency. `product` is the product id, `days` the term, `csr` the checked CSR, `serverSoftware=-1`, `isCustomerValidated=N`. One name (or one name and its `www` counterpart) goes as `commonName` and `dcvMethod`; several names go as `domainNames`, `primaryDomainName` and the token `ALLHTTPCSRHASH` or `ALLCNAMECSRHASH` in `dcvEmailAddresses`. An OV or EV order sends `organizationName`, `streetAddress1`, `localityName`, `stateOrProvinceName`, `postalCode`, `countryName` and the applicant representative (`appRepEmailAddress`, `appRepForename`, `appRepSurname`, `appRepTelephone`). Status code 1 (awaiting payment) is answered `Pending`, 0 `Validating`. |
| Find order | `!WebHostReport` by `foreignOrderNumber` | The vendor reference search: no record of the plugin is needed to find an order. |
| Status | `download/CollectSSL` (`queryType=0`, `showStatusDetails=Y`, `showValidityPeriod=Y`), `!GetMDCDomainDetails` for a multi-domain order being validated | 2 and 1 are `Issued` (`Expired` after `notAfter`), 0 `Validating`, -22 `Pending`, -20 `Rejected` (or `Cancelled` when the plugin cancelled it), -21 `Revoked`. Any other code is checked with `!WebHostReport` by `orderNumber`: no such order is `NotFound`, anything else is thrown. |
| Validation steps | from the plugin store and CollectSSL | One step per name. HTTP: `http://<domain>/.well-known/pki-validation/<MD5>.txt` holding the SHA-256, `sectigo.com` and the unique value, one per line. CNAME: `_<md5>.<domain>` pointing to `<sha-256 first half>.<sha-256 second half>.<unique value>.sectigo.com`. Both hashes are of the DER CSR. A step is passed when CollectSSL's `dcvStatus` (single name) or GetMDCDomainDetails' `dcvStatus` `Validated` (multi-domain) says so. |
| Download | `download/CollectSSL` (`queryType=1`, `responseType=3`, `responseEncoding=0`) | The leaf (`certificate`) and the chain (`caCertificate`, repeated) as PEM, the chain ordered from the leaf's issuer upwards. Serial number and validity are read from the certificate. An order that is not issued is refused `NotIssuedYet`. |
| Reissue | `!AutoReplaceSSL` | Only for an issued order. New CSR, names, method and a new random unique value. `-26` (being issued) is `NotIssuedYet`. |
| Renew | as Order | The reseller API renews by placing a new order; the new order is keyed by the new service reference. |
| Cancel | `!AutoRevokeSSL`, then `!AutoRefund` (`refundReasonCode=11`) | Only for an order that is not issued: Sectigo marks it rejected. An issued certificate is refused (`Other`) and the host decides whether to revoke. A refund Sectigo refuses (outside its refund period) is logged with its code and the cancel stands. |
| Revoke | `!AutoRevokeSSL` (`codeReason=5`, cessation of operation) | Only for an issued certificate; anything else is refused `NotIssuedYet`, because the same call would reject an order. `-21` is `AlreadyApplied`. |
| Test connection | `!WebHostReport` of one result, statuses only | `-16` is `AuthenticationFailed`; anything that cannot be read is `Unreachable`. Never throws. |

All calls go through the host's `IPanelTransport`; the plugin never creates its own `HttpClient`.

### Idempotency

Buying cannot be undone. The host's service reference becomes the foreign order number (as it is, or its SHA-256 when it
is longer than 64 characters or has a character other than letters, digits, `.`, `-` and `_`). Before every order the
plugin asks `WebHostReport` for an order under it and answers one it finds with `AlreadyApplied`. The order is sent with
`checkFONIsUnique=Y`, so Sectigo itself refuses a second order under the same reference, and after any failed order the
report is asked again before anything is called a refusal. The unique value of the validation token is derived from the
reference too, so a retry sends exactly what the first attempt sent and the token the client was shown is right.

### Fail closed

Every answer is decided from Sectigo's numeric status code; the message is never read, returned or logged. A call limit
(-42), an internal error (-14, -110 to -113, -119), a request Sectigo calls malformed (-1, -2, -3, -17), an HTTP status
other than 200, a redirect, an answer that is not the call's shape, larger than 2 MiB or slower than 60 seconds, and a
service that cannot be reached are thrown as a `SectigoApiException` with a kind, so the host retries and a service stays
pending; it is never reported as issued. An order code the plugin does not know is thrown too, after the report found no
order under the reference.

### Keys and personal data

The plugin never accepts a private key: a CSR text that contains `PRIVATE KEY` is refused with `CsrInvalid` before
anything is stored or sent, as is a text that is not exactly one PEM certificate request whose signature verifies. The
CSR, the approver address and the organization contact are never logged and print masked. The plugin store holds, per open
order, the validation method, the names and the two hashes and the unique value of the token: nothing that identifies a
person beyond the names on the certificate. The record is removed once the order has a certificate.

## Credentials

The host server record supplies the **host name** `secure.trust-provider.com` (no other host is accepted), SSL on, the
port empty or 443, the **user name** (the reseller account's `loginName`) and the **API token** (its `loginPassword`). The
host stores the server record encrypted; the plugin sends the password only in the POST body to that one host. If the
account limits API access to listed addresses, the address of the Hostpanel server has to be among them.

## Settings

| Key | Meaning |
|---|---|
| `testOrders` | Boolean. When on, every order is sent with `test=Y`: Sectigo processes it but does not bill it, and the certificate is not trusted. Off by default. |

## Behaviour to know

- **E-mail validation** needs an approver address for every name (`CertificateDcvChoice.ApproverEmailFor`); a multi-domain
  order sends them per name in `dcvEmailAddresses`, in the order of `domainNames`. Sectigo announces that e-mail
  validation is being deprecated by the industry; HTTP and CNAME validation are preferred.
- **DNS TXT validation is refused** with `DcvMethodNotAllowed`. Sectigo supports it (`DNSTXT_RANDOM_VALUE`), but the TXT
  value is a random value Sectigo issues, and the reseller API documentation names no call that returns it, so the plugin
  could not show the client what to publish.
- **Applicant names**: the host's given and family name are sent as `appRepForename` and `appRepSurname`; without them the
  full contact name is split at its last word. The organization division is not sent: AutoApplyOrder documents no
  organizational unit field, and the CA/Browser Forum no longer allows the OU in certificates.
- **HTTP validation is refused for a wildcard name**, which the industry rules do not allow.
- **The approver address is not kept**, so an e-mail step shows no address.
- **A reissue's steps can disappear early.** CollectSSL may go on answering the old certificate while the reissue is
  being validated; the plugin then reads the order as issued and drops the stored plan, and the steps fall back to one
  summary step. The reissue itself is not affected.
- **Plugin store quota.** The host's plugin store holds at most 1000 keys. The plugin uses one per open order and removes
  it once the order has a certificate.
- **Renewals** are new orders. The AutoApplyOrder documentation names no parameter that links a new order to the one it
  renews, so none is sent; whether Sectigo carries remaining validity over has to be checked with Sectigo.
- **Sectigo asks not to call CollectSSL concurrently** for one account. The host's own polling decides the rate.

## Assumptions to verify against a real account

The tests run against a fake written from the reseller API documentation at <https://docs.sectigo.com/sps/> as read on
2026-12-02, not against Sectigo. The plugin was **not tested against the Sectigo test environment**. These points have to
be checked before the first release:

- The product id of `getAvailableProducts` (`productID`) is the code AutoApplyOrder takes as `product`.
- Every form call answers HTTP 200, also for an error code, and a refused login is `-16` (getAvailableProducts: 401/403).
- `WebHostReport` without `notBefore`/`notAfter` searches every order of the account, its results are numbered from 1
  and a search by `foreignOrderNumber` repeats `X_foreignOrderNumber`.
- `checkFONIsUnique=Y` refuses a repeated foreign order number with a negative code (the documentation names none).
- CollectSSL answers a number the account does not hold with a negative code (probably `-4`), which the plugin checks with
  `WebHostReport` by `orderNumber`.
- `dcvStatus` is in CollectSSL's URL encoded answer with `showStatusDetails=Y`, and `notAfter` with `showValidityPeriod=Y`.
- `certificate` and `caCertificate` are base64 DER (possibly with line breaks) after URL decoding.
- The MD5 file name and the SHA-256 of HTTP and CNAME validation are both taken over the DER CSR (the documentation states
  it for the SHA-256 only).
- `GetMDCDomainDetails` lists the names of a multi-domain order as `X_domainName`, `X_dcvMethod`, `X_dcvStatus` with
  `Validated` for a validated name.
- `AutoRevokeSSL` on an order that is not issued rejects it and answers `0`; a second call answers `-20`.
- `AutoRefund` answers plain text with the status code on the first line and takes no `responseFormat`.
- `test=Y` places an order that is processed but not billed.

## Development

```bash
dotnet build -p:NuGetAudit=false
dotnet test --no-build
```

Build and test only inside the development container. Read `rules/` before changing anything. Releases are described in
`rules/plugin.md`.

## Marketplace listing

The cover and three screenshots are in `screenshots/` (1600 by 1000, WebP) and ship in the package; their editable SVG
sources are in `design/`. They are mock-ups of this plugin's own Hostpanel screens with generic example data.

## Brand assets

The plugin icon (`src/Innovayse.Hostpanel.Plugins.Sectigo/assets/icon.png`), the cover and the screenshots show the
official Sectigo logo, unaltered: the official Sectigo mark as the vendor publishes it on its own site, `apple-touch-icon.png` (180 by 180 pixels, from <https://www.sectigo.com>; the same artwork as the "favicon block color" mark on the Sectigo Brand Center, <https://sectigo.com/partner-resources/primary-assets/sectigo-logos>, which is not square), <https://www.sectigo.com/favicons/apple-touch-icon.png>.
The icon is that file byte for byte, and the design sources in `design/` embed the same bytes inside a tile that only
sets position and size. `BrandAssetsTests` pins the SHA-256 of the file and checks the embedded copies and the WebP
limits. Sectigo name and logo belong to Sectigo Limited; they are used here only to identify the service this plugin connects to and are not licensed under
this repository's license.
