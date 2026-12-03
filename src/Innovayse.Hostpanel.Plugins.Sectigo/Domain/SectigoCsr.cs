using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Domain;

/// <summary>
/// A certificate signing request the client sent, checked before anything goes to Sectigo: it is one PEM
/// <c>CERTIFICATE REQUEST</c> block whose content decodes and whose signature verifies. A text that holds a private key is
/// refused outright and never kept. The CSR is not secret but identifies the client, so <see cref="ToString"/> prints it
/// masked and the plugin never logs it.
/// </summary>
public sealed class SectigoCsr
{
    /// <summary>
    /// The PEM label of a certificate signing request.
    /// </summary>
    private const string RequestLabel = "CERTIFICATE REQUEST";

    /// <summary>
    /// The PEM label some tools still write for a certificate signing request.
    /// </summary>
    private const string LegacyRequestLabel = "NEW CERTIFICATE REQUEST";

    /// <summary>
    /// The words every PEM private key block carries in its label (<c>PRIVATE KEY</c>, <c>RSA PRIVATE KEY</c>,
    /// <c>EC PRIVATE KEY</c>, <c>ENCRYPTED PRIVATE KEY</c>).
    /// </summary>
    private const string PrivateKeyMarker = "PRIVATE KEY";

    /// <summary>
    /// The longest CSR Sectigo accepts, in characters.
    /// </summary>
    private const int MaxLength = 32767;

    /// <summary>
    /// The DER bytes of the request, which the request tokens of HTTP and CNAME validation are hashed from.
    /// </summary>
    private readonly byte[] _der;

    /// <summary>
    /// Initializes the CSR.
    /// </summary>
    /// <param name="der">The DER bytes of the request.</param>
    /// <param name="pem">The request as one normalized PEM block.</param>
    private SectigoCsr(byte[] der, string pem)
    {
        _der = der;
        Pem = pem;
    }

    /// <summary>
    /// Gets the request as one PEM block with 64 character lines, the form sent as <c>csr</c>.
    /// </summary>
    public string Pem { get; }

    /// <summary>
    /// Reads and checks a CSR.
    /// </summary>
    /// <param name="text">The text the client sent.</param>
    /// <returns>
    /// The CSR, or <see langword="null"/> when the text is empty, too long, holds a private key, is not exactly one PEM
    /// certificate request, does not decode, or its signature does not verify.
    /// </returns>
    public static SectigoCsr? TryParse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)
            || text.Length > MaxLength
            || text.Contains(PrivateKeyMarker, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (!PemEncoding.TryFind(text, out var fields))
        {
            return null;
        }

        var label = text.AsSpan()[fields.Label];
        if (!label.Equals(RequestLabel, StringComparison.Ordinal) && !label.Equals(LegacyRequestLabel, StringComparison.Ordinal))
        {
            return null;
        }

        // A second block after the first could smuggle another request (or a key under another label) past the check.
        if (PemEncoding.TryFind(text.AsSpan()[fields.Location.End..], out _))
        {
            return null;
        }

        var der = new byte[fields.DecodedDataLength];
        if (!Convert.TryFromBase64Chars(text.AsSpan()[fields.Base64Data], der, out var written) || written != der.Length)
        {
            return null;
        }

        try
        {
            // Loading verifies the signature of the request, so a damaged or forged CSR never reaches Sectigo.
            _ = CertificateRequest.LoadSigningRequest(der, HashAlgorithmName.SHA256);
        }
        catch (CryptographicException)
        {
            return null;
        }

        return new SectigoCsr(der, new string(PemEncoding.Write(RequestLabel, der)));
    }

    /// <summary>
    /// Builds the request token of this CSR for HTTP and CNAME validation.
    /// </summary>
    /// <param name="uniqueValue">The unique value sent with the order, which makes the token of a reused CSR unique.</param>
    /// <returns>The token.</returns>
    public SectigoDcvToken Token(string uniqueValue)
    {
        return SectigoDcvToken.Create(_der, uniqueValue);
    }

    /// <summary>
    /// Describes the CSR without its content.
    /// </summary>
    /// <returns>The masked description.</returns>
    public override string ToString()
    {
        return "SectigoCsr { Pem = *** }";
    }
}
