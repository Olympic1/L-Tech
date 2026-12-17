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
using System.Collections.Generic;
using System.Linq;
using CommNet;
using KSP.Localization;
using LtScience.Utilities;

namespace LtScience.Modules;

/// <summary>
/// Radio antenna / receiver. Listening only works with the antenna extended, takes time (longer
/// for farther sources) and uses ElectricCharge while it runs. Results are stored in the part,
/// like a science container.
/// </summary>
public class RadioExperiment : PartModule, IScienceDataContainer
{
    private const string SCIENCE_DATA = "ScienceData";
    private const string SCAN = "RadioScan";
    private const string EC = "ElectricCharge";

    private readonly List<ScienceData> _storedData = [];
    private ModuleAnimateGeneric _antenna;
    private string _biome = string.Empty;
    private string _bodyName = string.Empty;
    private double _duration;
    private double _lastUT;
    private double _progress;

    private ScanKind _scan = ScanKind.None;
    private ExperimentSituations _situation;

    // Like a stock antenna transmitting: a button pressed while retracted extends the antenna, runs its action once
    // it is out, and retracts it again when listening ends (only when it was extended this way)
    private Action _pendingAction;
    private float _pendingSince;
    private bool _toggleRequested;
    private bool _autoDeployed;

    [KSPField(guiActive = true, guiName = "#autoLOC_LTech_Radio_Status")]
    public string status = string.Empty;

    /// <summary>
    /// What is being listened to; persisted, so a scan continues after a save or vessel switch
    /// </summary>
    private enum ScanKind
    {
        None,
        Local,
        Astronomy,
        Traffic
    }

    #region Config

    // Listening to the body the vessel is at
    [KSPField]
    public string experimentID = "radioWaves";

    // Radio astronomy: listening to a targeted planet or moon from afar (empty: not available)
    [KSPField]
    public string astronomyExperimentID = string.Empty;

    // Radio astronomy from the surface of a body with an atmosphere (by default only airless bodies)
    [KSPField]
    public bool astronomyFromAtmosphere = false;

    // Radio traffic: listening to other transmitters around the current body (empty: not available).
    // The data grows with the number heard, up to trafficCap.
    [KSPField]
    public string trafficExperimentID = string.Empty;

    [KSPField]
    public int trafficCap = 5;

    // Signal search: points to the nearest anomaly within signalRange metres, for signalSearchCost ElectricCharge
    [KSPField]
    public bool signalFinder = false;

    [KSPField]
    public double signalRange = 100000;

    [KSPField]
    public float signalSearchCost = 5f;

    // ElectricCharge per second while listening
    [KSPField]
    public float ecPerSecond = 1f;

    // A Kerbal on EVA next to the part can start listening to the body the vessel is at (radio waves only)
    [KSPField]
    public bool evaStart = false;

    // Listening time: durationFactor * sqrt(distance in km), between minDuration and maxDuration seconds.
    // The square root keeps far sources slower than near ones without making them take hours.
    [KSPField]
    public float durationFactor = 0.0457f;

    [KSPField]
    public float minDuration = 5f;

    [KSPField]
    public float maxDuration = 600f;

    // Share of the science value a transmission gives
    [KSPField]
    public float xmitDataScalar = 1f;

    #endregion

    #region Part module

    public override void OnStart(StartState state)
    {
        _antenna = part.FindModuleImplementing<ModuleAnimateGeneric>();

        // Time while the vessel was not loaded does not count: no power was used then
        _lastUT = Planetarium.GetUniversalTime();
        UpdateEvents();
    }

    public override void OnSave(ConfigNode node)
    {
        foreach (ScienceData data in _storedData)
            data.Save(node.AddNode(SCIENCE_DATA));

        if (_scan != ScanKind.None)
        {
            ConfigNode scan = node.AddNode(SCAN);
            scan.AddValue("kind", _scan.ToString());
            scan.AddValue("progress", _progress);
            scan.AddValue("duration", _duration);
            scan.AddValue("body", _bodyName);
            scan.AddValue("situation", _situation.ToString());
            scan.AddValue("biome", _biome);
            scan.AddValue("autoDeployed", _autoDeployed);
        }
    }

    public override void OnLoad(ConfigNode node)
    {
        _storedData.Clear();

        foreach (ConfigNode dataNode in node.GetNodes(SCIENCE_DATA))
            _storedData.Add(new ScienceData(dataNode));

        _scan = ScanKind.None;
        ConfigNode scan = node.GetNode(SCAN);

        if (scan != null)
        {
            scan.TryGetEnum("kind", ref _scan, ScanKind.None);
            scan.TryGetValue("progress", ref _progress);
            scan.TryGetValue("duration", ref _duration);
            scan.TryGetValue("body", ref _bodyName);
            scan.TryGetEnum("situation", ref _situation, ExperimentSituations.InSpaceHigh);
            scan.TryGetValue("biome", ref _biome);
            scan.TryGetValue("autoDeployed", ref _autoDeployed);
        }
    }

