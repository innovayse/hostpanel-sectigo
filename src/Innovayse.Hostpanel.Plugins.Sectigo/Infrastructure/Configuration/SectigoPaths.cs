namespace Innovayse.Hostpanel.Plugins.Sectigo.Infrastructure.Configuration;

/// <summary>
/// The paths of the reseller API calls the plugin makes, exactly as Sectigo documents them (the case matters). Each is a
/// POST with an <c>application/x-www-form-urlencoded</c> body.
/// </summary>
internal static class SectigoPaths
{
    /// <summary>Places an order.</summary>
    public const string AutoApplyOrder = "/products/!AutoApplyOrder";

    /// <summary>Reads the status of an order and downloads its certificate.</summary>
    public const string CollectSsl = "/products/download/CollectSSL";

    /// <summary>Reports orders, filtered by order number or foreign order number.</summary>
    public const string WebHostReport = "/products/!WebHostReport";

    /// <summary>Reads the validation of each name of a multi-domain order.</summary>
    public const string GetMdcDomainDetails = "/products/!GetMDCDomainDetails";

    /// <summary>Replaces (reissues) the certificate of an order.</summary>
    public const string AutoReplaceSsl = "/products/!AutoReplaceSSL";

    /// <summary>Revokes an issued certificate or rejects an order that is not issued.</summary>
    public const string AutoRevokeSsl = "/products/!AutoRevokeSSL";

    /// <summary>Asks for the refund of an order.</summary>
    public const string AutoRefund = "/products/!AutoRefund";

    /// <summary>Lists the products and prices of the account; answers JSON.</summary>
    public const string GetAvailableProducts = "/products/!getAvailableProducts";
}
