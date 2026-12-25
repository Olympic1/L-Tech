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
using System.Collections;
using KSP.Localization;
using LtScience.Utilities;
using LtScience.Utilities.Radiation;
using UnityEngine;
using static LtScience.Addon;

namespace LtScience.Modules.Skylab;

/// <remarks>
/// Running experiments, their resource and ElectricCharge use and the pauses
/// </remarks>
public partial class SkylabExperiment
{
    #region Progress

    /// <summary>
    /// Resource use for a time span, shared with the background processing in Addon.
    /// The speed setting and the KCT adjustment speed up (or slow down) the use, capped at what is still needed.
    /// With instant experiments everything still needed is asked for at once.
    /// </summary>
    /// <param name="experiment">The experiment</param>
    /// <param name="processedResource">The amount used so far</param>
    /// <param name="deltaTime">The time span in seconds</param>
    /// <returns>The amount to use now</returns>
    internal static double ResourceNeeded(Experiment experiment, double processedResource, double deltaTime)
    {
        double stillNeeded = experiment.ResourceAmtRequired - processedResource;
        LTech_1 settings = LTech_1.Current;

        if (settings is { instantExperiments: true })
            return Math.Max(0, stillNeeded);

        return Math.Max(0, Math.Min(deltaTime * UsePerSecond(experiment), stillNeeded));
    }

    /// <summary>
    /// Units of its resource an experiment uses per second, with the speed setting and the KCT adjustment
    /// </summary>
    /// <param name="experiment">The experiment</param>
    /// <returns>The units per second; infinity with instant experiments</returns>
    internal static double UsePerSecond(Experiment experiment)
    {
        LTech_1 settings = LTech_1.Current;

        if (settings is { instantExperiments: true })
            return double.PositiveInfinity;

        double speed = settings != null ? settings.experimentSpeed / 100.0 : 1.0;

        return experiment.ResourceUsageRate / Planetarium.fetch.fixedDeltaTime * speed * KCT_Interface.ResearchTimeAdjustment();
    }

    /// <summary>
    /// Advances a running experiment by the time since its last update: uses the resource, stores the progress, and stops time warp when it is done (if enabled).
    /// </summary>
    /// <param name="run">The running experiment</param>
    /// <param name="crewPaused">The crew requirements are not met (see CheckCrewPause)</param>
    private void Do_SlowUpdate(ActiveExperiment run, bool crewPaused)
    {
        if (vessel == null)
            return;

        double curTime = Planetarium.GetUniversalTime();
        double delta = curTime - run.LastUpdateTime;
        run.LastUpdateTime = curTime;
        bool catchingUp = run.CatchingUp;
        run.CatchingUp = false;

        string key = run.Key;

        if (key == null || !ExpStatuses.TryGetValue(key, out ExpStatus status) || !Experiments.TryGetValue(run.ActiveExpId, out Experiment experiment))
        {
            Log.Error("Active experiment " + run.ActiveExpId + " has no status (key: " + key + "); it is stopped.");
            _runningExperiments.Remove(run);

            return;
        }

        // Microbe cultures keep receiving radiation while they are aboard, also while the experiment is paused
        if (experiment.RadiationDose && delta > 0)
            status.Dose += RadiationModel.Measure(vessel).Dose * delta / 3600;

        // The experiment only progresses while the vessel stays in the situation (and biome, when relevant) it started in
        // InSpace low and high count as one (see SituationAsStarted)
        ExperimentSituations curSit = ActiveExperiment.SituationAsStarted(run.ActiveExpId, ScienceUtil.GetExperimentSituation(vessel), run.ExpSit);
        ActiveExperiment curExp = new(run.ActiveExpId, vessel.mainBody.bodyName, curSit, Utils.CurrentBiome(vessel));

        if (curExp.Key == key)
        {
            run.PausedMsgShown = false;

            // The crew must stay aboard for the whole experiment, not only at the start
            if (crewPaused)
            {
                run.StarvedResource = null;
                run.PauseReason = Localizer.Format("#autoLOC_LTech_Skylab_014");
            }
            else
            {
                double amtNeeded = ResourceNeeded(experiment, status.ProcessedResource, delta);

                if (amtNeeded > 0)
                {
                    // ElectricCharge next to the resource, in step with the progress
                    double ecNeeded = experiment.EcRequired > 0 && experiment.NeededResourceName != Utils.EC ? experiment.EcRequired * amtNeeded / experiment.ResourceAmtRequired : 0;
                    // While the vessel was away, its solar panels and generators worked too; two running experiments share that
                    double ecProduced = ecNeeded > 0 && catchingUp ? BackgroundPower.ProductionRate(vessel) * delta / _runningExperiments.Count : 0;
                    double ecAvailable = ecNeeded > 0 ? part.ResourceAvailable(Utils.EC) + ecProduced : 0;

                    // Not enough for the whole step (a long step in time warp): progress as far as the charge goes, so it is used up to the last bit
                    if (ecNeeded > 0 && ecAvailable < ecNeeded && ecAvailable > MinCharge)
                    {
                        amtNeeded *= ecAvailable / ecNeeded;
                        ecNeeded = ecAvailable;
                    }

                    if (ecNeeded > 0 && ecAvailable < ecNeeded)
                    {
                        CheckResourcePause(run, Utils.EC, true);
                    }
                    else
                    {
                        double taken = part.TakeResource(experiment.NeededResourceName, amtNeeded);

                        if (ecNeeded > 0 && taken > 0)
                            part.TakeResource(Utils.EC, Math.Max(0, ecNeeded * taken / amtNeeded - ecProduced));

                        status.ProcessedResource += taken;
                        CheckResourcePause(run, experiment.NeededResourceName, taken < amtNeeded * 0.01);
                    }
                }
            }

            if (status.ProcessedResource >= experiment.ResourceAmtRequired && ExitWarpWhenDone && TimeWarp.CurrentRateIndex > 0 && !_cancellingWarp)
                StartCoroutine(CancelWarp());
        }
        else
        {
            if (!run.PausedMsgShown)
            {
                Log.Debug(run.ActiveExpId + " paused: the vessel left the situation it started in (" + key + "), now " + curExp.Key);
                Say(Localizer.Format("#autoLOC_LTech_Experiment_008"));
                run.PausedMsgShown = true;
                run.StarvedResource = null;
                run.PauseReason = Localizer.Format("#autoLOC_LTech_Skylab_012");
            }
        }

        // Also while paused, so the background processing does not count the paused time later
        status.LastTimeUpdated = curTime;
        SkylabAlarm.Update(status, experiment, vessel);
    }

