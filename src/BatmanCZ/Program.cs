using System.Diagnostics;
using System.Text;

namespace BatmanCZ;

static class Program
{
    sealed class Options
    {
        public string Dump;
        public string Out;
        public string CzZip;
        public bool NoPkg;
        public bool AllowMismatch;
        public string DecompressArgs = "";
        public string FontLib;
        public bool SelfTest;
        public string Game;
    }

    static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        Options o;
        try { o = Parse(args); }
        catch (ArgumentException ex) { Console.WriteLine(ex.Message); Usage(); return 2; }

        if (o.SelfTest) return await SelfTest.Run();

        if (o.Game == null && o.Dump == null)
        {
            Console.WriteLine("Ktorá hra?");
            Console.WriteLine("  1 = Batman: Arkham Knight (PS4, treba dump)");
            Console.WriteLine("  2 = It Takes Two (PS4 aj PS5, dump netreba)");
            o.Game = Console.ReadLine()?.Trim() == "2" ? "ittakestwo" : "batman";
        }
        if (o.Game == "ittakestwo")
        {
            int c;
            try { c = await ItTakesTwo.Run(o.Out ?? Path.Combine(AppContext.BaseDirectory, "It Takes Two CZ")); }
            catch (Exception ex) { Console.WriteLine(); Console.WriteLine("CHYBA: " + ex); c = 1; }
            Pause();
            return c;
        }

        if (o.Dump == null)
        {
            Console.WriteLine("Pretiahni sem priečinok s dumpom Batmana (CUSA00135) a stlač Enter:");
            o.Dump = Console.ReadLine()?.Trim().Trim('"', '\'');
            if (o.Dump != null && !OperatingSystem.IsWindows()) o.Dump = o.Dump.Replace("\\ ", " ");   // macOS Terminal escapes spaces
        }
        if (string.IsNullOrWhiteSpace(o.Dump) || !Directory.Exists(o.Dump))
        {
            Console.WriteLine("Priečinok s dumpom som nenašiel.");
            Pause();
            return 2;
        }

