using System;
using System.Collections.Generic;
using System.Linq;

namespace AtelierIcarus.Core
{
    public enum CombatTree { Fire = 0, Survival = 1, Mobility = 2 }

    public sealed class TalentNodeDef
    {
        public string Id, NameZh, Tree, KeyItemId;
        public bool IsKey;
        public bool IsInfinite;
        public int MaxRank = 3;
    }

    public static class AlchemyTalentCatalog
    {
        private static readonly List<TalentNodeDef> nodes = new List<TalentNodeDef>();
        private static readonly Dictionary<string, TalentNodeDef> byId;
        static AlchemyTalentCatalog()
        {
            Action<string, string> n = (id, name) => nodes.Add(new TalentNodeDef { Id = id, NameZh = name, Tree = "alchemy", MaxRank = 3 });
            n("TS01", "精算描线"); n("TS02", "连锁直觉"); n("TS03", "同调铭刻"); n("TS04", "触媒亲和"); n("TS05", "余晖精算"); n("TS06", "精算余量");
            n("TA01", "精料直感"); n("TA02", "特性增效"); n("TA03", "普适提纯"); n("TA04", "雾纹研读"); n("TA05", "融合精修"); n("TA06", "三相解析");
            n("TW01", "工序熟稔"); n("TW02", "余热回收"); n("TW03", "库存调度"); n("TW04", "分装增效"); n("TW05", "终检打磨");
            Action<string, string, string> k = (id, name, item) => nodes.Add(new TalentNodeDef { Id = id, NameZh = name, Tree = "alchemy", IsKey = true, MaxRank = 1, KeyItemId = item });
            k("TK01", "元素调律", "key.alch.tuning_crystal");
            k("TK02", "星结赋形", "key.alch.starlink_dew");
            k("TK03", "追加投入", "key.alch.extra_slot_core");
            k("TAK01", "四相心裁", "key.alch.tetragon_sand");
            k("TAK02", "深融定律", "key.alch.fusion_codex");
            k("TWK01", "自动调合", "key.alch.auto_gear");
            k("TWK02", "定向校准", "key.alch.calibration_prism");
            nodes.Add(new TalentNodeDef { Id = "INF-A1", NameZh = "贤者之石提纯", Tree = "alchemy", IsInfinite = true, MaxRank = 10000 });
            byId = nodes.ToDictionary(d => d.Id, StringComparer.Ordinal);
        }
        public static IReadOnlyList<TalentNodeDef> All { get { return nodes; } }
        public static bool TryGet(string id, out TalentNodeDef def) { return byId.TryGetValue(id ?? string.Empty, out def); }
        public static int NormalCount { get { return nodes.Count(d => !d.IsKey && !d.IsInfinite); } }
        public static int KeyCount { get { return nodes.Count(d => d.IsKey); } }
        public static int InfiniteCount { get { return nodes.Count(d => d.IsInfinite); } }
        public static int NormalRankCapacity { get { return nodes.Where(d => !d.IsKey && !d.IsInfinite).Sum(d => d.MaxRank); } }
    }

    public sealed class CombatKeyDef
    {
        public string NodeId, ItemId, ItemName, NodeName, Branch, Symbol;
        public CombatTree Tree;
        public int Row, BranchIndex;
    }

    public sealed class CombatInfiniteNodeDef
    {
        public string NodeId, Code, NameZh;
        public CombatTree Tree;
        public int BranchIndex, MaxLevel;
        public bool RequiresAnyR15;
        public int MinTreeSpent;
    }

    public static class CombatTalentCatalog
    {
        public const int NormalNodesPerTree = 27;
        public const int NormalMaxRank = 3;
        public const int KeyNodesPerTree = 10;
        public const int KeysPerTree = 10;
        private static readonly List<CombatKeyDef> keys = new List<CombatKeyDef>();
        private static readonly Dictionary<string, CombatKeyDef> byId;
        private static readonly List<CombatInfiniteNodeDef> infiniteNodes = new List<CombatInfiniteNodeDef>();
        private static readonly Dictionary<string, CombatInfiniteNodeDef> infiniteById;

