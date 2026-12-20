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
using System.Linq;
using KSP.Localization;
using KSP.UI.Screens.Flight.Dialogs;
using LtScience.Utilities;
using LtScience.Windows;
using UnityEngine;
using static LtScience.Addon;

namespace LtScience.Modules;

/// <summary>
/// Part module of the Skylab. Runs one experiment at a time: it uses a resource over time while the vessel stays in the same situation, and turns into science data when it is finalized.
/// Also stores that data, like a science container.
/// </summary>
public class SkylabExperiment : PartModule, IScienceDataContainer
{
    private const string SCIENCE_DATA = "ScienceData";
    private const string EC = "ElectricCharge";

    // Saved with a microbe culture result: the total radiation dose the cultures received
    private const string DOSE = "radiationDose";

    // Total dose (rad) where the microbe culture result changes from low to medium, and from medium to high
    private const double DoseLow = 1;
    private const double DoseHigh = 20;

    // Below this much ElectricCharge the experiment pauses (the battery is empty)
    private const double MinCharge = 0.001;
    private bool _cancellingWarp;

    // Paused because the crew requirements are no longer met; this holds for the whole lab, so it is said once
    private bool _crewPaused;

    // Screen messages shown in this update, so two running experiments do not say the same thing twice
    private readonly HashSet<string> _said = [];

    /// <summary>
    /// The running experiments: at most one normal experiment, plus those that run next to it (Experiment.parallel, the long stay)
    /// </summary>
    internal readonly List<ActiveExperiment> running = [];

    /// <summary>
    /// Part menu (PAW): the running experiment and its progress; hidden without one
    /// </summary>
    [KSPField(guiActive = false, guiName = "#autoLOC_LTech_Skylab_028")]
    public string experimentStatus = string.Empty;

    /// <summary>
    /// Part menu (PAW): the experiment that runs next to it (the long stay)
    /// </summary>
    [KSPField(guiActive = false, guiName = "#autoLOC_LTech_Skylab_031")]
    public string parallelStatus = string.Empty;

    private SkylabCore skylabcoreModule;

    internal WindowSkylab windowSkylab;

    #region Properties

    // Finished results, waiting to be transmitted, collected or kept
    private readonly List<ScienceData> _storedData = [];

    // The total radiation dose that goes with a stored microbe culture result
    private readonly Dictionary<ScienceData, double> _doses = [];

    // Experiment progress, by ActiveExperiment.Key
    internal Dictionary<string, ExpStatus> expStatuses = [];
    private ExperimentsResultDialog _expDialog;

    #endregion

    #region Event Handlers

    public new void Awake()
    {
        base.Awake();
        GameEvents.onGamePause.Add(OnPause);
        GameEvents.onGameUnpause.Add(OnUnpause);
        running.Clear();
    }

    /// <summary>
    /// Saves the results and the experiment progress in the part's module node
    /// </summary>
    /// <param name="node"></param>
    public override void OnSave(ConfigNode node)
    {
        foreach (ScienceData data in _storedData)
        {
            ConfigNode dataNode = node.AddNode(SCIENCE_DATA);
            data.Save(dataNode);

            if (_doses.TryGetValue(data, out double dose))
                dataNode.AddValue(DOSE, dose.ToString("R", CultureInfo.InvariantCulture));
        }

        foreach (ExpStatus data in expStatuses.Values)
            data.Save(node.AddNode(ExpStatus.EXPERIMENT_STATUS));
    }

