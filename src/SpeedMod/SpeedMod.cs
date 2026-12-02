using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace SpeedMod
{
    [Serializable]
    public class SpeedModSettings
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
        public bool ShowPingOverlay = true;
        public string Language = "auto";
        public float OverlayX = 0.78f;
        public float OverlayY = 0.015f;
        public float BgPanelX = 0.015f;
        public float BgPanelY = 0.14f;
    }

    /// <summary>
    /// Entry point injected into UniversalInputManager.Update() by SpeedModPatcher.
    /// Independent implementation: no original author code, no license server, no registry checks.
    /// </summary>
    public static class ModEntry
    {
        private const float ReconnectCooldownSeconds = 4.0f;

        private static SpeedModSettings s_settings;
        private static bool s_initialized;
        private static string s_configPath;
        private static string s_signalPath;
        private static object s_timeScaleMgr;
        private static MethodInfo s_setMultiplier;
        private static MethodInfo s_getMultiplier;
        private static int s_checkCounter;
        private static DateTime s_configStamp;
        private static float s_lastLoggedMultiplier = -1f;
        private static float s_lastLoggedTimeScale = -1f;

        private static KeyCode s_keyDown = KeyCode.F1;
        private static KeyCode s_keyUp = KeyCode.F2;
        private static KeyCode s_keyReset = KeyCode.F3;
        private static KeyCode s_keyMax = KeyCode.F4;
        private static KeyCode s_keyReconnect = KeyCode.F5;
        private static KeyCode s_keyBgPanel = KeyCode.F6;
        private static int s_bgCheckCounter;
        private static bool s_bgReloadErrorLogged;
        private static bool s_bgTrackErrorLogged;

        private static float s_previousSpeed = 3f;
        private static float s_lastReconnectRealtime = -100f;

        private static SpeedModOverlay s_overlay;

        private static Type s_uiStatusType;
        private static MethodInfo s_uiStatusGet;
        private static MethodInfo s_uiStatusAddInfo;
        private static bool s_uiStatusSearched;

        private static Type s_uimType;
        private static MethodInfo s_uimGet;
        private static MethodInfo s_uimIsTextInputActive;
        private static bool s_uimSearched;

        public static SpeedModSettings Settings
        {
            get { return s_settings; }
        }

        public static float PreviousSpeed
        {
            get { return s_previousSpeed; }
        }

        public static void Tick()
        {
            if (!s_initialized)
            {
                Initialize();
            }

            if (s_settings == null)
            {
                return;
            }

            HandleHotkeys();

            // Check config reload, reconnect IPC signal, and TimeScale enforcement periodically.
            s_checkCounter++;
            if (s_checkCounter >= 15)
            {
                s_checkCounter = 0;
                ReloadConfigIfChanged();
                CheckReconnectSignal();
                EnforceSpeed();
                LogTimeScaleIfChanged();
                EnsureOverlay();
            }

            s_bgCheckCounter++;
            if (s_bgCheckCounter >= 30)
            {
                s_bgCheckCounter = 0;
                try
                {
                    BgDataStore.ReloadIfChanged();
                }
                catch (Exception ex)
                {
                    if (!s_bgReloadErrorLogged)
                    {
                        s_bgReloadErrorLogged = true;
                        Debug.LogWarning("[SpeedMod] BG reload failed: " + ex.Message);
                    }
                }

                try
                {
                    BgGameTracker.Update();
                }
                catch (Exception ex)
                {
                    if (!s_bgTrackErrorLogged)
                    {
                        s_bgTrackErrorLogged = true;
                        Debug.LogWarning("[SpeedMod] BG tracker failed: " + ex.Message);
                    }
                }

                try
                {
                    NetworkPingTracker.Tick(s_settings.ShowPingOverlay);
                }
                catch
                {
                }
            }
        }

        public static void StepDown()
        {
            if (s_settings != null)
            {
                ChangeSpeed(-s_settings.Step, false, 0f);
            }
        }

        public static void StepUp()
        {
            if (s_settings != null)
            {
                ChangeSpeed(s_settings.Step, false, 0f);
            }
        }

        public static void StepBy(float delta)
        {
            if (s_settings == null)
            {
                return;
            }

            float snapped = (float)(Math.Round((s_settings.Speed + delta) * 4.0) / 4.0);
            if (snapped < s_settings.MinSpeed) snapped = s_settings.MinSpeed;
            if (snapped > s_settings.MaxSpeed) snapped = s_settings.MaxSpeed;
            if (Math.Abs(snapped - s_settings.Speed) < 0.0001f)
            {
                ShowStatus("Speed: x" + FormatSpeed(snapped));
                return;
            }

            if (snapped > s_settings.MinSpeed + 0.001f)
            {
                s_previousSpeed = snapped;
            }

            ApplySpeed(snapped, true);
            SaveSettings();
        }

        public static void SetMaxSpeed()
        {
            if (s_settings != null)
            {
                ChangeSpeed(0f, true, s_settings.MaxSpeed);
            }
        }

        public static bool IsRuLanguage()
        {
            string lang = s_settings != null ? s_settings.Language : "auto";
            if (!string.IsNullOrEmpty(lang))
            {
                if (string.Equals(lang, "ru", StringComparison.OrdinalIgnoreCase)) return true;
                if (string.Equals(lang, "en", StringComparison.OrdinalIgnoreCase)) return false;
            }
            try
            {
                CultureInfo ui = CultureInfo.CurrentUICulture;
                if (ui != null && ui.TwoLetterISOLanguageName.Equals("ru", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
                CultureInfo cur = CultureInfo.CurrentCulture;
                if (cur != null && cur.TwoLetterISOLanguageName.Equals("ru", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            catch
            {
            }
            return false;
        }

        internal static string Loc(string ru, string en)
        {
            return IsRuLanguage() ? ru : en;
        }

        public static void ToggleResetSpeed()
        {
            if (s_settings == null)
            {
                return;
            }

            if (s_settings.Speed > s_settings.MinSpeed + 0.001f)
            {
                s_previousSpeed = s_settings.Speed;
                ApplySpeed(s_settings.MinSpeed, false);
                SaveSettings();
                ShowStatus("Speed: x" + FormatSpeed(s_settings.MinSpeed) +
                    " (F3 -> x" + FormatSpeed(s_previousSpeed) + ")");
            }
            else if (s_previousSpeed > s_settings.MinSpeed + 0.001f)
            {
                float target = s_previousSpeed;
                if (target > s_settings.MaxSpeed)
                {
                    target = s_settings.MaxSpeed;
                }
                ApplySpeed(target, true);
                SaveSettings();
            }
            else
            {
                ChangeSpeed(0f, true, s_settings.MinSpeed);
            }
        }

        public static void TriggerReconnectFromUi()
        {
            ReconnectToGame();
        }

        public static float GetReconnectCooldownRemaining()
        {
            float elapsed = Time.realtimeSinceStartup - s_lastReconnectRealtime;
            float rem = ReconnectCooldownSeconds - elapsed;
            return rem > 0f ? rem : 0f;
        }

        public static void SaveOverlayPosition(float normalizedX, float normalizedY)
        {
            if (s_settings == null)
            {
                return;
            }

            s_settings.OverlayX = Mathf.Clamp(normalizedX, 0f, 0.95f);
            s_settings.OverlayY = Mathf.Clamp(normalizedY, 0f, 0.95f);
            SaveSettings();
        }

        public static void SaveBgPanelPosition(float normalizedX, float normalizedY)
        {
            if (s_settings == null)
            {
                return;
            }

            s_settings.BgPanelX = Mathf.Clamp(normalizedX, 0f, 0.90f);
            s_settings.BgPanelY = Mathf.Clamp(normalizedY, 0f, 0.90f);
            SaveSettings();
        }

        private static void Initialize()
        {
            s_initialized = true;
            try
            {
                string assemblyDir = Path.GetDirectoryName(typeof(ModEntry).Assembly.Location);
                s_configPath = Path.Combine(assemblyDir, "SpeedMod.json");
                s_signalPath = Path.Combine(assemblyDir, "SpeedMod.reconnect");
                s_settings = LoadSettings(s_configPath);
                ClampSettings(s_settings);
                RefreshCachedKeys();

                if (s_settings.Speed > s_settings.MinSpeed + 0.001f)
                {
                    s_previousSpeed = s_settings.Speed;
                }

                try
                {
                    BgDataStore.Initialize(assemblyDir);
                }
                catch (Exception bgEx)
                {
                    Debug.LogWarning("[SpeedMod] BG init failed: " + bgEx.Message);
                }
                ResolveTimeScaleManager();
                ApplySpeed(s_settings.Speed, false);
                s_configStamp = GetConfigStamp();
                EnsureOverlay();
                Debug.Log("[SpeedMod] Initialized. speed=" + FormatSpeed(s_settings.Speed) +
                          ", keys=" + FormatKeysSummary() + ", config=" + s_configPath);
            }
            catch (Exception ex)
            {
                Debug.LogError("[SpeedMod] Initialization failed: " + ex);
            }
        }

        private static void EnsureOverlay()
        {
            if (s_settings == null || (!s_settings.ShowOverlay && !s_settings.ShowBgHelper && !s_settings.ShowPingOverlay))
            {
                return;
            }

            if (s_overlay != null)
            {
                return;
            }

            try
            {
                GameObject host = new GameObject("SpeedModOverlayHost");
                UnityEngine.Object.DontDestroyOnLoad(host);
                host.hideFlags = HideFlags.HideAndDontSave;
                s_overlay = host.AddComponent<SpeedModOverlay>();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[SpeedMod] Could not create overlay: " + ex.Message);
            }
        }

        private static DateTime GetConfigStamp()
        {
            try
            {
                return File.Exists(s_configPath) ? File.GetLastWriteTimeUtc(s_configPath) : DateTime.MinValue;
            }
            catch
            {
                return DateTime.MinValue;
            }
        }

        /// <summary>
        /// Lets the user edit SpeedMod.json while the game is running.
        /// </summary>
        private static void ReloadConfigIfChanged()
        {
            DateTime stamp = GetConfigStamp();
            if (stamp == s_configStamp)
            {
                return;
            }

            s_configStamp = stamp;
            if (stamp == DateTime.MinValue)
            {
                return;
            }

            SpeedModSettings reloaded = LoadSettings(s_configPath);
            if (reloaded == null)
            {
                return;
            }

            ClampSettings(reloaded);

            bool speedChanged = Math.Abs(reloaded.Speed - s_settings.Speed) > 0.0001f;
            s_settings = reloaded;
            RefreshCachedKeys();

            if (s_settings.Speed > s_settings.MinSpeed + 0.001f)
            {
                s_previousSpeed = s_settings.Speed;
            }

            if (speedChanged)
            {
                ApplySpeed(s_settings.Speed, true);
            }

            Debug.Log("[SpeedMod] Config reloaded from disk. speed=" + FormatSpeed(s_settings.Speed) +
                      ", keys=" + FormatKeysSummary());
        }

        private static string FormatKeysSummary()
        {
            return s_keyDown.ToString() + "/" + s_keyUp.ToString() + "/" + s_keyReset.ToString() + "/" + s_keyMax.ToString() + "/" + s_keyReconnect.ToString() + "/" + s_keyBgPanel.ToString();
        }

        private static void CheckReconnectSignal()
        {
            if (string.IsNullOrEmpty(s_signalPath) || !File.Exists(s_signalPath))
            {
                return;
            }

            try
            {
                string raw = File.ReadAllText(s_signalPath).Trim();
                File.Delete(s_signalPath);

                long ticks;
                if (long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out ticks))
                {
                    TimeSpan age = DateTime.UtcNow - new DateTime(ticks, DateTimeKind.Utc);
                    if (age.TotalSeconds <= 15.0 && age.TotalSeconds >= -5.0)
                    {
                        ReconnectToGame();
                    }
                }
                else
                {
                    ReconnectToGame();
                }
            }
            catch
            {
            }
        }

        private static void LogTimeScaleIfChanged()
        {
            if (s_timeScaleMgr == null || s_getMultiplier == null)
            {
                return;
            }

            try
            {
                object current = s_getMultiplier.Invoke(s_timeScaleMgr, null);
                float multiplier = (current is float) ? (float)current : -1f;

                if (Math.Abs(multiplier - s_lastLoggedMultiplier) > 0.001f ||
                    Math.Abs(Time.timeScale - s_lastLoggedTimeScale) > 0.001f)
                {
                    s_lastLoggedMultiplier = multiplier;
                    s_lastLoggedTimeScale = Time.timeScale;
                    Debug.Log("[SpeedMod] multiplier=" + multiplier.ToString("0.##") +
                              ", timeScale=" + Time.timeScale.ToString("0.##"));
                }
            }
            catch
            {
            }
        }

        private static SpeedModSettings LoadSettings(string path)
        {
            SpeedModSettings result = null;
            string json = null;

            try
            {
                if (File.Exists(path))
                {
                    json = File.ReadAllText(path);
                    if (!string.IsNullOrEmpty(json))
                    {
                        result = JsonUtility.FromJson<SpeedModSettings>(json);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[SpeedMod] Could not read config, using defaults: " + ex.Message);
            }

            if (result == null)
            {
                result = new SpeedModSettings();
                try
                {
                    File.WriteAllText(path, JsonUtility.ToJson(result, true));
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[SpeedMod] Could not create config: " + ex.Message);
                }
            }
            else if (!string.IsNullOrEmpty(json))
            {
                // Preserve defaults for fields absent from older SpeedMod.json files.
                if (json.IndexOf("\"ShowOverlay\"", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    result.ShowOverlay = true;
                    result.OverlayX = 0.78f;
                    result.OverlayY = 0.015f;
                }
                if (json.IndexOf("\"KeyReconnect\"", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    result.KeyReconnect = "F5";
                }
                if (json.IndexOf("\"ShowBgHelper\"", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    result.ShowBgHelper = true;
                    result.KeyBgPanel = "F6";
                    result.BgPanelX = 0.015f;
                    result.BgPanelY = 0.14f;
                }
                if (json.IndexOf("\"Language\"", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    result.Language = "auto";
                }
            }

            return result;
        }

        private static void SaveSettings()
        {
            if (s_settings == null || string.IsNullOrEmpty(s_configPath))
            {
                return;
            }

            try
            {
                File.WriteAllText(s_configPath, JsonUtility.ToJson(s_settings, true));
                s_configStamp = GetConfigStamp();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[SpeedMod] Could not save config: " + ex.Message);
            }
        }

        private static void ClampSettings(SpeedModSettings s)
        {
            if (s.MinSpeed < 0.1f) s.MinSpeed = 0.1f;
            if (s.MaxSpeed < s.MinSpeed) s.MaxSpeed = s.MinSpeed;
            if (s.MaxSpeed > 10f) s.MaxSpeed = 10f;
            if (s.Step <= 0f) s.Step = 1f;

            if (s.Speed < s.MinSpeed) s.Speed = s.MinSpeed;
            if (s.Speed > s.MaxSpeed) s.Speed = s.MaxSpeed;

            if (s.OverlayOpacity < 0.35f) s.OverlayOpacity = 0.35f;
            if (s.OverlayOpacity > 1.0f) s.OverlayOpacity = 1.0f;
            if (s.OverlayScale < 0.75f) s.OverlayScale = 0.75f;
            if (s.OverlayScale > 1.40f) s.OverlayScale = 1.40f;

            if (s.OverlayX < 0f) s.OverlayX = 0f;
            if (s.OverlayX > 0.95f) s.OverlayX = 0.95f;
            if (s.OverlayY < 0f) s.OverlayY = 0f;
            if (s.OverlayY > 0.95f) s.OverlayY = 0.95f;
            if (s.BgPanelX < 0f) s.BgPanelX = 0f;
            if (s.BgPanelX > 0.90f) s.BgPanelX = 0.90f;
            if (s.BgPanelY < 0f) s.BgPanelY = 0f;
            if (s.BgPanelY > 0.90f) s.BgPanelY = 0.90f;
        }

        private static void RefreshCachedKeys()
        {
            if (s_settings == null)
            {
                return;
            }

            s_keyDown = ParseKey(s_settings.KeySpeedDown, KeyCode.F1);
            s_keyUp = ParseKey(s_settings.KeySpeedUp, KeyCode.F2);
            s_keyReset = ParseKey(s_settings.KeyReset, KeyCode.F3);
            s_keyMax = ParseKey(s_settings.KeyMax, KeyCode.F4);
            s_keyReconnect = ParseKey(s_settings.KeyReconnect, KeyCode.F5);
            s_keyBgPanel = ParseKey(s_settings.KeyBgPanel, KeyCode.F6);
        }

        private static void ResolveTimeScaleManager()
        {
            Type mgrType = null;

            try
            {
                mgrType = Type.GetType("Blizzard.T5.Core.Time.TimeScaleMgr, Blizzard.T5.Core");
            }
            catch
            {
            }

            if (mgrType == null)
            {
                try
                {
                    Assembly asm = Assembly.Load("Blizzard.T5.Core");
                    if (asm != null)
                    {
                        mgrType = asm.GetType("Blizzard.T5.Core.Time.TimeScaleMgr");
                    }
                }
                catch
                {
                }
            }

            if (mgrType == null)
            {
                mgrType = FindTypeInGameAssemblies("Blizzard.T5.Core.Time.TimeScaleMgr");
            }

            if (mgrType == null)
            {
                Debug.LogError("[SpeedMod] Blizzard.T5.Core.Time.TimeScaleMgr not found.");
                return;
            }

            try
            {
                MethodInfo get = mgrType.GetMethod("Get", BindingFlags.Public | BindingFlags.Static);
                if (get != null)
                {
                    s_timeScaleMgr = get.Invoke(null, null);
                }

                s_setMultiplier = mgrType.GetMethod("SetTimeScaleMultiplier", new Type[] { typeof(float) });
                s_getMultiplier = mgrType.GetMethod("GetTimeScaleMultiplier", Type.EmptyTypes);
                if (s_setMultiplier == null)
                {
                    Debug.LogError("[SpeedMod] TimeScaleMgr.SetTimeScaleMultiplier not found.");
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("[SpeedMod] Could not bind TimeScaleMgr: " + ex);
            }
        }

        private static void EnforceSpeed()
        {
            if (s_timeScaleMgr == null || s_setMultiplier == null || s_getMultiplier == null)
            {
                return;
            }

            try
            {
                object current = s_getMultiplier.Invoke(s_timeScaleMgr, null);
                if (!(current is float))
                {
                    return;
                }

                float value = (float)current;
                if (value < s_settings.Speed - 0.001f)
                {
                    s_setMultiplier.Invoke(s_timeScaleMgr, new object[] { s_settings.Speed });
                }
            }
            catch
            {
            }
        }

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        private static bool IsModifierHeld()
        {
            try
            {
                // High bit (0x8000) reflects real-time physical OS key state; never gets stuck after Alt+Tab / Alt+Shift.
                const int VK_CONTROL = 0x11;
                const int VK_MENU = 0x12; // Alt
                return (GetAsyncKeyState(VK_MENU) & 0x8000) != 0 ||
                       (GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0;
            }
            catch
            {
                return false;
            }
        }

        private static void HandleHotkeys()
        {
            if (IsHotkeyPressed(s_keyDown))
            {
                ChangeSpeed(-s_settings.Step, false, 0f);
            }

            if (IsHotkeyPressed(s_keyUp))
            {
                ChangeSpeed(s_settings.Step, false, 0f);
            }

            if (IsHotkeyPressed(s_keyReset))
            {
                ToggleResetSpeed();
            }

            if (IsHotkeyPressed(s_keyMax))
            {
                ChangeSpeed(0f, true, s_settings.MaxSpeed);
            }

            if (IsHotkeyPressed(s_keyReconnect))
            {
                ReconnectToGame();
            }

            if (s_settings.ShowBgHelper && IsHotkeyPressed(s_keyBgPanel))
            {
                BgOverlayDrawer.ToggleOpen();
            }
        }

        private static bool IsHotkeyPressed(KeyCode key)
        {
            if (key == KeyCode.None || !Input.GetKeyDown(key))
            {
                return false;
            }

            if (IsModifierHeld())
            {
                return false;
            }

            if (!IsFunctionKey(key) && IsGameTextInputActive())
            {
                return false;
            }

            return true;
        }

        private static bool IsFunctionKey(KeyCode key)
        {
            return key >= KeyCode.F1 && key <= KeyCode.F15;
        }

        private static bool IsGameTextInputActive()
        {
            try
            {
                if (!s_uimSearched)
                {
                    s_uimSearched = true;
                    s_uimType = FindTypeInGameAssemblies("UniversalInputManager");
                    if (s_uimType != null)
                    {
                        s_uimGet = s_uimType.GetMethod("Get", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
                        s_uimIsTextInputActive = s_uimType.GetMethod("IsTextInputActive", Type.EmptyTypes);
                    }
                }

                if (s_uimGet == null || s_uimIsTextInputActive == null)
                {
                    return false;
                }

                object inst = s_uimGet.Invoke(null, null);
                if (inst == null)
                {
                    return false;
                }

                object active = s_uimIsTextInputActive.Invoke(inst, null);
                return active is bool && (bool)active;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Simulates a lost game-server connection so the game reconnects by itself.
        /// Same entry point the original mod used: Network.SimulateUncleanDisconnectFromGameServer().
        /// </summary>
        private static void ReconnectToGame()
        {
            float remaining = GetReconnectCooldownRemaining();
            if (remaining > 0f)
            {
                ShowStatus("Reconnect: wait " + remaining.ToString("0.0") + "s");
                return;
            }

            try
            {
                Type networkType = FindTypeInGameAssemblies("Network");
                if (networkType == null)
                {
                    ShowStatus("Reconnect: Network not found");
                    return;
                }

                MethodInfo get = networkType.GetMethod("Get", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
                object network = (get == null) ? null : get.Invoke(null, null);
                if (network == null)
                {
                    ShowStatus("Reconnect: not in game");
                    return;
                }

                MethodInfo isConnected = networkType.GetMethod("IsConnectedToGameServer", Type.EmptyTypes);
                if (isConnected != null)
                {
                    object connected = isConnected.Invoke(network, null);
                    if (connected is bool && !(bool)connected)
                    {
                        if (TryResumeReconnect())
                        {
                            s_lastReconnectRealtime = Time.realtimeSinceStartup;
                            return;
                        }

                        ShowStatus("Reconnect: no active game");
                        return;
                    }
                }

                MethodInfo simulate = networkType.GetMethod("SimulateUncleanDisconnectFromGameServer", Type.EmptyTypes);
                if (simulate == null)
                {
                    ShowStatus("Reconnect: unavailable");
                    return;
                }

                BgGameTracker.NotifyReconnectRequested();
                simulate.Invoke(network, null);
                s_lastReconnectRealtime = Time.realtimeSinceStartup;
                ShowStatus("Reconnecting...");
                Debug.Log("[SpeedMod] Reconnect triggered via Network.SimulateUncleanDisconnectFromGameServer().");
            }
            catch (Exception ex)
            {
                ShowStatus("Reconnect failed");
                Debug.LogError("[SpeedMod] Reconnect failed: " + ex);
            }
        }

        private static bool TryResumeReconnect()
        {
            try
            {
                Type mgrType = FindTypeInGameAssemblies("ReconnectMgr");
                if (mgrType == null)
                {
                    return false;
                }

                MethodInfo get = mgrType.GetMethod("Get", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
                object mgr = (get == null) ? null : get.Invoke(null, null);
                if (mgr == null)
                {
                    return false;
                }

                MethodInfo reconnect = mgrType.GetMethod("ReconnectToGameFromGameplay", Type.EmptyTypes);
                if (reconnect == null)
                {
                    return false;
                }

                object result = reconnect.Invoke(mgr, null);
                if (result is bool && (bool)result)
                {
                    ShowStatus("Reconnecting...");
                    return true;
                }
            }
            catch
            {
            }

            return false;
        }

        private static Type FindTypeInGameAssemblies(string typeName)
        {
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Type found = assemblies[i].GetType(typeName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private static void ChangeSpeed(float delta, bool absolute, float value)
        {
            float next = absolute ? value : s_settings.Speed + delta;

            if (next < s_settings.MinSpeed) next = s_settings.MinSpeed;
            if (next > s_settings.MaxSpeed) next = s_settings.MaxSpeed;

            if (!absolute && Math.Abs(next - s_settings.Speed) < 0.0001f)
            {
                ShowStatus("Speed: x" + FormatSpeed(next));
                return;
            }

            if (next > s_settings.MinSpeed + 0.001f)
            {
                s_previousSpeed = next;
            }

            ApplySpeed(next, true);
            SaveSettings();
        }

        private static void ApplySpeed(float speed, bool showStatus)
        {
            s_settings.Speed = speed;

            if (s_timeScaleMgr != null && s_setMultiplier != null)
            {
                try
                {
                    s_setMultiplier.Invoke(s_timeScaleMgr, new object[] { speed });
                }
                catch (Exception ex)
                {
                    Debug.LogError("[SpeedMod] Could not apply speed: " + ex);
                }
            }
            else
            {
                ResolveTimeScaleManager();
                if (s_timeScaleMgr != null && s_setMultiplier != null)
                {
                    try
                    {
                        s_setMultiplier.Invoke(s_timeScaleMgr, new object[] { speed });
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError("[SpeedMod] Could not apply speed: " + ex);
                    }
                }
            }

            if (showStatus)
            {
                ShowStatus("Speed: x" + FormatSpeed(speed));
            }
        }

        internal static string FormatSpeed(float speed)
        {
            return speed.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private static KeyCode ParseKey(string value, KeyCode fallback)
        {
            if (string.IsNullOrEmpty(value))
            {
                return fallback;
            }

            if (string.Equals(value, "None", StringComparison.OrdinalIgnoreCase))
            {
                return KeyCode.None;
            }

            try
            {
                return (KeyCode)Enum.Parse(typeof(KeyCode), value, true);
            }
            catch
            {
                return fallback;
            }
        }

        private static void ShowStatus(string message)
        {
            if (s_settings != null && !s_settings.ShowStatus)
            {
                return;
            }

            try
            {
                if (!s_uiStatusSearched)
                {
                    s_uiStatusSearched = true;
                    s_uiStatusType = FindTypeInGameAssemblies("UIStatus");
                    if (s_uiStatusType != null)
                    {
                        s_uiStatusGet = s_uiStatusType.GetMethod("Get", BindingFlags.Public | BindingFlags.Static);
                        s_uiStatusAddInfo = s_uiStatusType.GetMethod("AddInfo", new Type[] { typeof(string), typeof(float) });
                    }
                }

                if (s_uiStatusGet == null || s_uiStatusAddInfo == null)
                {
                    return;
                }

                object instance = s_uiStatusGet.Invoke(null, null);
                if (instance == null)
                {
                    return;
                }

                s_uiStatusAddInfo.Invoke(instance, new object[] { message, 1f });
            }
            catch
            {
            }
        }
    }

    /// <summary>
    /// Compact draggable Hearthstone-themed IMGUI overlay with '-', speed pill, '+', and 'Reconnect'.
    /// Controlled via ShowOverlay in SpeedMod.json without extra IL hooks.
    /// </summary>
    public sealed class SpeedModOverlay : MonoBehaviour
    {
        private Texture2D m_barTex;
        private Texture2D m_btnNormal;
        private Texture2D m_btnHover;
        private Texture2D m_btnDown;
        private Texture2D m_btnDisabled;
        private Texture2D m_btnBlueNormal;
        private Texture2D m_btnBlueHover;
        private Texture2D m_btnBlueDown;
        private Texture2D m_btnAmber;
        private Texture2D m_tooltipTex;

        private Texture2D m_iconMinus;
        private Texture2D m_iconPlus;
        private Texture2D m_iconReconnect;
        private Texture2D m_iconGrip;
        private Texture2D m_dividerTex;

        private GUIStyle m_speedStyle;
        private GUIStyle m_tipStyle;

        private bool m_mouseDown;
        private bool m_dragging;
        private Vector2 m_pressPos;
        private Vector2 m_dragOffset;
        private float m_alpha = 0.80f;
        private float m_lastRealtime;

        private void OnGUI()
        {
            SpeedModSettings settings = ModEntry.Settings;
            if (settings == null)
            {
                return;
            }

            float scale = Mathf.Clamp(Screen.height / 1080f, 0.85f, 1.75f);
            float pillScale = scale * Mathf.Clamp(settings.OverlayScale, 0.75f, 1.40f);
            Rect pillRect = Rect.zero;
            if (settings.ShowOverlay)
            {
                pillRect = DrawSpeedPill(pillScale, settings);
            }

            if (settings.ShowPingOverlay && NetworkPingTracker.HasLiveStatus)
            {
                DrawPingPill(pillScale, settings, pillRect);
            }

            if (settings.ShowBgHelper)
            {
                BgOverlayDrawer.Draw(scale, settings);
            }
        }

        private Rect DrawSpeedPill(float scale, SpeedModSettings settings)
        {
            EnsureAssets();

            float now = Time.realtimeSinceStartup;
            float dt = m_lastRealtime > 0f ? Mathf.Clamp(now - m_lastRealtime, 0f, 0.1f) : 0.016f;
            m_lastRealtime = now;

            bool showBgBtn = settings.ShowBgHelper;
            float barW = Mathf.Round((showBgBtn ? 292f : 254f) * scale);
            float barH = Mathf.Round(34f * scale);

            float maxX = Mathf.Max(4f, Screen.width - barW - 4f);
            float maxY = Mathf.Max(4f, Screen.height - barH - 4f);
            float posX = Mathf.Clamp(settings.OverlayX * Screen.width, 4f, maxX);
            float posY = Mathf.Clamp(settings.OverlayY * Screen.height, 4f, maxY);

            Rect barRect = new Rect(posX, posY, barW, barH);

            float padX = Mathf.Round(6f * scale);
            float btnH = Mathf.Round(24f * scale);
            float btnY = posY + Mathf.Round((barH - btnH) * 0.5f);
            float gap = Mathf.Round(4f * scale);

            float gripW = Mathf.Round(12f * scale);
            float stepW = Mathf.Round(28f * scale);
            float speedW = Mathf.Round(52f * scale);
            float maxBtnW = Mathf.Round(38f * scale);
            float divW = Mathf.Round(1f * scale);
            float recW = Mathf.Round(34f * scale);
            float bgW = Mathf.Round(34f * scale);

            float curX = posX + padX;
            Rect gripRect = new Rect(curX, btnY, gripW, btnH);
            curX += gripW + Mathf.Round(2f * scale);
            Rect minusRect = new Rect(curX, btnY, stepW, btnH);
            curX += stepW + gap;
            Rect speedRect = new Rect(curX, btnY, speedW, btnH);
            curX += speedW + gap;
            Rect plusRect = new Rect(curX, btnY, stepW, btnH);
            curX += stepW + gap;
            Rect maxRect = new Rect(curX, btnY, maxBtnW, btnH);
            curX += maxBtnW + Mathf.Round(6f * scale);
            Rect divRect = new Rect(curX, posY + Mathf.Round(7f * scale), divW, barH - Mathf.Round(14f * scale));
            curX += divW + Mathf.Round(6f * scale);
            Rect recRect = new Rect(curX, btnY, recW, btnH);
            curX += recW + gap;
            Rect bgRect = new Rect(curX, btnY, bgW, btnH);

            Event e = Event.current;
            Vector2 mouse = e != null ? e.mousePosition : Vector2.zero;
            bool overBar = barRect.Contains(mouse) || m_dragging;
            bool lockPos = settings.LockOverlayPosition;

            float baseAlpha = Mathf.Clamp(settings.OverlayOpacity, 0.35f, 1.0f);
            float targetAlpha = overBar ? baseAlpha : Mathf.Clamp(baseAlpha * 0.85f, 0.30f, 1.0f);
            m_alpha = Mathf.MoveTowards(m_alpha, targetAlpha, dt * 4.5f);

            // Handle mouse wheel (±0.25) and drag vs click explicitly so dragging never triggers buttons.
            if (e != null)
            {
                if (e.type == EventType.ScrollWheel && !m_dragging && barRect.Contains(mouse))
                {
                    if (e.delta.y < -0.01f)
                    {
                        ModEntry.StepBy(0.25f);
                        e.Use();
                    }
                    else if (e.delta.y > 0.01f)
                    {
                        ModEntry.StepBy(-0.25f);
                        e.Use();
                    }
                }
                else if (e.type == EventType.MouseDown && e.button == 0 && barRect.Contains(mouse))
                {
                    m_mouseDown = true;
                    m_dragging = false;
                    m_pressPos = mouse;
                    m_dragOffset = new Vector2(mouse.x - posX, mouse.y - posY);
                    e.Use();
                }
                else if (e.type == EventType.MouseDrag && m_mouseDown)
                {
                    if (!lockPos && !m_dragging && (mouse - m_pressPos).sqrMagnitude > 25f)
                    {
                        m_dragging = true;
                    }
                    if (!lockPos && m_dragging)
                    {
                        float nx = Mathf.Clamp(mouse.x - m_dragOffset.x, 4f, maxX);
                        float ny = Mathf.Clamp(mouse.y - m_dragOffset.y, 4f, maxY);
                        settings.OverlayX = Screen.width > 0 ? nx / Screen.width : settings.OverlayX;
                        settings.OverlayY = Screen.height > 0 ? ny / Screen.height : settings.OverlayY;
                        e.Use();
                    }
                }
                else if (e.type == EventType.MouseUp && e.button == 0 && m_mouseDown)
                {
                    bool wasDragging = m_dragging;
                    m_mouseDown = false;
                    m_dragging = false;

                    if (wasDragging)
                    {
                        ModEntry.SaveOverlayPosition(settings.OverlayX, settings.OverlayY);
                    }
                    else if (minusRect.Contains(mouse))
                    {
                        ModEntry.StepDown();
                    }
                    else if (plusRect.Contains(mouse))
                    {
                        ModEntry.StepUp();
                    }
                    else if (maxRect.Contains(mouse))
                    {
                        ModEntry.SetMaxSpeed();
                    }
                    else if (speedRect.Contains(mouse))
                    {
                        ModEntry.ToggleResetSpeed();
                    }
                    else if (recRect.Contains(mouse))
                    {
                        ModEntry.TriggerReconnectFromUi();
                    }
                    else if (showBgBtn && bgRect.Contains(mouse))
                    {
                        BgOverlayDrawer.ToggleOpen();
                    }
                    e.Use();
                }
            }

            GUI.depth = -1000;
            Color prevColor = GUI.color;
            try
            {
                GUI.color = new Color(1f, 1f, 1f, m_alpha);
                GUI.DrawTexture(barRect, m_barTex, ScaleMode.StretchToFill, true);

                // Grip dots (dimmer when position is locked)
                GUI.color = lockPos
                    ? new Color(0.55f, 0.50f, 0.44f, m_alpha * 0.35f)
                    : new Color(0.84f, 0.72f, 0.48f, m_alpha * 0.78f);
                DrawCenteredIcon(gripRect, m_iconGrip, Mathf.Round(12f * scale));

                // Minus button
                bool canDec = settings.Speed > settings.MinSpeed + 0.001f;
                DrawStepButton(minusRect, m_iconMinus, canDec, m_mouseDown && !m_dragging, mouse, scale);

                // Speed readout badge
                bool hoverSpeed = !m_dragging && speedRect.Contains(mouse);
                m_speedStyle.fontSize = Mathf.RoundToInt(13f * scale);
                m_speedStyle.normal.textColor = settings.Speed > settings.MinSpeed + 0.001f
                    ? (hoverSpeed ? new Color(1f, 0.90f, 0.62f, m_alpha) : new Color(0.95f, 0.80f, 0.46f, m_alpha))
                    : (hoverSpeed ? new Color(0.95f, 0.92f, 0.88f, m_alpha) : new Color(0.68f, 0.63f, 0.56f, m_alpha));
                GUI.color = new Color(1f, 1f, 1f, m_alpha);
                if (hoverSpeed)
                {
                    GUI.DrawTexture(speedRect, m_btnHover, ScaleMode.StretchToFill, true);
                }
                GUI.Label(speedRect, "x" + ModEntry.FormatSpeed(settings.Speed), m_speedStyle);

                // Plus button
                bool canInc = settings.Speed < settings.MaxSpeed - 0.001f;
                DrawStepButton(plusRect, m_iconPlus, canInc, m_mouseDown && !m_dragging, mouse, scale);

                // MAX speed button
                bool atMax = settings.Speed >= settings.MaxSpeed - 0.001f;
                bool maxHovered = !m_dragging && maxRect.Contains(mouse);
                Texture2D maxBg = atMax ? m_btnAmber : (maxHovered ? m_btnHover : m_btnNormal);
                GUI.color = new Color(1f, 1f, 1f, m_alpha);
                GUI.DrawTexture(maxRect, maxBg, ScaleMode.StretchToFill, true);
                m_speedStyle.fontSize = Mathf.RoundToInt(10.5f * scale);
                m_speedStyle.normal.textColor = atMax
                    ? new Color(1f, 0.92f, 0.62f, m_alpha)
                    : (maxHovered ? Color.white : new Color(0.90f, 0.78f, 0.52f, m_alpha));
                GUI.Label(maxRect, "MAX", m_speedStyle);

                // Subtle vertical divider
                GUI.color = new Color(1f, 1f, 1f, m_alpha * 0.45f);
                GUI.DrawTexture(divRect, m_dividerTex);

                // Reconnect button
                float cd = ModEntry.GetReconnectCooldownRemaining();
                bool recHovered = !m_dragging && recRect.Contains(mouse);
                bool recPressed = recHovered && m_mouseDown && !m_dragging;
                Texture2D recBg = cd > 0f ? m_btnAmber : (recPressed ? m_btnBlueDown : (recHovered ? m_btnBlueHover : m_btnBlueNormal));
                GUI.color = new Color(1f, 1f, 1f, m_alpha);
                GUI.DrawTexture(recRect, recBg, ScaleMode.StretchToFill, true);
                GUI.color = cd > 0f ? new Color(1f, 0.93f, 0.76f, m_alpha) : new Color(1f, 1f, 1f, m_alpha);
                DrawCenteredIcon(recRect, m_iconReconnect, Mathf.Round(15f * scale));

                if (showBgBtn)
                {
                    bool bgHovered = !m_dragging && bgRect.Contains(mouse);
                    bool bgActive = BgOverlayDrawer.IsOpen;
                    Texture2D bgTex = bgActive ? m_btnAmber : (bgHovered ? m_btnHover : m_btnNormal);
                    GUI.color = new Color(1f, 1f, 1f, m_alpha);
                    GUI.DrawTexture(bgRect, bgTex, ScaleMode.StretchToFill, true);
                    m_speedStyle.fontSize = Mathf.RoundToInt(11f * scale);
                    m_speedStyle.normal.textColor = bgActive
                        ? new Color(1f, 0.92f, 0.62f, m_alpha)
                        : (bgHovered ? Color.white : new Color(0.90f, 0.78f, 0.52f, m_alpha));
                    GUI.Label(bgRect, "BG", m_speedStyle);
                }

                // Mini hover tooltip
                if (!m_dragging && overBar)
                {
                    string tip = null;
                    if (minusRect.Contains(mouse)) tip = ModEntry.Loc("Медленнее (−шаг, колёсико −0.25)", "Slower (−step, wheel −0.25)");
                    else if (plusRect.Contains(mouse)) tip = ModEntry.Loc("Быстрее (+шаг, колёсико +0.25)", "Faster (+step, wheel +0.25)");
                    else if (maxRect.Contains(mouse)) tip = ModEntry.Loc("Максимум (x", "Max speed (x") + ModEntry.FormatSpeed(settings.MaxSpeed) + ")";
                    else if (speedRect.Contains(mouse)) tip = ModEntry.Loc("Сброс x1 / возврат · колёсико ±0.25", "Reset x1 / toggle · wheel ±0.25");
                    else if (recRect.Contains(mouse)) tip = cd > 0f
                        ? (ModEntry.Loc("Подождите ", "Wait ") + cd.ToString("0.0") + ModEntry.Loc(" с", "s"))
                        : ModEntry.Loc("Переподключиться к матчу", "Reconnect to match");
                    else if (showBgBtn && bgRect.Contains(mouse)) tip = ModEntry.Loc("Помощник БГ (F6)", "BG Helper (F6)");
                    else if (gripRect.Contains(mouse)) tip = lockPos
                        ? ModEntry.Loc("Позиция закреплена в лаунчере", "Position locked in Launcher")
                        : ModEntry.Loc("Перетащить панель", "Drag panel");

                    if (tip != null)
                    {
                        DrawTooltip(barRect, tip, scale);
                    }
                }
            }
            finally
            {
                GUI.color = prevColor;
            }
            return barRect;
        }

        private void DrawPingPill(float scale, SpeedModSettings settings, Rect barRect)
        {
            EnsureAssets();

            string text = NetworkPingTracker.FormatDisplayText();
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            m_tipStyle.fontSize = Mathf.RoundToInt(10.5f * scale);
            Vector2 sz = m_tipStyle.CalcSize(new GUIContent(text));
            float w = Math.Max(Mathf.Round(96f * scale), sz.x + Mathf.Round(18f * scale));
            float h = Mathf.Round(20f * scale);

            float x;
            float y;
            if (barRect.width > 1f)
            {
                x = Mathf.Clamp(barRect.xMax - w, 4f, Math.Max(4f, Screen.width - w - 4f));
                y = (barRect.yMax + h + 6f < Screen.height) ? (barRect.yMax + Mathf.Round(4f * scale)) : (barRect.y - h - Mathf.Round(4f * scale));
            }
            else
            {
                x = Mathf.Clamp(settings.OverlayX * Screen.width, 4f, Math.Max(4f, Screen.width - w - 4f));
                y = Mathf.Clamp(settings.OverlayY * Screen.height, 4f, Math.Max(4f, Screen.height - h - 4f));
            }

            float alpha = Mathf.Clamp(settings.OverlayOpacity * 0.92f, 0.35f, 1.0f);
            int ms = NetworkPingTracker.LastPingMs;
            int failPct = NetworkPingTracker.FailedPercent;
            Color txtCol;
            if (ms < 0 || failPct >= 40)
            {
                txtCol = new Color(0.94f, 0.42f, 0.44f, alpha);
            }
            else if (ms >= 140 || failPct > 0)
            {
                txtCol = new Color(0.96f, 0.46f, 0.44f, alpha);
            }
            else if (ms >= 75)
            {
                txtCol = new Color(0.96f, 0.78f, 0.34f, alpha);
            }
            else
            {
                txtCol = new Color(0.36f, 0.86f, 0.62f, alpha);
            }

            GUI.depth = -1001;
            Color prev = GUI.color;
            try
            {
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUI.DrawTexture(new Rect(x, y, w, h), m_tooltipTex, ScaleMode.StretchToFill, true);
                m_tipStyle.normal.textColor = txtCol;
                GUI.Label(new Rect(x, y, w, h), text, m_tipStyle);
            }
            finally
            {
                GUI.color = prev;
            }
        }

        private void DrawStepButton(Rect rect, Texture2D icon, bool enabled, bool pressed, Vector2 mouse, float scale)
        {
            bool hovered = enabled && !m_dragging && rect.Contains(mouse);
            Texture2D bg = !enabled ? m_btnDisabled : (pressed && hovered ? m_btnDown : (hovered ? m_btnHover : m_btnNormal));
            GUI.color = new Color(1f, 1f, 1f, m_alpha);
            GUI.DrawTexture(rect, bg, ScaleMode.StretchToFill, true);

            GUI.color = enabled
                ? new Color(0.95f, 0.97f, 1f, m_alpha)
                : new Color(0.45f, 0.50f, 0.60f, m_alpha * 0.7f);
            DrawCenteredIcon(rect, icon, Mathf.Round(14f * scale));
        }

        private void DrawCenteredIcon(Rect rect, Texture2D icon, float iconSize)
        {
            float x = rect.x + (rect.width - iconSize) * 0.5f;
            float y = rect.y + (rect.height - iconSize) * 0.5f;
            GUI.DrawTexture(new Rect(x, y, iconSize, iconSize), icon, ScaleMode.ScaleToFit, true);
        }

        private void DrawTooltip(Rect barRect, string text, float scale)
        {
            GUISkin skin = GUI.skin;
            Font prevFont = skin != null ? skin.font : null;
            Font cyrFont = BgOverlayDrawer.GetCyrillicFont();
            if (skin != null && cyrFont != null && prevFont != cyrFont)
            {
                skin.font = cyrFont;
            }
            try
            {
                m_tipStyle.fontSize = Mathf.RoundToInt(11f * scale);
                Vector2 sz = m_tipStyle.CalcSize(new GUIContent(text));
                float w = sz.x + Mathf.Round(16f * scale);
                float h = Mathf.Round(22f * scale);
                float x = Mathf.Clamp(barRect.x + (barRect.width - w) * 0.5f, 4f, Mathf.Max(4f, Screen.width - w - 4f));
                float y = (barRect.yMax + h + 8f < Screen.height) ? (barRect.yMax + 4f) : (barRect.y - h - 4f);

                Rect tipRect = new Rect(x, y, w, h);
                GUI.color = new Color(1f, 1f, 1f, 0.95f);
                GUI.DrawTexture(tipRect, m_tooltipTex, ScaleMode.StretchToFill, true);
                m_tipStyle.normal.textColor = new Color(0.93f, 0.95f, 0.99f, 1f);
                GUI.Label(tipRect, text, m_tipStyle);
            }
            finally
            {
                if (skin != null && prevFont != null && skin.font != prevFont)
                {
                    skin.font = prevFont;
                }
            }
        }

        private void EnsureAssets()
        {
            if (m_barTex != null && m_speedStyle != null)
            {
                return;
            }

            m_barTex = MakeRoundedRectTexture(424, 68, 30f, 3.0f,
                new Color(0.09f, 0.075f, 0.065f, 0.95f),
                new Color(0.90f, 0.66f, 0.23f, 0.88f));

            m_tooltipTex = MakeRoundedRectTexture(160, 40, 12f, 2.0f,
                new Color(0.08f, 0.07f, 0.06f, 0.96f),
                new Color(0.36f, 0.30f, 0.23f, 0.85f));

            m_btnNormal = MakeRoundedRectTexture(64, 52, 14f, 2.0f,
                new Color(0.15f, 0.13f, 0.11f, 1f),
                new Color(0.28f, 0.24f, 0.19f, 0.90f));
            m_btnHover = MakeRoundedRectTexture(64, 52, 14f, 2.0f,
                new Color(0.21f, 0.18f, 0.14f, 1f),
                new Color(0.90f, 0.66f, 0.23f, 0.95f));
            m_btnDown = MakeRoundedRectTexture(64, 52, 14f, 2.0f,
                new Color(0.11f, 0.095f, 0.08f, 1f),
                new Color(0.84f, 0.60f, 0.20f, 0.90f));
            m_btnDisabled = MakeRoundedRectTexture(64, 52, 14f, 2.0f,
                new Color(0.10f, 0.09f, 0.08f, 0.7f),
                new Color(0.19f, 0.16f, 0.13f, 0.5f));

            m_btnBlueNormal = MakeRoundedRectTexture(72, 52, 14f, 2.0f,
                new Color(0.11f, 0.56f, 0.53f, 1f),
                new Color(0.20f, 0.78f, 0.74f, 0.92f));
            m_btnBlueHover = MakeRoundedRectTexture(72, 52, 14f, 2.0f,
                new Color(0.15f, 0.68f, 0.64f, 1f),
                new Color(0.94f, 0.74f, 0.36f, 0.95f));
            m_btnBlueDown = MakeRoundedRectTexture(72, 52, 14f, 2.0f,
                new Color(0.08f, 0.44f, 0.41f, 1f),
                new Color(0.17f, 0.68f, 0.65f, 0.90f));
            m_btnAmber = MakeRoundedRectTexture(72, 52, 14f, 2.0f,
                new Color(0.42f, 0.30f, 0.12f, 0.96f),
                new Color(0.90f, 0.66f, 0.23f, 0.92f));

            m_dividerTex = MakeSolidTexture(new Color(0.45f, 0.37f, 0.26f, 0.60f));
            m_iconMinus = MakeMinusIcon(48);
            m_iconPlus = MakePlusIcon(48);
            m_iconReconnect = MakeReconnectIcon(48);
            m_iconGrip = MakeGripIcon(36, 48);

            m_speedStyle = new GUIStyle();
            m_speedStyle.alignment = TextAnchor.MiddleCenter;
            m_speedStyle.fontStyle = FontStyle.Bold;

            m_tipStyle = new GUIStyle();
            m_tipStyle.alignment = TextAnchor.MiddleCenter;
            m_tipStyle.fontStyle = FontStyle.Normal;
        }

        private static Texture2D MakeSolidTexture(Color c)
        {
            Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.SetPixel(0, 0, c);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeRoundedRectTexture(int w, int h, float radius, float border, Color fill, Color stroke)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color32[] pixels = new Color32[w * h];
            float halfW = w * 0.5f;
            float halfH = h * 0.5f;
            float innerHalfW = halfW - radius - 1f;
            float innerHalfH = halfH - radius - 1f;

            for (int y = 0; y < h; y++)
            {
                float dy = Mathf.Abs(y + 0.5f - halfH) - innerHalfH;
                float grad = 0.88f + ((float)y / h) * 0.12f;
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - halfW) - innerHalfW;
                    float qx = Mathf.Max(dx, 0f);
                    float qy = Mathf.Max(dy, 0f);
                    float dist = Mathf.Sqrt(qx * qx + qy * qy) + Mathf.Min(Mathf.Max(dx, dy), 0f) - radius;

                    float outerAlpha = Mathf.Clamp01(0.5f - dist);
                    if (outerAlpha <= 0f)
                    {
                        pixels[y * w + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float borderMask = Mathf.Clamp01(dist + border + 0.5f);
                    Color baseFill = new Color(fill.r * grad, fill.g * grad, fill.b * grad, fill.a);
                    Color col = Color.Lerp(baseFill, stroke, borderMask);
                    col.a *= outerAlpha;
                    pixels[y * w + x] = col;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeMinusIcon(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color32[] pixels = new Color32[size * size];
            float c = size * 0.5f;
            float halfLen = size * 0.28f;
            float halfThick = size * 0.065f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = SdRoundedBox(x + 0.5f - c, y + 0.5f - c, halfLen, halfThick, halfThick * 0.9f);
                    float a = Mathf.Clamp01(0.5f - d);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakePlusIcon(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color32[] pixels = new Color32[size * size];
            float c = size * 0.5f;
            float halfLen = size * 0.28f;
            float halfThick = size * 0.065f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f - c;
                    float py = y + 0.5f - c;
                    float d1 = SdRoundedBox(px, py, halfLen, halfThick, halfThick * 0.9f);
                    float d2 = SdRoundedBox(px, py, halfThick, halfLen, halfThick * 0.9f);
                    float d = Mathf.Min(d1, d2);
                    float a = Mathf.Clamp01(0.5f - d);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeReconnectIcon(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color32[] pixels = new Color32[size * size];
            float c = size * 0.5f;
            float r = size * 0.30f;
            float stroke = size * 0.068f;

            // Clockwise circular arrow ending at ~42 deg (top-right).
            const float deg2Rad = (float)(Math.PI / 180.0);
            const float rad2Deg = (float)(180.0 / Math.PI);
            float endAng = 42f * deg2Rad;
            Vector2 endPos = new Vector2(c + Mathf.Cos(endAng) * r, c + Mathf.Sin(endAng) * r);
            Vector2 dir = new Vector2(Mathf.Sin(endAng), -Mathf.Cos(endAng));
            Vector2 nrm = new Vector2(Mathf.Cos(endAng), Mathf.Sin(endAng));
            Vector2 tip = endPos + dir * (size * 0.09f);
            Vector2 baseCenter = endPos - dir * (size * 0.07f);
            Vector2 p1 = baseCenter + nrm * (size * 0.125f);
            Vector2 p2 = baseCenter - nrm * (size * 0.125f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f - c;
                    float py = y + 0.5f - c;
                    float distCircle = Mathf.Abs(Mathf.Sqrt(px * px + py * py) - r) - stroke;

                    float ang = Mathf.Atan2(py, px) * rad2Deg;
                    if (ang < 0f) ang += 360f;
                    float aArc = 0f;
                    if (ang >= 44f && ang <= 325f)
                    {
                        aArc = Mathf.Clamp01(0.5f - distCircle);
                    }

                    float dTri = SdTriangle(new Vector2(x + 0.5f, y + 0.5f), tip, p1, p2);
                    float aTri = Mathf.Clamp01(0.5f - dTri);
                    float a = Mathf.Max(aArc, aTri);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeGripIcon(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color32[] pixels = new Color32[w * h];
            float[] xs = new float[] { w * 0.34f, w * 0.66f };
            float[] ys = new float[] { h * 0.28f, h * 0.50f, h * 0.72f };
            float rad = w * 0.105f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float best = 999f;
                    for (int xi = 0; xi < xs.Length; xi++)
                    {
                        for (int yi = 0; yi < ys.Length; yi++)
                        {
                            float dx = x + 0.5f - xs[xi];
                            float dy = y + 0.5f - ys[yi];
                            float d = Mathf.Sqrt(dx * dx + dy * dy) - rad;
                            if (d < best) best = d;
                        }
                    }
                    float a = Mathf.Clamp01(0.5f - best);
                    pixels[y * w + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        private static float SdRoundedBox(float px, float py, float bx, float by, float r)
        {
            float dx = Mathf.Abs(px) - (bx - r);
            float dy = Mathf.Abs(py) - (by - r);
            float qx = Mathf.Max(dx, 0f);
            float qy = Mathf.Max(dy, 0f);
            return Mathf.Sqrt(qx * qx + qy * qy) + Mathf.Min(Mathf.Max(dx, dy), 0f) - r;
        }

        private static float SdTriangle(Vector2 p, Vector2 p0, Vector2 p1, Vector2 p2)
        {
            Vector2 e0 = p1 - p0; Vector2 e1 = p2 - p1; Vector2 e2 = p0 - p2;
            Vector2 v0 = p - p0;  Vector2 v1 = p - p1;  Vector2 v2 = p - p2;
            Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Vector2.Dot(e0, e0));
            Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Vector2.Dot(e1, e1));
            Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Vector2.Dot(e2, e2));
            float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
            Vector2 d = Vector2.Min(
                Vector2.Min(
                    new Vector2(Vector2.Dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x)),
                    new Vector2(Vector2.Dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x))),
                new Vector2(Vector2.Dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x)));
            return -Mathf.Sqrt(d.x) * Mathf.Sign(d.y);
        }
    }

    internal static class NetworkPingTracker
    {
        private static bool s_resolved;
        private static MethodInfo s_netGet;
        private static MethodInfo s_getTargetServer;
        private static MethodInfo s_getPort;
        private static MethodInfo s_getRegion;
        private static MethodInfo s_isConnected;

        private static readonly bool[] s_recentResults = new bool[10];
        private static int s_recentCount;
        private static int s_recentPos;
        private static readonly object s_lock = new object();

        private static float s_nextProbeTime;
        private static volatile int s_probeInFlight;

        public static volatile int LastPingMs = -1;
        public static volatile int FailedPercent;
        public static volatile string RegionLabel = "-";
        public static volatile bool HasLiveStatus;

        public static void Tick(bool enabled)
        {
            if (!enabled)
            {
                HasLiveStatus = false;
                return;
            }

            if (!s_resolved)
            {
                ResolveNetwork();
            }

            if (s_netGet == null || s_getTargetServer == null || s_getPort == null)
            {
                HasLiveStatus = false;
                return;
            }

            object net = null;
            try { net = s_netGet.Invoke(null, null); } catch { }
            if (net == null)
            {
                ResetState();
                return;
            }

            bool connected = false;
            try
            {
                if (s_isConnected != null)
                {
                    object v = s_isConnected.Invoke(net, null);
                    connected = v is bool && (bool)v;
                }
            }
            catch
            {
            }

            if (!connected)
            {
                ResetState();
                return;
            }

            string host = null;
            int port = 0;
            try
            {
                host = s_getTargetServer.Invoke(null, null) as string;
                object portObj = s_getPort.Invoke(null, null);
                port = portObj != null ? Convert.ToInt32(portObj, CultureInfo.InvariantCulture) : 0;
            }
            catch
            {
            }

            if (string.IsNullOrEmpty(host) || port <= 0)
            {
                ResetState();
                return;
            }

            try
            {
                if (s_getRegion != null)
                {
                    object reg = s_getRegion.Invoke(net, null);
                    RegionLabel = MapRegion(reg != null ? reg.ToString() : string.Empty);
                }
            }
            catch
            {
            }

            HasLiveStatus = true;

            float now = Time.realtimeSinceStartup;
            if (now >= s_nextProbeTime && s_probeInFlight == 0)
            {
                s_nextProbeTime = now + 3.5f;
                s_probeInFlight = 1;
                string probeHost = host;
                int probePort = port;
                ThreadPool.QueueUserWorkItem(delegate { ProbeWorker(probeHost, probePort); });
            }
        }

        private static void ProbeWorker(string host, int port)
        {
            bool ok = false;
            int elapsedMs = -1;
            try
            {
                using (TcpClient client = new TcpClient())
                {
                    Stopwatch sw = Stopwatch.StartNew();
                    IAsyncResult ar = client.BeginConnect(host, port, null, null);
                    if (ar.AsyncWaitHandle.WaitOne(2000))
                    {
                        client.EndConnect(ar);
                        sw.Stop();
                        elapsedMs = (int)Math.Min(999L, Math.Max(1L, sw.ElapsedMilliseconds));
                        ok = true;
                    }
                }
            }
            catch
            {
                ok = false;
            }
            finally
            {
                RecordOutcome(ok, elapsedMs);
                s_probeInFlight = 0;
            }
        }

        private static void RecordOutcome(bool ok, int ms)
        {
            lock (s_lock)
            {
                if (ok && ms > 0)
                {
                    LastPingMs = ms;
                }
                s_recentResults[s_recentPos] = ok;
                s_recentPos = (s_recentPos + 1) % s_recentResults.Length;
                if (s_recentCount < s_recentResults.Length)
                {
                    s_recentCount++;
                }

                int fails = 0;
                for (int i = 0; i < s_recentCount; i++)
                {
                    if (!s_recentResults[i]) fails++;
                }
                FailedPercent = s_recentCount > 0 ? (fails * 100) / s_recentCount : 0;
            }
        }

        private static void ResetState()
        {
            HasLiveStatus = false;
            LastPingMs = -1;
            FailedPercent = 0;
            lock (s_lock)
            {
                s_recentCount = 0;
                s_recentPos = 0;
            }
        }

        public static string FormatDisplayText()
        {
            if (!HasLiveStatus)
            {
                return string.Empty;
            }

            int ms = LastPingMs;
            int fail = FailedPercent;
            string reg = RegionLabel;
            string msPart = ms > 0 ? (ms.ToString(CultureInfo.InvariantCulture) + " ms") : "-- ms";
            string result = msPart + " · " + (!string.IsNullOrEmpty(reg) ? reg : "-");
            if (fail > 0)
            {
                result += " · " + fail.ToString(CultureInfo.InvariantCulture) + "%!";
            }
            return result;
        }

        private static string MapRegion(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "-";
            string upper = raw.ToUpperInvariant();
            if (upper.IndexOf("EU", StringComparison.Ordinal) >= 0) return "EU";
            if (upper.IndexOf("US", StringComparison.Ordinal) >= 0) return "US";
            if (upper.IndexOf("KR", StringComparison.Ordinal) >= 0 || upper.IndexOf("TW", StringComparison.Ordinal) >= 0) return "ASIA";
            if (upper.IndexOf("CN", StringComparison.Ordinal) >= 0) return "CN";
            return "-";
        }

        private static void ResolveNetwork()
        {
            s_resolved = true;
            try
            {
                Assembly[] asms = AppDomain.CurrentDomain.GetAssemblies();
                Type netType = null;
                for (int i = 0; i < asms.Length; i++)
                {
                    netType = asms[i].GetType("Network");
                    if (netType != null) break;
                }
                if (netType == null) return;

                s_netGet = netType.GetMethod("Get", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
                s_getTargetServer = netType.GetMethod("GetTargetServer", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
                s_getPort = netType.GetMethod("GetPort", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
                s_getRegion = netType.GetMethod("GetCurrentRegion", Type.EmptyTypes);
                s_isConnected = netType.GetMethod("IsConnectedToGameServer", Type.EmptyTypes);
            }
            catch
            {
            }
        }
    }
}
