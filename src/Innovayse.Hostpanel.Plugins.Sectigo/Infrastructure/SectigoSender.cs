using System.Globalization;
using System.Net;
using System.Text;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Sectigo.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Infrastructure;

/// <summary>
/// Sends one call to the reseller API on the client the host's transport provides and reads its answer within the limits
/// of <see cref="SectigoLimits"/>, which <see cref="PluginHttp"/> keeps: a deadline for the headers and again for the
/// body, and a size for the body. Every call is a POST whose URL encoded body starts with the login; nothing goes in the
/// address. A redirect, an answer from another address, an answer that is too large or too slow and a service that cannot
/// be reached are thrown as a <see cref="SectigoApiException"/> with a kind and no inner exception, because the message of
/// a transport fault holds the host and the port. For a form answer, a status code that leaves the outcome unknown (a call
/// limit, an internal error, a request Sectigo calls malformed) is thrown too. It logs the label of the call and the code,
/// and nothing the call carried or Sectigo said.
/// </summary>
internal sealed class SectigoSender
{
    /// <summary>
    /// The client from the host's transport; the host owns its connection pool.
    /// </summary>
    private readonly HttpClient _client;

    /// <summary>
    /// Sends a request under a deadline and reads a body up to a limit.
    /// </summary>
    private readonly PluginHttp _http;

    /// <summary>
    /// Where the API answers and the login.
    /// </summary>
    private readonly SectigoEndpoint _endpoint;

    /// <summary>
    /// Structured logger; it never receives the login, a field value or Sectigo's text.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// How much of an answer is read and for how long.
    /// </summary>
    private readonly SectigoLimits _limits;

    /// <summary>
    /// Initializes the sender.
    /// </summary>
    /// <param name="http">The client created by the host's transport for this operation.</param>
    /// <param name="endpoint">Where the API answers and the login.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="limits">How much of an answer is read and for how long.</param>
    /// <param name="time">The clock the deadline of a call is measured on.</param>
    public SectigoSender(HttpClient http, SectigoEndpoint endpoint, ILogger logger, SectigoLimits limits, TimeProvider time)
    {
        _client = http;
        _http = new PluginHttp(time);
        _endpoint = endpoint;
        _logger = logger;
        _limits = limits;
    }

    /// <summary>
    /// Sends a call whose answer is URL encoded.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer, whose status code is a success or an error the caller decides on.</returns>
    /// <exception cref="SectigoApiException">The answer leaves the outcome unknown.</exception>
    public async Task<SectigoFormReply> SendFormAsync(SectigoCall call, CancellationToken ct)
    {
        var reply = await SendAsync(call, ct);
        if (reply.Status != HttpStatusCode.OK)
        {
            throw new SectigoApiException(KindOf(reply.Status), call.Operation, $"HTTP {(int)reply.Status}");
        }

        var form = SectigoFormReply.Parse(call.Operation, reply.Text);
        Check(call, form.Code);
        return form;
    }

    /// <summary>
    /// Sends a call whose answer is plain text, one value per line, with the status code on the first line (AutoRefund,
    /// which has no URL encoded format).
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The status code: a success or an error the caller decides on.</returns>
    /// <exception cref="SectigoApiException">The answer leaves the outcome unknown or has no status code.</exception>
    public async Task<SectigoReply> SendLinesAsync(SectigoCall call, CancellationToken ct)
    {
        var reply = await SendAsync(call, ct);
        if (reply.Status != HttpStatusCode.OK)
        {
            throw new SectigoApiException(KindOf(reply.Status), call.Operation, $"HTTP {(int)reply.Status}");
        }

        var firstLine = reply.Text.Split('\n', 2)[0].Trim();
        if (!int.TryParse(firstLine, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var code))
        {
            throw new SectigoApiException(SectigoApiFailureKind.Unexpected, call.Operation, "the answer has no status code");
        }

        Check(call, code);
        return new SectigoReply(code);
    }

    /// <summary>
    /// Sends a call and reads the whole answer, whatever its HTTP status.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer.</returns>
    /// <exception cref="SectigoApiException">
    /// The answer is a redirect, comes from another address, is too large, is not complete within the deadline, or the
    /// service could not be reached.
    /// </exception>
    public async Task<SectigoHttpReply> SendAsync(SectigoCall call, CancellationToken ct)
    {
        using var message = BuildMessage(call);
        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(_client, message, _limits.Deadline, ct);
        }
        catch (PluginHttpException exception)
        {
            throw Translate(call, exception);
        }

