using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace LostRelics
{
    /// <summary>Adds a "Relics" tab to the character dialog with the jewelry slots.</summary>
    public static class JewelryTab
    {
        static ICoreClientAPI capi;
        static LostRelicsMod mod;

        public static void Setup(ICoreClientAPI api, LostRelicsMod m)
        {
            capi = api;
            mod = m;
            var dlg = api.Gui.LoadedGuis.Find(d => d is GuiDialogCharacterBase) as GuiDialogCharacterBase;
            if (dlg == null)
            {
                api.Logger.Warning("[lostrelics] Character dialog not found, relic tab not added.");
                return;
            }
            dlg.Tabs.Add(new GuiTab { Name = Lang.Get("lostrelics:tab-relics"), DataInt = dlg.Tabs.Count });
            dlg.RenderTabHandlers.Add(Compose);
        }

        static void SendInvPacket(object packet)
        {
            capi.Network.SendPacketClient(packet);
        }

        static void Compose(GuiComposer compo)
        {
            var inv = mod.ClientInv;
            if (inv == null) return;

            var font = CairoFont.WhiteSmallText();
            var dim = CairoFont.WhiteDetailText().WithColor(new double[] { 0.75, 0.72, 0.65, 1 });
            double pad = GuiElementItemSlotGridBase.unscaledSlotPadding;
            double slot = GuiElementPassiveItemSlot.unscaledSlotSize + pad;

            double y = 25;
            compo.AddStaticText(Lang.Get("lostrelics:slot-rings"), font, ElementBounds.Fixed(0, y, 300, 20));
            y += 22;
            compo.AddItemSlotGrid(inv, SendInvPacket, 4, new[] { 0, 1, 2, 3 }, ElementStdBounds.SlotGrid(EnumDialogArea.None, 0, y, 4, 1), "lrRings");
            y += slot + 14;

            string[] keys = { "necklace", "circlet", "gauntlet", "belt", "cloak" };
            int[] ids = { 4, 5, 6, 7, InventoryJewelry.CloakSlot };
            for (int i = 0; i < keys.Length; i++)
            {
                double x = i * (slot + 22);
                compo.AddStaticText(Lang.Get("lostrelics:slot-" + keys[i]), font, ElementBounds.Fixed(x, y, slot + 22, 20));
                compo.AddItemSlotGrid(inv, SendInvPacket, 1, new[] { ids[i] }, ElementStdBounds.SlotGrid(EnumDialogArea.None, x, y + 22, 1, 1), "lr" + keys[i]);
            }
            y += 22 + slot + 14;

            // Extra slots from the Belt of Many Things (ring, gauntlet) and Circlet of Many Thoughts (ring, necklace)
            compo.AddStaticText(Lang.Get("lostrelics:slot-manythings"), font, ElementBounds.Fixed(0, y, 2 * (slot + 22), 20));
            compo.AddStaticText(Lang.Get("lostrelics:slot-manythoughts"), font, ElementBounds.Fixed(2 * (slot + 22), y, 3 * (slot + 22), 20));
            int[] extra = { 10, 11, 12, 13 };
            for (int i = 0; i < 4; i++)
            {
                double x = i * (slot + 22);
                compo.AddItemSlotGrid(inv, SendInvPacket, 1, new[] { extra[i] }, ElementStdBounds.SlotGrid(EnumDialogArea.None, x, y + 22, 1, 1), "lrextra" + i);
            }
            y += 22 + slot + 14;

            // Extra slots from the Cape of Carrying: belt, gauntlet, circlet, necklace, ring
            compo.AddStaticText(Lang.Get("lostrelics:slot-carrying"), font, ElementBounds.Fixed(0, y, 5 * (slot + 22), 20));
            for (int i = 0; i < 5; i++)
            {
                double x = i * (slot + 22);
                compo.AddItemSlotGrid(inv, SendInvPacket, 1, new[] { 14 + i }, ElementStdBounds.SlotGrid(EnumDialogArea.None, x, y + 22, 1, 1), "lrcarry" + i);
            }
            y += 22 + slot + 14;

            // The extra bag slot now sits next to the hotbar bag slots (HudLiftBag) while the Belt of Lifting is worn.
            compo.AddStaticText(Lang.Get("lostrelics:slot-liftbag-hint"), dim, ElementBounds.Fixed(0, y, 380, 40));
        }
    }
}
