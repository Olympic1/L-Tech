/*
 * L-Tech Scientific Industries Continued
 * Copyright © 2015-2026, Arne Peirs (Olympic1)
 * Copyright © 2016-2026, Jonathan Bayer (linuxgurugamer)
 *
 * Kerbal Space Program is Copyright © 2011-2022 Squad. See https://kerbalspaceprogram.com/.
 * This project is in no way associated with nor endorsed by Squad.
 *
 * This file is part of Olympic1's L-Tech (Continued). Original author of L-Tech is 'ludsoe' on the KSP Forums.
 * This file was not part of the original L-Tech but was written by Arne Peirs.
 * Copyright © 2015-2026, Arne Peirs (Olympic1)
 *
 * Continues to be licensed under the MIT License.
 * See <https://opensource.org/licenses/MIT> for full details.
 */

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using KSP.UI.Screens;
using LtScience.CareerContracts.StoryContracts;
using LtScience.Modules.Skylab;
using LtScience.Utilities;
using LtScience.Utilities.Radiation;
using LtScience.Windows;
using UnityEngine;

namespace LtScience;

/// <summary>
/// Main add-on, created anew in the Space Center and Flight scenes: toolbar button, settings window, the list of Skylab experiments, and background progress of experiments on unloaded vessels.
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

    /// <summary>
    /// Reads the L-Tech settings file
    /// </summary>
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

    /// <summary>
    /// Hooks up the toolbar button, the scene and UI events and the background processing of the Skylab experiments
    /// </summary>
    internal void Start()
    {
        try
        {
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

            StartCoroutine(nameof(SlowUpdate));

            // The next chapter of a story, when the player declined it before or did not have the parts yet
            if (HighLogic.LoadedScene == GameScenes.SPACECENTER)
                StartCoroutine(Stories.OfferNext());
        }
        catch (Exception ex)
        {
            Log.Error($"Addon.Start. Error: {ex}");
        }
    }

    /// <summary>
    /// All Skylab experiments, by experiment id
    /// </summary>
    public static readonly Dictionary<string, Experiment> Experiments = [];

    /// <summary>
    /// The experiments were read
    /// </summary>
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
            ConfigNode[] allExperiment = GameDatabase.Instance.GetConfigNodes(Experiment.DefinitionNode);

            foreach (ConfigNode n in allExperiment)
            {
                if (n.HasNode(Experiment.LTechNode))
                {
                    Experiment data = Experiment.Load(n);
                    Experiments[data.Name] = data;
                }
            }

            Log.Info("Skylab experiments: " + string.Join(", ", Experiments.Keys));
        }
    }

    /// <summary>
    /// Leaving the scene: save settings, unhook everything, remove the button
    /// </summary>
    internal void OnDestroy()
    {
        try
        {
            if (Settings.Loaded)
                Settings.SaveSettings();

            GameEvents.onGameSceneSwitchRequested.Remove(OnGameSceneSwitchRequested);
            GameEvents.onGameSceneLoadRequested.Remove(OnGameSceneLoadRequested);

            GameEvents.onHideUI.Remove(OnHideUi);
            GameEvents.onShowUI.Remove(OnShowUi);
            StopCoroutine(nameof(SlowUpdate));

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

    /// <summary>
    /// Adds the L-Tech button to the stock toolbar (Space Center, Flight and the map view), once the toolbar is ready; it opens the settings window
    /// </summary>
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
            ApplicationLauncher.AppScenes.SPACECENTER | ApplicationLauncher.AppScenes.FLIGHT | ApplicationLauncher.AppScenes.MAPVIEW,
            WindowSettings.IsOpen ? _iconOn : _iconOff);

        if (WindowSettings.IsOpen)
            _appButton.SetTrue(false);
    }

    /// <summary>
    /// The toolbar is going away (scene change): removes the button
    /// </summary>
    /// <param name="scene">The scene the game goes to</param>
    private void OnAppLauncherUnreadifying(GameScenes scene)
    {
        DestroyAppIcon();
    }

    /// <summary>
    /// Removes the settings button from the toolbar
    /// </summary>
    private static void DestroyAppIcon()
    {
        if (_appButton != null && ApplicationLauncher.Instance != null)
            ApplicationLauncher.Instance.RemoveModApplication(_appButton);

        _appButton = null;
    }

    /// <summary>
    /// The toolbar button was switched on: opens the settings window
    /// </summary>
    private static void OnAppButtonTrue()
    {
        SetSettingsWindow(true);
    }

    /// <summary>
    /// The toolbar button was switched off: closes the settings window
    /// </summary>
    private static void OnAppButtonFalse()
    {
        SetSettingsWindow(false);
    }

    /// <summary>
    /// Shows or hides the settings window and swaps the button icon.
    /// Closing with the button reverts unsaved changes, as the window's Cancel does.
    /// </summary>
    /// <param name="show">True to show the window</param>
    private static void SetSettingsWindow(bool show)
    {
        if (show)
            WindowSettings.Open();
        else
            WindowSettings.Close();

        SetIcon(show);
    }

    /// <summary>
    /// The button icon for an open (on) or closed settings window
    /// </summary>
    /// <param name="on">True while the settings window is open</param>
    private static void SetIcon(bool on)
    {
        if (_appButton != null)
            _appButton.SetTexture(on ? _iconOn : _iconOff);
    }

    /// <summary>
    /// Save or Cancel closed the window: switch the button off without calling back
    /// </summary>
    private static void OnSettingsClosedByWindow()
    {
        if (_appButton != null)
            _appButton.SetFalse(false);

        SetIcon(false);
    }

    #region Background processing

    /// <summary>
    /// Vessels that are not loaded (out of physics range or in another scene) have no part modules running, so their Skylab experiments are advanced here on the saved snapshot.
    /// Loaded vessels, packed or not, are handled by SkylabExperiment itself; touching their snapshot would count twice.
    /// </summary>
    private readonly List<Vessel> _vesselsWithSkylab = [];

    /// <summary>
    /// The number of vessels with a Skylab in the last cycle: logged only when it changes
    /// </summary>
    private int _lastSkylabVesselCount = -1;

    /// <summary>
    /// Collects the unloaded vessels that have a Skylab experiment part
    /// </summary>
    private void FindVesselsWithSkylab()
    {
        _vesselsWithSkylab.Clear();

        if (FlightGlobals.Vessels == null)
            return;

        foreach (Vessel v in FlightGlobals.Vessels)
        {
            if (v == null || v.loaded || v.protoVessel == null)
                continue;

            foreach (ProtoPartSnapshot t in v.protoVessel.protoPartSnapshots)
            {
                if (t.FindModule(nameof(SkylabExperiment)) != null)
                {
                    _vesselsWithSkylab.Add(v);
                    break;
                }
            }
        }
    }

    /// <summary>
    /// Every few seconds: progresses the experiments of the Skylabs on unloaded vessels
    /// </summary>
    /// <returns>The coroutine</returns>
    private IEnumerator SlowUpdate()
    {
        while (true)
        {
            // Rebuilt every cycle: vessels load, unload, dock, undock and get destroyed all the time
            FindVesselsWithSkylab();

            if (_vesselsWithSkylab.Count != _lastSkylabVesselCount)
            {
                _lastSkylabVesselCount = _vesselsWithSkylab.Count;
                Log.Debug("SlowUpdate, unloaded vessels with Skylab: " + _vesselsWithSkylab.Count);
            }

            foreach (Vessel v in _vesselsWithSkylab)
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

    /// <summary>
    /// Advances every active experiment in the vessel's Skylab parts, working on the saved snapshot
    /// </summary>
    /// <param name="v">An unloaded vessel with a Skylab</param>
    private static void ProcessUnloadedVessel(Vessel v)
    {
        double now = Planetarium.GetUniversalTime();
        ExperimentSituations situation = ScienceUtil.GetExperimentSituation(v);
        BackgroundPower power = new(v);

        foreach (ProtoPartSnapshot ppsSkylab in v.protoVessel.protoPartSnapshots)
        {
            ProtoPartModuleSnapshot pms = ppsSkylab.FindModule(nameof(SkylabExperiment));

            if (pms == null)
                continue;

            foreach (ConfigNode dataNode in pms.moduleValues.GetNodes(ExpStatus.StatusNode))
            {
                ExpStatus data = ExpStatus.Load(dataNode);

                if (!data.Active || !Experiments.TryGetValue(data.ExpId, out Experiment experiment))
                    continue;

                // Unloaded vessels keep the biome they had; only body and situation can change
                // In space low and high count as one (see SituationAsStarted)
                ActiveExperiment current = new(data.ExpId, v.mainBody.bodyName, ActiveExperiment.SituationAsStarted(data.ExpId, situation, data.VesselSit), data.Biome);

                if (current.KeyUnpacked(data.ExpId) == data.Key && data.ProcessedResource < experiment.ResourceAmtRequired)
                {
                    double delta = data.LastTimeUpdated > 0 ? now - data.LastTimeUpdated : 0;
                    double amtNeeded = SkylabExperiment.ResourceNeeded(experiment, data.ProcessedResource, delta);

                    bool usesOnlyCharge = experiment.NeededResourceName == Utils.EC;
                    // ElectricCharge next to the resource, in step with the progress, as in flight; or as the resource itself
                    double ecNeeded = usesOnlyCharge ? amtNeeded : experiment.EcRequired > 0 ? experiment.EcRequired * amtNeeded / experiment.ResourceAmtRequired : 0;

                    if (ecNeeded > 0)
                    {
                        double ecAvailable = power.Available(ppsSkylab, delta);

                        // Not enough for the whole step: progress as far as the charge goes
                        if (ecAvailable < ecNeeded)
                        {
                            amtNeeded *= ecAvailable / ecNeeded;
                            ecNeeded = ecAvailable;
                        }
                    }

                    // With the cheats, the resources are free
                    double remaining = usesOnlyCharge || Utils.IsFreeResource(experiment.NeededResourceName) ? 0 : DrainVessel(v, ppsSkylab, experiment.NeededResourceName, amtNeeded);
                    double taken = amtNeeded - remaining;

                    if (ecNeeded > 0 && taken > 0)
                        power.Take(ppsSkylab, delta, ecNeeded * taken / amtNeeded);

                    data.ProcessedResource += taken;
                    Log.Debug("Background " + v.vesselName + ", " + data.ExpId + ": " + data.ProcessedResource.ToString("0.###", CultureInfo.InvariantCulture) + " of " + experiment.ResourceAmtRequired + " " + experiment.NeededResourceName);
                }

                // Microbe cultures keep receiving radiation while they are aboard, also while the experiment is paused
                if (experiment.RadiationDose && data.LastTimeUpdated > 0 && now > data.LastTimeUpdated)
                    data.Dose += RadiationModel.Measure(v).Dose * (now - data.LastTimeUpdated) / 3600;

                // Also while paused (situation changed), so the paused time is never counted later
                data.LastTimeUpdated = now;
                SkylabAlarm.Update(data, experiment, v);
                data.Save(dataNode);
            }
        }
    }

    /// <summary>
    /// Takes up to <paramref name="amount"/> of a resource from the Skylab part first, then from the rest of the unloaded vessel; returns what is still missing.
    /// </summary>
    /// <param name="v">The unloaded vessel</param>
    /// <param name="lab">The Skylab part that needs it</param>
    /// <param name="resourceName">The resource</param>
    /// <param name="amount">The amount wanted</param>
    /// <returns>The amount it could not take</returns>
    internal static double DrainVessel(Vessel v, ProtoPartSnapshot lab, string resourceName, double amount)
    {
        double remaining = DrainResource(lab, resourceName, amount, true);

        foreach (ProtoPartSnapshot pps in v.protoVessel.protoPartSnapshots)
        {
            if (remaining <= 0)
                break;

            if (pps != lab)
                remaining = DrainResource(pps, resourceName, remaining);
        }

        return remaining;
    }

    /// <summary>
    /// Takes up to <paramref name="amount"/> of a resource from a part snapshot; returns what is still missing.
    /// </summary>
    /// <param name="pps">The part snapshot</param>
    /// <param name="resourceName">The resource</param>
    /// <param name="amount">The amount wanted</param>
    /// <param name="ownPart">The Skylab itself: it also uses its own tank when the flow is off, as in flight</param>
    /// <returns>The amount it could not take</returns>
    private static double DrainResource(ProtoPartSnapshot pps, string resourceName, double amount, bool ownPart = false)
    {
        foreach (ProtoPartResourceSnapshot resource in pps.resources)
        {
            // A tank with its flow off is left alone, as in flight, except by the part it belongs to
            if (resource.resourceName != resourceName || (!resource.flowState && !ownPart))
                continue;

            double taken = Math.Min(resource.amount, amount);
            resource.amount -= taken;
            return amount - taken;
        }

        return amount;
    }

    #endregion

    /// <summary>
    /// Save settings on scene changes
    /// </summary>
    /// <param name="requestedScene">The scene that loads next</param>
    private void OnGameSceneLoadRequested(GameScenes requestedScene)
    {
        Settings.SaveSettings();
    }

    /// <summary>
    /// Closes the settings window before the scene changes; unsaved changes are dropped.
    /// Skylab windows belong to their part and close with it.
    /// </summary>
    /// <param name="sceneData">The scene it comes from and goes to</param>
    private void OnGameSceneSwitchRequested(GameEvents.FromToAction<GameScenes, GameScenes> sceneData)
    {
        WindowSettings.Close();
        DestroyAppIcon();
    }

    /// <summary>
    /// F2 shows the UI again: also the settings window
    /// </summary>
    private void OnShowUi()
    {
        WindowSettings.SetVisible(true);
    }

    /// <summary>
    /// F2 hides the UI: also the settings window
    /// </summary>
    private void OnHideUi()
    {
        WindowSettings.SetVisible(false);
    }

    #endregion
}