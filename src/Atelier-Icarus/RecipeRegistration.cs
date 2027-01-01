using System;
using System.Collections.Generic;
using System.Linq;
using AtelierIcarus.Core;
using DSPCore;

namespace AtelierIcarus
{
    public sealed class AtelierRecipeSpec
    {
        public string StableKey { get; internal set; }
        public string NameZh { get; internal set; }
        public string NameEn { get; internal set; }
        public string DescriptionZh { get; internal set; }
        public string DescriptionEn { get; internal set; }
        public string BaseId { get; internal set; }
        public string OutputItemId { get; internal set; }
        public int Seconds { get; internal set; }
        public string Source { get; internal set; }
        public List<RecipeInputSpec> Inputs { get; internal set; }
        public string NameKey { get { return AtelierRecipeCatalog.NameKey(StableKey); } }
        public string DescriptionKey { get { return AtelierRecipeCatalog.DescriptionKey(StableKey); } }
    }

    public sealed class RecipeInputSpec
    {
        public int VanillaItemId { get; internal set; }
        public string LocalItemKey { get; internal set; }
        public int Count { get; internal set; }
    }

    /// <summary>
    /// v0.3 equipment assembly slice: 15 vanilla-assembler recipes for the five three-stage gear chains.
    /// Main cannon frame/control-core inputs and times come from v0.4 §5.3. The other four chains have no final quantities in v0.4;
    /// those inputs are explicitly project-completion tuning and are marked Source accordingly in Core.
    /// v0.7.0 Phase 3: all 28 K-class vouchers were migrated to the A-stage alchemy workshop; no B-stage assembler voucher is registered here.
    /// </summary>
    public static class AtelierRecipeCatalog
    {
        public const int ExpectedRecipeCount = 15;
        public const int UnlockTechId = 1001; // vanilla Electromagnetism; confirmed against workspace tech tables
        public const int VoucherRecipeCount = 0; // migrated to A-stage AlchemyRecipeCatalog (28 recipes), no B-stage assembler voucher remains
        // Normative source: 开发文档/DSPCore-配方页签与GridIndex写法规范.md (2026-12-19).
        // One runtime TabSlot from mod.RegisterTab is kept as TabSlot (never replaced by a literal page number).
        // DSPCore 0.3.0: CreateRecipe takes SECONDS (double) and internally converts them to ticks (60/s); TabSlot/GridIndex semantics are unchanged.
        // All 17 shared recipes (15 assembly + 1 calibration-station crafting recipe + 1 alchemy-workshop building recipe)
        // are assigned explicit sparse cells inside the replicator-visible range row=1..8, index=1..14.
        // Cells were audited against the live recipe snapshot with the pre-refactor Atelier entries excluded
        // (page 3 contained 80 Mechanical Dawn raw recipes).
        // Items use a separate prototype table; sharing the same numeric value as an ItemProto is intentional and safe.
        public const int StationRecipeCellIndex = ExpectedRecipeCount; // 15
        public const int WorkshopRecipeCellIndex = ExpectedRecipeCount + 1; // 16
        public const int SharedRecipeCellCount = ExpectedRecipeCount + 2; // 17 = 15 equipment + 1 station + 1 alchemy workshop
        private static readonly int[] SharedRecipeRows = { 1, 1, 1, 2, 2, 3, 4, 4, 4, 5, 5, 5, 6, 6, 7, 7, 8 };
        private static readonly int[] SharedRecipeColumns = { 4, 7, 12, 2, 12, 13, 5, 10, 12, 6, 9, 11, 8, 10, 3, 14, 1 };
        public static int StationRecipeRow { get { ValidateLayout(); return SharedRecipeRows[StationRecipeCellIndex]; } }
        public static int StationRecipeColumn { get { ValidateLayout(); return SharedRecipeColumns[StationRecipeCellIndex]; } }
        public static int WorkshopRecipeRow { get { ValidateLayout(); return SharedRecipeRows[WorkshopRecipeCellIndex]; } }
        public static int WorkshopRecipeColumn { get { ValidateLayout(); return SharedRecipeColumns[WorkshopRecipeCellIndex]; } }
        public static readonly Dictionary<string, int> VoucherRuntimeIds = new Dictionary<string, int>(StringComparer.Ordinal);
        public static TabSlot? BoundRecipeTabSlot { get; private set; }
        public static readonly IReadOnlyList<AtelierRecipeSpec> Recipes = Build();
        public static int RegisteredRecipeCount { get; private set; } = Recipes.Count + 2;
        public static int RegisteredRecipeTab { get; private set; } = -1;

