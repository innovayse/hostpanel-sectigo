namespace Innovayse.Hostpanel.Plugins.Sectigo.Domain;

/// <summary>
/// The status code of a Sectigo call and the value it answers on success. Sectigo's message is never carried.
/// </summary>
/// <typeparam name="T">The value of a success.</typeparam>
/// <param name="Code">The <c>errorCode</c> of the answer: zero and above is a success, a negative code an error.</param>
/// <param name="Value">The value; set exactly when <paramref name="Code"/> is zero or above.</param>
public sealed record SectigoReply<T>(int Code, T? Value)
    where T : class
{
    /// <summary>
    /// Builds the reply of a success.
    /// </summary>
    /// <param name="code">The non negative status code.</param>
    /// <param name="value">The value.</param>
    /// <returns>The reply.</returns>
    public static SectigoReply<T> Accept(int code, T value)
    {
        return new SectigoReply<T>(code, value);
    }

    /// <summary>
    /// Builds the reply of an error.
    /// </summary>
    /// <param name="code">The negative status code.</param>
    /// <returns>The reply without a value.</returns>
    public static SectigoReply<T> Fail(int code)
    {
        return new SectigoReply<T>(code, null);
    }
}
