/*
 * L-Tech Scientific Industries Continued
 * Copyright © 2015-2018, Arne Peirs (Olympic1)
 * Copyright © 2016-2018, Jonathan Bayer (linuxgurugamer)
 *
 * Kerbal Space Program is Copyright © 2011-2018 Squad. See https://kerbalspaceprogram.com/.
 * This project is in no way associated with nor endorsed by Squad.
 *
 * This file is part of Olympic1's L-Tech (Continued). Original author of L-Tech is 'ludsoe' on the KSP Forums.
 * This file was not part of the original L-Tech but was written by Arne Peirs.
 * Copyright © 2015-2018, Arne Peirs (Olympic1)
 *
 * Continues to be licensed under the MIT License.
 * See <https://opensource.org/licenses/MIT> for full details.
 */

using UnityEngine;

namespace LtScience.Utilities
{
    // GUI styles for the IMGUI windows, built once from the current skin (rebuilt after Reset)
    internal static class Style
    {
        internal static GUIStyle LabelStyleBold;

        internal static void SetupGuiStyles()
        {
            if (LabelStyleBold != null)
                return;

            LabelStyleBold = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                fontStyle = FontStyle.Bold
            };
        }

        // Rebuild the styles on the next draw (after the settings were loaded)
        internal static void Reset()
        {
            LabelStyleBold = null;
        }
    }
}
