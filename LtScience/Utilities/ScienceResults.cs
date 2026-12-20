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

using CommNet;
using KSP.Localization;
using KSP.UI.Screens.Flight.Dialogs;
using UnityEngine;

namespace LtScience.Utilities;

/// <summary>
/// The stock experiment result dialog and its transmit / lab actions, for part modules that store their own results (Skylab, radios).
/// </summary>
internal static class ScienceResults
{
    /// <summary>
    /// Shows the result dialog with discard, keep, transmit and lab buttons.
    /// </summary>
    /// <param name="part"></param>
    /// <param name="experimentData"></param>
    /// <param name="onDiscardData"></param>
    /// <param name="onKeepData"></param>
    /// <param name="onTransmitData"></param>
    /// <param name="onSendToLab"></param>
    /// <param name="extraText">Optional line added below the experiment's result text (a measured value, for example)</param>
    internal static ExperimentsResultDialog Show(Part part, ScienceData experimentData, Callback<ScienceData> onDiscardData, Callback<ScienceData> onKeepData, Callback<ScienceData> onTransmitData, Callback<ScienceData> onSendToLab, string extraText = null)
    {
        var labSearch = new ScienceLabSearch(part.vessel, experimentData);
        var page = new ExperimentResultDialogPage(part, experimentData, experimentData.baseTransmitValue, experimentData.transmitBonus, false, string.Empty, false, labSearch, onDiscardData, onKeepData, onTransmitData, onSendToLab);

        // The page fills resultText from the experiment's RESULTS in its constructor; the dialog shows it later
        if (!string.IsNullOrEmpty(extraText))
            page.resultText = string.IsNullOrEmpty(page.resultText) ? extraText : page.resultText + "\n\n" + extraText;

        return ExperimentsResultDialog.DisplayResult(page);
    }

    /// <summary>
    /// Sends the data with the vessel's best antenna. Without one, explains why (CommNet or not) and returns false.
    /// </summary>
    /// <param name="vessel"></param>
    /// <param name="experimentData"></param>
    internal static bool Transmit(Vessel vessel, ScienceData experimentData)
    {
        IScienceDataTransmitter transmitter = ScienceUtil.GetBestTransmitter(vessel);

        if (transmitter != null)
        {
            transmitter.TransmitData([experimentData]);
            return true;
        }

        Utils.DisplayScreenMsg(Localizer.Format(CommNetScenario.CommNetEnabled ? "#autoLOC_237738" : "#autoLOC_237740"));

        return false;
    }

    /// <summary>
    /// Hands the data to a Mobile Processing Lab on the vessel that accepts it; false (with the stock message) if there is none.
    /// </summary>
    /// <param name="owner"></param>
    /// <param name="vessel"></param>
    /// <param name="experimentData"></param>
    internal static bool SendToLab(MonoBehaviour owner, Vessel vessel, ScienceData experimentData)
    {
        var labSearch = new ScienceLabSearch(vessel, experimentData);

        if (!labSearch.NextLabForDataFound)
        {
            labSearch.PostErrorToScreen();
            return false;
        }

        owner.StartCoroutine(labSearch.NextLabForData.ProcessData(experimentData));

        return true;
    }
}