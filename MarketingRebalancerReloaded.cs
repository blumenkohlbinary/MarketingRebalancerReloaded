using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using System;
using UnityEngine;
using UnityEngine.UI;

namespace MarketingRebalancerReloaded
{
    [BepInPlugin(PLUGIN_GUID, PLUGIN_NAME, PLUGIN_VERSION)]
    [BepInProcess("Mad Games Tycoon 2.exe")]
    public class Plugin : BaseUnityPlugin
    {
        // GUID identisch zum Original für Config-Migration
        public const string PLUGIN_GUID    = "aerin.Mad_Games_Tycoon_2.plugins.MarketingRebalancer";
        public const string PLUGIN_NAME    = "Marketing Rebalancer Reloaded";
        public const string PLUGIN_VERSION = "1.1.0";

        internal static new ManualLogSource Logger;

        // ── Config: 0. MOD Settings ──
        public static ConfigEntry<bool> CFG_Enabled;

        // ── Config: 2. Additional Game Settings ──
        public static ConfigEntry<float> CFG_MaxHype;
        public static ConfigEntry<int>   CFG_BombasticAds;
        public static ConfigEntry<int>   CFG_Overhype;

        // ── Config: 1. Basic Game Settings (6 Typen x 4 Werte = 24 Einträge) ──
        // Index: 0=Posters, 1=GameMagazines, 2=Radio, 3=InternetAds, 4=TopStreamer, 5=TV
        public static ConfigEntry<float>[] CFG_MaxHypeMultiplier   = new ConfigEntry<float>[6];
        public static ConfigEntry<float>[] CFG_HypePromMultiplier  = new ConfigEntry<float>[6];
        public static ConfigEntry<float>[] CFG_WorkPointsMultiplier = new ConfigEntry<float>[6];
        public static ConfigEntry<float>[] CFG_PriceMultiplier     = new ConfigEntry<float>[6];

        private Harmony _harmony;

        private void Awake()
        {
            Logger = base.Logger;
            LoadConfig();

            _harmony = new Harmony(PLUGIN_GUID);
            try
            {
                _harmony.PatchAll();
                Logger.LogInfo($"{PLUGIN_NAME} v{PLUGIN_VERSION} loaded!");
            }
            catch (Exception ex)
            {
                Logger.LogError($"Error during patching: {ex.Message}\n{ex.StackTrace}");
            }
        }

        private void OnDestroy() => _harmony?.UnpatchSelf();

        private void LoadConfig()
        {
            // Sections + Keys identisch zum Original für nahtloses Upgrade
            const string sectionMod      = "0. MOD Settings";
            const string sectionBasic    = "1. Basic Game Settings";
            const string sectionAdditional = "2. Additional Game Settings";

            CFG_Enabled = Config.Bind(sectionMod, "Activate the MOD", true,
                "Enable or disable the mod entirely.");

            CFG_MaxHype = Config.Bind(sectionAdditional, "Maximum Hype Limit", 100f,
                "Global maximum hype for games and consoles. Default: 100");

            CFG_BombasticAds = Config.Bind(sectionAdditional, "Border line of Bombastic advertisement", 100,
                "If hype is below this value, the bombastic ads penalty is skipped entirely. Default: 100");

            CFG_Overhype = Config.Bind(sectionAdditional, "Customized Overhype", 100,
                "Overhype special marketing adds this amount to current hype (instead of forcing 200). Default: 100");

            // Per-Typ Multiplikatoren (identische Key-Namen zum Original)
            string[] typeNames = { "Posters", "Game magazines", "Radio", "Internet Ads", "Top Streamer", "TV" };

            for (int i = 0; i < 6; i++)
            {
                string t = typeNames[i];
                var range = new AcceptableValueRange<float>(0f, 100f);

                CFG_MaxHypeMultiplier[i] = Config.Bind(sectionBasic,
                    $"{t} : Maximum Hype : (Number)x", 1f,
                    new ConfigDescription("Multiplier for max hype cap of this campaign tier. Default: 1", range));

                CFG_HypePromMultiplier[i] = Config.Bind(sectionBasic,
                    $"{t} : Hype Promotion : (Number)x", 1f,
                    new ConfigDescription("Multiplier for hype gained per campaign. Default: 1", range));

                CFG_WorkPointsMultiplier[i] = Config.Bind(sectionBasic,
                    $"{t} : Work Points : (Number)x", 1f,
                    new ConfigDescription("Multiplier for work points required. Default: 1", range));

                CFG_PriceMultiplier[i] = Config.Bind(sectionBasic,
                    $"{t} : Price : (Number)x", 1f,
                    new ConfigDescription("Multiplier for campaign cost. Default: 1", range));
            }

            // Fix: Key-Name Inkonsistenz vom Original ("Internet ads" vs "Internet Ads")
            // Das Original hat "Internet ads : Price" (klein), alle anderen "Internet Ads" (groß)
            // Wir nutzen konsistent "Internet Ads" — BepInEx matched case-insensitive

            Config.SettingChanged += (sender, args) =>
            {
                Logger.LogInfo($"Config changed: [{args.ChangedSetting.Definition.Section}] " +
                               $"{args.ChangedSetting.Definition.Key} = {args.ChangedSetting.BoxedValue}");
            };
        }
    }

