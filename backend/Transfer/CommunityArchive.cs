using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

record CatalogSlice(CatalogSpec Definition, List<CatalogRow> Rows);
record CommunityArchive(int Format, Guid Id, Community State, Guid[] People, List<CatalogSlice> Catalogs)
{
    internal const int Limit = 64 * 1024 * 1024;
    internal void Write(string file)
    {
        Validate();
        var bytes = JsonSerializer.SerializeToUtf8Bytes(this);
        if (bytes.Length > Limit) throw new InvalidDataException("Archive exceeds 64 MiB uncompressed.");
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        using var output = new FileStream(file, options);
        using var zip = new ZipArchive(output, ZipArchiveMode.Create);
        using (var entry = zip.CreateEntry("community.json").Open()) entry.Write(bytes);
        using var digest = zip.CreateEntry("sha256.txt").Open();
        digest.Write(Encoding.ASCII.GetBytes(Convert.ToHexString(SHA256.HashData(bytes))));
    }

    internal static CommunityArchive Read(string file)
    {
        using var zip = ZipFile.OpenRead(file);
        if (zip.Entries.Count != 2) throw new InvalidDataException("Unexpected archive layout.");
        byte[] Bytes(string path, int max)
        {
            var entry = zip.GetEntry(path) ?? throw new InvalidDataException(path);
            if (entry.Length > max) throw new InvalidDataException(path);
            using var stream = entry.Open();
            var data = new byte[(int)entry.Length];
            stream.ReadExactly(data);
            if (stream.ReadByte() != -1) throw new InvalidDataException(path);
            return data;
        }
        var bytes = Bytes("community.json", Limit);
        if (Encoding.ASCII.GetString(Bytes("sha256.txt", 64)) != Convert.ToHexString(SHA256.HashData(bytes)))
            throw new InvalidDataException("Checksum mismatch.");
        var bundle = JsonSerializer.Deserialize<CommunityArchive>(bytes) ?? throw new InvalidDataException("Empty archive");
        bundle.Validate();
        return bundle;
    }

    internal void Validate()
    {
        if (Format != 1 || Id == Guid.Empty || State.Invites.Count != 0 ||
            !People.ToHashSet().SetEquals(State.Units.SelectMany(u => u.Members).Append(State.Owner)))
            throw new InvalidDataException("Invalid community or access list");
        if (Catalogs.Select(x => x.Definition.Version).Distinct().Count() != Catalogs.Count)
            throw new InvalidDataException("Duplicate versions");
        foreach (var slice in Catalogs)
        {
            slice.Definition.Validate();
            var keys = slice.Rows.Select(r => (r.Table, r.Id)).ToHashSet();
            if (keys.Count != slice.Rows.Count || keys.Count > 500) throw new InvalidDataException("Invalid row count");
            foreach (var row in slice.Rows)
            {
                var fields = slice.Definition.Tables.Single(t => t.Key == row.Table).Fields;
                if (row.Values.Keys.Any(k => !fields.Any(f => f.Key == k))) throw new InvalidDataException("Unknown column");
                foreach (var field in fields)
                {
                    if (!row.Values.TryGetValue(field.Key, out var v))
                    {
                        if (field.Required) throw new InvalidDataException(field.Key);
                        continue;
                    }
                    if (field.Kind == "reference" && !keys.Contains((field.Target!, Guid.Parse(v))))
                        throw new InvalidDataException("Dangling catalog reference");
                }
            }
        }
    }

    internal Community Rebind(Dictionary<Guid,Guid> map)
    {
        if (People.Length != map.Count || !People.All(map.ContainsKey) || map.Values.Distinct().Count() != map.Count)
            throw new InvalidDataException("Supply exactly one distinct local account per source account.");
        Guid Person(Guid id) => map[id];
        return new Community {
            Name = State.Name, Owner = Person(State.Owner), Entries = State.Entries,
            Units = State.Units.Select(u => u with { Members = u.Members.Select(Person).ToHashSet() }).ToList(),
            History = State.History.Select(a => a with { Actor = a.Actor is Guid id ? Person(id) : null }).ToList(),
            Proposals = State.Proposals.Select(p => p with {
                Electorate = p.Electorate.ToDictionary(e => e.Key, e => e.Value.Select(Person).ToArray()),
                Votes = p.Votes.ToDictionary(v => v.Key, v => v.Value.ToDictionary(b => Person(b.Key), b => b.Value))
            }).ToList()
        };
    }
}