        // v2 branch names (survival b2 工蜂->天穹, mobility b0 疾行->巡天) while voucher branch codes stay frozen.
        private static readonly string[][] branchNames =
        {
            new[] { "光矛", "弹幕", "蜂群" }, new[] { "壁垒", "铁壁", "天穹" }, new[] { "巡天", "星跃", "反应堆" }
        };
        private static readonly string[][] branchCodes =
        {
            new[] { "lance", "barrage", "swarm" }, new[] { "bulwark", "ironwall", "drone" }, new[] { "sprint", "warp", "reactor" }
        };
        // Key node names by tree, ordered [row4, row8 c0/c1/c2, row12 c0/c1/c2, row15 c0/c1/c2].
        private static readonly string[][] keyNames =
        {
            new[] { "极限射频", "棱镜折射", "双联齐射", "航母编队", "焦热熔穿", "交响弹链", "蜂群女皇", "日冕裁决", "弹幕洪流", "蜂群天灾" },
            new[] { "应急相位盾", "护盾棱镜", "活性纳米躯体", "引力回收场", "新星过载盾", "泰坦反震装甲", "万机统御力场", "不灭星穹", "不屈战神", "机械降神" },
            new[] { "矢量推进超频", "动量火控陀螺", "曲率滑流", "超临界燃烧室", "苍穹游骑兵", "轨道空降打击", "质能倾泻回路", "超音速风暴", "星海领航员", "戴森量子炉心" },
        };

        static CombatTalentCatalog()
        {
            string[] tc = { "fire", "survival", "mobility" };
            string[] tcn = { "火力", "生存", "机动" };
            for (int t = 0; t < 3; t++)
            {
                // R04 Dawn (spent >= 6), common node.
                keys.Add(new CombatKeyDef { NodeId = "CK-" + tc[t] + "-4-0", Tree = (CombatTree)t, Row = 4, BranchIndex = -1, Branch = "共通", Symbol = "★", NodeName = keyNames[t][0], ItemId = "key.combat." + tc[t] + ".dawn", ItemName = "启明灵露·" + tcn[t] });
                // R08 Star-I (spent >= 12, no spec lock).
                for (int b = 0; b < 3; b++)
                    keys.Add(new CombatKeyDef { NodeId = "CK-" + tc[t] + "-8-" + b, Tree = (CombatTree)t, Row = 8, BranchIndex = b, Branch = branchNames[t][b], Symbol = "★", NodeName = keyNames[t][1 + b], ItemId = "key.combat." + branchCodes[t][b] + ".star", ItemName = "星契·" + branchNames[t][b] });
                // R12 Star-II (spent >= 21, 3-choose-1 spec lock locking R13-R15).
                for (int b = 0; b < 3; b++)
                    keys.Add(new CombatKeyDef { NodeId = "CK-" + tc[t] + "-12-" + b, Tree = (CombatTree)t, Row = 12, BranchIndex = b, Branch = branchNames[t][b], Symbol = "★★", NodeName = keyNames[t][4 + b], ItemId = "key.combat." + branchCodes[t][b] + ".star", ItemName = "星契·" + branchNames[t][b] });
                // R15 Crown Ultimate (spent >= 27, spec-locked).
                for (int b = 0; b < 3; b++)
                    keys.Add(new CombatKeyDef { NodeId = "CK-" + tc[t] + "-15-" + b, Tree = (CombatTree)t, Row = 15, BranchIndex = b, Branch = branchNames[t][b], Symbol = "◆", NodeName = keyNames[t][7 + b], ItemId = "key.combat." + branchCodes[t][b] + ".crown", ItemName = "冠冕结晶·" + branchNames[t][b] });
            }
            byId = keys.ToDictionary(k => k.NodeId, StringComparer.Ordinal);

            AddInfinite("combat.fire.inf.c0", "INF-F1", "超维火控增幅", CombatTree.Fire, 0, 10000, true, 0);
            AddInfinite("combat.fire.inf.c2", "INF-F2", "无尽舰队统御", CombatTree.Fire, 2, 10000, true, 0);
            AddInfinite("combat.survival.inf.c0", "INF-S1", "行星级护盾矩阵", CombatTree.Survival, 0, 10000, true, 0);
            AddInfinite("combat.survival.inf.c2", "INF-S2", "泰坦合金结构", CombatTree.Survival, 2, 10000, true, 0);
            AddInfinite("combat.mobility.inf.c0", "INF-M1", "人造恒星炉心", CombatTree.Mobility, 0, 10000, true, 0);
            AddInfinite("combat.mobility.inf.c1", "INF-M2", "超光速曲率调谐", CombatTree.Mobility, 1, 10000, true, 0);
            AddInfinite("combat.mobility.inf.c2", "INF-M3", "冯·诺依曼工蜂群", CombatTree.Mobility, 2, 40, false, 12);
            infiniteById = infiniteNodes.ToDictionary(i => i.NodeId, StringComparer.Ordinal);
        }