    // ═══════════════════════════════════════════════════════════════════
    //  Patches
    // ═══════════════════════════════════════════════════════════════════

    [HarmonyPatch]
    internal static class Patches
    {
        private const int CAMPAIGN_COUNT  = 6;
        private const int PRICE_UI_START  = 8;   // uiObjects[8..13] = Preise
        private const int HYPE_UI_START   = 16;  // uiObjects[16..21] = Hype-Texte

        // ── Cached Original-Werte (einmal lesen, dann multiplizieren) ──
        private static int[] _origGameMaxHype;
        private static int[] _origGameHypePro;
        private static int[] _origGameWorkPoints;
        private static int[] _origGamePreise;

        private static int[] _origKonsoleMaxHype;
        private static int[] _origKonsoleHypePro;
        private static int[] _origKonsoleWorkPoints;
        private static int[] _origKonsolePreise;

        // ═════════════════════════════════════════════════════════════
        //  Patch 1: gameScript.AddHype — Konfigurierbare Hype-Cap
        // ═════════════════════════════════════════════════════════════

        [HarmonyPrefix]
        [HarmonyPatch(typeof(gameScript), nameof(gameScript.AddHype))]
        static bool GameAddHype_Prefix(float f, gameScript __instance)
        {
            if (!Plugin.CFG_Enabled.Value) return true;

            float cap = Plugin.CFG_MaxHype.Value;

            if (__instance.hype <= cap)
            {
                __instance.hype += f;
                if (__instance.hype > cap)
                    __instance.hype = cap;
            }

            // Negative Werte auch über dem Cap erlauben (natürlicher Hype-Decay)
            if (__instance.hype > cap && f < 0f)
            {
                __instance.hype += f;
            }

            if (__instance.hype < 0f)
                __instance.hype = 0f;

            return false;
        }

        // ═════════════════════════════════════════════════════════════
        //  Patch 2: platformScript.AddHype — Hype-Cap für Konsolen
        //  [NEU] Fix K2: Original-Mod hat Konsolen komplett ignoriert
        // ═════════════════════════════════════════════════════════════

        [HarmonyPrefix]
        [HarmonyPatch(typeof(platformScript), nameof(platformScript.AddHype))]
        static bool PlatformAddHype_Prefix(float f, platformScript __instance)
        {
            if (!Plugin.CFG_Enabled.Value) return true;

            float cap = Plugin.CFG_MaxHype.Value;

            if (__instance.hype <= cap)
            {
                __instance.hype += f;
                if (__instance.hype > cap)
                    __instance.hype = cap;
            }

            if (__instance.hype > cap && f < 0f)
            {
                __instance.hype += f;
            }

            if (__instance.hype < 0f)
                __instance.hype = 0f;

            return false;
        }

        // ═════════════════════════════════════════════════════════════
        //  Patch 3: Menu_Marketing_GameKampagne.Init — Multiplikatoren
        //  Postfix statt Prefix: liest Inspector-Werte einmal, cached,
        //  dann multipliziert → kein Hardcoding von Vanilla-Defaults
        // ═════════════════════════════════════════════════════════════

