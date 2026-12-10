using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Hoverteble.Content.Projectiles
{
    // Follows the player during the Desert Ram dash and damages enemies once per dash.
    public sealed class DesertRamHitbox : ModProjectile
    {
        public override string Texture => "Terraria/Images/Projectile_0";

        public override void SetDefaults()
        {
            Projectile.width = 74;
            Projectile.height = 62;
            Projectile.friendly = true;
            Projectile.hostile = false;
            Projectile.DamageType = DamageClass.Melee;
            Projectile.penetrate = -1;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.timeLeft = 20;
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = 20;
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

            int direction = Projectile.ai[0] >= 0f ? 1 : -1;
            Projectile.Center = owner.MountedCenter + new Vector2(direction * 24f, 0f);
            Projectile.velocity = owner.velocity;
        }

        public override bool? CanDamage()
        {
            return Projectile.timeLeft > 1;
        }
    }
}