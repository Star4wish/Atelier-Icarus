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
    /// Six-tier calibration recipes and the calibration station are deliberately NOT registered here as assembler fakes.
    /// </summary>
    public static class AtelierRecipeCatalog
    {
        public const int ExpectedRecipeCount = 15;
        public const int UnlockTechId = 1001; // vanilla Electromagnetism; confirmed against workspace tech tables
        public const int VoucherRecipeCount = 28;
        // Normative source: 开发文档/DSPCore-配方页签与GridIndex写法规范.md (2026-12-19).
        // One runtime TabSlot from mod.RegisterTab is kept as TabSlot (never replaced by a literal page number).
        // DSPCore 0.3.0: CreateRecipe takes SECONDS (double) and internally converts them to ticks (60/s); TabSlot/GridIndex semantics are unchanged.
        // All 16 recipes (15 assembly + 1 calibration-station crafting recipe) are assigned explicit sparse cells
        // inside the replicator-visible range row=1..8, index=1..14. Cells were audited against the live recipe snapshot
        // with the pre-refactor Atelier entries excluded (page 3 contained 80 Mechanical Dawn raw recipes).
        // Items use a separate prototype table; sharing the same numeric value as an ItemProto is intentional and safe.
        public const int StationRecipeCellIndex = ExpectedRecipeCount;
        public const int PrismRecipeCellIndex = ExpectedRecipeCount + 1;
        public const int VoucherRecipeStartIndex = ExpectedRecipeCount + 2;
        public const int WorkshopRecipeCellIndex = ExpectedRecipeCount + 1 + VoucherRecipeCount; // 44
        public const int SharedRecipeCellCount = ExpectedRecipeCount + 1 + VoucherRecipeCount + 1; // 45 = 15 equipment + 1 station + 28 voucher B recipes + 1 alchemy workshop building recipe
        private static readonly int[] SharedRecipeRows = { 1, 1, 1, 2, 2, 3, 4, 4, 4, 5, 5, 5, 6, 6, 7, 7, 8, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 3, 3, 3, 3, 3 };
        private static readonly int[] SharedRecipeColumns = { 4, 7, 12, 2, 12, 13, 5, 10, 12, 6, 9, 11, 8, 10, 3, 14, 1, 1, 2, 3, 5, 6, 8, 9, 10, 11, 13, 14, 1, 3, 4, 5, 6, 7, 8, 9, 10, 11, 13, 14, 1, 2, 3, 4, 5 };
        public static int StationRecipeRow { get { ValidateLayout(); return SharedRecipeRows[StationRecipeCellIndex]; } }
        public static int StationRecipeColumn { get { ValidateLayout(); return SharedRecipeColumns[StationRecipeCellIndex]; } }
        public static int PrismRecipeRow { get { ValidateLayout(); return SharedRecipeRows[PrismRecipeCellIndex]; } }
        public static int PrismRecipeColumn { get { ValidateLayout(); return SharedRecipeColumns[PrismRecipeCellIndex]; } }
        public static int WorkshopRecipeRow { get { ValidateLayout(); return SharedRecipeRows[WorkshopRecipeCellIndex]; } }
        public static int WorkshopRecipeColumn { get { ValidateLayout(); return SharedRecipeColumns[WorkshopRecipeCellIndex]; } }
        public static readonly Dictionary<string, int> VoucherRuntimeIds = new Dictionary<string, int>(StringComparer.Ordinal);
        public static TabSlot? BoundRecipeTabSlot { get; private set; }
        public static readonly IReadOnlyList<AtelierRecipeSpec> Recipes = Build();
        public static int RegisteredRecipeCount { get; private set; } = Recipes.Count + VoucherTransitionCatalog.All.Count;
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
            foreach (var spec in VoucherTransitionCatalog.All)
            {
                mod.Localization.SetText(NameKey(spec.StableKey), "zh-CN", VoucherRecipeName(spec, true));
                mod.Localization.SetText(NameKey(spec.StableKey), "en-US", VoucherRecipeName(spec, false));
                mod.Localization.SetText(DescriptionKey(spec.StableKey), "zh-CN", VoucherRecipeDescription(spec, true));
                mod.Localization.SetText(DescriptionKey(spec.StableKey), "en-US", VoucherRecipeDescription(spec, false));
            }
        }

        private static readonly Dictionary<int, string> VoucherInputNamesZh = new Dictionary<int, string>
        {
            { 1101, "铁块" }, { 1103, "钢材" }, { 1104, "铜块" }, { 1105, "高纯硅块" }, { 1106, "钛块" }, { 1107, "钛合金" },
            { 1109, "石墨" }, { 1110, "玻璃" }, { 1111, "棱镜" }, { 1112, "金刚石" }, { 1203, "电动机" }, { 1301, "电路板" }, { 1303, "处理器" },
        };
        private static readonly Dictionary<int, string> VoucherInputNamesEn = new Dictionary<int, string>
        {
            { 1101, "Iron Ingot" }, { 1103, "Steel" }, { 1104, "Copper Ingot" }, { 1105, "High-Purity Silicon" }, { 1106, "Titanium Ingot" }, { 1107, "Titanium Alloy" },
            { 1109, "Energetic Graphite" }, { 1110, "Glass" }, { 1111, "Prism" }, { 1112, "Diamond" }, { 1203, "Electric Motor" }, { 1301, "Circuit Board" }, { 1303, "Processor" },
        };
        private static string VoucherInputName(VoucherTransitionInput input, bool zh)
        {
            if (input.VanillaItemId > 0)
            {
                var names = zh ? VoucherInputNamesZh : VoucherInputNamesEn;
                string name; return names.TryGetValue(input.VanillaItemId, out name) ? name : ("#" + input.VanillaItemId);
            }
            AtelierItemSpec item;
            return AtelierContentCatalog.TryGet(input.LocalItemKey, out item) ? (zh ? item.NameZh : item.NameEn) : input.LocalItemKey;
        }
        private static string VoucherOutputName(VoucherTransitionRecipe spec, bool zh)
        {
            AtelierItemSpec item;
            return AtelierContentCatalog.TryGet(spec.OutputItemId, out item) ? (zh ? item.NameZh : item.NameEn) : spec.OutputItemId;
        }
        public static string VoucherRecipeName(VoucherTransitionRecipe spec, bool zh)
        {
            return VoucherOutputName(spec, zh) + (zh ? "（过渡）" : " (Transitional)");
        }
        public static string VoucherRecipeDescription(VoucherTransitionRecipe spec, bool zh)
        {
            string ins = string.Join(zh ? "＋" : " + ", spec.Inputs.Select(i => VoucherInputName(i, zh) + (zh ? "×" : " x ") + i.Count));
            string outs = VoucherOutputName(spec, zh) + (zh ? "×1" : " x1");
            string gateZh, gateEn;
            if (spec.RequiresQualityCap999Tech)
            {
                gateZh = "解锁：原生科技「炼金品质上限·999」完成后才可用；不消耗任何Boss掉落。";
                gateEn = "Locked until the native Alchemy Quality Cap 999 technology is completed; consumes no boss drops.";
            }
            else if (spec.ResearchUnlockConsumesRareVariant)
            {
                gateZh = "解锁：原生研究科技「校准棱镜解析」完成后才可用；该研究实际消耗1件真实稀有变体，不建立额外持久标记。";
                gateEn = "Locked until the native Calibration Prism Analysis research completes; that research actually consumes one real Rare gear variant and creates no extra persistent marker.";
            }
            else if (spec.RequiresFixedEliteFogCores)
            {
                gateZh = "固定消耗真实精英雾核：精英雾核·回响×1＋精英雾核·凝晶×1（已计入输入）；不消耗Boss源质或校准数据。";
                gateEn = "Requires fixed real elite fog cores: Elite Mist Core - Echo x1 and Crystal x1 (included in inputs); consumes no boss essence or calibration data.";
            }
            else
            {
                gateZh = "无特殊门控，随科技1001解锁。";
                gateEn = "No special gate; unlocked by tech 1001.";
            }
            if (zh) return "【B阶段过渡配方，数值非定稿】" + spec.Seconds + "秒，" + ins + " → " + outs + "（制造台/手搓）。" + gateZh;
            return "[B-stage transitional recipe, provisional values] " + spec.Seconds + "s, " + ins + " -> " + outs + " (assembler or handcraft). " + gateEn;
        }

        /// <summary>Stable page-local cell index for each voucher recipe: prism keeps its existing cell 16; the other 27 fill indices 17..43 in catalog order.</summary>
        public static int VoucherCellIndex(string stableKey)
        {
            if (string.Equals(stableKey, CalibrationPrismResearchPolicy.PrismRecipeStableKey, StringComparison.Ordinal)) return PrismRecipeCellIndex;
            int order = 0;
            foreach (var r in VoucherTransitionCatalog.All)
            {
                if (string.Equals(r.StableKey, CalibrationPrismResearchPolicy.PrismRecipeStableKey, StringComparison.Ordinal)) continue;
                if (string.Equals(r.StableKey, stableKey, StringComparison.Ordinal)) return VoucherRecipeStartIndex + order;
                order++;
            }
            throw new InvalidOperationException("Unknown voucher recipe stable key: " + stableKey);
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
            RegisterVoucherRecipes(data, tab);
            RegisteredRecipeCount = Recipes.Count + VoucherTransitionCatalog.All.Count;
        }

        /// <summary>B-stage transitional voucher recipes (28): 9 crowns locked behind the quality-cap-999 tech, prism locked behind the prism-research tech, codex keeps real elite fog core inputs, the rest unlock with tech 1001.</summary>
        private static void RegisterVoucherRecipes(ProtoPhaseContext data, TabSlot tab)
        {
            if (VoucherTransitionCatalog.All.Count != VoucherRecipeCount) throw new InvalidOperationException("Unexpected voucher recipe count: " + VoucherTransitionCatalog.All.Count);
            if (VoucherTransitionCatalog.All.Select(r => r.StableKey).Distinct(StringComparer.Ordinal).Count() != VoucherRecipeCount) throw new InvalidOperationException("Duplicate voucher recipe stable key.");
            var usedCells = new HashSet<int>();
            foreach (var spec in VoucherTransitionCatalog.All)
            {
                int cellIndex = VoucherCellIndex(spec.StableKey);
                if (!usedCells.Add(cellIndex)) throw new InvalidOperationException("Duplicate voucher recipe cell index: " + spec.StableKey);
                if (spec.Seconds <= 0 || string.IsNullOrEmpty(spec.OutputItemId)) throw new InvalidOperationException("Invalid voucher recipe spec: " + spec.StableKey);
                if (spec.ResearchUnlockConsumesRareVariant && !string.Equals(spec.StableKey, CalibrationPrismResearchPolicy.PrismRecipeStableKey, StringComparison.Ordinal)) throw new InvalidOperationException("Unexpected rare-variant research gate on " + spec.StableKey);
                if (spec.RequiresQualityCap999Tech && !spec.OutputItemId.EndsWith(".crown", StringComparison.Ordinal)) throw new InvalidOperationException("Quality-cap gate only applies to crown vouchers: " + spec.StableKey);
                if (spec.RequiresFixedEliteFogCores && !spec.Inputs.Any(i => string.Equals(i.LocalItemKey, "carrier.elite.echo", StringComparison.Ordinal)) || spec.RequiresFixedEliteFogCores && !spec.Inputs.Any(i => string.Equals(i.LocalItemKey, "carrier.elite.crystal", StringComparison.Ordinal))) throw new InvalidOperationException("Fusion codex must keep fixed real elite fog core inputs: " + spec.StableKey);
                string unlockTechKey = spec.RequiresQualityCap999Tech ? AtelierTalentTechRegistration.QualityCapTechStableKey
                    : (spec.ResearchUnlockConsumesRareVariant ? CalibrationPrismResearchPolicy.TechStableKey : null);
                var inputs = new List<ItemAmount>();
                foreach (var input in spec.Inputs)
                {
                    if (input.VanillaItemId > 0) inputs.Add(new ItemAmount(input.VanillaItemId, input.Count));
                    else if (!string.IsNullOrEmpty(input.LocalItemKey)) inputs.Add(new ItemAmount(input.LocalItemKey, input.Count));
                    else throw new InvalidOperationException("Invalid voucher recipe input in " + spec.StableKey);
                }
                ItemAmount[] outputs = { new ItemAmount(spec.OutputItemId, 1) };
                var builder = data.CreateRecipe(new ProtoStableId(spec.StableKey), ERecipeType.Assemble, spec.Seconds, inputs.ToArray(), outputs)
                    .Name(NameKey(spec.StableKey))
                    .Handcraft(true)
                    .Productive(true)
                    .Grid(tab, row: SharedRecipeRows[cellIndex], index: SharedRecipeColumns[cellIndex])
                    .Configure(proto => { proto.Description = DescriptionKey(spec.StableKey); });
                if (unlockTechKey != null) builder.UnlockByTech(unlockTechKey);
                else builder.UnlockByTech(UnlockTechId);
            }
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

        /// <summary>Read-only post-load audit of all 28 voucher recipes: GridIndex, resolved inputs/outputs, seconds-derived TimeSpend, and tech unlock attachment/gating.</summary>
        public static string DescribeVoucherRuntime(ProtoPhaseContext ctx)
        {
            if (ctx == null) return "postload-context-null";
            if (BoundRecipeTabSlot == null) throw new InvalidOperationException("No bound recipe TabSlot.");
            if (VoucherTransitionCatalog.All.Count != VoucherRecipeCount) throw new InvalidOperationException("Unexpected voucher recipe count: " + VoucherTransitionCatalog.All.Count);
            TabSlot tab = BoundRecipeTabSlot.Value; ValidateLayout();
            VoucherRuntimeIds.Clear();
            var failed = new List<string>(); var parts = new List<string>();
            int ok = 0, unlock1001 = 0, unlock9219 = 0, unlock9220 = 0;
            TechProto t1001; ctx.TryGetTech(UnlockTechId, out t1001);
            TechProto tCap; ctx.TryGetTech(AtelierTalentTechRegistration.QualityCapTechPreferredId, out tCap);
            TechProto tPrism; ctx.TryGetTech(AtelierTalentTechRegistration.PrismResearchTechPreferredId, out tPrism);
            foreach (var spec in VoucherTransitionCatalog.All)
            {
                RecipeProto p;
                if (!ctx.TryGetRecipe(spec.StableKey, out p) || p == null) { failed.Add(spec.StableKey + ":missing"); continue; }
                VoucherRuntimeIds[spec.StableKey] = p.ID;
                int cellIdx = VoucherCellIndex(spec.StableKey);
                int expectedGrid = tab.Value * 1000 + SharedRecipeRows[cellIdx] * 100 + SharedRecipeColumns[cellIdx];
                if (p.GridIndex != expectedGrid) throw new InvalidOperationException("Voucher recipe GridIndex mismatch for " + spec.StableKey + ": actual=" + p.GridIndex + " expected=" + expectedGrid);
                var expIds = new List<int>(); var expCounts = new List<int>(); bool inputsResolve = true;
                foreach (var input in spec.Inputs)
                {
                    int id;
                    bool resolved = input.VanillaItemId > 0 ? (id = input.VanillaItemId) > 0 : ctx.TryGetItemId(input.LocalItemKey, out id);
                    if (!resolved) { inputsResolve = false; break; }
                    expIds.Add(id); expCounts.Add(input.Count);
                }
                int outId; bool outResolve = ctx.TryGetItemId(spec.OutputItemId, out outId);
                bool ioOk = inputsResolve && outResolve && p.Items != null && p.ItemCounts != null && p.Items.Length == expIds.Count && p.Items.SequenceEqual(expIds) && p.ItemCounts.SequenceEqual(expCounts) && p.Results != null && p.Results.Length == 1 && p.Results[0] == outId && p.ResultCounts[0] == 1;
                bool timeOk = p.TimeSpend == spec.Seconds * 60 && p.Handcraft && p.Type == ERecipeType.Assemble;
                if (!ioOk) failed.Add(spec.StableKey + ":io");
                TechProto expectedTech = spec.RequiresQualityCap999Tech ? tCap : (spec.ResearchUnlockConsumesRareVariant ? tPrism : t1001);
                int expectedTechId = spec.RequiresQualityCap999Tech ? AtelierTalentTechRegistration.QualityCapTechPreferredId : (spec.ResearchUnlockConsumesRareVariant ? AtelierTalentTechRegistration.PrismResearchTechPreferredId : UnlockTechId);
                bool attached = expectedTech != null && expectedTech.UnlockRecipes != null && Array.IndexOf(expectedTech.UnlockRecipes, p.ID) >= 0;
                bool notIn1001 = expectedTechId == UnlockTechId || t1001 == null || t1001.UnlockRecipes == null || Array.IndexOf(t1001.UnlockRecipes, p.ID) < 0;
                if (!attached) failed.Add(spec.StableKey + ":unlockTech" + expectedTechId);
                if (!notIn1001) failed.Add(spec.StableKey + ":leakedInto1001");
                if (expectedTechId == UnlockTechId) unlock1001++; else if (expectedTechId == AtelierTalentTechRegistration.QualityCapTechPreferredId) unlock9219++; else unlock9220++;
                bool cellOk = ioOk && timeOk && attached && notIn1001;
                if (cellOk) ok++; else if (ioOk) failed.Add(spec.StableKey + ":timeOrFlags");
                parts.Add(spec.StableKey + "#" + p.ID + "[grid=" + p.GridIndex + ";time=" + p.TimeSpend + ";io=" + ioOk + ";unlockTech#" + expectedTechId + "=" + attached + ";not1001=" + notIn1001 + ";hand=" + p.Handcraft + ";icon=" + (!string.IsNullOrEmpty(p.IconPath) || p.iconSprite != null) + "]");
            }
            if (tCap == null || tCap.UnlockRecipes == null || tCap.UnlockRecipes.Length != unlock9219) failed.Add("tech9219_unlockListMismatch");
            if (tPrism == null || tPrism.UnlockRecipes == null || tPrism.UnlockRecipes.Length != unlock9220) failed.Add("tech9220_unlockListMismatch");
            string summary = "voucherRecipes=" + ok + "/" + VoucherRecipeCount + ";unlockTech1001=" + unlock1001 + ";unlockTech9219=" + unlock9219 + ";unlockTech9220=" + unlock9220 + ";invalid=" + failed.Count + (failed.Count == 0 ? "" : "[" + string.Join(",", failed.Take(12)) + "]");
            return summary + "; " + string.Join("; ", parts);
        }

        /// <summary>Post-load final-table audit: no late callback may overwrite our builder-encoded TabSlot cells.</summary>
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
            for (int i = 0; i < VoucherTransitionCatalog.All.Count; i++)
            {
                var spec = VoucherTransitionCatalog.All[i];
                RecipeProto p;
                if (!ctx.TryGetRecipe(spec.StableKey, out p) || p == null) throw new InvalidOperationException("Missing registered voucher recipe " + spec.StableKey);
                int cellIdx = VoucherCellIndex(spec.StableKey);
                int expected = tab.Value * 1000 + SharedRecipeRows[cellIdx] * 100 + SharedRecipeColumns[cellIdx];
                if (p.GridIndex != expected) throw new InvalidOperationException("Late GridIndex override detected for voucher recipe " + spec.StableKey + ": actual=" + p.GridIndex + " expected=" + expected);
                checkedOurs++;
            }
            RecipeProto workshopRecipe;
            if (!ctx.TryGetRecipe(AtelierAlchemyWorkshopRegistration.RecipeStableKey, out workshopRecipe) || workshopRecipe == null) throw new InvalidOperationException("Missing registered alchemy workshop recipe.");
            int workshopExpected = tab.Value * 1000 + SharedRecipeRows[WorkshopRecipeCellIndex] * 100 + SharedRecipeColumns[WorkshopRecipeCellIndex];
            if (workshopRecipe.GridIndex != workshopExpected) throw new InvalidOperationException("Late GridIndex override detected for alchemy workshop recipe: actual=" + workshopRecipe.GridIndex + " expected=" + workshopExpected);
            checkedOurs++;
            RecipeProto[] all = LDB.recipes.dataArray;
            var onPage = all.Where(p => p != null && p.GridIndex / 1000 == tab.Value).OrderBy(p => p.GridIndex).ToList();
            var dupGroups = all.Where(p => p != null && p.GridIndex > 0).GroupBy(p => p.GridIndex).Where(g => g.Count() > 1).ToList();
            var pageDups = dupGroups.Where(g => g.Key / 1000 == tab.Value).Select(g => g.Key + "(" + g.Count() + ")").ToList();
            string cells = string.Join(",", Enumerable.Range(0, SharedRecipeCellCount).Select(i => "r" + SharedRecipeRows[i] + "c" + SharedRecipeColumns[i] + "=" + (tab.Value * 1000 + SharedRecipeRows[i] * 100 + SharedRecipeColumns[i])));
            return "tabSlot=" + tab.Value + ";tabId=" + AtelierContentCatalog.TabId + ";oursChecked=" + checkedOurs + "/" + SharedRecipeCellCount + ";expectedCells=[" + cells + "];pageRecipeCount=" + onPage.Count + ";pageDuplicates=" + pageDups.Count + (pageDups.Count == 0 ? "" : ":" + string.Join("|", pageDups)) + ";allRecipeDuplicates=" + dupGroups.Count;
        }
    }
}
