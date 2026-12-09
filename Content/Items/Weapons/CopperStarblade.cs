using System;
using Hoverteble.Common.Players;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.DataStructures;
using Hoverteble.Content.Projectiles;
using Terraria.ModLoader;

namespace Hoverteble.Content.Items.Weapons
{
    // Uses Terraria's vanilla Copper Shortsword texture.
    public sealed class CopperStarblade : ModItem
    {
        public override string Texture => "Terraria/Images/Item_3507";

        public override void SetDefaults()
        {
            Item.width = 28;
            Item.height = 28;
            Item.damage = 18;
            Item.knockBack = 4.5f;
            Item.DamageType = DamageClass.Melee;

            Item.useStyle = ItemUseStyleID.Swing;
            Item.useTime = 18;
            Item.useAnimation = 18;
            Item.autoReuse = true;
            Item.useTurn = true;
            Item.UseSound = SoundID.Item1;

            Item.value = Item.buyPrice(silver: 50);
            Item.rare = ItemRarityID.Blue;
        }

        public override bool? UseItem(Player player)
        {
            // Combo input and mouse aiming are handled by the owning client.
            if (player.whoAmI != Main.myPlayer)
                return true;

            bool releaseStars = player.GetModPlayer<HoverteblePlayer>()
                .AdvanceCopperStarbladeCombo();

            SpawnSlash(player);

            if (releaseStars)
                FireStars(player);

            return true;
        }

        private void SpawnSlash(Player player)
        {
            int direction = player.direction == 0 ? 1 : player.direction;
            Projectile.NewProjectile(
                player.GetSource_ItemUse(Item),
                player.MountedCenter,
                Vector2.Zero,
                ModContent.ProjectileType<CopperStarbladeSlash>(),
                0,
                0f,
                player.whoAmI,
                direction,
                player.GetModPlayer<HoverteblePlayer>().SlashVariant
            );
        }

        private void FireStars(Player player)
        {
            Vector2 origin = player.MountedCenter;
            Vector2 aim = Main.MouseWorld - origin;

            if (aim.LengthSquared() < 0.001f)
                aim = Vector2.UnitX * player.direction;

            aim.Normalize();

            // The fourth swing releases a three-star fan.
            for (int i = -1; i <= 1; i++)
            {
                Vector2 velocity = aim.RotatedBy(MathHelper.ToRadians(i * 12f)) * 10f;
                Projectile.NewProjectile(
                    player.GetSource_ItemUse(Item),
                    origin,
                    velocity,
                    ProjectileID.Starfury,
                    (int)(Item.damage * 1.35f),
                    Item.knockBack,
                    player.whoAmI
                );
            }
        }

        public override void AddRecipes()
        {
            CreateRecipe()
                .AddIngredient(ItemID.CopperShortsword)
                .AddIngredient(ItemID.FallenStar, 5)
                .AddTile(TileID.Anvils)
                .Register();
        }
    }
}
