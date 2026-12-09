using Hoverteble.Content.Bosses;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Hoverteble.Content.Items
{
    // Crafted boss summon. Its placeholder icon reuses the vanilla Suspicious Looking Eye.
    public sealed class VoidSigil : ModItem
    {
        public override string Texture => $"Terraria/Images/Item_{ItemID.SuspiciousLookingEye}";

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
            return !NPC.AnyNPCs(ModContent.NPCType<VoidborneBoss>());
        }

        public override bool? UseItem(Player player)
        {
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
                .AddIngredient(ItemID.Lens, 6)
                .AddIngredient(ItemID.FallenStar, 5)
                .AddIngredient(ItemID.DemoniteBar, 5)
                .AddTile(TileID.DemonAltar)
                .Register();

            CreateRecipe()
                .AddIngredient(ItemID.Lens, 6)
                .AddIngredient(ItemID.FallenStar, 5)
                .AddIngredient(ItemID.CrimtaneBar, 5)
                .AddTile(TileID.DemonAltar)
                .Register();
        }
    }
}
