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
using KSP.Localization;
using KSP.UI.TooltipTypes;

namespace LtScience.Utilities;

internal static class Utils
{
    /// <summary>
    /// "Requires:" in orange, then the lines: like the part info of stock experiments that use a resource
    /// </summary>
    internal static string Requires(params string[] lines)
    {
        return $"\n<b><color=orange>{Localizer.Format("#autoLOC_244332")}</color></b>\n" + string.Concat(lines);
    }

    /// <summary>
    /// "- Electric Charge: 1/sec.", like stock
    /// </summary>
    internal static string PerSecond(string resourceName, double rate)
    {
        return Localizer.Format("#autoLOC_244197", ResourceDisplayName(resourceName), rate.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// "- Film: 1 per picture."
    /// </summary>
    internal static string PerPicture(string name, double amount)
    {
        return Localizer.Format("#autoLOC_LTech_PerPicture", name, amount.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
    }

    internal static string ResourceDisplayName(string resourceName)
    {
        return PartResourceLibrary.Instance?.GetDefinition(resourceName)?.displayName.LocalizeRemoveGender() ?? resourceName;
    }

    #region Messages

    /// <summary>
    /// Message at the top of the screen for 6 seconds
    /// </summary>
    /// <param name="msg"></param>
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
    /// <param name="items"></param>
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
                TooltipController_Text tooltip = item.uiItem.GetComponent<TooltipController_Text>() ?? item.uiItem.AddComponent<TooltipController_Text>();
                tooltip.prefab = prefab;
                tooltip.textString = item.tooltipText;
            }

            AddTooltips(item.children);
        }
    }

    #endregion

    #region Resources

    /// <summary>
    /// Amount of a resource the part can reach through the vessel's resource flow (0 for an unknown resource)
    /// </summary>
    /// <param name="part"></param>
    /// <param name="resourceName"></param>
    /// <returns></returns>
    internal static double ResourceAvailable(this Part part, string resourceName)
    {
        if (IsFreeResource(resourceName))
            return double.PositiveInfinity;

        PartResourceDefinition resource = PartResourceLibrary.Instance.GetDefinition(resourceName);

        if (resource == null)
            return 0;

        part.GetConnectedResourceTotals(resource.id, out double amount, out double maxAmount);

        return amount;
    }

    /// <summary>
    /// True when the Infinite Electricity cheat (Alt+F12) makes this resource free
    /// </summary>
    /// <param name="resourceName"></param>
    /// <returns></returns>
    internal static bool IsFreeResource(string resourceName)
    {
        return CheatOptions.InfiniteElectricity && resourceName == "ElectricCharge";
    }

    /// <summary>
    /// RequestResource that honours the Infinite Electricity cheat: free electric charge is handed out without draining anything
    /// </summary>
    /// <param name="part"></param>
    /// <param name="resourceName"></param>
    /// <param name="amount"></param>
    /// <returns>The amount received</returns>
    internal static double TakeResource(this Part part, string resourceName, double amount)
    {
        return IsFreeResource(resourceName) ? amount : part.RequestResource(resourceName, amount);
    }

    #endregion

    #region Condition methods

    /// <summary>
    /// True when the vessel is on Kerbin or still inside its atmosphere: too "boring" for the Skylab
    /// </summary>
    /// <param name="vessel"></param>
    /// <param name="msg"></param>
    /// <returns></returns>
    internal static bool CheckBoring(Vessel vessel, bool msg = false)
    {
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
    /// Whether experiment expId can run in the vessel's current situation. If not, msg lists the situations where it can ("Vessel must be (one of): landed, in space").
    /// </summary>
    /// <param name="vessel"></param>
    /// <param name="expId"></param>
    /// <param name="msg"></param>
    /// <returns></returns>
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
}