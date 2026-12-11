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
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using KSP.Localization;
using KSP.UI.Screens.Flight.Dialogs;
using LtScience.Utilities;
using LtScience.Windows;
using UnityEngine;

using static LtScience.Addon;

namespace LtScience.Modules
{
    /// <summary>
    /// Definition of one Skylab experiment, read from the LTECH node inside an EXPERIMENT_DEFINITION
    /// (see Resources/Skylab_ScienceDefs.cfg): which resource it uses, how much and how fast.
    /// </summary>
    public class Experiment
    {
        internal string name;
        internal string label;
        internal string tooltip;
        internal string neededResourceName;
        internal double resourceAmtRequired;
        internal double resourceUsageRate;
        internal float xmitDataScalar;
        internal uint biomeMask;
        internal uint situationMask;

        public Experiment(string name, string label, string tooltip, string neededResourceName, float resourceAmtRequired, float resourceUsageRate)
        {
            Init();
            this.name = name;
            this.label = label;
            this.tooltip = tooltip;
            this.neededResourceName = neededResourceName;
            this.resourceAmtRequired = resourceAmtRequired;
            this.resourceUsageRate = resourceUsageRate;
            this.biomeMask = 0;
            this.situationMask = 0;
        }

        protected internal Experiment()
        {
            Init();
        }
        void Init()
        {
            name = "";
            label = "";
            tooltip = "";
            neededResourceName = "";
        }
        internal Experiment(string id)
        {
            Init();
            name = id;
        }
        /// <summary>Creates the experiment <paramref name="id"/> from its LTECH config node.</summary>
        public Experiment Load(string id, ConfigNode node)
        {
            var experiment = new Experiment(id);

            node.TryGetValue("label", ref experiment.label);
            node.TryGetValue("tooltip", ref experiment.tooltip);
            node.TryGetValue("resourceUsed", ref experiment.neededResourceName);
            node.TryGetValue("resourceAmtRequired", ref experiment.resourceAmtRequired);
            node.TryGetValue("xmitDataScalar", ref experiment.xmitDataScalar);
            node.TryGetValue("resourceUsageRate", ref experiment.resourceUsageRate);

            // The cfg holds localization keys; KSP does not translate custom nodes by itself
            experiment.label = Localizer.Format(experiment.label);
            experiment.tooltip = Localizer.Format(experiment.tooltip);
            return experiment;
        }
    }

    /// <summary>
    /// Progress of an experiment in one Skylab part. Saved as an ExpStatus node in the part module,
    /// so it survives saves and can be updated in the background while the vessel is unloaded.
    /// </summary>
    internal class ExpStatus
    {
        internal const string EXPERIMENT_STATUS = "ExpStatus";

        internal string expId;
        internal string key;
        internal string bodyName;
        internal ExperimentSituations vesselSit;
        internal string biome;
        internal double processedResource;
        internal string reqResource;
        internal double reqAmount;
        internal bool active;
        internal double lastTimeUpdated;


        public ExpStatus(string expId, string key, string bodyName, ExperimentSituations vesselSit, string biome, string reqResource, double reqAmount)
        {
            this.expId = expId;
            this.key = key;
            this.bodyName = bodyName;
            this.vesselSit = vesselSit;
            this.processedResource = 0;
            this.biome = biome;
            this.reqResource = reqResource;
            this.reqAmount = reqAmount;
            active = false;
            lastTimeUpdated = 0;
        }