    /// <summary>
    /// Restores what OnSave wrote (or what the background processing updated in the meantime)
    /// </summary>
    /// <param name="node"></param>
    public override void OnLoad(ConfigNode node)
    {
        _storedData.Clear();
        _doses.Clear();
        expStatuses.Clear();
        running.Clear();

        if (node.HasNode(SCIENCE_DATA))
        {
            foreach (ConfigNode dataNode in node.GetNodes(SCIENCE_DATA))
            {
                ScienceData data = new(dataNode);
                _storedData.Add(data);

                double dose = 0;

                if (dataNode.TryGetValue(DOSE, ref dose))
                    _doses[data] = dose;
            }
        }

        if (node.HasNode(ExpStatus.EXPERIMENT_STATUS))
        {
            foreach (ConfigNode dataNode in node.GetNodes(ExpStatus.EXPERIMENT_STATUS))
            {
                ExpStatus data = ExpStatus.Load(dataNode, this);

                if (!string.IsNullOrEmpty(data.Key) && !expStatuses.ContainsKey(data.Key))
                {
                    expStatuses.Add(data.Key, data);
                    Log.Debug("Loaded " + data.Key + (data.active ? " (running)" : "") + ": progress " + data.processedResource.ToString("0.###") + " of " + data.reqAmount.ToString("0.###") + " " + data.reqResource);
                }
            }
        }
    }

    public void Start()
    {
        if (HighLogic.LoadedSceneIsFlight)
        {
            skylabcoreModule = part.FindModuleImplementing<SkylabCore>();
            StartCoroutine("SlowUpdate");
            StartCoroutine(ExperimentUpdate());
        }
    }

    /// <summary>
    /// One update loop per part for the whole flight scene: once a second it advances every running experiment
    /// </summary>
    /// <returns></returns>
    private IEnumerator ExperimentUpdate()
    {
        while (true)
        {
            yield return new WaitForSecondsRealtime(1);

            if (running.Count == 0)
                continue;

            _said.Clear();
            bool crewPaused = CheckCrewPause();

            foreach (ActiveExperiment run in running.ToList())
                Do_SlowUpdate(run, crewPaused);
        }
    }

    /// <summary>
    /// Keeps the part menu (PAW) buttons up to date
    /// </summary>
    /// <returns></returns>
    private IEnumerator SlowUpdate()
    {
        while (true)
        {
            UpdateUI();
            yield return new WaitForSecondsRealtime(0.25f);
        }
    }

    public void OnDestroy()
    {
        StopAllCoroutines();
        GameEvents.onGamePause.Remove(OnPause);
        GameEvents.onGameUnpause.Remove(OnUnpause);
    }

    private void UpdateUI()
    {
        // Data buttons only when there are results
        Events["EvaCollect"].active = _storedData.Count > 0;
        Events["ReviewDataEvent"].active = _storedData.Count > 0;

        Events["OpenGui"].guiActive = LabReady();

        ShowStatus(nameof(experimentStatus), running.FirstOrDefault(r => !IsParallel(r)));
        ShowStatus(nameof(parallelStatus), running.FirstOrDefault(IsParallel));
    }

    /// <summary>
    /// Shows the status of <paramref name="run"/> in a PAW field, or hides the field without one
    /// </summary>
    /// <param name="field"></param>
    /// <param name="run"></param>
    private void ShowStatus(string field, ActiveExperiment run)
    {
        string text = run == null ? null : StatusText(run);
        Fields[field].guiActive = text != null;

        if (text != null && (string)Fields[field].GetValue(this) != text)
            Fields[field].SetValue(text, this);
    }

    /// <summary>
    /// "Grow crystals - 12.5 %", with the reason when paused, or null when it has no status
    /// </summary>
    /// <param name="run"></param>
    /// <returns></returns>
    private string StatusText(ActiveExperiment run)
    {
        string key = run.Key;

        if (key == null || !expStatuses.TryGetValue(key, out ExpStatus status) || !experiments.TryGetValue(run.activeExpid, out Experiment experiment))
            return null;

        double percent = experiment.resourceAmtRequired > 0 ? status.processedResource / experiment.resourceAmtRequired * 100 : 100;

        if (percent >= 100)
            return Localizer.Format("#autoLOC_LTech_Skylab_029", experiment.label);

        if (run.pauseReason != null)
            return Localizer.Format("#autoLOC_LTech_Skylab_018", experiment.label, percent.ToString("F1"), run.pauseReason);

        return Localizer.Format("#autoLOC_LTech_Skylab_030", experiment.label, percent.ToString("F1"));
    }

