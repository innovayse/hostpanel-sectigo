# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.0.0] - Unreleased

This release is built on Hostpanel SDK 3.19.0, which ships the certificate contract, so the minimum Hostpanel version is
0.12.0.

### Added

- Sectigo TLS certificates through the Sectigo reseller API (`secure.trust-provider.com`), as the `certificate`
  capability: the product and price list of the reseller account, order with a CSR and domain validation by e-mail, HTTP
  file or DNS CNAME (DNS TXT is refused: Sectigo's random TXT value cannot be read back through the API), the order found again by the host's service reference, status with one validation step per name and
  what to publish for it, download of the certificate and its chain, reissue, renew (a new order), cancel with a refund
  request, and revoke (declared as `certificateRevoke`).
- An order is keyed on the host's service reference: it is sent as the foreign order number with `checkFONIsUnique=Y` and
  looked up in WebHostReport before every order and after every failed one, so a retry never buys twice.
  When Sectigo refuses a repeated reference and its report does not show the order yet, the call throws (outcome unknown)
  instead of refusing, so the host retries and finds the order.
- A CSR that holds a private key, or that is not one valid PEM certificate request, is refused before anything is stored or
  sent. The CSR, the approver address, the organization contact and the password are never logged.
- An answer that leaves the outcome unknown (a call limit, an internal error, an unknown code, a service that cannot be
  reached) is thrown, so a service stays pending and is never reported as issued.
- The `testOrders` setting sends every order as a Sectigo test order.
- A revoke of an expired certificate is refused (`Other`) without a call to Sectigo: an expired certificate is no longer
  trusted, so there is nothing to revoke.
- The validation plan of a reissue is kept while Sectigo validates the new CSR (the order keeps reading as issued with its
  current certificate, and its steps show the reissue's validation with what to publish), and is removed once Sectigo
  reports that validation complete.
