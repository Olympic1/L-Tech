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
/// <code>LTech_1 lTechSettings = HighLogic.CurrentGame.Parameters.CustomParams&lt;LTech_1&gt;();</code>
/// </summary>
public class LTech_1 : GameParameters.CustomParameterNode
{
    /// <summary>
    /// The heading of the column
    /// </summary>
    public override string Title => Localizer.Format("#autoLOC_LTech_Stock_Skylab");

    /// <summary>
    /// The game modes that have these settings: all of them
    /// </summary>
    public override GameParameters.GameMode GameMode => GameParameters.GameMode.ANY;

    /// <summary>
    /// The internal name of the tab
    /// </summary>
    public override string Section => "L-Tech";

    /// <summary>
    /// The name of the tab for the player
    /// </summary>
    public override string DisplaySection => Localizer.Format("#autoLOC_LTech_Stock_Section");

    /// <summary>
    /// The place of the column in the tab
    /// </summary>
    public override int SectionOrder => 1;

    /// <summary>
    /// Whether the chosen difficulty changes these settings (see SetDifficultyPreset)
    /// </summary>
    public override bool HasPresets => true;

    /// <summary>
    /// Done as soon as the resource is there: the whole amount is used at once
    /// </summary>
    [GameParameters.CustomParameterUI("#autoLOC_LTech_Stock_002", toolTip = "#autoLOC_LTech_Stock_tt_002")]
    public bool instantExperiments = false;

    /// <summary>
    /// Percentage of the normal resource use per second: 200 = twice as fast
    /// </summary>
    [GameParameters.CustomIntParameterUI("#autoLOC_LTech_Stock_003", minValue = 10, maxValue = 500, stepSize = 10, toolTip = "#autoLOC_LTech_Stock_tt_003")]
    public int experimentSpeed = 100;

    /// <summary>
    /// Off: the Skylab part's own crew requirements (its cfg: 3 Kerbals, 3 scientist levels).
    /// On: the two values below
    /// </summary>
    [GameParameters.CustomParameterUI("#autoLOC_LTech_Stock_004", toolTip = "#autoLOC_LTech_Stock_tt_004")]
    public bool overrideRequirements = false;

    /// <summary>
    /// Kerbals the Skylab needs, with custom crew requirements
    /// </summary>
    [GameParameters.CustomIntParameterUI("#autoLOC_LTech_Stock_005", minValue = 0, maxValue = 6, stepSize = 1, toolTip = "#autoLOC_LTech_Stock_tt_005")]
    public int minimumCrew = 3;

    /// <summary>
    /// Scientist levels the Skylab needs, all scientists added up, with custom crew requirements
    /// </summary>
    [GameParameters.CustomIntParameterUI("#autoLOC_LTech_Stock_006", minValue = 0, maxValue = 15, stepSize = 1, toolTip = "#autoLOC_LTech_Stock_tt_006")]
    public int minimumScientistLevels = 3;

    /// <summary>
    /// Off: the Skylab does not work on the home world or inside its atmosphere.
    /// On: also there
    /// </summary>
    [GameParameters.CustomParameterUI("#autoLOC_LTech_Stock_012", toolTip = "#autoLOC_LTech_Stock_tt_012")]
    public bool skylabAtHome = false;

    /// <summary>
    /// Values for the difficulty chosen for a new game. The speed follows the steps of the stock Science Rewards (2 / 1 / 0.9 / 0.6).
    /// Normal and Moderate keep the Skylab's own crew requirements; Easy needs fewer Kerbals and levels, Hard needs more experience.
    /// </summary>
    /// <param name="preset">The chosen difficulty</param>
    public override void SetDifficultyPreset(GameParameters.Preset preset)
    {
        // Custom keeps whatever the player set
        if (preset == GameParameters.Preset.Custom)
            return;

        instantExperiments = false;

        switch (preset)
        {
            case GameParameters.Preset.Easy:
                experimentSpeed = 200;
                overrideRequirements = true;
                minimumCrew = 2;
                minimumScientistLevels = 1;
                break;

            case GameParameters.Preset.Moderate:
                experimentSpeed = 90;
                overrideRequirements = false;
                minimumCrew = 3;
                minimumScientistLevels = 3;
                break;

            case GameParameters.Preset.Hard:
                experimentSpeed = 60;
                overrideRequirements = true;
                minimumCrew = 3;
                minimumScientistLevels = 6;
                break;

            default:
                experimentSpeed = 100;
                overrideRequirements = false;
                minimumCrew = 3;
                minimumScientistLevels = 3;
                break;
        }
    }

