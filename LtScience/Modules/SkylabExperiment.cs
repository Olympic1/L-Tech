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
    // science is done at the resourceUsageRate per (???minute/hour/day????)
    // When the usedResource >= reqAmount,the experiment is complete

    // speed & efficiency of use based on kerbal's time in space
    // Need to come up with decent formula
    //static double NthRoot(double A, int N)
    //{
    //    return Math.Pow(A, 1.0 / N);
    //}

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
#if false
            Log.Info("Experiment.Load, id: " + experiment.name +
                ", label: " + experiment.label +
                ", tooltip: " + experiment.tooltip +
                ", neededResourceName: " + experiment.neededResourceName +
                ", resourceAmtRequired: " + experiment.resourceAmtRequired +
                ", resourceUsageRate: " + resourceUsageRate);
#endif
            return experiment;
        }
    }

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
        public static ExpStatus Load(ConfigNode node, SkylabExperiment instance = null)
        {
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
            if (expStatus.active && instance != null)
            {
                if (experiments.ContainsKey(expStatus.expId))
                    instance.RestoreActiveExperiment(expStatus);
                else
                    Log.Warning("Saved experiment '" + expStatus.expId + "' is not defined (missing config?); it is ignored.");
            }
#if false
            Log.Info("ExpStatus.Load, expId: " + expStatus.expId + ", key: " + expStatus.key + ", bodyName: " + expStatus.bodyName +
                ", vesselSit: " + expStatus.vesselSit + ", biome: " + expStatus.biome + ", processedResource: " + expStatus.processedResource +
                ", reqAmount: " + expStatus.reqAmount + ", active: " + expStatus.active);
#endif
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


    internal class ActiveExperiment
    {
        internal string activeExpid;
        internal string bodyName;
        internal ExperimentSituations expSit;
        internal string biomeSit;
        internal bool completed;
        internal ActiveExperiment(string expId, string bodyName, ExperimentSituations sit, string biomeSit)
        {
            this.activeExpid = expId;
            this.bodyName = bodyName;
            this.expSit = sit;
            this.biomeSit = biomeSit;
            completed = false;
        }

        // Share of the science value a transmission gives: the experiment's own, else the stock default.
        // (A ModuleScienceExperiment made with new only to hold this is not a valid part module.)
        internal static float XmitDataScalar(string expId)
        {
            return Addon.experiments.ContainsKey(expId) && Addon.experiments[expId].xmitDataScalar > 0 ? Addon.experiments[expId].xmitDataScalar : 0.5f;
        }

        public string KeyUnpacked(string expid)
        {
            string expSit = this.expSit.ToString();
            string biomeSit = this.biomeSit;

            uint e_sit = Addon.experiments[expid].situationMask;
            uint e_biome = Addon.experiments[expid].biomeMask;


            if (e_sit > 0)
            {
                if ((e_sit & (uint)this.expSit) == 0)
                {
                    return null;
                }
            }
            else
                expSit = "";

            // The biome only counts in the situations of the biomeMask; elsewhere the experiment runs without it
            if ((e_biome & (uint)this.expSit) == 0 || biomeSit == null)
                biomeSit = "";


            return expid + ":" + bodyName + ":" + expSit.ToString() + ":" + biomeSit;

        }
        public string Key
        {
            get
            {
                return KeyUnpacked(activeExpid);
            }
        }

#if false
            public static bool operator ==(ActiveExperiment lhs, ActiveExperiment rhs)
            {
                if ((object)lhs == null || (object)rhs == null)
                    return false;
                return (lhs.activeExpid == rhs.activeExpid &&
                    lhs.bodyName == rhs.bodyName &&
                    lhs.expSit == rhs.expSit &&
                    lhs.biomeSit == rhs.biomeSit);
            }
            public static bool operator !=(ActiveExperiment lhs, ActiveExperiment rhs)
            {
                if ((object)lhs == null || (object)rhs == null)
                    return true;
                return (lhs.activeExpid != rhs.activeExpid ||
                    lhs.bodyName != rhs.bodyName ||
                    lhs.expSit != rhs.expSit ||
                    lhs.biomeSit != rhs.biomeSit);
            }
#endif
    }

    public class SkylabExperiment : PartModule, IScienceDataContainer
    {

        internal class Body
        {
            internal CelestialBody _celestialBody;
            public Body(CelestialBody Body)
            {
                _celestialBody = Body;
            }
        }

        internal Dictionary<CelestialBody, Body> _bodyList = new Dictionary<CelestialBody, Body>();



        const string SCIENCE_DATA = "ScienceData";
        const string EXPERIMENT = "EXPERIMENT";

        internal WindowSkylab windowSkylab = null;
        internal ActiveExperiment activeExperiment = null;
        internal bool experimentStarted = false;

        SkylabCore skylabcoreModule = null;

        #region Properties

        [KSPField]
        public float labBoostScalar = 1f;

        private readonly List<ScienceData> _storedData = new List<ScienceData>();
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

                // An experiment restored from the save continues here; in OnLoad the part could not run it yet
                if (activeExperiment != null && updateRoutine == null)
                    updateRoutine = StartCoroutine(FixedUpdate2());
            }
        }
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
            StopCoroutine("SlowUpdate");
            GameEvents.onGamePause.Remove(OnPause);
            GameEvents.onGameUnpause.Remove(OnUnpause);
        }

        private void UpdateUI()
        {
            //Events["OpenGui"].active = true;
            Events["EvaCollect"].active = _storedData.Count > 0;
            Events["EvaCollect"].active = _storedData.Count > 0;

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
        public void EvaCollect()
        {
            ModuleScienceContainer evaCont = FlightGlobals.ActiveVessel.FindPartModulesImplementing<ModuleScienceContainer>().FirstOrDefault();
            if (evaCont == null)
                return;

            // StoreData calls our DumpData for each result it takes; what it refuses (a repeat) stays here.
            // Dumping them again here changed the list while it was being looped over.
            if (_storedData.Count > 0)
                evaCont.StoreData(new List<IScienceDataContainer> { this }, false);
        }

        [KSPEvent(active = true, guiActive = true, guiName = "#autoLOC_502204")]
        public void ReviewDataEvent()
        {
            ReviewData();
            //UpdateUI();
        }

        #endregion
        internal static int GetResourceID(string resourceName)
        {
            PartResourceDefinition resource = PartResourceLibrary.Instance.GetDefinition(resourceName);
            return resource.id;
        }

        #region UnityStuff
        Double lastUpdateTime = 0;
        // The running update loop; only one per Skylab, or a restarted experiment would run twice as fast
        Coroutine updateRoutine = null;
        IEnumerator FixedUpdate2()
        {
            while (activeExperiment != null)
            {
                yield return new WaitForSecondsRealtime(1);
                Do_SlowUpdate();
            }
        }
        public void Do_SlowUpdate()
        {
            if (activeExperiment != null)
            {
                double curTime = Planetarium.GetUniversalTime();
                double delta = curTime - lastUpdateTime;

                // Tasks
                // 1. Make sure experiment situation hasn't changed, if it has, then return
                // 2. calcualte resource usage
                // 3. Check to see if exeriment is completed, if so, set a flag

                string biome, displayBiome;
                if (vessel.landedAt != string.Empty)
                {
                    biome = Vessel.GetLandedAtString(vessel.landedAt);
                    displayBiome = Localizer.Format(vessel.displaylandedAt);
                }
                else
                {
                    biome = ScienceUtil.GetExperimentBiome(vessel.mainBody, vessel.latitude, vessel.longitude);
                    displayBiome = ScienceUtil.GetBiomedisplayName(vessel.mainBody, biome);
                }

                var curExp = new ActiveExperiment(activeExperiment.activeExpid, vessel.mainBody.bodyName, ScienceUtil.GetExperimentSituation(vessel), biome);

                if (curExp.Key != null && curExp.Key == activeExperiment.Key && expStatuses.ContainsKey(activeExperiment.Key))
                {
                    double resourceRequest = delta / Planetarium.fetch.fixedDeltaTime;

                    double amtNeeded = Math.Min(
                        experiments[activeExperiment.activeExpid].resourceUsageRate * resourceRequest,
                         experiments[activeExperiment.activeExpid].resourceAmtRequired - expStatuses[activeExperiment.Key].processedResource);
                    amtNeeded = amtNeeded * KCT_Interface.ResearchTimeAdjustment();

                    //Log.Info("SkylabExperiment, amtNeeded: " + amtNeeded.ToString("F3") + ",  activeExperiment.Key: " + activeExperiment.Key +
                    //    ", processedResource: " + expStatuses[activeExperiment.Key].processedResource +
                    //    ", resourceAmtRequired: " + Addon.experiments[activeExperiment.activeExpid].resourceAmtRequired);

                    double resource = part.RequestResource(experiments[activeExperiment.activeExpid].neededResourceName, amtNeeded);
                    expStatuses[activeExperiment.Key].processedResource += resource;

                    int resourceID = GetResourceID(expStatuses[activeExperiment.Key].reqResource);
                    //                    part.GetConnectedResourceTotals(resourceID, out double amount, out double maxAmount);

                    expStatuses[activeExperiment.Key].lastTimeUpdated = Planetarium.GetUniversalTime();
                    _pausedMsgShown = false;

                    if (ExitWarpWhenDone)
                    {
                        var percent = 0.001 + expStatuses[activeExperiment.Key].processedResource / Addon.experiments[activeExperiment.activeExpid].resourceAmtRequired * 100;
                        if (percent >= 100f)
                        {
                            // One at a time: this runs every second, while slowing down takes a few
                            if (TimeWarp.CurrentRateIndex > 0 && !_cancellingWarp)
                            {
                                StartCoroutine(CancelWarp());
                                //TimeWarp.fetch.CancelAutoWarp();
                                //TimeWarp.SetRate(0, true);
                            }
                        }
                    }
                    // var experiment = experiments[activeExperiment.activeExpid];
                }
                else
                {
                    // Once per pause, not every second
                    if (!_pausedMsgShown)
                    {
                        Log.Info("Situation changed");
                        Utils.DisplayScreenMsg("Vessel Situation Changed, Experiment Paused");
                        _pausedMsgShown = true;
                    }

                    // The paused time must not be counted later (the background processing starts from lastTimeUpdated)
                    if (activeExperiment.Key != null && expStatuses.ContainsKey(activeExperiment.Key))
                        expStatuses[activeExperiment.Key].lastTimeUpdated = curTime;
                } // need to decide what to do if something changed
                lastUpdateTime = curTime;

            }
            else
                if (experimentStarted)
                    Log.Info("FixedUpdate, activeExperiment is null");

        }

        // The toggle in the Skylab window wins; until it is opened, the game setting is used
        private static bool ExitWarpWhenDone
        {
            get { return WindowSkylab.exitWarpWhenDone ?? HighLogic.CurrentGame.Parameters.CustomParams<LTech_1>().exitWarpWhenDone; }
        }

        bool _cancellingWarp = false;
        bool _pausedMsgShown = false;

        IEnumerator CancelWarp()
        {
            _cancellingWarp = true;
            TimeWarp w = TimeWarp.fetch;
            TimeWarp.fetch.CancelAutoWarp();
            while (w.current_rate_index > 0)
            {
                Log.Info("Reducing Warp");
                //Make sure we cancel autowarp if its engaged
                TimeWarp.SetRate(w.current_rate_index - 1, true);
                yield return new WaitForSecondsRealtime(0.25f);
            }
            _cancellingWarp = false;
            yield return null;
        }
        #endregion
        #region Science

        internal void DoScience(string expId)
        {
            string step = "Start";

            string reqResource = experiments[expId].neededResourceName;
            float reqAmount = 1;

            try
            {
                string msg = string.Empty;
                // The resource is taken by this Skylab part, so check what it can reach
                Part prt = part;
                Log.Info("DoScience, expId: " + expId + ", xmitDataScalar: " + ActiveExperiment.XmitDataScalar(expId));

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

#if false
                step = "Check Insight";
                if (Utils.ResourceAvailable(prt, "Insight") < reqInsight)
                {
                    double current = Utils.ResourceAvailable(prt, "Insight");
                    double needed = reqInsight - current;

                    Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Experiment_003", (int)needed));
                    return;
                }
#endif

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
                    string biome, displayBiome;
                    if (vessel.landedAt != string.Empty)
                    {
                        biome = Vessel.GetLandedAtString(vessel.landedAt);
                        displayBiome = Localizer.Format(vessel.displaylandedAt);
                    }
                    else
                    {
                        biome = ScienceUtil.GetExperimentBiome(vessel.mainBody, vessel.latitude, vessel.longitude);
                        displayBiome = ScienceUtil.GetBiomedisplayName(vessel.mainBody, biome);
                    }

                    Log.Info("DoScience, expId: " + expId +
                        "body: " + vessel.mainBody.bodyName +
                        ", ScienceUtil.GetExperimentSituation: " + ScienceUtil.GetExperimentSituation(vessel) +
                        ", biome: " + biome);

                    SetUpActiveExperiment(expId, biome, reqResource);
#if false
                    activeExperiment = new ActiveExperiment(expId, vessel.mainBody.bodyName, ScienceUtil.GetExperimentSituation(vessel), biome, exp);

                    // need to add to 
                    //                   internal ExperimentSituations vesselSit;
                    //                    internal string biome;
                    ExpStatus es = new ExpStatus(expId, activeExperiment.Key, vessel.mainBody.bodyName, ScienceUtil.GetExperimentSituation(vessel), biome,
                        reqResource, experiments[expId].resourceAmtRequired);
                    es.active = true;
                    expStatuses.Add(es.Key, es);
                    experimentStarted = true;
                    StartCoroutine(FixedUpdate2());
#endif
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
                Log.Error($"SkylabExperiment.DoScience at step \"{step}\";. Error: {ex}");
            }
        }


        internal void SetUpActiveExperiment(string expId, string biome, string reqResource, double processedResource = 0)
        {

            activeExperiment = new ActiveExperiment(expId, vessel.mainBody.bodyName, ScienceUtil.GetExperimentSituation(vessel), biome);

            ExpStatus es = new ExpStatus(expId, activeExperiment.Key, vessel.mainBody.bodyName, ScienceUtil.GetExperimentSituation(vessel), biome,
                reqResource, experiments[expId].resourceAmtRequired);
            es.processedResource = processedResource;
            es.active = true;
            expStatuses.Add(es.Key, es);
            experimentStarted = true;

            lastUpdateTime = Planetarium.GetUniversalTime();

            // An experiment cancelled and restarted within a second still has its old loop running
            if (updateRoutine != null)
                StopCoroutine(updateRoutine);
            updateRoutine = StartCoroutine(FixedUpdate2());

        }

        // Continues a saved experiment with the body, situation and biome it was started in.
        // Called from OnLoad, where the vessel may not exist or be in place yet, so nothing is read from it.
        internal void RestoreActiveExperiment(ExpStatus status)
        {
            if (activeExperiment != null)
            {
                Log.Warning("More than one active experiment saved in this Skylab; only " + activeExperiment.activeExpid + " continues.");
                return;
            }

            activeExperiment = new ActiveExperiment(status.expId, status.bodyName, status.vesselSit, status.biome);
            if (activeExperiment.Key == null)
            {
                Log.Warning("Saved experiment " + status.expId + " cannot run in situation " + status.vesselSit + "; it is ignored.");
                activeExperiment = null;
                return;
            }

            // Older saves could store a key that no longer matches; the status is filed under the current key
            status.key = activeExperiment.Key;
            experimentStarted = true;

            // Catch up from the last update (in flight or in the background); never from the future
            double now = Planetarium.GetUniversalTime();
            lastUpdateTime = status.lastTimeUpdated > 0 && status.lastTimeUpdated <= now ? status.lastTimeUpdated : now;
        }

        // Stops the active experiment; the resources used so far are lost
        internal void CancelExperiment()
        {
            if (activeExperiment == null)
                return;
            string key = activeExperiment.Key;
            if (key != null)
                expStatuses.Remove(key);
            activeExperiment = null;
        }

        internal void FinalizeExperiment()
        {
            Log.Info("FinalizeExperiment");
            if (activeExperiment == null)
                return;
            // The key of the status, before anything of the experiment changes
            string key = activeExperiment.Key;

            ScienceExperiment labExp = ResearchAndDevelopment.GetExperiment(activeExperiment.activeExpid);

            // The body the experiment ran at, not where the vessel is now (it can be finalized anywhere later)
            CelestialBody body = FlightGlobals.GetBodyByName(activeExperiment.bodyName) ?? vessel.mainBody;

            // Use the biome the experiment started in, and only when its biomeMask makes the biome count
            string displayBiome = "";
            if ((experiments[activeExperiment.activeExpid].biomeMask & (uint)activeExperiment.expSit) == 0)
                activeExperiment.biomeSit = "";
            if (activeExperiment.biomeSit != "")
                displayBiome = ScienceUtil.GetBiomedisplayName(body, activeExperiment.biomeSit);


#if DEBUG
            var step = "Get Subject";
#endif
            ScienceSubject labSub = ResearchAndDevelopment.GetExperimentSubject(labExp, activeExperiment.expSit, body, activeExperiment.biomeSit, displayBiome);
            //labSub.title = $"{labExp.experimentTitle}";
            if (activeExperiment.biomeSit != "")
                labSub.title = ScienceUtil.GenerateScienceSubjectTitle(labExp, activeExperiment.expSit, body, activeExperiment.biomeSit, displayBiome);
            else
                labSub.title = ScienceUtil.GenerateScienceSubjectTitle(labExp, activeExperiment.expSit, body);


            //labSub.subjectValue *= labBoostScalar;
            labSub.scienceCap = labExp.scienceCap * labSub.subjectValue;

#if DEBUG
            step = "Calculate Points";
#endif
            float sciencePoints = labExp.baseValue * labExp.dataScale;

            ScienceData labData = new ScienceData(sciencePoints, ActiveExperiment.XmitDataScalar(activeExperiment.activeExpid), 0, labSub.id, labSub.title, false, part.flightID);

            // The experiment is done: remove it before showing anything, so it cannot be finalized twice
            if (key != null)
                expStatuses.Remove(key);
            activeExperiment = null;

#if DEBUG
            step = "Add Experiment";
#endif
            _storedData.Add(labData);

#if DEBUG
            step = "Show Dialog";
#endif
            Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_238419", part.partInfo.title, labData.dataAmount, labSub.title));
            ReviewDataItem(labData);
        }
        #endregion

        #region Result Dialog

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

            ScienceSubject subjectByID = ResearchAndDevelopment.GetSubjectByID(data.subjectID);
            var refValue = ResearchAndDevelopment.GetReferenceDataValue(data.dataAmount, subjectByID) * HighLogic.CurrentGame.Parameters.Career.ScienceGainMultiplier;
            var scienceValue = ResearchAndDevelopment.GetScienceValue(data.dataAmount, data.scienceValueRatio, subjectByID, 1f) * HighLogic.CurrentGame.Parameters.Career.ScienceGainMultiplier;

            //Log.Info("ShowResultDialog, data: " + data.title + ", labValue: " + data.labValue + ", dataAmount: " + data.dataAmount + ", scienceValueRatio: " + data.scienceValueRatio  + " ,baseTransmitValue: " + data.baseTransmitValue + ", transmitBonus: " + data.transmitBonus + " ::: data.subjectID: " + data.subjectID + ", data.dataAmount: " + data.dataAmount + ", subjectByID: " + subjectByID.id + ", subjectByID.dataScale: " + subjectByID.dataScale + ", subjectByID.subjectValue: " + subjectByID.subjectValue + ", HighLogic.CurrentGame.Parameters.Career.ScienceGainMultiplier: " + HighLogic.CurrentGame.Parameters.Career.ScienceGainMultiplier +  ", refValue: " + refValue + ", scienceValue: " + scienceValue);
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
            //UpdateUI();
        }

        private void OnKeepData(ScienceData data)
        {
            _expDialog = null;
            //UpdateUI();
        }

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

            //UpdateUI();
        }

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
                //UpdateUI();
            }
        }

        #endregion

        #region IScienceDataContainer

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
            //UpdateUI();
        }

        public void DumpData(ScienceData data)
        {
            _storedData.Remove(data);
            //UpdateUI();
        }

        #endregion
    }
}
