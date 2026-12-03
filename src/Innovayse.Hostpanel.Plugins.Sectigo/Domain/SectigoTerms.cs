namespace Innovayse.Hostpanel.Plugins.Sectigo.Domain;

/// <summary>
/// The validity periods Sectigo sells, as the <c>days</c> of AutoApplyOrder and the <c>productTermDays</c> of
/// getAvailableProducts, and the months the host speaks in. Only the documented values are mapped: 30, 90 and 365 days and
/// the multi-year bundles of 730, 1095, 1461 and 1826 days.
/// </summary>
public static class SectigoTerms
{
    /// <summary>
    /// The documented terms: the months the host sees and the days Sectigo takes.
    /// </summary>
    private static readonly (int Months, int Days)[] Known =
    [
        (1, 30),
        (3, 90),
        (12, 365),
        (24, 730),
        (36, 1095),
        (48, 1461),
        (60, 1826),
    ];

    /// <summary>
    /// Finds the days of a term in months.
    /// </summary>
    /// <param name="months">The term the host ordered.</param>
    /// <returns>The days Sectigo takes, or <see langword="null"/> when the term is not one Sectigo sells.</returns>
    public static int? DaysOf(int months)
    {
        foreach (var term in Known)
        {
            if (term.Months == months)
            {
                return term.Days;
            }
        }

        return null;
    }

    /// <summary>
    /// Finds the months of a term in days.
    /// </summary>
    /// <param name="days">The term Sectigo lists.</param>
    /// <returns>The months, or <see langword="null"/> when the days are not a documented term.</returns>
    public static int? MonthsOf(int days)
    {
        foreach (var term in Known)
        {
            if (term.Days == days)
            {
                return term.Months;
            }
        }

        return null;
    }
}
