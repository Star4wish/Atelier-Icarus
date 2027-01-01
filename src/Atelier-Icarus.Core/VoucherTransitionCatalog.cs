using System;
using System.Collections.Generic;
using System.Linq;

namespace AtelierIcarus.Core
{
    public sealed class VoucherTransitionInput
    {
        public int VanillaItemId { get; private set; }
        public string LocalItemKey { get; private set; }
        public int Count { get; private set; }
        public VoucherTransitionInput(int id, int count) { VanillaItemId = id; Count = count; }
        public VoucherTransitionInput(string localKey, int count) { LocalItemKey = localKey; Count = count; }
    }

    public sealed class VoucherTransitionRecipe
    {
        public string StableKey { get; private set; }
        public string OutputItemId { get; private set; }
        public int Seconds { get; private set; }
        public string Group { get; private set; }
        public bool RequiresQualityCap999Tech { get; internal set; }
        public bool ResearchUnlockConsumesRareVariant { get; internal set; }
        public bool RequiresFixedEliteFogCores { get; internal set; }
        public string UnlockTechStableKey { get; internal set; }
        public string ResearchCostItemStableKey { get; internal set; }
        public IReadOnlyList<VoucherTransitionInput> Inputs { get; private set; }
        public string Source { get { return "project-completion-transition-B-provisional"; } }
        internal VoucherTransitionRecipe(string key, string output, int seconds, string group, params VoucherTransitionInput[] inputs)
        { StableKey = key; OutputItemId = output; Seconds = seconds; Group = group; Inputs = inputs; }
    }

    /// <summary>Provisional voucher B inputs kept for historical Core tests only. No live B-stage recipe is registered anymore.</summary>
    [Obsolete("Retired in v0.7.0 Phase 3; vouchers migrated to A-stage AlchemyRecipeCatalog.")]
    public static class VoucherTransitionCatalog
    {
        private static void Add(List<VoucherTransitionRecipe> l, string key, string output, int sec, string group, params VoucherTransitionInput[] ins) { l.Add(new VoucherTransitionRecipe(key, output, sec, group, ins)); }
        private static VoucherTransitionInput I(int id, int count) { return new VoucherTransitionInput(id, count); }
        private static VoucherTransitionInput L(string key, int count) { return new VoucherTransitionInput(key, count); }
        public static readonly IReadOnlyList<VoucherTransitionRecipe> All = Build();
        public static IReadOnlyList<VoucherTransitionRecipe> Build()
        {
            var l = new List<VoucherTransitionRecipe>();
            foreach (string tree in new[] { "fire", "survival", "mobility" }) Add(l, "voucher-b." + tree + ".dawn", "key.combat." + tree + ".dawn", 4, "combat.dawn", I(1101, 10), I(1104, 10), I(1109, 2));
            foreach (var k in CombatTalentCatalog.Keys.Where(k => k.ItemId.EndsWith(".star", StringComparison.Ordinal)).GroupBy(k => k.ItemId).Select(g => g.First())) Add(l, "voucher-b." + k.ItemId.Substring(4).Replace('.', '-'), k.ItemId, 6, "combat.star", I(1103, 8), I(1105, 5), I(1203, 2));
            foreach (var k in CombatTalentCatalog.Keys.Where(k => k.ItemId.EndsWith(".crown", StringComparison.Ordinal))) { var r = new VoucherTransitionRecipe("voucher-b." + k.ItemId.Substring(4).Replace('.', '-'), k.ItemId, 12, "combat.crown", I(1107, 12), I(1303, 4), I(1112, 2), I(1111, 2)) { RequiresQualityCap999Tech = true }; l.Add(r); }
            Add(l, "voucher-b.alch.tk01", "key.alch.tuning_crystal", 4, "alchemy.t1", I(1101, 8), I(1104, 8), I(1109, 2));
            Add(l, "voucher-b.alch.tk02", "key.alch.starlink_dew", 4, "alchemy.t1", I(1105, 6), I(1301, 3), I(1110, 2));
            Add(l, "voucher-b.alch.tk03", "key.alch.extra_slot_core", 6, "alchemy.t1", I(1103, 6), I(1203, 2), I(1112, 1));
            Add(l, "voucher-b.alch.tak01", "key.alch.tetragon_sand", 6, "alchemy.t2", I(1110, 6), I(1111, 2), I(1106, 2));
            Add(l, "voucher-b.alch.twk01", "key.alch.auto_gear", 6, "alchemy.t2", I(1103, 6), I(1301, 3), I(1203, 2));
            var prism = new VoucherTransitionRecipe("voucher-b.alch.twk02", "key.alch.calibration_prism", 8, "alchemy.t2", I(1303, 2), I(1112, 2), I(1107, 4))
            {
                ResearchUnlockConsumesRareVariant = true,
                UnlockTechStableKey = CalibrationPrismResearchPolicy.TechStableKey,
                ResearchCostItemStableKey = CalibrationPrismResearchPolicy.CostItemStableKey
            }; l.Add(prism);
            var codex = new VoucherTransitionRecipe("voucher-b.alch.tak02", "key.alch.fusion_codex", 10, "alchemy.t3", I(1303, 2), I(1107, 6), L("carrier.elite.echo", 1), L("carrier.elite.crystal", 1)) { RequiresFixedEliteFogCores = true }; l.Add(codex);
            return l;
        }
        public static IEnumerable<string> OutputKeyCounts()
        {
            return All.GroupBy(r => r.OutputItemId, StringComparer.Ordinal).Select(g => g.Key + "=" + g.Count());
        }
    }
}
