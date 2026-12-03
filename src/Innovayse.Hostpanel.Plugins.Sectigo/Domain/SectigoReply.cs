namespace Innovayse.Hostpanel.Plugins.Sectigo.Domain;

/// <summary>
/// The status code of a Sectigo call that answers nothing else the plugin needs. Zero and above is a success, a negative
/// code an error the caller decides on. Sectigo's message is never carried.
/// </summary>
/// <param name="Code">The <c>errorCode</c> of the answer.</param>
public sealed record SectigoReply(int Code)
{
    /// <summary>
    /// Gets whether the call succeeded.
    /// </summary>
    public bool Succeeded => Code >= SectigoErrorCodes.Success;
}
