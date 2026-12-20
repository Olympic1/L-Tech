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

using LtScience.Utilities;
using static LtScience.Addon;

namespace LtScience.Modules;

/// <summary>
/// Progress of an experiment in one Skylab part.
/// Saved as an ExpStatus node in the part module, so it survives saves and can be updated in the background while the vessel is unloaded.
/// </summary>
internal class ExpStatus
{
    internal const string EXPERIMENT_STATUS = "ExpStatus";
    internal bool active;
    internal string biome;
    internal string bodyName;

    // Radiation received so far in rad, for experiments that add it up (see Experiment.radiationDose)
    internal double dose;

    internal string expId;
    internal string key;
    internal double lastTimeUpdated;
    internal double processedResource;
    internal double reqAmount;
    internal string reqResource;
    internal ExperimentSituations vesselSit;

    public ExpStatus(string expId, string key, string bodyName, ExperimentSituations vesselSit, string biome, string reqResource, double reqAmount)
    {
        this.expId = expId;
        this.key = key;
        this.bodyName = bodyName;
        this.vesselSit = vesselSit;
        processedResource = 0;
        this.biome = biome;
        this.reqResource = reqResource;
        this.reqAmount = reqAmount;
        active = false;
        lastTimeUpdated = 0;
    }

    protected internal ExpStatus() // internal use only
    {
        expId = "";
        key = "";
        bodyName = "";
        reqResource = "";
        biome = "";
        processedResource = 0;
        active = false;
    }

    public string Key => key;

    /// <summary>
    /// Reads a saved status.
    /// With an <paramref name="instance"/> (loading a part), an active experiment also continues in that part; without one (background processing) it is only read.
    /// </summary>
    /// <param name="node"></param>
    /// <param name="instance"></param>
    public static ExpStatus Load(ConfigNode node, SkylabExperiment instance = null)
    {
        InitExperiments();
        var expStatus = new ExpStatus();

        node.TryGetValue("expId", ref expStatus.expId);
        node.TryGetValue("key", ref expStatus.key);
        node.TryGetValue("bodyName", ref expStatus.bodyName);
        node.TryGetEnum<ExperimentSituations>("vesselSit", ref expStatus.vesselSit, 0);
        node.TryGetValue("biome", ref expStatus.biome);
        node.TryGetValue("processedResource", ref expStatus.processedResource);
        node.TryGetValue("reqResource", ref expStatus.reqResource);
        node.TryGetValue("reqAmount", ref expStatus.reqAmount);
        node.TryGetValue("active", ref expStatus.active);
        node.TryGetValue("lastTimeUpdated", ref expStatus.lastTimeUpdated);
        node.TryGetValue("dose", ref expStatus.dose);

        // Restore from the saved values only: during OnLoad the vessel may not exist or be in place yet
        if (expStatus.active && instance != null)
        {
            if (experiments.ContainsKey(expStatus.expId))
                instance.RestoreActiveExperiment(expStatus);
            else
                Log.Warning("Saved experiment '" + expStatus.expId + "' is not defined (missing config?); it is ignored.");
        }

        return expStatus;
    }

    public void Save(ConfigNode node)
    {
        node.SetValue("expId", expId, true);
        node.SetValue("key", key, true);
        node.SetValue("bodyName", bodyName, true);
        node.SetValue("vesselSit", vesselSit.ToString(), true);
        node.SetValue("biome", biome, true);
        node.SetValue("processedResource", processedResource, true);
        node.SetValue("reqResource", reqResource, true);
        node.SetValue("reqAmount", reqAmount, true);
        node.SetValue("active", active, true);
        node.SetValue("lastTimeUpdated", lastTimeUpdated, true);
        node.SetValue("dose", dose, true);
    }
}