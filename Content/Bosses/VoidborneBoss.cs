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
        private int _attackEvents;
        private int _groundFoundTicks;
        private int _groundMissingTicks;
        private bool _phaseTwo;
        private bool _segmentsSpawned;
        private bool _isBurrowed;
        private bool _groundBurrowActive;
        private bool _airMovementActive;
        private bool _isEnraged;
        private bool _biteTargetCaptured;
        private Vector2 _biteTargetPosition;

        private int _phaseTwoAttackState;
        private int _phaseTwoStateTimer;
        private float _phaseTwoSpinAngle;
        private float _phaseTwoSpinSpeed;
        private Vector2 _phaseTwoRushDirection;
        private int _phaseTwoBloodShotsFired;

        private bool _finalPhaseStarted;
        private bool _finalPhaseComplete;
        private int _finalRushIndex;
        private int _finalRushStage;
        private int _finalRushStageTimer;
        private Vector2 _finalRushTarget;
        private Vector2 _finalRushStart;
        private Vector2 _finalRushDirection;

        private static readonly Vector2[] FinalRushOffsets =
        {
            new Vector2(0f, -1f),
            new Vector2(0f, 1f),
            new Vector2(1f, 0f),
            new Vector2(-1f, 0f),
            new Vector2(0.72f, -0.72f),
            new Vector2(-0.72f, -0.72f),
            new Vector2(0.72f, 0.72f),
            new Vector2(-0.72f, 0.72f),
            new Vector2(0.38f, -1f),
            new Vector2(-0.38f, 1f),
            new Vector2(1f, 0.38f),
            new Vector2(-1f, -0.38f),
            new Vector2(0.9f, -0.44f),
            new Vector2(-0.9f, 0.44f),
            new Vector2(0f, -1f)
        };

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
            index = ModContent.GetInstance<global::Hoverteble.Hoverteble>().BossHeadTextureSlot;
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
            writer.Write(_attackEvents);
            writer.Write(_groundFoundTicks);
            writer.Write(_groundMissingTicks);
            writer.Write(_phaseTwo);
            writer.Write(_segmentsSpawned);
            writer.Write(_isBurrowed);
            writer.Write(_groundBurrowActive);
            writer.Write(_airMovementActive);
            writer.Write(_isEnraged);
            writer.Write(_biteTargetCaptured);
            writer.Write(_biteTargetPosition.X);
            writer.Write(_biteTargetPosition.Y);
            writer.Write(_phaseTwoAttackState);
            writer.Write(_phaseTwoStateTimer);
            writer.Write(_phaseTwoSpinAngle);
            writer.Write(_phaseTwoSpinSpeed);
            writer.Write(_phaseTwoRushDirection.X);
            writer.Write(_phaseTwoRushDirection.Y);
            writer.Write(_phaseTwoBloodShotsFired);
            writer.Write(_finalPhaseStarted);
            writer.Write(_finalPhaseComplete);
            writer.Write(_finalRushIndex);
            writer.Write(_finalRushStage);
            writer.Write(_finalRushStageTimer);
            writer.Write(_finalRushTarget.X);
            writer.Write(_finalRushTarget.Y);
            writer.Write(_finalRushStart.X);
            writer.Write(_finalRushStart.Y);
            writer.Write(_finalRushDirection.X);
            writer.Write(_finalRushDirection.Y);
            writer.Write(_cachedGroundSurfaceY);
        }

        public override void ReceiveExtraAI(BinaryReader reader)
        {
            _attackTimer = reader.ReadInt32();
            _attackEvents = reader.ReadInt32();
            _groundFoundTicks = reader.ReadInt32();
            _groundMissingTicks = reader.ReadInt32();
            _phaseTwo = reader.ReadBoolean();
            _segmentsSpawned = reader.ReadBoolean();
            _isBurrowed = reader.ReadBoolean();
            _groundBurrowActive = reader.ReadBoolean();
            _airMovementActive = reader.ReadBoolean();
            _isEnraged = reader.ReadBoolean();
            _biteTargetCaptured = reader.ReadBoolean();
            _biteTargetPosition = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            _phaseTwoAttackState = reader.ReadInt32();
            _phaseTwoStateTimer = reader.ReadInt32();
            _phaseTwoSpinAngle = reader.ReadSingle();
            _phaseTwoSpinSpeed = reader.ReadSingle();
            _phaseTwoRushDirection = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            _phaseTwoBloodShotsFired = reader.ReadInt32();
            _finalPhaseStarted = reader.ReadBoolean();
            _finalPhaseComplete = reader.ReadBoolean();
            _finalRushIndex = reader.ReadInt32();
            _finalRushStage = reader.ReadInt32();
            _finalRushStageTimer = reader.ReadInt32();
            _finalRushTarget = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            _finalRushStart = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            _finalRushDirection = new Vector2(reader.ReadSingle(), reader.ReadSingle());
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
                _attackEvents = 0;
                _biteTargetCaptured = false;
                _phaseTwoAttackState = 0;
                _phaseTwoStateTimer = 0;
                _phaseTwoSpinSpeed = 0f;
                _phaseTwoBloodShotsFired = 0;
                NPC.defense = 20;
                if (Main.netMode != NetmodeID.MultiplayerClient)
                    NPC.netUpdate = true;
                if (Main.netMode != NetmodeID.Server)
                    Main.NewText("The Dune Devourer tears through the desert floor!", new Color(218, 166, 88));
            }

            if (_phaseTwo && NPC.life <= 1 && !_finalPhaseStarted)
                BeginFinalPhase();

            if (_finalPhaseStarted)
            {
                RunFinalPhase(target);
                NPC.alpha = 0;
                NPC.damage = _finalPhaseComplete ? CurrentHeadContactDamage : 0;
                UpdateHeadOrientation(GetCurrentForward());
                return;
            }

            if (_phaseTwo)
            {
                RunSecondPhaseAttacks(target);
                NPC.alpha = 0;
                NPC.damage = CurrentHeadContactDamage;
                if (_phaseTwoAttackState == 0 || _phaseTwoAttackState == 2)
                    FaceTarget(target);
                else
                    UpdateHeadOrientation(_phaseTwoRushDirection);
                return;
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
                _attackEvents = 0;
                _biteTargetCaptured = false;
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
                _attackEvents = 0;
                _biteTargetCaptured = false;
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

        private void FaceTarget(Player target)
        {
            Vector2 toTarget = target.Center - NPC.Center;
            if (toTarget.LengthSquared() < 0.05f)
                return;

            NPC.direction = toTarget.X >= 0f ? 1 : -1;
            NPC.spriteDirection = NPC.direction;
            NPC.rotation = toTarget.ToRotation() + MathHelper.PiOver2;
        }

        private void RunSecondPhaseAttacks(Player target)
        {
            _groundBurrowActive = false;
            _isBurrowed = false;
            NPC.dontTakeDamage = false;

            switch (_phaseTwoAttackState)
            {
                // Attack 1: orbit while staring at the player. The orbit slows down
                // gradually; when it stops, the worm commits to one straight rush.
                case 0:
                {
                    if (_phaseTwoStateTimer == 0)
                    {
                        _phaseTwoSpinAngle = (NPC.Center - target.Center).ToRotation();
                        _phaseTwoSpinSpeed = 0.046f;
                    }

                    _phaseTwoSpinAngle += _phaseTwoSpinSpeed;
                    _phaseTwoSpinSpeed = MathHelper.Max(0.010f, _phaseTwoSpinSpeed - 0.00022f);

                    Vector2 orbitPoint = target.Center +
                        _phaseTwoSpinAngle.ToRotationVector2() * 350f;
                    MoveAlongCurve(orbitPoint, BossMovementSpeed);
                    FaceTarget(target);

                    _phaseTwoStateTimer++;
                    if (_phaseTwoStateTimer >= 190)
                    {
                        _phaseTwoRushDirection = (target.Center - NPC.Center)
                            .SafeNormalize(GetCurrentForward());
                        _phaseTwoAttackState = 1;
                        _phaseTwoStateTimer = 0;
                        NPC.velocity = _phaseTwoRushDirection * BossMovementSpeed;
                        NPC.netUpdate = true;
                    }
                    break;
                }

                // Rush toward the position the head was looking at when the spin stopped.
                case 1:
                {
                    NPC.velocity = _phaseTwoRushDirection * BossMovementSpeed;
                    _phaseTwoStateTimer++;

                    if (_phaseTwoStateTimer >= 50)
                    {
                        _phaseTwoAttackState = 2;
                        _phaseTwoStateTimer = 0;
                        _phaseTwoBloodShotsFired = 0;
                        NPC.netUpdate = true;
                    }
                    break;
                }

                // Attack 2: exactly six straight blood shots, fired one after another.
                // It keeps moving laterally while releasing them.
                case 2:
                {
                    Vector2 awayFromPlayer = (NPC.Center - target.Center)
                        .SafeNormalize(Vector2.UnitX);
                    Vector2 lateral = new Vector2(-awayFromPlayer.Y, awayFromPlayer.X);
                    if (Vector2.Dot(lateral, NPC.velocity) < 0f)
                        lateral = -lateral;

                    SteerVelocity(lateral * BossMovementSpeed, 0.10f, 0.035f);
                    FaceTarget(target);

                    if (_phaseTwoBloodShotsFired < 6 && _phaseTwoStateTimer % 10 == 0)
                    {
                        Vector2 bloodDirection = (target.Center - NPC.Center)
                            .SafeNormalize(Vector2.UnitX);
                        SpawnBloodProjectile(
                            NPC.Center,
                            bloodDirection * 10.5f,
                            NPC.GetAttackDamage_ForProjectiles(28, 36)
                        );
                        _phaseTwoBloodShotsFired++;
                    }

                    _phaseTwoStateTimer++;
                    if (_phaseTwoBloodShotsFired >= 6 && _phaseTwoStateTimer >= 60)
                    {
                        _phaseTwoAttackState = 0;
                        _phaseTwoStateTimer = 0;
                        _phaseTwoSpinSpeed = 0f;
                        NPC.netUpdate = true;
                    }
                    break;
                }
            }
        }

        private void BeginFinalPhase()
        {
            _finalPhaseStarted = true;
            _finalPhaseComplete = false;
            _finalRushIndex = 0;
            _finalRushStage = 0;
            _finalRushStageTimer = 0;
            NPC.life = 1;
            NPC.dontTakeDamage = true;
            _groundBurrowActive = false;
            _isBurrowed = false;
            if (Main.netMode != NetmodeID.MultiplayerClient)
                NPC.netUpdate = true;

            if (Main.netMode != NetmodeID.Server)
                Main.NewText("The Dune Devourer enters its final blood frenzy!", new Color(220, 45, 65));
        }

        private void RunFinalPhase(Player target)
        {
            _groundBurrowActive = false;
            _isBurrowed = false;

            if (_finalPhaseComplete)
            {
                NPC.dontTakeDamage = false;
                NPC.life = 1;
                NPC.velocity = Vector2.Zero;
                return;
            }

            NPC.dontTakeDamage = true;
            NPC.life = 1;

            // Fifteen rushes from different approach points around the player.
            if (_finalRushStage == 0)
            {
                if (_finalRushStageTimer == 0)
                {
                    _finalRushTarget = target.Center;
                    Vector2 offset = FinalRushOffsets[_finalRushIndex % FinalRushOffsets.Length];
                    offset.X *= target.direction;
                    _finalRushStart = _finalRushTarget + offset * 620f;
                    NPC.netUpdate = true;
                }

                MoveAlongCurve(_finalRushStart, BossMovementSpeed);
                _finalRushStageTimer++;

                if (Vector2.DistanceSquared(NPC.Center, _finalRushStart) <= 78f * 78f ||
                    _finalRushStageTimer >= 90)
                {
                    _finalRushDirection = (_finalRushTarget - NPC.Center)
                        .SafeNormalize(GetCurrentForward());
                    _finalRushStage = 1;
                    _finalRushStageTimer = 0;
                    NPC.velocity = _finalRushDirection * BossMovementSpeed;
                    NPC.netUpdate = true;
                }
                return;
            }

            if (_finalRushStage == 1)
            {
                // Locked direction: each dash stays straight even if the player moves.
                NPC.velocity = _finalRushDirection * BossMovementSpeed;
                _finalRushStageTimer++;

                if (_finalRushStageTimer >= 50)
                {
                    _finalRushIndex++;
                    _finalRushStageTimer = 0;

                    if (_finalRushIndex >= 15)
                        _finalRushStage = 2;
                    else
                        _finalRushStage = 0;

                    NPC.netUpdate = true;
                }
                return;
            }

            // Brief stop, then a full circle of blood projectiles.
            NPC.velocity = Vector2.Zero;
            _finalRushStageTimer++;
            if (_finalRushStageTimer >= 24)
            {
                SpawnBloodRadialBurst(40, 8.5f);
                _finalPhaseComplete = true;
                _finalRushStageTimer = 0;
                NPC.life = 1;
                NPC.dontTakeDamage = false;
                NPC.netUpdate = true;
            }
        }

        private void SpawnBloodProjectile(Vector2 position, Vector2 velocity, int damage)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            int index = Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                position,
                velocity,
                ModContent.ProjectileType<VoidborneBloodProjectile>(),
                damage,
                0f,
                Main.myPlayer
            );

            if (index >= 0 && index < Main.maxProjectiles)
                Main.projectile[index].netUpdate = true;
        }

        private void SpawnBloodRadialBurst(int count, float speed)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            int damage = NPC.GetAttackDamage_ForProjectiles(28, 36);
            for (int i = 0; i < count; i++)
            {
                float angle = MathHelper.TwoPi * i / count;
                Vector2 velocity = angle.ToRotationVector2() * speed;
                SpawnBloodProjectile(NPC.Center, velocity, damage);
            }
        }

        public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
        {
            if (_finalPhaseStarted)
            {
                if (!_finalPhaseComplete)
                    modifiers.SetMaxDamage(1);
                return;
            }

            int protectedLife = _phaseTwo ? 1 : NPC.lifeMax / 2;
            int maxDamage = NPC.life - protectedLife;
            if (maxDamage > 0)
                modifiers.SetMaxDamage(maxDamage);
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

            int tileX = (int)(center.X / 16f);
            int tileY = (int)(center.Y / 16f);
            if (tileX < 1 || tileX >= Main.maxTilesX - 1 ||
                tileY < 1 || tileY >= Main.maxTilesY - 1)
                return 0;

            // Do not use the first solid tile from the world surface: that
            // incorrectly treats open underground caverns as solid ground.
            Tile tile = Framing.GetTileSafely(tileX, tileY);
            if (!tile.HasTile || tile.IsActuated)
                return 0;

            return Main.tileSolid[tile.TileType] ? 255 : 0;
        }

        private static float SmoothStep(float amount)
        {
            amount = MathHelper.Clamp(amount, 0f, 1f);
            return amount * amount * (3f - 2f * amount);
        }

        private const float BossMovementSpeed = 18f;

        private void SteerVelocity(Vector2 desiredVelocity, float acceleration, float maxTurnRadians)
        {
            if (desiredVelocity.LengthSquared() < 0.01f)
                return;

            Vector2 desiredDirection = desiredVelocity.SafeNormalize(
                NPC.velocity.SafeNormalize(Vector2.UnitX)
            );

            if (NPC.velocity.LengthSquared() < 4f)
            {
                NPC.velocity = desiredDirection * BossMovementSpeed;
                return;
            }

            float currentAngle = NPC.velocity.ToRotation();
            float desiredAngle = desiredDirection.ToRotation();
            float angleDifference = MathHelper.WrapAngle(desiredAngle - currentAngle);
            float limitedTurn = MathHelper.Clamp(
                angleDifference,
                -maxTurnRadians,
                maxTurnRadians
            );

            // Direction changes gradually, but speed stays identical on every tick.
            NPC.velocity = (currentAngle + limitedTurn).ToRotationVector2() * BossMovementSpeed;
        }

        private void MoveAlongCurve(Vector2 destination, float maxSpeed)
        {
            Vector2 offset = destination - NPC.Center;
            Vector2 direction = offset.SafeNormalize(
                NPC.velocity.SafeNormalize(Vector2.UnitY)
            );

            // Ignore per-phase speed values: the boss keeps one consistent speed.
            SteerVelocity(direction * BossMovementSpeed, 0.18f, 0.075f);
        }

        private void MoveTowardPoint(Vector2 destination, float speed, float acceleration)
        {
            Vector2 offset = destination - NPC.Center;
            Vector2 direction = offset.SafeNormalize(
                NPC.velocity.SafeNormalize(Vector2.UnitY)
            );

            SteerVelocity(direction * BossMovementSpeed, acceleration * 0.85f, 0.075f);
        }

        private bool ClaimAttackEvent(int bit, int currentTick, int scheduledTick)
        {
            if (currentTick < scheduledTick || (_attackEvents & bit) != 0)
                return false;

            _attackEvents |= bit;
            return true;
        }

        private void RunGroundScourgeMovement(Player target, int timer, int duration, float groundY)
        {
            // A normalized timeline keeps all scheduled attacks reliable in phase two.
            int t = (int)(timer * (ScourgeCycleDuration / (float)duration));
            float enrage = _isEnraged ? 1.12f : 1f;
            float undergroundY = groundY + 340f;

            // 1) Climb much higher before beginning the burrow.
            if (t < 70)
            {
                _groundBurrowActive = false;
                SetBurrowed(false);

                Vector2 highPoint = target.Center + new Vector2(-70f, -700f);
                MoveTowardPoint(highPoint, 31f * enrage, 0.20f);

                if (ClaimAttackEvent(1, t, 32))
                    SpawnSandFan(target, _phaseTwo ? 9 : 7, 1.35f, 8.6f, 0);
                if (ClaimAttackEvent(2, t, 54))
                    SpawnSandBlastSpread(_phaseTwo ? 18 : 14, _phaseTwo ? 9.8f : 8.8f);
                return;
            }

            // 2) Dive far to one side and well below the surface. The next pass
            // lasts long enough for all 32 segments to follow beneath the ground.
            if (t < 165)
            {
                _groundBurrowActive = true;
                SetBurrowed(true);

                float p = SmoothStep((t - 70f) / 95f);
                Vector2 divePoint = new Vector2(target.Center.X + 1400f, undergroundY);
                MoveAlongCurve(Vector2.Lerp(
                    target.Center + new Vector2(-70f, -700f),
                    divePoint,
                    p
                ), 31f * enrage);
                return;
            }

            // 3) Continuous pass under the player. Volleys spawn at the surface
            // above the moving head, never from the hidden underground NPC.
            if (t < 305)
            {
                _groundBurrowActive = true;
                SetBurrowed(true);

                float p = (t - 165f) / 140f;
                float x = target.Center.X + MathHelper.Lerp(1400f, -600f, p);
                MoveAlongCurve(new Vector2(x, undergroundY), 25f * enrage);

                Vector2 surfaceOrigin = new Vector2(x, groundY - 30f);
                if (ClaimAttackEvent(4, t, 190))
                    SpawnSandFanFromPosition(target, _phaseTwo ? 9 : 7, 1.45f, 8.5f, surfaceOrigin);
                if (ClaimAttackEvent(8, t, 230))
                    SpawnSandFanFromPosition(target, _phaseTwo ? 10 : 8, 1.75f, 9.0f, surfaceOrigin);
                if (ClaimAttackEvent(16, t, 270))
                    SpawnSandFanFromPosition(target, _phaseTwo ? 9 : 7, 1.35f, 8.8f, surfaceOrigin);
                return;
            }

            // 4) Reposition directly under the player without surfacing.
            if (t < 330)
            {
                _groundBurrowActive = true;
                SetBurrowed(true);
                MoveAlongCurve(new Vector2(target.Center.X, undergroundY), 38f * enrage);
                return;
            }

            // 5) First line up directly beneath the player's horizontal position.
            // This short setup phase turns the worm upward before the actual bite,
            // preventing it from attacking diagonally from the side.
            if (t < 343)
            {
                _groundBurrowActive = true;
                SetBurrowed(true);

                Vector2 alignmentPoint = new Vector2(
                    target.Center.X,
                    groundY + 125f
                );
                Vector2 alignmentDirection = (alignmentPoint - NPC.Center)
                    .SafeNormalize(Vector2.UnitY);

                SteerVelocity(
                    alignmentDirection * BossMovementSpeed,
                    0.18f,
                    0.14f
                );
                return;
            }

            // 6) At the instant the upward bite begins, save the player's exact
            // position. The boss commits to that point and does not home afterward.
            if (t < 365)
            {
                _groundBurrowActive = true;
                SetBurrowed(false);

                if (!_biteTargetCaptured)
                {
                    _biteTargetPosition = target.Center;
                    _biteTargetCaptured = true;
                    NPC.netUpdate = true;
                }

                MoveAlongCurve(_biteTargetPosition, 46f * enrage);
                return;
            }

            // 6) After the bite, continue forward and descend back toward the sand.
            // The original spread and fan attacks happen during this return, without
            // adding, removing, or changing any attack.
            if (t < 430)
            {
                SetBurrowed(false);

                Vector2 descentPoint = new Vector2(
                    target.Center.X + 280f,
                    groundY + 150f
                );
                MoveAlongCurve(descentPoint, 34f * enrage);
                _groundBurrowActive = NPC.Center.Y > groundY - 90f;

                if (ClaimAttackEvent(32, t, 390))
                    SpawnSandBlastSpread(_phaseTwo ? 20 : 16, _phaseTwo ? 10f : 9f);
                if (ClaimAttackEvent(64, t, 412))
                    SpawnSandFan(target, _phaseTwo ? 10 : 8, 1.65f, 9.0f, 0);
                return;
            }

            // 7) Stay low and keep sweeping along the ground instead of hovering
            // above the player. Preserve the same final fan and spread attacks.
            Vector2 groundSweepPoint = new Vector2(
                target.Center.X + (float)System.Math.Sin(t * 0.045f) * 460f,
                groundY + 150f
            );
            MoveAlongCurve(groundSweepPoint, 27f * enrage);
            _groundBurrowActive = NPC.Center.Y > groundY - 90f;
            SetBurrowed(NPC.Center.Y > groundY + 35f);

            if (ClaimAttackEvent(128, t, 445))
                SpawnSandFan(target, _phaseTwo ? 10 : 8, 1.9f, 9.2f, 0);
            if (ClaimAttackEvent(256, t, 465))
                SpawnSandBlastSpread(_phaseTwo ? 18 : 14, _phaseTwo ? 9.8f : 8.8f);
        }

        private void SpawnSandFanFromPosition(
            Player target,
            int count,
            float spread,
            float speed,
            Vector2 origin)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            Vector2 aim = (target.Center - origin).SafeNormalize(Vector2.UnitY);
            for (int i = 0; i < count; i++)
            {
                float t = count <= 1 ? 0.5f : i / (float)(count - 1);
                float angle = MathHelper.Lerp(-spread * 0.5f, spread * 0.5f, t);
                SpawnSandProjectile(origin, aim.RotatedBy(angle) * speed, 0);
            }
        }

        private void RunAirborneScourgeMovement(Player target, int timer, int duration)
        {
            _groundBurrowActive = false;
            SetBurrowed(false);

            int t = (int)(timer * (ScourgeCycleDuration / (float)duration));
            Vector2 predictedPlayer = target.Center + target.velocity * 14f;

            // Sweep around the player continuously. The moving tangent prevents
            // the boss from settling into a stationary hover when it reaches a point.
            float orbit = timer * 0.022f;
            Vector2 sweepPoint = predictedPlayer + new Vector2(
                (float)System.Math.Sin(orbit) * 390f,
                -300f + (float)System.Math.Sin(orbit * 1.7f) * 95f
            );

            Vector2 toSweepPoint = sweepPoint - NPC.Center;
            Vector2 tangent = new Vector2(
                (float)System.Math.Cos(orbit),
                (float)System.Math.Cos(orbit * 1.7f) * 0.32f
            ).SafeNormalize(Vector2.UnitX);

            Vector2 desiredVelocity =
                toSweepPoint.SafeNormalize(Vector2.UnitX) * (_phaseTwo ? 15f : 13f) +
                tangent * (_phaseTwo ? 12f : 10f);

            float airSpeedLimit = _phaseTwo ? 29f : 26f;
            if (desiredVelocity.Length() > airSpeedLimit)
                desiredVelocity = desiredVelocity.SafeNormalize(Vector2.UnitX) * airSpeedLimit;

            SteerVelocity(
                desiredVelocity.SafeNormalize(NPC.velocity.SafeNormalize(Vector2.UnitX)) * BossMovementSpeed,
                0.14f,
                0.055f
            );

            // Keep the original airborne attack timing, counts, and patterns.
            if (ClaimAttackEvent(512, t, 28))
                SpawnSandFan(target, _phaseTwo ? 10 : 8, 1.45f, _phaseTwo ? 9.4f : 8.7f, 0);
            if (ClaimAttackEvent(1024, t, 58))
                SpawnSandFan(target, _phaseTwo ? 9 : 7, 1.15f, _phaseTwo ? 9.8f : 9.0f, 0);
            if (ClaimAttackEvent(2048, t, 125))
                SpawnSandBlastSpread(_phaseTwo ? 20 : 16, _phaseTwo ? 10f : 9f);
            if (ClaimAttackEvent(4096, t, 220))
                SpawnSandFan(target, _phaseTwo ? 10 : 8, 1.6f, _phaseTwo ? 9.5f : 8.8f, 0);
            if (ClaimAttackEvent(8192, t, 330))
                SpawnSandBlastSpread(_phaseTwo ? 20 : 16, _phaseTwo ? 10.2f : 9.2f);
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
            Vector2 fallback = leader.velocity.SafeNormalize(
                head.direction >= 0 ? Vector2.UnitX : -Vector2.UnitX
            );
            Vector2 forward = toLeader.SafeNormalize(fallback);

            float spacing = leaderIndex == head.whoAmI
                ? VoidborneBoss.HeadToFirstSegmentSpacing
                : (leader.width + NPC.width) * VoidborneBoss.SegmentSpacingFactor;

            // Exact link spacing prevents accumulated lag and surface-stuck tails.
            // Each segment follows the link immediately ahead of it.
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