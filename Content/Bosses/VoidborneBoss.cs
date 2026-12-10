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
        // Segment spacing intentionally overlaps the vanilla sprites slightly,
        // preventing transparent margins from creating visible gaps in the worm.
        private const float SegmentSpacingFactor = 0.35f;

        private const int BurrowLungeDuration = 360;
        private const int PhaseTwoBurrowLungeDuration = 320;
        private const int BurrowAttackDuration = 330;

        private static readonly int[] PhaseOneDurations = { 150, BurrowLungeDuration, 150, 150, BurrowAttackDuration };
        private static readonly int[] PhaseTwoDurations = { PhaseTwoBurrowLungeDuration, 150, 180, BurrowAttackDuration };

        private int _attackIndex;
        private int _attackTimer;
        private bool _phaseTwo;
        private bool _segmentsSpawned;
        private bool _nuisancesSpawned;
        private bool _isBurrowed;
        private bool _isEnraged;
        private float _burrowTargetX;
        private float _burrowTargetY;

        public bool IsBurrowed => _isBurrowed;
        public bool IsEnraged => _isEnraged;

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
            writer.Write(_nuisancesSpawned);
            writer.Write(_isBurrowed);
            writer.Write(_isEnraged);
            writer.Write(_burrowTargetX);
            writer.Write(_burrowTargetY);
        }

        public override void ReceiveExtraAI(BinaryReader reader)
        {
            _attackIndex = reader.ReadInt32();
            _attackTimer = reader.ReadInt32();
            _phaseTwo = reader.ReadBoolean();
            _segmentsSpawned = reader.ReadBoolean();
            _nuisancesSpawned = reader.ReadBoolean();
            _isBurrowed = reader.ReadBoolean();
            _isEnraged = reader.ReadBoolean();
            _burrowTargetX = reader.ReadSingle();
            _burrowTargetY = reader.ReadSingle();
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
            _isEnraged = !target.ZoneDesert;

            NPC.alpha = _isBurrowed ? 255 : 0;

            if (!_segmentsSpawned && Main.netMode != NetmodeID.MultiplayerClient)
                SpawnSegments();

            float moveSpeed = _phaseTwo ? 9.4f : 7.8f;
            float acceleration = _phaseTwo ? 0.115f : 0.085f;

            NPC.damage = _isBurrowed ? 0 : CurrentHeadContactDamage;
            if (_isEnraged)
            {
                moveSpeed *= 1.60f;
                acceleration *= 1.55f;
            }

            // The head patrols a broad ellipse around the target outside its special attacks.
            MoveAroundPlayer(target, moveSpeed, acceleration);

            if (!_nuisancesSpawned && NPC.life <= NPC.lifeMax / 2 &&
                Main.netMode != NetmodeID.MultiplayerClient)
            {
                SpawnDesertNuisances();
            }

            if (!_phaseTwo && NPC.life <= NPC.lifeMax / 2)
            {
                _phaseTwo = true;
                _attackIndex = 0;
                _attackTimer = 0;
                NPC.damage = _isEnraged ? 80 : 66;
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

            UpdateHeadOrientation(GetCurrentForward());
        }

        private Vector2 GetCurrentForward()
        {
            if (NPC.velocity.LengthSquared() > 0.05f)
                return NPC.velocity.SafeNormalize(Vector2.UnitX);

            return NPC.direction >= 0 ? Vector2.UnitX : -Vector2.UnitX;
        }

        private void SpawnSegments()
        {
            int previousSegment = NPC.whoAmI;
            int startSlot = NPC.whoAmI + 1;
            NPC previous = NPC;
            Vector2 forward = GetCurrentForward();

            for (int i = 0; i < SegmentCount; i++)
            {
                bool isTail = i == SegmentCount - 1;
                int segmentType = isTail
                    ? ModContent.NPCType<VoidborneTail>()
                    : ModContent.NPCType<VoidborneBody>();

                int segmentIndex = NPC.NewNPC(
                    NPC.GetSource_FromAI(),
                    (int)previous.Center.X,
                    (int)previous.Center.Y,
                    segmentType,
                    startSlot,
                    previousSegment,
                    NPC.whoAmI,
                    i
                );

                if (segmentIndex < 0 || segmentIndex >= Main.maxNPCs)
                    break;

                NPC segment = Main.npc[segmentIndex];
                float spacing = (previous.width + segment.width) * SegmentSpacingFactor;
                segment.Center = previous.Center - forward * spacing;
                segment.realLife = NPC.whoAmI;
                segment.netUpdate = true;

                previous = segment;
                previousSegment = segmentIndex;
                startSlot = segmentIndex + 1;
            }

            _segmentsSpawned = true;
            NPC.netUpdate = true;
        }

        private int CurrentHeadContactDamage => (_phaseTwo ? 66 : 48) + (_isEnraged ? 14 : 0);

        private void SetBurrowed(bool burrowed)
        {
            _isBurrowed = burrowed;
            NPC.alpha = burrowed ? 255 : 0;
            NPC.damage = burrowed ? 0 : CurrentHeadContactDamage;
        }

        private void UpdateHeadOrientation(Vector2 movement)
        {
            if (movement.LengthSquared() < 0.05f)
                return;

            NPC.direction = movement.X >= 0f ? 1 : -1;
            NPC.spriteDirection = NPC.direction;
            NPC.rotation = movement.ToRotation() + MathHelper.PiOver2;
        }

        public override void OnHitPlayer(Player target, Player.HurtInfo hurtInfo)
        {
            target.AddBuff(BuffID.Bleeding, _isEnraged ? 360 : 300);
        }

        private void MoveAroundPlayer(Player target, float speed, float acceleration)
        {
            float direction = (NPC.whoAmI & 1) == 0 ? 1f : -1f;
            float angle = Main.GameUpdateCount * 0.0085f * direction + NPC.whoAmI * 0.37f;
            Vector2 destination = target.Center + new Vector2(
                (float)System.Math.Cos(angle) * 280f,
                (float)System.Math.Sin(angle) * 150f
            );

            MoveTowardPoint(destination, speed, acceleration);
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

                // 2. Burrow below the player, then lunge in a high arc.
                case 1:
                    RunBurrowLunge(target, timer);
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
                // 1. Faster burrow-lunge cycle in the second phase.
                case 0:
                    RunBurrowLunge(target, timer);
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
            // Spend longer beneath the desert before surfacing for the sand barrage.
            if (timer == 0)
            {
                _burrowTargetX = target.Center.X;
                SetBurrowed(true);
                NPC.netUpdate = true;
            }

            // Dive well below the ground.
            if (timer < 150)
            {
                SetBurrowed(true);
            }

            if (timer < 55)
            {
                Vector2 underground = new Vector2(_burrowTargetX, target.Center.Y + 430f);
                MoveTowardPoint(underground, 17f, 0.24f);
                return;
            }

            // Travel below the player and remain buried for a while.
            if (timer < 150)
            {
                Vector2 undergroundPass = new Vector2(target.Center.X, target.Center.Y + 430f);
                MoveTowardPoint(undergroundPass, 14.5f, 0.18f);
                return;
            }

            // Burst out of the sand before launching the projectiles.
            if (timer < 205)
            {
                SetBurrowed(false);
                Vector2 emergePoint = new Vector2(target.Center.X, target.Center.Y - 175f);
                MoveTowardPoint(emergePoint, 19f, 0.25f);
                return;
            }

            if (timer < 285)
            {
                Vector2 rainPosition = new Vector2(target.Center.X, target.Center.Y - 175f);
                MoveTowardPoint(rainPosition, 10f, 0.12f);

                // Every volley visibly launches from the worm, arcs upward, then falls.
                if ((timer - 205) % 10 == 0)
                    SpawnSandRain(_phaseTwo ? 7 : 5);
                return;
            }

            SetBurrowed(false);
            MoveAroundPlayer(target, _phaseTwo ? 10f : 8f, _isEnraged ? 0.20f : 0.14f);
        }

        private void SpawnSandRain(int count)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            for (int i = 0; i < count; i++)
            {
                float t = count <= 1 ? 0.5f : i / (float)(count - 1);
                float horizontalSpeed = MathHelper.Lerp(-3.4f, 3.4f, t)
                    + Main.rand.NextFloat(-0.45f, 0.45f);
                float launchSpeed = Main.rand.NextFloat(14.3f, 16.0f);

                Vector2 spawnPosition = NPC.Center + new Vector2(
                    Main.rand.NextFloat(-24f, 24f),
                    Main.rand.NextFloat(-12f, 12f)
                );

                Vector2 launchVelocity = new Vector2(horizontalSpeed, -launchSpeed);
                SpawnSandProjectile(spawnPosition, launchVelocity, 0);
            }
        }

        private void RunBurrowLunge(Player target, int timer)
        {
            if (timer == 0)
            {
                _burrowTargetX = target.Center.X;
                _burrowTargetY = target.Center.Y;
                SetBurrowed(true);
                NPC.netUpdate = true;
            }

            float enrageMultiplier = _isEnraged ? 1.25f : 1f;

            // Sink under the player, leaving time for the player to react.
            if (timer < 70)
            {
                SetBurrowed(true);
                Vector2 divePoint = new Vector2(_burrowTargetX - 150f, _burrowTargetY + 320f);
                MoveTowardPoint(divePoint, 15f * enrageMultiplier, 0.20f);

                if (timer == 48)
                    SpawnSandFan(target, 5, 0.95f, 7.0f, 0);

                return;
            }

            // Move under the arena to the opposite side before emerging.
            if (timer < 110)
            {
                SetBurrowed(true);
                Vector2 launchPoint = new Vector2(_burrowTargetX - 420f, _burrowTargetY + 210f);
                MoveTowardPoint(launchPoint, 17f * enrageMultiplier, 0.22f);
                return;
            }

            // Emerge in a readable arc that crosses above the player.
            if (timer < 210)
            {
                SetBurrowed(false);

                float progress = (timer - 110f) / 100f;
                float x = MathHelper.Lerp(_burrowTargetX - 420f, _burrowTargetX + 420f, progress);
                float y = _burrowTargetY + 210f -
                    (float)System.Math.Sin(progress * MathHelper.Pi) * 500f;

                Vector2 nextCenter = new Vector2(x, y);
                Vector2 desiredVelocity = nextCenter - NPC.Center;
                float maxSpeed = (_phaseTwo ? 18f : 16f) * enrageMultiplier;
                if (desiredVelocity.Length() > maxSpeed)
                    desiredVelocity = desiredVelocity.SafeNormalize(Vector2.UnitX) * maxSpeed;

                // Avoid instantly snapping the head's velocity at the start/end of the arc.
                NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVelocity, 0.68f);

                if (timer == 135 || timer == 180)
                    SpawnSandFan(target, _phaseTwo ? 7 : 5, 1.0f, _phaseTwo ? 8.2f : 7.4f, 0);

                if (timer == 160)
                    SpawnSandBlastSpread(_phaseTwo ? 16 : 12, _phaseTwo ? 9.2f : 8.0f);

                return;
            }

            // Dive back beneath the sand after the pass.
            if (timer < 240)
            {
                SetBurrowed(true);
                Vector2 exitPoint = new Vector2(_burrowTargetX + 180f, _burrowTargetY + 320f);
                MoveTowardPoint(exitPoint, 14f * enrageMultiplier, 0.20f);
                return;
            }

            SetBurrowed(false);
            float speed = _phaseTwo ? 10f : 8.5f;
            if (_isEnraged)
                speed *= 1.35f;

            MoveAroundPlayer(target, speed, _isEnraged ? 0.18f : 0.12f);
        }

        private void SpawnSandBlastSpread(int count, float speed)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            for (int i = 0; i < count; i++)
            {
                float t = count <= 1 ? 0.5f : i / (float)(count - 1);
                float angle = MathHelper.Lerp(MathHelper.Pi, MathHelper.TwoPi, t);
                Vector2 velocity = angle.ToRotationVector2() * speed;
                SpawnSandProjectile(NPC.Center, velocity, 0);
            }
        }

        private void SpawnDesertNuisances()
        {
            if (Main.netMode == NetmodeID.MultiplayerClient || _nuisancesSpawned)
                return;

            _nuisancesSpawned = true;

            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                int index = NPC.NewNPC(
                    NPC.GetSource_FromAI(),
                    (int)(NPC.Center.X + side * 180f),
                    (int)NPC.Center.Y,
                    ModContent.NPCType<DesertNuisance>()
                );

                if (index < 0 || index >= Main.maxNPCs)
                    continue;

                NPC nuisance = Main.npc[index];
                nuisance.ai[0] = NPC.target;
                nuisance.ai[1] = i; // 0 = adult, 1 = young.
                nuisance.ai[2] = NPC.whoAmI;
                nuisance.netUpdate = true;
            }

            NPC.netUpdate = true;
            if (Main.netMode != NetmodeID.Server)
                Main.NewText("The Dune Devourer calls its desert nuisances!", new Color(218, 166, 88));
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

        private void SpawnSandStorm(Player target)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            // The second attack uses the same physical motion: sand leaves the head,
            // rises in a fan and then falls back over the arena under gravity.
            const int count = 7;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)(count - 1);
                float horizontalSpeed = MathHelper.Lerp(-4.2f, 4.2f, t)
                    + Main.rand.NextFloat(-0.35f, 0.35f);
                float launchSpeed = Main.rand.NextFloat(14.2f, 15.8f);

                Vector2 position = NPC.Center + new Vector2(
                    Main.rand.NextFloat(-20f, 20f),
                    Main.rand.NextFloat(-10f, 10f)
                );
                Vector2 velocity = new Vector2(horizontalSpeed, -launchSpeed);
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
            int nuisanceType = ModContent.NPCType<DesertNuisance>();

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC part = Main.npc[i];
                if (!part.active)
                    continue;

                bool isSegment = (part.type == bodyType || part.type == tailType) &&
                    (int)part.ai[1] == NPC.whoAmI;
                bool isNuisance = part.type == nuisanceType && (int)part.ai[2] == NPC.whoAmI;

                if (!isSegment && !isNuisance)
                    continue;

                part.active = false;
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
        protected virtual int ContactDamage => 24;
        protected virtual int BleedingDuration => 180;

        private bool IsTail => VanillaNpcType == NPCID.DuneSplicerTail;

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
            NPC.width = IsTail ? 58 : 54;
            NPC.height = IsTail ? 48 : 44;

            NPC.aiStyle = -1;
            NPC.boss = false;
            NPC.dontTakeDamage = true;
            NPC.chaseable = false;
            NPC.lifeMax = 1;
            NPC.damage = ContactDamage;
            NPC.defense = 0;
            NPC.npcSlots = 0f;
            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.netAlways = true;
            NPC.hide = false;
            NPC.alpha = 0;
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

            if (!leader.active || !head.active || leaderIndex == NPC.whoAmI ||
                (head.ModNPC is not VoidborneBoss && head.ModNPC is not DesertNuisance))
            {
                RemoveSegment();
                return;
            }

            bool belongsToBoss = head.ModNPC is VoidborneBoss;
            bool belongsToNuisance = head.ModNPC is DesertNuisance;
            bool youngNuisance = belongsToNuisance && head.ai[1] >= 0.5f;

            if (belongsToNuisance && NPC.localAI[0] == 0f)
            {
                NPC.scale = youngNuisance ? 0.62f : 0.82f;
                NPC.width = youngNuisance
                    ? (IsTail ? 28 : 30)
                    : (IsTail ? 40 : 44);
                NPC.height = youngNuisance
                    ? (IsTail ? 22 : 26)
                    : (IsTail ? 32 : 36);
                NPC.localAI[0] = 1f;
            }

            NPC.timeLeft = 600;
            NPC.target = head.target;
            NPC.realLife = head.whoAmI;
            NPC.hide = false;
            NPC.dontTakeDamage = true;

            if (belongsToBoss)
            {
                VoidborneBoss boss = (VoidborneBoss)head.ModNPC;
                NPC.alpha = boss.IsBurrowed ? 255 : 0;
                NPC.damage = boss.IsBurrowed ? 0 : ContactDamage;
            }
            else
            {
                NPC.alpha = 0;
                NPC.damage = youngNuisance ? 8 : 12;
            }

            // Every piece follows the previous piece, not a separately sampled
            // head trail. This keeps the body continuous and deterministic in multiplayer.
            Vector2 toLeader = leader.Center - NPC.Center;
            Vector2 fallbackForward = head.velocity.SafeNormalize(
                head.direction >= 0 ? Vector2.UnitX : -Vector2.UnitX
            );
            Vector2 forward = toLeader.SafeNormalize(fallbackForward);
            float spacingFactor = belongsToNuisance ? 0.36f : SegmentSpacingFactor;
            float spacing = (leader.width + NPC.width) * spacingFactor;

            NPC.Center = leader.Center - forward * spacing;
            NPC.velocity = Vector2.Zero;
            NPC.rotation = forward.ToRotation() + MathHelper.PiOver2;
            NPC.direction = forward.X >= 0f ? 1 : -1;
            NPC.spriteDirection = NPC.direction;
        }

        public override void OnHitPlayer(Player target, Player.HurtInfo hurtInfo)
        {
            int duration = NPC.ai[3] >= 0.5f
                ? 100
                : (NPC.realLife >= 0 && NPC.realLife < Main.maxNPCs &&
                   Main.npc[NPC.realLife].ModNPC is DesertNuisance ? 140 : BleedingDuration);

            target.AddBuff(BuffID.Bleeding, duration);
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
        protected override int ContactDamage => 24;
        protected override int BleedingDuration => 180;
    }

    public sealed class VoidborneTail : VoidborneWormSegment
    {
        protected override int VanillaNpcType => NPCID.DuneSplicerTail;
        protected override int ContactDamage => 12;
        protected override int BleedingDuration => 120;
    }

    // Small and young desert nuisances summoned when the boss reaches half health.
    // Both variants reuse the vanilla Dune Splicer head sprite.
    public sealed class DesertNuisance : ModNPC
    {
        private bool _segmentsSpawned;

        public override string Texture => $"Terraria/Images/NPC_{NPCID.DuneSplicerHead}";

        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = Main.npcFrameCount[NPCID.DuneSplicerHead];
        }

        public override void SetDefaults()
        {
            NPC.CloneDefaults(NPCID.DuneSplicerHead);
            NPC.width = 62;
            NPC.height = 52;
            NPC.damage = 26;
            NPC.defense = 5;
            NPC.lifeMax = 2800;
            NPC.knockBackResist = 0.15f;
            NPC.value = Item.buyPrice(silver: 1);
            NPC.npcSlots = 0.25f;
            NPC.aiStyle = -1;
            NPC.boss = false;
            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.netAlways = true;
            NPC.lavaImmune = true;
        }

        public override void SendExtraAI(BinaryWriter writer)
        {
            writer.Write(_segmentsSpawned);
        }

        public override void ReceiveExtraAI(BinaryReader reader)
        {
            _segmentsSpawned = reader.ReadBoolean();
        }

        public override void AI()
        {
            if (NPC.localAI[0] == 0f)
            {
                bool young = NPC.ai[1] >= 0.5f;
                if (young)
                {
                    NPC.width = 44;
                    NPC.height = 38;
                    NPC.scale = 0.72f;
                    NPC.lifeMax = 1500;
                    NPC.life = NPC.lifeMax;
                    NPC.damage = 16;
                    NPC.defense = 3;
                }
                else
                {
                    NPC.width = 62;
                    NPC.height = 52;
                    NPC.scale = 1f;
                    NPC.lifeMax = 2800;
                    NPC.life = NPC.lifeMax;
                    NPC.damage = 26;
                    NPC.defense = 5;
                }

                NPC.localAI[0] = 1f;
                NPC.netUpdate = true;
            }

            if (!_segmentsSpawned && Main.netMode != NetmodeID.MultiplayerClient)
                SpawnWormSegments();

            NPC.timeLeft = 600;
            int ownerIndex = (int)NPC.ai[2];
            if (ownerIndex < 0 || ownerIndex >= Main.maxNPCs || !Main.npc[ownerIndex].active)
            {
                Despawn();
                return;
            }

            int targetIndex = (int)NPC.ai[0];
            if (targetIndex < 0 || targetIndex >= Main.maxPlayers ||
                !Main.player[targetIndex].active || Main.player[targetIndex].dead)
            {
                NPC.TargetClosest(false);
                targetIndex = NPC.target;
            }

            if (targetIndex < 0 || targetIndex >= Main.maxPlayers)
            {
                Despawn();
                return;
            }

            Player target = Main.player[targetIndex];
            if (!target.active || target.dead)
            {
                Despawn();
                return;
            }

            bool young = NPC.ai[1] >= 0.5f;
            float speed = young ? 9.6f : 7.6f;
            float acceleration = young ? 0.13f : 0.10f;
            if (!target.ZoneDesert)
            {
                speed *= 1.25f;
                acceleration *= 1.18f;
            }

            // Keep the pair on different flanks instead of stacking on one point.
            float side = young ? 1f : -1f;
            float orbit = Main.GameUpdateCount * (young ? 0.018f : 0.014f) + (young ? MathHelper.Pi : 0f);
            Vector2 flankOffset = new Vector2(
                (float)System.Math.Cos(orbit) * 175f,
                (float)System.Math.Sin(orbit) * 95f
            );
            Vector2 predicted = target.Center + target.velocity * 4f + flankOffset * side;
            Vector2 desired = (predicted - NPC.Center).SafeNormalize(Vector2.UnitY) * speed;
            NPC.velocity = Vector2.Lerp(NPC.velocity, desired, acceleration);
            NPC.direction = NPC.velocity.X >= 0f ? 1 : -1;
            NPC.spriteDirection = NPC.direction;
            if (NPC.velocity.LengthSquared() > 0.05f)
                NPC.rotation = NPC.velocity.ToRotation() + MathHelper.PiOver2;

            NPC.localAI[1]++;
            float distance = Vector2.Distance(NPC.Center, target.Center);
            if (NPC.localAI[1] >= (young ? 110f : 150f) &&
                distance > 280f && distance < 850f)
            {
                SpawnSandBlasts(target);
                NPC.localAI[1] = 0f;
            }
        }

        private void SpawnSandBlasts(Player target)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            bool young = NPC.ai[1] >= 0.5f;
            int count = young ? 3 : 5;
            float spread = young ? 0.48f : 0.68f;
            Vector2 aim = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitY);
            for (int i = 0; i < count; i++)
            {
                float t = count <= 1 ? 0.5f : i / (float)(count - 1);
                float angle = MathHelper.Lerp(-spread, spread, t);
                Vector2 velocity = aim.RotatedBy(angle) * (young ? 8.2f : 7.4f);
                int damage = NPC.GetAttackDamage_ForProjectiles(young ? 10 : 12, young ? 14 : 17);
                int index = Projectile.NewProjectile(
                    NPC.GetSource_FromAI(),
                    NPC.Center,
                    velocity,
                    ModContent.ProjectileType<VoidborneProjectile>(),
                    damage,
                    0f,
                    Main.myPlayer
                );

                if (index >= 0 && index < Main.maxProjectiles)
                    Main.projectile[index].netUpdate = true;
            }
        }

        public override void OnHitPlayer(Player target, Player.HurtInfo hurtInfo)
        {
            target.AddBuff(BuffID.Bleeding, NPC.ai[1] >= 0.5f ? 100 : 140);
        }

        private void SpawnWormSegments()
        {
            if (_segmentsSpawned || Main.netMode == NetmodeID.MultiplayerClient)
                return;

            bool young = NPC.ai[1] >= 0.5f;
            int segmentCount = young ? 5 : 8;
            int previousSegment = NPC.whoAmI;
            int startSlot = NPC.whoAmI + 1;
            NPC previous = NPC;
            Vector2 forward = NPC.velocity.SafeNormalize(
                NPC.direction >= 0 ? Vector2.UnitX : -Vector2.UnitX
            );

            for (int i = 0; i < segmentCount; i++)
            {
                bool isTail = i == segmentCount - 1;
                int segmentType = isTail
                    ? ModContent.NPCType<VoidborneTail>()
                    : ModContent.NPCType<VoidborneBody>();

                int index = NPC.NewNPC(
                    NPC.GetSource_FromAI(),
                    (int)previous.Center.X,
                    (int)previous.Center.Y,
                    segmentType,
                    startSlot,
                    previousSegment,
                    NPC.whoAmI,
                    i,
                    young ? 1f : 0f
                );

                if (index < 0 || index >= Main.maxNPCs)
                    break;

                NPC segment = Main.npc[index];
                segment.ai[3] = young ? 1f : 0f;
                segment.scale = young ? 0.62f : 0.82f;
                segment.width = young
                    ? (isTail ? 28 : 30)
                    : (isTail ? 40 : 44);
                segment.height = young
                    ? (isTail ? 22 : 26)
                    : (isTail ? 32 : 36);
                segment.localAI[0] = 1f;

                float spacing = (previous.width + segment.width) * 0.36f;
                segment.Center = previous.Center - forward * spacing;
                segment.realLife = NPC.whoAmI;
                segment.netUpdate = true;

                previous = segment;
                previousSegment = index;
                startSlot = index + 1;
            }

            _segmentsSpawned = true;
            NPC.netUpdate = true;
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
                if (!segment.active || (segment.type != bodyType && segment.type != tailType))
                    continue;

                if ((int)segment.ai[1] != NPC.whoAmI)
                    continue;

                segment.active = false;
                NetMessage.SendData(MessageID.SyncNPC, number: i);
            }
        }

        private void Despawn()
        {
            NPC.velocity.Y += 0.2f;
            if (NPC.timeLeft > 30)
                NPC.timeLeft = 30;
        }
    }
}