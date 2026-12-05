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

            string[] keys = { "necklace", "circlet", "gauntlet", "belt" };
            for (int i = 0; i < 4; i++)
            {
                double x = i * (slot + 22);
                compo.AddStaticText(Lang.Get("lostrelics:slot-" + keys[i]), font, ElementBounds.Fixed(x, y, slot + 22, 20));
                compo.AddItemSlotGrid(inv, SendInvPacket, 1, new[] { 4 + i }, ElementStdBounds.SlotGrid(EnumDialogArea.None, x, y + 22, 1, 1), "lr" + keys[i]);
            }
            y += 22 + slot + 14;

            compo.AddStaticText(Lang.Get("lostrelics:slot-liftbag"), font, ElementBounds.Fixed(0, y, 380, 20));
            y += 22;
            compo.AddItemSlotGrid(inv, SendInvPacket, 1, new[] { InventoryJewelry.LiftBagSlot }, ElementStdBounds.SlotGrid(EnumDialogArea.None, 0, y, 1, 1), "lrLiftbag");
            compo.AddStaticText(Lang.Get("lostrelics:slot-liftbag-hint"), dim, ElementBounds.Fixed(slot + 10, y + 6, 300, 40));
        }
    }
}
