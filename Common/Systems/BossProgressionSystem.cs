using System.Collections.Generic;
using System.IO;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Hoverteble.Common.Systems
{
    public sealed class BossProgressionSystem : ModSystem
    {
        private readonly HashSet<string> _defeatedBosses = new HashSet<string>();

        public IReadOnlyCollection<string> DefeatedBosses => _defeatedBosses;

        public override void OnWorldLoad()
        {
            _defeatedBosses.Clear();
        }

        public override void OnWorldUnload()
        {
            _defeatedBosses.Clear();
        }

        public void RegisterDefeat(NPC npc)
        {
            if (npc == null || !npc.boss)
                return;

            string bossKey = npc.ModNPC != null
                ? npc.ModNPC.FullName
                : "Terraria/" + npc.type;

            if (_defeatedBosses.Add(bossKey))
                Mod.Logger.Info("Boss defeat recorded: " + bossKey);
        }

        public bool HasDefeated(string bossKey)
        {
            return _defeatedBosses.Contains(bossKey);
        }

        public override void SaveWorldData(TagCompound tag)
        {
            tag["DefeatedBosses"] = new List<string>(_defeatedBosses);
        }

        public override void LoadWorldData(TagCompound tag)
        {
            _defeatedBosses.Clear();

            if (!tag.ContainsKey("DefeatedBosses"))
                return;

            foreach (string bossKey in tag.GetList<string>("DefeatedBosses"))
                _defeatedBosses.Add(bossKey);
        }

        public override void NetSend(BinaryWriter writer)
        {
            writer.Write((ushort)_defeatedBosses.Count);

            foreach (string bossKey in _defeatedBosses)
                writer.Write(bossKey);
        }

        public override void NetReceive(BinaryReader reader)
        {
            _defeatedBosses.Clear();

            ushort count = reader.ReadUInt16();
            for (int i = 0; i < count; i++)
                _defeatedBosses.Add(reader.ReadString());
        }
    }
}
