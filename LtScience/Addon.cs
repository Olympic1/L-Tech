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

        #endregion

        #region Event Handlers

        // Loads the settings
        internal void Awake()
        {
            try
            {
                Settings.LoadSettings();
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
                Log.Info("Addon.Start");
                WindowSettings.OnClosedByWindow = OnSettingsClosedByWindow;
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

        // Leaving the scene: save settings, unhook everything, remove the button
        internal void OnDestroy()
        {
            try
            {
                if (Settings.loaded)
                    Settings.SaveSettings();

                GameEvents.onGameSceneSwitchRequested.Remove(OnGameSceneSwitchRequested);
                GameEvents.onGameSceneLoadRequested.Remove(OnGameSceneLoadRequested);

                GameEvents.onHideUI.Remove(OnHideUi);
                GameEvents.onShowUI.Remove(OnShowUi);
                StopCoroutine("SlowUpdate");

                // Handle toolbars
                GameEvents.onGUIApplicationLauncherReady.Remove(CreateToolbar);
                GameEvents.onGUIApplicationLauncherUnreadifying.Remove(OnAppLauncherUnreadifying);
                DestroyAppIcon();
                WindowSettings.OnClosedByWindow = null;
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
                WindowSettings.IsOpen ? _iconOn : _iconOff);

            if (WindowSettings.IsOpen)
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

        // Shows or hides the settings window and swaps the button icon. Closing with the button
        // reverts unsaved changes, as the window's Cancel does.
        private static void SetSettingsWindow(bool show)
        {
            if (show)
                WindowSettings.Open();
            else
                WindowSettings.Close();
            SetIcon(show);
        }

        private static void SetIcon(bool on)
        {
            if (_appButton != null)
                _appButton.SetTexture(on ? _iconOn : _iconOff);
        }

        // Save or Cancel closed the window: switch the button off without calling back
        private static void OnSettingsClosedByWindow()
        {
            if (_appButton != null)
                _appButton.SetFalse(false);
            SetIcon(false);
        }
        #region Background processing

        // Vessels that are not loaded (out of physics range or in another scene) have no part modules
        // running, so their Skylab experiments are advanced here on the saved snapshot. Loaded vessels,
        // packed or not, are handled by SkylabExperiment itself; touching their snapshot would count twice.
        private readonly List<Vessel> vesselsWithSkylab = new List<Vessel>();
        // Logged only when it changes, not every cycle
        private int _lastSkylabVesselCount = -1;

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
                if (vesselsWithSkylab.Count != _lastSkylabVesselCount)
                {
                    _lastSkylabVesselCount = vesselsWithSkylab.Count;
                    Log.Info("SlowUpdate, unloaded vessels with Skylab: " + vesselsWithSkylab.Count);
                }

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
            Settings.SaveSettings();
        }

        // Closes the settings window before the scene changes; unsaved changes are dropped.
        // Skylab windows belong to their part and close with it.
        private void OnGameSceneSwitchRequested(GameEvents.FromToAction<GameScenes, GameScenes> sceneData)
        {
            WindowSettings.Close();
            DestroyAppIcon();
        }

        // F2 hides the settings window with the rest of the UI
        private void OnShowUi()
        {
            WindowSettings.SetVisible(true);
        }

        private void OnHideUi()
        {
            WindowSettings.SetVisible(false);
        }
        #endregion

    }
}
