using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Text;

namespace SpeedModCore
{
    public sealed class UpdateCheckResult
    {
        public bool Success;
        public bool UpdateAvailable;
        public string CurrentVersion;
        public string LatestVersion;
        public string TagName;
        public string ReleaseUrl;
        public string DownloadUrl;
        public string AssetName;
        public long AssetSize;
        public string AssetDigest;
        public string ReleaseNotes;
        public string ErrorMessage;
    }

    /// <summary>
    /// Checks GitHub Releases (NiceClown/HearthstoneSpeedMod) and performs safe self-update
    /// of SpeedModLauncher.exe without external libraries. C# 5 compatible.
    /// </summary>
    public static class GitHubUpdater
    {
        public const string RepoOwner = "NiceClown";
        public const string RepoName = "HearthstoneSpeedMod";
        public const string RepoHtmlUrl = "https://github.com/NiceClown/HearthstoneSpeedMod";
        public const string ReleasesHtmlUrl = "https://github.com/NiceClown/HearthstoneSpeedMod/releases";
        public const string LatestReleaseApiUrl = "https://api.github.com/repos/NiceClown/HearthstoneSpeedMod/releases/latest";

        public static UpdateCheckResult CheckLatestRelease()
        {
            UpdateCheckResult res = new UpdateCheckResult();
            res.CurrentVersion = InstallerCore.AppVersion;

            try
            {
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
            }
            catch
            {
            }

            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(LatestReleaseApiUrl + "?check=" + DateTime.UtcNow.Ticks);
                req.AllowAutoRedirect = false;
                req.Method = "GET";
                req.Timeout = 8000;
                req.ReadWriteTimeout = 8000;
                req.UserAgent = RepoName + "/" + InstallerCore.AppVersion;
                req.Accept = "application/vnd.github+json";

                string json;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    if ((int)resp.StatusCode != 200)
                    {
                        res.ErrorMessage = "HTTP " + (int)resp.StatusCode;
                        return res;
                    }
                    using (Stream stream = resp.GetResponseStream())
                    using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                    {
                        json = reader.ReadToEnd();
                    }
                }

                Dictionary<string, object> root = MiniJson.Parse(json) as Dictionary<string, object>;
                if (root == null)
                {
                    res.ErrorMessage = Loc.T("Пустой ответ GitHub API.", "Empty GitHub API response.");
                    return res;
                }

                res.TagName = MiniJson.GetStr(root, "tag_name");
                if (MiniJson.GetBool(root, "draft") || MiniJson.GetBool(root, "prerelease") ||
                    !Regex.IsMatch(res.TagName ?? "", @"\A[vV]?[0-9]{1,9}(\.[0-9]{1,9}){2,3}\z"))
                {
                    res.ErrorMessage = Loc.T("Ожидается стабильный релиз GitHub.", "Expected a stable GitHub release.");
                    return res;
                }
                res.LatestVersion = NormalizeVersionTag(res.TagName);
                res.ReleaseUrl = MiniJson.GetStr(root, "html_url");
                if (string.IsNullOrEmpty(res.ReleaseUrl))
                {
                    res.ReleaseUrl = ReleasesHtmlUrl;
                }
                res.ReleaseNotes = (MiniJson.GetStr(root, "body") ?? string.Empty).Trim();

                List<object> assets = MiniJson.GetList(root, "assets");
                if (assets != null)
                {
                    for (int i = 0; i < assets.Count; i++)
                    {
                        Dictionary<string, object> a = assets[i] as Dictionary<string, object>;
                        if (a == null) continue;
                        string name = MiniJson.GetStr(a, "name");
                        string url = MiniJson.GetStr(a, "browser_download_url");
                        if (string.Equals(name, "SpeedModLauncher.exe", StringComparison.OrdinalIgnoreCase) &&
                            url == RepoHtmlUrl + "/releases/download/" + res.TagName + "/SpeedModLauncher.exe")
                        {
                            res.AssetName = name;
                            res.DownloadUrl = url;
                            res.AssetSize = MiniJson.GetInt(a, "size", 0);
                            res.AssetDigest = MiniJson.GetStr(a, "digest");
                            break;
                        }
                    }
                }

