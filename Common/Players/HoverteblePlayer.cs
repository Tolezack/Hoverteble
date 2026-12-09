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

        public override void OnDeath()
        {
            _copperStarbladeCombo = 0;
            _lastCopperStarbladeSwing = 0;
        }
    }
}
