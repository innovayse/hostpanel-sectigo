using Innovayse.Hostpanel.Plugins.Sectigo.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Domain.Exceptions;

/// <summary>
/// An answer of Sectigo that leaves the outcome of an operation unknown: a call limit, an internal error, an error code
/// the plugin does not know, an answer that is not the shape of the call, too large or too slow, or a service that cannot
/// be reached. The host treats the operation as unfinished and retries it, so an order is never reported as issued and a
/// payment is never assumed. The <see cref="Kind"/> says which it was. The message names the operation and a short
/// problem (which may hold the numeric error code), and nothing else: never Sectigo's own message, a CSR, a name, an
/// address or a credential. The exception never carries an inner exception, because the message of a transport fault
/// holds the host and the port.
/// </summary>
public sealed class SectigoApiException : Exception
{
    /// <summary>
    /// Initializes the exception.
    /// </summary>
    /// <param name="kind">Why the outcome is unknown.</param>
    /// <param name="operation">The label of the call, for example <c>collect certificate</c>.</param>
    /// <param name="problem">What was wrong, in words that carry no vendor text and no caller value.</param>
    public SectigoApiException(SectigoApiFailureKind kind, string operation, string problem)
        : base($"Sectigo {operation}: {problem}.")
    {
        Kind = kind;
    }

    /// <summary>
    /// Gets why the outcome is unknown.
    /// </summary>
    public SectigoApiFailureKind Kind { get; }
}
