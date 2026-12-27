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
using System.Reflection;

namespace LtScience.Utilities.Radiation;

/// <remarks>
/// Using Kerbalism's radiation when it is installed
/// </remarks>
internal static partial class RadiationModel
{
    #region Kerbalism

    // Kerbalism's API, bound once by reflection so L-Tech has no hard dependency on it; null = not available
    private static bool _kerbalismChecked;
    private static Func<bool> _kerbalismEnabled;
    private static Func<Vessel, double> _kerbalismRadiation;     // rad/s
    private static Func<Vessel, bool> _kerbalismInnerBelt;
    private static Func<Vessel, bool> _kerbalismOuterBelt;
    private static Func<Vessel, bool> _kerbalismMagnetosphere;
    private static Func<CelestialBody, bool> _kerbalismHasInnerBelt;
    private static Func<CelestialBody, bool> _kerbalismHasOuterBelt;

    private const string KerbalismBodyNode = "RadiationBody";
    private const string KerbalismInnerValue = "radiation_inner";

    /// <summary>
    /// Kerbalism's configs: rad/h in the middle of the inner belt, by body name; null = not read yet
    /// </summary>
    private static Dictionary<string, double> _kerbalismInnerDose;

    /// <summary>
    /// Finds KERBALISM.API in any loaded assembly (the plugin is named Kerbalism, but don't rely on it)
    /// </summary>
    private static void FindKerbalism()
    {
        if (_kerbalismChecked)
            return;

        _kerbalismChecked = true;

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
            _kerbalismEnabled = Bind<Func<bool>>(api, "RadiationEnabled", Type.EmptyTypes);
            _kerbalismRadiation = Bind<Func<Vessel, double>>(api, "Radiation", [typeof(Vessel)]);
            _kerbalismInnerBelt = Bind<Func<Vessel, bool>>(api, "InnerBelt", [typeof(Vessel)]);
            _kerbalismOuterBelt = Bind<Func<Vessel, bool>>(api, "OuterBelt", [typeof(Vessel)]);
            _kerbalismMagnetosphere = Bind<Func<Vessel, bool>>(api, "Magnetosphere", [typeof(Vessel)]);
            _kerbalismHasInnerBelt = Bind<Func<CelestialBody, bool>>(api, "HasInnerBelt", [typeof(CelestialBody)]);
            _kerbalismHasOuterBelt = Bind<Func<CelestialBody, bool>>(api, "HasOuterBelt", [typeof(CelestialBody)]);
        }
        catch (Exception e)
        {
            Log.Warning("Radiation: Kerbalism found, but its API could not be used: " + e.Message);
        }

        if (_kerbalismRadiation == null)
        {
            Log.Warning("Radiation: Kerbalism has no usable API.Radiation(Vessel), using L-Tech's own radiation model");
            return;
        }

        Log.Info("Radiation: Kerbalism found, its radiation is used" + (_kerbalismEnabled == null ? "" : _kerbalismEnabled() ? "" : " (radiation feature off in its profile: L-Tech's own model is used)"));
    }

    /// <summary>
    /// A fast delegate to a public static method of the API, or null when this Kerbalism version doesn't have it
    /// </summary>
    /// <typeparam name="T">The type of the delegate</typeparam>
    /// <param name="type">The API class</param>
    /// <param name="name">The name of the method</param>
    /// <param name="args">The types of its parameters</param>
    /// <returns>The delegate, or null</returns>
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

            return _kerbalismRadiation != null && (_kerbalismEnabled == null || _kerbalismEnabled());
        }
    }

    /// <summary>
    /// Whether Kerbalism gives the body a radiation belt
    /// </summary>
    /// <param name="body">The body</param>
    /// <returns>True when it has an inner or an outer belt; false when this Kerbalism version doesn't tell</returns>
    private static bool KerbalismHasBelt(CelestialBody body)
    {
        return (_kerbalismHasInnerBelt != null && _kerbalismHasInnerBelt(body)) || (_kerbalismHasOuterBelt != null && _kerbalismHasOuterBelt(body));
    }

    /// <summary>
    /// The field strength that fits Kerbalism's inner belt: the formula of our own inner belt, the other way around.
    /// Kerbalism's API doesn't tell how strong a belt is, its configs do.
    /// </summary>
    /// <param name="body">The body</param>
    /// <param name="field">The strength, 1 for the home world and 0 without an inner belt</param>
    /// <returns>False when there are no such configs</returns>
    private static bool KerbalismField(CelestialBody body, out double field)
    {
        field = 0;
        ReadKerbalismBodies();

        if (_kerbalismInnerDose.Count == 0)
            return false;

        double dose = KerbalismInnerDose(body);

        if (dose <= 0)
            return true;

        CelestialBody home = FlightGlobals.GetHomeBody();
        double homeDose = home == null ? 0 : KerbalismInnerDose(home);

        field = Math.Min(MaxField, Math.Pow(dose / (homeDose > 0 ? homeDose : InnerBeltPeak), 1 / InnerBeltExponent));

        return true;
    }

    /// <summary>
    /// The dose in the middle of the inner belt Kerbalism gives a body
    /// </summary>
    /// <param name="body">The body</param>
    /// <returns>rad/h, 0 without an inner belt</returns>
    private static double KerbalismInnerDose(CelestialBody body)
    {
        // The dose only counts when the shape Kerbalism uses for the body has an inner belt
        if (_kerbalismHasInnerBelt != null && !_kerbalismHasInnerBelt(body))
            return 0;

        return _kerbalismInnerDose.TryGetValue(body.bodyName, out double dose) ? dose : 0;
    }

    /// <summary>
    /// Reads Kerbalism's RadiationBody nodes once. Like Kerbalism, the first node of a body counts.
    /// </summary>
    private static void ReadKerbalismBodies()
    {
        if (_kerbalismInnerDose != null)
            return;

        _kerbalismInnerDose = [];

        ConfigNode[] nodes = GameDatabase.Instance == null ? null : GameDatabase.Instance.GetConfigNodes(KerbalismBodyNode);

        if (nodes == null)
            return;

        foreach (ConfigNode node in nodes)
        {
            string name = node.GetValue(NameValue);

            if (string.IsNullOrEmpty(name) || _kerbalismInnerDose.ContainsKey(name))
                continue;

            double dose = 0;
            node.TryGetValue(KerbalismInnerValue, ref dose);
            _kerbalismInnerDose[name] = dose;
        }

        Log.Debug($"Radiation: {_kerbalismInnerDose.Count} RadiationBody node(s) of Kerbalism read");
    }

    #endregion
}