using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Hoverteble.Content.Projectiles
{
    // Shared projectile visual and movement logic used by The Voidborne's attacks.
    // Mode 0: homing orb. Mode 1: fast void spear. Mode 2: falling void column.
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
            Projectile.alpha = 12;
            Projectile.light = 0.8f;
        }

        public override void AI()
        {
            if (Mode == 0)
            {
                HomeTowardClosestPlayer();
                Projectile.rotation = Projectile.velocity.ToRotation();
            }
            else if (Mode == 1)
            {
                Projectile.rotation = Projectile.velocity.ToRotation();
            }
            else
            {
                if (Projectile.localAI[0] == 0f)
                {
                    Projectile.width = 44;
                    Projectile.height = 170;
                    Projectile.localAI[0] = 1f;
                }

                Projectile.rotation = MathHelper.PiOver2;
            }

            Lighting.AddLight(Projectile.Center, 0.38f, 0.08f, 0.62f);
        }

        private void HomeTowardClosestPlayer()
        {
            Player target = null;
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
                    target = candidate;
                }
            }

            if (target == null)
                return;

            Vector2 direction = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitY);
            float speed = MathHelper.Max(7.5f, Projectile.velocity.Length());
            Vector2 desiredVelocity = direction * speed;
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, desiredVelocity, 0.035f);
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            Vector2 drawPosition = Projectile.Center - Main.screenPosition;
            float opacity = (255f - Projectile.alpha) / 255f;

            if (Mode == 2)
            {
                DrawPixel(pixel, drawPosition, new Color(170, 55, 255) * (opacity * 0.22f),
                    0f, new Vector2(78f, 220f));
                DrawPixel(pixel, drawPosition, new Color(185, 78, 255) * (opacity * 0.72f),
                    0f, new Vector2(38f, 182f));
                DrawPixel(pixel, drawPosition, new Color(244, 220, 255) * (opacity * 0.85f),
                    0f, new Vector2(7f, 158f));
            }
            else if (Mode == 1)
            {
                DrawPixel(pixel, drawPosition, new Color(155, 48, 255) * (opacity * 0.35f),
                    Projectile.rotation, new Vector2(48f, 18f));
                DrawPixel(pixel, drawPosition, new Color(195, 105, 255) * opacity,
                    Projectile.rotation, new Vector2(34f, 8f));
                DrawPixel(pixel, drawPosition, new Color(245, 225, 255) * opacity,
                    Projectile.rotation, new Vector2(19f, 3f));
            }
            else
            {
                DrawPixel(pixel, drawPosition, new Color(150, 35, 255) * (opacity * 0.32f),
                    0f, new Vector2(30f, 30f));
                DrawPixel(pixel, drawPosition, new Color(192, 90, 255) * opacity,
                    0f, new Vector2(18f, 18f));
                DrawPixel(pixel, drawPosition, new Color(248, 230, 255) * opacity,
                    0f, new Vector2(8f, 8f));
            }

            return false;
        }

        private static void DrawPixel(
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
