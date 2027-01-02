using System;
using System.Collections.Generic;
using System.Linq;

namespace AtelierIcarus.Core
{
    public enum TraitEffectKind { QualityPct, Q1PerLinkedElement, FinalExtraOutput, FusionOnly }

    public sealed class TraitDef
    {
        public string Id { get; private set; }
        public string WorkingNameZh { get; private set; }
        public int QualityPct { get; private set; }
        public TraitEffectKind Kind { get; private set; }
        public string Source { get; private set; }
        public TraitDef(string id, string zh, int qualityPct, TraitEffectKind kind, string source)
        { Id = id; WorkingNameZh = zh; QualityPct = qualityPct; Kind = kind; Source = source; }
    }

    public sealed class FusionRule
    {
        public string ParentA { get; private set; }
        public string ParentB { get; private set; }
        public string Result { get; private set; }
        public FusionRule(string a, string b, string r) { ParentA = a; ParentB = b; Result = r; }
    }

    /// <summary>Genuine alchemy traits available from the start of the integrated implementation.</summary>
    public static class TraitCatalog
    {
        private static readonly List<TraitDef> defs = new List<TraitDef>
        {
            new TraitDef("quality", "品质提升", 5, TraitEffectKind.QualityPct, "ordinary"),
            new TraitDef("quality-plus", "品质提升+", 10, TraitEffectKind.QualityPct, "ordinary"),
            new TraitDef("quality-plus-plus", "品质提升++", 15, TraitEffectKind.QualityPct, "ordinary"),
            new TraitDef("well-made", "优秀成果", 15, TraitEffectKind.QualityPct, "fusion"),
            new TraitDef("pro-artisan", "专家的完成度", 20, TraitEffectKind.QualityPct, "fusion"),
            new TraitDef("super-quality", "超级质量", 30, TraitEffectKind.QualityPct, "fusion"),
            new TraitDef("ultimate-quality", "究极的逸品", 50, TraitEffectKind.QualityPct, "fusion"),
            new TraitDef("quintessence", "究极之力", 0, TraitEffectKind.FusionOnly, "fusion-material"),
            new TraitDef("mist_glow", "雾纹·润泽", 5, TraitEffectKind.QualityPct, "elite:T1"),
            new TraitDef("mist_crystal", "雾纹·凝晶", 8, TraitEffectKind.QualityPct, "elite:T2"),
            new TraitDef("mist_echo", "雾纹·回响", 10, TraitEffectKind.QualityPct, "elite:T3"),
            new TraitDef("mist_star", "雾纹·星华", 15, TraitEffectKind.QualityPct, "elite:T4"),
            new TraitDef("mist_essence", "雾纹·极萃", 20, TraitEffectKind.QualityPct, "elite:T5"),
            new TraitDef("boss_origin_echo", "黑雾本源·源质回响", 0, TraitEffectKind.Q1PerLinkedElement, "boss"),
            new TraitDef("boss_undying_heart", "黑雾本源·不灭炉心", 0, TraitEffectKind.FinalExtraOutput, "boss"),
            new TraitDef("boss_requiem", "黑雾本源·终焉赋格", 30, TraitEffectKind.QualityPct, "boss"),
        };
        private static readonly Dictionary<string, TraitDef> byId = defs.ToDictionary(d => d.Id, StringComparer.Ordinal);
        private static readonly List<FusionRule> rules = new List<FusionRule>
        {
            // Parents are tried in this stable order; this is the quality branch from the research tables.
            new FusionRule("quality", "quality-plus", "well-made"),
            new FusionRule("quality-plus", "quality-plus-plus", "pro-artisan"),
            new FusionRule("well-made", "pro-artisan", "super-quality"),
            new FusionRule("super-quality", "quintessence", "ultimate-quality"),
        };

        public static IReadOnlyList<TraitDef> All { get { return defs; } }
        public static IReadOnlyList<FusionRule> FusionRules { get { return rules; } }
        public static bool TryGet(string id, out TraitDef def) { return byId.TryGetValue(id ?? string.Empty, out def); }
        public static TraitDef Get(string id)
        {
            TraitDef d;
            if (!TryGet(id, out d)) throw new KeyNotFoundException("Unknown trait: " + id);
            return d;
        }
        public static IEnumerable<string> AllIds { get { return defs.Select(d => d.Id); } }
    }

    public sealed class TraitResolution
    {
        public List<string> FinalTraits { get; internal set; }
        public int FusionCount { get; internal set; }
        public int MaxDepthUsed { get; internal set; }
    }

