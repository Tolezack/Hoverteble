using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;
using Hoverteble.Content.Projectiles;

namespace Hoverteble.Content.Bosses
{
    // Temporary art: reuses the vanilla Eye of Cthulhu sprite.
    public sealed class VoidborneBoss : ModNPC
    {
        private static readonly int[] PhaseOneDurations = { 82, 105, 112, 100, 95 };
        private static readonly int[] PhaseTwoDurations = { 105, 118, 112, 135 };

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
                // 1. Shadow Dash: pause, aim, then make one readable charge.
                case 0:
                    if (timer < 24)
                        HoverAbove(target);
                    else if (timer == 24)
                        StartDash(target, 16f);
                    else if (timer < 48)
                        NPC.velocity *= 0.992f;
                    else
                        HoverAbove(target);
                    break;

                // 2. Seeking Orbs: three aimed shots with space between them.
                case 1:
                    HoverAbove(target);
                    if (timer == 20 || timer == 52 || timer == 84)
                        SpawnFan(target, 3, 0.42f, 7.2f, 0);
                    break;

                // 3. Rotating Halo: orbs circle the boss, then fly toward the player.
                case 2:
                    HoverAbove(target);
                    if (timer == 18)
                        SpawnOrbitingRing(6, 88f, 0f);
                    break;

                // 4. Teleport Strike: appear above the target, signal, then dive.
                case 3:
                    if (timer < 26 || timer > 62)
                        HoverAbove(target);
                    if (timer == 26)
                    {
                        NPC.Center = target.Center + new Vector2(-target.direction * 230f, -230f);
                        NPC.velocity = Vector2.Zero;
                        NPC.netUpdate = true;
                    }
                    if (timer == 43)
                        StartDash(target, 18f);
                    if (timer > 43 && timer <= 62)
                        NPC.velocity *= 0.994f;
                    break;

                // 5. Shadow Sweep: a shallow, dodgeable volley across the arena.
                case 4:
                    HoverAbove(target);
                    if (timer == 25 || timer == 63)
                        SpawnFan(target, 5, 0.72f, 7.4f, 1);
                    break;
            }
        }

        private void RunPhaseTwoAttack(int attack, int timer, Player target)
        {
            switch (attack)
            {
                // 1. Dual Dash: two charges with a recovery window between them.
                case 0:
                    if (timer < 22 || (timer > 42 && timer < 64) || timer > 84)
                        HoverAbove(target);
                    if (timer == 22 || timer == 64)
                        StartDash(target, 21f);
                    if ((timer > 22 && timer <= 42) || (timer > 64 && timer <= 84))
                        NPC.velocity *= 0.994f;
                    break;

                // 2. Twin Halos: two rotating rings release in staggered waves.
                case 1:
                    HoverAbove(target);
                    if (timer == 15)
                        SpawnOrbitingRing(7, 94f, 0f);
                    if (timer == 38)
                        SpawnOrbitingRing(7, 132f, MathHelper.Pi / 7f);
                    break;

                // 3. Falling Shards: small projectiles fall in three marked lanes.
                case 2:
                    HoverAbove(target);
                    if (timer == 28 || timer == 72)
                        SpawnFallingShards(target);
                    break;

                // 4. Void Collapse: a large orbit closes in, releases, then a final aimed burst.
                case 3:
                    HoverAbove(target);
                    if (timer == 18)
                        SpawnOrbitingRing(10, 145f, MathHelper.Pi / 10f);
                    if (timer == 94)
                        SpawnFan(target, 7, 0.9f, 9.5f, 1);
                    break;
            }
        }

        private void HoverAbove(Player target)
        {
            Vector2 destination = target.Center + new Vector2(target.direction * 25f, -205f);
            Vector2 difference = destination - NPC.Center;
            Vector2 desiredVelocity = difference.SafeNormalize(Vector2.Zero) *
                MathHelper.Min(13f, difference.Length() * 0.075f);

            NPC.velocity = (NPC.velocity * 24f + desiredVelocity) / 25f;
        }

        private void StartDash(Player target, float speed)
        {
            Vector2 predictedPosition = target.Center + target.velocity * 8f;
            Vector2 direction = (predictedPosition - NPC.Center).SafeNormalize(Vector2.UnitY);
            NPC.velocity = direction * speed;
            NPC.netUpdate = true;
        }

        private void SpawnFan(Player target, int count, float spread, float speed, int projectileMode)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            Vector2 aim = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitY);
            for (int i = 0; i < count; i++)
            {
                float progress = count <= 1 ? 0.5f : i / (float)(count - 1);
                float angle = MathHelper.Lerp(-spread * 0.5f, spread * 0.5f, progress);
                SpawnVoidProjectile(NPC.Center, aim.RotatedBy(angle) * speed, projectileMode);
            }
        }

        private void SpawnOrbitingRing(int count, float radius, float startingAngle)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            for (int i = 0; i < count; i++)
            {
                float angle = startingAngle + MathHelper.TwoPi * i / count;
                SpawnVoidProjectile(NPC.Center, Vector2.Zero, 3, NPC.whoAmI, angle);
            }
        }

        private void SpawnFallingShards(Player target)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            // Three separated lanes, not a continuous beam or giant hitbox.
            for (int i = -1; i <= 1; i++)
            {
                Vector2 spawnPosition = new Vector2(
                    target.Center.X + i * 145f,
                    target.Center.Y - 310f
                );
                SpawnVoidProjectile(spawnPosition, new Vector2(0f, 10.5f), 2);
            }
        }

        private void SpawnVoidProjectile(
            Vector2 position,
            Vector2 velocity,
            int mode,
            float ai1 = 0f,
            float ai2 = 0f)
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
                mode,
                ai1,
                ai2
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