    /// <summary>
    /// Like a stock experiment: each experiment's name in blue with what it does, then how the antenna works
    /// </summary>
    public override string GetInfo()
    {
        string info = Experiment("#autoLOC_LTech_Radio_Experiment", Localizer.Format("#autoLOC_LTech_Radio_InfoWaves"));

        if (!string.IsNullOrEmpty(astronomyExperimentID))
            info += Experiment("#autoLOC_LTech_Radio_Astronomy", Localizer.Format("#autoLOC_LTech_Radio_InfoAstronomy"));

        if (!string.IsNullOrEmpty(trafficExperimentID))
            info += Experiment("#autoLOC_LTech_Radio_Traffic", Localizer.Format("#autoLOC_LTech_Radio_InfoTraffic"));

        if (signalFinder)
            info += Experiment("#autoLOC_LTech_Radio_Signal", Localizer.Format("#autoLOC_LTech_Radio_InfoSignal", (signalRange / 1000).ToString("0")));

        return info + "\n" + Localizer.Format("#autoLOC_LTech_Radio_Info", ecPerSecond.ToString("0.##"));
    }

    private static string Experiment(string name, string text)
    {
        return $"<color={XKCDColors.HexFormat.Cyan}>{Localizer.Format(name)}</color>\n{text}\n";
    }

    /// <summary>
    /// Part menu: only the actions that make sense right now
    /// </summary>
    private void UpdateEvents()
    {
        bool idle = _scan == ScanKind.None && _pendingAction == null;
        Events["ScanRadioWavesEvent"].guiActive = idle;
        Events["ScanRadioWavesExternalEvent"].active = idle && evaStart;
        Events["RadioAstronomyEvent"].guiActive = idle && !string.IsNullOrEmpty(astronomyExperimentID);

        // The button names the target, so it is clear that one has to be set first
        if (Events["RadioAstronomyEvent"].guiActive)
        {
            CelestialBody target = TargetBody();
            string name = target == null ? Localizer.Format("#autoLOC_LTech_Radio_AstronomyNoTarget") : Localizer.Format("#autoLOC_LTech_Radio_AstronomyTarget", target.displayName);

            if (Events["RadioAstronomyEvent"].guiName != name)
                Events["RadioAstronomyEvent"].guiName = name;
        }
        Events["SearchSignalsEvent"].guiActive = signalFinder;
        // Radio traffic listens to the CommNet network: hidden when CommNet is off in the difficulty settings
        Events["RadioTrafficEvent"].guiActive = idle && !string.IsNullOrEmpty(trafficExperimentID) && CommNetScenario.CommNetEnabled;
        Events["StopListeningEvent"].guiActive = !idle;
        Events["ReviewDataEvent"].active = _storedData.Count > 0;
        Events["EvaCollect"].active = _storedData.Count > 0;
    }

    public void Update()
    {
        if (!HighLogic.LoadedSceneIsFlight)
            return;

        ProcessPending();
        UpdateEvents();

        // Our own antenna status; the animation module's "Status: Locked" is hidden in the part cfg (showStatus = false)
        if (_scan != ScanKind.None)
            status = Localizer.Format("#autoLOC_LTech_Radio_Listening", (_duration > 0 ? 100 * _progress / _duration : 100).ToString("0"));
        else if (_pendingAction != null)
            status = Localizer.Format("#autoLOC_LTech_Radio_Extending");
        else if (_antenna != null && _antenna.IsMoving())
            status = Localizer.Format("#autoLOC_LTech_Radio_Moving");
        else
            status = Localizer.Format(IsDeployed() ? "#autoLOC_LTech_Radio_Ready" : "#autoLOC_LTech_Radio_Retracted");
    }

    /// <summary>
    /// Runs <paramref name="action"/> now if the antenna is out, else extends it first (see ProcessPending)
    /// </summary>
    /// <param name="action"></param>
    private void WithAntenna(Action action)
    {
        if (_scan != ScanKind.None)
        {
            Message(Localizer.Format("#autoLOC_LTech_Radio_Busy"));
            return;
        }

        if (IsDeployed())
        {
            action();
            return;
        }

        if (_pendingAction != null)
            return;

        _pendingAction = action;
        _toggleRequested = false;
        _pendingSince = UnityEngine.Time.realtimeSinceStartup;
    }

