using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;
using Hoverteble.Content.Projectiles;

namespace Hoverteble.Content.Bosses
{
    // A real segmented worm. Temporary art reuses vanilla Dune Splicer sprites.
    public sealed class VoidborneBoss : WormHead
    {
        private static readonly int[] PhaseOneDurations = { 112, 104, 100, 104, 112 };
        private static readonly int[] PhaseTwoDurations = { 112, 112, 118, 132 };

        private int _attackIndex;
        private int _attackTimer;
        private bool _phaseTwo;
        private Vector2 _dashVelocity;

        public override int BodyType => ModContent.NPCType<VoidborneBody>();
        public override int TailType => ModContent.NPCType<VoidborneTail>();

        public override string Texture => $"Terraria/Images/NPC_{NPCID.DuneSplicerHead}";

        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = Main.npcFrameCount[NPCID.DuneSplicerHead];
            NPCID.Sets.BossBestiaryPriority.Add(Type);
        }

        public override void SetDefaults()
        {
            NPC.CloneDefaults(NPCID.DuneSplicerHead);

            NPC.width = 64;
            NPC.height = 48;
            NPC.damage = 48;
            NPC.defense = 14;
            NPC.lifeMax = 24000;
            NPC.knockBackResist = 0f;
            NPC.value = Item.buyPrice(gold: 10);
            NPC.npcSlots = 10f;

            NPC.aiStyle = -1;
            NPC.boss = true;
            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.netAlways = true;
            NPC.lavaImmune = true;
            NPC.HitSound = SoundID.NPCHit13;
            NPC.DeathSound = SoundID.NPCDeath13;
            Music = MusicID.Boss1;
        }

        public override void Init()
        {
            MinSegmentLength = 18;
            MaxSegmentLength = 22;
            CommonWormInit(this);
        }

        internal static void CommonWormInit(Worm worm)
        {
            worm.MoveSpeed = 7.8f;
            worm.Acceleration = 0.085f;
        }

        public override void BossHeadSlot(ref int index)
        {
            // Keep a valid boss icon until the dedicated desert-worm icon is made.
            index = NPCID.Sets.BossHeadTextures[NPCID.EyeofCthulhu];
        }

