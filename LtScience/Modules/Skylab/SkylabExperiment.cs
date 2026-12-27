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
using LtScience.Utilities;
using LtScience.Windows;
using UnityEngine;
using static LtScience.Addon;

namespace LtScience.Modules.Skylab;

/// <summary>
/// Part module of the Skylab. Runs one experiment at a time: it uses a resource over time while the vessel stays in the same situation, and turns into science data when it is finalized.
/// Also stores that data, like a science container.
/// </summary>
public partial class SkylabExperiment : ScienceDataModule
{
    /// <summary>
    /// Saved with a microbe culture result: the total radiation dose the cultures received
    /// </summary>
    private const string DoseValue = "radiationDose";

    // Total dose (rad) where the microbe culture result changes from low to medium, and from medium to high
    private const double DoseLow = 1;
    private const double DoseHigh = 20;

    /// <summary>
    /// Below this much ElectricCharge the experiment pauses (the battery is empty)
    /// </summary>
    private const double MinCharge = 0.001;

    /// <summary>
    /// Time warp is being stopped (see CancelWarp)
    /// </summary>
    private bool _cancellingWarp;

    /// <summary>
    /// Paused because the crew requirements are no longer met; this holds for the whole lab, so it is said once
    /// </summary>
    private bool _crewPaused;

    /// <summary>
    /// Screen messages shown in this update, so two running experiments do not say the same thing twice
    /// </summary>
    private readonly HashSet<string> _said = [];

    /// <summary>
    /// The running experiments: at most one normal experiment, plus those that run next to it (Experiment.Parallel: the long stay and the plants)
    /// </summary>
    private readonly List<ActiveExperiment> _runningExperiments = [];

    /// <summary>
    /// Part menu (PAW): the running experiment and its progress; hidden without one
    /// </summary>
    [KSPField(guiActive = false, guiName = "#autoLOC_LTech_Skylab_016")]
    public string experimentStatus = string.Empty;

    /// <summary>
    /// Part menu (PAW): the first experiment that runs next to it (the long stay or the plants)
    /// </summary>
    [KSPField(guiActive = false, guiName = "#autoLOC_LTech_Skylab_019")]
    public string parallelStatus = string.Empty;

    /// <summary>
    /// Part menu (PAW): the second experiment that runs next to it
    /// </summary>
    [KSPField(guiActive = false, guiName = "#autoLOC_LTech_Skylab_019")]
    public string parallelStatus2 = string.Empty;

    /// <summary>
    /// The crew requirements of this part
    /// </summary>
    private SkylabCore _skylabCoreModule;

    /// <summary>
    /// The open Skylab window of this part, or null
    /// </summary>
    internal WindowSkylab Window;

    /// <summary>
    /// Every experiment finished in a Skylab (experiment id, body, situation), for the Skylab contracts
    /// </summary>
    internal static event Action<string, CelestialBody, ExperimentSituations> ExperimentFinished;

    #region Properties

    /// <summary>
    /// The total radiation dose that goes with a stored microbe culture result
    /// </summary>
    private readonly Dictionary<ScienceData, double> _doses = [];

    /// <summary>
    /// Experiment progress, by ActiveExperiment.Key
    /// </summary>
    internal readonly Dictionary<string, ExpStatus> ExpStatuses = [];

    #endregion

    #region Event Handlers

    /// <summary>
    /// Hooks up the pause events and starts with no running experiments
    /// </summary>
    public new void Awake()
    {
        base.Awake();
        GameEvents.onGamePause.Add(OnPause);
        GameEvents.onGameUnpause.Add(OnUnpause);
        _runningExperiments.Clear();
    }

    /// <summary>
    /// Saves the results and the experiment progress in the part's module node
    /// </summary>
    /// <param name="node">The module node</param>
    public override void OnSave(ConfigNode node)
    {
        foreach (ScienceData data in StoredData)
        {
            ConfigNode dataNode = node.AddNode(ScienceDataNode);
            data.Save(dataNode);

            if (_doses.TryGetValue(data, out double dose))
                dataNode.AddValue(DoseValue, dose.ToString("R", CultureInfo.InvariantCulture));
        }

        foreach (ExpStatus data in ExpStatuses.Values)
            data.Save(node.AddNode(ExpStatus.StatusNode));
    }

