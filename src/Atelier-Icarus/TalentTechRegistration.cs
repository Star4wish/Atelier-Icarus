using System;
using System.Collections.Generic;
using System.Linq;
using AtelierIcarus.Core;
using DSPCore;

namespace AtelierIcarus
{
    /// <summary>
    /// v2 native technology integration for all 143 talent nodes (the 143-node v2 roster) plus two independent
    /// technologies (#9219 quality-cap-999, #9220 prism-research) = 145 total.
    /// Normal nodes are 3-level native Upgrade techs costing the real talent.point item; key nodes are 1-level
    /// voucher techs that never cost talent points; the 8 infinite/apex nodes are high-cap Upgrade techs
    /// (INF-M3 caps at 40, the other 7 at 10000) costing a constant 1 talent.point per level with zero gear bonus.
    /// Eligibility is enforced by Core NativeTalentGate (row-spent, spec lock, any-R15 / spent>=12 infinite gates)
    /// through NativeTalentGatePatch; native PreTechs are only used for #9219 (requires TW05) and INF-A1 (requires #9219).
    /// </summary>
    public static class AtelierTalentTechRegistration
    {
        public const string TalentPointId = "talent.point";
        public const string TalentPointNameKey = "ateliericarus.talent.point.name";
        public const string TalentPointDescKey = "ateliericarus.talent.point.desc";
        public const int TalentPointStack = TalentTechPolicy.TalentPointStack; // 1000 (was 100)
        public const int InitialTalentPointItems = 2; // level-1 base reward 1 + opening gift 1 (fills the formerly missing milestone point)
        public const string Tw04StableKey = "talent-tw04";
        public const int Tw04PreferredId = TalentTechPolicy.TalentTechIdStart; // 9000
        public const string Tw04NameKey = "ateliericarus.talent.tw04.name";
        public const string Tw04DescKey = "ateliericarus.talent.tw04.desc";
        // Independent native technology (NOT one of the 143 talent specs): unlocks alchemy quality cap 999
        // and the 9 A-stage crown voucher recipes in the alchemy workshop. Native Upgrade page, max level 1,
        // requires TW05 >= 1, costs talent.point items like an ordinary talent.
        public const string QualityCapTechStableKey = "talent-quality-cap-999";
        public const string QualityCapTechNameKey = "ateliericarus.tech.qualitycap999.name";
        public const string QualityCapTechDescKey = "ateliericarus.tech.qualitycap999.desc";
        public const int QualityCapTechPreferredId = 9219;
        public const int QualityCapTechMaxLevel = 1;
        // Compatibility aliases retained for Plugin.cs selftest (reads QualityCapTechItemPoints) and any external cost reader.
        public const int QualityCapTechItemPoints = TalentTechPolicy.ManualResearchItemPoints; // 30
        public const int QualityCapTechHashNeeded = TalentTechPolicy.ManualResearchHashNeeded; // 120
        public const float QualityCapTechPosX = 35.5f;
        public const float QualityCapTechPosY = -84.4f; // alchemy column 1, row 9
        public const string QualityCapTechIconResource = "AtelierIcarus.TechIcon.tech_alch_quality.png";
        // Independent research-gate native technology: consumes one real Rare gear variant item and unlocks the A-stage calibration prism recipe in the alchemy workshop.
        public const string PrismResearchTechStableKey = CalibrationPrismResearchPolicy.TechStableKey;
        public const string PrismResearchTechNameKey = CalibrationPrismResearchPolicy.TechNameKey;
        public const string PrismResearchTechDescKey = CalibrationPrismResearchPolicy.TechDescKey;
        public const int PrismResearchTechPreferredId = CalibrationPrismResearchPolicy.PreferredTechId; // 9220
        public const int PrismResearchTechMaxLevel = CalibrationPrismResearchPolicy.MaxLevel;
        public const int PrismResearchTechItemPoints = CalibrationPrismResearchPolicy.CostItemPoints;
        public const int PrismResearchTechHashNeeded = CalibrationPrismResearchPolicy.HashNeeded;
        public const float PrismResearchTechPosX = 38.1f;
        public const float PrismResearchTechPosY = -81.6f; // alchemy column 2, row 8
        public const string PrismResearchTechIconResource = "AtelierIcarus.TechIcon.tech_key_directional_calibration.png";

        public sealed class NativeTalentSpec
        {
            public string NodeId, StableKey, NameKey, DescKey, Tree, Branch, Kind, NameZh, Effect, IconResource, CostItemKey;
            public int Row, BranchIndex, PreferredId, MaxLevel;
            public bool IsKey;
            public bool IsInfinite;
            public float X, Y;
        }

