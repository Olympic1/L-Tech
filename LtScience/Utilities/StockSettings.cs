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
using System.Reflection;
using KSP.Localization;

namespace LtScience.Utilities;

/// <summary>
/// Per-savegame options in the stock difficulty settings, tab "L-Tech", column "Skylab".
/// The class names are the node names in the save file: keep them, or saved settings are lost.
/// 
/// Stock settings for mods (KSP 1.2+): every CustomParameterNode with the same Section is one column of that tab, ordered by SectionOrder, with Title as its heading.
/// 
/// Access the current game's L-Tech parameters:
/// <code>var lTechSettings = HighLogic.CurrentGame.Parameters.CustomParams&lt;LTech_1&gt;();</code>
/// </summary>
public class LTech_1 : GameParameters.CustomParameterNode
{
    public override string Title => Localizer.Format("#autoLOC_LTech_Stock_Skylab");
    public override GameParameters.GameMode GameMode => GameParameters.GameMode.ANY;
    public override string Section => "L-Tech";
    public override string DisplaySection => Localizer.Format("#autoLOC_LTech_Stock_Section");
    public override int SectionOrder => 1;
    public override bool HasPresets => false;

    // Done as soon as the resource is there: the whole amount is used at once
    [GameParameters.CustomParameterUI("#autoLOC_LTech_Stock_007", toolTip = "#autoLOC_LTech_Stock_tt_007")]
    public bool instantExperiments = false;

    // Percentage of the normal resource use per second: 200 = twice as fast
    [GameParameters.CustomIntParameterUI("#autoLOC_LTech_Stock_008", minValue = 10, maxValue = 500, stepSize = 10, toolTip = "#autoLOC_LTech_Stock_tt_008")]
    public int experimentSpeed = 100;

    // Off: any crew can run the experiments. On: the Skylab part's own requirements (its cfg: 3 Kerbals, 2 scientist levels),
    // or the two values below when overrideRequirements is on
    [GameParameters.CustomParameterUI("#autoLOC_LTech_Stock_009", toolTip = "#autoLOC_LTech_Stock_tt_009")]
    public bool crewRequirements = true;

    [GameParameters.CustomParameterUI("#autoLOC_LTech_Stock_013", toolTip = "#autoLOC_LTech_Stock_tt_013")]
    public bool overrideRequirements = false;

    [GameParameters.CustomIntParameterUI("#autoLOC_LTech_Stock_010", minValue = 0, maxValue = 6, stepSize = 1, toolTip = "#autoLOC_LTech_Stock_tt_010")]
    public int minimumCrew = 3;

    [GameParameters.CustomIntParameterUI("#autoLOC_LTech_Stock_011", minValue = 0, maxValue = 15, stepSize = 1, toolTip = "#autoLOC_LTech_Stock_tt_011")]
    public int minimumScientistLevels = 2;

    public override void SetDifficultyPreset(GameParameters.Preset preset)
    {
    }

    public override bool Enabled(MemberInfo member, GameParameters parameters)
    {
        return true;
    }

    /// <summary>
    /// The speed does not matter with instant experiments; the override only while requirements are on, and the crew values only while both are on
    /// </summary>
    /// <param name="member"></param>
    /// <param name="parameters"></param>
    /// <returns></returns>
    public override bool Interactible(MemberInfo member, GameParameters parameters)
    {
        switch (member.Name)
        {
            case nameof(experimentSpeed):
                return !instantExperiments;
            case nameof(overrideRequirements):
                return crewRequirements;
            case nameof(minimumCrew):
            case nameof(minimumScientistLevels):
                return crewRequirements && overrideRequirements;
            default:
                return true;
        }
    }

    /// <summary>
    /// The current game's Skylab settings, or null outside a game (part loading).
    /// </summary>
    internal static LTech_1 Current => HighLogic.CurrentGame?.Parameters.CustomParams<LTech_1>();

    public override IList ValidValues(MemberInfo member)
    {
        return null;
    }
}