        public static string NameKey(string stableKey) { return "ateliericarus.recipe." + stableKey + ".name"; }
        public static string DescriptionKey(string stableKey) { return "ateliericarus.recipe." + stableKey + ".desc"; }

        private static string BaseName(string baseId)
        {
            return GearCatalog.Bases.First(b => b.Id == baseId).NameZh;
        }

        private static List<AtelierRecipeSpec> Build()
        {
            var list = new List<AtelierRecipeSpec>();
            foreach (var r in GearAssemblyCatalog.All)
            {
                bool frame = r.StableKey.EndsWith(GearAssemblyCatalog.FrameSuffix, StringComparison.Ordinal);
                bool core = r.StableKey.EndsWith(GearAssemblyCatalog.CoreSuffix, StringComparison.Ordinal);
                var inputs = new List<RecipeInputSpec>();
                foreach (var input in r.Inputs)
                {
                    if (input.ItemId > 0) inputs.Add(new RecipeInputSpec { VanillaItemId = input.ItemId, Count = input.Count });
                    else if (input.ItemId == GearAssemblyCatalog.SymbolicFrame) inputs.Add(new RecipeInputSpec { LocalItemKey = "component." + r.BaseId + ".frame", Count = input.Count });
                    else if (input.ItemId == GearAssemblyCatalog.SymbolicCore) inputs.Add(new RecipeInputSpec { LocalItemKey = "component." + r.BaseId + ".core", Count = input.Count });
                    else throw new InvalidOperationException("Unknown recipe input symbol " + input.ItemId);
                }
                string sourceZh = r.Source == "v0.4-exact" ? "v0.4原文主炮示例" : (r.Source == "project-completion-derived" ? "工程补全（沿用主炮示例结构）" : "工程补全（v0.4未给其余四槽定量）");
                string sourceEn = r.Source == "v0.4-exact" ? "v0.4 main-cannon example" : "project-completion design (not specified quantitatively by v0.4)";
                string descZh;
                string descEn;
                if (frame || core)
                {
                    descZh = "制造台组装配方（" + r.Seconds + "秒）：为" + BaseName(r.BaseId) + "生产" + r.NameZh + "，每批1件。只能在制造台/手搓中制作，供下一段装备组装消耗，不是可装备成品。来源：" + sourceZh + "。";
                    descEn = "Assembler recipe (" + r.Seconds + "s): produces one " + r.NameEn + " for the " + r.BaseId + " chain. Intermediate only for the next gear assembly recipe, not equippable. Source: " + sourceEn + ".";
                }
                else
                {
                    descZh = "制造台末段组装配方（" + r.Seconds + "秒）：消耗本槽基体×1、控制核心×1、金刚石×2，产出未校准模块×1。产出仍不是可装备变体，需在校准台消耗对应校准数据完成校准。来源：" + sourceZh + "。";
                    descEn = "Final assembler recipe (" + r.Seconds + "s): consumes one slot frame, one control core and two diamonds for one uncalibrated module. Not yet equippable until the calibration station consumes matching calibration data. Source: " + sourceEn + ".";
                }
                list.Add(new AtelierRecipeSpec
                {
                    StableKey = r.StableKey, NameZh = r.NameZh, NameEn = r.NameEn, DescriptionZh = descZh, DescriptionEn = descEn,
                    BaseId = r.BaseId, OutputItemId = r.OutputItemId, Seconds = r.Seconds, Source = r.Source, Inputs = inputs
                });
            }
            return list;
        }

        public static void RegisterText(ModContext mod)
        {
            foreach (var r in Recipes)
            {
                mod.Localization.SetText(r.NameKey, "zh-CN", r.NameZh);
                mod.Localization.SetText(r.NameKey, "en-US", r.NameEn);
                mod.Localization.SetText(r.DescriptionKey, "zh-CN", r.DescriptionZh);
                mod.Localization.SetText(r.DescriptionKey, "en-US", r.DescriptionEn);
            }
        }

