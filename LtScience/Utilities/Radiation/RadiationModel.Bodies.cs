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

/// <remarks>
/// The magnetic field, belts and surface dose of each body
/// </remarks>
internal static partial class RadiationModel
{
    #region Bodies

    /// <summary>
    /// Bodies don't change during a game, so each field is calculated only once
    /// </summary>
    private static readonly Dictionary<CelestialBody, RadiationBodyField> Fields = [];

    /// <summary>
    /// The field of a body, calculated on first use and logged (Debug) with the reason for its strength
    /// </summary>
    /// <param name="body">The body</param>
    /// <returns>Its field, belts and surface dose</returns>
    private static RadiationBodyField Field(CelestialBody body)
    {
        LoadSettings();

        if (Fields.TryGetValue(body, out RadiationBodyField f))
            return f;

        f = Calculate(body);
        Fields[body] = f;

        Log.Debug(string.Format(CultureInfo.InvariantCulture,
            "Radiation field {0}: D {1:0.###} ({2}), magnetosphere {3:0.#} R (pass {4:0.###}), inner {5:0.##}-{6:0.##} R peak {7:0.###}, outer {8:0.##}-{9:0.##} R peak {10:0.###}, surface {11:0.####}",
            body.bodyName, f.D, f.Reason, f.Magnetosphere, f.Pass, f.InnerFrom, f.InnerTo, f.InnerPeak, f.OuterFrom, f.OuterTo, f.OuterPeak, f.SurfaceDose));

        return f;
    }

    /// <summary>
    /// Whether the body has a radiation belt of its own. With Kerbalism installed, Kerbalism decides.
    /// </summary>
    /// <param name="body">The body</param>
    /// <returns>True when it has an inner or an outer belt</returns>
    internal static bool HasBelt(CelestialBody body)
    {
        if (UsesKerbalism)
            return KerbalismHasBelt(body);

        RadiationBodyField f = Field(body);

        return f.InnerTo > f.InnerFrom || f.OuterTo > f.OuterFrom;
    }

    /// <summary>
    /// How strong the magnetic field of a body is. The radios use it: a strong field makes a loud planet. With Kerbalism installed, its belts decide.
    /// </summary>
    /// <param name="body">The body</param>
    /// <returns>The strength, 1 for the home world and 0 without a field</returns>
    internal static double FieldStrength(CelestialBody body)
    {
        return UsesKerbalism && KerbalismField(body, out double field) ? field : Field(body).D;
    }

