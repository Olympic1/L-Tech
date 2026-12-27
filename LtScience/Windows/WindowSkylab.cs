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
using System.Globalization;
using System.Linq;
using KSP.Localization;
using LtScience.Utilities;
using UnityEngine;
using LtScience.Modules.Skylab;

namespace LtScience.Windows;

/// <summary>
/// Experiment window of one Skylab part (stock PopupDialog, opened from its part menu).
/// Lists the experiments: start one, follow its progress, cancel it (two clicks) or finalize it when complete.
/// Lives as a component on the part; destroying it closes the window.
/// </summary>
internal class WindowSkylab : MonoBehaviour
{
    /// <summary>
    /// All Skylabs share one remembered position
    /// </summary>
    private const string PositionName = "LTechSkylab";

    // Sizes in pixels
    private const float Width = 460f;
    private const float ContentWidth = Width - WindowTracker.DialogMargins;
    private const float ButtonHeight = 30f;

    /// <summary>
    /// Cancel takes two clicks: the first arms it for 5 seconds (real time, so warp does not skip it), for that experiment only.
    /// </summary>
    private string _clickToCancel;
    private float _clickToCancelTime;

    /// <summary>
    /// The open window, or null
    /// </summary>
    private PopupDialog _dialog;

    /// <summary>
    /// The Skylab this window belongs to
    /// </summary>
    internal SkylabExperiment LabExp { get; set; }

    /// <summary>
    /// Hooks up F2 and opens the window.
    /// </summary>
    private void Start()
    {
        GameEvents.onHideUI.Add(OnHideUI);
        GameEvents.onShowUI.Add(OnShowUI);
        Spawn();
    }

    /// <summary>
    /// Unhooks F2 and closes the window.
    /// </summary>
    private void OnDestroy()
    {
        GameEvents.onHideUI.Remove(OnHideUI);
        GameEvents.onShowUI.Remove(OnShowUI);
        PopupDialog dialog = _dialog;
        _dialog = null;

        if (dialog != null)
            dialog.Dismiss();
    }

    /// <summary>
    /// Hidden with the rest of the UI (F2).
    /// </summary>
    private void OnHideUI()
    {
        if (_dialog != null)
            _dialog.gameObject.SetActive(false);
    }

    /// <summary>
    /// F2 shows the UI again: also the window.
    /// </summary>
    private void OnShowUI()
    {
        if (_dialog != null)
            _dialog.gameObject.SetActive(true);
    }

