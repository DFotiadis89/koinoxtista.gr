using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

static class ArchiveChecks
{
    // Wrap a frozen payload independently of the application writer.
    static void Pack(string path, string json, bool corrupt = false)
    {
        var bytes = Encoding.UTF8.GetBytes(json);
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        using (var stream = zip.CreateEntry("community.json").Open()) stream.Write(bytes);
        using var digest = zip.CreateEntry("sha256.txt").Open();
        var hash = corrupt ? new string('0', 64) : Convert.ToHexString(SHA256.HashData(bytes));
        digest.Write(Encoding.ASCII.GetBytes(hash));
    }

    public static async Task Run(string[] args)
    {
        // Keep synthetic outputs under the ignored build directory. Never use instance settings.
        var root = Path.Combine(AppContext.BaseDirectory, "archives", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var source = Path.Combine(root, "source.zip");
        var json = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "fixtures", "community-v1.json"));
        Pack(source, json);
        (source, json) = await RoundTrip(Path.Combine(root, "first"), source, json);
        if (args is ["--archive-postgres", var port])
        {
            var connection = new Npgsql.NpgsqlConnectionStringBuilder {
                Host = "127.0.0.1", Port = int.Parse(port), Database = "koinoxtista_archive_test",
                Username = "postgres", Pooling = false,
                Password = Environment.GetEnvironmentVariable("KOINO_TEST_PASSWORD")
                    ?? throw new InvalidOperationException("Set a disposable KOINO_TEST_PASSWORD.")
            }.ToString();
            (source, json) = await RoundTrip(Path.Combine(root, "postgres"), source, json, connection);
            await RoundTrip(Path.Combine(root, "return"), source, json);
        }
    }

    static async Task<(string, string)> RoundTrip(string folder, string source, string json, string? postgres = null)
    {
        var dir = Directory.CreateDirectory(folder);
        string FileInRun(string name) => Path.Combine(folder, name);
        var provider = postgres is null ? "SQLite" : "Postgres";
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        var config = builder.Configuration;
        config.Sources.Clear();
        config.AddInMemoryCollection(new Dictionary<string, string?> {
            ["Storage:Provider"] = provider,
            ["ConnectionStrings:Main"] = postgres ?? new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder {
                DataSource = FileInRun("target.db"), ForeignKeys = true, Pooling = false
            }.ToString()
        });
        builder.AddStorage();
        await using var services = builder.Services.BuildServiceProvider();
        var store = services.GetRequiredService<ICommunityStore>();
        var identity = services.GetRequiredService<IIdentityStore>();
        var catalog = services.GetRequiredService<ICatalogStore>();
        await store.Initialize();
        await catalog.Initialize(CatalogApi.ReadDefinition(null));

        var fixture = JsonNode.Parse(json)!;
        var id = fixture["Id"]!.GetValue<Guid>();
        var people = fixture["People"]!.Deserialize<Guid[]>()!;
        var map = new Dictionary<Guid, Guid>();
        foreach (var person in people)
        {
            var login = $"test-{person}";
            await identity.Register(login, "test-only");
            map.Add(person, (await identity.Find(login))!.Id);
        }

        var mapping = FileInRun("map.json");
        var output = FileInRun("output.zip");
        await File.WriteAllTextAsync(mapping, JsonSerializer.Serialize(map));
        await CheckRejections(config, store, catalog, fixture, map, source, mapping, dir);

        await TransferTool.Execute(config, ["import", source, mapping]);
        var owner = map[fixture["State"]!["Owner"]!.GetValue<Guid>()];
        var unit = fixture["State"]!["Units"]![0]!["Id"]!.GetValue<Guid>();
        await store.Apply(id, owner, group => Membership.Invite(group, unit), write: true);
        await TransferTool.Execute(config, ["export", id.ToString(), output]);
        if (await store.Apply(id, owner, group => group.Invites.Count) != 1)
            throw new Exception("Export changed pending invitations");

        using var result = ZipFile.OpenRead(output);
        using var content = new StreamReader(result.GetEntry("community.json")!.Open());
        var returned = await content.ReadToEndAsync();
        using var checksum = new StreamReader(result.GetEntry("sha256.txt")!.Open());
        if (result.Entries.Count != 2 || await checksum.ReadToEndAsync() !=
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(returned))))
            throw new Exception("Invalid archive envelope");
        foreach (var (before, after) in map) json = json.Replace(before.ToString(), after.ToString());
        var expected = JsonNode.Parse(json)!;
        expected["People"] = JsonSerializer.SerializeToNode(map.Values.Order());
        if (!JsonNode.DeepEquals(expected, JsonNode.Parse(returned)))
            throw new Exception("Format 1 changed during import, rebinding or export");
        foreach (var person in map.Values)
            if ((await store.List(person)).Count != 1) throw new Exception("Missing mapped access");
        Console.WriteLine($"OK Format 1 {provider} import, rebinding, access and full export");
        return (output, returned);
    }

    static async Task CheckRejections(IConfiguration config, ICommunityStore store, ICatalogStore catalog,
        JsonNode fixture, Dictionary<Guid, Guid> map, string source, string mapping, DirectoryInfo dir)
    {
        var id = fixture["Id"]!.GetValue<Guid>();
        var units = fixture["State"]!["Units"]!;
        var one = units[0]!["Id"]!.GetValue<string>();
        var two = units[1]!["Id"]!.GetValue<string>();
        var people = fixture["People"]!.Deserialize<Guid[]>()!;
        var owner = fixture["State"]!["Owner"]!.GetValue<Guid>();
        var late = units[0]!["Members"]![1]!.GetValue<Guid>();
        var unknown = Guid.NewGuid();
        int rejected = 0;

        async Task Reject(string name, string archive, string identities)
        {
            try { await TransferTool.Execute(config, ["import", archive, identities]); }
            catch (Exception ex) when (ex is InvalidDataException or RuleError or JsonException)
            {
                if (name == "schema-conflict" && !ex.Message.Contains("Conflicting schema version")) throw;
                rejected++;
                return;
            }
            throw new Exception($"Accepted invalid import: {name}");
        }

        async Task Invalid(string name, Action<JsonNode> edit)
        {
            var copy = fixture.DeepClone();
            edit(copy);
            var file = Path.Combine(dir.FullName, name + ".zip");
            Pack(file, copy.ToJsonString());
            await Reject(name, file, mapping);
        }

        var corrupt = Path.Combine(dir.FullName, "checksum.zip");
        Pack(corrupt, fixture.ToJsonString(), corrupt: true);
        await Reject("checksum", corrupt, mapping);
        await Invalid("future", x => x["Format"] = 2);
        await Invalid("missing-field", x => x["State"]!["Proposals"]![0]!.AsObject().Remove("Closed"));
        await Invalid("null-voters", x => x["State"]!["Proposals"]![0]!["Electorate"]![one] = null);
        await Invalid("duplicate-person", x => x["People"]!.AsArray().Add(people[0]));
        await Invalid("missing-person", x => x["People"]!.AsArray().RemoveAt(2));
        await Invalid("invitation", x => x["State"]!["Invites"]!["token"] = new JsonObject());
        await Invalid("duplicate-unit", x => x["State"]!["Units"]![1]!["Id"] = one);
        await Invalid("shares", x => x["State"]!["Units"]![0]!["Shares"] = 601);
        await Invalid("missing-unit", x => x["State"]!["Entries"]![2]!["Unit"] = unknown);
        await Invalid("no-request", x => x["State"]!["Entries"]![0]!["Request"] = Guid.Empty);
        await Invalid("duplicate-line", x => x["State"]!["Entries"]![1]!["Unit"] = one);
        await Invalid("missing-line", x => x["State"]!["Entries"]!.AsArray().RemoveAt(4));
        await Invalid("over-limit", x => x["State"]!["Entries"]![2]!["Cents"] = long.MinValue);
        await Invalid("mixed-sign", x => x["State"]!["Entries"]![1]!["Cents"] = -400);
        await Invalid("bad-allocation", x => {
            var entries = x["State"]!["Entries"]!;
            entries[0]!["Cents"] = 600;
            entries[1]!["Cents"] = 401;
        });
        await Invalid("quorum", x => x["State"]!["Proposals"]![0]!["QuorumPercent"] = 101);
        await Invalid("unknown-source", x => x["State"]!["Proposals"]![1]!["Source"] = unknown);
        await Invalid("duplicate-proposal", x => x["State"]!["Proposals"]![1]!["Id"] =
            x["State"]!["Proposals"]![0]!["Id"]!.DeepClone());
        await Invalid("wrong-unit", x => x["State"]!["Proposals"]![0]!["Electorate"]![two]![0] = owner);
        await Invalid("late-voter", x => x["State"]!["Proposals"]![0]!["Votes"]![one]![late.ToString()] = true);
        await Invalid("unknown-actor", x => x["State"]!["History"]![0]!["Actor"] = unknown);
        await Invalid("vote-actor", x => x["State"]!["History"]![8]!["Actor"] = people[0]);
        await Invalid("dangling-link", x => x["Catalogs"]![0]!["Rows"]![1]!["Values"]!["previous"] = unknown);
        // Conflict with the stock schema after the community, access and first slice have been written.
        await Invalid("schema-conflict", x => {
            var catalogs = x["Catalogs"]!.AsArray();
            var conflicting = catalogs[0]!.DeepClone();
            conflicting["Definition"]!["Version"] = 1;
            catalogs.Add(conflicting);
        });

        async Task BadMap(string name, string json)
        {
            var path = Path.Combine(dir.FullName, name + ".json");
            await File.WriteAllTextAsync(path, json);
            await Reject(name, source, path);
        }
        var original = JsonSerializer.Serialize(map);
        await BadMap("empty", "{}");
        await BadMap("merged", original.Replace(map[people[1]].ToString(), map[people[0]].ToString()));
        await BadMap("zero", original.Replace(map[people[1]].ToString(), Guid.Empty.ToString()));
        await BadMap("unknown", original.Replace(map[people[1]].ToString(), unknown.ToString()));
        await BadMap("duplicate-key", $"{{\"{people[0]}\":\"{map[people[0]]}\"," + original[1..]);

        foreach (var person in map.Values)
            if ((await store.List(person)).Count != 0) throw new Exception("Rejected import left access");
        if ((await catalog.Read(id, 7)).Count != 0) throw new Exception("Rejected import left catalog rows");
        // The successful import that follows also requires this community ID to be unused.
        Console.WriteLine($"OK {rejected} format 1 rejections, including transactional rollback");
    }
}
