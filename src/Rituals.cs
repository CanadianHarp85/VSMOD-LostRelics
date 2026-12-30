using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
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
    /// Uses of the Tome of Rituals and what is made from it. A tome holds seven uses and gains one back at each in-game noon.
    /// A tome breaks when its last use is spent. The Binding of Binds only runs dry until the next noon.
    /// </summary>
    public static class RitualUses
    {
        public const int Max = 7;
        const string UsesAttr = "ritualUses", NoonAttr = "ritualNoon";

        /// <summary>How many noons have passed since the world began.</summary>
        public static int Noon(double totalDays) => (int)Math.Floor(totalDays + 0.5);

        public static int Restore(int stored, int storedNoon, int noon) =>
            Math.Clamp(stored + Math.Max(0, noon - storedNoon), 0, Max);

        public static int Left(ItemStack stack, IWorldAccessor world)
        {
            if (stack == null) return 0;
            if (!stack.Attributes.HasAttribute(UsesAttr) || world?.Calendar == null) return stack.Attributes.GetInt(UsesAttr, Max);
            return Restore(stack.Attributes.GetInt(UsesAttr), stack.Attributes.GetInt(NoonAttr), Noon(world.Calendar.TotalDays));
        }

        static void Store(ItemStack stack, IWorldAccessor world, int left)
        {
            stack.Attributes.SetInt(UsesAttr, left);
            stack.Attributes.SetInt(NoonAttr, Noon(world.Calendar.TotalDays));
        }

        public static void Copy(ItemStack from, ItemStack to, IWorldAccessor world)
        {
            int left = Left(from, world);
            if (left < Max) Store(to, world, left);
        }

        /// <summary>Spends one use. Call only when Left is above zero.</summary>
        public static void Spend(EntityPlayer ep, ItemSlot slot, bool breaks)
        {
            if (ep.Player?.WorldData.CurrentGameMode == EnumGameMode.Creative) return;
            int left = Left(slot.Itemstack, ep.World) - 1;
            if (left <= 0 && breaks)
            {
                slot.TakeOut(1);
                ep.World.PlaySoundAt(new AssetLocation("game:sounds/effect/toolbreak"), ep, null, true, 24, 1f);
                Fx.Burst(ep.World, ep.Pos.XYZ.Add(0, 1.2, 0), ColorUtil.ToRgba(220, 190, 160, 110), 20);
            }
            else Store(slot.Itemstack, ep.World, Math.Max(0, left));
            slot.MarkDirty();
        }
    }

    /// <summary>
    /// Ritual books and RetroTale's shrines. RetroTale is found by block code, so it stays optional.
    /// The Tome of Rituals takes on the nature of a shrine it touches, and that book raises a new shrine from a riveted metal block.
    /// </summary>
    public static class ShrineRituals
    {
        static readonly AssetLocation Rotten = new AssetLocation("retrotale", "crafted-rottenshrine"), Divine = new AssetLocation("retrotale", "crafted-divinealtar");

        /// <summary>"rotted" or "blessed" for a shrine block, or null.</summary>
        public static string NatureOf(Block block) => block?.Code is not { Domain: "retrotale" } code ? null : code.Path switch
        {
            "rottenshrine" or "crafted-rottenshrine" => "rotted",
            "divinealtar" or "crafted-divinealtar" => "blessed",
            _ => null
        };

        /// <summary>What a riveted metal block can become: iron makes the Rotten Shrine and gold the Divine Altar.</summary>
        public static string NatureOfMetal(Block block)
        {
            string path = block?.Code is { Domain: "game" } code ? code.Path : "";
            if (!path.StartsWith("metalblock-", StringComparison.Ordinal)) return null;
            return path.EndsWith("-riveted-iron", StringComparison.Ordinal) ? "rotted" : path.EndsWith("-riveted-gold", StringComparison.Ordinal) ? "blessed" : null;
        }

        /// <summary>Tome of Rituals used on a shrine. The book keeps the uses it has left.</summary>
        public static bool TryConvert(IServerPlayer player, ItemSlot slot, BlockPos pos)
        {
            var world = player.Entity.World;
            if (NatureOf(world.BlockAccessor.GetBlock(pos)) is not { } nature) return false;
            var book = world.GetItem(new AssetLocation(LostRelicsMod.Domain, "book-" + nature));
            if (book == null) return false;
            var stack = new ItemStack(book);
            RitualUses.Copy(slot.Itemstack, stack, world);
            slot.Itemstack = stack;
            slot.MarkDirty();
            Show(world, pos, nature);
            Tell(player, "lostrelics:ritual-became-" + nature);
            return true;
        }

        /// <summary>Raises a shrine from a riveted block. Returns true if one use should be spent.</summary>
        public static bool TryRaise(IServerPlayer player, BlockPos pos, string bookNature)
        {
            var world = player.Entity.World;
            if (NatureOfMetal(world.BlockAccessor.GetBlock(pos)) is not { } nature) return false;
            if (bookNature != null && bookNature != nature) { Tell(player, "lostrelics:ritual-wrongmetal-" + bookNature); return false; }
            var shrine = world.GetBlock(nature == "rotted" ? Rotten : Divine);
            if (shrine == null) { Tell(player, "lostrelics:ritual-needs-retrotale"); return false; }
            if (!world.Claims.TryAccess(player, pos, EnumBlockAccessFlags.BuildOrBreak)) return false;
            world.BlockAccessor.SetBlock(shrine.Id, pos, new ItemStack(shrine));
            world.BlockAccessor.MarkBlockDirty(pos);
            Show(world, pos, nature);
            Tell(player, "lostrelics:ritual-raised-" + nature);
            return true;
        }

        static void Show(IWorldAccessor world, BlockPos pos, string nature)
        {
            var c = pos.ToVec3d().Add(0.5, 0.8, 0.5);
            world.PlaySoundAt(new AssetLocation("game:sounds/effect/translocate-breakdimension"), c.X, c.Y, c.Z, null, false, 24, 0.8f);
            Fx.Burst(world, c, nature == "rotted" ? ColorUtil.ToRgba(255, 120, 96, 60) : ColorUtil.ToRgba(255, 248, 211, 127), 50);
        }

        internal static void Tell(IServerPlayer player, string key) =>
            player?.SendMessage(GlobalConstants.GeneralChatGroup, Lang.GetL(player.LanguageCode, key), EnumChatType.Notification);
    }

    /// <summary>Tag checks. Entity.HasTags asks whether the creature has no other tags, which is almost never what we want.</summary>
    public static class Factions
    {
        static readonly Dictionary<string, TagSetFast> server = new Dictionary<string, TagSetFast>(), client = new Dictionary<string, TagSetFast>();

        public static void Reset(EnumAppSide side) => (side == EnumAppSide.Server ? server : client).Clear();

        public static bool Has(Entity e, string tag)
        {
            var sets = e.Api.Side == EnumAppSide.Server ? server : client;
            if (!sets.TryGetValue(tag, out var set)) sets[tag] = set = e.Api.EntityTagRegistry.CreateTagSet((IEnumerable<string>)new[] { tag });
            return e.Properties.Tags.Overlaps(set);
        }
    }

    /// <summary>
    /// Binding of Binds: holds Rust and Resolute creatures in place for 90 seconds. A bound creature doesn't think,
    /// move or do harm, but it can still be hurt, and banished.
    /// </summary>
    public static class Binding
    {
        public const int BindMs = 90000;
        public const double Reach = 12, Spread = 8;
        const string UntilAttr = "lostrelics:boundUntil";

        sealed class Hold { internal long Until; internal double X, Y, Z; internal bool Flies; }
        static readonly Dictionary<long, Hold> bound = new Dictionary<long, Hold>();
        static ICoreServerAPI sapi;
        static int beat;

        public static void StartServer(ICoreServerAPI api)
        {
            sapi = api;
            bound.Clear();
            api.Event.OnEntityLoaded += e =>
            {
                if (e is EntityAgent && !(e is EntityPlayer) && e.WatchedAttributes.GetLong(UntilAttr) is var until && until > Reclamation.NowMs) Keep(e, until);
            };
            api.Event.RegisterGameTickListener(OnTick, 50);
        }

        public static bool IsBound(Entity e) => bound.Count > 0 && e != null && bound.ContainsKey(e.EntityId);

        static readonly string[] rustNames = { "drifter", "shiver", "bowtorn", "locust", "bell", "eidolon", "erel" };

        /// <summary>Rust or Resolute creatures, by tag, with names as a fallback for ones without tags.</summary>
        public static bool CanBind(Entity e)
        {
            if (e is not EntityAgent || e is EntityPlayer || !e.Alive || e.Code == null) return false;
            if (Factions.Has(e, "rust-creature") || Factions.Has(e, "resolute-creature") || e.Code.Domain == "standresolute") return true;
            return e.Code.Domain == "game" && rustNames.Any(name => e.Code.Path.StartsWith(name, StringComparison.Ordinal));
        }

        /// <summary>The creature the player points at, further than an arm can reach.</summary>
        public static Entity Aim(EntityPlayer ep, EntitySelection selected, BlockSelection block)
        {
            if (CanBind(selected?.Entity)) return selected.Entity;
            var from = ep.Pos.XYZ.Add(0, ep.LocalEyePos.Y, 0);
            var look = ep.Pos.GetViewVector().ToVec3d().Normalize();
            Entity best = null;
            // A block the player points at hides whatever stands behind it.
            double closest = block?.Position == null ? double.MaxValue : from.DistanceTo(block.Position.ToVec3d().Add(block.HitPosition ?? new Vec3d(0.5, 0.5, 0.5)));
            foreach (var e in ep.World.GetEntitiesAround(ep.Pos.XYZ, (float)Reach + 1, (float)Reach + 1, CanBind))
            {
                double tall = e.SelectionBox.Y2, wide = Math.Max(0.4, e.SelectionBox.XSize / 2) + 0.15;
                double along = Math.Clamp((e.Pos.X - from.X) * look.X + (e.Pos.Y + tall / 2 - from.Y) * look.Y + (e.Pos.Z - from.Z) * look.Z, 0, Reach);
                double dx = from.X + look.X * along - e.Pos.X, dy = from.Y + look.Y * along - e.Pos.Y, dz = from.Z + look.Z * along - e.Pos.Z;
                if (along < 0.2 || along >= closest || dy < -0.2 || dy > tall + 0.2 || dx * dx + dz * dz > wide * wide) continue;
                var wall = ep.World.InteresectionTester.GetSelectedBlock(from, e.Pos.XYZ.Add(0, tall / 2, 0), (pos, solid) => solid.CollisionBoxes is { Length: > 0 });
                if (wall == null) (closest, best) = (along, e);
            }
            return best;
        }

        static IEnumerable<Entity> Loose(Entity target) =>
            target.World.GetEntitiesAround(target.Pos.XYZ, (float)Spread, (float)Spread, e => CanBind(e) && e.WatchedAttributes.GetLong(UntilAttr) <= Reclamation.NowMs);

        public static bool AnyLoose(Entity target) => target != null && Loose(target).Any();

        /// <summary>Binds the target and every other Rust or Resolute creature within 8 blocks of it.</summary>
        public static int Bind(Entity target)
        {
            int count = 0;
            long until = Reclamation.NowMs + BindMs;
            foreach (var e in Loose(target).ToArray())
            {
                e.WatchedAttributes.SetLong(UntilAttr, until);
                Keep(e, until);
                Fx.Burst(e.World, e.Pos.XYZ.Add(0, e.SelectionBox.Y2 / 2, 0), ColorUtil.ToRgba(230, 150, 90, 200), 14);
                count++;
            }
            if (count > 0) target.World.PlaySoundAt(new AssetLocation("game:sounds/effect/deepbell"), target, null, false, 32, 0.6f);
            return count;
        }

        static void Keep(Entity e, long until)
        {
            var tasks = e.GetBehavior<EntityBehaviorTaskAI>();
            tasks?.PathTraverser?.Stop();
            tasks?.TaskManager?.StopTasks();
            (e as EntityAgent)?.Controls.StopAllMovement();
            bound[e.EntityId] = new Hold { Until = until, X = e.Pos.X, Y = e.Pos.Y, Z = e.Pos.Z, Flies = e.Properties.Habitat == EnumHabitat.Air || (!e.OnGround && !e.FeetInLiquid) };
        }

        /// <summary>The creature fades from the world two seconds later and leaves nothing behind.</summary>
        public static void Banish(Entity e)
        {
            bound.Remove(e.EntityId);
            e.WatchedAttributes.SetLong(UntilAttr, 0);
            ResoluteCompat.SendAway(e);
        }

        static void OnTick(float dt)
        {
            if (bound.Count == 0) return;
            long now = Reclamation.NowMs;
            bool show = ++beat % 16 == 0;
            foreach (var (id, hold) in bound.ToArray())
            {
                var e = sapi.World.GetEntityById(id) as EntityAgent;
                if (e == null || !e.Alive || now >= hold.Until) { bound.Remove(id); continue; }
                e.Controls.StopAllMovement();
                e.Controls.WalkVector.Set(0, 0, 0);
                e.Controls.FlyVector.Set(0, 0, 0);
                e.Pos.Motion.X = e.Pos.Motion.Z = 0;
                e.Pos.X = hold.X;
                e.Pos.Z = hold.Z;
                if (hold.Flies) { e.Pos.Motion.Y = 0; e.Pos.Y = hold.Y; }
                if (show) Fx.Sparkle(sapi.World, e.Pos.XYZ.Add(0, e.SelectionBox.Y2 * 0.6, 0), ColorUtil.ToRgba(220, 150, 90, 200), 4, 0.5f);
            }
        }

        // ---- patches: a bound creature neither thinks nor harms

        public static void ApplyPatches(Harmony h, ILogger log)
        {
            var still = new HarmonyMethod(typeof(Binding), nameof(ThinkPrefix));
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try { types = assembly.GetTypes(); } catch { continue; }
                foreach (var t in types)
                {
                    if (!typeof(EntityAgent).IsAssignableFrom(t) || typeof(EntityPlayer).IsAssignableFrom(t) || t.ContainsGenericParameters) continue;
                    var tick = AccessTools.DeclaredMethod(t, "OnGameTick", new[] { typeof(float) });
                    if (tick == null || tick.IsAbstract) continue;
                    try { h.Patch(tick, prefix: still); }
                    catch (Exception e) { log.Warning("[lostrelics] Binding can't still {0}: {1}", t.FullName, e.Message); }
                }
            }
            h.Patch(AccessTools.DeclaredMethod(typeof(Entity), nameof(Entity.ReceiveDamage)), prefix: new HarmonyMethod(typeof(Binding), nameof(HarmPrefix)));
        }

        static bool ThinkPrefix(Entity __instance) =>
            bound.Count == 0 || __instance.World?.Side != EnumAppSide.Server || !__instance.Alive || !bound.ContainsKey(__instance.EntityId);

        static bool HarmPrefix(Entity __instance, DamageSource __0, ref bool __result)
        {
            if (bound.Count == 0 || __0 == null || __instance.World?.Side != EnumAppSide.Server) return true;
            var cause = __0.GetCauseEntity() ?? __0.SourceEntity;
            if (cause == null || cause == __instance || !bound.ContainsKey(cause.EntityId)) return true;
            __result = false;
            return false;
        }
    }
}
