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
        private const int SegmentCount = 32;
        public const float SegmentSpacingFactor = 0.23f;
        public const float HeadToFirstSegmentSpacing = 27f;
        private const int ScourgeCycleDuration = 480;
        private const int PhaseTwoScourgeCycleDuration = 440;
        private const int GroundDetectionHysteresis = 16;

        private int _attackTimer;
        private int _groundFoundTicks;
        private int _groundMissingTicks;
        private bool _phaseTwo;
        private bool _segmentsSpawned;
        private bool _isBurrowed;
        private bool _groundBurrowActive;
        private bool _airMovementActive;
        private bool _isEnraged;
        private float _cachedGroundSurfaceY;

        public bool IsBurrowed => _isBurrowed;
        public bool GroundBurrowActive => _groundBurrowActive;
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

            // Match the head's visual mass and keep its hitbox close to the first body link.
            NPC.width = 74;
            NPC.height = 64;
            NPC.scale = 1.12f;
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
            writer.Write(_attackTimer);
            writer.Write(_groundFoundTicks);
            writer.Write(_groundMissingTicks);
            writer.Write(_phaseTwo);
            writer.Write(_segmentsSpawned);
            writer.Write(_isBurrowed);
            writer.Write(_groundBurrowActive);
            writer.Write(_airMovementActive);
            writer.Write(_isEnraged);
            writer.Write(_cachedGroundSurfaceY);
        }

        public override void ReceiveExtraAI(BinaryReader reader)
        {
            _attackTimer = reader.ReadInt32();
            _groundFoundTicks = reader.ReadInt32();
            _groundMissingTicks = reader.ReadInt32();
            _phaseTwo = reader.ReadBoolean();
            _segmentsSpawned = reader.ReadBoolean();
            _isBurrowed = reader.ReadBoolean();
            _groundBurrowActive = reader.ReadBoolean();
            _airMovementActive = reader.ReadBoolean();
            _isEnraged = reader.ReadBoolean();
            _cachedGroundSurfaceY = reader.ReadSingle();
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

            if (!_segmentsSpawned && Main.netMode != NetmodeID.MultiplayerClient)
                SpawnSegments();

            if (!_phaseTwo && NPC.life <= NPC.lifeMax / 2)
            {
                _phaseTwo = true;
                _attackTimer = 0;
                NPC.defense = 20;
                if (Main.netMode != NetmodeID.MultiplayerClient)
                    NPC.netUpdate = true;
                if (Main.netMode != NetmodeID.Server)
                    Main.NewText("The Dune Devourer tears through the desert floor!", new Color(218, 166, 88));
            }

            bool groundNearby = TryGetNearbyGroundSurfaceY(target, out float groundY);
            if (groundNearby)
            {
                _cachedGroundSurfaceY = groundY;
                _groundFoundTicks++;
                _groundMissingTicks = 0;
            }
            else
            {
                _groundMissingTicks++;
                _groundFoundTicks = 0;
            }

            bool changedMovementMode = false;
            if (!_airMovementActive && _groundMissingTicks >= GroundDetectionHysteresis)
            {
                _airMovementActive = true;
                changedMovementMode = true;
            }
            else if (_airMovementActive && _groundFoundTicks >= GroundDetectionHysteresis)
            {
                _airMovementActive = false;
                changedMovementMode = true;
            }

            if (changedMovementMode)
            {
                _attackTimer = 0;
                _groundBurrowActive = false;
                _isBurrowed = false;
                NPC.netUpdate = true;
            }

            int cycleDuration = _phaseTwo ? PhaseTwoScourgeCycleDuration : ScourgeCycleDuration;
            if (_airMovementActive)
                RunAirborneScourgeMovement(target, _attackTimer, cycleDuration);
            else
                RunGroundScourgeMovement(target, _attackTimer, cycleDuration, _cachedGroundSurfaceY);

            _attackTimer++;
            if (_attackTimer >= cycleDuration)
            {
                _attackTimer = 0;
                if (Main.netMode != NetmodeID.MultiplayerClient)
                    NPC.netUpdate = true;
            }

            NPC.alpha = _groundBurrowActive ? GetGroundFadeAlpha(NPC.Center) : 0;
            NPC.damage = (_isBurrowed || NPC.alpha > 0) ? 0 : CurrentHeadContactDamage;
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
                float spacing = i == 0 ? HeadToFirstSegmentSpacing :
                    (previous.width + segment.width) * SegmentSpacingFactor;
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

        private bool TryGetNearbyGroundSurfaceY(Player player, out float surfaceY)
        {
            surfaceY = 0f;
            if (Main.maxTilesX < 40 || Main.maxTilesY < 60)
                return false;

            float playerBottom = player.position.Y + player.height;
            int centerTileX = (int)(player.Center.X / 16f);
            int startTileY = System.Math.Max(10, (int)(playerBottom / 16f) - 2);
            int endTileY = System.Math.Min(Main.maxTilesY - 10, startTileY + 52);
            int minTileX = System.Math.Max(10, centerTileX - 20);
            int maxTileX = System.Math.Min(Main.maxTilesX - 10, centerTileX + 20);

            float bestScore = float.MaxValue;
            float bestSurface = 0f;

            // Scan several columns around and beneath the player. A floor does not
            // have to touch the player's feet; it only has to be reasonably nearby.
            for (int x = minTileX; x <= maxTileX; x++)
            {
                float horizontalDistance = System.Math.Abs((x + 0.5f) * 16f - player.Center.X);
                bool foundColumnFloor = false;

                for (int y = startTileY; y <= endTileY; y++)
                {
                    Tile tile = Framing.GetTileSafely(x, y);
                    if (!tile.HasTile || tile.IsActuated)
                        continue;

                    ushort type = tile.TileType;
                    if (!Main.tileSolid[type] && !Main.tileSolidTop[type])
                        continue;

                    float candidateSurface = y * 16f;
                    float verticalDistance = candidateSurface - playerBottom;
                    if (verticalDistance < -32f || verticalDistance > 820f)
                        continue;

                    float score = verticalDistance + horizontalDistance * 0.55f;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestSurface = candidateSurface;
                    }

                    foundColumnFloor = true;
                    break;
                }

                if (foundColumnFloor)
                    continue;
            }

            if (bestScore == float.MaxValue)
                return false;

            surfaceY = bestSurface;
            return true;
        }

        public static int GetGroundFadeAlpha(Vector2 center)
        {
            if (Main.gameMenu || Main.maxTilesX < 20 || Main.maxTilesY < 20)
                return 0;

            int x = System.Math.Max(10, System.Math.Min((int)(center.X / 16f), Main.maxTilesX - 10));
            int startY = System.Math.Max(10, (int)Main.worldSurface - 100);
            int endY = System.Math.Min(Main.maxTilesY - 10, startY + 1800);
            int groundY = -1;

            for (int y = startY; y < endY; y++)
            {
                Tile tile = Framing.GetTileSafely(x, y);
                if (tile.HasTile && !tile.IsActuated && Main.tileSolid[tile.TileType])
                {
                    groundY = y;
                    break;
                }
            }

            if (groundY < 0)
                return 0;

            float depth = center.Y - groundY * 16f;
            return (int)MathHelper.Clamp((depth + 10f) * (255f / 90f), 0f, 255f);
        }

        private static float SmoothStep(float amount)
        {
            amount = MathHelper.Clamp(amount, 0f, 1f);
            return amount * amount * (3f - 2f * amount);
        }

        private void MoveAlongCurve(Vector2 destination, float maxSpeed)
        {
            Vector2 velocity = destination - NPC.Center;
            float cap = maxSpeed * (_isEnraged ? 1.15f : 1f) * (_phaseTwo ? 1.08f : 1f);
            if (velocity.Length() > cap)
                velocity = velocity.SafeNormalize(Vector2.UnitY) * cap;

            NPC.velocity = velocity;
        }

        private void MoveTowardPoint(Vector2 destination, float speed, float acceleration)
        {
            Vector2 offset = destination - NPC.Center;
            Vector2 desiredVelocity = offset.SafeNormalize(Vector2.UnitY) *
                MathHelper.Min(speed, MathHelper.Max(4f, offset.Length() * 0.05f));

            NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVelocity, acceleration);
        }

        private void RunGroundScourgeMovement(Player target, int timer, int duration, float groundY)
        {
            int t = (int)(timer * (ScourgeCycleDuration / (float)duration));
            float enrage = _isEnraged ? 1.12f : 1f;

            // Keep terrain clipping active for the entire ground cycle. Each worm
            // segment fades independently, so the tail cannot pop into view underground.
            _groundBurrowActive = true;

            Vector2 abovePlayer = new Vector2(target.Center.X - 55f, target.Center.Y - 470f);

            // 1) Reposition above the player and fire two readable aimed volleys.
            if (t < 85)
            {
                SetBurrowed(false);
                MoveTowardPoint(abovePlayer, 22f * enrage, 0.15f);

                if (t == 54 || t == 70)
                    SpawnSandFan(target, _phaseTwo ? 8 : 6, 1.18f, 8.0f, 0);
                return;
            }

            // 2) Dive below the nearby floor. No projectiles are spawned during
            // this part of the animation, preventing attacks from emerging underground.
            if (t < 175)
            {
                SetBurrowed(true);

                float p = SmoothStep((t - 85f) / 90f);
                Vector2 divePoint = new Vector2(target.Center.X + 35f, groundY + 205f);
                MoveAlongCurve(Vector2.Lerp(abovePlayer, divePoint, p), 25f * enrage);
                return;
            }

            // 3) Travel beneath the terrain without firing from the hidden body.
            if (t < 345)
            {
                SetBurrowed(true);

                float p = (t - 175f) / 170f;
                float x = target.Center.X + MathHelper.Lerp(35f, 1650f, p);
                float y = groundY + 205f + (float)System.Math.Sin(p * MathHelper.TwoPi) * 10f;
                MoveAlongCurve(new Vector2(x, y), 22f * enrage);
                return;
            }

            // 4) Emerge on the far side. Terrain fading remains enabled so the
            // head and each segment become visible only after clearing the ground.
            if (t < 390)
            {
                SetBurrowed(false);

                float p = SmoothStep((t - 345f) / 45f);
                Vector2 undergroundPoint = new Vector2(target.Center.X + 1650f, groundY + 205f);
                Vector2 emergePoint = new Vector2(target.Center.X + 300f, groundY - 145f);
                MoveAlongCurve(Vector2.Lerp(undergroundPoint, emergePoint, p), 40f * enrage);
                return;
            }

            // 5) Close the distance first. Only after this approach does the
            // boss release its broad sand arc toward the player.
            if (t < 455)
            {
                SetBurrowed(false);

                Vector2 attackPoint = new Vector2(target.Center.X - 110f, groundY - 170f);
                MoveTowardPoint(attackPoint, 34f * enrage, 0.25f);

                if (t == 414 || t == 436)
                {
                    Vector2 attackOrigin = NPC.Center;
                    if (GetGroundFadeAlpha(attackOrigin) > 50)
                        attackOrigin = attackPoint;

                    SpawnSandArcAtPlayer(
                        target,
                        _phaseTwo ? 18 : 14,
                        _phaseTwo ? 2.65f : 2.35f,
                        _phaseTwo ? 9.5f : 8.4f,
                        attackOrigin
                    );
                }
                return;
            }

            // 6) Pull back above the player and prepare the next cycle.
            SetBurrowed(false);
            MoveTowardPoint(abovePlayer, 21f * enrage, 0.16f);
        }

        private void SpawnSandArcAtPlayer(
            Player target,
            int count,
            float spread,
            float speed,
            Vector2 origin)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            Vector2 aim = (target.Center - origin).SafeNormalize(Vector2.UnitY);
            float baseAngle = aim.ToRotation();

            for (int i = 0; i < count; i++)
            {
                float t = count <= 1 ? 0.5f : i / (float)(count - 1);
                float angle = baseAngle + MathHelper.Lerp(-spread * 0.5f, spread * 0.5f, t);
                Vector2 direction = angle.ToRotationVector2();
                SpawnSandProjectile(origin + direction * 18f, direction * speed, 0);
            }
        }

        private void RunAirborneScourgeMovement(Player target, int timer, int duration)
        {
            // Only used when a broad scan finds no nearby floor. The boss pursues
            // the player's current altitude instead of diving toward a distant world floor.
            _groundBurrowActive = false;
            SetBurrowed(false);

            Vector2 predictedPlayer = target.Center + target.velocity * 12f;
            Vector2 hoverPoint = predictedPlayer + new Vector2(
                (float)System.Math.Sin(timer * 0.025f) * 120f,
                -250f + (float)System.Math.Sin(timer * 0.035f) * 55f
            );

            MoveTowardPoint(hoverPoint, _phaseTwo ? 25f : 22f, 0.13f);

            int volleyTimer = timer % 72;
            if (volleyTimer == 26 || volleyTimer == 46)
                SpawnSandFan(target, _phaseTwo ? 9 : 7, 1.22f, _phaseTwo ? 9f : 8.2f, 0);

            int spreadTimer = timer % 180;
            if (spreadTimer == 115)
                SpawnSandBlastSpread(_phaseTwo ? 18 : 14, _phaseTwo ? 9.5f : 8.4f);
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
                NPC part = Main.npc[i];
                if (!part.active || (part.type != bodyType && part.type != tailType))
                    continue;

                if ((int)part.ai[1] != NPC.whoAmI)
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
            NPC.width = IsTail ? 66 : 68;
            NPC.height = IsTail ? 54 : 56;
            NPC.scale = IsTail ? 1.28f : 1.32f;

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
                head.ModNPC is not VoidborneBoss bossHead)
            {
                RemoveSegment();
                return;
            }

            NPC.timeLeft = 600;
            NPC.target = head.target;
            NPC.realLife = head.whoAmI;
            NPC.hide = false;
            NPC.dontTakeDamage = true;

            Vector2 toLeader = leader.Center - NPC.Center;
            Vector2 fallback = head.velocity.SafeNormalize(head.direction >= 0 ? Vector2.UnitX : -Vector2.UnitX);
            Vector2 forward = toLeader.SafeNormalize(fallback);
            Vector2 perpendicular = new Vector2(-forward.Y, forward.X);

            float index = NPC.ai[2];
            float spacing = leaderIndex == head.whoAmI
                ? VoidborneBoss.HeadToFirstSegmentSpacing
                : (leader.width + NPC.width) * VoidborneBoss.SegmentSpacingFactor;

            // Rigid chain: every segment stays directly behind its leader.
            // No lateral wave or procedural sway.
            NPC.Center = leader.Center - forward * spacing;
            NPC.velocity = Vector2.Zero;
            NPC.rotation = forward.ToRotation() + MathHelper.PiOver2;
            NPC.direction = forward.X >= 0f ? 1 : -1;
            NPC.spriteDirection = NPC.direction;

            NPC.alpha = bossHead.GroundBurrowActive
                ? VoidborneBoss.GetGroundFadeAlpha(NPC.Center)
                : 0;
            NPC.damage = (bossHead.IsBurrowed || NPC.alpha > 0) ? 0 : ContactDamage;
        }

        public override void OnHitPlayer(Player target, Player.HurtInfo hurtInfo)
        {
            target.AddBuff(BuffID.Bleeding, BleedingDuration);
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


}