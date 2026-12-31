using System;
using System.Collections.Generic;
using System.Linq;

namespace AtelierIcarus.Core
{
    public enum AlchemyRecipeCategory
    {
        Voucher = 0,
        BaseIntermediate = 1,
        Catalyst = 2,
    }

    /// <summary>One mandatory alchemy input. Counts refer to surviving board placements of this item id, not inventory stubs.</summary>
    public sealed class AlchemyFixedInput
    {
        public string ItemId { get; private set; }
        public int Count { get; private set; }

        public AlchemyFixedInput(string itemId, int count)
        {
            if (string.IsNullOrEmpty(itemId)) throw new ArgumentException("ItemId is required.", nameof(itemId));
            if (count < 1) throw new ArgumentOutOfRangeException(nameof(count), "Fixed input count must be >= 1.");
            ItemId = itemId; Count = count;
        }
    }

    /// <summary>A-stage alchemy-workshop recipe definition. These entries are catalog data only: they do not register native manufacturing recipes,
    /// do not modify the B-stage voucher recipes, and all numeric values are engineering drafts subject to tuning.</summary>
    public sealed class AlchemyRecipe
    {
        public string RecipeKey { get; private set; }
        public string OutputItemId { get; private set; }
        public string NameZh { get; private set; }
        public AlchemyRecipeCategory Category { get; private set; }
        public PanelTemplate Panel { get; private set; }
        public int BaseMaterialSlots { get; private set; }
        public int BaseCycleTicks { get; private set; }
        public int BaseCyclePower { get; private set; }
        public int BaseStackCap { get; private set; }
        public int CatalystBonus { get; private set; }
        public IReadOnlyList<AlchemyFixedInput> RequiredFixedInputs { get; private set; }
        public bool RequiresQualityCap999 { get; private set; }
        public bool RequiresPrismResearch { get; private set; }
        public bool ForbidsBossCoreConsumption { get; private set; }
        public string NoteZh { get; private set; }
        public bool IsVoucher { get { return Category == AlchemyRecipeCategory.Voucher; } }

        internal AlchemyRecipe(
            string recipeKey, string outputItemId, string nameZh, AlchemyRecipeCategory category, PanelTemplate panel,
            int baseMaterialSlots, int baseCycleTicks, int baseCyclePower, int catalystBonus, int baseStackCap,
            IEnumerable<AlchemyFixedInput> requiredFixedInputs, bool requiresQualityCap999, bool requiresPrismResearch,
            bool forbidsBossCoreConsumption, string noteZh)
        {
            if (string.IsNullOrEmpty(recipeKey)) throw new ArgumentException("RecipeKey is required.", nameof(recipeKey));
            if (string.IsNullOrEmpty(outputItemId)) throw new ArgumentException("OutputItemId is required.", nameof(outputItemId));
            if (string.IsNullOrEmpty(nameZh)) throw new ArgumentException("NameZh is required.", nameof(nameZh));
            if (panel == null) throw new ArgumentNullException(nameof(panel));
            if (baseMaterialSlots < 1) throw new ArgumentOutOfRangeException(nameof(baseMaterialSlots), "BaseMaterialSlots must be >= 1.");
            if (baseCycleTicks < 1) throw new ArgumentOutOfRangeException(nameof(baseCycleTicks), "BaseCycleTicks must be >= 1.");
            if (baseCyclePower < 0) throw new ArgumentOutOfRangeException(nameof(baseCyclePower), "BaseCyclePower must be >= 0.");
            if (catalystBonus < 0) throw new ArgumentOutOfRangeException(nameof(catalystBonus), "CatalystBonus must be >= 0.");
            if (baseStackCap < 1) throw new ArgumentOutOfRangeException(nameof(baseStackCap), "BaseStackCap must be >= 1.");
            RecipeKey = recipeKey; OutputItemId = outputItemId; NameZh = nameZh; Category = category; Panel = panel;
            BaseMaterialSlots = baseMaterialSlots; BaseCycleTicks = baseCycleTicks; BaseCyclePower = baseCyclePower;
            CatalystBonus = catalystBonus; BaseStackCap = baseStackCap;
            RequiredFixedInputs = (requiredFixedInputs ?? Enumerable.Empty<AlchemyFixedInput>()).ToArray();
            foreach (AlchemyFixedInput input in RequiredFixedInputs)
                if (!ItemUsagePolicy.CanUse(input.ItemId, ItemUsage.AlchemyRecipe))
                    throw new InvalidOperationException("Fixed input is not permitted for AlchemyRecipe: " + input.ItemId);
            RequiresQualityCap999 = requiresQualityCap999; RequiresPrismResearch = requiresPrismResearch;
            ForbidsBossCoreConsumption = forbidsBossCoreConsumption; NoteZh = noteZh ?? string.Empty;
        }
    }