    /// <summary>
    /// True for an experiment that runs next to the others (the long stay)
    /// </summary>
    /// <param name="run"></param>
    /// <returns></returns>
    internal static bool IsParallel(ActiveExperiment run)
    {
        return experiments.TryGetValue(run.activeExpid, out Experiment e) && e.parallel;
    }

    /// <summary>
    /// The running experiment <paramref name="expId"/>, or null
    /// </summary>
    /// <param name="expId"></param>
    /// <returns></returns>
    internal ActiveExperiment Running(string expId)
    {
        return running.FirstOrDefault(r => r.activeExpid == expId);
    }

    /// <summary>
    /// True when experiment <paramref name="expId"/> may start now: it does not run yet, and no other normal experiment runs (unless it runs next to the others)
    /// </summary>
    /// <param name="expId"></param>
    /// <returns></returns>
    internal bool CanStart(string expId)
    {
        if (Running(expId) != null || !experiments.TryGetValue(expId, out Experiment e))
            return false;

        return e.parallel || !running.Any(r => !IsParallel(r));
    }

    /// <summary>
    /// A screen message, once per update even when several experiments say it
    /// </summary>
    /// <param name="text"></param>
    private void Say(string text)
    {
        if (_said.Add(text))
            Utils.DisplayScreenMsg(text);
    }

    /// <summary>
    /// Enough crew and scientist experience, and not on or near Kerbin (see SkylabCore)
    /// </summary>
    /// <returns></returns>
    private bool LabReady()
    {
        return skylabcoreModule != null && part.protoModuleCrew.Count >= skylabcoreModule.RequiredCrew && !Utils.CheckBoring(vessel) && skylabcoreModule.GetCrewScientistTotals() >= skylabcoreModule.RequiredScientistLevels;
    }

    /// <summary>
    /// Hide the result dialog while the game is paused
    /// </summary>
    private void OnPause()
    {
        _expDialog?.gameObject.SetActive(false);
    }

    private void OnUnpause()
    {
        _expDialog?.gameObject.SetActive(true);
    }

    #endregion

    #region KSP Events

    /// <summary>
    /// Open experiment GUI
    /// </summary>
    [KSPEvent(active = true, guiActive = true, guiName = "#autoLOC_LTech_Experiment_001")]
    public void OpenGui()
    {
        ToggleGUI();
    }

    /// <summary>
    /// Opens or closes this part's Skylab window and switches the PAW button text
    /// </summary>
    internal void ToggleGUI()
    {
        if (windowSkylab == null)
        {
            windowSkylab = gameObject.AddComponent<WindowSkylab>();
            windowSkylab.LabExp = this;
            Events["OpenGui"].guiName = "#autoLOC_LTech_Experiment_008";
        }
        else
        {
            Events["OpenGui"].guiName = "#autoLOC_LTech_Experiment_001";
            Destroy(windowSkylab);
            windowSkylab = null;
        }
    }

    /// <summary>
    /// A Kerbal on EVA takes all results into its own science container
    /// </summary>
    [KSPEvent(active = true, externalToEVAOnly = true, guiActive = false, guiActiveUnfocused = true, guiName = "#autoLOC_6004057", unfocusedRange = 2f)]
    public void EvaCollect()
    {
        ModuleScienceContainer evaCont = FlightGlobals.ActiveVessel.FindPartModulesImplementing<ModuleScienceContainer>().FirstOrDefault();

        if (evaCont == null)
            return;

        // StoreData calls our DumpData for each result it takes; what it refuses (a repeat) stays here
        if (_storedData.Count > 0)
            evaCont.StoreData([this], false);
    }

    [KSPEvent(active = true, guiActive = true, guiName = "#autoLOC_502204")]
    public void ReviewDataEvent()
    {
        ReviewData();
    }

    #endregion

    #region UnityStuff