        protected internal ExpStatus() // internal use only
        {

            expId = "";
            key = "";
            bodyName = "";
            reqResource = "";
            biome = "";
            this.processedResource = 0;
            active = false;
        }
        public string Key
        {
            get
            {
                return key;
            }
        }
        /// <summary>
        /// Reads a saved status. With an <paramref name="instance"/> (loading a part), an active
        /// experiment also continues in that part; without one (background processing) it is only read.
        /// </summary>
        public static ExpStatus Load(ConfigNode node, SkylabExperiment instance = null)
        {
            Addon.InitExperiments();
            var expStatus = new ExpStatus();

            node.TryGetValue("expId", ref expStatus.expId);
            node.TryGetValue("key", ref expStatus.key);
            node.TryGetValue("bodyName", ref expStatus.bodyName);
            node.TryGetEnum<ExperimentSituations>("vesselSit", ref expStatus.vesselSit, 0);
            node.TryGetValue("biome", ref expStatus.biome);
            node.TryGetValue("processedResource", ref expStatus.processedResource);
            node.TryGetValue("reqResource", ref expStatus.reqResource);
            node.TryGetValue("reqAmount", ref expStatus.reqAmount);
            node.TryGetValue("active", ref expStatus.active);
            node.TryGetValue("lastTimeUpdated", ref expStatus.lastTimeUpdated);

            // Restore from the saved values only: during OnLoad the vessel may not exist or be in place yet
            if (expStatus.active && instance != null)
            {
                if (experiments.ContainsKey(expStatus.expId))
                    instance.RestoreActiveExperiment(expStatus);
                else
                    Log.Warning("Saved experiment '" + expStatus.expId + "' is not defined (missing config?); it is ignored.");
            }
            return expStatus;
        }

        public void Save(ConfigNode node)
        {
            node.SetValue("expId", expId, true);
            node.SetValue("key", key, true);
            node.SetValue("bodyName", bodyName, true);
            node.SetValue("vesselSit", vesselSit.ToString(), true);
            node.SetValue("biome", biome, true);
            node.SetValue("processedResource", processedResource, true);
            node.SetValue("reqResource", reqResource, true);
            node.SetValue("reqAmount", reqAmount, true);
            node.SetValue("active", active, true);
            node.SetValue("lastTimeUpdated", lastTimeUpdated, true);
        }
    }


    /// <summary>
    /// The experiment that is running in a Skylab, with the body, situation and biome it was started in.
    /// Its Key identifies the matching ExpStatus.
    /// </summary>
    internal class ActiveExperiment
    {
        internal string activeExpid;
        internal string bodyName;
        internal ExperimentSituations expSit;
        internal string biomeSit;
        internal ActiveExperiment(string expId, string bodyName, ExperimentSituations sit, string biomeSit)
        {
            this.activeExpid = expId;
            this.bodyName = bodyName;
            this.expSit = sit;
            this.biomeSit = biomeSit;
        }

        // Share of the science value a transmission gives: the experiment's own, else the stock default
        internal static float XmitDataScalar(string expId)
        {
            return Addon.experiments.TryGetValue(expId, out Experiment e) && e.xmitDataScalar > 0 ? e.xmitDataScalar : 0.5f;
        }

        /// <summary>
        /// Identifies where an experiment runs: experiment, body, situation and (only when the
        /// experiment's biomeMask makes the biome relevant in this situation) biome.
        /// Returns null when the experiment cannot run in this situation at all.
        /// </summary>
        public string KeyUnpacked(string expid)
        {
            Addon.InitExperiments();
            if (!Addon.experiments.TryGetValue(expid, out Experiment e))
                return null;

            string expSit = "";
            if (e.situationMask > 0)
            {
                if ((e.situationMask & (uint)this.expSit) == 0)
                    return null;
                expSit = this.expSit.ToString();
            }

            string biome = IsBiomeRelevant(expid, this.expSit) ? biomeSit ?? "" : "";

            return expid + ":" + bodyName + ":" + expSit + ":" + biome;
        }

        internal static bool IsBiomeRelevant(string expid, ExperimentSituations sit)
        {
            return Addon.experiments.TryGetValue(expid, out Experiment e) && (e.biomeMask & (uint)sit) != 0;
        }
        public string Key
        {
            get
            {
                return KeyUnpacked(activeExpid);
            }
        }

    }

    /// <summary>
    /// Part module of the Skylab. Runs one experiment at a time: it uses a resource over time while
    /// the vessel stays in the same situation, and turns into science data when it is finalized.
    /// Also stores that data, like a science container.
    /// </summary>
    public class SkylabExperiment : PartModule, IScienceDataContainer
    {

        const string SCIENCE_DATA = "ScienceData";

        internal WindowSkylab windowSkylab = null;
        internal ActiveExperiment activeExperiment = null;
        private bool _cancellingWarp;
        // The "paused" message is shown once per pause, not every update
        private bool _pausedMsgShown;

        SkylabCore skylabcoreModule = null;

        #region Properties

