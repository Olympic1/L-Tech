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
using static LtScience.Addon;

namespace LtScience.Modules.Skylab;

/// <remarks>
/// Starting, restoring, cancelling and finalizing experiments
/// </remarks>
public partial class SkylabExperiment
{
    #region Science

    /// <summary>
    /// Starts experiment <paramref name="expId"/> (button in the Skylab window) after checking that the vessel's situation allows it and the resource is available.
    /// </summary>
    /// <param name="expId">The experiment id</param>
    internal void DoScience(string expId)
    {
        string step = "Start";

        string reqResource = Experiments[expId].NeededResourceName;
        float reqAmount = 1;

        try
        {
            string msg = string.Empty;
            Part prt = part;

            // Checks; each refusal is logged with its reason (the player sees it as a screen message)
            // The window only offers what can start; this guards against a second normal experiment
            step = "Check Running";

            if (!CanStart(expId))
            {
                Log.Debug(expId + " not started: it runs already, or another experiment runs");

                return;
            }

            step = "Check Boring";

            if (Utils.CheckBoring(vessel, true))
            {
                Log.Debug(expId + " not started: too close to Kerbin");

                return;
            }

            // The window can still be open after the crew left; SkylabCore's status says what is missing
            step = "Check Crew";

            if (!LabReady())
            {
                Utils.DisplayScreenMsg(_skylabCoreModule != null ? _skylabCoreModule.status : Localizer.Format("#autoLOC_LTech_Util_001"));
                Log.Debug(expId + " not started: crew requirements not met (" + (_skylabCoreModule != null ? _skylabCoreModule.status : "no SkylabCore") + ")");

                return;
            }

            step = "Check CanRun";

            if (!Utils.CanRunExperiment(vessel, expId, ref msg))
            {
                Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Experiment_003", msg));
                Log.Debug(expId + " not started: " + msg);

                return;
            }

            step = "Check Resource";

            if (prt.ResourceAvailable(reqResource) < reqAmount)
            {
                double current = prt.ResourceAvailable(reqResource);
                double needed = reqAmount - current;

                // Rounded up and with the resource's display name ("You need 1 more Clipboards!")
                string resourceName = PartResourceLibrary.Instance.GetDefinition(reqResource)?.displayName ?? reqResource;
                Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Experiment_004", Math.Ceiling(needed).ToString("0", CultureInfo.CurrentCulture), resourceName));
                Log.Debug(expId + " not started: not enough " + reqResource + " (" + current.ToString("0.##", CultureInfo.InvariantCulture) + " available)");

                return;
            }

            // ElectricCharge used next to the resource
            if (Experiments[expId].EcRequired > 0 && reqResource != Utils.EC && prt.ResourceAvailable(Utils.EC) < reqAmount)
            {
                Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Experiment_004", "1", Utils.ResourceDisplayName(Utils.EC)));
                Log.Debug(expId + " not started: no " + Utils.EC + " available");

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
                string biome = Utils.CurrentBiome(vessel);

                Log.Debug(expId + " started at " + vessel.mainBody.bodyName + ", " + vesselSit + (ActiveExperiment.IsBiomeRelevant(expId, vesselSit) ? ", " + biome : ""));

                SetUpActiveExperiment(expId, biome, reqResource);
            }
            else
            {
                Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_238424", labExp.experimentTitle));
                Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Experiment_007", vesselSit.displayDescription()));
                Log.Debug(expId + " not started: not possible " + vesselSit + " at " + vessel.mainBody.bodyName);
            }

            step = "End";
        }
        catch (Exception ex)
        {
            Log.Error($"SkylabExperiment.DoScience at step \"{step}\". Error: {ex}");
        }
    }

    /// <summary>
    /// Starts a new experiment in the vessel's current situation.
    /// </summary>
    /// <param name="expId">The experiment id</param>
    /// <param name="biome">The biome of the vessel</param>
    /// <param name="reqResource">The resource it uses</param>
    private void SetUpActiveExperiment(string expId, string biome, string reqResource)
    {
        ExperimentSituations sit = ScienceUtil.GetExperimentSituation(vessel);
        ActiveExperiment newExperiment = new(expId, vessel.mainBody.bodyName, sit, biome);
        string key = newExperiment.Key;

        if (key == null)
        {
            Log.Error("SetUpActiveExperiment: " + expId + " cannot run in situation " + sit);
            return;
        }

        ExpStatus es = new(expId, key, vessel.mainBody.bodyName, sit, biome, reqResource, Experiments[expId].ResourceAmtRequired)
        {
            Active = true,
            LastTimeUpdated = Planetarium.GetUniversalTime()
        };

        ExpStatuses[key] = es;

        newExperiment.LastUpdateTime = es.LastTimeUpdated;
        _runningExperiments.Add(newExperiment);
    }

