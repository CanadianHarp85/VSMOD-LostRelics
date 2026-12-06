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
            if (want)
            {
                try { Compose(); TryOpen(); }
                catch (System.Exception ex)
                {
                    // Never take the game down over this little HUD; the bag slot still works through the backpack.
                    capi.Logger.Error("[lostrelics] Could not show the extra bag slot: {0}", ex.Message);
                }
            }
            else TryClose();
        }

        void Compose()
        {
            // Sits just right of the vanilla hotbar (850 wide, centred at the bottom, 5 up).
            // The alignment offset goes on the dialog itself; child bounds stay at 0,0 so the
            // background blur region stays inside the surface.
            double pad = GuiStyle.ElementToDialogPadding;
            double slot = GuiElementPassiveItemSlot.unscaledSlotSize + GuiElementItemSlotGridBase.unscaledSlotPadding;
            double width = slot + 2 * pad;

            var slotBounds = ElementStdBounds.SlotGrid(EnumDialogArea.None, 0, 0, 1, 1);
            var bgBounds = ElementBounds.Fill.WithFixedPadding(pad);
            bgBounds.BothSizing = ElementSizing.FitToChildren;
            bgBounds.WithChildren(slotBounds);
            var dialogBounds = ElementStdBounds.AutosizedMainDialog
                .WithAlignment(EnumDialogArea.CenterBottom)
                .WithFixedAlignmentOffset(850 / 2.0 + width / 2.0 + 4, 0);

            SingleComposer = capi.Gui.CreateCompo("lostrelics-liftbag", dialogBounds)
                .AddShadedDialogBG(bgBounds, false)
                .BeginChildElements(bgBounds)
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
