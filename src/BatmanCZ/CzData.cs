using System.IO.Compression;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Resources;

namespace BatmanCZ;

/// <summary>
/// The Czech PC translation by Lokalizace.net, read straight out of its installer.
/// The translation itself is never stored in this repository: it is downloaded
/// from lokalizace.net on the user's own computer, for personal use.
/// </summary>
sealed class CzData
{
    public const string DownloadUrl = "https://lokalizace.net/api/download/128";
    const string InstallerName = "Batman_AK_Intall_Class.exe";
    const string ResourceName = "Batman_AK_CZ_V11.Resources.resources";

    public string Version;
    public string[] UpkList;                                   // "Ace.upk", ...
    public Dictionary<string, string[]> UpkTexts;              // "Ace.txt" -> lines
    public Dictionary<string, string[]> MovieTexts;            // "Intro.usm" -> "offset|len|text" lines
    public byte[] IntZip;
    public byte[] FontsGfx;
    public byte[] GfxFontsInt;
    public byte[] Decompressor;

    public static async Task DownloadAsync(string target)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("BatmanCZ/1.0 (personal use)");
        using var resp = await http.GetAsync(DownloadUrl, HttpCompletionOption.ResponseHeadersRead);
        resp.EnsureSuccessStatusCode();
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(target)));
        await using var fs = File.Create(target);
        await resp.Content.CopyToAsync(fs);
    }

    public static CzData Load(string zipPath)
    {
        byte[] exe;
        using (var zip = ZipFile.OpenRead(zipPath))
        {
            var entry = zip.Entries.FirstOrDefault(e => e.Name.Equals(InstallerName, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidDataException($"V ZIPe chýba {InstallerName}. Je to správny súbor z lokalizace.net?");
            using var s = entry.Open();
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            exe = ms.ToArray();
        }

        var res = ReadManifestResource(exe, ResourceName);
        using var rr = new ResourceReader(new MemoryStream(res));
        return new CzData
        {
            Version = GetString(rr, "version").Trim(),
            UpkList = SplitLines(GetString(rr, "UPKList")).Where(l => l.Length > 0).ToArray(),
            UpkTexts = ParseBlocks(SplitLines(GetString(rr, "ImportUPKtext"))),
            MovieTexts = ParseBlocks(SplitLines(GetString(rr, "MoviesTEXT"))),
            IntZip = GetBytes(rr, "INT"),
            FontsGfx = GetBytes(rr, "fonts_en"),
            GfxFontsInt = GetBytes(rr, "GFxFonts"),
            Decompressor = GetBytes(rr, "decompress"),
        };
    }

    // The installer splits its texts on '\r' and trims every line; do the same.
    static string[] SplitLines(string s) => s.Split('\r').Select(l => l.Trim()).ToArray();

    // Blocks look like:  |START|[Ace.txt]  lines...  |END|[Ace.txt]
    static Dictionary<string, string[]> ParseBlocks(string[] lines)
    {
        var result = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        string current = null;
        var buf = new List<string>();
        foreach (var line in lines)
        {
            if (line.StartsWith("|START|[", StringComparison.Ordinal) && line.EndsWith("]"))
            {
                current = line.Substring(8, line.Length - 9);
                buf.Clear();
                continue;
            }
            if (current != null && line == "|END|[" + current + "]")
            {
                result[current] = buf.ToArray();
                current = null;
                continue;
            }
            if (current != null) buf.Add(line);
        }
        return result;
    }

    static byte[] ReadManifestResource(byte[] pe, string name)
    {
        using var peReader = new PEReader(new MemoryStream(pe), PEStreamOptions.PrefetchEntireImage);
        var md = peReader.GetMetadataReader();
        var dir = peReader.PEHeaders.CorHeader.ResourcesDirectory;
        var block = peReader.GetSectionData(dir.RelativeVirtualAddress);
        foreach (var h in md.ManifestResources)
        {
            var r = md.GetManifestResource(h);
            if (!md.StringComparer.Equals(r.Name, name)) continue;
            var reader = block.GetReader((int)r.Offset, block.Length - (int)r.Offset);
            int len = reader.ReadInt32();
            return reader.ReadBytes(len);
        }
        throw new InvalidDataException($"V inštalátore chýba {name}.");
    }

    static string GetString(ResourceReader rr, string name)
    {
        rr.GetResourceData(name, out var type, out var data);
        if (!type.Contains("String")) throw new InvalidDataException($"{name}: čakal som text, je to {type}.");
        using var br = new BinaryReader(new MemoryStream(data), System.Text.Encoding.UTF8);
        return br.ReadString();
    }

    static byte[] GetBytes(ResourceReader rr, string name)
    {
        rr.GetResourceData(name, out var type, out var data);
        if (!type.Contains("ByteArray")) throw new InvalidDataException($"{name}: čakal som dáta, je to {type}.");
        int len = BitConverter.ToInt32(data, 0);
        return data.AsSpan(4, len).ToArray();
    }

    public Dictionary<string, byte[]> IntFiles()
    {
        var result = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        using var zip = new ZipArchive(new MemoryStream(IntZip), ZipArchiveMode.Read);
        foreach (var e in zip.Entries)
        {
            if (e.Length == 0 && e.Name.Length == 0) continue;
            using var s = e.Open();
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            result[e.Name] = ms.ToArray();
        }
        return result;
    }
}