    /// <summary>
    /// Field strength D of a body and the zones it makes.
    /// </summary>
    /// <remarks>
    /// A body has no field when it is a star, the center of the system or a barycenter.
    /// Otherwise:
    /// <list type="bullet">
    /// <item>Giants (no solid surface, or at least 3 times the home world's radius) make their field deep inside:
    /// D = 2.8 x (mass / home mass)^(1/3) x rotation. Below <see cref="MinGiantField"/> there is none.
    /// When the strongest giant around the same star goes above the cap, all of them are scaled down (<see cref="SystemScale"/>).</item>
    /// <item>Rocky bodies need an iron core that is still molten: it grows with surface gravity.
    /// D = min(2, (g - 0.6) / 0.4) x rotation, with g relative to the home world.
    /// Bodies smaller than <see cref="MinRockyRadius"/> have none.</item>
    /// <item>Rotation = sqrt(home rotation period / rotation period), between 0.3 and 1.5.
    /// For a tidally locked body that period is its orbital period.</item>
    /// </list>
    /// A "field" set in a BODY block replaces all of this.
    /// </remarks>
    /// <param name="body">The body</param>
    /// <returns>Its field, belts and surface dose</returns>
    private static RadiationBodyField Calculate(CelestialBody body)
    {
        RadiationBodyField f = new();
        CelestialBody home = FlightGlobals.GetHomeBody();
        RadiationBodyOverride o = FindOverride(body);

        // Surface radiation (Vall, Eeloo) only comes from config, also on bodies without a field
        if (o != null && !double.IsNaN(o.SurfaceDose))
            f.SurfaceDose = o.SurfaceDose;

        if (IsStar(body) || IsCenter(body) || home == null)
        {
            f.Reason = IsStar(body) ? "star" : IsCenter(body) ? "center of the system (no orbit)" : "no home world";
            return f;
        }

        double D;

        if (o != null && !double.IsNaN(o.Field))
        {
            // A configured field is used as is, also below the formula's thresholds (Moho, Bop)
            D = o.Field;
            f.Reason = "config";
        }
        else
        {
            // Everything relative to the home world, so the same rules work for stock, rescaled systems and RSS
            double rotation = Rotation(body, home);
            double radius = body.Radius / home.Radius;
            double g = body.GeeASL / home.GeeASL;

            if (IsBarycenter(body))
            {
                D = 0;
                f.Reason = "barycenter" + (IsHidden(body) ? " (scaled body hidden)" : " (no surface, much smaller than what orbits it)");
            }
            else if (IsGiant(body, home))
            {
                // Giant: the field grows slowly with mass (a 300 times heavier Jupiter is about 7 times stronger)
                D = GiantField(body, home);
                f.Reason = string.Format(CultureInfo.InvariantCulture, "giant, mass {0:0.##}, rotation {1:0.##}", body.Mass / home.Mass, rotation);

                // Small, puffy or slowly turning giants: no field, as most pack authors chose for Kerbalism
                if (D < MinGiantField)
                {
                    f.Reason += string.Format(CultureInfo.InvariantCulture, ", too weak ({0:0.##})", D);
                    D = 0;
                }
                else
                {
                    double scale = SystemScale(body, home);

                    if (scale < 1)
                    {
                        f.Reason += string.Format(CultureInfo.InvariantCulture, ", x{0:0.###} for its system ({1:0.##} -> {2:0.##})", scale, D, D * scale);
                        D *= scale;
                    }
                }
            }
            else if (radius < MinRockyRadius)
            {
                D = 0;
                f.Reason = string.Format(CultureInfo.InvariantCulture, "too small: radius {0:0.##}", radius);
            }
            else
            {
                // Rocky: from 0 at g = 0.6 to the home world's field at g = 1, at most twice that.
                // Below g = 0.6 the result is negative, so MinField below turns it into no field.
                D = Math.Min(2, (g - MinRockyGravity) / 0.4) * rotation;
                f.Reason = string.Format(CultureInfo.InvariantCulture, "rocky, g {0:0.##}, radius {1:0.##}, rotation {2:0.##}", g, radius, rotation);
            }

            if (D < MinField)
                D = 0;
        }

        f.D = Math.Min(D, MaxField);

        if (f.D <= 0)
            return f;

        // Magnetosphere: 12 planet radii for the home world, larger for stronger fields.
        // Inside it, only part of the background gets through: 55% for the home world, less for stronger fields.
        f.Magnetosphere = 12 * Math.Pow(f.D, 0.7);
        f.Pass = Math.Pow(MagnetospherePass, Math.Pow(f.D, 0.4));

        // Inner belt: from 1.3 planet radii outward, much stronger for strong fields.
        // Both belts always end well inside the magnetosphere; a belt that ends before it starts is empty (see Belt).
        f.InnerFrom = 1.3;
        f.InnerTo = 2 * Math.Pow(f.D, 0.2);
        f.InnerPeak = InnerBeltPeak * Math.Pow(f.D, InnerBeltExponent);

        // Outer belt: only for fields strong enough to trap particles that far out
        if (f.D >= 0.6)
        {
            f.OuterFrom = 3.5 * Math.Pow(f.D, -1.0 / 3.0);
            f.OuterTo = 6 * Math.Pow(f.D, 1.0 / 3.0);
            f.OuterPeak = OuterBeltPeak * Math.Pow(f.D, 0.7);
        }

        return f;
    }

    /// <summary>
    /// Rotation factor: sqrt(home rotation period / rotation period) within limits. A tidally locked body turns once per orbit.
    /// </summary>
    /// <param name="body">The body</param>
    /// <param name="home">The home world</param>
    /// <returns>The factor, between MinRotation and MaxRotation</returns>
    private static double Rotation(CelestialBody body, CelestialBody home)
    {
        double period = body.tidallyLocked && body.orbit != null ? body.orbit.period : body.rotationPeriod;
        double homePeriod = home.rotationPeriod;

        return period > 0 && homePeriod > 0 ? UtilMath.Clamp(Math.Sqrt(homePeriod / Math.Abs(period)), MinRotation, MaxRotation) : MaxRotation;
    }

    /// <summary>
    /// A gas or ice giant: no solid surface, or at least 3 times the home world's radius.
    /// Stars, the center and barycenters are no giants.
    /// </summary>
    /// <param name="body">The body</param>
    /// <param name="home">The home world</param>
    /// <returns>True for a giant</returns>
    private static bool IsGiant(CelestialBody body, CelestialBody home)
    {
        if (IsStar(body) || IsCenter(body) || IsBarycenter(body))
            return false;

        return !body.hasSolidSurface || body.Radius >= 3 * home.Radius;
    }

    /// <summary>
    /// The giant formula alone, before config, threshold, system scale and cap
    /// </summary>
    /// <param name="body">The giant</param>
    /// <param name="home">The home world</param>
    /// <returns>The field strength, relative to the home world</returns>
    private static double GiantField(CelestialBody body, CelestialBody home)
    {
        return 2.8 * Math.Pow(body.Mass / home.Mass, 1.0 / 3.0) * Rotation(body, home);
    }

    /// <summary>
    /// System scale per star, calculated once
    /// </summary>
    private static readonly Dictionary<CelestialBody, double> SystemScales = [];

