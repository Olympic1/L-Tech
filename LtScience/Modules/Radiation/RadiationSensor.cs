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
using KSP.Localization;
using LtScience.Utilities;
using LtScience.Utilities.Radiation;

namespace LtScience.Modules.Radiation;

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
public partial class ModuleRadiationSensor : ScienceDataModule
{
    // Node and value names of a running measurement in the save file, and the last dose
    private const string MeasurementNode = "RadiationMeasurement";
    private const string BodyValue = "body";
    private const string BiomeValue = "biome";
    private const string SituationValue = "situation";
    private const string ProgressValue = "progress";
    private const string DurationValue = "duration";
    private const string LastDoseValue = "lastDose";
    private const string DoseSumValue = "doseSum";

    // Saved with each result, so the dose is still shown when the result is reviewed later
    private const string DoseValue = "radiationDose";
    private const string ZoneValue = "radiationZone";

    /// <summary>
    /// Every measurement completed (body, situation, zone at the end), for the radiation contracts
    /// </summary>
    internal static event Action<CelestialBody, ExperimentSituations, RadiationZone> Measured;

    /// <summary>
    /// The measured value that goes with each stored result
    /// </summary>
    private readonly Dictionary<ScienceData, RadiationNote> _notes = [];

    // Running measurement; _measuring false = idle. Saved in OnSave, so it continues after a save or vessel switch.
    private bool _measuring;
    private double _progress;           // s measured so far
    private double _duration;           // s needed
    private double _doseSum;            // rad/h x s, divided by _progress at the end
    private string _bodyName = string.Empty;
    private ExperimentSituations _situation;
    private string _biome = string.Empty;   // empty when the biome doesn't matter in this situation

    private double _lastUt;             // universal time of the last FixedUpdate
    private double _nextLog;            // universal time of the next sample in the log
    private double _lastDose = -1;      // result of the last finished measurement, rad/h (-1 = none yet)

    /// <summary>
    /// Line in the part menu: ready, progress, or the last result
    /// </summary>
    [KSPField(guiActive = true, guiActiveUnfocused = true, unfocusedRange = 2f, guiName = "#autoLOC_LTech_Radiation_Status")]
    public string status = string.Empty;

    #region Config

    /// <summary>
    /// Experiment the results are stored for
    /// </summary>
    [KSPField]
    public string experimentID = "radiationScan";

    /// <summary>
    /// Share of the science value a transmission gives
    /// </summary>
    [KSPField]
    public float xmitDataScalar = 1f;

    /// <summary>
    /// A Kerbal on EVA next to the part can start a measurement
    /// </summary>
    [KSPField]
    public bool evaStart = true;

    /// <summary>
    /// ElectricCharge per second while measuring
    /// </summary>
    [KSPField]
    public float ecPerSecond = 0.1f;

    #endregion

    #region Part module

    /// <summary>
    /// Starts counting time from now (time unloaded does not count) and sets up the part menu
    /// </summary>
    /// <param name="state">Where the part starts (editor, flight, ...)</param>
    public override void OnStart(StartState state)
    {
        // Time while the vessel was not loaded does not count, like the radio
        _lastUt = Planetarium.GetUniversalTime();
        UpdateEvents();

        if (HighLogic.LoadedSceneIsFlight)
            Log.Debug(FormattableString.Invariant($"Radiation sensor {part.partInfo?.title} on {(vessel == null ? "" : vessel.vesselName)}: started, measuring {_measuring} ({_progress:0}/{_duration:0} s), {StoredData.Count} result(s), model: {(RadiationModel.UsesKerbalism ? "Kerbalism" : "L-Tech")}"));
    }

    /// <summary>
    /// Saves the stored results with their notes, the last dose and a running measurement
    /// </summary>
    /// <param name="node">The module node</param>
    public override void OnSave(ConfigNode node)
    {
        foreach (ScienceData data in StoredData)
        {
            ConfigNode dataNode = node.AddNode(ScienceDataNode);
            data.Save(dataNode);

            if (_notes.TryGetValue(data, out RadiationNote note))
            {
                dataNode.AddValue(DoseValue, note.Dose.ToString("R", CultureInfo.InvariantCulture));
                dataNode.AddValue(ZoneValue, note.Zone.ToString());
            }
        }

        node.AddValue(LastDoseValue, _lastDose.ToString("R", CultureInfo.InvariantCulture));

        if (_measuring)
        {
            ConfigNode m = node.AddNode(MeasurementNode);
            m.AddValue(ProgressValue, _progress.ToString("R", CultureInfo.InvariantCulture));
            m.AddValue(DurationValue, _duration.ToString("R", CultureInfo.InvariantCulture));
            m.AddValue(DoseSumValue, _doseSum.ToString("R", CultureInfo.InvariantCulture));
            m.AddValue(BodyValue, _bodyName);
            m.AddValue(SituationValue, _situation.ToString());
            m.AddValue(BiomeValue, _biome);
        }
    }

