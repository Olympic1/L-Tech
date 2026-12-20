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
using System.Globalization;
using System.Linq;
using KSP.Localization;
using LtScience.Utilities;

namespace LtScience.Modules;

/// <summary>
/// Radiation sensor. Measuring takes time: weak radiation longer than strong (RadiationModel.MeasureTime).
/// The result is the average dose over the whole measurement; it is stored in the part as science data,
/// like a science container, and shown in the result dialog below the experiment's own text.
/// </summary>
/// <remarks>
/// Flow: Measure (button, action group or a Kerbal on EVA) checks the situation and sets the measuring time from the current dose.
/// While measuring, FixedUpdate adds up dose x time. Leaving the body, situation or biome stops it.
/// A running measurement and the stored results are saved in OnSave and restored in OnLoad, like the radio.
/// </remarks>
public class ModuleRadiationSensor : PartModule, IScienceDataContainer
{
    private const string SCIENCE_DATA = "ScienceData";
    private const string MEASUREMENT = "RadiationMeasurement";
    private const string EC = "ElectricCharge";

    // Saved with each result, so the dose is still shown when the result is reviewed later
    private const string DOSE = "radiationDose";
    private const string ZONE = "radiationZone";

    /// <summary>
    /// Where the vessel was at the end of a measurement, for the note in the result dialog
    /// </summary>
    private enum Zone
    {
        None,
        Magnetosphere,
        OuterBelt,
        InnerBelt
    }

    /// <summary>
    /// The measured value that goes with one stored result
    /// </summary>
    private sealed class Note
    {
        internal double dose;       // rad/h
        internal Zone zone;
    }

    private readonly List<ScienceData> _storedData = [];
    private readonly Dictionary<ScienceData, Note> _notes = [];

    // Running measurement; _measuring false = idle. Saved in OnSave, so it continues after a save or vessel switch.
    private bool _measuring;
    private double _progress;           // s measured so far
    private double _duration;           // s needed
    private double _doseSum;            // rad/h x s, divided by _progress at the end
    private string _bodyName = string.Empty;
    private ExperimentSituations _situation;
    private string _biome = string.Empty;   // empty when the biome doesn't matter in this situation

    private double _lastUT;             // universal time of the last FixedUpdate
    private double _nextLog;            // universal time of the next sample in the log
    private double _lastDose = -1;      // result of the last finished measurement, rad/h (-1 = none yet)

    // Line in the part menu: ready, progress, or the last result
    [KSPField(guiActive = true, guiActiveUnfocused = true, unfocusedRange = 2f, guiName = "#autoLOC_LTech_Radiation_Status")]
    public string status = string.Empty;

    #region Config

    // Experiment the results are stored for
    [KSPField]
    public string experimentID = "radiationScan";

    // Share of the science value a transmission gives
    [KSPField]
    public float xmitDataScalar = 1f;

    // A Kerbal on EVA next to the part can start a measurement
    [KSPField]
    public bool evaStart = true;

    // ElectricCharge per second while measuring
    [KSPField]
    public float ecPerSecond = 0.1f;

    #endregion

    #region Part module

    public override void OnStart(StartState state)
    {
        // Time while the vessel was not loaded does not count, like the radio
        _lastUT = Planetarium.GetUniversalTime();
        UpdateEvents();

        if (HighLogic.LoadedSceneIsFlight)
            Log.Debug($"Radiation sensor {part.partInfo?.title} on {vessel?.vesselName}: started, measuring {_measuring} ({_progress:0}/{_duration:0} s), {_storedData.Count} result(s), model: {(RadiationModel.UsesKerbalism ? "Kerbalism" : "L-Tech")}");
    }

    public override void OnSave(ConfigNode node)
    {
        foreach (ScienceData data in _storedData)
        {
            ConfigNode dataNode = node.AddNode(SCIENCE_DATA);
            data.Save(dataNode);

            if (_notes.TryGetValue(data, out Note note))
            {
                dataNode.AddValue(DOSE, note.dose.ToString("R", CultureInfo.InvariantCulture));
                dataNode.AddValue(ZONE, note.zone.ToString());
            }
        }

        node.AddValue("lastDose", _lastDose.ToString("R", CultureInfo.InvariantCulture));

        if (_measuring)
        {
            ConfigNode m = node.AddNode(MEASUREMENT);
            m.AddValue("progress", _progress.ToString("R", CultureInfo.InvariantCulture));
            m.AddValue("duration", _duration.ToString("R", CultureInfo.InvariantCulture));
            m.AddValue("doseSum", _doseSum.ToString("R", CultureInfo.InvariantCulture));
            m.AddValue("body", _bodyName);
            m.AddValue("situation", _situation.ToString());
            m.AddValue("biome", _biome);
        }
    }

