namespace Innovayse.Hostpanel.Plugins.Sectigo.Domain;

/// <summary>
/// The status codes of the Sectigo reseller API the plugin acts on, as documented for AutoApplyOrder, CollectSSL,
/// AutoReplaceSSL, AutoRevokeSSL, AutoRefund and WebHostReport. Zero and above is a success, a negative code an error. The
/// codes are read as numbers only; the message that comes with an error is never read.
/// </summary>
public static class SectigoErrorCodes
{
    /// <summary>The call succeeded; for CollectSSL the certificate is still being processed.</summary>
    public const int Success = 0;

    /// <summary>AutoApplyOrder: the order was taken and waits for payment. CollectSSL: the certificate is available.</summary>
    public const int AwaitingPaymentOrAvailable = 1;

    /// <summary>CollectSSL: the certificate is attached to the answer.</summary>
    public const int CertificateAttached = 2;

    /// <summary>The request was not made over HTTPS.</summary>
    public const int NotHttps = -1;

    /// <summary>The request named an argument the API does not know.</summary>
    public const int UnrecognisedArgument = -2;

    /// <summary>A required argument is missing.</summary>
    public const int MissingArgument = -3;

    /// <summary>The value of an argument is invalid; for an order number it can also mean an order the account does not hold.</summary>
    public const int InvalidArgument = -4;

    /// <summary>The first of the contiguous CSR errors (a wildcard in the common name).</summary>
    public const int FirstCsrError = -5;

    /// <summary>The last of the contiguous CSR errors (an unsupported key size).</summary>
    public const int LastCsrError = -13;

    /// <summary>An unknown error occurred at Sectigo.</summary>
    public const int UnknownError = -14;

    /// <summary>The account has not enough credit.</summary>
    public const int NotEnoughCredit = -15;

    /// <summary>Incorrect login details, a locked account, an expired password, a blocked source address, or no permission.</summary>
    public const int PermissionDenied = -16;

    /// <summary>The request used GET rather than POST.</summary>
    public const int GetNotAllowed = -17;

    /// <summary>The certificate request was rejected; a cancelled order is left in this state too.</summary>
    public const int Rejected = -20;

    /// <summary>The certificate was revoked.</summary>
    public const int Revoked = -21;

    /// <summary>The order still waits for payment.</summary>
    public const int AwaitingPayment = -22;

    /// <summary>AutoRevokeSSL without a reason: the certificate is being issued.</summary>
    public const int BeingIssuedWithoutReason = -23;

    /// <summary>The certificate is being issued.</summary>
    public const int BeingIssued = -26;

    /// <summary>The CSR's common name is a wildcard, a host name or an IP address where that is not allowed.</summary>
    public const int CsrCommonNameNotAllowed = -35;

    /// <summary>The certificate has already expired.</summary>
    public const int AlreadyExpired = -36;

    /// <summary>The CSR uses a key that is believed to be compromised.</summary>
    public const int CompromisedKey = -40;

    /// <summary>The account reached its call limit.</summary>
    public const int CallLimitReached = -42;

    /// <summary>The request token (the CSR and the unique value) was used before.</summary>
    public const int RequestTokenNotUnique = -55;

    /// <summary>An e-mail address is invalid.</summary>
    public const int InvalidEmail = -70;

    /// <summary>Permission denied for a voucher.</summary>
    public const int VoucherDenied = -90;

    /// <summary>Permission denied for the auto apply service or an argument.</summary>
    public const int AutoApplyDenied = -91;

    /// <summary>The first internal error of AutoApplyOrder.</summary>
    public const int FirstInternalError = -110;

    /// <summary>The last of the contiguous internal errors of AutoApplyOrder.</summary>
    public const int LastInternalError = -113;

    /// <summary>The first pricing or product identifier error.</summary>
    public const int FirstProductError = -114;

    /// <summary>The last pricing or product identifier error.</summary>
    public const int LastProductError = -118;

    /// <summary>Another internal error of AutoApplyOrder.</summary>
    public const int InternalError = -119;

    /// <summary>Permission denied in the context of the order.</summary>
    public const int ContextDenied = -150;

    /// <summary>The CSR names domains that are not in <c>domainNames</c>.</summary>
    public const int CsrDomainsNotListed = -162;

    /// <summary>
    /// Tells whether a code is an internal or unknown error of Sectigo, which leaves the outcome unknown.
    /// </summary>
    /// <param name="code">The status code.</param>
    /// <returns><see langword="true"/> for an internal or unknown error.</returns>
    public static bool IsServerError(int code)
    {
        return code == UnknownError
            || code == InternalError
            || (code <= FirstInternalError && code >= LastInternalError);
    }

    /// <summary>
    /// Tells whether a code says the request itself was malformed by the plugin (not HTTPS, GET, an unknown or a missing
    /// argument). Such an answer is a fault of the plugin, never a refusal of the client's order.
    /// </summary>
    /// <param name="code">The status code.</param>
    /// <returns><see langword="true"/> for a malformed request.</returns>
    public static bool IsMalformedRequest(int code)
    {
        return code is NotHttps or UnrecognisedArgument or MissingArgument or GetNotAllowed;
    }

    /// <summary>
    /// Tells whether a code is one of the CSR errors of AutoApplyOrder and AutoReplaceSSL.
    /// </summary>
    /// <param name="code">The status code.</param>
    /// <returns><see langword="true"/> when the CSR was refused.</returns>
    public static bool IsCsrError(int code)
    {
        return (code <= FirstCsrError && code >= LastCsrError)
            || code is CsrCommonNameNotAllowed or CompromisedKey or CsrDomainsNotListed;
    }
}
