/*
 * L-Tech Scientific Industries Continued
 * Copyright © 2015-2018, Arne Peirs (Olympic1)
 * Copyright © 2016-2018, Jonathan Bayer (linuxgurugamer)
 * 
 * Kerbal Space Program is Copyright © 2011-2018 Squad. See https://kerbalspaceprogram.com/.
 * This project is in no way associated with nor endorsed by Squad.
 * 
 * This file is part of Olympic1's L-Tech (Continued). Original author of L-Tech is 'ludsoe' on the KSP Forums.
 * This file was not part of the original L-Tech but was written by Arne Peirs.
 * Copyright © 2015-2018, Arne Peirs (Olympic1)
 * 
 * Continues to be licensed under the MIT License.
 * See <https://opensource.org/licenses/MIT> for full details.
 */

using System;
using KSP.Localization;
using KSP.UI.Dialogs;
using LtScience.Windows;
using UnityEngine;

using static LtScience.Addon;

namespace LtScience.Utilities
{
    internal static class Utils
    {
        #region Messages

        // Message at the top of the screen for 6 seconds
        internal static void DisplayScreenMsg(string msg)
        {
            ScreenMessage sMsg = new ScreenMessage(msg, 6f, ScreenMessageStyle.UPPER_CENTER);
            ScreenMessages.PostScreenMessage(sMsg);
        }

#endregion

#region Condition methods


        // Pause menu in flight, or the Space Center's pause menu (PauseMenu throws outside flight)
        internal static bool IsPauseMenuOpen()
        {
            try
            {
                return PauseMenu.isOpen;
            }
            catch
            {
                try
                {
                    return KSCPauseMenu.Instance.isActiveAndEnabled;
                }
                catch
                {
                    return false;
                }
            }
        }

        // True when the vessel is on Kerbin or still inside its atmosphere: too "boring" for the Skylab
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

        // Whether experiment expId can run in the vessel's current situation. If not, msg lists
        // the situations where it can ("Vessel must be (one of): landed, in space").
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

#region Resources

        // Amount of a resource the part can reach through the vessel's resource flow (0 for an unknown resource)
        internal static double ResourceAvailable(this Part part, string resourceName)
        {
            PartResourceDefinition resource = PartResourceLibrary.Instance.GetDefinition(resourceName);
            if (resource == null)
                return 0;

            part.GetConnectedResourceTotals(resource.id, out double amount, out double maxAmount);
            return amount;
        }
#endregion
    }
}
