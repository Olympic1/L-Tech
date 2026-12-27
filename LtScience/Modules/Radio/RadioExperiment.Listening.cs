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
using LtScience.Modules.Skylab;
using LtScience.Utilities;

namespace LtScience.Modules.Radio;

/// <remarks>
/// Starting, checking, stopping and completing a scan, and storing its result
/// </remarks>
public partial class RadioExperiment
{
    /// <summary>
    /// A screen message that also goes to the log, so a refused or stopped scan can be traced
    /// </summary>
    /// <param name="text">The localized message</param>
    private static void Message(string text)
    {
        Utils.DisplayScreenMsg(text);
        Log.Debug("Radio: " + text);
    }

    /// <summary>
    /// Fully extended and not moving (parts without an animation are always ready)
    /// </summary>
    /// <returns>True when the antenna is ready to listen</returns>
    private bool IsDeployed()
    {
        return _antenna == null || (_antenna.animTime >= 0.99f && !_antenna.IsMoving());
    }

    /// <summary>
    /// Longer for farther sources: durationFactor * sqrt(km), within the configured bounds
    /// </summary>
    /// <param name="distance">Distance to the source in m</param>
    /// <param name="timeFactor">Part of the time a loud source takes, 1 for an ordinary one</param>
    /// <returns>Listening time in seconds, before the difficulty setting</returns>
    private double Duration(double distance, double timeFactor = 1.0)
    {
        double seconds = durationFactor * Math.Sqrt(Math.Max(0, distance) / 1000.0) * timeFactor;
        seconds = Math.Min(maxDuration, Math.Max(minDuration, seconds));

        // Listening time setting (L-Tech tab, Radio column), after the part's bounds
        LTech_3 settings = LTech_3.Current;

        return settings != null ? seconds * settings.listeningTime / 100.0 : seconds;
    }

    /// <summary>
    /// The common checks before listening: idle, antenna out, some power
    /// </summary>
    /// <returns>True when a scan may start; else a message said why not</returns>
    private bool CanStart()
    {
        if (_scan != RadioScanKind.None)
        {
            Message(Localizer.Format("#autoLOC_LTech_Radio_Busy"));
            return false;
        }

        if (!IsDeployed())
        {
            Message(Localizer.Format("#autoLOC_LTech_Radio_NotDeployed"));
            return false;
        }

        if (part.ResourceAvailable(Utils.EC) < ecPerSecond)
        {
            Message(Localizer.Format("#autoLOC_LTech_Radio_NoPower"));
            return false;
        }

        return true;
    }

    /// <summary>
    /// Starts a scan of this kind: remembers where it runs (body, situation, biome) and how long it takes, and says so
    /// </summary>
    /// <param name="kind">What it listens to</param>
    /// <param name="body">The planet or moon the result is about</param>
    /// <param name="situation">The situation the result is for</param>
    /// <param name="biome">The biome, empty when it does not matter</param>
    /// <param name="duration">The listening time in seconds</param>
    /// <param name="sourceName">The name of the source for the player</param>
    private void BeginScan(RadioScanKind kind, CelestialBody body, ExperimentSituations situation, string biome, double duration, string sourceName)
    {
        Log.Debug("Radio " + part.partInfo.title + ": " + kind + " scan of " + body.bodyName + ", " + situation + (string.IsNullOrEmpty(biome) ? "" : ", " + biome) + ", " + duration.ToString("0", CultureInfo.InvariantCulture) + " s");
        _scan = kind;
        _bodyName = body.bodyName;
        _situation = situation;
        _biome = biome ?? string.Empty;
        _progress = 0;
        _quiet = false;
        _duration = duration;
        _lastUt = Planetarium.GetUniversalTime();

        Message(Localizer.Format("#autoLOC_LTech_Radio_Started", sourceName, Utils.FormatDuration(duration), (ecPerSecond * duration).ToString("0", CultureInfo.CurrentCulture)));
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

        string biome = exp.BiomeIsRelevantWhile(situation) ? Utils.CurrentBiome(vessel) : string.Empty;
        BeginScan(RadioScanKind.Local, vessel.mainBody, situation, biome, Duration(vessel.altitude), vessel.mainBody.displayName);
    }