        [HarmonyPostfix]
        [HarmonyPatch(typeof(Menu_Marketing_GameKampagne), nameof(Menu_Marketing_GameKampagne.Init))]
        static void GameKampagne_Init_Postfix(Menu_Marketing_GameKampagne __instance)
        {
            try
            {
                // Original-Werte einmalig cachen (aus Unity Inspector)
                if (_origGameMaxHype == null)
                {
                    _origGameMaxHype    = (int[])__instance.maxHype.Clone();
                    _origGameHypePro    = (int[])__instance.hypeProKampagne.Clone();
                    _origGameWorkPoints = (int[])__instance.workPoints.Clone();
                    _origGamePreise     = (int[])__instance.preise.Clone();
                }

                if (!Plugin.CFG_Enabled.Value)
                {
                    // Mod deaktiviert → Originalwerte wiederherstellen
                    RestoreArrays(__instance.maxHype, __instance.hypeProKampagne,
                                  __instance.workPoints, __instance.preise,
                                  _origGameMaxHype, _origGameHypePro,
                                  _origGameWorkPoints, _origGamePreise);
                    return;
                }

                // Multiplikatoren anwenden
                for (int i = 0; i < CAMPAIGN_COUNT && i < __instance.maxHype.Length; i++)
                {
                    __instance.maxHype[i]          = Mathf.RoundToInt(_origGameMaxHype[i]    * Plugin.CFG_MaxHypeMultiplier[i].Value);
                    __instance.hypeProKampagne[i]   = Mathf.RoundToInt(_origGameHypePro[i]    * Plugin.CFG_HypePromMultiplier[i].Value);
                    __instance.workPoints[i]        = Mathf.RoundToInt(_origGameWorkPoints[i]  * Plugin.CFG_WorkPointsMultiplier[i].Value);
                    __instance.preise[i]            = Mathf.RoundToInt(_origGamePreise[i]      * Plugin.CFG_PriceMultiplier[i].Value);
                }

                // UI-Texte aktualisieren (Original-Init hat sie mit alten Werten gesetzt)
                UpdateKampagneUI(__instance.uiObjects, __instance.maxHype, __instance.hypeProKampagne,
                                 __instance.preise, PRICE_UI_START, HYPE_UI_START);
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogError($"GameKampagne_Init_Postfix error: {ex.Message}");
            }
        }

        // ═════════════════════════════════════════════════════════════
        //  Patch 4: Menu_Marketing_KonsoleKampagne.Init — Konsolen
        //  [NEU] Fix K1: Gleiche Multiplikatoren für Konsolen-Marketing
        // ═════════════════════════════════════════════════════════════

        [HarmonyPostfix]
        [HarmonyPatch(typeof(Menu_Marketing_KonsoleKampagne), nameof(Menu_Marketing_KonsoleKampagne.Init))]
        static void KonsoleKampagne_Init_Postfix(Menu_Marketing_KonsoleKampagne __instance)
        {
            try
            {
                if (_origKonsoleMaxHype == null)
                {
                    _origKonsoleMaxHype    = (int[])__instance.maxHype.Clone();
                    _origKonsoleHypePro    = (int[])__instance.hypeProKampagne.Clone();
                    _origKonsoleWorkPoints = (int[])__instance.workPoints.Clone();
                    _origKonsolePreise     = (int[])__instance.preise.Clone();
                }

                if (!Plugin.CFG_Enabled.Value)
                {
                    RestoreArrays(__instance.maxHype, __instance.hypeProKampagne,
                                  __instance.workPoints, __instance.preise,
                                  _origKonsoleMaxHype, _origKonsoleHypePro,
                                  _origKonsoleWorkPoints, _origKonsolePreise);
                    return;
                }

                for (int i = 0; i < CAMPAIGN_COUNT && i < __instance.maxHype.Length; i++)
                {
                    __instance.maxHype[i]          = Mathf.RoundToInt(_origKonsoleMaxHype[i]    * Plugin.CFG_MaxHypeMultiplier[i].Value);
                    __instance.hypeProKampagne[i]   = Mathf.RoundToInt(_origKonsoleHypePro[i]    * Plugin.CFG_HypePromMultiplier[i].Value);
                    __instance.workPoints[i]        = Mathf.RoundToInt(_origKonsoleWorkPoints[i]  * Plugin.CFG_WorkPointsMultiplier[i].Value);
                    __instance.preise[i]            = Mathf.RoundToInt(_origKonsolePreise[i]      * Plugin.CFG_PriceMultiplier[i].Value);
                }

                // UI-Texte aktualisieren
                UpdateKampagneUI(__instance.uiObjects, __instance.maxHype, __instance.hypeProKampagne,
                                 __instance.preise, PRICE_UI_START, HYPE_UI_START);
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogError($"KonsoleKampagne_Init_Postfix error: {ex.Message}");
            }
        }

