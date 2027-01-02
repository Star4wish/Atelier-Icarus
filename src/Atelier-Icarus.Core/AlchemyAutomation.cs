using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AtelierIcarus.Core
{
    /// <summary>Saved auto-alchemy scheme for the workshop: captured from an explicit manual synthesis request while TWK01 is unlocked.
    /// Auto replay only repeats these explicit materials/placements/planOps; no search or temporary locked skills. Base cycle ticks/power are caller-supplied;
    /// the live automatic cycle applies finalized native TW01/TW02 reductions through WorkshopTalentPolicy.</summary>
    public sealed class AlchemyScheme
    {
        public string RecipeKey { get; private set; } = string.Empty;
        public string ProductItemId { get; private set; } = string.Empty;
        public PanelTemplate Panel { get; private set; }
        public List<AlchemyMaterialUse> Materials { get; private set; } = new List<AlchemyMaterialUse>();
        public List<AlchemyPlacement> Placements { get; private set; } = new List<AlchemyPlacement>();
        public List<AlchemyPlanOp> PlanOps { get; private set; } = new List<AlchemyPlanOp>();
        public List<string> TraitPriority { get; private set; }
        public List<string> SelectedTraits { get; private set; }
        public bool CatalystActive { get; private set; }
        public int CatalystTableBonus { get; private set; }
        public int BaseStackCap { get; private set; } = 100;
        public int BaseCycleTicks { get; private set; } = 1;
        public int BaseCyclePower { get; private set; }
        public int BaseMaterialSlots { get; private set; }

        private AlchemyScheme() { }

        public static AlchemyScheme Capture(AlchemySynthesisRequest manualRequest, bool twk01Unlocked, int baseCycleTicks, int baseCyclePower)
        {
            if (!twk01Unlocked) throw new InvalidOperationException("TWK01_locked: saving an automatic scheme requires the native automatic-alchemy talent.");
            if (manualRequest == null) throw new ArgumentNullException(nameof(manualRequest));
            if (manualRequest.Panel == null) throw new ArgumentException("Panel is required.");
            if (string.IsNullOrEmpty(manualRequest.ProductItemId)) throw new ArgumentException("ProductItemId is required.");
            if (manualRequest.Materials == null || manualRequest.Materials.Count == 0) throw new ArgumentException("Materials are required.");
            if (manualRequest.Placements == null || manualRequest.Placements.Count == 0) throw new ArgumentException("Placements are required.");
            if (manualRequest.BaseStackCap < 1) throw new ArgumentOutOfRangeException(nameof(manualRequest), "BaseStackCap must be >= 1.");
            if (manualRequest.BaseMaterialSlots < 0) throw new ArgumentOutOfRangeException(nameof(manualRequest), "BaseMaterialSlots must be >= 0.");
            if (baseCycleTicks < 1) throw new ArgumentOutOfRangeException(nameof(baseCycleTicks), "baseCycleTicks must be >= 1.");
            if (baseCyclePower < 0) throw new ArgumentOutOfRangeException(nameof(baseCyclePower), "baseCyclePower must be >= 0.");
            var s = new AlchemyScheme
            {
                RecipeKey = manualRequest.RecipeKey ?? string.Empty,
                ProductItemId = manualRequest.ProductItemId,
                Panel = ClonePanel(manualRequest.Panel),
                TraitPriority = manualRequest.TraitPriority == null ? null : new List<string>(manualRequest.TraitPriority),
                SelectedTraits = manualRequest.SelectedTraits == null ? null : new List<string>(manualRequest.SelectedTraits),
                CatalystActive = manualRequest.CatalystActive,
                CatalystTableBonus = manualRequest.CatalystTableBonus,
                BaseStackCap = manualRequest.BaseStackCap,
                BaseMaterialSlots = manualRequest.BaseMaterialSlots,
                BaseCycleTicks = baseCycleTicks,
                BaseCyclePower = baseCyclePower,
            };
            foreach (var m in manualRequest.Materials)
            {
                if (m == null || string.IsNullOrEmpty(m.Id) || string.IsNullOrEmpty(m.ItemId)) throw new ArgumentException("Invalid material entry.");
                if (m.Quality < 0) throw new ArgumentException("Material quality must be non-negative.");
                s.Materials.Add(new AlchemyMaterialUse { Id = m.Id, ItemId = m.ItemId, Quality = m.Quality, Traits = AlchemyStack.CanonicalTraits(m.Traits) });
            }
            foreach (var p in manualRequest.Placements)
            {
                if (p == null) throw new ArgumentException("Invalid placement.");
                ComponentPiece.Parse(p.PieceCode);
                s.Placements.Add(new AlchemyPlacement { MaterialId = p.MaterialId ?? string.Empty, PieceCode = p.PieceCode, Rotation = p.Rotation, Mirror = p.Mirror, Row = p.Row, Col = p.Col, CellOnlyOverwrite = p.CellOnlyOverwrite });
            }
            if (manualRequest.PlanOps != null)
                foreach (var op in manualRequest.PlanOps)
                {
                    if (op == null) throw new ArgumentException("Invalid planOp.");
                    s.PlanOps.Add(new AlchemyPlanOp { Kind = op.Kind, PlacementIndex = op.PlacementIndex, Element = op.Element });
                }
            Validate(s, true);
            return s;
        }

        public AlchemySynthesisRequest ToRequest(AlchemyTalentRanks talents, int qualityCap)
        {
            var req = new AlchemySynthesisRequest
            {
                RecipeKey = RecipeKey,
                ProductItemId = ProductItemId,
                Panel = ClonePanel(Panel),
                TraitPriority = TraitPriority == null ? null : new List<string>(TraitPriority),
                SelectedTraits = SelectedTraits == null ? null : new List<string>(SelectedTraits),
                CatalystActive = CatalystActive,
                CatalystTableBonus = CatalystTableBonus,
                BaseStackCap = BaseStackCap,
                BaseMaterialSlots = BaseMaterialSlots,
                Talents = talents ?? new AlchemyTalentRanks(),
                QualityCap = qualityCap,
            };
            foreach (var m in Materials) req.Materials.Add(new AlchemyMaterialUse { Id = m.Id, ItemId = m.ItemId, Quality = m.Quality, Traits = new List<string>(m.Traits ?? new List<string>()) });
            foreach (var p in Placements) req.Placements.Add(new AlchemyPlacement { MaterialId = p.MaterialId, PieceCode = p.PieceCode, Rotation = p.Rotation, Mirror = p.Mirror, Row = p.Row, Col = p.Col, CellOnlyOverwrite = p.CellOnlyOverwrite });
            foreach (var op in PlanOps) req.PlanOps.Add(new AlchemyPlanOp { Kind = op.Kind, PlacementIndex = op.PlacementIndex, Element = op.Element });
            return req;
        }

        private static PanelTemplate ClonePanel(PanelTemplate panel)
        {
            if (panel == null) throw new ArgumentNullException(nameof(panel));
            bool[] blocked = new bool[panel.Width * panel.Height]; ElementCode[] hints = new ElementCode[panel.Width * panel.Height];
            for (int r = 0; r < panel.Height; r++) for (int c = 0; c < panel.Width; c++) { blocked[r * panel.Width + c] = panel.IsBlocked(r, c); hints[r * panel.Width + c] = panel.HintAt(r, c); }
            return new PanelTemplate(panel.Id, panel.Width, panel.Height, blocked, hints);
        }

        private static void Validate(AlchemyScheme s, bool capture)
        {
            if (s.Panel == null) throw new ArgumentException("Panel is required.");
            if (string.IsNullOrEmpty(s.ProductItemId)) throw new ArgumentException("ProductItemId is required.");
            if (s.Materials.Count == 0) throw new ArgumentException("Materials are required.");
            if (s.Placements.Count == 0) throw new ArgumentException("Placements are required.");
            if (s.BaseStackCap < 1) throw new ArgumentException("BaseStackCap must be >= 1.");
            if (s.BaseMaterialSlots < 0) throw new ArgumentException("BaseMaterialSlots must be >= 0.");
            if (s.BaseCycleTicks < 1) throw new ArgumentException("BaseCycleTicks must be >= 1.");
            if (s.BaseCyclePower < 0) throw new ArgumentException("BaseCyclePower must be >= 0.");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var m in s.Materials)
            {
                if (string.IsNullOrEmpty(m.Id) || !ids.Add(m.Id)) throw new ArgumentException("Duplicate or empty material id: " + (m.Id ?? "null"));
                if (string.IsNullOrEmpty(m.ItemId) || m.Quality < 0) throw new ArgumentException("Invalid material entry: " + m.Id);
                if (m.Traits == null) m.Traits = new List<string>();
                foreach (var t in m.Traits) { TraitDef def; if (string.IsNullOrEmpty(t) || !TraitCatalog.TryGet(t, out def)) throw new ArgumentException("Unknown material trait: " + t); }
            }
            foreach (var p in s.Placements)
            {
                if (p == null || string.IsNullOrEmpty(p.MaterialId) || !ids.Contains(p.MaterialId)) throw new ArgumentException("Placement references unknown material.");
                ComponentPiece.Parse(p.PieceCode);
            }
            int extraIngredientOps = 0;
            foreach (var op in s.PlanOps)
            {
                if (op == null) throw new ArgumentException("Invalid planOp.");
                if (op.PlacementIndex < 0 || op.PlacementIndex >= s.Placements.Count) throw new ArgumentException("planOp placement index out of range.");
                if (op.Kind != AlchemyPlanOpKind.ElementTuning && op.Kind != AlchemyPlanOpKind.LinkMorph && op.Kind != AlchemyPlanOpKind.AddExtraIngredient) throw new ArgumentException("Unknown planOp kind.");
                if (op.Kind == AlchemyPlanOpKind.ElementTuning && (op.Element < ElementCode.Ice || op.Element > ElementCode.Light)) throw new ArgumentException("planOp element out of range.");
                if (op.Kind == AlchemyPlanOpKind.AddExtraIngredient)
                {
                    if (op.Element != ElementCode.None) throw new ArgumentException("AddExtraIngredient planOp must not carry an element.");
                    if (++extraIngredientOps > 1) throw new ArgumentException("At most one AddExtraIngredient planOp is allowed.");
                }
            }
            ValidateTraitList(s.TraitPriority); ValidateTraitList(s.SelectedTraits);
            // Mirror the execution board so invalid placements are rejected at Capture/ReadFrom and slot counts only
            // include placements that still own at least one cell after all overwrites.
            var board = new SynthesisBoard(s.Panel);
            var ownerIds = new int[s.Placements.Count];
            for (int i = 0; i < s.Placements.Count; i++)
            {
                var p = s.Placements[i];
                ComponentPiece piece = ComponentPiece.Parse(p.PieceCode);
                int? owner;
                try { owner = board.Place("p" + i, piece, p.Rotation, p.Mirror, p.Row, p.Col, p.CellOnlyOverwrite); }
                catch (ArgumentException ex) { throw new ArgumentException("Invalid placement rotation: " + i, ex); }
                if (!owner.HasValue) throw new ArgumentException("placement_rejected:" + i);
                ownerIds[i] = owner.Value;
            }
            if (s.BaseMaterialSlots > 0)
            {
                var survivingOwners = new HashSet<int>();
                foreach (int cellOwner in board.SnapshotOwners()) if (cellOwner >= 0) survivingOwners.Add(cellOwner);
                var placedMaterials = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < ownerIds.Length; i++) if (survivingOwners.Contains(ownerIds[i])) placedMaterials.Add(s.Placements[i].MaterialId);
                if (placedMaterials.Count > s.BaseMaterialSlots + 1) throw new ArgumentException("too_many_materials_for_slots");
                if (placedMaterials.Count > s.BaseMaterialSlots && !s.PlanOps.Any(op => op.Kind == AlchemyPlanOpKind.AddExtraIngredient))
                    throw new ArgumentException("extra_ingredient_slot_required");
            }
        }
        private static void ValidateTraitList(List<string> list)
        {
            if (list == null) return;
            foreach (var t in list) { TraitDef def; if (string.IsNullOrEmpty(t) || !TraitCatalog.TryGet(t, out def)) throw new ArgumentException("Unknown trait: " + t); }
        }

        public void WriteTo(BinaryWriter w)
        {
            if (w == null) throw new ArgumentNullException(nameof(w));
            w.Write(RecipeKey ?? string.Empty); w.Write(ProductItemId ?? string.Empty);
            w.Write(Panel.Id ?? string.Empty); w.Write(Panel.Width); w.Write(Panel.Height);
            for (int r = 0; r < Panel.Height; r++) for (int c = 0; c < Panel.Width; c++) { w.Write(Panel.IsBlocked(r, c)); w.Write((byte)Panel.HintAt(r, c)); }
            w.Write(Materials.Count);
            foreach (var m in Materials) { w.Write(m.Id ?? string.Empty); w.Write(m.ItemId ?? string.Empty); w.Write(m.Quality); WriteStringList(w, m.Traits); }
            w.Write(Placements.Count);
            foreach (var p in Placements) { w.Write(p.MaterialId ?? string.Empty); w.Write(p.PieceCode ?? string.Empty); w.Write(p.Rotation); w.Write(p.Mirror); w.Write(p.Row); w.Write(p.Col); w.Write(p.CellOnlyOverwrite); }
            w.Write(PlanOps.Count);
            foreach (var op in PlanOps) { w.Write((byte)op.Kind); w.Write(op.PlacementIndex); w.Write((byte)op.Element); }
            WriteStringList(w, TraitPriority); WriteStringList(w, SelectedTraits);
            w.Write(CatalystActive); w.Write(CatalystTableBonus); w.Write(BaseStackCap); w.Write(BaseCycleTicks); w.Write(BaseCyclePower); w.Write(BaseMaterialSlots);
        }

        public static AlchemyScheme ReadFrom(BinaryReader r)
        {
            if (r == null) throw new ArgumentNullException(nameof(r));
            var s = new AlchemyScheme();
            s.RecipeKey = r.ReadString() ?? string.Empty; s.ProductItemId = r.ReadString() ?? string.Empty;
            string panelId = r.ReadString() ?? "panel"; int width = r.ReadInt32(), height = r.ReadInt32();
            if (width < 1 || height < 1 || width * height > 49) throw new InvalidDataException("Bad panel dimensions.");
            bool[] blocked = new bool[width * height]; ElementCode[] hints = new ElementCode[width * height];
            for (int i = 0; i < width * height; i++) { blocked[i] = r.ReadBoolean(); byte e = r.ReadByte(); if (e > 5) throw new InvalidDataException("Bad panel hint element."); hints[i] = (ElementCode)e; }
            s.Panel = new PanelTemplate(panelId, width, height, blocked, hints);
            int materialCount = r.ReadInt32(); if (materialCount < 1 || materialCount > 1000) throw new InvalidDataException("Bad material count.");
            s.Materials = new List<AlchemyMaterialUse>(materialCount);
            for (int i = 0; i < materialCount; i++) s.Materials.Add(new AlchemyMaterialUse { Id = r.ReadString(), ItemId = r.ReadString(), Quality = r.ReadInt32(), Traits = AlchemyStack.CanonicalTraits(ReadStringList(r)) });
            int placementCount = r.ReadInt32(); if (placementCount < 1 || placementCount > 2000) throw new InvalidDataException("Bad placement count.");
            s.Placements = new List<AlchemyPlacement>(placementCount);
            for (int i = 0; i < placementCount; i++) s.Placements.Add(new AlchemyPlacement { MaterialId = r.ReadString(), PieceCode = r.ReadString(), Rotation = r.ReadInt32(), Mirror = r.ReadBoolean(), Row = r.ReadInt32(), Col = r.ReadInt32(), CellOnlyOverwrite = r.ReadBoolean() });
            int opCount = r.ReadInt32(); if (opCount < 0 || opCount > 2000) throw new InvalidDataException("Bad planOp count.");
            s.PlanOps = new List<AlchemyPlanOp>(opCount);
            for (int i = 0; i < opCount; i++) s.PlanOps.Add(new AlchemyPlanOp { Kind = (AlchemyPlanOpKind)r.ReadByte(), PlacementIndex = r.ReadInt32(), Element = (ElementCode)r.ReadByte() });
            s.TraitPriority = ReadStringList(r); s.SelectedTraits = ReadStringList(r);
            s.CatalystActive = r.ReadBoolean(); s.CatalystTableBonus = r.ReadInt32(); s.BaseStackCap = r.ReadInt32(); s.BaseCycleTicks = r.ReadInt32(); s.BaseCyclePower = r.ReadInt32(); s.BaseMaterialSlots = r.ReadInt32();
            Validate(s, false);
            return s;
        }
        private static void WriteStringList(BinaryWriter w, List<string> list)
        {
            if (list == null) { w.Write(-1); return; }
            w.Write(list.Count); for (int i = 0; i < list.Count; i++) w.Write(list[i] ?? string.Empty);
        }
        private static List<string> ReadStringList(BinaryReader r)
        {
            int n = r.ReadInt32(); if (n < 0) return null; if (n > 1000) throw new InvalidDataException("Bad string list count.");
            var l = new List<string>(n); for (int i = 0; i < n; i++) l.Add(r.ReadString()); return l;
        }
    }

    public sealed class AlchemyAutoCycleOutcome
    {
        public bool CycleCompleted;
        public bool Success;
        public string Error = "ok";
        public bool InProgress;
        public bool HeldWaiting;
        public bool Powered;
        public int ProgressTicks;
        public int RequiredTicks;
        public int Tw04Progress;
        public int Tw04Granted;
        public bool Tw04HasUngrantedThreshold;
        public AlchemySynthesisResult Synthesis;
    }

    /// <summary>Deterministic auto-mode cycle engine: explicit scheme replay only. TWK01 is required; ticks hold under no power and full cycles hold (without consuming)
    /// when materials/output space fail. Each successful automatic completion accrues TW04 progress and grants extra product one by one transactionally;
    /// ten points are deducted only for granted extras. Manual completions never call this engine. Automatic cycle ticks use TW01 and automatic power use TW02
    /// through the finalized 25% floor policy; base values remain visible for UI/backward compatibility.</summary>
    public static class AlchemyAutoCycleEngine
    {
        /// <summary>Finalized automatic cycle duration: TW01 reduces base ticks by 10% per effective rank, clamps at the configured 25% floor, then floors (positive base >= 1).</summary>
        public static int EffectiveCycleTicks(AlchemyScheme scheme, AlchemyTalentRanks talents)
        {
            if (scheme == null) return 0;
            AlchemyTalentRanks t = talents ?? new AlchemyTalentRanks();
            return WorkshopTalentPolicy.AutoCycleTicks(scheme.BaseCycleTicks, t.TW01);
        }

        /// <summary>Finalized automatic cycle power: TW02 reduces base power by 12% per effective rank, clamps at the configured 25% floor, then floors (positive base >= 1).</summary>
        public static int EffectiveCyclePower(AlchemyScheme scheme, AlchemyTalentRanks talents)
        {
            if (scheme == null) return 0;
            AlchemyTalentRanks t = talents ?? new AlchemyTalentRanks();
            return WorkshopTalentPolicy.AutoPower(scheme.BaseCyclePower, t.TW02);
        }

        public static AlchemyAutoCycleOutcome Advance(AlchemyInventory inventory, AlchemyScheme scheme, AlchemyTalentRanks talents, int qualityCap, bool twk01Unlocked, bool powered, int tw04EffectiveRank, int cycleProgressTicks, int tw04Progress)
        {
            var o = new AlchemyAutoCycleOutcome { ProgressTicks = Math.Max(0, cycleProgressTicks), Tw04Progress = Math.Max(0, tw04Progress), Powered = powered };
            if (scheme == null) { o.Error = "no_scheme"; return o; }
            if (!twk01Unlocked) { o.Error = "TWK01_locked"; return o; }
            if (inventory == null) throw new ArgumentNullException(nameof(inventory));
            AlchemyTalentRanks t = talents ?? new AlchemyTalentRanks();
            int requiredTicks = WorkshopTalentPolicy.AutoCycleTicks(scheme.BaseCycleTicks, t.TW01);
            o.RequiredTicks = requiredTicks;
            if (!powered) { o.Error = "no_power"; o.HeldWaiting = o.ProgressTicks >= o.RequiredTicks; return o; }
            if (o.ProgressTicks < o.RequiredTicks)
            {
                o.ProgressTicks++;
                if (o.ProgressTicks < o.RequiredTicks) { o.InProgress = true; o.Error = "in_progress"; return o; }
            }
            AlchemySynthesisRequest req = scheme.ToRequest(t, qualityCap);
            AlchemyInventory trial = AlchemyInventory.FromSnapshot(inventory.ExportSnapshot());
            AlchemySynthesisResult syn = AlchemyWorkshopEngine.Execute(trial, req);
            if (!syn.Success) { o.Error = syn.Error; o.HeldWaiting = true; o.ProgressTicks = o.RequiredTicks; return o; }
            int productCap = WorkshopTalentPolicy.ManagedBufferStackCap(req.BaseStackCap, t.TW03);
            WorkshopTalentPolicy.BatchCompletionResult tw = WorkshopTalentPolicy.ApplyBatchCompletionTransactional(o.Tw04Progress, tw04EffectiveRank, true, () =>
            {
                int remainder; int added = trial.Add(new AlchemyStack(req.ProductItemId, 1, syn.Quality, syn.FinalTraits), productCap, out remainder);
                return added >= 1;
            }, t.INF_A1);
            inventory.ReplaceWith(trial);
            o.Tw04Progress = tw.Progress; o.Tw04Granted = tw.GrantedExtraOutputs; o.Tw04HasUngrantedThreshold = tw.HasUngrantedThreshold;
            o.ProgressTicks = 0; o.CycleCompleted = true; o.Success = true; o.Error = "ok"; o.Synthesis = syn;
            return o;
        }
    }
}