    /// <summary>A-stage alchemy workshop recipe catalog (engineering drafts). The 28 voucher outputs mirror the fixed key roster without touching
    /// B-stage manufacturing data. Three representative base intermediate/catalyst drafts now target registered holdable MOD items; their numeric values remain drafts; see NoteZh.</summary>
    public static class AlchemyRecipeCatalog
    {
        public const string DraftNumberNoteZh = "工程草稿：周期/功率/槽位/触媒加成为可调过渡值，非定稿。";
        private static readonly List<AlchemyRecipe> recipes = Build();
        private static readonly Dictionary<string, AlchemyRecipe> byKey = recipes.ToDictionary(r => r.RecipeKey, StringComparer.Ordinal);
        private static readonly Dictionary<string, AlchemyRecipe> byOutput = recipes.ToDictionary(r => r.OutputItemId, StringComparer.Ordinal);

        public static IReadOnlyList<AlchemyRecipe> All { get { return recipes; } }

        public static bool TryGet(string recipeKey, out AlchemyRecipe recipe)
        {
            return byKey.TryGetValue(recipeKey ?? string.Empty, out recipe);
        }

        public static AlchemyRecipe Get(string recipeKey)
        {
            AlchemyRecipe recipe;
            if (!TryGet(recipeKey, out recipe)) throw new KeyNotFoundException("Unknown alchemy recipe: " + recipeKey);
            return recipe;
        }

        public static bool TryGetByOutput(string outputItemId, out AlchemyRecipe recipe)
        {
            return byOutput.TryGetValue(outputItemId ?? string.Empty, out recipe);
        }

        public static IReadOnlyList<AlchemyRecipe> ByCategory(AlchemyRecipeCategory category)
        {
            return recipes.Where(r => r.Category == category).ToList();
        }

        private static AlchemyFixedInput Fixed(string itemId, int count = 1) { return new AlchemyFixedInput(itemId, count); }

        private static PanelTemplate HintedBoard(params object[] hints)
        {
            PanelTemplate panel = PanelTemplate.Standard(3);
            for (int i = 0; i + 2 < (hints == null ? 0 : hints.Length); i += 3)
                panel = panel.WithHint(Convert.ToInt32(hints[i]), Convert.ToInt32(hints[i + 1]), (ElementCode)Convert.ToInt32(hints[i + 2]));
            return panel;
        }

        private static List<AlchemyRecipe> Build()
        {
            var list = new List<AlchemyRecipe>();
            AddCombatVouchers(list, ".dawn", 40, 200, 2, 0, false);
            AddCombatVouchers(list, ".star", 60, 300, 2, 1, false);
            AddCombatVouchers(list, ".crown", 100, 500, 3, 2, true);
            AddAlchemyVouchers(list);
            AddBaseDrafts(list);
            return list;
        }

