using System.Runtime.CompilerServices;
using System.Text;
using Vintagestory.API.Config;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.GameContent;

namespace LostRelics
{
    /// <summary>
    /// Hammer of Hephaestus Successor: works like a steel hammer, never loses durability, and the work piece
    /// on the anvil keeps the heat it had when you started hammering it with this hammer.
    /// </summary>
    public class ItemHephaestusHammer : ItemHammer
    {
        public override void DamageItem(IWorldAccessor world, Entity byEntity, ItemSlot itemslot, int amount = 1, bool destroyOnZeroDurability = true)
        {
            // Never breaks.
        }

        public override void GetHeldItemInfo(ItemSlot inSlot, StringBuilder dsc, IWorldAccessor world, bool withDebugInfo)
        {
            base.GetHeldItemInfo(inSlot, dsc, world, withDebugInfo);
            dsc.AppendLine(Lang.Get("lostrelics:desc-hephaestushammer"));
        }
    }

    /// <summary>
    /// Tongs of Lemnos: steel tongs that never wear out. RetroTale watches for them to open the way to the Vulcan Forge.
    /// </summary>
    public class ItemLemnosTongs : ItemTongs
    {
        public override void DamageItem(IWorldAccessor world, Entity byEntity, ItemSlot itemslot, int amount = 1, bool destroyOnZeroDurability = true)
        {
            // Never breaks.
        }

        public override void GetHeldItemInfo(ItemSlot inSlot, StringBuilder dsc, IWorldAccessor world, bool withDebugInfo)
        {
            base.GetHeldItemInfo(inSlot, dsc, world, withDebugInfo);
            dsc.AppendLine(Lang.Get("lostrelics:desc-tongsoflemnos"));
        }
    }

    public static class Hephaestus
    {
        /// <summary>Heat remembered per work piece (the anvil's work item stack instance).</summary>
        static readonly ConditionalWeakTable<ItemStack, StrongBox<float>> heat = new ConditionalWeakTable<ItemStack, StrongBox<float>>();

        public static void BeforeAnvilUse(BlockEntityAnvil anvil, IPlayer byPlayer, ItemStack work)
        {
            if (work == null || !(byPlayer?.InventoryManager?.ActiveHotbarSlot?.Itemstack?.Collectible is ItemHephaestusHammer)) return;
            var world = anvil.Api.World;
            float now = work.Collectible.GetTemperature(world, work);
            if (heat.TryGetValue(work, out var box))
            {
                if (now < box.Value) work.Collectible.SetTemperature(world, work, box.Value, false);
                else box.Value = now;
            }
            else if (now > 20)
            {
                heat.Add(work, new StrongBox<float>(now));
            }
        }
    }
}
