using Hoverteble.Common.Configs;
using Hoverteble.Common.Systems;
using Terraria;
using Terraria.ModLoader;

namespace Hoverteble.Common.Globals
{
    public sealed class HovertebleGlobalNPC : GlobalNPC
    {
        public override void ModifyHitPlayer(NPC npc, Player target, ref Player.HurtModifiers modifiers)
        {
            float multiplier = ModContent.GetInstance<HovertebleConfig>().EnemyDamageMultiplier;
            modifiers.SourceDamage *= multiplier;
        }

        public override void OnKill(NPC npc)
        {
            if (Main.netMode == Terraria.ID.NetmodeID.MultiplayerClient)
                return;

            ModContent.GetInstance<BossProgressionSystem>().RegisterDefeat(npc);
        }
    }
}
