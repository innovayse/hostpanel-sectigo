namespace Innovayse.Hostpanel.Plugins.Sectigo.Infrastructure.Configuration;

/// <summary>
/// The labels of the calls, used in log lines and exception messages. A label names the call and nothing the caller sent.
/// </summary>
internal static class SectigoOperations
{
    /// <summary>The label of AutoApplyOrder.</summary>
    public const string PlaceOrder = "place order";

    /// <summary>The label of CollectSSL.</summary>
    public const string Collect = "collect certificate";

    /// <summary>The label of WebHostReport.</summary>
    public const string Report = "web host report";

    /// <summary>The label of GetMDCDomainDetails.</summary>
    public const string DomainDetails = "domain validation details";

    /// <summary>The label of AutoReplaceSSL.</summary>
    public const string Replace = "replace certificate";

    /// <summary>The label of AutoRevokeSSL.</summary>
    public const string Revoke = "revoke certificate";

    /// <summary>The label of AutoRefund.</summary>
    public const string Refund = "refund order";

    /// <summary>The label of getAvailableProducts.</summary>
    public const string Products = "available products";
}