        // v2 branch names: survival b2 工蜂->天穹, mobility b0 疾行->巡天. Voucher branch codes stay frozen (see CombatTalentCatalog).
        private static readonly Dictionary<string, string[]> BranchNames = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["fire"] = new[] { "光矛", "弹幕", "蜂群" },
            ["survival"] = new[] { "壁垒", "铁壁", "天穹" },
            ["mobility"] = new[] { "巡天", "星跃", "反应堆" },
        };
        public static readonly IReadOnlyList<NativeTalentSpec> Specs = BuildSpecs();
        public static int TalentPointRuntimeId { get; private set; }
        public static int QualityCapTechRuntimeId { get; private set; }
        public static int PrismResearchTechRuntimeId { get; private set; }
        public static int PrismRecipeRuntimeId { get; private set; }
        public static readonly HashSet<int> OwnedRuntimeTechIds = new HashSet<int>();
        public static bool AllRuntimeResolved { get { return OwnedRuntimeTechIds.Count == TalentTechPolicy.CanonicalNodeCount && QualityCapTechRuntimeId > 0 && PrismResearchTechRuntimeId > 0; } }
        public static string RuntimeSummary { get; private set; } = "not-registered";
        public static string RuntimeTableSummary { get; private set; } = "not-registered";

        /// <summary>True for all 143 native talent specs plus the independent quality-cap and prism-research technologies. Used for XP exclusion and cap enforcement.</summary>
        public static bool IsOwnedTechId(int techId)
        {
            return OwnedRuntimeTechIds.Contains(techId) || (QualityCapTechRuntimeId > 0 && techId == QualityCapTechRuntimeId) || (PrismResearchTechRuntimeId > 0 && techId == PrismResearchTechRuntimeId);
        }

        /// <summary>Native multi-level completed check (curLevel reaches MaxLevel). Key states may keep raw unlocked=false, so do not rely on that flag alone.</summary>
        public static bool IsQualityCap999Completed(GameHistoryData history)
        {
            if (history == null || history.techStates == null || QualityCapTechRuntimeId <= 0) return false;
            TechState state;
            return history.techStates.TryGetValue(QualityCapTechRuntimeId, out state) && state.maxLevel > 0 && state.curLevel >= state.maxLevel;
        }
        public static bool IsPrismResearchCompleted(GameHistoryData history)
        {
            if (history == null || history.techStates == null || PrismResearchTechRuntimeId <= 0) return false;
            TechState state;
            return history.techStates.TryGetValue(PrismResearchTechRuntimeId, out state) && state.maxLevel > 0 && state.curLevel >= state.maxLevel;
        }

        /// <summary>Native maxLevel=1 research reaches curLevel==maxLevel without setting unlocked or invoking UnlockRecipes/DequeueTech.
        /// Treat curLevel>=maxLevel as effective completion for our independent techs (quality-cap-999 and prism-research): unlock every
        /// recipe in the tech's native UnlockRecipes through native GameHistoryData.UnlockRecipe and remove the completed queue entry so
        /// research cannot consume a second item. Only acts on our own techs; completion is recorded solely by native TechState.</summary>
        public static void SyncIndependentTechCompletions(GameHistoryData history)
        {
            if (history == null || history.techStates == null) return;
            SyncCompletedTechRecipeUnlocks(history, QualityCapTechRuntimeId, "QUALITY_CAP_999");
            SyncCompletedTechRecipeUnlocks(history, PrismResearchTechRuntimeId, "PRISM_RESEARCH");
        }
        private static void SyncCompletedTechRecipeUnlocks(GameHistoryData history, int techId, string tag)
        {
            if (techId <= 0) return;
            TechState state;
            if (!history.techStates.TryGetValue(techId, out state) || state.maxLevel <= 0 || state.curLevel < state.maxLevel) return;
            TechProto proto = LDB.techs.Select(techId);
            if (proto == null) return;
            int[] unlocks = proto.UnlockRecipes ?? Array.Empty<int>();
            int newlyUnlocked = 0;
            for (int i = 0; i < unlocks.Length; i++)
            {
                int rid = unlocks[i];
                if (rid <= 0) continue;
                if (history.recipeUnlocked != null && !history.recipeUnlocked.Contains(rid)) { history.UnlockRecipe(rid); newlyUnlocked++; }
            }
            bool dequeuedNow = false;
            if (history.currentTech == techId)
            {
                int index = -1;
                if (history.techQueue != null) for (int i = 0; i < history.techQueue.Length; i++) if (history.techQueue[i] == techId) { index = i; break; }
                if (index >= 0) history.RemoveTechInQueue(index); else history.PauseTechQueue();
                dequeuedNow = true;
            }
            if (newlyUnlocked > 0 || dequeuedNow)
                AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [" + tag + "] EFFECTIVE-COMPLETION techId=#" + techId + " cur=" + state.curLevel + "/" + state.maxLevel + "; unlockedRecipes=" + newlyUnlocked + "/" + unlocks.Length + "; dequeueCompletedEntry=" + dequeuedNow + "; source=nativeTechStateCurEqualsMax; noExtraItemConsumed=true");
        }

        private static string Slug(string nodeId) { return nodeId.ToLowerInvariant().Replace('.', '-'); }
        private static string StableKeyFor(string nodeId) { return nodeId == "TW04" ? Tw04StableKey : "talent-" + Slug(nodeId); }
        private static string NameKeyFor(string nodeId) { return nodeId == "TW04" ? Tw04NameKey : "ateliericarus.talent." + Slug(nodeId) + ".name"; }
        private static string DescKeyFor(string nodeId) { return nodeId == "TW04" ? Tw04DescKey : "ateliericarus.talent." + Slug(nodeId) + ".desc"; }

