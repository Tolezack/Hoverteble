using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Hoverteble.Content.Projectiles
{
    // A short circular warning painted on the ground before the sand erupts.
    // It draws separate little marks, never a beam or a screen-spanning line.
    public sealed class SandAttackMarker : ModProjectile
    {
        public override string Texture => "Terraria/Images/Projectile_0";

        public override void SetDefaults()
        {
            Projectile.width = 2;
            Projectile.height = 2;
            Projectile.friendly = false;
            Projectile.hostile = false;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.timeLeft = 68;
            Projectile.hide = false;
        }

        public override bool ShouldUpdatePosition() => false;

        public override void AI()
        {
            Lighting.AddLight(Projectile.Center, 0.42f, 0.25f, 0.08f);

            if (Main.rand.NextBool(3))
            {
                Vector2 velocity = new Vector2(Main.rand.NextFloat(-1f, 1f), -Main.rand.NextFloat(0.2f, 1.4f));
                Dust.NewDust(Projectile.Center - new Vector2(18f, 7f), 36, 14,
                    Terraria.ID.DustID.Sand, velocity.X, velocity.Y, 150, default, 0.8f);
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            Vector2 center = Projectile.Center - Main.screenPosition;
            float pulse = 1f + (float)System.Math.Sin(Main.GameUpdateCount * 0.18f) * 0.08f;
            float fade = Projectile.timeLeft < 12 ? Projectile.timeLeft / 12f : 1f;
            Color color = new Color(255, 190, 85) * fade;

            const int marks = 16;
            for (int i = 0; i < marks; i++)
            {
                float angle = MathHelper.TwoPi * i / marks;
                Vector2 point = center + new Vector2(
                    (float)System.Math.Cos(angle) * 42f * pulse,
                    (float)System.Math.Sin(angle) * 11f * pulse
                );

                Main.spriteBatch.Draw(
                    pixel,
                    point,
                    null,
                    color,
                    angle,
                    new Vector2(0.5f, 0.5f),
                    new Vector2(4f, 4f),
                    SpriteEffects.None,
                    0f
                );
            }

            return false;
        }
    }
}