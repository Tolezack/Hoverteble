using System.IO;
using Hoverteble.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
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
        private int _phaseOneAttackTimer;
        private int _phaseOneSpinTimer;
        private float _phaseOneSpinAngle;

        private int _phaseTwoState;
        private int _stateTimer;
        private float _spinAngle;
        private float _spinSpeed;
        private Vector2 _rushDirection;
        private int _bloodShotsFired;

        private bool _finalStarted;
        private bool _finalComplete;
        private int _finalRushIndex;
        private int _finalStage;
        private int _finalStageTimer;
        private Vector2 _finalTarget;
        private Vector2 _finalStart;
        private Vector2 _finalDirection;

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
            writer.Write(_phaseOneAttackTimer);
            writer.Write(_phaseOneSpinTimer);
            writer.Write(_phaseOneSpinAngle);
            writer.Write(_phaseTwoState);
            writer.Write(_stateTimer);
            writer.Write(_spinAngle);
            writer.Write(_spinSpeed);
            writer.Write(_rushDirection.X);
            writer.Write(_rushDirection.Y);
            writer.Write(_bloodShotsFired);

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
        }

        public override void ReceiveExtraAI(NPC npc, BitReader bitReader, BinaryReader reader)
        {
            _phaseTwo = reader.ReadBoolean();
            _phaseOneAttackTimer = reader.ReadInt32();
            _phaseOneSpinTimer = reader.ReadInt32();
            _phaseOneSpinAngle = reader.ReadSingle();
            _phaseTwoState = reader.ReadInt32();
            _stateTimer = reader.ReadInt32();
            _spinAngle = reader.ReadSingle();
            _spinSpeed = reader.ReadSingle();
            _rushDirection = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            _bloodShotsFired = reader.ReadInt32();

            _finalStarted = reader.ReadBoolean();
            _finalComplete = reader.ReadBoolean();
            _finalRushIndex = reader.ReadInt32();
            _finalStage = reader.ReadInt32();
            _finalStageTimer = reader.ReadInt32();
            _finalTarget = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            _finalStart = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            _finalDirection = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        }

        public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
        {
            if (!_phaseTwo)
            {
                // Stop the first phase exactly at half health, so a strong hit
                // cannot skip the vanilla transition into the Eye's second form.
                int phaseOneThreshold = npc.lifeMax / 2;
                if (npc.life > phaseOneThreshold)
                    modifiers.SetMaxDamage(npc.life - phaseOneThreshold);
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
                _phaseOneSpinAngle += 0.42f;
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
                        _spinSpeed = 0.068f;
                    }

                    _spinAngle += _spinSpeed;
                    _spinSpeed = MathHelper.Max(0.012f, _spinSpeed - 0.00030f);

                    Vector2 orbitPoint = target.Center +
                        _spinAngle.ToRotationVector2() * 340f;
                    MoveToward(npc, orbitPoint, PhaseTwoMoveSpeed, 0.16f);
                    FacePoint(npc, target.Center);

                    _stateTimer++;
                    if (_stateTimer >= 190)
                    {
                        _rushDirection = GetCardinalDirection(
                            target.Center - npc.Center,
                            npc.velocity
                        );

                        _phaseTwoState = 1;
                        _stateTimer = 0;
                        npc.velocity = _rushDirection * PhaseTwoRushSpeed;
                        npc.netUpdate = true;
                    }
                    break;
                }

                // Straight rush toward the direction the Eye was looking when
                // the spin stopped. The target is not tracked during this dash.
                case 1:
                {
                    npc.velocity = _rushDirection * PhaseTwoRushSpeed;
                    FacePoint(npc, target.Center);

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
                        float distance = Vector2.Distance(npc.Center, target.Center);
                        float leadFrames = MathHelper.Clamp(distance / bloodSpeed, 0f, 18f);
                        Vector2 predictedPosition = target.Center + target.velocity * leadFrames;
                        Vector2 bloodDirection = (predictedPosition - npc.Center)
                            .SafeNormalize(Vector2.UnitX);
                        SpawnBlood(npc, bloodDirection * bloodSpeed, 20, 26);
                        _bloodShotsFired++;
                    }

                    _stateTimer++;
                    if (_bloodShotsFired >= 6 && _stateTimer >= 72)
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

            // Each of the fifteen rushes begins from a different side of the
            // player's captured position: above, below, front, behind, and diagonals.
            if (_finalStage == 0)
            {
                if (_finalStageTimer == 0)
                {
                    _finalTarget = target.Center;
                    Vector2 offset = FinalRushOffsets[_finalRushIndex % FinalRushOffsets.Length];
                    _finalStart = _finalTarget + offset * 540f;
                    npc.netUpdate = true;
                }

                MoveToward(npc, _finalStart, 22f, 0.18f);
                FacePoint(npc, target.Center);
                _finalStageTimer++;

                if (Vector2.DistanceSquared(npc.Center, _finalStart) <= 72f * 72f ||
                    _finalStageTimer >= 64)
                {
                    _finalDirection = GetCardinalDirection(
                        _finalTarget - npc.Center,
                        npc.velocity
                    );
                    _finalStage = 1;
                    _finalStageTimer = 0;
                    npc.velocity = _finalDirection * FinalRushSpeed;
                    npc.netUpdate = true;
                }

                return;
            }

            if (_finalStage == 1)
            {
                // Locked straight-line dash through the point selected for this rush.
                npc.velocity = _finalDirection * FinalRushSpeed;
                FacePoint(npc, target.Center);
                _finalStageTimer++;

                if (_finalStageTimer >= 52)
                {
                    _finalRushIndex++;
                    _finalStageTimer = 0;

                    if (_finalRushIndex >= 15)
                        _finalStage = 2;
                    else
                        _finalStage = 0;

                    npc.netUpdate = true;
                }

                return;
            }

            // Stop after the fifteenth rush and release a full 360-degree blood burst.
            npc.velocity = Vector2.Lerp(npc.velocity, Vector2.Zero, 0.22f);
            _finalStageTimer++;

            if (_finalStageTimer >= 24)
            {
                npc.velocity = Vector2.Zero;
                SpawnBloodBurst(npc, 48, 8.5f);
                _finalComplete = true;
                _finalStageTimer = 0;
                npc.life = 1;
                npc.dontTakeDamage = false;
                npc.netUpdate = true;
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
            Vector2 direction = point - npc.Center;
            if (direction.LengthSquared() < 0.01f)
                return;

            FaceDirection(npc, direction.SafeNormalize(Vector2.UnitX));
        }

        private void FaceDirection(NPC npc, Vector2 direction)
        {
            if (direction.LengthSquared() < 0.01f)
                return;

            direction = direction.SafeNormalize(Vector2.UnitX);
            npc.direction = direction.X >= 0f ? 1 : -1;
            npc.spriteDirection = npc.direction;
            npc.rotation = direction.ToRotation() + MathHelper.PiOver2;
        }

        private void SpawnBlood(NPC npc, Vector2 velocity, int baseDamage, int expertDamage)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            int damage = npc.GetAttackDamage_ForProjectiles(baseDamage, expertDamage);
            int index = Projectile.NewProjectile(
                npc.GetSource_FromAI(),
                npc.Center,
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
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            int damage = npc.GetAttackDamage_ForProjectiles(18, 24);
            for (int i = 0; i < count; i++)
            {
                float angle = MathHelper.TwoPi * i / count;
                SpawnBlood(npc, angle.ToRotationVector2() * speed, 18, 24);
            }
        }
    }
}
