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
using System.Globalization;
using KSP.Localization;
using LtScience.Utilities;

namespace LtScience.Modules.Radio;

/// <summary>
/// Radio antenna / receiver. Listening only works with the antenna extended, takes time (longer
/// for farther sources) and uses ElectricCharge while it runs. Results are stored in the part,
/// like a science container.
/// </summary>
public partial class RadioExperiment : ScienceDataModule
{
    // Node and value names of a running scan in the save file
    private const string ScanNode = "RadioScan";
    private const string KindValue = "kind";
    private const string BodyValue = "body";
    private const string BiomeValue = "biome";
    private const string SituationValue = "situation";
    private const string ProgressValue = "progress";
    private const string DurationValue = "duration";
    private const string AutoDeployedValue = "autoDeployed";
    private const string QuietValue = "quiet";

    /// <summary>
    /// Radio astronomy in radio silence: stands where the biome stands in the id of the subject, so it is a result of its own
    /// </summary>
    private const string QuietSubject = "Quiet";

    /// <summary>
    /// Radio astronomy: part of the listening time a star takes, the loudest source there is
    /// </summary>
    private const double StarTime = 0.3;

    /// <summary>
    /// Every radio astronomy scan completed (the body it listened to), for the story contracts
    /// </summary>
    internal static event Action<CelestialBody> AstronomyFinished;

    /// <summary>
    /// The animation that extends the antenna, or null when the part has none
    /// </summary>
    private ModuleAnimateGeneric _antenna;

    // Running scan; _scan None = idle. Saved in OnSave, so it continues after a save or vessel switch.
    private string _biome = string.Empty;
    private string _bodyName = string.Empty;
    private double _duration;   // s needed
    private double _lastUt;     // universal time of the last FixedUpdate
    private double _progress;   // s listened so far
    private bool _quiet;        // radio astronomy out of sight of the home world, from the start until now
    private RadioScanKind _scan = RadioScanKind.None;
    private ExperimentSituations _situation;

    // Like a stock antenna transmitting: a button pressed while retracted extends the antenna, runs its action once
    // it is out, and retracts it again when listening ends (only when it was extended this way)
    private Action _pendingAction;
    private float _pendingSince;
    private bool _toggleRequested;
    private bool _autoDeployed;

    /// <summary>
    /// Also in the editor: while the antenna moves, the animation module hides its button, and a part menu without any line closes itself
    /// </summary>
    [KSPField(guiActive = true, guiActiveEditor = true, guiActiveUnfocused = true, unfocusedRange = 2f, guiName = "#autoLOC_LTech_Radio_Status")]
    public string status = string.Empty;

    #region Config

    /// <summary>
    /// Listening to the body the vessel is at
    /// </summary>
    [KSPField]
    public string experimentID = "radioWaves";

    /// <summary>
    /// Radio astronomy: listening to a targeted planet or moon from afar (empty: not available)
    /// </summary>
    [KSPField]
    public string astronomyExperimentID = string.Empty;

    /// <summary>
    /// Radio astronomy from the surface of a body with an atmosphere (by default only airless bodies)
    /// </summary>
    [KSPField]
    public bool astronomyFromAtmosphere = false;

    /// <summary>
    /// Radio traffic: listening to other transmitters around the current body (empty: not available).
    /// The data grows with the number heard, up to trafficCap.
    /// </summary>
    [KSPField]
    public string trafficExperimentID = string.Empty;

    /// <summary>
    /// Radio traffic: the number of voices that gives the full data
    /// </summary>
    [KSPField]
    public int trafficCap = 5;

    /// <summary>
    /// Signal search: hears the nearest anomaly on the body the vessel is at (false: not available)
    /// </summary>
    [KSPField]
    public bool signalFinder = false;

    /// <summary>
    /// Signal search: how far it hears an anomaly, in m
    /// </summary>
    [KSPField]
    public double signalRange = 100000;

    /// <summary>
    /// Signal search: the ElectricCharge one search takes
    /// </summary>
    [KSPField]
    public float signalSearchCost = 5f;

    /// <summary>
    /// ElectricCharge per second while listening
    /// </summary>
    [KSPField]
    public float ecPerSecond = 1f;

    /// <summary>
    /// A Kerbal on EVA next to the part can start listening to the body the vessel is at (radio waves only)
    /// </summary>
    [KSPField]
    public bool evaStart = false;