        private static void AddCombatVouchers(List<AlchemyRecipe> list, string suffix, int ticks, int power, int slots, int catalystBonus, bool crown)
        {
            // Several star nodes share one key item (rows 10/15/20 per branch); recipes are unique per output item id.
            foreach (CombatKeyDef key in CombatTalentCatalog.Keys
                .Where(k => k.ItemId.EndsWith(suffix, StringComparison.Ordinal))
                .GroupBy(k => k.ItemId, StringComparer.Ordinal)
                .Select(g => g.First()))
            {
                string recipeKey = "voucher-a." + key.ItemId.Substring(4).Replace('.', '-');
                string note = DraftNumberNoteZh + "A阶段工坊凭证配方目录条目；不修改B阶段制造台配方。";
                if (crown) note += "要求999品质上限科技；不得消耗Boss源质或Boss特性核。";
                list.Add(new AlchemyRecipe(recipeKey, key.ItemId, key.ItemName, AlchemyRecipeCategory.Voucher, PanelTemplate.Standard(3),
                    slots, ticks, power, catalystBonus, 100, null, crown, false, crown, note));
            }
        }

        private static void AddAlchemyVouchers(List<AlchemyRecipe> list)
        {
            var drafts = new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                // node id, output item name, ticks, power, slots, catalyst bonus, note extra
                ["TK01"] = new[] { "调律结晶", "50", "250", "2", "1", "元素调律凭证；仅工坊配方目录条目。" },
                ["TK02"] = new[] { "星结凝露", "50", "250", "2", "1", "星结赋形凭证；仅工坊配方目录条目。" },
                ["TK03"] = new[] { "余槽晶核", "60", "300", "2", "1", "追加投入凭证；仅工坊配方目录条目。" },
                ["TAK01"] = new[] { "四相心砂", "80", "400", "2", "1", "四相心裁凭证；仅工坊配方目录条目。" },
                ["TAK02"] = new[] { "融相秘典", "120", "600", "2", "2", "深融定律凭证；额外固定消耗精英雾核·回响×1、精英雾核·凝晶×1。" },
                ["TWK01"] = new[] { "自驱机括", "80", "400", "2", "1", "自动调合凭证；仅工坊配方目录条目。" },
                ["TWK02"] = new[] { "校准棱镜", "100", "500", "2", "1", "定向校准凭证；要求已完成校准棱镜研究。" },
            };
            foreach (TalentNodeDef node in AlchemyTalentCatalog.All.Where(n => n.IsKey))
            {
                string[] d;
                if (!drafts.TryGetValue(node.Id, out d)) throw new InvalidOperationException("Missing A-stage voucher draft for alchemy key: " + node.Id);
                string suffix = node.KeyItemId.StartsWith("key.alch.", StringComparison.Ordinal) ? node.KeyItemId.Substring("key.alch.".Length) : node.KeyItemId;
                bool tak02 = node.Id == "TAK02";
                bool prism = node.Id == "TWK02";
                AlchemyRecipe recipe = new AlchemyRecipe(
                    "voucher-a.alch." + suffix, node.KeyItemId, d[0], AlchemyRecipeCategory.Voucher, PanelTemplate.Standard(3),
                    int.Parse(d[3]), int.Parse(d[1]), int.Parse(d[2]), int.Parse(d[4]), 100,
                    tak02 ? new[] { Fixed("carrier.elite.echo"), Fixed("carrier.elite.crystal") } : null,
                    false, prism, false, DraftNumberNoteZh + d[5]);
                list.Add(recipe);
            }
        }

        private static void AddBaseDrafts(List<AlchemyRecipe> list)
        {
            const string unregistered = "产物已登记为MOD可持有物品（alchemy.base.*），但本配方仍为A阶段工程草稿，周期/功率/槽位等数值未定稿。";
            list.Add(new AlchemyRecipe("base-a.neutralizer", "alchemy.base.neutralizer", "中和剂（草稿）", AlchemyRecipeCategory.BaseIntermediate,
                HintedBoard(0, 0, (int)ElementCode.Fire, 2, 2, (int)ElementCode.Wind), 2, 30, 150, 0, 100, null, false, false, false,
                DraftNumberNoteZh + "基础中间物草稿。" + unregistered));
            list.Add(new AlchemyRecipe("base-a.essence", "alchemy.base.essence", "五色精华（草稿）", AlchemyRecipeCategory.BaseIntermediate,
                PanelTemplate.Standard(3), 2, 60, 300, 1, 100, null, false, false, false,
                DraftNumberNoteZh + "基础中间物草稿。" + unregistered));
            list.Add(new AlchemyRecipe("base-a.tuning-catalyst", "alchemy.base.tuning-catalyst", "调律催化剂（草稿）", AlchemyRecipeCategory.Catalyst,
                HintedBoard(1, 1, (int)ElementCode.Light), 2, 90, 450, 0, 100, null, false, false, false,
                DraftNumberNoteZh + "调律催化剂草稿。" + unregistered));
        }

