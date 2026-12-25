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

namespace LtScience.Modules.Skylab;

/// <summary>
/// Progress of an experiment in one Skylab part.
/// Saved as an ExpStatus node in the part module, so it survives saves and can be updated in the background while the vessel is unloaded.
/// </summary>
internal class ExpStatus
{
    // Name of the status node, and of the values in it
    internal const string StatusNode = "ExpStatus";
    private const string ExpIdValue = "expId";
    private const string KeyValue = "key";
    private const string BodyNameValue = "bodyName";
    private const string VesselSitValue = "vesselSit";
    private const string BiomeValue = "biome";
    private const string ProcessedResourceValue = "processedResource";
    private const string ReqResourceValue = "reqResource";
    private const string ReqAmountValue = "reqAmount";
    private const string ActiveValue = "active";
    private const string LastTimeUpdatedValue = "lastTimeUpdated";
    private const string DoseValue = "dose";
    private const string AlarmIdValue = "alarmId";

    /// <summary>
    /// The experiment runs (it can be paused)
    /// </summary>
    internal bool Active;

    /// <summary>
    /// Its alarm in the stock alarm clock (see SkylabAlarm), or 0 without one
    /// </summary>
    internal uint AlarmId;

    /// <summary>
    /// The biome it was started in
    /// </summary>
    internal string Biome;

    /// <summary>
    /// The internal name of the body it was started at
    /// </summary>
    internal string BodyName;

    /// <summary>
    /// Radiation received so far in rad, for experiments that add it up (see Experiment.RadiationDose)
    /// </summary>
    internal double Dose;

    /// <summary>
    /// The experiment id
    /// </summary>
    internal string ExpId;

    /// <summary>
    /// Identifies the experiment and where it runs (see ActiveExperiment.Key)
    /// </summary>
    internal string Key;

    /// <summary>
    /// Universal time of the last update, in flight or in the background
    /// </summary>
    internal double LastTimeUpdated;

    /// <summary>
    /// The amount of its resource used so far: this is the progress
    /// </summary>
    internal double ProcessedResource;

    /// <summary>
    /// The amount of its resource it needs
    /// </summary>
    internal double ReqAmount;

    /// <summary>
    /// The resource it uses
    /// </summary>
    internal string ReqResource;

    /// <summary>
    /// The situation it was started in
    /// </summary>
    internal ExperimentSituations VesselSit;

    /// <summary>
    /// The progress of a new experiment: nothing used yet
    /// </summary>
    /// <param name="expId">The experiment id</param>
    /// <param name="key">The key of the experiment (see ActiveExperiment.Key)</param>
    /// <param name="bodyName">The internal name of the body</param>
    /// <param name="vesselSit">The situation it was started in</param>
    /// <param name="biome">The biome it was started in</param>
    /// <param name="reqResource">The resource it uses</param>
    /// <param name="reqAmount">The amount it needs</param>
    public ExpStatus(string expId, string key, string bodyName, ExperimentSituations vesselSit, string biome, string reqResource, double reqAmount)
    {
        this.ExpId = expId;
        this.Key = key;
        this.BodyName = bodyName;
        this.VesselSit = vesselSit;
        ProcessedResource = 0;
        this.Biome = biome;
        this.ReqResource = reqResource;
        this.ReqAmount = reqAmount;
        Active = false;
        LastTimeUpdated = 0;
    }

    /// <summary>
    /// An empty progress, for Load to fill in
    /// </summary>
    private ExpStatus()
    {
        ExpId = "";
        Key = "";
        BodyName = "";
        ReqResource = "";
        Biome = "";
        ProcessedResource = 0;
        Active = false;
    }

    /// <summary>
    /// Reads a saved status.
    /// With an <paramref name="instance"/> (loading a part), an active experiment also continues in that part; without one (background processing) it is only read.
    /// </summary>
    /// <param name="node">The saved status node</param>
    /// <param name="instance">The part module that loads it, or null</param>
    /// <returns>The progress</returns>
    public static ExpStatus Load(ConfigNode node, SkylabExperiment instance = null)
    {
        InitExperiments();
        ExpStatus expStatus = new();

        node.TryGetValue(ExpIdValue, ref expStatus.ExpId);
        node.TryGetValue(KeyValue, ref expStatus.Key);
        node.TryGetValue(BodyNameValue, ref expStatus.BodyName);
        node.TryGetEnum<ExperimentSituations>(VesselSitValue, ref expStatus.VesselSit, 0);
        node.TryGetValue(BiomeValue, ref expStatus.Biome);
        node.TryGetValue(ProcessedResourceValue, ref expStatus.ProcessedResource);
        node.TryGetValue(ReqResourceValue, ref expStatus.ReqResource);
        node.TryGetValue(ReqAmountValue, ref expStatus.ReqAmount);
        node.TryGetValue(ActiveValue, ref expStatus.Active);
        node.TryGetValue(LastTimeUpdatedValue, ref expStatus.LastTimeUpdated);
        node.TryGetValue(DoseValue, ref expStatus.Dose);
        node.TryGetValue(AlarmIdValue, ref expStatus.AlarmId);

        // Restore from the saved values only: during OnLoad the vessel may not exist or be in place yet
        if (expStatus.Active && instance != null)
        {
            if (Experiments.ContainsKey(expStatus.ExpId))
                instance.RestoreActiveExperiment(expStatus);
            else
                Log.Warning("Saved experiment '" + expStatus.ExpId + "' is not defined (missing config?); it is ignored.");
        }

        return expStatus;
    }

    /// <summary>
    /// Saves the progress
    /// </summary>
    /// <param name="node">The status node</param>
    public void Save(ConfigNode node)
    {
        node.SetValue(ExpIdValue, ExpId, true);
        node.SetValue(KeyValue, Key, true);
        node.SetValue(BodyNameValue, BodyName, true);
        node.SetValue(VesselSitValue, VesselSit.ToString(), true);
        node.SetValue(BiomeValue, Biome, true);
        node.SetValue(ProcessedResourceValue, ProcessedResource, true);
        node.SetValue(ReqResourceValue, ReqResource, true);
        node.SetValue(ReqAmountValue, ReqAmount, true);
        node.SetValue(ActiveValue, Active, true);
        node.SetValue(LastTimeUpdatedValue, LastTimeUpdated, true);
        node.SetValue(DoseValue, Dose, true);
        node.SetValue(AlarmIdValue, AlarmId, true);
    }
}