        // Finished results, waiting to be transmitted, collected or kept
        private readonly List<ScienceData> _storedData = new List<ScienceData>();
        // Experiment progress, by ActiveExperiment.Key
        internal Dictionary<string, ExpStatus> expStatuses = new Dictionary<string, ExpStatus>();
        private ExperimentsResultDialog _expDialog;

        #endregion

        #region Event Handlers

        public new void Awake()
        {
            base.Awake();
            GameEvents.onGamePause.Add(OnPause);
            GameEvents.onGameUnpause.Add(OnUnpause);
            activeExperiment = null;
        }

        // Saves the results and the experiment progress in the part's module node
        public override void OnSave(ConfigNode node)
        {
            foreach (ScienceData data in _storedData)
            {
                data.Save(node.AddNode(SCIENCE_DATA));
            }
            foreach (var data in expStatuses.Values)
            {
                data.Save(node.AddNode(ExpStatus.EXPERIMENT_STATUS));
            }
        }

        // Restores what OnSave wrote (or what the background processing updated in the meantime)
        public override void OnLoad(ConfigNode node)
        {
            Log.Info("OnLoad");
            _storedData.Clear();
            expStatuses.Clear();

            if (node.HasNode(SCIENCE_DATA))
            {
                foreach (ConfigNode dataNode in node.GetNodes(SCIENCE_DATA))
                {
                    _storedData.Add(new ScienceData(dataNode));
                }
            }


            if (node.HasNode(ExpStatus.EXPERIMENT_STATUS))
            {
                foreach (ConfigNode dataNode in node.GetNodes(ExpStatus.EXPERIMENT_STATUS))
                {
                    var data = ExpStatus.Load(dataNode, this);
                    if (!string.IsNullOrEmpty(data.Key) && !expStatuses.ContainsKey(data.Key))
                        expStatuses.Add(data.Key, data);
                }
            }


            Log.Info("SkylabExperiments, found: " + experiments.Count);
        }

        public void Start()
        {
            if (HighLogic.LoadedSceneIsFlight)
            {
                Log.Info("SkylabExperiment.OnStart");
                skylabcoreModule = part.FindModuleImplementing<SkylabCore>();
                StartCoroutine("SlowUpdate");
                StartCoroutine(ExperimentUpdate());
            }
        }

        // One update loop per part for the whole flight scene; it only works while an experiment is active
        IEnumerator ExperimentUpdate()
        {
            while (true)
            {
                yield return new WaitForSecondsRealtime(1);
                if (activeExperiment != null)
                    Do_SlowUpdate();
            }
        }

        // Keeps the part menu (PAW) buttons up to date
        IEnumerator SlowUpdate()
        {
            while (true)
            {
                UpdateUI();
                yield return new WaitForSecondsRealtime(0.25f);
            }
        }

        public void OnDestroy()
        {
            Log.Info("SkylabExperiment.OnDestroy");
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
        }

        // Enough crew and scientist experience, and not on or near Kerbin (see SkylabCore)
        private bool LabReady()
        {
            return skylabcoreModule != null &&
                   part.protoModuleCrew.Count >= skylabcoreModule.minimumCrew &&
                   !Utils.CheckBoring(vessel) &&
                   skylabcoreModule.GetCrewScientistTotals() >= skylabcoreModule.minCrewScienceExp;
        }

        // Hide the result dialog while the game is paused
        private void OnPause()
        {
            if (_expDialog != null)
                _expDialog.gameObject.SetActive(false);
        }

        private void OnUnpause()
        {
            if (_expDialog != null)
                _expDialog.gameObject.SetActive(true);
        }

        #endregion

        #region KSP Events


        [KSPEvent(active = true, guiActive = true, guiName = "#autoLOC_LTech_Experiment_001")] // Open experiment GUI
        public void OpenGui()
        {
            ToggleGUI();
        }

        // Opens or closes this part's Skylab window and switches the PAW button text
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



        [KSPEvent(active = true, externalToEVAOnly = true, guiActive = false, guiActiveUnfocused = true, guiName = "#autoLOC_6004057", unfocusedRange = 2f)]
        // A kerbal on EVA takes all results into its own science container
        public void EvaCollect()
        {
            ModuleScienceContainer evaCont = FlightGlobals.ActiveVessel.FindPartModulesImplementing<ModuleScienceContainer>().FirstOrDefault();
            if (evaCont == null)
                return;

            // StoreData calls our DumpData for each result it takes; what it refuses (a repeat) stays here
            if (_storedData.Count > 0)
                evaCont.StoreData(new List<IScienceDataContainer> { this }, false);
        }

