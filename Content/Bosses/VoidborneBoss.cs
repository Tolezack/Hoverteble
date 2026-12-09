using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;
using Hoverteble.Content.Projectiles;

namespace Hoverteble.Content.Bosses
{
    // Temporary art: uses Terraria's vanilla Eye of Cthulhu sprite.
    public sealed class VoidborneBoss : ModNPC
    {
        private static readonly int[] PhaseOneDurations = { 90, 100, 105, 95, 100 };
        private static readonly int[] PhaseTwoDurations = { 105, 115, 115, 130 };

        public override string Texture => $"Terraria/Images/NPC_{NPCID.EyeofCthulhu}";

        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = Main.npcFrameCount[NPCID.EyeofCthulhu];
        }

        public override void SetDefaults()
        {
            NPC.CloneDefaults(NPCID.EyeofCthulhu);

            NPC.width = 110;
            NPC.height = 110;
            NPC.damage = 50;
            NPC.defense = 20;
            NPC.lifeMax = 20000;
            NPC.knockBackResist = 0f;
            NPC.value = Item.buyPrice(gold: 10);
            NPC.npcSlots = 10f;

            NPC.aiStyle = -1;
            NPC.boss = true;
            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.netAlways = true;
            NPC.lavaImmune = true;
            NPC.HitSound = SoundID.NPCHit1;
            NPC.DeathSound = SoundID.NPCDeath1;
            Music = MusicID.Boss1;
        }

        public override void BossHeadSlot(ref int index)
        {
            index = NPCID.Sets.BossHeadTextures[NPCID.EyeofCthulhu];
        }

        public override void FindFrame(int frameHeight)
        {
            int frameCount = Main.npcFrameCount[Type];
            if (frameCount <= 1)
            {
                NPC.frame.Y = 0;
                return;
            }

            int frame = (int)(Main.GameUpdateCount / 8UL % (ulong)frameCount);
            NPC.frame.Y = frame * frameHeight;
        }