    /// <summary>
    /// Extends the antenna for a waiting action and runs it once the antenna is out. Gives up (with a message) when the antenna
    /// does not move, for example when it is shielded. Without a scan afterwards (a signal search, or a check that failed) it retracts again at once.
    /// </summary>
    private void ProcessPending()
    {
        if (_pendingAction == null)
            return;

        if (IsDeployed())
        {
            Log.Debug("Radio " + part.partInfo.title + ": antenna extended, running the waiting action");
            Action action = _pendingAction;
            _pendingAction = null;
            action();

            if (_scan == ScanKind.None)
                RetractIfAutoDeployed();

            return;
        }

        // Still moving (also when it was retracting): wait for it to stop
        if (_antenna.IsMoving())
            return;

        if (!_toggleRequested)
        {
            Log.Debug("Radio " + part.partInfo.title + ": extending the antenna for a scan");
            _antenna.Toggle();
            _toggleRequested = true;
            _autoDeployed = true;
            _pendingSince = UnityEngine.Time.realtimeSinceStartup;
            return;
        }

        if (UnityEngine.Time.realtimeSinceStartup - _pendingSince > 2f)
        {
            _pendingAction = null;
            _autoDeployed = false;
            Message(Localizer.Format("#autoLOC_LTech_Radio_NotDeployed"));
        }
    }

    /// <summary>
    /// Retracts the antenna when a scan button extended it
    /// </summary>
    private void RetractIfAutoDeployed()
    {
        if (_autoDeployed && _antenna != null && IsDeployed())
        {
            Log.Debug("Radio " + part.partInfo.title + ": retracting the antenna it extended itself");
            _antenna.Toggle();
        }

        _autoDeployed = false;
    }

    /// <summary>
    /// Advances the scan by the game time since the last update, using power for it
    /// </summary>
    public void FixedUpdate()
    {
        if (!HighLogic.LoadedSceneIsFlight || vessel == null)
            return;

        double now = Planetarium.GetUniversalTime();
        double dt = now - _lastUT;
        _lastUT = now;

        if (_scan == ScanKind.None || dt <= 0)
            return;

        if (!IsDeployed())
        {
            StopScan(Localizer.Format("#autoLOC_LTech_Radio_StopRetracted"));
            return;
        }

        string reason = ScanStillValid();

        if (reason != null)
        {
            StopScan(reason);
            return;
        }

        double needed = ecPerSecond * dt;

        if (needed > 0 && part.TakeResource(EC, needed) < needed * 0.99)
        {
            StopScan(Localizer.Format("#autoLOC_LTech_Radio_StopPower"));
            return;
        }

        _progress += dt;

        if (_progress >= _duration)
            CompleteScan();
    }

    #endregion

    #region Part menu and actions

    [KSPEvent(guiActive = true, guiName = "#autoLOC_LTech_Radio_Experiment")]
    public void ScanRadioWavesEvent()
    {
        WithAntenna(StartLocalScan);
    }

    /// <summary>
    /// The same button for a Kerbal on EVA next to the part; the scan runs on the part's own vessel, with its power
    /// </summary>
    [KSPEvent(active = false, externalToEVAOnly = true, guiActive = false, guiActiveUnfocused = true, unfocusedRange = 2f, guiName = "#autoLOC_LTech_Radio_Experiment")]
    public void ScanRadioWavesExternalEvent()
    {
        WithAntenna(StartLocalScan);
    }

    [KSPAction("#autoLOC_LTech_Radio_Experiment")]
    public void ScanRadioWavesAction(KSPActionParam param)
    {
        WithAntenna(StartLocalScan);
    }

    [KSPEvent(guiActive = false, guiName = "#autoLOC_LTech_Radio_Astronomy")]
    public void RadioAstronomyEvent()
    {
        TryAstronomy();
    }

    [KSPAction("#autoLOC_LTech_Radio_Astronomy")]
    public void RadioAstronomyAction(KSPActionParam param)
    {
        if (!string.IsNullOrEmpty(astronomyExperimentID))
            TryAstronomy();
    }

    [KSPEvent(guiActive = false, guiName = "#autoLOC_LTech_Radio_Traffic")]
    public void RadioTrafficEvent()
    {
        WithAntenna(StartTraffic);
    }

    [KSPAction("#autoLOC_LTech_Radio_Traffic")]
    public void RadioTrafficAction(KSPActionParam param)
    {
        if (!string.IsNullOrEmpty(trafficExperimentID) && CommNetScenario.CommNetEnabled)
            WithAntenna(StartTraffic);
    }

    [KSPEvent(guiActive = false, guiName = "#autoLOC_LTech_Radio_Signal")]
    public void SearchSignalsEvent()
    {
        WithAntenna(SearchSignals);
    }

