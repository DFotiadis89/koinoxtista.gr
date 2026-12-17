using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

static class CommunityArchive
{
    static readonly JsonSerializerOptions Json = new() {
        AllowDuplicateProperties = false,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow
    };

    internal static Dictionary<Guid, Guid> ReadMap(string json) =>
        JsonSerializer.Deserialize<Dictionary<Guid, Guid>>(json, Json)
            ?? throw new InvalidDataException("Missing identity map.");

    internal const int Limit = 64 * 1024 * 1024;
    internal static void Write(string file, ArchiveV1.Document archive)
    {
        ArchiveValidation.Validate(archive);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(archive, Json);
        if (bytes.Length > Limit) throw new InvalidDataException("Archive exceeds 64 MiB uncompressed.");
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        using var output = new FileStream(file, options);
        using var zip = new ZipArchive(output, ZipArchiveMode.Create);
        using (var entry = zip.CreateEntry("community.json").Open()) entry.Write(bytes);
        using var digest = zip.CreateEntry("sha256.txt").Open();
        digest.Write(Encoding.ASCII.GetBytes(Convert.ToHexString(SHA256.HashData(bytes))));
    }

    internal static ArchiveV1.Document Read(string file)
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
        var bundle = JsonSerializer.Deserialize<ArchiveV1.Document>(bytes, Json)
            ?? throw new InvalidDataException("Empty archive");
        ArchiveValidation.Validate(bundle);
        return bundle;
    }
}
