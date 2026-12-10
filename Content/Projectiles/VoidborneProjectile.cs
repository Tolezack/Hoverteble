using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Hoverteble.Content.Projectiles
{
    // Small physical sand clumps only. The previous hand-drawn MagicPixel beams
    // are intentionally gone; every attack now uses a local, compact hitbox.
    // Mode 0: ballistic sand clump.
    // Mode 1: orbit the worm head, then launch toward the nearest player.
    // Mode 2: upward sand burst from a localized geyser.
    public sealed class VoidborneProjectile : ModProjectile
    {
        public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.SandBallFalling}";

        private int Mode => (int)Projectile.ai[0];

        public override void SetDefaults()
        {
            Projectile.width = 18;
            Projectile.height = 18;
            Projectile.hostile = true;
            Projectile.friendly = false;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.penetrate = 1;
            // Allow the upward-launched sand clumps enough time to rise and fall back down.
            Projectile.timeLeft = 260;
            Projectile.aiStyle = -1;
        }

        public override void AI()
        {
            if (Mode == 1)
            {
                OrbitThenLaunch();
            }
            else
            {
                float gravity = Mode == 2 ? 0.20f : 0.16f;
                Projectile.velocity.Y = MathHelper.Min(Projectile.velocity.Y + gravity, 10.5f);
                Projectile.rotation += Projectile.velocity.X * 0.025f;
            }

            Lighting.AddLight(Projectile.Center, 0.42f, 0.28f, 0.12f);
        }

        private void OrbitThenLaunch()
        {
            const float orbitDuration = 54f;
            int bossIndex = (int)Projectile.ai[1];

            if (Projectile.localAI[0] < orbitDuration &&
                bossIndex >= 0 &&
                bossIndex < Main.maxNPCs &&
                Main.npc[bossIndex].active)
            {
                NPC boss = Main.npc[bossIndex];
                Projectile.localAI[0]++;

                float angle = Projectile.ai[2] + Projectile.localAI[0] * 0.105f;
                float radius = 78f + (float)System.Math.Sin(Projectile.localAI[0] * 0.14f) * 5f;

                Projectile.Center = boss.Center +
                    new Vector2((float)System.Math.Cos(angle), (float)System.Math.Sin(angle)) * radius;
                Projectile.velocity = Vector2.Zero;
                Projectile.hostile = false;
                Projectile.rotation = angle + MathHelper.PiOver2;
                return;
            }

            if (Projectile.localAI[1] == 0f)
            {
                Player target = FindClosestPlayer();
                if (target == null)
                {
                    Projectile.Kill();
                    return;
                }

                Projectile.velocity = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitY) * 8.4f;
                Projectile.hostile = true;
                Projectile.localAI[1] = 1f;
                Projectile.netUpdate = true;
            }

            Projectile.rotation += Projectile.velocity.X * 0.025f;
        }

        private Player FindClosestPlayer()
        {
            Player closest = null;
            float bestDistance = 1800f * 1800f;

            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player candidate = Main.player[i];
                if (!candidate.active || candidate.dead)
                    continue;

                float distance = Vector2.DistanceSquared(candidate.Center, Projectile.Center);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    closest = candidate;
                }
            }

            return closest;
        }
    }
}