        private static void AddInfinite(string nodeId, string code, string nameZh, CombatTree tree, int branchIndex, int maxLevel, bool requiresAnyR15, int minTreeSpent)
        {
            infiniteNodes.Add(new CombatInfiniteNodeDef { NodeId = nodeId, Code = code, NameZh = nameZh, Tree = tree, BranchIndex = branchIndex, MaxLevel = maxLevel, RequiresAnyR15 = requiresAnyR15, MinTreeSpent = minTreeSpent });
        }

        public static IReadOnlyList<CombatKeyDef> Keys { get { return keys; } }
        public static bool TryGetKey(string id, out CombatKeyDef def) { return byId.TryGetValue(id ?? string.Empty, out def); }
        public static IReadOnlyList<CombatInfiniteNodeDef> InfiniteNodes { get { return infiniteNodes; } }
        public static bool TryGetInfinite(string id, out CombatInfiniteNodeDef def) { return infiniteById.TryGetValue(id ?? string.Empty, out def); }
        public static int InfiniteNodeCount { get { return infiniteNodes.Count; } }
        public static int InfiniteNodesPerTree(CombatTree tree) { return infiniteNodes.Count(i => i.Tree == tree); }

        public static bool IsCombatInfiniteNodeId(string id)
        {
            if (string.IsNullOrEmpty(id) || !id.StartsWith("combat.", StringComparison.Ordinal)) return false;
            return id.Contains(".inf.");
        }

        public static bool IsCombatNormalNodeId(string id)
        {
            if (string.IsNullOrEmpty(id) || !id.StartsWith("combat.", StringComparison.Ordinal)) return false;
            if (!id.StartsWith("combat.fire.", StringComparison.Ordinal) && !id.StartsWith("combat.survival.", StringComparison.Ordinal) && !id.StartsWith("combat.mobility.", StringComparison.Ordinal)) return false;
            if (id.Contains(".key.")) return false;
            if (id.Contains(".inf.")) return false;
            return true;
        }
        public static int NormalNodeCount { get { return NormalNodesPerTree * 3; } }
        public static int NormalRankCapacity { get { return NormalNodeCount * NormalMaxRank; } }
    }

    /// <summary>Durable in-game progression DTO logic; serialisation itself belongs to the plugin save layer.</summary>
    public sealed class TalentState
    {
        public int TalentPoints { get; set; }
        public int MechaLevel { get; set; } = 1;
        public int MilestonePointsGranted { get; set; }
        public int MaxMilestonePoints { get; set; } = 10;
        public Dictionary<string, int> NormalRanks { get; private set; } = new Dictionary<string, int>(StringComparer.Ordinal);
        public Dictionary<string, int> GearBonuses { get; private set; } = new Dictionary<string, int>(StringComparer.Ordinal);
        public HashSet<string> UnlockedKeys { get; private set; } = new HashSet<string>(StringComparer.Ordinal);
        public int[] Specialization { get; private set; } = { -1, -1, -1 };

        public int AllocatedRank(string nodeId) { int r; return NormalRanks.TryGetValue(nodeId ?? string.Empty, out r) ? r : 0; }

        public int CombatPointsSpent(CombatTree tree)
        {
            string prefix = "combat." + tree.ToString().ToLowerInvariant() + ".";
            return NormalRanks.Where(kv => kv.Key.StartsWith(prefix, StringComparison.Ordinal) && CombatTalentCatalog.IsCombatNormalNodeId(kv.Key)).Sum(kv => kv.Value);
        }

        public bool AllocateAlchemyNormal(string nodeId, int levels = 1)
        {
            TalentNodeDef def;
            if (!AlchemyTalentCatalog.TryGet(nodeId, out def) || def.IsKey || def.IsInfinite || levels <= 0) return false;
            int current = AllocatedRank(nodeId);
            if (current + levels > def.MaxRank || TalentPoints < levels) return false;
            NormalRanks[nodeId] = current + levels; TalentPoints -= levels; return true;
        }

        /// <summary>Infinite / high-cap apex nodes cost 1 talent point per level and never receive gear bonuses.
        /// Combat infinite nodes require their R15 crown (or INF-M3's mobility spent >= 12); INF-A1 requires quality-cap-999 completion.</summary>
        public bool AllocateInfinite(string nodeId, int levels = 1, bool qualityCap999Completed = false)
        {
            if (levels <= 0) return false;
            CombatInfiniteNodeDef inf;
            if (CombatTalentCatalog.TryGetInfinite(nodeId, out inf))
            {
                int current = AllocatedRank(nodeId);
                if (current + levels > inf.MaxLevel || TalentPoints < levels) return false;
                if (!CombatInfinitePrerequisiteMet(inf)) return false;
                NormalRanks[nodeId] = current + levels; TalentPoints -= levels; return true;
            }
            TalentNodeDef ad;
            if (AlchemyTalentCatalog.TryGet(nodeId, out ad) && ad.IsInfinite)
            {
                int current = AllocatedRank(nodeId);
                if (current + levels > ad.MaxRank || TalentPoints < levels) return false;
                if (!qualityCap999Completed) return false;
                NormalRanks[nodeId] = current + levels; TalentPoints -= levels; return true;
            }
            return false;
        }

