using UnityEngine;

namespace LtScience.Modules.Skylab;

/// <summary>
/// Removes the alarms of experiments that are lost with their Skylab: the vessel is recovered or terminated, or the part is destroyed.
/// Runs the whole game, as vessels can also be terminated in the Tracking Station.
/// </summary>
[KSPAddon(KSPAddon.Startup.MainMenu, true)]
internal class SkylabAlarmCleaner : MonoBehaviour
{
    /// <summary>
    /// Hooks up the events
    /// </summary>
    internal void Start()
    {
        DontDestroyOnLoad(gameObject);
        GameEvents.onVesselRecovered.Add(OnVesselRecovered);
        GameEvents.onVesselTerminated.Add(RemoveAlarms);
        GameEvents.onPartDie.Add(OnPartDie);
    }

    /// <summary>
    /// Unhooks the events
    /// </summary>
    internal void OnDestroy()
    {
        GameEvents.onVesselRecovered.Remove(OnVesselRecovered);
        GameEvents.onVesselTerminated.Remove(RemoveAlarms);
        GameEvents.onPartDie.Remove(OnPartDie);
    }

    /// <summary>
    /// A vessel was recovered
    /// </summary>
    private void OnVesselRecovered(ProtoVessel protoVessel, bool quick)
    {
        RemoveAlarms(protoVessel);
    }

    /// <summary>
    /// Removes the alarms of all Skylabs on a saved vessel
    /// </summary>
    private void RemoveAlarms(ProtoVessel protoVessel)
    {
        if (protoVessel == null)
            return;

        foreach (ProtoPartSnapshot pps in protoVessel.protoPartSnapshots)
        {
            ProtoPartModuleSnapshot module = pps.FindModule(nameof(SkylabExperiment));

            if (module == null)
                continue;

            foreach (ConfigNode node in module.moduleValues.GetNodes(ExpStatus.EXPERIMENT_STATUS))
                SkylabAlarm.Remove(ExpStatus.Load(node));
        }
    }

    /// <summary>
    /// A part of a loaded vessel was destroyed
    /// </summary>
    private void OnPartDie(Part part)
    {
        SkylabExperiment skylab = part == null ? null : part.FindModuleImplementing<SkylabExperiment>();

        if (skylab == null)
            return;

        foreach (ExpStatus status in skylab.expStatuses.Values)
            SkylabAlarm.Remove(status);
    }
}
