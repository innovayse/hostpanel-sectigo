using Innovayse.Hostpanel.Plugins.Sectigo.Domain;

namespace Innovayse.Hostpanel.Plugins.Sectigo.Application.Interfaces;

/// <summary>
/// The plugin's own record of its open orders, kept in the host's plugin store under the order number: the validation
/// plan and whether the plugin cancelled the order. It holds no CSR, no approver address and no credential. A record is
/// removed once the order has a certificate, so the store's key quota bounds the open orders, not every order ever placed.
/// </summary>
public interface ISectigoOrders
{
    /// <summary>
    /// Reads the record of an order.
    /// </summary>
    /// <param name="orderNumber">The order number.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The record, or <see langword="null"/> when there is none.</returns>
    Task<SectigoOrderRecord?> FindAsync(long orderNumber, CancellationToken ct);

    /// <summary>
    /// Writes the record of an order.
    /// </summary>
    /// <param name="record">The record.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the record is stored.</returns>
    Task SaveAsync(SectigoOrderRecord record, CancellationToken ct);

    /// <summary>
    /// Removes the record of an order; nothing happens when there is none.
    /// </summary>
    /// <param name="orderNumber">The order number.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the record is gone.</returns>
    Task RemoveAsync(long orderNumber, CancellationToken ct);
}
