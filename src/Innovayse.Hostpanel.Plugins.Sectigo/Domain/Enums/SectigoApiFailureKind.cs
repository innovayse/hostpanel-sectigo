namespace Innovayse.Hostpanel.Plugins.Sectigo.Domain.Enums;

/// <summary>
/// Why an operation on Sectigo ended with an unknown outcome and was thrown as a
/// <see cref="Exceptions.SectigoApiException"/>. A caller decides what to do from the kind, never from the message. The
/// values start at 1 and are never renumbered.
/// </summary>
public enum SectigoApiFailureKind
{
    /// <summary>
    /// An answer the plugin cannot act on: an error code it does not know, a redirect, a body that is not the shape the
    /// call answers or is too large, or an answer from another host.
    /// </summary>
    Unexpected = 1,

    /// <summary>
    /// Sectigo answered that the account reached its call limit (error code -42, or HTTP 413 from getAvailableProducts).
    /// </summary>
    RateLimited = 2,

    /// <summary>
    /// Sectigo answered an internal or unknown error (error code -14 and the like, or HTTP 500 or above).
    /// </summary>
    ServerError = 3,

    /// <summary>
    /// Sectigo could not be reached or the connection broke before the answer was complete.
    /// </summary>
    Unreachable = 4,

    /// <summary>
    /// Sectigo did not answer within the deadline of one call.
    /// </summary>
    TimedOut = 5,
}
