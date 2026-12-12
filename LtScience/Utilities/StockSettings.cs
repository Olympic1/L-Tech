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
/// Per-savegame options in the stock difficulty settings, section "L-Tech" (first column).
/// This class integrates with KSP 1.2's stock settings system to provide mod-specific difficulty parameters.
/// 
/// For more information on KSP mod integration into stock settings, see:
/// http://forum.kerbalspaceprogram.com/index.php?/topic/147576-modders-notes-for-ksp-12/#comment-2754813
/// (search for "Mod integration into Stock Settings")
/// 
/// Access the current game's L-Tech parameters:
/// <code>var lTechSettings = HighLogic.CurrentGame.Parameters.CustomParams&lt;LTech_1&gt;();</code>
/// </summary>
public class LTech_1 : GameParameters.CustomParameterNode
{
    internal static LTech_1 fetch;

    public override string Title => "";
    public override GameParameters.GameMode GameMode => GameParameters.GameMode.ANY;
    public override string Section => "L-Tech";
    public override string DisplaySection => Localizer.Format("#autoLOC_LTech_Stock_Section");
    public override int SectionOrder => 1;
    public override bool HasPresets => true;

    // Titles and tooltips are localization keys; the settings screen translates them
    [GameParameters.CustomParameterUI("#autoLOC_LTech_Stock_001", toolTip = "#autoLOC_LTech_Stock_tt_001")]
    public bool useEfficiencyMultiplier = true;

    [GameParameters.CustomParameterUI("#autoLOC_LTech_Stock_003", toolTip = "#autoLOC_LTech_Stock_tt_003")]
    public bool exitWarpWhenDone = true;

    public override void SetDifficultyPreset(GameParameters.Preset preset)
    {
    }

    public override bool Enabled(MemberInfo member, GameParameters parameters)
    {
        return true;
    }

    public override bool Interactible(MemberInfo member, GameParameters parameters)
    {
        // Remembered so LTech_2 can grey out the KCT options when the multiplier is off
        fetch = this;
        return true;
    }

    public override IList ValidValues(MemberInfo member)
    {
        return null;
    }
}

/// <summary>
/// Second column of the L-Tech settings: how the KCT efficiency multiplier is calculated
/// </summary>
public class LTech_2 : GameParameters.CustomParameterNode
{
    public override string Title => "";
    public override GameParameters.GameMode GameMode => GameParameters.GameMode.ANY;
    public override string Section => "L-Tech";
    public override string DisplaySection => Localizer.Format("#autoLOC_LTech_Stock_Section");
    public override int SectionOrder => 2;
    public override bool HasPresets => true;

    [GameParameters.CustomParameterUI("#autoLOC_LTech_Stock_004")]
    public bool useKCTResearch = true;

    [GameParameters.CustomParameterUI("#autoLOC_LTech_Stock_005")]
    public bool useKCTDevelopment = true;

    // Stored as a fraction; the settings screen shows and edits it as a percentage through CostAdj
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

    public override bool Enabled(MemberInfo member, GameParameters parameters)
    {
        return true;
    }

    public override bool Interactible(MemberInfo member, GameParameters parameters)
    {
        if (member.Name == "useKCTResearch" || member.Name == "useKCTDevelopment" || member.Name == "CostAdj")
            // fetch is only set once LTech_1 was drawn
            return LTech_1.fetch == null || LTech_1.fetch.useEfficiencyMultiplier;

        return true;
    }

    public override IList ValidValues(MemberInfo member)
    {
        return null;
    }
}