    [KSPAction("#autoLOC_LTech_Radio_Signal")]
    public void SearchSignalsAction(KSPActionParam param)
    {
        if (signalFinder)
            WithAntenna(SearchSignals);
    }

    [KSPEvent(guiActive = false, guiName = "#autoLOC_LTech_Radio_Stop")]
    public void StopListeningEvent()
    {
        StopScan(Localizer.Format("#autoLOC_LTech_Radio_StopManual"));
    }

    [KSPEvent(active = true, guiActive = true, guiName = "#autoLOC_502204")]
    public void ReviewDataEvent()
    {
        ReviewData();
    }

    /// <summary>
    /// A Kerbal on EVA takes all results into its own science container
    /// </summary>
    [KSPEvent(active = true, externalToEVAOnly = true, guiActive = false, guiActiveUnfocused = true, guiName = "#autoLOC_6004057", unfocusedRange = 2f)]
    public void EvaCollect()
    {
        ModuleScienceContainer evaCont = FlightGlobals.ActiveVessel.FindPartModulesImplementing<ModuleScienceContainer>().FirstOrDefault();

        // StoreData calls our DumpData for each result it takes; what it refuses (a repeat) stays here
        if (evaCont != null && _storedData.Count > 0)
            evaCont.StoreData([this], false);
    }

    #endregion

    #region Listening

    /// <summary>
    /// A screen message that also goes to the log, so a refused or stopped scan can be traced
    /// </summary>
    /// <param name="text"></param>
    private static void Message(string text)
    {
        Utils.DisplayScreenMsg(text);
        Log.Debug("Radio: " + text);
    }

    /// <summary>
    /// Fully extended and not moving (parts without an animation are always ready)
    /// </summary>
    /// <returns></returns>
    private bool IsDeployed()
    {
        return _antenna == null || (_antenna.animTime >= 0.99f && !_antenna.IsMoving());
    }

    /// <summary>
    /// Longer for farther sources: durationFactor * sqrt(km), within the configured bounds
    /// </summary>
    /// <param name="distance"></param>
    /// <returns></returns>
    private double Duration(double distance)
    {
        double seconds = durationFactor * Math.Sqrt(Math.Max(0, distance) / 1000.0);
        seconds = Math.Min(maxDuration, Math.Max(minDuration, seconds));

        // Listening time setting (L-Tech tab, Radio column), after the part's bounds
        LTech_3 settings = LTech_3.Current;

        return settings != null ? seconds * settings.listeningTime / 100.0 : seconds;
    }

    /// <summary>
    /// Landed at a named place (launch pad, runway...) or the biome below the vessel
    /// </summary>
    /// <returns></returns>
    private string CurrentBiome()
    {
        if (!string.IsNullOrEmpty(vessel.landedAt))
            return Vessel.GetLandedAtString(vessel.landedAt);

        return ScienceUtil.GetExperimentBiome(vessel.mainBody, vessel.latitude, vessel.longitude);
    }

    /// <summary>
    /// The common checks before listening: idle, antenna out, some power
    /// </summary>
    /// <returns></returns>
    private bool CanStart()
    {
        if (_scan != ScanKind.None)
        {
            Message(Localizer.Format("#autoLOC_LTech_Radio_Busy"));
            return false;
        }

        if (!IsDeployed())
        {
            Message(Localizer.Format("#autoLOC_LTech_Radio_NotDeployed"));
            return false;
        }

        if (part.ResourceAvailable(EC) < ecPerSecond)
        {
            Message(Localizer.Format("#autoLOC_LTech_Radio_NoPower"));
            return false;
        }

        return true;
    }

    private void BeginScan(ScanKind kind, CelestialBody body, ExperimentSituations situation, string biome, double duration, string sourceName)
    {
        Log.Debug("Radio " + part.partInfo.title + ": " + kind + " scan of " + body.bodyName + ", " + situation + (string.IsNullOrEmpty(biome) ? "" : ", " + biome) + ", " + duration.ToString("0") + " s");
        _scan = kind;
        _bodyName = body.bodyName;
        _situation = situation;
        _biome = biome ?? string.Empty;
        _progress = 0;
        _duration = duration;
        _lastUT = Planetarium.GetUniversalTime();

        Message(Localizer.Format("#autoLOC_LTech_Radio_Started", sourceName, FormatDuration(duration), (ecPerSecond * duration).ToString("0")));
    }

