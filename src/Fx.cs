using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace LostRelics
{
    public static class Fx
    {
        public static void Sparkle(IWorldAccessor world, Vec3d pos, int color, int qty, float spread)
        {
            var p = new SimpleParticleProperties(qty, qty, color,
                pos.AddCopy(-spread, -spread, -spread), pos.AddCopy(spread, spread, spread),
                new Vec3f(-0.2f, 0.1f, -0.2f), new Vec3f(0.2f, 0.6f, 0.2f), 1.2f, -0.02f, 0.2f, 0.45f, EnumParticleModel.Quad);
            p.VertexFlags = 200;
            p.SizeEvolve = EvolvingNatFloat.create(EnumTransformFunction.LINEAR, -0.3f);
            world.SpawnParticles(p);
        }

        public static void Burst(IWorldAccessor world, Vec3d pos, int color, int qty)
        {
            var p = new SimpleParticleProperties(qty, qty, color,
                pos.AddCopy(-0.3, -0.3, -0.3), pos.AddCopy(0.3, 0.3, 0.3),
                new Vec3f(-2, -1, -2), new Vec3f(2, 3, 2), 1f, 0.2f, 0.3f, 0.7f, EnumParticleModel.Quad);
            p.VertexFlags = 220;
            p.SizeEvolve = EvolvingNatFloat.create(EnumTransformFunction.LINEAR, -0.4f);
            world.SpawnParticles(p);
        }

        public static void Ring(IWorldAccessor world, Vec3d center, float radius, int color)
        {
            int n = (int)(radius * 10);
            for (int i = 0; i < n; i++)
            {
                double a = i * GameMath.TWOPI / n;
                var at = center.AddCopy(Math.Cos(a) * radius, 0, Math.Sin(a) * radius);
                var p = new SimpleParticleProperties(1, 1, color, at, at,
                    new Vec3f(0, 0.4f, 0), new Vec3f(0, 1.2f, 0), 1.2f, -0.05f, 0.35f, 0.6f, EnumParticleModel.Quad);
                p.VertexFlags = 200;
                world.SpawnParticles(p);
            }
        }

        public static void Smoke(IWorldAccessor world, Vec3d pos, int qty)
        {
            var p = new SimpleParticleProperties(qty, qty, ColorUtil.ToRgba(180, 40, 40, 40),
                pos.AddCopy(-0.5, 0, -0.5), pos.AddCopy(0.5, 0.6, 0.5),
                new Vec3f(-1.5f, 0.5f, -1.5f), new Vec3f(1.5f, 2.5f, 1.5f), 2.5f, -0.02f, 0.8f, 2.2f, EnumParticleModel.Quad);
            p.SizeEvolve = EvolvingNatFloat.create(EnumTransformFunction.LINEAR, 1f);
            p.OpacityEvolve = EvolvingNatFloat.create(EnumTransformFunction.LINEAR, -150f);
            world.SpawnParticles(p);
        }

        public static void Fire(IWorldAccessor world, Vec3d pos, int qty)
        {
            var p = new SimpleParticleProperties(qty, qty, ColorUtil.ToRgba(255, 40, 150, 255),
                pos.AddCopy(-0.4, 0, -0.4), pos.AddCopy(0.4, 0.6, 0.4),
                new Vec3f(-3, 0, -3), new Vec3f(3, 3, 3), 0.5f, 0.3f, 0.3f, 0.8f, EnumParticleModel.Cube);
            p.VertexFlags = 255;
            world.SpawnParticles(p);
        }
    }
}
