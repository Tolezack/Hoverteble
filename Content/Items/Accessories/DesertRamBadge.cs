using Hoverteble.Common.Players;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Hoverteble.Content.Items.Accessories
{
    public sealed class DesertRamBadge : ModItem
    {
        public override string Texture => $"Terraria/Images/Item_{ItemID.AntlionMandible}";

        public override void SetDefaults()
        {
            Item.width = 26;
            Item.height = 26;
            Item.accessory = true;
            Item.rare = ItemRarityID.Orange;
            Item.value = Item.buyPrice(gold: 4);
        }

        public override void UpdateAccessory(Player player, bool hideVisual)
        {
            player.GetModPlayer<HoverteblePlayer>().EnableDesertRam();
        }

        public override void AddRecipes()
        {
            CreateRecipe()
                .AddIngredient(ItemID.HermesBoots)
                .AddIngredient(ItemID.AntlionMandible, 8)
                .AddIngredient(ItemID.DesertFossil, 15)
                .AddTile(TileID.TinkerersWorkbench)
                .Register();
        }
    }
}