        private bool CombatInfinitePrerequisiteMet(CombatInfiniteNodeDef inf)
        {
            if (inf.RequiresAnyR15)
            {
                string prefix = "CK-" + inf.Tree.ToString().ToLowerInvariant() + "-15-";
                if (!UnlockedKeys.Contains(prefix + "0") && !UnlockedKeys.Contains(prefix + "1") && !UnlockedKeys.Contains(prefix + "2")) return false;
            }
            if (inf.MinTreeSpent > 0 && CombatPointsSpent(inf.Tree) < inf.MinTreeSpent) return false;
            return true;
        }

        public bool AllocateCombatNormal(string nodeId, int levels = 1)
        {
            if (!CombatTalentCatalog.IsCombatNormalNodeId(nodeId) || levels <= 0) return false;
            int current = AllocatedRank(nodeId);
            if (current + levels > CombatTalentCatalog.NormalMaxRank || TalentPoints < levels) return false;
            NormalRanks[nodeId] = current + levels; TalentPoints -= levels; return true;
        }

        private bool CheckAlchemyKeyPrerequisite(string id)
        {
            switch (id)
            {
                case "TK01": return AllocatedRank("TS01") >= 2 && AllocatedRank("TS03") >= 1;
                case "TK02": return AllocatedRank("TS02") >= 2 && AllocatedRank("TS04") >= 1;
                case "TK03": return AllocatedRank("TS04") >= 2 && AllocatedRank("TS05") >= 1;
                case "TAK01": return AllocatedRank("TA02") >= 2 && AllocatedRank("TA05") >= 1;
                case "TAK02": return UnlockedKeys.Contains("TAK01") && AllocatedRank("TA05") >= 2;
                case "TWK01": return AllocatedRank("TW01") >= 1 && AllocatedRank("TW02") >= 1;
                case "TWK02": return AllocatedRank("TW04") >= 2 && AllocatedRank("TW05") >= 1;
                default: return false;
            }
        }

        /// <summary>Key nodes cost zero talent points. Consume exactly one matching alchemy key item, atomically after validation.</summary>
        public bool TryUnlockAlchemyKey(string nodeId, Func<string, int> itemCount, Action<string> consumeOne)
        {
            TalentNodeDef def;
            if (!AlchemyTalentCatalog.TryGet(nodeId, out def) || !def.IsKey) return false;
            if (UnlockedKeys.Contains(nodeId)) return false;
            if (!CheckAlchemyKeyPrerequisite(nodeId)) return false;
            if (itemCount == null || consumeOne == null || itemCount(def.KeyItemId) < 1) return false;
            consumeOne(def.KeyItemId);
            UnlockedKeys.Add(nodeId);
            return true;
        }

        public bool IsAlchemyKeyUnlocked(string nodeId) { return UnlockedKeys.Contains(nodeId); }

        private static int CombatKeySpentRequirement(int row)
        {
            switch (row)
            {
                case 4: return 6;   // dawn
                case 8: return 12;  // star-I
                case 12: return 21; // star-II (sets specialization)
                case 15: return 27; // crown ultimate
                default: return int.MaxValue;
            }
        }

        public bool TryUnlockCombatKey(string keyNodeId, Func<string, int> itemCount, Action<string> consumeOne)
        {
            CombatKeyDef def;
            if (!CombatTalentCatalog.TryGetKey(keyNodeId, out def) || UnlockedKeys.Contains(keyNodeId)) return false;
            int spent = CombatPointsSpent(def.Tree);
            if (spent < CombatKeySpentRequirement(def.Row)) return false;
            int spec = Specialization[(int)def.Tree];
            if (def.Row == 12)
            {
                if (spec >= 0 && spec != def.BranchIndex) return false;
            }
            else if (def.Row == 15)
            {
                if (spec < 0 || spec != def.BranchIndex) return false;
            }
            if (itemCount == null || consumeOne == null || itemCount(def.ItemId) < 1) return false;
            consumeOne(def.ItemId);
            if (def.Row == 12) Specialization[(int)def.Tree] = def.BranchIndex;
            UnlockedKeys.Add(keyNodeId);
            return true;
        }

