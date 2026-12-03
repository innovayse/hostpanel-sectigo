using System.Globalization;
using System.Text.RegularExpressions;
using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Domain;

/// <summary>
/// Turns the price list of the reseller account into the host's certificate products. A product is listed when its
/// <c>productType</c> is one of the TLS validation levels (DV, OV, EV) and it has at least one documented term; anything
/// else the account can buy (code signing, S/MIME, SiteLock) is left out. Sectigo does not state the coverage of a
/// product, so it is read from the seats and the name: more than one seat is multi-domain, a name with <c>Wildcard</c>
/// is a wildcard, anything else a single name.
/// </summary>
public static partial class SectigoCatalog
{
    /// <summary>The <c>productType</c> word of domain validation.</summary>
    public const string DomainValidated = "DV";

    /// <summary>The <c>productType</c> word of organization validation.</summary>
    public const string OrganizationValidated = "OV";

    /// <summary>The <c>productType</c> word of extended validation.</summary>
    public const string ExtendedValidated = "EV";

    /// <summary>
    /// The word in a product name that marks a wildcard certificate.
    /// </summary>
    private const string WildcardWord = "Wildcard";

    /// <summary>
    /// Builds the host's products from a price list.
    /// </summary>
    /// <param name="prices">The price list.</param>
    /// <returns>Each TLS product once, in the order of the list.</returns>
    public static IReadOnlyList<CertificateProduct> Products(SectigoPriceList prices)
    {
        var currency = prices.Currency is { } code && CurrencyPattern().IsMatch(code) ? code : null;
        var seen = new HashSet<int>();
        var products = new List<CertificateProduct>();
        foreach (var product in prices.Products)
        {
            if (ToProduct(product, currency) is { } mapped && seen.Add(product.ProductId))
            {
                products.Add(mapped);
            }
        }

        return products;
    }

    /// <summary>
    /// Reads the validation level of a <c>productType</c> word.
    /// </summary>
    /// <param name="productType">The word.</param>
    /// <returns>The level, or <see langword="null"/> for a product that is not a TLS certificate.</returns>
    public static CertificateValidationLevel? LevelOf(string? productType)
    {
        return productType switch
        {
            DomainValidated => CertificateValidationLevel.Domain,
            OrganizationValidated => CertificateValidationLevel.Organization,
            ExtendedValidated => CertificateValidationLevel.Extended,
            _ => null,
        };
    }

    /// <summary>
    /// Builds one product, or nothing when it is not a TLS certificate with a documented term.
    /// </summary>
    /// <param name="product">The priced product.</param>
    /// <param name="currency">The account's currency, or <see langword="null"/> when Sectigo sent none that is valid.</param>
    /// <returns>The product, or <see langword="null"/>.</returns>
    private static CertificateProduct? ToProduct(SectigoPricedProduct product, string? currency)
    {
        if (product.ProductId <= 0 || string.IsNullOrWhiteSpace(product.Name) || LevelOf(product.ProductType) is not { } level)
        {
            return null;
        }

        var terms = product.Terms.Where(term => SectigoTerms.MonthsOf(term.Days) is not null).ToList();
        if (terms.Count == 0)
        {
            return null;
        }

        var maxSeats = terms.Max(term => term.MaxSeats);
        var coverage = maxSeats > 1
            ? CertificateCoverage.MultiDomain
            : product.Name.Contains(WildcardWord, StringComparison.OrdinalIgnoreCase)
                ? CertificateCoverage.Wildcard
                : CertificateCoverage.Single;
        var months = terms
            .Select(term => SectigoTerms.MonthsOf(term.Days) ?? 0)
            .Distinct()
            .Order()
            .ToList();
        var cheapestEntry = terms.OrderBy(term => term.Days).ThenBy(term => term.MinSeats).First();
        var costed = currency is not null && cheapestEntry.Price >= 0;
        return new CertificateProduct(
            product.ProductId.ToString(CultureInfo.InvariantCulture),
            product.Name.Trim(),
            level,
            coverage,
            coverage == CertificateCoverage.MultiDomain ? maxSeats : 0,
            months)
        {
            Cost = costed ? cheapestEntry.Price : null,
            Currency = costed ? currency : null,
        };
    }

    /// <summary>
    /// The shape of an ISO 4217 currency code.
    /// </summary>
    /// <returns>The pattern of three upper case letters.</returns>
    [GeneratedRegex("^[A-Z]{3}$", RegexOptions.CultureInvariant)]
    private static partial Regex CurrencyPattern();
}
