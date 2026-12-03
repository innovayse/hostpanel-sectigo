namespace Innovayse.Hostpanel.Plugins.Sectigo.Tests.Support;

/// <summary>
/// One order the fake Sectigo holds, with the state CollectSSL reports.
/// </summary>
internal sealed class FakeOrder
{
    /// <summary>
    /// Initializes an order.
    /// </summary>
    /// <param name="number">The order number.</param>
    /// <param name="foreignOrderNumber">The reseller reference it was placed with, or <see langword="null"/>.</param>
    /// <param name="domains">The names, the common name first.</param>
    public FakeOrder(long number, string? foreignOrderNumber, IReadOnlyList<string> domains)
    {
        Number = number;
        ForeignOrderNumber = foreignOrderNumber;
        Domains = domains;
    }

    /// <summary>
    /// Gets the order number.
    /// </summary>
    public long Number { get; }

    /// <summary>
    /// Gets the reseller reference.
    /// </summary>
    public string? ForeignOrderNumber { get; }

    /// <summary>
    /// Gets or sets the names, the common name first.
    /// </summary>
    public IReadOnlyList<string> Domains { get; set; }

    /// <summary>
    /// Gets or sets the status code CollectSSL answers: 2 issued, 0 processing, -20 rejected, -21 revoked, -22 awaiting payment.
    /// </summary>
    public int CollectCode { get; set; }

    /// <summary>
    /// Gets or sets the <c>dcvStatus</c> CollectSSL answers.
    /// </summary>
    public int DcvStatus { get; set; }

    /// <summary>
    /// Gets the names GetMDCDomainDetails reports as validated.
    /// </summary>
    public HashSet<string> ValidatedDomains { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Gets or sets the leaf as DER, once issued.
    /// </summary>
    public byte[]? Leaf { get; set; }

    /// <summary>
    /// Gets or sets the end of the validity as UNIX seconds, once issued.
    /// </summary>
    public long? NotAfter { get; set; }

    /// <summary>
    /// Gets or sets how many reissues Sectigo took.
    /// </summary>
    public int Replacements { get; set; }

    /// <summary>
    /// Gets or sets whether a refund was granted.
    /// </summary>
    public bool Refunded { get; set; }
}
