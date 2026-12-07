using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;

namespace SpeedModCore
{
    /// <summary>
    /// Assets embedded into the executable with csc /resource:.
    ///
    /// This is what makes SpeedModLauncher.exe a single portable file:
    /// the runtime mod (SpeedMod.dll) and Mono.Cecil are carried inside the exe
    /// instead of lying next to it.
    /// </summary>
    public static class EmbeddedAssets
    {
        public const string RuntimeResource = "SpeedMod.dll";
        public const string CecilResource = "Mono.Cecil.dll";
        public const string IconResource = "app.ico";
        public const string BgSeedRuResource = "bgdata_ru.json.gz";
        public const string BgSeedEnResource = "bgdata_en.json.gz";

        /// <summary>
        /// Prefix of the launcher skin images (src/Assets/ui/launcher/*), embedded by build.ps1
        /// as "ui.launcher.&lt;file&gt;". Every image is optional: the launcher paints a
        /// procedural fallback when a resource is missing.
        /// </summary>
        public const string LauncherUiPrefix = "ui.launcher.";

        /// <summary>Names of all embedded resources that start with the given prefix.</summary>
        public static string[] ListResources(string prefix)
        {
            try
            {
                string[] all = Assembly.GetExecutingAssembly().GetManifestResourceNames();
                System.Collections.Generic.List<string> hits = new System.Collections.Generic.List<string>();
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i].StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    {
                        hits.Add(all[i]);
                    }
                }
                return hits.ToArray();
            }
            catch
            {
                return new string[0];
            }
        }

        public static Stream Open(string resourceName)
        {
            try
            {
                return Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName);
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Lets the executable run without Mono.Cecil.dll lying next to it:
        /// the CLR asks for the assembly, we hand it the embedded copy.
        /// Must be called before any code that touches Mono.Cecil types.
        /// </summary>
        public static void RegisterAssemblyResolver()
        {
            AppDomain.CurrentDomain.AssemblyResolve += ResolveFromResources;
        }

        private static Assembly ResolveFromResources(object sender, ResolveEventArgs args)
        {
            string simpleName;
            try
            {
                simpleName = new AssemblyName(args.Name).Name;
            }
            catch
            {
                return null;
            }

            // Only Cecil is embedded as a loadable assembly; SpeedMod.dll is a payload.
            if (!string.Equals(simpleName, "Mono.Cecil", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            byte[] data = ReadAll(CecilResource);
            if (data == null)
            {
                return null;
            }

            try
            {
                return Assembly.Load(data);
            }
            catch
            {
                return null;
            }
        }

        public static bool Exists(string resourceName)
        {
            using (Stream stream = Open(resourceName))
            {
                return stream != null;
            }
        }

        public static byte[] ReadAll(string resourceName)
        {
            try
            {
                using (Stream stream = Open(resourceName))
                {
                    if (stream == null)
                    {
                        return null;
                    }

                    using (MemoryStream buffer = new MemoryStream())
                    {
                        stream.CopyTo(buffer);
                        return buffer.ToArray();
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Writes an embedded asset to a per-content-hash cache folder and returns its path.
        /// Mono.Cecil needs a real file path to read the mod assembly, so extraction is required.
        /// Returns null when the resource is missing.
        /// </summary>
        public static string ExtractToCache(string resourceName, string fileName)
        {
            byte[] data = ReadAll(resourceName);
            if (data == null || data.Length == 0)
            {
                return null;
            }

            string hash;
            using (SHA256 sha = SHA256.Create())
            {
                byte[] digest = sha.ComputeHash(data);
                hash = BitConverter.ToString(digest).Replace("-", string.Empty).Substring(0, 16).ToLowerInvariant();
            }

            string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(root))
            {
                root = Path.GetTempPath();
            }

            string preferred = Path.Combine(root, "SpeedMod", "cache", hash);
            string extracted = TryWrite(preferred, fileName, data);
            if (extracted != null)
            {
                return extracted;
            }

            // Read-only profile or locked folder: fall back to the temp directory.
            return TryWrite(Path.Combine(Path.GetTempPath(), "SpeedMod-" + hash), fileName, data);
        }

        private static string TryWrite(string directory, string fileName, byte[] data)
        {
            try
            {
                Directory.CreateDirectory(directory);

                string target = Path.Combine(directory, fileName);
                if (!File.Exists(target))
                {
                    // Write to a temp name first so a half-written file is never picked up.
                    string temp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    File.WriteAllBytes(temp, data);
                    try
                    {
                        File.Move(temp, target);
                    }
                    catch
                    {
                        // Another process won the race: use its copy.
                        TryDelete(temp);
                        if (!File.Exists(target))
                        {
                            return null;
                        }
                    }
                }

                return target;
            }
            catch
            {
                return null;
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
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