    /// <summary>
    /// Resource use for a time span, shared with the background processing in Addon.
    /// The speed setting and the KCT adjustment speed up (or slow down) the use, capped at what is still needed.
    /// With instant experiments everything still needed is asked for at once.
    /// </summary>
    internal static double ResourceNeeded(Experiment experiment, double processedResource, double deltaTime)
    {
        double stillNeeded = experiment.resourceAmtRequired - processedResource;
        LTech_1 settings = LTech_1.Current;

        if (settings != null && settings.instantExperiments)
            return Math.Max(0, stillNeeded);

        double speed = settings != null ? settings.experimentSpeed / 100.0 : 1.0;
        double resourceRequest = deltaTime / Planetarium.fetch.fixedDeltaTime;
        double amount = experiment.resourceUsageRate * resourceRequest * speed * KCT_Interface.ResearchTimeAdjustment();

        return Math.Max(0, Math.Min(amount, stillNeeded));
    }

    /// <summary>
    /// Advances a running experiment by the time since its last update: uses the resource, stores the progress, and stops time warp when it is done (if enabled).
    /// </summary>
    /// <param name="run"></param>
    /// <param name="crewPaused">The crew requirements are not met (see CheckCrewPause)</param>
    private void Do_SlowUpdate(ActiveExperiment run, bool crewPaused)
    {
        if (vessel == null)
            return;

        double curTime = Planetarium.GetUniversalTime();
        double delta = curTime - run.lastUpdateTime;
        run.lastUpdateTime = curTime;

        string key = run.Key;

        if (key == null || !expStatuses.TryGetValue(key, out ExpStatus status) || !experiments.TryGetValue(run.activeExpid, out Experiment experiment))
        {
            Log.Error("Active experiment " + run.activeExpid + " has no status (key: " + key + "); it is stopped.");
            running.Remove(run);

            return;
        }

        // Microbe cultures keep receiving radiation while they are aboard, also while the experiment is paused
        if (experiment.radiationDose && delta > 0)
            status.dose += RadiationModel.Measure(vessel).dose * delta / 3600;

        // The experiment only progresses while the vessel stays in the situation (and biome, when relevant) it started in
        // In space low and high count as one (see SituationAsStarted)
        ExperimentSituations curSit = ActiveExperiment.SituationAsStarted(run.activeExpid, ScienceUtil.GetExperimentSituation(vessel), run.expSit);
        ActiveExperiment curExp = new(run.activeExpid, vessel.mainBody.bodyName, curSit, GetCurrentBiome());

        if (curExp.Key == key)
        {
            run.pausedMsgShown = false;

            // The crew must stay aboard for the whole experiment, not only at the start
            if (crewPaused)
            {
                run.starvedResource = null;
                run.pauseReason = Localizer.Format("#autoLOC_LTech_Skylab_024");
            }
            else
            {
                double amtNeeded = ResourceNeeded(experiment, status.processedResource, delta);

                if (amtNeeded > 0)
                {
                    // ElectricCharge next to the resource, in step with the progress
                    double ecNeeded = experiment.ecRequired > 0 && experiment.neededResourceName != EC ? experiment.ecRequired * amtNeeded / experiment.resourceAmtRequired : 0;
                    double ecAvailable = ecNeeded > 0 ? part.ResourceAvailable(EC) : 0;

                    // Not enough for the whole step (a long step in time warp): progress as far as the charge goes, so it is used up to the last bit
                    if (ecNeeded > 0 && ecAvailable < ecNeeded && ecAvailable > MinCharge)
                    {
                        amtNeeded *= ecAvailable / ecNeeded;
                        ecNeeded = ecAvailable;
                    }

                    if (ecNeeded > 0 && ecAvailable < ecNeeded)
                    {
                        CheckResourcePause(run, EC, true);
                    }
                    else
                    {
                        double taken = part.TakeResource(experiment.neededResourceName, amtNeeded);

                        if (ecNeeded > 0 && taken > 0)
                            part.TakeResource(EC, ecNeeded * taken / amtNeeded);

                        status.processedResource += taken;
                        CheckResourcePause(run, experiment.neededResourceName, taken < amtNeeded * 0.01);
                    }
                }
            }

            if (status.processedResource >= experiment.resourceAmtRequired && ExitWarpWhenDone && TimeWarp.CurrentRateIndex > 0 && !_cancellingWarp)
                StartCoroutine(CancelWarp());
        }
        else
        {
            if (!run.pausedMsgShown)
            {
                Log.Debug(run.activeExpid + " paused: the vessel left the situation it started in (" + key + "), now " + curExp.Key);
                Say(Localizer.Format("#autoLOC_LTech_Experiment_009"));
                run.pausedMsgShown = true;
                run.starvedResource = null;
                run.pauseReason = Localizer.Format("#autoLOC_LTech_Skylab_019");
            }
        }

        // Also while paused, so the background processing does not count the paused time later
        status.lastTimeUpdated = curTime;
    }

