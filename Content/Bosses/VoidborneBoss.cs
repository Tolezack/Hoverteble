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
        private const float SegmentSpacingFactor = 0.33f;
        private const float HeadToFirstSegmentSpacing = 18f;
        private const int ScourgeCycleDuration = 480;
        private const int PhaseTwoScourgeCycleDuration = 440;

        private int _attackTimer;
        private bool _phaseTwo;
        private bool _segmentsSpawned;
        private bool _isBurrowed;
        private bool _groundBurrowActive;
        private bool _isEnraged;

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
            writer.Write(_phaseTwo);
            writer.Write(_segmentsSpawned);
            writer.Write(_isBurrowed);
            writer.Write(_groundBurrowActive);
            writer.Write(_isEnraged);
        }

        public override void ReceiveExtraAI(BinaryReader reader)
        {
            _attackTimer = reader.ReadInt32();
            _phaseTwo = reader.ReadBoolean();
            _segmentsSpawned = reader.ReadBoolean();
            _isBurrowed = reader.ReadBoolean();
            _groundBurrowActive = reader.ReadBoolean();
            _isEnraged = reader.ReadBoolean();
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

            int cycleDuration = _phaseTwo ? PhaseTwoScourgeCycleDuration : ScourgeCycleDuration;
            RunDesertScourgeMovement(target, _attackTimer, cycleDuration);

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

        private bool TryGetGroundSurfaceY(Player player, out float surfaceY)
        {
            surfaceY = 0f;
            if (Main.tile == null || Main.maxTilesX < 20 || Main.maxTilesY < 20)
                return false;

            float bottom = player.position.Y + player.height;
            int baseY = MathHelper.Clamp((int)(bottom / 16f), 10, Main.maxTilesY - 10);
            int leftX = MathHelper.Clamp((int)(player.position.X / 16f) - 1, 10, Main.maxTilesX - 10);
            int rightX = MathHelper.Clamp((int)((player.position.X + player.width) / 16f) + 1, 10, Main.maxTilesX - 10);

            for (int y = Math.Max(10, baseY - 1); y <= Math.Min(Main.maxTilesY - 10, baseY + 2); y++)
            {
                for (int x = leftX; x <= rightX; x++)
                {
                    Tile tile = Framing.GetTileSafely(x, y);
                    if (!tile.HasTile || tile.IsActuated)
                        continue;

                    ushort type = tile.TileType;
                    if (!Main.tileSolid[type] && !Main.tileSolidTop[type])
                        continue;

                    float top = y * 16f;
                    if (top >= bottom - 6f && top <= bottom + 20f)
                    {
                        surfaceY = top;
                        return true;
                    }
                }
            }

            return false;
        }

        public static int GetGroundFadeAlpha(Vector2 center)
        {
            if (Main.gameMenu || Main.tile == null || Main.maxTilesX < 20 || Main.maxTilesY < 20)
                return 0;

            int x = MathHelper.Clamp((int)(center.X / 16f), 10, Main.maxTilesX - 10);
            int startY = Math.Max(10, (int)Main.worldSurface - 100);
            int endY = Math.Min(Main.maxTilesY - 10, startY + 1800);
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

        private void RunDesertScourgeMovement(Player target, int timer, int duration)
        {
            int t = (int)(timer * (ScourgeCycleDuration / (float)duration));

            if (!TryGetGroundSurfaceY(target, out float groundY))
            {
                RunAirborneScourgeMovement(target, t);
                return;
            }

            Vector2 above = target.Center + new Vector2(-460f, -430f);

            if (t < 75)
            {
                _groundBurrowActive = false;
                SetBurrowed(false);
                MoveTowardPoint(above, 23f, 0.16f);
                if (t == 48)
                    SpawnSandFan(target, 5, 0.72f, 7.2f, 0);
                return;
            }

            if (t < 155)
            {
                _groundBurrowActive = true;
                SetBurrowed(true);
                float p = SmoothStep((t - 75f) / 80f);
                Vector2 divePoint = new Vector2(target.Center.X - 760f, groundY + 185f);
                MoveAlongCurve(Vector2.Lerp(above, divePoint, p), 25f);
                return;
            }

            if (t < 315)
            {
                _groundBurrowActive = true;
                SetBurrowed(true);
                float p = (t - 155f) / 160f;
                float x = target.Center.X + MathHelper.Lerp(-760f, 1900f, p);
                float y = groundY + 185f + (float)System.Math.Sin(p * MathHelper.TwoPi) * 16f;
                MoveAlongCurve(new Vector2(x, y), 25f);
                if (t == 235)
                    SpawnSandFan(target, _phaseTwo ? 8 : 6, 1.15f, _phaseTwo ? 8.4f : 7.6f, 0);
                return;
            }

            if (t < 430)
            {
                _groundBurrowActive = true;
                SetBurrowed(false);
                float p = SmoothStep((t - 315f) / 115f);
                Vector2 underground = new Vector2(target.Center.X + 1900f, groundY + 185f);
                Vector2 returnPoint = target.Center + new Vector2(120f, -330f);
                MoveAlongCurve(Vector2.Lerp(underground, returnPoint, p), 28f);
                if (t == 365)
                    SpawnSandBlastSpread(_phaseTwo ? 16 : 12, _phaseTwo ? 9.2f : 8f);
                return;
            }

            _groundBurrowActive = false;
            SetBurrowed(false);
            MoveTowardPoint(above, 22f, 0.18f);
        }

        private void RunAirborneScourgeMovement(Player target, int timer)
        {
            _groundBurrowActive = false;
            SetBurrowed(false);

            Vector2 above = target.Center + new Vector2(-460f, -390f);
            Vector2 dive = target.Center + new Vector2(-100f, 220f);
            Vector2 pass = target.Center + new Vector2(520f, 120f);
            Vector2 returnPoint = target.Center + new Vector2(-100f, -250f);

            if (timer < 120)
                MoveTowardPoint(above, 22f, 0.16f);
            else if (timer < 240)
            {
                float p = SmoothStep((timer - 120f) / 120f);
                MoveAlongCurve(Vector2.Lerp(above, dive, p), 24f);
                if (timer == 180)
                    SpawnSandFan(target, 6, 0.9f, 7.8f, 0);
            }
            else if (timer < 360)
            {
                float p = SmoothStep((timer - 240f) / 120f);
                MoveAlongCurve(Vector2.Lerp(dive, pass, p), 24f);
            }
            else
            {
                float p = SmoothStep((timer - 360f) / 120f);
                MoveAlongCurve(Vector2.Lerp(pass, returnPoint, p), 25f);
                if (timer == 410)
                    SpawnSandBlastSpread(_phaseTwo ? 16 : 12, _phaseTwo ? 9.2f : 8f);
            }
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
        private const float BossSegmentSpacingFactor = 0.35f;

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
            NPC.width = IsTail ? 64 : 66;
            NPC.height = IsTail ? 52 : 54;
            NPC.scale = IsTail ? 1.18f : 1.24f;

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
                ? HeadToFirstSegmentSpacing
                : (leader.width + NPC.width) * SegmentSpacingFactor;

            // A traveling wave keeps each body ring moving even when the player stops.
            float phase = Main.GameUpdateCount * 0.065f - index * 0.42f;
            float amplitude = 15f * MathHelper.Clamp(index / 3f, 0f, 1f);
            float wave = (float)System.Math.Sin(phase) * amplitude;
            Vector2 desiredCenter = leader.Center - forward * spacing + perpendicular * wave;

            Vector2 correction = desiredCenter - NPC.Center;
            Vector2 desiredVelocity = correction * 0.30f;
            if (desiredVelocity.Length() > 18f)
                desiredVelocity = desiredVelocity.SafeNormalize(forward) * 18f;

            NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVelocity, 0.55f);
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