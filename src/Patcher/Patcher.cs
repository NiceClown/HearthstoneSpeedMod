using System;
using System.IO;
using System.Text;
using SpeedModCore;

namespace SpeedModPatcher
{
    /// <summary>
    /// Command line front end. All real work lives in SpeedModCore.InstallerCore,
    /// which is shared with the launcher.
    /// </summary>
    internal static class Program
    {
        private static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;

            try
            {
                if (args.Length == 0 || IsHelp(args[0]))
                {
                    PrintUsage();
                    return 0;
                }

                string command = args[0].ToLowerInvariant();
                if (command == "check-update")
                {
                    return CheckUpdate();
                }

                bool force = HasFlag(args, "--force");
                string explicitPath = FindPathArgument(args);

                string gamePath = InstallerCore.ResolveGamePath(explicitPath);

                if (command == "install")
                {
                    return Install(gamePath, force);
                }
                if (command == "restore" || command == "uninstall")
                {
                    return Restore(gamePath);
                }
                if (command == "status")
                {
                    return Status(gamePath);
                }
                if (command == "verify")
                {
                    return Verify(gamePath);
                }
                if (command == "recover")
                {
                    return Recover(gamePath);
                }
                if (command == "bg-update")
                {
                    return BgUpdate(gamePath);
                }

                Console.Error.WriteLine("Unknown command: " + command);
                PrintUsage();
                return 2;
            }
            catch (DirectoryNotFoundException ex)
            {
                Console.Error.WriteLine("ERROR: " + ex.Message);
                return 1;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("ERROR: " + ex.Message);
                if (ex.InnerException != null)
                {
                    Console.Error.WriteLine("       " + ex.InnerException.Message);
                }
                return 1;
            }
        }

        private static int Install(string gamePath, bool force)
        {
            Console.WriteLine("Hearthstone: " + gamePath);
            Console.WriteLine("Assembly:    " + InstallerCore.AssemblyPathFor(gamePath));

            OpResult result = InstallerCore.Install(gamePath, force, Console.WriteLine);
            if (!result.Success)
            {
                Console.Error.WriteLine();
                Console.Error.WriteLine(result.Message);
                return 1;
            }

            Console.WriteLine();
            Console.WriteLine("Config: " + InstallerCore.ConfigPathFor(gamePath));
            Console.WriteLine("Backup: " + InstallerCore.AssemblyPathFor(gamePath) + InstallerCore.BackupSuffix);
            Console.WriteLine();
            Console.WriteLine("Default hotkeys: F1 slower, F2 faster, F3 reset to minimum, F4 maximum, F5 reconnect.");
            Console.WriteLine("Launch Hearthstone normally, or use SpeedModLauncher.exe.");
            return 0;
        }

        private static int Restore(string gamePath)
        {
            Console.WriteLine("Hearthstone: " + gamePath);

            OpResult result = InstallerCore.Restore(gamePath, Console.WriteLine);
            if (!result.Success)
            {
                Console.Error.WriteLine();
                Console.Error.WriteLine(result.Message);
                return 1;
            }

            Console.WriteLine(result.Message);
            Console.WriteLine("SpeedMod.json was kept; delete it manually if you want a full cleanup.");
            return 0;
        }

