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
using System.Collections.Generic;
using System.Globalization;

namespace LtScience.Utilities.Radiation;

/// <summary>
/// Radiation at a vessel, in rad/h.
/// With Kerbalism installed (and its radiation feature on), Kerbalism's value is used as is.
/// Otherwise, a simple model calculated from each body's data, tuned to stay close to Kerbalism,
/// with optional overrides from LTECH_RADIATION config nodes.
/// </summary>
/// <remarks>
/// The own model in short:
/// <list type="bullet">
/// <item>Every body gets a magnetic field strength D, relative to the home world (D = 1).
/// It follows from the body's mass or gravity and its rotation, see <see cref="Calculate"/>.</item>
/// <item>D sets the size of the magnetosphere and of the inner and outer radiation belts, all in planet radii.</item>
/// <item>The dose is the background (cosmic rays plus sunlight), weakened inside each magnetosphere, plus the belts, plus the surface radiation of some bodies, and all of that weakened by the atmosphere.</item>
/// </list>
/// The numbers are tuned so that the bodies of stock and of the planet packs with Kerbalism configs mostly get the same choice (field or not) as their authors made for Kerbalism.
/// </remarks>
internal static partial class RadiationModel
{
    #region Dose

    /// <summary>
    /// The dose at a vessel right now: from Kerbalism when it decides the radiation, else from the own model
    /// </summary>
    /// <param name="v">The vessel</param>
    /// <returns>The dose and what makes it up</returns>
    internal static RadiationReading Measure(Vessel v)
    {
        RadiationReading r = new();

        if (UsesKerbalism)
        {
            r.Kerbalism = true;
            r.Dose = _kerbalismRadiation(v) * 3600;     // rad/s to rad/h
            r.InnerBelt = _kerbalismInnerBelt != null && _kerbalismInnerBelt(v);
            r.OuterBelt = _kerbalismOuterBelt != null && _kerbalismOuterBelt(v);
            r.Magnetosphere = _kerbalismMagnetosphere != null && _kerbalismMagnetosphere(v);
            r.Detail = string.Format(CultureInfo.InvariantCulture, "Kerbalism {0:0.#####} rad/h (inner {1}, outer {2}, magnetosphere {3})", r.Dose, r.InnerBelt, r.OuterBelt, r.Magnetosphere);

#if DEBUG
            // For comparison only
            RadiationReading own = Own(v);
            r.Detail += "; L-Tech model would give " + own.Detail;
#endif
            return r;
        }

        return Own(v);
    }

