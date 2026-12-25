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

using KSP.UI.Screens;
using UnityEngine;

namespace LtScience.Utilities;

/// <summary>
/// Keeps the hidden L-Tech parts out of every filter of the editor's part list.
/// </summary>
/// <remarks>
/// TechHidden and "category = none" only hide a part from the tech tree and the category filters: searching or filtering by manufacturer, module or tech still lists it.
/// The hidden parts are only kept so saved craft and vessels still load.
/// </remarks>
[KSPAddon(KSPAddon.Startup.EditorAny, false)]
internal class HiddenParts : MonoBehaviour
{
    private const string FilterId = "LTech_HiddenParts";

    /// <summary>
    /// Adds the filter that hides the hidden L-Tech parts from the editor part list, also from the search.
    /// </summary>
    private void Start()
    {
        if (EditorPartList.Instance == null)
            return;

        EditorPartList.Instance.ExcludeFilters.AddFilter(new EditorPartListFilter<AvailablePart>(FilterId, Shown));
        EditorPartList.Instance.Refresh();
    }

    /// <summary>
    /// Removes the filter again.
    /// </summary>
    private void OnDestroy()
    {
        if (EditorPartList.Instance != null)
            EditorPartList.Instance.ExcludeFilters.RemoveFilter(FilterId);
    }

    /// <summary>
    /// False for a hidden L-Tech part.
    /// </summary>
    /// <param name="part">The part in the list</param>
    /// <returns>True when the part list may show it</returns>
    private static bool Shown(AvailablePart part)
    {
        return !(part.TechHidden && part.category == PartCategories.none && part.partUrl != null && part.partUrl.StartsWith("LTech/"));
    }
}