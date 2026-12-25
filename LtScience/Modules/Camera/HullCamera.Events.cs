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

using System.Collections.Generic;
using System.Linq;
using KSP.Localization;
using LtScience.Utilities;
using UnityEngine;

namespace LtScience.Modules.Camera;

/// <remarks>
/// The part menu events and the action groups
/// </remarks>
internal partial class HullCamera
{
    #region KSP Events

    /// <summary>
    /// Part menu: looks through this camera
    /// </summary>
    [KSPEvent(guiActive = true, guiName = "#autoLOC_LTech_Hullcam_003")]
    public void ActivateCameraEvent()
    {
        ActivateCamera();
    }

    /// <summary>
    /// Part menu: takes a picture (only while looking through the camera)
    /// </summary>
    /// <remarks>
    /// An own name: reusing the stock DeployExperiment / DeployAction names registers both versions (log: "already defined")
    /// </remarks>
    [KSPEvent(guiActive = false, guiName = "#autoLOC_LTech_Hullcam_004")]
    public void TakePictureEvent()
    {
        BeginPic();
    }

    /// <summary>
    /// Part menu of a telescope: makes the way it looks the front of the vessel, so SAS can point it at the target, also when it is mounted sideways.
    /// A telescope looks along the up axis of its part, which is what stock takes as the front.
    /// </summary>
    [KSPEvent(guiActive = false, guiName = "#autoLOC_6001447")]
    public void ControlFromHereEvent()
    {
        vessel.SetReferenceTransform(part);
    }

    /// <summary>
    /// Part menu: shows the stored pictures
    /// </summary>
    [KSPEvent(active = true, guiActive = false, guiName = "#autoLOC_502204")]
    public void ReviewDataEvent()
    {
        ReviewData();
    }

    /// <summary>
    /// A Kerbal on EVA takes all pictures into its own science container
    /// </summary>
    [KSPEvent(active = false, externalToEVAOnly = true, guiActive = false, guiActiveUnfocused = true, guiName = "#autoLOC_6004057", unfocusedRange = 2f)]
    public void EvaCollect()
    {
        ModuleScienceContainer evaCont = FlightGlobals.ActiveVessel.FindPartModulesImplementing<ModuleScienceContainer>().FirstOrDefault();

        GiveToKerbal(evaCont);
    }

    /// <summary>
    /// Gives the pictures to a Kerbal on EVA, who keeps only the best picture of each subject:
    /// a second one would pay part of the science again, and a command pod takes only one anyway
    /// </summary>
    /// <param name="kerbal">The science container of the Kerbal, or null</param>
    private void GiveToKerbal(ModuleScienceContainer kerbal)
    {
        if (kerbal == null || _storedData.Count == 0)
            return;

        foreach (ScienceData data in _storedData.ToList())
        {
            ScienceData held = kerbal.GetData().FirstOrDefault(d => d.subjectID == data.subjectID);

            if (held == null)
                continue;

            // The amount says what a picture pays: the bigger one is the better picture
            if (held.dataAmount >= data.dataAmount)
            {
                DumpData(data);
                Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Hullcam_KerbalHasBetter", data.title));
            }
            else
            {
                kerbal.DumpData(held);
                Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Hullcam_KerbalReplaced", data.title));
            }
        }

        // StoreData calls our DumpData for each picture it takes; what it refuses stays here
        if (_storedData.Count > 0)
            kerbal.StoreData([this], false);
    }

    /// <summary>
    /// A Kerbal on EVA loads a film magazine from its inventory: one magazine loads right away, more give a choice
    /// </summary>
    [KSPEvent(active = false, externalToEVAOnly = true, guiActive = false, guiActiveUnfocused = true, guiName = "#autoLOC_LTech_Hullcam_ChangeFilm", unfocusedRange = 2f)]
    public void ChangeFilmEvent()
    {
        ModuleInventoryPart inventory = KerbalInventory();
        List<int> slots = MagazineSlots(inventory);

        if (slots.Count == 0)
        {
            Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Hullcam_NoMagazine"));
            return;
        }

        if (slots.Count == 1)
        {
            ChangeFilm(inventory, slots[0]);
            return;
        }

        List<DialogGUIBase> options = [];

        foreach (int slot in slots)
        {
            int chosen = slot;
            options.Add(new DialogGUIButton(MagazineText(inventory, slot), () => ChangeFilm(inventory, chosen), true));
        }

        options.Add(new DialogGUIButton(Localizer.Format("#autoLOC_LTech_Hullcam_Cancel"), () => { }, true));
        
        MultiOptionDialog dialog = new("LTechChangeFilm", Localizer.Format("#autoLOC_LTech_Hullcam_ChooseMagazine"), Localizer.Format("#autoLOC_LTech_Hullcam_ChangeFilm"), HighLogic.UISkin, [.. options]);
        PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), dialog, false, HighLogic.UISkin);
    }

    #endregion

    #region KSP Actions

    /// <summary>
    /// Action group: looks through this camera
    /// </summary>
    /// <param name="param">What the action group sends (not used)</param>
    [KSPAction("#autoLOC_LTech_Hullcam_003")]
    public void ActivateCameraAction(KSPActionParam param)
    {
        ActivateCamera();
    }

    /// <summary>
    /// Action group: takes a picture
    /// </summary>
    /// <param name="param">What the action group sends (not used)</param>
    [KSPAction("#autoLOC_LTech_Hullcam_004")]
    public void TakePictureAction(KSPActionParam param)
    {
        BeginPic();
    }

    #endregion
}