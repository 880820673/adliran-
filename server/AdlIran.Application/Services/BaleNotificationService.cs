using AdlIran.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AdlIran.Application.Services;

public class BaleNotificationService(
    IApplicationDbContext db,
    IBaleMessenger messenger,
    ILogger<BaleNotificationService> logger)
{
    public Task NotifyCitizenTicketReplyAsync(Guid ticketId, string body, CancellationToken cancellationToken = default) =>
        SafeAsync(async () =>
        {
            if (!messenger.IsEnabled)
            {
                return;
            }

            var info = await db.OfficeTickets
                .AsNoTracking()
                .Where(t => t.Id == ticketId)
                .Select(t => new
                {
                    t.Subject,
                    t.CitizenId,
                    TrackingCode = t.Request!.TrackingCode
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (info is null)
            {
                return;
            }

            var chatId = await ChatIdForAsync(info.CitizenId, cancellationToken);
            if (chatId is null)
            {
                return;
            }

            await messenger.SendMessageAsync(
                chatId,
                $"📩 پاسخ جدید دفتر در تیکت «{info.Subject}»\n" +
                $"کد پیگیری درخواست: {info.TrackingCode}\n\n" +
                $"{Preview(body)}\n\n" +
                "برای مشاهده کامل و پاسخ، وارد سامانه عدل برتر شوید.",
                cancellationToken);
        });

    public Task NotifyOfficeTicketReplyAsync(Guid ticketId, string body, CancellationToken cancellationToken = default) =>
        SafeAsync(async () =>
        {
            if (!messenger.IsEnabled)
            {
                return;
            }

            var info = await db.OfficeTickets
                .AsNoTracking()
                .Where(t => t.Id == ticketId)
                .Select(t => new
                {
                    t.Subject,
                    t.OfficeId,
                    TrackingCode = t.Request!.TrackingCode,
                    CitizenName = t.Citizen!.FirstName + " " + t.Citizen.LastName
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (info is null)
            {
                return;
            }

            var chatId = await ChatIdForAsync(info.OfficeId, cancellationToken);
            if (chatId is null)
            {
                return;
            }

            await messenger.SendMessageAsync(
                chatId,
                $"📩 پیام جدید شهروند در تیکت «{info.Subject}»\n" +
                $"کد پیگیری درخواست: {info.TrackingCode}\n" +
                $"فرستنده: {info.CitizenName.Trim()}\n\n" +
                $"{Preview(body)}\n\n" +
                "برای پاسخ، وارد کارتابل دفتر شوید.",
                cancellationToken);
        });

    public Task NotifyCitizenNewTicketAsync(Guid ticketId, CancellationToken cancellationToken = default) =>
        SafeAsync(async () =>
        {
            if (!messenger.IsEnabled)
            {
                return;
            }

            var info = await db.OfficeTickets
                .AsNoTracking()
                .Where(t => t.Id == ticketId)
                .Select(t => new
                {
                    t.Subject,
                    t.Description,
                    t.CitizenId,
                    TrackingCode = t.Request!.TrackingCode
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (info is null)
            {
                return;
            }

            var chatId = await ChatIdForAsync(info.CitizenId, cancellationToken);
            if (chatId is null)
            {
                return;
            }

            await messenger.SendMessageAsync(
                chatId,
                $"🎫 تیکت جدید از دفتر قضایی\n" +
                $"موضوع: {info.Subject}\n" +
                $"کد پیگیری درخواست: {info.TrackingCode}\n\n" +
                $"{Preview(info.Description)}\n\n" +
                "برای مشاهده و پاسخ، وارد سامانه عدل برتر شوید.",
                cancellationToken);
        });

    public Task NotifyCitizenRequestStatusAsync(
        Guid requestId,
        string statusLabel,
        string? note,
        CancellationToken cancellationToken = default) =>
        SafeAsync(async () =>
        {
            if (!messenger.IsEnabled)
            {
                return;
            }

            var info = await db.Requests
                .AsNoTracking()
                .Where(r => r.Id == requestId)
                .Select(r => new { r.TrackingCode, r.UserId })
                .FirstOrDefaultAsync(cancellationToken);

            if (info is null)
            {
                return;
            }

            var chatId = await ChatIdForAsync(info.UserId, cancellationToken);
            if (chatId is null)
            {
                return;
            }

            var text = $"🔔 وضعیت درخواست شما تغییر کرد\n" +
                       $"کد پیگیری: {info.TrackingCode}\n" +
                       $"وضعیت جدید: «{statusLabel}»";

            if (!string.IsNullOrWhiteSpace(note))
            {
                text += $"\n\n{Preview(note)}";
            }

            text += "\n\nبرای مشاهده جزئیات، وارد سامانه عدل برتر شوید.";

            await messenger.SendMessageAsync(chatId, text, cancellationToken);
        });

    private async Task<string?> ChatIdForAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.BaleChatId)
            .FirstOrDefaultAsync(cancellationToken);

    private async Task SafeAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Bale notification failed.");
        }
    }

    private static string Preview(string? value)
    {
        var text = (value ?? string.Empty).Trim();
        return text.Length <= 300 ? text : $"{text[..300]}…";
    }
}
