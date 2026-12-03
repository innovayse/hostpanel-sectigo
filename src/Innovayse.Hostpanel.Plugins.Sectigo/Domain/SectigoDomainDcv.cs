namespace Innovayse.Hostpanel.Plugins.Sectigo.Domain;

/// <summary>
/// The validation of one name of a multi-domain order, as GetMDCDomainDetails answers it.
/// </summary>
/// <param name="Domain">The name, lower case.</param>
/// <param name="Method">The <c>dcvMethod</c> word, or <see langword="null"/>.</param>
/// <param name="Status">The <c>dcvStatus</c> word, for example <c>Validated</c>, or <see langword="null"/>.</param>
public sealed record SectigoDomainDcv(string Domain, string? Method, string? Status)
{
    /// <summary>
    /// The <c>dcvStatus</c> word of a name whose validation is complete.
    /// </summary>
    public const string ValidatedWord = "Validated";

    /// <summary>
    /// Gets whether the name is validated.
    /// </summary>
    public bool IsValidated => string.Equals(Status, ValidatedWord, StringComparison.Ordinal);
}
