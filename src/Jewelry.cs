using System;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace LostRelics
{
    /// <summary>Slot that only accepts relics of one jewelry kind (ring, necklace, ...).</summary>
    public class ItemSlotJewelry : ItemSlot
    {
        public readonly string SlotType;

        public ItemSlotJewelry(InventoryBase inv, string slotType) : base(inv)
        {
            SlotType = slotType;
            BackgroundIcon = slotType == "liftbag" ? "basket" : null; // same icon as the vanilla bag slots
        }

        public override int MaxSlotStackSize => 1;

        InventoryJewelry Jewelry => inventory as InventoryJewelry;

        public override bool CanHold(ItemSlot sourceSlot)
        {
            var stack = sourceSlot?.Itemstack;
            if (stack == null) return false;
            if (SlotType == "liftbag")
            {
                return Jewelry != null && Jewelry.HasExtraBag
                    && stack.Collectible.GetCollectibleInterface<IHeldBag>() != null;
            }
            if (Enabler != null && (Jewelry == null || !Jewelry.WearsBase(Enabler))) return false;
            if (Jewelry != null && !Jewelry.CompatibleWith(stack, this)) return false;
            return stack.Collectible.Attributes?["jewelrySlot"].AsString() == SlotType;
        }

        /// <summary>Extra slots only work while this relic (lostrelics path) is worn.</summary>
        public string Enabler;

        public override bool CanTakeFrom(ItemSlot sourceSlot, EnumMergePriority priority = EnumMergePriority.AutoMerge)
        {
            return CanHold(sourceSlot) && base.CanTakeFrom(sourceSlot, priority);
        }

        public override bool CanTake()
        {
            if (Itemstack == null) return base.CanTake();
            // A bag with things in it can't be pulled out, same as vanilla backpack slots.
            if (SlotType == "liftbag")
            {
                var bag = Itemstack.Collectible.GetCollectibleInterface<IHeldBag>();
                if (bag != null && !bag.IsEmpty(Itemstack)) return false;
            }
            // The Belt of Lifting can't come off while its extra bag holds anything.
            string ipath = Itemstack.Collectible.Code.Path;
            if ((ipath == "belt-lifting" || ipath == "cloak-carrying") && Itemstack.Collectible.Code.Domain == LostRelicsMod.Domain && Jewelry != null)
            {
                var liftSlot = Jewelry[InventoryJewelry.LiftBagSlot];
                var bagStack = liftSlot?.Itemstack;
                if (bagStack != null)
                {
                    var bag = bagStack.Collectible.GetCollectibleInterface<IHeldBag>();
                    if (bag != null && !bag.IsEmpty(bagStack)) return false;
                }
            }
            // Belt of Many Things / Circlet of Many Thoughts can't come off while their extra slots hold something.
            if (Jewelry != null && Itemstack.Collectible.Code.Domain == LostRelicsMod.Domain)
            {
                string path = Itemstack.Collectible.Code.Path;
                for (int i = 0; i < Jewelry.Count; i++)
                {
                    if (Jewelry[i] is ItemSlotJewelry js && js.Enabler == path && !js.Empty) return false;
                }
            }
            return base.CanTake();
        }
    }

    public class InventoryJewelry : InventoryBase
    {
        public new const string ClassName = "lostrelicsjewelry";
        public static readonly string[] SlotTypes = { "ring", "ring", "ring", "ring", "necklace", "circlet", "gauntlet", "belt", "liftbag",
                                                      "cloak", "ring", "gauntlet", "ring", "necklace",
                                                      "belt", "gauntlet", "circlet", "necklace", "ring" };
        /// <summary>Slots 10-11 come with the Belt of Many Things, 12-13 with the Circlet of Many Thoughts.</summary>
        public static readonly string[] SlotEnablers = { null, null, null, null, null, null, null, null, null,
                                                         null, "belt-manythings", "belt-manythings", "circlet-manythoughts", "circlet-manythoughts",
                                                         "cloak-carrying", "cloak-carrying", "cloak-carrying", "cloak-carrying", "cloak-carrying" };
        public const int LiftBagSlot = 8;
        public const int CloakSlot = 9;

        readonly ItemSlot[] slots;

        public InventoryJewelry(string playerUid, ICoreAPI api) : base(ClassName, playerUid, api)
        {
            slots = new ItemSlot[SlotTypes.Length];
            for (int i = 0; i < slots.Length; i++) slots[i] = new ItemSlotJewelry(this, SlotTypes[i]) { Enabler = SlotEnablers[i] };
        }

        public override int Count => slots.Length;

        public override bool RemoveOnClose => false;

        public override ItemSlot this[int slotId]
        {
            get => slotId < 0 || slotId >= slots.Length ? null : slots[slotId];
            set { if (slotId >= 0 && slotId < slots.Length) slots[slotId] = value; }
        }

        /// <summary>True if any worn slot (not the lift bag) holds lostrelics:&lt;path&gt;.</summary>
        public bool Wears(string path)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (i == LiftBagSlot) continue;
                string en = SlotEnablers[i];
                if (en != null && !WearsBase(en)) continue;
                if (Holds(i, path)) return true;
            }
            return false;
        }

        /// <summary>Like Wears, but only the base slots (used to check the slot-granting relics).</summary>
        public bool WearsBase(string path)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (i == LiftBagSlot || SlotEnablers[i] != null) continue;
                if (Holds(i, path)) return true;
            }
            return false;
        }

        /// <summary>The 5th bag slot comes from the Belt of Lifting or the Cape of Carrying.</summary>
        public bool HasExtraBag => Wears("belt-lifting") || WearsBase("cloak-carrying");

        static readonly string[] carryingConflicts = { "belt-manythings", "circlet-manythoughts", "belt-lifting" };

        /// <summary>The Cape of Carrying can't be worn with the Belt of Many Things, Circlet of Many Thoughts or Belt of Lifting.</summary>
        public bool CompatibleWith(ItemStack stack, ItemSlot intoSlot)
        {
            if (stack?.Collectible.Code.Domain != LostRelicsMod.Domain) return true;
            string path = stack.Collectible.Code.Path;
            bool OtherHolds(string p)
            {
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i] == intoSlot || i == LiftBagSlot) continue;
                    if (Holds(i, p)) return true;
                }
                return false;
            }
            if (path == "cloak-carrying")
            {
                foreach (var c in carryingConflicts) if (OtherHolds(c)) return false;
            }
            else if (Array.IndexOf(carryingConflicts, path) >= 0 && OtherHolds("cloak-carrying")) return false;
            return true;
        }

        bool Holds(int i, string path)
        {
            var st = slots[i].Itemstack;
            return st != null && st.Collectible.Code.Domain == LostRelicsMod.Domain && st.Collectible.Code.Path == path;
        }

        public override float GetSuitability(ItemSlot sourceSlot, ItemSlot targetSlot, bool isMerge)
        {
            // Only grab things that actually fit, and prefer this over the backpack for relics.
            // Don't auto-equip things picked up off the ground; only deliberate moves (click / shift-click).
            if (sourceSlot is DummySlot || sourceSlot?.Inventory == null) return 0f;
            return targetSlot.CanHold(sourceSlot) ? 3f : 0f;
        }

        public override void FromTreeAttributes(ITreeAttribute tree)
        {
            var t = tree?.GetTreeAttribute("slots");
            for (int i = 0; i < slots.Length; i++)
            {
                var st = t?.GetItemstack(i.ToString());
                if (st != null && Api?.World != null && !st.ResolveBlockOrItem(Api.World)) st = null;
                slots[i].Itemstack = st;
            }
        }

        public override void ToTreeAttributes(ITreeAttribute tree)
        {
            var t = new TreeAttribute();
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i].Itemstack != null) t.SetItemstack(i.ToString(), slots[i].Itemstack.Clone());
            }
            tree["slots"] = t;
        }
    }
}
