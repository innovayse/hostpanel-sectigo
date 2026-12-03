namespace Innovayse.Hostpanel.Plugins.Sectigo.Domain;

/// <summary>
/// The keys of the plugin settings declared in <c>plugin.json</c>, written once so the manifest and the code cannot drift.
/// </summary>
public static class SectigoConfigKeys
{
    /// <summary>
    /// The boolean setting that places every order as a Sectigo test order (<c>test=Y</c>): processed, not billed, and
    /// not a trusted certificate. Empty, or anything but <c>true</c>, means a live order.
    /// </summary>
    public const string TestOrders = "testOrders";
}
