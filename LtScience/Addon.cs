/*
 * L-Tech Scientific Industries Continued
 * Copyright © 2015-2018, Arne Peirs (Olympic1)
 * Copyright © 2016-2018, Jonathan Bayer (linuxgurugamer)
 * 
 * Kerbal Space Program is Copyright © 2011-2018 Squad. See https://kerbalspaceprogram.com/.
 * This project is in no way associated with nor endorsed by Squad.
 * 
 * This file is part of Olympic1's L-Tech (Continued). Original author of L-Tech is 'ludsoe' on the KSP Forums.
 * This file was not part of the original L-Tech but was written by Arne Peirs.
 * Copyright © 2015-2018, Arne Peirs (Olympic1)
 * 
 * Continues to be licensed under the MIT License.
 * See <https://opensource.org/licenses/MIT> for full details.
 */

using KSP.Localization;
using System;
using System.Collections;
using KSP.UI.Screens;
using LtScience.Utilities;
using LtScience.Windows;
using UnityEngine;

using System.Collections.Generic;
using System.Linq;

namespace LtScience
{
    [KSPAddon(KSPAddon.Startup.FlightAndKSC, false)]
    internal class Addon : MonoBehaviour
    {
        #region Properties

        // Stock toolbar (ApplicationLauncher) integration
        private static ApplicationLauncherButton _appButton;
        private static Texture2D _iconOn;
        private static Texture2D _iconOff;

        // Toolbar icons, loaded by the GameDatabase
        private const string IconOffPath = "LTech/Icons/LT_stock_off";
        private const string IconOnPath = "LTech/Icons/LT_stock_on";

        // Click-through lock for the settings window
        private const string SettingsLockId = "LTech_SettingsWindow";

        // Repeating error latch
        internal static bool FrameErrTripped;

        // Camera UI toggle
        internal static bool ShowUi = true;

        // Makes instance available via reflection
        public static Addon Instance;

        int settingsID, windowSkylabID;
        #endregion

        #region Constructor

        public Addon()
        {
            Instance = this;
        }

        #endregion

        #region Event Handlers

        private void DummyVoid()
        {
            // This is used for the Stock toolbar. Some delegates are not needed.
        }

        internal void Awake()
        {
            try
            {
                //if (HighLogic.LoadedScene != GameScenes.SPACECENTER && !HighLogic.LoadedSceneIsFlight)
                //    return;

                Settings.LoadSettings();

                settingsID = WindowHelper.NextWindowId("SkylabSettings");
                windowSkylabID = WindowHelper.NextWindowId("WinSkylab");
            }
            catch (Exception ex)
            {
                Log.Error($"Addon.Awake. Error: {ex}");
            }
        }

        internal void Start()
        {
            try
            {
                // Reset frame error latch if set
                //if (FrameErrTripped)
                FrameErrTripped = false;
                Log.Info("Addon.Start");
                // Instantiate event handlers
                GameEvents.onGameSceneSwitchRequested.Add(OnGameSceneSwitchRequested);

                // Handle toolbar: add the button now if the launcher is ready, and again whenever it is rebuilt
                GameEvents.onGUIApplicationLauncherReady.Add(CreateToolbar);
                GameEvents.onGUIApplicationLauncherUnreadifying.Add(OnAppLauncherUnreadifying);
                if (ApplicationLauncher.Ready)
                    CreateToolbar();

                // If we are not in flight, the rest does not get done!
                //if (!HighLogic.LoadedSceneIsFlight)
                //    return;

                GameEvents.onGameSceneLoadRequested.Add(OnGameSceneLoadRequested);
                GameEvents.onShowUI.Add(OnShowUi);
                GameEvents.onHideUI.Add(OnHideUi);
                GameEvents.onVesselCreate.Add(onVesselCreate);
                GameEvents.onVesselDestroy.Add(onVesselDestroy);
                InitExperiments();

                FindVesselsWithSkylab();

                StartCoroutine("SlowUpdate");
            }
            catch (Exception ex)
            {
                Log.Error($"Addon.Start. Error: {ex}");
            }
        }

        static public Dictionary<string, Modules.Experiment> experiments = new Dictionary<string, Modules.Experiment>();