        public static void BindSharedTab(TabSlot sharedTab)
        {
            BoundRecipeTabSlot = sharedTab;
            RegisteredRecipeTab = sharedTab.Value;
        }
        internal static void ValidateLayout()
        {
            if (SharedRecipeRows.Length != SharedRecipeCellCount || SharedRecipeColumns.Length != SharedRecipeCellCount)
                throw new InvalidOperationException("Shared recipe layout table must contain " + SharedRecipeCellCount + " cells.");
            var used = new HashSet<long>();
            for (int i = 0; i < SharedRecipeCellCount; i++)
            {
                int row = SharedRecipeRows[i], col = SharedRecipeColumns[i];
                if (row < 1 || row > 8 || col < 1 || col > 14)
                    throw new InvalidOperationException("Recipe cell outside replicator-visible 8x14 bounds at index " + i + ": r" + row + "c" + col);
                if (!used.Add(row * 100L + col))
                    throw new InvalidOperationException("Duplicate planned recipe cell r" + row + "c" + col);
            }
        }

        public static void RegisterData(ProtoPhaseContext data, TabSlot tab)
        {
            if (Recipes.Count != ExpectedRecipeCount) throw new InvalidOperationException("Unexpected recipe count: " + Recipes.Count);
            if (Recipes.Select(r => r.StableKey).Distinct(StringComparer.Ordinal).Count() != Recipes.Count) throw new InvalidOperationException("Duplicate recipe stable key.");
            ValidateLayout();
            if (BoundRecipeTabSlot == null || BoundRecipeTabSlot.Value.Value != tab.Value)
                throw new InvalidOperationException("Recipe layout requires the TabSlot returned by mod.RegisterTab; refusing an unbound or different tab.");
            for (int i = 0; i < Recipes.Count; i++)
            {
                var r = Recipes[i];
                var inputs = new ItemAmount[r.Inputs.Count];
                for (int j = 0; j < r.Inputs.Count; j++)
                {
                    var input = r.Inputs[j];
                    inputs[j] = input.VanillaItemId > 0
                        ? new ItemAmount(input.VanillaItemId, input.Count)
                        : new ItemAmount(input.LocalItemKey, input.Count);
                }
                ItemAmount[] outputs = { new ItemAmount(r.OutputItemId, 1) };
                data.CreateRecipe(new ProtoStableId(r.StableKey), ERecipeType.Assemble, r.Seconds, inputs, outputs)
                    .Name(r.NameKey)
                    .Handcraft(true)
                    .Productive(true)
                    .Grid(tab, row: SharedRecipeRows[i], index: SharedRecipeColumns[i])
                    .Configure(proto => { proto.Description = r.DescriptionKey; })
                    .UnlockByTech(UnlockTechId);
            }
            RegisteredRecipeCount = Recipes.Count + 2; // 15 equipment + 1 calibration station + 1 alchemy workshop; B-stage voucher recipes are retired
        }

