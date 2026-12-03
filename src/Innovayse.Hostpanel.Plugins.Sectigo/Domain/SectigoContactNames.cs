using Hostpanel.Sdk.Plugins.Certificates;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Domain;

/// <summary>
/// The forename and the surname of the applicant representative of an OV or EV order, as AutoApplyOrder takes them
/// (<c>appRepForename</c>, <c>appRepSurname</c>). The host's <see cref="CertificateOrganizationContact.GivenName"/> and
/// <see cref="CertificateOrganizationContact.FamilyName"/> are used when both are set. Otherwise the full contact name is
/// split: the last word is the surname and the words before it the forename, and a name of one word is sent as both,
/// because Sectigo needs both when it performs the callback.
/// </summary>
public static class SectigoContactNames
{
    /// <summary>
    /// Gives the forename and the surname of a contact.
    /// </summary>
    /// <param name="contact">The organization contact.</param>
    /// <returns>The forename and the surname, trimmed.</returns>
    public static (string Forename, string Surname) Of(CertificateOrganizationContact contact)
    {
        if (!string.IsNullOrWhiteSpace(contact.GivenName) && !string.IsNullOrWhiteSpace(contact.FamilyName))
        {
            return (contact.GivenName.Trim(), contact.FamilyName.Trim());
        }

        return Split(contact.ContactName);
    }

    /// <summary>
    /// Splits a full name.
    /// </summary>
    /// <param name="contactName">The full name.</param>
    /// <returns>The forename and the surname, trimmed.</returns>
    public static (string Forename, string Surname) Split(string contactName)
    {
        var words = contactName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return words.Length switch
        {
            0 => (string.Empty, string.Empty),
            1 => (words[0], words[0]),
            _ => (string.Join(' ', words[..^1]), words[^1]),
        };
    }
}