    /// <summary>
    /// Radio waves of the body the vessel is at; the closer to the surface, the shorter
    /// </summary>
    private void StartLocalScan()
    {
        if (!CanStart())
            return;

        ScienceExperiment exp = ResearchAndDevelopment.GetExperiment(experimentID);

        if (exp == null)
        {
            Log.Error("RadioExperiment: experiment " + experimentID + " is not defined.");
            return;
        }

        ExperimentSituations situation = ScienceUtil.GetExperimentSituation(vessel);

        if (!exp.IsAvailableWhile(situation, vessel.mainBody))
        {
            Message(Localizer.Format("#autoLOC_LTech_Experiment_007", situation.displayDescription()));
            return;
        }

        string biome = exp.BiomeIsRelevantWhile(situation) ? CurrentBiome() : string.Empty;
        BeginScan(ScanKind.Local, vessel.mainBody, situation, biome, Duration(vessel.altitude), vessel.mainBody.displayName);
    }

    /// <summary>
    /// Null while the scan can go on, else the message saying why it stops
    /// </summary>
    /// <returns></returns>
    private string ScanStillValid()
    {
        switch (_scan)
        {
            case ScanKind.Traffic:
                return LeftScanPlace(false);

            case ScanKind.Local:
                return LeftScanPlace(!string.IsNullOrEmpty(_biome));

            case ScanKind.Astronomy:
                CelestialBody target = FlightGlobals.GetBodyByName(_bodyName);

                if (target == null)
                    return Localizer.Format("#autoLOC_LTech_Radio_StopSituation", "?");

                if (target == vessel.mainBody)
                    return Localizer.Format("#autoLOC_LTech_Radio_StopArrived", target.displayName);

                if (!AstronomySituationAllowed())
                    return Localizer.Format("#autoLOC_LTech_Radio_StopSituation", ScienceUtil.GetExperimentSituation(vessel).displayDescription());

                CelestialBody blocker = Blocker(target);
                return blocker == null ? null : Localizer.Format("#autoLOC_LTech_Radio_StopBlocked", target.displayName, blocker.displayName);

            default:
                return null;
        }
    }

    /// <summary>
    /// Null while the vessel is still where a local or traffic scan started, else the message saying what changed
    /// </summary>
    /// <param name="checkBiome"></param>
    /// <returns></returns>
    private string LeftScanPlace(bool checkBiome)
    {
        if (vessel.mainBody.bodyName != _bodyName)
            return Localizer.Format("#autoLOC_LTech_Radio_StopBody", FlightGlobals.GetBodyByName(_bodyName)?.displayName ?? _bodyName);

        ExperimentSituations situation = ScienceUtil.GetExperimentSituation(vessel);

        // In space low and high count as one: crossing that boundary does not stop the scan, which keeps the situation it started in
        if (situation != _situation && !(ActiveExperiment.IsSpace(situation) && ActiveExperiment.IsSpace(_situation) && AllowedWhile(situation)))
            return Localizer.Format("#autoLOC_LTech_Radio_StopSituation", situation.displayDescription());

        if (checkBiome && CurrentBiome() != _biome)
            return Localizer.Format("#autoLOC_LTech_Radio_StopBiome", ScienceUtil.GetBiomedisplayName(vessel.mainBody, _biome));

        return null;
    }

    /// <summary>
    /// Whether the experiment of the running scan may also run in <paramref name="situation"/>
    /// </summary>
    /// <param name="situation"></param>
    /// <returns></returns>
    private bool AllowedWhile(ExperimentSituations situation)
    {
        string id = _scan == ScanKind.Traffic ? trafficExperimentID : experimentID;
        ScienceExperiment exp = string.IsNullOrEmpty(id) ? null : ResearchAndDevelopment.GetExperiment(id);

        return exp != null && exp.IsAvailableWhile(situation, vessel.mainBody);
    }

    private void StopScan(string message)
    {
        _scan = ScanKind.None;
        _progress = 0;
        RetractIfAutoDeployed();

        if (message != null)
            Message(message);
    }

    private void CompleteScan()
    {
        ScanKind kind = _scan;
        _scan = ScanKind.None;
        _progress = 0;
        RetractIfAutoDeployed();

        CelestialBody body = FlightGlobals.GetBodyByName(_bodyName);

        if (body == null)
            return;

        switch (kind)
        {
            case ScanKind.Local:
                StoreResult(experimentID, body, _situation, _biome, 1f, null);
                break;

            case ScanKind.Traffic:
                int vessels = CountVessels(body);
                int stations = CountGroundStations(body);

                if (vessels + stations == 0)
                {
                    Message(Localizer.Format("#autoLOC_LTech_Radio_OwnEcho", body.displayName));
                    break;
                }

                Log.Debug("Radio traffic around " + body.bodyName + ": " + vessels + " other vessel(s), " + stations + " ground station(s)");
                Message(Localizer.Format("#autoLOC_LTech_Radio_Voices", vessels, stations, body.displayName));

                // All ground stations together count as one voice, so the home world is not always at the cap
                int voices = vessels + (stations > 0 ? 1 : 0);
                StoreResult(trafficExperimentID, body, _situation, string.Empty, Math.Min(voices, Math.Max(1, trafficCap)) / (float)Math.Max(1, trafficCap), null);
                break;

            case ScanKind.Astronomy:
                // "Radio Astronomy of Jool" rather than the stock "... from space high over Jool"
                StoreResult(astronomyExperimentID, body, ExperimentSituations.InSpaceHigh, string.Empty, 1f, "#autoLOC_LTech_Radio_SubjectOf");
                break;
        }
    }

