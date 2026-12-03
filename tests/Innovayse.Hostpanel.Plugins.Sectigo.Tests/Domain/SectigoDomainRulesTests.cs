using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Sectigo.Domain;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Tests.Domain;

/// <summary>
/// The small pure rules: references, order numbers, terms, names, refusals, statuses and contact names.
/// </summary>
public sealed class SectigoDomainRulesTests
{
    /// <summary>
    /// A safe reference of at most 64 characters is the foreign order number as it is; anything else is its SHA-256.
    /// </summary>
    [Fact]
    public void ForeignOrderNumbers_From_KeepsASafeReferenceAndHashesTheRest()
    {
        Assert.Equal("svc-42_a.1", SectigoForeignOrderNumbers.From("svc-42_a.1"));
        var hashed = SectigoForeignOrderNumbers.From("svc 42,a");
        Assert.Matches("^[0-9a-f]{64}$", hashed);
        Assert.Equal(hashed, SectigoForeignOrderNumbers.From("svc 42,a"));
        Assert.Matches("^[0-9a-f]{64}$", SectigoForeignOrderNumbers.From(new string('a', 65)));
        Assert.Throws<ArgumentException>(() => SectigoForeignOrderNumbers.From(string.Empty));
    }

    /// <summary>
    /// Only a positive number of ASCII digits is an order number.
    /// </summary>
    /// <param name="reference">The reference.</param>
    /// <param name="expected">The order number, or null.</param>
    [Theory]
    [InlineData("1234567801", 1234567801L)]
    [InlineData("0", null)]
    [InlineData("-5", null)]
    [InlineData("12a", null)]
    [InlineData("١٢", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    [InlineData("1234567890123456789", null)]
    public void OrderNumbers_TryParse_AcceptsPositiveDigitsOnly(string? reference, long? expected)
    {
        Assert.Equal(expected, SectigoOrderNumbers.TryParse(reference));
    }

    /// <summary>
    /// The documented terms map both ways and nothing else does.
    /// </summary>
    [Fact]
    public void Terms_MapTheDocumentedValuesOnly()
    {
        Assert.Equal(365, SectigoTerms.DaysOf(12));
        Assert.Equal(1826, SectigoTerms.DaysOf(60));
        Assert.Null(SectigoTerms.DaysOf(7));
        Assert.Equal(24, SectigoTerms.MonthsOf(730));
        Assert.Null(SectigoTerms.MonthsOf(366));
    }

    /// <summary>
    /// The names are listed once, lower case, the common name first; one name and its www counterpart is a single order.
    /// </summary>
    [Fact]
    public void DomainNames_ListAndClassifyTheNames()
    {
        var names = SectigoDomainNames.Of(" Shop.Example.Test ", ["www.shop.example.test", "SHOP.example.test", ""]);

        Assert.Equal(["shop.example.test", "www.shop.example.test"], names);
        Assert.True(SectigoDomainNames.IsSingle(names));
        Assert.False(SectigoDomainNames.IsSingle(["a.example.test", "b.example.test"]));
        Assert.Equal("example.test", SectigoDomainNames.AuthorizationDomain("*.example.test"));
    }

    /// <summary>
    /// Only the documented final refusals of an order become a reason; an unknown code gives none.
    /// </summary>
    [Fact]
    public void Refusals_OfOrder_MapsTheDocumentedCodesOnly()
    {
        Assert.Equal(PanelRefusalReason.CsrInvalid, SectigoRefusals.OfOrder(-10));
        Assert.Equal(PanelRefusalReason.CsrInvalid, SectigoRefusals.OfOrder(-40));
        Assert.Equal(PanelRefusalReason.LimitReached, SectigoRefusals.OfOrder(-15));
        Assert.Equal(PanelRefusalReason.AccessDenied, SectigoRefusals.OfOrder(-16));
        Assert.Equal(PanelRefusalReason.ProductUnknown, SectigoRefusals.OfOrder(-116));
        Assert.Equal(PanelRefusalReason.DcvMethodNotAllowed, SectigoRefusals.OfOrder(-70));
        Assert.Null(SectigoRefusals.OfOrder(-14));
        Assert.Null(SectigoRefusals.OfOrder(-999));
    }

    /// <summary>
    /// The status codes of CollectSSL map to the host's statuses; any other code gives none.
    /// </summary>
    [Fact]
    public void Statuses_Of_ReadsTheCollectCodes()
    {
        var now = new DateTimeOffset(2026, 12, 2, 0, 0, 0, TimeSpan.Zero);

        Assert.Equal(CertificateStatus.Issued, SectigoStatuses.Of(2, now.AddDays(1), false, now));
        Assert.Equal(CertificateStatus.Expired, SectigoStatuses.Of(1, now.AddDays(-1), false, now));
        Assert.Equal(CertificateStatus.Validating, SectigoStatuses.Of(0, null, false, now));
        Assert.Equal(CertificateStatus.Pending, SectigoStatuses.Of(-22, null, false, now));
        Assert.Equal(CertificateStatus.Rejected, SectigoStatuses.Of(-20, null, false, now));
        Assert.Equal(CertificateStatus.Cancelled, SectigoStatuses.Of(-20, null, true, now));
        Assert.Equal(CertificateStatus.Revoked, SectigoStatuses.Of(-21, null, false, now));
        Assert.Null(SectigoStatuses.Of(-4, null, false, now));
        Assert.Null(SectigoStatuses.Of(3, null, false, now));
    }

    /// <summary>
    /// The given and family names win; otherwise the full name is split at its last word.
    /// </summary>
    [Fact]
    public void ContactNames_PreferTheNamePartsAndSplitOtherwise()
    {
        var contact = new CertificateOrganizationContact("Org", "1 Street", "City", null, null, "AM", "+1", "Ann Marie Example", "a@example.test", "+2");

        Assert.Equal(("Ann Marie", "Example"), SectigoContactNames.Of(contact));
        Assert.Equal(("Ann", "Marie Example"), SectigoContactNames.Of(contact with { GivenName = "Ann", FamilyName = "Marie Example" }));
        Assert.Equal(("Cher", "Cher"), SectigoContactNames.Split("Cher"));
    }

    /// <summary>
    /// The unique value of an order is derived from its reference, hex and 16 characters; a random one is 16 letters and digits.
    /// </summary>
    [Fact]
    public void UniqueValues_AreStableForAnOrderAndRandomForAReissue()
    {
        Assert.Equal(SectigoUniqueValues.ForOrder("svc-1"), SectigoUniqueValues.ForOrder("svc-1"));
        Assert.NotEqual(SectigoUniqueValues.ForOrder("svc-1"), SectigoUniqueValues.ForOrder("svc-2"));
        Assert.Matches("^[0-9a-f]{16}$", SectigoUniqueValues.ForOrder("svc-1"));
        Assert.Matches("^[0-9a-z]{16}$", SectigoUniqueValues.Create());
    }
}
