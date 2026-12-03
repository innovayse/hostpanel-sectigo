using Hostpanel.Sdk.Plugins.Store;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Tests.Support;

/// <summary>
/// An in-memory plugin store whose writes can be made to fail, to test a crash between the vendor call and the record.
/// </summary>
internal sealed class FailingPluginStore : InMemoryPluginStore
{
    /// <summary>
    /// Gets or sets whether every write throws.
    /// </summary>
    public bool FailWrites { get; set; }

    /// <summary>
    /// Writes a value, or throws while <see cref="FailWrites"/> is set.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the value is written.</returns>
    /// <exception cref="InvalidOperationException">Writes are set to fail.</exception>
    public override Task SetAsync(string key, string value, CancellationToken ct)
    {
        return FailWrites ? throw new InvalidOperationException("The store is down.") : base.SetAsync(key, value, ct);
    }
}