    /// <summary>
    /// Shows (once) that the experiment waits for a resource, and that it goes on when the resource is back
    /// </summary>
    /// <param name="run">The running experiment</param>
    /// <param name="resource">The experiment's own resource or ElectricCharge</param>
    /// <param name="starved">Almost nothing of the requested resource was received</param>
    private void CheckResourcePause(ActiveExperiment run, string resource, bool starved)
    {
        if (starved)
        {
            if (run.StarvedResource == resource)
                return;

            run.StarvedResource = resource;
            run.PauseReason = Localizer.Format("#autoLOC_LTech_Skylab_013", Utils.ResourceDisplayName(resource));
            Log.Debug(run.ActiveExpId + " paused: no " + resource + " available");
            Say(Localizer.Format("#autoLOC_LTech_Experiment_009", Utils.ResourceDisplayName(resource)));
        }
        else if (run.StarvedResource != null || run.PauseReason != null)
        {
            if (run.StarvedResource != null)
            {
                Log.Debug(run.ActiveExpId + " continues: " + run.StarvedResource + " available again");
                Say(Localizer.Format("#autoLOC_LTech_Experiment_010", Utils.ResourceDisplayName(run.StarvedResource)));
            }

            run.StarvedResource = null;
            run.PauseReason = null;
        }
    }

    /// <summary>
    /// The running experiments pause while the crew requirements are not met (a Kerbal went on EVA or moved); says so once for the lab
    /// </summary>
    /// <returns>True while paused</returns>
    private bool CheckCrewPause()
    {
        if (!LabReady())
        {
            if (!_crewPaused)
            {
                _crewPaused = true;
                string status = _skylabCoreModule != null ? _skylabCoreModule.status : Localizer.Format("#autoLOC_LTech_Util_001");
                Log.Debug("Skylab experiments paused: crew requirements not met (" + status + ")");
                Say(Localizer.Format("#autoLOC_LTech_Experiment_011", status));
            }

            return true;
        }

        if (_crewPaused)
        {
            _crewPaused = false;
            Log.Debug("Skylab experiments continue: crew requirements met again");
            Say(Localizer.Format("#autoLOC_LTech_Experiment_012"));
        }

        return false;
    }

    /// <summary>
    /// The toggle in the Skylab window wins; until it is opened, the game setting is used
    /// </summary>
    private static bool ExitWarpWhenDone => Settings.ExitWarpWhenDone;

    /// <summary>
    /// Lowers time warp one step at a time, so the vessel is not damaged by a sudden drop
    /// </summary>
    /// <returns>The coroutine</returns>
    private IEnumerator CancelWarp()
    {
        _cancellingWarp = true;
        TimeWarp w = TimeWarp.fetch;
        TimeWarp.fetch.CancelAutoWarp();

        Log.Debug("Experiment completed: stopping time warp");

        while (w.current_rate_index > 0)
        {
            TimeWarp.SetRate(w.current_rate_index - 1, true);
            yield return new WaitForSecondsRealtime(0.25f);
        }

        _cancellingWarp = false;
    }

    #endregion
}