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

using LtScience.Windows;

namespace LtScience.Modules.Skylab;

/// <remarks>
/// The part menu events
/// </remarks>
public partial class SkylabExperiment
{
    #region KSP Events

    /// <summary>
    /// Open experiment GUI
    /// </summary>
    [KSPEvent(active = true, guiActive = true, guiName = "#autoLOC_LTech_Experiment_001")]
    public void OpenGui()
    {
        ToggleGUI();
    }

    /// <summary>
    /// Opens or closes this part's Skylab window and switches the PAW button text
    /// </summary>
    internal void ToggleGUI()
    {
        if (windowSkylab == null)
        {
            windowSkylab = gameObject.AddComponent<WindowSkylab>();
            windowSkylab.LabExp = this;
            Events[nameof(OpenGui)].guiName = "#autoLOC_LTech_Experiment_002";
        }
        else
        {
            Events[nameof(OpenGui)].guiName = "#autoLOC_LTech_Experiment_001";
            Destroy(windowSkylab);
            windowSkylab = null;
        }
    }

    /// <summary>
    /// A Kerbal on EVA takes all results into its own science container
    /// </summary>
    [KSPEvent(active = true, externalToEVAOnly = true, guiActive = false, guiActiveUnfocused = true, guiName = "#autoLOC_6004057", unfocusedRange = 2f)]
    public void EvaCollect()
    {
        GiveToEvaKerbal();
    }

    /// <summary>
    /// Part menu: shows the stored results
    /// </summary>
    [KSPEvent(active = true, guiActive = true, guiName = "#autoLOC_502204")]
    public void ReviewDataEvent()
    {
        ReviewData();
    }

    #endregion
}