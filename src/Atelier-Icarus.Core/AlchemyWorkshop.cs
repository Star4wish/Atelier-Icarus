using System;
using System.Collections.Generic;
using System.Linq;

namespace AtelierIcarus.Core
{
    /// <summary>One stack in the alchemy workshop-managed inventory. Identity is item + quality + canonical trait set; traits are stored ordinal-sorted and distinct.</summary>
    public sealed class AlchemyStack
    {
        public string ItemId { get; set; } = string.Empty;
        public int Count { get; set; }
        public int Quality { get; set; }
        public List<string> Traits { get; set; } = new List<string>();

        public AlchemyStack() { }
        public AlchemyStack(string itemId, int count, int quality, IEnumerable<string> traits)
        {
            ItemId = itemId ?? string.Empty; Count = count; Quality = quality; Traits = CanonicalTraits(traits);
        }

        public static List<string> CanonicalTraits(IEnumerable<string> traits)
        {
            var set = new SortedSet<string>(StringComparer.Ordinal);
            if (traits != null)
                foreach (var raw in traits)
                {
                    if (string.IsNullOrEmpty(raw)) continue;
                    TraitDef def;
                    if (!TraitCatalog.TryGet(raw, out def)) throw new ArgumentException("Unknown trait: " + raw);
                    set.Add(raw);
                }
            return set.ToList();
        }

        public AlchemyStack Clone()
        {
            return new AlchemyStack { ItemId = ItemId, Count = Count, Quality = Quality, Traits = new List<string>(Traits ?? new List<string>()) };
        }
        public string TraitKey { get { return Traits == null ? string.Empty : string.Join(",", Traits); } }
        public void Normalize() { ItemId = ItemId ?? string.Empty; Traits = CanonicalTraits(Traits); }
    }

    /// <summary>In-memory self-managed alchemy inventory with merge identity and per-key stack cap. Caller supplies cap (TW03 belongs to WorkshopTalentPolicy).</summary>
    public sealed class AlchemyInventory
    {
        private readonly List<AlchemyStack> stacks = new List<AlchemyStack>();
        public IReadOnlyList<AlchemyStack> Stacks { get { return stacks; } }
        public int StackKinds { get { return stacks.Count; } }
        public int TotalItems { get { int n = 0; for (int i = 0; i < stacks.Count; i++) n += stacks[i].Count; return n; } }

        public static AlchemyInventory FromSnapshot(IEnumerable<AlchemyStack> snapshot)
        {
            var inv = new AlchemyInventory();
            if (snapshot == null) return inv;
            foreach (var s in snapshot)
            {
                if (s == null || s.Count <= 0) continue;
                int remainder;
                inv.Add(new AlchemyStack(s.ItemId, s.Count, s.Quality, s.Traits), int.MaxValue, out remainder);
                if (remainder > 0) throw new InvalidOperationException("Snapshot stack exceeded int capacity.");
            }
            return inv;
        }

        public List<AlchemyStack> ExportSnapshot()
        {
            var list = new List<AlchemyStack>(stacks.Count);
            for (int i = 0; i < stacks.Count; i++) list.Add(stacks[i].Clone());
            return list;
        }

        private bool SameIdentity(AlchemyStack s, string itemId, int quality, string traitKey)
        {
            return string.Equals(s.ItemId, itemId, StringComparison.Ordinal) && s.Quality == quality && string.Equals(s.TraitKey, traitKey, StringComparison.Ordinal);
        }

        public int GetCount(string itemId, int quality, IEnumerable<string> traits)
        {
            string traitKey = string.Join(",", AlchemyStack.CanonicalTraits(traits));
            for (int i = 0; i < stacks.Count; i++)
                if (SameIdentity(stacks[i], itemId ?? string.Empty, quality, traitKey)) return stacks[i].Count;
            return 0;
        }
        public int GetTotalOfItem(string itemId)
        {
            int n = 0; string id = itemId ?? string.Empty;
            for (int i = 0; i < stacks.Count; i++) if (string.Equals(stacks[i].ItemId, id, StringComparison.Ordinal)) n += stacks[i].Count;
            return n;
        }
        public bool Has(string itemId, int quality, IEnumerable<string> traits, int count)
        {
            if (count < 0) return false;
            return GetCount(itemId, quality, traits) >= count;
        }

