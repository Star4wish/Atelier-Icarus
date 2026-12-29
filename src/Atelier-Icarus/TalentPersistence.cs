using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AtelierIcarus.Core;
using DSPCore;

namespace AtelierIcarus
{
    public static class AtelierRuntimeItemMap
    {
        public static readonly Dictionary<string, int> ItemIds = new Dictionary<string, int>(StringComparer.Ordinal);
        public static int Resolve(ProtoPhaseContext ctx)
        {
            if (ctx == null) return 0; ItemIds.Clear();
            foreach (var item in AtelierContentCatalog.Items) { int id; if (ctx.TryGetItemId(item.Id, out id)) ItemIds[item.Id] = id; }
            return ItemIds.Count;
        }
        public static bool TryGet(string stableKey, out int runtimeId) { return ItemIds.TryGetValue(stableKey ?? string.Empty, out runtimeId); }
    }
    /// <summary>Runtime integer item ids for the seven alchemy key items, resolved from stable keys at DataPostLoad.</summary>
    public static class TalentRuntimeConfig
    {
        public static readonly Dictionary<string, int> AlchemyKeyItemIds = new Dictionary<string, int>(StringComparer.Ordinal);
        public static bool Resolved { get; private set; }
        public static string Resolve(ProtoPhaseContext ctx)
        {
            if (ctx == null) return "context-null";
            AlchemyKeyItemIds.Clear();
            foreach (var def in AlchemyTalentCatalog.All.Where(n => n.IsKey))
            {
                int id;
                if (!ctx.TryGetItemId(def.KeyItemId, out id)) { Resolved = false; return "MISSING " + def.Id + ":" + def.KeyItemId; }
                AlchemyKeyItemIds[def.KeyItemId] = id;
            }
            Resolved = true;
            return "resolved=" + AlchemyKeyItemIds.Count + ";keys=" + string.Join(",", AlchemyKeyItemIds.OrderBy(k => k.Key).Select(k => k.Key + "#" + k.Value));
        }
        public static bool TryGetItemId(string stableKey, out int itemId) { return AlchemyKeyItemIds.TryGetValue(stableKey ?? string.Empty, out itemId); }
    }

    /// <summary>Adapter between the pure TalentState ledger and the serialisable plugin save DTO. No allocation rules live here.</summary>
    public static class TalentPersistence
    {
        public static TalentState Load(PluginSaveState save)
        {
            if (save == null) throw new ArgumentNullException(nameof(save));
            var t = new TalentState { TalentPoints = save.talentPoints, MechaLevel = save.mechaLevel, MilestonePointsGranted = save.milestonePointsGranted };
            if (save.normalRanks != null) foreach (var kv in save.normalRanks) t.NormalRanks[kv.Key] = kv.Value;
            if (save.unlockedKeys != null) foreach (var id in save.unlockedKeys) t.UnlockedKeys.Add(id);
            if (save.gearBonuses != null) t.SetGearBonuses(save.gearBonuses);
            if (save.specializations != null) for (int i = 0; i < 3 && i < save.specializations.Length; i++) t.Specialization[i] = save.specializations[i];
            return t;
        }
        public static void Store(TalentState talent, PluginSaveState save)
        {
            if (talent == null) throw new ArgumentNullException(nameof(talent));
            if (save == null) throw new ArgumentNullException(nameof(save));
            save.talentPoints = talent.TalentPoints; save.mechaLevel = talent.MechaLevel; save.milestonePointsGranted = talent.MilestonePointsGranted;
            save.normalRanks = new Dictionary<string, int>(talent.NormalRanks, StringComparer.Ordinal);
            save.unlockedKeys = talent.UnlockedKeys.OrderBy(x => x, StringComparer.Ordinal).ToList();
            save.gearBonuses = new Dictionary<string, int>(talent.GearBonuses, StringComparer.Ordinal);
            save.specializations = (int[])talent.Specialization.Clone();
        }
    }

    /// <summary>Stable-key item stack whose delivery was postponed because the real player package was full.</summary>
    [Serializable]
    public sealed class PendingLootItem
    {
        public string ItemId = string.Empty;
        public int Count;
        public PendingLootItem() { }
        public PendingLootItem(string itemId, int count) { ItemId = itemId ?? string.Empty; Count = count; }
    }

