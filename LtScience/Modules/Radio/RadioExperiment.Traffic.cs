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

using System.Linq;
using CommNet;
using KSP.Localization;
using LtScience.Utilities;

namespace LtScience.Modules.Radio;

/// <remarks>
/// Radio traffic, listening to the vessels and ground stations around
/// </remarks>
public partial class RadioExperiment
{
    #region Radio traffic

    /// <summary>
    /// Starts listening to the radio traffic; the data grows with the vessels and ground stations heard
    /// </summary>
    private void StartTraffic()
    {
        if (!CanStart())
            return;

        ScienceExperiment exp = ResearchAndDevelopment.GetExperiment(trafficExperimentID);

        if (exp == null)
        {
            Log.Error("RadioExperiment: experiment " + trafficExperimentID + " is not defined.");
            return;
        }

        ExperimentSituations situation = ScienceUtil.GetExperimentSituation(vessel);

        if (!exp.IsAvailableWhile(situation, vessel.mainBody))
        {
            Message(Localizer.Format("#autoLOC_LTech_Experiment_007", situation.displayDescription()));
            return;
        }

        BeginScan(RadioScanKind.Traffic, vessel.mainBody, situation, string.Empty, Duration(vessel.altitude), vessel.mainBody.displayName);
    }

    /// <summary>
    /// Other vessels in the sphere of influence of <paramref name="body"/> that transmit (with CommNet: only those with a connection). Your own vessel does not count.
    /// </summary>
    /// <param name="body">The body the vessel is at</param>
    /// <returns>The number of vessels</returns>
    private int CountVessels(CelestialBody body)
    {
        bool commNet = CommNetScenario.CommNetEnabled;
        int count = 0;

        foreach (Vessel v in FlightGlobals.Vessels)
        {
            if (v == null || v == vessel || v.mainBody != body)
                continue;

            switch (v.vesselType)
            {
                case VesselType.Debris:
                case VesselType.SpaceObject:
                case VesselType.Unknown:
                case VesselType.Flag:
                case VesselType.EVA:
                case VesselType.DeployedSciencePart:
                case VesselType.DroppedPart:
                    continue;
            }

            if (commNet && (v.connection == null || !v.connection.CanComm))
                continue;

            count++;
        }

        return count;
    }

    /// <summary>
    /// The CommNet ground stations on <paramref name="body"/> this vessel has a link with right now: in range and in sight, not behind the planet.
    /// Which stations exist depends on the extra ground stations setting.
    /// </summary>
    /// <param name="body">The body the vessel is at</param>
    /// <returns>The number of ground stations</returns>
    private int CountGroundStations(CelestialBody body)
    {
        // A CommNode holds its links, keyed by the node at the other end
        CommNode own = vessel.connection == null ? null : vessel.connection.Comm;

        if (own == null)
            return 0;

        return own.Keys.Count(node => node != null && node.isHome && Vector3d.Distance(node.position, body.position) < body.Radius * 1.1);
    }

    #endregion
}