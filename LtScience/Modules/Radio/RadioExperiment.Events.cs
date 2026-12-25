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

using KSP.Localization;

namespace LtScience.Modules.Radio;

/// <remarks>
/// The part menu events and the action groups
/// </remarks>
public partial class RadioExperiment
{
    #region Part menu and actions

    /// <summary>
    /// Part menu: listens to the radio waves around the body the vessel is at
    /// </summary>
    [KSPEvent(guiActive = true, guiName = "#autoLOC_LTech_Radio_Experiment")]
    public void ScanRadioWavesEvent()
    {
        WithAntenna(StartLocalScan);
    }

    /// <summary>
    /// The same button for a Kerbal on EVA next to the part; the scan runs on the part's own vessel, with its power
    /// </summary>
    [KSPEvent(active = false, externalToEVAOnly = true, guiActive = false, guiActiveUnfocused = true, unfocusedRange = 2f, guiName = "#autoLOC_LTech_Radio_Experiment")]
    public void ScanRadioWavesExternalEvent()
    {
        WithAntenna(StartLocalScan);
    }

    /// <summary>
    /// Action group: listens to the radio waves around the body the vessel is at
    /// </summary>
    /// <param name="param">What the action group sends (not used)</param>
    [KSPAction("#autoLOC_LTech_Radio_Experiment")]
    public void ScanRadioWavesAction(KSPActionParam param)
    {
        WithAntenna(StartLocalScan);
    }

    /// <summary>
    /// Part menu: radio astronomy, listens to the target body
    /// </summary>
    [KSPEvent(guiActive = false, guiName = "#autoLOC_LTech_Radio_Astronomy")]
    public void RadioAstronomyEvent()
    {
        TryAstronomy();
    }

    /// <summary>
    /// Action group: radio astronomy, on parts that can do it
    /// </summary>
    /// <param name="param">What the action group sends (not used)</param>
    [KSPAction("#autoLOC_LTech_Radio_Astronomy")]
    public void RadioAstronomyAction(KSPActionParam param)
    {
        if (!string.IsNullOrEmpty(astronomyExperimentID))
            TryAstronomy();
    }

    /// <summary>
    /// Part menu: listens to the radio traffic around
    /// </summary>
    [KSPEvent(guiActive = false, guiName = "#autoLOC_LTech_Radio_Traffic")]
    public void RadioTrafficEvent()
    {
        WithAntenna(StartTraffic);
    }

    /// <summary>
    /// Action group: radio traffic, on parts that can do it
    /// </summary>
    /// <param name="param">What the action group sends (not used)</param>
    [KSPAction("#autoLOC_LTech_Radio_Traffic")]
    public void RadioTrafficAction(KSPActionParam param)
    {
        if (!string.IsNullOrEmpty(trafficExperimentID))
            WithAntenna(StartTraffic);
    }

    /// <summary>
    /// Part menu: searches for the signal of the nearest anomaly
    /// </summary>
    [KSPEvent(guiActive = false, guiName = "#autoLOC_LTech_Radio_Signal")]
    public void SearchSignalsEvent()
    {
        WithAntenna(SearchSignals);
    }

    /// <summary>
    /// Action group: the signal search, on parts that can do it
    /// </summary>
    /// <param name="param">What the action group sends (not used)</param>
    [KSPAction("#autoLOC_LTech_Radio_Signal")]
    public void SearchSignalsAction(KSPActionParam param)
    {
        if (signalFinder)
            WithAntenna(SearchSignals);
    }

    /// <summary>
    /// Also for a Kerbal on EVA next to the part, who can start listening too
    /// </summary>
    [KSPEvent(active = false, guiActive = true, guiActiveUnfocused = true, externalToEVAOnly = true, unfocusedRange = 2f, guiName = "#autoLOC_LTech_Radio_Stop")]
    public void StopListeningEvent()
    {
        StopScan(Localizer.Format("#autoLOC_LTech_Radio_StopManual"));
    }

    /// <summary>
    /// Part menu: shows the stored results
    /// </summary>
    [KSPEvent(active = true, guiActive = true, guiName = "#autoLOC_502204")]
    public void ReviewDataEvent()
    {
        ReviewData();
    }

    /// <summary>
    /// A Kerbal on EVA takes all results into its own science container
    /// </summary>
    [KSPEvent(active = true, externalToEVAOnly = true, guiActive = false, guiActiveUnfocused = true, guiName = "#autoLOC_6004057", unfocusedRange = 2f)]
    public void EvaCollect()
    {
        GiveToEvaKerbal();
    }

    #endregion
}