    /// <summary>
    /// Shows (once) that the experiment waits for a resource, and that it goes on when the resource is back
    /// </summary>
    /// <param name="run"></param>
    /// <param name="resource">The experiment's own resource or ElectricCharge</param>
    /// <param name="starved">Almost nothing of the requested resource was received</param>
    private void CheckResourcePause(ActiveExperiment run, string resource, bool starved)
    {
        if (starved)
        {
            if (run.starvedResource == resource)
                return;

            run.starvedResource = resource;
            run.pauseReason = Localizer.Format("#autoLOC_LTech_Skylab_020", ResourceDisplayName(resource));
            Log.Debug(run.activeExpid + " paused: no " + resource + " available");
            Say(Localizer.Format("#autoLOC_LTech_Experiment_010", ResourceDisplayName(resource)));
        }
        else if (run.starvedResource != null || run.pauseReason != null)
        {
            if (run.starvedResource != null)
            {
                Log.Debug(run.activeExpid + " continues: " + run.starvedResource + " available again");
                Say(Localizer.Format("#autoLOC_LTech_Experiment_011", ResourceDisplayName(run.starvedResource)));
            }

            run.starvedResource = null;
            run.pauseReason = null;
        }
    }

    /// <summary>
    /// The running experiments pause while the crew requirements are not met (a Kerbal went on EVA or moved); says so once for the lab
    /// </summary>
    /// <returns>True while paused</returns>
    private bool CheckCrewPause()
    {
        if (!LabReady())
        {
            if (!_crewPaused)
            {
                _crewPaused = true;
                string status = skylabcoreModule != null ? skylabcoreModule.status : Localizer.Format("#autoLOC_LTech_Util_001");
                Log.Debug("Skylab experiments paused: crew requirements not met (" + status + ")");
                Say(Localizer.Format("#autoLOC_LTech_Experiment_012", status));
            }

            return true;
        }

        if (_crewPaused)
        {
            _crewPaused = false;
            Log.Debug("Skylab experiments continue: crew requirements met again");
            Say(Localizer.Format("#autoLOC_LTech_Experiment_013"));
        }

        return false;
    }

    private static string ResourceDisplayName(string resource)
    {
        return PartResourceLibrary.Instance.GetDefinition(resource)?.displayName ?? resource;
    }

    /// <summary>
    /// The toggle in the Skylab window wins; until it is opened, the game setting is used
    /// </summary>
    private static bool ExitWarpWhenDone => Settings.exitWarpWhenDone;

    /// <summary>
    /// Landed at a named place (launch pad, runway...) or the biome below the vessel
    /// </summary>
    /// <returns></returns>
    private string GetCurrentBiome()
    {
        if (!string.IsNullOrEmpty(vessel.landedAt))
            return Vessel.GetLandedAtString(vessel.landedAt);

        return ScienceUtil.GetExperimentBiome(vessel.mainBody, vessel.latitude, vessel.longitude);
    }

    /// <summary>
    /// Lowers time warp one step at a time, so the vessel is not damaged by a sudden drop
    /// </summary>
    /// <returns></returns>
    private IEnumerator CancelWarp()
    {
        _cancellingWarp = true;
        TimeWarp w = TimeWarp.fetch;
        TimeWarp.fetch.CancelAutoWarp();

        Log.Debug("Experiment completed: stopping time warp");

        while (w.current_rate_index > 0)
        {
            TimeWarp.SetRate(w.current_rate_index - 1, true);
            yield return new WaitForSecondsRealtime(0.25f);
        }

        _cancellingWarp = false;
    }

