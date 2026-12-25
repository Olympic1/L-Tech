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

using System;
using System.Collections;
using System.Collections.Generic;
using KSP.UI.Screens;
using UnityEngine;

namespace LtScience.Modules;

/// <summary>
/// Lists the tanks under Filter by Resource for every resource of their variants, not only for the prefab's own resource.
/// </summary>
/// <remarks>
/// Stock builds a resource subcategory (id "Resource_" + resource name) from each part's resourceInfos, which hold only the prefab's resource.
/// This wraps the filter of those subcategories, so a tank also passes for the resources its variants give it.
/// </remarks>
[KSPAddon(KSPAddon.Startup.EditorAny, false)]
public class TankVariantFilter : MonoBehaviour
{
    /// <summary>
    /// Start of the id of a resource subcategory; the resource name follows
    /// </summary>
    private const string ResourceFilterPrefix = "Resource_";

    /// <summary>
    /// The part categorizer builds its filters a few frames after the editor starts
    /// </summary>
    private const int MaxFrames = 600;

    /// <summary>
    /// Waits for the part categorizer, then adds the tanks to the resource filters.
    /// </summary>
    /// <returns>The coroutine</returns>
    private IEnumerator Start()
    {
        Dictionary<string, HashSet<string>> tanks = TanksByResource();

        if (tanks.Count == 0)
            yield break;

        for (int frame = 0; frame < MaxFrames; frame++)
        {
            if (PartCategorizer.Instance != null && Wrap(PartCategorizer.Instance.filters, tanks))
                yield break;

            yield return null;
        }
    }

    /// <summary>
    /// For each resource a tank variant gives, the names of the tanks that can hold it.
    /// </summary>
    /// <returns>The part names, by resource name</returns>
    private static Dictionary<string, HashSet<string>> TanksByResource()
    {
        Dictionary<string, HashSet<string>> tanks = [];

        foreach (AvailablePart info in PartLoader.LoadedPartsList)
        {
            Part prefab = info?.partPrefab;

            if (prefab == null || prefab.FindModuleImplementing<ModuleTankVariant>() == null)
                continue;

            ModulePartVariants variants = prefab.FindModuleImplementing<ModulePartVariants>();

            if (variants == null || variants.variantList == null)
                continue;

            foreach (PartVariant variant in variants.variantList)
            {
                string resource = ModuleTankVariant.VariantResource(variant);

                if (string.IsNullOrEmpty(resource))
                    continue;

                if (!tanks.TryGetValue(resource, out HashSet<string> names))
                    tanks[resource] = names = [];

                names.Add(info.name);
            }
        }

        return tanks;
    }

    /// <summary>
    /// Wraps the filter of every resource subcategory that a tank variant gives. False while the resource filters are not built yet.
    /// </summary>
    /// <param name="filters">The filters of the part categorizer</param>
    /// <param name="tanks">The part names, by resource name</param>
    /// <returns>True when it found the resource filters</returns>
    private static bool Wrap(List<PartCategorizer.Category> filters, Dictionary<string, HashSet<string>> tanks)
    {
        if (filters == null)
            return false;

        bool found = false;

        foreach (PartCategorizer.Category filter in filters)
        {
            if (filter?.subcategories == null)
                continue;

            foreach (PartCategorizer.Category sub in filter.subcategories)
            {
                string id = sub?.exclusionFilter?.ID;

                if (id == null || !id.StartsWith(ResourceFilterPrefix, StringComparison.Ordinal))
                    continue;

                found = true;

                if (!tanks.TryGetValue(id.Substring(ResourceFilterPrefix.Length), out HashSet<string> names))
                    continue;

                Func<AvailablePart, bool> stock = sub.exclusionFilter.FilterCriteria;
                sub.exclusionFilter = new EditorPartListFilter<AvailablePart>(id, p => (stock != null && stock(p)) || (p != null && names.Contains(p.name)), "");
            }
        }

        return found;
    }
}