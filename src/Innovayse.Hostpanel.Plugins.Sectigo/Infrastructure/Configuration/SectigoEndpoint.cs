using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Infrastructure.Configuration;

/// <summary>
/// Where the Sectigo reseller API answers and the login the plugin sends with every call. The API has one address,
/// <see cref="SectigoConnectionDefaults.Host"/> over HTTPS on port <see cref="SectigoConnectionDefaults.Port"/>, and the
/// plugin sends a login nowhere else: a server record that names another host or port gets no endpoint, so a saved record
/// can never steer the password to a stranger. The API takes the login as the form fields <c>loginName</c> and
/// <c>loginPassword</c> of a POST body, never in an address. A server saved without SSL gets no endpoint either. The
/// password never appears in <see cref="ToString"/>.
/// </summary>
public sealed class SectigoEndpoint
{
    /// <summary>
    /// The longest <c>loginName</c> Sectigo accepts.
    /// </summary>
    private const int MaxLoginNameLength = 64;

    /// <summary>
    /// The longest <c>loginPassword</c> Sectigo accepts.
    /// </summary>
    private const int MaxPasswordLength = 128;

    /// <summary>
    /// The address of the API: the one host, HTTPS, the standard port.
    /// </summary>
    private static readonly Uri ApiAddress =
        new UriBuilder(Uri.UriSchemeHttps, SectigoConnectionDefaults.Host, SectigoConnectionDefaults.Port).Uri;

    /// <summary>
    /// The account's login name.
    /// </summary>
    private readonly string _loginName;

    /// <summary>
    /// The account's password, kept private so only the form builder can read it.
    /// </summary>
    private readonly string _password;

    /// <summary>
    /// Initializes the endpoint.
    /// </summary>
    /// <param name="loginName">The account's login name.</param>
    /// <param name="password">The account's password.</param>
    private SectigoEndpoint(string loginName, string password)
    {
        _loginName = loginName;
        _password = password;
    }

    /// <summary>
    /// Gets the address of the API, ending at its root.
    /// </summary>
    public Uri BaseAddress => ApiAddress;

    /// <summary>
    /// Builds the endpoint of a server the host saved.
    /// </summary>
    /// <param name="server">The server: host name, optional port, the SSL setting, the user name and the API token.</param>
    /// <returns>
    /// The endpoint, or <see langword="null"/> when the user name or the API token is missing, too long or holds a control
    /// character, the server is not saved with SSL, or the host name or the port is not the API's.
    /// </returns>
    public static SectigoEndpoint? TryCreate(PanelServerConnection server)
    {
        if (!server.UseSsl
            || !IsUsable(server.Username, MaxLoginNameLength)
            || !IsUsable(server.ApiToken, MaxPasswordLength)
            || !IsApiServer(server))
        {
            return null;
        }

        return new SectigoEndpoint(server.Username ?? string.Empty, server.ApiToken ?? string.Empty);
    }

    /// <summary>
    /// Builds the address of a call.
    /// </summary>
    /// <param name="path">The absolute path of the call, such as <c>/products/!AutoApplyOrder</c>.</param>
    /// <returns>The absolute address, with no query.</returns>
    public Uri Resolve(string path)
    {
        return new UriBuilder(BaseAddress) { Path = path }.Uri;
    }

    /// <summary>
    /// Builds the login fields every call starts with.
    /// </summary>
    /// <returns>The <c>loginName</c> and <c>loginPassword</c> fields; the second is a secret.</returns>
    public IReadOnlyList<KeyValuePair<string, string>> LoginFields()
    {
        return
        [
            new KeyValuePair<string, string>(SectigoFields.LoginName, _loginName),
            new KeyValuePair<string, string>(SectigoFields.LoginPassword, _password),
        ];
    }

    /// <summary>
    /// Describes the endpoint without its password, so a log line or a failed assertion cannot leak it.
    /// </summary>
    /// <returns>The description.</returns>
    public override string ToString()
    {
        return $"SectigoEndpoint {{ BaseAddress = {BaseAddress}, LoginName = {_loginName}, Password = *** }}";
    }

    /// <summary>
    /// Tells whether a credential can be sent: present, not longer than Sectigo accepts, and without a control character.
    /// </summary>
    /// <param name="value">The credential.</param>
    /// <param name="maxLength">The longest value Sectigo accepts.</param>
    /// <returns><see langword="true"/> when it can be sent.</returns>
    private static bool IsUsable(string? value, int maxLength)
    {
        return !string.IsNullOrWhiteSpace(value) && value.Length <= maxLength && !value.Any(char.IsControl);
    }

    /// <summary>
    /// Tells whether a saved server names the API: its host name, and no port or the standard one.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <returns><see langword="true"/> when requests to the server would reach the API and nothing else.</returns>
    private static bool IsApiServer(PanelServerConnection server)
    {
        var isApiHost = string.Equals(server.Hostname, SectigoConnectionDefaults.Host, StringComparison.OrdinalIgnoreCase);
        return isApiHost && (server.Port is null || server.Port == SectigoConnectionDefaults.Port);
    }
}