                res.Success = true;
                res.UpdateAvailable = CompareVersions(res.LatestVersion, res.CurrentVersion) > 0;
                return res;
            }
            catch (WebException wex)
            {
                if (wex.Response != null) wex.Response.Close();
                res.ErrorMessage = wex.Message;
                return res;
            }
            catch (Exception ex)
            {
                res.ErrorMessage = ex.Message;
                return res;
            }
        }

        public static OpResult DownloadAndStartSelfUpdate(UpdateCheckResult info, string currentExePath, Action<int> progress)
        {
            if (info == null || string.IsNullOrEmpty(info.DownloadUrl))
            {
                return new OpResult(false, Loc.T(
                    "В релизе нет файла SpeedModLauncher.exe.",
                    "Release does not contain SpeedModLauncher.exe."));
            }

            if (string.IsNullOrEmpty(currentExePath) || !File.Exists(currentExePath))
            {
                return new OpResult(false, Loc.T(
                    "Не найден путь текущего исполняемого файла.",
                    "Current executable path not found."));
            }

            if (info.DownloadUrl != RepoHtmlUrl + "/releases/download/" + info.TagName + "/SpeedModLauncher.exe" ||
                !info.Success || !info.UpdateAvailable || CompareVersions(info.LatestVersion, InstallerCore.AppVersion) <= 0 ||
                info.AssetSize < 200000 || info.AssetSize > 67108864 ||
                !Regex.IsMatch(info.AssetDigest ?? "", @"\Asha256:[0-9a-fA-F]{64}\z"))
                return new OpResult(false, Loc.T("Не удалось проверить данные релиза.", "Cannot verify release metadata."));

            string prefix = currentExePath + "." + Guid.NewGuid().ToString("N");
            string staged = prefix + ".new";
            string helper = prefix + ".swap.exe";
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(info.DownloadUrl);
                req.Timeout = req.ReadWriteTimeout = 20000;
                req.UserAgent = RepoName + "/" + InstallerCore.AppVersion;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream input = resp.GetResponseStream())
                using (FileStream output = new FileStream(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    if (resp.ResponseUri.Scheme != Uri.UriSchemeHttps || resp.StatusCode != HttpStatusCode.OK)
                        throw new InvalidDataException("Invalid download response.");
                    byte[] buf = new byte[32768];
                    int n;
                    while ((n = input.Read(buf, 0, buf.Length)) > 0)
                    {
                        if (output.Length + n > info.AssetSize) throw new InvalidDataException("Invalid file size.");
                        output.Write(buf, 0, n);
                        if (progress != null) progress((int)(output.Length * 100 / info.AssetSize));
                    }
                    if (output.Length != info.AssetSize) throw new InvalidDataException("Incomplete download.");
                }
                VerifyDownload(staged, info.AssetDigest);
                // Read metadata without loading or executing the downloaded assembly.
                using (Mono.Cecil.AssemblyDefinition asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(staged))
                {
                    var core = asm.MainModule.GetType("SpeedModCore.InstallerCore");
                    bool matches = false;
                    if (core != null && asm.EntryPoint != null && asm.Name.Name == "SpeedModLauncher")
                        foreach (var field in core.Fields)
                            if (field.Name == "AppVersion" && field.Constant as string == info.LatestVersion) matches = true;
                    if (!matches) throw new InvalidDataException("Launcher version does not match GitHub tag.");
                }

                // Use our own executable as a short-lived helper, including on Unicode paths.
                File.Copy(currentExePath, helper);
                StartProcess(helper, "--apply-update " + Process.GetCurrentProcess().Id + " " + info.AssetDigest);
                return new OpResult(true, Loc.T("Обновление проверено. Перезапуск…", "Update verified. Restarting…"));
            }
            catch (Exception ex)
            {
                TryRemove(staged);
                TryRemove(helper);
                return new OpResult(false, ex.Message);
            }
        }

        private static void VerifyDownload(string path, string expected)
        {
            using (SHA256 hash = SHA256.Create())
            using (Stream input = File.OpenRead(path))
            {
                string digest = "sha256:" + BitConverter.ToString(hash.ComputeHash(input)).Replace("-", "");
                if (!string.Equals(digest, expected, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("SHA-256 mismatch.");
            }
        }

        private static void StartProcess(string path, string args)
        {
            ProcessStartInfo psi = new ProcessStartInfo(path, args);
            psi.UseShellExecute = false;
            psi.WorkingDirectory = Path.GetDirectoryName(path);
            using (Process process = Process.Start(psi))
                if (process == null) throw new IOException("Cannot start launcher.");
        }

        private static void TryRemove(string path)
        {
            try { File.Delete(path); } catch { }
        }

        public static void ApplyUpdate(string self, string[] args)
        {
            Match m = Regex.Match(self, @"\A(.+\.exe)\.([a-f0-9]{32})\.swap\.exe\z", RegexOptions.IgnoreCase);
            int pid;
            if (!m.Success || args.Length != 3 || !int.TryParse(args[1], out pid) || pid <= 0)
                throw new InvalidOperationException("Invalid update helper.");
            string target = m.Groups[1].Value;
            string id = m.Groups[2].Value;
            string staged = target + "." + id + ".new";
            string backup = target + "." + id + ".bak";
            try
            {
                Process parent = null;
                try { parent = Process.GetProcessById(pid); } catch (ArgumentException) { }
                using (parent)
                    if (parent != null && !parent.WaitForExit(30000))
                        throw new TimeoutException("Launcher is still running.");

                // Do not overwrite another update that finished first.
                using (SHA256 hash = SHA256.Create())
                using (Stream input = File.OpenRead(self))
                    VerifyDownload(target, "sha256:" + BitConverter.ToString(hash.ComputeHash(input)).Replace("-", ""));
                VerifyDownload(staged, args[2]);
                File.Replace(staged, target, backup);
                try { StartProcess(target, "--updated " + id); }
                catch
                {
                    File.Replace(backup, target, null);
                    throw;
                }
                TryRemove(backup);
            }
            finally { TryRemove(staged); }
        }

        public static void CleanupHelper(string current, string id)
        {
            if (!Regex.IsMatch(id, @"\A[a-f0-9]{32}\z")) return;
            string helper = current + "." + id + ".swap.exe";
            ThreadPool.QueueUserWorkItem(delegate
            {
                for (int i = 0; i < 30 && File.Exists(helper); i++)
                {
                    Thread.Sleep(200);
                    TryRemove(helper);
                }
            });
        }

        public static string NormalizeVersionTag(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return string.Empty;
            string s = tag.Trim();
            while (s.Length > 0 && (s[0] == 'v' || s[0] == 'V'))
            {
                s = s.Substring(1);
            }
            int dash = s.IndexOf('-');
            if (dash > 0) s = s.Substring(0, dash);
            return s.Trim();
        }

        public static int CompareVersions(string a, string b)
        {
            int[] pa = ParseVersionParts(NormalizeVersionTag(a));
            int[] pb = ParseVersionParts(NormalizeVersionTag(b));
            for (int i = 0; i < 4; i++)
            {
                if (pa[i] != pb[i])
                {
                    return pa[i] > pb[i] ? 1 : -1;
                }
            }
            return 0;
        }

        private static int[] ParseVersionParts(string v)
        {
            int[] parts = new int[4];
            if (string.IsNullOrEmpty(v)) return parts;
            string[] split = v.Split('.');
            for (int i = 0; i < split.Length && i < 4; i++)
            {
                int val;
                if (int.TryParse(split[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out val))
                {
                    parts[i] = val;
                }
            }
            return parts;
        }
    }
}