        /// <summary>Adds up to the per-key stack cap. Same identity merges into the single existing stack; remainder is returned and never splits into a duplicate stack.</summary>
        public int Add(AlchemyStack incoming, int stackCap, out int remainder)
        {
            if (incoming == null) throw new ArgumentNullException(nameof(incoming));
            if (stackCap < 1) throw new ArgumentOutOfRangeException(nameof(stackCap), "Stack cap must be at least 1.");
            if (incoming.Count <= 0) { remainder = Math.Max(0, incoming.Count); return 0; }
            if (string.IsNullOrEmpty(incoming.ItemId)) throw new ArgumentException("ItemId is required.");
            if (incoming.Quality < 0) throw new ArgumentOutOfRangeException(nameof(incoming), "Quality must be non-negative.");
            var traits = AlchemyStack.CanonicalTraits(incoming.Traits);
            string traitKey = string.Join(",", traits);
            for (int i = 0; i < stacks.Count; i++)
            {
                if (!SameIdentity(stacks[i], incoming.ItemId, incoming.Quality, traitKey)) continue;
                int room = stackCap - stacks[i].Count;
                int put = room > 0 ? Math.Min(room, incoming.Count) : 0;
                stacks[i].Count += put; remainder = incoming.Count - put; return put;
            }
            int accepted = Math.Min(incoming.Count, stackCap);
            stacks.Add(new AlchemyStack(incoming.ItemId, accepted, incoming.Quality, traits));
            remainder = incoming.Count - accepted; return accepted;
        }

        public bool CanAdd(AlchemyStack incoming, int stackCap)
        {
            if (incoming == null || incoming.Count <= 0 || stackCap < 1) return incoming != null && incoming.Count <= 0;
            var traits = AlchemyStack.CanonicalTraits(incoming.Traits);
            string traitKey = string.Join(",", traits);
            for (int i = 0; i < stacks.Count; i++)
                if (SameIdentity(stacks[i], incoming.ItemId, incoming.Quality, traitKey)) return incoming.Count <= stackCap - stacks[i].Count;
            return incoming.Count <= stackCap;
        }

        public bool TryConsume(string itemId, int quality, IEnumerable<string> traits, int count)
        {
            if (count < 0) return false;
            string traitKey = string.Join(",", AlchemyStack.CanonicalTraits(traits));
            for (int i = 0; i < stacks.Count; i++)
            {
                if (!SameIdentity(stacks[i], itemId ?? string.Empty, quality, traitKey)) continue;
                if (stacks[i].Count < count) return false;
                stacks[i].Count -= count;
                if (stacks[i].Count == 0) stacks.RemoveAt(i);
                return true;
            }
            return count == 0;
        }

        public void ReplaceWith(AlchemyInventory other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            stacks.Clear();
            for (int i = 0; i < other.stacks.Count; i++) stacks.Add(other.stacks[i].Clone());
        }
    }

    public sealed class AlchemyMaterialUse
    {
        public string Id { get; set; } = string.Empty;
        public string ItemId { get; set; } = string.Empty;
        public int Quality { get; set; }
        public List<string> Traits { get; set; } = new List<string>();
    }

    public sealed class AlchemyPlacement
    {
        public string MaterialId { get; set; } = string.Empty;
        public string PieceCode { get; set; } = string.Empty;
        public int Rotation { get; set; }
        public bool Mirror { get; set; }
        public int Row { get; set; }
        public int Col { get; set; }
        public bool CellOnlyOverwrite { get; set; }
    }

    public enum AlchemyPlanOpKind { ElementTuning = 1, LinkMorph = 2, AddExtraIngredient = 3 }

