using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Infrastructure.Storage;

/// <summary>
/// The stored shape of a validation plan: the method by its explicit number, the names and the request token. No CSR and
/// no approver address.
/// </summary>
/// <param name="Method">The number of the <c>CertificateDcvMethod</c> of the SDK.</param>
/// <param name="Domains">The names, the common name first.</param>
/// <param name="Md5">The MD5 of the DER CSR, upper case hex.</param>
/// <param name="Sha256">The SHA-256 of the DER CSR, lower case hex.</param>
/// <param name="UniqueValue">The unique value of the order.</param>
internal sealed record SectigoDcvPlanWire(
    [property: JsonPropertyName("method")] int Method,
    [property: JsonPropertyName("domains")] IReadOnlyList<string>? Domains,
    [property: JsonPropertyName("md5")] string? Md5,
    [property: JsonPropertyName("sha256")] string? Sha256,
    [property: JsonPropertyName("uniqueValue")] string? UniqueValue);
