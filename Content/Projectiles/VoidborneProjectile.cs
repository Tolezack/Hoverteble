using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Hoverteble.Content.Projectiles
{
    // Mode 0: seeking orb. Mode 1: short shadow bolt.
    // Mode 2: small falling shard. Mode 3: orbiting orb that later launches at a player.
    public sealed class VoidborneProjectile : ModProjectile
    {
        public override string Texture => "Terraria/Images/Projectile_0";

        private int Mode => (int)Projectile.ai[0];

        public override void SetDefaults()
        {
            Projectile.width = 22;
            Projectile.height = 22;
            Projectile.hostile = true;
            Projectile.friendly = false;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.penetrate = 1;
            Projectile.timeLeft = 240;
            Projectile.alpha = 0;
            Projectile.light = 0.55f;
        }

        public override void AI()
        {
            switch (Mode)
            {
                case 0:
                    HomeTowardClosestPlayer();
                    Projectile.rotation = Projectile.velocity.ToRotation();
                    break;

                case 1:
                    Projectile.rotation = Projectile.velocity.ToRotation();
                    break;

                case 2:
                    // A compact falling shard. Its hitbox remains small and local.
                    Projectile.rotation = MathHelper.PiOver4 + Projectile.velocity.ToRotation() * 0.08f;
                    break;

                case 3:
                    OrbitThenLaunch();
                    break;
            }

            Lighting.AddLight(Projectile.Center, 0.3f, 0.05f, 0.52f);
        }

        private void OrbitThenLaunch()
        {
            const float orbitDuration = 58f;
            int bossIndex = (int)Projectile.ai[1];

            if (Projectile.localAI[0] < orbitDuration &&
                bossIndex >= 0 && bossIndex < Main.maxNPCs &&
                Main.npc[bossIndex].active)
            {
                NPC boss = Main.npc[bossIndex];
                Projectile.localAI[0]++;

                float angle = Projectile.ai[2] + Projectile.localAI[0] * 0.075f;
                float pulse = (float)System.Math.Sin(Projectile.localAI[0] * 0.12f) * 7f;
                float radius = 82f + pulse;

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
                if (target != null)
                    Projectile.velocity = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitY) * 8.5f;
                else
                    Projectile.velocity = Vector2.UnitY * 8.5f;

                Projectile.hostile = true;
                Projectile.localAI[1] = 1f;
                Projectile.netUpdate = true;
            }

            Projectile.rotation = Projectile.velocity.ToRotation();
        }

        private void HomeTowardClosestPlayer()
        {
            Player target = FindClosestPlayer();
            if (target == null)
                return;

            Vector2 direction = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitY);
            float speed = MathHelper.Max(7.2f, Projectile.velocity.Length());
            Vector2 desiredVelocity = direction * speed;
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, desiredVelocity, 0.025f);
        }

        private static Player FindClosestPlayer()
        {
            Player target = null;
            float bestDistance = 1800f * 1800f;

            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player candidate = Main.player[i];
                if (!candidate.active || candidate.dead)
                    continue;

                float distance = Vector2.DistanceSquared(candidate.Center, ProjectileCenterForSearch);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    target = candidate;
                }
            }

            return target;
        }

        private static Vector2 ProjectileCenterForSearch;

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            Vector2 drawPosition = Projectile.Center - Main.screenPosition;

            // All primitive dimensions stay deliberately small; no full-screen beams.
            switch (Mode)
            {
                case 2:
                    DrawShape(pixel, drawPosition, new Color(150, 42, 235) * 0.45f,
                        Projectile.rotation, new Vector2(18f, 28f));
                    DrawShape(pixel, drawPosition, new Color(210, 135, 255) * 0.95f,
                        Projectile.rotation, new Vector2(10f, 20f));
                    DrawShape(pixel, drawPosition, new Color(250, 235, 255),
                        Projectile.rotation, new Vector2(4f, 10f));
                    break;

                case 1:
                    DrawShape(pixel, drawPosition, new Color(145, 45, 235) * 0.45f,
                        Projectile.rotation, new Vector2(27f, 15f));
                    DrawShape(pixel, drawPosition, new Color(205, 125, 255),
                        Projectile.rotation, new Vector2(19f, 8f));
                    DrawShape(pixel, drawPosition, new Color(250, 235, 255),
                        Projectile.rotation, new Vector2(9f, 3f));
                    break;

                default:
                    DrawShape(pixel, drawPosition, new Color(145, 45, 235) * 0.40f,
                        0f, new Vector2(25f, 25f));
                    DrawShape(pixel, drawPosition, new Color(200, 115, 255),
                        0f, new Vector2(16f, 16f));
                    DrawShape(pixel, drawPosition, new Color(250, 235, 255),
                        0f, new Vector2(7f, 7f));
                    break;
            }

            return false;
        }

        private static void DrawShape(
            Texture2D pixel,
            Vector2 position,
            Color color,
            float rotation,
            Vector2 scale)
        {
            Main.spriteBatch.Draw(
                pixel,
                position,
                null,
                color,
                rotation,
                new Vector2(0.5f, 0.5f),
                scale,
                SpriteEffects.None,
                0f
            );
        }
    }
}
