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

using System;
using System.Collections;
using KSP.UI.Screens;
using LtScience.Utilities;
using LtScience.Windows;
using UnityEngine;
using System.Collections.Generic;

namespace LtScience
{
    /// <summary>
    /// Main add-on, created anew in the Space Center and Flight scenes: toolbar button, settings window,
    /// the list of Skylab experiments, and background progress of experiments on unloaded vessels.
    /// </summary>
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

        // Repeating error latch: GUI errors are logged once instead of every frame
        internal static bool FrameErrTripped;

        // False while the UI is hidden (F2, or the hull camera taking a screenshot)
        internal static bool ShowUi = true;

        int settingsID;
        #endregion

        #region Event Handlers

        // Loads the settings and reserves the window id
        internal void Awake()
        {
            try
            {
                Settings.LoadSettings();

                settingsID = WindowHelper.NextWindowId("SkylabSettings");
            }
            catch (Exception ex)
            {
                Log.Error($"Addon.Awake. Error: {ex}");
            }
        }

        // Hooks up game events and the toolbar button, and starts the background processing
        internal void Start()
        {
            try
            {
                // Reset frame error latch, so errors in this scene get logged again
                FrameErrTripped = false;
                Log.Info("Addon.Start");
                GameEvents.onGameSceneSwitchRequested.Add(OnGameSceneSwitchRequested);

                // Handle toolbar: add the button now if the launcher is ready, and again whenever it is rebuilt
                GameEvents.onGUIApplicationLauncherReady.Add(CreateToolbar);
                GameEvents.onGUIApplicationLauncherUnreadifying.Add(OnAppLauncherUnreadifying);
                if (ApplicationLauncher.Ready)
                    CreateToolbar();

                GameEvents.onGameSceneLoadRequested.Add(OnGameSceneLoadRequested);
                GameEvents.onShowUI.Add(OnShowUi);
                GameEvents.onHideUI.Add(OnHideUi);
                InitExperiments();

                StartCoroutine("SlowUpdate");
            }
            catch (Exception ex)
            {
                Log.Error($"Addon.Start. Error: {ex}");
            }
        }

        // All Skylab experiments, by experiment id
        static public Dictionary<string, Modules.Experiment> experiments = new Dictionary<string, Modules.Experiment>();

        private static bool _experimentsLoaded;