        private static IReadOnlyList<NativeTalentSpec> BuildSpecs()
        {
            var list = new List<NativeTalentSpec>(); int nextId = Tw04PreferredId + 1;
            foreach (TalentArtBinding b in AtelierTalentArtBindings.All)
            {
                bool isKey = b.Kind == "key";
                bool isInfinite = b.Kind == "infinite";
                var s = new NativeTalentSpec
                {
                    NodeId = b.NodeId, StableKey = StableKeyFor(b.NodeId), NameKey = NameKeyFor(b.NodeId), DescKey = DescKeyFor(b.NodeId),
                    Tree = b.Tree, Row = b.Row, Branch = b.Branch, Kind = b.Kind, NameZh = b.NameZh, Effect = b.Effect,
                    IconResource = b.IconResource, PreferredId = b.NodeId == "TW04" ? Tw04PreferredId : nextId++,
                    IsKey = isKey, IsInfinite = isInfinite,
                    MaxLevel = isKey ? TalentTechPolicy.KeyLevelCap
                        : isInfinite ? (b.NodeId == "combat.mobility.inf.c2" ? TalentTechPolicy.InfM3LevelCap : TalentTechPolicy.InfiniteLevelCap)
                        : TalentTechPolicy.DefaultOrdinaryLevelCap,
                };
                if (isKey)
                {
                    if (b.Tree == "alchemy")
                    {
                        TalentNodeDef d; if (!AlchemyTalentCatalog.TryGet(b.NodeId, out d) || !d.IsKey) throw new InvalidOperationException("Missing alchemy key catalog entry " + b.NodeId);
                        s.CostItemKey = d.KeyItemId;
                    }
                    else
                    {
                        CombatKeyDef d; if (!CombatTalentCatalog.TryGetKey(b.NodeId, out d)) throw new InvalidOperationException("Missing combat key catalog entry " + b.NodeId);
                        s.CostItemKey = d.ItemId;
                    }
                }
                else s.CostItemKey = TalentPointId;
                list.Add(s);
            }
            if (list.Count != TalentTechPolicy.CanonicalNodeCount) throw new InvalidOperationException("Talent roster integrity failure: total=" + list.Count);
            if (list.Count(x => x.IsKey) != 37 || list.Count(x => x.IsInfinite) != 8 || list.Count(x => !x.IsKey && !x.IsInfinite) != 98)
                throw new InvalidOperationException("Talent roster kind split failure: keys=" + list.Count(x => x.IsKey) + ";infinite=" + list.Count(x => x.IsInfinite) + ";normal=" + list.Count(x => !x.IsKey && !x.IsInfinite));
            if (list.Select(x => x.StableKey).Distinct(StringComparer.Ordinal).Count() != TalentTechPolicy.CanonicalNodeCount
                || list.Select(x => x.PreferredId).Distinct().Count() != TalentTechPolicy.CanonicalNodeCount
                || list.Min(x => x.PreferredId) != Tw04PreferredId || list.Max(x => x.PreferredId) != 9142)
                throw new InvalidOperationException("Talent key/id uniqueness failure");
            if (list.Any(x => x.PreferredId == QualityCapTechPreferredId || x.PreferredId == PrismResearchTechPreferredId))
                throw new InvalidOperationException("Independent tech id collides with the talent roster");
            foreach (NativeTalentSpec s in list) AssignLayout(s);
            VerifyLayout(list);
            return list;
        }

        /// <summary>Borderlands page-1 layout. Combat trees use row spacing 2.8 (rows 1..16 at Y=-62..-104),
        /// three columns at branch index 0/1/2 with 2.6 horizontal spacing; common/dawn nodes sit at the center column.</summary>
        private static void AssignLayout(NativeTalentSpec s)
        {
            if (s.Tree == "alchemy") { AssignAlchemyLayout(s); return; }
            if (s.Tree != "fire" && s.Tree != "survival" && s.Tree != "mobility") throw new InvalidOperationException("Unknown tree " + s.Tree);
            float centerX = s.Tree == "fire" ? 5.5f : s.Tree == "survival" ? 15.5f : 25.5f;
            s.BranchIndex = string.IsNullOrEmpty(s.Branch) ? 1 : Array.IndexOf(BranchNames[s.Tree], s.Branch);
            if (s.BranchIndex < 0) throw new InvalidOperationException("Invalid combat branch " + s.Tree + "/" + s.Branch);
            s.X = centerX + (s.BranchIndex - 1) * 2.6f;
            s.Y = -62.0f - (s.Row - 1) * 2.8f;
        }

