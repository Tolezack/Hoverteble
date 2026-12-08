using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Terraria.ModLoader.Config;

namespace Hoverteble.Common.Configs
{
    public sealed class HovertebleConfig : ModConfig
    {
        public override ConfigScope Mode => ConfigScope.ServerSide;

        [Header("Difficulty")]

        [DefaultValue(1.15f)]
        [Range(0.5f, 5f)]
        [Label("Enemy damage multiplier")]
        [Tooltip("Multiplies damage dealt by hostile NPCs. A value of 1.0 keeps vanilla damage.")]
        public float EnemyDamageMultiplier = 1.15f;
    }
}
