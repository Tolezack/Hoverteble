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
    // Custom segmented worm compatible with tModLoader 1.4.4.
    // Temporary art reuses the vanilla Dune Splicer head/body/tail sprites.
    public sealed class VoidborneBoss : ModNPC
    {
        private const int SegmentCount = 30;
        private const float SegmentSpacingFactor = 0.33f;

        private static readonly int[] PhaseOneDurations = { 112, 104, 100, 104, 190 };
        private static readonly int[] PhaseTwoDurations = { 112, 112, 118, 190 };

        private int _attackIndex;
        private int _attackTimer;
        private bool _phaseTwo;
        private bool _segmentsSpawned;
        private Vector2 _dashVelocity;
        private float _geyserCenterX;
        private float _geyserGroundY;

        private float _burrowTargetX;

        public override string Texture => $"Terraria/Images/NPC_{NPCID.DuneSplicerHead}";

        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = Main.npcFrameCount[NPCID.DuneSplicerHead];
            NPCID.Sets.BossBestiaryPriority.Add(Type);
        }

        public override void SetDefaults()
        {
            NPC.CloneDefaults(NPCID.DuneSplicerHead);

            // A wider head and thicker hitbox keep the head aligned with enlarged segments.
            NPC.width = 86;
            NPC.height = 74;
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
            NPC.HitSound = SoundID.NPCHit1;
            NPC.DeathSound = SoundID.NPCDeath1;
            Music = MusicID.Boss1;
        }

        public override void BossHeadSlot(ref int index)
        {
            // Keep a valid boss icon until a dedicated desert-worm icon is made.
            index = NPCID.Sets.BossHeadTextures[NPCID.EyeofCthulhu];
        }

        public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)
        {
            bestiaryEntry.Info.Add(BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.Surface);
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
            writer.Write(_segmentsSpawned);
            writer.Write(_dashVelocity.X);
            writer.Write(_dashVelocity.Y);
            writer.Write(_geyserCenterX);
            writer.Write(_geyserGroundY);
        }

        public override void ReceiveExtraAI(BinaryReader reader)
        {
            _attackIndex = reader.ReadInt32();
            _attackTimer = reader.ReadInt32();
            _phaseTwo = reader.ReadBoolean();
            _segmentsSpawned = reader.ReadBoolean();
            _dashVelocity.X = reader.ReadSingle();
            _dashVelocity.Y = reader.ReadSingle();
            _geyserCenterX = reader.ReadSingle();
            _geyserGroundY = reader.ReadSingle();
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
            if (!target.active || target.dead || !target.ZoneDesert)
            {
                Despawn();
                return;
            }

            NPC.timeLeft = 600;

            if (!_segmentsSpawned && Main.netMode != NetmodeID.MultiplayerClient)
                SpawnSegments();

            float moveSpeed = _phaseTwo ? 9.4f : 7.8f;
            float acceleration = _phaseTwo ? 0.115f : 0.085f;

            // The head patrols a broad ellipse around the target instead of homing directly into them every second.
            MoveAroundPlayer(target, moveSpeed, acceleration);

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

            UpdateHeadOrientation(NPC.velocity);
        }

        private void SpawnSegments()
        {
            int previousSegment = NPC.whoAmI;
            int startSlot = NPC.whoAmI + 1;
            float distanceFromHead = 0f;

            for (int i = 0; i < SegmentCount; i++)
            {
                bool isTail = i == SegmentCount - 1;
                int segmentType = isTail
                    ? ModContent.NPCType<VoidborneTail>()
                    : ModContent.NPCType<VoidborneBody>();

                int segmentIndex = NPC.NewNPC(
                    NPC.GetSource_FromAI(),
                    (int)NPC.Center.X,
                    (int)NPC.Center.Y,
                    segmentType,
                    startSlot,
                    previousSegment,
                    NPC.whoAmI,
                    i
                );

                if (segmentIndex < 0 || segmentIndex >= Main.maxNPCs)
                    break;

                NPC segment = Main.npc[segmentIndex];
                NPC previous = Main.npc[previousSegment];
                distanceFromHead += (segment.width + previous.width) * SegmentSpacingFactor;
                segment.Center = NPC.Center - new Vector2(distanceFromHead, 0f);
                segment.realLife = NPC.whoAmI;
                segment.netUpdate = true;

                previousSegment = segmentIndex;
                startSlot = segmentIndex + 1;
            }

            _segmentsSpawned = true;
            NPC.netUpdate = true;
        }

        private void UpdateHeadOrientation(Vector2 movement)
        {
            if (movement.LengthSquared() < 0.05f)
                return;

            NPC.direction = movement.X >= 0f ? 1 : -1;
            NPC.spriteDirection = NPC.direction;
            NPC.rotation = movement.ToRotation() + MathHelper.PiOver2;
        }

        private void FinishFinalSequence()
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            // Remove immunity only for the scripted finishing strike.
            NPC.dontTakeDamage = false;
            NPC.life = 1;

            NPC.HitInfo finishingHit = new NPC.HitInfo
            {
                Damage = 1,
                Knockback = 0f,
                HitDirection = NPC.direction,
                DamageType = DamageClass.Generic,
                InstantKill = true,
                HideCombatText = true
            };

            NPC.StrikeNPC(finishingHit, false, true);
            NetMessage.SendData(MessageID.SyncNPC, number: NPC.whoAmI);
        }

        private void MoveAroundPlayer(Player target, float speed, float acceleration)
        {
            float direction = (NPC.whoAmI & 1) == 0 ? 1f : -1f;
            float angle = Main.GameUpdateCount * 0.0085f * direction + NPC.whoAmI * 0.37f;
            Vector2 destination = target.Center + new Vector2(
                (float)System.Math.Cos(angle) * 340f,
                (float)System.Math.Sin(angle) * 190f
            );

            MoveTowardPoint(destination, speed, acceleration);
        }

        private void CirclePlayer(Player target, int timer)
        {
            float direction = (NPC.whoAmI & 1) == 0 ? 1f : -1f;
            float angle = timer * 0.072f * direction + NPC.whoAmI * 0.21f;
            Vector2 destination = target.Center + new Vector2(
                (float)System.Math.Cos(angle) * 255f,
                (float)System.Math.Sin(angle) * 145f
            );

            MoveTowardPoint(destination, 10.5f, 0.16f);
        }

        private void MoveTowardPoint(Vector2 destination, float speed, float acceleration)
        {
            Vector2 offset = destination - NPC.Center;
            float desiredSpeed = MathHelper.Min(speed, MathHelper.Max(3f, offset.Length() * 0.045f));
            Vector2 desiredVelocity = offset.SafeNormalize(Vector2.UnitY) * desiredSpeed;
            NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVelocity, acceleration);
        }

        private void RunPhaseOneAttack(int attack, int timer, Player target)
        {
            switch (attack)
            {
                // 1. Hunt: pursue the player and spit a short spread of sand clumps.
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

                // 4. Sand Spit: an arcing fan with visible gaps between individual clumps.
                case 3:
                    if (timer == 32)
                        SpawnSandFan(target, 7, 0.86f, 8.2f, 0);
                    if (timer == 70)
                        SpawnSandFan(target, 5, 0.55f, 7.4f, 2);
                    break;

                // 5. Burrow and Sand Rain: dive below the player, emerge, then rain sand.
                case 4:
                    RunBurrowSandRain(target, timer);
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

                // 4. Deep Burrow and heavier Sand Rain.
                case 3:
                    RunBurrowSandRain(target, timer);
                    break;
            }
        }

        private void RunBurrowSandRain(Player target, int timer)
        {
            // The worm sinks below the arena, moves under the player, then bursts upward.
            if (timer == 0)
            {
                _burrowTargetX = target.Center.X;
                NPC.netUpdate = true;
            }

            if (timer < 34)
            {
                Vector2 underground = new Vector2(_burrowTargetX, target.Center.Y + 350f);
                MoveTowardPoint(underground, 17f, 0.24f);
                return;
            }

            if (timer < 65)
            {
                Vector2 undergroundPass = new Vector2(target.Center.X, target.Center.Y + 350f);
                MoveTowardPoint(undergroundPass, 15f, 0.20f);
                return;
            }

            if (timer < 101)
            {
                Vector2 emergePoint = new Vector2(target.Center.X, target.Center.Y - 155f);
                MoveTowardPoint(emergePoint, 19f, 0.25f);
                return;
            }

            if (timer < 161)
            {
                Vector2 rainPosition = new Vector2(target.Center.X, target.Center.Y - 175f);
                MoveTowardPoint(rainPosition, 11f, 0.12f);

                // Repeated volleys create a sustained rain instead of a single burst.
                if ((timer - 101) % 10 == 0)
                    SpawnSandRain(target, _phaseTwo ? 7 : 5);
                return;
            }

            MoveAroundPlayer(target, _phaseTwo ? 10f : 8f, 0.14f);
        }

        private void SpawnSandRain(Player target, int count)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            for (int i = 0; i < count; i++)
            {
                float xOffset = Main.rand.NextFloat(-310f, 310f);
                float height = Main.rand.NextFloat(360f, 520f);
                Vector2 spawnPosition = new Vector2(
                    target.Center.X + xOffset,
                    target.Center.Y - height
                );

                Vector2 velocity = new Vector2(
                    Main.rand.NextFloat(-1.8f, 1.8f),
                    Main.rand.NextFloat(7.2f, 10.2f)
                );

                SpawnSandProjectile(spawnPosition, velocity, 0);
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
                SpawnSandProjectile(NPC.Center, aim.RotatedBy(angle) * speed, mode);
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

        private void MarkSandGeyserLanes(Player target)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            // Capture four lanes around the player's current position.
            // They are deliberately spaced apart and never track the player after being marked.
            _geyserCenterX = target.Center.X;
            _geyserGroundY = target.Bottom.Y + 12f;

            for (int lane = 0; lane < 4; lane++)
            {
                float x = _geyserCenterX + (lane - 1.5f) * 160f;
                SpawnSandWarningMarker(new Vector2(x, _geyserGroundY));
            }

            NPC.netUpdate = true;
        }

        private void EruptMarkedSandGeysers()
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            // One eruption only. The warning circles have been visible for about a second.
            for (int lane = 0; lane < 4; lane++)
            {
                float x = _geyserCenterX + (lane - 1.5f) * 160f;
                Vector2 origin = new Vector2(x, _geyserGroundY + 18f);

                for (int piece = -1; piece <= 1; piece++)
                {
                    Vector2 velocity = new Vector2(piece * 2.1f, piece == 0 ? -12.2f : -10.4f);
                    SpawnSandProjectile(origin + new Vector2(piece * 13f, 0f), velocity, 2);
                }
            }
        }

        private void SpawnSandWarningMarker(Vector2 position)
        {
            int index = Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                position,
                Vector2.Zero,
                ModContent.ProjectileType<SandAttackMarker>(),
                0,
                0f,
                Main.myPlayer
            );

            if (index >= 0 && index < Main.maxProjectiles)
                Main.projectile[index].netUpdate = true;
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

        public override void OnKill()
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            int bodyType = ModContent.NPCType<VoidborneBody>();
            int tailType = ModContent.NPCType<VoidborneTail>();

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC segment = Main.npc[i];
                if (!segment.active || (int)segment.ai[1] != NPC.whoAmI)
                    continue;

                if (segment.type != bodyType && segment.type != tailType)
                    continue;

                segment.active = false;
                NetMessage.SendData(MessageID.SyncNPC, number: i);
            }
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

    public abstract class VoidborneWormSegment : ModNPC
    {
        protected abstract int VanillaNpcType { get; }

        public override string Texture => $"Terraria/Images/NPC_{VanillaNpcType}";

        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = Main.npcFrameCount[VanillaNpcType];

            NPCID.Sets.NPCBestiaryDrawModifiers draw = new NPCID.Sets.NPCBestiaryDrawModifiers
            {
                Hide = true
            };
            NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, draw);
            NPCID.Sets.RespawnEnemyID[Type] = ModContent.NPCType<VoidborneBoss>();
        }

        public override void SetDefaults()
        {
            NPC.CloneDefaults(VanillaNpcType);

            // Increase the worm's visual/body thickness while keeping a compact collision box.
            NPC.width = VanillaNpcType == NPCID.DuneSplicerTail ? 58 : 54;
            NPC.height = VanillaNpcType == NPCID.DuneSplicerTail ? 48 : 44;

            NPC.aiStyle = -1;
            NPC.boss = false;
            NPC.dontTakeDamage = true;
            NPC.chaseable = false;
            NPC.lifeMax = 1;
            NPC.damage = 30;
            NPC.defense = 0;
            NPC.npcSlots = 0f;
            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.netAlways = true;
            Banner = ModContent.NPCType<VoidborneBoss>();
        }

        public override void AI()
        {
            int leaderIndex = (int)NPC.ai[0];
            int headIndex = (int)NPC.ai[1];

            if (leaderIndex < 0 || leaderIndex >= Main.maxNPCs ||
                headIndex < 0 || headIndex >= Main.maxNPCs)
            {
                RemoveSegment();
                return;
            }

            NPC leader = Main.npc[leaderIndex];
            NPC head = Main.npc[headIndex];

            if (!leader.active || !head.active || head.type != ModContent.NPCType<VoidborneBoss>())
            {
                RemoveSegment();
                return;
            }

            NPC.timeLeft = 600;
            NPC.target = head.target;

            NPC.damage = 30;

            Vector2 toLeader = leader.Center - NPC.Center;
            Vector2 direction = toLeader.SafeNormalize(Vector2.UnitX);
            float spacing = (NPC.width + leader.width) * 0.33f;

            NPC.Center = leader.Center - direction * spacing;
            NPC.velocity = Vector2.Zero;
            NPC.rotation = direction.ToRotation() + MathHelper.PiOver2;
            NPC.direction = direction.X >= 0f ? 1 : -1;
            NPC.spriteDirection = NPC.direction;
        }

        private void RemoveSegment()
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                NPC.active = false;
                NetMessage.SendData(MessageID.SyncNPC, number: NPC.whoAmI);
            }
        }
    }

    public sealed class VoidborneBody : VoidborneWormSegment
    {
        protected override int VanillaNpcType => NPCID.DuneSplicerBody;
    }

    public sealed class VoidborneTail : VoidborneWormSegment
    {
        protected override int VanillaNpcType => NPCID.DuneSplicerTail;
    }
}