    /// <summary>Explicit plugin save codec. Used with mod.Save.Register so export reads the live State object directly.</summary>
    public static class PluginStateCodec
    {
        private const int Magic = 0x32434941; // "AIC2"
        private const int FormatVersion = 2;
        public static void Export(BinaryWriter writer, PluginSaveState s)
        {
            if (writer == null || s == null) throw new ArgumentNullException();
            writer.Write(Magic); writer.Write(FormatVersion);
            writer.Write(s.schemaVersion); writer.Write(s.progressionInitialized);
            writer.Write(s.mechaLevel); writer.Write(s.talentPoints); writer.Write(s.milestonePointsGranted);
            writer.Write(s.calibrationTemplate); writer.Write(s.bossCoreWheelIndex); writer.Write(s.acceptedLootEvents);
            WriteDict(writer, s.normalRanks); WriteList(writer, s.unlockedKeys); WriteDict(writer, s.gearBonuses);
            var spec = s.specializations ?? new[] { -1, -1, -1 }; writer.Write(spec.Length); foreach (int v in spec) writer.Write(v);
            WriteList(writer, s.recentLootEventIds);
            var loadout = s.loadout ?? new string[5];
            writer.Write(loadout.Length); for (int i = 0; i < loadout.Length; i++) writer.Write(loadout[i] ?? string.Empty);
            writer.Write(s.talentPointItemInitialized);
            writer.Write(s.talentItemLevel); writer.Write(s.talentPointItemsPending);
            WriteDict(writer, s.workshopBatchProgress);
            writer.Write(s.talentExperience);
            var ws = s.workshopStacks ?? new List<AlchemyStack>();
            writer.Write(ws.Count);
            for (int i = 0; i < ws.Count; i++)
            {
                AlchemyStack st = ws[i] ?? new AlchemyStack();
                writer.Write(st.ItemId ?? string.Empty);
                writer.Write(st.Count);
                writer.Write(st.Quality);
                var traits = st.Traits ?? new List<string>();
                writer.Write(traits.Count);
                for (int j = 0; j < traits.Count; j++) writer.Write(traits[j] ?? string.Empty);
            }
            // AIC2 tail extension (version stays 2 for EOF-compatible reading of older streams).
            var pending = s.pendingLootItems ?? new List<PendingLootItem>();
            writer.Write(pending.Count);
            for (int i = 0; i < pending.Count; i++)
            {
                PendingLootItem p = pending[i] ?? new PendingLootItem();
                writer.Write(p.ItemId ?? string.Empty);
                writer.Write(p.Count);
            }
            WriteList(writer, s.completedMilestoneKeys);
        }
        public static bool Import(BinaryReader reader, PluginSaveState s)
        {
            if (reader == null || s == null) throw new ArgumentNullException();
            if (reader.ReadInt32() != Magic) return false;
            int ver = reader.ReadInt32(); if (ver != FormatVersion) throw new InvalidDataException("Unsupported Atelier-Icarus state version " + ver);
            s.schemaVersion = reader.ReadInt32(); s.progressionInitialized = reader.ReadBoolean();
            s.mechaLevel = reader.ReadInt32(); s.talentPoints = reader.ReadInt32(); s.milestonePointsGranted = reader.ReadInt32();
            s.calibrationTemplate = reader.ReadInt32(); s.bossCoreWheelIndex = reader.ReadInt32(); s.acceptedLootEvents = reader.ReadInt32();
            s.normalRanks = ReadDict(reader); s.unlockedKeys = ReadList(reader); s.gearBonuses = ReadDict(reader);
            int n = reader.ReadInt32(); if (n < 0 || n > 8) throw new InvalidDataException("Bad specialization count"); var spec = new int[3]; for (int i = 0; i < spec.Length; i++) spec[i] = -1; for (int i = 0; i < n && i < 3; i++) spec[i] = reader.ReadInt32(); s.specializations = spec;
            s.recentLootEventIds = ReadList(reader);
            s.loadout = new string[5];
            if (reader.BaseStream.Position < reader.BaseStream.Length)
            {
                int ln = reader.ReadInt32(); if (ln < 0 || ln > 8) throw new InvalidDataException("Bad loadout length");
                for (int i = 0; i < ln; i++) { string k = reader.ReadString(); if (i < 5) s.loadout[i] = string.IsNullOrEmpty(k) ? null : k; }
            }
            if (reader.BaseStream.Position < reader.BaseStream.Length) s.talentPointItemInitialized = reader.ReadBoolean();
            s.talentItemLevel = 1; s.talentPointItemsPending = 0;
            if (reader.BaseStream.Position < reader.BaseStream.Length) { s.talentItemLevel = reader.ReadInt32(); s.talentPointItemsPending = reader.ReadInt32(); }
            s.workshopBatchProgress = new Dictionary<string, int>(StringComparer.Ordinal);
            if (reader.BaseStream.Position < reader.BaseStream.Length) s.workshopBatchProgress = ReadDict(reader);
            s.talentExperience = 0;
            if (reader.BaseStream.Position < reader.BaseStream.Length) s.talentExperience = reader.ReadInt32();
            s.workshopStacks = new List<AlchemyStack>();
            if (reader.BaseStream.Position < reader.BaseStream.Length)
            {
                int stackCount = reader.ReadInt32();
                if (stackCount < 0 || stackCount > 100000) throw new InvalidDataException("Bad workshop stack count");
                for (int i = 0; i < stackCount; i++)
                {
                    string itemId = reader.ReadString(); int count = reader.ReadInt32(); int quality = reader.ReadInt32();
                    int traitCount = reader.ReadInt32(); if (traitCount < 0 || traitCount > 64) throw new InvalidDataException("Bad workshop trait count");
                    var traits = new List<string>(traitCount);
                    for (int j = 0; j < traitCount; j++) traits.Add(reader.ReadString());
                    if (count > 0) s.workshopStacks.Add(new AlchemyStack(itemId, count, quality, traits));
                }
            }
            // Tail fields are optional so every older AIC2 stream remains readable. Defaults are empty.
            s.pendingLootItems = new List<PendingLootItem>();
            if (reader.BaseStream.Position < reader.BaseStream.Length)
            {
                int pendingCount = reader.ReadInt32();
                if (pendingCount < 0 || pendingCount > 100000) throw new InvalidDataException("Bad pending loot count");
                for (int i = 0; i < pendingCount; i++)
                {
                    string itemId = reader.ReadString();
                    int count = reader.ReadInt32();
                    if (string.IsNullOrEmpty(itemId) || count <= 0) continue;
                    PendingLootItem existing = null;
                    for (int j = 0; j < s.pendingLootItems.Count; j++)
                        if (string.Equals(s.pendingLootItems[j].ItemId, itemId, StringComparison.Ordinal)) { existing = s.pendingLootItems[j]; break; }
                    if (existing != null)
                    {
                        if (existing.Count > int.MaxValue - count) throw new InvalidDataException("Pending loot count overflow");
                        existing.Count += count;
                    }
                    else s.pendingLootItems.Add(new PendingLootItem(itemId, count));
                }
            }
            s.completedMilestoneKeys = new List<string>();
            if (reader.BaseStream.Position < reader.BaseStream.Length)
                s.completedMilestoneKeys = ReadList(reader);
            return true;
        }
        public static void Reset(PluginSaveState s)
        {
            var d = new PluginSaveState();
            s.schemaVersion = d.schemaVersion; s.progressionInitialized = d.progressionInitialized; s.mechaLevel = d.mechaLevel; s.talentPoints = d.talentPoints; s.milestonePointsGranted = d.milestonePointsGranted;
            s.normalRanks = new Dictionary<string, int>(StringComparer.Ordinal); s.unlockedKeys = new List<string>(); s.bossCoreWheelIndex = 0; s.acceptedLootEvents = 0; s.recentLootEventIds = new List<string>();
            s.calibrationTemplate = DirectionalCalibrationPolicy.RandomTemplate; s.gearBonuses = new Dictionary<string, int>(StringComparer.Ordinal); s.specializations = new[] { -1, -1, -1 };
            s.loadout = new[] { (string)null, null, null, null, null };
            s.talentPointItemInitialized = false;
            s.talentItemLevel = 1; s.talentPointItemsPending = 0;
            s.workshopBatchProgress = new Dictionary<string, int>(StringComparer.Ordinal);
            s.talentExperience = 0;
            s.workshopStacks = new List<AlchemyStack>();
            s.pendingLootItems = new List<PendingLootItem>();
            s.completedMilestoneKeys = new List<string>();
        }
        private static void WriteDict(BinaryWriter w, Dictionary<string, int> d) { d = d ?? new Dictionary<string, int>(); w.Write(d.Count); foreach (var kv in d) { w.Write(kv.Key); w.Write(kv.Value); } }
        private static Dictionary<string, int> ReadDict(BinaryReader r) { int n = r.ReadInt32(); if (n < 0 || n > 100000) throw new InvalidDataException("Bad dict count"); var d = new Dictionary<string, int>(StringComparer.Ordinal); for (int i = 0; i < n; i++) d[r.ReadString()] = r.ReadInt32(); return d; }
        private static void WriteList(BinaryWriter w, List<string> l) { l = l ?? new List<string>(); w.Write(l.Count); foreach (var v in l) w.Write(v ?? string.Empty); }
        private static List<string> ReadList(BinaryReader r) { int n = r.ReadInt32(); if (n < 0 || n > 100000) throw new InvalidDataException("Bad list count"); var l = new List<string>(n); for (int i = 0; i < n; i++) l.Add(r.ReadString()); return l; }
    }
}
