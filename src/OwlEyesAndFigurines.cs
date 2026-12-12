using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace LostRelics
{
    internal sealed class OwlEyes(ICoreClientAPI api) : IRenderer
    {
        private const float Vision = .85f;
        private float baseline;
        private bool applied;

        public double RenderOrder => .9;
        public int RenderRange => 0;

        public void OnRenderFrame(float deltaTime, EnumRenderStage stage)
        {
            Restore();
            if (stage != EnumRenderStage.Before) return;
            var player = api.World.Player?.Entity;
            if (player is not { Alive: true } || !LostRelicsMod.Worn(player, "owleyes")) return;
            var calendar = api.World.Calendar;
            if (calendar.GetSunPosition(player.Pos.XYZ, calendar.TotalDays).Y >= 0) return;

            var shader = api.Render.ShaderUniforms;
            baseline = shader.NightVisionStrength;
            if (baseline >= Vision) return;
            shader.NightVisionStrength = Vision;
            applied = true;
        }

        private void Restore()
        {
            if (!applied) return;
            var shader = api.Render.ShaderUniforms;
            if (shader.NightVisionStrength == Vision) shader.NightVisionStrength = baseline;
            applied = false;
        }

        public void Dispose() => Restore();
    }

    public sealed class BlockCalmingFigurine : Block
    {
        public override void GetHeldItemInfo(ItemSlot inSlot, StringBuilder dsc, IWorldAccessor world, bool withDebugInfo)
        {
            base.GetHeldItemInfo(inSlot, dsc, world, withDebugInfo);
            dsc.AppendLine(Lang.Get("lostrelics:desc-figurine-" + Variant["type"]));
        }
    }

    public sealed class BlockEntityCalmingFigurine : BlockEntity
    {
        public override void Initialize(ICoreAPI api)
        {
            base.Initialize(api);
            if (api.Side == EnumAppSide.Server) CalmingFigurines.Add(Pos, Block.Variant["type"]);
        }

        public override void OnBlockRemoved()
        {
            if (Api?.Side == EnumAppSide.Server) CalmingFigurines.Remove(Pos);
            base.OnBlockRemoved();
        }

        public override void OnBlockUnloaded()
        {
            if (Api?.Side == EnumAppSide.Server) CalmingFigurines.Remove(Pos);
            base.OnBlockUnloaded();
        }
    }

    internal static class CalmingFigurines
    {
        private const float Radius = 16;
        private static readonly Dictionary<BlockPos, bool> Fields = new();
        private static TagSetFast dragonTag;
        private static bool hasDragonTag;

        internal static void Start(ICoreServerAPI api)
        {
            Fields.Clear();
            hasDragonTag = false;
            api.Event.ServerRunPhase(EnumServerRunPhase.RunGame, () =>
                hasDragonTag = api.EntityTagRegistry.TryCreateTagSet(out dragonTag, (IEnumerable<string>)new[] { "dragon" }) == TagRegistryError.None);
            api.Event.RegisterGameTickListener(_ => CalmActiveHunters(api), 500);
        }

        internal static void Add(BlockPos position, string kind) => Fields[position.Copy()] = kind == "dragon";
        internal static void Remove(BlockPos position) => Fields.Remove(position);

        internal static bool Calms(Entity entity)
        {
            if (entity?.World?.Side != EnumAppSide.Server || Fields.Count == 0) return false;
            foreach (var (pos, dragon) in Fields)
                if (Matches(entity, pos, dragon)) return true;
            return false;
        }

        private static bool Matches(Entity entity, BlockPos pos, bool dragon)
        {
            if (!entity.Alive || entity.Pos.Dimension != pos.dimension || entity.Code is not { } code ||
                entity.Pos.XYZ.SquareDistanceTo(pos.X + .5, pos.InternalY + .5, pos.Z + .5) > Radius * Radius) return false;
            if (!dragon) return code.Path == "bear" || code.Path.StartsWith("bear-", StringComparison.Ordinal);
            return (hasDragonTag && entity.Properties.Tags.Overlaps(dragonTag)) ||
                code.Path.Split(['-', '_']).Contains("dragon", StringComparer.Ordinal);
        }

        internal static bool AggressiveTask(object task)
        {
            if (task == null) return false;
            string name = task.GetType().Name;
            return name.Contains("Attack", StringComparison.Ordinal) || name.Contains("SeekEntity", StringComparison.Ordinal) ||
                name.Contains("Charge", StringComparison.Ordinal) || name.Contains("ThrowAt", StringComparison.Ordinal);
        }

        private static void CalmActiveHunters(ICoreServerAPI api)
        {
            var checkedEntities = new HashSet<long>();
            foreach (var (pos, dragon) in Fields)
            {
                var center = new Vec3d(pos.X + .5, pos.InternalY + .5, pos.Z + .5);
                foreach (var entity in api.World.GetEntitiesAround(center, Radius, Radius, e => Matches(e, pos, dragon)))
                {
                    if (!checkedEntities.Add(entity.EntityId)) continue;
                    var manager = entity.GetBehavior<EntityBehaviorTaskAI>()?.TaskManager;
                    if (manager == null) continue;
                    var tasks = manager.ActiveTasksBySlot;
                    for (int slot = 0; slot < tasks.Length; slot++)
                        if (AggressiveTask(tasks[slot])) manager.StopTask(slot);
                }
            }
        }
    }
}
