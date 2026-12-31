using System;
using System.Collections.Generic;
using System.Linq;
using AtelierIcarus.Core;
using DSPCore;

namespace AtelierIcarus
{
    /// <summary>
    /// v1.2 native technology integration for all 219 talent nodes from the frozen art roster.
    /// Normal nodes are five-level native Upgrade techs costing the real talent.point item;
    /// key nodes are one-level native Upgrade techs costing their dedicated voucher and never talent points.
    /// Native PreTechs only express unlock-at-level-one dependencies; rank-threshold gates and actual effect writeback remain separate gameplay work.
    /// </summary>
    public static class AtelierTalentTechRegistration
    {
        public const string TalentPointId = "talent.point";
        public const string TalentPointNameKey = "ateliericarus.talent.point.name";
        public const string TalentPointDescKey = "ateliericarus.talent.point.desc";
        public const int TalentPointStack = 100;
        public const int InitialTalentPointItems = 2; // level-1 base reward 1 + opening gift 1 (fills the formerly missing milestone point)
        public const string Tw04StableKey = "talent-tw04";
        public const int Tw04PreferredId = 9000;
        public const string Tw04NameKey = "ateliericarus.talent.tw04.name";
        public const string Tw04DescKey = "ateliericarus.talent.tw04.desc";
        public const int Tw04HashNeeded = 120;
        public const int Tw04ItemPoints = 30;
        public const int Tw04LevelCap = 5;
        public const int NormalLevelCap = 5;
        public const int KeyLevelCap = 1;
        public const int FirstRuntimeId = 9000;
        // Independent 220th owned native technology (NOT one of the 219 frozen talent specs): unlocks alchemy quality cap 999.
        // Transitional design pending final prerequisites/cost: native Upgrade page, max level 1, no PreTech, costs talent.point items like an ordinary talent.
        public const string QualityCapTechStableKey = "talent-quality-cap-999";
        public const string QualityCapTechNameKey = "ateliericarus.tech.qualitycap999.name";
        public const string QualityCapTechDescKey = "ateliericarus.tech.qualitycap999.desc";
        public const int QualityCapTechPreferredId = 9219;
        public const int QualityCapTechMaxLevel = 1;
        public const int QualityCapTechItemPoints = 30;
        public const int QualityCapTechHashNeeded = 120;
        public const float QualityCapTechPosX = 29.0f;
        public const float QualityCapTechPosY = -94f; // below the Mechanical Dawn 3993/3994 clearance band (Y=-24..-62, Y=-55)
        public const string QualityCapTechIconResource = "AtelierIcarus.TechIcon.tech_alch_quality.png";
        // Independent research-gate native technology (B transitional): consumes one real Rare gear variant item and unlocks the calibration prism recipe.
        public const string PrismResearchTechStableKey = CalibrationPrismResearchPolicy.TechStableKey;
        public const string PrismResearchTechNameKey = CalibrationPrismResearchPolicy.TechNameKey;
        public const string PrismResearchTechDescKey = CalibrationPrismResearchPolicy.TechDescKey;
        public const int PrismResearchTechPreferredId = CalibrationPrismResearchPolicy.PreferredTechId;
        public const int PrismResearchTechMaxLevel = CalibrationPrismResearchPolicy.MaxLevel;
        public const int PrismResearchTechItemPoints = CalibrationPrismResearchPolicy.CostItemPoints;
        public const int PrismResearchTechHashNeeded = CalibrationPrismResearchPolicy.HashNeeded;
        public const float PrismResearchTechPosX = 32.0f;
        public const float PrismResearchTechPosY = -94f; // below the Mechanical Dawn 3993/3994 clearance band (Y=-24..-62, Y=-55)
        public const string PrismResearchTechIconResource = "AtelierIcarus.TechIcon.tech_key_directional_calibration.png";

        public sealed class NativeTalentSpec
        {
            public string NodeId, StableKey, NameKey, DescKey, Tree, Branch, Kind, NameZh, Effect, IconResource, CostItemKey;
            public int Row, BranchIndex, PreferredId, MaxLevel;
            public bool IsKey;
            public float X, Y;
            public readonly List<string> PreNodeIds = new List<string>();
        }