    /// <summary>
    /// Reads the stored results with their notes, the last dose and a running measurement
    /// </summary>
    /// <param name="node">The module node</param>
    public override void OnLoad(ConfigNode node)
    {
        StoredData.Clear();
        _notes.Clear();

        foreach (ConfigNode dataNode in node.GetNodes(ScienceDataNode))
        {
            ScienceData data = new(dataNode);
            StoredData.Add(data);

            RadiationNote note = new();

            if (dataNode.TryGetValue(DoseValue, ref note.Dose))
            {
                dataNode.TryGetEnum(ZoneValue, ref note.Zone, RadiationZone.None);
                _notes[data] = note;
            }
        }

        node.TryGetValue(LastDoseValue, ref _lastDose);

        _measuring = false;
        ConfigNode m = node.GetNode(MeasurementNode);

        if (m != null)
        {
            _measuring = true;
            m.TryGetValue(ProgressValue, ref _progress);
            m.TryGetValue(DurationValue, ref _duration);
            m.TryGetValue(DoseSumValue, ref _doseSum);
            m.TryGetValue(BodyValue, ref _bodyName);
            m.TryGetEnum(SituationValue, ref _situation, ExperimentSituations.InSpaceHigh);
            m.TryGetValue(BiomeValue, ref _biome);
        }
    }

    /// <summary>
    /// Text in the part's info in the editor
    /// </summary>
    /// <returns>The localized text</returns>
    public override string GetInfo()
    {
        return Localizer.Format("#autoLOC_LTech_Radiation_Info") + "\n" + Utils.Requires(Utils.EcPerSecond(Utils.EC, ecPerSecond));
    }

    /// <summary>
    /// Part menu: only the actions that make sense right now
    /// </summary>
    private void UpdateEvents()
    {
        Events[nameof(MeasureEvent)].guiActive = !_measuring;
        Events[nameof(MeasureExternalEvent)].active = !_measuring && evaStart;
        Events[nameof(StopEvent)].active = _measuring;
        Events[nameof(ReviewDataEvent)].active = StoredData.Count > 0;
        Events[nameof(EvaCollect)].active = StoredData.Count > 0;
    }

    /// <summary>
    /// Keeps the part menu and its status line up to date
    /// </summary>
    public void Update()
    {
        if (!HighLogic.LoadedSceneIsFlight)
            return;

        UpdateEvents();

        // The status line is only seen in the part menu: no new text every frame while it is closed
        if (part.PartActionWindow == null)
            return;

        if (_measuring)
            status = Localizer.Format("#autoLOC_LTech_Radiation_Measuring", Utils.FormatDuration(Math.Max(0, _duration - _progress)));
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
        double dt = now - _lastUt;
        _lastUt = now;

        if (!_measuring || dt <= 0)
            return;

        string reason = LeftMeasuringPlace();

        if (reason != null)
        {
            Stop(reason);
            return;
        }

        // Only until it is done: in time warp one step can be much longer than that
        dt = Math.Min(dt, Math.Max(0, _duration - _progress));
        double needed = ecPerSecond * dt;
        double powered = needed > 0 ? part.TakeResource(Utils.EC, needed) / needed : 1;

        if (powered < 0.01)
        {
            // In time warp one step can empty the battery: wait for power there, instead of losing the progress
            if (TimeWarp.CurrentRateIndex == 0)
                Stop(Localizer.Format("#autoLOC_LTech_Radiation_StopPower"));

            return;
        }

        // With less power it goes slower
        if (powered < 0.99)
            dt *= powered;

        RadiationReading reading = RadiationModel.Measure(vessel);

        _doseSum += reading.Dose * dt;
        _progress += dt;

        if (now >= _nextLog)
        {
            _nextLog = now + 10;
            Log.Debug(string.Format(CultureInfo.InvariantCulture, "Radiation sample at {0:0} m, {1:0.#}/{2:0} s: {3}",
                vessel.altitude, _progress, _duration, reading.Detail));
        }

        if (_progress >= _duration - 0.001)
            Complete(reading);
    }

    #endregion

    #region Results

    /// <summary>
    /// The dose and the zone of the measurement, under the result
    /// </summary>
    /// <param name="data">The stored result</param>
    /// <returns>The localized text, or null</returns>
    protected override string ResultText(ScienceData data)
    {
        return _notes.TryGetValue(data, out RadiationNote note) ? NoteText(note) : null;
    }

    /// <summary>
    /// Forgets the note of a result that left the part
    /// </summary>
    /// <param name="removed">The result that left, or null when one was added</param>
    protected override void StoredDataChanged(ScienceData removed)
    {
        if (removed != null)
            _notes.Remove(removed);
    }

    #endregion
}