    /// <summary>
    /// Builds and opens the window: the situation, the stop-warp and alarm toggles, one button per experiment under its theme, and Close.
    /// </summary>
    private void Spawn()
    {
        List<DialogGUIBase> rows =
        [
            new DialogGUILabel(SituationText, true),

            // Same settings as in the L-Tech settings window; saved at once
            new DialogGUIToggle(() => Settings.ExitWarpWhenDone, Localizer.Format("#autoLOC_LTech_Skylab_003"), Settings.SetExitWarpWhenDone),
            new DialogGUIToggle(() => Settings.AlarmForLongExperiments, Localizer.Format("#autoLOC_LTech_Settings_015"), Settings.SetAlarmForLongExperiments)
            {
                tooltipText = Localizer.Format("#autoLOC_LTech_Settings_tt_015")
            },
            new DialogGUISpace(6)
        ];

        // One button per experiment, under a heading per theme (themes in the order of the config; without a theme at the end)
        List<Experiment> allExperiments = [.. Addon.Experiments.Values];
        List<string> groups = [.. allExperiments.Select(e => e.Group).Where(g => !string.IsNullOrEmpty(g)).Distinct()];
        string lastGroup = null;

        foreach (Experiment exp in allExperiments.OrderBy(e => string.IsNullOrEmpty(e.Group) ? groups.Count : groups.IndexOf(e.Group)))
        {
            Experiment experiment = exp;

            if (!string.IsNullOrEmpty(exp.Group) && exp.Group != lastGroup)
            {
                if (lastGroup != null)
                    rows.Add(new DialogGUISpace(4));

                rows.Add(new DialogGUILabel("<b>" + exp.Group + "</b>", true));
                lastGroup = exp.Group;
            }

            rows.Add(new DialogGUIButton(() => ButtonText(experiment), () => OnExperimentClicked(experiment), () => ButtonEnabled(experiment), ContentWidth, ButtonHeight, false)
            {
                tooltipText = experiment.Tooltip
            });
        }

        rows.Add(new DialogGUISpace(6));

        // ToggleGUI destroys this component, which closes the window and resets the part menu text
        rows.Add(new DialogGUIButton(Localizer.Format("#autoLOC_LTech_Skylab_020"), () => LabExp.ToggleGUI(), false)
        {
            tooltipText = Localizer.Format("#autoLOC_LTech_Skylab_tt_020")
        });

        MultiOptionDialog dialog = new("LTechSkylab_" + LabExp.part.flightID, "", Localizer.Format("#autoLOC_LTech_Skylab_001"), HighLogic.UISkin, WindowTracker.GetRect(PositionName, Width), new DialogGUIVerticalLayout([.. rows]));

        PopupDialog spawned = PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), dialog, false, HighLogic.UISkin, false);
        _dialog = spawned;
        Utils.AddTooltips(dialog.Options);
        WindowTracker.Track(PositionName, spawned);
        spawned.onDestroy.AddListener(() => OnDialogDestroyed(spawned));
    }

    /// <summary>
    /// Closed by the game itself (Escape): close through the part, so its menu says "Open" again.
    /// OnDestroy clears _dialog first, so closing it ourselves does not count.
    /// </summary>
    /// <param name="dialog">The closed dialog</param>
    private void OnDialogDestroyed(PopupDialog dialog)
    {
        // Not with ==: to Unity a destroyed dialog equals null, so a dialog we closed ourselves would count too
        if (!ReferenceEquals(_dialog, dialog))
            return;

        _dialog = null;

        if (this != null && LabExp != null && LabExp.Window == this)
            LabExp.ToggleGUI();
    }

    /// <summary>
    /// Situation of the Skylab's own vessel (the active vessel can be another one nearby).
    /// </summary>
    /// <returns>The situation line</returns>
    private string SituationText()
    {
        Vessel labVessel = LabExp.vessel;

        if (labVessel == null)
            return "";

        ExperimentSituations vesselSit = ScienceUtil.GetExperimentSituation(labVessel);

        string result = vesselSit switch
        {
            ExperimentSituations.InSpaceHigh => Localizer.Format("#autoLOC_LTech_Skylab_007", labVessel.mainBody.displayName),
            ExperimentSituations.InSpaceLow => Localizer.Format("#autoLOC_LTech_Skylab_008", labVessel.mainBody.displayName),
            _ => Localizer.Format("#autoLOC_LTech_Skylab_009", vesselSit.displayDescription(), labVessel.mainBody.displayName)
        };

        return Localizer.Format("#autoLOC_LTech_Skylab_002", result);
    }

    /// <summary>
    /// Status of experiment <paramref name="exp"/> if it is running in this Skylab, else null.
    /// </summary>
    /// <param name="exp">The experiment</param>
    /// <param name="active">The running experiment</param>
    /// <returns>Its progress, or null when it does not run</returns>
    private ExpStatus RunningStatus(Experiment exp, out ActiveExperiment active)
    {
        active = LabExp.Running(exp.Name);

        if (active == null)
            return null;

        string key = active.Key;

        if (key == null || !LabExp.ExpStatuses.TryGetValue(key, out ExpStatus status) || !status.Active)
            return null;

        return status;
    }

    /// <summary>
    /// How far an experiment is, in percent of its resource.
    /// </summary>
    /// <param name="exp">The experiment</param>
    /// <param name="status">Its progress</param>
    /// <returns>The percentage</returns>
    private static double Percent(Experiment exp, ExpStatus status)
    {
        return exp.ResourceAmtRequired > 0 ? status.ProcessedResource / exp.ResourceAmtRequired * 100 : 100;
    }

    /// <summary>
    /// A running experiment's button stays enabled (finalize or cancel); the others only when they can start.
    /// One experiment at a time, and the long stay and the plants next to it.
    /// </summary>
    /// <param name="exp">The experiment</param>
    /// <returns>True when its button can be clicked</returns>
    private bool ButtonEnabled(Experiment exp)
    {
        return RunningStatus(exp, out _) != null || LabExp.CanStart(exp.Name);
    }

    /// <summary>
    /// The text of an experiment button: what it uses, its progress, why it is paused, or "click to cancel".
    /// </summary>
    /// <param name="exp">The experiment of the button</param>
    /// <returns>The localized text</returns>
    private string ButtonText(Experiment exp)
    {
        if (_clickToCancel != null && Time.realtimeSinceStartup - _clickToCancelTime > 5)
            _clickToCancel = null;

        ExpStatus status = RunningStatus(exp, out ActiveExperiment active);

        // Not running: what it will use, e.g. "Study fluids (5 Clip Boards + 300 EC)"; ElectricCharge as EC, so the text fits on one line
        if (status == null)
        {
            string resourceName = PartResourceLibrary.Instance.GetDefinition(exp.NeededResourceName)?.displayName ?? exp.NeededResourceName;

            if (exp.EcRequired > 0 && exp.NeededResourceName != Utils.EC)
                return Localizer.Format("#autoLOC_LTech_Skylab_015", exp.Label, exp.ResourceAmtRequired.ToString("0.##", CultureInfo.CurrentCulture), resourceName, exp.EcRequired.ToString("0", CultureInfo.CurrentCulture), Localizer.Format(PartResourceLibrary.Instance.GetDefinition(Utils.EC)?.abbreviation ?? "EC"));

            return Localizer.Format("#autoLOC_LTech_Skylab_010", exp.Label, exp.ResourceAmtRequired.ToString("0.##", CultureInfo.CurrentCulture), resourceName);
        }

        double percent = Percent(exp, status);

        if (percent >= 100)
            return Localizer.Format("#autoLOC_LTech_Skylab_006", exp.Label);

        if (_clickToCancel == exp.Name)
            return Localizer.Format("#autoLOC_LTech_Skylab_004", exp.Label, percent.ToString("F2", CultureInfo.CurrentCulture));

        // Paused: say why, e.g. "Grow crystals - 12.50 % (paused: no Electric Charge)"
        if (active.PauseReason != null)
            return Localizer.Format("#autoLOC_LTech_Skylab_011", exp.Label, percent.ToString("F2", CultureInfo.CurrentCulture), active.PauseReason);

        return Localizer.Format("#autoLOC_LTech_Skylab_005", exp.Label, percent.ToString("F2", CultureInfo.CurrentCulture));
    }

    /// <summary>
    /// Start; or, for the running experiment, finalize when complete, else cancel (second click within 5 s).
    /// </summary>
    /// <param name="exp">The experiment of the button</param>
    private void OnExperimentClicked(Experiment exp)
    {
        ExpStatus status = RunningStatus(exp, out ActiveExperiment active);

        if (status == null)
        {
            if (LabExp.CanStart(exp.Name))
                LabExp.DoScience(exp.Name);

            return;
        }

        if (Percent(exp, status) >= 100)
        {
            LabExp.FinalizeExperiment(active);
        }
        else if (_clickToCancel == exp.Name)
        {
            LabExp.CancelExperiment(active);
            _clickToCancel = null;
        }
        else
        {
            _clickToCancel = exp.Name;
            _clickToCancelTime = Time.realtimeSinceStartup;
        }
    }
}