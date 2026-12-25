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

namespace LtScience.Modules.Radiation;

/// <remarks>
/// The part menu events and the action group
/// </remarks>
public partial class ModuleRadiationSensor
{
    #region Part menu and actions

    /// <summary>
    /// Part menu: starts a measurement
    /// </summary>
    [KSPEvent(guiActive = true, guiName = "#autoLOC_LTech_RadiationSensor_Experiment")]
    public void MeasureEvent()
    {
        StartMeasuring();
    }

    /// <summary>
    /// The same button for a Kerbal on EVA next to the part; the measurement runs on the part's own vessel
    /// </summary>
    [KSPEvent(active = false, externalToEVAOnly = true, guiActive = false, guiActiveUnfocused = true, unfocusedRange = 2f, guiName = "#autoLOC_LTech_RadiationSensor_Experiment")]
    public void MeasureExternalEvent()
    {
        StartMeasuring();
    }

    /// <summary>
    /// Action group: starts a measurement
    /// </summary>
    /// <param name="param">What the action group sends (not used)</param>
    [KSPAction("#autoLOC_LTech_RadiationSensor_Experiment")]
    public void MeasureAction(KSPActionParam param)
    {
        StartMeasuring();
    }

    /// <summary>
    /// Also for a Kerbal on EVA next to the part, who can start a measurement too
    /// </summary>
    [KSPEvent(active = false, guiActive = true, guiActiveUnfocused = true, externalToEVAOnly = true, unfocusedRange = 2f, guiName = "#autoLOC_LTech_Radiation_Stop")]
    public void StopEvent()
    {
        Stop(Localizer.Format("#autoLOC_LTech_Radiation_StopManual"));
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