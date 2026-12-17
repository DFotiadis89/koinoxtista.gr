using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

static class Sheet
{
    public const string Mime = "application/vnd.oasis.opendocument.spreadsheet";
    public static byte[] Export(Community group, IEnumerable<Entry> entries)
    {
        XNamespace o = "urn:oasis:names:tc:opendocument:xmlns:office:1.0";
        XNamespace t = "urn:oasis:names:tc:opendocument:xmlns:table:1.0";
        XNamespace p = "urn:oasis:names:tc:opendocument:xmlns:text:1.0";
        XNamespace m = "urn:oasis:names:tc:opendocument:xmlns:manifest:1.0";
        XElement Cell(string value, bool number = false) => new(t+"table-cell",
            new XAttribute(o+"value-type", number ? "float" : "string"),
            number ? new XAttribute(o+"value", value) : null, new XElement(p+"p", value));
        var table = new XElement(t+"table", new XAttribute(t+"name", "Κινήσεις"),
            new XElement(t+"table-column", new XAttribute(t+"number-columns-repeated", 4)),
            new XElement(t+"table-row", Cell("Ημερομηνία UTC"), Cell("Ιδιοκτησία"), Cell("Περιγραφή"), Cell("Ποσό EUR")));
        foreach (var e in entries)
            table.Add(new XElement(t+"table-row", Cell(e.At.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                Cell(group.Find(e.Unit).Name), Cell(e.Description),
                Cell((e.Cents / 100m).ToString("F2", CultureInfo.InvariantCulture), true)));
        var content = new XElement(o+"document-content", new XAttribute(o+"version","1.3"),
            new XAttribute(XNamespace.Xmlns+"office",o), new XAttribute(XNamespace.Xmlns+"table",t),
            new XAttribute(XNamespace.Xmlns+"text",p), new XElement(o+"body", new XElement(o+"spreadsheet",table)));
        XElement FileEntry(string path, string type) => new(m+"file-entry",
            new XAttribute(m+"full-path",path), new XAttribute(m+"media-type",type));
        var manifest = new XElement(m+"manifest", new XAttribute(XNamespace.Xmlns+"manifest",m),
            new XAttribute(m+"version","1.3"), FileEntry("/",Mime), FileEntry("content.xml","text/xml"));
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
        {
            void Write(string path, string value, CompressionLevel level = CompressionLevel.Optimal)
            {
                using var output = zip.CreateEntry(path, level).Open();
                output.Write(Encoding.UTF8.GetBytes(value));
            }
            Write("mimetype", Mime, CompressionLevel.NoCompression);
            Write("content.xml", content.ToString(SaveOptions.DisableFormatting));
            Write("META-INF/manifest.xml", manifest.ToString());
        }
        return buffer.ToArray();
    }
}