    /// <summary>
    /// The speed does not matter with instant experiments; the crew values only with custom crew requirements.
    /// </summary>
    /// <param name="member">The setting</param>
    /// <param name="parameters">The settings as edited in the window</param>
    /// <returns>True when the player can change it</returns>
    public override bool Interactible(MemberInfo member, GameParameters parameters)
    {
        // The settings window edits a copy: read the switches from there, not from this node (it only changes on Accept)
        LTech_1 edited = parameters.CustomParams<LTech_1>();

        return member.Name switch
        {
            nameof(experimentSpeed) => !edited.instantExperiments,
            nameof(minimumCrew) or nameof(minimumScientistLevels) => edited.overrideRequirements,
            _ => true,
        };
    }

    /// <summary>
    /// The current game's Skylab settings, or null outside a game (part loading).
    /// </summary>
    internal static LTech_1 Current => HighLogic.CurrentGame?.Parameters.CustomParams<LTech_1>();
}

/// <summary>
/// Column "Kerbal Construction Time" of the L-Tech tab: whether and how KCT's research and development points speed up Skylab experiments.
/// Hidden when KCT is not installed.
/// </summary>
public class LTech_2 : GameParameters.CustomParameterNode
{
    /// <summary>
    /// The heading of the column; none without KCT, the column then has nothing to show
    /// </summary>
    public override string Title => KCT_Interface.HasKCT ? Localizer.Format("#autoLOC_LTech_Stock_KCT") : "";

    /// <summary>
    /// The game modes that have these settings: all of them
    /// </summary>
    public override GameParameters.GameMode GameMode => GameParameters.GameMode.ANY;

    /// <summary>
    /// The internal name of the tab
    /// </summary>
    public override string Section => "L-Tech";

    /// <summary>
    /// The name of the tab for the player
    /// </summary>
    public override string DisplaySection => Localizer.Format("#autoLOC_LTech_Stock_Section");

    /// <summary>
    /// The place of the column in the tab
    /// </summary>
    public override int SectionOrder => 3;

    /// <summary>
    /// Whether the chosen difficulty changes these settings (see SetDifficultyPreset)
    /// </summary>
    public override bool HasPresets => false;

    /// <summary>
    /// The points of KCT change the speed of the Skylab experiments
    /// </summary>
    [GameParameters.CustomParameterUI("#autoLOC_LTech_Stock_001", toolTip = "#autoLOC_LTech_Stock_tt_001")]
    public bool useEfficiencyMultiplier = true;

    /// <summary>
    /// Count the points spent on technology (TechUpgradePointsAllocated)
    /// </summary>
    [GameParameters.CustomParameterUI("#autoLOC_LTech_Stock_009")]
    public bool useKCTResearch = true;

    /// <summary>
    /// Count the points spent on science (SciencePointsAllocated)
    /// </summary>
    [GameParameters.CustomParameterUI("#autoLOC_LTech_Stock_010")]
    public bool useKCTDevelopment = true;

    /// <summary>
    /// Stored as a fraction; the settings screen shows and edits it as a percentage through CostAdj.
    /// </summary>
    public float efficiencyMultiplierAdjustment = 1f;

    /// <summary>
    /// The efficiency multiplier adjustment as a percentage, for the slider.
    /// </summary>
    [GameParameters.CustomFloatParameterUI("#autoLOC_LTech_Stock_011", minValue = 10f, maxValue = 100.0f, toolTip = "#autoLOC_LTech_Stock_tt_011")]
    public float CostAdj
    {
        get => efficiencyMultiplierAdjustment * 100;
        set => efficiencyMultiplierAdjustment = value / 100.0f;
    }