        /// <summary>Read-only post-load diagnostic: proves every symbolic input/output resolved to a live integer prototype id and every equipment recipe duration matches the 0.3.0 seconds API.</summary>
        public static string DescribeRuntime(ProtoPhaseContext ctx)
        {
            if (ctx == null) return "postload-context-null";
            var parts = new List<string>();
            int attached = 0;
            TechProto tech; ctx.TryGetTech(UnlockTechId, out tech);
            int[] unlockedByTech = tech == null ? null : tech.UnlockRecipes;
            if (BoundRecipeTabSlot == null) throw new InvalidOperationException("No bound recipe TabSlot.");
            TabSlot tab = BoundRecipeTabSlot.Value;
            for (int i = 0; i < Recipes.Count; i++)
            {
                var r = Recipes[i];
                RecipeProto p;
                if (!ctx.TryGetRecipe(r.StableKey, out p) || p == null) { parts.Add(r.StableKey + "=MISSING"); continue; }
                if (unlockedByTech != null && Array.IndexOf(unlockedByTech, p.ID) >= 0) attached++;
                string ins = string.Join("+", Enumerable.Range(0, p.Items.Length).Select(i => p.Items[i] + "x" + p.ItemCounts[i]));
                string outs = string.Join("+", Enumerable.Range(0, p.Results.Length).Select(i => p.Results[i] + "x" + p.ResultCounts[i]));
                int expected = tab.Value * 1000 + SharedRecipeRows[i] * 100 + SharedRecipeColumns[i];
                if (p.GridIndex != expected) throw new InvalidOperationException("Final RecipeProto.GridIndex was overwritten or encoded differently: " + r.StableKey + " actual=" + p.GridIndex + " expected=" + expected);
                int expectedTimeSpend = r.Seconds * 60;
                if (p.TimeSpend != expectedTimeSpend) throw new InvalidOperationException("Final RecipeProto.TimeSpend does not match the 0.3.0 seconds API: " + r.StableKey + " actual=" + p.TimeSpend + " expected=" + expectedTimeSpend + " (seconds=" + r.Seconds + ")");
                parts.Add(r.StableKey + "#" + p.ID + "[" + p.Type + "," + p.TimeSpend + "t," + ins + "->" + outs + ",hand=" + p.Handcraft + ",icon=" + (!string.IsNullOrEmpty(p.IconPath) || p.iconSprite != null) + ",grid=" + p.GridIndex + "@r" + SharedRecipeRows[i] + "c" + SharedRecipeColumns[i] + "]");
            }
            return "tech" + UnlockTechId + "_attached=" + attached + "/" + Recipes.Count + "; " + string.Join("; ", parts);
        }

        /// <summary>Read-only post-load audit after the A-stage migration: proves 0 B-stage voucher assembler recipes remain, all 28 K-class voucher items resolve, and the A-stage catalog owns all 28 voucher recipes.</summary>
        public static string DescribeVoucherRuntime(ProtoPhaseContext ctx)
        {
            if (ctx == null) return "postload-context-null";
            VoucherRuntimeIds.Clear();
            ValidateLayout();
            int bStageRecipes = 0;
            RecipeProto[] allRecipes = LDB.recipes.dataArray;
            for (int i = 0; i < allRecipes.Length; i++)
            {
                RecipeProto p = allRecipes[i];
                if (p == null || string.IsNullOrEmpty(p.Name)) continue;
                if (p.Name.StartsWith("ateliericarus.recipe.voucher-b.", StringComparison.Ordinal)) bStageRecipes++;
            }
            var voucherItemIds = new List<string>();
            foreach (string key in CombatTalentCatalog.Keys.Select(k => k.ItemId)) if (!voucherItemIds.Contains(key)) voucherItemIds.Add(key);
            foreach (var node in AlchemyTalentCatalog.All) if (node.IsKey && !voucherItemIds.Contains(node.KeyItemId)) voucherItemIds.Add(node.KeyItemId);
            int voucherItemsResolved = 0;
            var missingItems = new List<string>();
            foreach (string itemId in voucherItemIds)
            {
                int id;
                if (ctx.TryGetItemId(itemId, out id) && id > 0) voucherItemsResolved++; else missingItems.Add(itemId);
            }
            int aStageVoucherRecipes = AlchemyRecipeCatalog.ByCategory(AlchemyRecipeCategory.Voucher).Count;
            bool migrated = bStageRecipes == 0 && aStageVoucherRecipes == 28 && voucherItemsResolved == 28 && voucherItemIds.Count == 28;
            string summary = "migratedToAStage=" + (migrated ? "true" : "false") + ";bStageRecipes=" + bStageRecipes + ";aStageVoucherRecipes=" + aStageVoucherRecipes
                + ";voucherItemsResolved=" + voucherItemsResolved + "/" + voucherItemIds.Count + ";voucherRuntimeIds=0";
            if (missingItems.Count > 0) summary += ";missingVoucherItems=[" + string.Join(",", missingItems.Take(12)) + "]";
            return summary;
        }

