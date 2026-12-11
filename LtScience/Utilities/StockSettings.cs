using KSP.Localization;
using System.Collections;
using System.Reflection;

namespace LtScience
{
    // http://forum.kerbalspaceprogram.com/index.php?/topic/147576-modders-notes-for-ksp-12/#comment-2754813
    // search for "Mod integration into Stock Settings

    // Per-savegame options in the stock difficulty settings, section "L-Tech" (first column).
    // Read with HighLogic.CurrentGame.Parameters.CustomParams<LTech_1>()
    public class LTech_1 : GameParameters.CustomParameterNode
    {
        internal static LTech_1 fetch = null;
        public override string Title { get { return ""; } }
        public override GameParameters.GameMode GameMode { get { return GameParameters.GameMode.ANY; } }
        public override string Section { get { return "L-Tech"; } }
        public override string DisplaySection { get { return Localizer.Format("#autoLOC_LTech_Stock_Section"); } }
        public override int SectionOrder { get { return 1; } }
        public override bool HasPresets { get { return true; } }

        // Titles and tooltips are localization keys; the settings screen translates them
        [GameParameters.CustomParameterUI("#autoLOC_LTech_Stock_001", toolTip = "#autoLOC_LTech_Stock_tt_001")]
        public bool useEfficiencyMultiplier = true;

        [GameParameters.CustomParameterUI("#autoLOC_LTech_Stock_002", toolTip = "#autoLOC_LTech_Stock_tt_002")]
        public bool useAltSkin = true;

        [GameParameters.CustomParameterUI("#autoLOC_LTech_Stock_003", toolTip = "#autoLOC_LTech_Stock_tt_003")]
        public bool exitWarpWhenDone = true;

        public override void SetDifficultyPreset(GameParameters.Preset preset) { }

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
        public override IList ValidValues(MemberInfo member) { return null; }
    }

    // Second column of the L-Tech settings: how the KCT efficiency multiplier is calculated
    public class LTech_2 : GameParameters.CustomParameterNode
    {
        public override string Title { get { return ""; } }
        public override GameParameters.GameMode GameMode { get { return GameParameters.GameMode.ANY; } }
        public override string Section { get { return "L-Tech"; } }
        public override string DisplaySection { get { return Localizer.Format("#autoLOC_LTech_Stock_Section"); } }
        public override int SectionOrder { get { return 2; } }
        public override bool HasPresets { get { return true; } }

        [GameParameters.CustomParameterUI("#autoLOC_LTech_Stock_004")]
        public bool useKCTResearch = true;

        [GameParameters.CustomParameterUI("#autoLOC_LTech_Stock_005")]
        public bool useKCTDevelopment = true;



        // Stored as a fraction; the settings screen shows and edits it as a percentage through CostAdj
        public float efficiencyMultiplierAdjustment = 1f;
        [GameParameters.CustomFloatParameterUI("#autoLOC_LTech_Stock_006", minValue = 10f, maxValue = 100.0f, toolTip = "#autoLOC_LTech_Stock_tt_006")]

        public float CostAdj
        {
            get { return efficiencyMultiplierAdjustment * 100; }
            set { efficiencyMultiplierAdjustment = value / 100.0f; }
        }


        public override void SetDifficultyPreset(GameParameters.Preset preset) { }

        public override bool Enabled(MemberInfo member, GameParameters parameters) { return true; }
        public override bool Interactible(MemberInfo member, GameParameters parameters)
        {
            if (member.Name == "useKCTResearch" || member.Name == "useKCTDevelopment" || member.Name == "CostAdj")
            {
                // fetch is only set once LTech_1 was drawn
                return LTech_1.fetch == null || LTech_1.fetch.useEfficiencyMultiplier;
            }

            return true;
        }
        public override IList ValidValues(MemberInfo member) { return null; }
    }

}
