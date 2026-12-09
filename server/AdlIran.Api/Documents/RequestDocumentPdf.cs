using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using AdlIran.Application.Contracts;
using QuestPDF.Drawing;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace AdlIran.Api.Documents;

/// <summary>
/// ساخت نسخهٔ PDF سند درخواست (دادخواست، شکوائیه، لایحه، اظهارنامه) برای پیش‌نمایش مرحلهٔ سوم.
/// چیدمان عیناً بر اساس <c>petition-document.component</c> سمت کلاینت پیاده‌سازی شده است.
/// </summary>
public static class RequestDocumentPdf
{
    private const string FontFamily = "Vazirmatn";

    private static readonly Color FormBorder = Color.FromHex("#b9b9b9");
    private static readonly Color SignatureLine = Color.FromHex("#c2c2c2");

    private static readonly Lazy<bool> FontsReady = new(() =>
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts");
        if (Directory.Exists(directory))
        {
            foreach (var file in Directory.EnumerateFiles(directory, "*.ttf"))
            {
                using var stream = File.OpenRead(file);
                FontManager.RegisterFontFromStream(stream);
            }
        }

        return true;
    });

    public static byte[] Build(RequestDetailDto request)
    {
        _ = FontsReady.Value;
        QuestPDF.Settings.License = LicenseType.Community;

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(12, Unit.Millimetre);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(style => style
                    .FontFamily(FontFamily)
                    .FontSize(9)
                    .LineHeight(1.6f)
                    .DirectionFromRightToLeft());
                page.ContentFromRightToLeft();

                page.Content().Column(column =>
                {
                    column.Spacing(6);

                    // ————— سرصفحه —————
                    column.Item().AlignCenter().Text(request.KindLabel ?? "سند")
                        .FontSize(16).Bold();

                    column.Item().AlignCenter().Row(row =>
                    {
                        row.AutoItem().Text(text =>
                        {
                            text.Span("کد رهگیری: ").SemiBold();
                            text.Span(request.TrackingCode).DirectionFromLeftToRight();
                        });
                        row.ConstantItem(24);
                        row.AutoItem().Text(text =>
                        {
                            text.Span("تاریخ: ").SemiBold();
                            text.Span(FormatJalali(DateTime.Now));
                        });
                    });

                    column.Item().PaddingTop(2).LineHorizontal(0.8f).LineColor(Colors.Grey.Medium);

                    // ————— فرم سند (کادر یکپارچه مانند پیش‌نمایش HTML) —————
                    column.Item().Column(form =>
                    {
                        form.Spacing(0);

                        // ————— مشخصات طرفین —————
                        BuildParties(form, request);

                        // ————— مشخصات پرونده (فقط لایحه) —————
                        if (request.Kind == "Layeh" && request.CaseInfo is { } layehCase)
                        {
                            BuildSectionRow(form, "مشخصات پرونده", builder =>
                            {
                                if (!string.IsNullOrWhiteSpace(layehCase.CaseNumber))
                                {
                                    builder.Item().Text(
                                        $"شماره پرونده: {layehCase.CaseNumber} — ردیف فرعی: {layehCase.CaseSubRow}");
                                }

                                if (!string.IsNullOrWhiteSpace(layehCase.ArchiveNumber))
                                {
                                    builder.Item().Text($"شماره بایگانی: {layehCase.ArchiveNumber}");
                                }

                                var place = string.Join("، ", new[] { layehCase.ProvinceName, layehCase.CityName }
                                    .Where(value => !string.IsNullOrWhiteSpace(value)));
                                if (place.Length > 0)
                                {
                                    builder.Item().Text($"محل: {place}");
                                }

                                if (!string.IsNullOrWhiteSpace(layehCase.CourtName))
                                {
                                    builder.Item().Text($"مرجع قضایی: {layehCase.CourtName}");
                                }
                            });
                        }

                        // ————— خواسته‌ها —————
                        BuildSectionRow(form, request.Kind == "Layeh" ? "موضوع لایحه" : "تعیین خواسته‌های آن", builder =>
                        {
                            var claims = BuildClaims(request);
                            if (request.Kind == "Layeh" && claims.Count == 1 && claims[0] == "خواسته‌ای ثبت نشده است.")
                            {
                                builder.Item().Text("—");
                                return;
                            }

                            for (var index = 0; index < claims.Count; index++)
                            {
                                var number = ToPersianDigits((index + 1).ToString(CultureInfo.InvariantCulture));
                                builder.Item().Text(text =>
                                {
                                    text.Span($"{number}. ").SemiBold();
                                    text.Span(claims[index]);
                                });
                            }
                        });

                        // ————— دلایل و مستندات —————
                        BuildSectionRow(
                            form,
                            request.Kind == "Dadkhast" ? "دلایل و مستندات دادخواست" : "دلایل و مستندات",
                            builder =>
                        {
                            foreach (var reason in BuildReasons(request))
                            {
                                builder.Item().Text(text =>
                                {
                                    text.Span("• ").SemiBold();
                                    text.Span(reason);
                                });
                            }
                        });

                        // ————— متن سند و امضا —————
                        form.Item().Element(BodyBox).Column(body =>
                        {
                            body.Spacing(4);
                            body.Item().Text(BuildAddressee(request)).SemiBold();
                            body.Item().Text("با سلام و احترام،");

                            var content = HtmlToPlainText(request.Content);
                            if (!string.IsNullOrWhiteSpace(content))
                            {
                                body.Item().Text(content);
                            }

                            body.Item().PaddingTop(8).ShowEntire().Column(sign =>
                            {
                                sign.Spacing(0);
                                sign.Item().LineHorizontal(0.8f, Unit.Point)
                                    .LineColor(SignatureLine)
                                    .LineDashPattern(new[] { 2f, 2f }, Unit.Point);

                                var signers = BuildSigners(request);
                                sign.Item().PaddingTop(6).Row(row =>
                                {
                                    row.RelativeItem().Text(text =>
                                    {
                                        text.Span("با تجدید احترام — ").SemiBold();
                                        text.Span(string.Join("، ", signers)).Bold();
                                    });
                                    row.ConstantItem(12);
                                    row.AutoItem().AlignBottom().Text(text =>
                                    {
                                        text.DefaultTextStyle(style => style.FontSize(8.5f).FontColor(Colors.Grey.Darken2));
                                        text.Span("تاریخ: ");
                                        text.Span(FormatJalali(DateTime.Now));
                                    });
                                });
                            });
                        });
                    });
                });

                page.Footer().AlignCenter().Text(text =>
                {
                    text.DefaultTextStyle(style => style.FontSize(8).FontColor(Colors.Grey.Darken1));
                    text.Span("صفحه ");
                    text.CurrentPageNumber();
                    text.Span(" از ");
                    text.TotalPages();
                });
            });
        }).GeneratePdf();
    }

    private static void BuildParties(ColumnDescriptor column, RequestDetailDto request)
    {
        var groups = BuildPartyGroups(request);

        column.Item().Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.ConstantColumn(68);   // نقش
                columns.RelativeColumn(1.05f); // نام
                columns.RelativeColumn(1.5f);  // نام خانوادگی / کد / تماس
                columns.RelativeColumn(0.85f); // نام پدر
                columns.RelativeColumn(0.7f);  // شغل
                columns.RelativeColumn(1.6f);  // آدرس
            });

            table.Header(header =>
            {
                header.Cell().Element(HeaderCell).Text("مشخصات طرفین");
                header.Cell().Element(HeaderCell).Text("نام");
                header.Cell().Element(HeaderCell).Text("نام خانوادگی / کد ملی / تماس");
                header.Cell().Element(HeaderCell).Text("نام پدر");
                header.Cell().Element(HeaderCell).Text("شغل");
                header.Cell().Element(HeaderCell).Text("آدرس");
            });

            foreach (var group in groups)
            {
                if (group.Rows.Count == 0)
                {
                    table.Cell().Element(RoleCell).Text(group.Label).SemiBold();
                    table.Cell().Element(BodyCell).Column(cell =>
                    {
                        cell.Item().Text("—");
                    });
                    table.Cell().Element(BodyCell).Text(string.Empty);
                    table.Cell().Element(BodyCell).Text(string.Empty);
                    table.Cell().Element(BodyCell).Text(string.Empty);
                    table.Cell().Element(BodyCell).Text(string.Empty);
                    continue;
                }

                for (var index = 0; index < group.Rows.Count; index++)
                {
                    var row = group.Rows[index];
                    table.Cell().Element(RoleCell).Text(index == 0 ? group.Label : string.Empty).SemiBold();
                    table.Cell().Element(BodyCell).Text(row.Name);

                    table.Cell().Element(BodyCell).Column(cell =>
                    {
                        cell.Item().Text(row.Family);
                        if (!string.IsNullOrWhiteSpace(row.Relation))
                        {
                            cell.Item().Text(row.Relation).FontSize(8).FontColor(Colors.Grey.Darken2);
                        }

                        if (!string.IsNullOrWhiteSpace(row.NationalCode))
                        {
                            cell.Item().Text(text =>
                            {
                                text.Span($"{row.CodeLabel}: ").FontSize(8);
                                text.Span(row.NationalCode).FontSize(8).DirectionFromLeftToRight();
                            });
                        }

                        if (!string.IsNullOrWhiteSpace(row.Mobile))
                        {
                            cell.Item().Text(text =>
                            {
                                text.Span("تماس: ").FontSize(8);
                                text.Span(row.Mobile).FontSize(8).DirectionFromLeftToRight();
                            });
                        }
                    });

                    table.Cell().Element(BodyCell).Text(row.Father);
                    table.Cell().Element(BodyCell).Text(row.Job);
                    table.Cell().Element(BodyCell).Text(row.Address);
                }
            }
        });
    }

    private static void BuildSectionRow(ColumnDescriptor column, string title, Action<ColumnDescriptor> body)
    {
        column.Item().Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.ConstantColumn(96);
                columns.RelativeColumn();
            });

            table.Cell().Element(SectionLabelCell).Text(title).SemiBold().FontSize(9.5f);
            table.Cell().Element(SectionBodyCell).Column(cell =>
            {
                cell.Spacing(2);
                body(cell);
            });
        });
    }

    private static IContainer HeaderCell(IContainer container) => container
        .Border(0.6f)
        .BorderColor(FormBorder)
        .PaddingVertical(4)
        .PaddingHorizontal(3)
        .AlignCenter()
        .AlignMiddle();

    private static IContainer BodyCell(IContainer container) => container
        .Border(0.6f)
        .BorderColor(FormBorder)
        .PaddingVertical(3)
        .PaddingHorizontal(3)
        .AlignMiddle();

    private static IContainer RoleCell(IContainer container) => container
        .Border(0.6f)
        .BorderColor(FormBorder)
        .PaddingVertical(3)
        .PaddingHorizontal(3)
        .AlignCenter()
        .AlignMiddle();

    private static IContainer SectionLabelCell(IContainer container) => container
        .Border(0.6f)
        .BorderColor(FormBorder)
        .PaddingVertical(6)
        .PaddingHorizontal(6)
        .AlignCenter()
        .AlignMiddle();

    private static IContainer SectionBodyCell(IContainer container) => container
        .Border(0.6f)
        .BorderColor(FormBorder)
        .PaddingVertical(6)
        .PaddingHorizontal(8);

    private static IContainer BodyBox(IContainer container) => container
        .BorderLeft(0.6f)
        .BorderRight(0.6f)
        .BorderBottom(0.6f)
        .BorderColor(FormBorder)
        .MinHeight(160, Unit.Point)
        .Padding(12);

    // ————— داده‌ها —————

    private sealed record PartyRow(
        string Name,
        string Family,
        string NationalCode,
        string CodeLabel,
        string Mobile,
        string Father,
        string Job,
        string Address,
        string? Relation);

    private sealed record PartyGroup(string Label, List<PartyRow> Rows);

    private static List<PartyGroup> BuildPartyGroups(RequestDetailDto request)
    {
        var plaintiffs = BuildPartyRows(request, "Plaintiff");

        // در لایحه، ارائه‌دهنده همان کاربر است؛ اگر طرفی ذخیره نشده باشد از مشخصات کاربر پر می‌شود.
        if (request.Kind == "Layeh" && plaintiffs.Count == 0)
        {
            plaintiffs.Add(new PartyRow(
                FirstNonEmpty(request.Citizen.FirstName) ?? "—",
                FirstNonEmpty(request.Citizen.LastName) ?? "—",
                FirstNonEmpty(request.Citizen.NationalCode) ?? string.Empty,
                "کد ملی",
                FirstNonEmpty(request.Citizen.Mobile) ?? string.Empty,
                FirstNonEmpty(request.Citizen.FatherName) ?? "—",
                "—",
                FirstNonEmpty(request.Citizen.Address) ?? "—",
                null));
        }

        var plaintiffNames = plaintiffs
            .Select(row => $"{row.Name} {row.Family}".Trim())
            .Where(name => name.Length > 0 && name != "—")
            .ToList();

        return new List<PartyGroup>
        {
            new(PlaintiffLabel(request.Kind), plaintiffs),
            new(DefendantLabel(request.Kind), BuildPartyRows(request, "Defendant")),
            new("وکیل", BuildAgentRows(request, "Lawyer", "به وکالت", plaintiffs, plaintiffNames)),
            new("نماینده", BuildAgentRows(request, "Representative", "به نمایندگی", plaintiffs, plaintiffNames)),
            new("قیم", BuildAgentRows(request, "Guardian", "به قیمومت", plaintiffs, plaintiffNames)),
        }
        .Where(group => request.Kind != "Layeh" || group.Rows.Count > 0)
        // ردیف وکیل/نماینده/قیم فقط وقتی نمایش داده می‌شود که واقعاً ثبت شده باشد.
        .Where(group => group.Rows.Count > 0 || (group.Label != "وکیل" && group.Label != "نماینده" && group.Label != "قیم"))
        .ToList();
    }

    private static string PlaintiffLabel(string? kind) => kind switch
    {
        "Shekvaieh" => "شاکی",
        "Layeh" => "ارائه‌دهنده",
        "Ekharnameh" => "اظهارکننده",
        _ => "خواهان"
    };

    private static string DefendantLabel(string? kind) => kind switch
    {
        "Shekvaieh" => "مشتکی‌عنه",
        "Ekharnameh" => "مخاطب",
        _ => "خوانده"
    };

    private static List<PartyRow> BuildPartyRows(RequestDetailDto request, string role)
    {
        return request.Parties
            .Where(party => party.Role == role)
            .Select(party => BuildPartyRow(party, request))
            .ToList();
    }

    private static PartyRow BuildPartyRow(RequestPartyDto party, RequestDetailDto request)
    {
        var isLegal = party.Type == "LegalIranian";
        var isCitizen = !string.IsNullOrWhiteSpace(party.NationalCode)
                        && party.NationalCode == request.Citizen.NationalCode;

        var nationalCode = FirstNonEmpty(
            party.NationalCode,
            isLegal ? party.LegalId : null,
            isCitizen ? request.Citizen.NationalCode : null) ?? string.Empty;

        var mobile = FirstNonEmpty(
            party.Mobile,
            isCitizen ? request.Citizen.Mobile : null) ?? string.Empty;

        var father = FirstNonEmpty(
            party.FatherName,
            isCitizen ? request.Citizen.FatherName : null) ?? "—";

        var address = FirstNonEmpty(
            party.Address,
            isCitizen ? request.Citizen.Address : null) ?? "—";

        return new PartyRow(
            FirstNonEmpty(isLegal ? party.CompanyName : party.FirstName) ?? "—",
            isLegal ? "—" : FirstNonEmpty(party.LastName) ?? "—",
            nationalCode,
            isLegal ? "شناسه ملی" : "کد ملی",
            mobile,
            father,
            "—",
            address,
            null);
    }

    private static List<PartyRow> BuildAgentRows(
        RequestDetailDto request,
        string role,
        string preposition,
        List<PartyRow> plaintiffs,
        List<string> plaintiffNames)
    {
        return request.Agents
            .Where(agent => agent.Role == role)
            .Select(agent => new PartyRow(
                FirstNonEmpty(agent.FirstName) ?? "—",
                FirstNonEmpty(agent.LastName) ?? "—",
                FirstNonEmpty(agent.NationalCode) ?? string.Empty,
                "کد ملی",
                FirstNonEmpty(agent.Mobile) ?? string.Empty,
                "—",
                FirstNonEmpty(agent.RoleLabel) ?? "—",
                "—",
                BuildAgentRelation(agent, preposition, plaintiffs, plaintiffNames)))
            .ToList();
    }

    private static string BuildAgentRelation(
        RequestAgentDto agent,
        string preposition,
        List<PartyRow> plaintiffs,
        List<string> plaintiffNames)
    {
        if (agent.ForAllPlaintiffs)
        {
            return plaintiffNames.Count > 0
                ? $"{preposition} تمام خواهان‌ها ({string.Join("، ", plaintiffNames)})"
                : $"{preposition} تمام خواهان‌ها";
        }

        var names = agent.PlaintiffNationalCodes
            .Select(code => plaintiffs.FirstOrDefault(row => row.NationalCode == code))
            .Where(row => row is not null)
            .Select(row => $"{row!.Name} {row.Family}".Trim())
            .Where(name => name.Length > 0 && name != "—")
            .ToList();

        return names.Count > 0
            ? $"{preposition} خواهان: {string.Join("، ", names)}"
            : $"{preposition} خواهان";
    }

    private static List<string> BuildClaims(RequestDetailDto request)
    {
        var claims = request.Claims
            .Select(claim => string.IsNullOrWhiteSpace(claim.Description)
                ? claim.Subject
                : $"{claim.Subject} — {claim.Description}")
            .Where(claim => !string.IsNullOrWhiteSpace(claim))
            .ToList();

        if (claims.Count == 0 && !string.IsNullOrWhiteSpace(request.Subject))
        {
            claims.Add(request.Subject!);
        }

        return claims.Count > 0 ? claims : new List<string> { "خواسته‌ای ثبت نشده است." };
    }

    private static List<string> BuildReasons(RequestDetailDto request)
    {
        var reasons = new List<string>();

        if (!string.IsNullOrWhiteSpace(request.PowerOfAttorneyUrl))
        {
            reasons.Add("وکالت‌نامه");
        }

        if (!string.IsNullOrWhiteSpace(request.RepresentativeDocUrl))
        {
            reasons.Add("مدارک نمایندگی");
        }

        foreach (var attachment in request.Attachments)
        {
            reasons.Add(FirstNonEmpty(attachment.Title, attachment.FileName) ?? "پیوست");
        }

        foreach (var witness in request.Parties.Where(p => p.Role == "Witness"))
        {
            var name = string.Join(" ", new[] { witness.FirstName, witness.LastName }
                .Where(part => !string.IsNullOrWhiteSpace(part)));
            if (string.IsNullOrWhiteSpace(name))
            {
                name = witness.DisplayName;
            }

            var code = string.IsNullOrWhiteSpace(witness.NationalCode)
                ? string.Empty
                : $" — کد ملی {witness.NationalCode}";
            reasons.Add($"گواه: {name}{code}");
        }

        if (!string.IsNullOrWhiteSpace(request.OtherDocuments))
        {
            foreach (var part in request.OtherDocuments.Split(new[] { '\n', '،', '؛', ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var text = part.Trim();
                if (text.Length > 0)
                {
                    reasons.Add(text);
                }
            }
        }

        if (request.ExpertOpinionRequested)
        {
            reasons.Add("درخواست ارجاع موضوع به کارشناس");
        }

        return reasons.Count > 0 ? reasons : new List<string> { "مدارک و مستندات پیوست" };
    }

    private static string BuildAddressee(RequestDetailDto request)
    {
        if (!string.IsNullOrWhiteSpace(request.CaseInfo?.CourtName))
        {
            return $"ریاست محترم {request.CaseInfo!.CourtName}";
        }

        return request.Kind == "Shekvaieh" ? "ریاست محترم دادسرا" : "ریاست محترم دادگاه";
    }

    private static List<string> BuildSigners(RequestDetailDto request)
    {
        var names = request.Parties
            .Where(party => party.Role == "Plaintiff")
            .Select(party => party.Type == "LegalIranian"
                ? FirstNonEmpty(party.CompanyName)
                : $"{FirstNonEmpty(party.FirstName)} {FirstNonEmpty(party.LastName)}".Trim())
            .Where(name => !string.IsNullOrWhiteSpace(name) && name != "—")
            .Select(name => name!)
            .ToList();

        if (names.Count > 0)
        {
            return names;
        }

        return new List<string> { FirstNonEmpty(request.Citizen.FullName) ?? "—" };
    }

    // ————— ابزارها —————

    private static string FormatJalali(DateTime value)
    {
        var calendar = new PersianCalendar();
        var year = calendar.GetYear(value);
        var month = calendar.GetMonth(value);
        var day = calendar.GetDayOfMonth(value);
        return ToPersianDigits($"{year:0000}/{month:00}/{day:00}");
    }

    private static string ToPersianDigits(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var character in value)
        {
            builder.Append(character switch
            {
                '0' => '۰',
                '1' => '۱',
                '2' => '۲',
                '3' => '۳',
                '4' => '۴',
                '5' => '۵',
                '6' => '۶',
                '7' => '۷',
                '8' => '۸',
                '9' => '۹',
                _ => character
            });
        }

        return builder.ToString();
    }

    private static string HtmlToPlainText(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return string.Empty;
        }

        var text = Regex.Replace(html, @"<\s*br\s*/?\s*>", "\n", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"</\s*(p|div|li|h[1-6])\s*>", "\n", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, "<[^>]+>", " ");
        text = WebUtility.HtmlDecode(text);
        text = text.Replace('\u00a0', ' ');
        text = Regex.Replace(text, @"[ \t]+", " ");
        text = Regex.Replace(text, @"\n{3,}", "\n\n");
        return text.Trim();
    }

    private static string? FirstNonEmpty(params string?[] values)
    {
        foreach (var value in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return null;
    }
}
