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
        public bool AutoSpeed = false;
        public float AutoMenuSpeed = 1f;
        public float AutoShopSpeed = 2f;
        public float AutoCombatSpeed = 6f;
        public float CombatRampSeconds = 15f;
    }

    public enum AutoSpeedPhase
    {
        None = 0,
        Menu = 1,
        Shop = 2,
        Combat = 3,
        CombatRamp = 4
    }

    public sealed class AutoSpeedResult
    {
        public bool Changed;
        public float TargetSpeed;
        public AutoSpeedPhase Phase;
    }

    /// <summary>
    /// Stateful phase-based auto-speed controller for Battlegrounds.
    /// Keeps manual overrides active until the next phase change and ramps long combats to MAX.
    /// </summary>
    public sealed class AutoSpeedController
    {
        private AutoSpeedPhase m_phase;
        private AutoSpeedPhase m_basePhase;
        private bool m_manualOverride;
        private float m_combatStartRealtime = -1f;
        private float m_lastAppliedTarget = -1f;
        private readonly AutoSpeedResult m_result = new AutoSpeedResult();

        public AutoSpeedPhase Phase
        {
            get { return m_phase; }
        }

        public bool ManualOverride
        {
            get { return m_manualOverride; }
        }

        public void Reset()
        {
            m_phase = AutoSpeedPhase.None;
            m_basePhase = AutoSpeedPhase.None;
            m_manualOverride = false;
            m_combatStartRealtime = -1f;
            m_lastAppliedTarget = -1f;
        }

        public void ReapplySettings()
        {
            m_manualOverride = false;
            m_lastAppliedTarget = -1f;
        }

        public void NotifyManualOverride()
        {
            m_manualOverride = true;
        }

        public AutoSpeedResult Evaluate(
            bool enabled,
            bool inBgMatch,
            bool inHeroPick,
            bool inShop,
            bool inCombat,
            bool isGameOver,
            bool inReconnectGrace,
            float nowRealtime,
            float menuSpeed,
            float shopSpeed,
            float combatSpeed,
            float maxSpeed,
            float rampSeconds)
        {
            m_result.Changed = false;
            m_result.TargetSpeed = 0f;
            m_result.Phase = AutoSpeedPhase.None;

            if (!enabled)
            {
                Reset();
                return m_result;
            }

            AutoSpeedPhase nextBase;
            if (isGameOver)
            {
                nextBase = AutoSpeedPhase.Menu;
            }
            else if (!inBgMatch)
            {
                if (inReconnectGrace && m_basePhase != AutoSpeedPhase.None)
                {
                    // Preserve active speed while reconnecting across temporary !inBgMatch frames.
                    nextBase = m_basePhase;
                }
                else
                {
                    nextBase = AutoSpeedPhase.Menu;
                }
            }
            else if (inCombat)
            {
                nextBase = AutoSpeedPhase.Combat;
            }
            else if (inHeroPick)
            {
                nextBase = AutoSpeedPhase.Menu;
            }
            else if (inShop)
            {
                nextBase = AutoSpeedPhase.Shop;
            }
            else if (m_basePhase != AutoSpeedPhase.None)
            {
                // Hold last base phase during brief transition frames between shop and combat.
                nextBase = m_basePhase;
            }
            else
            {
                nextBase = AutoSpeedPhase.Menu;
            }

            if (nextBase != m_basePhase)
            {
                m_basePhase = nextBase;
                m_manualOverride = false;
                m_combatStartRealtime = (nextBase == AutoSpeedPhase.Combat) ? nowRealtime : -1f;
                m_lastAppliedTarget = -1f;
            }

            float combatElapsed = 0f;
            if (m_basePhase == AutoSpeedPhase.Combat && m_combatStartRealtime >= 0f)
            {
                combatElapsed = nowRealtime - m_combatStartRealtime;
                if (combatElapsed < 0f) combatElapsed = 0f;
            }

            AutoSpeedPhase nextPhase = m_basePhase;
            float target = menuSpeed;
            if (m_basePhase == AutoSpeedPhase.Shop)
            {
                target = shopSpeed;
            }
            else if (m_basePhase == AutoSpeedPhase.Combat)
            {
                if (rampSeconds > 0.5f && combatElapsed >= rampSeconds && maxSpeed > combatSpeed + 0.05f)
                {
                    nextPhase = AutoSpeedPhase.CombatRamp;
                    target = maxSpeed;
                }
                else
                {
                    target = combatSpeed;
                }
            }

            if (m_manualOverride)
            {
                m_phase = m_basePhase;
                m_result.Phase = m_phase;
                return m_result;
            }

            bool phaseChanged = (nextPhase != m_phase);
            bool speedChanged = (m_lastAppliedTarget < 0f) || Math.Abs(target - m_lastAppliedTarget) > 0.001f;
            m_phase = nextPhase;

            m_result.Phase = m_phase;
            m_result.TargetSpeed = target;

            if (phaseChanged || speedChanged)
            {
                m_lastAppliedTarget = target;
                m_result.Changed = true;
            }

            return m_result;
        }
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
        private static float s_activeSpeed = 3f;
        private static float s_lastReconnectRealtime = -100f;
        private static readonly AutoSpeedController s_autoController = new AutoSpeedController();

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

        public static float ActiveSpeed
        {
            get { return s_activeSpeed > 0f ? s_activeSpeed : (s_settings != null ? s_settings.Speed : 1f); }
        }

        public static AutoSpeedPhase CurrentAutoPhase
        {
            get { return s_autoController.Phase; }
        }

        public static bool IsAutoManualOverride
        {
            get { return s_settings != null && s_settings.AutoSpeed && s_autoController.ManualOverride; }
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
                    UpdateAutoSpeed(true);
                }
                catch
                {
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

            float snapped = (float)(Math.Round((ActiveSpeed + delta) * 4.0) / 4.0);
            if (snapped < s_settings.MinSpeed) snapped = s_settings.MinSpeed;
            if (snapped > s_settings.MaxSpeed) snapped = s_settings.MaxSpeed;
            if (Math.Abs(snapped - ActiveSpeed) < 0.0001f)
            {
                ShowStatus("Speed: x" + FormatSpeed(snapped));
                return;
            }

            if (snapped > s_settings.MinSpeed + 0.001f)
            {
                s_previousSpeed = snapped;
            }

            ApplyManualSpeed(snapped, null);
        }

        public static void ToggleAutoSpeed()
        {
            if (s_settings == null)
            {
                return;
            }

            s_settings.AutoSpeed = !s_settings.AutoSpeed;
            SaveSettings();
            s_autoController.Reset();
            ApplyAutoSpeedModeChange();
        }

        private static void ApplyAutoSpeedModeChange()
        {
            if (s_settings == null)
            {
                return;
            }

            if (s_settings.AutoSpeed)
            {
                if (!UpdateAutoSpeed(true))
                {
                    ShowStatus(Loc("Авто-скорость: ВКЛ", "Auto-Speed: ON"));
                }
            }
            else
            {
                ApplyRuntimeSpeed(s_settings.Speed, Loc("Авто-скорость: ВЫКЛ (x", "Auto-Speed: OFF (x") + FormatSpeed(s_settings.Speed) + ")");
            }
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

            float cur = ActiveSpeed;
            if (cur > s_settings.MinSpeed + 0.001f)
            {
                s_previousSpeed = cur;
                ApplyManualSpeed(s_settings.MinSpeed,
                    "Speed: x" + FormatSpeed(s_settings.MinSpeed) + " (F3 -> x" + FormatSpeed(s_previousSpeed) + ")");
            }
            else if (s_previousSpeed > s_settings.MinSpeed + 0.001f)
            {
                float target = s_previousSpeed;
                if (target > s_settings.MaxSpeed)
                {
                    target = s_settings.MaxSpeed;
                }
                ApplyManualSpeed(target, null);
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
                s_activeSpeed = s_settings.Speed;
                ApplyRuntimeSpeed(s_activeSpeed, null);
                if (s_settings.AutoSpeed)
                {
                    s_autoController.Reset();
                    UpdateAutoSpeed(false);
                }
                s_configStamp = GetConfigStamp();
                EnsureOverlay();
                Debug.Log("[SpeedMod] Initialized. speed=" + FormatSpeed(ActiveSpeed) +
                          ", auto=" + (s_settings.AutoSpeed ? "on" : "off") +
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

        private static bool FloatDiffers(float a, float b)
        {
            return Math.Abs(a - b) > 0.0001f;
        }

        private static bool HasNonSpeedSettingsChanged(SpeedModSettings prev, SpeedModSettings next)
        {
            return FloatDiffers(prev.Step, next.Step) ||
                   FloatDiffers(prev.MinSpeed, next.MinSpeed) ||
                   FloatDiffers(prev.MaxSpeed, next.MaxSpeed) ||
                   !string.Equals(prev.KeySpeedDown, next.KeySpeedDown, StringComparison.OrdinalIgnoreCase) ||
                   !string.Equals(prev.KeySpeedUp, next.KeySpeedUp, StringComparison.OrdinalIgnoreCase) ||
                   !string.Equals(prev.KeyReset, next.KeyReset, StringComparison.OrdinalIgnoreCase) ||
                   !string.Equals(prev.KeyMax, next.KeyMax, StringComparison.OrdinalIgnoreCase) ||
                   !string.Equals(prev.KeyReconnect, next.KeyReconnect, StringComparison.OrdinalIgnoreCase) ||
                   !string.Equals(prev.KeyBgPanel, next.KeyBgPanel, StringComparison.OrdinalIgnoreCase) ||
                   prev.ShowStatus != next.ShowStatus ||
                   prev.ShowOverlay != next.ShowOverlay ||
                   prev.ShowBgHelper != next.ShowBgHelper ||
                   prev.LockOverlayPosition != next.LockOverlayPosition ||
                   FloatDiffers(prev.OverlayOpacity, next.OverlayOpacity) ||
                   FloatDiffers(prev.OverlayScale, next.OverlayScale) ||
                   prev.ShowOpponentMemory != next.ShowOpponentMemory ||
                   prev.ShowPingOverlay != next.ShowPingOverlay ||
                   !string.Equals(prev.Language, next.Language, StringComparison.OrdinalIgnoreCase) ||
                   FloatDiffers(prev.OverlayX, next.OverlayX) ||
                   FloatDiffers(prev.OverlayY, next.OverlayY) ||
                   FloatDiffers(prev.BgPanelX, next.BgPanelX) ||
                   FloatDiffers(prev.BgPanelY, next.BgPanelY);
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

            SpeedModSettings prev = s_settings;
            bool autoToggled = reloaded.AutoSpeed != prev.AutoSpeed;
            bool autoParamsChanged = !autoToggled && reloaded.AutoSpeed && (
                FloatDiffers(reloaded.AutoMenuSpeed, prev.AutoMenuSpeed) ||
                FloatDiffers(reloaded.AutoShopSpeed, prev.AutoShopSpeed) ||
                FloatDiffers(reloaded.AutoCombatSpeed, prev.AutoCombatSpeed) ||
                FloatDiffers(reloaded.CombatRampSeconds, prev.CombatRampSeconds) ||
                FloatDiffers(reloaded.MaxSpeed, prev.MaxSpeed));
            bool speedChanged = FloatDiffers(reloaded.Speed, prev.Speed);
            bool nonSpeedOtherChanged = HasNonSpeedSettingsChanged(prev, reloaded);

            s_settings = reloaded;
            RefreshCachedKeys();

            if (s_settings.Speed > s_settings.MinSpeed + 0.001f)
            {
                s_previousSpeed = s_settings.Speed;
            }

            if (autoToggled)
            {
                s_autoController.Reset();
                ApplyAutoSpeedModeChange();
            }
            else if (autoParamsChanged)
            {
                s_autoController.ReapplySettings();
                UpdateAutoSpeed(true);
            }
            else if (speedChanged || (!nonSpeedOtherChanged && s_settings.AutoSpeed && Math.Abs(ActiveSpeed - s_settings.Speed) > 0.05f))
            {
                if (s_settings.AutoSpeed)
                {
                    s_autoController.NotifyManualOverride();
                    ApplyRuntimeSpeed(s_settings.Speed, "Speed: x" + FormatSpeed(s_settings.Speed) + Loc(" (ручн.)", " (manual)"));
                }
                else
                {
                    ApplyRuntimeSpeed(s_settings.Speed, "Speed: x" + FormatSpeed(s_settings.Speed));
                }
            }

            Debug.Log("[SpeedMod] Config reloaded from disk. speed=" + FormatSpeed(ActiveSpeed) +
                      ", auto=" + (s_settings.AutoSpeed ? "on" : "off") +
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
                if (json.IndexOf("\"AutoSpeed\"", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    result.AutoSpeed = false;
                }
                if (json.IndexOf("\"AutoMenuSpeed\"", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    result.AutoMenuSpeed = 1f;
                }
                if (json.IndexOf("\"AutoShopSpeed\"", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    result.AutoShopSpeed = 2f;
                }
                if (json.IndexOf("\"AutoCombatSpeed\"", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    result.AutoCombatSpeed = 6f;
                }
                if (json.IndexOf("\"CombatRampSeconds\"", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    result.CombatRampSeconds = 15f;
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

            if (s.AutoMenuSpeed < s.MinSpeed) s.AutoMenuSpeed = s.MinSpeed;
            if (s.AutoMenuSpeed > s.MaxSpeed) s.AutoMenuSpeed = s.MaxSpeed;
            if (s.AutoShopSpeed < s.MinSpeed) s.AutoShopSpeed = s.MinSpeed;
            if (s.AutoShopSpeed > s.MaxSpeed) s.AutoShopSpeed = s.MaxSpeed;
            if (s.AutoCombatSpeed < s.MinSpeed) s.AutoCombatSpeed = s.MinSpeed;
            if (s.AutoCombatSpeed > s.MaxSpeed) s.AutoCombatSpeed = s.MaxSpeed;
            if (s.CombatRampSeconds < 0f) s.CombatRampSeconds = 0f;
            if (s.CombatRampSeconds > 60f) s.CombatRampSeconds = 60f;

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

                float target = ActiveSpeed;
                float value = (float)current;
                if (value < target - 0.001f)
                {
                    s_setMultiplier.Invoke(s_timeScaleMgr, new object[] { target });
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
                    BgGameTracker.NotifyReconnectRequested();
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
            float current = ActiveSpeed;
            float next = absolute ? value : current + delta;

            if (next < s_settings.MinSpeed) next = s_settings.MinSpeed;
            if (next > s_settings.MaxSpeed) next = s_settings.MaxSpeed;

            if (!absolute && Math.Abs(next - current) < 0.0001f)
            {
                ShowStatus("Speed: x" + FormatSpeed(next));
                return;
            }

            if (next > s_settings.MinSpeed + 0.001f)
            {
                s_previousSpeed = next;
            }

            ApplyManualSpeed(next, null);
        }

        private static void ApplyManualSpeed(float next, string customStatus)
        {
            if (s_settings != null && s_settings.AutoSpeed)
            {
                s_autoController.NotifyManualOverride();
                string msg = !string.IsNullOrEmpty(customStatus)
                    ? (customStatus + Loc(" [ручн.]", " [manual]"))
                    : ("Speed: x" + FormatSpeed(next) + Loc(" (ручн.)", " (manual)"));
                ApplyRuntimeSpeed(next, msg);
                return;
            }

            if (s_settings != null)
            {
                s_settings.Speed = next;
            }
            string status = !string.IsNullOrEmpty(customStatus) ? customStatus : ("Speed: x" + FormatSpeed(next));
            ApplyRuntimeSpeed(next, status);
            SaveSettings();
        }

        private static bool UpdateAutoSpeed(bool showToast)
        {
            if (s_settings == null || !s_settings.AutoSpeed)
            {
                return false;
            }

            AutoSpeedResult res = s_autoController.Evaluate(
                true,
                BgGameTracker.InBgMatch,
                BgGameTracker.InHeroPick,
                BgGameTracker.InShop,
                BgGameTracker.InCombat,
                BgGameTracker.IsGameOver,
                BgGameTracker.IsInAutoSpeedReconnectGrace,
                Time.realtimeSinceStartup,
                s_settings.AutoMenuSpeed,
                s_settings.AutoShopSpeed,
                s_settings.AutoCombatSpeed,
                s_settings.MaxSpeed,
                s_settings.CombatRampSeconds);

            if (!res.Changed)
            {
                return false;
            }

            string toast = null;
            if (showToast)
            {
                if (res.Phase == AutoSpeedPhase.CombatRamp)
                {
                    toast = Loc("Авто: Затяжной бой -> x", "Auto: Long combat -> x") + FormatSpeed(res.TargetSpeed);
                }
                else if (res.Phase == AutoSpeedPhase.Combat)
                {
                    toast = Loc("Авто: Бой -> x", "Auto: Combat -> x") + FormatSpeed(res.TargetSpeed);
                }
                else if (res.Phase == AutoSpeedPhase.Shop)
                {
                    toast = Loc("Авто: Таверна -> x", "Auto: Shop -> x") + FormatSpeed(res.TargetSpeed);
                }
                else
                {
                    toast = Loc("Авто: Меню -> x", "Auto: Menu -> x") + FormatSpeed(res.TargetSpeed);
                }
            }

            ApplyRuntimeSpeed(res.TargetSpeed, toast);
            Debug.Log("[SpeedMod] AutoSpeed phase=" + res.Phase.ToString() + " -> x" + FormatSpeed(res.TargetSpeed));
            return true;
        }

        private static void ApplyRuntimeSpeed(float speed, string statusMessage)
        {
            s_activeSpeed = speed;

            if (s_timeScaleMgr == null || s_setMultiplier == null)
            {
                ResolveTimeScaleManager();
            }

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

            if (!string.IsNullOrEmpty(statusMessage))
            {
                ShowStatus(statusMessage);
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
        // =====================================================================
        // <capsule-layout>
        // Pure C# 5 (no UnityEngine types). tools/preview_capsule.ps1 extracts this
        // block verbatim and compiles it, so the previews use exactly this math.
        // A class, not a struct: any struct makes csc reference StructLayoutAttribute, which HS strips.
        internal sealed class CapRect
        {
            public float X;
            public float Y;
            public float W;
            public float H;

            public CapRect(float x, float y, float w, float h)
            {
                X = x;
                Y = y;
                W = w;
                H = h;
            }

            public float XMax { get { return X + W; } }
            public float YMax { get { return Y + H; } }

            public bool Contains(float px, float py)
            {
                return px >= X && px < X + W && py >= Y && py < Y + H;
            }
        }

        internal sealed class CapsuleLayout
        {
            // Design metrics in px at 1080p with OverlayScale 1.0 (scaled by pillScale).
            public const float BarH = 44f;
            public const float EdgePad = 33f;     // bar edge -> grip (ornamental end cap)
            public const float GripW = 10f;
            public const float GripH = 26f;
            public const float GemD = 34f;
            public const float MedW = 66f;
            public const float MedH = 46f;
            public const float MaxW = 56f;
            public const float MaxH = 26f;
            public const float AutoW = 66f;
            public const float AutoH = 28f;
            public const float DivW = 6f;
            public const float DivH = 32f;
            public const float GapS = 2f;         // gem <-> medallion
            public const float GapM = 5f;         // between groups
            public const float GlyphFrac = 0.60f; // glyph size relative to gem diameter
            public const float BookGlyphFrac = 0.72f; // BG tome glyph (more detail)
            public const float SpeedFont = 18f;
            public const float SpeedTextFrac = 0.48f; // usable text width inside the laurel medallion
            public const float PlaqueFont = 12f;
            public const float PingH = 26f;
            public const float PingPadL = 7f;
            public const float PingIcon = 20f;
            public const float PingIconGap = 5f;
            public const float PingPadR = 14f;
            public const float PingMinW = 112f;
            public const float PingFont = 12f;
            public const float TipH = 26f;
            public const float TipPadX = 14f;
            public const float TipFont = 12f;

            public float Scale;
            public bool ShowBg;
            public CapRect Bar;
            public CapRect Grip;
            public CapRect Minus;
            public CapRect Speed;
            public CapRect Plus;
            public CapRect Max;
            public CapRect Auto;
            public CapRect Div;
            public CapRect Rec;
            public CapRect Bg;

            public static float Rnd(float v)
            {
                return (float)Math.Round(v);
            }

            public static float Clamp(float v, float lo, float hi)
            {
                return v < lo ? lo : (v > hi ? hi : v);
            }

            private static float DesignWidth(bool showBg)
            {
                float w = EdgePad + GripW + GapM + GemD + GapS + MedW + GapS + GemD + GapM + MaxW + GapM + AutoW
                    + GapM + DivW + GapM + GemD + EdgePad;
                if (showBg)
                {
                    w += GapM + GemD;
                }
                return w;
            }

            public static float Width(float scale, bool showBg)
            {
                return Rnd(DesignWidth(showBg) * scale);
            }

            public static float Height(float scale)
            {
                return Rnd(BarH * scale);
            }

            public static CapsuleLayout Build(float x, float y, float scale, bool showBg)
            {
                CapsuleLayout l = new CapsuleLayout();
                l.Scale = scale;
                l.ShowBg = showBg;
                float barH = Height(scale);
                l.Bar = new CapRect(x, y, Width(scale, showBg), barH);
                float cy = y + barH * 0.5f;
                float u = EdgePad;
                l.Grip = l.Item(ref u, GripW, GripH, x, cy, GapM);
                l.Minus = l.Item(ref u, GemD, GemD, x, cy, GapS);
                l.Speed = l.Item(ref u, MedW, MedH, x, cy, GapS);
                l.Plus = l.Item(ref u, GemD, GemD, x, cy, GapM);
                l.Max = l.Item(ref u, MaxW, MaxH, x, cy, GapM);
                l.Auto = l.Item(ref u, AutoW, AutoH, x, cy, GapM);
                l.Div = l.Item(ref u, DivW, DivH, x, cy, GapM);
                l.Rec = l.Item(ref u, GemD, GemD, x, cy, showBg ? GapM : 0f);
                l.Bg = showBg ? l.Item(ref u, GemD, GemD, x, cy, 0f) : new CapRect(0f, 0f, 0f, 0f);
                return l;
            }

            private CapRect Item(ref float u, float w, float h, float x0, float cy, float gapAfter)
            {
                float rw = Rnd(w * Scale);
                float rh = Rnd(h * Scale);
                float left = Rnd(x0 + (u + w * 0.5f) * Scale - rw * 0.5f);
                float top = Rnd(cy - rh * 0.5f);
                u += w + gapAfter;
                return new CapRect(left, top, rw, rh);
            }

            public static float PingTextX(float scale)
            {
                return Rnd((PingPadL + PingIcon + PingIconGap) * scale);
            }

            public static CapRect PingRect(CapRect bar, bool hasBar, float textW, float scale,
                float screenW, float screenH, float anchorX, float anchorY)
            {
                float h = Rnd(PingH * scale);
                float w = Math.Max(Rnd(PingMinW * scale), Rnd(PingTextX(scale) + textW + PingPadR * scale));
                float x;
                float y;
                if (hasBar)
                {
                    x = Clamp(bar.XMax - w - Rnd(EdgePad * 0.5f * scale), 4f, Math.Max(4f, screenW - w - 4f));
                    y = (bar.YMax + h + 6f < screenH) ? (bar.YMax + Rnd(3f * scale)) : (bar.Y - h - Rnd(3f * scale));
                }
                else
                {
                    x = Clamp(anchorX, 4f, Math.Max(4f, screenW - w - 4f));
                    y = Clamp(anchorY, 4f, Math.Max(4f, screenH - h - 4f));
                }
                return new CapRect(Rnd(x), Rnd(y), w, h);
            }

            public static CapRect TipRect(CapRect bar, float textW, float scale, float screenW, float screenH)
            {
                float h = Rnd(TipH * scale);
                float w = Rnd(textW + 2f * TipPadX * scale);
                float x = Clamp(bar.X + (bar.W - w) * 0.5f, 4f, Math.Max(4f, screenW - w - 4f));
                float y = (bar.YMax + h + 8f < screenH) ? (bar.YMax + Rnd(4f * scale)) : (bar.Y - h - Rnd(4f * scale));
                return new CapRect(Rnd(x), Rnd(y), w, h);
            }

            // 0 = good, 1 = mid, 2 = bad (same thresholds as the v2.3 text colours).
            public static int SignalLevel(int ms, int failPct)
            {
                if (ms < 0 || failPct > 0 || ms >= 140)
                {
                    return 2;
                }
                return ms >= 75 ? 1 : 0;
            }

            // Source cap widths (texture px) for 3-slice art; keep in sync with src/Assets/ui/manifest.json.
            public static void SliceCaps(string key, int texW, int texH, out float capL, out float capR)
            {
                float c;
                switch (key)
                {
                    case "bar": c = 86f * texH / 96f; break;
                    case "ping_bar": c = 40f * texH / 64f; break;
                    case "plaque_gold": c = 26f * texH / 72f; break;
                    case "plaque_teal": c = 30f * texH / 72f; break;
                    case "tooltip": c = 14f * texH / 64f; break;
                    default: c = texH * 0.45f; break;
                }
                c = Math.Min(c, texW * 0.49f);
                capL = c;
                capR = c;
            }

            // Destination cap widths: caps keep their aspect (scaled by dest height / texture height).
            public static void SliceDest(float destW, float destH, int texW, int texH, float capL, float capR,
                out float dl, out float dr)
            {
                float k = texH > 0 ? destH / texH : 1f;
                dl = capL * k;
                dr = capR * k;
                if (dl + dr > destW && dl + dr > 0f)
                {
                    float f = destW / (dl + dr);
                    dl *= f;
                    dr *= f;
                }
                dl = Rnd(dl);
                dr = Rnd(dr);
            }
        }
        // </capsule-layout>
        // =====================================================================

        private const string SkinPrefix = "ui.capsule.";
        private static readonly string[] AmberKeys = new string[] { "gem_amber_normal", "gem_amber_hover", "gem_amber_pressed", "gem_amber_disabled" };
        private static readonly string[] BlueKeys = new string[] { "gem_blue_normal", "gem_blue_hover", "gem_blue_pressed", "gem_blue_normal" };

        private sealed class DecodedImage
        {
            public string Key;
            public int W;
            public int H;
            public Color32[] Pixels;
        }

        // Procedural fallbacks (used when ui.capsule.* resources are missing or fail to decode).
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

        private GUIStyle m_textStyle;
        private GUIStyle m_tipStyle;
        private GUIContent m_noContent;

        // Hearthstone-style art decoded from embedded PNGs on a worker thread.
        private readonly System.Collections.Generic.Dictionary<string, Texture2D> m_skin =
            new System.Collections.Generic.Dictionary<string, Texture2D>(StringComparer.Ordinal);
        private readonly object m_skinLock = new object();
        private System.Collections.Generic.List<DecodedImage> m_decoded;
        private volatile int m_skinState; // 0 idle, 1 decoding, 2 decoded, 3 failed
        private bool m_skinApplied;
        private float m_skinStart;

        private Font m_capFont;
        private float m_nextFontSearch;
        private int m_fontSearches;
        private string m_fontCheckText;
        private bool m_fontCheckOk;

        private string m_speedText;
        private int m_speedFontBase;
        private int m_speedFont;
        private float m_speedFitW;
        private Font m_speedFitFont;

        private string m_pendingTip;
        private Rect m_pendingTipAnchor;
        private float m_pendingTipScale;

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
            m_pendingTip = null;

            bool wantCapsule = settings.ShowOverlay || (settings.ShowPingOverlay && NetworkPingTracker.HasLiveStatus);
            bool skinReady = !wantCapsule || EnsureSkin();

            Rect pillRect = Rect.zero;
            if (skinReady)
            {
                if (settings.ShowOverlay)
                {
                    pillRect = DrawSpeedPill(pillScale, settings);
                }

                if (settings.ShowPingOverlay && NetworkPingTracker.HasLiveStatus)
                {
                    DrawPingPill(pillScale, settings, pillRect);
                }

                if (m_pendingTip != null)
                {
                    DrawTooltip(m_pendingTipAnchor, m_pendingTip, m_pendingTipScale);
                    m_pendingTip = null;
                }
            }

            if (settings.ShowBgHelper)
            {
                BgOverlayDrawer.Draw(scale, settings);
            }
        }

        private static Rect ToRect(CapRect c)
        {
            return new Rect(c.X, c.Y, c.W, c.H);
        }

        private static CapRect ToCap(Rect r)
        {
            return new CapRect(r.x, r.y, r.width, r.height);
        }

        private Rect DrawSpeedPill(float scale, SpeedModSettings settings)
        {
            EnsureAssets();

            float now = Time.realtimeSinceStartup;
            float dt = m_lastRealtime > 0f ? Mathf.Clamp(now - m_lastRealtime, 0f, 0.1f) : 0.016f;
            m_lastRealtime = now;

            bool showBgBtn = settings.ShowBgHelper;
            float barW = CapsuleLayout.Width(scale, showBgBtn);
            float barH = CapsuleLayout.Height(scale);

            float maxX = Mathf.Max(4f, Screen.width - barW - 4f);
            float maxY = Mathf.Max(4f, Screen.height - barH - 4f);
            float posX = Mathf.Round(Mathf.Clamp(settings.OverlayX * Screen.width, 4f, maxX));
            float posY = Mathf.Round(Mathf.Clamp(settings.OverlayY * Screen.height, 4f, maxY));

            CapsuleLayout lay = CapsuleLayout.Build(posX, posY, scale, showBgBtn);
            Rect barRect = ToRect(lay.Bar);
            Rect gripRect = ToRect(lay.Grip);
            Rect minusRect = ToRect(lay.Minus);
            Rect speedRect = ToRect(lay.Speed);
            Rect plusRect = ToRect(lay.Plus);
            Rect maxRect = ToRect(lay.Max);
            Rect autoRect = ToRect(lay.Auto);
            Rect divRect = ToRect(lay.Div);
            Rect recRect = ToRect(lay.Rec);
            Rect bgRect = ToRect(lay.Bg);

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
                    else if (autoRect.Contains(mouse))
                    {
                        ModEntry.ToggleAutoSpeed();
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
            Font capFont = GetCapsuleFont();
            GUISkin skin = GUI.skin;
            Font prevFont = skin != null ? skin.font : null;
            bool swapped = false;
            try
            {
                if (skin != null && capFont != null && prevFont != capFont)
                {
                    skin.font = capFont;
                    swapped = true;
                }
                m_textStyle.fontStyle = capFont != null ? FontStyle.Normal : FontStyle.Bold;
                float shadow = Mathf.Max(1f, Mathf.Round(scale));
                float engrave = Mathf.Max(1f, Mathf.Floor(scale));
                bool pressedAny = m_mouseDown && !m_dragging;

                // Carved wood bar with gold rims (3-slice).
                GUI.color = new Color(1f, 1f, 1f, m_alpha);
                Texture2D barArt = Skin("bar");
                if (barArt != null)
                {
                    DrawSliced(barRect, barArt, "bar");
                }
                else
                {
                    DrawThreeSlice(barRect, m_barTex, 30f, 30f);
                }

                // Grip rivets (dimmer when the position is locked).
                Texture2D gripArt = Skin("grip");
                if (gripArt != null)
                {
                    GUI.color = lockPos ? new Color(0.62f, 0.58f, 0.52f, m_alpha * 0.55f) : new Color(1f, 1f, 1f, m_alpha);
                    GUI.DrawTexture(gripRect, gripArt, ScaleMode.ScaleToFit, true);
                }
                else
                {
                    GUI.color = lockPos
                        ? new Color(0.55f, 0.50f, 0.44f, m_alpha * 0.35f)
                        : new Color(0.84f, 0.72f, 0.48f, m_alpha * 0.78f);
                    DrawCenteredIcon(gripRect, m_iconGrip, Mathf.Round(12f * scale));
                }

                float curSpeed = ModEntry.ActiveSpeed;

                // − gem
                bool canDec = curSpeed > settings.MinSpeed + 0.001f;
                bool minusHover = canDec && !m_dragging && minusRect.Contains(mouse);
                DrawGemButton(minusRect, false, Skin("glyph_minus"), m_iconMinus, null,
                    canDec, minusHover, minusHover && pressedAny, false, false, scale);

                // Laurel medallion with the speed readout.
                bool hoverSpeed = !m_dragging && speedRect.Contains(mouse);
                Texture2D med = Skin(hoverSpeed ? "medallion_hover" : "medallion_normal") ?? Skin("medallion_normal");
                GUI.color = new Color(1f, 1f, 1f, m_alpha);
                if (med != null)
                {
                    GUI.DrawTexture(speedRect, med, ScaleMode.StretchToFill, true);
                }
                else if (hoverSpeed)
                {
                    GUI.DrawTexture(speedRect, m_btnHover, ScaleMode.StretchToFill, true);
                }
                string speedText = "x" + ModEntry.FormatSpeed(curSpeed);
                int speedSize = FitSpeedFont(speedText, Mathf.RoundToInt(CapsuleLayout.SpeedFont * scale),
                    speedRect.width * (med != null ? CapsuleLayout.SpeedTextFrac : 0.92f));
                Color speedCol = canDec
                    ? (hoverSpeed ? new Color(1f, 0.93f, 0.66f, 1f) : new Color(1f, 0.84f, 0.45f, 1f))
                    : (hoverSpeed ? new Color(0.98f, 0.94f, 0.86f, 1f) : new Color(0.86f, 0.79f, 0.66f, 1f));
                DrawText(new Rect(speedRect.x, speedRect.y - Mathf.Round(scale), speedRect.width, speedRect.height),
                    speedText, speedSize, speedCol, new Color(0.10f, 0.05f, 0.02f, 0.92f), shadow);

                // + gem
                bool canInc = curSpeed < settings.MaxSpeed - 0.001f;
                bool plusHover = canInc && !m_dragging && plusRect.Contains(mouse);
                DrawGemButton(plusRect, false, Skin("glyph_plus"), m_iconPlus, null,
                    canInc, plusHover, plusHover && pressedAny, false, false, scale);

                // MAX gold plaque (lit while at max speed).
                bool atMax = curSpeed >= settings.MaxSpeed - 0.001f;
                bool maxHovered = !m_dragging && maxRect.Contains(mouse);
                Texture2D maxArt = Skin(atMax ? "plaque_gold_active" : (maxHovered ? "plaque_gold_hover" : "plaque_gold_normal"))
                    ?? Skin("plaque_gold_normal");
                int plaqueSize = Mathf.RoundToInt(CapsuleLayout.PlaqueFont * scale);
                if (maxArt != null)
                {
                    float k = maxHovered && pressedAny ? 0.84f : 1f;
                    GUI.color = new Color(k, k, k, m_alpha);
                    DrawSliced(maxRect, maxArt, "plaque_gold");
                    GUI.color = new Color(1f, 1f, 1f, m_alpha);
                    DrawText(maxRect, "MAX", plaqueSize,
                        atMax ? new Color(0.15f, 0.07f, 0.02f, 1f) : new Color(0.17f, 0.09f, 0.03f, 1f),
                        new Color(1f, 0.906f, 0.66f, 0.36f), 0f, engrave);
                }
                else
                {
                    GUI.color = new Color(1f, 1f, 1f, m_alpha);
                    GUI.DrawTexture(maxRect, atMax ? m_btnAmber : (maxHovered ? m_btnHover : m_btnNormal), ScaleMode.StretchToFill, true);
                    DrawText(maxRect, "MAX", plaqueSize,
                        atMax ? new Color(1f, 0.92f, 0.62f, 1f) : (maxHovered ? Color.white : new Color(0.90f, 0.78f, 0.52f, 1f)),
                        new Color(0f, 0f, 0f, 0.8f), shadow);
                }

                // AUTO teal gem plaque (phase auto-speed).
                bool autoOn = settings.AutoSpeed;
                bool autoOverridden = ModEntry.IsAutoManualOverride;
                AutoSpeedPhase autoPhase = ModEntry.CurrentAutoPhase;
                bool autoActive = autoOn && !autoOverridden;
                bool autoRamp = autoActive && autoPhase == AutoSpeedPhase.CombatRamp;
                bool autoHovered = !m_dragging && autoRect.Contains(mouse);
                string autoLabel = autoOverridden ? "AUTO*" : "AUTO";
                // Combat ramp lights the plaque gold (tavern-gold plaque art; tinted teal as a fallback).
                Texture2D rampArt = autoRamp ? Skin(autoHovered ? "plaque_gold_hover" : "plaque_gold_active") : null;
                Texture2D autoArt = Skin(autoActive ? (autoHovered ? "plaque_teal_hover" : "plaque_teal_on") : "plaque_teal_off")
                    ?? Skin("plaque_teal_on");
                if (rampArt != null)
                {
                    float k = autoHovered && pressedAny ? 0.84f : 1f;
                    GUI.color = new Color(k, k, k, m_alpha);
                    DrawSliced(autoRect, rampArt, "plaque_gold");
                }
                else if (autoArt != null)
                {
                    float k = autoHovered && pressedAny ? 0.84f : 1f;
                    GUI.color = autoRamp ? new Color(1f * k, 0.78f * k, 0.36f * k, m_alpha) : new Color(k, k, k, m_alpha);
                    DrawSliced(autoRect, autoArt, "plaque_teal");
                    if (!autoActive && autoHovered)
                    {
                        Texture2D glow = Skin("plaque_teal_hover");
                        if (glow != null)
                        {
                            GUI.color = new Color(1f, 1f, 1f, m_alpha * 0.30f);
                            DrawSliced(autoRect, glow, "plaque_teal");
                        }
                    }
                }
                else
                {
                    GUI.color = new Color(1f, 1f, 1f, m_alpha);
                    GUI.DrawTexture(autoRect, autoRamp
                        ? m_btnAmber
                        : (autoActive ? (autoHovered ? m_btnBlueHover : m_btnBlueNormal) : (autoHovered ? m_btnHover : m_btnNormal)),
                        ScaleMode.StretchToFill, true);
                }
                GUI.color = new Color(1f, 1f, 1f, m_alpha);
                Color autoCol = autoRamp
                    ? new Color(1f, 0.93f, 0.64f, 1f)
                    : (autoActive
                        ? new Color(0.97f, 1f, 0.95f, 1f)
                        : (autoOn && autoOverridden
                            ? new Color(1f, 0.80f, 0.40f, 1f)
                            : (autoHovered ? new Color(0.96f, 0.93f, 0.86f, 1f) : new Color(0.80f, 0.76f, 0.68f, 1f))));
                if (rampArt != null)
                {
                    DrawText(autoRect, autoLabel, plaqueSize, new Color(0.15f, 0.07f, 0.02f, 1f),
                        new Color(1f, 0.906f, 0.66f, 0.36f), 0f, engrave);
                }
                else
                {
                    DrawText(autoRect, autoLabel, plaqueSize, autoCol, new Color(0.02f, 0.06f, 0.06f, 0.9f), shadow);
                }

                // Gold vertical divider.
                Texture2D divArt = Skin("divider_v");
                if (divArt != null)
                {
                    GUI.color = new Color(1f, 1f, 1f, m_alpha);
                    GUI.DrawTexture(divRect, divArt, ScaleMode.ScaleToFit, true);
                }
                else
                {
                    float lw = Mathf.Max(1f, Mathf.Round(scale));
                    GUI.color = new Color(1f, 1f, 1f, m_alpha * 0.45f);
                    GUI.DrawTexture(new Rect(Mathf.Round(divRect.center.x - lw * 0.5f), divRect.y + Mathf.Round(3f * scale), lw,
                        divRect.height - Mathf.Round(6f * scale)), m_dividerTex);
                }

                // Reconnect blue gem (dimmed during cooldown).
                float cd = ModEntry.GetReconnectCooldownRemaining();
                bool recHovered = !m_dragging && recRect.Contains(mouse);
                DrawGemButton(recRect, true, Skin("glyph_reconnect"), m_iconReconnect, null,
                    true, recHovered && cd <= 0f, recHovered && pressedAny && cd <= 0f, false, cd > 0f, scale);

                // BG helper gem (lit while the panel is open).
                if (showBgBtn)
                {
                    bool bgHovered = !m_dragging && bgRect.Contains(mouse);
                    DrawGemButton(bgRect, false, Skin("glyph_bg"), null, "BG",
                        true, bgHovered, bgHovered && pressedAny, BgOverlayDrawer.IsOpen, false, scale);
                }

                // Mini hover tooltip (drawn after the ping pill so nothing covers it).
                if (!m_dragging && overBar)
                {
                    string tip = null;
                    if (minusRect.Contains(mouse)) tip = ModEntry.Loc("Медленнее (−шаг, колёсико −0.25)", "Slower (−step, wheel −0.25)");
                    else if (plusRect.Contains(mouse)) tip = ModEntry.Loc("Быстрее (+шаг, колёсико +0.25)", "Faster (+step, wheel +0.25)");
                    else if (maxRect.Contains(mouse)) tip = ModEntry.Loc("Максимум (x", "Max speed (x") + ModEntry.FormatSpeed(settings.MaxSpeed) + ")";
                    else if (autoRect.Contains(mouse))
                    {
                        if (!settings.AutoSpeed)
                        {
                            tip = ModEntry.Loc("Авто-скорость: ВЫКЛ · Меню x", "Auto-Speed: OFF · Menu x") +
                                  ModEntry.FormatSpeed(settings.AutoMenuSpeed) +
                                  ModEntry.Loc(" · Таверна x", " · Shop x") +
                                  ModEntry.FormatSpeed(settings.AutoShopSpeed) +
                                  ModEntry.Loc(" · Бой x", " · Combat x") +
                                  ModEntry.FormatSpeed(settings.AutoCombatSpeed);
                        }
                        else
                        {
                            string phaseName;
                            if (autoOverridden) phaseName = ModEntry.Loc("Ручн. до след. фазы", "Manual until next phase");
                            else if (autoPhase == AutoSpeedPhase.CombatRamp) phaseName = ModEntry.Loc("Разгон боя", "Combat Ramp");
                            else if (autoPhase == AutoSpeedPhase.Combat) phaseName = ModEntry.Loc("Бой", "Combat");
                            else if (autoPhase == AutoSpeedPhase.Shop) phaseName = ModEntry.Loc("Таверна", "Shop");
                            else phaseName = ModEntry.Loc("Меню", "Menu");
                            tip = ModEntry.Loc("Авто-скорость: ВКЛ · ", "Auto-Speed: ON · ") + phaseName;
                        }
                    }
                    else if (speedRect.Contains(mouse)) tip = ModEntry.Loc("Сброс x1 / возврат · колёсико ±0.25", "Reset x1 / toggle · wheel ±0.25");
                    else if (recRect.Contains(mouse)) tip = cd > 0f
                        ? (ModEntry.Loc("Подождите ", "Wait ") + cd.ToString("0.0", CultureInfo.InvariantCulture) + ModEntry.Loc(" с", "s"))
                        : ModEntry.Loc("Переподключиться к матчу", "Reconnect to match");
                    else if (showBgBtn && bgRect.Contains(mouse)) tip = ModEntry.Loc("Помощник БГ (F6)", "BG Helper (F6)");
                    else if (gripRect.Contains(mouse)) tip = lockPos
                        ? ModEntry.Loc("Позиция закреплена в лаунчере", "Position locked in Launcher")
                        : ModEntry.Loc("Перетащить панель", "Drag panel");

                    if (tip != null)
                    {
                        m_pendingTip = tip;
                        m_pendingTipAnchor = barRect;
                        m_pendingTipScale = scale;
                    }
                }
            }
            finally
            {
                if (swapped && skin != null)
                {
                    skin.font = prevFont;
                }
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

            float alpha = Mathf.Clamp(settings.OverlayOpacity * 0.92f, 0.35f, 1.0f);
            int ms = NetworkPingTracker.LastPingMs;
            int failPct = NetworkPingTracker.FailedPercent;
            int level = CapsuleLayout.SignalLevel(ms, failPct);

            Font capFont = GetCapsuleFont();
            if (capFont != null && !FontHasAll(capFont, text))
            {
                capFont = null;
            }

            GUI.depth = -1001;
            Color prev = GUI.color;
            GUISkin skin = GUI.skin;
            Font prevFont = skin != null ? skin.font : null;
            bool swapped = false;
            TextAnchor prevAnchor = m_textStyle.alignment;
            try
            {
                if (skin != null && capFont != null && prevFont != capFont)
                {
                    skin.font = capFont;
                    swapped = true;
                }
                m_textStyle.fontStyle = capFont != null ? FontStyle.Normal : FontStyle.Bold;
                m_textStyle.alignment = TextAnchor.MiddleLeft;
                int size = Mathf.RoundToInt(CapsuleLayout.PingFont * scale);
                m_textStyle.fontSize = size;
                float textW = m_textStyle.CalcSize(new GUIContent(text)).x;

                CapRect pr = CapsuleLayout.PingRect(ToCap(barRect), barRect.width > 1f, textW, scale,
                    Screen.width, Screen.height, settings.OverlayX * Screen.width, settings.OverlayY * Screen.height);
                Rect r = ToRect(pr);

                GUI.color = new Color(1f, 1f, 1f, alpha);
                Texture2D pill = Skin("ping_bar");
                if (pill != null)
                {
                    DrawSliced(r, pill, "ping_bar");
                }
                else
                {
                    DrawThreeSlice(r, m_tooltipTex, 12f, 12f);
                }

                Texture2D sig = Skin(level == 0 ? "signal_good" : (level == 1 ? "signal_mid" : "signal_bad"));
                float icon = Mathf.Round(CapsuleLayout.PingIcon * scale);
                float textX = r.x + CapsuleLayout.PingTextX(scale);
                if (sig != null)
                {
                    GUI.DrawTexture(new Rect(r.x + Mathf.Round(CapsuleLayout.PingPadL * scale),
                        Mathf.Round(r.y + (r.height - icon) * 0.5f), icon, icon), sig, ScaleMode.ScaleToFit, true);
                }
                else
                {
                    textX = r.x + Mathf.Round(CapsuleLayout.PingPadR * scale);
                }

                Color txtCol = level == 0
                    ? new Color(0.98f, 0.91f, 0.74f, 1f)
                    : (level == 1 ? new Color(1f, 0.80f, 0.40f, 1f) : new Color(1f, 0.56f, 0.50f, 1f));
                DrawText(new Rect(textX, r.y - Mathf.Round(0.5f * scale), r.xMax - textX, r.height), text, size, txtCol,
                    new Color(0.08f, 0.04f, 0.02f, 0.92f), Mathf.Max(1f, Mathf.Round(scale)));
            }
            finally
            {
                m_textStyle.alignment = prevAnchor;
                if (swapped && skin != null)
                {
                    skin.font = prevFont;
                }
                GUI.color = prev;
            }
        }

        private void DrawGemButton(Rect rect, bool blue, Texture2D glyph, Texture2D fallbackIcon, string fallbackText,
            bool enabled, bool hovered, bool pressed, bool active, bool dim, float scale)
        {
            int state = !enabled ? 3 : (pressed ? 2 : ((hovered || active) ? 1 : 0));
            Texture2D bg = Skin(blue ? BlueKeys[state] : AmberKeys[state]);
            if (bg == null && state == 3)
            {
                bg = Skin(blue ? BlueKeys[0] : AmberKeys[0]);
            }

            bool greyBase = dim || (state == 3 && (blue || Skin(AmberKeys[3]) == null));
            if (bg != null)
            {
                GUI.color = greyBase ? new Color(0.55f, 0.56f, 0.60f, m_alpha) : new Color(1f, 1f, 1f, m_alpha);
                GUI.DrawTexture(rect, bg, ScaleMode.StretchToFill, true);
            }
            else
            {
                Texture2D fb;
                if (blue)
                {
                    fb = dim ? m_btnAmber : (pressed ? m_btnBlueDown : (hovered ? m_btnBlueHover : m_btnBlueNormal));
                }
                else
                {
                    fb = !enabled ? m_btnDisabled : (pressed ? m_btnDown : (active ? m_btnAmber : (hovered ? m_btnHover : m_btnNormal)));
                }
                GUI.color = new Color(1f, 1f, 1f, m_alpha);
                GUI.DrawTexture(rect, fb, ScaleMode.StretchToFill, true);
            }

            float off = pressed ? Mathf.Max(1f, Mathf.Round(scale)) : 0f;
            if (glyph != null)
            {
                float gs = Mathf.Round(rect.height * (fallbackText != null ? CapsuleLayout.BookGlyphFrac : CapsuleLayout.GlyphFrac));
                Rect gr = new Rect(Mathf.Round(rect.x + (rect.width - gs) * 0.5f), Mathf.Round(rect.y + (rect.height - gs) * 0.5f) + off, gs, gs);
                GUI.color = !enabled
                    ? new Color(0.62f, 0.62f, 0.62f, m_alpha * 0.75f)
                    : (dim ? new Color(0.72f, 0.72f, 0.76f, m_alpha * 0.70f) : new Color(1f, 1f, 1f, m_alpha));
                GUI.DrawTexture(gr, glyph, ScaleMode.ScaleToFit, true);
            }
            else if (fallbackIcon != null)
            {
                GUI.color = !enabled
                    ? new Color(0.45f, 0.50f, 0.60f, m_alpha * 0.7f)
                    : (dim ? new Color(1f, 0.93f, 0.76f, m_alpha * 0.8f) : new Color(1f, 0.90f, 0.62f, m_alpha));
                DrawCenteredIcon(new Rect(rect.x, rect.y + off, rect.width, rect.height), fallbackIcon, Mathf.Round(rect.height * 0.46f));
            }
            else if (fallbackText != null)
            {
                GUI.color = new Color(1f, 1f, 1f, m_alpha);
                DrawText(new Rect(rect.x, rect.y + off, rect.width, rect.height), fallbackText,
                    Mathf.RoundToInt(CapsuleLayout.PlaqueFont * scale),
                    active ? new Color(1f, 0.94f, 0.70f, 1f) : new Color(1f, 0.84f, 0.50f, 1f),
                    new Color(0.10f, 0.04f, 0.0f, 0.9f), Mathf.Max(1f, Mathf.Round(scale)));
            }
        }

        private void DrawText(Rect r, string text, int size, Color color, Color shadowColor, float shadowOffset)
        {
            DrawText(r, text, size, color, shadowColor, shadowOffset, shadowOffset);
        }

        private void DrawText(Rect r, string text, int size, Color color, Color shadowColor, float dx, float dy)
        {
            Color baseColor = GUI.color;
            m_textStyle.fontSize = Math.Max(6, size);
            m_textStyle.normal.textColor = shadowColor;
            GUI.Label(new Rect(r.x + dx, r.y + dy, r.width, r.height), text, m_textStyle);
            // Glyphs stay more opaque than the faded plates so text never turns muddy at low alpha.
            GUI.color = new Color(baseColor.r, baseColor.g, baseColor.b, Mathf.Min(1f, baseColor.a + (1f - baseColor.a) * 0.6f));
            m_textStyle.normal.textColor = color;
            GUI.Label(r, text, m_textStyle);
            GUI.color = baseColor;
        }

        private int FitSpeedFont(string text, int baseSize, float maxW)
        {
            Font curFont = GUI.skin != null ? GUI.skin.font : null;
            if (text == m_speedText && baseSize == m_speedFontBase && Mathf.Abs(maxW - m_speedFitW) < 0.5f && curFont == m_speedFitFont)
            {
                return m_speedFont;
            }
            int size = baseSize;
            while (size > 8)
            {
                m_textStyle.fontSize = size;
                if (m_textStyle.CalcSize(new GUIContent(text)).x <= maxW)
                {
                    break;
                }
                size--;
            }
            m_speedText = text;
            m_speedFitFont = curFont;
            m_speedFontBase = baseSize;
            m_speedFitW = maxW;
            m_speedFont = size;
            return size;
        }

        private void DrawCenteredIcon(Rect rect, Texture2D icon, float iconSize)
        {
            float x = Mathf.Round(rect.x + (rect.width - iconSize) * 0.5f);
            float y = Mathf.Round(rect.y + (rect.height - iconSize) * 0.5f);
            GUI.DrawTexture(new Rect(x, y, iconSize, iconSize), icon, ScaleMode.ScaleToFit, true);
        }

        private void DrawTooltip(Rect barRect, string text, float scale)
        {
            EnsureAssets();
            GUISkin skin = GUI.skin;
            Font prevFont = skin != null ? skin.font : null;
            Font cyrFont = BgOverlayDrawer.GetCyrillicFont();
            if (skin != null && cyrFont != null && prevFont != cyrFont)
            {
                skin.font = cyrFont;
            }
            Color prevColor = GUI.color;
            try
            {
                m_tipStyle.fontSize = Mathf.RoundToInt(CapsuleLayout.TipFont * scale);
                Vector2 sz = m_tipStyle.CalcSize(new GUIContent(text));
                Rect tipRect = ToRect(CapsuleLayout.TipRect(ToCap(barRect), sz.x, scale, Screen.width, Screen.height));

                GUI.color = new Color(1f, 1f, 1f, 0.97f);
                Texture2D tipArt = Skin("tooltip");
                if (tipArt != null)
                {
                    DrawSliced(tipRect, tipArt, "tooltip");
                }
                else
                {
                    DrawThreeSlice(tipRect, m_tooltipTex, 12f, 12f);
                }
                float so = Mathf.Max(1f, Mathf.Round(scale));
                m_tipStyle.normal.textColor = new Color(0.05f, 0.03f, 0.01f, 0.9f);
                GUI.Label(new Rect(tipRect.x + so, tipRect.y + so, tipRect.width, tipRect.height), text, m_tipStyle);
                m_tipStyle.normal.textColor = new Color(0.98f, 0.92f, 0.78f, 1f);
                GUI.Label(tipRect, text, m_tipStyle);
            }
            finally
            {
                GUI.color = prevColor;
                if (skin != null && prevFont != null && skin.font != prevFont)
                {
                    skin.font = prevFont;
                }
            }
        }

        // ---------------------------------------------------------------------
        // 3-slice drawing without GUI.DrawTextureWithTexCoords (stripped in HS 37.2):
        // every segment draws the whole texture inside a clipping group.

        private void DrawSliced(Rect dest, Texture2D tex, string sliceKey)
        {
            float capL;
            float capR;
            CapsuleLayout.SliceCaps(sliceKey, tex.width, tex.height, out capL, out capR);
            DrawThreeSlice(dest, tex, capL, capR);
        }

        private void DrawThreeSlice(Rect dest, Texture2D tex, float capL, float capR)
        {
            if (tex == null || dest.width < 1f || dest.height < 1f)
            {
                return;
            }
            float tw = tex.width;
            float th = tex.height;
            float dl;
            float dr;
            CapsuleLayout.SliceDest(dest.width, dest.height, tex.width, tex.height, capL, capR, out dl, out dr);
            float k = dest.height / th;
            float fullW = tw * k;

            if (dl > 0f)
            {
                DrawClipped(new Rect(dest.x, dest.y, dl, dest.height), tex, new Rect(0f, 0f, capL > 0f ? tw * (dl / capL) : fullW, dest.height));
            }
            if (dr > 0f)
            {
                float rw = capR > 0f ? tw * (dr / capR) : fullW;
                DrawClipped(new Rect(dest.xMax - dr, dest.y, dr, dest.height), tex, new Rect(dr - rw, 0f, rw, dest.height));
            }
            float midDest = dest.width - dl - dr;
            float midSrc = tw - capL - capR;
            if (midDest > 0f && midSrc > 0.5f)
            {
                float sx = midDest / midSrc;
                DrawClipped(new Rect(dest.x + dl, dest.y, midDest, dest.height), tex, new Rect(-capL * sx, 0f, tw * sx, dest.height));
            }
        }

        private void DrawClipped(Rect clip, Texture2D tex, Rect inner)
        {
            if (m_noContent == null)
            {
                m_noContent = new GUIContent();
            }
            GUI.BeginGroup(clip, m_noContent, GUIStyle.none);
            try
            {
                GUI.DrawTexture(inner, tex, ScaleMode.StretchToFill, true);
            }
            finally
            {
                GUI.EndGroup();
            }
        }

        // ---------------------------------------------------------------------
        // Skin loading: embedded ui.capsule.*.png -> managed PNG decode (worker thread)
        // -> Texture2D(RGBA32, mipmaps) on the main thread. ImageConversion.LoadImage is
        // stripped from Hearthstone's Managed DLLs, so decoding is done here.

        private Texture2D Skin(string key)
        {
            Texture2D tex;
            if (key != null && m_skin.TryGetValue(key, out tex) && tex != null)
            {
                return tex;
            }
            return null;
        }

        private bool EnsureSkin()
        {
            try
            {
                if (m_skinState == 0)
                {
                    StartSkinDecode();
                }

                if (m_skinState == 2 && !m_skinApplied)
                {
                    m_skinApplied = true;
                    System.Collections.Generic.List<DecodedImage> list;
                    lock (m_skinLock)
                    {
                        list = m_decoded;
                        m_decoded = null;
                    }
                    if (list != null)
                    {
                        for (int i = 0; i < list.Count; i++)
                        {
                            Texture2D tex = CreateSkinTexture(list[i]);
                            if (tex != null)
                            {
                                m_skin[list[i].Key] = tex;
                            }
                        }
                    }
                }
            }
            catch (Exception)
            {
                m_skinState = 3;
            }

            if (m_skinApplied || m_skinState == 3)
            {
                return true;
            }
            // Never hide the capsule for long: fall back to procedural art if decoding stalls.
            return Time.realtimeSinceStartup - m_skinStart > 2.5f;
        }

        private void StartSkinDecode()
        {
            m_skinState = 1;
            m_skinStart = Time.realtimeSinceStartup;
            Assembly asm = typeof(SpeedModOverlay).Assembly;
            try
            {
                ThreadPool.QueueUserWorkItem(delegate { DecodeSkinWorker(asm); });
            }
            catch (Exception)
            {
                m_skinState = 3;
            }
        }

        private void DecodeSkinWorker(Assembly asm)
        {
            System.Collections.Generic.List<DecodedImage> list = new System.Collections.Generic.List<DecodedImage>();
            try
            {
                string[] names = asm.GetManifestResourceNames();
                for (int i = 0; i < names.Length; i++)
                {
                    string name = names[i];
                    if (name == null || !name.StartsWith(SkinPrefix, StringComparison.Ordinal) ||
                        !name.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    try
                    {
                        byte[] bytes = ReadResource(asm, name);
                        int w;
                        int h;
                        Color32[] px = CapsulePng.Decode(bytes, out w, out h);
                        if (px == null)
                        {
                            continue;
                        }
                        BleedTransparentEdges(px, w, h);
                        DecodedImage di = new DecodedImage();
                        di.Key = name.Substring(SkinPrefix.Length, name.Length - SkinPrefix.Length - 4);
                        di.W = w;
                        di.H = h;
                        di.Pixels = px;
                        list.Add(di);
                    }
                    catch (Exception)
                    {
                    }
                }
            }
            catch (Exception)
            {
            }
            lock (m_skinLock)
            {
                m_decoded = list;
            }
            m_skinState = 2;
        }

        private static byte[] ReadResource(Assembly asm, string name)
        {
            using (Stream s = asm.GetManifestResourceStream(name))
            {
                if (s == null)
                {
                    return null;
                }
                MemoryStream ms = new MemoryStream();
                byte[] buf = new byte[16384];
                int n;
                while ((n = s.Read(buf, 0, buf.Length)) > 0)
                {
                    ms.Write(buf, 0, n);
                }
                return ms.ToArray();
            }
        }

        private static Texture2D CreateSkinTexture(DecodedImage img)
        {
            if (img == null || img.Pixels == null || img.W <= 0 || img.H <= 0)
            {
                return null;
            }
            Texture2D tex = new Texture2D(img.W, img.H, TextureFormat.RGBA32, true);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels32(img.Pixels);
            tex.Apply(true, true);
            return tex;
        }

        // Fill RGB of fully transparent pixels from opaque neighbours so bilinear
        // filtering and mipmaps don't pull dark fringes into the art edges.
        private static void BleedTransparentEdges(Color32[] px, int w, int h)
        {
            int n = w * h;
            byte[] known = new byte[n];
            for (int i = 0; i < n; i++)
            {
                known[i] = px[i].a > 0 ? (byte)1 : (byte)0;
            }
            for (int pass = 0; pass < 4; pass++)
            {
                bool any = false;
                for (int y = 0; y < h; y++)
                {
                    int row = y * w;
                    for (int x = 0; x < w; x++)
                    {
                        int idx = row + x;
                        if (known[idx] != 0)
                        {
                            continue;
                        }
                        int r = 0;
                        int g = 0;
                        int b = 0;
                        int cnt = 0;
                        for (int dy = -1; dy <= 1; dy++)
                        {
                            int yy = y + dy;
                            if (yy < 0 || yy >= h) continue;
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int xx = x + dx;
                                if (xx < 0 || xx >= w || (dx == 0 && dy == 0)) continue;
                                int j = yy * w + xx;
                                if (known[j] == 1)
                                {
                                    Color32 c = px[j];
                                    r += c.r;
                                    g += c.g;
                                    b += c.b;
                                    cnt++;
                                }
                            }
                        }
                        if (cnt > 0)
                        {
                            px[idx] = new Color32((byte)(r / cnt), (byte)(g / cnt), (byte)(b / cnt), 0);
                            known[idx] = 2;
                            any = true;
                        }
                    }
                }
                if (!any)
                {
                    break;
                }
                for (int i = 0; i < n; i++)
                {
                    if (known[i] == 2) known[i] = 1;
                }
            }
        }

        private Font GetCapsuleFont()
        {
            if (m_capFont != null)
            {
                return m_capFont;
            }
            float now = Time.realtimeSinceStartup;
            if (m_fontSearches >= 12 || now < m_nextFontSearch)
            {
                return null;
            }
            m_fontSearches++;
            m_nextFontSearch = now + 5f;
            try
            {
                Font[] fonts = Resources.FindObjectsOfTypeAll<Font>();
                Font best = null;
                for (int i = 0; i < fonts.Length; i++)
                {
                    Font f = fonts[i];
                    if (f == null || !f.dynamic)
                    {
                        continue;
                    }
                    string n = f.name;
                    if (n == null || n.IndexOf("belwe", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }
                    if (!f.HasCharacter('x') || !f.HasCharacter('5') || !f.HasCharacter('M'))
                    {
                        continue;
                    }
                    if (best == null || n.IndexOf("bd", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("bold", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        best = f;
                    }
                }
                m_capFont = best;
            }
            catch (Exception)
            {
                m_capFont = null;
            }
            return m_capFont;
        }

        private bool FontHasAll(Font font, string text)
        {
            if (text == m_fontCheckText)
            {
                return m_fontCheckOk;
            }
            bool ok = true;
            try
            {
                for (int i = 0; i < text.Length; i++)
                {
                    char ch = text[i];
                    if (ch != ' ' && !font.HasCharacter(ch))
                    {
                        ok = false;
                        break;
                    }
                }
            }
            catch (Exception)
            {
                ok = false;
            }
            m_fontCheckText = text;
            m_fontCheckOk = ok;
            return ok;
        }

        private void EnsureAssets()
        {
            if (m_barTex != null && m_textStyle != null)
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

            m_textStyle = new GUIStyle();
            m_textStyle.alignment = TextAnchor.MiddleCenter;
            m_textStyle.fontStyle = FontStyle.Bold;
            m_textStyle.wordWrap = false;
            m_textStyle.clipping = TextClipping.Overflow;

            m_tipStyle = new GUIStyle();
            m_tipStyle.alignment = TextAnchor.MiddleCenter;
            m_tipStyle.fontStyle = FontStyle.Normal;
            m_tipStyle.wordWrap = false;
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

        // Minimal PNG decoder (8-bit gray/RGB/RGBA/gray+alpha/palette, non-interlaced) with
        // an RFC 1951 inflater. Pure managed code: no System.IO.Compression / native zlib.
        // Returns pixels bottom-up (Unity texture order) or null on any unsupported input.
        private static class CapsulePng
        {
            // Built at runtime: constant primitive array initializers make csc emit
            // __StaticArrayInitTypeSize structs whose StructLayoutAttribute ref is stripped in HS.
            private static readonly short[] LenBase = new short[29];
            private static readonly short[] LenExtra = new short[29];
            private static readonly short[] DistBase = new short[30];
            private static readonly short[] DistExtra = new short[30];
            private const string CodeOrder = "\u0010\u0011\u0012\u0000\u0008\u0007\u0009\u0006\u000A\u0005\u000B\u0004\u000C\u0003\u000D\u0002\u000E\u0001\u000F";

            static CapsulePng()
            {
                int b = 3;
                for (int i = 0; i < 28; i++)
                {
                    LenExtra[i] = (short)(i < 8 ? 0 : (i - 4) / 4);
                    LenBase[i] = (short)b;
                    b += 1 << LenExtra[i];
                }
                LenExtra[28] = 0;
                LenBase[28] = 258;
                b = 1;
                for (int i = 0; i < 30; i++)
                {
                    DistExtra[i] = (short)(i < 4 ? 0 : (i - 2) / 2);
                    DistBase[i] = (short)b;
                    b += 1 << DistExtra[i];
                }
            }

            private sealed class Huffman
            {
                public readonly short[] Count = new short[16];
                public short[] Symbol;
            }

            private sealed class Inflater
            {
                public byte[] Src;
                public int Pos;
                public int BitBuf;
                public int BitCnt;
                public byte[] Out;
                public int OutLen;
            }

            public static Color32[] Decode(byte[] d, out int w, out int h)
            {
                w = 0;
                h = 0;
                if (d == null || d.Length < 45 || d[0] != 0x89 || d[1] != 0x50 || d[2] != 0x4E || d[3] != 0x47)
                {
                    return null;
                }

                int bitDepth = 0;
                int colorType = -1;
                int interlace = 0;
                byte[] palette = null;
                byte[] trns = null;
                MemoryStream idat = new MemoryStream();
                int pos = 8;
                while (pos + 12 <= d.Length)
                {
                    int len = (d[pos] << 24) | (d[pos + 1] << 16) | (d[pos + 2] << 8) | d[pos + 3];
                    int dataPos = pos + 8;
                    if (len < 0 || dataPos + len > d.Length)
                    {
                        break;
                    }
                    byte t0 = d[pos + 4];
                    byte t1 = d[pos + 5];
                    byte t2 = d[pos + 6];
                    byte t3 = d[pos + 7];
                    if (t0 == 'I' && t1 == 'H' && t2 == 'D' && t3 == 'R' && len >= 13)
                    {
                        w = (d[dataPos] << 24) | (d[dataPos + 1] << 16) | (d[dataPos + 2] << 8) | d[dataPos + 3];
                        h = (d[dataPos + 4] << 24) | (d[dataPos + 5] << 16) | (d[dataPos + 6] << 8) | d[dataPos + 7];
                        bitDepth = d[dataPos + 8];
                        colorType = d[dataPos + 9];
                        interlace = d[dataPos + 12];
                    }
                    else if (t0 == 'P' && t1 == 'L' && t2 == 'T' && t3 == 'E')
                    {
                        palette = new byte[len];
                        Buffer.BlockCopy(d, dataPos, palette, 0, len);
                    }
                    else if (t0 == 't' && t1 == 'R' && t2 == 'N' && t3 == 'S')
                    {
                        trns = new byte[len];
                        Buffer.BlockCopy(d, dataPos, trns, 0, len);
                    }
                    else if (t0 == 'I' && t1 == 'D' && t2 == 'A' && t3 == 'T')
                    {
                        idat.Write(d, dataPos, len);
                    }
                    else if (t0 == 'I' && t1 == 'E' && t2 == 'N' && t3 == 'D')
                    {
                        break;
                    }
                    pos = dataPos + len + 4;
                }

                if (w <= 0 || h <= 0 || w > 4096 || h > 4096 || bitDepth != 8 || interlace != 0)
                {
                    return null;
                }
                int channels;
                switch (colorType)
                {
                    case 0: channels = 1; break;
                    case 2: channels = 3; break;
                    case 3: channels = 1; break;
                    case 4: channels = 2; break;
                    case 6: channels = 4; break;
                    default: return null;
                }
                if (colorType == 3 && palette == null)
                {
                    return null;
                }

                int stride = w * channels;
                byte[] raw = InflateZlib(idat.ToArray(), (stride + 1) * h);
                if (raw == null || raw.Length < (stride + 1) * h)
                {
                    return null;
                }

                Color32[] result = new Color32[w * h];
                byte[] cur = new byte[stride];
                byte[] prev = new byte[stride];
                for (int y = 0; y < h; y++)
                {
                    int rp = y * (stride + 1);
                    int filter = raw[rp++];
                    for (int i = 0; i < stride; i++)
                    {
                        int x = raw[rp + i];
                        int a = i >= channels ? cur[i - channels] : 0;
                        int b = prev[i];
                        switch (filter)
                        {
                            case 0: break;
                            case 1: x += a; break;
                            case 2: x += b; break;
                            case 3: x += (a + b) >> 1; break;
                            case 4:
                                {
                                    int c = i >= channels ? prev[i - channels] : 0;
                                    int p = a + b - c;
                                    int pa = Math.Abs(p - a);
                                    int pb = Math.Abs(p - b);
                                    int pc = Math.Abs(p - c);
                                    x += (pa <= pb && pa <= pc) ? a : (pb <= pc ? b : c);
                                    break;
                                }
                            default: return null;
                        }
                        cur[i] = (byte)x;
                    }

                    int dst = (h - 1 - y) * w;
                    for (int px = 0; px < w; px++)
                    {
                        int o = px * channels;
                        Color32 col;
                        switch (colorType)
                        {
                            case 6:
                                col = new Color32(cur[o], cur[o + 1], cur[o + 2], cur[o + 3]);
                                break;
                            case 2:
                                col = new Color32(cur[o], cur[o + 1], cur[o + 2], 255);
                                break;
                            case 4:
                                col = new Color32(cur[o], cur[o], cur[o], cur[o + 1]);
                                break;
                            case 0:
                                col = new Color32(cur[o], cur[o], cur[o], 255);
                                break;
                            default:
                                {
                                    int pi = cur[o];
                                    int po = pi * 3;
                                    if (po + 2 >= palette.Length)
                                    {
                                        col = new Color32(0, 0, 0, 0);
                                    }
                                    else
                                    {
                                        byte alpha = (trns != null && pi < trns.Length) ? trns[pi] : (byte)255;
                                        col = new Color32(palette[po], palette[po + 1], palette[po + 2], alpha);
                                    }
                                    break;
                                }
                        }
                        result[dst + px] = col;
                    }

                    byte[] tmp = prev;
                    prev = cur;
                    cur = tmp;
                }
                return result;
            }

            private static byte[] InflateZlib(byte[] src, int expected)
            {
                if (src == null || src.Length < 3 || (src[0] & 0x0F) != 8 || (src[1] & 0x20) != 0)
                {
                    return null;
                }
                Inflater s = new Inflater();
                s.Src = src;
                s.Pos = 2;
                s.Out = new byte[Math.Max(expected, 1024)];
                try
                {
                    int last;
                    do
                    {
                        last = Bits(s, 1);
                        int type = Bits(s, 2);
                        if (type == 0)
                        {
                            Stored(s);
                        }
                        else if (type == 1)
                        {
                            Huffman lc;
                            Huffman dc;
                            FixedTables(out lc, out dc);
                            Codes(s, lc, dc);
                        }
                        else if (type == 2)
                        {
                            Dynamic(s);
                        }
                        else
                        {
                            return null;
                        }
                    }
                    while (last == 0);
                }
                catch (Exception)
                {
                    return null;
                }
                if (s.OutLen == s.Out.Length)
                {
                    return s.Out;
                }
                byte[] trimmed = new byte[s.OutLen];
                Buffer.BlockCopy(s.Out, 0, trimmed, 0, s.OutLen);
                return trimmed;
            }

            private static int Bits(Inflater s, int need)
            {
                int val = s.BitBuf;
                while (s.BitCnt < need)
                {
                    if (s.Pos >= s.Src.Length)
                    {
                        throw new Exception("png: out of input");
                    }
                    val |= s.Src[s.Pos++] << s.BitCnt;
                    s.BitCnt += 8;
                }
                s.BitBuf = val >> need;
                s.BitCnt -= need;
                return val & ((1 << need) - 1);
            }

            private static void Put(Inflater s, byte b)
            {
                if (s.OutLen >= s.Out.Length)
                {
                    Grow(s, 1);
                }
                s.Out[s.OutLen++] = b;
            }

            private static void Grow(Inflater s, int extra)
            {
                int size = Math.Max(s.Out.Length * 2, s.OutLen + extra);
                byte[] n = new byte[size];
                Buffer.BlockCopy(s.Out, 0, n, 0, s.OutLen);
                s.Out = n;
            }

            private static void Stored(Inflater s)
            {
                s.BitBuf = 0;
                s.BitCnt = 0;
                if (s.Pos + 4 > s.Src.Length)
                {
                    throw new Exception("png: stored header");
                }
                int len = s.Src[s.Pos] | (s.Src[s.Pos + 1] << 8);
                int nlen = s.Src[s.Pos + 2] | (s.Src[s.Pos + 3] << 8);
                s.Pos += 4;
                if (len != (~nlen & 0xFFFF) || s.Pos + len > s.Src.Length)
                {
                    throw new Exception("png: stored length");
                }
                if (s.OutLen + len > s.Out.Length)
                {
                    Grow(s, len);
                }
                Buffer.BlockCopy(s.Src, s.Pos, s.Out, s.OutLen, len);
                s.OutLen += len;
                s.Pos += len;
            }

            private static void Build(Huffman hf, byte[] lengths, int offset, int n)
            {
                hf.Symbol = new short[n];
                for (int i = 0; i < 16; i++)
                {
                    hf.Count[i] = 0;
                }
                for (int i = 0; i < n; i++)
                {
                    hf.Count[lengths[offset + i]]++;
                }
                hf.Count[0] = 0;
                short[] offs = new short[16];
                for (int len = 1; len < 15; len++)
                {
                    offs[len + 1] = (short)(offs[len] + hf.Count[len]);
                }
                for (int i = 0; i < n; i++)
                {
                    int l = lengths[offset + i];
                    if (l != 0)
                    {
                        hf.Symbol[offs[l]++] = (short)i;
                    }
                }
            }

            private static int DecodeSym(Inflater s, Huffman hf)
            {
                int code = 0;
                int first = 0;
                int index = 0;
                for (int len = 1; len < 16; len++)
                {
                    code |= Bits(s, 1);
                    int count = hf.Count[len];
                    if (code - count < first)
                    {
                        return hf.Symbol[index + (code - first)];
                    }
                    index += count;
                    first += count;
                    first <<= 1;
                    code <<= 1;
                }
                throw new Exception("png: bad code");
            }

            private static void Codes(Inflater s, Huffman lc, Huffman dc)
            {
                for (;;)
                {
                    int sym = DecodeSym(s, lc);
                    if (sym < 256)
                    {
                        Put(s, (byte)sym);
                    }
                    else if (sym == 256)
                    {
                        return;
                    }
                    else
                    {
                        sym -= 257;
                        if (sym >= 29)
                        {
                            throw new Exception("png: bad length");
                        }
                        int len = LenBase[sym] + Bits(s, LenExtra[sym]);
                        int ds = DecodeSym(s, dc);
                        if (ds >= 30)
                        {
                            throw new Exception("png: bad distance");
                        }
                        int dist = DistBase[ds] + Bits(s, DistExtra[ds]);
                        if (dist > s.OutLen)
                        {
                            throw new Exception("png: distance too far");
                        }
                        if (s.OutLen + len > s.Out.Length)
                        {
                            Grow(s, len);
                        }
                        byte[] o = s.Out;
                        int p = s.OutLen;
                        for (int i = 0; i < len; i++)
                        {
                            o[p] = o[p - dist];
                            p++;
                        }
                        s.OutLen = p;
                    }
                }
            }

            private static Huffman s_fixedLen;
            private static Huffman s_fixedDist;
            private static readonly object s_fixedLock = new object();

            private static void FixedTables(out Huffman lc, out Huffman dc)
            {
                lock (s_fixedLock)
                {
                    if (s_fixedLen == null)
                    {
                        byte[] l = new byte[320];
                        int i = 0;
                        for (; i < 144; i++) l[i] = 8;
                        for (; i < 256; i++) l[i] = 9;
                        for (; i < 280; i++) l[i] = 7;
                        for (; i < 288; i++) l[i] = 8;
                        Huffman fl = new Huffman();
                        Build(fl, l, 0, 288);
                        for (i = 0; i < 30; i++) l[i] = 5;
                        Huffman fd = new Huffman();
                        Build(fd, l, 0, 30);
                        s_fixedDist = fd;
                        s_fixedLen = fl;
                    }
                    lc = s_fixedLen;
                    dc = s_fixedDist;
                }
            }

            private static void Dynamic(Inflater s)
            {
                int nlen = Bits(s, 5) + 257;
                int ndist = Bits(s, 5) + 1;
                int ncode = Bits(s, 4) + 4;
                if (nlen > 286 || ndist > 30)
                {
                    throw new Exception("png: bad counts");
                }
                byte[] lengths = new byte[320];
                for (int i = 0; i < ncode; i++)
                {
                    lengths[(int)CodeOrder[i]] = (byte)Bits(s, 3);
                }
                Huffman lencode = new Huffman();
                Build(lencode, lengths, 0, 19);

                int index = 0;
                while (index < nlen + ndist)
                {
                    int sym = DecodeSym(s, lencode);
                    if (sym < 16)
                    {
                        lengths[index++] = (byte)sym;
                    }
                    else
                    {
                        int len = 0;
                        int rep;
                        if (sym == 16)
                        {
                            if (index == 0)
                            {
                                throw new Exception("png: repeat without length");
                            }
                            len = lengths[index - 1];
                            rep = 3 + Bits(s, 2);
                        }
                        else if (sym == 17)
                        {
                            rep = 3 + Bits(s, 3);
                        }
                        else
                        {
                            rep = 11 + Bits(s, 7);
                        }
                        if (index + rep > nlen + ndist)
                        {
                            throw new Exception("png: too many lengths");
                        }
                        while (rep-- > 0)
                        {
                            lengths[index++] = (byte)len;
                        }
                    }
                }

                Huffman lc = new Huffman();
                Build(lc, lengths, 0, nlen);
                Huffman dc = new Huffman();
                Build(dc, lengths, nlen, ndist);
                Codes(s, lc, dc);
            }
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