    /// <summary>Deterministic inheritance normalisation. No hidden RNG; the ordered rule list is tried.</summary>
    public static class TraitResolver
    {
        public static TraitResolution Resolve(IEnumerable<string> selected, int distinctCap = 3, int maxFusionDepth = 1)
        {
            if (distinctCap < 1 || distinctCap > 4) throw new ArgumentOutOfRangeException(nameof(distinctCap));
            if (maxFusionDepth < 1 || maxFusionDepth > 2) throw new ArgumentOutOfRangeException(nameof(maxFusionDepth));
            var list = new List<string>();
            foreach (var raw in selected ?? Enumerable.Empty<string>())
            {
                string id = raw ?? string.Empty;
                TraitDef ignored;
                if (!TraitCatalog.TryGet(id, out ignored)) throw new ArgumentException("Unknown trait id: " + id);
                if (!list.Contains(id)) list.Add(id);
            }
            if (list.Count > distinctCap) throw new InvalidOperationException("Selected distinct traits exceed cap " + distinctCap);

            int fusions = 0;
            string activeResult = null;
            for (int round = 0; round < maxFusionDepth; round++)
            {
                FusionRule match = null;
                foreach (var rule in TraitCatalog.FusionRules)
                {
                    bool bothPresent = list.Contains(rule.ParentA) && list.Contains(rule.ParentB);
                    if (!bothPresent) continue;
                    if (round > 0 && activeResult != null && rule.ParentA != activeResult && rule.ParentB != activeResult) continue;
                    if (round > 0 && activeResult == null) break;
                    match = rule; break;
                }
                if (match == null) break;
                if (round == 0 && activeResult != null) break;
                list.Remove(match.ParentA); list.Remove(match.ParentB);
                bool existed = list.Contains(match.Result);
                if (!existed) list.Add(match.Result);
                activeResult = existed ? null : match.Result;
                fusions++;
                if (activeResult == null) break;
            }
            return new TraitResolution { FinalTraits = list, FusionCount = fusions, MaxDepthUsed = fusions };
        }
    }

    public sealed class MaterialPortion
    {
        public int Quality { get; set; }
        public int Count { get; set; }
        public MaterialPortion(int quality, int count = 1) { Quality = quality; Count = count; }
    }

