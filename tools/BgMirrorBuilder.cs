using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using SpeedModCore;

namespace BgMirrorBuilderTool
{
    internal static class Program
    {
        private sealed class LangStats
        {
            public string Lang;
            public int Heroes;
            public int Comps;
            public int Timewarped;
            public int UniqueCards;
            public int TranslationCache;
            public long GzipBytes;
        }

        private static int Main(string[] args)
        {
            if (args.Length < 1 || string.IsNullOrEmpty(args[0]))
            {
                Console.Error.WriteLine("Usage: BgMirrorBuilder.exe <outDir> [prevDir]");
                return 2;
            }

            string outDir = Path.GetFullPath(args[0]);
            string prevDir = (args.Length >= 2 && !string.IsNullOrEmpty(args[1])) ? Path.GetFullPath(args[1]) : null;
            Directory.CreateDirectory(outDir);

            string tempRoot = Path.Combine(Path.GetTempPath(), "BgMirrorBuilder_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempRoot);

            try
            {
                string[] langs = new string[] { "ru", "en" };
                LangStats[] stats = new LangStats[langs.Length];

                for (int i = 0; i < langs.Length; i++)
                {
                    stats[i] = BuildForLang(langs[i], outDir, prevDir, tempRoot);
                }

                WriteMetaJson(Path.Combine(outDir, "meta.json"), stats);
                Console.WriteLine("Mirror build complete: " + outDir);
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("ERROR: " + ex.Message);
                return 1;
            }
            finally
            {
                try
                {
                    if (Directory.Exists(tempRoot))
                    {
                        Directory.Delete(tempRoot, true);
                    }
                }
                catch
                {
                }
            }
        }

        private static LangStats BuildForLang(string lang, string outDir, string prevDir, string tempRoot)
        {
            Console.WriteLine("=== Building BG mirror (" + lang + ") ===");
            Loc.SetLanguage(lang);

            string tempGame = Path.Combine(tempRoot, "game_" + lang);
            string managedDir = Path.Combine(Path.Combine(tempGame, "Hearthstone_Data"), "Managed");
            Directory.CreateDirectory(managedDir);
            File.WriteAllBytes(Path.Combine(managedDir, "Assembly-CSharp.dll"), new byte[0]);

            string tempCache = Path.Combine(tempRoot, "cache_" + lang);
            Directory.CreateDirectory(tempCache);
            BgDataCore.CacheDirectoryOverride = tempCache;

            string targetJsonPath = Path.Combine(managedDir, BgDataCore.BgDataFileName);
            if (!string.IsNullOrEmpty(prevDir))
            {
                string prevGz = Path.Combine(prevDir, "bgdata_" + lang + ".json.gz");
                if (File.Exists(prevGz))
                {
                    Console.WriteLine("Reusing previous snapshot cache: " + prevGz);
                    GunzipToFile(prevGz, targetJsonPath);
                }
            }

            OpResult res = BgDataCore.UpdateDatabase(tempGame, Console.WriteLine, null, true);
            if (!res.Success)
            {
                throw new InvalidOperationException("UpdateDatabase(" + lang + ") failed: " + res.Message);
            }

            if (!File.Exists(targetJsonPath))
            {
                throw new FileNotFoundException("Expected output JSON not found: " + targetJsonPath);
            }

            BgDatabase db = BgDataCore.LoadDatabaseFromFile(targetJsonPath);
            if (db == null || db.Heroes.Count < 50 || db.Comps.Count < 3)
            {
                throw new InvalidOperationException("Validation failed for " + lang + ": Heroes=" +
                    (db != null ? db.Heroes.Count : 0) + ", Comps=" + (db != null ? db.Comps.Count : 0));
            }

            string outGz = Path.Combine(outDir, "bgdata_" + lang + ".json.gz");
            GzipFromFile(targetJsonPath, outGz);

            FileInfo fi = new FileInfo(outGz);
            if (!fi.Exists || fi.Length < 1024)
            {
                throw new InvalidOperationException("Output gzip is empty or too small: " + outGz);
            }

            // Round-trip verify gzip integrity.
            string roundTripJson = GunzipToString(outGz);
            BgDatabase verified = BgDataCore.ParseDatabaseJson(roundTripJson);
            if (verified == null || verified.Heroes.Count != db.Heroes.Count || verified.Comps.Count != db.Comps.Count)
            {
                throw new InvalidOperationException("Gzip round-trip verification failed for " + outGz);
            }

            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "Verified {0}: {1} bytes gz | Heroes={2} Comps={3} Timewarped={4} Unique={5} TCache={6}",
                outGz, fi.Length, verified.Heroes.Count, verified.Comps.Count,
                verified.Timewarped.Count, verified.UniqueCards.Count, verified.TranslationCache.Count));

            LangStats st = new LangStats();
            st.Lang = lang;
            st.Heroes = verified.Heroes.Count;
            st.Comps = verified.Comps.Count;
            st.Timewarped = verified.Timewarped.Count;
            st.UniqueCards = verified.UniqueCards.Count;
            st.TranslationCache = verified.TranslationCache.Count;
            st.GzipBytes = fi.Length;
            return st;
        }

        private static void GzipFromFile(string srcPath, string dstGzPath)
        {
            using (FileStream src = File.OpenRead(srcPath))
            using (FileStream dst = File.Create(dstGzPath))
            using (GZipStream gz = new GZipStream(dst, CompressionMode.Compress))
            {
                src.CopyTo(gz);
            }
        }

        private static void GunzipToFile(string srcGzPath, string dstPath)
        {
            using (FileStream src = File.OpenRead(srcGzPath))
            using (GZipStream gz = new GZipStream(src, CompressionMode.Decompress))
            using (FileStream dst = File.Create(dstPath))
            {
                gz.CopyTo(dst);
            }
        }

        private static string GunzipToString(string srcGzPath)
        {
            using (FileStream src = File.OpenRead(srcGzPath))
            using (GZipStream gz = new GZipStream(src, CompressionMode.Decompress))
            using (StreamReader sr = new StreamReader(gz, Encoding.UTF8))
            {
                return sr.ReadToEnd();
            }
        }

        private static void WriteMetaJson(string path, LangStats[] stats)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{\n");
            sb.Append("  \"UpdatedUtc\": \"").Append(DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)).Append("\",\n");
            for (int i = 0; i < stats.Length; i++)
            {
                LangStats s = stats[i];
                sb.Append("  \"").Append(s.Lang).Append("\": {");
                sb.Append("\"Heroes\":").Append(s.Heroes);
                sb.Append(",\"Comps\":").Append(s.Comps);
                sb.Append(",\"Timewarped\":").Append(s.Timewarped);
                sb.Append(",\"UniqueCards\":").Append(s.UniqueCards);
                sb.Append(",\"TranslationCache\":").Append(s.TranslationCache);
                sb.Append(",\"GzipBytes\":").Append(s.GzipBytes);
                sb.Append("}").Append(i + 1 < stats.Length ? ",\n" : "\n");
            }
            sb.Append("}\n");
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        }
    }
}
