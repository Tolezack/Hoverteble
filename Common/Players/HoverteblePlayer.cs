using Terraria;
using Terraria.ModLoader;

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

        // UpdateDead is called while the player is dead.
        // Resetting here prevents a combo from carrying over after respawn.
        public override void UpdateDead()
        {
            _copperStarbladeCombo = 0;
            _lastCopperStarbladeSwing = 0;
        }
    }
}