    /// <summary>
    /// The KCT options are the same for every difficulty: nothing to set.
    /// </summary>
    /// <param name="preset">The chosen difficulty</param>
    public override void SetDifficultyPreset(GameParameters.Preset preset)
    {
    }

    /// <summary>
    /// Without KCT none of these options do anything: hide them.
    /// </summary>
    /// <param name="member">The setting</param>
    /// <param name="parameters">The settings as edited in the window</param>
    /// <returns>True when the setting is shown</returns>
    public override bool Enabled(MemberInfo member, GameParameters parameters)
    {
        return KCT_Interface.HasKCT;
    }

    /// <summary>
    /// The details only matter while the multiplier is used.
    /// </summary>
    /// <param name="member">The setting</param>
    /// <param name="parameters">The settings as edited in the window</param>
    /// <returns>True when the player can change it</returns>
    public override bool Interactible(MemberInfo member, GameParameters parameters)
    {
        // The settings window edits a copy: read the switch from there, not from this node (it only changes on Accept)
        return member.Name == nameof(useEfficiencyMultiplier) || parameters.CustomParams<LTech_2>().useEfficiencyMultiplier;
    }
}

/// <summary>
/// Column "Radio and radiation" of the L-Tech tab: how long listening takes with the radio parts, and measuring with the radiation sensor.
/// </summary>
public class LTech_3 : GameParameters.CustomParameterNode
{
    /// <summary>
    /// The heading of the column
    /// </summary>
    public override string Title => Localizer.Format("#autoLOC_LTech_Stock_Radio");

    /// <summary>
    /// The game modes that have these settings: all of them
    /// </summary>
    public override GameParameters.GameMode GameMode => GameParameters.GameMode.ANY;

    /// <summary>
    /// The internal name of the tab
    /// </summary>
    public override string Section => "L-Tech";

    /// <summary>
    /// The name of the tab for the player
    /// </summary>
    public override string DisplaySection => Localizer.Format("#autoLOC_LTech_Stock_Section");

    /// <summary>
    /// The place of the column in the tab
    /// </summary>
    public override int SectionOrder => 2;

    /// <summary>
    /// Whether the chosen difficulty changes these settings (see SetDifficultyPreset)
    /// </summary>
    public override bool HasPresets => true;

    /// <summary>
    /// Percentage of the normal listening time; power use follows, as it is used per second.
    /// </summary>
    [GameParameters.CustomIntParameterUI("#autoLOC_LTech_Stock_007", minValue = 10, maxValue = 500, stepSize = 10, toolTip = "#autoLOC_LTech_Stock_tt_007")]
    public int listeningTime = 100;

    /// <summary>
    /// Percentage of the normal measuring time of the radiation sensor.
    /// </summary>
    [GameParameters.CustomIntParameterUI("#autoLOC_LTech_Stock_008", minValue = 10, maxValue = 500, stepSize = 10, toolTip = "#autoLOC_LTech_Stock_tt_008")]
    public int measuringTime = 100;

    /// <summary>
    /// Values for the difficulty chosen for a new game: shorter listening (and less power) and measuring on Easy, longer on Moderate and Hard,
    /// roughly the inverse of the stock Science Rewards steps (2 / 1 / 0.9 / 0.6).
    /// </summary>
    /// <param name="preset">The chosen difficulty</param>
    public override void SetDifficultyPreset(GameParameters.Preset preset)
    {
        if (preset == GameParameters.Preset.Custom)
            return;

        listeningTime = preset switch
        {
            GameParameters.Preset.Easy => 50,
            GameParameters.Preset.Moderate => 110,
            GameParameters.Preset.Hard => 170,
            _ => 100
        };

        measuringTime = listeningTime;
    }

    /// <summary>
    /// The current game's radio settings, or null outside a game.
    /// </summary>
    internal static LTech_3 Current => HighLogic.CurrentGame?.Parameters.CustomParams<LTech_3>();
}