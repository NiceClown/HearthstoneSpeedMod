using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace SpeedModCore
{
    public sealed class HookCheckItem
    {
        public string Name;
        public bool Ok;
        public string Detail;

        public HookCheckItem(string name, bool ok, string detail)
        {
            Name = name;
            Ok = ok;
            Detail = detail;
        }
    }

    public sealed class CascDumpReport
    {
        public bool Available;
        public string Error;

        public string BuildName;
        public string BuildConfigKey;
        public string CdnConfigKey;

        public string ExpectedAssemblyMd5;
        public long ExpectedAssemblySize;
        public string AssemblyEKey;

        public string ExpectedT5CoreMd5;
        public string CurrentT5CoreMd5;
        public bool T5CoreMatchesVanilla;

        public string CurrentAssemblyMd5;
        public bool CurrentMatchesVanilla;

        public string BackupMd5;
        public bool BackupMatchesVanilla;

        public bool AvailableInLocalData;
        public bool CanRecoverFromCdn;

        public List<HookCheckItem> HookChecks = new List<HookCheckItem>();

        public bool AllHooksCompatible
        {
            get
            {
                if (HookChecks == null || HookChecks.Count == 0)
                {
                    return false;
                }
                for (int i = 0; i < HookChecks.Count; i++)
                {
                    if (!HookChecks[i].Ok)
                    {
                        return false;
                    }
                }
                return true;
            }
        }
    }

    public sealed class OnlineBuildInfo
    {
        public bool Success;
        public string Error;
        public string Region;
        public string LiveBuildConfig;
        public string LiveVersionName;
        public string LiveBuildId;
        public bool MatchesLocalBuild;
    }

    /// <summary>
    /// Pure C# local CASC storage inspector, Blizzard TACT online checker,
    /// and verified vanilla Assembly-CSharp.dll recovery utility.
    /// </summary>
    public static class CascTools
    {
        private const string TargetAssemblyRelPath = "Hearthstone_Data/Managed/Assembly-CSharp.dll";
        private const string TargetT5CoreRelPath = "Hearthstone_Data/Managed/Blizzard.T5.Core.dll";

        private struct IdxEntry
        {
            public int ArchiveIndex;
            public long Offset;
            public int Size;
        }

        private struct ConfigPair
        {
            public string BuildConfigKey;
            public string BuildConfigPath;
            public string CdnConfigKey;
            public string CdnConfigPath;
        }

        private struct CdnIndexLocation
        {
            public bool Found;
            public string ArchiveName;
            public long Offset;
            public int Size;
        }

        public static CascDumpReport InspectLocal(string gamePath)
        {
            CascDumpReport report = new CascDumpReport();
            try
            {
                if (string.IsNullOrEmpty(gamePath) || !Directory.Exists(gamePath))
                {
                    report.Error = "Папка игры не найдена.";
                    return report;
                }

                string dataRoot = Path.Combine(gamePath, "Data");
                string configRoot = Path.Combine(dataRoot, "config");
                string localDataDir = Path.Combine(dataRoot, "data");
                if (!Directory.Exists(configRoot) || !Directory.Exists(localDataDir))
                {
                    report.Error = "Хранилище CASC (Data\\config или Data\\data) отсутствует.";
                    return report;
                }

                ConfigPair configs = FindActiveConfigs(gamePath, configRoot);
                if (string.IsNullOrEmpty(configs.BuildConfigPath) || !File.Exists(configs.BuildConfigPath))
                {
                    report.Error = "Не найден активный файл Build Configuration в Data\\config.";
                    return report;
                }

                report.BuildConfigKey = configs.BuildConfigKey;
                report.CdnConfigKey = configs.CdnConfigKey;

                Dictionary<string, string> buildProps = ParseKeyValueConfig(configs.BuildConfigPath);
                string buildName;
                if (buildProps.TryGetValue("build-name", out buildName))
                {
                    report.BuildName = buildName;
                }

                string installLine;
                string encodingLine;
                if (!buildProps.TryGetValue("install", out installLine) || !buildProps.TryGetValue("encoding", out encodingLine))
                {
                    report.Error = "Build Configuration не содержит ключи install/encoding.";
                    return report;
                }

                string installEKey = GetSecondTokenOrFirst(installLine);
                string encodingEKey = GetSecondTokenOrFirst(encodingLine);
                if (string.IsNullOrEmpty(installEKey) || string.IsNullOrEmpty(encodingEKey))
                {
                    report.Error = "Не удалось разобрать EKey манифестов install/encoding.";
                    return report;
                }

                Dictionary<string, IdxEntry> idxMap = LoadLocalIndices(localDataDir);
                if (idxMap.Count == 0)
                {
                    report.Error = "Локальные индексы Data\\data\\*.idx пусты.";
                    return report;
                }

                byte[] installRaw = ReadLocalBlte(localDataDir, idxMap, installEKey);
                if (installRaw == null)
                {
                    report.Error = "Манифест Install недоступен в локальном хранилище CASC.";
                    return report;
                }

                byte[] asmCKeyBytes = null;
                long asmSize = 0;
                byte[] t5CKeyBytes = null;
                if (!ParseInstallManifest(installRaw, out asmCKeyBytes, out asmSize, out t5CKeyBytes) || asmCKeyBytes == null)
                {
                    report.Error = "Файл Assembly-CSharp.dll не найден в CASC Install-манифесте.";
                    return report;
                }

                report.ExpectedAssemblyMd5 = BytesToHex(asmCKeyBytes, 0, asmCKeyBytes.Length);
                report.ExpectedAssemblySize = asmSize;
                if (t5CKeyBytes != null)
                {
                    report.ExpectedT5CoreMd5 = BytesToHex(t5CKeyBytes, 0, t5CKeyBytes.Length);
                }

                byte[] encodingRaw = ReadLocalBlte(localDataDir, idxMap, encodingEKey);
                if (encodingRaw != null)
                {
                    byte[] asmEKeyBytes = LookupEncodingEKey(encodingRaw, asmCKeyBytes);
                    if (asmEKeyBytes != null)
                    {
                        report.AssemblyEKey = BytesToHex(asmEKeyBytes, 0, asmEKeyBytes.Length);
                        string ekeyPrefix = report.AssemblyEKey.Length >= 18
                            ? report.AssemblyEKey.Substring(0, 18)
                            : report.AssemblyEKey;
                        report.AvailableInLocalData = idxMap.ContainsKey(ekeyPrefix);
                        report.CanRecoverFromCdn = true;
                    }
                }

                string managedDir = InstallerCore.ManagedDirFor(gamePath);
                string asmPath = InstallerCore.AssemblyPathFor(gamePath);
                string backupPath = asmPath + InstallerCore.BackupSuffix;
                string t5Path = Path.Combine(managedDir, "Blizzard.T5.Core.dll");

                if (File.Exists(asmPath))
                {
                    report.CurrentAssemblyMd5 = ComputeFileMd5(asmPath);
                    report.CurrentMatchesVanilla = string.Equals(
                        report.CurrentAssemblyMd5, report.ExpectedAssemblyMd5, StringComparison.OrdinalIgnoreCase);
                }

                if (File.Exists(backupPath))
                {
                    report.BackupMd5 = ComputeFileMd5(backupPath);
                    report.BackupMatchesVanilla = string.Equals(
                        report.BackupMd5, report.ExpectedAssemblyMd5, StringComparison.OrdinalIgnoreCase);
                }

                if (File.Exists(t5Path))
                {
                    report.CurrentT5CoreMd5 = ComputeFileMd5(t5Path);
                    if (!string.IsNullOrEmpty(report.ExpectedT5CoreMd5))
                    {
                        report.T5CoreMatchesVanilla = string.Equals(
                            report.CurrentT5CoreMd5, report.ExpectedT5CoreMd5, StringComparison.OrdinalIgnoreCase);
                    }
                }

                report.Available = true;
            }
            catch (Exception ex)
            {
                report.Available = false;
                report.Error = ex.Message;
            }

            return report;
        }

        public static OnlineBuildInfo CheckOnlineVersion(string localBuildConfig, int timeoutMs)
        {
            OnlineBuildInfo info = new OnlineBuildInfo();
            if (timeoutMs <= 0)
            {
                timeoutMs = 4500;
            }

            EnableTls12();

            string[] endpoints = new string[]
            {
                "http://eu.patch.battle.net:1119/hsb/versions",
                "http://us.patch.battle.net:1119/hsb/versions"
            };

            string body = null;
            string lastError = null;
            for (int i = 0; i < endpoints.Length; i++)
            {
                try
                {
                    body = HttpGetString(endpoints[i], timeoutMs);
                    if (!string.IsNullOrEmpty(body))
                    {
                        break;
                    }
                }
                catch (Exception ex)
                {
                    lastError = ex.Message;
                }
            }

            if (string.IsNullOrEmpty(body))
            {
                info.Error = string.IsNullOrEmpty(lastError) ? "Нет ответа от сервера Blizzard TACT." : lastError;
                return info;
            }

            string[] chosenRow = null;
            string[] fallbackUs = null;
            string[] lines = body.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal) || line.IndexOf("!STRING", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }

                string[] cols = line.Split('|');
                if (cols.Length < 6)
                {
                    continue;
                }

                string region = cols[0].Trim().ToLowerInvariant();
                if (region == "eu")
                {
                    chosenRow = cols;
                    break;
                }
                if (region == "us" && fallbackUs == null)
                {
                    fallbackUs = cols;
                }
            }

            if (chosenRow == null)
            {
                chosenRow = fallbackUs;
            }

            if (chosenRow == null)
            {
                info.Error = "Не найден актуальный регион в ответе TACT versions.";
                return info;
            }

            info.Success = true;
            info.Region = chosenRow[0].Trim();
            info.LiveBuildConfig = chosenRow[1].Trim();
            info.LiveBuildId = chosenRow[4].Trim();
            info.LiveVersionName = chosenRow[5].Trim();
            info.MatchesLocalBuild = !string.IsNullOrEmpty(localBuildConfig) &&
                string.Equals(info.LiveBuildConfig, localBuildConfig, StringComparison.OrdinalIgnoreCase);

            return info;
        }

        public static OpResult RecoverVanillaAssembly(string gamePath, Action<string> log, Action<int> progress)
        {
            Action<string> write = log ?? delegate { };
            Action<int> reportProgress = progress ?? delegate { };

            if (!InstallerCore.LooksLikeHearthstone(gamePath))
            {
                return new OpResult(false, "Папка Hearthstone недействительна: " + gamePath);
            }

            if (InstallerCore.IsGameRunning())
            {
                return new OpResult(false, "Hearthstone запущен. Сначала закройте игру.");
            }

            reportProgress(2);
            write("Проверка локального CASC-индекса...");
            CascDumpReport dump = InspectLocal(gamePath);
            if (!dump.Available || string.IsNullOrEmpty(dump.ExpectedAssemblyMd5))
            {
                return new OpResult(false, "Не удалось прочитать CASC-манифест: " + (dump.Error ?? "неизвестная ошибка"));
            }

            string asmPath = InstallerCore.AssemblyPathFor(gamePath);
            string backupPath = asmPath + InstallerCore.BackupSuffix;
            string runtimePath = Path.Combine(InstallerCore.ManagedDirFor(gamePath), InstallerCore.ModAssemblyFile);

            write("Ожидаемый оригинал Assembly-CSharp.dll (билд " + (dump.BuildName ?? "?") + "): MD5 " + dump.ExpectedAssemblyMd5);

            // Fast path A: clean backup already matches CASC vanilla hash.
            if (dump.BackupMatchesVanilla && File.Exists(backupPath))
            {
                write("Найден локальный бэкап, полностью совпадающий с CASC. Восстанавливаем без сети...");
                reportProgress(70);
                File.Copy(backupPath, asmPath, true);
                TryDelete(runtimePath);
                reportProgress(100);
                return new OpResult(true, "Оригинальный Assembly-CSharp.dll восстановлен из проверенного бэкапа.");
            }

            byte[] decodedBytes = null;

            // Fast path B: check if payload is already present in Data\data\*.idx.
            if (dump.AvailableInLocalData && !string.IsNullOrEmpty(dump.AssemblyEKey))
            {
                write("Извлечение Assembly-CSharp.dll из локального кэша Data\\data...");
                reportProgress(35);
                string localDataDir = Path.Combine(gamePath, "Data", "data");
                Dictionary<string, IdxEntry> idxMap = LoadLocalIndices(localDataDir);
                decodedBytes = ReadLocalBlte(localDataDir, idxMap, dump.AssemblyEKey);
                if (decodedBytes != null)
                {
                    string md5 = ComputeMd5Hex(decodedBytes);
                    if (!string.Equals(md5, dump.ExpectedAssemblyMd5, StringComparison.OrdinalIgnoreCase))
                    {
                        write("Локальный кэш не прошёл проверку MD5, переключаемся на CDN...");
                        decodedBytes = null;
                    }
                }
            }

            // CDN path C: download BLTE chunk from Blizzard CDN mirrors.
            if (decodedBytes == null)
            {
                if (string.IsNullOrEmpty(dump.AssemblyEKey))
                {
                    return new OpResult(false, "В локальной таблице Encoding не найден EKey для Assembly-CSharp.dll.");
                }

                EnableTls12();
                reportProgress(8);

                string cdnPath;
                List<string> hosts = ResolveCdnMirrors(out cdnPath, write);
                CdnIndexLocation cdnLoc = ResolveCdnIndexLocation(gamePath, dump.CdnConfigKey, dump.AssemblyEKey, write);

                byte[] blteData = DownloadBlteFromMirrors(hosts, cdnPath, dump.AssemblyEKey, cdnLoc, write, reportProgress);
                if (blteData == null || blteData.Length == 0)
                {
                    return new OpResult(false, "Не удалось скачать Assembly-CSharp.dll с серверов Blizzard CDN.");
                }

                reportProgress(88);
                write("Распаковка BLTE (" + (blteData.Length / 1024) + " КБ)...");
                decodedBytes = DecodeBlte(blteData, 0, blteData.Length);
                if (decodedBytes == null || decodedBytes.Length == 0)
                {
                    return new OpResult(false, "Ошибка распаковки BLTE-потока с CDN.");
                }
            }

            reportProgress(94);
            string actualMd5 = ComputeMd5Hex(decodedBytes);
            if (!string.Equals(actualMd5, dump.ExpectedAssemblyMd5, StringComparison.OrdinalIgnoreCase) ||
                (dump.ExpectedAssemblySize > 0 && decodedBytes.Length != dump.ExpectedAssemblySize))
            {
                return new OpResult(false,
                    "Проверка целостности не пройдена! Ожидался MD5 " + dump.ExpectedAssemblyMd5 +
                    ", получен " + actualMd5 + ". Файлы игры не изменены.");
            }

            write("MD5 подтверждён: " + actualMd5 + " (" + decodedBytes.Length + " байт). Запись на диск...");

            string tempPath = asmPath + ".speedmod.recover.tmp";
            try
            {
                File.WriteAllBytes(tempPath, decodedBytes);
                File.Copy(tempPath, asmPath, true);
                File.Copy(tempPath, backupPath, true);
                TryDelete(runtimePath);
            }
            finally
            {
                TryDelete(tempPath);
            }

            reportProgress(100);
            write("Готово. Оригинальный Assembly-CSharp.dll и чистый бэкап восстановлены из CASC.");
            return new OpResult(true, "Оригинальный Assembly-CSharp.dll восстановлен из CASC (MD5 проверен).");
        }

        // ------------------------------------------------------------------ CASC config & local index parsing

        private static ConfigPair FindActiveConfigs(string gamePath, string configRoot)
        {
            ConfigPair pair = new ConfigPair();
            string productDb = Path.Combine(gamePath, ".product.db");
            List<string> candidateKeys = new List<string>();

            if (File.Exists(productDb))
            {
                try
                {
                    byte[] raw = File.ReadAllBytes(productDb);
                    CollectHexKeys32(raw, candidateKeys);
                }
                catch
                {
                }
            }

            string buildInfo = Path.Combine(gamePath, ".build.info");
            if (File.Exists(buildInfo))
            {
                try
                {
                    byte[] raw = File.ReadAllBytes(buildInfo);
                    CollectHexKeys32(raw, candidateKeys);
                }
                catch
                {
                }
            }

            for (int i = 0; i < candidateKeys.Count; i++)
            {
                string key = candidateKeys[i];
                string cfgPath = Path.Combine(configRoot, Path.Combine(key.Substring(0, 2), Path.Combine(key.Substring(2, 2), key)));
                if (!File.Exists(cfgPath))
                {
                    continue;
                }

                string head = ReadFirstLine(cfgPath);
                if (head.IndexOf("Build Configuration", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    string.IsNullOrEmpty(pair.BuildConfigPath))
                {
                    pair.BuildConfigKey = key;
                    pair.BuildConfigPath = cfgPath;
                }
                else if (head.IndexOf("CDN Configuration", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    string.IsNullOrEmpty(pair.CdnConfigPath))
                {
                    pair.CdnConfigKey = key;
                    pair.CdnConfigPath = cfgPath;
                }
            }

            // Fallback: pick newest config files under Data\config.
            if (string.IsNullOrEmpty(pair.BuildConfigPath) || string.IsNullOrEmpty(pair.CdnConfigPath))
            {
                try
                {
                    string[] allFiles = Directory.GetFiles(configRoot, "*", SearchOption.AllDirectories);
                    DateTime newestBuildTime = DateTime.MinValue;
                    DateTime newestCdnTime = DateTime.MinValue;

                    for (int i = 0; i < allFiles.Length; i++)
                    {
                        string path = allFiles[i];
                        string head = ReadFirstLine(path);
                        DateTime stamp = File.GetLastWriteTimeUtc(path);

                        if (string.IsNullOrEmpty(pair.BuildConfigPath) &&
                            head.IndexOf("Build Configuration", StringComparison.OrdinalIgnoreCase) >= 0 &&
                            stamp > newestBuildTime)
                        {
                            newestBuildTime = stamp;
                            pair.BuildConfigPath = path;
                            pair.BuildConfigKey = Path.GetFileName(path);
                        }
                        else if (string.IsNullOrEmpty(pair.CdnConfigPath) &&
                            head.IndexOf("CDN Configuration", StringComparison.OrdinalIgnoreCase) >= 0 &&
                            stamp > newestCdnTime)
                        {
                            newestCdnTime = stamp;
                            pair.CdnConfigPath = path;
                            pair.CdnConfigKey = Path.GetFileName(path);
                        }
                    }
                }
                catch
                {
                }
            }

            return pair;
        }

        private static void CollectHexKeys32(byte[] data, List<string> target)
        {
            int run = 0;
            for (int i = 0; i <= data.Length; i++)
            {
                bool isHex = i < data.Length && IsLowerHexOrDigit(data[i]);
                if (isHex)
                {
                    run++;
                }
                else
                {
                    if (run == 32)
                    {
                        string s = Encoding.ASCII.GetString(data, i - 32, 32).ToLowerInvariant();
                        if (!target.Contains(s))
                        {
                            target.Add(s);
                        }
                    }
                    run = 0;
                }
            }
        }

        private static bool IsLowerHexOrDigit(byte b)
        {
            return (b >= (byte)'0' && b <= (byte)'9') ||
                   (b >= (byte)'a' && b <= (byte)'f') ||
                   (b >= (byte)'A' && b <= (byte)'F');
        }

        private static string ReadFirstLine(string path)
        {
            try
            {
                using (StreamReader sr = new StreamReader(path, Encoding.UTF8))
                {
                    return sr.ReadLine() ?? string.Empty;
                }
            }
            catch
            {
                return string.Empty;
            }
        }

        private static Dictionary<string, string> ParseKeyValueConfig(string path)
        {
            Dictionary<string, string> dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string[] lines = File.ReadAllLines(path, Encoding.UTF8);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                {
                    continue;
                }

                int eq = line.IndexOf('=');
                if (eq <= 0)
                {
                    continue;
                }

                string key = line.Substring(0, eq).Trim();
                string val = line.Substring(eq + 1).Trim();
                dict[key] = val;
            }
            return dict;
        }

        private static string GetSecondTokenOrFirst(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return null;
            }
            string[] parts = value.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2)
            {
                return parts[1];
            }
            return parts.Length == 1 ? parts[0] : null;
        }

        private static Dictionary<string, IdxEntry> LoadLocalIndices(string dataDir)
        {
            Dictionary<int, KeyValuePair<uint, string>> latestByBucket = new Dictionary<int, KeyValuePair<uint, string>>();
            string[] files = Directory.GetFiles(dataDir, "*.idx");
            for (int i = 0; i < files.Length; i++)
            {
                string name = Path.GetFileName(files[i]).ToLowerInvariant();
                if (name.Length != 14 || !name.EndsWith(".idx", StringComparison.Ordinal))
                {
                    continue;
                }

                int bucket;
                uint ver;
                if (!int.TryParse(name.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out bucket) ||
                    !uint.TryParse(name.Substring(2, 8), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ver))
                {
                    continue;
                }

                KeyValuePair<uint, string> existing;
                if (!latestByBucket.TryGetValue(bucket, out existing) || ver > existing.Key)
                {
                    latestByBucket[bucket] = new KeyValuePair<uint, string>(ver, files[i]);
                }
            }

            Dictionary<string, IdxEntry> map = new Dictionary<string, IdxEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<int, KeyValuePair<uint, string>> kv in latestByBucket)
            {
                byte[] buf = File.ReadAllBytes(kv.Value.Value);
                if (buf.Length < 32)
                {
                    continue;
                }

                uint hdrLen = ReadUInt32LE(buf, 0);
                int sizeLen = buf[12];
                int offLen = buf[13];
                int keyLen = buf[14];
                int offBits = buf[15];

                int pos = (int)((8 + hdrLen + 15) & ~15);
                if (pos + 8 > buf.Length)
                {
                    continue;
                }

                uint entSize = ReadUInt32LE(buf, pos);
                pos += 8;

                int recLen = keyLen + offLen + sizeLen;
                if (recLen <= 0 || keyLen <= 0)
                {
                    continue;
                }

                int count = (int)(entSize / (uint)recLen);
                ulong offMask = (1UL << offBits) - 1UL;

                for (int i = 0; i < count && pos + recLen <= buf.Length; i++)
                {
                    string keyHex = BytesToHex(buf, pos, keyLen);
                    ulong offVal = ReadUIntBE(buf, pos + keyLen, offLen);
                    uint sz = (uint)ReadUIntLE(buf, pos + keyLen + offLen, sizeLen);
                    pos += recLen;

                    IdxEntry entry = new IdxEntry();
                    entry.ArchiveIndex = (int)(offVal >> offBits);
                    entry.Offset = (long)(offVal & offMask);
                    entry.Size = (int)sz;
                    map[keyHex] = entry;
                }
            }

            return map;
        }

        private static byte[] ReadLocalBlte(string dataDir, Dictionary<string, IdxEntry> idxMap, string ekeyHex)
        {
            if (string.IsNullOrEmpty(ekeyHex) || ekeyHex.Length < 18)
            {
                return null;
            }

            IdxEntry entry;
            if (!idxMap.TryGetValue(ekeyHex.Substring(0, 18), out entry))
            {
                return null;
            }

            string dataFile = Path.Combine(dataDir, string.Format(CultureInfo.InvariantCulture, "data.{0:D3}", entry.ArchiveIndex));
            if (!File.Exists(dataFile) || entry.Size <= 38)
            {
                return null;
            }

            byte[] blob = new byte[entry.Size];
            using (FileStream fs = new FileStream(dataFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                fs.Seek(entry.Offset, SeekOrigin.Begin);
                int readTotal = 0;
                while (readTotal < entry.Size)
                {
                    int n = fs.Read(blob, readTotal, entry.Size - readTotal);
                    if (n <= 0)
                    {
                        break;
                    }
                    readTotal += n;
                }
                if (readTotal != entry.Size)
                {
                    return null;
                }
            }

            // Local CASC data entries have a 30-byte entry header before the BLTE stream.
            if (blob.Length < 38 || blob[30] != (byte)'B' || blob[31] != (byte)'L' || blob[32] != (byte)'T' || blob[33] != (byte)'E')
            {
                return null;
            }

            return DecodeBlte(blob, 30, blob.Length - 30);
        }

        public static byte[] DecodeBlte(byte[] data, int offset, int length)
        {
            if (data == null || length < 8 || offset + length > data.Length)
            {
                return null;
            }

            if (data[offset] != (byte)'B' || data[offset + 1] != (byte)'L' ||
                data[offset + 2] != (byte)'T' || data[offset + 3] != (byte)'E')
            {
                return null;
            }

            uint hdrSize = ReadUInt32BE(data, offset + 4);
            using (MemoryStream output = new MemoryStream())
            {
                if (hdrSize == 0)
                {
                    AppendBlteChunk(data, offset + 8, length - 8, output);
                }
                else
                {
                    if (offset + hdrSize > data.Length || hdrSize < 12)
                    {
                        return null;
                    }

                    int numChunks = (data[offset + 9] << 16) | (data[offset + 10] << 8) | data[offset + 11];
                    int cpos = offset + (int)hdrSize;
                    for (int i = 0; i < numChunks; i++)
                    {
                        int infoOff = offset + 12 + i * 24;
                        if (infoOff + 24 > offset + hdrSize)
                        {
                            break;
                        }

                        int compSize = (int)ReadUInt32BE(data, infoOff);
                        if (compSize <= 0 || cpos + compSize > offset + length)
                        {
                            return null;
                        }

                        AppendBlteChunk(data, cpos, compSize, output);
                        cpos += compSize;
                    }
                }

                return output.ToArray();
            }
        }

        private static void AppendBlteChunk(byte[] data, int chunkOffset, int chunkLen, MemoryStream output)
        {
            if (chunkLen <= 1)
            {
                return;
            }

            byte mode = data[chunkOffset];
            if (mode == (byte)'N')
            {
                output.Write(data, chunkOffset + 1, chunkLen - 1);
                return;
            }

            if (mode == (byte)'Z')
            {
                if (chunkLen <= 3)
                {
                    return;
                }

                // Skip 2-byte RFC 1950 zlib header (plus 4-byte FDICT if bit 5 of FLG is set).
                int headerBytes = 2;
                byte flg = data[chunkOffset + 2];
                if ((flg & 0x20) != 0)
                {
                    headerBytes += 4;
                }

                int deflateOffset = chunkOffset + 1 + headerBytes;
                int deflateLen = chunkLen - 1 - headerBytes;
                if (deflateLen <= 0)
                {
                    return;
                }

                using (MemoryStream ms = new MemoryStream(data, deflateOffset, deflateLen))
                using (DeflateStream ds = new DeflateStream(ms, CompressionMode.Decompress))
                {
                    ds.CopyTo(output);
                }
                return;
            }

            if (mode == (byte)'F')
            {
                byte[] nested = DecodeBlte(data, chunkOffset + 1, chunkLen - 1);
                if (nested != null && nested.Length > 0)
                {
                    output.Write(nested, 0, nested.Length);
                }
                return;
            }

            throw new InvalidDataException("Неподдерживаемый тип BLTE-чанка: '" + (char)mode + "'.");
        }

        private static bool ParseInstallManifest(byte[] raw, out byte[] asmCKey, out long asmSize, out byte[] t5CKey)
        {
            asmCKey = null;
            asmSize = 0;
            t5CKey = null;

            if (raw == null || raw.Length < 10 || raw[0] != (byte)'I' || raw[1] != (byte)'N')
            {
                return false;
            }

            int hashSize = raw[3];
            int numTags = (raw[4] << 8) | raw[5];
            uint numEntries = ReadUInt32BE(raw, 6);
            int pos = 10;
            int maskLen = (int)((numEntries + 7) / 8);

            for (int t = 0; t < numTags; t++)
            {
                int zero = Array.IndexOf<byte>(raw, 0, pos);
                if (zero < 0)
                {
                    return false;
                }
                pos = zero + 1 + 2 + maskLen;
                if (pos > raw.Length)
                {
                    return false;
                }
            }

            for (uint e = 0; e < numEntries && pos < raw.Length; e++)
            {
                int zero = Array.IndexOf<byte>(raw, 0, pos);
                if (zero < 0)
                {
                    break;
                }

                string path = Encoding.UTF8.GetString(raw, pos, zero - pos).Replace('\\', '/');
                pos = zero + 1;
                if (pos + hashSize + 4 > raw.Length)
                {
                    break;
                }

                if (string.Equals(path, TargetAssemblyRelPath, StringComparison.OrdinalIgnoreCase))
                {
                    asmCKey = new byte[hashSize];
                    Buffer.BlockCopy(raw, pos, asmCKey, 0, hashSize);
                    asmSize = ReadUInt32BE(raw, pos + hashSize);
                }
                else if (string.Equals(path, TargetT5CoreRelPath, StringComparison.OrdinalIgnoreCase))
                {
                    t5CKey = new byte[hashSize];
                    Buffer.BlockCopy(raw, pos, t5CKey, 0, hashSize);
                }

                pos += hashSize + 4;
                if (asmCKey != null && t5CKey != null)
                {
                    break;
                }
            }

            return asmCKey != null;
        }

        private static byte[] LookupEncodingEKey(byte[] enc, byte[] targetCKey)
        {
            if (enc == null || enc.Length < 22 || enc[0] != (byte)'E' || enc[1] != (byte)'N' || targetCKey == null)
            {
                return null;
            }

            int ckeySz = enc[3];
            int ekeySz = enc[4];
            int cpageKb = (enc[5] << 8) | enc[6];
            uint cpageCnt = ReadUInt32BE(enc, 9);
            uint especSz = ReadUInt32BE(enc, 18);

            if (targetCKey.Length != ckeySz || cpageKb <= 0 || cpageCnt == 0)
            {
                return null;
            }

            int idxStart = 22 + (int)especSz;
            int idxStride = ckeySz + 16;
            int pagesStart = idxStart + (int)cpageCnt * idxStride;
            if (pagesStart > enc.Length)
            {
                return null;
            }

            // Binary search for the last page whose firstKey <= targetCKey.
            int lo = 0;
            int hi = (int)cpageCnt - 1;
            int targetPage = -1;
            while (lo <= hi)
            {
                int mid = lo + ((hi - lo) / 2);
                int cmp = CompareBytes(enc, idxStart + mid * idxStride, targetCKey, 0, ckeySz);
                if (cmp <= 0)
                {
                    targetPage = mid;
                    lo = mid + 1;
                }
                else
                {
                    hi = mid - 1;
                }
            }

            if (targetPage < 0)
            {
                return null;
            }

            int pageSize = cpageKb * 1024;
            int pos = pagesStart + targetPage * pageSize;
            int pend = Math.Min(enc.Length, pos + pageSize);

            while (pos + 6 + ckeySz <= pend)
            {
                int kc = enc[pos];
                if (kc == 0)
                {
                    break;
                }

                int ckOff = pos + 6;
                int ekOff = ckOff + ckeySz;
                int nextPos = ekOff + kc * ekeySz;
                if (nextPos > pend)
                {
                    break;
                }

                if (CompareBytes(enc, ckOff, targetCKey, 0, ckeySz) == 0)
                {
                    byte[] ekey = new byte[ekeySz];
                    Buffer.BlockCopy(enc, ekOff, ekey, 0, ekeySz);
                    return ekey;
                }

                pos = nextPos;
            }

            return null;
        }

        // ------------------------------------------------------------------ CDN index & download

        private static List<string> ResolveCdnMirrors(out string cdnPath, Action<string> log)
        {
            cdnPath = "tpr/hs";
            List<string> rawHosts = new List<string>();

            string[] cdnsUrls = new string[]
            {
                "http://eu.patch.battle.net:1119/hsb/cdns",
                "http://us.patch.battle.net:1119/hsb/cdns"
            };

            string body = null;
            for (int i = 0; i < cdnsUrls.Length; i++)
            {
                try
                {
                    body = HttpGetString(cdnsUrls[i], 4500);
                    if (!string.IsNullOrEmpty(body))
                    {
                        break;
                    }
                }
                catch
                {
                }
            }

            if (!string.IsNullOrEmpty(body))
            {
                string[] lines = body.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal) || line.IndexOf("!STRING", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        continue;
                    }

                    string[] cols = line.Split('|');
                    if (cols.Length < 3)
                    {
                        continue;
                    }

                    string region = cols[0].Trim().ToLowerInvariant();
                    if (region == "eu" || region == "us")
                    {
                        if (!string.IsNullOrEmpty(cols[1].Trim()))
                        {
                            cdnPath = cols[1].Trim().Trim('/');
                        }

                        string[] hosts = cols[2].Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                        for (int h = 0; h < hosts.Length; h++)
                        {
                            AddUniqueHost(rawHosts, hosts[h]);
                        }
                    }
                }
            }

            // Prefer reliable mirrors first (eu.cdn.blizzard.com occasionally returns 503 for loose files).
            List<string> ordered = new List<string>();
            string[] preferred = new string[] { "level3.blizzard.com", "us.cdn.blizzard.com" };
            for (int i = 0; i < preferred.Length; i++)
            {
                AddUniqueHost(ordered, preferred[i]);
            }
            for (int i = 0; i < rawHosts.Count; i++)
            {
                if (!string.Equals(rawHosts[i], "eu.cdn.blizzard.com", StringComparison.OrdinalIgnoreCase))
                {
                    AddUniqueHost(ordered, rawHosts[i]);
                }
            }
            AddUniqueHost(ordered, "eu.cdn.blizzard.com");

            log("CDN путь: /" + cdnPath + ", зеркал: " + ordered.Count);
            return ordered;
        }

        private static void AddUniqueHost(List<string> list, string host)
        {
            if (string.IsNullOrEmpty(host))
            {
                return;
            }
            string clean = host.Trim();
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], clean, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }
            list.Add(clean);
        }

        private static CdnIndexLocation ResolveCdnIndexLocation(string gamePath, string cdnConfigKey, string ekeyHex, Action<string> log)
        {
            CdnIndexLocation loc = new CdnIndexLocation();
            try
            {
                if (string.IsNullOrEmpty(cdnConfigKey))
                {
                    return loc;
                }

                string configRoot = Path.Combine(gamePath, "Data", "config");
                string cdnCfgPath = Path.Combine(configRoot, Path.Combine(cdnConfigKey.Substring(0, 2), Path.Combine(cdnConfigKey.Substring(2, 2), cdnConfigKey)));
                if (!File.Exists(cdnCfgPath))
                {
                    return loc;
                }

                Dictionary<string, string> props = ParseKeyValueConfig(cdnCfgPath);
                byte[] ekeyBytes = HexToBytes(ekeyHex);
                string indicesDir = Path.Combine(gamePath, "Data", "indices");

                string fileIndex;
                if (props.TryGetValue("file-index", out fileIndex) && !string.IsNullOrEmpty(fileIndex))
                {
                    string idxPath = Path.Combine(indicesDir, fileIndex.Trim() + ".index");
                    long offset;
                    int size;
                    if (File.Exists(idxPath) && FindInCdnIndex(idxPath, ekeyBytes, out size, out offset))
                    {
                        loc.Found = true;
                        loc.ArchiveName = null;
                        loc.Size = size;
                        loc.Offset = offset;
                        log("Файл найден в CDN file-index (размер BLTE: " + (size / 1024) + " КБ).");
                        return loc;
                    }
                }

                string archivesLine;
                if (props.TryGetValue("archives", out archivesLine) && !string.IsNullOrEmpty(archivesLine))
                {
                    string[] archives = archivesLine.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    for (int i = 0; i < archives.Length; i++)
                    {
                        string arch = archives[i].Trim();
                        string idxPath = Path.Combine(indicesDir, arch + ".index");
                        long offset;
                        int size;
                        if (File.Exists(idxPath) && FindInCdnIndex(idxPath, ekeyBytes, out size, out offset))
                        {
                            loc.Found = true;
                            loc.ArchiveName = arch;
                            loc.Size = size;
                            loc.Offset = offset;
                            log("Файл найден в CDN архиве " + arch.Substring(0, 8) + "... (смещение " + offset + ", " + (size / 1024) + " КБ).");
                            return loc;
                        }
                    }
                }
            }
            catch
            {
            }

            return loc;
        }

        private static bool FindInCdnIndex(string indexPath, byte[] targetKey, out int size, out long offset)
        {
            size = 0;
            offset = 0;

            byte[] buf = File.ReadAllBytes(indexPath);
            if (buf.Length < 28)
            {
                return false;
            }

            int footerPos = buf.Length - 20;
            int ver = buf[footerPos];
            int pageKb = buf[footerPos + 3];
            int offBytes = buf[footerPos + 4];
            int szBytes = buf[footerPos + 5];
            int keyBytes = buf[footerPos + 6];
            int fhBytes = buf[footerPos + 7];
            uint numElements = ReadUInt32LE(buf, footerPos + 8);

            if (ver != 1 || pageKb <= 0 || targetKey.Length != keyBytes || numElements == 0)
            {
                return false;
            }

            int pageSize = pageKb * 1024;
            int recSize = keyBytes + szBytes + offBytes;
            int recsPerPage = pageSize / recSize;
            if (recsPerPage <= 0)
            {
                return false;
            }

            int numPages = (int)((numElements + (uint)recsPerPage - 1) / (uint)recsPerPage);
            int tocOffset = numPages * pageSize;
            if (tocOffset + numPages * (keyBytes + fhBytes) + 28 > buf.Length)
            {
                return false;
            }

            // Binary search TOC last-key entries to pick candidate page.
            int lo = 0;
            int hi = numPages - 1;
            int pageIdx = -1;
            while (lo <= hi)
            {
                int mid = lo + ((hi - lo) / 2);
                int cmp = CompareBytes(buf, tocOffset + mid * keyBytes, targetKey, 0, keyBytes);
                if (cmp >= 0)
                {
                    pageIdx = mid;
                    hi = mid - 1;
                }
                else
                {
                    lo = mid + 1;
                }
            }

            if (pageIdx < 0)
            {
                return false;
            }

            int pageStart = pageIdx * pageSize;
            int recordsInPage = recsPerPage;
            if (pageIdx == numPages - 1)
            {
                int rem = (int)(numElements % (uint)recsPerPage);
                if (rem > 0)
                {
                    recordsInPage = rem;
                }
            }

            int rLo = 0;
            int rHi = recordsInPage - 1;
            while (rLo <= rHi)
            {
                int mid = rLo + ((rHi - rLo) / 2);
                int recOff = pageStart + mid * recSize;
                int cmp = CompareBytes(buf, recOff, targetKey, 0, keyBytes);
                if (cmp == 0)
                {
                    size = (int)ReadUIntBE(buf, recOff + keyBytes, szBytes);
                    offset = offBytes > 0 ? (long)ReadUIntBE(buf, recOff + keyBytes + szBytes, offBytes) : 0;
                    return true;
                }
                if (cmp < 0)
                {
                    rLo = mid + 1;
                }
                else
                {
                    rHi = mid - 1;
                }
            }

            return false;
        }

        private static byte[] DownloadBlteFromMirrors(
            List<string> hosts,
            string cdnPath,
            string ekeyHex,
            CdnIndexLocation loc,
            Action<string> log,
            Action<int> progress)
        {
            bool useArchive = loc.Found && !string.IsNullOrEmpty(loc.ArchiveName) && loc.Size > 0;
            string relPath = useArchive
                ? (cdnPath + "/data/" + loc.ArchiveName.Substring(0, 2) + "/" + loc.ArchiveName.Substring(2, 2) + "/" + loc.ArchiveName)
                : (cdnPath + "/data/" + ekeyHex.Substring(0, 2) + "/" + ekeyHex.Substring(2, 2) + "/" + ekeyHex);

            for (int i = 0; i < hosts.Count; i++)
            {
                string host = hosts[i];
                string url = "http://" + host + "/" + relPath;
                try
                {
                    log("Скачивание с " + host + "...");
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                    req.Method = "GET";
                    req.Timeout = 15000;
                    req.ReadWriteTimeout = 30000;
                    req.UserAgent = "SpeedModLauncher/" + InstallerCore.AppVersion;

                    if (useArchive)
                    {
                        req.AddRange(loc.Offset, loc.Offset + loc.Size - 1);
                    }

                    using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                    {
                        if (useArchive && resp.StatusCode != HttpStatusCode.PartialContent &&
                            resp.ContentLength != loc.Size)
                        {
                            throw new WebException("CDN не вернул запрошенный диапазон (HTTP " + (int)resp.StatusCode + ").");
                        }

                        long total = resp.ContentLength;
                        if (total <= 0 && loc.Size > 0)
                        {
                            total = loc.Size;
                        }

                        using (Stream stream = resp.GetResponseStream())
                        using (MemoryStream ms = new MemoryStream())
                        {
                            byte[] buffer = new byte[65536];
                            long received = 0;
                            int lastPct = 10;
                            int read;
                            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                            {
                                ms.Write(buffer, 0, read);
                                received += read;
                                if (total > 0)
                                {
                                    int pct = 10 + (int)((received * 75L) / total);
                                    if (pct > lastPct && pct <= 85)
                                    {
                                        lastPct = pct;
                                        progress(pct);
                                    }
                                }
                            }
                            return ms.ToArray();
                        }
                    }
                }
                catch (Exception ex)
                {
                    log("Зеркало " + host + " не ответило: " + ex.Message);
                }
            }

            return null;
        }

        // ------------------------------------------------------------------ HTTP & Binary helpers

        private static void EnableTls12()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
            }
            catch
            {
            }
        }

        private static string HttpGetString(string url, int timeoutMs)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            req.UserAgent = "SpeedModLauncher/" + InstallerCore.AppVersion;
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;

            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (Stream stream = resp.GetResponseStream())
            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
            {
                return reader.ReadToEnd();
            }
        }

        public static string ComputeFileMd5(string path)
        {
            using (MD5 md5 = MD5.Create())
            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                byte[] hash = md5.ComputeHash(stream);
                return BytesToHex(hash, 0, hash.Length);
            }
        }

        private static string ComputeMd5Hex(byte[] data)
        {
            using (MD5 md5 = MD5.Create())
            {
                byte[] hash = md5.ComputeHash(data);
                return BytesToHex(hash, 0, hash.Length);
            }
        }

        private static uint ReadUInt32LE(byte[] buf, int offset)
        {
            return (uint)(buf[offset] | (buf[offset + 1] << 8) | (buf[offset + 2] << 16) | (buf[offset + 3] << 24));
        }

        private static uint ReadUInt32BE(byte[] buf, int offset)
        {
            return (uint)((buf[offset] << 24) | (buf[offset + 1] << 16) | (buf[offset + 2] << 8) | buf[offset + 3]);
        }

        private static ulong ReadUIntBE(byte[] buf, int offset, int count)
        {
            ulong val = 0;
            for (int i = 0; i < count; i++)
            {
                val = (val << 8) | buf[offset + i];
            }
            return val;
        }

        private static ulong ReadUIntLE(byte[] buf, int offset, int count)
        {
            ulong val = 0;
            for (int i = count - 1; i >= 0; i--)
            {
                val = (val << 8) | buf[offset + i];
            }
            return val;
        }

        private static int CompareBytes(byte[] a, int aOff, byte[] b, int bOff, int len)
        {
            for (int i = 0; i < len; i++)
            {
                byte x = a[aOff + i];
                byte y = b[bOff + i];
                if (x != y)
                {
                    return x < y ? -1 : 1;
                }
            }
            return 0;
        }

        private static string BytesToHex(byte[] bytes, int offset, int count)
        {
            char[] c = new char[count * 2];
            const string hex = "0123456789abcdef";
            for (int i = 0; i < count; i++)
            {
                byte b = bytes[offset + i];
                c[i * 2] = hex[b >> 4];
                c[i * 2 + 1] = hex[b & 0x0F];
            }
            return new string(c);
        }

        private static byte[] HexToBytes(string hex)
        {
            byte[] res = new byte[hex.Length / 2];
            for (int i = 0; i < res.Length; i++)
            {
                res[i] = byte.Parse(hex.Substring(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            }
            return res;
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
            }
        }
    }
}
