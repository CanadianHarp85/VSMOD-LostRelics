using System;
using System.Collections.Generic;
using System.Text;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace LostRelics
{
    /// <summary>
    /// Thunderlord Ritual (needs Stand Resolute, Temporal Field and Stability Spikes).
    /// Altar: Temporal Field Block with Enlightened Glass on all 4 sides and an Instability Beacon on top.
    /// Use the Thunderlord Tome on the beacon to charge it (tome used up, spike glows red). Then kill 2 Valkoyev
    /// within 6 blocks of it: the first kill drops the killer's temporal stability to 0, the second calls a Thunderlord Echo.
    /// </summary>
    public static class ThunderlordRitual
    {
        const string SaveKey = "lostrelics-chargedSpikes";
        const double KillRange = 6;
        public static readonly AssetLocation EchoCode = new AssetLocation(LostRelicsMod.Domain, "thunderlordecho");

        static ICoreServerAPI sapi;
        // spike position -> Valkoyev kills so far (0 or 1)
        static Dictionary<BlockPos, int> charged = new Dictionary<BlockPos, int>();

        public static bool Available(ICoreAPI api)
        {
            var ml = api?.ModLoader;
            return ml != null && ml.IsModEnabled("standresolute") && ml.IsModEnabled("temporalfield") && ml.IsModEnabled("stabilityspikes");
        }

        public static bool IsInstabilityBeacon(Block b) => b?.Code != null && b.Code.Domain == "stabilityspikes" && b.Code.Path == "unstablebeacon";

        public static bool IsAltar(IBlockAccessor ba, BlockPos spike)
        {
            if (!IsInstabilityBeacon(ba.GetBlock(spike))) return false;
            var core = spike.DownCopy();
            var cb = ba.GetBlock(core);
            if (cb?.Code == null || cb.Code.Domain != "temporalfield" || !cb.Code.Path.StartsWith("metalblock")) return false;
            foreach (var face in BlockFacing.HORIZONTALS)
            {
                var g = ba.GetBlock(core.AddCopy(face));
                if (g?.Code == null || g.Code.Domain != "standresolute" || g.Code.Path != "enlightenedglass") return false;
            }
            return true;
        }

        public static void StartServer(ICoreServerAPI api)
        {
            sapi = api;
            charged = new Dictionary<BlockPos, int>();
            if (!Available(api)) return;
            api.Event.SaveGameLoaded += Load;
            api.Event.GameWorldSave += Save;
            api.Event.OnEntityDeath += OnEntityDeath;
            api.Event.RegisterGameTickListener(OnGlowTick, 400);
        }

        static void Load()
        {
            charged.Clear();
            try
            {
                // Plain binary (no protobuf): count, then x,y,z,dim,kills per altar.
                var data = sapi.WorldManager.SaveGame.GetData(SaveKey + "V2");
                if (data != null)
                {
                    using var r = new System.IO.BinaryReader(new System.IO.MemoryStream(data));
                    int n = r.ReadInt32();
                    for (int i = 0; i < n; i++) charged[new BlockPos(r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32())] = r.ReadInt32();
                }
            }
            catch { }
        }

        static void Save()
        {
            var ms = new System.IO.MemoryStream();
            using (var w = new System.IO.BinaryWriter(ms))
            {
                w.Write(charged.Count);
                foreach (var kv in charged) { w.Write(kv.Key.X); w.Write(kv.Key.Y); w.Write(kv.Key.Z); w.Write(kv.Key.dimension); w.Write(kv.Value); }
            }
            sapi.WorldManager.SaveGame.StoreData(SaveKey + "V2", ms.ToArray());
        }

        public static bool IsCharged(BlockPos pos) => charged.ContainsKey(pos);

        /// <summary>Tome used on a block. Returns true if it charged an altar (tome should be used up).</summary>
        public static bool TryCharge(IServerPlayer player, BlockPos pos)
        {
            var ba = sapi.World.BlockAccessor;
            if (!IsInstabilityBeacon(ba.GetBlock(pos))) return false;
            if (!IsAltar(ba, pos))
            {
                player?.SendMessage(GlobalConstants.GeneralChatGroup, Lang.GetL(player.LanguageCode, "lostrelics:ritual-badaltar"), EnumChatType.Notification);
                return false;
            }
            if (IsCharged(pos))
            {
                player?.SendMessage(GlobalConstants.GeneralChatGroup, Lang.GetL(player.LanguageCode, "lostrelics:ritual-already"), EnumChatType.Notification);
                return false;
            }
            charged[pos.Copy()] = 0;
            var c = pos.ToVec3d().Add(0.5, 0.8, 0.5);
            sapi.World.PlaySoundAt(new AssetLocation("game:sounds/effect/translocate-breakdimension"), c.X, c.Y, c.Z, null, false, 32, 1f);
            Fx.Burst(sapi.World, c, RitualRed, 40);
            player?.SendMessage(GlobalConstants.GeneralChatGroup, Lang.GetL(player.LanguageCode, "lostrelics:ritual-charged"), EnumChatType.Notification);
            return true;
        }

        static readonly int RitualRed = ColorUtil.ToRgba(255, 230, 30, 20);

        // The charged beacon glows red.
        static void OnGlowTick(float dt)
        {
            if (charged.Count == 0) return;
            var ba = sapi.World.BlockAccessor;
            var gone = new List<BlockPos>();
            foreach (var pos in charged.Keys)
            {
                if (!ba.IsValidPos(pos) || ba.GetChunkAtBlockPos(pos) == null) continue;
                if (!IsInstabilityBeacon(ba.GetBlock(pos))) { gone.Add(pos); continue; }
                var c = pos.ToVec3d().Add(0.5, 0.6, 0.5);
                var props = new SimpleParticleProperties(3, 5, RitualRed, c.AddCopy(-0.3, 0, -0.3), c.AddCopy(0.3, 0.6, 0.3),
                    new Vec3f(-0.05f, 0.05f, -0.05f), new Vec3f(0.05f, 0.2f, 0.05f), 1.2f, -0.01f, 0.4f, 0.8f, EnumParticleModel.Quad);
                props.VertexFlags = 255 & VertexFlags.GlowLevelBitMask;
                props.OpacityEvolve = EvolvingNatFloat.create(EnumTransformFunction.LINEAR, -150);
                sapi.World.SpawnParticles(props);
            }
            foreach (var p in gone) charged.Remove(p);
        }

        static void OnEntityDeath(Entity entity, DamageSource damageSource)
        {
            if (charged.Count == 0 || !ResoluteCompat.IsValkoyev(entity) || ResoluteCompat.IsSummoned(entity)) return;
            var killer = damageSource?.GetCauseEntity() as EntityPlayer;
            if (killer == null) return;

            BlockPos spike = null;
            double best = KillRange * KillRange;
            foreach (var p in charged.Keys)
            {
                if (entity.Pos.Dimension != p.dimension) continue;
                double d = entity.Pos.SquareDistanceTo(p.X + 0.5, p.Y + 0.5, p.Z + 0.5);
                if (d <= best) { best = d; spike = p; }
            }
            if (spike == null || !IsAltar(sapi.World.BlockAccessor, spike)) return;

            var c = spike.ToVec3d().Add(0.5, 1, 0.5);
            int kills = charged[spike] + 1;
            if (kills == 1)
            {
                charged[spike] = 1;
                killer.WatchedAttributes.SetDouble("temporalStability", 0);
                sapi.World.PlaySoundAt(new AssetLocation("game:sounds/effect/tempstab-drain"), killer, null, false, 16, 1f);
                Fx.Burst(sapi.World, c, RitualRed, 60);
                if (killer.Player is IServerPlayer ksp) ksp.SendMessage(GlobalConstants.GeneralChatGroup, Lang.GetL(ksp.LanguageCode, "lostrelics:ritual-first"), EnumChatType.Notification);
                return;
            }

            charged.Remove(spike);
            Fx.Burst(sapi.World, c, RitualRed, 120);
            sapi.World.PlaySoundAt(new AssetLocation("game:sounds/weather/lightning-verynear"), c.X, c.Y, c.Z, null, false, 128, 1f);
            var type = sapi.World.GetEntityType(EchoCode);
            if (type == null) return;
            var echo = sapi.World.ClassRegistry.CreateEntity(type);
            echo.Pos.SetPos(spike.X + 0.5 + 12, spike.Y, spike.Z + 0.5);
            echo.Pos.Yaw = (float)Math.Atan2(-12, 0);
            echo.WatchedAttributes.SetString(EntityThunderlordEcho.RitualistAttr, killer.PlayerUID);
            sapi.World.SpawnEntity(echo);
            foreach (IServerPlayer p in sapi.World.AllOnlinePlayers)
            {
                if (p.Entity != null && p.Entity.Pos.DistanceTo(c) < 128)
                    p.SendMessage(GlobalConstants.GeneralChatGroup, Lang.GetL(p.LanguageCode, "lostrelics:ritual-echo"), EnumChatType.Notification);
            }
        }
    }

    /// <summary>
    /// Thunderlord Echo: a fragment of the Thunderlord, 6x the lore model (~34 blocks tall), 2000 health,
    /// tier 9 stomps. While it lives, drifters near it burst into flame and Valkoyev attack it; once it falls they turn on the ritualist.
    /// </summary>
    public class EntityThunderlordEcho : EntityAgent
    {
        const double SightRange = 96, StompReach = 9, AuraRange = 48;
        const float StompDamage = 30f;
        const int StompTier = 9;
        long nextStompMs, nextAuraMs;
        bool walking;

        public static readonly HashSet<long> Kneeling = new HashSet<long>();
        public const string RitualistAttr = "lostrelics:ritualist";
        // Read by Stand Resolute's Valkoyev: attack this entity id until this World.ElapsedMilliseconds.
        public const string ForceTargetAttr = "standresolute-forcetarget", ForceUntilAttr = "standresolute-forceuntil";
        const double ValkoyevCallRange = 96;
        const int BetrayalDelayMs = 6000;
        const long BetrayalDurationMs = 10 * 60 * 1000;
        readonly HashSet<long> fighters = new HashSet<long>();

        public override bool IsInteractable => true;

        public override void OnGameTick(float dt)
        {
            base.OnGameTick(dt);
            if (World.Side != EnumAppSide.Server || !Alive) return;
            long now = World.ElapsedMilliseconds;

            var target = World.GetNearestEntity(Pos.XYZ, (float)SightRange, 48, e =>
                e is EntityPlayer ep && ep.Alive && ep.Player?.WorldData?.CurrentGameMode == EnumGameMode.Survival) as EntityPlayer;

            if (target != null)
            {
                double dx = target.Pos.X - Pos.X, dz = target.Pos.Z - Pos.Z;
                double dist = Math.Sqrt(dx * dx + dz * dz);
                float yaw = (float)Math.Atan2(dx, dz);
                Pos.Yaw += GameMath.Clamp(GameMath.AngleRadDistance(Pos.Yaw, yaw), -1.2f * dt, 1.2f * dt);
                BodyYaw = Pos.Yaw;

                if (dist > StompReach * 0.7)
                {
                    Controls.WalkVector.Set(dx / dist * 0.05, 0, dz / dist * 0.05);
                    SetWalking(true);
                }
                else
                {
                    Controls.WalkVector.Set(0, 0, 0);
                    SetWalking(false);
                }

                if (dist < StompReach && Math.Abs(target.Pos.Y - Pos.Y) < 14 && now > nextStompMs)
                {
                    nextStompMs = now + 2500;
                    Stomp(target);
                }
            }
            else
            {
                Controls.WalkVector.Set(0, 0, 0);
                SetWalking(false);
            }

            if (now > nextAuraMs)
            {
                nextAuraMs = now + 1000;
                Aura();
            }
        }

        void SetWalking(bool on)
        {
            if (on == walking) return;
            walking = on;
            if (on) AnimManager?.StartAnimation(new AnimationMetaData { Animation = "walk", Code = "walk", AnimationSpeed = 0.5f, BlendMode = EnumAnimationBlendMode.Average }.Init());
            else AnimManager?.StopAnimation("walk");
        }

        void Stomp(EntityPlayer target)
        {
            var at = target.Pos.XYZ;
            World.PlaySoundAt(new AssetLocation("game:sounds/effect/smallexplosion"), at.X, at.Y, at.Z, null, false, 64, 1f);
            World.PlaySoundAt(new AssetLocation("game:sounds/weather/lightning-near"), Pos.X, Pos.Y + 20, Pos.Z, null, false, 128, 0.8f);
            Fx.Ring(World, at.AddCopy(0, 0.2, 0), 4, ColorUtil.ToRgba(255, 120, 200, 255));
            foreach (var e in World.GetEntitiesAround(at, 4, 4, x => x is EntityPlayer p && p.Alive))
            {
                e.ReceiveDamage(new DamageSource
                {
                    Source = EnumDamageSource.Entity,
                    SourceEntity = this,
                    Type = EnumDamageType.BluntAttack,
                    DamageTier = StompTier,
                    KnockbackStrength = 3f
                }, StompDamage);
            }
        }

        // While the Echo stands, drifters near it catch fire and every Valkoyev nearby drops everything to attack it.
        void Aura()
        {
            long until = World.ElapsedMilliseconds + 3000;
            foreach (var e in World.GetEntitiesAround(Pos.XYZ, (float)AuraRange, (float)AuraRange, x => x.Alive))
            {
                string path = e.Code?.Path ?? "";
                if (path.StartsWith("drifter")) e.IsOnFire = true;
            }
            foreach (var e in World.GetEntitiesAround(Pos.XYZ, (float)ValkoyevCallRange, (float)ValkoyevCallRange,
                x => x.Alive && x.Pos.Dimension == Pos.Dimension && ResoluteCompat.IsValkoyev(x)))
            {
                fighters.Add(e.EntityId);
                e.Attributes.SetLong(ForceTargetAttr, EntityId);
                e.Attributes.SetLong(ForceUntilAttr, until);
            }
        }

        /// <summary>6 seconds after the Echo falls, the Valkoyev that fought it all turn on whoever ran the ritual.</summary>
        void ScheduleBetrayal()
        {
            string uid = WatchedAttributes.GetString(RitualistAttr);
            if (string.IsNullOrEmpty(uid) || fighters.Count == 0) return;
            var ids = new List<long>(fighters);
            var world = World;
            if (world.Api is not ICoreServerAPI sapi) return;
            sapi.Event.RegisterCallback(_ =>
            {
                var target = sapi.World.PlayerByUid(uid)?.Entity;
                if (target == null || !target.Alive) return;
                long until = sapi.World.ElapsedMilliseconds + BetrayalDurationMs;
                foreach (var id in ids)
                {
                    var v = sapi.World.GetEntityById(id);
                    if (v == null || !v.Alive || ResoluteCompat.IsSummoned(v) || v.Pos.Dimension != target.Pos.Dimension) continue;
                    v.Attributes.SetLong(ForceTargetAttr, target.EntityId);
                    v.Attributes.SetLong(ForceUntilAttr, until);
                }
            }, BetrayalDelayMs);
        }

        void Release(long id)
        {
            Kneeling.Remove(id);
            World.GetEntityById(id)?.AnimManager?.StopAnimation("lrkneel");
        }

        public override void Die(EnumDespawnReason reason = EnumDespawnReason.Death, DamageSource damageSourceForDeath = null)
        {
            foreach (var id in new List<long>(Kneeling)) Release(id);
            bool wasAlive = Alive;
            // Release the Valkoyev right away so they wander normally until the betrayal.
            foreach (var id in fighters)
            {
                var v = World.GetEntityById(id);
                if (v != null && v.Attributes.GetLong(ForceTargetAttr) == EntityId) v.Attributes.SetLong(ForceUntilAttr, 0);
            }
            base.Die(reason, damageSourceForDeath);
            if (World.Side == EnumAppSide.Server && wasAlive && reason == EnumDespawnReason.Death) ScheduleBetrayal();
        }
    }
}
