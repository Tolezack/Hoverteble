using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Hoverteble.Content.Projectiles
{
    // Draws a visible curved blade trail without requiring a custom texture.
    public sealed class CopperStarbladeSlash : ModProjectile
    {
        private const int Lifetime = 18;
        private const int Segments = 36;

        public override string Texture => "Terraria/Images/Projectile_0";

        public override void SetDefaults()
        {
            Projectile.width = 2;
            Projectile.height = 2;
            Projectile.friendly = false;
            Projectile.hostile = false;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.penetrate = -1;
            Projectile.timeLeft = Lifetime;

            // Keep the projectile in the normal draw pass so PreDraw is called.
            Projectile.hide = false;
            Projectile.alpha = 255;
        }

        public override bool ShouldUpdatePosition() => false;

        public override void AI()
        {
            if (Projectile.owner < 0 || Projectile.owner >= Main.maxPlayers)
            {
                Projectile.Kill();
                return;
            }

            Player owner = Main.player[Projectile.owner];
            if (!owner.active || owner.dead)
            {
                Projectile.Kill();
                return;
            }

            Projectile.Center = owner.MountedCenter;
        }

        public override bool PreDraw(ref Color lightColor)
        {
            if (Projectile.owner < 0 || Projectile.owner >= Main.maxPlayers)
                return false;

            Player owner = Main.player[Projectile.owner];
            if (!owner.active)
                return false;

            float progress = 1f - Projectile.timeLeft / (float)Lifetime;
            float fadeIn = MathHelper.Clamp(progress * 7f, 0f, 1f);
            float fadeOut = 1f - MathHelper.Clamp((progress - 0.42f) / 0.58f, 0f, 1f);
            float opacity = fadeIn * fadeOut;

            int direction = Projectile.ai[0] < 0f ? -1 : 1;
            float combo = Projectile.ai[1];
            float variation = (combo - 1.5f) * 0.10f;

            // A broad overhead-to-forward sweep, mirrored for the other direction.
            float startAngle = direction > 0 ? -2.55f : -0.59f;
            float sweep = direction > 0 ? 2.85f : -2.85f;
            startAngle += variation;

            Vector2 center = owner.MountedCenter - Main.screenPosition;
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            Vector2 previous = ArcPoint(center, startAngle, 0f);

            for (int i = 1; i <= Segments; i++)
            {
                float t = i / (float)Segments;
                float angle = startAngle + sweep * t;
                Vector2 current = ArcPoint(center, angle, t);

                // Wide warm glow, bright blade edge, and a sharp white core.
                DrawLine(pixel, previous, current, new Color(255, 104, 24) * (opacity * 0.48f), 22f * opacity);
                DrawLine(pixel, previous, current, new Color(255, 190, 72) * (opacity * 0.92f), 11f * opacity);
                DrawLine(pixel, previous, current, new Color(255, 245, 205) * opacity, 4f * opacity);

                previous = current;
            }

            return false;
        }

        private static Vector2 ArcPoint(Vector2 center, float angle, float progress)
        {
            float radius = 62f + 20f * (float)System.Math.Sin(progress * MathHelper.Pi);
            return center + new Vector2((float)System.Math.Cos(angle), (float)System.Math.Sin(angle)) * radius;
        }

        private static void DrawLine(Texture2D pixel, Vector2 start, Vector2 end, Color color, float thickness)
        {
            Vector2 delta = end - start;
            float length = delta.Length();
            if (length <= 0.01f || thickness <= 0.01f)
                return;

            Main.spriteBatch.Draw(
                pixel,
                start,
                null,
                color,
                delta.ToRotation(),
                new Vector2(0f, 0.5f),
                new Vector2(length, thickness),
                SpriteEffects.None,
                0f
            );
        }
    }
}
