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
using System.Collections.Generic;
using KSP.Localization;
using KSP.UI.TooltipTypes;

namespace LtScience.Utilities;

/// <summary>
/// Helpers shared by the parts and windows: part info, messages, tooltips, resources, situations and texts.
/// </summary>
internal static class Utils
{
    /// <summary>
    /// The resource name of ElectricCharge
    /// </summary>
    internal const string EC = "ElectricCharge";

    #region Part info

    /// <summary>
    /// Displays "Requires:" in orange, then the lines: like the part info of stock experiments that use a resource.
    /// </summary>
    /// <param name="lines">The lines below the heading</param>
    /// <returns>The text for the part info</returns>
    internal static string Requires(params string[] lines)
    {
        return $"\n<b><color=orange>{Localizer.Format("#autoLOC_244332")}</color></b>\n" + string.Concat(lines);
    }

    /// <summary>
    /// Displays "- Electric Charge: 1/sec." in the part info, like stock.
    /// </summary>
    /// <param name="resourceName">The resource</param>
    /// <param name="rate">The amount per second</param>
    /// <returns>The line for the part info</returns>
    internal static string EcPerSecond(string resourceName, double rate)
    {
        return Localizer.Format("#autoLOC_244197", ResourceDisplayName(resourceName), rate.ToString("0.##", CultureInfo.CurrentCulture));
    }

    /// <summary>
    /// Displays "- Film: 1 per picture." in the part info, like stock.
    /// </summary>
    /// <param name="name">The localized name of what a picture uses</param>
    /// <param name="amount">The amount per picture</param>
    /// <returns>The line for the part info</returns>
    internal static string FilmPerPicture(string name, double amount)
    {
        return Localizer.Format("#autoLOC_LTech_PerPicture", name, amount.ToString("0.##", CultureInfo.CurrentCulture));
    }

    /// <summary>
    /// The localized name of a resource, or its internal name when it has none.
    /// </summary>
    /// <param name="resourceName">The resource</param>
    /// <returns>Its name for the player</returns>
    internal static string ResourceDisplayName(string resourceName)
    {
        PartResourceDefinition definition = PartResourceLibrary.Instance == null ? null : PartResourceLibrary.Instance.GetDefinition(resourceName);

        return definition?.displayName.LocalizeRemoveGender() ?? resourceName;
    }

    #endregion

    #region Messages

    /// <summary>
    /// Message at the top of the screen for 6 seconds.
    /// </summary>
    /// <param name="msg">The localized message</param>
    internal static void DisplayScreenMsg(string msg)
    {
        ScreenMessage sMsg = new(msg, 6f, ScreenMessageStyle.UPPER_CENTER);
        ScreenMessages.PostScreenMessage(sMsg);
    }

    #endregion

    #region Dialogs

    /// <summary>
    /// Makes the tooltipText of dialog items show: the stock buttons and toggles have no tooltip controller of their own.
    /// Call after the dialog is spawned (the items then have their uiItem).
    /// </summary>
    /// <param name="items">The dialog items, searched with their children</param>
    internal static void AddTooltips(IEnumerable<DialogGUIBase> items)
    {
        if (items == null)
            return;

        Tooltip_Text prefab = AssetBase.GetPrefab<Tooltip_Text>("Tooltip_Text");

        foreach (DialogGUIBase item in items)
        {
            if (item == null)
                continue;

            if (!string.IsNullOrEmpty(item.tooltipText) && item.uiItem != null && prefab != null)
            {
                // No ?? here: it skips Unity's own null check on destroyed objects
                TooltipController_Text tooltip = item.uiItem.GetComponent<TooltipController_Text>();

                if (tooltip == null)
                    tooltip = item.uiItem.AddComponent<TooltipController_Text>();
                tooltip.prefab = prefab;
                tooltip.textString = item.tooltipText;
            }

            AddTooltips(item.children);
        }
    }

    #endregion

    #region Resources

    /// <summary>
    /// Amount of a resource the part can reach through the vessel's resource flow, plus its own tank when its flow is off (0 for an unknown resource).
    /// </summary>
    /// <param name="part">The part</param>
    /// <param name="resourceName">The resource</param>
    /// <returns>The amount it can use</returns>
    internal static double ResourceAvailable(this Part part, string resourceName)
    {
        if (IsFreeResource(resourceName))
            return double.PositiveInfinity;

        PartResourceDefinition resource = PartResourceLibrary.Instance.GetDefinition(resourceName);

        if (resource == null)
            return 0;

        // Only the flowing amounts: a tank with its flow off is not counted
        part.GetConnectedResourceTotals(resource.id, out double amount, out double maxAmount);

        return amount + LockedAmount(part, resourceName);
    }

    /// <summary>
    /// True when a cheat (Alt+F12) makes this resource free: Infinite Electricity for ElectricCharge,
    /// Infinite Propellant for every other resource (the L-Tech resources and the Skylab's own LiquidFuel, which stock does not cover).
    /// </summary>
    /// <param name="resourceName">The resource</param>
    /// <returns>True when it costs nothing now</returns>
    internal static bool IsFreeResource(string resourceName)
    {
        return resourceName == EC ? CheatOptions.InfiniteElectricity : CheatOptions.InfinitePropellant;
    }

