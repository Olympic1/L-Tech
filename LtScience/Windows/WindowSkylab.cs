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

using System.Collections.Generic;
using System.Linq;
using KSP.Localization;
using LtScience.Modules;
using LtScience.Utilities;
using UnityEngine;

namespace LtScience.Windows;

/// <summary>
/// Experiment window of one Skylab part (stock PopupDialog, opened from its part menu).
/// Lists the experiments: start one, follow its progress, cancel it (two clicks) or finalize it when complete.
/// Lives as a component on the part; destroying it closes the window.
/// </summary>
internal class WindowSkylab : MonoBehaviour
{
    private const float Width = 460f;
    private const float ButtonHeight = 30f;

    /// <summary>
    /// Cancel takes two clicks: the first arms it for 5 seconds (real time, so warp does not skip it), for that experiment only
    /// </summary>
    private string _clickToCancel;
    private float _clickToCancelTime;

    private PopupDialog _dialog;

    internal SkylabExperiment LabExp { get; set; }

    private void Start()
    {
        GameEvents.onHideUI.Add(OnHideUI);
        GameEvents.onShowUI.Add(OnShowUI);
        Spawn();
    }

    private void OnDestroy()
    {
        GameEvents.onHideUI.Remove(OnHideUI);
        GameEvents.onShowUI.Remove(OnShowUI);
        PopupDialog dialog = _dialog;
        _dialog = null;
        dialog?.Dismiss();
    }

    /// <summary>
    /// Hidden with the rest of the UI (F2)
    /// </summary>
    private void OnHideUI()
    {
        _dialog?.gameObject.SetActive(false);
    }

    private void OnShowUI()
    {
        _dialog?.gameObject.SetActive(true);
    }