    public sealed class AlchemyTalentRanks
    {
        public int TS01, TS02, TS03, TS04, TS05, TS06;
        public int TA01, TA02, TA03, TA04, TA05, TA06;
        public int TW01, TW02, TW03, TW04, TW05;
        public int TK01, TK02, TK03, TAK01, TAK02, TWK01, TWK02;
        public int INF_A1;
        public static AlchemyTalentRanks FromRanks(IDictionary<string, int> ranks)
        {
            Func<string, int> r = id => ranks != null && ranks.ContainsKey(id) ? ranks[id] : 0;
            return new AlchemyTalentRanks
            {
                TS01 = r("TS01"), TS02 = r("TS02"), TS03 = r("TS03"), TS04 = r("TS04"), TS05 = r("TS05"), TS06 = r("TS06"),
                TA01 = r("TA01"), TA02 = r("TA02"), TA03 = r("TA03"), TA04 = r("TA04"), TA05 = r("TA05"), TA06 = r("TA06"),
                TW01 = r("TW01"), TW02 = r("TW02"), TW03 = r("TW03"), TW04 = r("TW04"), TW05 = r("TW05"),
                TK01 = r("TK01"), TK02 = r("TK02"), TK03 = r("TK03"), TAK01 = r("TAK01"), TAK02 = r("TAK02"), TWK01 = r("TWK01"), TWK02 = r("TWK02"),
                INF_A1 = r("INF-A1"),
            };
        }
        /// <summary>v1.2 adapter: ordinary ranks come from completed native TechState levels; key flags from effective native unlock queries. No internal wallet is consulted.</summary>
        public static AlchemyTalentRanks FromNativeProgress(Func<string, int> completedNativeLevel, Func<string, bool> keyEffectivelyUnlocked)
        {
            if (completedNativeLevel == null || keyEffectivelyUnlocked == null) throw new ArgumentNullException(nameof(completedNativeLevel));
            var ranks = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var node in AlchemyTalentCatalog.All)
                ranks[node.Id] = node.IsKey ? (keyEffectivelyUnlocked(node.Id) ? 1 : 0) : Math.Max(0, completedNativeLevel(node.Id));
            return FromRanks(ranks);
        }
    }

    public sealed class QualityTuning
    {
        public int K_fill = 5;
        public int K_line = 2;
        public int FillPctPerTS01 = 7;
        public int LinkPctPerTS02 = 18;
        public int HintPctPerTS03 = 25;
        public int CatalystFlatPerTS04 = 4;
        public int LineFlatPerTS05 = 2;
        public int TokenFlatPerTS06 = 1;
        public int IngredientPctPerTA01 = 4;
        public int TraitPointsPerTA02 = 5;
        public int PostTraitPctPerTA03 = 2;
        public int DarkFogFlatPerTA04 = 4;
        public int FusionPctPerTA05 = 4;
        public int ThreeTraitPointsPerTA06 = 2;
        public int Tw05FlatPerRank = 5;
        public int InfA1FlatPerRank = 4;
        public int GearTraitPointsPerMantlePp = 0;
        public static QualityTuning Default { get { return new QualityTuning(); } }
    }

    public sealed class QualityRequest
    {
        public IList<MaterialPortion> Materials { get; set; }
        public BoardAnalysis Board { get; set; }
        public AlchemyTalentRanks Talents { get; set; }
        public IList<string> FinalTraits { get; set; }
        public int FusionCount { get; set; }
        public bool CatalystActive { get; set; }
        public int CatalystTableBonus { get; set; }
        public bool DarkFogIngredientUsed { get; set; }
        public int QualityCap { get; set; } = 100;
        public int ExternalTraitPctPoints { get; set; }
        public QualityTuning Tuning { get; set; }
    }

    public sealed class QualityBreakdown
    {
        public int QMat, QBase, FFill, BHintRaw, BLinkRaw, BLine, BBoardRaw, BBoard, BCatalyst, BFog, QPre, QF3;
        public int PRaw, PEffective, BBossLink, Q1, Q2, Q3, QOut;
        public int RawCompletionTokens, ExtraOutputNormal, ExtraOutputTrait, ExtraOutputTotal;
        public int Cap;
    }

    public static class QualityEngine
    {
        public static long FloorMul(long value, int percentage) { return value * percentage / 100; }

        public static QualityBreakdown Evaluate(QualityRequest req)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.Board == null) throw new ArgumentException("Board analysis is required.");
            var t = req.Talents ?? new AlchemyTalentRanks();
            var k = req.Tuning ?? QualityTuning.Default;
            if (req.Materials == null || req.Materials.Count == 0) throw new ArgumentException("At least one used ingredient is required.");
            long weighted = 0, count = 0;
            foreach (var m in req.Materials)
            {
                if (m == null || m.Count <= 0 || m.Quality < 0) throw new ArgumentException("Invalid material portion.");
                weighted += (long)m.Count * m.Quality; count += m.Count;
            }
            int qMat = (int)((weighted + count / 2) / count); // non-negative half-up
            var b = req.Board;
            var r = new QualityBreakdown();
            r.Cap = req.QualityCap;
            r.QMat = qMat;
            r.QBase = qMat + (int)FloorMul(qMat, k.IngredientPctPerTA01 * t.TA01);
            r.FFill = b.FilledTotal / k.K_fill;
            r.BHintRaw = Enumerable.Range(1, 5).Sum(i => b.HintMatches[i]);
            r.BLinkRaw = Enumerable.Range(1, 5).Sum(i => b.LinkEdges[i] / 2);
            r.BLine = (k.K_line + k.LineFlatPerTS05 * t.TS05) * b.FullLines;
            int hintAdj = r.BHintRaw + (int)FloorMul(r.BHintRaw, k.HintPctPerTS03 * t.TS03);
            int linkAdj = r.BLinkRaw + (int)FloorMul(r.BLinkRaw, k.LinkPctPerTS02 * t.TS02);
            r.BBoardRaw = r.FFill + hintAdj + linkAdj + r.BLine;
            r.BBoard = r.BBoardRaw + (int)FloorMul(r.BBoardRaw, k.FillPctPerTS01 * t.TS01);
            r.BCatalyst = req.CatalystActive ? req.CatalystTableBonus + k.CatalystFlatPerTS04 * t.TS04 : 0;
            r.BFog = req.DarkFogIngredientUsed ? k.DarkFogFlatPerTA04 * t.TA04 : 0;
            r.QPre = r.QBase + r.BBoard + r.BCatalyst + r.BFog;
            r.QF3 = r.QPre + (req.FusionCount >= 1 ? (int)FloorMul(r.QPre, k.FusionPctPerTA05 * t.TA05) : 0);

            var finalTraits = (req.FinalTraits ?? new List<string>()).Distinct().ToList();
            foreach (var id in finalTraits) { var def = TraitCatalog.Get(id); if (def.Kind == TraitEffectKind.QualityPct) r.PRaw += def.QualityPct; }
            r.PRaw += req.ExternalTraitPctPoints;
            r.PEffective = r.PRaw;
            if (r.PRaw > 0) r.PEffective += k.TraitPointsPerTA02 * t.TA02;
            bool anyQuality = finalTraits.Any(id => TraitCatalog.Get(id).Kind == TraitEffectKind.QualityPct);
            if (finalTraits.Count >= 3 && anyQuality) r.PEffective += k.ThreeTraitPointsPerTA06 * t.TA06;
            r.BBossLink = finalTraits.Contains("boss_origin_echo") ? 2 * Enumerable.Range(1, 5).Count(i => b.LinkEdges[i] >= 2) : 0;
            r.Q1 = r.QF3 + r.BBossLink;
            r.Q2 = r.Q1 + (int)FloorMul(r.Q1, r.PEffective);
            r.Q3 = r.Q2 + (int)FloorMul(r.Q1, k.PostTraitPctPerTA03 * t.TA03);
            int candidate = r.Q3 + k.Tw05FlatPerRank * t.TW05 + k.InfA1FlatPerRank * t.INF_A1;
            r.QOut = candidate < 0 ? 0 : (candidate > req.QualityCap ? req.QualityCap : candidate);
            r.RawCompletionTokens = b.FullLines;
            r.ExtraOutputNormal = Math.Min(2, (b.FullLines + k.TokenFlatPerTS06 * t.TS06) / 3);
            r.ExtraOutputTrait = finalTraits.Count(id => id == "boss_undying_heart");
            r.ExtraOutputTotal = r.ExtraOutputNormal + r.ExtraOutputTrait;
            return r;
        }
    }
}