        [KSPEvent(active = true, guiActive = true, guiName = "#autoLOC_502204")]
        public void ReviewDataEvent()
        {
            ReviewData();
        }

        #endregion

        #region UnityStuff
        double lastUpdateTime = 0;

        /// <summary>
        /// Resource use for a time span, shared with the background processing in Addon.
        /// The KCT adjustment speeds up (or slows down) the use, capped at what is still needed.
        /// </summary>
        internal static double ResourceNeeded(Experiment experiment, double processedResource, double deltaTime)
        {
            double resourceRequest = deltaTime / Planetarium.fetch.fixedDeltaTime;
            double amount = experiment.resourceUsageRate * resourceRequest * KCT_Interface.ResearchTimeAdjustment();
            return Math.Max(0, Math.Min(amount, experiment.resourceAmtRequired - processedResource));
        }

        /// <summary>
        /// Advances the active experiment by the time since the last call: uses the resource,
        /// stores the progress, and stops time warp when it is done (if enabled).
        /// </summary>
        public void Do_SlowUpdate()
        {
            if (activeExperiment == null || vessel == null)
                return;

            double curTime = Planetarium.GetUniversalTime();
            double delta = curTime - lastUpdateTime;
            lastUpdateTime = curTime;

            string key = activeExperiment.Key;
            if (key == null || !expStatuses.TryGetValue(key, out ExpStatus status) || !experiments.TryGetValue(activeExperiment.activeExpid, out Experiment experiment))
            {
                Log.Error("Active experiment " + activeExperiment.activeExpid + " has no status (key: " + key + "); it is stopped.");
                activeExperiment = null;
                return;
            }

            // The experiment only progresses while the vessel stays in the situation (and biome, when relevant) it started in
            var curExp = new ActiveExperiment(activeExperiment.activeExpid, vessel.mainBody.bodyName, ScienceUtil.GetExperimentSituation(vessel), GetCurrentBiome());
            if (curExp.Key == key)
            {
                _pausedMsgShown = false;
                double amtNeeded = ResourceNeeded(experiment, status.processedResource, delta);
                if (amtNeeded > 0)
                    status.processedResource += part.RequestResource(experiment.neededResourceName, amtNeeded);

                if (status.processedResource >= experiment.resourceAmtRequired && ExitWarpWhenDone && TimeWarp.CurrentRateIndex > 0 && !_cancellingWarp)
                    StartCoroutine(CancelWarp());
            }
            else
            {
                if (!_pausedMsgShown)
                {
                    Log.Info("Situation changed");
                    Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Experiment_009"));
                    _pausedMsgShown = true;
                }
            }

            // Also while paused, so the background processing does not count the paused time later
            status.lastTimeUpdated = curTime;
        }

        // The toggle in the Skylab window wins; until it is opened, the game setting is used
        private static bool ExitWarpWhenDone
        {
            get { return WindowSkylab.exitWarpWhenDone ?? HighLogic.CurrentGame.Parameters.CustomParams<LTech_1>().exitWarpWhenDone; }
        }

        // Landed at a named place (launch pad, runway...) or the biome below the vessel
        private string GetCurrentBiome()
        {
            if (!string.IsNullOrEmpty(vessel.landedAt))
                return Vessel.GetLandedAtString(vessel.landedAt);
            return ScienceUtil.GetExperimentBiome(vessel.mainBody, vessel.latitude, vessel.longitude);
        }

        // Lowers time warp one step at a time, so the vessel is not damaged by a sudden drop
        IEnumerator CancelWarp()
        {
            _cancellingWarp = true;
            TimeWarp w = TimeWarp.fetch;
            TimeWarp.fetch.CancelAutoWarp();
            while (w.current_rate_index > 0)
            {
                Log.Info("Reducing Warp");
                TimeWarp.SetRate(w.current_rate_index - 1, true);
                yield return new WaitForSecondsRealtime(0.25f);
            }
            _cancellingWarp = false;
        }
        #endregion
        #region Science