        void InitExperiments()
        {
            Log.Info("Addon.InitExperiment, count: " + experiments.Count);
            if (experiments.Count == 0)
            {
                ConfigNode[] allExperiment = GameDatabase.Instance.GetConfigNodes("EXPERIMENT_DEFINITION");
                foreach (var n in allExperiment)
                {
                    if (n.HasNode("LTECH"))
                    {
                        string id = "";
                        uint biomeMask = 0, situationMask = 0;

                        n.TryGetValue("id", ref id);
                        n.TryGetValue("biomeMask", ref biomeMask);
                        n.TryGetValue("situationMask", ref situationMask);
                        Log.Info("EXPERIMENT_DEFINITION, id: " + id);

                        ConfigNode node = n.GetNode("LTECH");
                        var data = new LtScience.Modules.Experiment().Load(id, node);
                        data.biomeMask = biomeMask;
                        data.situationMask = situationMask;

                        experiments.Add(data.name, data);
                    }
                }
            }
        }
        void onVesselCreate(Vessel v)
        {
            FindVesselsWithSkylab();
        }
        void onVesselDestroy(Vessel v)
        {
            FindVesselsWithSkylab(v);
        }

        internal void OnDestroy()
        {
            try
            {
                if (Settings.loaded)
                {
                    if (WindowSettings.showWindow)
                        Settings.RestoreSnapshot();
                    Settings.SaveSettings();
                }

                GameEvents.onGameSceneSwitchRequested.Remove(OnGameSceneSwitchRequested);
                GameEvents.onGameSceneLoadRequested.Remove(OnGameSceneLoadRequested);
                GameEvents.onVesselCreate.Remove(onVesselCreate);
                GameEvents.onVesselDestroy.Remove(onVesselDestroy);

                GameEvents.onHideUI.Remove(OnHideUi);
                GameEvents.onShowUI.Remove(OnShowUi);
                StopCoroutine("SlowUpdate");

                // Handle toolbars
                GameEvents.onGUIApplicationLauncherReady.Remove(CreateToolbar);
                GameEvents.onGUIApplicationLauncherUnreadifying.Remove(OnAppLauncherUnreadifying);
                DestroyAppIcon();

                ClickThroughLock.ReleaseAll();
            }
            catch (Exception ex)
            {
                Log.Error($"Addon.OnDestroy. Error: {ex}");
            }
        }

        internal const string MODID = "LTech";
        internal const string MODNAME = "L-Tech";

        private void CreateToolbar()
        {
            if (_appButton != null || ApplicationLauncher.Instance == null)
                return;

            if (_iconOn == null)
                _iconOn = GameDatabase.Instance.GetTexture(IconOnPath, false);
            if (_iconOff == null)
                _iconOff = GameDatabase.Instance.GetTexture(IconOffPath, false);

            _appButton = ApplicationLauncher.Instance.AddModApplication(
                OnAppButtonTrue, OnAppButtonFalse,
                null, null, null, null,
                ApplicationLauncher.AppScenes.SPACECENTER | ApplicationLauncher.AppScenes.FLIGHT,
                WindowSettings.showWindow ? _iconOn : _iconOff);

            if (WindowSettings.showWindow)
                _appButton.SetTrue(false);
        }

        private void OnAppLauncherUnreadifying(GameScenes scene)
        {
            DestroyAppIcon();
        }

        private static void DestroyAppIcon()
        {
            if (_appButton != null && ApplicationLauncher.Instance != null)
                ApplicationLauncher.Instance.RemoveModApplication(_appButton);
            _appButton = null;
        }

        private static void OnAppButtonTrue()
        {
            SetSettingsWindow(true);
        }

        private static void OnAppButtonFalse()
        {
            SetSettingsWindow(false);
        }

        // Shows or hides the settings window and swaps the button icon. Opening remembers the values;
        // closing without Save (x, Cancel, toolbar button) puts them back, as the tooltips say.
        private static void SetSettingsWindow(bool show)
        {
            if (show && !WindowSettings.showWindow)
                Settings.TakeSnapshot();
            else if (!show && WindowSettings.showWindow)
                Settings.RestoreSnapshot();
            WindowSettings.showWindow = show;
            if (_appButton != null)
                _appButton.SetTexture(show ? _iconOn : _iconOff);
            if (!show)
                ClickThroughLock.Release(SettingsLockId);
        }