        /// <summary>Alchemy 3-column vertical tree (X = 32.9/35.5/38.1, Y = -62 - (row-1)*2.8).
        /// Col0: TS01..06 (1..6) + TK01..03 (7..9); Col1: TA01..06 (1..6) + TAK01..02 (7..8) [+ #9219 row 9];
        /// Col2: TW01..05 (1..5) + TWK01..02 (6..7) [+ #9220 row 8]; INF-A1 at (35.5, -90).</summary>
        private static void AssignAlchemyLayout(NativeTalentSpec s)
        {
            string id = s.NodeId;
            s.BranchIndex = -1;
            if (id == "INF-A1") { s.X = 35.5f; s.Y = -90.0f; return; }
            int col, baseRow; string prefix;
            if (id.StartsWith("TS", StringComparison.Ordinal)) { col = 0; baseRow = 0; prefix = "TS"; }
            else if (id.StartsWith("TK", StringComparison.Ordinal)) { col = 0; baseRow = 6; prefix = "TK"; }
            else if (id.StartsWith("TAK", StringComparison.Ordinal)) { col = 1; baseRow = 6; prefix = "TAK"; }
            else if (id.StartsWith("TA", StringComparison.Ordinal)) { col = 1; baseRow = 0; prefix = "TA"; }
            else if (id.StartsWith("TWK", StringComparison.Ordinal)) { col = 2; baseRow = 5; prefix = "TWK"; }
            else if (id.StartsWith("TW", StringComparison.Ordinal)) { col = 2; baseRow = 0; prefix = "TW"; }
            else throw new InvalidOperationException("Unknown alchemy node id " + id);
            int ord;
            if (!int.TryParse(id.Substring(prefix.Length), out ord) || ord < 1) throw new InvalidOperationException("Invalid alchemy ordinal " + id);
            int row = baseRow + ord;
            s.X = 32.9f + col * 2.6f;
            s.Y = -62.0f - (row - 1) * 2.8f;
        }

        /// <summary>Fail-fast layout check: every one of the 145 techs (143 specs + #9219 + #9220) sits at Y <= -62
        /// (below the Mechanical Dawn clearance band) and every pair is >= 2.6 apart (MinSafeNodeDistance is 2.5).</summary>
        private static void VerifyLayout(IReadOnlyList<NativeTalentSpec> specs)
        {
            int n = specs.Count + 2;
            var xs = new float[n]; var ys = new float[n]; var ids = new string[n];
            int k = 0;
            foreach (var s in specs) { xs[k] = s.X; ys[k] = s.Y; ids[k] = s.NodeId; k++; }
            xs[k] = QualityCapTechPosX; ys[k] = QualityCapTechPosY; ids[k] = "QUALITY_CAP_999"; k++;
            xs[k] = PrismResearchTechPosX; ys[k] = PrismResearchTechPosY; ids[k] = "PRISM_RESEARCH";
            const double minDist = 2.6 - 1e-4; int collisions = 0; var offenders = new List<string>(); double observedMin = double.MaxValue;
            for (int i = 0; i < n; i++)
            {
                if (ys[i] > -62f) throw new InvalidOperationException("Node above Mechanical Dawn clearance Y<=-62: " + ids[i] + " Y=" + ys[i]);
                for (int j = i + 1; j < n; j++)
                {
                    double dx = (double)xs[i] - xs[j], dy = (double)ys[i] - ys[j];
                    double d = Math.Sqrt(dx * dx + dy * dy);
                    if (d < observedMin) observedMin = d;
                    if (d < minDist) { collisions++; if (offenders.Count < 16) offenders.Add(ids[i] + "<->" + ids[j] + "@" + d.ToString("0.000")); }
                }
            }
            if (collisions != 0)
                throw new InvalidOperationException("Borderlands layout collision pairs=" + collisions + ";observedMin=" + observedMin.ToString("0.000") + ": " + string.Join("; ", offenders));
        }

        public static bool IsOwnedTechAtCap(int techId)
        {
            if (!IsOwnedTechId(techId) || GameMain.history == null) return false;
            TechState state;
            return GameMain.history.techStates != null && GameMain.history.techStates.TryGetValue(techId, out state) && state.maxLevel > 0 && state.curLevel >= state.maxLevel;
        }
        public static NativeTalentSpec FindRuntimeSpec(int runtimeTechId)
        {
            return Specs.FirstOrDefault(x => x.PreferredId == runtimeTechId);
        }

        /// <summary>Completed native level of an ordinary talent node by stable NodeId (0 if missing/unowned).</summary>
        public static int OrdinaryLevel(string nodeId)
        {
            NativeTalentSpec n = Specs.FirstOrDefault(x => x.NodeId == nodeId);
            if (n == null || GameMain.history == null || GameMain.history.techStates == null) return 0;
            TechState s;
            return GameMain.history.techStates.TryGetValue(n.PreferredId, out s) ? s.curLevel : 0;
        }
        /// <summary>Effective key-unlocked flag for a key NodeId, or for the special "QUALITY_CAP_999" pseudo-key (#9219 completion).</summary>
        private static bool KeyUnlocked(string nodeId)
        {
            if (nodeId == "QUALITY_CAP_999") return IsQualityCap999Completed(GameMain.history);
            NativeTalentSpec n = Specs.FirstOrDefault(x => x.NodeId == nodeId);
            return n != null && GameMain.history != null && GameMain.history.TechUnlocked(n.PreferredId);
        }