    #region Radio astronomy

    /// <summary>
    /// The planet or moon this vessel has targeted, if any
    /// </summary>
    /// <returns></returns>
    private CelestialBody TargetBody()
    {
        // In the editor the part has no vessel yet
        if (vessel == null || FlightGlobals.fetch == null)
            return null;

        ITargetable target = vessel.isActiveVessel ? FlightGlobals.fetch.VesselTarget : vessel.targetObject;
        return target as CelestialBody;
    }

    /// <summary>
    /// In space, or landed on a body without atmosphere (unless the part allows atmospheres)
    /// </summary>
    /// <returns></returns>
    private bool AstronomySituationAllowed()
    {
        return ScienceUtil.GetExperimentSituation(vessel) switch
        {
            ExperimentSituations.InSpaceLow or ExperimentSituations.InSpaceHigh => true,
            ExperimentSituations.SrfLanded => !vessel.mainBody.atmosphere || astronomyFromAtmosphere,
            _ => false
        };
    }

    /// <summary>
    /// The body between the antenna and <paramref name="target"/>, or null when the view is clear.
    /// </summary>
    /// <param name="target"></param>
    private CelestialBody Blocker(CelestialBody target)
    {
        Vector3d from = vessel.GetWorldPos3D();
        Vector3d to = target.position;

        foreach (CelestialBody body in FlightGlobals.Bodies)
        {
            if (body == target)
                continue;

            // Landed below the datum (a crater) the body's own radius would always block: use the antenna's height then
            double radius = body.Radius;

            if (body == vessel.mainBody)
                radius = Math.Min(radius, (from - body.position).magnitude);

            if (SegmentHitsSphere(from, to, body.position, radius * 0.999))
                return body;
        }

        return null;
    }

    private static bool SegmentHitsSphere(Vector3d from, Vector3d to, Vector3d center, double radius)
    {
        Vector3d d = to - from;
        double t = Math.Max(0, Math.Min(1, Vector3d.Dot(center - from, d) / Vector3d.Dot(d, d)));

        return (from + d * t - center).magnitude < radius;
    }

    /// <summary>
    /// Null when radio astronomy can listen to the target now, else the message saying why not. Checked before the antenna extends, so it does not move for nothing.
    /// </summary>
    /// <returns></returns>
    private string AstronomyRefusal()
    {
        CelestialBody target = TargetBody();

        if (target == null)
            return Localizer.Format("#autoLOC_LTech_Radio_NoTarget");

        if (target == vessel.mainBody)
            return Localizer.Format("#autoLOC_LTech_Radio_TargetIsHere", target.displayName);

        if (!AstronomySituationAllowed())
            return Localizer.Format(astronomyFromAtmosphere ? "#autoLOC_LTech_Radio_AstronomyWhere2" : "#autoLOC_LTech_Radio_AstronomyWhere");

        CelestialBody blocker = Blocker(target);

        return blocker == null ? null : Localizer.Format("#autoLOC_LTech_Radio_Blocked", target.displayName, blocker.displayName);
    }

    /// <summary>
    /// Extends the antenna for radio astronomy, unless the target cannot be heard anyway
    /// </summary>
    private void TryAstronomy()
    {
        string refusal = _scan == ScanKind.None ? AstronomyRefusal() : null;

        if (refusal != null)
            Message(refusal);
        else
            WithAntenna(StartAstronomy);
    }

    private void StartAstronomy()
    {
        if (!CanStart())
            return;

        string refusal = AstronomyRefusal();

        if (refusal != null)
        {
            Message(refusal);
            return;
        }

        CelestialBody target = TargetBody();
        double distance = (target.position - vessel.GetWorldPos3D()).magnitude - target.Radius;
        BeginScan(ScanKind.Astronomy, target, ExperimentSituations.InSpaceHigh, string.Empty, Duration(distance), target.displayName);
    }

    #endregion

    #region Radio traffic

