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
    /// do not modify the B-stage voucher recipes, and all numeric values are finalized v0.7.0 catalog values.</summary>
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

    /// <summary>A-stage alchemy workshop recipe catalog (finalized v0.7.0 values). The 28 voucher outputs mirror the fixed key roster without touching
    /// B-stage manufacturing data. The three base intermediate/catalyst recipes target registered holdable MOD items (alchemy.base.*).</summary>
    public static class AlchemyRecipeCatalog
    {
        public const string FinalizedCatalogNoteZh = "A阶段正式配方（v0.7.0定稿）：仅在炼金工坊调合工作台手动或自动调合（B阶段制造台过渡配方已全面迁移下线）。";
        public const string DraftNumberNoteZh = FinalizedCatalogNoteZh;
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
            AddCombatVouchers(list, ".dawn", 240, 240, 2, 1, false);
            AddCombatVouchers(list, ".star", 360, 360, 3, 2, false);
            AddCombatVouchers(list, ".crown", 600, 600, 4, 3, true);
            AddAlchemyVouchers(list);
            AddBaseRecipes(list);
            return list;
        }

        private static ElementCode TreePrimaryElement(CombatTree tree)
        {
            switch (tree)
            {
                case CombatTree.Fire: return ElementCode.Fire;
                case CombatTree.Survival: return ElementCode.Ice;
                default: return ElementCode.Wind;
            }
        }

        private static PanelTemplate CombatVoucherBoard(string suffix, CombatTree tree)
        {
            ElementCode primary = TreePrimaryElement(tree);
            if (suffix == ".dawn") return HintedBoard(1, 1, (int)primary);
            if (suffix == ".star")
                return HintedBoard(0, 1, (int)primary, 2, 1, (int)(tree == CombatTree.Survival ? ElementCode.Light : ElementCode.Lightning));
            return HintedBoard(0, 0, (int)primary, 1, 1, (int)ElementCode.Light,
                2, 2, (int)(tree == CombatTree.Survival ? ElementCode.Ice : ElementCode.Lightning));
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
                string note = FinalizedCatalogNoteZh + "A阶段工坊凭证配方目录条目；仅在炼金工坊调合工作台制作。";
                if (crown) note += "要求999品质上限科技；不得消耗Boss源质或Boss特性核。";
                list.Add(new AlchemyRecipe(recipeKey, key.ItemId, key.ItemName, AlchemyRecipeCategory.Voucher, CombatVoucherBoard(suffix, key.Tree),
                    slots, ticks, power, catalystBonus, 100, null, crown, false, crown, note));
            }
        }

        private sealed class AlchemyVoucherSpec
        {
            public string NameZh;
            public int Slots, Ticks, Power, CatalystBonus;
            public PanelTemplate Panel;
            public string NoteZh;
        }

        private static AlchemyVoucherSpec Voucher(string nameZh, int slots, int ticks, int power, int catalystBonus, PanelTemplate panel, string noteZh)
        {
            return new AlchemyVoucherSpec { NameZh = nameZh, Slots = slots, Ticks = ticks, Power = power, CatalystBonus = catalystBonus, Panel = panel, NoteZh = noteZh };
        }

        private static void AddAlchemyVouchers(List<AlchemyRecipe> list)
        {
            var specs = new Dictionary<string, AlchemyVoucherSpec>(StringComparer.Ordinal)
            {
                ["TK01"] = Voucher("调律结晶", 2, 300, 280, 1, HintedBoard(0, 1, (int)ElementCode.Fire, 2, 1, (int)ElementCode.Ice), "元素调律凭证。"),
                ["TK02"] = Voucher("星结凝露", 2, 300, 280, 1, HintedBoard(1, 0, (int)ElementCode.Wind, 1, 2, (int)ElementCode.Lightning), "星结赋形凭证。"),
                ["TK03"] = Voucher("余槽晶核", 3, 360, 340, 1, HintedBoard(0, 0, (int)ElementCode.Light, 2, 2, (int)ElementCode.Light), "追加投入凭证。"),
                ["TAK01"] = Voucher("四相心砂", 3, 480, 450, 2, HintedBoard(0, 0, (int)ElementCode.Fire, 0, 2, (int)ElementCode.Ice, 2, 0, (int)ElementCode.Wind, 2, 2, (int)ElementCode.Lightning), "四相心裁凭证。"),
                ["TAK02"] = Voucher("融相秘典", 4, 720, 680, 3, HintedBoard(1, 1, (int)ElementCode.Light, 0, 1, (int)ElementCode.Fire, 2, 1, (int)ElementCode.Ice), "深融定律凭证；额外固定消耗精英雾核·回响×1、精英雾核·凝晶×1。"),
                ["TWK01"] = Voucher("自驱机括", 3, 480, 420, 2, HintedBoard(0, 1, (int)ElementCode.Lightning, 1, 1, (int)ElementCode.Light, 2, 1, (int)ElementCode.Wind), "自动调合凭证。"),
                ["TWK02"] = Voucher("校准棱镜", 3, 600, 540, 2, HintedBoard(0, 0, (int)ElementCode.Ice, 1, 1, (int)ElementCode.Light, 2, 2, (int)ElementCode.Fire), "定向校准凭证；要求已完成校准棱镜研究。"),
            };
            foreach (TalentNodeDef node in AlchemyTalentCatalog.All.Where(n => n.IsKey))
            {
                AlchemyVoucherSpec spec;
                if (!specs.TryGetValue(node.Id, out spec)) throw new InvalidOperationException("Missing A-stage voucher recipe for alchemy key: " + node.Id);
                string suffix = node.KeyItemId.StartsWith("key.alch.", StringComparison.Ordinal) ? node.KeyItemId.Substring("key.alch.".Length) : node.KeyItemId;
                bool tak02 = node.Id == "TAK02";
                bool prism = node.Id == "TWK02";
                AlchemyRecipe recipe = new AlchemyRecipe(
                    "voucher-a.alch." + suffix, node.KeyItemId, spec.NameZh, AlchemyRecipeCategory.Voucher, spec.Panel,
                    spec.Slots, spec.Ticks, spec.Power, spec.CatalystBonus, 100,
                    tak02 ? new[] { Fixed("carrier.elite.echo"), Fixed("carrier.elite.crystal") } : null,
                    false, prism, false, FinalizedCatalogNoteZh + spec.NoteZh);
                list.Add(recipe);
            }
        }

        private static void AddBaseRecipes(List<AlchemyRecipe> list)
        {
            list.Add(new AlchemyRecipe("base-a.neutralizer", "alchemy.base.neutralizer", "中和剂", AlchemyRecipeCategory.BaseIntermediate,
                HintedBoard(0, 0, (int)ElementCode.Fire, 2, 2, (int)ElementCode.Wind), 2, 180, 180, 0, 100, null, false, false, false,
                FinalizedCatalogNoteZh + "基础中间物：中和剂。"));
            list.Add(new AlchemyRecipe("base-a.essence", "alchemy.base.essence", "五色精华", AlchemyRecipeCategory.BaseIntermediate,
                HintedBoard(0, 0, (int)ElementCode.Fire, 0, 2, (int)ElementCode.Ice, 2, 0, (int)ElementCode.Wind, 2, 2, (int)ElementCode.Lightning, 1, 1, (int)ElementCode.Light),
                3, 300, 320, 1, 100, null, false, false, false,
                FinalizedCatalogNoteZh + "基础中间物：五色精华。"));
            list.Add(new AlchemyRecipe("base-a.tuning-catalyst", "alchemy.base.tuning-catalyst", "调律催化剂", AlchemyRecipeCategory.Catalyst,
                HintedBoard(1, 1, (int)ElementCode.Light, 0, 1, (int)ElementCode.Fire, 2, 1, (int)ElementCode.Ice), 2, 360, 420, 0, 100, null, false, false, false,
                FinalizedCatalogNoteZh + "调律催化剂。"));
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

    /// <summary>Vanilla elemental starter reagent mapped into a fixed single-cell alchemy piece. These are ordinary vanilla
    /// items deposited by the workshop UI; the workshop stores them under reagent.vanilla.* with fixed base quality and no traits.</summary>
    public sealed class VanillaStarterReagentDef
    {
        public string ItemId { get; private set; }
        public int VanillaItemId { get; private set; }
        public string NameZh { get; private set; }
        public ElementCode Element { get; private set; }
        public string PieceCode { get; private set; }
        public string ShapeNameZh { get; private set; }
        public int BaseQuality { get; private set; }

        internal VanillaStarterReagentDef(string itemId, int vanillaItemId, string nameZh, ElementCode element, string pieceCode, string shapeNameZh, int baseQuality)
        {
            if (string.IsNullOrEmpty(itemId)) throw new ArgumentException("ItemId is required.", nameof(itemId));
            if (vanillaItemId <= 0) throw new ArgumentOutOfRangeException(nameof(vanillaItemId), "Vanilla item id must be positive.");
            ItemId = itemId; VanillaItemId = vanillaItemId; NameZh = nameZh; Element = element;
            PieceCode = pieceCode; ShapeNameZh = shapeNameZh; BaseQuality = baseQuality;
        }
    }

    /// <summary>Formal piece-shape catalog: maps holdable alchemy items to guaranteed-valid 3x3 component codes and Chinese shape labels.</summary>
    public static class AlchemyPieceCatalog
    {
        public const string NeutralizerItemId = "alchemy.base.neutralizer";
        public const string EssenceItemId = "alchemy.base.essence";
        public const string TuningCatalystItemId = "alchemy.base.tuning-catalyst";
        public const string FallbackPieceCode = "5100000000";

        /// <summary>Five non-Dark-Fog vanilla elemental reagents that let early-game players craft in the Atelier without fog drops.
        /// TAK02's fixed elite fog cores (carrier.elite.echo / carrier.elite.crystal) are intentionally untouched.</summary>
        private static readonly VanillaStarterReagentDef[] starterReagents =
        {
            new VanillaStarterReagentDef("reagent.vanilla.iron", 1101, "铁块", ElementCode.Fire, "4100000000", "火·单格", 40),
            new VanillaStarterReagentDef("reagent.vanilla.glass", 1110, "玻璃", ElementCode.Ice, "1100000000", "冰·单格", 40),
            new VanillaStarterReagentDef("reagent.vanilla.copper", 1104, "铜块", ElementCode.Lightning, "3100000000", "雷·单格", 40),
            new VanillaStarterReagentDef("reagent.vanilla.silicon", 1105, "高纯硅块", ElementCode.Wind, "2100000000", "风·单格", 45),
            new VanillaStarterReagentDef("reagent.vanilla.prism", 1111, "棱镜", ElementCode.Light, "5100000000", "光·单格", 50),
        };
        private static readonly Dictionary<string, VanillaStarterReagentDef> starterReagentsById =
            starterReagents.ToDictionary(r => r.ItemId, StringComparer.Ordinal);
        public static IReadOnlyList<VanillaStarterReagentDef> VanillaStarterReagents { get { return starterReagents; } }

        public static bool TryGetStarterReagent(string itemId, out VanillaStarterReagentDef def)
        {
            return starterReagentsById.TryGetValue(itemId ?? string.Empty, out def);
        }

        public static string PieceCodeForItem(string itemId)
        {
            VanillaStarterReagentDef starter;
            if (TryGetStarterReagent(itemId, out starter)) return starter.PieceCode;
            if (string.Equals(itemId, NeutralizerItemId, StringComparison.Ordinal)) return "4200110000";
            if (string.Equals(itemId, EssenceItemId, StringComparison.Ordinal)) return "5121010000";
            if (string.Equals(itemId, TuningCatalystItemId, StringComparison.Ordinal)) return "5010121010";
            for (int i = 0; i < DarkFogCatalog.Carriers.Length; i++)
            {
                TraitCarrierDef carrier = DarkFogCatalog.Carriers[i];
                if (!string.Equals(carrier.ItemId, itemId, StringComparison.Ordinal)) continue;
                string element = carrier.ComponentCode.Substring(0, 1);
                switch (carrier.Tier)
                {
                    case 2: return element + "100100000";
                    case 3: return element + "100100100";
                    case 4: return element + "100110000";
                    case 5:
                    case 0: return element + "010111010";
                    default: return element + "100000000";
                }
            }
            return FallbackPieceCode;
        }

        public static string ShapeNameZhForItem(string itemId)
        {
            VanillaStarterReagentDef starter;
            if (TryGetStarterReagent(itemId, out starter)) return starter.ShapeNameZh;
            if (string.Equals(itemId, NeutralizerItemId, StringComparison.Ordinal)) return "火·L三★";
            if (string.Equals(itemId, EssenceItemId, StringComparison.Ordinal)) return "光·T四★";
            if (string.Equals(itemId, TuningCatalystItemId, StringComparison.Ordinal)) return "光·星十字★";
            for (int i = 0; i < DarkFogCatalog.Carriers.Length; i++)
            {
                TraitCarrierDef carrier = DarkFogCatalog.Carriers[i];
                if (!string.Equals(carrier.ItemId, itemId, StringComparison.Ordinal)) continue;
                switch (carrier.Tier)
                {
                    case 2: return "竖二";
                    case 3: return "竖三";
                    case 4: return "L三";
                    case 5:
                    case 0: return "十字";
                    default: return "单格";
                }
            }
            return "单格";
        }
    }
}
