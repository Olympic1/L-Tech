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

using System.Collections.Generic;
using KSP.Localization;
using LtScience.Modules;
using UnityEngine;

namespace LtScience.Windows
{
    /// <summary>
    /// Experiment window of one Skylab part (stock PopupDialog, opened from its part menu). Lists the
    /// experiments: start one, follow its progress, cancel it (two clicks) or finalize it when complete.
    /// Lives as a component on the part; destroying it closes the window.
    /// </summary>
    internal class WindowSkylab : MonoBehaviour
    {
        private const float Width = 360f;
        private const float ButtonHeight = 30f;

        // Shared by all Skylab windows; null until the first window takes the game setting
        internal static bool? exitWarpWhenDone;

        internal SkylabExperiment LabExp { get; set; }

        private PopupDialog _dialog;

        // Cancel takes two clicks: the first arms it for 5 seconds (real time, so warp does not skip it)
        private bool _clickToCancel;
        private float _clickToCancelTime;

        private void Start()
        {
            if (exitWarpWhenDone == null)
                exitWarpWhenDone = HighLogic.CurrentGame.Parameters.CustomParams<LTech_1>().exitWarpWhenDone;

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

        // Hidden with the rest of the UI (F2)
        private void OnHideUI() { if (_dialog != null) _dialog.gameObject.SetActive(false); }

        private void OnShowUI() { if (_dialog != null) _dialog.gameObject.SetActive(true); }

        private void Spawn()
        {
            var rows = new List<DialogGUIBase>
            {
                new DialogGUILabel(SituationText, true),
                new DialogGUIToggle(() => exitWarpWhenDone ?? true, Localizer.Format("#autoLOC_LTech_Skylab_009"), b => exitWarpWhenDone = b),
                new DialogGUISpace(6)
            };

            // One button per experiment
            foreach (Experiment e in Addon.experiments.Values)
            {
                Experiment experiment = e;
                rows.Add(new DialogGUIButton(() => ButtonText(experiment), () => OnExperimentClicked(experiment), () => ButtonEnabled(experiment),
                    Width - 20, ButtonHeight, false)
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

            var dialog = new MultiOptionDialog("LTechSkylab_" + LabExp.part.flightID, "", Localizer.Format("#autoLOC_LTech_Skylab_001"),
                HighLogic.UISkin, Width, new DialogGUIVerticalLayout(rows.ToArray()));

            PopupDialog spawned = PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), dialog, false, HighLogic.UISkin, false);
            _dialog = spawned;
            spawned.onDestroy.AddListener(() => OnDialogDestroyed(spawned));
        }

        // Closed by the game itself (Escape): close through the part, so its menu says "Open" again.
        // OnDestroy clears _dialog first, so closing it ourselves does not count.
        private void OnDialogDestroyed(PopupDialog dialog)
        {
            if (!ReferenceEquals(_dialog, dialog))
                return;

            _dialog = null;
            if (this != null && LabExp != null && LabExp.windowSkylab == this)
                LabExp.ToggleGUI();
        }

        // Situation of the Skylab's own vessel (the active vessel can be another one nearby)
        private string SituationText()
        {
            Vessel labVessel = LabExp.vessel;
            if (labVessel == null)
                return "";

            ExperimentSituations vesselSit = ScienceUtil.GetExperimentSituation(labVessel);
            string result;
            switch (vesselSit)
            {
                case ExperimentSituations.InSpaceHigh:
                    result = Localizer.Format("#autoLOC_LTech_Skylab_013", labVessel.mainBody.displayName);
                    break;
                case ExperimentSituations.InSpaceLow:
                    result = Localizer.Format("#autoLOC_LTech_Skylab_014", labVessel.mainBody.displayName);
                    break;
                default:
                    result = Localizer.Format("#autoLOC_LTech_Skylab_015", vesselSit.displayDescription(), labVessel.mainBody.displayName);
                    break;
            }
            return Localizer.Format("#autoLOC_LTech_Skylab_008", result);
        }

        // Status of the experiment that is running in this Skylab, if it is this one
        private ExpStatus RunningStatus(Experiment e)
        {
            ActiveExperiment active = LabExp.activeExperiment;
            if (active == null || active.activeExpid != e.name)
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

        // Without an active experiment every button starts its experiment; with one, only that one is enabled
        private bool ButtonEnabled(Experiment e)
        {
            return LabExp.activeExperiment == null || RunningStatus(e) != null;
        }

        private string ButtonText(Experiment e)
        {
            if (_clickToCancel && Time.realtimeSinceStartup - _clickToCancelTime > 5)
                _clickToCancel = false;

            ExpStatus status = RunningStatus(e);
            if (status == null)
                return e.label;

            double percent = Percent(e, status);
            if (percent >= 100)
                return Localizer.Format("#autoLOC_LTech_Skylab_012", e.label);

            return Localizer.Format(_clickToCancel ? "#autoLOC_LTech_Skylab_010" : "#autoLOC_LTech_Skylab_011", e.label, percent.ToString("F2"));
        }

        // Start; or, for the running experiment, finalize when complete, else cancel (second click within 5 s)
        private void OnExperimentClicked(Experiment e)
        {
            ExpStatus status = RunningStatus(e);
            if (status == null)
            {
                if (LabExp.activeExperiment == null)
                    LabExp.DoScience(e.name);
                return;
            }

            if (Percent(e, status) >= 100)
            {
                LabExp.FinalizeExperiment();
            }
            else if (_clickToCancel)
            {
                LabExp.CancelExperiment();
                _clickToCancel = false;
            }
            else
            {
                _clickToCancel = true;
                _clickToCancelTime = Time.realtimeSinceStartup;
            }
        }
    }
}
