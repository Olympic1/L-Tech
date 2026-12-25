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
using System.Globalization;
using System.Linq;
using KSP.Localization;
using LtScience.Utilities;

namespace LtScience.Modules.Camera;

/// <remarks>
/// The films to choose from and changing the film magazine on EVA
/// </remarks>
internal partial class HullCamera
{
    #region Films

    /// <summary>
    /// Whether there are films to choose from
    /// </summary>
    private bool HasFilms => !string.IsNullOrEmpty(films);

    /// <summary>
    /// The keys of a "key: value, key: value" config list, in their order
    /// </summary>
    /// <param name="pairs">The config list</param>
    /// <returns>The keys</returns>
    private static List<string> PairKeys(string pairs)
    {
        return [.. pairs.Split(',').Select(p => p.Split(':')[0].Trim()).Where(k => k.Length > 0)];
    }

    /// <summary>
    /// The films this game may use: those without an upgrade, and those whose upgrade is unlocked (in R&amp;D, or always where the game has no upgrades)
    /// </summary>
    /// <returns>The resource names of the films</returns>
    private List<string> AvailableFilms()
    {
        return [.. PairKeys(films).Where(f =>
        {
            string upgrade = PairText(filmUpgrades, f);

            return string.IsNullOrEmpty(upgrade) || PartUpgradeManager.Handler == null || PartUpgradeManager.Handler.IsUnlocked(upgrade);
        })];
    }

    /// <summary>
    /// Pictures in a full magazine of this film
    /// </summary>
    /// <param name="resource">The film (a resource)</param>
    /// <returns>The number of pictures, 0 for an unknown film</returns>
    private double FilmShots(string resource)
    {
        return double.TryParse(PairText(films, resource), NumberStyles.Float, CultureInfo.InvariantCulture, out double shots) ? shots : 0;
    }

    /// <summary>
    /// "Color Film (24)": the film's name and its pictures
    /// </summary>
    /// <param name="resource">The film (a resource)</param>
    /// <returns>The text for the player</returns>
    private string FilmText(string resource)
    {
        PartResourceDefinition definition = PartResourceLibrary.Instance == null ? null : PartResourceLibrary.Instance.GetDefinition(resource);

        return Localizer.Format("#autoLOC_LTech_Hullcam_FilmOption", definition?.displayName ?? resource, FilmShots(resource).ToString("0", CultureInfo.CurrentCulture));
    }

    /// <summary>
    /// Fills the film choice in the editor and loads a full magazine of the chosen film
    /// </summary>
    /// <param name="state">Where the part starts (editor, flight, ...)</param>
    private void SetupFilms(StartState state)
    {
        BaseField field = Fields[nameof(film)];

        if (!HasFilms)
        {
            field.guiActiveEditor = false;
            return;
        }

        // In the editor only the films this game may use; after launch whatever a Kerbal loaded
        List<string> list = state == StartState.Editor ? AvailableFilms() : PairKeys(films);

        if (!list.Contains(film))
            film = list.Contains(DefaultFilm) ? DefaultFilm : list[0];

        UI_ChooseOption choose = (UI_ChooseOption)field.uiControlEditor;
        choose.options = [.. list];
        choose.display = [.. list.Select(FilmText)];
        choose.onFieldChanged = OnFilmChanged;

        if (state == StartState.Editor)
            LoadFilm();
        else
            RemoveOtherFilms();

        // A film is always loaded full: no slider in the editor (also for crafts saved before this)
        if (part.Resources[film] is PartResource loaded)
            loaded.isTweakable = false;

        Events[nameof(ChangeFilmEvent)].active = usesFilm && !string.IsNullOrEmpty(magazines);
    }

