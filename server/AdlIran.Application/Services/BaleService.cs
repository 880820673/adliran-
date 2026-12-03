using System.Globalization;
using System.Security.Cryptography;
using AdlIran.Application.Abstractions;
using AdlIran.Application.Common;
using AdlIran.Application.Contracts;
using AdlIran.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AdlIran.Application.Services;

public class BaleService(
    IApplicationDbContext db,
    IBaleMessenger messenger,
    ILogger<BaleService> logger)
{
    private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const int LinkCodeLength = 8;
    private static readonly TimeSpan LinkCodeLifetime = TimeSpan.FromMinutes(10);

    public async Task<BaleStatusDto> GetStatusAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await db.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.BaleChatId, u.BaleLinkedAt })
            .FirstOrDefaultAsync(cancellationToken);

        if (user is null)
        {
            throw AppErrors.NotFound();
        }

        return new BaleStatusDto(
            messenger.IsEnabled,
            !string.IsNullOrWhiteSpace(user.BaleChatId),
            user.BaleLinkedAt,
            messenger.BotUsername);
    }

    public async Task<BaleLinkCodeDto> CreateLinkCodeAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (!messenger.IsEnabled)
        {
            throw AppErrors.BadRequest("اتصال به بله هنوز توسط مدیر سامانه فعال نشده است.");
        }

        var userExists = await db.Users.AnyAsync(u => u.Id == userId, cancellationToken);
        if (!userExists)
        {
            throw AppErrors.NotFound();
        }

        var now = DateTime.UtcNow;
        var previous = await db.BaleLinkCodes
            .Where(c => c.UserId == userId && c.UsedAt == null && c.ExpiresAt > now)
            .ToListAsync(cancellationToken);

        foreach (var item in previous)
        {
            item.UsedAt = now;
        }

        var code = GenerateLinkCode();
        db.BaleLinkCodes.Add(new BaleLinkCode
        {
            UserId = userId,
            Code = code,
            ExpiresAt = now.Add(LinkCodeLifetime),
            CreatedAt = now
        });

        await db.SaveChangesAsync(cancellationToken);

        var username = messenger.BotUsername;
        var deepLink = username is null ? null : $"https://ble.ir/{username}?start={code}";

        return new BaleLinkCodeDto(
            code,
            deepLink,
            username,
            (int)LinkCodeLifetime.TotalSeconds);
    }

    public async Task UnlinkAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
        {
            throw AppErrors.NotFound();
        }

        user.BaleChatId = null;
        user.BaleLinkedAt = null;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task HandleUpdateAsync(BaleUpdateDto update, CancellationToken cancellationToken = default)
    {
        var message = update.Message;
        if (message?.Chat is null || message.Chat.Id == 0)
        {
            return;
        }

        var chatId = message.Chat.Id.ToString(CultureInfo.InvariantCulture);
        if (!string.IsNullOrWhiteSpace(message.Chat.Type)
            && !string.Equals(message.Chat.Type, "private", StringComparison.OrdinalIgnoreCase))
        {
            await ReplyAsync(
                chatId,
                "برای اتصال حساب، لطفاً در گفتگوی خصوصی با بازوی عدل برتر پیام دهید.",
                cancellationToken);
            return;
        }

        var text = (message.Text ?? string.Empty).Trim();
        var firstSpace = text.IndexOf(' ');
        var command = (firstSpace < 0 ? text : text[..firstSpace]).ToLowerInvariant();
        var argument = firstSpace < 0
            ? string.Empty
            : text[(firstSpace + 1)..].Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty;

        switch (command)
        {
            case "/start":
                await HandleStartAsync(chatId, argument, cancellationToken);
                break;
            case "/unlink":
                await HandleUnlinkAsync(chatId, cancellationToken);
                break;
            case "/status":
                await HandleStatusAsync(chatId, cancellationToken);
                break;
            case "/help":
            default:
                await ReplyAsync(chatId, HelpText(), cancellationToken);
                break;
        }
    }

    private async Task HandleStartAsync(string chatId, string code, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            await ReplyAsync(
                chatId,
                "سلام 👋\nبه بازوی عدل برتر خوش آمدید.\n\nبرای اتصال حساب، وارد سامانه عدل برتر شوید، در صفحه «پرونده کاربری» بخش «اتصال به بله» را باز کنید و کد اتصال را بگیرید. سپس همان کد را به شکل زیر ارسال کنید:\n/start CODE",
                cancellationToken);
            return;
        }

        var now = DateTime.UtcNow;
        var link = await db.BaleLinkCodes
            .Include(c => c.User)
            .FirstOrDefaultAsync(
                c => c.Code == code.ToUpperInvariant() && c.UsedAt == null && c.ExpiresAt > now,
                cancellationToken);

        if (link?.User is null)
        {
            await ReplyAsync(
                chatId,
                "کد اتصال معتبر نیست یا منقضی شده است. لطفاً از سامانه عدل برتر کد جدید بگیرید.",
                cancellationToken);
            return;
        }

        var user = link.User;
        var otherAccounts = await db.Users
            .Where(u => u.BaleChatId == chatId && u.Id != user.Id)
            .ToListAsync(cancellationToken);

        foreach (var other in otherAccounts)
        {
            other.BaleChatId = null;
            other.BaleLinkedAt = null;
        }

        user.BaleChatId = chatId;
        user.BaleLinkedAt = now;
        link.UsedAt = now;
        await db.SaveChangesAsync(cancellationToken);

        var name = $"{user.FirstName} {user.LastName}".Trim();
        await ReplyAsync(
            chatId,
            $"✅ حساب {(string.IsNullOrWhiteSpace(name) ? "شما" : name)} با موفقیت به بله متصل شد.\nاز این پس کد ورود و اعلان‌های تیکت و وضعیت درخواست‌ها از همین‌جا ارسال می‌شود.",
            cancellationToken);
    }

    private async Task HandleUnlinkAsync(string chatId, CancellationToken cancellationToken)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.BaleChatId == chatId, cancellationToken);
        if (user is null)
        {
            await ReplyAsync(chatId, "حسابی به این گفتگو متصل نیست.", cancellationToken);
            return;
        }

        user.BaleChatId = null;
        user.BaleLinkedAt = null;
        await db.SaveChangesAsync(cancellationToken);
        await ReplyAsync(chatId, "اتصال حساب شما از بله قطع شد.", cancellationToken);
    }

    private async Task HandleStatusAsync(string chatId, CancellationToken cancellationToken)
    {
        var user = await db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.BaleChatId == chatId, cancellationToken);

        if (user is null)
        {
            await ReplyAsync(chatId, "حسابی به این گفتگو متصل نیست.", cancellationToken);
            return;
        }

        var name = $"{user.FirstName} {user.LastName}".Trim();
        await ReplyAsync(
            chatId,
            $"حساب متصل: {(string.IsNullOrWhiteSpace(name) ? "کاربر عدل برتر" : name)}\nشماره همراه: {MaskMobile(user.Mobile)}",
            cancellationToken);
    }

    private async Task ReplyAsync(string chatId, string text, CancellationToken cancellationToken)
    {
        var sent = await messenger.SendMessageAsync(chatId, text, cancellationToken);
        if (!sent)
        {
            logger.LogWarning("Could not send Bale reply to chat {ChatId}.", chatId);
        }
    }

    private static string GenerateLinkCode()
    {
        Span<char> buffer = stackalloc char[LinkCodeLength];
        for (var i = 0; i < buffer.Length; i++)
        {
            buffer[i] = CodeAlphabet[RandomNumberGenerator.GetInt32(CodeAlphabet.Length)];
        }

        return new string(buffer);
    }

    private static string MaskMobile(string mobile) =>
        mobile.Length >= 11
            ? $"{mobile[..4]}***{mobile[^4..]}"
            : mobile;

    private static string HelpText() =>
        "راهنمای بازوی عدل برتر:\n\n" +
        "/start CODE — اتصال حساب با کد اتصال\n" +
        "/status — مشاهده وضعیت اتصال\n" +
        "/unlink — قطع اتصال حساب\n" +
        "/help — نمایش همین راهنما";
}
