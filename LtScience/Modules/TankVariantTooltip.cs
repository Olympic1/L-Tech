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
using KSP.Localization;
using KSP.UI.Screens.Editor;
using UnityEngine;

namespace LtScience.Modules;

/// <summary>
/// Lets the part list tooltip of a tank follow its variant: the mass, the resource line and the resource panel on the right.
/// </summary>
/// <remarks>
/// The tooltip works on the part prefab: a variant button sets that variant on the prefab, which fires onEditorVariantApplied,
/// and then the tooltip computes the mass (with the prefab's resources) and the resource line (from the part's resourceInfos) again.
/// So this puts the variant's resource in the prefab and rewrites its resourceInfo, like stock builds it when the parts load.
/// Leaving the editor gives every prefab its own resource back.
/// </remarks>
[KSPAddon(KSPAddon.Startup.EditorAny, false)]
public class TankVariantTooltip : MonoBehaviour
{
    /// <summary>
    /// The prefabs changed here, with the resource they had
    /// </summary>
    private readonly Dictionary<Part, string> _original = [];

    /// <summary>
    /// Follows the variant changes in the editor
    /// </summary>
    private void Start()
    {
        GameEvents.onEditorVariantApplied.Add(OnVariantApplied);
    }

    /// <summary>
    /// Unhooks the event and puts the original resource back in the part prefabs
    /// </summary>
    private void OnDestroy()
    {
        GameEvents.onEditorVariantApplied.Remove(OnVariantApplied);

        foreach (KeyValuePair<Part, string> prefab in _original)
        {
            if (prefab.Key != null)
                SetResource(prefab.Key, prefab.Key.FindModuleImplementing<ModuleTankVariant>(), prefab.Value);
        }
    }

    /// <summary>
    /// A variant chosen on a part in the part list: the tooltip shows its resource, mass and resource panel
    /// </summary>
    /// <param name="p">The part whose variant was chosen</param>
    /// <param name="variant">The chosen variant</param>
    private void OnVariantApplied(Part p, PartVariant variant)
    {
        AvailablePart info = p == null ? null : p.partInfo;

        if (info == null || p != info.partPrefab || p.Resources.Count == 0)
            return;

        ModuleTankVariant tank = p.FindModuleImplementing<ModuleTankVariant>();
        string wanted = ModuleTankVariant.VariantResource(variant);

        if (tank == null || string.IsNullOrEmpty(wanted) || PartResourceLibrary.Instance.GetDefinition(wanted) == null)
            return;

        if (!_original.ContainsKey(p))
            _original[p] = p.Resources[0].resourceName;

        SetResource(p, tank, wanted);
    }

    /// <summary>
    /// Puts resource <paramref name="wanted"/> in the prefab, and in its resourceInfo and the open tooltips
    /// </summary>
    /// <param name="prefab">The part prefab</param>
    /// <param name="tank">Its tank module</param>
    /// <param name="wanted">The resource to put in</param>
    private static void SetResource(Part prefab, ModuleTankVariant tank, string wanted)
    {
        if (tank == null || prefab.Resources.Count == 0)
            return;

        string old = prefab.Resources[0].resourceName;

        if (old == wanted || !tank.Apply(wanted, true) || prefab.Resources.Count == 0)
            return;

        List<AvailablePart.ResourceInfo> infos = prefab.partInfo.resourceInfos;
        int index = infos.FindIndex(r => r.resourceName == old);

        if (index < 0)
            return;

        AvailablePart.ResourceInfo before = infos[index];
        AvailablePart.ResourceInfo after = ResourceInfo(prefab.Resources[0]);
        infos[index] = after;

        // The panel on the right is made once per tooltip: change the widget of the old resource
        foreach (PartListTooltip tooltip in FindObjectsOfType<PartListTooltip>())
        {
            if (tooltip.extInfoListContainer == null)
                continue;

            foreach (PartListTooltipWidget widget in tooltip.extInfoListContainer.GetComponentsInChildren<PartListTooltipWidget>(true))
            {
                if (widget.textInfo != null && widget.textInfo.text == before.info && widget.textName != null && widget.textName.text == before.displayName.LocalizeRemoveGender())
                    widget.Setup(after.displayName.LocalizeRemoveGender(), after.info);
            }
        }
    }

    /// <summary>
    /// The part info of a resource, built like stock does when the parts load (PartLoader.CompilePartInfo)
    /// </summary>
    /// <param name="resource">The resource in the prefab</param>
    /// <returns>The part info</returns>
    private static AvailablePart.ResourceInfo ResourceInfo(PartResource resource)
    {
        AvailablePart.ResourceInfo info = new()
        {
            resourceName = resource.resourceName,
            displayName = resource.info.displayName.LocalizeRemoveGender(),
            info = Localizer.Format("#autoLOC_166269", resource.amount.ToString("F1", CultureInfo.CurrentCulture))
                + (resource.amount == resource.maxAmount ? "" : " " + Localizer.Format("#autoLOC_6004042", resource.maxAmount.ToString("F1", CultureInfo.CurrentCulture)))
                + Localizer.Format("#autoLOC_166270", (resource.amount * resource.info.density).ToString("F2", CultureInfo.CurrentCulture))
                + Localizer.Format("#autoLOC_7001407")
                + (resource.info.unitCost > 0f ? Localizer.Format("#autoLOC_166271", (resource.amount * resource.info.unitCost).ToString("F2", CultureInfo.CurrentCulture)) : "")
        };

        if (resource.maxAmount > 0)
            info.primaryInfo = "<b>" + info.displayName + ": </b>" + KSPUtil.LocalizeNumber(resource.maxAmount, "F1");

        return info;
    }
}