        // ═════════════════════════════════════════════════════════════
        //  Patch 5: Menu_Result_MarketingSpezial.Init — Selektiver Prefix
        //  Nur Case 2 (Overhype) + Case 100 (Bombastic Ads) abfangen.
        //  Cases 0, 1, 3, 4 → Vanilla-Logik läuft unverändert.
        //  Fix M2: Keine unnötige Verhaltensänderung mehr.
        // ═════════════════════════════════════════════════════════════

        [HarmonyPrefix]
        [HarmonyPatch(typeof(Menu_Result_MarketingSpezial), "Init")]
        static bool SpezialInit_Prefix(gameScript gS_, int kampagne,
            Menu_Result_MarketingSpezial __instance,
            mainScript ___mS_, textScript ___tS_, GUI_Main ___guiMain_,
            sfxScript ___sfx_)
        {
            if (!Plugin.CFG_Enabled.Value) return true;

            switch (kampagne)
            {
                case 2:
                    HandleOverhype(gS_, __instance, ___mS_, ___tS_, ___guiMain_, ___sfx_);
                    return false;

                case 100:
                    return HandleBombasticAds(gS_, __instance, ___mS_, ___tS_, ___guiMain_);

                default:
                    // Cases 0, 1, 3, 4 → Vanilla
                    return true;
            }
        }

        // ── Case 2: Overhype ──────────────────────────────────────
        // Original-Mod: hype += CFG_OVERHYPE (statt forced 200/300)
        // Vanilla: 50% nothing, 80% → hype=200, 20% → hype=300
        private static void HandleOverhype(gameScript gS_,
            Menu_Result_MarketingSpezial instance,
            mainScript mS_, textScript tS_, GUI_Main guiMain_, sfxScript sfx_)
        {
            try
            {
                if (!gS_)
                {
                    instance.BUTTON_Abbrechen();
                    return;
                }

                // Setup (identisch zu Vanilla)
                sfx_.PlaySound(54, true);
                instance.uiObjects[1].GetComponent<Text>().text = gS_.GetNameWithTag();
                instance.uiObjects[4].GetComponent<Image>().sprite =
                    guiMain_.uiObjects[294].GetComponent<Menu_MarketingSpezial>().sprites[2];
                gS_.specialMarketing[2] = -1;

                // Vorbedingung: muss in Entwicklung oder im Regal sein
                if (!gS_.inDevelopment && !gS_.schublade)
                {
                    instance.BUTTON_Abbrechen();
                    return;
                }

                // 50% Chance: nichts passiert
                if (UnityEngine.Random.Range(0, 100) > 50)
                {
                    instance.uiObjects[0].GetComponent<Text>().text = tS_.GetText(1430);
                    instance.uiObjects[2].GetComponent<Text>().text = "+0";
                    instance.uiObjects[3].GetComponent<Image>().sprite = guiMain_.uiSprites[33];
                    return;
                }

                // Achievement
                if (mS_.achScript_)
                    mS_.achScript_.SetAchivement(41);

                // Hype addieren statt erzwingen
                int overhype = Plugin.CFG_Overhype.Value;
                instance.uiObjects[0].GetComponent<Text>().text = tS_.GetText(1431);
                instance.uiObjects[2].GetComponent<Text>().text =
                    Mathf.RoundToInt(gS_.hype) + "+" + overhype;
                instance.uiObjects[3].GetComponent<Image>().sprite = guiMain_.uiSprites[33];
                gS_.hype += overhype;
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogError($"HandleOverhype error: {ex.Message}");
            }
        }

