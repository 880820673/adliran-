using AdlIran.Application.Abstractions;
using AdlIran.Domain;
using Microsoft.EntityFrameworkCore;

namespace AdlIran.Application.Services;

/// <summary>ساخت فهرست امضاکنندگان بر اساس خواهان‌ها و وکیل/نماینده/قیم هرکدام.</summary>
public static class SignaturePlanner
{
    public static async Task GenerateAsync(IApplicationDbContext db, Guid requestId, CancellationToken cancellationToken)
    {
        if (await db.RequestSignatures.AnyAsync(s => s.RequestId == requestId, cancellationToken))
        {
            return;
        }

        var request = await db.Requests
            .Include(r => r.Parties)
            .Include(r => r.Agents).ThenInclude(a => a.Plaintiffs)
            .Include(r => r.User)
            .FirstOrDefaultAsync(r => r.Id == requestId, cancellationToken);
        if (request is null)
        {
            return;
        }

        var plaintiffs = request.Parties
            .Where(p => p.Role == RequestPartyRole.Plaintiff)
            .OrderBy(p => p.SortOrder)
            .ToList();

        var rows = new List<RequestSignature>();
        var agentGroups = new Dictionary<Guid, (RequestAgent Agent, List<string> Names)>();

        if (plaintiffs.Count == 0)
        {
            rows.Add(new RequestSignature
            {
                RequestId = request.Id,
                SignerName = FullName(request.User?.FirstName, request.User?.LastName, "درخواست‌دهنده"),
                SignerRole = nameof(RequestPartyRole.Plaintiff),
                SignerRoleLabel = "خواهان",
                SortOrder = 0
            });
        }
        else
        {
            var order = 0;
            foreach (var plaintiff in plaintiffs)
            {
                var agent = FindAgentForPlaintiff(request.Agents, plaintiff);
                if (agent is not null)
                {
                    if (!agentGroups.TryGetValue(agent.Id, out var group))
                    {
                        group = (agent, new List<string>());
                        agentGroups[agent.Id] = group;
                    }
                    group.Names.Add(PartyName(plaintiff));
                    continue;
                }

                rows.Add(new RequestSignature
                {
                    RequestId = request.Id,
                    PartyId = plaintiff.Id,
                    SignerName = PartyName(plaintiff),
                    SignerRole = nameof(RequestPartyRole.Plaintiff),
                    SignerRoleLabel = "خواهان",
                    SortOrder = order++
                });
            }

            foreach (var group in agentGroups.Values)
            {
                rows.Add(new RequestSignature
                {
                    RequestId = request.Id,
                    AgentId = group.Agent.Id,
                    SignerName = FullName(group.Agent.FirstName, group.Agent.LastName, AgentRoleLabel(group.Agent.Role)),
                    SignerRole = group.Agent.Role.ToString(),
                    SignerRoleLabel = AgentRoleLabel(group.Agent.Role),
                    RepresentedNames = string.Join("، ", group.Names),
                    SortOrder = order++
                });
            }
        }

        db.RequestSignatures.AddRange(rows);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static RequestAgent? FindAgentForPlaintiff(IEnumerable<RequestAgent> agents, RequestParty plaintiff)
    {
        var code = plaintiff.NationalCode;
        return agents
            .Where(a => a.ForAllPlaintiffs || (!string.IsNullOrWhiteSpace(code) && a.Plaintiffs.Any(p => p.NationalCode == code)))
            .OrderBy(a => a.Role == RequestAgentRole.Lawyer ? 0 : a.Role == RequestAgentRole.Representative ? 1 : 2)
            .ThenBy(a => a.SortOrder)
            .FirstOrDefault();
    }

    private static string PartyName(RequestParty party) =>
        party.Type == RequestPartyType.LegalIranian
            ? (string.IsNullOrWhiteSpace(party.CompanyName) ? "شخص حقوقی" : party.CompanyName!)
            : FullName(party.FirstName, party.LastName, "خواهان");

    private static string FullName(string? firstName, string? lastName, string fallback)
    {
        var name = $"{firstName} {lastName}".Trim();
        return string.IsNullOrWhiteSpace(name) ? fallback : name;
    }

    private static string AgentRoleLabel(RequestAgentRole role) => role switch
    {
        RequestAgentRole.Lawyer => "وکیل",
        RequestAgentRole.Representative => "نماینده",
        RequestAgentRole.Guardian => "قیم",
        _ => "وکیل"
    };
}