    public sealed class AlchemyPlanOp
    {
        public AlchemyPlanOpKind Kind { get; set; }
        public int PlacementIndex { get; set; }
        public ElementCode Element { get; set; }
    }

    /// <summary>Deterministic manual synthesis request. Unused materials (0 placements) never contribute quality/traits and are not consumed.</summary>
    public sealed class AlchemySynthesisRequest
    {
        public string RecipeKey { get; set; } = string.Empty;
        public string ProductItemId { get; set; } = string.Empty;
        public PanelTemplate Panel { get; set; }
        public List<AlchemyMaterialUse> Materials { get; set; } = new List<AlchemyMaterialUse>();
        public List<AlchemyPlacement> Placements { get; set; } = new List<AlchemyPlacement>();
        public List<AlchemyPlanOp> PlanOps { get; set; } = new List<AlchemyPlanOp>();
        public List<string> TraitPriority { get; set; }
        public List<string> SelectedTraits { get; set; }
        public bool CatalystActive { get; set; }
        public int CatalystTableBonus { get; set; }
        /// <summary>When CatalystActive is true and this is non-empty, exactly one unit of this item is consumed from the managed inventory.
        /// Empty preserves the legacy behavior (no catalyst item consumption).</summary>
        public string CatalystItemId { get; set; } = string.Empty;
        public AlchemyTalentRanks Talents { get; set; } = new AlchemyTalentRanks();
        public int QualityCap { get; set; } = 100;
        public int BaseStackCap { get; set; } = 100;
        /// <summary>Optional recipe base ingredient slots (0 = legacy unlimited). With &gt;0, at most this many distinct placed materials are allowed,
        /// plus one more only when native TK03 is unlocked and an explicit AddExtraIngredient planOp is bound to a placed extra material.</summary>
        public int BaseMaterialSlots { get; set; } = 0;
    }

    public sealed class AlchemySynthesisResult
    {
        public bool Success { get; internal set; }
        public string Error { get; internal set; } = "not_run";
        public int Quality { get; internal set; }
        public List<string> FinalTraits { get; internal set; } = new List<string>();
        public int FusionCount { get; internal set; }
        public int ExtraOutputs { get; internal set; }
        public int OutputCount { get; internal set; }
        public bool TraitSelectionTruncated { get; internal set; }
        public QualityBreakdown Breakdown { get; internal set; }
        public AlchemyStack Product { get; internal set; }
        public List<AlchemyStack> Consumed { get; internal set; } = new List<AlchemyStack>();
        public static AlchemySynthesisResult Fail(string error) { return new AlchemySynthesisResult { Success = false, Error = error ?? "invalid" }; }
    }

    /// <summary>Deterministic workshop synthesis rules: board placements + explicit TK01/TK02 planOps, material quality/traits only when placed, trait inheritance/fusion caps (TAK01/TAK02),
    /// QualityEngine with native talents and quality cap, extra outputs from the shared formula, TW03 managed stack cap, transactional inventory consume/produce.</summary>
    public static class AlchemyWorkshopEngine
    {
        public static bool IsDarkFogIngredient(string itemId)
        {
            return !string.IsNullOrEmpty(itemId) && (itemId.StartsWith("carrier.elite.", StringComparison.Ordinal) || itemId.StartsWith("carrier.boss.", StringComparison.Ordinal));
        }

