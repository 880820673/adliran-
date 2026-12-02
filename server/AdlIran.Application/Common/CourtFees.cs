using AdlIran.Domain;

namespace AdlIran.Application.Common;

public static class CourtFees
{
    public static long For(RequestKind kind) => kind switch
    {
        RequestKind.Ekharnameh => 250_000,
        RequestKind.Dadkhast => 500_000,
        RequestKind.Shekvaieh => 200_000,
        RequestKind.Layeh => 150_000,
        _ => 250_000
    };
}
