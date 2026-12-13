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
using KSP.Localization;
using LtScience.Modules;
using LtScience.Utilities;
using UnityEngine;

using static LtScience.Addon;

namespace LtScience.Windows
{
    /// <summary>
    /// Experiment window of one Skylab part (opened from its part menu). Lists the experiments:
    /// start one, follow its progress, cancel it (two clicks) or finalize it when complete.
    /// </summary>
    internal class WindowSkylab : MonoBehaviour
    {
        internal Rect position = new Rect(20, 60, 0, 0);

        // GUI tooltip and label support
        private string _label = string.Empty;
        private string _tooltip = string.Empty;
        private GUIContent _guiLabel;

        private const int height = 25;

        private SkylabExperiment _labExp;

        int winID;

        internal SkylabExperiment LabExp { get { return _labExp; } set { _labExp = value; } }

        bool visible = true;

        // Shared by all Skylab windows; null until the first window takes the game setting
        static public bool? exitWarpWhenDone;

        void Awake()
        {
            if (exitWarpWhenDone == null)
                exitWarpWhenDone = HighLogic.CurrentGame.Parameters.CustomParams<LTech_1>().exitWarpWhenDone;

        }
        void Start()
        {
            GameEvents.onHideUI.Add(OnHideUI);
            GameEvents.onShowUI.Add(OnShowUI);
            GameEvents.onGamePause.Add(OnHideUI);
            GameEvents.onGameUnpause.Add(OnShowUI);
            winID = WindowHelper.NextWindowId("SkylabExperiment");
        }
        void OnDestroy()
        {
            GameEvents.onHideUI.Remove(OnHideUI);
            GameEvents.onShowUI.Remove(OnShowUI);
            GameEvents.onGamePause.Remove(OnHideUI);
            GameEvents.onGameUnpause.Remove(OnShowUI);
            ClickThroughLock.Release(LockId);
        }

        private string LockId { get { return "LTech_SkylabWindow_" + winID; } }

        // Hidden with the rest of the UI (F2) and while paused
        private void OnHideUI() { visible = false; }

        private void OnShowUI() { visible = true; }

        void OnGUI()
        {
            if (visible)
            {
                if (!HighLogic.CurrentGame.Parameters.CustomParams<LTech_1>().useAltSkin)
                    GUI.skin = HighLogic.Skin;
                position = ClickThroughLock.Window(LockId, winID, this.position, Display, Localizer.Format("#autoLOC_LTech_Skylab_001"), GUILayout.MinHeight(20));
            }
            else
            {
                ClickThroughLock.Release(LockId);
            }
        }
        // Window content: close button, experiment list, actions
        internal void Display(int windowId)
        {
            try
            {
                Rect rect = new Rect(position.width - 20, 4, 16, 16);
                _label = "x";
                _tooltip = Localizer.Format("#autoLOC_LTech_Skylab_tt_001");
                _guiLabel = new GUIContent(_label, _tooltip);
                // ToggleGUI destroys this window and resets the part menu text
                if (GUI.Button(rect, _guiLabel))
                {
                    _labExp.ToggleGUI();
                    return;
                }

                GUILayout.BeginVertical();

                StartExperiment();

                DisplayActions();

                GUILayout.EndVertical();

                GUI.DragWindow(new Rect(0, 0, Screen.width, 30));
                Addon.RepositionWindow(ref position);
            }
            catch (Exception ex)
            {
                if (!Addon.FrameErrTripped)
                {
                    Log.Error($"WindowSkylab.Display. Error: {ex.Message}\r\n\r\n{ex.StackTrace}");
                    Addon.FrameErrTripped = true;
                }
            }
        }

        // Cancel takes two clicks: the first arms it for 5 seconds (real time, so warp does not skip it)
        bool clickToDel = false;
        float clicktoDelTime = 0;

