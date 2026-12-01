using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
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
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls;
            }
            catch
            {
            }

            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(LatestReleaseApiUrl);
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
                            !string.IsNullOrEmpty(url))
                        {
                            res.AssetName = name;
                            res.DownloadUrl = url;
                            res.AssetSize = MiniJson.GetInt(a, "size", 0);
                            break;
                        }
                    }
                }

                if (string.IsNullOrEmpty(res.LatestVersion))
                {
                    res.ErrorMessage = Loc.T("Тег релиза не найден.", "Release tag not found.");
                    return res;
                }

                res.Success = true;
                res.UpdateAvailable = CompareVersions(res.LatestVersion, res.CurrentVersion) > 0;
                return res;
            }
            catch (WebException wex)
            {
                HttpWebResponse errResp = wex.Response as HttpWebResponse;
                if (errResp != null && errResp.StatusCode == HttpStatusCode.NotFound)
                {
                    res.Success = true;
                    res.LatestVersion = res.CurrentVersion;
                    res.TagName = "v" + res.CurrentVersion;
                    res.ReleaseUrl = ReleasesHtmlUrl;
                    res.UpdateAvailable = false;
                    return res;
                }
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

            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls;
            }
            catch
            {
            }

            string newPath = currentExePath + ".new";
            try
            {
                if (File.Exists(newPath))
                {
                    File.Delete(newPath);
                }

                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(info.DownloadUrl);
                req.Method = "GET";
                req.Timeout = 20000;
                req.ReadWriteTimeout = 20000;
                req.AllowAutoRedirect = true;
                req.UserAgent = RepoName + "/" + InstallerCore.AppVersion;

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream input = resp.GetResponseStream())
                using (FileStream output = new FileStream(newPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    long total = resp.ContentLength > 0 ? resp.ContentLength : info.AssetSize;
                    byte[] buf = new byte[32768];
                    long readTotal = 0;
                    int n;
                    while ((n = input.Read(buf, 0, buf.Length)) > 0)
                    {
                        output.Write(buf, 0, n);
                        readTotal += n;
                        if (progress != null && total > 0)
                        {
                            int pct = (int)Math.Min(100, Math.Max(1, (readTotal * 100L) / total));
                            progress(pct);
                        }
                    }
                }

                FileInfo fi = new FileInfo(newPath);
                if (!fi.Exists || fi.Length < 200000)
                {
                    try { if (fi.Exists) File.Delete(newPath); } catch { }
                    return new OpResult(false, Loc.T(
                        "Скачанный файл повреждён или слишком мал.",
                        "Downloaded update file is corrupted or too small."));
                }

                byte[] header = new byte[2];
                using (FileStream fs = new FileStream(newPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (fs.Read(header, 0, 2) < 2 || header[0] != 0x4D || header[1] != 0x5A)
                    {
                        try { File.Delete(newPath); } catch { }
                        return new OpResult(false, Loc.T(
                            "Скачанный файл не является корректным PE/EXE.",
                            "Downloaded file is not a valid Windows executable."));
                    }
                }

                int pid = Process.GetCurrentProcess().Id;
                string cmdPath = Path.Combine(Path.GetTempPath(), "speedmod_selfupdate_" + pid + ".cmd");
                string batch =
                    "@echo off\r\n" +
                    "setlocal\r\n" +
                    "for /L %%i in (1,1,40) do (\r\n" +
                    "  tasklist /FI \"PID eq " + pid + "\" 2>NUL | find /I \"" + pid + "\" >NUL\r\n" +
                    "  if errorlevel 1 goto apply\r\n" +
                    "  ping -n 1 -w 500 127.0.0.1 >NUL\r\n" +
                    ")\r\n" +
                    ":apply\r\n" +
                    "move /Y \"" + newPath + "\" \"" + currentExePath + "\" >NUL 2>&1\r\n" +
                    "if exist \"" + currentExePath + "\" start \"\" \"" + currentExePath + "\"\r\n" +
                    "del \"%~f0\" >NUL 2>&1\r\n";

                File.WriteAllText(cmdPath, batch, Encoding.Default);

                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "cmd.exe";
                psi.Arguments = "/c \"" + cmdPath + "\"";
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                Process.Start(psi);

                return new OpResult(true, Loc.T(
                    "Обновление скачано. Лаунчер перезапустится...",
                    "Update downloaded. Restarting launcher..."));
            }
            catch (Exception ex)
            {
                try { if (File.Exists(newPath)) File.Delete(newPath); } catch { }
                return new OpResult(false, Loc.T("Ошибка обновления: ", "Update failed: ") + ex.Message);
            }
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
