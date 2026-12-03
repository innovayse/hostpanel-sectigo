using System.Security.Cryptography;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Domain;

/// <summary>
/// The request token of Sectigo's HTTP and CNAME domain control validation (the <c>HTTP_CSR_HASH</c> and
/// <c>CNAME_CSR_HASH</c> methods), built from the hashes of the DER encoded CSR and the unique value of the order. It holds
/// the hashes only, never the CSR, so it may be kept in the plugin store and shown to the client.
/// </summary>
/// <remarks>
/// Sectigo documents the shapes: the file
/// <c>http://&lt;domain&gt;/.well-known/pki-validation/&lt;MD5&gt;.txt</c> in upper case hex holding the SHA-256 in lower case
/// hex, then <c>sectigo.com</c>, then the unique value, one per line; and the record
/// <c>_&lt;md5&gt;.&lt;domain&gt; CNAME &lt;sha-256 first half&gt;.&lt;sha-256 second half&gt;.&lt;unique value&gt;.sectigo.com</c>.
/// Both hashes are taken over the DER bytes of the CSR.
/// </remarks>
/// <param name="Md5">The MD5 of the DER CSR, 32 upper case hex characters.</param>
/// <param name="Sha256">The SHA-256 of the DER CSR, 64 lower case hex characters.</param>
/// <param name="UniqueValue">The unique value of the order, 1 to 20 ASCII letters and digits.</param>
public sealed record SectigoDcvToken(string Md5, string Sha256, string UniqueValue)
{
    /// <summary>
    /// The domain every request token names, as Sectigo documents it.
    /// </summary>
    public const string TokenDomain = "sectigo.com";

    /// <summary>
    /// The folder below the web root the validation file is read from.
    /// </summary>
    private const string ValidationFolder = "/.well-known/pki-validation/";

    /// <summary>
    /// The length of one half of the SHA-256 hex, which fits a DNS label (at most 63 characters).
    /// </summary>
    private const int HalfHashLength = 32;

    /// <summary>
    /// Builds the token of a CSR.
    /// </summary>
    /// <param name="der">The DER bytes of the CSR.</param>
    /// <param name="uniqueValue">The unique value of the order.</param>
    /// <returns>The token.</returns>
    public static SectigoDcvToken Create(byte[] der, string uniqueValue)
    {
        // MD5 is what Sectigo names the validation file after; it is an identifier there, not a security measure.
        var md5 = Convert.ToHexString(MD5.HashData(der));
        var sha256 = Convert.ToHexString(SHA256.HashData(der)).ToLowerInvariant();
        return new SectigoDcvToken(md5, sha256, uniqueValue);
    }

    /// <summary>
    /// Builds the address Sectigo reads the validation file from.
    /// </summary>
    /// <param name="authorizationDomain">The domain being validated, without a wildcard label.</param>
    /// <returns>The <c>http</c> address of the file.</returns>
    public string HttpUrl(string authorizationDomain)
    {
        return "http://" + authorizationDomain + ValidationFolder + Md5 + ".txt";
    }

    /// <summary>
    /// Builds the content of the validation file.
    /// </summary>
    /// <returns>The three lines, separated by a line feed.</returns>
    public string HttpContent()
    {
        return Sha256 + "\n" + TokenDomain + "\n" + UniqueValue;
    }

    /// <summary>
    /// Builds the name of the CNAME record Sectigo looks up.
    /// </summary>
    /// <param name="authorizationDomain">The domain being validated, without a wildcard label.</param>
    /// <returns>The record name.</returns>
    public string CnameHost(string authorizationDomain)
    {
        return "_" + Md5.ToLowerInvariant() + "." + authorizationDomain;
    }

    /// <summary>
    /// Builds the target the CNAME record points to.
    /// </summary>
    /// <returns>The target host name.</returns>
    public string CnameTarget()
    {
        return Sha256[..HalfHashLength] + "." + Sha256[HalfHashLength..] + "." + UniqueValue + "." + TokenDomain;
    }
}
