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

namespace LtScience.Modules;

/// <summary>
/// The experiment that is running in a Skylab, with the body, situation and biome it was started in.
/// Its Key identifies the matching ExpStatus.
/// </summary>
internal class ActiveExperiment
{
    internal string activeExpid;
    internal string biomeSit;
    internal string bodyName;
    internal ExperimentSituations expSit;

    internal ActiveExperiment(string expId, string bodyName, ExperimentSituations sit, string biomeSit)
    {
        activeExpid = expId;
        this.bodyName = bodyName;
        expSit = sit;
        this.biomeSit = biomeSit;
    }

    public string Key => KeyUnpacked(activeExpid);

    /// <summary>
    /// Share of the science value a transmission gives: the experiment's own, else the stock default
    /// </summary>
    /// <param name="expId"></param>
    /// <returns></returns>
    internal static float XmitDataScalar(string expId)
    {
        return experiments.TryGetValue(expId, out Experiment e) && e.xmitDataScalar > 0 ? e.xmitDataScalar : 0.5f;
    }

    /// <summary>
    /// Identifies where an experiment runs: experiment, body, situation and (only when the experiment's biomeMask makes the biome relevant in this situation) biome.
    /// Returns null when the experiment cannot run in this situation at all.
    /// </summary>
    /// <param name="expid"></param>
    public string KeyUnpacked(string expid)
    {
        InitExperiments();

        if (!experiments.TryGetValue(expid, out Experiment e))
            return null;

        var sit = "";

        if (e.situationMask > 0)
        {
            if ((e.situationMask & (uint)expSit) == 0)
                return null;

            sit = expSit.ToString();
        }

        string biome = IsBiomeRelevant(expid, expSit) ? biomeSit ?? "" : "";

        return expid + ":" + bodyName + ":" + sit + ":" + biome;
    }

    internal static bool IsBiomeRelevant(string expid, ExperimentSituations sit)
    {
        return experiments.TryGetValue(expid, out Experiment e) && (e.biomeMask & (uint)sit) != 0;
    }
}
