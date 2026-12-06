using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace LostRelics
{
    /// <summary>
    /// Belt of Lifting: shows the 5th bag slot right next to the 4 vanilla bag slots at the end of the hotbar,
    /// only while the belt is worn.
    /// </summary>
    public class HudLiftBag : HudElement
    {
        readonly LostRelicsMod mod;
        bool shown;

        public HudLiftBag(ICoreClientAPI capi, LostRelicsMod mod) : base(capi)
        {
            this.mod = mod;
            capi.Event.RegisterGameTickListener(_ => Refresh(), 500);
        }

        public override string ToggleKeyCombinationCode => null;
        public override bool Focusable => false;
        public override double DrawOrder => 0.2;

        void Refresh()
        {
            var e = capi.World.Player?.Entity;
            bool want = e != null && mod.ClientInv != null && (LostRelicsMod.Worn(e, "lifting") || LostRelicsMod.Worn(e, "carrying"));
            if (want == shown) return;
            shown = want;
            if (want) { Compose(); TryOpen(); }
            else TryClose();
        }

        void Compose()
        {
            // Vanilla hotbar: 850 wide, centred at the bottom, offset 5 up; bag slots end 10 from its right edge.
            double slot = GuiElementPassiveItemSlot.unscaledSlotSize + GuiElementItemSlotGridBase.unscaledSlotPadding;
            double width = slot + 20;
            var dialogBounds = new ElementBounds
            {
                Alignment = EnumDialogArea.CenterBottom,
                BothSizing = ElementSizing.Fixed,
                fixedWidth = width,
                fixedHeight = 80
            }.WithFixedAlignmentOffset(850 / 2.0 + width / 2.0 + 4, 5);
            var slotBounds = ElementStdBounds.SlotGrid(EnumDialogArea.LeftFixed, 10, 10, 1, 1);

            SingleComposer = capi.Gui.CreateCompo("lostrelics-liftbag", dialogBounds.FlatCopy().FixedGrow(0, 20))
                .BeginChildElements(dialogBounds)
                .AddShadedDialogBG(ElementBounds.Fill, false)
                .AddItemSlotGrid(mod.ClientInv, p => capi.Network.SendPacketClient(p), 1, new[] { InventoryJewelry.LiftBagSlot }, slotBounds, "liftbag")
                .EndChildElements()
                .Compose();
            SingleComposer.GetSlotGrid("liftbag").KeyboardControlEnabled = false;
        }

        public override bool TryClose() { shown = false; return base.TryClose(); }
        public override void OnRenderGUI(float deltaTime)
        {
            if (shown) base.OnRenderGUI(deltaTime);
        }
    }
}
