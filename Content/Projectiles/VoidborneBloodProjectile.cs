using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Hoverteble.Content.Projectiles
{
    public sealed class VoidborneBloodProjectile : ModProjectile
    {
        public override string Texture =>
            $"Terraria/Images/Projectile_{ProjectileID.BloodShot}";

        public override void SetDefaults()
        {
            Projectile.width = 18;
            Projectile.height = 18;
            Projectile.hostile = true;
            Projectile.friendly = false;
            Projectile.tileCollide = true;
            Projectile.ignoreWater = true;
            Projectile.penetrate = 1;
            Projectile.timeLeft = 900;
            Projectile.aiStyle = -1;
        }

        public override void AI()
        {
            // Straight flight, with the vanilla BloodShot artwork.
            Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
            Lighting.AddLight(Projectile.Center, 0.55f, 0.04f, 0.08f);

            // Remove locally when the projectile leaves the player's visible area.
            // Server-side lifetime remains long enough for all normal attack paths.
            if (Main.netMode != NetmodeID.Server)
            {
                const float screenMargin = 96f;
                float left = Main.screenPosition.X - screenMargin;
                float top = Main.screenPosition.Y - screenMargin;
                float right = Main.screenPosition.X + Main.screenWidth + screenMargin;
                float bottom = Main.screenPosition.Y + Main.screenHeight + screenMargin;

                if (Projectile.Hitbox.Right < left ||
                    Projectile.Hitbox.Left > right ||
                    Projectile.Hitbox.Bottom < top ||
                    Projectile.Hitbox.Top > bottom)
                {
                    Projectile.Kill();
                }
            }
        }

        public override bool OnTileCollide(Vector2 oldVelocity)
        {
            // Blood shots burst out of the scene when they hit terrain.
            return true;
        }
    }
}