        public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)
        {
            bestiaryEntry.Info.Add(BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.SurfaceDesert);
            bestiaryEntry.Info.Add(new FlavorTextBestiaryInfoElement(
                "A colossal burrowing predator that follows tremors beneath the desert. It erupts from the sand to overwhelm its prey."));
        }

        public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
        {
            NPC.lifeMax = (int)(NPC.lifeMax * balance * bossAdjustment);
        }

        public override void SendExtraAI(BinaryWriter writer)
        {
            writer.Write(_attackIndex);
            writer.Write(_attackTimer);
            writer.Write(_phaseTwo);
            writer.Write(_dashVelocity.X);
            writer.Write(_dashVelocity.Y);
        }

        public override void ReceiveExtraAI(BinaryReader reader)
        {
            _attackIndex = reader.ReadInt32();
            _attackTimer = reader.ReadInt32();
            _phaseTwo = reader.ReadBoolean();
            _dashVelocity.X = reader.ReadSingle();
            _dashVelocity.Y = reader.ReadSingle();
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

            // It becomes noticeably more aggressive outside the desert.
            bool enraged = !target.ZoneDesert;
            MoveSpeed = _phaseTwo ? 9.4f : 7.8f;
            Acceleration = _phaseTwo ? 0.115f : 0.085f;
            if (enraged)
            {
                MoveSpeed *= 1.35f;
                Acceleration *= 1.25f;
            }

            if (!_phaseTwo && NPC.life <= NPC.lifeMax / 2)
            {
                _phaseTwo = true;
                _attackIndex = 0;
                _attackTimer = 0;
                NPC.damage = 66;
                NPC.defense = 20;
                if (Main.netMode != NetmodeID.MultiplayerClient)
                    NPC.netUpdate = true;

                if (Main.netMode != NetmodeID.Server)
                    Main.NewText("The Dune Devourer tears through the desert floor!", new Color(218, 166, 88));
            }

            int attackCount = _phaseTwo ? 4 : 5;
            if (_attackIndex < 0 || _attackIndex >= attackCount)
                _attackIndex = 0;

            if (_phaseTwo)
                RunPhaseTwoAttack(_attackIndex, _attackTimer, target);
            else
                RunPhaseOneAttack(_attackIndex, _attackTimer, target);

            _attackTimer++;

            int duration = _phaseTwo
                ? PhaseTwoDurations[_attackIndex]
                : PhaseOneDurations[_attackIndex];

            if (_attackTimer >= duration)
            {
                _attackIndex = (_attackIndex + 1) % attackCount;
                _attackTimer = 0;
                if (Main.netMode != NetmodeID.MultiplayerClient)
                    NPC.netUpdate = true;
            }
        }

        private void RunPhaseOneAttack(int attack, int timer, Player target)
        {
            switch (attack)
            {
                // 1. Hunt: the worm pursues the player and spits a short spread of sand clumps.
                case 0:
                    if (timer == 28 || timer == 76)
                        SpawnSandFan(target, 5, 0.62f, 7.2f, 0);
                    break;

                // 2. Burrow Rush: telegraph, burst through the target's level, then spit sand upward.
                case 1:
                    if (timer == 24)
                        BeginDash(target, 16.5f);
                    if (timer >= 24 && timer <= 48)
                        NPC.velocity = _dashVelocity;
                    if (timer == 52)
                        SpawnSandFan(target, 7, 1.02f, 7.0f, 2);
                    break;

                // 3. Orbiting Shards: a ring of sand clumps circles the head before homing outward.
                case 2:
                    if (timer == 22)
                        SpawnOrbitingSand(6, 0f);
                    break;

                // 4. Sand Spit: an arcing fan with visible gaps between the individual clumps.
                case 3:
                    if (timer == 32)
                        SpawnSandFan(target, 7, 0.86f, 8.2f, 0);
                    if (timer == 70)
                        SpawnSandFan(target, 5, 0.55f, 7.4f, 2);
                    break;

                // 5. Sand Geysers: several short bursts erupt from separate ground positions.
                case 4:
                    if (timer == 28)
                        SpawnSandGeysers(target);
                    if (timer == 74)
                        SpawnSandGeysers(target);
                    break;
            }
        }

        private void RunPhaseTwoAttack(int attack, int timer, Player target)
        {
            switch (attack)
            {
                // 1. Double Burrow: two fast charges with a recovery gap.
                case 0:
                    if (timer == 18 || timer == 64)
                        BeginDash(target, 20f);
                    if ((timer >= 18 && timer <= 38) || (timer >= 64 && timer <= 84))
                        NPC.velocity = _dashVelocity;
                    if (timer == 42 || timer == 88)
                        SpawnSandFan(target, 7, 1.0f, 8.4f, 2);
                    break;

                // 2. Twin Orbits: two staggered rotating rings, released toward players.
                case 1:
                    if (timer == 16)
                        SpawnOrbitingSand(8, 0f);
                    if (timer == 48)
                        SpawnOrbitingSand(8, MathHelper.Pi / 8f);
                    break;

                // 3. Sandstorm: falling clumps sweep across the player's current area.
                case 2:
                    if (timer == 25 || timer == 72)
                        SpawnSandStorm(target);
                    break;

                // 4. Devourer Surge: a long rush followed by localized geysers and a final spit.
                case 3:
                    if (timer == 22)
                        BeginDash(target, 21.5f);
                    if (timer >= 22 && timer <= 50)
                        NPC.velocity = _dashVelocity;
                    if (timer == 64)
                        SpawnSandGeysers(target);
                    if (timer == 98)
                        SpawnSandFan(target, 9, 0.98f, 9.2f, 0);
                    break;
            }
        }

        private void BeginDash(Player target, float speed)
        {
            Vector2 predicted = target.Center + target.velocity * 8f;
            _dashVelocity = (predicted - NPC.Center).SafeNormalize(Vector2.UnitY) * speed;
            NPC.velocity = _dashVelocity;
            if (Main.netMode != NetmodeID.MultiplayerClient)
                NPC.netUpdate = true;
        }

        private void SpawnSandFan(Player target, int count, float spread, float speed, int mode)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            Vector2 aim = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitY);
            for (int i = 0; i < count; i++)
            {
                float t = count <= 1 ? 0.5f : i / (float)(count - 1);
                float angle = MathHelper.Lerp(-spread * 0.5f, spread * 0.5f, t);
                Vector2 velocity = aim.RotatedBy(angle) * speed;
                SpawnSandProjectile(NPC.Center, velocity, mode);
            }
        }

        private void SpawnOrbitingSand(int count, float startingAngle)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            for (int i = 0; i < count; i++)
            {
                float angle = startingAngle + MathHelper.TwoPi * i / count;
                SpawnSandProjectile(NPC.Center, Vector2.Zero, 1, NPC.whoAmI, angle);
            }
        }

        private void SpawnSandGeysers(Player target)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            for (int lane = -1; lane <= 1; lane++)
            {
                Vector2 origin = new Vector2(
                    target.Center.X + lane * 132f,
                    target.Bottom.Y + 34f
                );

                for (int piece = -1; piece <= 1; piece++)
                {
                    Vector2 velocity = new Vector2(piece * 1.8f, -10.5f - (piece == 0 ? 1.5f : 0f));
                    SpawnSandProjectile(origin + new Vector2(piece * 14f, 0f), velocity, 2);
                }
            }
        }

        private void SpawnSandStorm(Player target)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            const int count = 7;
            for (int i = 0; i < count; i++)
            {
                float offset = (i - (count - 1) * 0.5f) * 52f;
                Vector2 position = target.Center + new Vector2(offset, -300f - (i % 2) * 32f);
                Vector2 velocity = new Vector2(offset * 0.012f, 7.5f + (i % 3) * 0.45f);
                SpawnSandProjectile(position, velocity, 0);
            }
        }

        private void SpawnSandProjectile(
            Vector2 position,
            Vector2 velocity,
            int mode,
            float ai1 = 0f,
            float ai2 = 0f)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            int damage = NPC.GetAttackDamage_ForProjectiles(24, 32);
            int index = Projectile.NewProjectile(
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

            if (index >= 0 && index < Main.maxProjectiles)
                Main.projectile[index].netUpdate = true;
        }

        private void Despawn()
        {
            NPC.velocity.Y += 0.2f;
            if (NPC.timeLeft > 30)
                NPC.timeLeft = 30;
        }

        public override void ModifyNPCLoot(NPCLoot npcLoot)
        {
            npcLoot.Add(ItemDropRule.Common(ItemID.DesertFossil, 1, 35, 55));
            npcLoot.Add(ItemDropRule.Common(ItemID.AntlionMandible, 1, 5, 9));
            npcLoot.Add(ItemDropRule.Common(ItemID.LesserHealingPotion, 1, 5, 10));
        }

        public override void BossLoot(ref int potionType)
        {
            potionType = ItemID.GreaterHealingPotion;
        }
    }

    public sealed class VoidborneBody : WormBody
    {
        public override string Texture => $"Terraria/Images/NPC_{NPCID.DuneSplicerBody}";

        public override void SetStaticDefaults()
        {
            NPCID.Sets.NPCBestiaryDrawModifiers draw = new NPCID.Sets.NPCBestiaryDrawModifiers
            {
                Hide = true
            };
            NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, draw);
            NPCID.Sets.RespawnEnemyID[Type] = ModContent.NPCType<VoidborneBoss>();
        }

        public override void SetDefaults()
        {
            NPC.CloneDefaults(NPCID.DuneSplicerBody);
            NPC.aiStyle = -1;
            Banner = ModContent.NPCType<VoidborneBoss>();
        }

        public override void Init()
        {
            VoidborneBoss.CommonWormInit(this);
        }
    }

    public sealed class VoidborneTail : WormTail
    {
        public override string Texture => $"Terraria/Images/NPC_{NPCID.DuneSplicerTail}";

        public override void SetStaticDefaults()
        {
            NPCID.Sets.NPCBestiaryDrawModifiers draw = new NPCID.Sets.NPCBestiaryDrawModifiers
            {
                Hide = true
            };
            NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, draw);
            NPCID.Sets.RespawnEnemyID[Type] = ModContent.NPCType<VoidborneBoss>();
        }

        public override void SetDefaults()
        {
            NPC.CloneDefaults(NPCID.DuneSplicerTail);
            NPC.aiStyle = -1;
            Banner = ModContent.NPCType<VoidborneBoss>();
        }

        public override void Init()
        {
            VoidborneBoss.CommonWormInit(this);
        }
    }
}