        public static AlchemySynthesisResult Execute(AlchemyInventory inventory, AlchemySynthesisRequest request)
        {
            if (inventory == null || request == null) return AlchemySynthesisResult.Fail("null_argument");
            if (request.Panel == null) return AlchemySynthesisResult.Fail("missing_panel");
            if (string.IsNullOrEmpty(request.ProductItemId)) return AlchemySynthesisResult.Fail("missing_product");
            if (request.Placements == null || request.Placements.Count == 0) return AlchemySynthesisResult.Fail("no_placements");
            if (request.Materials == null || request.Materials.Count == 0) return AlchemySynthesisResult.Fail("no_materials");
            if (request.BaseStackCap < 1) return AlchemySynthesisResult.Fail("invalid_base_stack_cap");
            if (request.QualityCap < 0) return AlchemySynthesisResult.Fail("invalid_quality_cap");
            if (request.BaseMaterialSlots < 0) return AlchemySynthesisResult.Fail("invalid_base_material_slots");
            AlchemyTalentRanks talents = request.Talents ?? new AlchemyTalentRanks();

            var materialsById = new Dictionary<string, AlchemyMaterialUse>(StringComparer.Ordinal);
            var materialTraits = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (var m in request.Materials)
            {
                if (m == null || string.IsNullOrEmpty(m.Id) || string.IsNullOrEmpty(m.ItemId)) return AlchemySynthesisResult.Fail("invalid_material");
                if (materialsById.ContainsKey(m.Id)) return AlchemySynthesisResult.Fail("duplicate_material_id:" + m.Id);
                if (m.Quality < 0) return AlchemySynthesisResult.Fail("invalid_material_quality:" + m.Id);
                List<string> traits;
                try { traits = AlchemyStack.CanonicalTraits(m.Traits); } catch (ArgumentException ex) { return AlchemySynthesisResult.Fail("material_trait:" + ex.Message); }
                materialsById[m.Id] = m; materialTraits[m.Id] = traits;
            }

            var board = new SynthesisBoard(request.Panel);
            var owners = new int[request.Placements.Count];
            var usedCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < request.Placements.Count; i++)
            {
                var p = request.Placements[i];
                if (p == null) return AlchemySynthesisResult.Fail("invalid_placement:" + i);
                if (!materialsById.ContainsKey(p.MaterialId ?? string.Empty)) return AlchemySynthesisResult.Fail("unknown_placement_material:" + i);
                ComponentPiece piece;
                try { piece = ComponentPiece.Parse(p.PieceCode); } catch (Exception ex) when (ex is FormatException || ex is ArgumentException) { return AlchemySynthesisResult.Fail("invalid_piece:" + i + ":" + ex.Message); }
                int? owner;
                try { owner = board.Place("p" + i, piece, p.Rotation, p.Mirror, p.Row, p.Col, p.CellOnlyOverwrite); }
                catch (ArgumentException ex) { return AlchemySynthesisResult.Fail("placement_rotation:" + i + ":" + ex.Message); }
                if (!owner.HasValue) return AlchemySynthesisResult.Fail("placement_rejected:" + i);
                owners[i] = owner.Value;
            }

            bool hasExtraIngredientOp = false; int extraIngredientPlacement = -1;
            if (request.PlanOps != null)
            {
                foreach (var op in request.PlanOps)
                {
                    if (op == null) return AlchemySynthesisResult.Fail("invalid_plan_op");
                    if (op.PlacementIndex < 0 || op.PlacementIndex >= owners.Length) return AlchemySynthesisResult.Fail("plan_op_bad_placement_index");
                    if (op.Kind == AlchemyPlanOpKind.ElementTuning)
                    {
                        if (talents.TK01 <= 0) return AlchemySynthesisResult.Fail("TK01_locked");
                        if (op.Element < ElementCode.Ice || op.Element > ElementCode.Light) return AlchemySynthesisResult.Fail("plan_op_bad_element");
                        if (!board.ApplyElementTuning(owners[op.PlacementIndex], op.Element)) return AlchemySynthesisResult.Fail("plan_op_tuning_failed");
                    }
                    else if (op.Kind == AlchemyPlanOpKind.LinkMorph)
                    {
                        if (talents.TK02 <= 0) return AlchemySynthesisResult.Fail("TK02_locked");
                        if (!board.ApplyLinkMorph(owners[op.PlacementIndex])) return AlchemySynthesisResult.Fail("plan_op_morph_failed");
                    }
                    else if (op.Kind == AlchemyPlanOpKind.AddExtraIngredient)
                    {
                        if (talents.TK03 <= 0) return AlchemySynthesisResult.Fail("TK03_locked");
                        if (hasExtraIngredientOp) return AlchemySynthesisResult.Fail("TK03_extra_ingredient_already_declared");
                        if (op.Element != ElementCode.None) return AlchemySynthesisResult.Fail("extra_ingredient_bad_element");
                        hasExtraIngredientOp = true; extraIngredientPlacement = op.PlacementIndex;
                    }
                    else return AlchemySynthesisResult.Fail("unknown_plan_op");
                }
            }

