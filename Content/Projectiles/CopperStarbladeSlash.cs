using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Hoverteble.Content.Projectiles
{
    /// <summary>
    /// A lightweight, procedural sword arc. It uses Terraria's 1x1 MagicPixel,
    /// so the mod does not need an extra texture asset for the slash.
    /// </summary>
    public sealed class CopperStarbladeSlash : ModProjectile
    {
        private const int Lifetime = 16;
        private const int Segments = 30;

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
            Projectile.hide = true;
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
            float fadeIn = MathHelper.Clamp(progress * 5f, 0f, 1f);
            float fadeOut = 1f - MathHelper.Clamp((progress - 0.48f) / 0.52f, 0f, 1f);
            float opacity = fadeIn * fadeOut;

            int direction = Projectile.ai[0] < 0f ? -1 : 1;
            float variant = Projectile.ai[1];
            float variation = (variant - 1.5f) * 0.13f;

            float startAngle = direction > 0 ? -2.25f : -0.89f;
            float sweep = direction > 0 ? 2.55f : -2.55f;
            startAngle += variation;

            Vector2 center = owner.MountedCenter - Main.screenPosition;
            Texture2D pixel = TextureAssets.MagicPixel.Value;

            Vector2 previous = GetArcPoint(center, startAngle, 0f);
            for (int i = 1; i <= Segments; i++)
            {
                float t = i / (float)Segments;
                float angle = startAngle + sweep * t;
                Vector2 current = GetArcPoint(center, angle, t);

                DrawSegment(pixel, previous, current, new Color(255, 174, 66) * (opacity * 0.32f), 15f * opacity);
                DrawSegment(pixel, previous, current, new Color(255, 218, 139) * (opacity * 0.82f), 7f * opacity);
                DrawSegment(pixel, previous, current, Color.White * (opacity * 0.88f), 2.5f * opacity);

                previous = current;
            }

            return false;
        }

        private static Vector2 GetArcPoint(Vector2 center, float angle, float progress)
        {
            float radius = 58f + 17f * (float)System.Math.Sin(progress * MathHelper.Pi);
            return center + new Vector2((float)System.Math.Cos(angle), (float)System.Math.Sin(angle)) * radius;
        }

        private static void DrawSegment(Texture2D pixel, Vector2 start, Vector2 end, Color color, float thickness)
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