    private void StartTraffic()
    {
        if (!CanStart())
            return;

        ScienceExperiment exp = ResearchAndDevelopment.GetExperiment(trafficExperimentID);

        if (exp == null)
        {
            Log.Error("RadioExperiment: experiment " + trafficExperimentID + " is not defined.");
            return;
        }

        ExperimentSituations situation = ScienceUtil.GetExperimentSituation(vessel);

        if (!exp.IsAvailableWhile(situation, vessel.mainBody))
        {
            Message(Localizer.Format("#autoLOC_LTech_Experiment_007", situation.displayDescription()));
            return;
        }

        BeginScan(ScanKind.Traffic, vessel.mainBody, situation, string.Empty, Duration(vessel.altitude), vessel.mainBody.displayName);
    }

    /// <summary>
    /// Other vessels in the sphere of influence of <paramref name="body"/> that transmit (with CommNet: only those with a connection). Your own vessel does not count.
    /// </summary>
    private int CountVessels(CelestialBody body)
    {
        bool commNet = CommNetScenario.CommNetEnabled;
        var count = 0;

        foreach (Vessel v in FlightGlobals.Vessels)
        {
            if (v == null || v == vessel || v.mainBody != body)
                continue;

            switch (v.vesselType)
            {
                case VesselType.Debris:
                case VesselType.SpaceObject:
                case VesselType.Unknown:
                case VesselType.Flag:
                case VesselType.EVA:
                case VesselType.DeployedSciencePart:
                case VesselType.DroppedPart:
                    continue;
            }

            if (commNet && (v.connection == null || !v.connection.CanComm))
                continue;

            count++;
        }

        return count;
    }

    /// <summary>
    /// The CommNet ground stations on <paramref name="body"/> this vessel has a link with right now: in range and in sight, not behind the planet.
    /// Which stations exist depends on the extra ground stations setting.
    /// </summary>
    private int CountGroundStations(CelestialBody body)
    {
        // A CommNode holds its links, keyed by the node at the other end
        CommNode own = vessel.connection?.Comm;

        if (own == null)
            return 0;

        return own.Keys.Count(node => node != null && node.isHome && Vector3d.Distance(node.position, body.position) < body.Radius * 1.1);
    }

    #endregion

    #region Signal search

    private static readonly string[] CompassKeys =
    [
        "#autoLOC_LTech_Radio_N", "#autoLOC_LTech_Radio_NE", "#autoLOC_LTech_Radio_E", "#autoLOC_LTech_Radio_SE",
        "#autoLOC_LTech_Radio_S", "#autoLOC_LTech_Radio_SW", "#autoLOC_LTech_Radio_W", "#autoLOC_LTech_Radio_NW"
    ];

    /// <summary>
    /// Points to the nearest anomaly on this body within range: signal strength, compass bearing and a rough distance (rough on purpose: finding it is still up to the player). No science by itself.
    /// </summary>
    private void SearchSignals()
    {
        if (!IsDeployed())
        {
            Message(Localizer.Format("#autoLOC_LTech_Radio_NotDeployed"));
            return;
        }

        if (part.TakeResource(EC, signalSearchCost) < signalSearchCost * 0.99)
        {
            Message(Localizer.Format("#autoLOC_LTech_Radio_NoPower"));
            return;
        }

        Vector3d here = vessel.GetWorldPos3D();
        PQSSurfaceObject nearest = null;
        double distance = double.PositiveInfinity;
        var anomalies = vessel.mainBody.pqsSurfaceObjects;

        if (anomalies != null)
        {
            foreach (PQSSurfaceObject anomaly in anomalies)
            {
                if (anomaly == null)
                    continue;

                double d = Vector3d.Distance(anomaly.transform.position, here);

                if (d < distance)
                {
                    distance = d;
                    nearest = anomaly;
                }
            }
        }

        if (nearest == null || distance > signalRange)
        {
            Message(Localizer.Format("#autoLOC_LTech_Radio_Noise", (signalRange / 1000).ToString("0")));
            return;
        }

        // The internal name, for photo experiments (photo-<body>-<name>)
        Log.Debug("Signal from anomaly: " + vessel.mainBody.name + "-" + nearest.SurfaceObjectName);

        double bearing = Bearing(vessel.mainBody, vessel.latitude, vessel.longitude, nearest.transform.position);
        string strength = Localizer.Format(distance < signalRange * 0.1 ? "#autoLOC_LTech_Radio_Strong" : distance < signalRange * 0.5 ? "#autoLOC_LTech_Radio_Weak" : "#autoLOC_LTech_Radio_Faint");
        string compass = Localizer.Format(CompassKeys[(int)Math.Round(bearing / 45.0) % 8]);

        Message(Localizer.Format("#autoLOC_LTech_Radio_SignalFound", strength, bearing.ToString("0"), compass, RoughDistance(distance)));
    }