        public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)
        {
            bestiaryEntry.Info.Add(BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.Surface);
            bestiaryEntry.Info.Add(new FlavorTextBestiaryInfoElement(
                "A forgotten presence that slips between the stars. Its void grows more violent as its shell breaks."));
        }

        public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
        {
            NPC.lifeMax = (int)(NPC.lifeMax * balance * bossAdjustment);
        }

        public override void AI()
        {
            NPC.TargetClosest(false);

            if (NPC.target < 0 || NPC.target >= Main.maxPlayers)
            {
                Despawn();
                return;
            }

            Player target = Main.player[NPC.target];
            if (!target.active || target.dead)
            {
                Despawn();
                return;
            }

            NPC.timeLeft = 600;
            NPC.direction = target.Center.X >= NPC.Center.X ? 1 : -1;
            NPC.spriteDirection = NPC.direction;

            bool phaseTwo = NPC.life <= NPC.lifeMax / 2;
            if (phaseTwo && NPC.ai[3] < 1f)
            {
                NPC.ai[3] = 1f;
                NPC.ai[0] = 0f;
                NPC.ai[1] = 0f;
                NPC.ai[2] = 0f;
                NPC.damage = 70;
                NPC.defense = 30;
                NPC.netUpdate = true;

                if (Main.netMode != NetmodeID.Server)
                    Main.NewText("The Voidborne tears open its true form!", new Color(190, 95, 255));
            }

            int attackCount = phaseTwo ? 4 : 5;
            int attackIndex = (int)NPC.ai[0];
            if (attackIndex < 0 || attackIndex >= attackCount)
                attackIndex = 0;

            int timer = (int)NPC.ai[1];

            if (phaseTwo)
                RunPhaseTwoAttack(attackIndex, timer, target);
            else
                RunPhaseOneAttack(attackIndex, timer, target);

            int duration = phaseTwo
                ? PhaseTwoDurations[attackIndex]
                : PhaseOneDurations[attackIndex];

            if (timer + 1 >= duration)
            {
                NPC.ai[0] = (attackIndex + 1) % attackCount;
                NPC.ai[1] = 0f;
                NPC.ai[2] = 0f;
                NPC.netUpdate = true;
            }
            else
            {
                NPC.ai[1] = timer + 1;
            }

            NPC.rotation = MathHelper.Clamp(NPC.velocity.X * 0.012f, -0.28f, 0.28f);
        }

        private void RunPhaseOneAttack(int attack, int timer, Player target)
        {
            switch (attack)
            {
                // 1. Shadow Dash
                case 0:
                    if (timer < 32 || timer > 58)
                        HoverAbove(target);
                    else if (timer == 32)
                        StartDash(target, 17f);
                    else
                        NPC.velocity *= 0.995f;
                    break;

                // 2. Void Orbs: three small homing volleys.
                case 1:
                    HoverAbove(target);
                    if (timer == 24 || timer == 50 || timer == 76)
                        SpawnFan(target, 5, 0.62f, 7.5f, 0);
                    break;

                // 3. Spiral Barrage: expanding rings of fast shots.
                case 2:
                    HoverAbove(target);
                    if (timer == 20 || timer == 48 || timer == 76)
                        SpawnRing(8, 8.5f, 1, timer * 0.035f);
                    break;

                // 4. Teleport Strike: appear beside the player, then dive.
                case 3:
                    if (timer < 30 || timer > 62)
                        HoverAbove(target);
                    if (timer == 30)
                    {
                        NPC.Center = target.Center + new Vector2(-target.direction * 300f, -175f);
                        NPC.velocity = Vector2.Zero;
                        NPC.netUpdate = true;
                    }
                    if (timer == 42)
                        StartDash(target, 19f);
                    if (timer > 42 && timer <= 62)
                        NPC.velocity *= 0.994f;
                    break;

                // 5. Void Wave: a wide, aimed fan.
                case 4:
                    HoverAbove(target);
                    if (timer == 30 || timer == 62)
                        SpawnFan(target, 9, 1.05f, 9.5f, 1);
                    break;
            }
        }

        private void RunPhaseTwoAttack(int attack, int timer, Player target)
        {
            switch (attack)
            {
                // 1. Dual Dash: two faster charges.
                case 0:
                    if ((timer < 22 || timer > 40) && (timer < 64 || timer > 82))
                        HoverAbove(target);
                    if (timer == 22 || timer == 64)
                        StartDash(target, 22f);
                    if ((timer > 22 && timer <= 40) || (timer > 64 && timer <= 82))
                        NPC.velocity *= 0.996f;
                    break;

                // 2. Orb Storm: repeated rings of homing projectiles.
                case 1:
                    HoverAbove(target);
                    if (timer == 18 || timer == 44 || timer == 70 || timer == 96)
                        SpawnRing(10, 7.2f, 0, timer * 0.045f);
                    break;

                // 3. Void Columns: falling pillars target several nearby lanes.
                case 2:
                    HoverAbove(target);
                    if (timer == 25 || timer == 65)
                        SpawnColumns(target);
                    break;

                // 4. Final Judgment: a radial blast followed by a focused barrage.
                case 3:
                    HoverAbove(target);
                    if (timer == 28)
                        SpawnRing(18, 10.5f, 1, 0.08f);
                    if (timer == 62)
                        SpawnFan(target, 13, 1.35f, 11f, 1);
                    if (timer == 94)
                        SpawnRing(14, 8f, 0, 0.2f);
                    break;
            }
        }

        private void HoverAbove(Player target)
        {
            Vector2 destination = target.Center + new Vector2(target.direction * 28f, -225f);
            Vector2 difference = destination - NPC.Center;
            Vector2 desiredVelocity = difference.SafeNormalize(Vector2.Zero) *
                MathHelper.Min(14f, difference.Length() * 0.075f);

            NPC.velocity = (NPC.velocity * 24f + desiredVelocity) / 25f;
        }

        private void StartDash(Player target, float speed)
        {
            Vector2 predictedPosition = target.Center + target.velocity * 10f;
            Vector2 direction = (predictedPosition - NPC.Center).SafeNormalize(Vector2.UnitY);
            NPC.velocity = direction * speed;
            NPC.netUpdate = true;
        }

        private void SpawnFan(Player target, int count, float spread, float speed, int projectileMode)
        {
            Vector2 aim = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitY);
            for (int i = 0; i < count; i++)
            {
                float progress = count <= 1 ? 0.5f : i / (float)(count - 1);
                float angle = MathHelper.Lerp(-spread * 0.5f, spread * 0.5f, progress);
                SpawnVoidProjectile(NPC.Center, aim.RotatedBy(angle) * speed, projectileMode);
            }
        }

        private void SpawnRing(int count, float speed, int projectileMode, float rotationOffset)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = MathHelper.TwoPi * i / count + rotationOffset;
                Vector2 velocity = new Vector2((float)System.Math.Cos(angle), (float)System.Math.Sin(angle)) * speed;
                SpawnVoidProjectile(NPC.Center, velocity, projectileMode);
            }
        }

        private void SpawnColumns(Player target)
        {
            for (int i = -2; i <= 2; i++)
            {
                Vector2 spawnPosition = new Vector2(
                    target.Center.X + i * 118f,
                    target.Center.Y - 470f
                );
                SpawnVoidProjectile(spawnPosition, new Vector2(0f, 17f), 2);
            }
        }

        private void SpawnVoidProjectile(Vector2 position, Vector2 velocity, int mode)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            int damage = NPC.GetAttackDamage_ForProjectiles(24, 34);
            int projectile = Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                position,
                velocity,
                ModContent.ProjectileType<VoidborneProjectile>(),
                damage,
                0f,
                Main.myPlayer,
                mode
            );

            if (projectile >= 0 && projectile < Main.maxProjectiles)
                Main.projectile[projectile].netUpdate = true;
        }

        private void Despawn()
        {
            NPC.velocity.Y -= 0.25f;
            if (NPC.timeLeft > 30)
                NPC.timeLeft = 30;
        }

        public override void ModifyNPCLoot(NPCLoot npcLoot)
        {
            int ore = WorldGen.crimson ? ItemID.CrimtaneOre : ItemID.DemoniteOre;
            npcLoot.Add(ItemDropRule.Common(ore, 1, 35, 55));
            npcLoot.Add(ItemDropRule.Common(ItemID.LesserHealingPotion, 1, 5, 10));
        }

        public override void BossLoot(ref int potionType)
        {
            potionType = ItemID.GreaterHealingPotion;
        }
    }
}
