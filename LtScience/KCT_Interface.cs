/*
 * L-Tech Scientific Industries Continued
 * Copyright © 2015-2026, Arne Peirs (Olympic1)
 * Copyright © 2016-2026, Jonathan Bayer (linuxgurugamer)
 *
 * Kerbal Space Program is Copyright © 2011-2022 Squad. See https://kerbalspaceprogram.com/.
 * This project is in no way associated with nor endorsed by Squad.
 *
 * This file is part of Olympic1's L-Tech (Continued). Original author of L-Tech is 'ludsoe' on the KSP Forums.
 * This file was not part of the original L-Tech but was written by Jonathan Bayer.
 * Copyright © 2015-2026, Jonathan Bayer (linuxgurugamer)
 *
 * Continues to be licensed under the MIT License.
 * See <https://opensource.org/licenses/MIT> for full details.
 */

using System;
using System.Globalization;
using System.Reflection;
using LtScience.Utilities;

namespace LtScience;

/// <summary>
/// Optional Kerbal Construction Time integration, read through reflection so L-Tech neither needs KCT to build nor to run.
/// Without KCT the adjustment is always 1.
/// </summary>
public static class KCT_Interface
{
    // The KCT assembly and the class that holds its points
    private const string KctAssembly = "KerbalConstructionTime";
    private const string KctGameStates = "KerbalConstructionTime.KCT_GameStates";

    // KCT was looked for; its properties, or null when it is not there
    private static bool _initialized;
    private static PropertyInfo _enabled;
    private static PropertyInfo _sciencePointsAllocated;
    private static PropertyInfo _techUpgradePointsAllocated;

    /// <summary>
    /// Kerbal Construction Time is installed.
    /// </summary>
    public static bool HasKCT
    {
        get
        {
            Init();
            return _enabled != null;
        }
    }

    /// <summary>
    /// Finds the KCT values by reflection, once.
    /// </summary>
    private static void Init()
    {
        if (_initialized)
            return;

        _initialized = true;

        Type gameStates = Mods.FindType(KctAssembly, KctGameStates);

        if (gameStates == null)
            return;

        const BindingFlags flags = BindingFlags.Public | BindingFlags.Static;
        PropertyInfo enabled = gameStates.GetProperty("Enabled", flags);
        PropertyInfo science = gameStates.GetProperty("SciencePointsAllocated", flags);
        PropertyInfo techUpgrade = gameStates.GetProperty("TechUpgradePointsAllocated", flags);

        if (enabled == null || science == null || techUpgrade == null)
        {
            Log.Warning("Kerbal Construction Time found, but its KCT_GameStates API is not the expected one. KCT integration disabled.");
            return;
        }

        _enabled = enabled;
        _sciencePointsAllocated = science;
        _techUpgradePointsAllocated = techUpgrade;
        Log.Info("Kerbal Construction Time found, KCT integration enabled.");
    }

    /// <summary>
    /// The value of a static KCT property as a number.
    /// </summary>
    /// <param name="property">The static property</param>
    /// <returns>Its value</returns>
    private static double GetDouble(PropertyInfo property)
    {
        return Convert.ToDouble(property.GetValue(null, null), CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// The experiment speed from the KCT research and development points, as the L-Tech settings choose them; 1 when KCT is off.
    /// </summary>
    /// <returns>The speed factor</returns>
    private static double KCTAdjustment()
    {
        if (!(bool)_enabled.GetValue(null, null))
            return 1f;

        LTech_2 settings = HighLogic.CurrentGame.Parameters.CustomParams<LTech_2>();

        // Neither KCT value used: no multiplier
        if (!settings.useKCTDevelopment && !settings.useKCTResearch)
            return 1f;

        double kctTotals = 0;

        if (settings.useKCTDevelopment)
            kctTotals = GetDouble(_sciencePointsAllocated);

        if (settings.useKCTResearch)
            kctTotals += GetDouble(_techUpgradePointsAllocated);

        // More points make it faster, but each point adds less than the one before
        return settings.efficiencyMultiplierAdjustment * (kctTotals + 1) * Math.Log(1 + 1 / (0.1 * (kctTotals + 1)));
    }

    /// <summary>
    /// The speed factor for the Skylab experiments: from KCT when it is used, else 1.
    /// </summary>
    /// <returns>The speed factor, 1 for normal speed</returns>
    public static double ResearchTimeAdjustment()
    {
        try
        {
            if (HasKCT && HighLogic.CurrentGame.Parameters.CustomParams<LTech_2>().useEfficiencyMultiplier)
                return KCTAdjustment();
        }
        catch (Exception ex)
        {
            Log.Error("KCT error, msg: " + ex.Message);
        }

        return 1f;
    }
}