            // A placement contributes only if it is still actually on the board (at least one owned cell after all
            // overwrites). Whole-piece overwrite removes the previous piece completely; cell-only overwrite leaves the
            // remaining cells and the placement still counts as one used piece. This is the exact placedCells>0 gate
            // for material weighting/consumption and the TK03 extra-ingredient binding.
            var survivingOwners = new HashSet<int>();
            foreach (int cellOwner in board.SnapshotOwners()) if (cellOwner >= 0) survivingOwners.Add(cellOwner);
            for (int i = 0; i < owners.Length; i++)
            {
                if (!survivingOwners.Contains(owners[i])) continue;
                string matId = request.Placements[i].MaterialId ?? string.Empty;
                int used; usedCounts.TryGetValue(matId, out used); usedCounts[matId] = used + 1;
            }
            BoardAnalysis analysis = board.Analyze();

            var usedMaterials = new List<AlchemyMaterialUse>();
            foreach (var m in request.Materials)
            {
                int used; if (!usedCounts.TryGetValue(m.Id, out used) || used <= 0) continue;
                if (!inventory.Has(m.ItemId, m.Quality, materialTraits[m.Id], used)) return AlchemySynthesisResult.Fail("insufficient_inventory:" + m.Id);
                usedMaterials.Add(m);
            }
            if (usedMaterials.Count == 0) return AlchemySynthesisResult.Fail("no_placed_materials");
            if (request.BaseMaterialSlots > 0)
            {
                int distinctUsed = usedMaterials.Count;
                if (distinctUsed > request.BaseMaterialSlots)
                {
                    if (!hasExtraIngredientOp) return AlchemySynthesisResult.Fail("extra_ingredient_slot_required");
                    if (distinctUsed > request.BaseMaterialSlots + 1) return AlchemySynthesisResult.Fail("too_many_materials_for_slots");
                    string boundMaterialId = request.Placements[extraIngredientPlacement].MaterialId ?? string.Empty;
                    int boundUsed; if (!usedCounts.TryGetValue(boundMaterialId, out boundUsed) || boundUsed <= 0)
                        return AlchemySynthesisResult.Fail("extra_ingredient_not_placed");
                }
            }

            var availableTraits = new List<string>();
            foreach (var m in usedMaterials)
                foreach (string t in materialTraits[m.Id]) if (!availableTraits.Contains(t)) availableTraits.Add(t);
            int traitCap = talents.TAK01 > 0 ? 4 : 3;
            int fusionDepth = talents.TAK02 > 0 ? 2 : 1;
            List<string> selected = new List<string>(); bool truncated = false;
            if (request.SelectedTraits != null && request.SelectedTraits.Count > 0)
            {
                foreach (string raw in request.SelectedTraits)
                {
                    string t = raw ?? string.Empty;
                    if (!availableTraits.Contains(t)) return AlchemySynthesisResult.Fail("selected_trait_not_in_used_materials:" + t);
                    if (!selected.Contains(t)) selected.Add(t);
                }
                if (selected.Count > traitCap) return AlchemySynthesisResult.Fail("trait_cap_exceeded");
            }
            else
            {
                if (request.TraitPriority != null)
                    foreach (string raw in request.TraitPriority)
                    {
                        string t = raw ?? string.Empty;
                        if (availableTraits.Contains(t) && !selected.Contains(t)) selected.Add(t);
                    }
                foreach (string t in availableTraits)
                {
                    if (selected.Contains(t)) continue;
                    if (selected.Count >= traitCap) { truncated = true; break; }
                    selected.Add(t);
                }
            }
            TraitResolution resolution;
            try { resolution = TraitResolver.Resolve(selected, traitCap, fusionDepth); }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException) { return AlchemySynthesisResult.Fail("trait_resolve_failed:" + ex.Message); }