    /// <summary>
    /// The own model: (background x magnetosphere passes + belts + surface radiation) x atmosphere
    /// </summary>
    /// <param name="v">The vessel</param>
    /// <returns>The dose and what makes it up</returns>
    private static RadiationReading Own(Vessel v)
    {
        RadiationReading r = new();
        Vector3d pos = v.GetWorldPos3D();

        // Background: cosmic + sunlight. solarFlux is 0 in a planet's shadow and works with any star.
        // In an atmosphere it is already a bit lower (0.89 on Kerbin's surface); the atmosphere factor below is far stronger, so that hardly counts
        double sunlight = PhysicsGlobals.SolarLuminosityAtHome > 0 ? v.solarFlux / PhysicsGlobals.SolarLuminosityAtHome : 0;

        // Cosmic rays come from all directions, but the body below blocks part of the sky:
        // half at the surface, 28% in a low orbit around the home world, almost nothing far away
        double openSky = 1 - BlockedSky(v.mainBody, pos);
        double background = CosmicDose * openSky + SolarDose * sunlight;
        double pass = 1;
        double belts = 0;
        double surface = 0;
        List<string> parts = [];

        // The vessel's body and every body it orbits: a planet's belts also reach its moons
        for (CelestialBody b = v.mainBody; b != null && !IsStar(b) && !IsCenter(b); b = b.referenceBody == b ? null : b.referenceBody)
        {
            RadiationBodyField f = Field(b);
            double rel = (pos - b.position).magnitude / b.Radius;     // distance in planet radii

            if (f.SurfaceDose > 0)
            {
                double s = f.SurfaceDose / (rel * rel);
                surface += s;
                parts.Add(string.Format(CultureInfo.InvariantCulture, "{0} surface {1:0.#####}", b.bodyName, s));
            }

            if (f.D <= 0)
                continue;

            if (rel < f.Magnetosphere)
            {
                pass *= f.Pass;
                r.Magnetosphere = true;
                parts.Add(string.Format(CultureInfo.InvariantCulture, "{0} magnetosphere x{1:0.###}", b.bodyName, f.Pass));
            }

            // Belts are a ring around the magnetic (here: rotation) equator, empty over the poles
            double lat = b.GetLatitude(pos) * Math.PI / 180;
            double cos2 = Math.Cos(lat) * Math.Cos(lat);
            double inner = f.InnerPeak * Belt(rel, f.InnerFrom, f.InnerTo) * cos2;
            double outer = f.OuterPeak * Belt(rel, f.OuterFrom, f.OuterTo) * cos2;

            if (inner > 0)
            {
                r.InnerBelt = true;
                parts.Add(string.Format(CultureInfo.InvariantCulture, "{0} inner belt {1:0.####}", b.bodyName, inner));
            }

            if (outer > 0)
            {
                r.OuterBelt = true;
                parts.Add(string.Format(CultureInfo.InvariantCulture, "{0} outer belt {1:0.####}", b.bodyName, outer));
            }

            belts += inner + outer;
        }

        // Atmosphere, much stronger with oxygen or an ocean (like Kerbalism)
        CelestialBody main = v.mainBody;
        double atm = 1;
        double pressure = 0;
        double air = 0;

        if (main != null && main.atmosphere)
        {
            // In atmospheres, not relative to the body's sea level
            pressure = main.GetPressureAtm(v.altitude);

            // What shields is the mass of air above the vessel: pressure / gravity, in units of 1 atm at home gravity.
            // The same pressure means more air on a light world: Duna's 0.067 atm is 0.22, Eve's 5 atm only 2.9
            CelestialBody home = FlightGlobals.GetHomeBody();
            air = home != null && main.GeeASL > 0 ? pressure * home.GeeASL / main.GeeASL : pressure;

            // Each unit of air lets through the same part again: 1 unit 1%, 2 units 0.01%, ...
            bool wet = main.atmosphereContainsOxygen || main.ocean;
            atm = Math.Pow(wet ? AtmospherePassWet : AtmospherePass, air);
        }

        r.Dose = Math.Max(MinDose, (background * pass + belts + surface) * atm);

        r.Detail = string.Format(CultureInfo.InvariantCulture,
            "{0:0.#####} rad/h: background {1:0.#####} (cosmic {2} + solar {3} x sunlight {4:0.###}; solarFlux {5:0.#} W/m², home {6:0.#}) (open sky {7:0.###}) x pass {8:0.###} + belts {9:0.####} + surface {10:0.#####}, x atmosphere {11:0.#####} ({12:0.####} atm, air {13:0.####}{14}){15}",
            r.Dose, background, CosmicDose, SolarDose, sunlight, v.solarFlux, PhysicsGlobals.SolarLuminosityAtHome, openSky,
            pass, belts, surface, atm, pressure, air, main != null && (main.atmosphereContainsOxygen || main.ocean) ? ", oxygen/ocean" : "",
            parts.Count > 0 ? " [" + string.Join("; ", parts) + "]" : "");

        return r;
    }

    /// <summary>
    /// Part of the sky a body hides at <paramref name="pos"/>: (1 - sqrt(1 - (R/r)²)) / 2, so 0.5 at the surface and 0 far away
    /// </summary>
    /// <param name="body">The body, or null</param>
    /// <param name="pos">The position to look from</param>
    /// <returns>The part of the sky, 0 to 0.5</returns>
    private static double BlockedSky(CelestialBody body, Vector3d pos)
    {
        if (body == null || body.Radius <= 0)
            return 0;

        double ratio = Math.Min(1, body.Radius / (pos - body.position).magnitude);

        return (1 - Math.Sqrt(1 - ratio * ratio)) / 2;
    }

    /// <summary>
    /// Belt profile: rises linearly over the first 30% of its width, full in the middle, falls over the last 30%
    /// </summary>
    /// <param name="r">The distance from the middle of the body in planet radii</param>
    /// <param name="from">Where the belt starts in planet radii</param>
    /// <param name="to">Where the belt ends in planet radii</param>
    /// <returns>The strength, 0 to 1</returns>
    private static double Belt(double r, double from, double to)
    {
        if (to <= from || r <= from || r >= to)
            return 0;

        double x = (r - from) / (to - from);

        return Math.Min(1, Math.Min(x, 1 - x) / 0.3);
    }

    /// <summary>
    /// Seconds needed to measure this dose: weak radiation takes longer
    /// </summary>
    /// <remarks>
    /// 25 x dose^-0.4 seconds: 10 s in a strong belt, about 4.5 minutes at 10 km on the home world,
    /// and the maximum of 10 minutes for the weakest doses (sea level on the home world)
    /// </remarks>
    /// <param name="dose">The dose in rad/h</param>
    /// <returns>The measuring time in seconds, before the difficulty setting</returns>
    internal static double MeasureTime(double dose)
    {
        return UtilMath.Clamp(MeasureTimeFactor * Math.Pow(Math.Max(dose, 1e-9), -MeasureTimeExponent), MinMeasureTime, MaxMeasureTime);
    }

    #endregion
}