        // ── Case 100: Bombastic Ads ──────────────────────────────
        // Wenn Hype <= Threshold → Penalty überspringen (Menü schließen)
        // Wenn Hype > Threshold → Vanilla-Penalty laufen lassen
        // Returns: true = Vanilla ausführen, false = übersprungen
        private static bool HandleBombasticAds(gameScript gS_,
            Menu_Result_MarketingSpezial instance,
            mainScript mS_, textScript tS_, GUI_Main guiMain_)
        {
            try
            {
                int threshold = Plugin.CFG_BombasticAds.Value;

                if (gS_.hype <= threshold)
                {
                    // Penalty überspringen — Menü sofort schließen
                    if (gS_ && guiMain_.uiObjects[296].activeSelf)
                    {
                        guiMain_.DeactivateMenu(guiMain_.uiObjects[296]);
                        guiMain_.CloseMenu();
                    }
                    return false;
                }

                // Hype über Threshold → Vanilla-Penalty ausführen
                // (Vanilla: hype = 100, fans -= 2000+random)
                return true;
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogError($"HandleBombasticAds error: {ex.Message}");
                return true; // Bei Fehler: Vanilla laufen lassen
            }
        }

        // ═════════════════════════════════════════════════════════════
        //  Shared Helper: UI-Texte nach Array-Änderung aktualisieren
        //  Gilt für Game- und Konsole-Kampagne-Menüs (gleiche Struktur)
        // ═════════════════════════════════════════════════════════════

        /// <summary>
        /// Stellt die Original-Inspector-Werte wieder her (wenn Mod deaktiviert).
        /// </summary>
        private static void RestoreArrays(int[] maxHype, int[] hypePro, int[] workPts, int[] preise,
            int[] origMaxHype, int[] origHypePro, int[] origWorkPts, int[] origPreise)
        {
            for (int i = 0; i < CAMPAIGN_COUNT; i++)
            {
                maxHype[i] = origMaxHype[i];
                hypePro[i] = origHypePro[i];
                workPts[i] = origWorkPts[i];
                preise[i]  = origPreise[i];
            }
        }

        /// <summary>
        /// Aktualisiert die UI-Texte nach Array-Änderung.
        /// Nutzt GetMoney() für Preise und tS_.GetText(661) für lokalisiertes "Max".
        /// </summary>
        private static void UpdateKampagneUI(GameObject[] uiObjects,
            int[] maxHype, int[] hypeProKampagne, int[] preise,
            int priceStartIndex, int hypeStartIndex)
        {
            try
            {
                var main = GameObject.FindGameObjectWithTag("Main");
                if (main == null) return;

                var mS = main.GetComponent<mainScript>();
                var tS = main.GetComponent<textScript>();
                string maxLabel = (tS != null) ? tS.GetText(661) : "Max";

                for (int i = 0; i < CAMPAIGN_COUNT; i++)
                {
                    // Hype-Texte: "+" + hypeProKampagne + " (Max XX)"
                    int hypeIdx = hypeStartIndex + i;
                    if (hypeIdx < uiObjects.Length && uiObjects[hypeIdx] != null)
                    {
                        var text = uiObjects[hypeIdx].GetComponent<Text>();
                        if (text != null)
                            text.text = "+" + hypeProKampagne[i] + " (" + maxLabel + " " + maxHype[i] + ")";
                    }

                    // Preis-Texte: via GetMoney() (mit Währungssymbol)
                    if (mS != null)
                    {
                        int priceIdx = priceStartIndex + i;
                        if (priceIdx < uiObjects.Length && uiObjects[priceIdx] != null)
                        {
                            var text = uiObjects[priceIdx].GetComponent<Text>();
                            if (text != null)
                                text.text = mS.GetMoney(preise[i], true);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning($"UpdateKampagneUI error: {ex.Message}");
            }
        }
    }
}
