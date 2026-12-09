using System.ComponentModel;
using Terraria.ModLoader.Config;

namespace Hoverteble.Common.Configs
{
    public sealed class HovertebleConfig : ModConfig
    {
        public override ConfigScope Mode => ConfigScope.ServerSide;

        [Header("Difficulty")]

        [DefaultValue(1.15f)]
        [Range(0.5f, 5f)]
        [LabelKey("$Mods.Hoverteble.Configs.HovertebleConfig.EnemyDamageMultiplier.Label")]
        [TooltipKey("$Mods.Hoverteble.Configs.HovertebleConfig.EnemyDamageMultiplier.Tooltip")]
        public float EnemyDamageMultiplier = 1.15f;
    }
}