    #endregion

    #region Science

    /// <summary>
    /// Starts experiment <paramref name="expId"/> (button in the Skylab window) after checking that the vessel's situation allows it and the resource is available.
    /// </summary>
    /// <param name="expId"></param>
    internal void DoScience(string expId)
    {
        var step = "Start";

        string reqResource = experiments[expId].neededResourceName;
        float reqAmount = 1;

        try
        {
            var msg = string.Empty;
            Part prt = part;

            // Checks; each refusal is logged with its reason (the player sees it as a screen message)
            // The window only offers what can start; this guards against a second normal experiment
            step = "Check Running";

            if (!CanStart(expId))
            {
                Log.Debug(expId + " not started: it runs already, or another experiment runs");

                return;
            }

            step = "Check Boring";

            if (Utils.CheckBoring(vessel, true))
            {
                Log.Debug(expId + " not started: too close to Kerbin");

                return;
            }

            // The window can still be open after the crew left; SkylabCore's status says what is missing
            step = "Check Crew";

            if (!LabReady())
            {
                Utils.DisplayScreenMsg(skylabcoreModule != null ? skylabcoreModule.status : Localizer.Format("#autoLOC_LTech_Util_001"));
                Log.Debug(expId + " not started: crew requirements not met (" + (skylabcoreModule != null ? skylabcoreModule.status : "no SkylabCore") + ")");

                return;
            }

            step = "Check CanRun";

            if (!Utils.CanRunExperiment(vessel, expId, ref msg))
            {
                Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Experiment_002", msg));
                Log.Debug(expId + " not started: " + msg);

                return;
            }

            step = "Check Resource";

            if (prt.ResourceAvailable(reqResource) < reqAmount)
            {
                double current = prt.ResourceAvailable(reqResource);
                double needed = reqAmount - current;

                // Rounded up and with the resource's display name ("You need 1 more Clipboards!")
                string resourceName = PartResourceLibrary.Instance.GetDefinition(reqResource)?.displayName ?? reqResource;
                Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Experiment_004", Math.Ceiling(needed).ToString("0"), resourceName));
                Log.Debug(expId + " not started: not enough " + reqResource + " (" + current.ToString("0.##") + " available)");

                return;
            }

            // ElectricCharge used next to the resource
            if (experiments[expId].ecRequired > 0 && reqResource != EC && prt.ResourceAvailable(EC) < reqAmount)
            {
                Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Experiment_004", "1", ResourceDisplayName(EC)));
                Log.Debug(expId + " not started: no " + EC + " available");

                return;
            }

            // Experiment
            step = "Get Experiment";
            ScienceExperiment labExp = ResearchAndDevelopment.GetExperiment(expId);

            if (labExp == null)
            {
                Log.Warning(Localizer.Format("#autoLOC_LTech_Experiment_005", expId));
                Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Experiment_006"));

                return;
            }

            step = "Get Situation";
            ExperimentSituations vesselSit = ScienceUtil.GetExperimentSituation(vessel);

            if (labExp.IsAvailableWhile(vesselSit, vessel.mainBody))
            {
                step = "Get Biome";
                string biome = GetCurrentBiome();

                Log.Debug(expId + " started at " + vessel.mainBody.bodyName + ", " + vesselSit + (ActiveExperiment.IsBiomeRelevant(expId, vesselSit) ? ", " + biome : ""));

                SetUpActiveExperiment(expId, biome, reqResource);
            }
            else
            {
                Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_238424", labExp.experimentTitle));
                Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Experiment_007", vesselSit.displayDescription()));
                Log.Debug(expId + " not started: not possible " + vesselSit + " at " + vessel.mainBody.bodyName);
            }

            step = "End";
        }
        catch (Exception ex)
        {
            Log.Error($"SkylabExperiment.DoScience at step \"{step}\". Error: {ex}");
        }
    }