    /// <summary>
    /// Initial great-circle bearing from (lat, lon) to a position on the body, in degrees from north
    /// </summary>
    /// <param name="body"></param>
    /// <param name="latitude"></param>
    /// <param name="longitude"></param>
    /// <param name="target"></param>
    /// <returns></returns>
    private static double Bearing(CelestialBody body, double latitude, double longitude, Vector3d target)
    {
        double lat1 = latitude * Math.PI / 180;
        double lat2 = body.GetLatitude(target) * Math.PI / 180;
        double dLon = (body.GetLongitude(target) - longitude) * Math.PI / 180;

        double y = Math.Sin(dLon) * Math.Cos(lat2);
        double x = Math.Cos(lat1) * Math.Sin(lat2) - Math.Sin(lat1) * Math.Cos(lat2) * Math.Cos(dLon);

        return (Math.Atan2(y, x) * 180 / Math.PI + 360) % 360;
    }

    /// <summary>
    /// "about 350 m", "7.8 km", "42 km", "120 km": two significant digits at most
    /// </summary>
    /// <param name="metres"></param>
    /// <returns></returns>
    private static string RoughDistance(double metres)
    {
        if (metres < 1000)
            return Localizer.Format("#autoLOC_LTech_Radio_M", (Math.Round(metres / 50) * 50).ToString("0"));

        double km = metres / 1000;

        if (km < 10)
            return Localizer.Format("#autoLOC_LTech_Radio_Km", km.ToString("0.#"));

        double step = Math.Pow(10, Math.Floor(Math.Log10(km)) - 1);

        return Localizer.Format("#autoLOC_LTech_Radio_Km", (Math.Round(km / step) * step).ToString("0"));
    }

    #endregion

    /// <summary>
    /// Turns a finished scan into science data for the subject (experiment, body, situation, biome), with <paramref name="dataFactor"/> of the experiment's full data amount, and shows the result dialog.
    /// </summary>
    private void StoreResult(string expId, CelestialBody body, ExperimentSituations situation, string biome, float dataFactor, string titleKey)
    {
        ScienceExperiment exp = ResearchAndDevelopment.GetExperiment(expId);

        if (exp == null)
        {
            Log.Error("RadioExperiment: experiment " + expId + " is not defined.");
            return;
        }

        string displayBiome = string.IsNullOrEmpty(biome) ? string.Empty : ScienceUtil.GetBiomedisplayName(body, biome);
        ScienceSubject subject = ResearchAndDevelopment.GetExperimentSubject(exp, situation, body, biome ?? string.Empty, displayBiome);

        if (titleKey != null)
            subject.title = Localizer.Format(titleKey, exp.experimentTitle, body.displayName);

        var data = new ScienceData(exp.baseValue * exp.dataScale * dataFactor, xmitDataScalar, 0, subject.id, subject.title, false, part.flightID);
        _storedData.Add(data);

        Message(Localizer.Format("#autoLOC_238419", part.partInfo.title, data.dataAmount.ToString("0.#"), subject.title));
        ShowResult(data);
    }

    /// <summary>
    /// "2 min 30 s" / "45 s"
    /// </summary>
    /// <param name="seconds"></param>
    /// <returns></returns>
    private static string FormatDuration(double seconds)
    {
        var total = (int)Math.Ceiling(seconds);

        return total >= 60 ? Localizer.Format("#autoLOC_LTech_Radio_MinSec", total / 60, total % 60) : Localizer.Format("#autoLOC_LTech_Radio_Sec", total);
    }

    #endregion

    #region Results

    private void ShowResult(ScienceData data)
    {
        ScienceResults.Show(part, data, OnDiscardData, OnKeepData, OnTransmitData, OnSendToLab);
    }

    public void ReviewData()
    {
        foreach (ScienceData data in _storedData.ToArray())
            ShowResult(data);
    }

    public void ReviewDataItem(ScienceData data)
    {
        ShowResult(data);
    }

    private void OnDiscardData(ScienceData data)
    {
        DumpData(data);
    }

    private void OnKeepData(ScienceData data)
    {
    }

    private void OnTransmitData(ScienceData data)
    {
        if (ScienceResults.Transmit(vessel, data))
            DumpData(data);
    }

    private void OnSendToLab(ScienceData data)
    {
        if (ScienceResults.SendToLab(this, vessel, data))
            DumpData(data);
    }

    #endregion

    #region IScienceDataContainer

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
        if (data != null)
            _storedData.Add(data);
    }

    public void DumpData(ScienceData data)
    {
        _storedData.Remove(data);
    }

    #endregion
}