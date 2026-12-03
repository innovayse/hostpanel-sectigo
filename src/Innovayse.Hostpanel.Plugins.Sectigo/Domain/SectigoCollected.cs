namespace Innovayse.Hostpanel.Plugins.Sectigo.Domain;

/// <summary>
/// What CollectSSL answered for an order whose status code is zero or above.
/// </summary>
/// <param name="Certificate">The end entity certificate as base64 DER, or <see langword="null"/> when it was not asked for or is not ready.</param>
/// <param name="CaCertificates">The CA certificates as base64 DER, in the order Sectigo sent them; empty when none came.</param>
/// <param name="DcvStatus">
/// The <c>dcvStatus</c> of the order: -1 not required, 0 not completed, 1 completed, 2 in progress; or
/// <see langword="null"/> when Sectigo did not send it.
/// </param>
/// <param name="NotAfter">The end of the certificate's validity, or <see langword="null"/> before issuance.</param>
public sealed record SectigoCollected(string? Certificate, IReadOnlyList<string> CaCertificates, int? DcvStatus, DateTimeOffset? NotAfter);
