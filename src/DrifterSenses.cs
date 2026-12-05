using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;

namespace LostRelics
{
    /// <summary>
    /// Client-side circlets.
    /// Enoch: drifter sounds are quieter, but every drifter within 40 blocks keeps making a soft sound so you can find it.
    /// Awareness: drifters within 20 blocks are highlighted through walls.
    /// </summary>
    public static class DrifterSenses
    {
        public const int HighlightSlot = 4711;
        static ICoreClientAPI capi;
        static bool highlighting;
        static readonly Dictionary<long, long> nextWhisper = new Dictionary<long, long>();
        static readonly AssetLocation whisper = new AssetLocation("game", "sounds/creature/drifter-idle");

        public static bool IsDrifter(Entity e) => e?.Code?.Path != null && e.Code.Path.StartsWith("drifter") && e.Alive;

        public static void Start(ICoreClientAPI api)
        {
            capi = api;
            api.Event.RegisterGameTickListener(OnAwarenessTick, 250);
            api.Event.RegisterGameTickListener(OnEnochTick, 500);
        }

        static void OnAwarenessTick(float dt)
        {
            var plr = capi.World.Player;
            var e = plr?.Entity;
            if (e == null) return;
            if (!LostRelicsMod.Worn(e, "awareness"))
            {
                if (highlighting)
                {
                    capi.World.HighlightBlocks(plr, HighlightSlot, new List<BlockPos>(), new List<int>());
                    highlighting = false;
                }
                return;
            }
            var blocks = new List<BlockPos>();
            var colors = new List<int>();
            int red = ColorUtil.ToRgba(110, 40, 40, 230);
            int redHead = ColorUtil.ToRgba(150, 60, 60, 255);
            foreach (var d in capi.World.GetEntitiesAround(e.Pos.XYZ, 20, 20, IsDrifter))
            {
                var p = d.Pos.AsBlockPos;
                blocks.Add(p.Copy()); colors.Add(red);
                blocks.Add(p.UpCopy()); colors.Add(redHead);
            }
            capi.World.HighlightBlocks(plr, HighlightSlot, blocks, colors, EnumHighlightBlocksMode.Absolute, EnumHighlightShape.Arbitrary);
            highlighting = blocks.Count > 0 || highlighting;
        }

        static void OnEnochTick(float dt)
        {
            var e = capi.World.Player?.Entity;
            if (e == null || !LostRelicsMod.Worn(e, "enoch")) { nextWhisper.Clear(); return; }
            long now = capi.World.ElapsedMilliseconds;
            var seen = new HashSet<long>();
            foreach (var d in capi.World.GetEntitiesAround(e.Pos.XYZ, 40, 24, IsDrifter))
            {
                seen.Add(d.EntityId);
                if (!nextWhisper.TryGetValue(d.EntityId, out long at))
                {
                    nextWhisper[d.EntityId] = now + capi.World.Rand.Next(500, 3000);
                    continue;
                }
                if (now < at) continue;
                nextWhisper[d.EntityId] = now + capi.World.Rand.Next(4000, 7000);
                capi.World.PlaySoundAt(whisper, d.Pos.X, d.Pos.InternalY + 1, d.Pos.Z, null, true, 48, 0.3f);
            }
            var gone = new List<long>();
            foreach (var id in nextWhisper.Keys) if (!seen.Contains(id)) gone.Add(id);
            foreach (var id in gone) nextWhisper.Remove(id);
        }
    }
}