        public static string CheckNativeGate(int runtimeTechId)
        {
            // Independent #9219 quality-cap-999: requires TW05 >= 1 (no spec-lock / row gate).
            if (QualityCapTechRuntimeId > 0 && runtimeTechId == QualityCapTechRuntimeId)
                return NativeTalentGate.CheckQualityCap999(OrdinaryLevel) ? "ok=quality-cap-999" : "locked=quality-cap-999;need=TW05>=1";
            // Independent #9220 prism-research: no gate (consumes a real rare variant; native max-1).
            if (PrismResearchTechRuntimeId > 0 && runtimeTechId == PrismResearchTechRuntimeId)
                return "ok=prism-research";
            NativeTalentSpec spec = FindRuntimeSpec(runtimeTechId);
            if (spec == null || GameMain.history == null || GameMain.history.techStates == null) return "locked=unknown-owned-talent";
            // Combat spent counts ONLY combat normal nodes (never keys, never infinite nodes).
            int spent = 0;
            foreach (NativeTalentSpec n in Specs)
            {
                if (n.Tree != spec.Tree || !CombatTalentCatalog.IsCombatNormalNodeId(n.NodeId)) continue;
                TechState s; if (GameMain.history.techStates.TryGetValue(n.PreferredId, out s)) spent += s.curLevel;
            }
            // Spec lock is set by the R12 star-II key unlocked in each tree (locking R13..R15).
            int selected = -1;
            if (spec.Tree != "alchemy")
            {
                foreach (NativeTalentSpec n in Specs)
                {
                    if (n.Tree != spec.Tree || !n.IsKey || n.Row != 12) continue;
                    if (GameMain.history.TechUnlocked(n.PreferredId)) selected = n.BranchIndex;
                }
            }
            return NativeTalentGate.Check(spec.NodeId, spec.Tree, spec.Row, spec.BranchIndex, spec.IsKey, spent, selected, OrdinaryLevel, KeyUnlocked);
        }

        public static AlchemyTalentRanks ReadNativeAlchemyRanks(GameHistoryData history)
        {
            if (history == null || history.techStates == null) return new AlchemyTalentRanks();
            // FromNativeProgress iterates AlchemyTalentCatalog.All (17 normals + 7 keys + INF-A1), so INF_A1 is read here too.
            return AlchemyTalentRanks.FromNativeProgress(
                id => { NativeTalentSpec n = Specs.FirstOrDefault(x => x.Tree == "alchemy" && x.NodeId == id); TechState s; return n != null && history.techStates.TryGetValue(n.PreferredId, out s) ? s.curLevel : 0; },
                id => { NativeTalentSpec n = Specs.FirstOrDefault(x => x.Tree == "alchemy" && x.NodeId == id); return n != null && history.TechUnlocked(n.PreferredId); });
        }

        public static void RegisterText(ModContext mod)
        {
            mod.Localization.SetText(TalentPointNameKey, "zh-CN", "天赋点");
            mod.Localization.SetText(TalentPointNameKey, "en-US", "Talent Point");
            mod.Localization.SetText(TalentPointDescKey, "zh-CN", "机甲升级时定量发放。在原版科技页的升级标签中手动研究普通/无限天赋科技时消耗，每提升1级消耗1点。关键天赋消耗专用凭证，不耗点。");
            mod.Localization.SetText(TalentPointDescKey, "en-US", "Granted in fixed amounts on mecha level-up. Consumed by mecha manual research of ordinary and infinite talent technologies in the vanilla Upgrade page, one per level. Key talents use dedicated vouchers, never talent points.");
            foreach (NativeTalentSpec s in Specs)
            {
                string zh, en;
                if (s.IsKey)
                {
                    zh = s.NameZh + "（" + s.NodeId + "）— " + s.Effect + "。关键天赋：消耗专用凭证解锁，不耗天赋点；前置等级/专精门槛由原生门控裁定。";
                    en = s.NodeId + " key voucher talent (max level 1, zero talent point cost). Eligibility is enforced by the native talent gate.";
                }
                else if (s.IsInfinite)
                {
                    zh = s.NameZh + "（" + s.NodeId + "）— " + s.Effect + "。无限巅峰节点：每级消耗1个天赋点，封顶" + s.MaxLevel + "级；装备加成恒为0。";
                    en = s.NodeId + " infinite talent (1 Talent Point per level, cap " + s.MaxLevel + ", zero gear bonus).";
                }
                else
                {
                    zh = s.NameZh + "（" + s.NodeId + "）— " + s.Effect + "。普通天赋：每级消耗1个天赋点，封顶" + s.MaxLevel + "级。";
                    en = s.NodeId + " ordinary talent (max level " + s.MaxLevel + ", 1 Talent Point per level).";
                }
                mod.Localization.SetText(s.NameKey, "zh-CN", s.NameZh); mod.Localization.SetText(s.NameKey, "en-US", s.NameZh);
                mod.Localization.SetText(s.DescKey, "zh-CN", zh); mod.Localization.SetText(s.DescKey, "en-US", en);
            }
            mod.Localization.SetText(QualityCapTechNameKey, "zh-CN", "炼金品质上限·999");
            mod.Localization.SetText(QualityCapTechNameKey, "en-US", "Alchemy Quality Cap 999");
            mod.Localization.SetText(QualityCapTechDescKey, "zh-CN", "独立原生科技（#9219）。研究完成需终检打磨 TW05 ≥ 1。完成后，本MOD自管炼金产物的品质上限由100提升至999，并在炼金工坊调合工作台解锁9个A阶段王冠级K类凭证配方；不影响物品堆叠上限，也不是原版增产点数。1级，研究消耗1个天赋点物品（沿用普通天赋的原生研究机制）。");
            mod.Localization.SetText(QualityCapTechDescKey, "en-US", "Independent native technology (#9219). Requires TW05 >= 1. When completed, the mod's alchemy quality ceiling rises from 100 to 999 and the 9 A-stage crown K-class voucher recipes unlock in the Atelier alchemy workbench. Not stack size and not vanilla proliferator points. Max level 1; research consumes one talent-point item via the native research mechanism.");
            mod.Localization.SetText(PrismResearchTechNameKey, "zh-CN", "校准棱镜解析");
            mod.Localization.SetText(PrismResearchTechNameKey, "en-US", "Calibration Prism Analysis");
            mod.Localization.SetText(PrismResearchTechDescKey, "zh-CN", "独立原生科技。研究成本实际消耗1件真实稀有变体：MK-I稀有·光子长矛（模板α）（gear.photon_lance.mk1.rare.tpl0）。完成后在炼金工坊调合工作台解锁A阶段配方「校准棱镜」（voucher-a.alch.calibration_prism）。不建立任何额外持久标记，仅由原生TechState记录完成。");
            mod.Localization.SetText(PrismResearchTechDescKey, "en-US", "Independent native technology. Research actually consumes one real Rare gear variant item: MK-I Rare Photon Lance (Template Alpha) (gear.photon_lance.mk1.rare.tpl0). Completion unlocks the A-stage Calibration Prism recipe (voucher-a.alch.calibration_prism) in the Atelier alchemy workbench. No extra persistent marker is created; only native TechState records completion.");
        }