/// <summary>
/// Column "Kerbal Construction Time" of the L-Tech tab: whether and how KCT's research and development points speed up Skylab experiments. Hidden when KCT is not installed.
/// </summary>
public class LTech_2 : GameParameters.CustomParameterNode
{
    // No heading without KCT: the column then has nothing to show
    public override string Title => KCT_Interface.HasKCT ? Localizer.Format("#autoLOC_LTech_Stock_KCT") : "";
    public override GameParameters.GameMode GameMode => GameParameters.GameMode.ANY;
    public override string Section => "L-Tech";
    public override string DisplaySection => Localizer.Format("#autoLOC_LTech_Stock_Section");
    public override int SectionOrder => 3;
    public override bool HasPresets => false;

    [GameParameters.CustomParameterUI("#autoLOC_LTech_Stock_001", toolTip = "#autoLOC_LTech_Stock_tt_001")]
    public bool useEfficiencyMultiplier = true;

    [GameParameters.CustomParameterUI("#autoLOC_LTech_Stock_004")]
    public bool useKCTResearch = true;

    [GameParameters.CustomParameterUI("#autoLOC_LTech_Stock_005")]
    public bool useKCTDevelopment = true;

    /// <summary>
    /// Stored as a fraction; the settings screen shows and edits it as a percentage through CostAdj
    /// </summary>
    public float efficiencyMultiplierAdjustment = 1f;

    [GameParameters.CustomFloatParameterUI("#autoLOC_LTech_Stock_006", minValue = 10f, maxValue = 100.0f, toolTip = "#autoLOC_LTech_Stock_tt_006")]
    public float CostAdj
    {
        get => efficiencyMultiplierAdjustment * 100;
        set => efficiencyMultiplierAdjustment = value / 100.0f;
    }

    public override void SetDifficultyPreset(GameParameters.Preset preset)
    {
    }

    /// <summary>
    /// Without KCT none of these options do anything: hide them
    /// </summary>
    /// <param name="member"></param>
    /// <param name="parameters"></param>
    /// <returns></returns>
    public override bool Enabled(MemberInfo member, GameParameters parameters)
    {
        return KCT_Interface.HasKCT;
    }

    /// <summary>
    /// The details only matter while the multiplier is used
    /// </summary>
    /// <param name="member"></param>
    /// <param name="parameters"></param>
    /// <returns></returns>
    public override bool Interactible(MemberInfo member, GameParameters parameters)
    {
        return member.Name == nameof(useEfficiencyMultiplier) || useEfficiencyMultiplier;
    }

    public override IList ValidValues(MemberInfo member)
    {
        return null;
    }
}

/// <summary>
/// Column "Radio" of the L-Tech tab: how long listening takes with the radio parts.
/// </summary>
public class LTech_3 : GameParameters.CustomParameterNode
{
    public override string Title => Localizer.Format("#autoLOC_LTech_Stock_Radio");
    public override GameParameters.GameMode GameMode => GameParameters.GameMode.ANY;
    public override string Section => "L-Tech";
    public override string DisplaySection => Localizer.Format("#autoLOC_LTech_Stock_Section");
    public override int SectionOrder => 2;
    public override bool HasPresets => false;

    /// <summary>
    /// Percentage of the normal listening time; power use follows, as it is used per second
    /// </summary>
    [GameParameters.CustomIntParameterUI("#autoLOC_LTech_Stock_012", minValue = 10, maxValue = 500, stepSize = 10, toolTip = "#autoLOC_LTech_Stock_tt_012")]
    public int listeningTime = 100;

    public override void SetDifficultyPreset(GameParameters.Preset preset)
    {
    }

    public override bool Enabled(MemberInfo member, GameParameters parameters)
    {
        return true;
    }

    public override bool Interactible(MemberInfo member, GameParameters parameters)
    {
        return true;
    }

    public override IList ValidValues(MemberInfo member)
    {
        return null;
    }

    /// <summary>
    /// The current game's radio settings, or null outside a game.
    /// </summary>
    internal static LTech_3 Current => HighLogic.CurrentGame?.Parameters.CustomParams<LTech_3>();
}