    public override void OnLoad(ConfigNode node)
    {
        _storedData.Clear();
        _notes.Clear();

        foreach (ConfigNode dataNode in node.GetNodes(SCIENCE_DATA))
        {
            var data = new ScienceData(dataNode);
            _storedData.Add(data);

            var note = new Note();

            if (dataNode.TryGetValue(DOSE, ref note.dose))
            {
                dataNode.TryGetEnum(ZONE, ref note.zone, Zone.None);
                _notes[data] = note;
            }
        }

        node.TryGetValue("lastDose", ref _lastDose);

        _measuring = false;
        ConfigNode m = node.GetNode(MEASUREMENT);

        if (m != null)
        {
            _measuring = true;
            m.TryGetValue("progress", ref _progress);
            m.TryGetValue("duration", ref _duration);
            m.TryGetValue("doseSum", ref _doseSum);
            m.TryGetValue("body", ref _bodyName);
            m.TryGetEnum("situation", ref _situation, ExperimentSituations.InSpaceHigh);
            m.TryGetValue("biome", ref _biome);
        }
    }

    /// <summary>
    /// Text in the part's info in the editor
    /// </summary>
    public override string GetInfo()
    {
        return Localizer.Format("#autoLOC_LTech_Radiation_Info") + "\n" + Utils.Requires(Utils.PerSecond(EC, ecPerSecond));
    }

    /// <summary>
    /// Part menu: only the actions that make sense right now
    /// </summary>
    private void UpdateEvents()
    {
        Events[nameof(MeasureEvent)].guiActive = !_measuring;
        Events[nameof(MeasureExternalEvent)].active = !_measuring && evaStart;
        Events[nameof(StopEvent)].active = _measuring;
        Events[nameof(ReviewDataEvent)].active = _storedData.Count > 0;
        Events[nameof(EvaCollect)].active = _storedData.Count > 0;
    }

    public void Update()
    {
        if (!HighLogic.LoadedSceneIsFlight)
            return;

        UpdateEvents();

        if (_measuring)
            status = Localizer.Format("#autoLOC_LTech_Radiation_Measuring", FormatDuration(Math.Max(0, _duration - _progress)));
        else
            status = _lastDose >= 0 ? Localizer.Format("#autoLOC_LTech_Radiation_Last", FormatDose(_lastDose)) : Localizer.Format("#autoLOC_LTech_Radiation_Idle");
    }

    /// <summary>
    /// Advances the measurement by the game time since the last update (so time warp counts), sampling the dose
    /// </summary>
    public void FixedUpdate()
    {
        if (!HighLogic.LoadedSceneIsFlight || vessel == null)
            return;

        double now = Planetarium.GetUniversalTime();
        double dt = now - _lastUT;
        _lastUT = now;

        if (!_measuring || dt <= 0)
            return;

        string reason = LeftMeasuringPlace();

        if (reason != null)
        {
            Stop(reason);
            return;
        }

        double needed = ecPerSecond * dt;

        if (needed > 0 && part.TakeResource(EC, needed) < needed * 0.99)
        {
            Stop(Localizer.Format("#autoLOC_LTech_Radiation_StopPower"));
            return;
        }

        RadiationModel.Reading reading = RadiationModel.Measure(vessel);

        _doseSum += reading.dose * dt;
        _progress += dt;

        if (now >= _nextLog)
        {
            _nextLog = now + 10;
            Log.Debug(string.Format(CultureInfo.InvariantCulture, "Radiation sample at {0:0} m, {1:0.#}/{2:0} s: {3}",
                vessel.altitude, _progress, _duration, reading.detail));
        }

        if (_progress >= _duration)
            Complete(reading);
    }

    #endregion

    #region Part menu and actions

    [KSPEvent(guiActive = true, guiName = "#autoLOC_LTech_RadiationSensor_Experiment")]
    public void MeasureEvent()
    {
        StartMeasuring();
    }

    /// <summary>
    /// The same button for a Kerbal on EVA next to the part; the measurement runs on the part's own vessel
    /// </summary>
    [KSPEvent(active = false, externalToEVAOnly = true, guiActive = false, guiActiveUnfocused = true, unfocusedRange = 2f, guiName = "#autoLOC_LTech_RadiationSensor_Experiment")]
    public void MeasureExternalEvent()
    {
        StartMeasuring();
    }

    [KSPAction("#autoLOC_LTech_RadiationSensor_Experiment")]
    public void MeasureAction(KSPActionParam param)
    {
        StartMeasuring();
    }

