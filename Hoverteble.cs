using Terraria;
using Terraria.ModLoader;

namespace Hoverteble
{
    public sealed class Hoverteble : Mod
    {
        public int BossHeadTextureSlot { get; private set; } = -1;

        public override void Load()
        {
            if (!Main.dedServ)
                BossHeadTextureSlot = AddBossHeadTexture("Hoverteble/Content/Bosses/VoidborneBoss_Head");

            Logger.Info("Hoverteble loaded.");
        }
    }
}