        // One button per experiment. Without an active experiment, a click starts it; with one, only
        // the active experiment's button is enabled and shows its progress (cancel or finalize).
        private void StartExperiment()
        {
            if (clickToDel && Time.realtimeSinceStartup - clicktoDelTime > 5)
                clickToDel = false;
            try
            {
                // Situation of the Skylab's own vessel (the active vessel can be another one nearby)
                Vessel labVessel = _labExp.vessel;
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
                GUILayout.Label(Localizer.Format("#autoLOC_LTech_Skylab_008", result));
                exitWarpWhenDone = GUILayout.Toggle((bool)exitWarpWhenDone, Localizer.Format("#autoLOC_LTech_Skylab_009"));

                GUILayout.Space(height);
                foreach (Experiment e in Addon.experiments.Values)
                {
                    double percent = 0;
                    if (_labExp.activeExperiment != null)
                    {
                        if (_labExp.activeExperiment.Key != null &&
                            _labExp.expStatuses.ContainsKey(_labExp.activeExperiment.Key) &&
                            _labExp.expStatuses[_labExp.activeExperiment.Key].active &&
                            _labExp.expStatuses[_labExp.activeExperiment.Key].expId == e.name)
                        {

                            // +0.001 keeps a just-started experiment above 0, which the click handler reads as "not running"
                            percent = 0.001 + _labExp.expStatuses[_labExp.activeExperiment.Key].processedResource / Addon.experiments[_labExp.activeExperiment.activeExpid].resourceAmtRequired * 100;
                            if (percent < 100f)
                            {
                                if (clickToDel)
                                    _guiLabel = new GUIContent(Localizer.Format("#autoLOC_LTech_Skylab_010", e.label, percent.ToString("F2")), e.tooltip);
                                else
                                    _guiLabel = new GUIContent(Localizer.Format("#autoLOC_LTech_Skylab_011", e.label, percent.ToString("F2")), e.tooltip);
                            }
                            else
                            {
                                _guiLabel = new GUIContent(Localizer.Format("#autoLOC_LTech_Skylab_012", e.label), e.tooltip);
                            }
                            GUI.enabled = true;
                        }
                        else
                        {
                            _guiLabel = new GUIContent(e.label, e.tooltip);
                            GUI.enabled = false;
                        }
                    }
                    else
                    {
                        // No experiment running: plain button
                        _guiLabel = new GUIContent(e.label, e.tooltip);
                    }
                    if (GUILayout.Button(_guiLabel, GUILayout.Height(height)))
                    {
                        if (percent == 0)
                            _labExp.DoScience(e.name);
                        else
                        {
                            if (percent < 100)
                            {
                                if (clickToDel)
                                {
                                    _labExp.CancelExperiment();
                                    clickToDel = false;
                                }
                                else
                                {
                                    clickToDel = true;
                                    clicktoDelTime = Time.realtimeSinceStartup;
                                }
                            }
                            else
                                _labExp.FinalizeExperiment();
                        }
                    }
                    GUI.enabled = true;
                }
            }
            catch (Exception ex)
            {
                Log.Error($"WindowSkylab.DisplayExperiments. Error: {ex.Message}\r\n\r\n{ex.StackTrace}");
            }
        }

        private void DisplayActions()
        {
            try
            {
                GUILayout.BeginHorizontal();

                // Close button
                _label = Localizer.Format("#autoLOC_LTech_Skylab_006");
                _tooltip = Localizer.Format("#autoLOC_LTech_Skylab_tt_006");
                _guiLabel = new GUIContent(_label, _tooltip);
                // ToggleGUI destroys this window and resets the part menu text
                if (GUILayout.Button(_guiLabel, GUILayout.Height(height)))
                    _labExp.ToggleGUI();
                GUILayout.EndHorizontal();
            }
            catch (Exception ex)
            {
                if (!Addon.FrameErrTripped)
                {
                    Log.Error($"WindowSkylab.DisplayActions. Error: {ex.Message}\r\n\r\n{ex.StackTrace}");
                    Addon.FrameErrTripped = true;
                }
            }
        }
    }
}
