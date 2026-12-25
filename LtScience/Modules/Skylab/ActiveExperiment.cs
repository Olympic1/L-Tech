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

using static LtScience.Addon;

namespace LtScience.Modules.Skylab;

/// <summary>
/// An experiment that is running in a Skylab, with the body, situation and biome it was started in.
/// Its Key identifies the matching ExpStatus.
/// </summary>
internal class ActiveExperiment
{
    /// <summary>
    /// The experiment id
    /// </summary>
    internal readonly string ActiveExpId;

    /// <summary>
    /// The biome it was started in
    /// </summary>
    internal readonly string BiomeSit;

    /// <summary>
    /// The internal name of the body it was started at
    /// </summary>
    internal readonly string BodyName;

    /// <summary>
    /// The situation it was started in
    /// </summary>
    internal readonly ExperimentSituations ExpSit;

    /// <summary>
    /// Why it does not progress (shown in the Skylab window and part menu), or null while it runs.
    /// Like the fields below only used in a loaded Skylab and not saved; the progress is in ExpStatus.
    /// </summary>
    internal string PauseReason;

    /// <summary>
    /// The resource it waits for (its own or ElectricCharge), or null; the messages are shown once per pause
    /// </summary>
    internal string StarvedResource;

    /// <summary>
    /// The "situation changed" message was shown; once per pause
    /// </summary>
    internal bool PausedMsgShown;

    /// <summary>
    /// Universal time of its last update
    /// </summary>
    internal double LastUpdateTime;

    /// <summary>
    /// Loaded with the vessel: its first update catches up the time it was away
    /// </summary>
    internal bool CatchingUp;

    /// <summary>
    /// A running experiment, started at this body, in this situation and biome
    /// </summary>
    /// <param name="expId">The experiment id</param>
    /// <param name="bodyName">The internal name of the body</param>
    /// <param name="sit">The situation</param>
    /// <param name="biomeSit">The biome</param>
    internal ActiveExperiment(string expId, string bodyName, ExperimentSituations sit, string biomeSit)
    {
        ActiveExpId = expId;
        this.BodyName = bodyName;
        ExpSit = sit;
        this.BiomeSit = biomeSit;
    }

    /// <summary>
    /// Identifies this experiment and where it runs (see KeyUnpacked); null when it cannot run there
    /// </summary>
    public string Key => KeyUnpacked(ActiveExpId);

    /// <summary>
    /// Share of the science value a transmission gives: the experiment's own, else the stock default
    /// </summary>
    /// <param name="expId">The experiment id</param>
    /// <returns>The share, 0 to 1</returns>
    internal static float XmitDataScalar(string expId)
    {
        return Experiments.TryGetValue(expId, out Experiment e) && e.XmitDataScalar > 0 ? e.XmitDataScalar : 0.5f;
    }

    /// <summary>
    /// Identifies where an experiment runs: experiment, body, situation and (only when the experiment's biomeMask makes the biome relevant in this situation) biome.
    /// Returns null when the experiment cannot run in this situation at all.
    /// </summary>
    /// <param name="expId">The experiment id</param>
    /// <returns>The key, or null</returns>
    public string KeyUnpacked(string expId)
    {
        InitExperiments();

        if (!Experiments.TryGetValue(expId, out Experiment e))
            return null;

        string sit = "";

        if (e.SituationMask > 0)
        {
            if ((e.SituationMask & (uint)ExpSit) == 0)
                return null;

            sit = ExpSit.ToString();
        }

        string biome = IsBiomeRelevant(expId, ExpSit) ? BiomeSit ?? "" : "";

        return expId + ":" + BodyName + ":" + sit + ":" + biome;
    }

    /// <summary>
    /// True for in space low and in space high
    /// </summary>
    /// <param name="sit">A situation</param>
    /// <returns>True in space</returns>
    internal static bool IsSpace(ExperimentSituations sit)
    {
        return sit is ExperimentSituations.InSpaceLow or ExperimentSituations.InSpaceHigh;
    }

    /// <summary>
    /// The situation to compare with the one experiment <paramref name="expId"/> started in. In space low and high count as one,
    /// so crossing that boundary (an elliptical orbit, on the way out) does not pause it; it keeps the situation it started in.
    /// Only when the experiment may also run in the current situation.
    /// </summary>
    /// <param name="expId">The experiment id</param>
    /// <param name="current">The vessel's situation now</param>
    /// <param name="started">The situation the experiment started in</param>
    /// <returns>The situation the experiment counts as running in</returns>
    internal static ExperimentSituations SituationAsStarted(string expId, ExperimentSituations current, ExperimentSituations started)
    {
        if (current == started || !IsSpace(current) || !IsSpace(started))
            return current;

        InitExperiments();

        if (!Experiments.TryGetValue(expId, out Experiment e) || (e.SituationMask > 0 && (e.SituationMask & (uint)current) == 0))
            return current;

        return started;
    }

    /// <summary>
    /// Whether the biome matters for this experiment in this situation
    /// </summary>
    /// <param name="expId">The experiment id</param>
    /// <param name="sit">The situation</param>
    /// <returns>True when each biome has its own result</returns>
    internal static bool IsBiomeRelevant(string expId, ExperimentSituations sit)
    {
        return Experiments.TryGetValue(expId, out Experiment e) && (e.BiomeMask & (uint)sit) != 0;
    }
}