        private static int Status(string gamePath)
        {
            InstallStatus s = InstallerCore.GetStatus(gamePath);

            Console.WriteLine("Hearthstone:        " + s.GamePath);
            Console.WriteLine("Assembly:           " + s.AssemblyPath);
            Console.WriteLine("Backup:             " + (s.BackupExists ? s.BackupPath : "<none>"));
            Console.WriteLine("SpeedMod runtime:   " + (s.RuntimeExists ? s.RuntimePath : "<not installed>"));
            Console.WriteLine("Runtime up-to-date: " + (s.RuntimeExists ? (s.RuntimeOutdated ? "no (update available)" : "yes") : "n/a"));
            Console.WriteLine("Config:             " + (s.ConfigExists ? s.ConfigPath : "<none>"));
            Console.WriteLine("Original UNDER mod: " + (s.OriginalModPresent ? "yes" : "no"));
            Console.WriteLine("SpeedMod patched:   " + (s.Patched ? "yes" : "no"));

            if (s.Casc != null)
            {
                if (s.Casc.Available)
                {
                    Console.WriteLine("CASC build:         " + (s.Casc.BuildName ?? "<unknown>") + " (" + s.Casc.BuildConfigKey + ")");
                    Console.WriteLine("CASC vanilla MD5:   " + s.Casc.ExpectedAssemblyMd5 +
                        " (current=" + (s.Casc.CurrentMatchesVanilla ? "match" : "modified") +
                        (s.BackupExists ? (", backup=" + (s.Casc.BackupMatchesVanilla ? "clean" : "STALE")) : "") + ")");
                    int ok = 0;
                    for (int i = 0; i < s.Casc.HookChecks.Count; i++)
                    {
                        if (s.Casc.HookChecks[i].Ok) ok++;
                    }
                    Console.WriteLine("Mod hooks:          " + ok + "/" + s.Casc.HookChecks.Count + (s.Casc.AllHooksCompatible ? " OK" : " ISSUES"));
                }
                else
                {
                    Console.WriteLine("CASC:               unavailable (" + (s.Casc.Error ?? "unknown") + ")");
                }
            }

            if (s.StaleBackup)
            {
                Console.WriteLine();
                Console.WriteLine("NOTE: a backup exists but the game file is not patched or backup is stale.");
                Console.WriteLine("      Run install again to refresh it.");
            }

            if (s.BrokenInstall)
            {
                Console.WriteLine();
                Console.WriteLine("WARNING: Assembly-CSharp.dll calls SpeedMod, but SpeedMod.dll is missing.");
                Console.WriteLine("         The game will fail to load scripts. Run install again.");
            }

            return 0;
        }

        private static int Verify(string gamePath)
        {
            InstallStatus s = InstallerCore.GetStatus(gamePath, true);
            CascDumpReport c = s.Casc;

            Console.WriteLine("Hearthstone: " + gamePath);
            if (c == null || !c.Available)
            {
                Console.Error.WriteLine("CASC error: " + (c != null ? c.Error : "unavailable"));
                return 1;
            }

            Console.WriteLine("Build name:       " + (c.BuildName ?? "<unknown>"));
            Console.WriteLine("Build config:     " + (c.BuildConfigKey ?? "<none>"));
            Console.WriteLine("CDN config:       " + (c.CdnConfigKey ?? "<none>"));
            Console.WriteLine("Expected MD5:     " + c.ExpectedAssemblyMd5 + " (" + c.ExpectedAssemblySize + " bytes)");
            Console.WriteLine("Current MD5:      " + (c.CurrentAssemblyMd5 ?? "<missing>") + (c.CurrentMatchesVanilla ? " [VANILLA]" : " [MODIFIED/PATCHED]"));
            Console.WriteLine("Backup MD5:       " + (c.BackupMd5 ?? "<none>") + (c.BackupMatchesVanilla ? " [CLEAN]" : (s.BackupExists ? " [STALE]" : "")));
            Console.WriteLine("Assembly EKey:    " + (c.AssemblyEKey ?? "<unknown>"));
            Console.WriteLine("Local CASC cache: " + (c.AvailableInLocalData ? "yes" : "no (CDN recovery available: " + (c.CanRecoverFromCdn ? "yes" : "no") + ")"));
            Console.WriteLine();
            Console.WriteLine("Hook compatibility:");
            for (int i = 0; i < c.HookChecks.Count; i++)
            {
                HookCheckItem item = c.HookChecks[i];
                Console.WriteLine("  [" + (item.Ok ? "OK" : "FAIL") + "] " + item.Name + " - " + item.Detail);
            }

            Console.WriteLine();
            Console.WriteLine("Checking Blizzard TACT online version...");
            OnlineBuildInfo online = CascTools.CheckOnlineVersion(c.BuildConfigKey, 5000);
            if (online.Success)
            {
                Console.WriteLine("Online (" + online.Region + "): " + online.LiveVersionName +
                    " (BuildConfig " + online.LiveBuildConfig + ")");
                Console.WriteLine("Local build matches live: " + (online.MatchesLocalBuild ? "yes" : "NO (update available)"));
            }
            else
            {
                Console.WriteLine("Online check skipped/failed: " + online.Error);
            }

            return c.AllHooksCompatible ? 0 : 1;
        }

