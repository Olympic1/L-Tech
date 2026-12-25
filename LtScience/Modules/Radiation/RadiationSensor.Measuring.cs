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

using System.Globalization;
using KSP.Localization;
using LtScience.Modules.Skylab;
using LtScience.Utilities;
using LtScience.Utilities.Radiation;

namespace LtScience.Modules.Radiation;

/// <remarks>
/// Starting, checking, stopping and completing a measurement, and storing its result
/// </remarks>
public partial class ModuleRadiationSensor
{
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

        if (part.ResourceAvailable(Utils.EC) < ecPerSecond)
        {
            Message(Localizer.Format("#autoLOC_LTech_Radiation_NoPower"));
            return;
        }

        // The dose now sets the measuring time; the result is the average over all of it
        RadiationReading reading = RadiationModel.Measure(vessel);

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
        _biome = exp.BiomeIsRelevantWhile(situation) ? Utils.CurrentBiome(vessel) : string.Empty;
        _lastUT = Planetarium.GetUniversalTime();
        _nextLog = 0;

        Log.Info(string.Format(CultureInfo.InvariantCulture, "Radiation sensor on {0}: measuring at {1}, {2}{3}, altitude {4:0} m, latitude {5:0.##}, for {6:0} s",
            vessel.vesselName, _bodyName, _situation, _biome.Length > 0 ? ", " + _biome : "", vessel.altitude, vessel.latitude, _duration));
        Log.Debug("Radiation at start: " + reading.detail);

        Message(Localizer.Format("#autoLOC_LTech_Radiation_Started", Utils.FormatDuration(_duration), (ecPerSecond * _duration).ToString("0.#", CultureInfo.CurrentCulture)));
        UpdateEvents();
    }

    /// <summary>
    /// Null while the vessel is still where the measurement started, else the message saying what changed
    /// </summary>
    /// <returns>Null, or the message for the player</returns>
    private string LeftMeasuringPlace()
    {
        if (vessel.mainBody.bodyName != _bodyName)
        {
            CelestialBody body = FlightGlobals.GetBodyByName(_bodyName);

            return Localizer.Format("#autoLOC_LTech_Radiation_StopBody", body == null ? _bodyName : body.displayName.LocalizeRemoveGender());
        }

        ExperimentSituations situation = ScienceUtil.GetExperimentSituation(vessel);

        // In space low and high count as one, like the radio: the measurement keeps the situation it started in
        if (situation != _situation && !(ActiveExperiment.IsSpace(situation) && ActiveExperiment.IsSpace(_situation)))
            return Localizer.Format("#autoLOC_LTech_Radiation_StopSituation", situation.displayDescription());

        if (_biome.Length > 0 && Utils.CurrentBiome(vessel) != _biome)
            return Localizer.Format("#autoLOC_LTech_Radiation_StopBiome", ScienceUtil.GetBiomedisplayName(vessel.mainBody, _biome));

        return null;
    }

    /// <summary>
    /// Ends the measurement: stores the science with the average dose and shows the result dialog
    /// </summary>
    /// <param name="end">The last sample, which tells where the vessel is now (belt, magnetosphere)</param>
    private void Complete(RadiationReading end)
    {
        double dose = _progress > 0 ? _doseSum / _progress : end.dose;

        _measuring = false;
        _lastDose = dose;
        UpdateEvents();

        Log.Info(string.Format(CultureInfo.InvariantCulture, "Radiation sensor on {0}: measured {1:0.#####} rad/h (average over {2:0} s) at {3}, {4}; model {5}",
            vessel.vesselName, dose, _progress, _bodyName, _situation, end.kerbalism ? "Kerbalism" : "L-Tech"));
        Log.Debug("Radiation at the end: " + end.detail);

        RadiationNote note = new()
        {
            dose = dose,
            zone = end.innerBelt ? RadiationZone.InnerBelt : end.outerBelt ? RadiationZone.OuterBelt : end.magnetosphere ? RadiationZone.Magnetosphere : RadiationZone.None
        };

        StoreResult(note);
    }

    /// <summary>
    /// Ends the measurement without a result
    /// </summary>
    /// <param name="reason">The localized message that says why</param>
    private void Stop(string reason)
    {
        Log.Info($"Radiation sensor on {(vessel == null ? "" : vessel.vesselName)}: stopped: {reason}");

        _measuring = false;
        _progress = 0;
        Message(reason);
        UpdateEvents();
    }

    /// <summary>
    /// Turns a finished measurement into science data for the subject (experiment, body, situation, biome) and shows the result dialog
    /// </summary>
    /// <param name="note">The measured value that goes with the result</param>
    private void StoreResult(RadiationNote note)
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

        ScienceData data = new(exp.baseValue * exp.dataScale, xmitDataScalar, 0, subject.id, subject.title, false, part.flightID);
        _storedData.Add(data);
        _notes[data] = note;

        Message(Localizer.Format("#autoLOC_238419", part.partInfo.title, data.dataAmount.ToString("0.#", CultureInfo.CurrentCulture), subject.title));
        Measured?.Invoke(body, _situation, note.zone);
        ShowResult(data);
    }

    /// <summary>
    /// "Measured radiation: 0.25 rad/h." plus where the vessel was, for the result dialog
    /// </summary>
    /// <param name="note">The measured value</param>
    /// <returns>The localized text</returns>
    private static string NoteText(RadiationNote note)
    {
        string text = Localizer.Format("#autoLOC_LTech_Radiation_Result", FormatDose(note.dose));

        string where = note.zone switch
        {
            RadiationZone.InnerBelt => Localizer.Format("#autoLOC_LTech_Radiation_InnerBelt"),
            RadiationZone.OuterBelt => Localizer.Format("#autoLOC_LTech_Radiation_OuterBelt"),
            RadiationZone.Magnetosphere => Localizer.Format("#autoLOC_LTech_Radiation_Magnetosphere"),
            _ => string.Empty
        };

        return where.Length > 0 ? text + " " + where : text;
    }

    /// <summary>
    /// A screen message that also goes to the log, so a refused or stopped measurement can be traced
    /// </summary>
    /// <param name="text">The localized message</param>
    private static void Message(string text)
    {
        Utils.DisplayScreenMsg(text);
        Log.Debug("Radiation sensor: " + text);
    }

    /// <summary>
    /// "0.014 rad/h", "10 rad/h", "0.3 mrad/h"
    /// </summary>
    /// <param name="dose">The dose in rad/h</param>
    /// <returns>The localized text with its unit</returns>
    private static string FormatDose(double dose)
    {
        if (dose < 0.01)
            return Localizer.Format("#autoLOC_LTech_Radiation_mrad", (dose * 1000).ToString(dose < 0.001 ? "0.0#" : "0.#", CultureInfo.CurrentCulture));

        return Localizer.Format("#autoLOC_LTech_Radiation_rad", dose.ToString(dose < 1 ? "0.0##" : dose < 10 ? "0.0#" : "0", CultureInfo.CurrentCulture));
    }

    #endregion
}