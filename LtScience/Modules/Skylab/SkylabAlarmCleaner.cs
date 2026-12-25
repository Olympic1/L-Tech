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
    /// <param name="protoVessel">The recovered vessel</param>
    /// <param name="quick">Passed on by the game event (not used)</param>
    private void OnVesselRecovered(ProtoVessel protoVessel, bool quick)
    {
        RemoveAlarms(protoVessel);
    }

    /// <summary>
    /// Removes the alarms of all Skylabs on a saved vessel
    /// </summary>
    /// <param name="protoVessel">The saved vessel</param>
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
    /// <param name="part">The destroyed part</param>
    private void OnPartDie(Part part)
    {
        SkylabExperiment skylab = part == null ? null : part.FindModuleImplementing<SkylabExperiment>();

        if (skylab == null)
            return;

        foreach (ExpStatus status in skylab.expStatuses.Values)
            SkylabAlarm.Remove(status);
    }
}