        /// <summary>Pre-execution recipe validation used by the workshop UI: native gates, surviving placed fixed inputs and the crown boss-core ban.
        /// The synthesis engine and native game recipes are intentionally not modified by this catalog helper.</summary>
        public static bool TryValidateUse(AlchemyRecipe recipe, AlchemySynthesisRequest request, bool qualityCap999Unlocked, bool prismResearchCompleted, out string error)
        {
            error = string.Empty;
            if (recipe == null) { error = "no_recipe"; return false; }
            if (recipe.RequiresQualityCap999 && !qualityCap999Unlocked) { error = "quality_cap_999_required"; return false; }
            if (recipe.RequiresPrismResearch && !prismResearchCompleted) { error = "prism_research_required"; return false; }
            if (request == null) { error = "no_request"; return false; }
            if (request.Materials == null || request.Placements == null) { error = "invalid_request"; return false; }
            PanelTemplate panel = request.Panel ?? recipe.Panel;
            if (panel == null) { error = "no_panel"; return false; }
            var materialById = new Dictionary<string, AlchemyMaterialUse>(StringComparer.Ordinal);
            foreach (AlchemyMaterialUse m in request.Materials)
            {
                if (m == null || string.IsNullOrEmpty(m.Id)) { error = "invalid_material"; return false; }
                if (materialById.ContainsKey(m.Id)) { error = "duplicate_material_id:" + m.Id; return false; }
                materialById[m.Id] = m;
            }
            var board = new SynthesisBoard(panel);
            var owners = new int[request.Placements.Count];
            for (int i = 0; i < request.Placements.Count; i++)
            {
                AlchemyPlacement p = request.Placements[i];
                if (p == null) { error = "invalid_placement:" + i; return false; }
                AlchemyMaterialUse material;
                if (!materialById.TryGetValue(p.MaterialId ?? string.Empty, out material)) { error = "rejected_placement_material:" + i; return false; }
                ComponentPiece piece;
                try { piece = ComponentPiece.Parse(p.PieceCode); }
                catch (Exception ex) when (ex is FormatException || ex is ArgumentException) { error = "invalid_piece:" + i; return false; }
                int? owner;
                try { owner = board.Place("p" + i, piece, p.Rotation, p.Mirror, p.Row, p.Col, p.CellOnlyOverwrite); }
                catch (ArgumentException) { error = "placement_rotation:" + i; return false; }
                if (!owner.HasValue) { error = "placement_rejected:" + i; return false; }
                owners[i] = owner.Value;
            }
            var surviving = new HashSet<int>();
            foreach (int owner in board.SnapshotOwners()) if (owner >= 0) surviving.Add(owner);
            var usedByItem = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < owners.Length; i++)
            {
                if (!surviving.Contains(owners[i])) continue;
                string itemId = materialById[request.Placements[i].MaterialId].ItemId ?? string.Empty;
                int used; usedByItem.TryGetValue(itemId, out used); usedByItem[itemId] = used + 1;
            }
            if (recipe.ForbidsBossCoreConsumption)
                foreach (string itemId in usedByItem.Keys)
                    if (itemId == DarkFogCatalog.BossEquipmentEssenceId || ItemUsagePolicy.IsBossTraitCarrier(itemId))
                    { error = "boss_core_forbidden"; return false; }
            foreach (AlchemyFixedInput required in recipe.RequiredFixedInputs)
            {
                int used;
                if (!usedByItem.TryGetValue(required.ItemId, out used) || used < required.Count)
                { error = "missing_fixed_input:" + required.ItemId; return false; }
            }
            return true;
        }
    }
}
