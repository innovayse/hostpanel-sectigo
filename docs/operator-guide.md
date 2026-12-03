# Sectigo certificates: operator guide

This page is for the operator of a Hostpanel installation who sells Sectigo TLS certificates with the Sectigo plugin.

> **Tested against the Sectigo test environment: no.** The plugin has been tested only against a fake written from
> Sectigo's reseller API documentation. Place your first orders with the **Test orders** setting on.

## What you need

- A Sectigo **reseller** account (Sectigo partner programme) with API access and a prepaid balance. A Sectigo Certificate
  Manager (SCM) enterprise account does not work with this plugin.
- The account's API login name and password.
- If the account limits API access to listed IP addresses, the public address of your Hostpanel server on that list.

## Set it up

1. Install the plugin from the marketplace and enable it.
2. Add a server for the plugin's module `sectigo`:
   - Host name: `secure.trust-provider.com` (no other host is accepted)
   - Port: empty or `443`; SSL: on
   - User name: the reseller **login name**
   - API token: the reseller **password**
   Hostpanel stores the password encrypted. The plugin sends it only to `secure.trust-provider.com` and never logs it.
3. Use **Test connection**. "Authentication failed" means the login name or password is wrong, the account is locked or
   the server's address is not allowed.
4. Optional: switch on **Test orders** in the plugin settings while you try the setup. Test orders are processed by
   Sectigo but not billed, and their certificates are not trusted. Switch it off for real sales.
5. Create certificate products from the plugin's product list. The list shows the DV, OV and EV products of your account
   with your reseller cost of the shortest term.

## What your clients do

- They create a private key and a CSR on their own server and paste **only the CSR**. A text that contains a private key is
  refused; the plugin never accepts or stores one.
- They choose how to prove control of the domain:
  - **HTTP file**: publish a file at `http://<domain>/.well-known/pki-validation/<name>.txt` with the content shown.
    Not available for wildcard certificates.
  - **DNS CNAME**: create the CNAME record shown.
  - **E-mail**: approve the mail Sectigo sends to the approver address chosen for each name. Sectigo is phasing out
    e-mail validation; prefer HTTP or DNS CNAME.
  - **DNS TXT** is not offered by this plugin: Sectigo's TXT value cannot be read back through its reseller API.
- The service page shows each step and whether Sectigo has seen it. Once issued, the certificate and its chain can be
  downloaded.

## Ending a service

- An order that is not issued yet is **cancelled**: Sectigo rejects it and the plugin asks for a refund. Sectigo refunds
  only within its refund period; a refused refund is written to the log with its error code.
- An issued certificate is **revoked** only when you allow revocation on termination. Revocation cannot be undone.

## When something goes wrong

- If Sectigo cannot be reached, answers an internal error or reaches its call limit, the operation is retried later and
  the service stays pending. It is never shown as issued by mistake.
- Log lines name the Sectigo order number and Sectigo's numeric error code, never Sectigo's message, a CSR, an address or
  the password. Look the code up in Sectigo's reseller API documentation (<https://docs.sectigo.com/sps/home/>).
- Retrying an order never buys a second certificate: the plugin sends your service reference as Sectigo's foreign order
  number and finds the earlier order by it.