            var qreq = new QualityRequest
            {
                Materials = usedMaterials.Select(m => new MaterialPortion(m.Quality, usedCounts[m.Id])).ToList(),
                Board = analysis,
                Talents = talents,
                FinalTraits = resolution.FinalTraits,
                FusionCount = resolution.FusionCount,
                CatalystActive = request.CatalystActive,
                CatalystTableBonus = request.CatalystTableBonus,
                DarkFogIngredientUsed = usedMaterials.Any(m => IsDarkFogIngredient(m.ItemId)),
                QualityCap = request.QualityCap,
                Tuning = QualityTuning.Default,
            };
            QualityBreakdown breakdown;
            try { breakdown = QualityEngine.Evaluate(qreq); }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException) { return AlchemySynthesisResult.Fail("quality_failed:" + ex.Message); }

            int productCount = 1 + breakdown.ExtraOutputTotal;
            AlchemyStack product = new AlchemyStack(request.ProductItemId, productCount, breakdown.QOut, resolution.FinalTraits);
            int productCap = WorkshopTalentPolicy.ManagedBufferStackCap(request.BaseStackCap, talents.TW03);
            var trial = AlchemyInventory.FromSnapshot(inventory.ExportSnapshot());
            var consumed = new List<AlchemyStack>();
            foreach (var m in usedMaterials)
            {
                int used = usedCounts[m.Id];
                if (!trial.TryConsume(m.ItemId, m.Quality, materialTraits[m.Id], used)) return AlchemySynthesisResult.Fail("consume_failed:" + m.Id);
                consumed.Add(new AlchemyStack(m.ItemId, used, m.Quality, materialTraits[m.Id]));
            }
            if (!trial.CanAdd(product, productCap)) return AlchemySynthesisResult.Fail("output_storage_full");
            if (request.CatalystActive && !string.IsNullOrEmpty(request.CatalystItemId))
            {
                // Pick the highest-quality catalyst stack; ties break by ordinal trait key.
                AlchemyStack catalyst = null;
                for (int i = 0; i < trial.Stacks.Count; i++)
                {
                    AlchemyStack candidate = trial.Stacks[i];
                    if (candidate == null || candidate.Count <= 0 || !string.Equals(candidate.ItemId, request.CatalystItemId, StringComparison.Ordinal)) continue;
                    if (catalyst == null || candidate.Quality > catalyst.Quality
                        || (candidate.Quality == catalyst.Quality && string.CompareOrdinal(candidate.TraitKey, catalyst.TraitKey) < 0))
                        catalyst = candidate;
                }
                if (catalyst == null) return AlchemySynthesisResult.Fail("insufficient_catalyst:" + request.CatalystItemId);
                AlchemyStack catalystConsumed = catalyst.Clone();
                catalystConsumed.Count = 1;
                if (!trial.TryConsume(catalyst.ItemId, catalyst.Quality, catalyst.Traits, 1))
                    return AlchemySynthesisResult.Fail("insufficient_catalyst:" + request.CatalystItemId);
                consumed.Add(catalystConsumed);
            }
            int remainder; trial.Add(product, productCap, out remainder);
            if (remainder > 0) return AlchemySynthesisResult.Fail("output_storage_full");
            inventory.ReplaceWith(trial);
            return new AlchemySynthesisResult
            {
                Success = true, Error = "ok", Quality = product.Quality, FinalTraits = new List<string>(product.Traits), FusionCount = resolution.FusionCount,
                ExtraOutputs = breakdown.ExtraOutputTotal, OutputCount = productCount, TraitSelectionTruncated = truncated, Breakdown = breakdown,
                Product = product.Clone(), Consumed = consumed,
            };
        }
    }
}