    /// <summary>
    /// The inventory of the Kerbal on EVA (the active vessel)
    /// </summary>
    /// <returns>The inventory, or null when no Kerbal on EVA is active</returns>
    private static ModuleInventoryPart KerbalInventory()
    {
        Vessel kerbal = FlightGlobals.ActiveVessel;

        return kerbal != null && kerbal.isEVA ? kerbal.FindPartModuleImplementing<ModuleInventoryPart>() : null;
    }

    /// <summary>
    /// The film in a magazine part, empty when the part is no film magazine
    /// </summary>
    /// <param name="partName">The name of the part</param>
    /// <returns>The film (a resource), or empty</returns>
    private string MagazineFilm(string partName)
    {
        foreach (string pair in magazines.Split(','))
        {
            string[] kv = pair.Split(':');

            if (kv.Length == 2 && PartName(kv[1]) == partName)
                return kv[0].Trim();
        }

        return string.Empty;
    }

    /// <summary>
    /// A part name as KSP knows it after loading: it turns "_" into "." (LT_FilmMagazineBW is LT.FilmMagazineBW)
    /// </summary>
    /// <param name="configName">The name as written in the config</param>
    /// <returns>The name as KSP uses it</returns>
    private static string PartName(string configName)
    {
        return configName.Trim().Replace('_', '.');
    }

    /// <summary>
    /// The inventory slots with a film magazine
    /// </summary>
    /// <param name="inventory">The inventory of the Kerbal, or null</param>
    /// <returns>The slot numbers, empty without magazines</returns>
    private List<int> MagazineSlots(ModuleInventoryPart inventory)
    {
        List<int> slots = [];

        if (inventory == null)
            return slots;

        for (int slot = 0; slot < inventory.InventorySlots; slot++)
        {
            if (inventory.storedParts.TryGetValue(slot, out StoredPart stored) && stored?.snapshot != null && MagazineFilm(stored.partName).Length > 0)
                slots.Add(slot);
        }

        return slots;
    }

    /// <summary>
    /// The film left in a stored magazine
    /// </summary>
    /// <param name="stored">The magazine in the inventory</param>
    /// <param name="resource">The film (a resource)</param>
    /// <returns>The film in it, or null</returns>
    private static ProtoPartResourceSnapshot MagazineResource(StoredPart stored, string resource)
    {
        return stored.snapshot.resources.FirstOrDefault(r => r.resourceName == resource);
    }

    /// <summary>
    /// "B/W Film: 12 of 30 pictures"
    /// </summary>
    /// <param name="inventory">The inventory of the Kerbal</param>
    /// <param name="slot">The slot with the magazine</param>
    /// <returns>The text for the player</returns>
    private string MagazineText(ModuleInventoryPart inventory, int slot)
    {
        StoredPart stored = inventory.storedParts[slot];
        string resource = MagazineFilm(stored.partName);
        ProtoPartResourceSnapshot left = MagazineResource(stored, resource);
        PartResourceDefinition definition = PartResourceLibrary.Instance.GetDefinition(resource);

        return Localizer.Format("#autoLOC_LTech_Hullcam_MagazineOption", definition?.displayName ?? resource, (left?.amount ?? 0).ToString("0", CultureInfo.CurrentCulture), (left?.maxAmount ?? 0).ToString("0", CultureInfo.CurrentCulture));
    }

