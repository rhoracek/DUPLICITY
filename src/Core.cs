// Jádro aplikace Duplicity – hledání duplicit, mazání, přejmenování, export.
// Kompatibilní s kompilátorem C# 5 (csc.exe z .NET Framework 4.x).
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Duplicity
{
    public sealed class DupGroup
    {
        public int Id;
        public long Size;
        public string Hash;
        public List<FileInfo> Files = new List<FileInfo>();   // seřazeno od nejstaršího po nejnovější

        public long Wasted { get { return Size * Math.Max(0, Files.Count - 1); } }
        public FileInfo Newest { get { return Files[Files.Count - 1]; } }
    }

    public sealed class ScanOptions
    {
        public List<string> Roots = new List<string>();
        public long MinSize = 1;
        public string[] Exclude = new string[0];
        public bool SameDate;
        public bool SkipSystem = true;
    }

    public sealed class ScanResult
    {
        public List<DupGroup> Groups;
        public List<string> Errors;
        public int FileCount;
        public TimeSpan Elapsed;
        public bool Cancelled;
    }

    public static class Fmt
    {
        public static string Size(long b)
        {
            if (b >= 1L << 40) return string.Format("{0:N2} TB", b / (double)(1L << 40));
            if (b >= 1L << 30) return string.Format("{0:N2} GB", b / (double)(1L << 30));
            if (b >= 1L << 20) return string.Format("{0:N1} MB", b / (double)(1L << 20));
            if (b >= 1L << 10) return string.Format("{0:N0} kB", b / 1024.0);
            return b + " B";
        }

        public static string Count(int n, string one, string few, string many)
        {
            if (n == 1) return n + " " + one;
            if (n >= 2 && n <= 4) return n + " " + few;
            return n.ToString("N0") + " " + many;
        }
    }

    /// <summary>
    /// Porovnání ve třech krocích (rychlé i přes síť):
    /// 1) velikost (+ volitelně datum) – čte se jen adresář,
    /// 2) SHA-256 prvních 64 kB,
    /// 3) SHA-256 celého souboru jen u zbylých kandidátů.
    /// </summary>
    public sealed class Scanner
    {
        const int PartialBytes = 64 * 1024;
        static readonly string[] SkipDirs =
        {
            "$RECYCLE.BIN", "System Volume Information",             // Windows
            "#recycle", "#snapshot", "@eaDir",                       // Synology
            "@Recycle", "@Recently-Snapshot"                         // QNAP
        };

        volatile bool cancel;
        readonly Stopwatch throttle = Stopwatch.StartNew();
        readonly byte[] buffer = new byte[1024 * 1024];
        long bytesDone, bytesTotal;
        List<string> errors;

        /// <summary>text, procenta (-1 = neurčito)</summary>
        public event Action<string, int> Progress;

        public void RequestCancel() { cancel = true; }

        void Report(string text, int percent, bool force)
        {
            if (!force && throttle.ElapsedMilliseconds < 100) return;
            throttle.Restart();
            var h = Progress;
            if (h != null) h(text, percent);
        }

        public ScanResult Run(ScanOptions o)
        {
            cancel = false;
            errors = new List<string>();
            var sw = Stopwatch.StartNew();
            var excl = o.Exclude.Where(e => !string.IsNullOrWhiteSpace(e)).Select(e => WildcardToRegex(e.Trim())).ToList();

            Report("Procházím složky…", -1, true);
            var files = ListFiles(o.Roots, Math.Max(1, o.MinSize), excl, o.SkipSystem);

            // 1) velikost (+ datum s tolerancí 2 s kvůli FAT/NAS)
            var buckets = new Dictionary<string, List<FileInfo>>();
            foreach (var f in files)
            {
                string key = o.SameDate
                    ? f.Length + "|" + (f.LastWriteTimeUtc.Ticks / 20000000L)
                    : f.Length.ToString();
                List<FileInfo> l;
                if (!buckets.TryGetValue(key, out l)) { l = new List<FileInfo>(); buckets[key] = l; }
                l.Add(f);
            }
            var sizeGroups = buckets.Values.Where(l => l.Count > 1).ToList();
            int candidates = sizeGroups.Sum(g => g.Count), done = 0;

            // 2) začátek souboru
            var partial = new List<DupGroup>();
            foreach (var g in sizeGroups)
            {
                if (cancel) break;
                done += g.Count;
                Report(string.Format("Porovnávám začátky souborů: {0:N0} z {1:N0}", done, candidates),
                       (int)(100L * done / Math.Max(1, candidates)), false);
                foreach (var sub in SplitByHash(g, PartialBytes))
                    partial.Add(new DupGroup { Size = g[0].Length, Hash = sub.Key, Files = sub.Value });
            }

            // 3) celý obsah
            bytesDone = 0;
            bytesTotal = partial.Where(p => p.Size > PartialBytes).Sum(p => p.Size * p.Files.Count);
            var result = new List<DupGroup>();
            foreach (var p in partial)
            {
                if (cancel) break;
                if (p.Size <= PartialBytes) { result.Add(p); continue; }   // malý soubor je už zahashovaný celý
                foreach (var sub in SplitByHash(p.Files, -1))
                    result.Add(new DupGroup { Size = p.Size, Hash = sub.Key, Files = sub.Value });
            }

            result = result.OrderByDescending(g => g.Wasted).ToList();
            for (int i = 0; i < result.Count; i++)
            {
                result[i].Id = i + 1;
                result[i].Files = result[i].Files
                    .OrderBy(f => f.LastWriteTimeUtc)
                    .ThenBy(f => f.FullName, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }

            return new ScanResult { Groups = result, Errors = errors, FileCount = files.Count, Elapsed = sw.Elapsed, Cancelled = cancel };
        }

        static Regex WildcardToRegex(string mask)
        {
            return new Regex("^" + Regex.Escape(mask).Replace(@"\*", ".*").Replace(@"\?", ".") + "$",
                             RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        List<FileInfo> ListFiles(IEnumerable<string> roots, long minSize, List<Regex> excl, bool skipSystem)
        {
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var files = new List<FileInfo>();
            var stack = new Stack<DirectoryInfo>();

            foreach (var r in roots)
            {
                try
                {
                    var d = new DirectoryInfo(r);
                    if (d.Exists) stack.Push(d);
                    else errors.Add("Složka neexistuje nebo není dostupná: " + r);
                }
                catch (Exception ex) { errors.Add(r + ": " + ex.Message); }
            }

            int dirs = 0;
            while (stack.Count > 0 && !cancel)
            {
                var dir = stack.Pop();
                // překrývající se složky (např. D:\ a D:\Foto) se projdou jen jednou
                if (!visited.Add(dir.FullName.TrimEnd('\\'))) continue;
                dirs++;
                Report(string.Format("Procházím složky ({0:N0} složek, {1:N0} souborů): {2}", dirs, files.Count, dir.FullName), -1, false);
                try
                {
                    foreach (var sub in dir.EnumerateDirectories())
                    {
                        // symbolické odkazy a junctiony přeskočit – zabrání nekonečným smyčkám
                        if ((sub.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                        if (SkipDirs.Contains(sub.Name, StringComparer.OrdinalIgnoreCase)) continue;
                        if (skipSystem && FileOps.IsSystemDir(sub)) continue;
                        stack.Push(sub);
                    }
                    foreach (var f in dir.EnumerateFiles())
                    {
                        if (f.Length < minSize) continue;
                        if (excl.Any(rx => rx.IsMatch(f.Name))) continue;
                        files.Add(f);
                    }
                }
                catch (Exception ex) { errors.Add(dir.FullName + ": " + ex.Message); }
            }
            return files;
        }

        List<KeyValuePair<string, List<FileInfo>>> SplitByHash(List<FileInfo> group, long maxBytes)
        {
            var map = new Dictionary<string, List<FileInfo>>();
            foreach (var f in group)
            {
                if (cancel) break;
                string h;
                try { h = HashFile(f.FullName, maxBytes); }
                catch (OperationCanceledException) { break; }
                catch (Exception ex) { errors.Add(f.FullName + ": " + ex.Message); continue; }
                List<FileInfo> l;
                if (!map.TryGetValue(h, out l)) { l = new List<FileInfo>(); map[h] = l; }
                l.Add(f);
            }
            return map.Where(kv => kv.Value.Count > 1).ToList();
        }

        string HashFile(string path, long maxBytes)
        {
            using (var sha = SHA256.Create())
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 65536, FileOptions.SequentialScan))
            {
                long read = 0;
                while (true)
                {
                    if (cancel) throw new OperationCanceledException();
                    int want = buffer.Length;
                    if (maxBytes >= 0) want = (int)Math.Min(want, maxBytes - read);
                    if (want <= 0) break;
                    int n = fs.Read(buffer, 0, want);
                    if (n <= 0) break;
                    sha.TransformBlock(buffer, 0, n, null, 0);
                    read += n;
                    if (maxBytes < 0)
                    {
                        bytesDone += n;
                        Report(string.Format("Porovnávám obsah: {0} z {1} – {2}", Fmt.Size(bytesDone), Fmt.Size(bytesTotal), path),
                               (int)Math.Min(100, 100 * bytesDone / Math.Max(1, bytesTotal)), false);
                    }
                }
                sha.TransformFinalBlock(buffer, 0, 0);
                return BitConverter.ToString(sha.Hash).Replace("-", "");
            }
        }
    }

    public sealed class FileTarget
    {
        public DupGroup Group;
        public FileInfo File;
        public FileTarget(DupGroup g, FileInfo f) { Group = g; File = f; }
    }

    public sealed class ActionResult
    {
        /// <summary>původní cesta → nová cesta (null = smazáno)</summary>
        public List<KeyValuePair<string, string>> Done = new List<KeyValuePair<string, string>>();
        public List<string> Failed = new List<string>();
    }

    public static class FileOps
    {
        static readonly Dictionary<string, bool> netCache = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        static readonly Regex DupSuffix = new Regex(@" \(duplicita \d+\)$");

        public static bool IsNetwork(string path)
        {
            if (path.StartsWith(@"\\")) return true;
            string root = Path.GetPathRoot(path);
            bool net;
            lock (netCache)
            {
                if (!netCache.TryGetValue(root, out net))
                {
                    try { net = new DriveInfo(root).DriveType == DriveType.Network; } catch { net = false; }
                    netCache[root] = net;
                }
            }
            return net;
        }

        // Složky Windows a programů: duplicity v nich jsou záměrné, jejich smazání může rozbít programy nebo systém.
        static readonly string[] SystemRootDirs =
        {
            "Windows", "Windows.old", "Program Files", "Program Files (x86)", "ProgramData",
            "$WINDOWS.~BT", "$Windows.~WS", "$WinREAgent", "Recovery", "PerfLogs", "Config.Msi", "MSOCache"
        };
        // Kdekoli ve stromu (např. C:\Users\jan\AppData)
        static readonly string[] SystemAnyDirs = { "AppData" };

        /// <summary>Je složka systémová? (složka Windows/programů v kořeni disku nebo AppData kdekoli)</summary>
        public static bool IsSystemDir(DirectoryInfo d)
        {
            if (SystemAnyDirs.Contains(d.Name, StringComparer.OrdinalIgnoreCase)) return true;
            return d.Parent != null && d.Parent.Parent == null
                && SystemRootDirs.Contains(d.Name, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>Leží soubor uvnitř systémové složky?</summary>
        public static bool IsSystemPath(string path)
        {
            try
            {
                for (var d = new FileInfo(path).Directory; d != null; d = d.Parent)
                    if (IsSystemDir(d)) return true;
            }
            catch { }
            return false;
        }

        public static string LocationType(string path)
        {
            if (path.StartsWith(@"\\")) return "Síťová cesta";
            try
            {
                switch (new DriveInfo(Path.GetPathRoot(path)).DriveType)
                {
                    case DriveType.Fixed: return "Místní disk";
                    case DriveType.Network: return "Síťový disk";
                    case DriveType.Removable: return "Výměnný disk";
                    case DriveType.CDRom: return "CD/DVD";
                }
            }
            catch { }
            return "Jiné";
        }

        /// <summary>„foto.jpg“ → „foto (duplicita 1).jpg“; při kolizi se číslo zvýší.</summary>
        public static string DuplicateName(FileInfo f, int n)
        {
            string baseName = DupSuffix.Replace(Path.GetFileNameWithoutExtension(f.Name), "");
            string candidate;
            do
            {
                candidate = Path.Combine(f.DirectoryName, string.Format("{0} (duplicita {1}){2}", baseName, n, f.Extension));
                n++;
            } while (File.Exists(candidate) || Directory.Exists(candidate));
            return candidate;
        }

        /// <summary>Místní soubory do Koše, soubory na síti trvale (síťová sdílení nemají Koš).</summary>
        public static ActionResult Delete(IEnumerable<FileTarget> targets)
        {
            var r = new ActionResult();
            foreach (var t in targets)
            {
                string p = t.File.FullName;
                try
                {
                    if (IsNetwork(p))
                        File.Delete(p);
                    else
                        Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(p,
                            Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                            Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                    r.Done.Add(new KeyValuePair<string, string>(p, null));
                }
                catch (Exception ex) { r.Failed.Add(p + ": " + ex.Message); }
            }
            return r;
        }

        /// <summary>Přidá k názvu číslo duplicity; čísluje se v rámci skupiny od nejstaršího souboru.</summary>
        public static ActionResult Rename(IEnumerable<FileTarget> targets)
        {
            var r = new ActionResult();
            var counter = new Dictionary<int, int>();
            foreach (var t in targets)
            {
                string p = t.File.FullName;
                try
                {
                    int n;
                    counter.TryGetValue(t.Group.Id, out n);
                    counter[t.Group.Id] = ++n;
                    string target = DuplicateName(t.File, n);
                    File.Move(p, target);
                    r.Done.Add(new KeyValuePair<string, string>(p, target));
                }
                catch (Exception ex) { r.Failed.Add(p + ": " + ex.Message); }
            }
            return r;
        }

        /// <summary>Promítne výsledek akce do skupin; vrátí skupiny, které mají stále víc než 1 soubor.</summary>
        public static List<DupGroup> Apply(List<DupGroup> groups, ActionResult r)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var d in r.Done) map[d.Key] = d.Value;
            foreach (var g in groups)
            {
                var list = new List<FileInfo>();
                foreach (var f in g.Files)
                {
                    string to;
                    if (!map.TryGetValue(f.FullName, out to)) list.Add(f);
                    else if (to != null) list.Add(new FileInfo(to));
                }
                g.Files = list;
            }
            return groups.Where(g => g.Files.Count > 1).ToList();
        }

        public static void ExportCsv(IEnumerable<DupGroup> groups, string file)
        {
            Func<string, string> q = s => "\"" + (s ?? "").Replace("\"", "\"\"") + "\"";
            var sb = new StringBuilder();
            sb.AppendLine("Skupina;Velikost_B;Velikost;Změněno;Stav;Cesta;SHA256");
            foreach (var g in groups)
                for (int i = 0; i < g.Files.Count; i++)
                {
                    var f = g.Files[i];
                    sb.AppendLine(string.Join(";", new[]
                    {
                        g.Id.ToString(), g.Size.ToString(), q(Fmt.Size(g.Size)),
                        q(f.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss")),
                        q(i == g.Files.Count - 1 ? "nejnovější" : "starší kopie"),
                        q(f.FullName), g.Hash
                    }));
                }
            // UTF-8 s BOM a středník = správně se otevře v české verzi Excelu
            File.WriteAllText(file, sb.ToString(), new UTF8Encoding(true));
        }
    }

    /// <summary>Připojení k síťovému sdílení jiným účtem (jako „net use“, ale heslo nejde přes příkazovou řádku).</summary>
    public static class NetConnect
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        class NETRESOURCE
        {
            public int dwScope, dwType, dwDisplayType, dwUsage;
            public string lpLocalName, lpRemoteName, lpComment, lpProvider;
        }

        [DllImport("mpr.dll", CharSet = CharSet.Unicode)]
        static extern int WNetAddConnection2(NETRESOURCE netResource, string password, string username, int flags);

        /// <summary>Vrátí null při úspěchu, jinak text chyby.</summary>
        public static string Connect(string path, string user, string password)
        {
            var m = Regex.Match(path, @"^(\\\\[^\\]+\\[^\\]+)");
            if (!m.Success) return "Cesta musí mít tvar \\\\server\\sdílená_složka.";
            var nr = new NETRESOURCE { dwType = 1 /* RESOURCETYPE_DISK */, lpRemoteName = m.Groups[1].Value };
            int rc = WNetAddConnection2(nr, password, string.IsNullOrEmpty(user) ? null : user, 0);
            return rc == 0 ? null : new Win32Exception(rc).Message;
        }
    }
}