    /// <summary>
    /// Continues a saved experiment, using only the saved values (called from OnLoad).
    /// </summary>
    /// <param name="status">The saved progress</param>
    internal void RestoreActiveExperiment(ExpStatus status)
    {
        if (!CanStart(status.ExpId))
        {
            Log.Warning("More than one active experiment saved in this Skylab; " + status.ExpId + " does not continue.");

            return;
        }

        ActiveExperiment run = new(status.ExpId, status.BodyName, status.VesselSit, status.Biome);

        // Older saves could store a key that no longer matches; the status is filed under the current key
        if (status.Key != run.Key && run.Key != null)
            status.Key = run.Key;

        // Catch up from the last update (in flight or in the background); never from the future
        double now = Planetarium.GetUniversalTime();
        run.LastUpdateTime = status.LastTimeUpdated > 0 && status.LastTimeUpdated <= now ? status.LastTimeUpdated : now;
        run.CatchingUp = true;
        _runningExperiments.Add(run);
    }

    /// <summary>
    /// Stops a running experiment; the resources used so far are lost.
    /// </summary>
    /// <param name="run">The running experiment</param>
    internal void CancelExperiment(ActiveExperiment run)
    {
        if (run == null)
            return;

        string key = run.Key;

        if (key != null && ExpStatuses.TryGetValue(key, out ExpStatus status) && Experiments.TryGetValue(run.ActiveExpId, out Experiment experiment))
            Log.Debug(run.ActiveExpId + " cancelled at " + (experiment.ResourceAmtRequired > 0 ? status.ProcessedResource / experiment.ResourceAmtRequired * 100 : 100).ToString("0", CultureInfo.InvariantCulture) + "%");

        RemoveStatus(key);
        _runningExperiments.Remove(run);
    }

    /// <summary>
    /// Forgets the progress of an experiment that is cancelled or finalized, with its alarm
    /// </summary>
    /// <param name="key">The key of the experiment (see ActiveExperiment.Key), or null</param>
    private void RemoveStatus(string key)
    {
        if (key == null || !ExpStatuses.TryGetValue(key, out ExpStatus status))
            return;

        SkylabAlarm.Remove(status);
        ExpStatuses.Remove(key);
    }

    /// <summary>
    /// Turns a completed experiment into science data for its subject (experiment, body, situation and, if relevant, biome), stores it and shows the result dialog.
    /// </summary>
    /// <param name="run">The completed experiment</param>
    internal void FinalizeExperiment(ActiveExperiment run)
    {
        if (run == null)
            return;

        ScienceExperiment labExp = ResearchAndDevelopment.GetExperiment(run.ActiveExpId);

        if (labExp == null)
        {
            Log.Error("FinalizeExperiment: experiment " + run.ActiveExpId + " is not defined.");

            return;
        }

        // The body the experiment ran at, not where the vessel is now (it can be finalized anywhere later)
        CelestialBody body = FlightGlobals.GetBodyByName(run.BodyName);

        if (body == null)
            body = vessel.mainBody;

        // Use the biome the experiment started in, and only when the experiment's biomeMask makes it relevant
        string biome = "";
        string displayBiome = "";

        if (ActiveExperiment.IsBiomeRelevant(run.ActiveExpId, run.ExpSit) && !string.IsNullOrEmpty(run.BiomeSit))
        {
            biome = run.BiomeSit;
            displayBiome = ScienceUtil.GetBiomedisplayName(body, biome);
        }

        ScienceSubject labSub = ResearchAndDevelopment.GetExperimentSubject(labExp, run.ExpSit, body, biome, displayBiome);

        labSub.title = biome != ""
            ? ScienceUtil.GenerateScienceSubjectTitle(labExp, run.ExpSit, body, biome, displayBiome)
            : ScienceUtil.GenerateScienceSubjectTitle(labExp, run.ExpSit, body);

        labSub.scienceCap = labExp.scienceCap * labSub.subjectValue;

        // Data amount like a stock experiment: baseValue * dataScale (R&D turns it into science points)
        float sciencePoints = labExp.baseValue * labExp.dataScale;

        ScienceData labData = new(sciencePoints, ActiveExperiment.XmitDataScalar(run.ActiveExpId), 0, labSub.id, labSub.title, false, part.flightID);

        // The experiment is done: remove it before showing anything, so it cannot be finalized twice
        string key = run.Key;

        // Microbe cultures: the total dose goes with the result
        if (key != null && Experiments.TryGetValue(run.ActiveExpId, out Experiment finished) && finished.RadiationDose && ExpStatuses.TryGetValue(key, out ExpStatus finishedStatus))
        {
            _doses[labData] = finishedStatus.Dose;
            Log.Info(string.Format(CultureInfo.InvariantCulture, "Skylab {0}: total dose {1:0.####} rad", run.ActiveExpId, finishedStatus.Dose));
        }

        RemoveStatus(key);
        _runningExperiments.Remove(run);

        StoredData.Add(labData);
        Log.Debug("Finalized: " + labSub.id + ", " + labData.dataAmount.ToString("0.##", CultureInfo.InvariantCulture) + " data");

        Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_238419", part.partInfo.title, labData.dataAmount, labSub.title));
        ExperimentFinished?.Invoke(run.ActiveExpId, body, run.ExpSit);
        ReviewDataItem(labData);
    }

    #endregion
}