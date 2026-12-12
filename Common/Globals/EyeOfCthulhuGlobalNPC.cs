using System;
using System.IO;
using Hoverteble.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Hoverteble.Common.Globals
{
    // Replaces only the Eye of Cthulhu's second-form AI.
    // Its original vanilla AI and transformation remain active through phase one.
    public sealed class EyeOfCthulhuGlobalNPC : GlobalNPC
    {
        private const float PhaseTwoMoveSpeed = 18f;
        private const float PhaseTwoRushSpeed = 34f;
        private const float FinalRushSpeed = 34f;

        private bool _phaseTwo;
        private int _phaseTwoFrameTimer;
        private int _phaseTwoFrame;
        private int _phaseOneAttackTimer;
        private int _phaseOneSpinTimer;
        private float _phaseOneSpinAngle;

        private int _phaseTwoState;
        private int _stateTimer;
        private float _spinAngle;
        private float _spinSpeed;
        private Vector2 _rushDirection;
        private Vector2 _rushAlignPosition;
        private int _bloodShotsFired;
        private bool _useNormalDashNext;

        private bool _finalStarted;
        private bool _finalComplete;
        private int _finalRushIndex;
        private int _finalStage;
        private int _finalStageTimer;
        private Vector2 _finalTarget;
        private Vector2 _finalStart;
        private Vector2 _finalDirection;
        private Vector2 _finalAlignPosition;
        private int _finalBurstCount;

        // Fifteen approaches using only the horizontal and vertical axes.
        private static readonly Vector2[] FinalRushOffsets =
        {
            new Vector2(0f, -1f),  // Above
            new Vector2(0f, 1f),   // Below
            new Vector2(1f, 0f),   // Front
            new Vector2(-1f, 0f),  // Behind
            new Vector2(0f, -1f),
            new Vector2(1f, 0f),
            new Vector2(0f, 1f),
            new Vector2(-1f, 0f),
            new Vector2(0f, -1f),
            new Vector2(-1f, 0f),
            new Vector2(0f, 1f),
            new Vector2(1f, 0f),
            new Vector2(0f, -1f),
            new Vector2(0f, 1f),
            new Vector2(-1f, 0f)
        };

        public override bool InstancePerEntity => true;

        public override bool AppliesToEntity(NPC entity, bool lateInstantiation)
        {
            return entity.type == NPCID.EyeofCthulhu;
        }

        public override void SendExtraAI(NPC npc, BitWriter bitWriter, BinaryWriter writer)
        {
            writer.Write(_phaseTwo);
            writer.Write(_phaseTwoFrameTimer);
            writer.Write(_phaseTwoFrame);
            writer.Write(_phaseOneAttackTimer);
            writer.Write(_phaseOneSpinTimer);
            writer.Write(_phaseOneSpinAngle);
            writer.Write(_phaseTwoState);
            writer.Write(_stateTimer);
            writer.Write(_spinAngle);
            writer.Write(_spinSpeed);
            writer.Write(_rushDirection.X);
            writer.Write(_rushDirection.Y);
            writer.Write(_rushAlignPosition.X);
            writer.Write(_rushAlignPosition.Y);
            writer.Write(_bloodShotsFired);
            writer.Write(_useNormalDashNext);

            writer.Write(_finalStarted);
            writer.Write(_finalComplete);
            writer.Write(_finalRushIndex);
            writer.Write(_finalStage);
            writer.Write(_finalStageTimer);
            writer.Write(_finalTarget.X);
            writer.Write(_finalTarget.Y);
            writer.Write(_finalStart.X);
            writer.Write(_finalStart.Y);
            writer.Write(_finalDirection.X);
            writer.Write(_finalDirection.Y);
            writer.Write(_finalAlignPosition.X);
            writer.Write(_finalAlignPosition.Y);
            writer.Write(_finalBurstCount);
        }

        public override void ReceiveExtraAI(NPC npc, BitReader bitReader, BinaryReader reader)
        {
            _phaseTwo = reader.ReadBoolean();
            _phaseTwoFrameTimer = reader.ReadInt32();
            _phaseTwoFrame = reader.ReadInt32();
            _phaseOneAttackTimer = reader.ReadInt32();
            _phaseOneSpinTimer = reader.ReadInt32();
            _phaseOneSpinAngle = reader.ReadSingle();
            _phaseTwoState = reader.ReadInt32();
            _stateTimer = reader.ReadInt32();
            _spinAngle = reader.ReadSingle();
            _spinSpeed = reader.ReadSingle();
            _rushDirection = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            _rushAlignPosition = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            _bloodShotsFired = reader.ReadInt32();
            _useNormalDashNext = reader.ReadBoolean();

            _finalStarted = reader.ReadBoolean();
            _finalComplete = reader.ReadBoolean();
            _finalRushIndex = reader.ReadInt32();
            _finalStage = reader.ReadInt32();
            _finalStageTimer = reader.ReadInt32();
            _finalTarget = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            _finalStart = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            _finalDirection = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            _finalAlignPosition = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            _finalBurstCount = reader.ReadInt32();
        }

        public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
        {
            if (!_phaseTwo)
            {
                // Hold the Eye exactly at the phase threshold. This also blocks
                // extra same-tick hits from killing it before PreAI can switch forms.
                int phaseOneThreshold = npc.lifeMax / 2;
                if (npc.life > phaseOneThreshold)
                    modifiers.SetMaxDamage(npc.life - phaseOneThreshold);
                else
                    modifiers.SetMaxDamage(0);

                return;
            }

            if (!_finalStarted && npc.life > 1)
                modifiers.SetMaxDamage(npc.life - 1);
        }

        public override bool CheckDead(NPC npc)
        {
            if (!_phaseTwo)
                return true;

            if (_finalStarted && !_finalComplete)
            {
                npc.life = 1;
                npc.dontTakeDamage = true;
                return false;
            }

            if (!_finalStarted)
            {
                BeginFinalSequence(npc);
                return false;
            }

            return true;
        }

        public override bool PreAI(NPC npc)
        {
            if (!_phaseTwo && npc.life > npc.lifeMax / 2)
            {
                RunFirstPhaseEyeSpin(npc);
                return true;
            }

            if (!_phaseTwo && npc.life <= npc.lifeMax / 2)
            {
                _phaseTwo = true;
                _phaseTwoFrameTimer = 0;
                _phaseTwoFrame = 0;
                _phaseTwoState = 0;
                _stateTimer = 0;
                _spinSpeed = 0f;
                _bloodShotsFired = 0;
                npc.netUpdate = true;

                // Let vanilla process the half-health transform this single tick.
                // The following tick is controlled by this new phase-two AI.
                return true;
            }

            if (!_phaseTwo)
                return true;

            npc.TargetClosest(false);
            if (npc.target < 0 || npc.target >= Main.maxPlayers ||
                !Main.player[npc.target].active || Main.player[npc.target].dead)
            {
                npc.TargetClosest(false);
                if (npc.target < 0 || npc.target >= Main.maxPlayers ||
                    !Main.player[npc.target].active || Main.player[npc.target].dead)
                {
                    npc.timeLeft = 30;
                    npc.velocity.Y = MathHelper.Min(npc.velocity.Y - 0.15f, -2f);
                    return false;
                }
            }

            Player target = Main.player[npc.target];
            npc.timeLeft = 600;
            npc.noGravity = true;
            npc.noTileCollide = true;

            if (_phaseTwo && npc.life <= 1 && !_finalStarted)
                BeginFinalSequence(npc);

            if (_finalStarted)
            {
                RunFinalSequence(npc, target);
                return false;
            }

            RunSecondPhase(npc, target);
            return false;
        }

        public override void PostAI(NPC npc)
        {
            if (!_phaseTwo && _phaseOneSpinTimer > 0)
                npc.rotation = _phaseOneSpinAngle;
        }

        public override void FindFrame(NPC npc, int frameHeight)
        {
            if (npc.type != NPCID.EyeofCthulhu || !_phaseTwo || frameHeight <= 0)
                return;

            // NPC_4 has six frames total: frames 0-2 are the closed-eye form,
            // and frames 3-5 are the open-mouth second form.
            _phaseTwoFrameTimer++;
            if (_phaseTwoFrameTimer >= 7)
            {
                _phaseTwoFrameTimer = 0;
                _phaseTwoFrame = (_phaseTwoFrame + 1) % 3;
            }

            npc.frame.Y = (3 + _phaseTwoFrame) * frameHeight;
        }

        private void RunFirstPhaseEyeSpin(NPC npc)
        {
            _phaseOneAttackTimer++;

            if (_phaseOneAttackTimer == 180)
            {
                _phaseOneSpinTimer = 42;
                _phaseOneSpinAngle = npc.rotation;
                npc.netUpdate = true;
            }

            if (_phaseOneSpinTimer > 0)
            {
                _phaseOneSpinAngle -= 0.42f;
                _phaseOneSpinTimer--;
            }

            if (_phaseOneAttackTimer == 222)
                SpawnServantEyeVolley(npc, 10);

            if (_phaseOneAttackTimer >= 420)
            {
                _phaseOneAttackTimer = 0;
                _phaseOneSpinTimer = 0;
                npc.netUpdate = true;
            }
        }

        private void SpawnServantEyeVolley(NPC npc, int count)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient ||
                npc.target < 0 || npc.target >= Main.maxPlayers)
                return;

            Player target = Main.player[npc.target];
            if (!target.active || target.dead)
                return;

            Vector2 aim = (target.Center - npc.Center).SafeNormalize(Vector2.UnitX);
            float baseAngle = aim.ToRotation();

            for (int i = 0; i < count; i++)
            {
                float t = count <= 1 ? 0.5f : i / (float)(count - 1);
                float angle = baseAngle + MathHelper.Lerp(-0.75f, 0.75f, t);
                Vector2 direction = angle.ToRotationVector2();
                Vector2 spawnPosition = npc.Center + direction * 42f;

                int servantIndex = NPC.NewNPC(
                    npc.GetSource_FromAI(),
                    (int)spawnPosition.X,
                    (int)spawnPosition.Y,
                    NPCID.ServantofCthulhu
                );

                if (servantIndex < 0 || servantIndex >= Main.maxNPCs)
                    continue;

                NPC servant = Main.npc[servantIndex];
                servant.velocity = direction * 6.5f;
                servant.target = npc.target;
                servant.netUpdate = true;
                NetMessage.SendData(MessageID.SyncNPC, number: servantIndex);
            }
        }

        private void PlayDashSound(NPC npc, bool stronger = false)
        {
            if (Main.netMode == NetmodeID.Server)
                return;

            SoundEngine.PlaySound(
                stronger ? SoundID.DD2_WyvernScream : SoundID.DD2_WyvernDiveDown,
                npc.Center
            );
        }

        private void RunSecondPhase(NPC npc, Player target)
        {
            switch (_phaseTwoState)
            {
                // Attack one: orbit the player while continuously looking at them.
                // The orbit slows down, then the Eye rushes along its locked gaze.
                case 0:
                {
                    if (_stateTimer == 0)
                    {
                        _spinAngle = (npc.Center - target.Center).ToRotation();
                        // Start with a shallow arc instead of a full 360-degree loop.
                        _spinSpeed = 0.025f;
                    }

                    // The Eye keeps looking at the player while it moves around them.
                    // When the player is moving, reduce the orbit's angular progress
                    // so the Eye prioritizes following instead of completing a full lap.
                    float playerMoveFactor = MathHelper.Clamp(target.velocity.Length() / 7f, 0f, 1f);
                    float followFactor = MathHelper.Lerp(1f, 0.45f, playerMoveFactor);
                    _spinAngle += _spinSpeed * followFactor;
                    _spinSpeed = MathHelper.Max(0.010f, _spinSpeed - 0.00010f);

                    // Lead the moving player slightly so the orbit follows their
                    // current travel direction instead of constantly trailing behind.
                    Vector2 followCenter = target.Center + target.velocity * 3f;
                    Vector2 orbitPoint = followCenter +
                        _spinAngle.ToRotationVector2() * 340f;
                    float followSpeed = PhaseTwoMoveSpeed +
                        MathHelper.Clamp(target.velocity.Length() * 0.45f, 0f, 4f);
                    MoveToward(npc, orbitPoint, followSpeed, 0.20f);
                    FacePoint(npc, target.Center);

                    _stateTimer++;
                    if (_stateTimer >= 150)
                    {
                        _rushDirection = GetCardinalDirection(
                            target.Center - npc.Center,
                            npc.velocity
                        );

                        _rushAlignPosition = npc.Center;
                        if (_rushDirection.X != 0f)
                            _rushAlignPosition.Y = target.Center.Y;
                        else
                            _rushAlignPosition.X = target.Center.X;

                        _phaseTwoState = 3;
                        _stateTimer = 0;
                        npc.netUpdate = true;
                        npc.netUpdate = true;
                    }
                    break;
                }

                // Keep the alignment tied to the player's current position.
                // The dash commits immediately when alignment is reached, so it
                // never rushes toward a position that has been empty for a while.
                case 3:
                {
                    if (_rushDirection.X != 0f)
                        _rushAlignPosition = new Vector2(npc.Center.X, target.Center.Y);
                    else
                        _rushAlignPosition = new Vector2(target.Center.X, npc.Center.Y);

                    MoveToward(npc, _rushAlignPosition, PhaseTwoMoveSpeed * 1.35f, 0.34f);
                    FacePoint(npc, target.Center);
                    _stateTimer++;

                    if (Vector2.DistanceSquared(npc.Center, _rushAlignPosition) <= 12f * 12f ||
                        _stateTimer >= 18)
                    {
                        // Snap only the perpendicular coordinate; the attack itself
                        // remains a clean horizontal/vertical line through the player.
                        if (_rushDirection.X != 0f)
                        {
                            npc.Center = new Vector2(npc.Center.X, target.Center.Y);
                            _rushDirection = target.Center.X >= npc.Center.X
                                ? Vector2.UnitX
                                : -Vector2.UnitX;
                        }
                        else
                        {
                            npc.Center = new Vector2(target.Center.X, npc.Center.Y);
                            _rushDirection = target.Center.Y >= npc.Center.Y
                                ? Vector2.UnitY
                                : -Vector2.UnitY;
                        }

                        _phaseTwoState = 1;
                        _stateTimer = 0;
                        npc.velocity = _rushDirection * PhaseTwoRushSpeed;
                        FaceDirection(npc, _rushDirection);
                        PlayDashSound(npc, true);
                        npc.netUpdate = true;
                    }
                    break;
                }

                // Straight rush toward the aligned player's position. The dash
                // keeps the locked axis and does not bend after it begins.
                case 1:
                {
                    npc.velocity = _rushDirection * PhaseTwoRushSpeed;
                    FaceDirection(npc, _rushDirection);

                    _stateTimer++;
                    if (_stateTimer >= 52)
                    {
                        _phaseTwoState = 2;
                        _stateTimer = 0;
                        _bloodShotsFired = 0;
                        npc.netUpdate = true;
                    }
                    break;
                }

                // Attack two: six separate BloodShot projectiles in a straight line
                // toward the player's current position, fired at a fixed interval.
                case 2:
                {
                    Vector2 toPlayer = (target.Center - npc.Center)
                        .SafeNormalize(Vector2.UnitX);
                    Vector2 lateral = new Vector2(-toPlayer.Y, toPlayer.X);
                    if (Vector2.Dot(lateral, npc.velocity) < 0f)
                        lateral = -lateral;

                    MoveToward(npc, npc.Center + lateral * 180f, 10f, 0.08f);
                    FacePoint(npc, target.Center);

                    if (_bloodShotsFired < 6 && _stateTimer % 12 == 0)
                    {
                        const float bloodSpeed = 10.5f;
                        Vector2 spawnPosition = GetOrbitingSpawnPosition(
                            npc,
                            _bloodShotsFired,
                            6,
                            30f,
                            _stateTimer * 0.035f
                        );
                        Vector2 bloodDirection = (target.Center - spawnPosition)
                            .SafeNormalize(Vector2.UnitX);
                        SpawnBlood(npc, spawnPosition, bloodDirection * bloodSpeed, 20, 26);
                        _bloodShotsFired++;
                    }

                    _stateTimer++;
                    if (_bloodShotsFired >= 6 && _stateTimer >= 72)
                    {
                        _phaseTwoState = 4;
                        _stateTimer = 0;
                        _bloodShotsFired = 0;
                        npc.netUpdate = true;
                    }
                    break;
                }

                // Alternate attack: short alignment followed by a direct normal dash.
                // The player's position is refreshed during alignment, then locked.
                case 4:
                {
                    if (_stateTimer == 0)
                    {
                        _rushDirection = GetCardinalDirection(
                            target.Center - npc.Center,
                            npc.velocity
                        );
                    }

                    if (_rushDirection.X != 0f)
                        _rushAlignPosition = new Vector2(npc.Center.X, target.Center.Y);
                    else
                        _rushAlignPosition = new Vector2(target.Center.X, npc.Center.Y);

                    MoveToward(npc, _rushAlignPosition, PhaseTwoMoveSpeed * 1.4f, 0.36f);
                    FacePoint(npc, target.Center);
                    _stateTimer++;

                    if (Vector2.DistanceSquared(npc.Center, _rushAlignPosition) <= 12f * 12f ||
                        _stateTimer >= 18)
                    {
                        if (_rushDirection.X != 0f)
                        {
                            npc.Center = new Vector2(npc.Center.X, target.Center.Y);
                            _rushDirection = target.Center.X >= npc.Center.X
                                ? Vector2.UnitX
                                : -Vector2.UnitX;
                        }
                        else
                        {
                            npc.Center = new Vector2(target.Center.X, npc.Center.Y);
                            _rushDirection = target.Center.Y >= npc.Center.Y
                                ? Vector2.UnitY
                                : -Vector2.UnitY;
                        }

                        _phaseTwoState = 5;
                        _stateTimer = 0;
                        npc.velocity = _rushDirection * PhaseTwoRushSpeed;
                        FaceDirection(npc, _rushDirection);
                        PlayDashSound(npc);
                        npc.netUpdate = true;
                    }
                    break;
                }

                case 5:
                {
                    npc.velocity = _rushDirection * PhaseTwoRushSpeed;
                    FaceDirection(npc, _rushDirection);
                    _stateTimer++;

                    if (_stateTimer >= 38)
                    {
                        _phaseTwoState = 6;
                        _stateTimer = 0;
                        _bloodShotsFired = 0;
                        npc.netUpdate = true;
                    }
                    break;
                }

                // An extra fan-shaped blood pattern from changing muzzle points.
                case 6:
                {
                    FacePoint(npc, target.Center);
                    MoveToward(
                        npc,
                        target.Center + new Vector2(-target.direction * 260f, -180f),
                        PhaseTwoMoveSpeed,
                        0.10f
                    );

                    if (_bloodShotsFired < 8 && _stateTimer % 6 == 0)
                    {
                        float spreadT = _bloodShotsFired / 7f;
                        float spreadAngle = MathHelper.Lerp(-0.72f, 0.72f, spreadT);
                        Vector2 muzzle = GetOrbitingSpawnPosition(
                            npc,
                            _bloodShotsFired,
                            8,
                            42f,
                            _stateTimer * 0.045f
                        );
                        Vector2 aim = (target.Center - muzzle)
                            .SafeNormalize(Vector2.UnitX)
                            .RotatedBy(spreadAngle);

                        float shotSpeed = 9.4f + (_bloodShotsFired % 3) * 0.8f;
                        SpawnBlood(npc, muzzle, aim * shotSpeed, 18, 24);
                        _bloodShotsFired++;
                    }

                    _stateTimer++;
                    if (_bloodShotsFired >= 8 && _stateTimer >= 54)
                    {
                        _phaseTwoState = 0;
                        _stateTimer = 0;
                        _spinSpeed = 0f;
                        npc.netUpdate = true;
                    }
                    break;
                }
            }
        }

        private void BeginFinalSequence(NPC npc)
        {
            _finalStarted = true;
            _finalComplete = false;
            _finalRushIndex = 0;
            _finalStage = 0;
            _finalStageTimer = 0;
            _finalTarget = Vector2.Zero;
            _finalStart = Vector2.Zero;
            _finalDirection = Vector2.Zero;
            _finalAlignPosition = Vector2.Zero;
            _finalBurstCount = 0;

            npc.life = 1;
            npc.dontTakeDamage = true;
            npc.velocity *= 0.35f;
            npc.netUpdate = true;

            if (Main.netMode != NetmodeID.Server)
                Main.NewText("The Eye of Cthulhu enters its final blood frenzy!", new Color(220, 45, 65));
        }

        private void RunFinalSequence(NPC npc, Player target)
        {
            if (_finalComplete)
            {
                npc.dontTakeDamage = false;
                npc.life = 1;
                return;
            }

            npc.dontTakeDamage = true;
            npc.life = 1;

            // Stage 0: approach a cardinal starting point, following the player's
            // current position until the moment the dash begins.
            if (_finalStage == 0)
            {
                Vector2 offset = FinalRushOffsets[_finalRushIndex % FinalRushOffsets.Length];
                _finalTarget = target.Center;
                _finalStart = _finalTarget + offset * 420f;

                MoveToward(npc, _finalStart, 30f, 0.26f);
                FacePoint(npc, target.Center);
                _finalStageTimer++;

                if (Vector2.DistanceSquared(npc.Center, _finalStart) <= 82f * 82f ||
                    _finalStageTimer >= 42)
                {
                    _finalTarget = target.Center;

                    if (offset.X != 0f)
                    {
                        npc.Center = new Vector2(npc.Center.X, _finalTarget.Y);
                        _finalDirection = _finalTarget.X >= npc.Center.X
                            ? Vector2.UnitX
                            : -Vector2.UnitX;
                    }
                    else
                    {
                        npc.Center = new Vector2(_finalTarget.X, npc.Center.Y);
                        _finalDirection = _finalTarget.Y >= npc.Center.Y
                            ? Vector2.UnitY
                            : -Vector2.UnitY;
                    }

                    _finalStage = 1;
                    _finalStageTimer = 0;
                    npc.velocity = _finalDirection * FinalRushSpeed;
                    FaceDirection(npc, _finalDirection);
                    PlayDashSound(npc, true);
                    npc.netUpdate = true;
                }

                return;
            }

            // Stage 1: locked-axis dash. Look along the dash instead of over
            // the shoulder toward the player.
            if (_finalStage == 1)
            {
                npc.velocity = _finalDirection * FinalRushSpeed;
                FaceDirection(npc, _finalDirection);
                _finalStageTimer++;

                if (_finalStageTimer >= 52)
                {
                    _finalRushIndex++;
                    _finalStageTimer = 0;

                    if (_finalRushIndex >= 15)
                    {
                        _finalStage = 4;
                    }
                    else
                    {
                        // A short recovery between dashes makes each rush distinct.
                        _finalStage = 3;
                    }

                    npc.velocity *= 0.25f;
                    npc.netUpdate = true;
                }

                return;
            }

            // Stage 3: keep a deliberate recovery between final rushes. After
            // every third rush, resume the regular second-phase attack cycle so
            // the final dash sequence and the Eye's normal phase-two attacks blend.
            if (_finalStage == 3)
            {
                bool blendNormalPhase = _finalRushIndex > 0 && _finalRushIndex % 3 == 0;

                if (blendNormalPhase)
                {
                    RunSecondPhase(npc, target);
                }
                else
                {
                    npc.velocity *= 0.72f;
                    FacePoint(npc, target.Center);
                }

                _finalStageTimer++;
                int recoveryDuration = blendNormalPhase ? 120 : 20;

                if (_finalStageTimer >= recoveryDuration)
                {
                    npc.velocity = Vector2.Zero;
                    _finalStage = _finalRushIndex >= 15 ? 4 : 0;
                    _finalStageTimer = 0;
                    npc.netUpdate = true;
                }

                return;
            }

            // Stage 4: preserve the original ten radial blood waves at one HP.
            // Only the number of projectiles per wave is increased from 24 to 50.
            if (_finalStage == 4)
            {
                npc.velocity = Vector2.Zero;
                FacePoint(npc, target.Center);
                _finalStageTimer++;

                if (_finalBurstCount < 10 && _finalStageTimer >= 24)
                {
                    SpawnBloodBurst(npc, 50, 8.5f);
                    _finalBurstCount++;
                    _finalStageTimer = 0;
                    npc.netUpdate = true;
                }

                if (_finalBurstCount >= 10)
                {
                    _finalStage = 5;
                    _finalStageTimer = 0;
                    npc.netUpdate = true;
                }

                return;
            }

            // Stage 5: final hold, then normal Terraria death/loot processing.
            if (_finalStage == 5)
            {
                npc.velocity = Vector2.Zero;
                FacePoint(npc, target.Center);
                _finalStageTimer++;

                if (_finalStageTimer >= 36 && Main.netMode != NetmodeID.MultiplayerClient)
                {
                    _finalComplete = true;
                    npc.life = 1;
                    npc.dontTakeDamage = false;
                    npc.netUpdate = true;

                    NPC.HitInfo finishingHit = new NPC.HitInfo
                    {
                        Damage = npc.lifeMax * 10,
                        HitDirection = 0,
                        Crit = true,
                        InstantKill = true
                    };

                    npc.StrikeNPC(finishingHit, false, true);
                    NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
                }
            }
        }

        private Vector2 GetCardinalDirection(Vector2 direction, Vector2 fallback)
        {
            if (direction.LengthSquared() < 0.001f)
                direction = fallback;

            if (direction.LengthSquared() < 0.001f)
                return Vector2.UnitX;

            direction.Normalize();

            if (Math.Abs(direction.X) >= Math.Abs(direction.Y))
                return direction.X >= 0f ? Vector2.UnitX : -Vector2.UnitX;

            return direction.Y >= 0f ? Vector2.UnitY : -Vector2.UnitY;
        }

        private void MoveToward(NPC npc, Vector2 destination, float speed, float acceleration)
        {
            Vector2 offset = destination - npc.Center;
            if (offset.LengthSquared() < 1f)
                return;

            Vector2 desiredVelocity = offset.SafeNormalize(Vector2.UnitX) * speed;
            npc.velocity = Vector2.Lerp(npc.velocity, desiredVelocity, acceleration);
        }

        private void FacePoint(NPC npc, Vector2 point)
        {
            FaceDirection(npc, point - npc.Center);
        }

        private void FaceDirection(NPC npc, Vector2 direction)
        {
            if (direction.LengthSquared() < 0.01f)
                return;

            direction = direction.SafeNormalize(Vector2.UnitX);

            // Vanilla Eye of Cthulhu keeps its original horizontal sprite orientation
            // (spriteDirection = -1) and turns using rotation only. Flipping the
            // sprite from direction.X mirrors the pupil and makes it look backward.
            npc.direction = direction.X >= 0f ? 1 : -1;
            npc.spriteDirection = -1;

            // The Eye sprite's forward axis is vertical in its texture.
            // This matches vanilla's velocity.ToRotation() - Pi/2 charge rotation.
            npc.rotation = direction.ToRotation() - MathHelper.PiOver2;
        }

        private Vector2 GetOrbitingSpawnPosition(
            NPC npc,
            int projectileIndex,
            int projectileCount,
            float radius,
            float rotationOffset)
        {
            float angle = MathHelper.TwoPi * projectileIndex / Math.Max(1, projectileCount) +
                rotationOffset;

            float ellipseX = (float)Math.Cos(angle) * radius;
            float ellipseY = (float)Math.Sin(angle) * radius * 0.72f;
            return npc.Center + new Vector2(ellipseX, ellipseY);
        }

        private void SpawnBlood(
            NPC npc,
            Vector2 spawnPosition,
            Vector2 velocity,
            int baseDamage,
            int expertDamage)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            int damage = npc.GetAttackDamage_ForProjectiles(baseDamage, expertDamage);
            int index = Projectile.NewProjectile(
                npc.GetSource_FromAI(),
                spawnPosition,
                velocity,
                ModContent.ProjectileType<VoidborneBloodProjectile>(),
                damage,
                0f,
                Main.myPlayer
            );

            if (index >= 0 && index < Main.maxProjectiles)
                Main.projectile[index].netUpdate = true;
        }

        private void SpawnBloodBurst(NPC npc, int count, float speed)
        {
            // Show a visible red particle burst on every graphical peer. The
            // damaging BloodShot projectiles are created by the server below.
            float waveRotation = _finalBurstCount * 0.19f;

            for (int i = 0; i < count; i++)
            {
                float angle = MathHelper.TwoPi * i / count + waveRotation;
                Vector2 direction = angle.ToRotationVector2();

                float radius = 22f + (i % 4) * 9f;
                Vector2 spawnPosition = npc.Center + direction * radius;
                float speedMultiplier = 0.82f + (i % 5) * 0.085f;
                Vector2 velocity = direction * (speed * speedMultiplier);

                if (Main.netMode != NetmodeID.Server)
                {
                    Dust bloodParticle = Dust.NewDustPerfect(
                        spawnPosition,
                        DustID.Blood,
                        velocity * 0.72f,
                        0,
                        default,
                        1.65f
                    );
                    bloodParticle.noGravity = true;
                    bloodParticle.fadeIn = 1.1f;
                }

                // SpawnBlood ignores multiplayer clients and creates exactly
                // one damaging projectile for each of the 50 radial directions.
                SpawnBlood(npc, spawnPosition, velocity, 18, 24);
            }
        }
    }
}
