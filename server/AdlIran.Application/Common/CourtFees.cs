using AdlIran.Domain;

namespace AdlIran.Application.Common;

public static class CourtFees
{
    public static (long Request, long Office) Breakdown(RequestKind kind) => kind switch
    {
        RequestKind.Ekharnameh => (200_000, 50_000),
        RequestKind.Dadkhast => (450_000, 50_000),
        RequestKind.Shekvaieh => (150_000, 50_000),
        RequestKind.Layeh => (100_000, 50_000),
        _ => (200_000, 50_000)
    };

    public static long RequestShare(RequestKind kind) => Breakdown(kind).Request;

    public static long OfficeShare(RequestKind kind) => Breakdown(kind).Office;

    public static long For(RequestKind kind) => RequestShare(kind) + OfficeShare(kind);
}
