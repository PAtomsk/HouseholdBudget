namespace HouseholdBudget.Data;

public static class Money
{
    // 12.50 zł -> 1250 grosze
    public static long ToGrosze(decimal zloty) =>
        (long)Math.Round(zloty * 100m, MidpointRounding.AwayFromZero);

    // 1250 grosze -> 12.50 zł
    public static decimal ToZloty(long grosze) => grosze / 100m;
}