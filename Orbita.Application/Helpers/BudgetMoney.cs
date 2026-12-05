namespace Orbita.Application.Helpers;

public static class BudgetMoney
{
    public static long ToKopecks(decimal rub)
    {
        var scaled = rub * 100m;
        if (decimal.Truncate(scaled) != scaled)
            throw new InvalidOperationException("The legacy API requires whole kopecks.");
        return checked((long)scaled);
    }

}