    /// <summary>
    /// Also for a Kerbal on EVA next to the part, who can start a measurement too
    /// </summary>
    [KSPEvent(active = false, guiActive = true, guiActiveUnfocused = true, externalToEVAOnly = true, unfocusedRange = 2f, guiName = "#autoLOC_LTech_Radiation_Stop")]
    public void StopEvent()
    {
        Stop(Localizer.Format("#autoLOC_LTech_Radiation_StopManual"));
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

    #region Measuring

    /// <summary>
    /// Starts a measurement when the sensor is free and the experiment is allowed in this situation
    /// </summary>
    private void StartMeasuring()
    {
        if (vessel == null)
            return;

        if (_measuring)
        {
            Message(Localizer.Format("#autoLOC_LTech_Radiation_Busy"));
            return;
        }

        ScienceExperiment exp = ResearchAndDevelopment.GetExperiment(experimentID);

        if (exp == null)
        {
            Log.Error("Radiation sensor: experiment " + experimentID + " is not defined.");
            return;
        }

        ExperimentSituations situation = ScienceUtil.GetExperimentSituation(vessel);

        if (!exp.IsAvailableWhile(situation, vessel.mainBody))
        {
            Message(Localizer.Format("#autoLOC_LTech_Experiment_007", situation.displayDescription()));
            return;
        }

        if (part.ResourceAvailable(EC) < ecPerSecond)
        {
            Message(Localizer.Format("#autoLOC_LTech_Radiation_NoPower"));
            return;
        }

        // The dose now sets the measuring time; the result is the average over all of it
        RadiationModel.Reading reading = RadiationModel.Measure(vessel);

        _measuring = true;
        _progress = 0;
        _duration = RadiationModel.MeasureTime(reading.dose);

        // Measuring time setting (L-Tech tab, Radio column)
        LTech_3 settings = LTech_3.Current;

        if (settings != null)
            _duration *= settings.measuringTime / 100.0;

        _doseSum = 0;
        _bodyName = vessel.mainBody.bodyName;
        _situation = situation;
        _biome = exp.BiomeIsRelevantWhile(situation) ? CurrentBiome() : string.Empty;
        _lastUT = Planetarium.GetUniversalTime();
        _nextLog = 0;

        Log.Info(string.Format(CultureInfo.InvariantCulture, "Radiation sensor on {0}: measuring at {1}, {2}{3}, altitude {4:0} m, latitude {5:0.##}, for {6:0} s",
            vessel.vesselName, _bodyName, _situation, _biome.Length > 0 ? ", " + _biome : "", vessel.altitude, vessel.latitude, _duration));
        Log.Debug("Radiation at start: " + reading.detail);

        Message(Localizer.Format("#autoLOC_LTech_Radiation_Started", FormatDuration(_duration), (ecPerSecond * _duration).ToString("0.#", CultureInfo.InvariantCulture)));
        UpdateEvents();
    }

    /// <summary>
    /// Null while the vessel is still where the measurement started, else the message saying what changed
    /// </summary>
    private string LeftMeasuringPlace()
    {
        if (vessel.mainBody.bodyName != _bodyName)
            return Localizer.Format("#autoLOC_LTech_Radiation_StopBody", FlightGlobals.GetBodyByName(_bodyName)?.displayName.LocalizeRemoveGender() ?? _bodyName);

        ExperimentSituations situation = ScienceUtil.GetExperimentSituation(vessel);

        // In space low and high count as one, like the radio: the measurement keeps the situation it started in
        if (situation != _situation && !(ActiveExperiment.IsSpace(situation) && ActiveExperiment.IsSpace(_situation)))
            return Localizer.Format("#autoLOC_LTech_Radiation_StopSituation", situation.displayDescription());

        if (_biome.Length > 0 && CurrentBiome() != _biome)
            return Localizer.Format("#autoLOC_LTech_Radiation_StopBiome", ScienceUtil.GetBiomedisplayName(vessel.mainBody, _biome));

        return null;
    }

    private string CurrentBiome()
    {
        if (!string.IsNullOrEmpty(vessel.landedAt))
            return Vessel.GetLandedAtString(vessel.landedAt);

        return ScienceUtil.GetExperimentBiome(vessel.mainBody, vessel.latitude, vessel.longitude);
    }

    /// <summary>
    /// Ends the measurement: stores the science with the average dose and shows the result dialog
    /// </summary>
    /// <param name="end">The last sample, which tells where the vessel is now (belt, magnetosphere)</param>
    private void Complete(RadiationModel.Reading end)
    {
        double dose = _progress > 0 ? _doseSum / _progress : end.dose;

        _measuring = false;
        _lastDose = dose;
        UpdateEvents();

        Log.Info(string.Format(CultureInfo.InvariantCulture, "Radiation sensor on {0}: measured {1:0.#####} rad/h (average over {2:0} s) at {3}, {4}; model {5}",
            vessel.vesselName, dose, _progress, _bodyName, _situation, end.kerbalism ? "Kerbalism" : "L-Tech"));
        Log.Debug("Radiation at the end: " + end.detail);

        var note = new Note
        {
            dose = dose,
            zone = end.innerBelt ? Zone.InnerBelt : end.outerBelt ? Zone.OuterBelt : end.magnetosphere ? Zone.Magnetosphere : Zone.None
        };

        StoreResult(note);
    }

    /// <summary>
    /// Ends the measurement without a result
    /// </summary>
    private void Stop(string reason)
    {
        Log.Info($"Radiation sensor on {vessel?.vesselName}: stopped: {reason}");

        _measuring = false;
        _progress = 0;
        Message(reason);
        UpdateEvents();
    }

    /// <summary>
    /// Turns a finished measurement into science data for the subject (experiment, body, situation, biome) and shows the result dialog
    /// </summary>
    private void StoreResult(Note note)
    {
        ScienceExperiment exp = ResearchAndDevelopment.GetExperiment(experimentID);
        CelestialBody body = FlightGlobals.GetBodyByName(_bodyName);

        if (exp == null || body == null)
        {
            Log.Error("Radiation sensor: experiment " + experimentID + " or body " + _bodyName + " not found, nothing stored.");
            return;
        }

        string displayBiome = _biome.Length == 0 ? string.Empty : ScienceUtil.GetBiomedisplayName(body, _biome);
        ScienceSubject subject = ResearchAndDevelopment.GetExperimentSubject(exp, _situation, body, _biome, displayBiome);

        var data = new ScienceData(exp.baseValue * exp.dataScale, xmitDataScalar, 0, subject.id, subject.title, false, part.flightID);
        _storedData.Add(data);
        _notes[data] = note;

        Message(Localizer.Format("#autoLOC_238419", part.partInfo.title, data.dataAmount.ToString("0.#"), subject.title));
        ShowResult(data);
    }

    /// <summary>
    /// "Measured radiation: 0.25 rad/h." plus where the vessel was, for the result dialog
    /// </summary>
    private static string NoteText(Note note)
    {
        string text = Localizer.Format("#autoLOC_LTech_Radiation_Result", FormatDose(note.dose));

        string where = note.zone switch
        {
            Zone.InnerBelt => Localizer.Format("#autoLOC_LTech_Radiation_InnerBelt"),
            Zone.OuterBelt => Localizer.Format("#autoLOC_LTech_Radiation_OuterBelt"),
            Zone.Magnetosphere => Localizer.Format("#autoLOC_LTech_Radiation_Magnetosphere"),
            _ => string.Empty
        };

        return where.Length > 0 ? text + " " + where : text;
    }

    /// <summary>
    /// A screen message that also goes to the log, so a refused or stopped measurement can be traced
    /// </summary>
    private static void Message(string text)
    {
        Utils.DisplayScreenMsg(text);
        Log.Debug("Radiation sensor: " + text);
    }

    /// <summary>
    /// "0.014 rad/h", "10 rad/h", "0.3 mrad/h"
    /// </summary>
    private static string FormatDose(double dose)
    {
        if (dose < 0.01)
            return Localizer.Format("#autoLOC_LTech_Radiation_mrad", (dose * 1000).ToString(dose < 0.001 ? "0.0#" : "0.#", CultureInfo.CurrentCulture));

        return Localizer.Format("#autoLOC_LTech_Radiation_rad", dose.ToString(dose < 1 ? "0.0##" : dose < 10 ? "0.0#" : "0", CultureInfo.CurrentCulture));
    }

    /// <summary>
    /// "4 min 27 s" or "45 s", with the radio experiment's texts
    /// </summary>
    private static string FormatDuration(double seconds)
    {
        var total = (int)Math.Ceiling(seconds);

        return total >= 60 ? Localizer.Format("#autoLOC_LTech_Radio_MinSec", total / 60, total % 60) : Localizer.Format("#autoLOC_LTech_Radio_Sec", total);
    }

    #endregion

    #region Results

    private void ShowResult(ScienceData data)
    {
        string extra = _notes.TryGetValue(data, out Note note) ? NoteText(note) : null;

        ScienceResults.Show(part, data, OnDiscardData, OnKeepData, OnTransmitData, OnSendToLab, extra);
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
        _notes.Remove(data);
    }

    #endregion
}