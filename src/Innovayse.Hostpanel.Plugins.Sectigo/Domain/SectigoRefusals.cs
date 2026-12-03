using Hostpanel.Sdk.Plugins.Enums;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Domain;

/// <summary>
/// Turns the error code of an order or a reissue into the host's refusal reason. Only codes the documentation names as a
/// final refusal of the request become a reason; every other code is left to the caller, which throws, so a request the
/// plugin cannot classify is never reported as refused while Sectigo may have taken it.
/// </summary>
public static class SectigoRefusals
{
    /// <summary>
    /// Classifies the error code of AutoApplyOrder or AutoReplaceSSL.
    /// </summary>
    /// <param name="code">The negative status code.</param>
    /// <returns>The refusal reason, or <see langword="null"/> when the code is not a final refusal.</returns>
    public static PanelRefusalReason? OfOrder(int code)
    {
        if (SectigoErrorCodes.IsCsrError(code))
        {
            return PanelRefusalReason.CsrInvalid;
        }

        if (code <= SectigoErrorCodes.FirstProductError && code >= SectigoErrorCodes.LastProductError)
        {
            return PanelRefusalReason.ProductUnknown;
        }

        return code switch
        {
            SectigoErrorCodes.NotEnoughCredit => PanelRefusalReason.LimitReached,
            SectigoErrorCodes.PermissionDenied => PanelRefusalReason.AccessDenied,
            SectigoErrorCodes.VoucherDenied => PanelRefusalReason.AccessDenied,
            SectigoErrorCodes.AutoApplyDenied => PanelRefusalReason.AccessDenied,
            SectigoErrorCodes.ContextDenied => PanelRefusalReason.AccessDenied,
            SectigoErrorCodes.InvalidEmail => PanelRefusalReason.DcvMethodNotAllowed,
            SectigoErrorCodes.InvalidArgument => PanelRefusalReason.Other,
            SectigoErrorCodes.BeingIssued => PanelRefusalReason.NotIssuedYet,
            SectigoErrorCodes.AlreadyExpired => PanelRefusalReason.Other,
            _ => null,
        };
    }
}
