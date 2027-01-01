/*
 * L-Tech Scientific Industries Continued
 * Copyright © 2015-2027, Arne Peirs (Olympic1)
 * Copyright © 2016-2027, Jonathan Bayer (linuxgurugamer)
 *
 * Kerbal Space Program is Copyright © 2011-2022 Squad. See https://kerbalspaceprogram.com/.
 * This project is in no way associated with nor endorsed by Squad.
 *
 * This file is part of Olympic1's L-Tech (Continued). Original author of L-Tech is 'ludsoe' on the KSP Forums.
 * This file was not part of the original L-Tech but was written by Arne Peirs.
 * Copyright © 2015-2027, Arne Peirs (Olympic1)
 *
 * Continues to be licensed under the MIT License.
 * See <https://opensource.org/licenses/MIT> for full details.
 */

using System;
using KSP.Localization;
using LtScience.Utilities.Radiation;

namespace LtScience.Modules.Radio;

/// <remarks>
/// Radio astronomy, listening to a targeted body from afar
/// </remarks>
public partial class RadioExperiment
{
    #region Radio astronomy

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
    /// <returns>The body in the way, or null</returns>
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
    /// <param name="from">The start of the line</param>
    /// <param name="to">The end of the line</param>
    /// <param name="center">The middle of the sphere</param>
    /// <param name="radius">The radius of the sphere in m</param>
    /// <returns>True when it does</returns>
    private static bool SegmentHitsSphere(Vector3d from, Vector3d to, Vector3d center, double radius)
    {
        Vector3d d = to - from;
        // The point of the line nearest to the middle of the sphere: 0 is the start, 1 the end
        double t = Math.Max(0, Math.Min(1, Vector3d.Dot(center - from, d) / Vector3d.Dot(d, d)));

        return (from + d * t - center).magnitude < radius;
    }

    /// <summary>
    /// A loud source takes less time to hear: a star, or a planet with a strong magnetic field (Jool about a third)
    /// </summary>
    /// <param name="target">The body the antenna listens to</param>
    /// <returns>The part of the ordinary listening time, 1 for a body without a field</returns>
    private static double LoudnessTime(CelestialBody target)
    {
        return RadiationModel.IsStar(target) ? StarTime : 1.0 / Math.Sqrt(1.0 + RadiationModel.FieldStrength(target));
    }

    /// <summary>
    /// Whether another body hides the home world, so its own radio noise cannot be heard here: behind a moon, for example
    /// </summary>
    /// <returns>True in radio silence</returns>
    private bool InRadioSilence()
    {
        CelestialBody home = FlightGlobals.GetHomeBody();

        return home != null && Blocker(home) != null;
    }

    /// <summary>
    /// Radio silence has to last the whole scan: once the home world comes into view, the scan goes on for the ordinary result
    /// </summary>
    private void CheckSilence()
    {
        if (!_quiet || InRadioSilence())
            return;

        _quiet = false;
        Message(Localizer.Format("#autoLOC_LTech_Radio_SilenceLost", FlightGlobals.GetHomeBody().displayName));
    }

    /// <summary>
    /// For a result recorded in radio silence: an extra line that says so; null for other results
    /// </summary>
    /// <param name="data">The stored result</param>
    /// <returns>The localized text, or null</returns>
    protected override string ResultText(ScienceData data)
    {
        bool quiet = !string.IsNullOrEmpty(astronomyExperimentID) && data.subjectID.StartsWith(astronomyExperimentID + "@", StringComparison.Ordinal) && data.subjectID.EndsWith(QuietSubject, StringComparison.Ordinal);

        return quiet ? Localizer.Format("#autoLOC_LTech_Radio_QuietResult", FlightGlobals.GetHomeBody().displayName) : null;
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
        BeginScan(RadioScanKind.Astronomy, target, ExperimentSituations.InSpaceHigh, string.Empty, Duration(distance, LoudnessTime(target)), target.displayName);

        _quiet = InRadioSilence();

        if (_quiet)
            Message(Localizer.Format("#autoLOC_LTech_Radio_Silence", FlightGlobals.GetHomeBody().displayName));
    }

    #endregion
}