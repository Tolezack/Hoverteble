using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Hoverteble.Content.Items.Weapons;
using Hoverteble.Content.Projectiles;

namespace Hoverteble.Common.Players
{
    public sealed class HoverteblePlayer : ModPlayer
    {
        private const int RamDashDuration = 18;
        private const int RamDashCooldown = 85;
        private const int RamDashSpeed = 17;
        private const int DoubleTapWindow = 20;

        private int _copperStarbladeCombo;
        private ulong _lastCopperStarbladeSwing;

        private bool _hasDesertRam;
        private int _ramDashTimer;
        private int _ramDashCooldown;
        private int _ramDashDirection = 1;

        private bool _rightWasDown;
        private bool _leftWasDown;
        private int _lastRamTapDirection;
        private ulong _lastRamTapTick;

        public bool AdvanceCopperStarbladeCombo()
        {
            ulong now = Main.GameUpdateCount;

            // Drop the combo if the player waits too long between swings.
            if (now - _lastCopperStarbladeSwing > 90)
                _copperStarbladeCombo = 0;

            _lastCopperStarbladeSwing = now;
            _copperStarbladeCombo++;

            if (_copperStarbladeCombo < 4)
                return false;

            _copperStarbladeCombo = 0;
            return true;
        }

        public void EnableDesertRam()
        {
            _hasDesertRam = true;
        }

        public override void ResetEffects()
        {
            _hasDesertRam = false;
        }

        public override void PreUpdate()
        {
            if (_ramDashCooldown > 0)
                _ramDashCooldown--;

            if (_ramDashTimer > 0)
                _ramDashTimer--;
        }

        public override void PreUpdateMovement()
        {
            if (Player.whoAmI != Main.myPlayer)
                return;

            bool rightDown = Player.controlRight;
            bool leftDown = Player.controlLeft;

            if (_hasDesertRam && _ramDashTimer <= 0 && _ramDashCooldown <= 0)
            {
                if (rightDown && !_rightWasDown)
                    RegisterRamTap(1);

                if (leftDown && !_leftWasDown)
                    RegisterRamTap(-1);
            }

            _rightWasDown = rightDown;
            _leftWasDown = leftDown;

            if (_ramDashTimer > 0)
            {
                Player.velocity.X = _ramDashDirection * RamDashSpeed;
                Player.direction = _ramDashDirection;
                Player.noKnockback = true;
            }
        }

        private void RegisterRamTap(int direction)
        {
            ulong now = Main.GameUpdateCount;
            bool isSecondTap = _lastRamTapDirection == direction &&
                now - _lastRamTapTick <= DoubleTapWindow;

            _lastRamTapDirection = direction;
            _lastRamTapTick = now;

            if (isSecondTap)
                StartDesertRamDash(direction);
        }

        private void StartDesertRamDash(int direction)
        {
            if (_ramDashCooldown > 0 || _ramDashTimer > 0)
                return;

            _ramDashDirection = direction;
            _ramDashTimer = RamDashDuration;
            _ramDashCooldown = RamDashCooldown;

            Player.direction = direction;
            Player.velocity.X = direction * RamDashSpeed;
            Player.noKnockback = true;

            // The owner's client creates one synchronized hitbox for the duration of the dash.
            Projectile.NewProjectile(
                Player.GetSource_Misc("Hoverteble:DesertRamDash"),
                Player.MountedCenter,
                Vector2.Zero,
                ModContent.ProjectileType<DesertRamHitbox>(),
                48,
                8f,
                Player.whoAmI,
                direction
            );

            for (int i = 0; i < 14; i++)
            {
                Vector2 dustVelocity = new Vector2(-direction * Main.rand.NextFloat(1f, 4f), Main.rand.NextFloat(-2f, 2f));
                Dust.NewDust(Player.position, Player.width, Player.height, Terraria.ID.DustID.Sand,
                    dustVelocity.X, dustVelocity.Y, 80, default, 1.15f);
            }
        }

        // The dash is a guaranteed dodge only while its short movement window is active.
        public override bool FreeDodge(Player.HurtInfo info)
        {
            return _ramDashTimer > 0;
        }

        // Apply facing at the very end of the player update, not only on the swing-start frame.
        // This prevents walking backwards from turning the Copper Starblade away from the mouse.
        public override void PostUpdate()
        {
            if (Player.whoAmI != Main.myPlayer)
                return;

            if (Player.HeldItem.type != ModContent.ItemType<CopperStarblade>())
                return;

            float horizontalAim = Main.MouseWorld.X - Player.MountedCenter.X;
            if (Math.Abs(horizontalAim) > 3f)
                Player.direction = horizontalAim > 0f ? 1 : -1;
        }

        public override void UpdateDead()
        {
            _copperStarbladeCombo = 0;
            _lastCopperStarbladeSwing = 0;
            _ramDashTimer = 0;
            _ramDashCooldown = 0;
            _lastRamTapTick = 0;
            _lastRamTapDirection = 0;
            _rightWasDown = false;
            _leftWasDown = false;
        }
    }
}