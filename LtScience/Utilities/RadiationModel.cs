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
using System.Reflection;

namespace LtScience.Utilities;

/// <summary>
/// Radiation at a vessel, in rad/h.
/// With Kerbalism installed (and its radiation feature on), Kerbalism's value is used as is.
/// Otherwise a simple model calculated from each body's data, tuned to stay close to Kerbalism,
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
internal static class RadiationModel
{
    #region Settings

    // Doses in rad/h. A dose of 1 rad/h is roughly a strong radiation belt.
    private const double CosmicDose = 0.015;          // cosmic rays in open space, from all directions (a body below blocks part of them)
    private const double SolarDose = 0.01;            // sunlight at the home world's distance, 0 in a planet's shadow
    private const double InnerBeltPeak = 10;          // middle of the inner belt of a home-like field, more for stronger fields
    private const double OuterBeltPeak = 2.2;         // middle of the outer belt of a home-like field, more for stronger fields
    private const double MinDose = 0.0003;            // the sensor never reads less, also deep in an atmosphere

    // Shielding: the part of the radiation that gets through
    private const double MagnetospherePass = 0.55;    // background inside a home-like magnetosphere, less inside stronger ones
    private const double AtmospherePass = 0.01;       // per unit of air above the vessel: 1 atm at home gravity (pressure / gravity)
    private const double AtmospherePassWet = 0.0001;  // the same with oxygen or an ocean, which shield much better (like Kerbalism)

    // Measuring time = factor x dose^-exponent seconds: weak radiation takes longer to measure
    private const double MeasureTimeFactor = 25;      // seconds at a dose of 1 rad/h
    private const double MeasureTimeExponent = 0.4;   // how much longer a weaker dose takes: 10 times weaker = 2.5 times longer
    private const double MinMeasureTime = 10;         // seconds, in the strongest belts
    private const double MaxMeasureTime = 600;        // seconds, for the weakest doses (sea level on the home world)

    // Field rules: they decide which bodies have a field and how strong it can get.
    // D is relative to the home world's field, sizes and gravity to the home world's.
    // A planet pack that wants another choice sets "field" in a BODY block instead: only the cap (MaxField) still applies to it.
    private const double MinField = 0.3;              // a calculated field weaker than this can't hold belts: none
    private const double MinGiantField = 2;           // giants below this (light or slowly turning) get none, as most pack authors chose
    private const double MinRockyRadius = 0.4;        // smaller rocky bodies cooled down early: their core no longer makes a field
    private const double MinRockyGravity = 0.6;       // the rocky field starts at this surface gravity and reaches D = 1 at home gravity
    private const double MaxField = 10;               // cap, so a huge giant doesn't fill its whole system with belts; also the limit for SystemScale
    private const double GiantScaleExponent = 0.75;   // how far the giants of a system follow its strongest one down to the cap: 1 = fully, 0 = not, see SystemScale
    private const double MinRotation = 0.3;           // rotation factor sqrt(home period / period), within these limits:
    private const double MaxRotation = 1.5;           // slow rotation weakens a field, fast rotation strengthens it

    /// <summary>
    /// Per-body settings from a BODY block; NaN = not set, so the model calculates it
    /// </summary>
    private sealed class BodyOverride
    {
        internal double field = double.NaN;
        internal double surfaceDose = double.NaN;
    }

    // BODY blocks by body name, case-insensitive
    private static readonly Dictionary<string, BodyOverride> overrides = new(StringComparer.OrdinalIgnoreCase);
    private static bool settingsLoaded;

    /// <summary>
    /// Reads the BODY blocks of every LTECH_RADIATION node once
    /// </summary>
    private static void LoadSettings()
    {
        if (settingsLoaded)
            return;

        settingsLoaded = true;
        overrides.Clear();

        ConfigNode[] nodes = GameDatabase.Instance?.GetConfigNodes("LTECH_RADIATION");

        if (nodes == null)
            return;

        // Later nodes (patches) win over earlier ones
        foreach (ConfigNode node in nodes)
        {
            foreach (ConfigNode b in node.GetNodes("BODY"))
            {
                string name = b.GetValue("name");

                if (string.IsNullOrEmpty(name))
                {
                    Log.Warning("Radiation: BODY block without a name is ignored");
                    continue;
                }

                // Several blocks for the same body are merged, the last value wins
                if (!overrides.TryGetValue(name, out BodyOverride o))
                    overrides[name] = o = new BodyOverride();

                b.TryGetValue("field", ref o.field);
                b.TryGetValue("surfaceDose", ref o.surfaceDose);
            }
        }

        Log.Debug($"Radiation: {overrides.Count} BODY override(s): {string.Join(", ", overrides.Keys)}");
    }

