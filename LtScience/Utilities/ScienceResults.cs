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

using System.Collections.Generic;
using KSP.Localization;
using KSP.UI.Screens.Flight.Dialogs;
using UnityEngine;

namespace LtScience.Utilities
{
    /// <summary>
    /// The stock experiment result dialog and its transmit / lab actions, for part modules that
    /// store their own results (Skylab, radios).
    /// </summary>
    internal static class ScienceResults
    {
        /// <summary>Shows the result dialog with discard, keep, transmit and lab buttons.</summary>
        internal static ExperimentsResultDialog Show(Part part, ScienceData data, Callback<ScienceData> onDiscard, Callback<ScienceData> onKeep,
            Callback<ScienceData> onTransmit, Callback<ScienceData> onSendToLab)
        {
            var labSearch = new ScienceLabSearch(part.vessel, data);
            return ExperimentsResultDialog.DisplayResult(new ExperimentResultDialogPage(
                part, data, data.baseTransmitValue, data.transmitBonus, false, string.Empty, false, labSearch,
                onDiscard, onKeep, onTransmit, onSendToLab));
        }

        /// <summary>Sends the data with the vessel's best antenna. Without one, explains why (CommNet or not) and returns false.</summary>
        internal static bool Transmit(Vessel vessel, ScienceData data)
        {
            IScienceDataTransmitter transmitter = ScienceUtil.GetBestTransmitter(vessel);
            if (transmitter != null)
            {
                transmitter.TransmitData(new List<ScienceData> { data });
                return true;
            }

            Utils.DisplayScreenMsg(Localizer.Format(CommNet.CommNetScenario.CommNetEnabled ? "#autoLOC_237738" : "#autoLOC_237740"));
            return false;
        }

        /// <summary>Hands the data to a Mobile Processing Lab on the vessel that accepts it; false (with the stock message) if there is none.</summary>
        internal static bool SendToLab(MonoBehaviour owner, Vessel vessel, ScienceData data)
        {
            var labSearch = new ScienceLabSearch(vessel, data);
            if (!labSearch.NextLabForDataFound)
            {
                labSearch.PostErrorToScreen();
                return false;
            }

            owner.StartCoroutine(labSearch.NextLabForData.ProcessData(data));
            return true;
        }
    }
}