    /// <summary>
    /// Starts a new experiment in the vessel's current situation.
    /// </summary>
    internal void SetUpActiveExperiment(string expId, string biome, string reqResource)
    {
        ExperimentSituations sit = ScienceUtil.GetExperimentSituation(vessel);
        var newExperiment = new ActiveExperiment(expId, vessel.mainBody.bodyName, sit, biome);
        string key = newExperiment.Key;

        if (key == null)
        {
            Log.Error("SetUpActiveExperiment: " + expId + " cannot run in situation " + sit);
            return;
        }

        ExpStatus es = new(expId, key, vessel.mainBody.bodyName, sit, biome, reqResource, experiments[expId].resourceAmtRequired)
        {
            active = true,
            lastTimeUpdated = Planetarium.GetUniversalTime()
        };

        expStatuses[key] = es;

        newExperiment.lastUpdateTime = es.lastTimeUpdated;
        running.Add(newExperiment);
    }

    /// <summary>
    /// Continues a saved experiment, using only the saved values (called from OnLoad).
    /// </summary>
    internal void RestoreActiveExperiment(ExpStatus status)
    {
        if (!CanStart(status.expId))
        {
            Log.Warning("More than one active experiment saved in this Skylab; " + status.expId + " does not continue.");

            return;
        }

        ActiveExperiment run = new(status.expId, status.bodyName, status.vesselSit, status.biome);

        // Older saves could store a key that no longer matches; the status is filed under the current key
        if (status.key != run.Key && run.Key != null)
            status.key = run.Key;

        // Catch up from the last update (in flight or in the background); never from the future
        double now = Planetarium.GetUniversalTime();
        run.lastUpdateTime = status.lastTimeUpdated > 0 && status.lastTimeUpdated <= now ? status.lastTimeUpdated : now;
        running.Add(run);
    }

    /// <summary>
    /// Stops a running experiment; the resources used so far are lost.
    /// </summary>
    /// <param name="run"></param>
    internal void CancelExperiment(ActiveExperiment run)
    {
        if (run == null)
            return;

        string key = run.Key;

        if (key != null && expStatuses.TryGetValue(key, out ExpStatus status) && experiments.TryGetValue(run.activeExpid, out Experiment experiment))
            Log.Debug(run.activeExpid + " cancelled at " + (experiment.resourceAmtRequired > 0 ? status.processedResource / experiment.resourceAmtRequired * 100 : 100).ToString("0") + "%");

        if (key != null)
            expStatuses.Remove(key);

        running.Remove(run);
    }

    /// <summary>
    /// Turns a completed experiment into science data for its subject (experiment, body, situation and, if relevant, biome), stores it and shows the result dialog.
    /// </summary>
    /// <param name="run"></param>
    internal void FinalizeExperiment(ActiveExperiment run)
    {
        if (run == null)
            return;

        ScienceExperiment labExp = ResearchAndDevelopment.GetExperiment(run.activeExpid);

        if (labExp == null)
        {
            Log.Error("FinalizeExperiment: experiment " + run.activeExpid + " is not defined.");

            return;
        }

        // The body the experiment ran at, not where the vessel is now (it can be finalized anywhere later)
        CelestialBody body = FlightGlobals.GetBodyByName(run.bodyName) ?? vessel.mainBody;

        // Use the biome the experiment started in, and only when the experiment's biomeMask makes it relevant
        string biome = "";
        string displayBiome = "";

        if (ActiveExperiment.IsBiomeRelevant(run.activeExpid, run.expSit) && !string.IsNullOrEmpty(run.biomeSit))
        {
            biome = run.biomeSit;
            displayBiome = ScienceUtil.GetBiomedisplayName(body, biome);
        }

        ScienceSubject labSub = ResearchAndDevelopment.GetExperimentSubject(labExp, run.expSit, body, biome, displayBiome);

        if (biome != "")
            labSub.title = ScienceUtil.GenerateScienceSubjectTitle(labExp, run.expSit, body, biome, displayBiome);
        else
            labSub.title = ScienceUtil.GenerateScienceSubjectTitle(labExp, run.expSit, body);

        labSub.scienceCap = labExp.scienceCap * labSub.subjectValue;

        // Data amount like a stock experiment: baseValue * dataScale (R&D turns it into science points)
        float sciencePoints = labExp.baseValue * labExp.dataScale;

        ScienceData labData = new(sciencePoints, ActiveExperiment.XmitDataScalar(run.activeExpid), 0, labSub.id, labSub.title, false, part.flightID);

        // The experiment is done: remove it before showing anything, so it cannot be finalized twice
        string key = run.Key;

        // Microbe cultures: the total dose goes with the result
        if (key != null && experiments.TryGetValue(run.activeExpid, out Experiment finished) && finished.radiationDose && expStatuses.TryGetValue(key, out ExpStatus finishedStatus))
        {
            _doses[labData] = finishedStatus.dose;
            Log.Info(string.Format(CultureInfo.InvariantCulture, "Skylab {0}: total dose {1:0.####} rad", run.activeExpid, finishedStatus.dose));
        }

        if (key != null)
            expStatuses.Remove(key);

        running.Remove(run);

        _storedData.Add(labData);
        Log.Debug("Finalized: " + labSub.id + ", " + labData.dataAmount.ToString("0.##") + " data");

        Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_238419", part.partInfo.title, labData.dataAmount, labSub.title));
        ReviewDataItem(labData);
    }