        int code;
        try { code = await Run(o); }
        catch (Exception ex)
        {
            Console.WriteLine();
            Console.WriteLine("CHYBA: " + ex);
            code = 1;
        }
        Pause();
        return code;
    }

    static Options Parse(string[] args)
    {
        var o = new Options();
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i];
            string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"Chýba hodnota za {a}.");
            switch (a)
            {
                case "--out": o.Out = Next(); break;
                case "--cz": o.CzZip = Next(); break;
                case "--no-pkg": o.NoPkg = true; break;
                case "--allow-mismatch": o.AllowMismatch = true; break;
                case "--decompress-args": o.DecompressArgs = Next(); break;
                case "--fontlib": o.FontLib = Next(); break;
                case "--selftest": o.SelfTest = true; break;
                case "-h": case "--help": Usage(); Environment.Exit(0); break;
                default:
                    if (a.StartsWith("--")) throw new ArgumentException($"Neznáma voľba {a}.");
                    if (a.Equals("batman", StringComparison.OrdinalIgnoreCase)) o.Game = "batman";
                    else if (a.Equals("ittakestwo", StringComparison.OrdinalIgnoreCase)) o.Game = "ittakestwo";
                    else o.Dump = a.Trim('"');
                    break;
            }
        }
        return o;
    }

    static void Usage()
    {
        Console.WriteLine("""
            Použitie:
              PS5Cestiny.exe ittakestwo [--out <priečinok>]
              PS5Cestiny.exe batman <priečinok s dumpom> [voľby]
            Voľby pre Batmana:
              --out <priečinok>        kam dať výsledok (predvolené: vedľa dumpu, <dump>-CZ)
              --cz <zip>               český preklad z lokalizace.net (inak ho stiahne sám)
              --no-pkg                 nerobiť PKG, len zmenené súbory
              --allow-mismatch         vložiť text aj keď nesedí počet riadkov (neodporúčam)
              --decompress-args "..."  ďalšie voľby pre decompress.exe (napr. "-game=batman4")
              --fontlib "<cesta>"      iná hodnota FontLib v GFxFonts.int
            """);
    }

    static void Pause()
    {
        if (Console.IsInputRedirected) return;
        Console.WriteLine();
        Console.WriteLine("Hotovo. Stlač Enter pre koniec.");
        Console.ReadLine();
    }

    static async Task<int> Run(Options o)
    {
        string dump = FindDumpRoot(Path.GetFullPath(o.Dump));
        string outRoot = Path.GetFullPath(o.Out ?? (dump.TrimEnd('\\', '/') + "-CZ"));
        string outFiles = Path.Combine(outRoot, "subory");
        string work = Path.Combine(outRoot, "praca");
        Directory.CreateDirectory(work);
        using var rep = new Report(Path.Combine(outRoot, "report.txt"));

        // ---- game -------------------------------------------------------------
        rep.Head("Hra");
        var sfo = Sfo.Read(Path.Combine(dump, "sce_sys", "param.sfo"));
        string Get(string k) => sfo.TryGetValue(k, out var v) ? v.ToString() : "?";
        string contentId = Get("CONTENT_ID");
        rep.Line($"Dump: {dump}");
        rep.Line($"TITLE_ID={Get("TITLE_ID")} CONTENT_ID={contentId} APP_VER={Get("APP_VER")} VERSION={Get("VERSION")} CATEGORY={Get("CATEGORY")}");
        if (Get("TITLE_ID") != "CUSA00135") rep.Line("POZOR: toto nie je CUSA00135 (európsky Batman). Skúšam aj tak.");

        var all = Directory.EnumerateFiles(dump, "*", SearchOption.AllDirectories)
            .ToDictionary(p => Path.GetRelativePath(dump, p).Replace('\\', '/'), p => p, StringComparer.OrdinalIgnoreCase);
        long dumpBytes = all.Values.Sum(p => new FileInfo(p).Length);
        rep.Line($"Súborov: {all.Count}, veľkosť: {dumpBytes / 1_000_000_000.0:F1} GB");
        foreach (var c in all.Keys.Where(k => k.Contains("coalesced", StringComparison.OrdinalIgnoreCase)).Take(20))
            rep.Line($"Coalesced súbor: {c}");

        // ---- Czech translation ---------------------------------------------------
        rep.Head("Čeština");
        string czZip = o.CzZip;
        if (czZip == null)
        {
            czZip = Path.Combine(work, "cestina-batman.zip");
            if (!File.Exists(czZip))
            {
                rep.Line("Sťahujem češtinu z lokalizace.net ...");
                rep.Line("Stiahnuté z " + await CzData.DownloadAsync(czZip));
            }
        }
        var cz = CzData.Load(czZip);
        rep.Line($"Verzia prekladu {cz.Version}: {cz.UpkList.Length} UPK v zozname, {cz.UpkTexts.Count} textových blokov, {cz.MovieTexts.Count} videí.");

        var overrides = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // ---- cooked folder ------------------------------------------------------------
        rep.Head("UPK súbory");
        var wanted = new HashSet<string>(cz.UpkList, StringComparer.OrdinalIgnoreCase);
        var cookedDir = all.Keys
            .Where(k => k.EndsWith(".upk", StringComparison.OrdinalIgnoreCase) && wanted.Contains(Path.GetFileName(k)))
            .GroupBy(k => k.Contains('/') ? k.Substring(0, k.LastIndexOf('/')) : "", StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .FirstOrDefault();
        if (cookedDir == null)
        {
            rep.Line("Nenašiel som žiadny UPK zo zoznamu. Súbory hry majú asi iný formát alebo iné mená.");
            var upks = all.Keys.Where(k => k.EndsWith(".upk", StringComparison.OrdinalIgnoreCase)).Take(30).ToList();
            rep.Line($"Prvých {upks.Count} .upk v dumpe:");
            foreach (var u in upks) rep.Line("  " + u);
            return 3;
        }
        string cookedRel = cookedDir.Key;
        var cookedFiles = cookedDir.ToDictionary(k => Path.GetFileName(k), k => k, StringComparer.OrdinalIgnoreCase);
        rep.Line($"Priečinok: {cookedRel} ({cookedFiles.Count} zo {cz.UpkList.Length} UPK zo zoznamu)");

        string decompExe = Path.Combine(work, "decompress.exe");
        File.WriteAllBytes(decompExe, cz.Decompressor);
        string tmpDir = Path.Combine(work, "unpacked");

        int done = 0, written = 0, noText = 0, noDialogue = 0, mismatch = 0, failed = 0, decompFail = 0, missing = 0, unknownTypes = 0;
        var headerStats = new Dictionary<string, int>();
        foreach (var name in cz.UpkList)
        {
            done++;
            if (done % 100 == 0) Console.WriteLine($"  ... {done}/{cz.UpkList.Length}");
            if (!cookedFiles.TryGetValue(name, out var rel)) { missing++; continue; }
            if (!cz.UpkTexts.TryGetValue(Path.ChangeExtension(name, ".txt"), out var lines) || lines.Length == 0) { noText++; continue; }

            string abs = all[rel];
            UpkPackage hdr;
            using (var fs = File.OpenRead(abs)) hdr = UpkPackage.ReadHeaderOnly(fs);
            string hk = hdr.Sign != UpkPackage.Signature
                ? $"zlý podpis 0x{hdr.Sign:X8}"
                : $"verzia={hdr.GameVersion} (0x{hdr.GameVersion:X8}) stlačený={hdr.Compressed}";
            headerStats[hk] = headerStats.GetValueOrDefault(hk) + 1;
            if (hdr.Sign != UpkPackage.Signature) { failed++; continue; }

            string src = abs;
            if (hdr.Compressed != 0)
            {
                if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true);
                Directory.CreateDirectory(tmpDir);
                var (ok, log) = Decompress(decompExe, abs, tmpDir, o.DecompressArgs);
                var produced = Directory.GetFiles(tmpDir, "*.upk", SearchOption.AllDirectories).FirstOrDefault();
                if (!ok || produced == null)
                {
                    decompFail++;
                    if (decompFail <= 5) rep.Line($"  Rozbalenie zlyhalo: {name}\n    {log.Trim().Replace("\n", "\n    ")}");
                    continue;
                }
                src = produced;
            }

            try
            {
                var r = SubtitleImporter.Import(src, Path.Combine(outFiles, rel), lines, o.AllowMismatch);
                unknownTypes += r.UnknownTypes;
                if (r.Written) { written++; overrides[rel] = Path.Combine(outFiles, rel); }
                else if (r.DialogueExports == 0) noDialogue++;
                else
                {
                    mismatch++;
                    if (mismatch <= 30) rep.Line($"  Nesedí počet riadkov: {name} (PS4 chce {r.LinesNeeded}, čeština má {r.LinesExpected})");
                }
            }
            catch (Exception ex)
            {
                failed++;
                if (failed <= 10) rep.Line($"  Chyba v {name}: {ex.GetType().Name}: {ex.Message}");
            }
        }
        if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true);
        rep.Line("Hlavičky UPK:");
        foreach (var kv in headerStats.OrderByDescending(k => k.Value)) rep.Line($"  {kv.Value}x {kv.Key}");
        rep.Line($"Vložené: {written} | bez textu: {noText} | bez titulkov: {noDialogue} | nesedí riadky: {mismatch} | rozbalenie zlyhalo: {decompFail} | chyby: {failed} | chýbajú v dumpe: {missing} | neznáme typy: {unknownTypes}");

        // ---- INT files and font ---------------------------------------------------------
        rep.Head("Menu (.int) a písmo");
        var intDir = all.Keys
            .Where(k => k.EndsWith(".int", StringComparison.OrdinalIgnoreCase))
            .Select(k => k.Substring(0, k.LastIndexOf('/')))
            .Where(d => d.EndsWith("/INT", StringComparison.OrdinalIgnoreCase) && d.Contains("Localization", StringComparison.OrdinalIgnoreCase))
            .GroupBy(d => d, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .Select(g => g.Key)
            .FirstOrDefault();
        if (intDir == null)
        {
            rep.Line("Priečinok Localization/INT som nenašiel. Menu ostane po anglicky.");
        }
        else
        {
            var ps4Ints = all.Keys.Where(k => k.StartsWith(intDir + "/", StringComparison.OrdinalIgnoreCase) && k.EndsWith(".int", StringComparison.OrdinalIgnoreCase))
                .ToDictionary(k => Path.GetFileName(k), k => k, StringComparer.OrdinalIgnoreCase);
            rep.Line($"Priečinok: {intDir} ({ps4Ints.Count} súborov .int)");
            int intDone = 0;
            var czOnly = new List<string>();
            foreach (var (fname, bytes) in cz.IntFiles())
            {
                if (fname.Equals("GFxFonts.int", StringComparison.OrdinalIgnoreCase)) continue;
                if (ps4Ints.TryGetValue(fname, out var rel))
                {
                    var dst = Path.Combine(outFiles, rel);
                    Directory.CreateDirectory(Path.GetDirectoryName(dst));
                    File.WriteAllBytes(dst, bytes);
                    overrides[rel] = dst;
                    intDone++;
                }
                else czOnly.Add(fname);
            }
            rep.Line($"Preložené .int: {intDone}. Len v PC verzii: {string.Join(", ", czOnly)}");
            var englishOnly = ps4Ints.Keys.Where(k => !cz.IntFiles().ContainsKey(k)).ToList();
            rep.Line($"Len na PS4 (ostanú po anglicky): {string.Join(", ", englishOnly)}");
            if (ps4Ints.Count > 0)
            {
                var sample = File.ReadAllBytes(all[ps4Ints.Values.First()]);
                rep.Line($"Kódovanie PS4 .int: {Bom(sample)}, českých: {Bom(cz.IntFiles().Values.First())}");
            }

            // GFxFonts.int + fonts_en.gfx (Czech letters)
            string cookedName = cookedRel.Contains('/') ? cookedRel.Substring(cookedRel.LastIndexOf('/') + 1) : cookedRel;
            string fontsRel = ps4Ints.TryGetValue("GFxFonts.int", out var gRel) ? gRel : intDir + "/GFxFonts.int";
            if (gRel != null)
            {
                var orig = Decode(File.ReadAllBytes(all[gRel]), out _);
                foreach (var l in orig.Split('\n').Where(l => l.TrimStart().StartsWith("FontLib", StringComparison.OrdinalIgnoreCase)))
                    rep.Line($"PS4 GFxFonts.int: {l.Trim()}");
            }
            var gtext = Decode(cz.GfxFontsInt, out var genc).Replace("CookedPCConsole", cookedName);
            if (o.FontLib != null)
                gtext = string.Join("\n", gtext.Split('\n').Select(l =>
                    l.TrimStart().StartsWith("FontLib=", StringComparison.OrdinalIgnoreCase) ? "FontLib=" + o.FontLib + "\r" : l));
            var gdst = Path.Combine(outFiles, fontsRel);
            Directory.CreateDirectory(Path.GetDirectoryName(gdst));
            File.WriteAllBytes(gdst, genc.GetPreamble().Concat(genc.GetBytes(gtext)).ToArray());
            overrides[fontsRel] = gdst;
            foreach (var l in gtext.Split('\n').Where(l => l.TrimStart().StartsWith("FontLib=", StringComparison.OrdinalIgnoreCase)))
                rep.Line($"Nový GFxFonts.int: {l.Trim()}");

            string gfxRel = cookedRel + "/fonts_en.gfx";
            if (cookedFiles.TryGetValue("fonts_en.gfx", out var existingGfx)) gfxRel = existingGfx;
            var gfxDst = Path.Combine(outFiles, gfxRel);
            Directory.CreateDirectory(Path.GetDirectoryName(gfxDst));
            File.WriteAllBytes(gfxDst, cz.FontsGfx);
            overrides[gfxRel] = gfxDst;
            rep.Line($"Písmo: {gfxRel}");
        }

        // ---- movies ----------------------------------------------------------------------------
        rep.Head("Titulky vo videách");
        foreach (var (movie, lines) in cz.MovieTexts)
        {
            var rel = all.Keys.FirstOrDefault(k => Path.GetFileName(k).Equals(movie, StringComparison.OrdinalIgnoreCase));
            if (rel == null) { rep.Line($"  {movie}: nie je v dumpe"); continue; }
            try
            {
                var (rep1, skip) = UsmImporter.Import(all[rel], Path.Combine(outFiles, rel), lines);
                if (rep1 > 0) overrides[rel] = Path.Combine(outFiles, rel);
                rep.Line($"  {movie}: vložené {rep1}, preskočené {skip}");
            }
            catch (Exception ex) { rep.Line($"  {movie}: chyba {ex.Message}"); }
        }

        File.WriteAllLines(Path.Combine(outRoot, "zmenene-subory.txt"), overrides.Keys.OrderBy(k => k));
        rep.Head("Výsledok");
        rep.Line($"Zmenených súborov: {overrides.Count}. Sú v: {outFiles}");

        // ---- PKG -----------------------------------------------------------------------------
        if (o.NoPkg) { rep.Line("PKG som nerobil (--no-pkg)."); return 0; }
        if (written == 0) { rep.Line("Do UPK sa nič nevložilo, PKG nerobím. Pošli report.txt."); return 4; }
        long free = FreeSpace(outRoot);
        if (free < dumpBytes + 2_000_000_000L)
        {
            rep.Line($"Na disku je {free / 1e9:F1} GB, PKG potrebuje asi {dumpBytes / 1e9 + 2:F1} GB. Uvoľni miesto alebo daj --out na iný disk.");
            return 5;
        }
        var files = new Dictionary<string, string>(all, StringComparer.OrdinalIgnoreCase);
        foreach (var (k, v) in overrides) files[k] = v;
        rep.Head("PKG");
        rep.Line("Staviam PKG. Trvá to dlho (kľudne hodinu).");
        var sw = Stopwatch.StartNew();
        var pkg = PkgMaker.Build(contentId, files, Path.Combine(outRoot, "pkg"), rep);
        rep.Line($"Hotovo za {sw.Elapsed:hh\\:mm\\:ss}: {pkg}");
        rep.Line("Nainštaluj ho na PS5 (etaHEN + kstuff-ng). Pôvodnú hru najprv odinštaluj, uložené pozície ostanú.");
        return 0;
    }

    static string FindDumpRoot(string path)
    {
        if (File.Exists(Path.Combine(path, "sce_sys", "param.sfo"))) return path;
        var hit = Directory.EnumerateFiles(path, "param.sfo", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3 })
            .Where(p => Path.GetFileName(Path.GetDirectoryName(p)).Equals("sce_sys", StringComparison.OrdinalIgnoreCase))
            .Select(p => Path.GetDirectoryName(Path.GetDirectoryName(p)))
            .OrderBy(p => p.Length)
            .FirstOrDefault();
        return hit ?? throw new DirectoryNotFoundException("V priečinku nie je sce_sys/param.sfo. Je to celý dump hry?");
    }

    static long FreeSpace(string path)
    {
        if (OperatingSystem.IsWindows()) return new DriveInfo(Path.GetPathRoot(path)).AvailableFreeSpace;
        var full = Path.GetFullPath(path);
        var drive = DriveInfo.GetDrives()
            .Where(d => { try { return d.IsReady && full.StartsWith(d.RootDirectory.FullName, StringComparison.Ordinal); } catch { return false; } })
            .OrderByDescending(d => d.RootDirectory.FullName.Length)
            .FirstOrDefault();
        return drive?.AvailableFreeSpace ?? long.MaxValue;
    }

    // decompress.exe is a Windows program. On macOS it runs through Wine, if installed.
    static (bool ok, string log) Decompress(string exe, string file, string outDir, string extra)
    {
        bool win = OperatingSystem.IsWindows();
        string wine = null;
        if (!win)
        {
            wine = new[] { "wine", "wine64" }
                .SelectMany(n => (Environment.GetEnvironmentVariable("PATH") ?? "").Split(':').Append("/opt/homebrew/bin").Append("/usr/local/bin")
                    .Select(d => Path.Combine(d, n)))
                .FirstOrDefault(File.Exists);
            if (wine == null)
                return (false, "Súbory hry sú stlačené. Na Macu ich rozbalí len Wine: brew install --cask wine-stable (alebo použi Windows).");
        }
        string W(string p) => win ? p : "Z:" + Path.GetFullPath(p).Replace('/', '\\');
        var psi = new ProcessStartInfo(win ? exe : wine)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(exe),
        };
        if (!win) psi.ArgumentList.Add(exe);
        psi.ArgumentList.Add("-out=" + W(outDir));
        foreach (var a in extra.Split(' ', StringSplitOptions.RemoveEmptyEntries)) psi.ArgumentList.Add(a);
        psi.ArgumentList.Add(W(file));
        using var p = Process.Start(psi);
        var stdout = p.StandardOutput.ReadToEndAsync();
        var stderr = p.StandardError.ReadToEndAsync();
        if (!p.WaitForExit(600_000)) { p.Kill(true); return (false, "časový limit"); }
        return (p.ExitCode == 0, stdout.Result + stderr.Result);
    }

    static string Bom(byte[] b) =>
        b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE ? "UTF-16LE" :
        b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF ? "UTF-8 BOM" : "bez BOM";

    internal static string Decode(byte[] b, out Encoding enc)
    {
        if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE) { enc = Encoding.Unicode; return enc.GetString(b, 2, b.Length - 2); }
        if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) { enc = new UTF8Encoding(true); return Encoding.UTF8.GetString(b, 3, b.Length - 3); }
        enc = Encoding.Latin1;
        return enc.GetString(b);
    }
}
