using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace BatmanCZ;

/// <summary>
/// It Takes Two: the Czech PC translation (team COTT, lokalizace.net) only replaces the
/// English text table Nuts.locres. This builds a small console .pak with just that file.
/// No game files are needed.
/// </summary>
static class ItTakesTwo
{
    const string PageUrl = "https://lokalizace.net/localizations/it-takes-two";
    const int FallbackId = 1615;
    const string CicdecUrl = "https://github.com/Bioruebe/cicdec/releases/download/3.0.1/cicdec.zip";
    public const string LocresPath = "Nuts/Content/Localization/Nuts/en/Nuts.locres";
    static readonly byte[] LocresMagic = { 0x0E, 0x14, 0x74, 0x75, 0x67, 0x4A, 0x03, 0xFC, 0x4A, 0x15, 0x90, 0x9D, 0xC3, 0x37, 0x7F, 0x1B };

    public static async Task<int> Run(string outRoot)
    {
        outRoot = Path.GetFullPath(outRoot);
        string work = Path.Combine(outRoot, "praca");
        Directory.CreateDirectory(work);
        using var rep = new Report(Path.Combine(outRoot, "report.txt"));
        rep.Head("It Takes Two: čeština");

        var locres = await GetLocres(work, rep);
        int czech = CountCzechStrings(locres);
        rep.Line($"Nuts.locres: {locres.Length} B, riadkov s českými písmenami: {czech}");
        if (czech < 1000) throw new InvalidDataException("V Nuts.locres skoro nie je čeština. Zmenil sa preklad?");

        var pak = BuildPakV3("../../../", new[] { (LocresPath, locres) });
        void Save(string rel)
        {
            var p = Path.Combine(outRoot, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(p));
            File.WriteAllBytes(p, pak);
            rep.Line("  " + rel);
        }
        rep.Head("Hotové súbory");
        Save(@"PS5\Nuts\Content\Paks\pakchunk0-PS5_P.pak");
        Save(@"PS4\Nuts\Content\Paks\pakchunk0-PS4_P.pak");
        Save(@"mods\It Takes Two CZ\nuts\content\paks\pakchunk0-ps5_p.pak");
        File.WriteAllText(Path.Combine(outRoot, "mods", "It Takes Two CZ", "mod.json"), """
            {
              "title": "It Takes Two - čeština",
              "type": "localized",
              "language": "cs",
              "sku": "PPSA02343 (EUR)",
              "mod_version": "",
              "game_version": "",
              "author_mod": "COTT (lokalizace.net), osobné použitie"
            }
            """, new UTF8Encoding(false));
        rep.Line(@"  mods\It Takes Two CZ\mod.json");
        rep.Line();
        rep.Line($"Všetko je v: {outRoot}");
        rep.Line("Postup je v NAVOD-IT-TAKES-TWO.md.");
        return 0;
    }

    /// <summary>Downloads the translation, unpacks its installer and returns the newest Nuts.locres.</summary>
    public static async Task<byte[]> GetLocres(string work, Report rep)
    {
        string zip = Path.Combine(work, "cestina-ittakestwo.zip");
        if (!File.Exists(zip))
        {
            var url = await Lokalizace.ResolveAsync(PageUrl, FallbackId);
            rep.Line("Sťahujem češtinu z " + url);
            await Lokalizace.DownloadAsync(url, zip);
        }

        string installer = Path.Combine(work, "installer.exe");
        using (var z = ZipFile.OpenRead(zip))
        {
            var exe = z.Entries.Where(e => e.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(e => e.Length).FirstOrDefault()
                ?? throw new InvalidDataException("V ZIPe od lokalizace.net nie je inštalátor.");
            exe.ExtractToFile(installer, overwrite: true);
        }

        // The installer is made with Clickteam Install Creator; cicdec (BSD-3, Bioruebe) unpacks it.
        string cicdecDir = Path.Combine(work, "cicdec");
        string cicdec = Path.Combine(cicdecDir, "cicdec.exe");
        if (!File.Exists(cicdec))
        {
            rep.Line("Sťahujem cicdec (rozbaľovač inštalátora) z GitHubu ...");
            var cz = Path.Combine(work, "cicdec.zip");
            await Lokalizace.DownloadAsync(CicdecUrl, cz);
            ZipFile.ExtractToDirectory(cz, cicdecDir, overwriteFiles: true);
        }
        string extracted = Path.Combine(work, "rozbalene");
        if (Directory.Exists(extracted)) Directory.Delete(extracted, true);
        var psi = new ProcessStartInfo(cicdec)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            CreateNoWindow = true,
            WorkingDirectory = cicdecDir,
        };
        psi.ArgumentList.Add(installer);
        psi.ArgumentList.Add(extracted);
        using (var p = Process.Start(psi))
        {
            p.StandardInput.Close();
            var output = p.StandardOutput.ReadToEndAsync();
            var err = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(300_000)) { p.Kill(true); throw new TimeoutException("cicdec nedobehol."); }
            if (p.ExitCode != 0) throw new InvalidOperationException("cicdec zlyhal:\n" + output.Result + err.Result);
        }

