using System;
using System.Collections.Generic;
using System.Text;
using System.Linq;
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
        const string CompletionKey = "lostrelics-ritualCompletions";
        const double KillRange = 6;
        public static readonly AssetLocation EchoCode = new AssetLocation(LostRelicsMod.Domain, "thunderlordecho");
        static readonly AssetLocation CreationCode = new AssetLocation("rustremover", "archvalkoyev-creation");
        static readonly AssetLocation ArchrursiaCode = new AssetLocation("rustremover", "archrursia");
        static readonly AssetLocation JuxtielCode = new AssetLocation("rustremover", "juxtiel");
        static readonly AssetLocation NightmareDrifterCode = new AssetLocation("game", "drifter-nightmare");
        const int CreationUnfed = -1;
        const int CreationFed = -2;
        const int JuxtielCharge = 4;
        const int ArchvalkoyevSacrifice = 1;
        const int ArchrursiaSacrifice = 2;
        const int BothSacrifices = ArchvalkoyevSacrifice | ArchrursiaSacrifice;

        const string SanzuExpiry = "lostrelics-sanzu-expiry";
        static readonly HashSet<long> sanzuVisitors = new();
        static ICoreServerAPI sapi;
        static bool thunderlordCompleted;
        static bool creationCompleted;
        static Dictionary<BlockPos, int> charged = new Dictionary<BlockPos, int>();

        public static bool Available(ICoreAPI api)
        {
            var ml = api?.ModLoader;
            return ml != null && ml.IsModEnabled("standresolute") && ml.IsModEnabled("temporalfield") && ml.IsModEnabled("stabilityspikes");
        }

        static bool IsBeacon(Block b, string code) => b?.Code != null && b.Code.Domain == "stabilityspikes" &&
            (b.Code.Path == code || b.Code.Path.StartsWith(code + "-mounted-", StringComparison.Ordinal));

        public static bool IsInstabilityBeacon(Block b) => IsBeacon(b, "unstablebeacon");

        public static bool IsAltar(IBlockAccessor ba, BlockPos spike)
        {
            return IsAltar(ba, spike, false);
        }

        static bool IsAltar(IBlockAccessor ba, BlockPos spike, bool creation)
        {
            var beacon = ba.GetBlock(spike);
            if (creation ? beacon?.Code?.ToString() != "stabilityspikes:stablebeacon-mounted-down"
                : beacon?.Code?.ToString() != "stabilityspikes:unstablebeacon") return false;
            var core = creation ? spike.UpCopy() : spike.DownCopy();
            if (!IsMetalIdol(ba.GetBlock(core))) return false;
            string glass = creation ? "lostrelics:dementedglass" : "standresolute:enlightenedglass";
            foreach (var face in BlockFacing.HORIZONTALS)
            {
                if (ba.GetBlock(core.AddCopy(face)).Code?.ToString() != glass) return false;
            }
            return true;
        }

        static bool IsMetalIdol(Block block) => block?.Code is { Domain: "temporalfield" } code &&
            (code.Path == "metalidol" || code.Path.StartsWith("metalblock", StringComparison.Ordinal));

        static bool IsJuxtielAltar(IBlockAccessor blocks, BlockPos top)
        {
            if (blocks.GetBlock(top).Code?.ToString() != "stabilityspikes:stabilityspike-empowered") return false;
            var upper = top.DownCopy();
            var core = upper.DownCopy();
            var lower = core.DownCopy();
            if (!IsMetalIdol(blocks.GetBlock(core)) ||
                blocks.GetBlock(lower.DownCopy()).Code?.ToString() != "stabilityspikes:instabilityspike-empowered-mounted-down")
                return false;

            return IsGlassCross(blocks, upper, "lostrelics:dementedglass") &&
                IsGlassCross(blocks, lower, "standresolute:enlightenedglass");
        }

        static bool IsGlassCross(IBlockAccessor blocks, BlockPos center, string glass)
        {
            if (blocks.GetBlock(center).Code?.ToString() != glass) return false;
            foreach (var face in BlockFacing.HORIZONTALS)
                if (blocks.GetBlock(center.AddCopy(face)).Code?.ToString() != glass) return false;
            return true;
        }

        public static void StartServer(ICoreServerAPI api)
        {
            sapi = api;
            charged = new Dictionary<BlockPos, int>();
            thunderlordCompleted = false;
            creationCompleted = false;
            sanzuVisitors.Clear();
            if (!Available(api)) return;
            api.Event.OnEntityLoaded += TrackSanzuVisitor;
            api.Event.RegisterGameTickListener(ExpireSanzuVisitors, 1000);
            api.Event.SaveGameLoaded += Load;
            api.Event.GameWorldSave += Save;
            api.Event.OnEntityDeath += OnEntityDeath;
            api.Event.RegisterGameTickListener(OnGlowTick, 400);
        }

        static void Load()
        {
            charged.Clear();
            var completions = sapi.WorldManager.SaveGame.GetData(CompletionKey);
            thunderlordCompleted = completions is { Length: >= 1 } && (completions[0] & 1) != 0;
            creationCompleted = completions is { Length: >= 1 } && (completions[0] & 2) != 0;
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
            sapi.WorldManager.SaveGame.StoreData(CompletionKey,
                new byte[] { (byte)((thunderlordCompleted ? 1 : 0) | (creationCompleted ? 2 : 0)) });
            var ms = new System.IO.MemoryStream();
            using (var w = new System.IO.BinaryWriter(ms))
            {
                w.Write(charged.Count);
                foreach (var kv in charged) { w.Write(kv.Key.X); w.Write(kv.Key.Y); w.Write(kv.Key.Z); w.Write(kv.Key.dimension); w.Write(kv.Value); }
            }
            sapi.WorldManager.SaveGame.StoreData(SaveKey + "V2", ms.ToArray());
        }

        public static bool IsCharged(BlockPos pos) => charged.ContainsKey(pos);

        public static bool TrySummonOffering(IServerPlayer player, BlockPos beacon)
        {
            if (player == null) return false;
            var world = sapi.World;
            var blocks = world.BlockAccessor;
            string code = blocks.GetBlock(beacon).Code?.ToString();
            bool unstable = code == "stabilityspikes:unstablebeacon";
            if (!unstable && code != "stabilityspikes:stablebeacon") return false;

            var upper = beacon.DownCopy();
            var lower = upper.DownCopy();
            string glass = unstable ? "lostrelics:dementedglass" : "standresolute:enlightenedglass";
            if (blocks.GetBlock(upper).Code?.ToString() != glass ||
                blocks.GetBlock(lower).Code?.ToString() != glass) return false;

            // A recognized offering never falls through to an altar charge or consumes the tome.
            var type = world.GetEntityType(unstable ? NightmareDrifterCode : ResoluteCompat.ValkoyevCode);
            if (type == null) return true;
            foreach (var pos in new[] { beacon, upper, lower })
                if (!world.Claims.TryAccess(player, pos, EnumBlockAccessFlags.BuildOrBreak)) return true;

            var mob = world.ClassRegistry.CreateEntity(type);
            mob.Pos.SetPos(lower.X + 0.5, lower.Y, lower.Z + 0.5);
            mob.Pos.Dimension = lower.dimension;
            world.SpawnEntity(mob);

            blocks.SetBlock(0, beacon);
            blocks.SetBlock(0, upper);
            blocks.SetBlock(0, lower);
            Fx.Burst(world, lower.ToVec3d().Add(0.5, 0.5, 0.5), unstable ? RitualRed : RitualGold, 60);
            return true;
        }

        /// <summary>Tome used on a block. Returns true if it charged an altar (tome should be used up).</summary>
        public static bool TryCharge(IServerPlayer player, BlockPos pos)
        {
            var ba = sapi.World.BlockAccessor;
            var beacon = ba.GetBlock(pos);
            if (IsMetalIdol(beacon))
                return TryChargeJuxtiel(player, pos.AddCopy(0, 2, 0));
            bool creation = IsBeacon(beacon, "stablebeacon");
            if (!creation && !IsInstabilityBeacon(beacon)) return false;
            if (creation && sapi.World.GetEntityType(CreationCode) == null) return false;
            if (!IsAltar(ba, pos, creation))
            {
                player?.SendMessage(GlobalConstants.GeneralChatGroup, Lang.GetL(player.LanguageCode,
                    creation ? "lostrelics:ritual-creation-badaltar" : "lostrelics:ritual-badaltar"), EnumChatType.Notification);
                return false;
            }
            if (IsCharged(pos))
            {
                player?.SendMessage(GlobalConstants.GeneralChatGroup, Lang.GetL(player.LanguageCode, "lostrelics:ritual-already"), EnumChatType.Notification);
                return false;
            }
            charged[pos.Copy()] = creation ? CreationUnfed : 0;
            var c = pos.ToVec3d().Add(0.5, 0.8, 0.5);
            sapi.World.PlaySoundAt(new AssetLocation("game:sounds/effect/translocate-breakdimension"), c.X, c.Y, c.Z, null, false, 32, 1f);
            Fx.Burst(sapi.World, c, creation ? RitualGold : RitualRed, 40);
            player?.SendMessage(GlobalConstants.GeneralChatGroup, Lang.GetL(player.LanguageCode,
                creation ? "lostrelics:ritual-creation-charged" : "lostrelics:ritual-charged"), EnumChatType.Notification);
            return true;
        }

        static bool TryChargeJuxtiel(IServerPlayer player, BlockPos pos)
        {
            if (!IsJuxtielAltar(sapi.World.BlockAccessor, pos)) return false;
            if (!thunderlordCompleted || !creationCompleted)
            {
                Tell(player, "lostrelics:ritual-juxtiel-locked");
                return false;
            }
            if (sapi.World.GetEntityType(ArchrursiaCode) == null || sapi.World.GetEntityType(JuxtielCode) == null)
            {
                Tell(player, "lostrelics:ritual-juxtiel-unavailable");
                return false;
            }
            if (!charged.TryAdd(pos.Copy(), JuxtielCharge))
            {
                Tell(player, "lostrelics:ritual-already");
                return false;
            }

            Fx.Burst(sapi.World, pos.ToVec3d().Add(0.5, 0.8, 0.5), RitualGold, 40);
            Tell(player, "lostrelics:ritual-juxtiel-charged");
            return true;
        }

        static void Tell(IServerPlayer player, string key) => player?.SendMessage(
            GlobalConstants.GeneralChatGroup, Lang.GetL(player.LanguageCode, key), EnumChatType.Notification);

        static readonly int RitualRed = ColorUtil.ToRgba(255, 230, 30, 20);
        static readonly int RitualGold = ColorUtil.ToRgba(255, 248, 211, 127);

        // The charged beacon glows red.
        static void OnGlowTick(float dt)
        {
            if (charged.Count == 0) return;
            var ba = sapi.World.BlockAccessor;
            var gone = new List<BlockPos>();
            foreach (var pos in charged.Keys)
            {
                if (!ba.IsValidPos(pos) || ba.GetChunkAtBlockPos(pos) == null) continue;
                int state = charged[pos];
                bool creation = state < 0;
                bool juxtiel = state >= JuxtielCharge;
                if (juxtiel ? !IsJuxtielAltar(ba, pos) : !IsAltar(ba, pos, creation))
                { gone.Add(pos); continue; }
                var c = pos.ToVec3d().Add(0.5, 0.6, 0.5);
                var props = new SimpleParticleProperties(3, 5, creation || juxtiel ? RitualGold : RitualRed, c.AddCopy(-0.3, 0, -0.3), c.AddCopy(0.3, 0.6, 0.3),
                    new Vec3f(-0.05f, 0.05f, -0.05f), new Vec3f(0.05f, 0.2f, 0.05f), 1.2f, -0.01f, 0.4f, 0.8f, EnumParticleModel.Quad);
                props.VertexFlags = 255 & VertexFlags.GlowLevelBitMask;
                props.OpacityEvolve = EvolvingNatFloat.create(EnumTransformFunction.LINEAR, -150);
                sapi.World.SpawnParticles(props);
            }
            foreach (var p in gone) charged.Remove(p);
        }

        static void OnEntityDeath(Entity entity, DamageSource damageSource)
        {
            if (charged.Count == 0) return;
            bool drifter = entity.Code is { Domain: "game" } code && code.Path.StartsWith("drifter-", StringComparison.Ordinal);
            bool valkoyev = ResoluteCompat.IsValkoyev(entity) && !ResoluteCompat.IsSummoned(entity);
            bool archvalkoyev = entity.Code?.Path is { } path &&
                (path == "archvalkoyev" || path.StartsWith("archvalkoyev-", StringComparison.Ordinal));
            int sacrifice = entity.Code == ArchrursiaCode ? ArchrursiaSacrifice
                : archvalkoyev ? ArchvalkoyevSacrifice : 0;
            if (!drifter && !valkoyev && sacrifice == 0) return;
            var killer = damageSource?.GetCauseEntity() as EntityPlayer;
            if (killer == null) return;

            BlockPos spike = null;
            double best = KillRange * KillRange;
            foreach (var p in charged.Keys)
            {
                if (entity.Pos.Dimension != p.dimension) continue;
                int state = charged[p];
                bool creation = state < 0;
                if (state >= JuxtielCharge)
                {
                    if (sacrifice == 0 || (state & sacrifice) != 0 ||
                        !IsJuxtielAltar(sapi.World.BlockAccessor, p)) continue;
                }
                else if ((creation ? !drifter : !valkoyev) || !IsAltar(sapi.World.BlockAccessor, p, creation)) continue;
                double altarY = p.InternalY + (state >= JuxtielCharge ? -1.5 : 0.5);
                double d = entity.Pos.SquareDistanceTo(p.X + 0.5, altarY, p.Z + 0.5);
                if (d <= best) { best = d; spike = p; }
            }
            if (spike == null) return;

            var c = spike.ToVec3d().Add(0.5, 1, 0.5);
            if (charged[spike] >= JuxtielCharge)
            {
                int state = charged[spike] | sacrifice;
                if ((state & BothSacrifices) != BothSacrifices)
                {
                    charged[spike] = state;
                    Fx.Burst(sapi.World, c, RitualGold, 60);
                    return;
                }
                var juxtielType = sapi.World.GetEntityType(JuxtielCode);
                if (juxtielType == null) return;
                var spawn = FindJuxtielSpace(spike, entity, juxtielType.CollisionBoxSize);
                if (spawn == null)
                {
                    Tell(killer.Player as IServerPlayer, "lostrelics:ritual-juxtiel-blocked");
                    return;
                }
                var juxtiel = sapi.World.ClassRegistry.CreateEntity(juxtielType);
                juxtiel.Pos.SetPos(spawn.X, spawn.Y, spawn.Z);
                juxtiel.Pos.Dimension = spike.dimension;
                ConsumeJuxtielAltar(sapi.World.BlockAccessor, spike);
                sapi.World.SpawnEntity(juxtiel);
                charged.Remove(spike);
                BreakNearbyLights(sapi.World.BlockAccessor, spawn, spike.dimension);
                OpenArrivalRifts(spawn, spike.dimension);
                Fx.Burst(sapi.World, c, RitualGold, 120);
                return;
            }
            if (charged[spike] < 0)
            {
                if (charged[spike] == CreationUnfed)
                {
                    charged[spike] = CreationFed;
                    Fx.Burst(sapi.World, c, RitualGold, 60);
                    return;
                }
                var creationType = sapi.World.GetEntityType(CreationCode);
                if (creationType == null) return;
                var guardian = sapi.World.ClassRegistry.CreateEntity(creationType);
                guardian.Pos.SetPos(entity.Pos.X, entity.Pos.Y, entity.Pos.Z);
                guardian.Pos.Dimension = spike.dimension;
                sapi.World.SpawnEntity(guardian);
                creationCompleted = true;
                charged.Remove(spike);
                Save();
                Fx.Burst(sapi.World, c, RitualGold, 120);
                return;
            }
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
            echo.Pos.Dimension = spike.dimension;
            echo.Pos.Yaw = (float)Math.Atan2(-12, 0);
            echo.WatchedAttributes.SetString(EntityThunderlordEcho.RitualistAttr, killer.PlayerUID);
            sapi.World.SpawnEntity(echo);
            thunderlordCompleted = true;
            Save();
            foreach (IServerPlayer p in sapi.World.AllOnlinePlayers)
            {
                if (p.Entity != null && p.Entity.Pos.DistanceTo(c) < 128)
                    p.SendMessage(GlobalConstants.GeneralChatGroup, Lang.GetL(p.LanguageCode, "lostrelics:ritual-echo"), EnumChatType.Notification);
            }
        }

        static void ConsumeJuxtielAltar(IBlockAccessor blocks, BlockPos top)
        {
            for (int depth = 0; depth <= 4; depth++)
            {
                var center = top.DownCopy(depth);
                if (depth is 1 or 3)
                    foreach (var facing in BlockFacing.HORIZONTALS)
                        blocks.SetBlock(0, center.AddCopy(facing));
                blocks.SetBlock(0, center);
            }
        }

        static void BreakNearbyLights(IBlockAccessor blocks, Vec3d spawn, int dimension)
        {
            const int radius = 9;
            var center = new BlockPos((int)Math.Floor(spawn.X), (int)Math.Floor(spawn.Y),
                (int)Math.Floor(spawn.Z), dimension);
            var pos = center.Copy();
            for (int dx = -radius; dx <= radius; dx++)
            for (int dy = -radius; dy <= radius; dy++)
            for (int dz = -radius; dz <= radius; dz++)
            {
                pos.Set(center.X + dx, center.Y + dy, center.Z + dz);
                if (spawn.SquareDistanceTo(pos.X + .5, pos.Y + .5, pos.Z + .5) > radius * radius ||
                    !blocks.IsValidPos(pos) || blocks.GetChunkAtBlockPos(pos) == null) continue;

                var block = blocks.GetBlock(pos);
                var light = block.GetLightHsv(blocks, pos, null);
                if (light is { Length: >= 3 } && light[2] > 0)
                    blocks.BreakBlock(pos.Copy(), null);
            }
        }

        static void OpenArrivalRifts(Vec3d spawn, int dimension)
        {
            var world = sapi.World;
            var rifts = sapi.ModLoader.GetModSystem<ModSystemRifts>();
            var resolute = sapi.ModLoader.GetModSystem("StandResolute.ResoluteRiftSystem");
            var spawnResolute = resolute?.GetType().GetMethod("Spawn",
                new[] { typeof(Vec3d), typeof(int), typeof(int), typeof(float), typeof(bool) });
            double startAngle = world.Rand.NextDouble() * Math.PI * 2;
            for (int kind = 0; kind < 5; kind++)
            {
                var pos = FindArrivalRiftSite(spawn, dimension, startAngle + kind * Math.PI * 2 / 5);
                if (pos == null) continue;

                var location = new Vec3d(pos.X + .5, pos.Y, pos.Z + .5);
                if (kind == 0 && rifts != null)
                {
                    double now = world.Calendar.TotalHours;
                    var rift = new Rift
                    {
                        RiftId = rifts.NextRiftId,
                        Position = new Vec3d(location.X, pos.InternalY + 1.7, location.Z),
                        Size = 3f,
                        Visible = true,
                        SpawnedTotalHours = now,
                        DieAtTotalHours = now + 4
                    };
                    rifts.riftsById[rift.RiftId] = rift;
                    rifts.BroadCastRifts();
                }
                else if (kind is 1 or 2)
                {
                    if (spawnResolute?.Invoke(resolute, new object[] { location, dimension, 0, 1f, kind == 2 }) is Entity rift &&
                        kind == 2)
                        ReleaseSanzuVisitor(rift);
                }
                else if (kind >= 3 && world.GetEntityType(new AssetLocation("retrotale", kind == 3 ? "fungalhole" : "voidhole")) is { } type)
                {
                    var hole = world.ClassRegistry.CreateEntity(type);
                    hole.Pos.SetPos(location.X, location.Y, location.Z);
                    hole.Pos.Dimension = dimension;
                    world.SpawnEntity(hole);
                }
            }
        }

        static void ReleaseSanzuVisitor(Entity rift)
        {
            var world = sapi.World;
            bool trader = world.Rand.Next(10) == 0;
            string[] animals = { "hare-european-adult-female", "fox-red-adult-male", "raccoon-common-adult-female",
                "hare-arctic-adult-male", "fox-arctic-adult-female" };
            var candidates = world.EntityTypes.Where(type => type.Code.Domain == "game" &&
                (trader ? type.Code.Path.StartsWith("trader-", StringComparison.Ordinal) &&
                    type.Code.Path.EndsWith("-temperate", StringComparison.Ordinal) :
                    Array.IndexOf(animals, type.Code.Path) >= 0)).ToArray();
            if (candidates.Length == 0) return;

            var visitor = world.ClassRegistry.CreateEntity(candidates[world.Rand.Next(candidates.Length)]);
            visitor.Pos.SetPos(rift.Pos.X, rift.Pos.Y + .05, rift.Pos.Z);
            visitor.Pos.Dimension = rift.Pos.Dimension;
            visitor.WatchedAttributes.SetLong(SanzuExpiry, DateTimeOffset.UtcNow.AddMinutes(15).ToUnixTimeMilliseconds());
            world.SpawnEntity(visitor);
            TrackSanzuVisitor(visitor);
        }

        static void TrackSanzuVisitor(Entity entity)
        {
            if (entity.WatchedAttributes.HasAttribute(SanzuExpiry))
                sanzuVisitors.Add(entity.EntityId);
        }

        static void ExpireSanzuVisitors(float dt)
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            sanzuVisitors.RemoveWhere(id =>
            {
                var visitor = sapi.World.GetEntityById(id);
                if (visitor == null) return true;
                if (visitor.WatchedAttributes.GetLong(SanzuExpiry, long.MaxValue) > now) return false;
                sapi.World.DespawnEntity(visitor, new EntityDespawnData { Reason = EnumDespawnReason.Expire });
                return true;
            });
        }

        static BlockPos FindArrivalRiftSite(Vec3d spawn, int dimension, double heading)
        {
            var blocks = sapi.World.BlockAccessor;
            for (int attempt = 0; attempt < 7; attempt++)
            {
                double angle = heading + (attempt % 2 == 0 ? -1 : 1) * ((attempt + 1) / 2) * Math.PI / 24;
                var pos = new BlockPos((int)Math.Floor(spawn.X + 16 * Math.Cos(angle)),
                    (int)Math.Floor(spawn.Y), (int)Math.Floor(spawn.Z + 16 * Math.Sin(angle)), dimension);
                for (int step = 0; step <= 32; step++)
                {
                    int dy = (step % 2 == 0 ? 1 : -1) * ((step + 1) / 2);
                    var candidate = pos.AddCopy(0, dy, 0);
                    if (!blocks.IsValidPos(candidate.UpCopy()) || !blocks.IsValidPos(candidate.DownCopy()) ||
                        blocks.GetChunkAtBlockPos(candidate) == null) continue;

                    if (blocks.GetBlock(candidate.DownCopy()).SideSolid[BlockFacing.UP.Index] &&
                        blocks.GetBlock(candidate).Replaceable >= 6000 &&
                        blocks.GetBlock(candidate.UpCopy()).Replaceable >= 6000 &&
                        blocks.GetBlock(candidate, BlockLayersAccess.Fluid).Id == 0) return candidate;
                }
            }

            return null;
        }

        static Vec3d FindJuxtielSpace(BlockPos spike, Entity sacrifice, Vec2f collisionSize)
        {
            var world = sapi.World;
            var blocks = world.BlockAccessor;
            float halfWidth = collisionSize.X / 2;
            var clearance = new Cuboidf(-halfWidth, 0, -halfWidth, halfWidth, collisionSize.Y, halfWidth);
            for (int step = 0; step < 8; step++)
            {
                double angle = step * Math.PI / 4;
                var candidate = new BlockPos(spike.X + (int)Math.Round(7 * Math.Cos(angle)),
                    (int)Math.Floor(sacrifice.Pos.Y), spike.Z + (int)Math.Round(7 * Math.Sin(angle)), spike.dimension);
                if (!blocks.IsValidPos(candidate.UpCopy((int)Math.Ceiling(collisionSize.Y))) || blocks.GetChunkAtBlockPos(candidate) == null)
                    continue;
                var packed = candidate.ToVec3d().Add(.5, .04, .5);
                if (!world.CollisionTester.IsColliding(blocks, clearance, packed, false))
                    return new Vec3d(candidate.X + .5, candidate.Y + .04, candidate.Z + .5);
            }
            return null;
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
            World.PlaySoundAt(new AssetLocation("game:sounds/weather/lightning-near"), Pos.X, Pos.InternalY + 20, Pos.Z, null, false, 128, 0.8f);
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
