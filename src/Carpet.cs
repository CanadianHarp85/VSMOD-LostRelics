using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace LostRelics
{
    /// <summary>
    /// Magic Carpet: a one-seat flying "boat" that keeps the height it was placed at.
    /// W speeds up forward, S slows down / reverses, holding both stops it, A/D turn very slowly.
    /// Double-tap sneak to get off.
    /// </summary>
    public class EntityMagicCarpet : EntityBoat, ISeatInstSupplier
    {
        const double MaxForward = 0.09;
        const double MaxBackward = 0.04;
        const double Accel = 0.03;     // per second
        const double TurnRate = 0.012; // radians-ish per tick unit, very slow

        double holdY = double.NaN;
        const double BoostSpeed = MaxForward * 2;
        const float BoostDuration = 7f;
        const double DoubleTapWindow = 0.35;
        double secondsSinceForwardPress = double.PositiveInfinity;
        float boostRemaining;
        bool wasForward;
        Entity boostRider;

        // Track input edges rather than key-repeat events. Do not allow a held key
        // or a second double tap to extend an already active boost.
        void UpdateBoost(EntityControls controls, float dt)
        {
            var rider = GetBehavior<EntityBehaviorSeatable>()?.Controller;
            if (controls == null || rider != boostRider)
            {
                boostRider = rider;
                boostRemaining = 0;
                secondsSinceForwardPress = double.PositiveInfinity;
                wasForward = controls?.Forward == true;
                if (controls == null) return;
            }
            secondsSinceForwardPress += dt;
            boostRemaining = Math.Max(0, boostRemaining - dt);
            if (controls.Forward && !wasForward && !controls.Backward)
            {
                if (secondsSinceForwardPress <= DoubleTapWindow && boostRemaining <= 0 && ForwardSpeed <= MaxForward)
                {
                    boostRemaining = BoostDuration;
                    ForwardSpeed = BoostSpeed;
                    secondsSinceForwardPress = double.PositiveInfinity;
                }
                else secondsSinceForwardPress = 0;
            }
            wasForward = controls.Forward;
            if (controls.Backward) boostRemaining = 0;
        }

        public override bool ApplyGravity => false;
        public override double SwimmingOffsetY => 0;

        public override void Initialize(EntityProperties properties, ICoreAPI api, long InChunkIndex3d)
        {
            base.Initialize(properties, api, InChunkIndex3d);
            if (WatchedAttributes.HasAttribute("lrHoldY")) holdY = WatchedAttributes.GetDouble("lrHoldY");
            else
            {
                holdY = Pos.Y + 0.6;
                WatchedAttributes.SetDouble("lrHoldY", holdY);
            }
        }

        public new IMountableSeat CreateSeat(IMountable mountable, string seatId, SeatConfig config)
        {
            return new CarpetSeat(mountable, seatId, config);
        }

        EntityControls ControllerControls()
        {
            var seatable = GetBehavior<EntityBehaviorSeatable>();
            if (seatable == null) return null;
            seatable.Controller = null;
            foreach (var s in seatable.Seats)
            {
                if (s is EntityBoatSeat seat && seat.Config.Controllable && seat.Passenger is EntityPlayer)
                {
                    seatable.Controller = seat.Passenger;
                    return seat.controls;
                }
            }
            return null;
        }

        public override Vec2d SeatsToMotion(float dt) => new Vec2d();

        protected override void updateBoatAngleAndMotion(float dt)
        {
            dt = Math.Min(0.5f, dt);
            var c = ControllerControls();
            UpdateBoost(c, dt);

            if (c == null)
            {
                ForwardSpeed *= Math.Max(0, 1 - dt * 2);
                AngularVelocity = 0;
            }
            else
            {
                if (c.Forward && c.Backward) ForwardSpeed *= Math.Max(0, 1 - dt * 6);
                else if (boostRemaining > 0) ForwardSpeed = BoostSpeed;
                else if (ForwardSpeed > MaxForward && !c.Backward) ForwardSpeed = Math.Max(MaxForward, ForwardSpeed - Accel * dt);
                else if (c.Forward) ForwardSpeed = Math.Min(MaxForward, ForwardSpeed + Accel * dt);
                else if (c.Backward) ForwardSpeed = Math.Max(-MaxBackward, ForwardSpeed - Accel * dt);
                // Neither pressed: keep gliding steadily at the current speed.

                if (c.Left && !c.Right) AngularVelocity = TurnRate;
                else if (c.Right && !c.Left) AngularVelocity = -TurnRate;
                else AngularVelocity = 0;
            }
            if (Math.Abs(ForwardSpeed) < 0.0005) ForwardSpeed = 0;

            var pos = Pos;
            // Same convention as vanilla boats: travel along the negative view vector.
            var view = pos.GetViewVector().Mul((float)-ForwardSpeed).ToVec3d();
            pos.Motion.X = view.X;
            pos.Motion.Z = view.Z;

            if (double.IsNaN(holdY)) holdY = WatchedAttributes.GetDouble("lrHoldY", pos.Y);
            pos.Motion.Y = GameMath.Clamp((holdY - pos.Y) * 0.15, -0.05, 0.05);

            var mb = GetBehavior<EntityBehaviorPassivePhysicsMultiBox>();
            if (AngularVelocity != 0)
            {
                float dyaw = (float)AngularVelocity * dt * 30f;
                if (mb == null || mb.AdjustCollisionBoxesToYaw(dt, true, pos.Yaw + dyaw)) pos.Yaw += dyaw;
            }
            else mb?.AdjustCollisionBoxesToYaw(dt, true, pos.Yaw);
            pos.Roll = 0;
            pos.Pitch = 0;
        }

        /// <summary>Shift-click (left or right) an empty carpet to roll it up.</summary>
        public override void OnInteract(EntityAgent byEntity, ItemSlot itemslot, Vec3d hitPosition, EnumInteractMode mode)
        {
            if (byEntity != null && (byEntity.Controls.ShiftKey || byEntity.Controls.Sneak) && Alive)
            {
                var seatable = GetBehavior<EntityBehaviorSeatable>();
                if (seatable == null || !seatable.AnyMounted())
                {
                    if (World.Side == EnumAppSide.Server)
                    {
                        var item = World.GetItem(Code);
                        if (item != null)
                        {
                            var stack = new ItemStack(item, 1);
                            if (!byEntity.TryGiveItemStack(stack)) World.SpawnItemEntity(stack, Pos.XYZ);
                        }
                        World.PlaySoundAt(new AssetLocation("game:sounds/block/cloth"), this, null, true, 16, 1f);
                        Die(EnumDespawnReason.PickedUp);
                    }
                    return;
                }
            }
            base.OnInteract(byEntity, itemslot, hitPosition, mode);
        }

        // No water splashes: a carpet flies.
        public override void OnAsyncParticleTick(float dt, IAsyncParticleManager manager) { }

        public override void OnGameTick(float dt)
        {
            // Vanilla boats only pick a controller while swimming. The carpet never swims, so do it here:
            // with a controller set, the rider's client simulates the flight and the server accepts it.
            var c = ControllerControls();
            if (World.Side == EnumAppSide.Server && c == null && Alive) updateBoatAngleAndMotion(dt);
            base.OnGameTick(dt);
            if (World.Side == EnumAppSide.Client && World.Rand.NextDouble() < 0.15)
            {
                Fx.Sparkle(World, Pos.XYZ.Add(0, 0.05, 0), ColorUtil.ToRgba(200, 255, 220, 140), 1, 0.7f);
            }
        }
    }

    public class CarpetSeat : EntityBoatSeat
    {
        long lastSneakMs;

        public CarpetSeat(IMountable mountable, string seatId, SeatConfig config) : base(mountable, seatId, config)
        {
            controls.OnAction = OnCarpetAction;
        }

        void OnCarpetAction(EnumEntityAction action, bool on, ref EnumHandling handled)
        {
            if (action != EnumEntityAction.Sneak || !on) return;
            long now = Environment.TickCount64;
            if (now - lastSneakMs < 450)
            {
                lastSneakMs = 0;
                (Passenger as EntityAgent)?.TryUnmount();
                controls.StopAllMovement();
            }
            else lastSneakMs = now;
        }
    }
}