    /// <summary>
    /// Factor for all giants around the same star: (cap / strongest giant)^0.75 when the strongest one goes above the cap, else 1.
    /// </summary>
    /// <remarks>
    /// The giant formula uses the mass relative to the home world, and pack authors scale their home world and giants differently:
    /// Uranus is 14.5 times Earth in RSS, Urlum only 3.4 times Kerbin in OPM.
    /// In RSS every giant came out near the cap, while Saturn, Uranus and Neptune have much weaker fields than Jupiter.
    /// The ratios between the giants of one system do compare well, so the strongest giant sets the scale for the others.
    /// Stock, where Jool stays below the cap, does not change.
    /// With this, the giants come closer to the belts the pack authors chose for Kerbalism.
    /// </remarks>
    /// <param name="body">The giant</param>
    /// <param name="home">The home world</param>
    /// <returns>The factor, 1 or less</returns>
    private static double SystemScale(CelestialBody body, CelestialBody home)
    {
        CelestialBody star = SystemStar(body);

        if (star == null)
            return 1;

        if (SystemScales.TryGetValue(star, out double scale))
            return scale;

        double strongest = 0;
        string strongestName = "";

        foreach (CelestialBody b in FlightGlobals.Bodies)
        {
            if (SystemStar(b) != star || !IsGiant(b, home))
                continue;

            double d = GiantField(b, home);

            if (d > strongest)
            {
                strongest = d;
                strongestName = b.bodyName;
            }
        }

        scale = strongest > MaxField ? Math.Pow(MaxField / strongest, GiantScaleExponent) : 1;
        SystemScales[star] = scale;

        Log.Debug(string.Format(CultureInfo.InvariantCulture, "Radiation: strongest giant around {0} is {1} ({2:0.##}), giants there x{3:0.###}",
            star.bodyName, strongestName, strongest, scale));

        return scale;
    }

    /// <summary>
    /// The star (or center) a body orbits, through its parents; null for a star itself
    /// </summary>
    /// <param name="body">The body</param>
    /// <returns>Its star, or null</returns>
    private static CelestialBody SystemStar(CelestialBody body)
    {
        for (CelestialBody b = body.referenceBody; b != null; b = b.referenceBody == b ? null : b.referenceBody)
        {
            if (IsStar(b) || IsCenter(b))
                return b;
        }

        return null;
    }

    /// <summary>
    /// A star: isStar is not always set by planet packs, the star shader on the scaled body is.
    /// A star that Kopernicus turned into a barycenter keeps its shader, but its scaled body is hidden.
    /// </summary>
    /// <param name="body">The body</param>
    /// <returns>True for a star</returns>
    internal static bool IsStar(CelestialBody body)
    {
        return (body.isStar || HasSunShader(body)) && !IsHidden(body);
    }

    /// <summary>
    /// The scaled body (the model seen from far away) carries the shader that makes a star glow
    /// </summary>
    /// <param name="body">The body</param>
    /// <returns>True when it does</returns>
    private static bool HasSunShader(CelestialBody body)
    {
        return body.scaledBody != null && body.scaledBody.GetComponentsInChildren<SunShaderController>(true).Length > 0;
    }

    /// <summary>
    /// The body everything orbits (no orbit of its own): a star, but in some planet packs a black hole or the barycenter of a binary star
    /// </summary>
    /// <param name="body">The body</param>
    /// <returns>True when it has no orbit</returns>
    private static bool IsCenter(CelestialBody body)
    {
        return body.orbitDriver == null;
    }

    /// <summary>
    /// Kopernicus deactivates the scaled body of a body with "barycenter = true"
    /// </summary>
    /// <param name="body">The body</param>
    /// <returns>True when its scaled body is not active</returns>
    private static bool IsHidden(CelestialBody body)
    {
        return body.scaledBody != null && !body.scaledBody.activeSelf;
    }

    /// <summary>
    /// The center of a binary system: a body Kopernicus marked as barycenter, or an invisible stand-in made by the pack itself.
    /// Such a stand-in has a star orbiting it, or is no star, has no surface and, unlike a gas giant, is far smaller than a body orbiting it.
    /// </summary>
    /// <param name="body">The body</param>
    /// <returns>True for a barycenter</returns>
    private static bool IsBarycenter(CelestialBody body)
    {
        if (IsHidden(body))
            return true;

        // No planet has a star orbiting it: Eternal's Klumo-Apoph Barycenter has a PQS and an invisible model of 30,000 km
        foreach (CelestialBody child in FlightGlobals.Bodies)
        {
            if (child != body && child.orbitDriver != null && child.orbitDriver.referenceBody == body && IsStar(child))
                return true;
        }

        if (HasSunShader(body) || body.pqsController != null)
            return false;

        foreach (CelestialBody child in FlightGlobals.Bodies)
        {
            if (child.orbitDriver != null && child.orbitDriver.referenceBody == body && child.Radius > body.Radius * 10)
                return true;
        }

        return false;
    }

    #endregion
}