    /// <summary>
    /// The BODY block of a body: by its internal name or its displayed name
    /// </summary>
    private static BodyOverride FindOverride(CelestialBody body)
    {
        if (overrides.TryGetValue(body.bodyName, out BodyOverride o))
            return o;

        string display = body.displayName.LocalizeRemoveGender();

        return overrides.TryGetValue(display, out o) ? o : null;
    }

    #endregion

    #region Kerbalism

    // Kerbalism's API, bound once by reflection so L-Tech has no hard dependency on it; null = not available
    private static bool kerbalismChecked;
    private static Func<bool> kerbalismEnabled;
    private static Func<Vessel, double> kerbalismRadiation;     // rad/s
    private static Func<Vessel, bool> kerbalismInnerBelt;
    private static Func<Vessel, bool> kerbalismOuterBelt;
    private static Func<Vessel, bool> kerbalismMagnetosphere;

    /// <summary>
    /// Finds KERBALISM.API in any loaded assembly (the plugin is named Kerbalism, but don't rely on it)
    /// </summary>
    private static void FindKerbalism()
    {
        if (kerbalismChecked)
            return;

        kerbalismChecked = true;

        Type api = null;

        foreach (AssemblyLoader.LoadedAssembly a in AssemblyLoader.loadedAssemblies)
        {
            try
            {
                api = a.assembly.GetType("KERBALISM.API", false);
            }
            catch (Exception e)
            {
                Log.Debug($"Radiation: could not search {a.name} for Kerbalism: {e.Message}");
            }

            if (api != null)
            {
                Log.Debug($"Radiation: KERBALISM.API found in {a.name} ({a.assembly.GetName().Version})");
                break;
            }
        }

        if (api == null)
        {
            Log.Info("Radiation: Kerbalism not found, using L-Tech's own radiation model");
            return;
        }

        try
        {
            kerbalismEnabled = Bind<Func<bool>>(api, "RadiationEnabled", Type.EmptyTypes);
            kerbalismRadiation = Bind<Func<Vessel, double>>(api, "Radiation", [typeof(Vessel)]);
            kerbalismInnerBelt = Bind<Func<Vessel, bool>>(api, "InnerBelt", [typeof(Vessel)]);
            kerbalismOuterBelt = Bind<Func<Vessel, bool>>(api, "OuterBelt", [typeof(Vessel)]);
            kerbalismMagnetosphere = Bind<Func<Vessel, bool>>(api, "Magnetosphere", [typeof(Vessel)]);
        }
        catch (Exception e)
        {
            Log.Warning("Radiation: Kerbalism found, but its API could not be used: " + e.Message);
        }

        if (kerbalismRadiation == null)
        {
            Log.Warning("Radiation: Kerbalism has no usable API.Radiation(Vessel), using L-Tech's own radiation model");
            return;
        }

        Log.Info("Radiation: Kerbalism found, its radiation is used" + (kerbalismEnabled == null ? "" : kerbalismEnabled() ? "" : " (radiation feature off in its profile: L-Tech's own model is used)"));
    }

    /// <summary>
    /// A fast delegate to a public static method of the API, or null when this Kerbalism version doesn't have it
    /// </summary>
    private static T Bind<T>(Type type, string name, Type[] args) where T : Delegate
    {
        MethodInfo m = type.GetMethod(name, BindingFlags.Public | BindingFlags.Static, null, args, null);

        if (m == null)
        {
            Log.Debug($"Radiation: KERBALISM.API.{name} not found");
            return null;
        }

        return (T)Delegate.CreateDelegate(typeof(T), m);
    }

