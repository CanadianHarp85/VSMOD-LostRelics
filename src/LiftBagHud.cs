using System;
using System.Reflection;
using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace LostRelics
{
    /// <summary>
    /// The 5th bag slot (Belt of Lifting / Cape of Carrying) is added to the vanilla hotbar itself, right after the
    /// 4 bag slots, with the same basket icon and spacing. The hotbar grows by one slot while it's there.
    /// </summary>
    public static class HotbarBagSlot
    {
        const string GridKey = "lrliftbag";
        static ICoreClientAPI capi;
        static LostRelicsMod mod;
        static bool shownInHotbar;

        public static void Start(ICoreClientAPI api, LostRelicsMod m)
        {
            capi = api;
            mod = m;
            api.Event.RegisterGameTickListener(_ => Refresh(), 500);
        }

        static bool Wanted => mod?.ClientInv != null && mod.ClientInv.HasExtraBag;

        /// <summary>Recompose the hotbar when the slot should appear or disappear.</summary>
        public static void Refresh()
        {
            if (capi == null || Wanted == shownInHotbar) return;
            try
            {
                var hud = capi.Gui.LoadedGuis.Find(d => d.GetType().Name == "HudHotbar");
                var compose = hud == null ? null : AccessTools.Method(hud.GetType(), "ComposeGuis");
                if (compose == null) return;
                shownInHotbar = Wanted; // set first so a failure doesn't retry every tick
                compose.Invoke(hud, null);
            }
            catch (Exception e)
            {
                capi.Logger.Error("[lostrelics] Could not add the extra bag slot to the hotbar: {0}", e.InnerException?.Message ?? e.Message);
            }
        }

        /// <summary>Harmony postfix on GuiComposerHelpers.AddItemSlotGrid (the overload with selective slots).</summary>
        public static void AfterAddSlotGrid(GuiComposer composer, ElementBounds bounds, string key)
        {
            if (key != "backpackgrid" || composer?.DialogName != "inventory-hotbar") return;
            bool want = Wanted;
            shownInHotbar = want;
            if (!want) return;
            try
            {
                double step = GuiElementPassiveItemSlot.unscaledSlotSize + GuiElementItemSlotGridBase.unscaledSlotPadding;
                // Widen the hotbar panel by one slot and shift the vanilla bag slots left to make room.
                if (bounds.ParentBounds != null) bounds.ParentBounds.fixedWidth += step;
                if (composer.Bounds != null) composer.Bounds.fixedWidth += step;
                bounds.fixedOffsetX -= step;

                var mine = ElementStdBounds.SlotGrid(EnumDialogArea.RightFixed, 0, 10, 1, 1).WithFixedAlignmentOffset(-10, 0);
                composer.AddItemSlotGrid(mod.ClientInv, p => capi.Network.SendPacketClient(p), 1, new[] { InventoryJewelry.LiftBagSlot }, mine, GridKey);
            }
            catch (Exception e)
            {
                capi?.Logger.Error("[lostrelics] Extra bag slot: {0}", e.Message);
            }
        }

        public static MethodInfo TargetMethod()
        {
            return AccessTools.Method(typeof(GuiComposerHelpers), nameof(GuiComposerHelpers.AddItemSlotGrid),
                new[] { typeof(GuiComposer), typeof(IInventory), typeof(Action<object>), typeof(int), typeof(int[]), typeof(ElementBounds), typeof(string) });
        }
    }
}