        public static void Register(ModContext mod)
        {
            if (mod == null) throw new ArgumentNullException(nameof(mod));
            RegisterText(mod);
            var assembly = typeof(AtelierIcarusPlugin).Assembly;
            string pointIcon = "AtelierIcarus.Icon.tab.png";
            if (assembly.GetManifestResourceInfo(pointIcon) == null) throw new InvalidOperationException("Missing talent point icon " + pointIcon);
            foreach (NativeTalentSpec s in Specs) if (assembly.GetManifestResourceInfo(s.IconResource) == null) throw new InvalidOperationException("Missing talent icon " + s.IconResource + " for " + s.NodeId);
            if (assembly.GetManifestResourceInfo(QualityCapTechIconResource) == null) throw new InvalidOperationException("Missing quality-cap tech icon " + QualityCapTechIconResource);
            if (assembly.GetManifestResourceInfo(PrismResearchTechIconResource) == null) throw new InvalidOperationException("Missing prism-research tech icon " + PrismResearchTechIconResource);
            if (AtelierOldTechReplacement.VanillaOldMechaTechIds.Contains(QualityCapTechPreferredId)) throw new InvalidOperationException("Independent quality-cap tech id collides with the old mecha replacement whitelist: " + QualityCapTechPreferredId);
            if (AtelierOldTechReplacement.VanillaOldMechaTechIds.Contains(PrismResearchTechPreferredId)) throw new InvalidOperationException("Independent prism-research tech id collides with the old mecha replacement whitelist: " + PrismResearchTechPreferredId);
            AtelierIconPaths.MountItemIcons(mod);
            AtelierIconPaths.MountTechIcons(mod);
            mod.Data(data =>
            {
                data.CreateHiddenItem(TalentPointId, EItemType.Material, TalentPointStack).Name(TalentPointNameKey).Description(TalentPointDescKey).Icon(AtelierIconPaths.ItemPath(pointIcon)).UnlockAlways();
                foreach (NativeTalentSpec s in Specs)
                {
                    var builder = data.CreateTech(new ProtoStableId(s.StableKey, s.PreferredId), ResearchCost.Hash(TalentTechPolicy.ManualResearchHashNeeded, new ItemAmount(s.CostItemKey, TalentTechPolicy.ManualResearchItemPoints)))
                        .Name(s.NameKey).Description(s.DescKey).Page(TechPage.Upgrade).LabTech(false).Position(s.X, s.Y).Icon(AtelierIconPaths.TechPath(s.IconResource));
                    // INF-A1 requires #9219 (quality-cap-999); no other talent spec carries a native PreTech (gates are rule-based).
                    if (s.NodeId == "INF-A1") builder.PreTech(QualityCapTechStableKey);
                    // LevelCoef1/LevelCoef2 = 0 -> constant 1 talent.point per level via vanilla TechProto.GetHashNeeded(level).
                    builder.Configure(proto => { proto.Level = 0; proto.MaxLevel = s.MaxLevel; proto.LevelCoef1 = 0; proto.LevelCoef2 = 0; proto.Published = true; proto.IsHiddenTech = false; proto.IsLabTech = false; });
                }
                var capBuilder = data.CreateTech(new ProtoStableId(QualityCapTechStableKey, QualityCapTechPreferredId), ResearchCost.Hash(TalentTechPolicy.ManualResearchHashNeeded, new ItemAmount(TalentPointId, TalentTechPolicy.ManualResearchItemPoints)))
                    .Name(QualityCapTechNameKey).Description(QualityCapTechDescKey).Page(TechPage.Upgrade).LabTech(false)
                    .Position(QualityCapTechPosX, QualityCapTechPosY).Icon(AtelierIconPaths.TechPath(QualityCapTechIconResource))
                    .PreTech(StableKeyFor("TW05")); // #9219 requires TW05 >= 1
                capBuilder.Configure(proto => { proto.Level = 0; proto.MaxLevel = QualityCapTechMaxLevel; proto.LevelCoef1 = 0; proto.LevelCoef2 = 0; proto.Published = true; proto.IsHiddenTech = false; proto.IsLabTech = false; });
                var prismBuilder = data.CreateTech(new ProtoStableId(PrismResearchTechStableKey, PrismResearchTechPreferredId), ResearchCost.Hash(PrismResearchTechHashNeeded, new ItemAmount(CalibrationPrismResearchPolicy.CostItemStableKey, PrismResearchTechItemPoints)))
                    .Name(PrismResearchTechNameKey).Description(PrismResearchTechDescKey).Page(TechPage.Upgrade).LabTech(false)
                    .Position(PrismResearchTechPosX, PrismResearchTechPosY).Icon(AtelierIconPaths.TechPath(PrismResearchTechIconResource));
                prismBuilder.Configure(proto => { proto.Level = 0; proto.MaxLevel = PrismResearchTechMaxLevel; proto.LevelCoef1 = 0; proto.LevelCoef2 = 0; proto.Published = true; proto.IsHiddenTech = false; proto.IsLabTech = false; });
            }, options: o => o.Purpose = "Atelier-Icarus v2 all 143 talent nodes, the independent quality-cap-999 technology (#9219 requires TW05), and the prism-research gate technology (#9220, real rare variant cost, unlocks prism recipe)");
            mod.DataFinalFixes(ctx => AtelierOldTechReplacement.Apply(ctx), options: o => o.Purpose = "Atelier-Icarus v2 old mecha-upgrade technology hide/unlock-function removal before gameplay");
        }

