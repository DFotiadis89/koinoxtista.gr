using System.IO.Compression;
using System.Text.Json;
using System.Xml.Linq;

static void Check(bool ok, string description)
{
    if (!ok) throw new Exception(description);
    Console.WriteLine("OK " + description);
}
static void Reject(Action action, string description)
{
    try { action(); } catch (RuleError) { Console.WriteLine("OK " + description); return; }
    throw new Exception(description);
}

var owner = Guid.NewGuid();
var member = Guid.NewGuid();
var later = Guid.NewGuid();
var group = new Community { Name = "Δοκιμή", Owner = owner };
group.AddUnit("001", 333);
group.AddUnit("002", 333);
group.AddUnit("003", 334);
var first = group.Units[0].Id;
var second = group.Units[1].Id;
var key = Membership.Invite(group, first);
Membership.Join(group, member, key);
Reject(() => Membership.Join(group, later, key), "Invitation can be used once");
foreach (var u in group.Units.Skip(1)) u.Members.Add(owner);
Reject(() => CommunityApi.Execute(group, member, new("invite", Unit: first)), "Admin action denied");
Reject(() => Governance.Open(group, member, new("open", "Έργα")), "Community proposals require owner");
var up = Governance.Open(group, member, new("open", "Έργα", first));
var down = Governance.Open(group, owner, new("open", "Καθαριότητα"));
Check(up.Source == first && down.Source == null, "Both directions");
group.Proposals.Add(up);
group.Find(first).Members.Add(later);
Reject(() => Voting.Cast(up, first, later, true), "Electorate frozen");
Reject(() => Voting.Cast(up, second, member, true), "Other unit denied");
Voting.Cast(up, first, member, true);
Voting.Cast(up, first, member, true);
Check(Voting.Count(up).Yes == 1 && Voting.Count(up).Needed == 2, "Retry and ceiling quorum");
Voting.Cast(up, second, owner, true);
up.Closed = true;
Check(Voting.Count(up).Outcome == "Εγκρίθηκε", "Result");
Reject(() => Voting.Cast(up, first, member, false), "Closed ballot denied");
var expense = new Change("expense", "Ρεύμα", Cents: 1000, Request: Guid.NewGuid());
Check(Ledger.Post(group, expense) && !Ledger.Post(group, expense), "Replay protection");
Reject(() => Ledger.Post(group, expense with { Cents = 1001 }), "Conflicting replay");
Check(group.Entries.Sum(e => e.Cents) == 1000 && Expenses.Split(group.Units, 2).Values.Sum() == 2,
    "No lost cents");
Ledger.Post(group, new("payment", "Εξόφληση", first, Cents: 333, Request: Guid.NewGuid()));
var lines = Ledger.Visible(group, member);
Check(lines.Length == 2 && lines.Sum(x => x.Cents) == 0, "Scoped ledger");
var copy = JsonSerializer.Deserialize<Community>(JsonSerializer.Serialize(group))!;
Check(copy.Proposals.Single().Closed && copy.Entries.Count == 4, "Persistence round trip");
using var zip = new ZipArchive(new MemoryStream(Sheet.Export(group, lines)));
using var xml = zip.GetEntry("content.xml")!.Open();
var text = XDocument.Load(xml).Root!.Value;
Check(text.Contains("001") && text.Contains("Ρεύμα") && !text.Contains("002"), "Scoped ODS text");

var stock = CatalogApi.ReadDefinition(null);
var rewritten = stock with { Tables = stock.Tables.Select(t => t with {
    Fields = t.Fields.Select(f => f.Kind == "reference" ? f : f with { Target = null }).ToArray()
}).ToArray() };
Check(stock.Canonical() == rewritten.Canonical(), "Missing and blank ordinary targets agree");
Check(stock.Canonical() != (stock with { Version = stock.Version + 1 }).Canonical(), "Version remains significant");
var changed = stock with { Tables = stock.Tables.Select(t => t with { Label = "Changed" }).ToArray() };
Check(stock.Canonical() != changed.Canonical(), "Real schema edits stay visible");

await ArchiveChecks.Run(args);
