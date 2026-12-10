using Hoverteble.Content.Bosses;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Hoverteble.Content.Items
{
    // Crafted desert idol used to summon the segmented Dune Devourer.
    public sealed class VoidSigil : ModItem
    {
        public override string Texture => $"Terraria/Images/Item_{ItemID.DesertFossil}";

        public override void SetDefaults()
        {
            Item.width = 24;
            Item.height = 24;
            Item.maxStack = 20;
            Item.rare = ItemRarityID.Orange;
            Item.value = Item.buyPrice(gold: 1);
            Item.useStyle = ItemUseStyleID.HoldUp;
            Item.useTime = 45;
            Item.useAnimation = 45;
            Item.UseSound = SoundID.Roar;
            Item.consumable = true;
            Item.noMelee = true;
        }

        public override bool CanUseItem(Player player)
        {
            return player.ZoneDesert && !NPC.AnyNPCs(ModContent.NPCType<VoidborneBoss>());
        }

        public override bool? UseItem(Player player)
        {
            if (!player.ZoneDesert)
                return false;

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                int bossIndex = NPC.NewNPC(
                    player.GetSource_ItemUse(Item),
                    (int)player.Center.X,
                    (int)(player.Center.Y - 450f),
                    ModContent.NPCType<VoidborneBoss>()
                );

                if (bossIndex >= 0 && bossIndex < Main.maxNPCs)
                    Main.npc[bossIndex].netUpdate = true;
            }

            return true;
        }

        public override void AddRecipes()
        {
            CreateRecipe()
                .AddIngredient(ItemID.AntlionMandible, 10)
                .AddIngredient(ItemID.SandBlock, 20)
                .AddIngredient(ItemID.DesertFossil, 5)
                .AddTile(TileID.Anvils)
                .Register();
        }
    }
}