        internal void OnGUI()
        {
            if (ShowUi)
            {
                try
                {
                    if (!HighLogic.CurrentGame.Parameters.CustomParams<LTech_1>().useAltSkin)
                        GUI.skin = HighLogic.Skin;

                    Style.SetupGuiStyles();
                    Display();
                }
                catch (Exception ex)
                {
                    Log.Error($"Addon.OnGUI. Error: {ex}");
                }
            }
        }
        // Vessels that are not loaded (out of physics range or in another scene) have no part modules running,
        // so their Skylab experiments are advanced here on the saved snapshot. Loaded vessels, packed (time warp)
        // or not, are handled by SkylabExperiment itself: touching their snapshot as well would count twice.
        List<Vessel> vesselsWithSkylab = new List<Vessel>();
        void FindVesselsWithSkylab(Vessel vesselDestroyed = null)
        {
            Log.Info("Addon.FindVesselsWithSkylab");

            vesselsWithSkylab.Clear();
            if (FlightGlobals.Vessels == null)
                return;

            for (int vesselIdx = 0; vesselIdx < FlightGlobals.Vessels.Count; vesselIdx++)
            {
                Vessel v = FlightGlobals.Vessels[vesselIdx];
                if (v == null || v.loaded || v.protoVessel == null)
                    continue;
                if (vesselDestroyed != null && v.persistentId == vesselDestroyed.persistentId)
                {
                    Log.Info("Ignoring destroyed vessel: " + vesselDestroyed.vesselName);
                    continue;
                }
                for (int i2 = 0; i2 < v.protoVessel.protoPartSnapshots.Count; i2++)
                {
                    ProtoPartSnapshot p = v.protoVessel.protoPartSnapshots[i2];
                    var pms = p.FindModule("SkylabExperiment");
                    if (pms != null)
                    {
                        vesselsWithSkylab.Add(v);
                        break;
                    }
                }
            }
        }
        IEnumerator SlowUpdate()
        {
            Log.Info("Addon.SlowUpdate started");
            while (true)
            {
                // Rebuilt every cycle: vessels load, unload, dock, undock and get destroyed all the time.
                // A copy is used, as the vessel events can rebuild the list while this loop yields.
                FindVesselsWithSkylab();
                Vessel[] vessels = vesselsWithSkylab.ToArray();
                Log.Info("SlowUpdate, unloaded vessels with Skylab: " + vessels.Length);

                foreach (var v in vessels)
                {
                    // The vessel may have been loaded or destroyed while we yielded
                    if (v != null && !v.loaded && v.protoVessel != null)
                    {
                        try
                        {
                            ProcessUnloadedVessel(v);
                        }
                        catch (Exception ex)
                        {
                            Log.Error("Addon.SlowUpdate, vessel " + v.vesselName + ". Error: " + ex);
                        }
                    }
                    // Being a nice citizen by yielding after each vessel is processed
                    yield return null;
                }
                yield return new WaitForSecondsRealtime(5.0f);
            }
        }

        // Advances every active experiment in the vessel's Skylab parts, working on the saved snapshot
        static void ProcessUnloadedVessel(Vessel v)
        {
            double now = Planetarium.GetUniversalTime();

            // Look at all the parts in the vessel
            foreach (ProtoPartSnapshot ppsSkylab in v.protoVessel.protoPartSnapshots)
            {
                // Find the part(s) which have the SkylabExperiment
                ProtoPartModuleSnapshot pms = ppsSkylab.FindModule("SkylabExperiment");
                if (pms == null)
                    continue;

                // Loop through all nodes which are active experiments; the nodes are changed in place
                foreach (ConfigNode dataNode in pms.moduleValues.GetNodes(Modules.ExpStatus.EXPERIMENT_STATUS))
                {
                    Modules.ExpStatus data = Modules.ExpStatus.Load(dataNode);
                    if (!data.active || !experiments.ContainsKey(data.expId))
                        continue;
                    Modules.Experiment experiment = experiments[data.expId];

                    // Unloaded vessels keep the biome they had; only body and situation can change
                    var activeExperiment = new Modules.ActiveExperiment(data.expId, v.mainBody.bodyName, ScienceUtil.GetExperimentSituation(v), data.biome);

                    if (activeExperiment.KeyUnpacked(data.expId) == data.key && data.processedResource < experiment.resourceAmtRequired)
                    {
                        double delta = data.lastTimeUpdated > 0 ? now - data.lastTimeUpdated : 0;
                        double resourceRequest = delta / Planetarium.fetch.fixedDeltaTime;

                        // The same KCT efficiency multiplier as on a loaded vessel
                        double amtNeeded = Math.Min(
                            experiment.resourceUsageRate * resourceRequest * KCT_Interface.ResearchTimeAdjustment(),
                            experiment.resourceAmtRequired - data.processedResource);
                        amtNeeded = Math.Max(0, amtNeeded);

                        // Look at the Skylab part first, then at the rest of the vessel
                        double remaining = DrainResource(ppsSkylab, experiment.neededResourceName, amtNeeded);
                        foreach (ProtoPartSnapshot pps in v.protoVessel.protoPartSnapshots)
                        {
                            if (remaining <= 0)
                                break;
                            if (pps != ppsSkylab)
                                remaining = DrainResource(pps, experiment.neededResourceName, remaining);
                        }

                        data.processedResource += amtNeeded - remaining;
                        Log.Info("processedResource: " + data.processedResource);
                    }

                    // Also while paused (situation changed), so the paused time is never counted later
                    data.lastTimeUpdated = now;
                    data.Save(dataNode);
                }
            }
        }