    /// <summary>
    /// Null while the scan can go on, else the message saying why it stops
    /// </summary>
    /// <returns>Null, or the message for the player</returns>
    private string ScanStillValid()
    {
        switch (_scan)
        {
            case RadioScanKind.Traffic:
                return LeftScanPlace(false);

            case RadioScanKind.Local:
                return LeftScanPlace(!string.IsNullOrEmpty(_biome));

            case RadioScanKind.Astronomy:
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
    /// <param name="checkBiome">Also stop when the biome changed</param>
    /// <returns>Null, or the message for the player</returns>
    private string LeftScanPlace(bool checkBiome)
    {
        if (vessel.mainBody.bodyName != _bodyName)
        {
            CelestialBody body = FlightGlobals.GetBodyByName(_bodyName);

            return Localizer.Format("#autoLOC_LTech_Radio_StopBody", body == null ? _bodyName : body.displayName);
        }

        ExperimentSituations situation = ScienceUtil.GetExperimentSituation(vessel);

        // In space low and high count as one: crossing that boundary does not stop the scan, which keeps the situation it started in
        if (situation != _situation && !(ActiveExperiment.IsSpace(situation) && ActiveExperiment.IsSpace(_situation) && AllowedWhile(situation)))
            return Localizer.Format("#autoLOC_LTech_Radio_StopSituation", situation.displayDescription());

        if (checkBiome && Utils.CurrentBiome(vessel) != _biome)
            return Localizer.Format("#autoLOC_LTech_Radio_StopBiome", ScienceUtil.GetBiomedisplayName(vessel.mainBody, _biome));

        return null;
    }

    /// <summary>
    /// Whether the experiment of the running scan may also run in <paramref name="situation"/>
    /// </summary>
    /// <param name="situation">The vessel's situation now</param>
    /// <returns>True when the experiment is available in that situation at this body</returns>
    private bool AllowedWhile(ExperimentSituations situation)
    {
        string id = _scan == RadioScanKind.Traffic ? trafficExperimentID : experimentID;
        ScienceExperiment exp = string.IsNullOrEmpty(id) ? null : ResearchAndDevelopment.GetExperiment(id);

        return exp != null && exp.IsAvailableWhile(situation, vessel.mainBody);
    }

    /// <summary>
    /// Stops the scan without a result and retracts the antenna if it extended by itself; the message says why (null: none)
    /// </summary>
    /// <param name="message">The localized message, or null for none</param>
    private void StopScan(string message)
    {
        _scan = RadioScanKind.None;
        _progress = 0;
        RetractIfAutoDeployed();

        if (message != null)
            Message(message);
    }

    /// <summary>
    /// The scan is done: stores the result of its kind and retracts the antenna if it extended by itself
    /// </summary>
    private void CompleteScan()
    {
        RadioScanKind kind = _scan;
        _scan = RadioScanKind.None;
        _progress = 0;
        RetractIfAutoDeployed();

        CelestialBody body = FlightGlobals.GetBodyByName(_bodyName);

        if (body == null)
            return;

        switch (kind)
        {
            case RadioScanKind.Local:
                StoreResult(experimentID, body, _situation, _biome, 1f, null);
                break;

            case RadioScanKind.Traffic:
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

            case RadioScanKind.Astronomy:
                // "Radio Astronomy of Jool" rather than the stock "... from space high over Jool"; recorded in radio silence it is a result of its own
                StoreResult(astronomyExperimentID, body, ExperimentSituations.InSpaceHigh, _quiet ? QuietSubject : string.Empty, 1f, _quiet ? "#autoLOC_LTech_Radio_SubjectQuiet" : "#autoLOC_LTech_Radio_SubjectOf");
                AstronomyFinished?.Invoke(body);
                break;
        }
    }

    /// <summary>
    /// Turns a finished scan into science data for the subject (experiment, body, situation, biome), with <paramref name="dataFactor"/> of the experiment's full data amount, and shows the result dialog.
    /// </summary>
    /// <param name="expId">The experiment id</param>
    /// <param name="body">The planet or moon the result is about</param>
    /// <param name="situation">The situation the result is for</param>
    /// <param name="biome">The biome (or QuietSubject), empty when it does not matter</param>
    /// <param name="dataFactor">The part of the full data amount, 0 to 1</param>
    /// <param name="titleKey">The localization key of an own title, or null for the stock one</param>
    private void StoreResult(string expId, CelestialBody body, ExperimentSituations situation, string biome, float dataFactor, string titleKey)
    {
        ScienceExperiment exp = ResearchAndDevelopment.GetExperiment(expId);

        if (exp == null)
        {
            Log.Error("RadioExperiment: experiment " + expId + " is not defined.");
            return;
        }

        string displayBiome = string.IsNullOrEmpty(biome) || biome == QuietSubject ? string.Empty : ScienceUtil.GetBiomedisplayName(body, biome);
        ScienceSubject subject = ResearchAndDevelopment.GetExperimentSubject(exp, situation, body, biome ?? string.Empty, displayBiome);

        if (titleKey != null)
            subject.title = Localizer.Format(titleKey, exp.experimentTitle, body.displayName);

        ScienceData data = new(exp.baseValue * exp.dataScale * dataFactor, xmitDataScalar, 0, subject.id, subject.title, false, part.flightID);
        StoredData.Add(data);

        Message(Localizer.Format("#autoLOC_238419", part.partInfo.title, data.dataAmount.ToString("0.#", CultureInfo.CurrentCulture), subject.title));
        ShowResult(data);
    }
}