    /// <summary>
    /// Restores what OnSave wrote (or what the background processing updated in the meantime)
    /// </summary>
    /// <param name="node">The module node</param>
    public override void OnLoad(ConfigNode node)
    {
        StoredData.Clear();
        _doses.Clear();
        ExpStatuses.Clear();
        _runningExperiments.Clear();

        if (node.HasNode(ScienceDataNode))
        {
            foreach (ConfigNode dataNode in node.GetNodes(ScienceDataNode))
            {
                ScienceData data = new(dataNode);
                StoredData.Add(data);

                double dose = 0;

                if (dataNode.TryGetValue(DoseValue, ref dose))
                    _doses[data] = dose;
            }
        }

        if (node.HasNode(ExpStatus.StatusNode))
        {
            foreach (ConfigNode dataNode in node.GetNodes(ExpStatus.StatusNode))
            {
                ExpStatus data = ExpStatus.Load(dataNode, this);

                if (!string.IsNullOrEmpty(data.Key) && !ExpStatuses.ContainsKey(data.Key))
                {
                    ExpStatuses.Add(data.Key, data);
                    Log.Debug("Loaded " + data.Key + (data.Active ? " (running)" : "") + ": progress " + data.ProcessedResource.ToString("0.###", CultureInfo.InvariantCulture) + " of " + data.ReqAmount.ToString("0.###", CultureInfo.InvariantCulture) + " " + data.ReqResource);
                }
            }
        }
    }

    /// <summary>
    /// In flight: finds the SkylabCore and starts the update loops
    /// </summary>
    public void Start()
    {
        if (HighLogic.LoadedSceneIsFlight)
        {
            _skylabCoreModule = part.FindModuleImplementing<SkylabCore>();
            StartCoroutine(nameof(SlowUpdate));
            StartCoroutine(ExperimentUpdate());
        }
    }

    /// <summary>
    /// One update loop per part for the whole flight scene: once a second it advances every running experiment
    /// </summary>
    /// <returns>The coroutine</returns>
    private IEnumerator ExperimentUpdate()
    {
        while (true)
        {
            yield return new WaitForSecondsRealtime(1);

            if (_runningExperiments.Count == 0)
                continue;

            _said.Clear();
            bool crewPaused = CheckCrewPause();

            foreach (ActiveExperiment run in _runningExperiments.ToList())
                Do_SlowUpdate(run, crewPaused);
        }
    }

    /// <summary>
    /// Keeps the part menu (PAW) buttons up to date
    /// </summary>
    /// <returns>The coroutine</returns>
    private IEnumerator SlowUpdate()
    {
        while (true)
        {
            UpdateUI();
            yield return new WaitForSecondsRealtime(0.25f);
        }
    }

    /// <summary>
    /// Stops the update loops and unhooks the pause events
    /// </summary>
    public void OnDestroy()
    {
        StopAllCoroutines();
        GameEvents.onGamePause.Remove(OnPause);
        GameEvents.onGameUnpause.Remove(OnUnpause);
    }

    /// <summary>
    /// Part menu: the data buttons only with results, the window button only when the lab is ready, and the experiment status
    /// </summary>
    private void UpdateUI()
    {
        // Data buttons only when there are results
        Events[nameof(EvaCollect)].active = StoredData.Count > 0;
        Events[nameof(ReviewDataEvent)].active = StoredData.Count > 0;

        Events[nameof(OpenGui)].guiActive = LabReady();

        ShowStatus(nameof(experimentStatus), _runningExperiments.FirstOrDefault(r => !IsParallel(r)));
        ShowStatus(nameof(parallelStatus), _runningExperiments.FirstOrDefault(IsParallel));
        ShowStatus(nameof(parallelStatus2), _runningExperiments.Where(IsParallel).Skip(1).FirstOrDefault());
    }

