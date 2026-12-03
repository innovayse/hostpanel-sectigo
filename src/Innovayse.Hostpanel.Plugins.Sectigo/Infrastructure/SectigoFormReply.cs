using System.Globalization;
using System.Net;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Sectigo.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Infrastructure;

/// <summary>
/// A URL encoded answer of the reseller API (<c>responseFormat=1</c>): name and value pairs joined by <c>&amp;</c>, a
/// name repeated for a list such as <c>caCertificate</c>. It is read exactly: the status code must be an integer, and a
/// number is read with the invariant culture only. <see cref="ToString"/> prints the field names and no value, because a
/// value can be a certificate or Sectigo's message.
/// </summary>
internal sealed class SectigoFormReply
{
    /// <summary>
    /// The fields in the order they came, each name with every value it carried.
    /// </summary>
    private readonly Dictionary<string, List<string>> _fields;

    /// <summary>
    /// Initializes the answer.
    /// </summary>
    /// <param name="code">The status code.</param>
    /// <param name="fields">The fields.</param>
    private SectigoFormReply(int code, Dictionary<string, List<string>> fields)
    {
        Code = code;
        _fields = fields;
    }

    /// <summary>
    /// Gets the status code of the answer (<c>errorCode</c>).
    /// </summary>
    public int Code { get; }

    /// <summary>
    /// Reads an answer.
    /// </summary>
    /// <param name="operation">The label of the call, for the exception message.</param>
    /// <param name="text">The body.</param>
    /// <returns>The answer.</returns>
    /// <exception cref="SectigoApiException">The body has no integer <c>errorCode</c>.</exception>
    public static SectigoFormReply Parse(string operation, string text)
    {
        var fields = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var pair in text.Trim().Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = pair.IndexOf('=', StringComparison.Ordinal);
            var name = WebUtility.UrlDecode(separator < 0 ? pair : pair[..separator]);
            var value = separator < 0 ? string.Empty : WebUtility.UrlDecode(pair[(separator + 1)..]);
            if (!fields.TryGetValue(name, out var values))
            {
                values = [];
                fields[name] = values;
            }

            values.Add(value);
        }

        if (!fields.TryGetValue(SectigoFields.ErrorCode, out var codes)
            || codes.Count != 1
            || !int.TryParse(codes[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var code))
        {
            throw new SectigoApiException(SectigoApiFailureKind.Unexpected, operation, "the answer has no status code");
        }

        return new SectigoFormReply(code, fields);
    }

    /// <summary>
    /// Reads the first value of a field.
    /// </summary>
    /// <param name="name">The field name.</param>
    /// <returns>The value, or <see langword="null"/> when the field is missing.</returns>
    public string? Text(string name)
    {
        return _fields.TryGetValue(name, out var values) && values.Count > 0 ? values[0] : null;
    }

    /// <summary>
    /// Reads every value of a repeated field.
    /// </summary>
    /// <param name="name">The field name.</param>
    /// <returns>The values in the order they came; empty when the field is missing.</returns>
    public IReadOnlyList<string> Texts(string name)
    {
        return _fields.TryGetValue(name, out var values) ? values : [];
    }

    /// <summary>
    /// Reads an integer field.
    /// </summary>
    /// <param name="name">The field name.</param>
    /// <returns>
    /// The number, or <see langword="null"/> when the field is missing or is not an integer; a caller that needs the field
    /// treats both as an answer it cannot act on.
    /// </returns>
    public long? Number(string name)
    {
        return long.TryParse(Text(name), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)
            ? number
            : null;
    }

    /// <summary>
    /// Describes the answer with its status code and field names, and none of the values.
    /// </summary>
    /// <returns>The masked description.</returns>
    public override string ToString()
    {
        return $"SectigoFormReply {{ Code = {Code}, Fields = [{string.Join(", ", _fields.Keys)}] }}";
    }
}