    /// <summary>
    /// RequestResource that honours the Infinite Electricity and Infinite Propellant cheats: a free resource is handed out without draining anything.
    /// The part's own tank is used first when its flow is off (the Skylab's LiquidFuel: engines cannot reach it, the Skylab can).
    /// </summary>
    /// <param name="part">The part</param>
    /// <param name="resourceName">The resource</param>
    /// <param name="amount">The amount wanted</param>
    /// <returns>The amount received</returns>
    internal static double TakeResource(this Part part, string resourceName, double amount)
    {
        if (IsFreeResource(resourceName))
            return amount;

        double taken = 0;
        PartResource partResource = part.Resources.Get(resourceName);

        if (partResource is { flowState: false, amount: > 0 })
        {
            taken = Math.Min(partResource.amount, amount);
            partResource.amount -= taken;
            amount -= taken;
        }

        return amount > 0 ? taken + part.RequestResource(resourceName, amount) : taken;
    }

    /// <summary>
    /// What the part holds itself of a resource whose flow is off (0 when the flow is on).
    /// </summary>
    /// <param name="part">The part</param>
    /// <param name="resourceName">The resource</param>
    /// <returns>The amount in its own locked tank</returns>
    private static double LockedAmount(Part part, string resourceName)
    {
        PartResource partResource = part.Resources.Get(resourceName);

        return partResource is { flowState: false } ? partResource.amount : 0;
    }

    #endregion

    #region Condition methods

    /// <summary>
    /// True when the vessel is on the home world or still inside its atmosphere: too "boring" for the Skylab, unless the savegame setting allows it.
    /// </summary>
    /// <param name="vessel">The vessel</param>
    /// <param name="msg">Also show the reason as a screen message</param>
    /// <returns>True when the Skylab cannot work here</returns>
    internal static bool CheckBoring(Vessel vessel, bool msg = false)
    {
        // The savegame setting lets the Skylab work at home too
        if (LTech_1.Current?.skylabAtHome == true)
            return false;

        if (vessel.orbit.referenceBody == Planetarium.fetch.Home &&
            (vessel.situation == Vessel.Situations.PRELAUNCH ||
             vessel.situation == Vessel.Situations.LANDED ||
             vessel.situation == Vessel.Situations.SPLASHED ||
             vessel.altitude <= vessel.orbit.referenceBody.atmosphereDepth)
           )
        {
            if (msg)
                DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Util_001"));

            return true;
        }

        return false;
    }

    /// <summary>
    /// Whether experiment <paramref name="expId"/> can run in the vessel's current situation.
    /// If not, <paramref name="msg"/> lists the situations where it can ("Vessel must be (one of): landed, in space").
    /// </summary>
    /// <param name="vessel">The vessel</param>
    /// <param name="expId">The experiment id</param>
    /// <param name="msg">Gets the message when it cannot run</param>
    /// <returns>True when it can run</returns>
    internal static bool CanRunExperiment(Vessel vessel, string expId, ref string msg)
    {
        ScienceExperiment labExp = ResearchAndDevelopment.GetExperiment(expId);

        if (labExp == null)
        {
            msg = "";
            return false;
        }

        if (labExp.IsAvailableWhile(ScienceUtil.GetExperimentSituation(vessel), vessel.mainBody))
            return true;

        msg = Localizer.Format("#autoLOC_LTech_Util_002");
        uint mask = labExp.situationMask;

        if ((mask & (uint)ExperimentSituations.SrfLanded) != 0)
            msg += Localizer.Format("#autoLOC_LTech_Util_003");

        if ((mask & (uint)ExperimentSituations.SrfSplashed) != 0)
            msg += Localizer.Format("#autoLOC_LTech_Util_004");

        if ((mask & (uint)(ExperimentSituations.FlyingLow | ExperimentSituations.FlyingHigh)) != 0)
            msg += Localizer.Format("#autoLOC_LTech_Util_005");

        if ((mask & (uint)(ExperimentSituations.InSpaceLow | ExperimentSituations.InSpaceHigh)) != 0)
            msg += Localizer.Format("#autoLOC_LTech_Util_006");

        // Drop the trailing ", " of the last item
        msg = msg.TrimEnd(' ', ',');

        return false;
    }

    #endregion

    #region Text and situation

    /// <summary>
    /// A duration for the screen: "2 min 5 s" from a minute on, else "45 s" (rounded up to whole seconds).
    /// </summary>
    /// <param name="seconds">The duration in seconds</param>
    /// <returns>The localized text</returns>
    internal static string FormatDuration(double seconds)
    {
        int total = (int)Math.Ceiling(seconds);

        return total >= 60 ? Localizer.Format("#autoLOC_LTech_Radio_MinSec", total / 60, total % 60) : Localizer.Format("#autoLOC_LTech_Radio_Sec", total);
    }

    /// <summary>
    /// The biome of the vessel for science: the KSC building it stands on, else the biome under it.
    /// </summary>
    /// <param name="vessel">The vessel</param>
    /// <returns>The biome name</returns>
    internal static string CurrentBiome(Vessel vessel)
    {
        if (!string.IsNullOrEmpty(vessel.landedAt))
            return Vessel.GetLandedAtString(vessel.landedAt);

        return ScienceUtil.GetExperimentBiome(vessel.mainBody, vessel.latitude, vessel.longitude);
    }

    #endregion
}