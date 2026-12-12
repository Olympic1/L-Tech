/*
 * L-Tech Scientific Industries Continued
 * Copyright © 2015-2026, Arne Peirs (Olympic1)
 * Copyright © 2016-2026, Jonathan Bayer (linuxgurugamer)
 *
 * Kerbal Space Program is Copyright © 2011-2022 Squad. See https://kerbalspaceprogram.com/.
 * This project is in no way associated with nor endorsed by Squad.
 *
 * This file is part of Olympic1's L-Tech (Continued). Original author of L-Tech is 'ludsoe' on the KSP Forums.
 * This file was not part of the original L-Tech but was written by Jonathan Bayer.
 * Copyright © 2015-2026, Jonathan Bayer (linuxgurugamer)
 *
 * Continues to be licensed under the MIT License.
 * See <https://opensource.org/licenses/MIT> for full details.
 */

using System.Collections;
using KSP.Localization;
using LtScience.Utilities;
using UnityEngine;

namespace LtScience.Modules;

/// <summary>
/// Crew requirements of the Skylab, shown as a status line in the part menu.
/// SkylabExperiment reads them to decide whether experiments can be opened.
/// </summary>
public class SkylabCore : PartModule
{
    #region Properties

    // Required number of Kerbals in the part (from the part cfg)
    [KSPField]
    public int minimumCrew = 0;

    // Required sum of the scientists' experience levels (from the part cfg)
    [KSPField]
    public float minCrewScienceExp = 0;

    // The part's own values, unless the stock settings (L-Tech tab, Skylab column) turn the requirements off or override them
    internal int RequiredCrew
    {
        get
        {
            LTech_1 settings = LTech_1.Current;

            if (settings == null)
                return minimumCrew;

            if (!settings.crewRequirements)
                return 0;

            return settings.overrideRequirements ? settings.minimumCrew : minimumCrew;
        }
    }

    internal float RequiredScientistLevels
    {
        get
        {
            LTech_1 settings = LTech_1.Current;

            if (settings == null)
                return minCrewScienceExp;

            if (!settings.crewRequirements)
                return 0;

            return settings.overrideRequirements ? settings.minimumScientistLevels : minCrewScienceExp;
        }
    }

    [KSPField(isPersistant = false, guiActive = true, guiName = "#autoLOC_LTech_LabCore_001")]
    public string status = string.Empty;

    #endregion

    #region Methods

    /// <summary>
    /// Shows the first unmet requirement (crew, experience, too close to Kerbin), else "ready"
    /// </summary>
    private void UpdateUI()
    {
        int requiredCrew = RequiredCrew;

        if (requiredCrew > 0 && part.protoModuleCrew.Count < requiredCrew)
        {
            status = Localizer.Format("#autoLOC_LTech_LabCore_005", part.protoModuleCrew.Count, requiredCrew);
            return;
        }

        float total = GetCrewScientistTotals();
        float requiredLevels = RequiredScientistLevels;

        if (total < requiredLevels)
        {
            status = Localizer.Format("#autoLOC_LTech_LabCore_013", total, requiredLevels);
            return;
        }

        if (Utils.CheckBoring(vessel))
            status = Localizer.Format("#autoLOC_LTech_LabCore_006");
        else
            DummyStatus();
    }

    protected virtual void DummyStatus()
    {
        status = Localizer.Format("#autoLOC_LTech_LabCore_012");
    }

    internal float GetCrewScientistTotals()
    {
        return GetCrewTraitTotals(KerbalRoster.scientistTrait);
    }

    /// <summary>
    /// Sum of the experience levels of the crew in this part with the given trait
    /// </summary>
    /// <param name="kerbalTrait"></param>
    /// <returns></returns>
    private float GetCrewTraitTotals(string kerbalTrait)
    {
        float experienceTotals = 0;

        foreach (ProtoCrewMember crewMember in part.protoModuleCrew)
        {
            if (crewMember != null)
            {
                if (crewMember.trait == kerbalTrait)
                    experienceTotals += crewMember.experienceTrait.CrewMemberExperienceLevel();
            }
        }

        // Log.Debug("GetCrewTraitTotals, trait: " + kerbalTrait + ",  experience: " + experienceTotals);

        return experienceTotals;
    }

    #endregion

    #region Event Handlers

    public void Start()
    {
        if (HighLogic.LoadedSceneIsEditor)
            return;

        // Activate the part so its modules run without being staged
        part.force_activate();
        StartCoroutine("SlowUpdate");
    }

    private IEnumerator SlowUpdate()
    {
        while (true)
        {
            UpdateUI();
            yield return new WaitForSecondsRealtime(0.25f);
        }
    }

    public override string GetInfo()
    {
        // Made once when the parts load: the part's own values; the settings can turn them off or override them per game
        return Localizer.Format("#autoLOC_LTech_LabCore_011", minimumCrew) + "\n" + Localizer.Format("#autoLOC_LTech_LabCore_014", minCrewScienceExp.ToString("0.#"));
    }

    #endregion
}