        /// <summary>Post-load final-table audit: verifies exactly the 17 shared cells (15 equipment + calibration station + alchemy workshop), no retired B-stage voucher recipe, and no late GridIndex overrides.</summary>
        public static string AuditFinalRecipeTabs(ProtoPhaseContext ctx, RecipeProto stationRecipe)
        {
            if (BoundRecipeTabSlot == null) throw new InvalidOperationException("No bound recipe TabSlot.");
            TabSlot tab = BoundRecipeTabSlot.Value; ValidateLayout();
            int checkedOurs = 0;
            for (int i = 0; i < Recipes.Count; i++)
            {
                RecipeProto p;
                if (!ctx.TryGetRecipe(Recipes[i].StableKey, out p) || p == null) throw new InvalidOperationException("Missing registered recipe " + Recipes[i].StableKey);
                int expected = tab.Value * 1000 + SharedRecipeRows[i] * 100 + SharedRecipeColumns[i];
                if (p.GridIndex != expected) throw new InvalidOperationException("Late GridIndex override detected for " + Recipes[i].StableKey + ": actual=" + p.GridIndex + " expected=" + expected);
                checkedOurs++;
            }
            if (stationRecipe == null) throw new InvalidOperationException("Missing registered calibration station recipe.");
            int stationExpected = tab.Value * 1000 + SharedRecipeRows[StationRecipeCellIndex] * 100 + SharedRecipeColumns[StationRecipeCellIndex];
            if (stationRecipe.GridIndex != stationExpected) throw new InvalidOperationException("Late GridIndex override detected for station recipe: actual=" + stationRecipe.GridIndex + " expected=" + stationExpected);
            checkedOurs++;
            RecipeProto workshopRecipe;
            if (!ctx.TryGetRecipe(AtelierAlchemyWorkshopRegistration.RecipeStableKey, out workshopRecipe) || workshopRecipe == null) throw new InvalidOperationException("Missing registered alchemy workshop recipe.");
            int workshopExpected = tab.Value * 1000 + SharedRecipeRows[WorkshopRecipeCellIndex] * 100 + SharedRecipeColumns[WorkshopRecipeCellIndex];
            if (workshopRecipe.GridIndex != workshopExpected) throw new InvalidOperationException("Late GridIndex override detected for alchemy workshop recipe: actual=" + workshopRecipe.GridIndex + " expected=" + workshopExpected);
            checkedOurs++;
            if (checkedOurs != SharedRecipeCellCount) throw new InvalidOperationException("Shared recipe cell audit count mismatch: " + checkedOurs + "/" + SharedRecipeCellCount);
            RecipeProto[] all = LDB.recipes.dataArray;
            int bStageRecipes = 0;
            for (int i = 0; i < all.Length; i++)
            {
                RecipeProto p = all[i];
                if (p != null && !string.IsNullOrEmpty(p.Name) && p.Name.StartsWith("ateliericarus.recipe.voucher-b.", StringComparison.Ordinal)) bStageRecipes++;
            }
            if (bStageRecipes != 0) throw new InvalidOperationException("Retired B-stage voucher recipes still present in LDB.recipes: " + bStageRecipes);
            var onPage = all.Where(p => p != null && p.GridIndex / 1000 == tab.Value).OrderBy(p => p.GridIndex).ToList();
            var dupGroups = all.Where(p => p != null && p.GridIndex > 0).GroupBy(p => p.GridIndex).Where(g => g.Count() > 1).ToList();
            var pageDups = dupGroups.Where(g => g.Key / 1000 == tab.Value).Select(g => g.Key + "(" + g.Count() + ")").ToList();
            string cells = string.Join(",", Enumerable.Range(0, SharedRecipeCellCount).Select(i => "r" + SharedRecipeRows[i] + "c" + SharedRecipeColumns[i] + "=" + (tab.Value * 1000 + SharedRecipeRows[i] * 100 + SharedRecipeColumns[i])));
            return "tabSlot=" + tab.Value + ";tabId=" + AtelierContentCatalog.TabId + ";oursChecked=" + checkedOurs + "/" + SharedRecipeCellCount
                + ";expectedCells=[" + cells + "];pageRecipeCount=" + onPage.Count + ";bStageRecipes=" + bStageRecipes + ";pageDuplicates=" + pageDups.Count + (pageDups.Count == 0 ? "" : ":" + string.Join("|", pageDups)) + ";allRecipeDuplicates=" + dupGroups.Count;
        }
    }
}