        // Takes up to amount of a resource from a part snapshot; returns what is still missing
        static double DrainResource(ProtoPartSnapshot pps, string resourceName, double amount)
        {
            foreach (ProtoPartResourceSnapshot resource in pps.resources)
            {
                // A tank the player locked (flow off) is left alone, as in flight
                if (resource.resourceName != resourceName || !resource.flowState)
                    continue;

                double taken = Math.Min(resource.amount, amount);
                resource.amount -= taken;
                return amount - taken;
            }
            return amount;
        }

        // Save settings on scene changes
        private void OnGameSceneLoadRequested(GameScenes requestedScene)
        {
            // Changes in a settings window that is still open were not saved
            if (WindowSettings.showWindow)
                Settings.RestoreSnapshot();
            Settings.SaveSettings();
        }

        private void OnGameSceneSwitchRequested(GameEvents.FromToAction<GameScenes, GameScenes> sceneData)
        {
            if (WindowSettings.showWindow)
                Settings.RestoreSnapshot();
            WindowSettings.showWindow = false;
            var windows = GetComponents<WindowSkylab>();
            foreach (var w in windows)
                Destroy(w);


            // Since the changes to Startup options, OnDestroy is not being called when a scene change occurs. Startup is being called when the proper scene is loaded.
            // Let's do some cleanup of the app icons here as well to be sure we only have the icons we want.
            DestroyAppIcon();
        }

        // Camera UI toggle handlers
        private void OnShowUi()
        {
            ShowUi = true;
        }

        private void OnHideUi()
        {
            ShowUi = false;
        }

        // Toolbar button click handler
        internal static void OnToolbarButtonToggle()
        {
            try
            {
                // Go through the button so its state stays in sync; it calls SetSettingsWindow back
                if (_appButton == null)
                    SetSettingsWindow(!WindowSettings.showWindow);
                else if (WindowSettings.showWindow)
                    _appButton.SetFalse(true);
                else
                    _appButton.SetTrue(true);
            }
            catch (Exception ex)
            {
                Log.Error($"Addon.OnToolbarButtonToggle. Error: {ex}");
            }
        }

        #endregion

        #region GUI Methods

        private void Display()
        {
            string step = string.Empty;
            try
            {
                step = "0 - Start";
                if ( /* (HighLogic.LoadedScene == GameScenes.SPACECENTER || HighLogic.LoadedSceneIsFlight) && */
                    ShowUi && !Utils.IsPauseMenuOpen())
                {
                    step = "2 - Can show settings window - true";
                    if (WindowSettings.showWindow)
                    {
                        step = "3 - Show settings window";
                        WindowSettings.position = ClickThroughLock.Window(SettingsLockId, settingsID, WindowSettings.position, WindowSettings.Display, WindowSettings.title, GUILayout.MinHeight(20));
                    }
                    else
                    {
                        step = "3 - Hide settings window";
                        WindowSettings.showWindow = false;
                        ClickThroughLock.Release(SettingsLockId);
                    }
                }
                else
                {
                    step = "2 - Can show settings window - false";
                    ClickThroughLock.Release(SettingsLockId);
                }

#if false
                step = "1 - Show Interface";
                if (Utils.CanShowSkylab())
                {
                    step = "4 - Can show Skylab window - true";
                    if (WindowSkylab.showWindow)
                    {
                        step = "5 - Show Skylab window";
                        WindowSkylab.position = GUILayout.Window(windowSkylabID, WindowSkylab.position, WindowSkylab.Display, WindowSkylab.title, GUILayout.MinHeight(20));
                    }
                    else
                    {
                        step = "5 - Hide Skylab window";
                        WindowSkylab.showWindow = false;
                    }
                }
                else
                {
                    step = "4 - Can show Skylab window - false";
                }
#endif
            }
            catch (Exception ex)
            {
                if (!FrameErrTripped)
                {
                    Log.Error($"Addon.Display at or near step: {step}. Error: {ex.Message}\r\n\r\n{ex.StackTrace}");
                    FrameErrTripped = true;
                }
            }
        }

        internal static void RepositionWindows()
        {
            RepositionWindow(ref WindowSettings.position);
            //RepositionWindow(ref WindowSkylab.position);
        }

        internal static void RepositionWindow(ref Rect position)
        {
            if (position.x < 0)
                position.x = 0;

            if (position.y < 0)
                position.y = 0;

            if (position.xMax > Screen.width)
                position.x = Screen.width - position.width;

            if (position.yMax > Screen.height)
                position.y = Screen.height - position.height;
        }

        #endregion

        #region Action Methods

        #endregion
    }
}
