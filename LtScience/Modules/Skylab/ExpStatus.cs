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
    internal const string EXPERIMENT_STATUS = "ExpStatus";
    private const string EXP_ID = "expId";
    private const string KEY = "key";
    private const string BODY_NAME = "bodyName";
    private const string VESSEL_SIT = "vesselSit";
    private const string BIOME = "biome";
    private const string PROCESSED_RESOURCE = "processedResource";
    private const string REQ_RESOURCE = "reqResource";
    private const string REQ_AMOUNT = "reqAmount";
    private const string ACTIVE = "active";
    private const string LAST_TIME_UPDATED = "lastTimeUpdated";
    private const string DOSE = "dose";
    private const string ALARM_ID = "alarmId";

    /// <summary>
    /// The experiment runs (it can be paused)
    /// </summary>
    internal bool active;

    /// <summary>
    /// Its alarm in the stock alarm clock (see SkylabAlarm), or 0 without one
    /// </summary>
    internal uint alarmId;

    /// <summary>
    /// The biome it was started in
    /// </summary>
    internal string biome;

    /// <summary>
    /// The internal name of the body it was started at
    /// </summary>
    internal string bodyName;

    /// <summary>
    /// Radiation received so far in rad, for experiments that add it up (see Experiment.radiationDose)
    /// </summary>
    internal double dose;

    /// <summary>
    /// The experiment id
    /// </summary>
    internal string expId;

    /// <summary>
    /// Identifies the experiment and where it runs (see ActiveExperiment.Key)
    /// </summary>
    internal string key;

    /// <summary>
    /// Universal time of the last update, in flight or in the background
    /// </summary>
    internal double lastTimeUpdated;

    /// <summary>
    /// The amount of its resource used so far: this is the progress
    /// </summary>
    internal double processedResource;

    /// <summary>
    /// The amount of its resource it needs
    /// </summary>
    internal double reqAmount;

    /// <summary>
    /// The resource it uses
    /// </summary>
    internal string reqResource;

    /// <summary>
    /// The situation it was started in
    /// </summary>
    internal ExperimentSituations vesselSit;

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

    /// <summary>
    /// An empty progress, for Load to fill in
    /// </summary>
    private ExpStatus()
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
    /// <param name="node">The saved status node</param>
    /// <param name="instance">The part module that loads it, or null</param>
    /// <returns>The progress</returns>
    public static ExpStatus Load(ConfigNode node, SkylabExperiment instance = null)
    {
        InitExperiments();
        ExpStatus expStatus = new();

        node.TryGetValue(EXP_ID, ref expStatus.expId);
        node.TryGetValue(KEY, ref expStatus.key);
        node.TryGetValue(BODY_NAME, ref expStatus.bodyName);
        node.TryGetEnum<ExperimentSituations>(VESSEL_SIT, ref expStatus.vesselSit, 0);
        node.TryGetValue(BIOME, ref expStatus.biome);
        node.TryGetValue(PROCESSED_RESOURCE, ref expStatus.processedResource);
        node.TryGetValue(REQ_RESOURCE, ref expStatus.reqResource);
        node.TryGetValue(REQ_AMOUNT, ref expStatus.reqAmount);
        node.TryGetValue(ACTIVE, ref expStatus.active);
        node.TryGetValue(LAST_TIME_UPDATED, ref expStatus.lastTimeUpdated);
        node.TryGetValue(DOSE, ref expStatus.dose);
        node.TryGetValue(ALARM_ID, ref expStatus.alarmId);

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

    /// <summary>
    /// Saves the progress
    /// </summary>
    /// <param name="node">The status node</param>
    public void Save(ConfigNode node)
    {
        node.SetValue(EXP_ID, expId, true);
        node.SetValue(KEY, key, true);
        node.SetValue(BODY_NAME, bodyName, true);
        node.SetValue(VESSEL_SIT, vesselSit.ToString(), true);
        node.SetValue(BIOME, biome, true);
        node.SetValue(PROCESSED_RESOURCE, processedResource, true);
        node.SetValue(REQ_RESOURCE, reqResource, true);
        node.SetValue(REQ_AMOUNT, reqAmount, true);
        node.SetValue(ACTIVE, active, true);
        node.SetValue(LAST_TIME_UPDATED, lastTimeUpdated, true);
        node.SetValue(DOSE, dose, true);
        node.SetValue(ALARM_ID, alarmId, true);
    }
}