        /// <summary>
        /// Starts experiment <paramref name="expId"/> (button in the Skylab window) after checking
        /// that the vessel's situation allows it and the resource is available.
        /// </summary>
        internal void DoScience(string expId)
        {
            string step = "Start";

            string reqResource = experiments[expId].neededResourceName;
            float reqAmount = 1;

            try
            {
                string msg = string.Empty;
                Part prt = part;
                Log.Info("DoScience, expId: " + expId);

                // Checks
                step = "Check Boring";
                if (Utils.CheckBoring(vessel, true))
                    return;

                // The window can still be open after the crew left; SkylabCore's status says what is missing
                step = "Check Crew";
                if (!LabReady())
                {
                    Utils.DisplayScreenMsg(skylabcoreModule != null ? skylabcoreModule.status : Localizer.Format("#autoLOC_LTech_Util_001"));
                    return;
                }

                step = "Check CanRun";
                if (!Utils.CanRunExperiment(vessel, expId, ref msg))
                {
                    Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Experiment_002", msg));
                    return;
                }


                step = "Check Resource";
                if (Utils.ResourceAvailable(prt, reqResource) < reqAmount)
                {
                    double current = Utils.ResourceAvailable(prt, reqResource);
                    double needed = reqAmount - current;

                    // Rounded up and with the resource's display name ("You need 1 more Clipboards!")
                    string resourceName = PartResourceLibrary.Instance.GetDefinition(reqResource)?.displayName ?? reqResource;
                    Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Experiment_004", Math.Ceiling(needed).ToString("0"), resourceName));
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

                    Log.Info("DoScience, expId: " + expId +
                        ", body: " + vessel.mainBody.bodyName +
                        ", ScienceUtil.GetExperimentSituation: " + ScienceUtil.GetExperimentSituation(vessel) +
                        ", biome: " + biome);

                    SetUpActiveExperiment(expId, biome, reqResource);
                }
                else
                {
                    Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_238424", labExp.experimentTitle));
                    Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Experiment_007", vesselSit.displayDescription()));
                }

                step = "End";
            }
            catch (Exception ex)
            {
                Log.Error($"SkylabExperiment.DoScience at step \"{step}\". Error: {ex}");
            }
        }


        /// <summary>Starts a new experiment in the vessel's current situation.</summary>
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

            ExpStatus es = new ExpStatus(expId, key, vessel.mainBody.bodyName, sit, biome, reqResource, experiments[expId].resourceAmtRequired);
            es.active = true;
            es.lastTimeUpdated = Planetarium.GetUniversalTime();
            expStatuses[key] = es;

            activeExperiment = newExperiment;
            lastUpdateTime = es.lastTimeUpdated;
        }

        /// <summary>Continues a saved experiment, using only the saved values (called from OnLoad).</summary>
        internal void RestoreActiveExperiment(ExpStatus status)
        {
            if (activeExperiment != null)
            {
                Log.Warning("More than one active experiment saved in this Skylab; only " + activeExperiment.activeExpid + " continues.");
                return;
            }

            activeExperiment = new ActiveExperiment(status.expId, status.bodyName, status.vesselSit, status.biome);

            // Older saves could store a key that no longer matches; the status is filed under the current key
            if (status.key != activeExperiment.Key && activeExperiment.Key != null)
                status.key = activeExperiment.Key;

            // Catch up from the last update (in flight or in the background); never from the future
            double now = Planetarium.GetUniversalTime();
            lastUpdateTime = status.lastTimeUpdated > 0 && status.lastTimeUpdated <= now ? status.lastTimeUpdated : now;
        }

        /// <summary>Stops the active experiment; the resources used so far are lost.</summary>
        internal void CancelExperiment()
        {
            if (activeExperiment == null)
                return;
            string key = activeExperiment.Key;
            if (key != null)
                expStatuses.Remove(key);
            activeExperiment = null;
        }