        public static void ResolveRuntime(ProtoPhaseContext ctx)
        {
            OwnedRuntimeTechIds.Clear(); QualityCapTechRuntimeId = 0; PrismResearchTechRuntimeId = 0; PrismRecipeRuntimeId = 0;
            if (ctx == null) { RuntimeSummary = "postload-context-null"; RuntimeTableSummary = RuntimeSummary; return; }
            int itemId; bool itemOk = ctx.TryGetItemId(TalentPointId, out itemId);
            TalentPointRuntimeId = itemOk ? itemId : 0;
            var invalid = new List<string>(); int normals = 0, keys = 0, infinites = 0, pricesOk = 0, prereqsOk = 0;
            foreach (NativeTalentSpec s in Specs)
            {
                TechProto tech;
                if (!ctx.TryGetTech(s.PreferredId, out tech) || tech == null) { invalid.Add(s.NodeId + ":missing"); continue; }
                OwnedRuntimeTechIds.Add(tech.ID);
                if (tech.page != 1 || tech.IsLabTech || tech.Published == false || tech.IsHiddenTech || tech.IsObsolete) invalid.Add(s.NodeId + ":flags");
                if (tech.MaxLevel != s.MaxLevel) invalid.Add(s.NodeId + ":max=" + tech.MaxLevel);
                if (tech.LevelCoef1 != 0 || tech.LevelCoef2 != 0) invalid.Add(s.NodeId + ":coef");
                int costId; bool resolved = ctx.TryGetItemId(s.CostItemKey, out costId);
                if (!resolved || tech.Items == null || tech.Items.Length != 1 || tech.Items[0] != costId || tech.ItemPoints == null || tech.ItemPoints.Length != 1 || tech.ItemPoints[0] != TalentTechPolicy.ManualResearchItemPoints) invalid.Add(s.NodeId + ":cost");
                else pricesOk++;
                if (s.IsKey) { keys++; if (!resolved || tech.Items[0] == itemId) invalid.Add(s.NodeId + ":key-costs-points"); }
                else if (s.IsInfinite) { infinites++; if (!resolved || tech.Items[0] != itemId) invalid.Add(s.NodeId + ":infinite-not-point"); }
                else { normals++; if (!resolved || tech.Items[0] != itemId) invalid.Add(s.NodeId + ":normal-not-point"); }
                // Only INF-A1 carries a native PreTech (#9219 quality-cap-999); every other spec is gate-only.
                int expectedPre = s.NodeId == "INF-A1" ? 1 : 0;
                int preCount = tech.PreTechs == null ? 0 : tech.PreTechs.Length;
                if (preCount == expectedPre) prereqsOk++; else invalid.Add(s.NodeId + ":prereq=" + preCount + "/" + expectedPre);
            }
            bool capOk = false;
            TechProto capTech;
            if (!ctx.TryGetTech(QualityCapTechPreferredId, out capTech) || capTech == null) invalid.Add("QUALITY_CAP_999:missing");
            else
            {
                QualityCapTechRuntimeId = capTech.ID;
                bool capFlags = capTech.page == 1 && !capTech.IsLabTech && capTech.Published && !capTech.IsHiddenTech && !capTech.IsObsolete;
                bool capMax = capTech.MaxLevel == QualityCapTechMaxLevel;
                int capCostId; bool capCostResolved = ctx.TryGetItemId(TalentPointId, out capCostId);
                bool capCost = capCostResolved && capTech.Items != null && capTech.Items.Length == 1 && capTech.Items[0] == capCostId && capTech.ItemPoints != null && capTech.ItemPoints.Length == 1 && capTech.ItemPoints[0] == TalentTechPolicy.ManualResearchItemPoints;
                bool capPrereq = capTech.PreTechs != null && capTech.PreTechs.Length == 1; // TW05
                if (!capFlags) invalid.Add("QUALITY_CAP_999:flags");
                if (!capMax) invalid.Add("QUALITY_CAP_999:max=" + capTech.MaxLevel);
                if (!capCost) invalid.Add("QUALITY_CAP_999:cost");
                if (!capPrereq) invalid.Add("QUALITY_CAP_999:prereq=" + (capTech.PreTechs == null ? -1 : capTech.PreTechs.Length));
                capOk = capFlags && capMax && capCost && capPrereq;
            }
            bool prismOk = false;
            int variantRuntimeId; bool variantResolved = ctx.TryGetItemId(CalibrationPrismResearchPolicy.CostItemStableKey, out variantRuntimeId);
            PrismRecipeRuntimeId = 0; // B-stage RecipeProto retired; the A-stage gate is evaluated by AlchemyRecipeCatalog.RequiresPrismResearch
            TechProto prismTech;
            if (!ctx.TryGetTech(PrismResearchTechPreferredId, out prismTech) || prismTech == null) invalid.Add("PRISM_RESEARCH:missing");
            else
            {
                PrismResearchTechRuntimeId = prismTech.ID;
                bool pFlags = prismTech.page == 1 && !prismTech.IsLabTech && prismTech.Published && !prismTech.IsHiddenTech && !prismTech.IsObsolete;
                bool pMax = prismTech.MaxLevel == PrismResearchTechMaxLevel;
                bool pCost = variantResolved && prismTech.Items != null && prismTech.Items.Length == 1 && prismTech.Items[0] == variantRuntimeId && prismTech.ItemPoints != null && prismTech.ItemPoints.Length == 1 && prismTech.ItemPoints[0] == PrismResearchTechItemPoints;
                bool pPrereq = prismTech.PreTechs != null && prismTech.PreTechs.Length == 0;
                if (!pFlags) invalid.Add("PRISM_RESEARCH:flags");
                if (!pMax) invalid.Add("PRISM_RESEARCH:max=" + prismTech.MaxLevel);
                if (!pCost) invalid.Add("PRISM_RESEARCH:cost");
                if (!pPrereq) invalid.Add("PRISM_RESEARCH:prereq=" + (prismTech.PreTechs == null ? -1 : prismTech.PreTechs.Length));
                prismOk = pFlags && pMax && pCost && pPrereq;
            }
            RuntimeTableSummary = "itemKey=" + TalentPointId + "#" + TalentPointRuntimeId + ";owned=" + OwnedRuntimeTechIds.Count + "/143;normal=" + normals + "/98;key=" + keys + "/37;infinite=" + infinites + "/8;keyNeverCostsPoint=" + (keys == 37) + ";costResolved=" + pricesOk + "/143;nativePrereqCountMatched=" + prereqsOk + "/143;qualityCap999Tech=#" + QualityCapTechRuntimeId + ";qualityCapOk=" + capOk + ";prismResearchTech=#" + PrismResearchTechRuntimeId + ";prismRecipe=#" + PrismRecipeRuntimeId + ";prismResearchOk=" + prismOk + ";independentTechs=2;invalid=" + invalid.Count + (invalid.Count == 0 ? "" : "[" + string.Join(",", invalid.Take(12)) + "]");
            RuntimeSummary = RuntimeTableSummary + ";idRange=" + Specs.Min(x => x.PreferredId) + ".." + Specs.Max(x => x.PreferredId) + ";tables:normal=page1/labfalse/max3/coef0/cost=talent.point# " + TalentPointRuntimeId + ";infinite=page1/labfalse/max40or10000/coef0/cost=talent.point;key=page1/labfalse/max1/cost=single voucher;qualityCap999=preferred#" + QualityCapTechPreferredId + "/runtime#" + QualityCapTechRuntimeId + "/page1/max1/preTech=tw05/cost=talent.point;prismResearch=preferred#" + PrismResearchTechPreferredId + "/runtime#" + PrismResearchTechRuntimeId + "/page1/max1/noPrereq/cost=" + CalibrationPrismResearchPolicy.CostItemStableKey + "#" + variantRuntimeId + ";aStagePrismGate=" + CalibrationPrismResearchPolicy.PrismOutputItemKey + ";bStageRecipe=retired";
        }
    }
}
