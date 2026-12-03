using Hostpanel.Sdk.Plugins.Enums;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Domain;

/// <summary>
/// The words of Sectigo's domain control validation methods: <c>dcvMethod</c> for a single name order and the per order
/// token of <c>dcvEmailAddresses</c> for a multi-domain order, as AutoApplyOrder and AutoReplaceSSL document them. A word
/// is matched by its exact name, never parsed loosely.
/// </summary>
public static class SectigoDcvMethods
{
    /// <summary>The <c>dcvMethod</c> word of e-mail validation.</summary>
    public const string Email = "EMAIL";

    /// <summary>The <c>dcvMethod</c> word of HTTP file validation.</summary>
    public const string HttpCsrHash = "HTTP_CSR_HASH";

    /// <summary>The <c>dcvMethod</c> word of HTTPS file validation, which a step reads as HTTP.</summary>
    public const string HttpsCsrHash = "HTTPS_CSR_HASH";

    /// <summary>The <c>dcvMethod</c> word of DNS CNAME validation.</summary>
    public const string CnameCsrHash = "CNAME_CSR_HASH";

    /// <summary>The token of <c>dcvEmailAddresses</c> that validates every name of a multi-domain order by HTTP file.</summary>
    public const string AllHttpCsrHash = "ALLHTTPCSRHASH";

    /// <summary>The token of <c>dcvEmailAddresses</c> that validates every name of a multi-domain order by DNS CNAME.</summary>
    public const string AllCnameCsrHash = "ALLCNAMECSRHASH";

    /// <summary>
    /// Gives the <c>dcvMethod</c> word of a method.
    /// </summary>
    /// <param name="method">The method the client chose.</param>
    /// <returns>The word.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The method is not defined.</exception>
    public static string WordOf(CertificateDcvMethod method)
    {
        return method switch
        {
            CertificateDcvMethod.Email => Email,
            CertificateDcvMethod.Http => HttpCsrHash,
            CertificateDcvMethod.Cname => CnameCsrHash,
            _ => throw new ArgumentOutOfRangeException(nameof(method), method, "Unknown validation method."),
        };
    }

    /// <summary>
    /// Gives the token of <c>dcvEmailAddresses</c> that validates every name of a multi-domain order with one token
    /// method.
    /// </summary>
    /// <param name="method">The method; e-mail has no such token.</param>
    /// <returns>The token, or <see langword="null"/> for e-mail validation.</returns>
    public static string? AllTokenOf(CertificateDcvMethod method)
    {
        return method switch
        {
            CertificateDcvMethod.Http => AllHttpCsrHash,
            CertificateDcvMethod.Cname => AllCnameCsrHash,
            _ => null,
        };
    }

    /// <summary>
    /// Reads the method word GetMDCDomainDetails answers for one name. Its documented sample shows the approver address
    /// in place of a word for e-mail validation, so an address reads as e-mail.
    /// </summary>
    /// <param name="word">The word, or <see langword="null"/>.</param>
    /// <returns>The method, or <see langword="null"/> for a word the plugin does not know.</returns>
    public static CertificateDcvMethod? Parse(string? word)
    {
        return word switch
        {
            Email => CertificateDcvMethod.Email,
            HttpCsrHash or HttpsCsrHash => CertificateDcvMethod.Http,
            CnameCsrHash => CertificateDcvMethod.Cname,
            { } address when address.Contains('@', StringComparison.Ordinal) => CertificateDcvMethod.Email,
            _ => null,
        };
    }
}
