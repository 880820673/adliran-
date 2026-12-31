using AdlIran.Application.Abstractions;
using AdlIran.Application.Common;
using AdlIran.Application.Contracts;
using AdlIran.Domain;
using Microsoft.EntityFrameworkCore;

namespace AdlIran.Application.Services;

/// <summary>
/// کیف پول کاربر: افزایش موجودی (شبیه‌سازی‌شده) و برداشت برای کارمزد مشاوره یا هزینهٔ خدمات.
/// </summary>
public class WalletService(IApplicationDbContext db)
{
    public const long MinTopUpAmount = 10_000;
    public const long MaxTopUpAmount = 50_000_000;

    public async Task<WalletDto> GetAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
        {
            throw AppErrors.NotFound();
        }

        var transactions = await db.WalletTransactions
            .Where(t => t.UserId == userId)
            .OrderByDescending(t => t.CreatedAt)
            .Take(100)
            .ToListAsync(cancellationToken);

        return new WalletDto(
            user.WalletBalance,
            transactions.Select(ToDto).ToList());
    }

    public async Task<WalletDto> TopUpAsync(
        Guid userId,
        long amount,
        CancellationToken cancellationToken = default)
    {
        if (amount < MinTopUpAmount)
        {
            throw AppErrors.BadRequest("حداقل مبلغ افزایش موجودی ۱۰٬۰۰۰ تومان است.");
        }

        if (amount > MaxTopUpAmount)
        {
            throw AppErrors.BadRequest("حداکثر مبلغ افزایش موجودی ۵۰٬۰۰۰٬۰۰۰ تومان است.");
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
        {
            throw AppErrors.NotFound();
        }

        user.WalletBalance += amount;
        db.WalletTransactions.Add(new WalletTransaction
        {
            UserId = userId,
            Amount = amount,
            BalanceAfter = user.WalletBalance,
            Type = "TopUp",
            Title = "افزایش موجودی کیف پول",
            CreatedAt = DateTime.UtcNow
        });

        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(userId, cancellationToken);
    }

    /// <summary>
    /// برداشت از کیف پول بدون ذخیره‌سازی؛ موجودی بررسی و کم می‌شود و تراکنش به context اضافه می‌شود
    /// تا همراه با تغییرات همان عملیات (پرداخت) یک‌جا ذخیره شود.
    /// </summary>
    public async Task<long> DebitInPlaceAsync(
        Guid userId,
        long amount,
        string type,
        string title,
        Guid? referenceId,
        CancellationToken cancellationToken = default)
    {
        if (amount <= 0)
        {
            throw AppErrors.BadRequest("مبلغ پرداخت معتبر نیست.");
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
        {
            throw AppErrors.NotFound();
        }

        if (user.WalletBalance < amount)
        {
            throw AppErrors.BadRequest(
                $"موجودی کیف پول کافی نیست. مبلغ لازم {amount:N0} تومان و موجودی فعلی {user.WalletBalance:N0} تومان است. لطفاً از بخش کیف پول موجودی را افزایش دهید یا «پرداخت مستقیم» را انتخاب کنید.");
        }

        user.WalletBalance -= amount;
        db.WalletTransactions.Add(new WalletTransaction
        {
            UserId = userId,
            Amount = -amount,
            BalanceAfter = user.WalletBalance,
            Type = type,
            Title = title,
            ReferenceId = referenceId,
            CreatedAt = DateTime.UtcNow
        });

        return user.WalletBalance;
    }

    public static string NormalizePaymentMethod(string? method) =>
        string.Equals(method?.Trim(), "wallet", StringComparison.OrdinalIgnoreCase) ? "Wallet" : "Direct";

    public static string PaymentMethodLabel(string? method) =>
        NormalizePaymentMethod(method) == "Wallet" ? "کیف پول" : "پرداخت مستقیم";

    private static WalletTransactionDto ToDto(WalletTransaction transaction) => new(
        transaction.Id,
        transaction.Amount,
        transaction.BalanceAfter,
        transaction.Type,
        TypeLabel(transaction.Type),
        transaction.Title,
        transaction.ReferenceId,
        transaction.CreatedAt);

    private static string TypeLabel(string? type) => type switch
    {
        "TopUp" => "افزایش موجودی",
        "AdvisorFee" => "کارمزد مشاوره هوشمند",
        "ServiceFee" => "هزینه خدمات ارسال به دفتر قضایی",
        _ => "تراکنش کیف پول"
    };
}