    /// <summary>
    /// Shows the status of <paramref name="run"/> in a PAW field, or hides the field without one
    /// </summary>
    /// <param name="field">The name of the PAW field</param>
    /// <param name="run">The running experiment, or null</param>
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
    /// <param name="run">The running experiment</param>
    /// <returns>The status line, or null</returns>
    private string StatusText(ActiveExperiment run)
    {
        string key = run.Key;

        if (key == null || !ExpStatuses.TryGetValue(key, out ExpStatus status) || !Experiments.TryGetValue(run.ActiveExpId, out Experiment experiment))
            return null;

        double percent = experiment.ResourceAmtRequired > 0 ? status.ProcessedResource / experiment.ResourceAmtRequired * 100 : 100;

        if (percent >= 100)
            return Localizer.Format("#autoLOC_LTech_Skylab_017", experiment.Label);

        if (run.PauseReason != null)
            return Localizer.Format("#autoLOC_LTech_Skylab_011", experiment.Label, percent.ToString("F1", CultureInfo.CurrentCulture), run.PauseReason);

        return Localizer.Format("#autoLOC_LTech_Skylab_018", experiment.Label, percent.ToString("F1", CultureInfo.CurrentCulture));
    }

    /// <summary>
    /// True for an experiment that runs next to the others (the long stay and the plants)
    /// </summary>
    /// <param name="run">A running experiment</param>
    /// <returns>True when it runs next to the others</returns>
    private static bool IsParallel(ActiveExperiment run)
    {
        return Experiments.TryGetValue(run.ActiveExpId, out Experiment e) && e.Parallel;
    }

    /// <summary>
    /// The running experiment <paramref name="expId"/>, or null
    /// </summary>
    /// <param name="expId">The experiment id</param>
    /// <returns>The running experiment, or null when it does not run</returns>
    internal ActiveExperiment Running(string expId)
    {
        return _runningExperiments.FirstOrDefault(r => r.ActiveExpId == expId);
    }

    /// <summary>
    /// True when experiment <paramref name="expId"/> may start now: it does not run yet, and no other normal experiment runs (unless it runs next to the others)
    /// </summary>
    /// <param name="expId">The experiment id</param>
    /// <returns>True when it may start</returns>
    internal bool CanStart(string expId)
    {
        if (Running(expId) != null || !Experiments.TryGetValue(expId, out Experiment e))
            return false;

        return e.Parallel || _runningExperiments.All(IsParallel);
    }

    /// <summary>
    /// A screen message, once per update even when several experiments say it
    /// </summary>
    /// <param name="text">The localized message</param>
    private void Say(string text)
    {
        if (_said.Add(text))
            Utils.DisplayScreenMsg(text);
    }

    /// <summary>
    /// Enough crew and scientist experience, and not on or near Kerbin (see SkylabCore)
    /// </summary>
    /// <returns>True when the lab can run experiments</returns>
    private bool LabReady()
    {
        return _skylabCoreModule != null && part.protoModuleCrew.Count >= _skylabCoreModule.RequiredCrew && !Utils.CheckBoring(vessel) && _skylabCoreModule.GetCrewScientistTotals() >= _skylabCoreModule.RequiredScientistLevels;
    }

    /// <summary>
    /// Hide the result dialog while the game is paused
    /// </summary>
    private void OnPause()
    {
        if (ResultDialog != null)
            ResultDialog.gameObject.SetActive(false);
    }

    /// <summary>
    /// Shows the result dialog again after the pause
    /// </summary>
    private void OnUnpause()
    {
        if (ResultDialog != null)
            ResultDialog.gameObject.SetActive(true);
    }

    #endregion

    #region Results

    /// <summary>
    /// The dose text of a microbe culture result, under the result
    /// </summary>
    /// <param name="data">The stored result</param>
    /// <returns>The localized text, or null</returns>
    protected override string ResultText(ScienceData data)
    {
        return DoseText(data);
    }

    /// <summary>
    /// For a microbe culture result: the total dose and what it did to the cultures (low, medium or high); null for other results
    /// </summary>
    /// <param name="data">A stored result</param>
    /// <returns>The localized text, or null</returns>
    private string DoseText(ScienceData data)
    {
        if (!_doses.TryGetValue(data, out double dose))
            return null;

        string key = dose < DoseLow ? "#autoLOC_LTech_Microbe_Low" : dose < DoseHigh ? "#autoLOC_LTech_Microbe_Medium" : "#autoLOC_LTech_Microbe_High";

        return Localizer.Format(key, dose.ToString(dose < 1 ? "0.###" : dose < 10 ? "0.#" : "0", CultureInfo.CurrentCulture));
    }

    /// <summary>
    /// Forgets the dose of a result that left the part
    /// </summary>
    /// <param name="removed">The result that left, or null when one was added</param>
    protected override void StoredDataChanged(ScienceData removed)
    {
        if (removed != null)
            _doses.Remove(removed);
    }

    #endregion
}