        using (response)
        {
            try
            {
                if (response.StatusCode is >= HttpStatusCode.MultipleChoices and < HttpStatusCode.BadRequest)
                {
                    throw new SectigoApiException(SectigoApiFailureKind.Unexpected, call.Operation, "the service answered with a redirect");
                }

                PluginHttp.EnsureFinalHost(response, _endpoint.BaseAddress);
                var bytes = await _http.ReadBoundedAsync(response, _limits.MaxBodyBytes, _limits.Deadline, ct);
                return new SectigoHttpReply(response.StatusCode, Encoding.UTF8.GetString(bytes));
            }
            catch (PluginHttpException exception)
            {
                throw Translate(call, exception);
            }
        }
    }

    /// <summary>
    /// Throws for a status code that leaves the outcome unknown, and logs any other error code with the label of the call.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="code">The status code.</param>
    /// <exception cref="SectigoApiException">The call limit is reached, Sectigo had an internal error, or it calls the request malformed.</exception>
    private void Check(SectigoCall call, int code)
    {
        if (code == SectigoErrorCodes.CallLimitReached)
        {
            throw new SectigoApiException(SectigoApiFailureKind.RateLimited, call.Operation, "the call limit is reached");
        }

        if (SectigoErrorCodes.IsServerError(code))
        {
            throw new SectigoApiException(SectigoApiFailureKind.ServerError, call.Operation, $"error code {code}");
        }

        if (SectigoErrorCodes.IsMalformedRequest(code))
        {
            throw new SectigoApiException(SectigoApiFailureKind.Unexpected, call.Operation, $"error code {code}");
        }

        if (code < SectigoErrorCodes.Success)
        {
            _logger.LogWarning("Sectigo {Operation} answered error code {Code}.", call.Operation, code);
        }
    }

    /// <summary>
    /// Gives the kind of an HTTP status that is not a success.
    /// </summary>
    /// <param name="status">The status.</param>
    /// <returns>Rate limited for 413 and 429, a server error for 500 and above, unexpected otherwise.</returns>
    public static SectigoApiFailureKind KindOf(HttpStatusCode status)
    {
        return status switch
        {
            HttpStatusCode.RequestEntityTooLarge or HttpStatusCode.TooManyRequests => SectigoApiFailureKind.RateLimited,
            >= HttpStatusCode.InternalServerError => SectigoApiFailureKind.ServerError,
            _ => SectigoApiFailureKind.Unexpected,
        };
    }

    /// <summary>
    /// Turns a fault of the HTTP helper into the plugin's own exception. This is the one place the faults are mapped.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="exception">The fault; it holds no address, and nothing of it is logged.</param>
    /// <returns>The exception to throw.</returns>
    private static SectigoApiException Translate(SectigoCall call, PluginHttpException exception)
    {
        return exception.Fault switch
        {
            PluginHttpFault.TooLarge => new SectigoApiException(SectigoApiFailureKind.Unexpected, call.Operation, "the answer is larger than the plugin reads"),
            PluginHttpFault.UnexpectedHost => new SectigoApiException(SectigoApiFailureKind.Unexpected, call.Operation, "the answer did not come from the service's address"),
            PluginHttpFault.TimedOut => new SectigoApiException(SectigoApiFailureKind.TimedOut, call.Operation, "the service did not answer within the deadline"),
            PluginHttpFault.Transport => new SectigoApiException(SectigoApiFailureKind.Unreachable, call.Operation, "the service could not be reached"),
            _ => throw new InvalidOperationException("Unknown HTTP fault."),
        };
    }

    /// <summary>
    /// Builds the request of a call: a POST to the API's address with the login and the fields as a URL encoded body.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <returns>The request.</returns>
    private HttpRequestMessage BuildMessage(SectigoCall call)
    {
        return new HttpRequestMessage(HttpMethod.Post, _endpoint.Resolve(call.Path))
        {
            Content = new FormUrlEncodedContent(_endpoint.LoginFields().Concat(call.Fields)),
        };
    }
}
