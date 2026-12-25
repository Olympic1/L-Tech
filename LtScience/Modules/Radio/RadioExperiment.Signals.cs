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
using System.Globalization;
using KSP.Localization;
using LtScience.Utilities;

namespace LtScience.Modules.Radio;

/// <remarks>
/// The signal search for the nearest anomaly
/// </remarks>
public partial class RadioExperiment
{
    #region Signal search

    /// <summary>
    /// Listens for the nearest anomaly on this body within range: signal strength and a rough distance, no direction (a radio cannot point;
    /// finding it is up to the player, by moving and listening again). No science by itself.
    /// </summary>
    private void SearchSignals()
    {
        if (!IsDeployed())
        {
            Message(Localizer.Format("#autoLOC_LTech_Radio_NotDeployed"));
            return;
        }

        if (part.TakeResource(Utils.EC, signalSearchCost) < signalSearchCost * 0.99)
        {
            Message(Localizer.Format("#autoLOC_LTech_Radio_NoPower"));
            return;
        }

        Vector3d here = vessel.GetWorldPos3D();
        PQSSurfaceObject nearest = null;
        double distance = double.PositiveInfinity;
        PQSSurfaceObject[] anomalies = vessel.mainBody.pqsSurfaceObjects;

        if (anomalies != null)
        {
            foreach (PQSSurfaceObject anomaly in anomalies)
            {
                if (anomaly == null)
                    continue;

                double d = Vector3d.Distance(anomaly.transform.position, here);

                if (d < distance)
                {
                    distance = d;
                    nearest = anomaly;
                }
            }
        }

        if (nearest == null || distance > signalRange)
        {
            Message(Localizer.Format("#autoLOC_LTech_Radio_Noise", (signalRange / 1000).ToString("0", CultureInfo.CurrentCulture)));
            return;
        }

        // The internal name, for photo experiments (photo-<body>-<name>)
        Log.Debug("Signal from anomaly: " + vessel.mainBody.name + "-" + nearest.SurfaceObjectName);

        string strength = Localizer.Format(distance < signalRange * 0.1 ? "#autoLOC_LTech_Radio_Strong" : distance < signalRange * 0.5 ? "#autoLOC_LTech_Radio_Weak" : "#autoLOC_LTech_Radio_Faint");

        Message(Localizer.Format("#autoLOC_LTech_Radio_SignalFound", strength, RoughDistance(distance)));
    }

    /// <summary>
    /// "about 350 m", "7.8 km", "42 km", "120 km": two significant digits at most
    /// </summary>
    /// <param name="metres">The distance in m</param>
    /// <returns>The rounded distance with its unit, in the player's culture</returns>
    private static string RoughDistance(double metres)
    {
        if (metres < 1000)
            return Localizer.Format("#autoLOC_LTech_Radio_M", (Math.Round(metres / 50) * 50).ToString("0", CultureInfo.CurrentCulture));

        double km = metres / 1000;

        if (km < 10)
            return Localizer.Format("#autoLOC_LTech_Radio_Km", km.ToString("0.#", CultureInfo.CurrentCulture));

        // The place of the second digit: 1 km below 100 km, 10 km from there on
        double step = Math.Pow(10, Math.Floor(Math.Log10(km)) - 1);

        return Localizer.Format("#autoLOC_LTech_Radio_Km", (Math.Round(km / step) * step).ToString("0", CultureInfo.CurrentCulture));
    }

    #endregion
}