        /// <summary>
        /// Turns the completed experiment into science data for its subject (experiment, body,
        /// situation and, if relevant, biome), stores it and shows the result dialog.
        /// </summary>
        internal void FinalizeExperiment()
        {
            Log.Info("FinalizeExperiment");
            if (activeExperiment == null)
                return;

            ScienceExperiment labExp = ResearchAndDevelopment.GetExperiment(activeExperiment.activeExpid);
            if (labExp == null)
            {
                Log.Error("FinalizeExperiment: experiment " + activeExperiment.activeExpid + " is not defined.");
                return;
            }

            // The body the experiment ran at, not where the vessel is now (it can be finalized anywhere later)
            CelestialBody body = FlightGlobals.GetBodyByName(activeExperiment.bodyName) ?? vessel.mainBody;

            // Use the biome the experiment started in, and only when the experiment's biomeMask makes it relevant
            string biome = "";
            string displayBiome = "";
            if (ActiveExperiment.IsBiomeRelevant(activeExperiment.activeExpid, activeExperiment.expSit) && !string.IsNullOrEmpty(activeExperiment.biomeSit))
            {
                biome = activeExperiment.biomeSit;
                displayBiome = ScienceUtil.GetBiomedisplayName(body, biome);
            }

            ScienceSubject labSub = ResearchAndDevelopment.GetExperimentSubject(labExp, activeExperiment.expSit, body, biome, displayBiome);
            if (biome != "")
                labSub.title = ScienceUtil.GenerateScienceSubjectTitle(labExp, activeExperiment.expSit, body, biome, displayBiome);
            else
                labSub.title = ScienceUtil.GenerateScienceSubjectTitle(labExp, activeExperiment.expSit, body);

            labSub.scienceCap = labExp.scienceCap * labSub.subjectValue;

            // Data amount like a stock experiment: baseValue * dataScale (R&D turns it into science points)
            float sciencePoints = labExp.baseValue * labExp.dataScale;

            ScienceData labData = new ScienceData(sciencePoints, ActiveExperiment.XmitDataScalar(activeExperiment.activeExpid), 0, labSub.id, labSub.title, false, part.flightID);

            // The experiment is done: remove it before showing anything, so it cannot be finalized twice
            string key = activeExperiment.Key;
            if (key != null)
                expStatuses.Remove(key);
            activeExperiment = null;

            _storedData.Add(labData);

            Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_238419", part.partInfo.title, labData.dataAmount, labSub.title));
            ReviewDataItem(labData);
        }
        #endregion

        #region Result Dialog

        // The stock experiment result dialog, with discard/keep/transmit/lab buttons wired to the handlers below
        private void ShowResultDialog(ScienceData data)
        {
            Log.Info("ShowResultDialog");
            ScienceLabSearch labSearch = new ScienceLabSearch(vessel, data);

            _expDialog = ExperimentsResultDialog.DisplayResult(new ExperimentResultDialogPage(
                part,
                data,
                data.baseTransmitValue,
                data.transmitBonus,
                false,
                string.Empty,
                false,
                labSearch,
                OnDiscardData,
                OnKeepData,
                OnTransmitData,
                OnSendToLab));
        }

        public void ReviewData()
        {
            if (_storedData.Count == 0)
                return;
            Log.Info("ReviewData");
            foreach (ScienceData data in _storedData)
                ReviewDataItem(data);
        }

        public void ReviewDataItem(ScienceData data)
        {
            Log.Info("ReviewDataItem");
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

        // Sends the data with the vessel's best antenna; without one, explains why (CommNet or not)
        private void OnTransmitData(ScienceData data)
        {
            _expDialog = null;
            IScienceDataTransmitter transmitter = ScienceUtil.GetBestTransmitter(vessel);

            if (transmitter != null)
            {
                transmitter.TransmitData(new List<ScienceData> { data });
                DumpData(data);
            }
            else if (CommNet.CommNetScenario.CommNetEnabled)
            {
                Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_237738"));
            }
            else
            {
                Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_237740"));
            }

        }

        // Hands the data to a Mobile Processing Lab on the vessel, if there is one that accepts it
        private void OnSendToLab(ScienceData data)
        {
            _expDialog = null;
            ScienceLabSearch labSearch = new ScienceLabSearch(vessel, data);

            if (labSearch.NextLabForDataFound)
            {
                StartCoroutine(labSearch.NextLabForData.ProcessData(data));
                DumpData(data);
            }
            else
            {
                labSearch.PostErrorToScreen();
            }
        }

        #endregion

        #region IScienceDataContainer

        // Lets stock code (EVA collect, transmit, labs) see and take the stored results

        public ScienceData[] GetData()
        {
            return _storedData.ToArray();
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
        }

        #endregion
    }
}