        public void SetGearBonuses(IDictionary<string, int> perNodeBonuses)
        {
            GearBonuses.Clear();
            if (perNodeBonuses == null) return;
            foreach (var kv in perNodeBonuses)
            {
                if (!CombatTalentCatalog.IsCombatNormalNodeId(kv.Key)) continue; // gear may never boost alchemy, key or infinite nodes
                int capped = kv.Value < 0 ? 0 : (kv.Value > 3 ? 3 : kv.Value);
                if (capped > 0) GearBonuses[kv.Key] = capped;
            }
        }

        public int EffectiveRank(string nodeId)
        {
            TalentNodeDef ad;
            if (AlchemyTalentCatalog.TryGet(nodeId, out ad))
            {
                if (ad.IsKey) return UnlockedKeys.Contains(nodeId) ? 1 : 0;
                return Math.Min(ad.MaxRank, AllocatedRank(nodeId)); // normal (3) and infinite (10000), never gear-boosted
            }
            CombatKeyDef cd;
            if (CombatTalentCatalog.TryGetKey(nodeId, out cd)) return UnlockedKeys.Contains(nodeId) ? 1 : 0;
            CombatInfiniteNodeDef inf;
            if (CombatTalentCatalog.TryGetInfinite(nodeId, out inf))
                return Math.Min(inf.MaxLevel, AllocatedRank(nodeId)); // no gear bonus
            if (CombatTalentCatalog.IsCombatNormalNodeId(nodeId))
            {
                int allocated = AllocatedRank(nodeId);
                if (allocated <= 0) return 0;
                int gear; GearBonuses.TryGetValue(nodeId, out gear);
                if (gear > 3) gear = 3;
                return Math.Min(6, allocated + gear);
            }
            return AllocatedRank(nodeId);
        }

        public AlchemyTalentRanks GetAlchemyTalentRanks()
        {
            var ranks = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var n in AlchemyTalentCatalog.All)
            {
                if (n.IsKey) ranks[n.Id] = UnlockedKeys.Contains(n.Id) ? 1 : 0;
                else ranks[n.Id] = Math.Min(n.MaxRank, AllocatedRank(n.Id));
            }
            return AlchemyTalentRanks.FromRanks(ranks);
        }

        public void AddMilestonePoints(int desiredGrantedTotal)
        {
            int target = Math.Max(0, Math.Min(MaxMilestonePoints, desiredGrantedTotal));
            if (target > MilestonePointsGranted) { TalentPoints += target - MilestonePointsGranted; MilestonePointsGranted = target; }
        }
        /// <summary>Reset ordinary allocations only: refund all spent normal ranks, clear normal ranks and branch specializations.
        /// Unlocked key talents and their consumed vouchers stay spent; gear bonuses are not converted into points.</summary>
        public int ResetNormalTalents()
        {
            int refund = NormalRanks.Values.Sum(v => v > 0 ? v : 0);
            NormalRanks.Clear();
            for (int i = 0; i < Specialization.Length; i++) Specialization[i] = -1;
            TalentPoints += refund;
            return refund;
        }
    }

    /// <summary>New-save only point ledger. Legacy technology conversion is deliberately absent: it always returns 0 points.</summary>
    public static class LevelPointLedger
    {
        public const int MaxLevel = 100000;
        public const int ExtraEvery = 5;
        public const int ExtraPoints = 2;
        public const int LegacyTechConversionPoints = 0;

        public static int PointsForReachingLevel(int level)
        {
            if (level < 1 || level > MaxLevel) throw new ArgumentOutOfRangeException(nameof(level));
            return level == 1 ? 1 : (level <= 50 ? (level % 5 == 0 ? 3 : 1) : (level % 10 == 0 ? 3 : 1));
        }

        /// <summary>Idempotence is enforced by the caller persisting MechaLevel and passing the old value.</summary>
        public static int AdvanceToLevel(TalentState state, int newLevel)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (newLevel < state.MechaLevel) throw new InvalidOperationException("Level cannot decrease.");
            if (newLevel > MaxLevel) newLevel = MaxLevel;
            int awarded = 0;
            for (int l = state.MechaLevel + 1; l <= newLevel; l++) awarded += PointsForReachingLevel(l);
            state.MechaLevel = newLevel; state.TalentPoints += awarded; return awarded;
        }

        public static int InitializeNewSaveAtLevelOne(TalentState state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (state.MechaLevel != 1 || state.TalentPoints != 0) return 0;
            int p = PointsForReachingLevel(1); state.TalentPoints += p; return p;
        }
    }
}
