using System.Buffers.Binary;
using System.Text;

namespace BatmanCZ;

/// <summary>Checks that run on the build server, without any game files.</summary>
static class SelfTest
{
    public static async Task<int> Run()
    {
        string dir = Path.Combine(Path.GetTempPath(), "batmancz-selftest-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        int fails = 0;
        void Check(bool ok, string what)
        {
            Console.WriteLine((ok ? "OK   " : "CHYBA ") + what);
            if (!ok) fails++;
        }

        try
        {
            // 1. The Czech translation can be downloaded and read.
            string zip = Path.Combine(dir, "cz.zip");
            bool downloaded = false;
            try { await CzData.DownloadAsync(zip); downloaded = true; }
            catch (Exception ex) { Console.WriteLine("POZOR Stiahnutie z lokalizace.net nešlo: " + ex.Message); }
            if (downloaded)
            {
                var cz = CzData.Load(zip);
                Check(cz.UpkList.Length > 1000, $"zoznam UPK: {cz.UpkList.Length}");
                Check(cz.UpkTexts.Count > 1000, $"textové bloky: {cz.UpkTexts.Count}");
                Check(cz.UpkTexts.TryGetValue("Ace.txt", out var ace) && ace.Length > 3, "blok Ace.txt");
                Check(cz.MovieTexts.Count >= 4, $"videá: {cz.MovieTexts.Count}");
                Check(cz.IntFiles().Count > 50, $".int súbory: {cz.IntFiles().Count}");
                Check(cz.FontsGfx.Length > 1000 && Encoding.ASCII.GetString(cz.FontsGfx, 0, 3) == "CFX", "písmo fonts_en.gfx");
                Check(cz.Decompressor.Length > 1000 && cz.Decompressor[0] == 'M' && cz.Decompressor[1] == 'Z', "decompress.exe");
                var gfx = Program.Decode(cz.GfxFontsInt, out var genc);
                Check(gfx.Contains("FontLib=") && gfx.Contains("CookedPCConsole"), $"GFxFonts.int ({genc.WebName})");
            }

            // 1b. It Takes Two: download, unpack, build the console .pak (nothing is uploaded).
            byte[] locres = null;
            try
            {
                using var rp0 = new Report(Path.Combine(dir, "itt", "report.txt"));
                locres = await ItTakesTwo.GetLocres(Path.Combine(dir, "itt"), rp0);
            }
            catch (HttpRequestException ex) { Console.WriteLine("POZOR Stiahnutie It Takes Two nešlo: " + ex.Message); }
            if (locres != null)
            {
                int czech = ItTakesTwo.CountCzechStrings(locres);
                Check(czech > 1000, $"It Takes Two: riadkov s češtinou {czech}");
                var pak = ItTakesTwo.BuildPakV3("../../../", new[] { (ItTakesTwo.LocresPath, locres) });
                var pakFile = Path.Combine(dir, "itt", "test.pak");
                File.WriteAllBytes(pakFile, pak);
                var back0 = ItTakesTwo.ReadPakFile(pakFile, ItTakesTwo.LocresPath);
                Check(back0 != null && back0.AsSpan().SequenceEqual(locres), "It Takes Two: .pak sa dá prečítať späť");
                // Same translation version as the pak checked by hand with repak: must match byte for byte.
                if (Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(locres)) == "F4AB8484ED2449F9511C8FED14E4F8C540744E620786C05843131DF33D495E9E")
                    Check(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(pak)) == "1B3F9A06F5B4F40594053FED56E6248CC512CCD931EA64701F4B682FD1C64335",
                        "It Takes Two: .pak je zhodný s repak");
                else Console.WriteLine("POZOR Preklad It Takes Two je novší, porovnanie s repak preskočené.");
            }

            // 2. Subtitle import on a tiny hand-made package.
            string upk = Path.Combine(dir, "test.upk"), upkOut = Path.Combine(dir, "out", "test.upk");
            File.WriteAllBytes(upk, MakeUpk(new[] { "Hello", "Hallo", "Bonjour" }, new[] { "Second line" }));
            var r = SubtitleImporter.Import(upk, upkOut, new[] { "Ahoj[/n]svet", "Druhý řádek" }, allowMismatch: false);
            Check(r.Written && r.Replaced == 2 && r.LinesNeeded == 2, $"import UPK (vložené {r.Replaced}, treba {r.LinesNeeded})");
            var back = ReadDialogue(upkOut);
            Check(back.Count == 4 && back[0] == "Ahoj\r\nsvet" && back[1] == "Hallo" && back[2] == "Bonjour" && back[3] == "Druhý řádek",
                "UPK po importe: " + string.Join(" | ", back).Replace("\r\n", "[/n]"));
            var r2 = SubtitleImporter.Import(upk, Path.Combine(dir, "out2", "test.upk"), new[] { "len jeden" }, allowMismatch: false);
            Check(!r2.Written, "nesedí počet riadkov: súbor sa nezapíše");

            // 3. USM subtitle replacement.
            var usm = new byte[100];
            BinaryPrimitives.WriteUInt32BigEndian(usm.AsSpan(16), 0x100);
            BinaryPrimitives.WriteUInt32LittleEndian(usm.AsSpan(60), 8);
            Encoding.ASCII.GetBytes("Hello!\0\0").CopyTo(usm, 64);
            string usmIn = Path.Combine(dir, "t.usm"), usmOut = Path.Combine(dir, "out", "t.usm");
            File.WriteAllBytes(usmIn, usm);
            var (rep, skip) = UsmImporter.Import(usmIn, usmOut, new[] { "60|8|Ahoj", "70|99|zlé" });
            var u = File.ReadAllBytes(usmOut);
            Check(rep == 1 && skip == 1 && u.Length == 98
                  && BinaryPrimitives.ReadUInt32BigEndian(u.AsSpan(16)) == 0xFE
                  && BinaryPrimitives.ReadUInt32LittleEndian(u.AsSpan(60)) == 6
                  && Encoding.ASCII.GetString(u, 64, 4) == "Ahoj" && u[68] == 0 && u[69] == 0, "import USM");

            // 4. A tiny fake PKG can be built.
            string game = Path.Combine(dir, "game");
            Directory.CreateDirectory(Path.Combine(game, "sce_sys"));
            Directory.CreateDirectory(Path.Combine(game, "BmGame", "CookedPS4"));
            Sfo.Write(Path.Combine(game, "sce_sys", "param.sfo"), new Dictionary<string, object>
            {
                ["APP_TYPE"] = 1, ["APP_VER"] = "01.00", ["ATTRIBUTE"] = 0, ["CATEGORY"] = "gd",
                ["CONTENT_ID"] = "EP0000-CUSA99999_00-SELFTEST00000000", ["DOWNLOAD_DATA_SIZE"] = 0, ["FORMAT"] = "obs",
                ["PARENTAL_LEVEL"] = 1, ["SYSTEM_VER"] = 0, ["TITLE"] = "Selftest", ["TITLE_ID"] = "CUSA99999", ["VERSION"] = "01.00",
            });
            File.WriteAllBytes(Path.Combine(game, "eboot.bin"), new byte[4096]);
            File.Copy(upkOut, Path.Combine(game, "BmGame", "CookedPS4", "test.upk"));
            var sfo = Sfo.Read(Path.Combine(game, "sce_sys", "param.sfo"));
            Check((string)sfo["CONTENT_ID"] == "EP0000-CUSA99999_00-SELFTEST00000000" && (int)sfo["APP_TYPE"] == 1, "param.sfo");
            var files = Directory.EnumerateFiles(game, "*", SearchOption.AllDirectories)
                .ToDictionary(p => Path.GetRelativePath(game, p).Replace('\\', '/'), p => p);
            using (var rp = new Report(Path.Combine(dir, "report.txt")))
            {
                var pkg = PkgMaker.Build((string)sfo["CONTENT_ID"], files, Path.Combine(dir, "pkg"), rp);
                Check(File.Exists(pkg) && new FileInfo(pkg).Length > 32768, $"PKG {new FileInfo(pkg).Length} B");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("CHYBA " + ex);
            fails++;
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
        Console.WriteLine(fails == 0 ? "Všetky testy prešli." : $"Zlyhalo testov: {fails}");
        return fails == 0 ? 0 : 1;
    }

    // Builds a minimal Arkham Knight style package with one AkDialogueEvent export per text group.
    static byte[] MakeUpk(params string[][] groups)
    {
        var names = new[] { "None", "AkDialogueEvent", "DialogueText", "Core", "Class", "SomeInt" };
        var exportsData = new List<byte[]>();
        foreach (var g in groups)
        {
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms, Encoding.Latin1);
            w.Write((short)2); w.Write((short)0); w.Write(7);                 // IntProperty
            var arr = new MemoryStream();
            var aw = new BinaryWriter(arr, Encoding.Latin1);
            aw.Write(g.Length);
            foreach (var s in g) { var b = Encoding.Latin1.GetBytes(s + "\0"); aw.Write(b.Length); aw.Write(b); }
            w.Write((short)9); w.Write((short)0); w.Write(2); w.Write(0);    // ArrayProperty DialogueText
            w.Write((int)arr.Length); w.Write(0);
            w.Write(arr.ToArray());
            w.Write((short)0);                                                // padding
            exportsData.Add(ms.ToArray());
        }

        var head = new MemoryStream();
        var h = new BinaryWriter(head, Encoding.Latin1);
        h.Write(UpkPackage.Signature); h.Write(UpkPackage.PcGameVersion);
        long headerSizePos = head.Position; h.Write(0);
        var none = Encoding.Latin1.GetBytes("None\0"); h.Write(none.Length); h.Write(none);
        h.Write(0u);
        long tablePos = head.Position;
        for (int i = 0; i < 8; i++) h.Write(0);                              // counts/offsets, depends
        h.Write(new byte[12]); h.Write(new byte[16]); h.Write(0);            // chunk, guid, generations
        h.Write(0); h.Write(0); h.Write(0); h.Write(0);                      // engine, cooker, compressed, chunks

        int nameOffset = (int)head.Position;
        foreach (var n in names) { var b = Encoding.Latin1.GetBytes(n + "\0"); h.Write(b.Length); h.Write(b); h.Write(0UL); }
        int importOffset = (int)head.Position;
        h.Write(3); h.Write(0); h.Write(4); h.Write(0); h.Write(0); h.Write(1); h.Write(0);   // import: AkDialogueEvent
        int exportOffset = (int)head.Position;
        int exportEntrySize = 4 * 6 + 8 + 4 + 4 + 4 + 4 + 16 + 4 + 4;
        int dataStart = exportOffset + exportEntrySize * groups.Length;
        int off = dataStart;
        foreach (var d in exportsData)
        {
            h.Write(-1); h.Write(0); h.Write(0); h.Write(0); h.Write(0); h.Write(0);
            h.Write(0UL); h.Write(0);
            h.Write(d.Length); h.Write(off);
            h.Write(0u); h.Write(new byte[16]); h.Write(0); h.Write(0);
            off += d.Length;
        }
        foreach (var d in exportsData) h.Write(d);

        var bytes = head.ToArray();
        void Put(long pos, int v) => BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan((int)pos), v);
        Put(headerSizePos, dataStart);
        Put(tablePos + 0, names.Length); Put(tablePos + 4, nameOffset);
        Put(tablePos + 8, groups.Length); Put(tablePos + 12, exportOffset);
        Put(tablePos + 16, 1); Put(tablePos + 20, importOffset);
        return bytes;
    }

    static List<string> ReadDialogue(string path)
    {
        var result = new List<string>();
        using var fs = File.OpenRead(path);
        var p = UpkPackage.Read(fs);
        var r = new BinaryReader(fs, Encoding.Latin1);
        foreach (var e in p.Exports)
        {
            fs.Seek(e.Offset, SeekOrigin.Begin);
            r.ReadBytes(8);                                   // IntProperty
            r.ReadBytes(4 + 4 + 4);                           // type, index, name, unknown
            int size = r.ReadInt32(); r.ReadInt32();
            long end = fs.Position + size;
            int count = r.ReadInt32();
            for (int i = 0; i < count; i++) result.Add(UStr.Read(r).Str);
            if (fs.Position != end) result.Add("<zlá dĺžka poľa>");
        }
        return result;
    }
}