    /// <summary>
    /// True when Kerbalism decides the radiation
    /// </summary>
    internal static bool UsesKerbalism
    {
        get
        {
            FindKerbalism();

            return kerbalismRadiation != null && (kerbalismEnabled == null || kerbalismEnabled());
        }
    }

    #endregion

    #region Bodies

    /// <summary>
    /// Calculated per body once: field strength, magnetosphere and belts, in planet radii
    /// </summary>
    internal sealed class BodyField
    {
        internal double D;              // field strength, home world = 1
        internal double magnetosphere;  // radius in planet radii, 0 = none
        internal double pass = 1;       // background factor inside the magnetosphere
        internal double innerFrom, innerTo, innerPeak;
        internal double outerFrom, outerTo, outerPeak;
        internal double surfaceDose;
        internal string reason = "";
    }

    // Bodies don't change during a game, so each field is calculated only once
    private static readonly Dictionary<CelestialBody, BodyField> fields = [];

    /// <summary>
    /// The field of a body, calculated on first use and logged (Debug) with the reason for its strength
    /// </summary>
    internal static BodyField Field(CelestialBody body)
    {
        LoadSettings();

        if (fields.TryGetValue(body, out BodyField f))
            return f;

        f = Calculate(body);
        fields[body] = f;

        Log.Debug(string.Format(CultureInfo.InvariantCulture,
            "Radiation field {0}: D {1:0.###} ({2}), magnetosphere {3:0.#} R (pass {4:0.###}), inner {5:0.##}-{6:0.##} R peak {7:0.###}, outer {8:0.##}-{9:0.##} R peak {10:0.###}, surface {11:0.####}",
            body.bodyName, f.D, f.reason, f.magnetosphere, f.pass, f.innerFrom, f.innerTo, f.innerPeak, f.outerFrom, f.outerTo, f.outerPeak, f.surfaceDose));

        return f;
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
    private static BodyField Calculate(CelestialBody body)
    {
        var f = new BodyField();
        CelestialBody home = FlightGlobals.GetHomeBody();
        BodyOverride o = FindOverride(body);

        // Surface radiation (Vall, Eeloo) only comes from config, also on bodies without a field
        if (o != null && !double.IsNaN(o.surfaceDose))
            f.surfaceDose = o.surfaceDose;

        if (IsStar(body) || IsCenter(body) || home == null)
        {
            f.reason = IsStar(body) ? "star" : IsCenter(body) ? "center of the system (no orbit)" : "no home world";
            return f;
        }

        double D;

        if (o != null && !double.IsNaN(o.field))
        {
            // A configured field is used as is, also below the formula's thresholds (Moho, Bop)
            D = o.field;
            f.reason = "config";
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
                f.reason = "barycenter" + (IsHidden(body) ? " (scaled body hidden)" : " (no surface, much smaller than what orbits it)");
            }
            else if (IsGiant(body, home))
            {
                // Giant: the field grows slowly with mass (a 300 times heavier Jupiter is about 7 times stronger)
                D = GiantField(body, home);
                f.reason = string.Format(CultureInfo.InvariantCulture, "giant, mass {0:0.##}, rotation {1:0.##}", body.Mass / home.Mass, rotation);

                // Small, puffy or slowly turning giants: no field, as most pack authors chose for Kerbalism
                if (D < MinGiantField)
                {
                    f.reason += string.Format(CultureInfo.InvariantCulture, ", too weak ({0:0.##})", D);
                    D = 0;
                }
                else
                {
                    double scale = SystemScale(body, home);

                    if (scale < 1)
                    {
                        f.reason += string.Format(CultureInfo.InvariantCulture, ", x{0:0.###} for its system ({1:0.##} -> {2:0.##})", scale, D, D * scale);
                        D *= scale;
                    }
                }
            }
            else if (radius < MinRockyRadius)
            {
                D = 0;
                f.reason = string.Format(CultureInfo.InvariantCulture, "too small: radius {0:0.##}", radius);
            }
            else
            {
                // Rocky: from 0 at g = 0.6 to the home world's field at g = 1, at most twice that.
                // Below g = 0.6 the result is negative, so MinField below turns it into no field.
                D = Math.Min(2, (g - MinRockyGravity) / 0.4) * rotation;
                f.reason = string.Format(CultureInfo.InvariantCulture, "rocky, g {0:0.##}, radius {1:0.##}, rotation {2:0.##}", g, radius, rotation);
            }

            if (D < MinField)
                D = 0;
        }

        f.D = Math.Min(D, MaxField);

        if (f.D <= 0)
            return f;

        // Magnetosphere: 12 planet radii for the home world, larger for stronger fields.
        // Inside it only part of the background gets through: 55% for the home world, less for stronger fields.
        f.magnetosphere = 12 * Math.Pow(f.D, 0.7);
        f.pass = Math.Pow(MagnetospherePass, Math.Pow(f.D, 0.4));

        // Inner belt: from 1.3 planet radii outward, much stronger for strong fields.
        // Both belts always end well inside the magnetosphere; a belt that ends before it starts is empty (see Belt).
        f.innerFrom = 1.3;
        f.innerTo = 2 * Math.Pow(f.D, 0.2);
        f.innerPeak = InnerBeltPeak * Math.Pow(f.D, 1.3);

        // Outer belt: only for fields strong enough to trap particles that far out
        if (f.D >= 0.6)
        {
            f.outerFrom = 3.5 * Math.Pow(f.D, -1.0 / 3.0);
            f.outerTo = 6 * Math.Pow(f.D, 1.0 / 3.0);
            f.outerPeak = OuterBeltPeak * Math.Pow(f.D, 0.7);
        }

        return f;
    }

