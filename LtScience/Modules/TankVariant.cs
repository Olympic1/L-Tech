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

using System.Globalization;
using LtScience.Utilities;

namespace LtScience.Modules;

/// <summary>
/// Gives a tank the resource of its stock part variant.
/// </summary>
/// <remarks>
/// Stock <see cref="ModulePartVariants"/> switches the looks, the mass and the cost, but not the resource.
/// Each VARIANT names its resource in EXTRA_INFO (resourceName = Seeds); this module puts that resource in the tank, with the same capacity.
/// The cost difference of the resources is the variant's own "cost", like stock.
/// </remarks>
public class ModuleTankVariant : PartModule
{
    /// <summary>
    /// The value in a variant's EXTRA_INFO
    /// </summary>
    private const string ResourceKey = "resourceName";

    // Node and value names of a resource in a part
    private const string ResourceNode = "RESOURCE";
    private const string NameValue = "name";
    private const string AmountValue = "amount";
    private const string MaxAmountValue = "maxAmount";

    /// <summary>
    /// Gives the tank the resource of its variant (a loaded craft can still hold the prefab's) and follows variant changes in the editor
    /// </summary>
    /// <param name="state">Where the part starts (editor, flight, ...)</param>
    public override void OnStart(StartState state)
    {
        base.OnStart(state);

        // A loaded craft or vessel can hold the prefab's resource next to the saved one: keep only the variant's
        ModulePartVariants variants = part.FindModuleImplementing<ModulePartVariants>();
        Apply(variants == null ? null : variants.SelectedVariant, HighLogic.LoadedSceneIsEditor);

        if (HighLogic.LoadedSceneIsEditor)
            GameEvents.onEditorVariantApplied.Add(OnVariantApplied);
    }

    /// <summary>
    /// Unhooks the variant event
    /// </summary>
    private void OnDestroy()
    {
        GameEvents.onEditorVariantApplied.Remove(OnVariantApplied);
    }

    /// <summary>
    /// A variant chosen in the editor: the tank gets the new resource, with the amount of the old one
    /// </summary>
    /// <param name="p">The part whose variant was chosen</param>
    /// <param name="variant">The chosen variant</param>
    private void OnVariantApplied(Part p, PartVariant variant)
    {
        if (p != part)
            return;

        if (Apply(variant, true) && EditorLogic.fetch != null)
            GameEvents.onEditorShipModified.Fire(EditorLogic.fetch.ship);
    }

    /// <summary>
    /// The resource that <paramref name="variant"/> puts in the tank, or null
    /// </summary>
    /// <param name="variant">The variant, or null</param>
    /// <returns>The resource name, or null</returns>
    internal static string VariantResource(PartVariant variant)
    {
        return variant?.GetExtraInfoValue(ResourceKey);
    }

    /// <summary>
    /// Puts the variant's resource in the tank and removes every other one. True when something changed.
    /// </summary>
    /// <param name="variant">The selected variant</param>
    /// <param name="fill">Give a newly added resource the old amount (editor); in flight it starts empty</param>
    /// <returns>True when something changed</returns>
    private bool Apply(PartVariant variant, bool fill)
    {
        string wanted = VariantResource(variant);

        if (string.IsNullOrEmpty(wanted))
            return false;

        if (PartResourceLibrary.Instance.GetDefinition(wanted) == null)
        {
            Log.Warning($"{part.partInfo?.name}: variant {variant.Name} names an unknown resource {wanted}");
            return false;
        }

        return Apply(wanted, fill);
    }

    /// <summary>
    /// Puts resource <paramref name="wanted"/> in the tank and removes every other one. True when something changed.
    /// </summary>
    /// <param name="wanted">A known resource</param>
    /// <param name="fill">Give a newly added resource the old amount (editor); in flight it starts empty</param>
    /// <returns>True when something changed</returns>
    internal bool Apply(string wanted, bool fill)
    {
        // The capacity stays the same for every variant, and like stock the new resource keeps the old amount
        double capacity = 0;
        double amount = 0;
        bool changed = false;

        for (int i = part.Resources.Count - 1; i >= 0; i--)
        {
            PartResource r = part.Resources[i];
            capacity = System.Math.Max(capacity, r.maxAmount);

            if (r.resourceName != wanted)
            {
                amount = System.Math.Max(amount, r.amount);
                part.Resources.Remove(r);
                changed = true;
            }
        }

        if (!part.Resources.Contains(wanted) && capacity > 0)
        {
            ConfigNode node = new(ResourceNode);
            node.AddValue(NameValue, wanted);
            node.AddValue(AmountValue, (fill ? amount : 0).ToString(CultureInfo.InvariantCulture));
            node.AddValue(MaxAmountValue, capacity.ToString(CultureInfo.InvariantCulture));
            part.AddResource(node);
            changed = true;
        }

        // The part prefab only changes for the part list tooltip (TankVariantTooltip): no vessel or menu to tell
        if (changed && part != part.partInfo?.partPrefab)
        {
            part.ResetSimulationResources();
            GameEvents.onPartResourceListChange.Fire(part);
            MonoUtilities.RefreshPartContextWindow(part);
        }

        return changed;
    }
}