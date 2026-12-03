using Hostpanel.Sdk.Plugins.Enums;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Domain;

/// <summary>
/// How the names of an order are validated: the method, the names and the request token. It is kept in the plugin store
/// when an order is placed or reissued, because CollectSSL does not repeat the token and the client needs it to publish
/// the file or the record. It holds no CSR and no approver address.
/// </summary>
/// <param name="Method">The validation method of every name of the order.</param>
/// <param name="Domains">The names of the order, the common name first, lower case.</param>
/// <param name="Token">The request token of the CSR and the unique value.</param>
public sealed record SectigoDcvPlan(CertificateDcvMethod Method, IReadOnlyList<string> Domains, SectigoDcvToken Token);
