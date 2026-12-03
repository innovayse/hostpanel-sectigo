namespace Innovayse.Hostpanel.Plugins.Sectigo.Infrastructure.Configuration;

/// <summary>
/// How much of an answer the plugin reads and for how long. An answer that is larger than the size limit, or that is not
/// complete when the deadline passes, is thrown, so a slow or endless answer cannot hold a worker.
/// </summary>
/// <param name="Deadline">The longest a call may take from sending the request to reading the last byte of the answer.</param>
/// <param name="MaxBodyBytes">The most bytes of an answer the plugin reads.</param>
internal sealed record SectigoLimits(TimeSpan Deadline, int MaxBodyBytes)
{
    /// <summary>
    /// The seconds a call may take.
    /// </summary>
    private const int DeadlineSeconds = 60;

    /// <summary>
    /// The size of an answer the plugin reads at most, in bytes (2 MiB: a certificate with its chain is a few KiB, the
    /// product list of an account some tens of KiB).
    /// </summary>
    private const int BodyBytes = 2 * 1024 * 1024;

    /// <summary>
    /// Gets the limits a provider uses.
    /// </summary>
    public static SectigoLimits Default { get; } = new(TimeSpan.FromSeconds(DeadlineSeconds), BodyBytes);
}