        var pakFile = Directory.GetFiles(extracted, "*.pak", SearchOption.AllDirectories).OrderByDescending(f => new FileInfo(f).Length).FirstOrDefault()
            ?? throw new InvalidDataException("V inštalátore nie je žiadny .pak.");
        rep.Line($"PC .pak: {Path.GetFileName(pakFile)} ({new FileInfo(pakFile).Length} B)");
        var locres = ReadPakFile(pakFile, LocresPath)
            ?? throw new InvalidDataException("V .pak nie je " + LocresPath);
        if (!locres.AsSpan(0, 16).SequenceEqual(LocresMagic))
            throw new InvalidDataException("Nuts.locres má neznámy formát.");
        return locres;
    }

    // ---- UE4 .pak (version 3, uncompressed, unencrypted) ------------------------------

    public static byte[] BuildPakV3(string mount, IList<(string path, byte[] data)> files)
    {
        using var ms = new MemoryStream();
        var w = new BinaryWriter(ms);
        var entries = new List<(string path, long off, long size, byte[] sha)>();
        foreach (var (path, data) in files)
        {
            var sha = SHA1.HashData(data);
            long off = ms.Position;
            WriteEntry(w, 0, data.Length, sha);
            w.Write(data);
            entries.Add((path, off, data.Length, sha));
        }
        long indexOffset = ms.Position;
        using var idx = new MemoryStream();
        var iw = new BinaryWriter(idx);
        WriteFString(iw, mount);
        iw.Write(entries.Count);
        foreach (var e in entries)
        {
            WriteFString(iw, e.path);
            WriteEntry(iw, e.off, e.size, e.sha);
        }
        iw.Flush();
        var index = idx.ToArray();
        w.Write(index);
        w.Write(0x5A6F12E1u);
        w.Write(3);
        w.Write(indexOffset);
        w.Write((long)index.Length);
        w.Write(SHA1.HashData(index));
        w.Flush();
        return ms.ToArray();
    }

    static void WriteEntry(BinaryWriter w, long offset, long size, byte[] sha)
    {
        w.Write(offset); w.Write(size); w.Write(size);
        w.Write(0);            // no compression
        w.Write(sha);
        w.Write((byte)0);      // not encrypted
        w.Write(0u);           // compression block size
    }

    static void WriteFString(BinaryWriter w, string s)
    {
        var b = Encoding.ASCII.GetBytes(s + "\0");
        w.Write(b.Length);
        w.Write(b);
    }

    /// <summary>Reads one uncompressed file from a version 3 .pak, or null.</summary>
    public static byte[] ReadPakFile(string pakPath, string wanted)
    {
        using var fs = File.OpenRead(pakPath);
        var r = new BinaryReader(fs);
        fs.Seek(-44, SeekOrigin.End);
        if (r.ReadUInt32() != 0x5A6F12E1) throw new InvalidDataException("Nie je to UE4 .pak (verzia 3).");
        int version = r.ReadInt32();
        long indexOffset = r.ReadInt64();
        r.ReadInt64();
        if (version != 3) throw new InvalidDataException($".pak má verziu {version}, čakal som 3.");
        fs.Seek(indexOffset, SeekOrigin.Begin);
        ReadFString(r);                          // mount point
        int count = r.ReadInt32();
        for (int i = 0; i < count; i++)
        {
            string name = ReadFString(r);
            long off = r.ReadInt64(), size = r.ReadInt64(), usize = r.ReadInt64();
            int comp = r.ReadInt32();
            r.ReadBytes(20);
            if (comp != 0) { int blocks = r.ReadInt32(); r.ReadBytes(blocks * 16); }
            byte enc = r.ReadByte();
            r.ReadUInt32();
            if (!name.Equals(wanted, StringComparison.OrdinalIgnoreCase)) continue;
            if (comp != 0 || enc != 0) throw new InvalidDataException(name + " je stlačený alebo zašifrovaný.");
            long back = fs.Position;
            fs.Seek(off + 53, SeekOrigin.Begin);   // skip the copy of the entry header before the data
            var data = r.ReadBytes(checked((int)size));
            fs.Seek(back, SeekOrigin.Begin);
            return data;
        }
        return null;
    }

    static string ReadFString(BinaryReader r)
    {
        int n = r.ReadInt32();
        if (n < 0) return Encoding.Unicode.GetString(r.ReadBytes(-n * 2)).TrimEnd('\0');
        return Encoding.UTF8.GetString(r.ReadBytes(n)).TrimEnd('\0');
    }

    /// <summary>Counts strings in a version 3 .locres that contain Czech letters.</summary>
    public static int CountCzechStrings(byte[] locres)
    {
        using var r = new BinaryReader(new MemoryStream(locres));
        r.ReadBytes(16);
        byte version = r.ReadByte();
        long strings = r.ReadInt64();
        r.BaseStream.Seek(strings, SeekOrigin.Begin);
        int n = r.ReadInt32(), cz = 0;
        for (int i = 0; i < n; i++)
        {
            int len = r.ReadInt32();
            string t = len < 0 ? Encoding.Unicode.GetString(r.ReadBytes(-len * 2)) : Encoding.UTF8.GetString(r.ReadBytes(len));
            if (version >= 2) r.ReadInt32();
            if (t.IndexOfAny("řěůčšžťďňŘĚŮČŠŽŤĎŇ".ToCharArray()) >= 0) cz++;
        }
        return cz;
    }
}
