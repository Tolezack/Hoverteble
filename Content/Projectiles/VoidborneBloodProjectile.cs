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
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.penetrate = 1;
            Projectile.timeLeft = 180;
            Projectile.aiStyle = -1;
        }

        public override void AI()
        {
            // Straight flight, with the vanilla BloodShot artwork.
            Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
            Lighting.AddLight(Projectile.Center, 0.55f, 0.04f, 0.08f);
        }
    }
}