        /// <summary>
        /// Reads the L-Tech experiments (EXPERIMENT_DEFINITION nodes with an LTECH node) once.
        /// Called from everywhere that needs them, because part modules can load before this addon starts.
        /// </summary>
        internal static void InitExperiments()
        {
            if (!_experimentsLoaded && GameDatabase.Instance != null)
            {
                _experimentsLoaded = true;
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

                        experiments[data.name] = data;
                    }
                }
                Log.Info("Addon.InitExperiments, count: " + experiments.Count);
            }
        }

        // Leaving the scene: save settings, unhook everything, remove the button and input locks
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

        // Adds the L-Tech button to the stock toolbar (Space Center and Flight); it opens the settings window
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

        // Shows or hides the settings window and swaps the button icon. Closing without Save
        // (x, toolbar button) reverts the changes, as the close button's tooltip says.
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

        // Draws the settings window (IMGUI), with the stock KSP skin unless the alternative skin is chosen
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
                    // OnGUI runs several times per frame: log once
                    if (!FrameErrTripped)
                    {
                        Log.Error($"Addon.OnGUI. Error: {ex}");
                        FrameErrTripped = true;
                    }
                }
            }
        }
        #region Background processing

        // Vessels that are not loaded (out of physics range or in another scene) have no part modules
        // running, so their Skylab experiments are advanced here on the saved snapshot. Loaded vessels,
        // packed or not, are handled by SkylabExperiment itself; touching their snapshot would count twice.
        private readonly List<Vessel> vesselsWithSkylab = new List<Vessel>();

        private void FindVesselsWithSkylab()
        {
            vesselsWithSkylab.Clear();
            if (FlightGlobals.Vessels == null)
                return;

            for (int vesselIdx = 0; vesselIdx < FlightGlobals.Vessels.Count; vesselIdx++)
            {
                Vessel v = FlightGlobals.Vessels[vesselIdx];
                if (v == null || v.loaded || v.protoVessel == null)
                    continue;

                for (int i = 0; i < v.protoVessel.protoPartSnapshots.Count; i++)
                {
                    if (v.protoVessel.protoPartSnapshots[i].FindModule("SkylabExperiment") != null)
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
                // Rebuilt every cycle: vessels load, unload, dock, undock and get destroyed all the time
                FindVesselsWithSkylab();
                Log.Info("SlowUpdate, unloaded vessels with Skylab: " + vesselsWithSkylab.Count);

                for (int vesselIdx = 0; vesselIdx < vesselsWithSkylab.Count; vesselIdx++)
                {
                    Vessel v = vesselsWithSkylab[vesselIdx];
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
        private static void ProcessUnloadedVessel(Vessel v)
        {
            double now = Planetarium.GetUniversalTime();
            ExperimentSituations situation = ScienceUtil.GetExperimentSituation(v);

            foreach (ProtoPartSnapshot ppsSkylab in v.protoVessel.protoPartSnapshots)
            {
                ProtoPartModuleSnapshot pms = ppsSkylab.FindModule("SkylabExperiment");
                if (pms == null)
                    continue;

                foreach (ConfigNode dataNode in pms.moduleValues.GetNodes(Modules.ExpStatus.EXPERIMENT_STATUS))
                {
                    Modules.ExpStatus data = Modules.ExpStatus.Load(dataNode);
                    if (!data.active || !experiments.TryGetValue(data.expId, out Modules.Experiment experiment))
                        continue;

                    // Unloaded vessels keep the biome they had; only body and situation can change
                    var current = new Modules.ActiveExperiment(data.expId, v.mainBody.bodyName, situation, data.biome);
                    if (current.KeyUnpacked(data.expId) == data.key && data.processedResource < experiment.resourceAmtRequired)
                    {
                        double delta = data.lastTimeUpdated > 0 ? now - data.lastTimeUpdated : 0;
                        double amtNeeded = Modules.SkylabExperiment.ResourceNeeded(experiment, data.processedResource, delta);

                        // Take from the Skylab part first, then from the rest of the vessel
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

        /// <summary>Takes up to <paramref name="amount"/> of a resource from a part snapshot; returns what is still missing.</summary>
        private static double DrainResource(ProtoPartSnapshot pps, string resourceName, double amount)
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

        #endregion

        // Save settings on scene changes
        private void OnGameSceneLoadRequested(GameScenes requestedScene)
        {
            // Changes in a settings window that is still open were not saved
            if (WindowSettings.showWindow)
                Settings.RestoreSnapshot();
            Settings.SaveSettings();
        }

        // Closes all L-Tech windows before the scene changes
        private void OnGameSceneSwitchRequested(GameEvents.FromToAction<GameScenes, GameScenes> sceneData)
        {
            // Skylab windows belong to their part and close with it; unsaved settings changes are dropped
            if (WindowSettings.showWindow)
                Settings.RestoreSnapshot();
            WindowSettings.showWindow = false;
            ClickThroughLock.ReleaseAll();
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
            // The window is no longer drawn, so its lock would never be released by Display
            ClickThroughLock.Release(SettingsLockId);
        }

        // Opens/closes the settings window from code (the window's close, save and cancel buttons)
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

        // Shows the settings window when it is open and the UI is visible; "step" says where an error happened
        private void Display()
        {
            string step = string.Empty;
            try
            {
                step = "0 - Start";
                if (ShowUi && !Utils.IsPauseMenuOpen())
                {
                    step = "2 - Can show settings window - true";
                    if (WindowSettings.showWindow)
                    {
                        step = "3 - Show settings window";
                        WindowSettings.position = ClickThroughLock.Window(SettingsLockId, settingsID, WindowSettings.position, WindowSettings.Display, KSP.Localization.Localizer.Format("#autoLOC_LTech_Settings_001"), GUILayout.MinHeight(20));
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
        }

        // Keeps a window fully on screen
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

    }
}
