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
using System.Collections.Generic;

namespace LtScience.Utilities.Radiation;

/// <remarks>
/// The BODY blocks of Radiation.cfg
/// </remarks>
internal static partial class RadiationModel
{
    #region Settings

    // Node and value names in Radiation.cfg
    private const string RadiationNode = "LTECH_RADIATION";
    private const string BodyNode = "BODY";
    private const string NameValue = "name";
    private const string FieldValue = "field";
    private const string SurfaceDoseValue = "surfaceDose";

    // Doses in rad/h. A dose of 1 rad/h is roughly a strong radiation belt.
    private const double CosmicDose = 0.015;          // cosmic rays in open space, from all directions (a body below blocks part of them)
    private const double SolarDose = 0.01;            // sunlight at the home world's distance, 0 in a planet's shadow
    private const double InnerBeltPeak = 10;          // middle of the inner belt of a home-like field, more for stronger fields
    private const double InnerBeltExponent = 1.3;     // how fast the inner belt gets stronger with the field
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

    // BODY blocks by body name, case-insensitive
    private static readonly Dictionary<string, RadiationBodyOverride> Overrides = new(StringComparer.OrdinalIgnoreCase);
    private static bool _settingsLoaded;

    /// <summary>
    /// Reads the BODY blocks of every LTECH_RADIATION node once
    /// </summary>
    private static void LoadSettings()
    {
        if (_settingsLoaded)
            return;

        _settingsLoaded = true;
        Overrides.Clear();

        ConfigNode[] nodes = GameDatabase.Instance == null ? null : GameDatabase.Instance.GetConfigNodes(RadiationNode);

        if (nodes == null)
            return;

        // Later nodes (patches) win over earlier ones
        foreach (ConfigNode node in nodes)
        {
            foreach (ConfigNode b in node.GetNodes(BodyNode))
            {
                string name = b.GetValue(NameValue);

                if (string.IsNullOrEmpty(name))
                {
                    Log.Warning("Radiation: BODY block without a name is ignored");
                    continue;
                }

                // Several blocks for the same body are merged, the last value wins
                if (!Overrides.TryGetValue(name, out RadiationBodyOverride o))
                    Overrides[name] = o = new RadiationBodyOverride();

                b.TryGetValue(FieldValue, ref o.Field);
                b.TryGetValue(SurfaceDoseValue, ref o.SurfaceDose);
            }
        }

        Log.Debug($"Radiation: {Overrides.Count} BODY override(s): {string.Join(", ", Overrides.Keys)}");
    }

    /// <summary>
    /// The BODY block of a body: by its internal name or its displayed name
    /// </summary>
    /// <param name="body">The body</param>
    /// <returns>Its settings, or null</returns>
    private static RadiationBodyOverride FindOverride(CelestialBody body)
    {
        if (Overrides.TryGetValue(body.bodyName, out RadiationBodyOverride o))
            return o;

        string display = body.displayName.LocalizeRemoveGender();

        return Overrides.TryGetValue(display, out o) ? o : null;
    }

    #endregion
}