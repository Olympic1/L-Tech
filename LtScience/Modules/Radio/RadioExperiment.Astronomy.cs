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

namespace LtScience.Modules.Radio;

// RadioExperiment: radio astronomy, listening to a targeted body from afar
public partial class RadioExperiment
{
    #region Radio astronomy

    /// <summary>
    /// The planet or moon this vessel has targeted, if any
    /// </summary>
    /// <returns>The targeted body, or null when the target is no body or nothing is targeted</returns>
    private CelestialBody TargetBody()
    {
        // In the editor the part has no vessel yet
        if (vessel == null || FlightGlobals.fetch == null)
            return null;

        ITargetable target = vessel.isActiveVessel ? FlightGlobals.fetch.VesselTarget : vessel.targetObject;
        return target as CelestialBody;
    }

    /// <summary>
    /// In space, or landed on a body without atmosphere (unless the part allows atmospheres)
    /// </summary>
    /// <returns>True when radio astronomy may run here</returns>
    private bool AstronomySituationAllowed()
    {
        return ScienceUtil.GetExperimentSituation(vessel) switch
        {
            ExperimentSituations.InSpaceLow or ExperimentSituations.InSpaceHigh => true,
            ExperimentSituations.SrfLanded => !vessel.mainBody.atmosphere || astronomyFromAtmosphere,
            _ => false
        };
    }

    /// <summary>
    /// The body between the antenna and <paramref name="target"/>, or null when the view is clear.
    /// </summary>
    /// <param name="target">The body the antenna listens to</param>
    private CelestialBody Blocker(CelestialBody target)
    {
        Vector3d from = vessel.GetWorldPos3D();
        Vector3d to = target.position;

        foreach (CelestialBody body in FlightGlobals.Bodies)
        {
            if (body == target)
                continue;

            // Landed below the datum (a crater) the body's own radius would always block: use the antenna's height then
            double radius = body.Radius;

            if (body == vessel.mainBody)
                radius = Math.Min(radius, (from - body.position).magnitude);

            if (SegmentHitsSphere(from, to, body.position, radius * 0.999))
                return body;
        }

        return null;
    }

    /// <summary>
    /// Whether the straight line from one point to another passes through a sphere
    /// </summary>
    private static bool SegmentHitsSphere(Vector3d from, Vector3d to, Vector3d center, double radius)
    {
        Vector3d d = to - from;
        double t = Math.Max(0, Math.Min(1, Vector3d.Dot(center - from, d) / Vector3d.Dot(d, d)));

        return (from + d * t - center).magnitude < radius;
    }

    /// <summary>
    /// Null when radio astronomy can listen to the target now, else the message saying why not. Checked before the antenna extends, so it does not move for nothing.
    /// </summary>
    /// <returns>Null, or the message for the player</returns>
    private string AstronomyRefusal()
    {
        CelestialBody target = TargetBody();

        if (target == null)
            return Localizer.Format("#autoLOC_LTech_Radio_NoTarget");

        if (target == vessel.mainBody)
            return Localizer.Format("#autoLOC_LTech_Radio_TargetIsHere", target.displayName);

        if (!AstronomySituationAllowed())
            return Localizer.Format(astronomyFromAtmosphere ? "#autoLOC_LTech_Radio_AstronomyWhere2" : "#autoLOC_LTech_Radio_AstronomyWhere");

        CelestialBody blocker = Blocker(target);

        return blocker == null ? null : Localizer.Format("#autoLOC_LTech_Radio_Blocked", target.displayName, blocker.displayName);
    }

    /// <summary>
    /// Extends the antenna for radio astronomy, unless the target cannot be heard anyway
    /// </summary>
    private void TryAstronomy()
    {
        string refusal = _scan == RadioScanKind.None ? AstronomyRefusal() : null;

        if (refusal != null)
            Message(refusal);
        else
            WithAntenna(StartAstronomy);
    }

    /// <summary>
    /// Starts listening to the target body, unless something refuses it (no target, wrong situation, a body in the way)
    /// </summary>
    private void StartAstronomy()
    {
        if (!CanStart())
            return;

        string refusal = AstronomyRefusal();

        if (refusal != null)
        {
            Message(refusal);
            return;
        }

        CelestialBody target = TargetBody();
        double distance = (target.position - vessel.GetWorldPos3D()).magnitude - target.Radius;
        BeginScan(RadioScanKind.Astronomy, target, ExperimentSituations.InSpaceHigh, string.Empty, Duration(distance), target.displayName);
    }

    #endregion
}