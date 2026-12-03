namespace Innovayse.Hostpanel.Plugins.Sectigo.Domain;

/// <summary>
/// The names of an order: the common name first, then the other names, each once, in lower case. It also decides whether
/// an order goes to Sectigo as a single name order (<c>commonName</c>) or as a multi-domain order (<c>domainNames</c>).
/// </summary>
public static class SectigoDomainNames
{
    /// <summary>
    /// The label a wildcard name starts with.
    /// </summary>
    private const string WildcardLabel = "*.";

    /// <summary>
    /// The label Sectigo adds or drops on its own for a single name order (<c>omitAdditionalFQDN=N</c>).
    /// </summary>
    private const string WwwLabel = "www.";

    /// <summary>
    /// Lists the names of an order.
    /// </summary>
    /// <param name="commonName">The common name.</param>
    /// <param name="sans">The other names; may repeat the common name.</param>
    /// <returns>The names, the common name first, each once, trimmed and in lower case; empty names are dropped.</returns>
    public static IReadOnlyList<string> Of(string commonName, IReadOnlyList<string> sans)
    {
        return new[] { commonName }
            .Concat(sans)
            .Select(name => name.Trim().ToLowerInvariant())
            .Where(name => name.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// Tells whether the names fit a single name order: one name, or one name and its <c>www</c> counterpart, which
    /// Sectigo adds itself.
    /// </summary>
    /// <param name="names">The names, as <see cref="Of"/> lists them.</param>
    /// <returns><see langword="true"/> for a single name order.</returns>
    public static bool IsSingle(IReadOnlyList<string> names)
    {
        return names.Count switch
        {
            1 => true,
            2 => names[1] == WwwLabel + names[0] || names[0] == WwwLabel + names[1],
            _ => false,
        };
    }

    /// <summary>
    /// Tells whether a name is a wildcard.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns><see langword="true"/> when it starts with <c>*.</c>.</returns>
    public static bool IsWildcard(string name)
    {
        return name.StartsWith(WildcardLabel, StringComparison.Ordinal);
    }

    /// <summary>
    /// Finds the domain whose control proves a name: the name itself, or the name below the wildcard label.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The authorization domain.</returns>
    public static string AuthorizationDomain(string name)
    {
        return IsWildcard(name) ? name[WildcardLabel.Length..] : name;
    }
}