    /// <summary>
    /// Listening time: durationFactor * sqrt(distance in km), between minDuration and maxDuration seconds.
    /// The square root keeps far sources slower than near ones without making them take hours.
    /// </summary>
    [KSPField]
    public float durationFactor = 0.0457f;

    /// <summary>
    /// The shortest listening time in seconds
    /// </summary>
    [KSPField]
    public float minDuration = 5f;

    /// <summary>
    /// The longest listening time in seconds
    /// </summary>
    [KSPField]
    public float maxDuration = 600f;

    /// <summary>
    /// Share of the science value a transmission gives
    /// </summary>
    [KSPField]
    public float xmitDataScalar = 1f;

    #endregion

    #region Part module

    /// <summary>
    /// Finds the antenna animation, starts counting time from now (time unloaded does not count) and sets up the part menu
    /// </summary>
    /// <param name="state">Where the part starts (editor, flight, ...)</param>
    public override void OnStart(StartState state)
    {
        _antenna = part.FindModuleImplementing<ModuleAnimateGeneric>();

        // Time while the vessel was not loaded does not count: no power was used then
        _lastUt = Planetarium.GetUniversalTime();
        UpdateEvents();
    }

    /// <summary>
    /// Saves the stored results and a running scan
    /// </summary>
    /// <param name="node">The module node</param>
    public override void OnSave(ConfigNode node)
    {
        foreach (ScienceData data in StoredData)
            data.Save(node.AddNode(ScienceDataNode));

        if (_scan != RadioScanKind.None)
        {
            ConfigNode scan = node.AddNode(ScanNode);
            scan.AddValue(KindValue, _scan.ToString());
            scan.AddValue(ProgressValue, _progress);
            scan.AddValue(DurationValue, _duration);
            scan.AddValue(BodyValue, _bodyName);
            scan.AddValue(SituationValue, _situation.ToString());
            scan.AddValue(BiomeValue, _biome);
            scan.AddValue(AutoDeployedValue, _autoDeployed);
            scan.AddValue(QuietValue, _quiet);
        }
    }

    /// <summary>
    /// Reads the stored results and a running scan
    /// </summary>
    /// <param name="node">The module node</param>
    public override void OnLoad(ConfigNode node)
    {
        StoredData.Clear();

        foreach (ConfigNode dataNode in node.GetNodes(ScienceDataNode))
            StoredData.Add(new ScienceData(dataNode));

        _scan = RadioScanKind.None;
        _quiet = false;
        ConfigNode scan = node.GetNode(ScanNode);

        if (scan != null)
        {
            scan.TryGetEnum(KindValue, ref _scan, RadioScanKind.None);
            scan.TryGetValue(ProgressValue, ref _progress);
            scan.TryGetValue(DurationValue, ref _duration);
            scan.TryGetValue(BodyValue, ref _bodyName);
            scan.TryGetEnum(SituationValue, ref _situation, ExperimentSituations.InSpaceHigh);
            scan.TryGetValue(BiomeValue, ref _biome);
            scan.TryGetValue(AutoDeployedValue, ref _autoDeployed);
            scan.TryGetValue(QuietValue, ref _quiet);
        }
    }

    /// <summary>
    /// Like a stock experiment: each experiment's name in blue with what it does, then how the antenna works
    /// </summary>
    /// <returns>The localized text</returns>
    public override string GetInfo()
    {
        string info = Experiment("#autoLOC_LTech_Radio_Experiment", Localizer.Format("#autoLOC_LTech_Radio_InfoWaves"));

        if (!string.IsNullOrEmpty(astronomyExperimentID))
            info += Experiment("#autoLOC_LTech_Radio_Astronomy", Localizer.Format("#autoLOC_LTech_Radio_InfoAstronomy"));

        if (!string.IsNullOrEmpty(trafficExperimentID))
            info += Experiment("#autoLOC_LTech_Radio_Traffic", Localizer.Format("#autoLOC_LTech_Radio_InfoTraffic"));

        if (signalFinder)
            info += Experiment("#autoLOC_LTech_Radio_Signal", Localizer.Format("#autoLOC_LTech_Radio_InfoSignal", (signalRange / 1000).ToString("0", CultureInfo.CurrentCulture)));

        return info + "\n" + Localizer.Format("#autoLOC_LTech_Radio_Info") + "\n" + Utils.Requires(Utils.EcPerSecond(Utils.EC, ecPerSecond));
    }