    /// <summary>
    /// Rotation factor: sqrt(home rotation period / rotation period) within limits. A tidally locked body turns once per orbit.
    /// </summary>
    private static double Rotation(CelestialBody body, CelestialBody home)
    {
        double period = body.tidallyLocked && body.orbit != null ? body.orbit.period : body.rotationPeriod;
        double homePeriod = home.rotationPeriod;

        return period > 0 && homePeriod > 0 ? Clamp(Math.Sqrt(homePeriod / Math.Abs(period)), MinRotation, MaxRotation) : MaxRotation;
    }

    /// <summary>
    /// A gas or ice giant: no solid surface, or at least 3 times the home world's radius.
    /// Stars, the center and barycenters are no giants.
    /// </summary>
    private static bool IsGiant(CelestialBody body, CelestialBody home)
    {
        if (IsStar(body) || IsCenter(body) || IsBarycenter(body))
            return false;

        return !body.hasSolidSurface || body.Radius >= 3 * home.Radius;
    }

    /// <summary>
    /// The giant formula alone, before config, threshold, system scale and cap
    /// </summary>
    private static double GiantField(CelestialBody body, CelestialBody home)
    {
        return 2.8 * Math.Pow(body.Mass / home.Mass, 1.0 / 3.0) * Rotation(body, home);
    }

    // System scale per star, calculated once
    private static readonly Dictionary<CelestialBody, double> systemScales = [];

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
    private static double SystemScale(CelestialBody body, CelestialBody home)
    {
        CelestialBody star = SystemStar(body);

        if (star == null)
            return 1;

        if (systemScales.TryGetValue(star, out double scale))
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
        systemScales[star] = scale;

        Log.Debug(string.Format(CultureInfo.InvariantCulture, "Radiation: strongest giant around {0} is {1} ({2:0.##}), giants there x{3:0.###}",
            star.bodyName, strongestName, strongest, scale));

        return scale;
    }

    /// <summary>
    /// The star (or center) a body orbits, through its parents; null for a star itself
    /// </summary>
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
    private static bool IsStar(CelestialBody body)
    {
        return (body.isStar || HasSunShader(body)) && !IsHidden(body);
    }

    /// <summary>
    /// The scaled body (the model seen from far away) carries the shader that makes a star glow
    /// </summary>
    private static bool HasSunShader(CelestialBody body)
    {
        return body.scaledBody != null && body.scaledBody.GetComponentsInChildren<SunShaderController>(true).Length > 0;
    }