        private static readonly Dictionary<string, string[]> BranchNames = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["fire"] = new[] { "光矛", "弹幕", "蜂群" },
            ["survival"] = new[] { "壁垒", "铁壁", "工蜂" },
            ["mobility"] = new[] { "疾行", "星跃", "反应堆" },
        };
        private static readonly Dictionary<string, string[]> AlchemyKeyPrereqs = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["TK01"] = new[] { "TS01", "TS03" }, ["TK02"] = new[] { "TS02", "TS04" }, ["TK03"] = new[] { "TS04", "TS05" },
            ["TAK01"] = new[] { "TA02", "TA05" }, ["TAK02"] = new[] { "TAK01", "TA05" },
            ["TWK01"] = new[] { "TW01", "TW02" }, ["TWK02"] = new[] { "TW04", "TW05" },
        };
        public static readonly IReadOnlyList<NativeTalentSpec> Specs = BuildSpecs();
        public static int TalentPointRuntimeId { get; private set; }
        public static int QualityCapTechRuntimeId { get; private set; }
        public static int PrismResearchTechRuntimeId { get; private set; }
        public static int PrismRecipeRuntimeId { get; private set; }
        public static readonly HashSet<int> OwnedRuntimeTechIds = new HashSet<int>();
        public static bool AllRuntimeResolved { get { return OwnedRuntimeTechIds.Count == 219 && QualityCapTechRuntimeId > 0 && PrismResearchTechRuntimeId > 0; } }
        public static string RuntimeSummary { get; private set; } = "not-registered";
        public static string RuntimeTableSummary { get; private set; } = "not-registered";

        /// <summary>True for all 219 native talent specs plus the independent quality-cap and prism-research technologies. Used for XP exclusion and cap enforcement.</summary>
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
            var list = new List<NativeTalentSpec>(); int nextId = FirstRuntimeId + 1;
            foreach (TalentArtBinding b in AtelierTalentArtBindings.All)
            {
                bool isKey = b.Kind == "key"; var s = new NativeTalentSpec
                {
                    NodeId = b.NodeId, StableKey = StableKeyFor(b.NodeId), NameKey = NameKeyFor(b.NodeId), DescKey = DescKeyFor(b.NodeId),
                    Tree = b.Tree, Row = b.Row, Branch = b.Branch, Kind = b.Kind, NameZh = b.NameZh, Effect = b.Effect,
                    IconResource = b.IconResource, PreferredId = b.NodeId == "TW04" ? Tw04PreferredId : nextId++,
                    IsKey = isKey, MaxLevel = isKey ? KeyLevelCap : NormalLevelCap,
                };
                if (b.NodeId != "TW04") nextId += 0;
                if (isKey)
                {
                    if (b.Tree == "alchemy")
                    {
                        TalentNodeDef d; if (!AlchemyTalentCatalog.TryGet(b.NodeId, out d) || !d.IsKey) throw new InvalidOperationException("Missing alchemy key catalog entry " + b.NodeId);
                        s.CostItemKey = d.KeyItemId; s.PreNodeIds.AddRange(AlchemyKeyPrereqs[b.NodeId]);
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
            if (list.Count != 219 || list.Count(x => x.IsKey) != 46 || list.Count(x => !x.IsKey) != 173) throw new InvalidOperationException("Talent roster integrity failure: total=" + list.Count);
            if (list.Select(x => x.StableKey).Distinct(StringComparer.Ordinal).Count() != 219 || list.Select(x => x.PreferredId).Distinct().Count() != 219 || list.Min(x => x.PreferredId) != 9000 || list.Max(x => x.PreferredId) != 9218) throw new InvalidOperationException("Talent key/id uniqueness failure");
            if (list.Any(x => x.PreferredId == QualityCapTechPreferredId) || QualityCapTechPreferredId <= list.Max(x => x.PreferredId)) throw new InvalidOperationException("Independent quality-cap tech id collides with the frozen talent roster: " + QualityCapTechPreferredId);
            if (list.Any(x => x.PreferredId == PrismResearchTechPreferredId) || PrismResearchTechPreferredId <= list.Max(x => x.PreferredId) || PrismResearchTechPreferredId == QualityCapTechPreferredId) throw new InvalidOperationException("Independent prism-research tech id collides: " + PrismResearchTechPreferredId);
            var byNode = list.ToDictionary(x => x.NodeId, StringComparer.Ordinal);
            foreach (NativeTalentSpec s in list)
            {
                if (s.Tree == "alchemy")
                {
                    // Alchemy block sits right of the mobility tree, X=29 + 2.6 per slot, 6 grouped rows 4 units apart:
                    // TS normal -> TK key -> TA normal -> TAK key -> TW normal -> TWK key.
                    // The lower half is shifted -28f (rows start at Y=-62) so Y=-24..-62 stays clear for Mechanical Dawn 3993@(9,-55)/3994@(13,-55).
                    int groupRow; int prefixLen;
                    if (s.NodeId.StartsWith("TS", StringComparison.Ordinal)) { groupRow = 0; prefixLen = 2; }
                    else if (s.NodeId.StartsWith("TK", StringComparison.Ordinal)) { groupRow = 1; prefixLen = 2; }
                    else if (s.NodeId.StartsWith("TAK", StringComparison.Ordinal)) { groupRow = 3; prefixLen = 3; }
                    else if (s.NodeId.StartsWith("TA", StringComparison.Ordinal)) { groupRow = 2; prefixLen = 2; }
                    else if (s.NodeId.StartsWith("TWK", StringComparison.Ordinal)) { groupRow = 5; prefixLen = 3; }
                    else if (s.NodeId.StartsWith("TW", StringComparison.Ordinal)) { groupRow = 4; prefixLen = 2; }
                    else throw new InvalidOperationException("Unknown alchemy node id " + s.NodeId);
                    int slot;
                    if (!int.TryParse(s.NodeId.Substring(prefixLen), out slot) || slot < 1) throw new InvalidOperationException("Invalid alchemy node ordinal " + s.NodeId);
                    s.X = 29.0f + (slot - 1) * 2.6f; s.Y = -62f - groupRow * 4.0f;
                    continue;
                }
                float[] bases = { 5.5f, 14.0f, 22.5f }; int ti = s.Tree == "fire" ? 0 : s.Tree == "survival" ? 1 : 2;
                s.BranchIndex = string.IsNullOrEmpty(s.Branch) ? 1 : Array.IndexOf(BranchNames[s.Tree], s.Branch);
                if (s.Tree != "fire" && s.Tree != "survival" && s.Tree != "mobility" || (s.BranchIndex < 0)) throw new InvalidOperationException("Invalid combat branch " + s.Tree + "/" + s.Branch);
                // Combat trees occupy 25 rows (row spacing 2.68): row 1 at Y=-62, row 25 at Y=-126.32;
                // shifted -28f from the old Y=-34 start to keep Y=-24..-62 clear for Mechanical Dawn 3993@(9,-55)/3994@(13,-55).
                s.X = bases[ti] + (s.BranchIndex - 1) * 2.6f; s.Y = -62f - (s.Row - 1) * 2.68f;
                if (s.Row >= 2)
                {
                    int parentRow = s.Row == 6 ? 5 : s.Row - 1; string parentBranch = s.Row == 6 ? "" : s.Branch;
                    NativeTalentSpec parent = list.FirstOrDefault(x => x.Tree == s.Tree && x.Row == parentRow && x.Branch == parentBranch);
                    if (parent == null) throw new InvalidOperationException("Missing native prerequisite for " + s.NodeId + " parent row=" + parentRow + " branch=" + parentBranch);
                    s.PreNodeIds.Add(parent.NodeId);
                }
            }
            return list;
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
        public static string CheckNativeGate(int runtimeTechId)
        {
            NativeTalentSpec spec = FindRuntimeSpec(runtimeTechId);
            if (spec == null || GameMain.history == null || GameMain.history.techStates == null) return "locked=unknown-owned-talent";
            int spent = 0;
            foreach (NativeTalentSpec n in Specs)
            {
                if (n.Tree != spec.Tree || n.IsKey) continue;
                TechState s; if (GameMain.history.techStates.TryGetValue(n.PreferredId, out s)) spent += s.curLevel;
            }
            int selected = -1;
            if (spec.Tree != "alchemy")
            {
                foreach (NativeTalentSpec n in Specs)
                {
                    if (n.Tree != spec.Tree || !n.IsKey || n.Row != 15) continue;
                    if (GameMain.history.TechUnlocked(n.PreferredId)) selected = n.BranchIndex;
                }
            }
            return NativeTalentGate.Check(spec.NodeId, spec.Tree, spec.Row, spec.BranchIndex, spec.IsKey, spent, selected,
                id => { NativeTalentSpec n = Specs.FirstOrDefault(x => x.NodeId == id); TechState s; return n != null && GameMain.history.techStates.TryGetValue(n.PreferredId, out s) ? s.curLevel : 0; },
                id => { NativeTalentSpec n = Specs.FirstOrDefault(x => x.NodeId == id); return n != null && GameMain.history.TechUnlocked(n.PreferredId); });
        }
        public static AlchemyTalentRanks ReadNativeAlchemyRanks(GameHistoryData history)
        {
            if (history == null || history.techStates == null) return new AlchemyTalentRanks();
            return AlchemyTalentRanks.FromNativeProgress(
                id => { NativeTalentSpec n = Specs.FirstOrDefault(x => x.Tree == "alchemy" && x.NodeId == id); TechState s; return n != null && history.techStates.TryGetValue(n.PreferredId, out s) ? s.curLevel : 0; },
                id => { NativeTalentSpec n = Specs.FirstOrDefault(x => x.Tree == "alchemy" && x.NodeId == id); return n != null && history.TechUnlocked(n.PreferredId); });
        }

        public static void RegisterText(ModContext mod)
        {
            mod.Localization.SetText(TalentPointNameKey, "zh-CN", "天赋点");
            mod.Localization.SetText(TalentPointNameKey, "en-US", "Talent Point");
            mod.Localization.SetText(TalentPointDescKey, "zh-CN", "机甲升级时定量发放。在原版科技页的升级标签中手动研究普通天赋科技时消耗，每提升1级消耗1点。关键天赋消耗专用凭证，不耗点。");
            mod.Localization.SetText(TalentPointDescKey, "en-US", "Granted in fixed amounts on mecha level-up. Consumed by mecha manual research of ordinary talent technologies in the vanilla Upgrade page, one per level. Key talents use dedicated vouchers, never talent points.");
            foreach (NativeTalentSpec s in Specs)
            {
                if (s.NodeId == "TW04") { mod.Localization.SetText(Tw04NameKey, "zh-CN", "分装增效"); mod.Localization.SetText(Tw04NameKey, "en-US", "Batch Packaging Efficiency"); mod.Localization.SetText(Tw04DescKey, "zh-CN", "炼金普通天赋 TW04。以天赋点逐级研究，基础封顶5级；每级按定稿数值生效。当前为原生科技接入节点，实际炼金效果写回尚未完成。"); mod.Localization.SetText(Tw04DescKey, "en-US", "Alchemy ordinary talent TW04. Native five-level talent technology costing one Talent Point per level; effect writeback is not implemented yet."); continue; }
                string zh = s.NameZh + "（" + s.NodeId + "）— " + s.Effect + "。基础封顶" + s.MaxLevel + "级" + (s.IsKey ? "，专用凭证解锁且不耗天赋点；凭证/前置等级门槛的完整运行时裁定与实际效果写回尚未完成。" : "，每级消耗1个天赋点；实际数值效果写回尚未完成。");
                string en = s.NodeId + " native " + (s.IsKey ? "key voucher technology (max level 1, no talent point cost). " : "ordinary talent technology (max level 5, one Talent Point per level). ") + "Effect writeback and full eligibility gating are not implemented yet.";
                mod.Localization.SetText(s.NameKey, "zh-CN", s.NameZh); mod.Localization.SetText(s.NameKey, "en-US", s.NameZh);
                mod.Localization.SetText(s.DescKey, "zh-CN", zh); mod.Localization.SetText(s.DescKey, "en-US", en);
            }
            mod.Localization.SetText(QualityCapTechNameKey, "zh-CN", "炼金品质上限·999");
            mod.Localization.SetText(QualityCapTechNameKey, "en-US", "Alchemy Quality Cap 999");
            mod.Localization.SetText(QualityCapTechDescKey, "zh-CN", "第220个独立原生科技。完成后，本MOD自管炼金产物的品质上限由100提升至999；不影响物品堆叠上限，也不是原版增产点数。过渡期设计：1级、无前置，研究消耗1个天赋点物品（沿用普通天赋的原生研究机制）；最终前置与材料表尚未定稿。");
            mod.Localization.SetText(QualityCapTechDescKey, "en-US", "Independent 220th native technology. When completed, the mod's alchemy quality ceiling rises from 100 to 999. Not stack size and not vanilla proliferator points. Transitional design: max level 1, no prerequisite, one talent-point item via the native research mechanism; final prerequisite/cost table not finalized.");
            mod.Localization.SetText(PrismResearchTechNameKey, "zh-CN", "校准棱镜解析");
            mod.Localization.SetText(PrismResearchTechNameKey, "en-US", "Calibration Prism Analysis");
            mod.Localization.SetText(PrismResearchTechDescKey, "zh-CN", "独立原生科技（B阶段过渡）。研究成本实际消耗1件真实稀有变体：MK-I稀有·光子长矛（模板α）（gear.photon_lance.mk1.rare.tpl0）。完成后解锁过渡配方【校准棱镜（过渡）】（处理器×2＋金刚石×2＋钛合金×4 → 校准棱镜×1，8秒）。不建立任何“曾产出稀有变体”持久标记，仅由原生TechState记录完成；具体变体/稀有度范围/数量为过渡设计，待定稿。");
            mod.Localization.SetText(PrismResearchTechDescKey, "en-US", "Independent native technology (B-stage transitional). Research actually consumes one real Rare gear variant item: MK-I Rare Photon Lance (Template Alpha) (gear.photon_lance.mk1.rare.tpl0). Completion unlocks the transitional Calibration Prism recipe (processor 2 + diamond 2 + titanium alloy 4 -> 1 prism, 8s). No persistent 'rare variant crafted' marker is created; only native TechState records completion. Exact variant/rarity range/count are transitional and not final.");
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
                    var builder = data.CreateTech(new ProtoStableId(s.StableKey, s.PreferredId), ResearchCost.Hash(Tw04HashNeeded, new ItemAmount(s.CostItemKey, Tw04ItemPoints)))
                        .Name(s.NameKey).Description(s.DescKey).Page(TechPage.Upgrade).LabTech(false).Position(s.X, s.Y).Icon(AtelierIconPaths.TechPath(s.IconResource));
                    foreach (string pre in s.PreNodeIds) builder.PreTech(StableKeyFor(pre));
                    builder.Configure(proto => { proto.Level = 0; proto.MaxLevel = s.MaxLevel; proto.LevelCoef1 = 0; proto.LevelCoef2 = 0; proto.Published = true; proto.IsHiddenTech = false; proto.IsLabTech = false; });
                }
                var capBuilder = data.CreateTech(new ProtoStableId(QualityCapTechStableKey, QualityCapTechPreferredId), ResearchCost.Hash(QualityCapTechHashNeeded, new ItemAmount(TalentPointId, QualityCapTechItemPoints)))
                    .Name(QualityCapTechNameKey).Description(QualityCapTechDescKey).Page(TechPage.Upgrade).LabTech(false)
                    .Position(QualityCapTechPosX, QualityCapTechPosY).Icon(AtelierIconPaths.TechPath(QualityCapTechIconResource));
                capBuilder.Configure(proto => { proto.Level = 0; proto.MaxLevel = QualityCapTechMaxLevel; proto.LevelCoef1 = 0; proto.LevelCoef2 = 0; proto.Published = true; proto.IsHiddenTech = false; proto.IsLabTech = false; });
                var prismBuilder = data.CreateTech(new ProtoStableId(PrismResearchTechStableKey, PrismResearchTechPreferredId), ResearchCost.Hash(PrismResearchTechHashNeeded, new ItemAmount(CalibrationPrismResearchPolicy.CostItemStableKey, PrismResearchTechItemPoints)))
                    .Name(PrismResearchTechNameKey).Description(PrismResearchTechDescKey).Page(TechPage.Upgrade).LabTech(false)
                    .UnlockRecipe(CalibrationPrismResearchPolicy.PrismRecipeStableKey)
                    .Position(PrismResearchTechPosX, PrismResearchTechPosY).Icon(AtelierIconPaths.TechPath(PrismResearchTechIconResource));
                prismBuilder.Configure(proto => { proto.Level = 0; proto.MaxLevel = PrismResearchTechMaxLevel; proto.LevelCoef1 = 0; proto.LevelCoef2 = 0; proto.Published = true; proto.IsHiddenTech = false; proto.IsLabTech = false; });
            }, options: o => o.Purpose = "Atelier-Icarus v1.2 all 219 frozen talent nodes, the independent quality-cap-999 technology, and the prism-research gate technology (real rare variant cost, unlocks prism recipe)");
            mod.DataFinalFixes(ctx => AtelierOldTechReplacement.Apply(ctx), options: o => o.Purpose = "Atelier-Icarus v1.2 old mecha-upgrade technology hide/unlock-function removal before gameplay");
        }

        public static void ResolveRuntime(ProtoPhaseContext ctx)
        {
            OwnedRuntimeTechIds.Clear(); QualityCapTechRuntimeId = 0; PrismResearchTechRuntimeId = 0; PrismRecipeRuntimeId = 0;
            if (ctx == null) { RuntimeSummary = "postload-context-null"; RuntimeTableSummary = RuntimeSummary; return; }
            int itemId; bool itemOk = ctx.TryGetItemId(TalentPointId, out itemId);
            TalentPointRuntimeId = itemOk ? itemId : 0;
            var invalid = new List<string>(); int normals = 0, keys = 0, pricesOk = 0, prereqsOk = 0;
            foreach (NativeTalentSpec s in Specs)
            {
                TechProto tech;
                if (!ctx.TryGetTech(s.PreferredId, out tech) || tech == null) { invalid.Add(s.NodeId + ":missing"); continue; }
                OwnedRuntimeTechIds.Add(tech.ID);
                if (tech.page != 1 || tech.IsLabTech || tech.Published == false || tech.IsHiddenTech || tech.IsObsolete) invalid.Add(s.NodeId + ":flags");
                if (tech.MaxLevel != s.MaxLevel) invalid.Add(s.NodeId + ":max=" + tech.MaxLevel);
                int costId; bool resolved = ctx.TryGetItemId(s.CostItemKey, out costId);
                if (!resolved || tech.Items == null || tech.Items.Length != 1 || tech.Items[0] != costId || tech.ItemPoints == null || tech.ItemPoints.Length != 1 || tech.ItemPoints[0] != Tw04ItemPoints) invalid.Add(s.NodeId + ":cost");
                else pricesOk++;
                if (s.IsKey) { keys++; if (tech.Items[0] == itemId || !ctx.TryGetItemId(s.CostItemKey, out costId)) invalid.Add(s.NodeId + ":key-costs-points"); }
                else { normals++; if (!resolved || tech.Items[0] != itemId) invalid.Add(s.NodeId + ":normal-not-point"); }
                if (tech.PreTechs != null && tech.PreTechs.Length == s.PreNodeIds.Count) prereqsOk++; else invalid.Add(s.NodeId + ":prereq=" + (tech.PreTechs == null ? -1 : tech.PreTechs.Length));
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
                bool capCost = capCostResolved && capTech.Items != null && capTech.Items.Length == 1 && capTech.Items[0] == capCostId && capTech.ItemPoints != null && capTech.ItemPoints.Length == 1 && capTech.ItemPoints[0] == QualityCapTechItemPoints;
                bool capPrereq = capTech.PreTechs != null && capTech.PreTechs.Length == 0;
                if (!capFlags) invalid.Add("QUALITY_CAP_999:flags");
                if (!capMax) invalid.Add("QUALITY_CAP_999:max=" + capTech.MaxLevel);
                if (!capCost) invalid.Add("QUALITY_CAP_999:cost");
                if (!capPrereq) invalid.Add("QUALITY_CAP_999:prereq=" + (capTech.PreTechs == null ? -1 : capTech.PreTechs.Length));
                capOk = capFlags && capMax && capCost && capPrereq;
            }
            bool prismOk = false;
            int variantRuntimeId; bool variantResolved = ctx.TryGetItemId(CalibrationPrismResearchPolicy.CostItemStableKey, out variantRuntimeId);
            RecipeProto prismRecipe;
            ctx.TryGetRecipe(CalibrationPrismResearchPolicy.PrismRecipeStableKey, out prismRecipe);
            PrismRecipeRuntimeId = prismRecipe == null ? 0 : prismRecipe.ID;
            TechProto prismTech;
            if (!ctx.TryGetTech(PrismResearchTechPreferredId, out prismTech) || prismTech == null) invalid.Add("PRISM_RESEARCH:missing");
            else
            {
                PrismResearchTechRuntimeId = prismTech.ID;
                bool pFlags = prismTech.page == 1 && !prismTech.IsLabTech && prismTech.Published && !prismTech.IsHiddenTech && !prismTech.IsObsolete;
                bool pMax = prismTech.MaxLevel == PrismResearchTechMaxLevel;
                bool pCost = variantResolved && prismTech.Items != null && prismTech.Items.Length == 1 && prismTech.Items[0] == variantRuntimeId && prismTech.ItemPoints != null && prismTech.ItemPoints.Length == 1 && prismTech.ItemPoints[0] == PrismResearchTechItemPoints;
                bool pPrereq = prismTech.PreTechs != null && prismTech.PreTechs.Length == 0;
                bool pUnlock = PrismRecipeRuntimeId > 0 && prismTech.UnlockRecipes != null && prismTech.UnlockRecipes.Length == 1 && prismTech.UnlockRecipes[0] == PrismRecipeRuntimeId;
                if (!pFlags) invalid.Add("PRISM_RESEARCH:flags");
                if (!pMax) invalid.Add("PRISM_RESEARCH:max=" + prismTech.MaxLevel);
                if (!pCost) invalid.Add("PRISM_RESEARCH:cost");
                if (!pPrereq) invalid.Add("PRISM_RESEARCH:prereq=" + (prismTech.PreTechs == null ? -1 : prismTech.PreTechs.Length));
                if (!pUnlock) invalid.Add("PRISM_RESEARCH:unlockRecipe=" + PrismRecipeRuntimeId);
                prismOk = pFlags && pMax && pCost && pPrereq && pUnlock;
            }
            RuntimeTableSummary = "itemKey=" + TalentPointId + "#" + TalentPointRuntimeId + ";owned=" + OwnedRuntimeTechIds.Count + "/219;normal=" + normals + "/173;key=" + keys + "/46;keyNeverCostsPoint=" + (keys == 46) + ";costResolved=" + pricesOk + "/219;nativePrereqCountMatched=" + prereqsOk + "/219;qualityCap999Tech=#" + QualityCapTechRuntimeId + ";qualityCapOk=" + capOk + ";prismResearchTech=#" + PrismResearchTechRuntimeId + ";prismRecipe=#" + PrismRecipeRuntimeId + ";prismResearchOk=" + prismOk + ";independentTechs=2;invalid=" + invalid.Count + (invalid.Count == 0 ? "" : "[" + string.Join(",", invalid.Take(12)) + "]");
            RuntimeSummary = RuntimeTableSummary + ";idRange=" + Specs.Min(x => x.PreferredId) + ".." + Specs.Max(x => x.PreferredId) + ";tables:normal=page1/labfalse/max5/cost=talent.point# " + TalentPointRuntimeId + ";key=page1/labfalse/max1/cost=single voucher;qualityCap999=preferred#" + QualityCapTechPreferredId + "/runtime#" + QualityCapTechRuntimeId + "/page1/max1/noPrereq/cost=talent.point;prismResearch=preferred#" + PrismResearchTechPreferredId + "/runtime#" + PrismResearchTechRuntimeId + "/page1/max1/noPrereq/cost=" + CalibrationPrismResearchPolicy.CostItemStableKey + "#" + variantRuntimeId + ";unlocksRecipe=" + CalibrationPrismResearchPolicy.PrismRecipeStableKey + "#" + PrismRecipeRuntimeId;
        }
    }
}