    /// <summary>
    /// An experiment line for the part info: its name in blue like stock, then the text
    /// </summary>
    /// <param name="name">The localization key of its name</param>
    /// <param name="text">The localized text</param>
    /// <returns>The lines for the part info</returns>
    private static string Experiment(string name, string text)
    {
        return $"<color={XKCDColors.HexFormat.Cyan}>{Localizer.Format(name)}</color>\n{text}\n";
    }

    /// <summary>
    /// Part menu: only the actions that make sense right now
    /// </summary>
    private void UpdateEvents()
    {
        bool idle = _scan == RadioScanKind.None && _pendingAction == null;
        Events[nameof(ScanRadioWavesEvent)].guiActive = idle;
        Events[nameof(ScanRadioWavesExternalEvent)].active = idle && evaStart;
        Events[nameof(RadioAstronomyEvent)].guiActive = idle && !string.IsNullOrEmpty(astronomyExperimentID);

        // The button names the target, so it is clear that one has to be set first
        if (Events[nameof(RadioAstronomyEvent)].guiActive)
        {
            CelestialBody target = TargetBody();
            string targetName;

            if (target == null)
                targetName = Localizer.Format("#autoLOC_LTech_Radio_AstronomyNoTarget");
            else if (part.PartActionWindow != null && InRadioSilence())
                targetName = Localizer.Format("#autoLOC_LTech_Radio_AstronomyQuiet", target.displayName);
            else
                targetName = Localizer.Format("#autoLOC_LTech_Radio_AstronomyTarget", target.displayName);

            if (Events[nameof(RadioAstronomyEvent)].guiName != targetName)
                Events[nameof(RadioAstronomyEvent)].guiName = targetName;
        }
        Events[nameof(SearchSignalsEvent)].guiActive = signalFinder;
        // Without CommNet radio traffic still works, like stock transmitting: only the vessels around, no ground stations
        Events[nameof(RadioTrafficEvent)].guiActive = idle && !string.IsNullOrEmpty(trafficExperimentID);
        Events[nameof(StopListeningEvent)].active = !idle;
        Events[nameof(ReviewDataEvent)].active = StoredData.Count > 0;
        Events[nameof(EvaCollect)].active = StoredData.Count > 0;
    }

    /// <summary>
    /// Keeps the part menu and its status line up to date; in the editor the status follows the antenna
    /// </summary>
    public void Update()
    {
        if (HighLogic.LoadedSceneIsEditor)
        {
            if (part.PartActionWindow != null)
                status = Localizer.Format(_antenna != null && _antenna.IsMoving() ? "#autoLOC_LTech_Radio_Moving" : IsDeployed() ? "#autoLOC_LTech_Radio_Ready" : "#autoLOC_LTech_Radio_Retracted");
            return;
        }

        if (!HighLogic.LoadedSceneIsFlight)
            return;

        ProcessPending();
        UpdateEvents();

        // The status line is only seen in the part menu: no new text every frame while it is closed
        if (part.PartActionWindow == null)
            return;

        // Our own antenna status; the animation module's "Status: Locked" is hidden in the part cfg (showStatus = false)
        if (_scan != RadioScanKind.None)
            status = Localizer.Format(_quiet ? "#autoLOC_LTech_Radio_ListeningQuiet" : "#autoLOC_LTech_Radio_Listening", (_duration > 0 ? 100 * _progress / _duration : 100).ToString("0", CultureInfo.CurrentCulture));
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
    /// <param name="action">What to start once the antenna is out</param>
    private void WithAntenna(Action action)
    {
        if (_scan != RadioScanKind.None)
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
    /// does not move, for example when it is shielded. Without a scan afterward (a signal search, or a check that failed) it retracts again at once.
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

            if (_scan == RadioScanKind.None)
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
        double dt = now - _lastUt;
        _lastUt = now;

        if (_scan == RadioScanKind.None || dt <= 0)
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

        CheckSilence();

        // Only until it is done: in time warp one step can be much longer than that
        dt = Math.Min(dt, Math.Max(0, _duration - _progress));
        double needed = ecPerSecond * dt;
        double powered = needed > 0 ? part.TakeResource(Utils.EC, needed) / needed : 1;

        if (powered < 0.01)
        {
            // In time warp one step can empty the battery: wait for power there, instead of losing the progress
            if (TimeWarp.CurrentRateIndex == 0)
                StopScan(Localizer.Format("#autoLOC_LTech_Radio_StopPower"));

            return;
        }

        // With less power it goes slower
        if (powered < 0.99)
            dt *= powered;

        _progress += dt;

        if (_progress >= _duration - 0.001)
            CompleteScan();
    }

    #endregion
}