    /// <summary>
    /// The body everything orbits (no orbit of its own): a star, but in some planet packs a black hole or the barycenter of a binary star
    /// </summary>
    private static bool IsCenter(CelestialBody body)
    {
        return body.orbitDriver == null;
    }

    /// <summary>
    /// Kopernicus deactivates the scaled body of a body with "barycenter = true"
    /// </summary>
    private static bool IsHidden(CelestialBody body)
    {
        return body.scaledBody != null && !body.scaledBody.activeSelf;
    }

    /// <summary>
    /// The center of a binary system: a body Kopernicus marked as barycenter, or an invisible stand-in made by the pack itself.
    /// Such a stand-in has a star orbiting it, or is no star, has no surface and, unlike a gas giant, is far smaller than a body orbiting it.
    /// </summary>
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

    #region Dose

    /// <summary>
    /// What the sensor sees, with the parts that make it up (for the log and the result text)
    /// </summary>
    internal struct Reading
    {
        internal double dose;           // rad/h
        internal bool kerbalism;
        internal bool innerBelt;
        internal bool outerBelt;
        internal bool magnetosphere;
        internal string detail;
    }

    /// <summary>
    /// The dose at a vessel right now: from Kerbalism when it decides the radiation, else from the own model
    /// </summary>
    internal static Reading Measure(Vessel v)
    {
        var r = new Reading();

        if (UsesKerbalism)
        {
            r.kerbalism = true;
            r.dose = kerbalismRadiation(v) * 3600;     // rad/s to rad/h
            r.innerBelt = kerbalismInnerBelt != null && kerbalismInnerBelt(v);
            r.outerBelt = kerbalismOuterBelt != null && kerbalismOuterBelt(v);
            r.magnetosphere = kerbalismMagnetosphere != null && kerbalismMagnetosphere(v);
            r.detail = string.Format(CultureInfo.InvariantCulture, "Kerbalism {0:0.#####} rad/h (inner {1}, outer {2}, magnetosphere {3})", r.dose, r.innerBelt, r.outerBelt, r.magnetosphere);

#if DEBUG
            // For comparison only
            Reading own = Own(v);
            r.detail += "; L-Tech model would give " + own.detail;
#endif
            return r;
        }

        return Own(v);
    }

