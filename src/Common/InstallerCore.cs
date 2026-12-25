using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace SpeedModCore
{
    /// <summary>
    /// Everything the UI needs to know about the current installation.
    /// </summary>
    public sealed class InstallStatus
    {
        public string GamePath;
        public string ManagedDir;
        public string AssemblyPath;
        public string BackupPath;
        public string RuntimePath;
        public string ConfigPath;

        public bool GameExists;
        public bool BackupExists;
        public bool RuntimeExists;
        public bool RuntimeOutdated;
        public bool ConfigExists;
        public bool OriginalModPresent;
        public bool Patched;
        public bool GameRunning;
        public CascDumpReport Casc;

        /// <summary>Patched file is present, current runtime is up-to-date and no original mod interferes.</summary>
        public bool Ready
        {
            get { return Patched && RuntimeExists && !OriginalModPresent && !RuntimeOutdated; }
        }

        /// <summary>Patched assembly works, but SpeedMod.dll on disk differs from the bundled version.</summary>
        public bool NeedsRuntimeUpdate
        {
            get { return Patched && RuntimeExists && !OriginalModPresent && RuntimeOutdated; }
        }

        /// <summary>Backup left over while the game file is clean or its hash no longer matches CASC.</summary>
        public bool StaleBackup
        {
            get
            {
                if (BackupExists && !Patched)
                {
                    return true;
                }
                if (BackupExists && Casc != null && Casc.Available && !Casc.BackupMatchesVanilla)
                {
                    return true;
                }
                return false;
            }
        }

        /// <summary>Patched assembly without the runtime: the game cannot load scripts.</summary>
        public bool BrokenInstall
        {
            get { return Patched && !RuntimeExists; }
        }
    }

    /// <summary>
    /// Mirrors SpeedMod.json. Kept in sync with SpeedMod.SpeedModSettings.
    /// </summary>
    public sealed class SpeedConfig
    {
        public float Speed = 3f;
        public float Step = 1f;
        public float MinSpeed = 1f;
        public float MaxSpeed = 10f;
        public string KeySpeedDown = "F1";
        public string KeySpeedUp = "F2";
        public string KeyReset = "F3";
        public string KeyMax = "F4";
        public string KeyReconnect = "F5";
        public string KeyBgPanel = "F6";
        public bool ShowStatus = true;
        public bool ShowOverlay = true;
        public bool ShowBgHelper = true;
        public bool LockOverlayPosition = false;
        public float OverlayOpacity = 0.95f;
        public float OverlayScale = 1.0f;
        public bool ShowOpponentMemory = true;
        public bool ShowHoverBoards = true;
        public bool ShowPingOverlay = true;
        public string Language = "auto";
        public float OverlayX = 0.78f;
        public float OverlayY = 0.015f;
        public float BgPanelX = 0.015f;
        public float BgPanelY = 0.14f;
        public bool AutoSpeed = false;
        public float AutoMenuSpeed = 1f;
        public float AutoShopSpeed = 2f;
        public float AutoCombatSpeed = 6f;
        public float CombatRampSeconds = 15f;

        public SpeedConfig Clone()
        {
            return (SpeedConfig)MemberwiseClone();
        }

        public void Clamp()
        {
            if (MinSpeed < 0.1f) MinSpeed = 0.1f;
            if (MaxSpeed < MinSpeed) MaxSpeed = MinSpeed;
            if (MaxSpeed > 10f) MaxSpeed = 10f;
            if (Step <= 0f) Step = 1f;

            if (Speed < MinSpeed) Speed = MinSpeed;
            if (Speed > MaxSpeed) Speed = MaxSpeed;

            if (AutoMenuSpeed < MinSpeed) AutoMenuSpeed = MinSpeed;
            if (AutoMenuSpeed > MaxSpeed) AutoMenuSpeed = MaxSpeed;
            if (AutoShopSpeed < MinSpeed) AutoShopSpeed = MinSpeed;
            if (AutoShopSpeed > MaxSpeed) AutoShopSpeed = MaxSpeed;
            if (AutoCombatSpeed < MinSpeed) AutoCombatSpeed = MinSpeed;
            if (AutoCombatSpeed > MaxSpeed) AutoCombatSpeed = MaxSpeed;
            if (CombatRampSeconds < 0f) CombatRampSeconds = 0f;
            if (CombatRampSeconds > 60f) CombatRampSeconds = 60f;

            if (OverlayOpacity < 0.35f) OverlayOpacity = 0.35f;
            if (OverlayOpacity > 1.0f) OverlayOpacity = 1.0f;
            if (OverlayScale < 0.75f) OverlayScale = 0.75f;
            if (OverlayScale > 1.40f) OverlayScale = 1.40f;

            if (OverlayX < 0f) OverlayX = 0f;
            if (OverlayX > 0.95f) OverlayX = 0.95f;
            if (OverlayY < 0f) OverlayY = 0f;
            if (OverlayY > 0.95f) OverlayY = 0.95f;
            if (BgPanelX < 0f) BgPanelX = 0f;
            if (BgPanelX > 0.90f) BgPanelX = 0.90f;
            if (BgPanelY < 0f) BgPanelY = 0f;
            if (BgPanelY > 0.90f) BgPanelY = 0.90f;

            if (string.IsNullOrEmpty(KeySpeedDown)) KeySpeedDown = "F1";
            if (string.IsNullOrEmpty(KeySpeedUp)) KeySpeedUp = "F2";
            if (string.IsNullOrEmpty(KeyReset)) KeyReset = "F3";
            if (string.IsNullOrEmpty(KeyMax)) KeyMax = "F4";
            if (string.IsNullOrEmpty(KeyReconnect)) KeyReconnect = "F5";
            if (string.IsNullOrEmpty(KeyBgPanel)) KeyBgPanel = "F6";
            Language = Loc.Normalize(Language);
        }

        public static SpeedConfig Load(string path)
        {
            SpeedConfig config = new SpeedConfig();

            if (!File.Exists(path))
            {
                return config;
            }

            try
            {
                string text = File.ReadAllText(path);
                config.Speed = ReadFloat(text, "Speed", config.Speed);
                config.Step = ReadFloat(text, "Step", config.Step);
                config.MinSpeed = ReadFloat(text, "MinSpeed", config.MinSpeed);
                config.MaxSpeed = ReadFloat(text, "MaxSpeed", config.MaxSpeed);
                config.KeySpeedDown = ReadString(text, "KeySpeedDown", config.KeySpeedDown);
                config.KeySpeedUp = ReadString(text, "KeySpeedUp", config.KeySpeedUp);
                config.KeyReset = ReadString(text, "KeyReset", config.KeyReset);
                config.KeyMax = ReadString(text, "KeyMax", config.KeyMax);
                config.KeyReconnect = ReadString(text, "KeyReconnect", config.KeyReconnect);
                config.KeyBgPanel = ReadString(text, "KeyBgPanel", config.KeyBgPanel);
                config.ShowStatus = ReadBool(text, "ShowStatus", config.ShowStatus);
                config.ShowOverlay = ReadBool(text, "ShowOverlay", config.ShowOverlay);
                config.ShowBgHelper = ReadBool(text, "ShowBgHelper", config.ShowBgHelper);
                config.LockOverlayPosition = ReadBool(text, "LockOverlayPosition", config.LockOverlayPosition);
                config.OverlayOpacity = ReadFloat(text, "OverlayOpacity", config.OverlayOpacity);
                config.OverlayScale = ReadFloat(text, "OverlayScale", config.OverlayScale);
                config.ShowOpponentMemory = ReadBool(text, "ShowOpponentMemory", config.ShowOpponentMemory);
                config.ShowHoverBoards = ReadBool(text, "ShowHoverBoards", config.ShowHoverBoards);
                config.ShowPingOverlay = ReadBool(text, "ShowPingOverlay", config.ShowPingOverlay);
                config.Language = ReadString(text, "Language", config.Language);
                config.OverlayX = ReadFloat(text, "OverlayX", config.OverlayX);
                config.OverlayY = ReadFloat(text, "OverlayY", config.OverlayY);
                config.BgPanelX = ReadFloat(text, "BgPanelX", config.BgPanelX);
                config.BgPanelY = ReadFloat(text, "BgPanelY", config.BgPanelY);
                config.AutoSpeed = ReadBool(text, "AutoSpeed", config.AutoSpeed);
                config.AutoMenuSpeed = ReadFloat(text, "AutoMenuSpeed", config.AutoMenuSpeed);
                config.AutoShopSpeed = ReadFloat(text, "AutoShopSpeed", config.AutoShopSpeed);
                config.AutoCombatSpeed = ReadFloat(text, "AutoCombatSpeed", config.AutoCombatSpeed);
                config.CombatRampSeconds = ReadFloat(text, "CombatRampSeconds", config.CombatRampSeconds);

                if (!HasProperty(text, "KeyReconnect"))
                {
                    // Config from the first fork version: no reconnect key, old 1..3 range.
                    config.KeyReconnect = "F5";
                    if (config.MaxSpeed <= 3f)
                    {
                        config.MaxSpeed = 10f;
                    }
                }
            }
            catch
            {
            }

            config.Clamp();
            return config;
        }

        public static bool HasProperty(string json, string key)
        {
            return Regex.IsMatch(json ?? string.Empty, "\"" + Regex.Escape(key) + "\"\\s*:", RegexOptions.IgnoreCase);
        }

        /// <summary>
        /// Rewrites an existing config so it contains every current field.
        /// Returns true when the file was changed.
        /// </summary>
        public static bool MigrateFile(string path)
        {
            if (!File.Exists(path))
            {
                return false;
            }

            string text;
            try
            {
                text = File.ReadAllText(path);
            }
            catch
            {
                return false;
            }

            bool needsKey = !HasProperty(text, "KeyReconnect");
            bool needsRange = !HasProperty(text, "MaxSpeed") || ReadFloat(text, "MaxSpeed", 0f) <= 3f;
            bool needsOverlay = !HasProperty(text, "ShowOverlay") || !HasProperty(text, "OverlayX") || !HasProperty(text, "OverlayY");
            bool needsBg = !HasProperty(text, "ShowBgHelper") || !HasProperty(text, "KeyBgPanel") || !HasProperty(text, "BgPanelX");
            bool needsLang = !HasProperty(text, "Language");
            bool needsOverlayOpts = !HasProperty(text, "LockOverlayPosition") || !HasProperty(text, "OverlayOpacity") || !HasProperty(text, "OverlayScale") || !HasProperty(text, "ShowOpponentMemory") || !HasProperty(text, "ShowHoverBoards") || !HasProperty(text, "ShowPingOverlay");
            bool needsAutoSpeed = !HasProperty(text, "AutoSpeed") || !HasProperty(text, "AutoMenuSpeed") || !HasProperty(text, "AutoShopSpeed") || !HasProperty(text, "AutoCombatSpeed") || !HasProperty(text, "CombatRampSeconds");
            if (!needsKey && !needsRange && !needsOverlay && !needsBg && !needsLang && !needsOverlayOpts && !needsAutoSpeed)
            {
                return false;
            }

            SpeedConfig config = Load(path);
            config.Save(path);
            return true;
        }

        public void Save(string path)
        {
            Clamp();

            StringBuilder sb = new StringBuilder();
            sb.Append("{\n");
            sb.Append("    \"Speed\": ").Append(Format(Speed)).Append(",\n");
            sb.Append("    \"Step\": ").Append(Format(Step)).Append(",\n");
            sb.Append("    \"MinSpeed\": ").Append(Format(MinSpeed)).Append(",\n");
            sb.Append("    \"MaxSpeed\": ").Append(Format(MaxSpeed)).Append(",\n");
            sb.Append("    \"KeySpeedDown\": \"").Append(Escape(KeySpeedDown)).Append("\",\n");
            sb.Append("    \"KeySpeedUp\": \"").Append(Escape(KeySpeedUp)).Append("\",\n");
            sb.Append("    \"KeyReset\": \"").Append(Escape(KeyReset)).Append("\",\n");
            sb.Append("    \"KeyMax\": \"").Append(Escape(KeyMax)).Append("\",\n");
            sb.Append("    \"KeyReconnect\": \"").Append(Escape(KeyReconnect)).Append("\",\n");
            sb.Append("    \"KeyBgPanel\": \"").Append(Escape(KeyBgPanel)).Append("\",\n");
            sb.Append("    \"ShowStatus\": ").Append(ShowStatus ? "true" : "false").Append(",\n");
            sb.Append("    \"ShowOverlay\": ").Append(ShowOverlay ? "true" : "false").Append(",\n");
            sb.Append("    \"ShowBgHelper\": ").Append(ShowBgHelper ? "true" : "false").Append(",\n");
            sb.Append("    \"LockOverlayPosition\": ").Append(LockOverlayPosition ? "true" : "false").Append(",\n");
            sb.Append("    \"OverlayOpacity\": ").Append(Format(OverlayOpacity)).Append(",\n");
            sb.Append("    \"OverlayScale\": ").Append(Format(OverlayScale)).Append(",\n");
            sb.Append("    \"ShowOpponentMemory\": ").Append(ShowOpponentMemory ? "true" : "false").Append(",\n");
            sb.Append("    \"ShowHoverBoards\": ").Append(ShowHoverBoards ? "true" : "false").Append(",\n");
            sb.Append("    \"ShowPingOverlay\": ").Append(ShowPingOverlay ? "true" : "false").Append(",\n");
            sb.Append("    \"Language\": \"").Append(Escape(Language)).Append("\",\n");
            sb.Append("    \"OverlayX\": ").Append(FormatFloat4(OverlayX)).Append(",\n");
            sb.Append("    \"OverlayY\": ").Append(FormatFloat4(OverlayY)).Append(",\n");
            sb.Append("    \"BgPanelX\": ").Append(FormatFloat4(BgPanelX)).Append(",\n");
            sb.Append("    \"BgPanelY\": ").Append(FormatFloat4(BgPanelY)).Append(",\n");
            sb.Append("    \"AutoSpeed\": ").Append(AutoSpeed ? "true" : "false").Append(",\n");
            sb.Append("    \"AutoMenuSpeed\": ").Append(Format(AutoMenuSpeed)).Append(",\n");
            sb.Append("    \"AutoShopSpeed\": ").Append(Format(AutoShopSpeed)).Append(",\n");
            sb.Append("    \"AutoCombatSpeed\": ").Append(Format(AutoCombatSpeed)).Append(",\n");
            sb.Append("    \"CombatRampSeconds\": ").Append(Format(CombatRampSeconds)).Append("\n");
            sb.Append("}\n");

            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        }

        private static string Format(float value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private static string FormatFloat4(float value)
        {
            return value.ToString("0.####", CultureInfo.InvariantCulture);
        }

        private static string Escape(string value)
        {
            return (value ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        private static string ReadString(string json, string key, string fallback)
        {
            Match m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"([^\"]*)\"", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value : fallback;
        }

        private static float ReadFloat(string json, string key, float fallback)
        {
            Match m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*(-?[0-9]+(?:[.,][0-9]+)?)", RegexOptions.IgnoreCase);
            if (m.Success)
            {
                float value;
                string raw = m.Groups[1].Value.Replace(',', '.');
                if (float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                {
                    return value;
                }
            }
            return fallback;
        }

        private static bool ReadBool(string json, string key, bool fallback)
        {
            Match m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*(true|false)", RegexOptions.IgnoreCase);
            return m.Success ? string.Equals(m.Groups[1].Value, "true", StringComparison.OrdinalIgnoreCase) : fallback;
        }
    }

    /// <summary>
    /// Independent Hearthstone speed-mod installer.
    /// Used by both the command line tool and the launcher.
    /// </summary>
    public static class InstallerCore
    {
        public const string AppVersion = "2.6.1";
        public const string ModAssemblyFile = "SpeedMod.dll";
        public const string ModEntryTypeName = "SpeedMod.ModEntry";
        public const string ModTickMethodName = "Tick";
        public const string BackupSuffix = ".speedmod.bak";
        public const string OldConfigFile = "UnderModConfig.json";
        public const string ConfigFileName = "SpeedMod.json";
        public const string BgDataFileName = "SpeedMod.bgdata.json";
        public const string BgHistoryFileName = "SpeedMod.bghistory.json";
        public const string ReconnectSignalFile = "SpeedMod.reconnect";
        public const string GameExecutable = "Hearthstone.exe";

        /// <summary>
        /// Optional hook that supplies the SpeedMod.dll to install.
        /// The launcher sets it to unpack the copy embedded in its own executable,
        /// which is what makes a single .exe distribution possible.
        /// When unset, or when it returns a missing path, the file next to the
        /// executable is used instead.
        /// </summary>
        public static Func<string> RuntimeSourceProvider;

        public static string AssemblyPathFor(string gamePath)
        {
            return Path.Combine(ManagedDirFor(gamePath), "Assembly-CSharp.dll");
        }

        public static string ManagedDirFor(string gamePath)
        {
            return Path.Combine(gamePath, "Hearthstone_Data", "Managed");
        }

        public static string ConfigPathFor(string gamePath)
        {
            return Path.Combine(ManagedDirFor(gamePath), ConfigFileName);
        }

        public static string BgDataPathFor(string gamePath)
        {
            return Path.Combine(ManagedDirFor(gamePath), BgDataFileName);
        }

        public static string BgHistoryPathFor(string gamePath)
        {
            return Path.Combine(ManagedDirFor(gamePath), BgHistoryFileName);
        }

        public static bool LooksLikeHearthstone(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }

            try
            {
                return File.Exists(Path.Combine(ManagedDirFor(path), "Assembly-CSharp.dll"));
            }
            catch
            {
                return false;
            }
        }

        public static InstallStatus GetStatus(string gamePath)
        {
            return GetStatus(gamePath, true);
        }

        public static InstallStatus GetStatus(string gamePath, bool includeCasc)
        {
            InstallStatus status = new InstallStatus();
            status.GamePath = gamePath;
            status.ManagedDir = ManagedDirFor(gamePath);
            status.AssemblyPath = AssemblyPathFor(gamePath);
            status.BackupPath = status.AssemblyPath + BackupSuffix;
            status.RuntimePath = Path.Combine(status.ManagedDir, ModAssemblyFile);
            status.ConfigPath = ConfigPathFor(gamePath);

            status.GameExists = File.Exists(status.AssemblyPath);
            status.BackupExists = File.Exists(status.BackupPath);
            status.RuntimeExists = File.Exists(status.RuntimePath);
            status.ConfigExists = File.Exists(status.ConfigPath);
            status.GameRunning = IsGameRunning();

            if (status.GameExists)
            {
                status.OriginalModPresent = ContainsType(status.AssemblyPath, "UnderModConfig");
                status.Patched = ContainsAssemblyReference(status.AssemblyPath, "SpeedMod");
            }

            if (status.RuntimeExists)
            {
                string sourceRuntime = ResolveRuntimeSource();
                if (!string.IsNullOrEmpty(sourceRuntime) && File.Exists(sourceRuntime))
                {
                    status.RuntimeOutdated = !SameContent(sourceRuntime, status.RuntimePath);
                }
            }

            if (includeCasc && status.GameExists)
            {
                status.Casc = CascTools.InspectLocal(gamePath);
                status.Casc.HookChecks = CheckModHooks(gamePath, status.Casc);
            }

            return status;
        }

        /// <summary>
        /// Finds Hearthstone automatically: environment variable, saved preference, registry, then common folders.
        /// </summary>
        public static string ResolveGamePath(string explicitPath)
        {
            if (!string.IsNullOrEmpty(explicitPath))
            {
                string full = Path.GetFullPath(explicitPath.Trim('"'));
                if (LooksLikeHearthstone(full))
                {
                    return full;
                }
                throw new DirectoryNotFoundException(
                    "Not a Hearthstone folder (Hearthstone_Data\\Managed\\Assembly-CSharp.dll not found): " + full);
            }

            string env = Environment.GetEnvironmentVariable("HEARTHSTONE_PATH");
            if (!string.IsNullOrEmpty(env) && LooksLikeHearthstone(env))
            {
                return Path.GetFullPath(env);
            }

            string savedPath = LoadLauncherPref("GamePath", null);
            if (!string.IsNullOrEmpty(savedPath) && LooksLikeHearthstone(savedPath))
            {
                return Path.GetFullPath(savedPath);
            }

            List<string> candidates = new List<string>();

            AddRegistryCandidate(candidates, Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Blizzard Entertainment\Hearthstone");
            AddRegistryCandidate(candidates, Registry.LocalMachine, @"SOFTWARE\Blizzard Entertainment\Hearthstone");
            AddRegistryCandidate(candidates, Registry.CurrentUser, @"Software\Blizzard Entertainment\Hearthstone");
            AddRegistryCandidate(candidates, Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Hearthstone");
            AddRegistryCandidate(candidates, Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Hearthstone");

            string[] driveRoots = GetFixedDriveRoots();
            string[] relativePaths = new string[]
            {
                @"Program Files (x86)\Hearthstone",
                @"Program Files\Hearthstone",
                @"Games\Hearthstone",
                @"Hearthstone",
                @"Program Files (x86)\Battle.net\Hearthstone",
                @"Program Files\Battle.net\Hearthstone"
            };

            for (int d = 0; d < driveRoots.Length; d++)
            {
                for (int r = 0; r < relativePaths.Length; r++)
                {
                    candidates.Add(Path.Combine(driveRoots[d], relativePaths[r]));
                }
            }

            for (int i = 0; i < candidates.Count; i++)
            {
                if (LooksLikeHearthstone(candidates[i]))
                {
                    return Path.GetFullPath(candidates[i]);
                }
            }

            throw new DirectoryNotFoundException(
                "Hearthstone was not found automatically. Point the launcher at the game folder " +
                @"(the one that contains Hearthstone_Data), for example: E:\Program Files (x86)\Hearthstone");
        }

        /// <summary>
        /// Installs or refreshes the mod. Safe to call repeatedly.
        /// </summary>
        public static OpResult Install(string gamePath, bool force, Action<string> log)
        {
            Action<string> write = log ?? delegate { };

            if (!LooksLikeHearthstone(gamePath))
            {
                return new OpResult(false, "Assembly-CSharp.dll not found in " + ManagedDirFor(gamePath));
            }

            string managed = ManagedDirFor(gamePath);
            string assemblyPath = AssemblyPathFor(gamePath);
            string backupPath = assemblyPath + BackupSuffix;
            string runtimePath = Path.Combine(managed, ModAssemblyFile);
            string configPath = ConfigPathFor(gamePath);

            if (!File.Exists(Path.Combine(managed, "Blizzard.T5.Core.dll")))
            {
                return new OpResult(false, "Blizzard.T5.Core.dll not found in " + managed);
            }

            if (IsGameRunning())
            {
                return new OpResult(false, "Hearthstone is running. Close the game first.");
            }

            string sourceSpeedDll = ResolveRuntimeSource();
            if (string.IsNullOrEmpty(sourceSpeedDll) || !File.Exists(sourceSpeedDll))
            {
                return new OpResult(false, "Missing " + ModAssemblyFile +
                    ". Single-file launcher: the file should be embedded; otherwise keep the launcher and " + ModAssemblyFile + " together.");
            }

            bool hasOriginalMod = ContainsType(assemblyPath, "UnderModConfig");
            if (hasOriginalMod && !force)
            {
                return new OpResult(false,
                    "The original UNDER mod is still inside Assembly-CSharp.dll. " +
                    "It would fight this mod for Time.timeScale and its license checks.\n\n" +
                    "Restore the game files first via CASC recovery or Battle.net Scan and Repair.");
            }
            if (hasOriginalMod)
            {
                write("WARNING: original UNDER mod detected; installing anyway (--force).");
                write("         Set different hotkeys in SpeedMod.json to avoid conflicts.");
            }

            CascDumpReport casc = CascTools.InspectLocal(gamePath);
            bool currentIsPatched = ContainsAssemblyReference(assemblyPath, "SpeedMod");
            string sourcePath;

            if (File.Exists(backupPath))
            {
                if (casc.Available && !casc.BackupMatchesVanilla)
                {
                    write("Backup does not match current CASC build (" + (casc.BuildName ?? "?") + ").");
                    write("Discarding the stale backup: " + backupPath);
                    TryDelete(backupPath);
                }
                else if (!currentIsPatched)
                {
                    if (SameContent(backupPath, assemblyPath))
                    {
                        write("Clean backup matches the current game file.");
                    }
                    else
                    {
                        write("The game files were updated or repaired since the last install.");
                        write("Discarding the stale backup: " + backupPath);
                        TryDelete(backupPath);
                    }
                }

                sourcePath = File.Exists(backupPath) ? backupPath : assemblyPath;
                if (sourcePath == backupPath)
                {
                    write("Using existing clean backup: " + backupPath);
                }
            }
            else
            {
                sourcePath = assemblyPath;
            }

            if (ContainsAssemblyReference(sourcePath, "SpeedMod"))
            {
                // Already patched and no clean backup: allow updating SpeedMod.dll + config safely.
                if (currentIsPatched && HasTickCall(assemblyPath, sourceSpeedDll))
                {
                    write("Assembly-CSharp.dll already calls SpeedMod.ModEntry.Tick(); updating runtime only...");
                    File.Copy(sourceSpeedDll, runtimePath, true);
                    EnsureOrMigrateConfig(gamePath, managed, configPath, write);
                    write("Done. SpeedMod.dll updated.");
                    return new OpResult(true, "SpeedMod.dll updated.");
                }

                return new OpResult(false,
                    "The source assembly already references SpeedMod, but no clean backup was found. " +
                    "Recover the clean file from CASC (or Battle.net Scan and Repair) and try again.");
            }

            OpResult patchCheck = CheckPatchTarget(sourcePath, sourceSpeedDll);
            if (!patchCheck.Success)
            {
                return patchCheck;
            }

            if (!File.Exists(backupPath))
            {
                write("Creating backup: " + backupPath);
                File.Copy(assemblyPath, backupPath, false);
            }

            write("Installing runtime: " + runtimePath);
            File.Copy(sourceSpeedDll, runtimePath, true);

            EnsureOrMigrateConfig(gamePath, managed, configPath, write);

            write("Patching Assembly-CSharp.dll ...");
            string tempPath = assemblyPath + ".speedmod.tmp";
            try
            {
                PatchAssembly(sourcePath, sourceSpeedDll, tempPath);

                if (!ContainsAssemblyReference(tempPath, "SpeedMod"))
                {
                    throw new InvalidOperationException("Patched assembly does not contain the SpeedMod reference.");
                }

                File.Copy(tempPath, assemblyPath, true);
            }
            finally
            {
                TryDelete(tempPath);
            }

            write("Done. Speed mod installed.");
            return new OpResult(true, "Speed mod installed.");
        }

        /// <summary>
        /// Restores the vanilla Assembly-CSharp.dll and removes the runtime.
        /// </summary>
        public static OpResult Restore(string gamePath, Action<string> log)
        {
            Action<string> write = log ?? delegate { };

            string assemblyPath = AssemblyPathFor(gamePath);
            string backupPath = assemblyPath + BackupSuffix;
            string runtimePath = Path.Combine(ManagedDirFor(gamePath), ModAssemblyFile);

            if (!File.Exists(assemblyPath))
            {
                return new OpResult(false, "Assembly-CSharp.dll not found: " + assemblyPath);
            }

            if (IsGameRunning())
            {
                return new OpResult(false, "Hearthstone is running. Close the game first.");
            }

            bool patched = ContainsAssemblyReference(assemblyPath, "SpeedMod");

            if (!File.Exists(backupPath))
            {
                TryDelete(runtimePath);
                if (!patched)
                {
                    return new OpResult(true, "Nothing to restore: the game is already vanilla.");
                }

                return new OpResult(false,
                    "No backup found at " + backupPath + ".\n" +
                    "Use Battle.net -> Scan and Repair to restore the game files.");
            }

            // The game repaired or updated itself: the old backup must not overwrite the newer file.
            if (!patched)
            {
                write("Assembly-CSharp.dll is not patched by SpeedMod.");
                write("The game already restored its own files, so the backup is stale.");
                TryDelete(backupPath);
                TryDelete(runtimePath);
                return new OpResult(true, "Removed the stale backup and runtime.");
            }

            write("Restoring " + assemblyPath);
            File.Copy(backupPath, assemblyPath, true);
            TryDelete(backupPath);
            TryDelete(runtimePath);

            return new OpResult(true, "Vanilla Assembly-CSharp.dll restored.");
        }

        public static SpeedConfig LoadConfig(string gamePath)
        {
            string path = ConfigPathFor(gamePath);
            SpeedConfig.MigrateFile(path);
            return SpeedConfig.Load(path);
        }

        public static void SaveConfig(string gamePath, SpeedConfig config)
        {
            config.Save(ConfigPathFor(gamePath));
        }

        public static bool IsGameRunning()
        {
            string[] names = new string[] { "Hearthstone", "Hearthstone Beta Launcher" };
            for (int i = 0; i < names.Length; i++)
            {
                if (Process.GetProcessesByName(names[i]).Length > 0)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Starts the game via Battle.net (battlenet://WTCG), falling back to a direct start.
        /// Returns the process, or null when Battle.net took over the launch.
        /// </summary>
        public static Process LaunchGame(string gamePath)
        {
            string exe = Path.Combine(gamePath, GameExecutable);
            if (!File.Exists(exe))
            {
                throw new FileNotFoundException("Hearthstone.exe not found: " + exe);
            }

            // Start through Battle.net: it hands the game a fresh login token.
            // Running Hearthstone.exe directly fails with GLOBAL_ERROR_NETWORK_LOGIN_FAILURE.
            try
            {
                ProcessStartInfo bnet = new ProcessStartInfo();
                bnet.FileName = "battlenet://WTCG";
                bnet.UseShellExecute = true;
                Process.Start(bnet);
                return null;
            }
            catch
            {
                // Battle.net protocol handler is not registered: fall back to a direct start.
            }

            ProcessStartInfo info = new ProcessStartInfo();
            info.FileName = exe;
            info.Arguments = "-launch -uid hs_beta";
            info.WorkingDirectory = gamePath;
            info.UseShellExecute = true;

            return Process.Start(info);
        }

        public static string FindPlayerLogPath()
        {
            string localLow = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(localLow))
            {
                return null;
            }

            // LocalApplicationData points at ...\AppData\Local; LocalLow is a sibling.
            string appData = Path.GetDirectoryName(localLow);
            if (string.IsNullOrEmpty(appData))
            {
                return null;
            }

            return Path.Combine(appData, "LocalLow", "Blizzard Entertainment", "Hearthstone", "Player.log");
        }

        public static void TriggerReconnect(string gamePath)
        {
            if (string.IsNullOrEmpty(gamePath))
            {
                return;
            }

            string signalPath = Path.Combine(ManagedDirFor(gamePath), ReconnectSignalFile);
            string tempPath = signalPath + ".tmp";
            File.WriteAllText(tempPath, DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture), Encoding.ASCII);
            if (File.Exists(signalPath))
            {
                File.Delete(signalPath);
            }
            File.Move(tempPath, signalPath);
        }

        public static string[] ReadModLogLines(int maxLines)
        {
            string logPath = FindPlayerLogPath();
            if (string.IsNullOrEmpty(logPath) || !File.Exists(logPath))
            {
                return new string[0];
            }

            List<string> matches = new List<string>();
            using (FileStream fs = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (StreamReader reader = new StreamReader(fs, Encoding.UTF8))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.IndexOf("[SpeedMod]", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        matches.Add(line);
                    }
                }
            }

            if (maxLines > 0 && matches.Count > maxLines)
            {
                return matches.GetRange(matches.Count - maxLines, maxLines).ToArray();
            }

            return matches.ToArray();
        }

        public static string LoadLauncherPref(string key, string fallback)
        {
            try
            {
                string prefsPath = GetLauncherPrefsPath();
                if (!File.Exists(prefsPath))
                {
                    return fallback;
                }

                string[] lines = File.ReadAllLines(prefsPath, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    int eq = lines[i].IndexOf('=');
                    if (eq <= 0)
                    {
                        continue;
                    }

                    string k = lines[i].Substring(0, eq).Trim();
                    if (string.Equals(k, key, StringComparison.OrdinalIgnoreCase))
                    {
                        return lines[i].Substring(eq + 1).Trim();
                    }
                }
            }
            catch
            {
            }

            return fallback;
        }

        public static void SaveLauncherPref(string key, string value)
        {
            try
            {
                string prefsPath = GetLauncherPrefsPath();
                string dir = Path.GetDirectoryName(prefsPath);
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                Dictionary<string, string> prefs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                if (File.Exists(prefsPath))
                {
                    string[] lines = File.ReadAllLines(prefsPath, Encoding.UTF8);
                    for (int i = 0; i < lines.Length; i++)
                    {
                        int eq = lines[i].IndexOf('=');
                        if (eq > 0)
                        {
                            string k = lines[i].Substring(0, eq).Trim();
                            string v = lines[i].Substring(eq + 1).Trim();
                            prefs[k] = v;
                        }
                    }
                }

                prefs[key] = value ?? string.Empty;

                List<string> output = new List<string>();
                foreach (KeyValuePair<string, string> kv in prefs)
                {
                    output.Add(kv.Key + "=" + kv.Value);
                }
                File.WriteAllLines(prefsPath, output.ToArray(), new UTF8Encoding(false));
            }
            catch
            {
            }
        }

        private static string GetLauncherPrefsPath()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(localAppData))
            {
                localAppData = Path.GetTempPath();
            }
            return Path.Combine(localAppData, "SpeedMod", "launcher.ini");
        }

        // ---------------------------------------------------------------- internals

        private static void EnsureOrMigrateConfig(string gamePath, string managed, string configPath, Action<string> write)
        {
            if (!File.Exists(configPath))
            {
                SpeedConfig config = CreateDefaultConfig(managed);
                config.Save(configPath);
                write("Created config: " + configPath);
            }
            else if (SpeedConfig.MigrateFile(configPath))
            {
                write("Updated config to the current format: " + configPath);
            }

            try
            {
                string targetBg = Path.Combine(managed, BgDataFileName);
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (!string.IsNullOrEmpty(local))
                {
                    string cachedBg = Path.Combine(Path.Combine(Path.Combine(local, "SpeedMod"), "bg_cache"), BgDataFileName);
                    if (!File.Exists(targetBg) && File.Exists(cachedBg))
                    {
                        File.Copy(cachedBg, targetBg, true);
                        write("Copied cached BG database: " + targetBg);
                    }
                }

                if (!File.Exists(targetBg) || new FileInfo(targetBg).Length < 2048)
                {
                    string seedLang = Loc.ResolvedCode;
                    try
                    {
                        SpeedConfig cfg = SpeedConfig.Load(configPath);
                        string norm = Loc.Normalize(cfg.Language);
                        if (norm == "ru" || norm == "en")
                        {
                            seedLang = norm;
                        }
                    }
                    catch
                    {
                    }

                    if (BgDataCore.TrySeedFromEmbedded(gamePath, seedLang))
                    {
                        write("Seeded offline BG database (" + seedLang + "): " + targetBg);
                    }
                }
            }
            catch
            {
            }
        }

        private static List<HookCheckItem> CheckModHooks(string gamePath, CascDumpReport casc)
        {
            List<HookCheckItem> checks = new List<HookCheckItem>();
            string asmPath = AssemblyPathFor(gamePath);
            string backupPath = asmPath + BackupSuffix;
            string t5Path = Path.Combine(ManagedDirFor(gamePath), "Blizzard.T5.Core.dll");

            string inspectAsm = asmPath;
            if (File.Exists(backupPath) && (casc == null || !casc.Available || casc.BackupMatchesVanilla))
            {
                inspectAsm = backupPath;
            }

            try
            {
                DefaultAssemblyResolver resolver = new DefaultAssemblyResolver();
                resolver.AddSearchDirectory(Path.GetDirectoryName(inspectAsm));
                ReaderParameters rp = new ReaderParameters
                {
                    ReadSymbols = false,
                    InMemory = true,
                    AssemblyResolver = resolver
                };

                using (AssemblyDefinition asm = AssemblyDefinition.ReadAssembly(inspectAsm, rp))
                {
                    TypeDefinition uim = FindType(asm.MainModule, "UniversalInputManager");
                    MethodDefinition uimUpdate = uim != null ? FindUpdateMethod(uim) : null;
                    checks.Add(new HookCheckItem("UniversalInputManager.Update", uimUpdate != null,
                        uimUpdate != null ? "OK" : "метод Update() не найден"));

                    TypeDefinition netType = FindType(asm.MainModule, "Network");
                    bool netOk = netType != null &&
                        HasMethodNamed(netType, "Get", true, 0) &&
                        HasMethodNamed(netType, "SimulateUncleanDisconnectFromGameServer", false, 0);
                    checks.Add(new HookCheckItem("Network.SimulateUncleanDisconnect", netOk,
                        netOk ? "OK" : "тип или метод не найден"));

                    TypeDefinition recType = FindType(asm.MainModule, "ReconnectMgr");
                    bool recOk = recType != null &&
                        HasMethodNamed(recType, "Get", true, 0) &&
                        HasMethodNamed(recType, "ReconnectToGameFromGameplay", false, 0);
                    checks.Add(new HookCheckItem("ReconnectMgr.ReconnectToGame", recOk,
                        recOk ? "OK" : "тип или метод не найден"));

                    TypeDefinition uiType = FindType(asm.MainModule, "UIStatus");
                    bool uiOk = uiType != null &&
                        HasMethodNamed(uiType, "Get", true, 0) &&
                        HasMethodNamed(uiType, "AddInfo", false, 2);
                    checks.Add(new HookCheckItem("UIStatus.AddInfo", uiOk,
                        uiOk ? "OK" : "тип или метод не найден"));
                }
            }
            catch (Exception ex)
            {
                checks.Add(new HookCheckItem("Assembly-CSharp.dll", false, ex.Message));
            }

            try
            {
                if (!File.Exists(t5Path))
                {
                    checks.Add(new HookCheckItem("TimeScaleMgr", false, "Blizzard.T5.Core.dll не найден"));
                }
                else
                {
                    DefaultAssemblyResolver t5Resolver = new DefaultAssemblyResolver();
                    t5Resolver.AddSearchDirectory(Path.GetDirectoryName(t5Path));
                    ReaderParameters t5Rp = new ReaderParameters
                    {
                        ReadSymbols = false,
                        InMemory = true,
                        AssemblyResolver = t5Resolver
                    };
                    using (AssemblyDefinition t5 = AssemblyDefinition.ReadAssembly(t5Path, t5Rp))
                    {
                        TypeDefinition tsm = FindType(t5.MainModule, "Blizzard.T5.Core.Time.TimeScaleMgr");
                        bool tsmOk = tsm != null &&
                            HasMethodNamed(tsm, "Get", true, 0) &&
                            HasMethodNamed(tsm, "SetTimeScaleMultiplier", false, 1) &&
                            HasMethodNamed(tsm, "GetTimeScaleMultiplier", false, 0);
                        checks.Add(new HookCheckItem("TimeScaleMgr", tsmOk,
                            tsmOk ? "OK" : "TimeScaleMgr или методы не найдены"));
                    }
                }
            }
            catch (Exception ex)
            {
                checks.Add(new HookCheckItem("TimeScaleMgr", false, ex.Message));
            }

            return checks;
        }

        private static bool HasMethodNamed(TypeDefinition type, string name, bool isStatic, int paramCount)
        {
            for (int i = 0; i < type.Methods.Count; i++)
            {
                MethodDefinition m = type.Methods[i];
                if (m.Name == name && m.IsStatic == isStatic && m.Parameters.Count == paramCount)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool HasTickCall(string assemblyPath, string speedDllPath)
        {
            try
            {
                DefaultAssemblyResolver resolver = new DefaultAssemblyResolver();
                resolver.AddSearchDirectory(Path.GetDirectoryName(assemblyPath));
                resolver.AddSearchDirectory(Path.GetDirectoryName(speedDllPath));
                ReaderParameters rp = new ReaderParameters
                {
                    ReadSymbols = false,
                    InMemory = true,
                    AssemblyResolver = resolver
                };

                using (AssemblyDefinition game = AssemblyDefinition.ReadAssembly(assemblyPath, rp))
                using (AssemblyDefinition mod = AssemblyDefinition.ReadAssembly(speedDllPath, rp))
                {
                    MethodDefinition tick = FindMethod(mod.MainModule, ModEntryTypeName, ModTickMethodName);
                    TypeDefinition uim = FindType(game.MainModule, "UniversalInputManager");
                    MethodDefinition update = uim != null ? FindUpdateMethod(uim) : null;
                    if (tick == null || update == null)
                    {
                        return false;
                    }
                    MethodReference tickRef = game.MainModule.ImportReference(tick);
                    return HasCall(update, tickRef);
                }
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Finds the SpeedMod.dll to install: embedded copy first (single-file mode),
        /// then a plain file next to the executable.
        /// </summary>
        private static string ResolveRuntimeSource()
        {
            if (RuntimeSourceProvider != null)
            {
                try
                {
                    string provided = RuntimeSourceProvider();
                    if (!string.IsNullOrEmpty(provided) && File.Exists(provided))
                    {
                        return provided;
                    }
                }
                catch
                {
                    // Fall through to the on-disk copy.
                }
            }

            string beside = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ModAssemblyFile);
            if (File.Exists(beside))
            {
                return beside;
            }

            return null;
        }

        private static OpResult CheckPatchTarget(string sourceAssembly, string speedDllPath)
        {
            try
            {
                DefaultAssemblyResolver resolver = new DefaultAssemblyResolver();
                resolver.AddSearchDirectory(Path.GetDirectoryName(sourceAssembly));
                resolver.AddSearchDirectory(Path.GetDirectoryName(speedDllPath));

                ReaderParameters readParameters = new ReaderParameters
                {
                    ReadSymbols = false,
                    InMemory = true,
                    AssemblyResolver = resolver
                };

                using (AssemblyDefinition game = AssemblyDefinition.ReadAssembly(sourceAssembly, readParameters))
                using (AssemblyDefinition mod = AssemblyDefinition.ReadAssembly(speedDllPath, readParameters))
                {
                    MethodDefinition tick = FindMethod(mod.MainModule, ModEntryTypeName, ModTickMethodName);
                    if (tick == null)
                    {
                        return new OpResult(false, "SpeedMod.dll does not contain " + ModEntryTypeName + "." + ModTickMethodName + ".");
                    }

                    TypeDefinition inputManager = FindType(game.MainModule, "UniversalInputManager");
                    if (inputManager == null)
                    {
                        return new OpResult(false, "UniversalInputManager not found. This game build is not supported.");
                    }

                    MethodDefinition update = FindUpdateMethod(inputManager);
                    if (update == null)
                    {
                        return new OpResult(false, "UniversalInputManager.Update() not found. This game build is not supported.");
                    }

                    MethodReference tickRef = game.MainModule.ImportReference(tick);
                    if (HasCall(update, tickRef))
                    {
                        return new OpResult(false, "Assembly-CSharp.dll already calls SpeedMod.ModEntry.Tick().");
                    }
                }

                return new OpResult(true, null);
            }
            catch (Exception ex)
            {
                return new OpResult(false, "Could not read the game assembly: " + ex.Message);
            }
        }

        private static MethodDefinition FindUpdateMethod(TypeDefinition type)
        {
            for (int i = 0; i < type.Methods.Count; i++)
            {
                MethodDefinition m = type.Methods[i];
                if (m.Name == "Update" && !m.IsStatic && m.Parameters.Count == 0 && m.HasBody)
                {
                    return m;
                }
            }
            return null;
        }

        private static void PatchAssembly(string inputPath, string speedDllPath, string outputPath)
        {
            DefaultAssemblyResolver resolver = new DefaultAssemblyResolver();
            resolver.AddSearchDirectory(Path.GetDirectoryName(inputPath));
            resolver.AddSearchDirectory(Path.GetDirectoryName(speedDllPath));

            ReaderParameters readParameters = new ReaderParameters
            {
                ReadSymbols = false,
                InMemory = true,
                AssemblyResolver = resolver
            };

            using (AssemblyDefinition game = AssemblyDefinition.ReadAssembly(inputPath, readParameters))
            using (AssemblyDefinition mod = AssemblyDefinition.ReadAssembly(speedDllPath, readParameters))
            {
                ModuleDefinition gameModule = game.MainModule;
                ModuleDefinition modModule = mod.MainModule;

                MethodDefinition tick = FindMethod(modModule, ModEntryTypeName, ModTickMethodName);
                if (tick == null)
                {
                    throw new InvalidOperationException("SpeedMod.dll does not contain " + ModEntryTypeName + "." + ModTickMethodName + ".");
                }

                TypeDefinition inputManager = FindType(gameModule, "UniversalInputManager");
                if (inputManager == null)
                {
                    throw new InvalidOperationException("UniversalInputManager not found. This game build is not supported.");
                }

                MethodDefinition update = FindUpdateMethod(inputManager);
                if (update == null)
                {
                    throw new InvalidOperationException("UniversalInputManager.Update() not found. This game build is not supported.");
                }

                MethodReference tickRef = gameModule.ImportReference(tick);
                if (HasCall(update, tickRef))
                {
                    throw new InvalidOperationException("Assembly-CSharp.dll already calls SpeedMod.ModEntry.Tick().");
                }

                ILProcessor il = update.Body.GetILProcessor();
                Instruction first = update.Body.Instructions[0];
                il.InsertBefore(first, il.Create(OpCodes.Call, tickRef));

                game.Write(outputPath);
            }
        }

        private static bool HasCall(MethodDefinition method, MethodReference target)
        {
            for (int i = 0; i < method.Body.Instructions.Count; i++)
            {
                Instruction ins = method.Body.Instructions[i];
                if ((ins.OpCode == OpCodes.Call || ins.OpCode == OpCodes.Callvirt) && ins.Operand is MethodReference)
                {
                    MethodReference mr = (MethodReference)ins.Operand;
                    if (mr.Name == target.Name && mr.DeclaringType.FullName == target.DeclaringType.FullName)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static MethodDefinition FindMethod(ModuleDefinition module, string typeName, string methodName)
        {
            TypeDefinition type = FindType(module, typeName);
            if (type == null)
            {
                return null;
            }

            for (int i = 0; i < type.Methods.Count; i++)
            {
                if (type.Methods[i].Name == methodName && type.Methods[i].Parameters.Count == 0)
                {
                    return type.Methods[i];
                }
            }
            return null;
        }

        private static TypeDefinition FindType(ModuleDefinition module, string fullName)
        {
            for (int i = 0; i < module.Types.Count; i++)
            {
                TypeDefinition found = FindTypeRecursive(module.Types[i], fullName);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }

        private static TypeDefinition FindTypeRecursive(TypeDefinition type, string fullName)
        {
            if (type.FullName == fullName)
            {
                return type;
            }

            for (int i = 0; i < type.NestedTypes.Count; i++)
            {
                TypeDefinition found = FindTypeRecursive(type.NestedTypes[i], fullName);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }

        private static bool ContainsType(string assemblyPath, string typeName)
        {
            try
            {
                using (AssemblyDefinition asm = AssemblyDefinition.ReadAssembly(assemblyPath,
                    new ReaderParameters { ReadSymbols = false, InMemory = true }))
                {
                    return FindType(asm.MainModule, typeName) != null;
                }
            }
            catch
            {
                return false;
            }
        }

        private static bool ContainsAssemblyReference(string assemblyPath, string referenceName)
        {
            try
            {
                using (AssemblyDefinition asm = AssemblyDefinition.ReadAssembly(assemblyPath,
                    new ReaderParameters { ReadSymbols = false, InMemory = true }))
                {
                    for (int i = 0; i < asm.MainModule.AssemblyReferences.Count; i++)
                    {
                        if (string.Equals(asm.MainModule.AssemblyReferences[i].Name, referenceName, StringComparison.OrdinalIgnoreCase))
                        {
                            return true;
                        }
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        private static bool SameContent(string pathA, string pathB)
        {
            try
            {
                if (string.Equals(Path.GetFullPath(pathA), Path.GetFullPath(pathB), StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                FileInfo a = new FileInfo(pathA);
                FileInfo b = new FileInfo(pathB);
                if (!a.Exists || !b.Exists || a.Length != b.Length)
                {
                    return false;
                }

                using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create())
                {
                    byte[] hashA;
                    byte[] hashB;

                    using (FileStream stream = File.OpenRead(pathA))
                    {
                        hashA = sha.ComputeHash(stream);
                    }
                    using (FileStream stream = File.OpenRead(pathB))
                    {
                        hashB = sha.ComputeHash(stream);
                    }

                    if (hashA.Length != hashB.Length)
                    {
                        return false;
                    }
                    for (int i = 0; i < hashA.Length; i++)
                    {
                        if (hashA[i] != hashB[i])
                        {
                            return false;
                        }
                    }
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        private static SpeedConfig CreateDefaultConfig(string managedDir)
        {
            SpeedConfig config = new SpeedConfig();

            string oldConfig = Path.Combine(managedDir, OldConfigFile);
            if (File.Exists(oldConfig))
            {
                try
                {
                    SpeedConfig legacy = SpeedConfig.Load(oldConfig);
                    config.Speed = legacy.Speed;
                }
                catch
                {
                }

                try
                {
                    string text = File.ReadAllText(oldConfig);
                    Match m = Regex.Match(text, "\"MXSpeed\"\\s*:\\s*(-?[0-9]+(?:[.,][0-9]+)?)", RegexOptions.IgnoreCase);
                    if (m.Success)
                    {
                        float value;
                        string raw = m.Groups[1].Value.Replace(',', '.');
                        if (float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                        {
                            config.Speed = value;
                        }
                    }

                    Match typeScale = Regex.Match(text, "\"TypeScale\"\\s*:\\s*(true|false)", RegexOptions.IgnoreCase);
                    if (typeScale.Success)
                    {
                        config.Step = string.Equals(typeScale.Groups[1].Value, "true", StringComparison.OrdinalIgnoreCase) ? 1f : 0.5f;
                    }
                }
                catch
                {
                }
            }

            config.Clamp();
            return config;
        }

        private static void AddRegistryCandidate(List<string> candidates, RegistryKey root, string subKey)
        {
            try
            {
                using (RegistryKey key = root.OpenSubKey(subKey))
                {
                    if (key == null)
                    {
                        return;
                    }

                    string[] names = new string[] { "InstallLocation", "GamePath", "Path", "InstallPath" };
                    for (int i = 0; i < names.Length; i++)
                    {
                        object value = key.GetValue(names[i]);
                        if (value != null)
                        {
                            candidates.Add(Convert.ToString(value));
                        }
                    }
                }
            }
            catch
            {
            }
        }

        private static string[] GetFixedDriveRoots()
        {
            List<string> roots = new List<string>();
            try
            {
                DriveInfo[] drives = DriveInfo.GetDrives();
                for (int i = 0; i < drives.Length; i++)
                {
                    if (drives[i].DriveType == DriveType.Fixed && drives[i].IsReady)
                    {
                        roots.Add(drives[i].RootDirectory.FullName);
                    }
                }
            }
            catch
            {
            }
            return roots.ToArray();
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
