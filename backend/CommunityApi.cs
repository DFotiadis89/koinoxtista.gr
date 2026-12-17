using System.Security.Claims;

static class CommunityApi
{
    public static void MapCommunities(this WebApplication app)
    {
        var api = app.MapGroup("/api/communities").RequireAuthorization();
        api.MapGet("/", async (ICommunityStore store, ClaimsPrincipal user) =>
            new { login = user.Identity!.Name, groups = await store.List(user.Subject()) });
        api.MapPost("/", (ICommunityStore store, ClaimsPrincipal user, Change input) =>
        {
            var id = Guid.NewGuid();
            var state = new Community { Name = Rules.Text(input.Name), Owner = user.Subject() };
            Audit.Record(state, "create", state.Owner);
            return store.Apply(id, state.Owner, _ => new { id }, write: true, create: state);
        });
        api.MapPost("/{id:guid}/join", (Guid id, ICommunityStore store, ClaimsPrincipal user, Change input) =>
            store.Apply(id, user.Subject(), group =>
            {
                Membership.Join(group, user.Subject(), input.Name);
                Audit.Record(group, "join", user.Subject());
                return new { id };
            }, write: true, join: true));
        api.MapGet("/{id:guid}", (Guid id, ICommunityStore store, ClaimsPrincipal user) =>
            store.Apply(id, user.Subject(), group => View(group, user.Subject())));
        api.MapGet("/{id:guid}/ledger.ods", (Guid id, ICommunityStore store, ClaimsPrincipal user) =>
            store.Apply(id, user.Subject(), group => Results.File(
                Sheet.Export(group, Ledger.Visible(group, user.Subject())), Sheet.Mime, "koinoxtista.ods")));
        api.MapPost("/{id:guid}", (Guid id, ICommunityStore store, ClaimsPrincipal user, Change input) =>
            store.Apply(id, user.Subject(), group => Execute(group, user.Subject(), input), write: true));
    }

    static object View(Community group, Guid person)
    {
        var admin = person == group.Owner;
        return new {
            group.Name, admin,
            units = group.Units.Select(u => new { u.Id, u.Name, u.Shares,
                mine = u.Members.Contains(person), members = u.Members.Count }),
            proposals = group.Proposals.Select(p => Voting.View(p, person)).Reverse(),
            entries = Ledger.Visible(group, person),
            activity = admin ? group.History.TakeLast(25).Reverse().ToArray() : Array.Empty<Activity>()
        };
    }

    internal static object Execute(Community group, Guid person, Change input)
    {
        if (input.Action is not ("open" or "vote")) Rules.Require(group.Owner == person);
        Proposal Poll() => group.Proposals.SingleOrDefault(x => x.Id == input.Proposal)
            ?? throw new RuleError("Άγνωστη πρόταση.");
        string? token = null;
        switch (input.Action)
        {
            case "unit": group.AddUnit(input.Name, input.Shares); break;
            case "invite": token = Membership.Invite(group, input.Unit); break;
            case "open": group.Proposals.Add(Governance.Open(group, person, input)); break;
            case "vote": Voting.Cast(Poll(), input.Unit, person, input.Yes ?? throw new RuleError("Επιλέξτε ψήφο.")); break;
            case "close":
                var poll = Poll();
                if (poll.Closed) throw new RuleError("Η ψηφοφορία έκλεισε.", 409);
                poll.Closed = true;
                break;
            case "expense":
            case "payment":
                if (!Ledger.Post(group, input)) return new { replay = true };
                break;
            default: throw new RuleError("Άγνωστη ενέργεια.");
        }
        Audit.Record(group, input.Action, person);
        return new { token };
    }
}
