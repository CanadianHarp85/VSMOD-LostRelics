using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace LostRelics
{
    /// <summary>Adds relic equipment beside the character preview.</summary>
    public static class JewelryTab
    {
        static ICoreClientAPI capi;
        static LostRelicsMod mod;

        public static void Setup(ICoreClientAPI api, LostRelicsMod m)
        {
            capi = api;
            mod = m;
            var dlg = api.Gui.LoadedGuis.Find(d => d is GuiDialogCharacterBase) as GuiDialogCharacterBase;
            if (dlg == null || dlg.RenderTabHandlers.Count == 0)
            {
                api.Logger.Warning("[lostrelics] Character equipment panel unavailable.");
                return;
            }
            var character = dlg.RenderTabHandlers[0];
            dlg.RenderTabHandlers[0] = composer =>
            {
                character?.Invoke(composer);
                Compose(composer);
            };
        }

        static void SendInvPacket(object packet)
        {
            capi.Network.SendPacketClient(packet);
        }

        /// <summary>Which extra rows are visible; the tab is rebuilt when this changes.</summary>
        public static string LayoutSignature(InventoryJewelry inv)
        {
            if (inv == null) return "";
            return inv.WearsBase("belt-manythings") + "|" + inv.WearsBase("circlet-manythoughts") + "|" + inv.WearsBase("cloak-carrying") + "|" + inv.HasExtraBag;
        }

        static string lastSignature = "";

        /// <summary>Rebuild the equipment panel when a relic grants or removes slots.</summary>
        public static void RefreshIfNeeded()
        {
            string sig = LayoutSignature(mod?.ClientInv);
            if (sig == lastSignature) return;
            lastSignature = sig;
            var dlg = capi?.Gui.LoadedGuis.Find(d => d is GuiDialogCharacterBase) as GuiDialogCharacterBase;
            if (dlg == null || !dlg.IsOpened()) return;
            try
            {
                var cur = HarmonyLib.AccessTools.Field(dlg.GetType(), "curTab");
                var compose = HarmonyLib.AccessTools.Method(dlg.GetType(), "ComposeGuis");
                if (cur == null || compose == null) return;
                int tab = (int)cur.GetValue(dlg);
                if (tab == 0) compose.Invoke(dlg, null);
            }
            catch (Exception e) { capi.Logger.Warning("[lostrelics] Could not refresh the Relics tab: {0}", e.Message); }
        }

        static void Compose(GuiComposer compo)
        {
            var inv = mod.ClientInv;
            if (inv == null) return;
            lastSignature = LayoutSignature(inv);

            var font = CairoFont.WhiteSmallText();
            var dim = CairoFont.WhiteDetailText().WithColor(new double[] { 0.75, 0.72, 0.65, 1 });
            double pad = GuiElementItemSlotGridBase.unscaledSlotPadding;
            double slot = GuiElementPassiveItemSlot.unscaledSlotSize + pad;

            const double left = 370;
            compo.AddStaticText(Lang.Get("lostrelics:equipment-visible"), dim, ElementBounds.Fixed(0, slot * 6 + 20, 340, 20));
            compo.AddStaticText(Lang.Get("lostrelics:equipment-relics"), font, ElementBounds.Fixed(left, 0, 300, 20));
            double y = 25;
            compo.AddStaticText(Lang.Get("lostrelics:slot-rings"), font, ElementBounds.Fixed(left, y, 300, 20));
            y += 22;
            compo.AddItemSlotGrid(inv, SendInvPacket, 4, new[] { 0, 1, 2, 3 }, ElementStdBounds.SlotGrid(EnumDialogArea.None, left, y, 4, 1), "lrRings");
            y += slot + 14;

            string[] keys = { "necklace", "circlet", "gauntlet", "belt", "cloak" };
            int[] ids = { 4, 5, 6, 7, InventoryJewelry.CloakSlot };
            for (int i = 0; i < keys.Length; i++)
            {
                double x = left + i * (slot + 22);
                compo.AddStaticText(Lang.Get("lostrelics:slot-" + keys[i]), font, ElementBounds.Fixed(x, y, slot + 22, 20));
                compo.AddItemSlotGrid(inv, SendInvPacket, 1, new[] { ids[i] }, ElementStdBounds.SlotGrid(EnumDialogArea.None, x, y + 22, 1, 1), "lr" + keys[i]);
            }
            y += 22 + slot + 14;

            // Extra rows only appear while the relic that grants them is worn.
            void ExtraRow(string titleKey, int[] slotIds, string[] types, string code)
            {
                compo.AddStaticText(Lang.Get(titleKey), font, ElementBounds.Fixed(left, y, 380, 20));
                y += 24;
                for (int k = 0; k < slotIds.Length; k++)
                {
                    double x = left + k * (slot + 22);
                    compo.AddStaticText(Lang.Get("lostrelics:lbl-" + types[k]), dim, ElementBounds.Fixed(x, y, slot + 22, 18));
                    compo.AddItemSlotGrid(inv, SendInvPacket, 1, new[] { slotIds[k] }, ElementStdBounds.SlotGrid(EnumDialogArea.None, x, y + 18, 1, 1), code + k);
                }
                y += 18 + slot + 14;
            }
            if (inv.WearsBase("belt-manythings")) ExtraRow("lostrelics:slot-manythings", new[] { 10, 11 }, new[] { "ring", "gauntlet" }, "lrmanythings");
            if (inv.WearsBase("circlet-manythoughts")) ExtraRow("lostrelics:slot-manythoughts", new[] { 12, 13 }, new[] { "ring", "necklace" }, "lrmanythoughts");
            if (inv.WearsBase("cloak-carrying")) ExtraRow("lostrelics:slot-carrying", new[] { 14, 15, 16, 17, 18 }, new[] { "belt", "gauntlet", "circlet", "necklace", "ring" }, "lrcarrying");

            // The extra bag slot sits next to the hotbar bag slots (HotbarBagSlot) while the Belt of Lifting or Cape of Carrying is worn.
            if (inv.HasExtraBag) compo.AddStaticText(Lang.Get("lostrelics:slot-liftbag-hint"), dim, ElementBounds.Fixed(left, y, 340, 40));
        }
    }
}