        private static int Recover(string gamePath)
        {
            Console.WriteLine("Hearthstone: " + gamePath);
            int lastPrinted = -10;
            OpResult result = CascTools.RecoverVanillaAssembly(gamePath, Console.WriteLine, delegate(int pct)
            {
                if (pct == 100 || pct >= lastPrinted + 15)
                {
                    lastPrinted = pct;
                    Console.WriteLine("Progress: " + pct + "%");
                }
            });

            if (!result.Success)
            {
                Console.Error.WriteLine();
                Console.Error.WriteLine("ERROR: " + result.Message);
                return 1;
            }

            Console.WriteLine(result.Message);
            return 0;
        }

        private static int BgUpdate(string gamePath)
        {
            Console.WriteLine("Updating Hearthstone Battlegrounds database...");
            int lastPrinted = -15;
            OpResult result = BgDataCore.UpdateDatabase(gamePath, Console.WriteLine, delegate(int pct)
            {
                if (pct == 100 || pct >= lastPrinted + 20)
                {
                    lastPrinted = pct;
                    Console.WriteLine("Progress: " + pct + "%");
                }
            });

            if (!result.Success)
            {
                Console.Error.WriteLine();
                Console.Error.WriteLine("ERROR: " + result.Message);
                return 1;
            }

            Console.WriteLine(result.Message);
            return 0;
        }

        private static int CheckUpdate()
        {
            Console.WriteLine("Checking GitHub releases for SpeedMod updates...");
            UpdateCheckResult info = GitHubUpdater.CheckLatestRelease();
            if (!info.Success)
            {
                Console.Error.WriteLine("ERROR: " + info.ErrorMessage);
                return 1;
            }

            Console.WriteLine("Current version: v" + info.CurrentVersion);
            Console.WriteLine("Latest release:  " + info.TagName + " (v" + info.LatestVersion + ")");
            if (!string.IsNullOrEmpty(info.ReleaseUrl))
            {
                Console.WriteLine("Release URL:     " + info.ReleaseUrl);
            }
            if (info.UpdateAvailable)
            {
                Console.WriteLine("Status:          UPDATE AVAILABLE");
                if (!string.IsNullOrEmpty(info.DownloadUrl))
                {
                    Console.WriteLine("Launcher asset:  " + info.DownloadUrl);
                }
            }
            else
            {
                Console.WriteLine("Status:          Up to date");
            }
            return 0;
        }

        private static bool HasFlag(string[] args, string flag)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static string FindPathArgument(string[] args)
        {
            for (int i = 1; i < args.Length; i++)
            {
                if (args[i].StartsWith("--", StringComparison.Ordinal))
                {
                    continue;
                }
                return args[i];
            }
            return null;
        }

        private static bool IsHelp(string arg)
        {
            return arg == "-h" || arg == "--help" || arg == "/?" || arg == "help";
        }

        private static void PrintUsage()
        {
            Console.WriteLine("SpeedModPatcher - independent Hearthstone animation speed mod");
            Console.WriteLine();
            Console.WriteLine("Usage:");
            Console.WriteLine("  SpeedModPatcher.exe install [gamePath] [--force]");
            Console.WriteLine("  SpeedModPatcher.exe restore [gamePath]");
            Console.WriteLine("  SpeedModPatcher.exe status  [gamePath]");
            Console.WriteLine("  SpeedModPatcher.exe verify  [gamePath]");
            Console.WriteLine("  SpeedModPatcher.exe recover      [gamePath]");
            Console.WriteLine("  SpeedModPatcher.exe bg-update    [gamePath]");
            Console.WriteLine("  SpeedModPatcher.exe check-update");
            Console.WriteLine();
            Console.WriteLine("Examples:");
            Console.WriteLine("  SpeedModPatcher.exe install");
            Console.WriteLine("  SpeedModPatcher.exe verify");
            Console.WriteLine("  SpeedModPatcher.exe recover");
            Console.WriteLine("  SpeedModPatcher.exe bg-update");
            Console.WriteLine("  SpeedModPatcher.exe check-update");
            Console.WriteLine("  SpeedModPatcher.exe install \"E:\\Program Files (x86)\\Hearthstone\"");
            Console.WriteLine("  SpeedModPatcher.exe restore");
            Console.WriteLine();
            Console.WriteLine("The installer creates Assembly-CSharp.dll.speedmod.bak and can restore it.");
            Console.WriteLine("SpeedMod.json is created next to Assembly-CSharp.dll and can be edited freely.");
            Console.WriteLine();
            Console.WriteLine("For a graphical interface use SpeedModLauncher.exe.");
        }
    }
}