    /// <summary>
    /// Loads the magazine from this inventory slot, like on Apollo: the pictures on the old film go with the Kerbal (like "Take data"),
    /// and the old magazine with its unused film takes the place of the new one in the inventory, so there is always room for it.
    /// </summary>
    /// <param name="inventory">The inventory of the Kerbal</param>
    /// <param name="slot">The slot with the new magazine</param>
    private void ChangeFilm(ModuleInventoryPart inventory, int slot)
    {
        if (inventory == null || !inventory.storedParts.TryGetValue(slot, out StoredPart stored) || stored?.snapshot == null)
            return;

        string newFilm = MagazineFilm(stored.partName);
        ProtoPartResourceSnapshot newLeft = MagazineResource(stored, newFilm);

        if (newLeft == null || _takingPic)
            return;

        // The pictures first: if the Kerbal can't take them all, the old film stays in the camera
        if (_storedData.Count > 0)
        {
            GiveToKerbal(inventory.vessel.FindPartModuleImplementing<ModuleScienceContainer>());

            if (_storedData.Count > 0)
            {
                Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Hullcam_PicturesStay"));
                return;
            }
        }

        string oldFilm = film;
        PartResource oldResource = part.Resources[oldFilm];
        double oldLeft = oldResource?.amount ?? 0;
        double oldMax = oldResource?.maxAmount ?? FilmShots(oldFilm);
        double newAmount = newLeft.amount;
        double newMax = newLeft.maxAmount;

        // The old magazine goes where the new one was
        inventory.ClearPartAtSlot(slot);
        string oldMagazine = PartName(PairText(magazines, oldFilm));

        if (oldMagazine.Length > 0 && inventory.StoreCargoPartAtSlot(oldMagazine, slot) && inventory.storedParts.TryGetValue(slot, out StoredPart returned))
        {
            ProtoPartResourceSnapshot returnedLeft = MagazineResource(returned, oldFilm);

            if (returnedLeft != null)
            {
                returnedLeft.maxAmount = oldMax;
                returnedLeft.amount = oldLeft;
            }
        }

        // The camera now holds the new film
        film = newFilm;
        RemoveOtherFilms();
        PartResource resource = part.Resources[film];

        if (resource == null)
            part.Resources.Add(film, newAmount, newMax, true, false, false, true, PartResource.FlowMode.Both);
        else
        {
            resource.maxAmount = newMax;
            resource.amount = newAmount;
        }

        MonoUtilities.RefreshPartContextWindow(part);
        Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Hullcam_FilmChanged", Utils.ResourceDisplayName(film), newAmount.ToString("0", CultureInfo.CurrentCulture), Utils.ResourceDisplayName(oldFilm), oldLeft.ToString("0", CultureInfo.CurrentCulture)));
    }

    /// <summary>
    /// Only the chosen film stays in the camera.
    /// In flight the part starts as the part from its config (with color film), and KSP then loads the saved resources without removing that one: so a camera with B/W film would hold both.
    /// </summary>
    private void RemoveOtherFilms()
    {
        foreach (string other in PairKeys(films))
        {
            if (other != film && part.Resources.Contains(other))
                part.Resources.Remove(other);
        }
    }

    /// <summary>
    /// The camera holds only the chosen film, a full magazine of it.
    /// A magazine of the right size stays as it is (the player may have set less).
    /// </summary>
    private void LoadFilm()
    {
        RemoveOtherFilms();
        double shots = FilmShots(film);
        PartResource resource = part.Resources[film];

        if (resource == null)
            part.Resources.Add(film, shots, shots, true, false, false, true, PartResource.FlowMode.Both);
        else if (resource.maxAmount != shots)
        {
            resource.maxAmount = shots;
            resource.amount = shots;
        }
    }

    /// <summary>
    /// Another film: also in the symmetry counterparts (the choice itself is copied to them), then the editor recalculates cost and mass
    /// </summary>
    /// <param name="field">The film field</param>
    /// <param name="oldValue">The film before the change</param>
    private void OnFilmChanged(BaseField field, object oldValue)
    {
        LoadFilm();

        foreach (Part counterpart in part.symmetryCounterparts)
        {
            HullCamera camera = counterpart.FindModuleImplementing<HullCamera>();

            if (camera == null)
                continue;

            camera.film = film;
            camera.LoadFilm();
            MonoUtilities.RefreshPartContextWindow(counterpart);
        }

        MonoUtilities.RefreshPartContextWindow(part);

        if (HighLogic.LoadedSceneIsEditor && EditorLogic.fetch != null)
            GameEvents.onEditorShipModified.Fire(EditorLogic.fetch.ship);
    }

    #endregion
}