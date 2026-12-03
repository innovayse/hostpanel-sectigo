namespace Innovayse.Hostpanel.Plugins.Sectigo.Domain;

/// <summary>
/// The one address of the Sectigo reseller API. Every documented call the plugin uses (AutoApplyOrder, CollectSSL,
/// WebHostReport and the others) is a POST to this host over HTTPS, and the plugin sends the account's credentials
/// nowhere else.
/// </summary>
public static class SectigoConnectionDefaults
{
    /// <summary>
    /// The host name of the reseller API.
    /// </summary>
    public const string Host = "secure.trust-provider.com";

    /// <summary>
    /// The HTTPS port of the reseller API.
    /// </summary>
    public const int Port = 443;
}
