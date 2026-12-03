namespace Innovayse.Hostpanel.Plugins.Sectigo.Infrastructure;

/// <summary>
/// One call to the reseller API: its label, its path and its form fields without the login, which the sender adds. The
/// fields can hold a CSR, names and addresses, so <see cref="ToString"/> prints only their names.
/// </summary>
/// <param name="Operation">The label of the call, for log lines and exception messages.</param>
/// <param name="Path">The absolute path, one of <see cref="Configuration.SectigoPaths"/>.</param>
/// <param name="Fields">The form fields, in the order they are sent.</param>
internal sealed record SectigoCall(string Operation, string Path, IReadOnlyList<KeyValuePair<string, string>> Fields)
{
    /// <summary>
    /// Describes the call with the names of its fields and none of their values.
    /// </summary>
    /// <returns>The masked description.</returns>
    public override string ToString()
    {
        return $"SectigoCall {{ Operation = {Operation}, Path = {Path}, Fields = [{string.Join(", ", Fields.Select(field => field.Key))}] }}";
    }
}
