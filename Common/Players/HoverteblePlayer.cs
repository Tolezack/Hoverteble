using System;
using Terraria;
using Terraria.ModLoader;
using Hoverteble.Content.Items.Weapons;

namespace Hoverteble.Common.Players
{
    public sealed class HoverteblePlayer : ModPlayer
    {
        private int _copperStarbladeCombo;
        private ulong _lastCopperStarbladeSwing;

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

        // Apply facing after vanilla movement has updated direction.
        // This prevents walking backwards from turning the player away from the aim.
        public override void PostUpdate()
        {
            if (Player.whoAmI != Main.myPlayer)
                return;

            if (Player.HeldItem.type != ModContent.ItemType<CopperStarblade>())
                return;

            if (Player.itemAnimation <= 0 && !Player.controlUseItem)
                return;

            float horizontalAim = Main.MouseWorld.X - Player.MountedCenter.X;
            if (Math.Abs(horizontalAim) > 3f)
                Player.direction = horizontalAim > 0f ? 1 : -1;
        }

        // UpdateDead is called while the player is dead.
        // Resetting here prevents a combo from carrying over after respawn.
        public override void UpdateDead()
        {
            _copperStarbladeCombo = 0;
            _lastCopperStarbladeSwing = 0;
        }
    }
}