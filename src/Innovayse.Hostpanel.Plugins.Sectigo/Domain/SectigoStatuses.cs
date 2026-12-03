using Hostpanel.Sdk.Plugins.Enums;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Domain;

/// <summary>
/// Reads the status of an order from the status code of CollectSSL: 2 and 1 mean the certificate is issued (expired once
/// its validity ended), 0 that Sectigo is still processing (validating) it, -22 that it waits for payment, -20 that it was
/// rejected (or cancelled by the plugin) and -21 that it was revoked. Any other code says nothing about the order, so it
/// gives no status and the caller decides.
/// </summary>
public static class SectigoStatuses
{
    /// <summary>
    /// Reads the status of an order.
    /// </summary>
    /// <param name="code">The status code CollectSSL answered.</param>
    /// <param name="notAfter">The end of the certificate's validity, when Sectigo sent it.</param>
    /// <param name="cancelled">Whether the plugin's record says the plugin cancelled the order.</param>
    /// <param name="now">The current time.</param>
    /// <returns>The status, or <see langword="null"/> for a code that is not a status of the order.</returns>
    public static CertificateStatus? Of(int code, DateTimeOffset? notAfter, bool cancelled, DateTimeOffset now)
    {
        return code switch
        {
            SectigoErrorCodes.CertificateAttached or SectigoErrorCodes.AwaitingPaymentOrAvailable =>
                notAfter is { } end && end <= now ? CertificateStatus.Expired : CertificateStatus.Issued,
            SectigoErrorCodes.Success => CertificateStatus.Validating,
            SectigoErrorCodes.AwaitingPayment => CertificateStatus.Pending,
            SectigoErrorCodes.Rejected => cancelled ? CertificateStatus.Cancelled : CertificateStatus.Rejected,
            SectigoErrorCodes.Revoked => CertificateStatus.Revoked,
            _ => null,
        };
    }

    /// <summary>
    /// Tells whether a status means a certificate was issued (and may have ended since).
    /// </summary>
    /// <param name="status">The status.</param>
    /// <returns><see langword="true"/> for issued, expired and revoked.</returns>
    public static bool WasIssued(CertificateStatus status)
    {
        return status is CertificateStatus.Issued or CertificateStatus.Expired or CertificateStatus.Revoked;
    }

    /// <summary>
    /// Tells whether a status ends an order without a certificate.
    /// </summary>
    /// <param name="status">The status.</param>
    /// <returns><see langword="true"/> for rejected and cancelled.</returns>
    public static bool EndedWithoutCertificate(CertificateStatus status)
    {
        return status is CertificateStatus.Rejected or CertificateStatus.Cancelled;
    }
}