    private void Spawn()
    {
        var rows = new List<DialogGUIBase>
        {
            new DialogGUILabel(SituationText, true),

            // Same setting as in the L-Tech settings window; saved at once
            new DialogGUIToggle(() => Settings.exitWarpWhenDone, Localizer.Format("#autoLOC_LTech_Skylab_009"), Settings.SetExitWarpWhenDone),
            new DialogGUISpace(6)
        };

        // One button per experiment, under a heading per theme (themes in the order of the config; without a theme at the end)
        List<Experiment> all = [.. Addon.experiments.Values];
        List<string> groups = [.. all.Select(e => e.group).Where(g => !string.IsNullOrEmpty(g)).Distinct()];
        string lastGroup = null;

        foreach (Experiment e in all.OrderBy(e => string.IsNullOrEmpty(e.group) ? groups.Count : groups.IndexOf(e.group)))
        {
            Experiment experiment = e;

            if (!string.IsNullOrEmpty(e.group) && e.group != lastGroup)
            {
                if (lastGroup != null)
                    rows.Add(new DialogGUISpace(4));

                rows.Add(new DialogGUILabel("<b>" + e.group + "</b>", true));
                lastGroup = e.group;
            }

            rows.Add(new DialogGUIButton(() => ButtonText(experiment), () => OnExperimentClicked(experiment), () => ButtonEnabled(experiment), Width - 20, ButtonHeight, false)
            {
                tooltipText = experiment.tooltip
            });
        }

        rows.Add(new DialogGUISpace(6));

        // ToggleGUI destroys this component, which closes the window and resets the part menu text
        rows.Add(new DialogGUIButton(Localizer.Format("#autoLOC_LTech_Skylab_006"), () => LabExp.ToggleGUI(), false)
        {
            tooltipText = Localizer.Format("#autoLOC_LTech_Skylab_tt_006")
        });

        var dialog = new MultiOptionDialog("LTechSkylab_" + LabExp.part.flightID, "", Localizer.Format("#autoLOC_LTech_Skylab_001"), HighLogic.UISkin, Width, new DialogGUIVerticalLayout([.. rows]));

        var spawned = PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), dialog, false, HighLogic.UISkin, false);
        _dialog = spawned;
        Utils.AddTooltips(dialog.Options);
        spawned.onDestroy.AddListener(() => OnDialogDestroyed(spawned));
    }

    /// <summary>
    /// Closed by the game itself (Escape): close through the part, so its menu says "Open" again.
    /// OnDestroy clears _dialog first, so closing it ourselves does not count.
    /// </summary>
    /// <param name="dialog"></param>
    private void OnDialogDestroyed(PopupDialog dialog)
    {
        if (!ReferenceEquals(_dialog, dialog))
            return;

        _dialog = null;

        if (this != null && LabExp != null && LabExp.windowSkylab == this)
            LabExp.ToggleGUI();
    }

    /// <summary>
    /// Situation of the Skylab's own vessel (the active vessel can be another one nearby)
    /// </summary>
    /// <returns></returns>
    private string SituationText()
    {
        Vessel labVessel = LabExp.vessel;

        if (labVessel == null)
            return "";

        ExperimentSituations vesselSit = ScienceUtil.GetExperimentSituation(labVessel);

        string result = vesselSit switch
        {
            ExperimentSituations.InSpaceHigh => Localizer.Format("#autoLOC_LTech_Skylab_013", labVessel.mainBody.displayName),
            ExperimentSituations.InSpaceLow => Localizer.Format("#autoLOC_LTech_Skylab_014", labVessel.mainBody.displayName),
            _ => Localizer.Format("#autoLOC_LTech_Skylab_015", vesselSit.displayDescription(), labVessel.mainBody.displayName)
        };

        return Localizer.Format("#autoLOC_LTech_Skylab_008", result);
    }

    /// <summary>
    /// Status of experiment <paramref name="e"/> if it is running in this Skylab, else null
    /// </summary>
    /// <param name="e"></param>
    /// <param name="active">The running experiment</param>
    /// <returns></returns>
    private ExpStatus RunningStatus(Experiment e, out ActiveExperiment active)
    {
        active = LabExp.Running(e.name);

        if (active == null)
            return null;

        string key = active.Key;

        if (key == null || !LabExp.expStatuses.TryGetValue(key, out ExpStatus status) || !status.active)
            return null;

        return status;
    }

    private static double Percent(Experiment e, ExpStatus status)
    {
        return e.resourceAmtRequired > 0 ? status.processedResource / e.resourceAmtRequired * 100 : 100;
    }

    /// <summary>
    /// A running experiment's button stays enabled (finalize or cancel); the others only when they can start
    /// (one experiment at a time, and the long stay next to it)
    /// </summary>
    /// <param name="e"></param>
    /// <returns></returns>
    private bool ButtonEnabled(Experiment e)
    {
        return RunningStatus(e, out _) != null || LabExp.CanStart(e.name);
    }

    private string ButtonText(Experiment e)
    {
        if (_clickToCancel != null && Time.realtimeSinceStartup - _clickToCancelTime > 5)
            _clickToCancel = null;

        ExpStatus status = RunningStatus(e, out ActiveExperiment active);

        // Not running: what it will use, e.g. "Study fluids (5 Clip Boards + 300 EC)"; ElectricCharge as EC, so the text fits on one line
        if (status == null)
        {
            string resourceName = PartResourceLibrary.Instance.GetDefinition(e.neededResourceName)?.displayName ?? e.neededResourceName;

            if (e.ecRequired > 0 && e.neededResourceName != "ElectricCharge")
                return Localizer.Format("#autoLOC_LTech_Skylab_025", e.label, e.resourceAmtRequired.ToString("0.##"), resourceName, e.ecRequired.ToString("0"), Localizer.Format(PartResourceLibrary.Instance.GetDefinition("ElectricCharge")?.abbreviation ?? "EC"));

            return Localizer.Format("#autoLOC_LTech_Skylab_017", e.label, e.resourceAmtRequired.ToString("0.##"), resourceName);
        }

        double percent = Percent(e, status);

        if (percent >= 100)
            return Localizer.Format("#autoLOC_LTech_Skylab_012", e.label);

        if (_clickToCancel == e.name)
            return Localizer.Format("#autoLOC_LTech_Skylab_010", e.label, percent.ToString("F2"));

        // Paused: say why, e.g. "Grow crystals - 12.50 % (paused: no Electric Charge)"
        if (active.pauseReason != null)
            return Localizer.Format("#autoLOC_LTech_Skylab_018", e.label, percent.ToString("F2"), active.pauseReason);

        return Localizer.Format("#autoLOC_LTech_Skylab_011", e.label, percent.ToString("F2"));
    }

    /// <summary>
    /// Start; or, for the running experiment, finalize when complete, else cancel (second click within 5 s)
    /// </summary>
    /// <param name="e"></param>
    private void OnExperimentClicked(Experiment e)
    {
        ExpStatus status = RunningStatus(e, out ActiveExperiment active);

        if (status == null)
        {
            if (LabExp.CanStart(e.name))
                LabExp.DoScience(e.name);

            return;
        }

        if (Percent(e, status) >= 100)
        {
            LabExp.FinalizeExperiment(active);
        }
        else if (_clickToCancel == e.name)
        {
            LabExp.CancelExperiment(active);
            _clickToCancel = null;
        }
        else
        {
            _clickToCancel = e.name;
            _clickToCancelTime = Time.realtimeSinceStartup;
        }
    }
}