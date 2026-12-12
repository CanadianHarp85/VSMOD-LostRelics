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
        const double Accel = 0.12;     // per second: full speed in under a second
        const double TurnRate = 0.012; // radians-ish per tick unit, very slow

        const bool DebugCarpet = false;
        long nextDebugAt;
        bool physicsRan;
        const string RouteAttr = "lrGenieRoute";
        const string HoldAttr = "lrHoldY";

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
            if (controls == null) return;
            secondsSinceForwardPress += dt;
            boostRemaining = Math.Max(0, boostRemaining - dt);
            if (controls.Forward && !wasForward && !controls.Backward && boostRemaining <= 0)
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

        }

        public override bool ApplyGravity => false;
        public override double SwimmingOffsetY => 0;

        public override void Initialize(EntityProperties properties, ICoreAPI api, long InChunkIndex3d)
        {
            base.Initialize(properties, api, InChunkIndex3d);
            if (GetBehavior<EntityBehaviorPassivePhysicsMultiBox>() is { } physics && DebugCarpet)
                physics.OnPhysicsTickCallback += _ => physicsRan = true;
            if (WatchedAttributes.HasAttribute(HoldAttr)) holdY = WatchedAttributes.GetDouble(HoldAttr);
            else
            {
                holdY = Pos.Y + 0.6;
                WatchedAttributes.SetDouble(HoldAttr, holdY);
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
            var rider = GetBehavior<EntityBehaviorSeatable>()?.Controller as EntityPlayer;
            LogCarpet(c, rider);
            if (rider != null && (World.Side == EnumAppSide.Server ||
                (Api is ICoreClientAPI capi && capi.World.Player?.Entity != rider))) return;

            if (WatchedAttributes.GetTreeAttribute(RouteAttr) is { } route)
            {
                UpdateBoost(null, dt);
                UpdateFlight(route, rider);
                return;
            }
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

                // Power steering: turns twice as fast when W isn't held.
                double turn = c.Forward ? TurnRate : TurnRate * 2;
                if (c.Left && !c.Right) AngularVelocity = turn;
                else if (c.Right && !c.Left) AngularVelocity = -turn;
                else AngularVelocity = 0;
            }
            // Snap tiny speeds to zero only when nothing is pressed. (Snapping while W was held erased the
            // per-frame speed gain at high frame rates, so the carpet never started moving.)
            if ((c == null || (!c.Forward && !c.Backward)) && Math.Abs(ForwardSpeed) < 0.0005) ForwardSpeed = 0;

            var pos = Pos;
            // Boat geometry faces opposite its view vector. The player faces the view vector.
            var view = EntityPos.GetViewVector(0, pos.Yaw).Mul((float)ForwardSpeed).ToVec3d();
            pos.Motion.X = view.X;
            pos.Motion.Z = view.Z;

            holdY = WatchedAttributes.GetDouble(HoldAttr, pos.Y);
            pos.Motion.Y = GameMath.Clamp((holdY - pos.Y) * 0.15, -0.05, 0.05);

            var mb = GetBehavior<EntityBehaviorPassivePhysicsMultiBox>();
            if (AngularVelocity != 0)
            {
                float dyaw = (float)AngularVelocity * dt * 30f;
                if (mb == null || mb.AdjustCollisionBoxesToYaw(dt, false, pos.Yaw + dyaw)) pos.Yaw += dyaw;
            }
            else mb?.AdjustCollisionBoxesToYaw(dt, false, pos.Yaw);
            pos.Roll = 0;
            pos.Pitch = 0;
        }

        void LogCarpet(EntityControls c, EntityPlayer rider)
        {
            if (!DebugCarpet || World.ElapsedMilliseconds < nextDebugAt) return;
            var seatsDbg = GetBehavior<EntityBehaviorSeatable>()?.Seats;
            Entity passenger = null;
            if (seatsDbg != null) foreach (var st in seatsDbg) if (st?.Passenger != null) passenger = st.Passenger;
            if (passenger == null) return;
            rider ??= passenger as EntityPlayer;
            if (rider == null) return;
            nextDebugAt = World.ElapsedMilliseconds + 1000;
            var seatable = GetBehavior<EntityBehaviorSeatable>();
            Api.Logger.Notification("[lostrelics][carpet] side={0} controller={1} forward={2} speed={3} motion={4} yaw={5} riderYaw={6} physicsRan={7} state={8} pos={9} onGround={10} collided={11} mountedOnThis={12} local={13} route={14}",
                World.Side, GetBehavior<EntityBehaviorSeatable>()?.Controller?.EntityId, c?.Forward, ForwardSpeed, Pos.Motion, Pos.Yaw, rider.Pos.Yaw, physicsRan, State, Pos.XYZ, OnGround, Collided,
                rider.MountedOn?.Entity == this, (Api as ICoreClientAPI)?.World.Player?.Entity == rider, WatchedAttributes.HasAttribute(RouteAttr));
            physicsRan = false;
        }

        internal void SetAutopilot(BlockPos destination, string channel)
        {
            var route = new Vintagestory.API.Datastructures.TreeAttribute();
            route.SetInt("x", destination.X);
            route.SetInt("y", destination.Y);
            route.SetInt("z", destination.Z);
            route.SetInt("dimension", destination.dimension);
            route.SetString("channel", channel);
            route.SetDouble("originX", Pos.X);
            route.SetDouble("originZ", Pos.Z);
            double dx = destination.X + .5 - Pos.X, dz = destination.Z + .5 - Pos.Z;
            int steps = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(dx), Math.Abs(dz))));
            double cruise = Math.Max(Pos.Y, destination.Y + .75) + 5;
            if (steps > 512) cruise = World.BlockAccessor.MapSizeY + 4;
            for (int i = 0; i <= steps && steps <= 512; i++)
            {
                var at = new BlockPos((int)Math.Floor(Pos.X + dx * i / steps), 1,
                    (int)Math.Floor(Pos.Z + dz * i / steps), Pos.Dimension);
                if (World.BlockAccessor.GetChunkAtBlockPos(at) == null)
                {
                    cruise = World.BlockAccessor.MapSizeY + 4;
                    break;
                }
                cruise = Math.Max(cruise, World.BlockAccessor.GetRainMapHeightAt(at) + 5);
            }
            route.SetDouble("cruise", cruise);
            WatchedAttributes[RouteAttr] = route;
            WatchedAttributes.MarkPathDirty(RouteAttr);
        }

        static BlockPos Destination(Vintagestory.API.Datastructures.ITreeAttribute route)
            => new BlockPos(route.GetInt("x"), route.GetInt("y"), route.GetInt("z"), route.GetInt("dimension"));

        Vec3d Waypoint(Vintagestory.API.Datastructures.ITreeAttribute route)
        {
            var to = Destination(route);
            double offset = to.InternalY - to.Y;
            var cruise = route.GetDouble("cruise") + offset;
            return route.GetInt("phase") switch
            {
                0 => new Vec3d(route.GetDouble("originX"), cruise, route.GetDouble("originZ")),
                1 => new Vec3d(to.X + .5, cruise, to.Z + .5),
                _ => new Vec3d(to.X + .5, to.InternalY + .75, to.Z + .5)
            };
        }

        void AdvanceFlight(Vintagestory.API.Datastructures.ITreeAttribute route, bool mounted)
        {
            var destination = Destination(route);
            if (!RouteMatchesDimension(route))
            {
                FinishFlight();
                return;
            }
            if (!mounted) return;

            if (!LampRegistry.DestinationActive(destination, route.GetString("channel")))
            {
                StopAndNotify("lamp-no-pair");
                return;
            }

            int phase = route.GetInt("phase");
            if (phase == 2 && !HasLandingClearance(World.BlockAccessor, destination))
            {
                StopAndNotify("lamp-landing-blocked");
                return;
            }
            if (Pos.XYZ.SquareDistanceTo(Waypoint(route)) > .04) return;
            if (phase == 2) FinishFlight();
            else
            {
                route.SetInt("phase", phase + 1);
                WatchedAttributes.MarkPathDirty(RouteAttr);
            }

            void StopAndNotify(string message)
            {
                if (GetBehavior<EntityBehaviorSeatable>()?.Controller is EntityPlayer rider)
                    LampRegistry.Notice(rider.Player as Vintagestory.API.Server.IServerPlayer, message);
                FinishFlight();
            }
        }

        bool RouteMatchesDimension(Vintagestory.API.Datastructures.ITreeAttribute route)
            => route.GetInt("dimension") == Pos.Dimension;

        internal static bool HasLandingClearance(IBlockAccessor blocks, BlockPos destination)
        {
            var bottom = destination.UpCopy();
            var top = destination.UpCopy(2);
            return blocks.IsValidPos(bottom) && blocks.IsValidPos(top) &&
                blocks.GetChunkAtBlockPos(bottom) != null &&
                blocks.GetBlock(bottom).GetCollisionBoxes(blocks, bottom) is not { Length: > 0 } &&
                blocks.GetBlock(top).GetCollisionBoxes(blocks, top) is not { Length: > 0 };
        }

        void FinishFlight()
        {
            holdY = Pos.Y;
            WatchedAttributes.SetDouble(HoldAttr, holdY);
            WatchedAttributes.RemoveAttribute(RouteAttr);
            Pos.Motion.Set(0, 0, 0);
            ForwardSpeed = 0;
        }

        void UpdateFlight(Vintagestory.API.Datastructures.ITreeAttribute route, EntityPlayer rider)
        {
            ForwardSpeed = 0;
            AngularVelocity = 0;
            Pos.Motion.Set(0, 0, 0);
            if (rider == null || !RouteMatchesDimension(route)) return;
            var delta = Waypoint(route) - Pos.XYZ;
            var distance = delta.Length();
            if (distance < .06) return;
            Pos.Motion.Set(delta * Math.Min(1, BoostSpeed / distance));
            if (route.GetInt("phase") == 1) Pos.Yaw = (float)Math.Atan2(-delta.X, -delta.Z);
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
            if (World.Side == EnumAppSide.Server && WatchedAttributes.GetTreeAttribute(RouteAttr) is { } route)
                AdvanceFlight(route, c != null);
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
