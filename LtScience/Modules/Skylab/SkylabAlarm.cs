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
using KSP.Localization;
using LtScience.Utilities;

namespace LtScience.Modules.Skylab;

/// <summary>
/// The alarm of a long Skylab experiment in the stock alarm clock, at the time the experiment is expected to be completed.
/// It moves along when the experiment pauses or its speed changes. Its id is saved with the progress of the experiment.
/// </summary>
internal static class SkylabAlarm
{
    /// <summary>
    /// Only experiments that take at least this long get an alarm: a Kerbin day, in seconds (also in the tooltips of the setting)
    /// </summary>
    private const double LongExperiment = 6 * 3600;

    /// <summary>
    /// The alarm is only moved when it is off by more than this many seconds
    /// </summary>
    private const double MaxDrift = 1;

    /// <summary>
    /// Adds the alarm of a running experiment, moves it to the expected end, or removes it when the setting is off.
    /// An alarm that the player deleted does not come back, unless the setting is switched off and on again.
    /// </summary>
    /// <param name="status">The progress of the experiment</param>
    /// <param name="experiment">The experiment</param>
    /// <param name="vessel">The vessel with the Skylab</param>
    internal static void Update(ExpStatus status, Experiment experiment, Vessel vessel)
    {
        if (AlarmClockScenario.Instance == null)
            return;

        if (!Settings.AlarmForLongExperiments)
        {
            Remove(status);
            return;
        }

        double usePerSecond = SkylabExperiment.UsePerSecond(experiment);

        if (usePerSecond <= 0)
            return;

        double stillNeeded = Math.Max(0, experiment.ResourceAmtRequired - status.ProcessedResource);
        double end = Planetarium.GetUniversalTime() + stillNeeded / usePerSecond;

        if (status.AlarmId == 0)
        {
            if (stillNeeded > 0 && experiment.ResourceAmtRequired / usePerSecond >= LongExperiment)
                Add(status, experiment, vessel, end);

            return;
        }

        if (!AlarmClockScenario.TryGetAlarm(status.AlarmId, out AlarmTypeBase alarm) || alarm.Triggered)
            return;

        // The Skylab can be on another vessel after docking or undocking
        alarm.vesselId = vessel.persistentId;

        // The alarm clock notices a new time by itself
        if (Math.Abs(alarm.ut - end) > MaxDrift)
            alarm.ut = end;
    }

    /// <summary>
    /// Removes the alarm of an experiment that stops, unless it already went off
    /// </summary>
    /// <param name="status">The progress of the experiment</param>
    internal static void Remove(ExpStatus status)
    {
        if (status.AlarmId == 0 || AlarmClockScenario.Instance == null)
            return;

        if (AlarmClockScenario.TryGetAlarm(status.AlarmId, out AlarmTypeBase alarm) && !alarm.Triggered)
            AlarmClockScenario.DeleteAlarm(alarm);

        status.AlarmId = 0;
    }

    /// <summary>
    /// Adds a stock alarm that stops time warp, shows a message and removes itself afterward
    /// </summary>
    /// <param name="status">The progress of the experiment; gets the id of the alarm</param>
    /// <param name="experiment">The experiment</param>
    /// <param name="vessel">The vessel with the Skylab</param>
    /// <param name="end">The universal time the alarm goes off</param>
    private static void Add(ExpStatus status, Experiment experiment, Vessel vessel, double end)
    {
        AlarmTypeRaw alarm = new()
        {
            title = Localizer.Format("#autoLOC_LTech_Alarm_001", experiment.Label),
            description = Localizer.Format("#autoLOC_LTech_Alarm_002", experiment.Label, vessel.GetDisplayName()),
            ut = end,
            vesselId = vessel.persistentId,
            linkToVessel = true,
            actions =
            {
                warp = AlarmActions.WarpEnum.KillWarp,
                message = AlarmActions.MessageEnum.Yes,
                playSound = true,
                deleteWhenDone = true
            }
        };

        if (!AlarmClockScenario.AddAlarm(alarm))
            return;

        status.AlarmId = alarm.Id;
        Log.Debug("Alarm added for " + status.ExpId + " on " + vessel.vesselName);
    }
}