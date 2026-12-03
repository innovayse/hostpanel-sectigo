using System.Text.RegularExpressions;
using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Application;

/// <summary>
/// Checks the certificate part of an order or a reissue before anything is stored or sent: the names, the CSR and the
/// validation method. A refusal here costs nothing and leaves no trace at Sectigo. The rules:
/// <list type="bullet">
/// <item>the common name is present and every name is a host name, a wildcard only as the first label;</item>
/// <item>the CSR is one valid PEM certificate request and the text holds no private key;</item>
/// <item>e-mail validation needs an approver address for every name (<see cref="CertificateDcvChoice.ApproverEmailFor"/>),
/// which Sectigo takes per name in the order of the names;</item>
/// <item>DNS TXT validation is refused: Sectigo issues the TXT value itself, and its documentation names no call that gives
/// the value back to show to the client;</item>
/// <item>HTTP file validation is not allowed for a wildcard name (the industry rules forbid it).</item>
/// </list>
/// </summary>
internal static partial class SectigoRequestChecks
{
    /// <summary>
    /// Checks a request.
    /// </summary>
    /// <param name="csrPem">The CSR the client sent.</param>
    /// <param name="commonName">The common name.</param>
    /// <param name="sans">The other names.</param>
    /// <param name="dcv">The validation the client chose.</param>
    /// <returns>The accepted request, or the reason it was refused.</returns>
    public static SectigoRequestCheck Check(
        string csrPem,
        string commonName,
        IReadOnlyList<string> sans,
        CertificateDcvChoice dcv)
    {
        if (string.IsNullOrWhiteSpace(commonName))
        {
            return SectigoRequestCheck.Refuse(PanelRefusalReason.DomainInvalid);
        }

        var domains = SectigoDomainNames.Of(commonName, sans);
        if (!domains.All(domain => HostNamePattern().IsMatch(domain)))
        {
            return SectigoRequestCheck.Refuse(PanelRefusalReason.DomainInvalid);
        }

        if (SectigoCsr.TryParse(csrPem) is not { } csr)
        {
            return SectigoRequestCheck.Refuse(PanelRefusalReason.CsrInvalid);
        }

        switch (dcv.Method)
        {
            case CertificateDcvMethod.Email:
                var approvers = domains.Select(domain => dcv.ApproverEmailFor(domain)?.Trim() ?? string.Empty).ToList();
                if (approvers.Any(approver => approver.Length == 0 || approver.Contains(',', StringComparison.Ordinal)))
                {
                    return SectigoRequestCheck.Refuse(PanelRefusalReason.DcvMethodNotAllowed);
                }

                return SectigoRequestCheck.Accept(new SectigoCheckedRequest(csr, domains, dcv.Method, approvers));
            case CertificateDcvMethod.Http:
                if (domains.Any(SectigoDomainNames.IsWildcard))
                {
                    return SectigoRequestCheck.Refuse(PanelRefusalReason.DcvMethodNotAllowed);
                }

                return SectigoRequestCheck.Accept(new SectigoCheckedRequest(csr, domains, dcv.Method, []));
            case CertificateDcvMethod.Cname:
                return SectigoRequestCheck.Accept(new SectigoCheckedRequest(csr, domains, dcv.Method, []));
            default:
                return SectigoRequestCheck.Refuse(PanelRefusalReason.DcvMethodNotAllowed);
        }
    }

    /// <summary>
    /// The shape of a name of an order: lower case labels of letters, digits and hyphens, at least two labels, a wildcard
    /// only as the first label, at most 253 characters.
    /// </summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex(@"^(?=.{1,253}$)(\*\.)?([a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?$", RegexOptions.CultureInvariant)]
    private static partial Regex HostNamePattern();
}
