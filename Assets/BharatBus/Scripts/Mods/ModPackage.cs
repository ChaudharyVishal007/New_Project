using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace BharatBus.Mods
{
    /// <summary>
    /// Reads an UNTRUSTED .vehiclemod (ZIP) safely: entry names, extensions, counts, declared and actual sizes,
    /// compression ratio. Never extracts outside the target folder. See Docs/VEHICLE_MOD_SECURITY.md.
    /// </summary>
    public sealed class ModPackage : IDisposable
    {
        public const long MaxPackageBytes = 100L * 1024 * 1024;
        public const long MaxTotalUncompressed = 250L * 1024 * 1024;
        public const long MaxEntryBytes = 120L * 1024 * 1024;
        public const int MaxEntries = 16;
        public const int MaxNameLength = 128;
        public const double MaxRatio = 100.0;
        static readonly HashSet<string> AllowedExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".json", ".glb", ".png", ".jpg", ".jpeg", ".txt" };

        readonly FileStream file;
        readonly ZipArchive zip;
        readonly Dictionary<string, ZipArchiveEntry> entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.Ordinal);
        public IEnumerable<string> EntryNames => entries.Keys;

        ModPackage(FileStream f, ZipArchive z) { file = f; zip = z; }

        /// <summary>Open and check the archive structure. Throws <see cref="ModImportException"/> with a player-readable message.</summary>
        public static ModPackage Open(string path)
        {
            var fi = new FileInfo(path);
            if (!fi.Exists) throw new ModImportException("The file does not exist.");
            if (IsBussid(path)) throw new ModImportException(BussidMessage);   // checked first: BUSSID files are never parsed
            if (fi.Length > MaxPackageBytes) throw new ModImportException($"Package is {fi.Length / 1048576.0:0.0} MB; the limit is {MaxPackageBytes / 1048576} MB.");
            FileStream f = null; ZipArchive z = null;
            try
            {
                f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                z = new ZipArchive(f, ZipArchiveMode.Read, false);
                var p = new ModPackage(f, z);
                if (z.Entries.Count > MaxEntries) throw new ModImportException($"Package has {z.Entries.Count} files; the limit is {MaxEntries}.");
                long total = 0;
                foreach (var e in z.Entries)
                {
                    if (e.FullName.EndsWith("/")) { if (e.Length != 0) throw new ModImportException("Bad folder entry."); continue; }   // folders are ignored
                    string n = CheckName(e.FullName);
                    if (p.entries.ContainsKey(n)) throw new ModImportException($"Duplicate entry '{n}'.");
                    if (e.Length < 0 || e.Length > MaxEntryBytes) throw new ModImportException($"'{n}' is too large.");
                    if (e.CompressedLength > 0 && (double)e.Length / e.CompressedLength > MaxRatio) throw new ModImportException($"'{n}' has an impossible compression ratio (possible zip bomb).");
                    total += e.Length;
                    if (total > MaxTotalUncompressed) throw new ModImportException("Package expands to more than 250 MB.");
                    p.entries[n] = e;
                }
                return p;
            }
            catch (ModImportException) { z?.Dispose(); f?.Dispose(); throw; }
            catch (InvalidDataException) { z?.Dispose(); f?.Dispose(); throw new ModImportException("The file is not a valid .vehiclemod (damaged or not a ZIP archive)."); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException)
            { z?.Dispose(); f?.Dispose(); throw new ModImportException("The package could not be read: " + ex.Message); }
        }

        public const string BussidMessage = "BUSSID mods are not directly supported. Import a compatible Bharat Bus Simulator vehicle mod instead.";
        static readonly byte[] NrbfHeader = { 0x00, 0x01, 0x00, 0x00, 0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0x01, 0x00, 0x00, 0x00 };

        /// <summary>
        /// BUSSID packages (.bussidmod) are .NET BinaryFormatter (MS-NRBF) streams. They are recognised by extension or
        /// by the 13-byte stream header (files picked on Android arrive renamed), and refused without being parsed.
        /// See Docs/VEHICLE_MOD_SECURITY.md.
        /// </summary>
        public static bool IsBussid(string path)
        {
            if (path.EndsWith(".bussidmod", StringComparison.OrdinalIgnoreCase)) return true;
            try
            {
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                var head = new byte[NrbfHeader.Length];
                if (fs.Read(head, 0, head.Length) != head.Length) return false;
                for (int i = 0; i < head.Length; i++) if (head[i] != NrbfHeader[i]) return false;
                return true;
            }
            catch (Exception) { return false; }
        }

        /// <summary>Entry names: relative, no traversal, no drive or backslash, allowed extensions only.</summary>
        public static string CheckName(string raw)
        {
            if (string.IsNullOrEmpty(raw) || raw.Length > MaxNameLength) throw new ModImportException("Package contains an invalid file name.");
            if (raw.IndexOf('\\') >= 0 || raw.IndexOf(':') >= 0 || raw.StartsWith("/") || raw.IndexOf('\0') >= 0)
                throw new ModImportException($"Unsafe file name in package: '{Safe(raw)}'.");
            foreach (var part in raw.Split('/'))
                if (part == ".." || part == "." || part.Length == 0) throw new ModImportException($"Unsafe path in package: '{Safe(raw)}'.");
            if (raw.Contains("/")) throw new ModImportException($"Sub-folders are not allowed in a .vehiclemod ('{Safe(raw)}').");
            if (!AllowedExt.Contains(Path.GetExtension(raw))) throw new ModImportException($"File type not allowed in a vehicle mod: '{Safe(raw)}'.");
            return raw;
        }

        static string Safe(string s) => s.Length > 60 ? s.Substring(0, 60) + "…" : s;

        public bool Has(string name) => name != null && entries.ContainsKey(name);

        /// <summary>Read an entry into memory with a hard byte limit (actual inflated bytes, not the declared size).</summary>
        public byte[] Read(string name, long limit)
        {
            if (!entries.TryGetValue(name, out var e)) throw new ModImportException($"'{name}' is missing from the package.");
            if (e.Length > limit) throw new ModImportException($"'{name}' is larger than the allowed {limit / 1048576.0:0.#} MB.");
            using var s = e.Open();
            using var ms = new MemoryStream((int)Math.Min(e.Length, limit));
            var buf = new byte[81920]; long got = 0; int n;
            while ((n = s.Read(buf, 0, buf.Length)) > 0)
            {
                got += n;
                if (got > limit || got > e.Length) throw new ModImportException($"'{name}' inflates beyond its declared size.");
                ms.Write(buf, 0, n);
            }
            return ms.ToArray();
        }

        public string ReadText(string name, long limit) => System.Text.Encoding.UTF8.GetString(Read(name, limit));

        /// <summary>Extract the given entries into <paramref name="dir"/> (created). Each target path is verified to stay inside it.</summary>
        public void ExtractTo(string dir, IEnumerable<string> names)
        {
            string root = Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            Directory.CreateDirectory(root);
            foreach (var n in names)
            {
                string target = Path.GetFullPath(Path.Combine(root, CheckName(n)));
                if (!target.StartsWith(root, StringComparison.Ordinal)) throw new ModImportException("Unsafe path in package.");
                File.WriteAllBytes(target, Read(n, MaxEntryBytes));
            }
        }

        public void Dispose() { zip?.Dispose(); file?.Dispose(); }
    }

    public sealed class ModImportException : Exception { public ModImportException(string m) : base(m) { } }
}