    #endregion

    #region Result Dialog

    /// <summary>
    /// The stock experiment result dialog, with discard/keep/transmit/lab buttons wired to the handlers below
    /// </summary>
    /// <param name="data"></param>
    private void ShowResultDialog(ScienceData data)
    {
        _expDialog = ScienceResults.Show(part, data, OnDiscardData, OnKeepData, OnTransmitData, OnSendToLab, DoseText(data));
    }

    /// <summary>
    /// For a microbe culture result: the total dose and what it did to the cultures (low, medium or high); null for other results
    /// </summary>
    /// <param name="data"></param>
    private string DoseText(ScienceData data)
    {
        if (!_doses.TryGetValue(data, out double dose))
            return null;

        string key = dose < DoseLow ? "#autoLOC_LTech_Microbe_Low" : dose < DoseHigh ? "#autoLOC_LTech_Microbe_Medium" : "#autoLOC_LTech_Microbe_High";

        return Localizer.Format(key, dose.ToString(dose < 1 ? "0.###" : dose < 10 ? "0.#" : "0", CultureInfo.CurrentCulture));
    }

    public void ReviewData()
    {
        if (_storedData.Count == 0)
            return;

        foreach (ScienceData data in _storedData)
            ReviewDataItem(data);
    }

    public void ReviewDataItem(ScienceData data)
    {
        ShowResultDialog(data);
    }

    private void OnDiscardData(ScienceData data)
    {
        _expDialog = null;
        DumpData(data);
    }

    private void OnKeepData(ScienceData data)
    {
        _expDialog = null;
    }

    /// <summary>
    /// Sends the data with the vessel's best antenna; without one, explains why (CommNet or not)
    /// </summary>
    /// <param name="data"></param>
    private void OnTransmitData(ScienceData data)
    {
        _expDialog = null;

        if (ScienceResults.Transmit(vessel, data))
            DumpData(data);
    }

    /// <summary>
    /// Hands the data to a Mobile Processing Lab on the vessel, if there is one that accepts it
    /// </summary>
    /// <param name="data"></param>
    private void OnSendToLab(ScienceData data)
    {
        _expDialog = null;

        if (ScienceResults.SendToLab(this, vessel, data))
            DumpData(data);
    }

    #endregion

    #region IScienceDataContainer

    /// <summary>
    /// Let's stock code (EVA collect, transmit, labs) see and take the stored results
    /// </summary>
    /// <returns></returns>
    public ScienceData[] GetData()
    {
        return [.. _storedData];
    }

    public int GetScienceCount()
    {
        return _storedData.Count;
    }

    public bool IsRerunnable()
    {
        return true;
    }

    public void ReturnData(ScienceData data)
    {
        if (data == null)
            return;

        _storedData.Add(data);
    }

    public void DumpData(ScienceData data)
    {
        _storedData.Remove(data);
        _doses.Remove(data);
    }

    #endregion
}