    /// <summary>
    /// The own model: (background x magnetosphere passes + belts + surface radiation) x atmosphere
    /// </summary>
    private static Reading Own(Vessel v)
    {
        var r = new Reading();
        Vector3d pos = v.GetWorldPos3D();

        // Background: cosmic + sunlight. solarFlux is 0 in a planet's shadow and works with any star
        double sunlight = PhysicsGlobals.SolarLuminosityAtHome > 0 ? v.solarFlux / PhysicsGlobals.SolarLuminosityAtHome : 0;

        // Cosmic rays come from all directions, but the body below blocks part of the sky:
        // half at the surface, 28% in a low orbit around the home world, almost nothing far away
        double openSky = 1 - BlockedSky(v.mainBody, pos);
        double background = CosmicDose * openSky + SolarDose * sunlight;
        double pass = 1;
        double belts = 0;
        double surface = 0;
        var parts = new List<string>();

        // The vessel's body and every body it orbits: a planet's belts also reach its moons
        for (CelestialBody b = v.mainBody; b != null && !IsStar(b) && !IsCenter(b); b = b.referenceBody == b ? null : b.referenceBody)
        {
            BodyField f = Field(b);
            double rel = (pos - b.position).magnitude / b.Radius;     // distance in planet radii

            if (f.surfaceDose > 0)
            {
                double s = f.surfaceDose / (rel * rel);
                surface += s;
                parts.Add(string.Format(CultureInfo.InvariantCulture, "{0} surface {1:0.#####}", b.bodyName, s));
            }

            if (f.D <= 0)
                continue;

            if (rel < f.magnetosphere)
            {
                pass *= f.pass;
                r.magnetosphere = true;
                parts.Add(string.Format(CultureInfo.InvariantCulture, "{0} magnetosphere x{1:0.###}", b.bodyName, f.pass));
            }

            // Belts are a ring around the magnetic (here: rotation) equator, empty over the poles
            double lat = b.GetLatitude(pos) * Math.PI / 180;
            double cos2 = Math.Cos(lat) * Math.Cos(lat);
            double inner = f.innerPeak * Belt(rel, f.innerFrom, f.innerTo) * cos2;
            double outer = f.outerPeak * Belt(rel, f.outerFrom, f.outerTo) * cos2;

            if (inner > 0)
            {
                r.innerBelt = true;
                parts.Add(string.Format(CultureInfo.InvariantCulture, "{0} inner belt {1:0.####}", b.bodyName, inner));
            }

            if (outer > 0)
            {
                r.outerBelt = true;
                parts.Add(string.Format(CultureInfo.InvariantCulture, "{0} outer belt {1:0.####}", b.bodyName, outer));
            }

            belts += inner + outer;

            Log.Debug(string.Format(CultureInfo.InvariantCulture, "Radiation at {0}: {1:0.###} R, latitude {2:0.#}", b.bodyName, rel, lat * 180 / Math.PI));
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

        r.dose = Math.Max(MinDose, (background * pass + belts + surface) * atm);

        // Only for the log: compares the vessel's own pressure with the body's, to check GetPressureAtm during time warp
        if (main != null && main.atmosphere)
            parts.Add(string.Format(CultureInfo.InvariantCulture, "pressure check: vessel {0:0.###} kPa, body {1:0.###} kPa at {2:0} m, sea level {3:0.###} kPa",
                v.staticPressurekPa, main.GetPressure(v.altitude), v.altitude, main.atmospherePressureSeaLevel));

        r.detail = string.Format(CultureInfo.InvariantCulture,
            "{0:0.#####} rad/h: background {1:0.#####} (cosmic {2} + solar {3} x sunlight {4:0.###}; solarFlux {5:0.#} W/m², home {6:0.#}, distance-based {7:0.###}, directSunlight {8}) (open sky {17:0.###}) x pass {9:0.###} + belts {10:0.####} + surface {11:0.#####}, x atmosphere {12:0.#####} ({13:0.####} atm, air {16:0.####}{14}){15}",
            r.dose, background, CosmicDose, SolarDose, sunlight, v.solarFlux, PhysicsGlobals.SolarLuminosityAtHome, DistanceSunlight(v), v.directSunlight,
            pass, belts, surface, atm, pressure, main != null && (main.atmosphereContainsOxygen || main.ocean) ? ", oxygen/ocean" : "",
            parts.Count > 0 ? " [" + string.Join("; ", parts) + "]" : "", air, openSky);

        return r;
    }

    /// <summary>
    /// Part of the sky a body hides at <paramref name="pos"/>: (1 - sqrt(1 - (R/r)²)) / 2, so 0.5 at the surface and 0 far away
    /// </summary>
    private static double BlockedSky(CelestialBody body, Vector3d pos)
    {
        if (body == null || body.Radius <= 0)
            return 0;

        double ratio = Math.Min(1, body.Radius / (pos - body.position).magnitude);

        return (1 - Math.Sqrt(1 - ratio * ratio)) / 2;
    }

    /// <summary>
    /// The old (d_home / d)² sunlight, only logged to check whether solarFlux already holds the atmosphere
    /// </summary>
    private static double DistanceSunlight(Vessel v)
    {
        CelestialBody home = FlightGlobals.GetHomeBody();
        CelestialBody sun = Planetarium.fetch?.Sun;

        if (home == null || sun == null || home.orbit == null || v.distanceToSun <= 0)
            return double.NaN;

        double ratio = home.orbit.semiMajorAxis / v.distanceToSun;

        return ratio * ratio;
    }

    /// <summary>
    /// Belt profile: rises linearly over the first 30% of its width, full in the middle, falls over the last 30%
    /// </summary>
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
    internal static double MeasureTime(double dose)
    {
        return Clamp(MeasureTimeFactor * Math.Pow(Math.Max(dose, 1e-9), -MeasureTimeExponent), MinMeasureTime, MaxMeasureTime);
    }

    private static double Clamp(double x, double min, double max)
    {
        return x < min ? min : x > max ? max : x;
    }

    #endregion
}
