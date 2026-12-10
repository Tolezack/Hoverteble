using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Hoverteble.Content.Bosses;

namespace Hoverteble.Content.Projectiles
{
    // One finite beam attached to The Dune Devourer's head.
    // Its draw angle and collision line use the same synchronized rotation.
    public sealed class DuneDevourerFinalLaser : ModProjectile
    {
        private const float BeamLength = 720f;
        private const float CollisionWidth = 24f;

        public override string Texture => "Terraria/Images/Projectile_0";

        public override void SetDefaults()
        {
            Projectile.width = 1;
            Projectile.height = 1;
            Projectile.hostile = true;
            Projectile.friendly = false;
            Projectile.penetrate = -1;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.timeLeft = 600;
            Projectile.hide = false;
        }

        public override bool ShouldUpdatePosition() => false;

        private bool TryGetBoss(out VoidborneBoss boss)
        {
            boss = null;

            int bossIndex = (int)Projectile.ai[0];
            if (bossIndex < 0 || bossIndex >= Main.maxNPCs)
                return false;

            NPC npc = Main.npc[bossIndex];
            if (!npc.active || !(npc.ModNPC is VoidborneBoss foundBoss))
                return false;

            boss = foundBoss;
            return boss.IsFinalLaserActive || npc.active;
        }

        public override void AI()
        {
            int bossIndex = (int)Projectile.ai[0];
            if (bossIndex < 0 || bossIndex >= Main.maxNPCs)
            {
                Projectile.Kill();
                return;
            }

            NPC head = Main.npc[bossIndex];
            if (!head.active || !(head.ModNPC is VoidborneBoss boss))
            {
                Projectile.Kill();
                return;
            }

            Projectile.rotation = boss.FinalLaserAngle;
            Projectile.Center = head.Center + Projectile.rotation.ToRotationVector2() * 30f;
            Projectile.timeLeft = 10;
            Lighting.AddLight(Projectile.Center, 0.55f, 0.15f, 0.85f);
        }

        public override bool? CanDamage()
        {
            int bossIndex = (int)Projectile.ai[0];
            if (bossIndex < 0 || bossIndex >= Main.maxNPCs)
                return false;

            NPC head = Main.npc[bossIndex];
            if (!head.active || !(head.ModNPC is VoidborneBoss boss))
                return false;

            return boss.IsFinalLaserActive;
        }

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            if (CanDamage() != true)
                return false;

            Vector2 start = Projectile.Center;
            Vector2 end = start + Projectile.rotation.ToRotationVector2() * BeamLength;
            float collisionPoint = 0f;

            return Collision.CheckAABBvLineCollision(
                targetHitbox.TopLeft(),
                targetHitbox.Size(),
                start,
                end,
                CollisionWidth,
                ref collisionPoint
            );
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            Vector2 start = Projectile.Center - Main.screenPosition;
            bool active = CanDamage() == true;
            float opacity = active ? 0.95f : 0.20f;

            // Three finite layers make the line thick and readable without a screen-wide rectangle.
            DrawBeam(pixel, start, new Color(145, 48, 255) * (opacity * 0.48f), 42f);
            DrawBeam(pixel, start, new Color(195, 105, 255) * (opacity * 0.82f), 22f);
            DrawBeam(pixel, start, new Color(248, 232, 255) * opacity, 7f);

            return false;
        }

        private void DrawBeam(Texture2D pixel, Vector2 start, Color color, float thickness)
        {
            Main.spriteBatch.Draw(
                pixel,
                start,
                null,
                color,
                Projectile.rotation,
                new Vector2(0f, 0.5f),
                new Vector2(BeamLength, thickness),
                SpriteEffects.None,
                0f
            );
        }
    }
}
