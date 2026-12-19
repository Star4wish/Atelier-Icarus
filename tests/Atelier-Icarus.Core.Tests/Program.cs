using System;
using System.Collections.Generic;
using System.Linq;
using AtelierIcarus.Core;

internal static class Program
{
    private static int passed, failed;
    private static void Check(bool condition, string name)
    {
        if (condition) { passed++; Console.WriteLine("[PASS] " + name); }
        else { failed++; Console.WriteLine("[FAIL] " + name); }
    }
    private static void Throws<T>(Action a, string name) where T : Exception
    {
        try { a(); Check(false, name + " (no exception)"); }
        catch (T) { Check(true, name); }
        catch (Exception ex) { Check(false, name + " wrong exception " + ex.GetType().Name); }
    }
    private static int Div(int a, int b) { return a / b; }

    private static int Main(string[] args)
    {
        var t = new Action[]
        {
            ComponentTests, BoardTests, QualityTests, TraitTests, EquipmentTests, TalentTests, LootTests, IntegrationSmoke
        };
        foreach (var test in t)
        {
            try { test(); }
            catch (Exception ex) { failed++; Console.WriteLine("[FAIL] SUITE CRASH " + ex); }
        }
        Console.WriteLine("RESULT passed=" + passed + " failed=" + failed);
        return failed == 0 ? 0 : 1;
    }

    private static void ComponentTests()
    {
        var neutralizer = ComponentPiece.Parse("4200110000");
        Check(neutralizer.Element == ElementCode.Fire && neutralizer.CellCount == 3 && neutralizer.LinkCellCount == 1, "parse 4200110000: fire, 3 cells, one star");
        var clay = ComponentPiece.Parse("5210012000");
        Check(clay.CellCount == 4 && clay.LinkCellCount == 2 && clay.Element == ElementCode.Light, "parse 5210012000 shape counts");
        Check(ComponentPiece.Parse("3200000000").OccupiedMask == 1, "bit0 top-left ordinary");
        Throws<FormatException>(() => ComponentPiece.Parse("4200"), "reject short code");
        Throws<FormatException>(() => ComponentPiece.Parse("9200110000"), "reject bad element");
        Throws<FormatException>(() => ComponentPiece.Parse("4300110000"), "reject bad cell digit");
        Throws<FormatException>(() => ComponentPiece.Parse("4000000000"), "reject empty component");
        var line = ComponentPiece.Parse("4100100100"); // left column bits 0,3,6
        Check(line.CellCount == 3 && line.OccupiedMask == ((1 << 0) | (1 << 3) | (1 << 6)), "vertical 3 piece");
        var r90 = line.Orient(90);
        Check(r90.OccupiedMask == ((1 << 0) | (1 << 1) | (1 << 2)), "rotate 90 vertical->top row");
        Check(line.Orient(450).OccupiedMask == r90.OccupiedMask, "rotation normalizes 450=90");
        Check(line.Orient(90).Orient(90).Orient(90).Orient(90).OccupiedMask == line.OccupiedMask, "four rotations identity");
        var right = line.Orient(0, true);
        Check(right.OccupiedMask == ((1 << 2) | (1 << 5) | (1 << 8)), "mirror horizontal vertical->right column");
        Throws<ArgumentException>(() => line.Orient(45), "reject non-90 rotation");
        var star = ComponentPiece.Parse("4200000000");
        Check(star.LinkMask == 1 && star.Orient(180).LinkMask == (1 << 8), "link mask rotates with star");
        Check(ComponentPiece.SingleCell(ElementCode.Wind).Code == "2100000000", "single wind ordinary code");
        Check(ComponentPiece.SingleCell(ElementCode.Light, true).Code == "5200000000", "single light star code");
    }

    private static void BoardTests()
    {
        var restricted = PanelTemplate.Standard(5, true);
        Check(restricted.BlockedCells == 2 && restricted.IsBlocked(3, 0) && restricted.IsBlocked(3, 4) && !restricted.IsBlocked(3, 1), "official example restricted holes");
        var b = new SynthesisBoard(restricted);
        var one = ComponentPiece.SingleCell(ElementCode.Wind);
        Check(b.CanPlace(one, 0, 0) && !b.CanPlace(one, 3, 0) && b.CanPlace(one, 4, 4) && !b.CanPlace(one, 5, 0), "blocked + bounds validation");
        Check(b.Place("w", one, 0, false, 3, 0) == null, "cannot place on blocked hole");
        var id1 = b.Place("w1", one, 0, false, 0, 0);
        Check(id1.HasValue && b.Analyze().Filled[2] == 1 && b.Analyze().FilledTotal == 1, "place single cell increments filled");
        var id2 = b.Place("w2", one, 0, false, 0, 1);
        Check(b.Analyze().LinkEdges[2] == 0 && b.Analyze().Filled[2] == 2, "ordinary adjacent cells do not link");
        b.RemoveOwner(id2.Value);
        Check(b.OwnerAt(0, 1) == -1 && b.OwnerAt(0, 0) == id1.Value, "remove exactly one owner");

        var linkOne = ComponentPiece.SingleCell(ElementCode.Fire, true);
        var lb = new SynthesisBoard(PanelTemplate.Standard(3));
        lb.Place("a", linkOne, 0, false, 0, 0);
        lb.Place("b", linkOne, 0, false, 0, 1);
        lb.Place("c", linkOne, 0, false, 1, 0);
        var la = lb.Analyze();
        Check(la.LinkEdges[4] == 2 && la.Filled[4] == 3, "L-shaped star cells = two link edges");
        lb.Place("d", ComponentPiece.SingleCell(ElementCode.Fire, false), 0, false, 1, 1);
        var la2 = lb.Analyze();
        Check(la2.LinkEdges[4] == 2, "ordinary cell next to stars adds no link edges");
        var other = new SynthesisBoard(PanelTemplate.Standard(3));
        other.Place("a", linkOne, 0, false, 0, 0);
        other.Place("b", ComponentPiece.SingleCell(ElementCode.Ice, true), 0, false, 0, 1);
        Check(other.Analyze().LinkEdges[4] == 0 && other.Analyze().LinkEdges[1] == 0, "different elements never link");

        var hintPanel = new PanelTemplate("hint", 3, 3, null, null).WithHint(0, 0, ElementCode.Fire).WithHint(0, 1, ElementCode.Fire);
        var hb = new SynthesisBoard(hintPanel);
        hb.Place("f", ComponentPiece.SingleCell(ElementCode.Fire), 0, false, 0, 0);
        hb.Place("w", ComponentPiece.SingleCell(ElementCode.Wind), 0, false, 0, 1);
        var ha = hb.Analyze();
        Check(ha.HintMatches[4] == 1 && ha.HintMatches[2] == 0 && ha.FilledTotal == 2, "hint match only same element");

        var full = new SynthesisBoard(PanelTemplate.Standard(3));
        for (int r = 0; r < 3; r++) for (int c = 0; c < 3; c++) full.Place("cell" + r + c, ComponentPiece.SingleCell(ElementCode.Light), 0, false, r, c);
        var fa = full.Analyze();
        Check(fa.FullRows == 3 && fa.FullCols == 3 && fa.FullLines == 6 && fa.FilledTotal == 9, "uniform full 3x3 rows+cols");
        Check(full.ApplyLinkMorph(0) && full.IsLinkAt(0, 0) && fa.LinkEdges[5] == 0, "link morph cell state; earlier analysis immutable");
        Check(full.ApplyElementTuning(0, ElementCode.Ice) && full.ElementAt(0, 0) == ElementCode.Ice && !full.ApplyElementTuning(99999, ElementCode.Fire), "element tuning changes owner cells");

        // Whole-piece overwrite versus divided (cell-only) overwrite.
        var L = ComponentPiece.Parse("4100100100"); // cells (0,0),(1,0),(2,0)
        var ob = new SynthesisBoard(PanelTemplate.Standard(5));
        int old = ob.Place("column", L, 0, false, 0, 0).Value;
        var blocker = ComponentPiece.SingleCell(ElementCode.Wind);
        int newId = ob.Place("block", blocker, 0, false, 0, 0).Value;
        Check(ob.OwnerAt(0, 0) == newId && ob.OwnerAt(1, 0) == -1 && ob.OwnerAt(2, 0) == -1, "default overwrite removes whole touched old piece");
        var cb = new SynthesisBoard(PanelTemplate.Standard(5));
        cb.Place("column", L, 0, false, 0, 0);
        int cid = cb.Place("block", blocker, 0, false, 0, 0, true).Value;
        Check(cb.OwnerAt(0, 0) == cid && cb.OwnerAt(1, 0) >= 0 && cb.OwnerAt(2, 0) >= 0 && cb.ElementAt(1, 0) == ElementCode.Fire, "divided overwrite keeps remaining old cells");
        Check(cb.Place("out", blocker, 0, false, 2, 2) != null && cb.Place("bad", blocker, 0, false, -1, 0) == null, "anchor bounds");
    }

    private static QualityRequest SampleQualityRequest()
    {
        int[] z = new int[6]; var hints = new int[6]; hints[4] = 3; var links = new int[6]; links[4] = 5;
        var board = new BoardAnalysis { Filled = new int[6], HintMatches = hints, LinkEdges = links, FilledTotal = 10, FullRows = 1, FullCols = 1, UsableCells = 25 };
        return new QualityRequest
        {
            Materials = new List<MaterialPortion> { new MaterialPortion(60), new MaterialPortion(81) },
            Board = board, Talents = new AlchemyTalentRanks(), FinalTraits = new List<string>(),
        };
    }

    private static void QualityTests()
    {
        var r = QualityEngine.Evaluate(SampleQualityRequest());
        Check(r.QMat == 71, "material average half-up 60/81 -> 71");
        Check(r.FFill == 2 && r.BHintRaw == 3 && r.BLinkRaw == 2 && r.BLine == 4 && r.BBoard == 11, "board terms fill/hint/link/full-lines");
        Check(r.QPre == 82 && r.Q1 == 82 && r.Q2 == 82 && r.QOut == 82 && r.ExtraOutputTotal == 0, "base quality no traits -> 82; 2 tokens no extra");
        var ts = SampleQualityRequest(); ts.Talents = new AlchemyTalentRanks { TS01=3,TS02=3,TS03=3,TS04=3,TS05=3,TS06=3,TA01=3,TA02=3,TA03=3,TA04=3,TA05=3,TW05=3 }; ts.CatalystActive = true; ts.DarkFogIngredientUsed = true; ts.FusionCount = 1; ts.FinalTraits = new List<string> { "quality" }; ts.QualityCap = 999;
        var x = QualityEngine.Evaluate(ts);
        Check(x.QBase == 75 && x.BBoard == 20 && x.BCatalyst == 6 && x.BFog == 6, "talented pre-board terms 75/20/+6/+6");
        Check(x.QPre == 107 && x.QF3 == 113 && x.PEffective == 14 && x.Q1 == 113 && x.Q2 == 128 && x.Q3 == 131 && x.QOut == 137, "full talent formula stage ordering");
        Check(x.ExtraOutputNormal == 1 && x.ExtraOutputTrait == 0 && x.ExtraOutputTotal == 1, "TS06 extra token gives one extra output");
        ts.QualityCap = 100;
        var cap = QualityEngine.Evaluate(ts);
        Check(cap.QOut == 100, "quality clamped by current cap100");
        var boss = SampleQualityRequest(); boss.Talents = new AlchemyTalentRanks(); boss.FinalTraits = new List<string> { "boss_origin_echo", "boss_undying_heart", "boss_requiem" }; boss.QualityCap = 999;
        var br = QualityEngine.Evaluate(boss);
        Check(br.BBossLink == 2, "origin echo +2 for the single linked fire element");
        Check(br.PRaw == 30 && br.Q1 == br.QF3 + 2 && br.ExtraOutputTrait == 1, "boss key traits: quality30, Q1 +2, heart extra output");
        // Non-quality traits alone must not activate TA02.
        var nq = SampleQualityRequest(); nq.Talents = new AlchemyTalentRanks { TA02 = 3 }; nq.FinalTraits = new List<string> { "boss_undying_heart" };
        Check(QualityEngine.Evaluate(nq).PRaw == 0 && QualityEngine.Evaluate(nq).PEffective == 0, "TA02 only applies when P_raw > 0");
        // TA06 requires >=3 distinct final and at least one quality%-trait.
        var three = SampleQualityRequest(); three.Talents = new AlchemyTalentRanks { TA02 = 3, TA06 = 3 }; three.FinalTraits = new List<string> { "quality", "well-made", "boss_requiem" };
        Check(QualityEngine.Evaluate(three).PRaw == 50 && QualityEngine.Evaluate(three).PEffective == 62, "TA02 + TA06 with three distinct traits");
        var two = SampleQualityRequest(); two.Talents = new AlchemyTalentRanks { TA02 = 3, TA06 = 3 }; two.FinalTraits = new List<string> { "quality", "boss_requiem" };
        Check(QualityEngine.Evaluate(two).PRaw == 35 && QualityEngine.Evaluate(two).PEffective == 44, "TA06 inactive with only two traits: 35 raw + 9 from TA02 = 44");
        Throws<ArgumentException>(() => QualityEngine.Evaluate(new QualityRequest { Materials = new List<MaterialPortion>(), Board = SampleQualityRequest().Board }), "empty ingredient list rejected");
    }

    private static void TraitTests()
    {
        Check(TraitCatalog.All.Count == 16 && TraitCatalog.FusionRules.Count == 4, "trait catalog counts");
        var r = TraitResolver.Resolve(new[] { "quality", "quality-plus" });
        Check(r.FusionCount == 1 && r.FinalTraits.Count == 1 && r.FinalTraits[0] == "well-made", "quality x quality+ -> well-made");
        var dup = TraitResolver.Resolve(new[] { "quality", "quality-plus-plus" });
        Check(dup.FusionCount == 0 && dup.FinalTraits.Contains("quality") && dup.FinalTraits.Contains("quality-plus-plus"), "non-matching traits do not fuse by same-tier heuristic");
        var already = TraitResolver.Resolve(new[] { "quality", "quality-plus", "well-made" });
        Check(already.FusionCount == 1 && already.FinalTraits.Count == 1 && already.FinalTraits[0] == "well-made", "pre-existing fusion result is not duplicated");
        var one = TraitResolver.Resolve(new[] { "well-made", "quality-plus", "quality-plus-plus", "quintessence" }, 4, 1);
        Check(one.FusionCount == 1 && one.FinalTraits.Contains("well-made") && one.FinalTraits.Contains("pro-artisan") && !one.FinalTraits.Contains("super-quality"), "depth1 stops after first fusion");
        var two = TraitResolver.Resolve(new[] { "well-made", "quality-plus", "quality-plus-plus", "quintessence" }, 4, 2);
        Check(two.FusionCount == 2 && two.FinalTraits.Contains("super-quality") && two.FinalTraits.Contains("quintessence") && !two.FinalTraits.Contains("pro-artisan"), "depth2 chains active result into next fusion");
        Throws<InvalidOperationException>(() => TraitResolver.Resolve(new[] { "quality", "quality-plus", "quality-plus-plus", "well-made" }, 3, 1), "selection over cap3 rejected");
        var elite = TraitResolver.Resolve(new[] { "mist_glow", "mist_crystal", "boss_requiem" });
        Check(elite.FusionCount == 0 && elite.FinalTraits.Count == 3 && elite.FinalTraits.Contains("boss_requiem"), "elite/boss key traits are selectable and do not auto-fuse");
        Throws<ArgumentException>(() => TraitResolver.Resolve(new[] { "not-a-trait" }), "unknown trait rejected");
    }

    private static void EquipmentTests()
    {
        Check(GearCatalog.Variants.Count == 180 && GearCatalog.Bases.Length == 5 && GearCatalog.UncalibratedModules.Count == 5, "180 gear variants + 5 uncalibrated modules + 5 bases");
        Check(GearCatalog.Variants.Select(v => v.StableKey).Distinct().Count() == 180, "variant stable keys unique");
        foreach (var b in GearCatalog.Bases) for (int mk = 1; mk <= 3; mk++) for (int r = 0; r < 3; r++) for (int tpl = 0; tpl < 4; tpl++)
        {
            GearVariant v; Check(GearCatalog.TryResolve(b.Id, mk, (GearRarity)r, tpl, out v) && v.Slot == b.Slot && v.Mark == mk && v.TemplateIndex == tpl, "resolve tuple " + b.Id + "/" + mk + "/" + r + "/" + tpl);
        }
        Check(GearCatalog.Variants.Where(v => v.Rarity == GearRarity.Fine).All(v => v.Bonuses.Count == 2 && v.Bonuses.All(b => b.Ranks == 1) && v.Bonuses.Select(b => b.NodeId).Distinct().Count() == 2), "Fine = 2 distinct +1 nodes");
        Check(GearCatalog.Variants.Where(v => v.Rarity == GearRarity.Rare).All(v => v.Bonuses.Count == 3 && v.Bonuses.Sum(b => b.Ranks) == 4 && v.Bonuses.Select(b => b.NodeId).Distinct().Count() == 3), "Rare = 3 distinct nodes sum ranks4");
        Check(GearCatalog.Variants.Where(v => v.Rarity == GearRarity.Legendary).All(v => v.Bonuses.Count == 4 && v.Bonuses.Sum(b => b.Ranks) == 8 && v.Bonuses.Select(b => b.NodeId).Distinct().Count() == 4), "Legendary = 4 distinct nodes sum ranks8");
        Check(GearCatalog.Variants.All(v => v.Bonuses.All(b => CombatTalentCatalog.IsCombatNormalNodeId(b.NodeId) && b.Ranks >= 1 && b.Ranks <= 3)), "gear bonuses only target combat normal nodes +1..3");

        var baseDef = GearCatalog.Bases[(int)GearSlot.MainCannon];
        var seen = new HashSet<int>();
        foreach (var tier in new[] { CalibrationTier.T1, CalibrationTier.T2, CalibrationTier.T3, CalibrationTier.T4, CalibrationTier.T5, CalibrationTier.Legend })
            for (int i = 0; i < 12; i++)
            {
                var o = CalibrationRules.Resolve(baseDef, tier, false, -1, i, i, i);
                Check(o.Variant != null && CalibrationRules.AllowedMarks(tier).Contains(o.Mark) && CalibrationRules.AllowedRarities(tier).Contains(o.Rarity), "calibration T=" + tier + " roll=" + i + " allowed mk/rarity/variant");
                seen.Add(o.TemplateIndex);
                if (tier == CalibrationTier.Legend) Check(o.Mark == 3 && o.Rarity == GearRarity.Legendary, "Legend data yields MK-III Legendary only");
                if (tier == CalibrationTier.T3) Check(o.Mark == 2 && o.Rarity != GearRarity.Legendary, "T3 yields MK-II fine/rare only");
            }
        Check(seen.SetEquals(new[] { 0, 1, 2, 3 }), "unlocked calibration spans four templates");
        var locked = CalibrationRules.Resolve(baseDef, CalibrationTier.T5, true, 2, 0, 1, 1);
        Check(locked.TemplateIndex == 2 && locked.Mark == 3 && locked.Rarity == GearRarity.Rare || locked.Rarity == GearRarity.Fine, "directional template lock keeps requested template, RNG still picks allowed mk/rarity");
        Throws<ArgumentOutOfRangeException>(() => CalibrationRules.Resolve(baseDef, CalibrationTier.T1, true, 9, 0, 0, 0), "invalid locked template rejected");

        var loadout = new EquipLoadout();
        GearVariant fine; GearCatalog.TryResolve("photon_lance", 1, GearRarity.Fine, 0, out fine);
        var old = loadout.Equip(fine);
        Check(old == null && loadout[GearSlot.MainCannon] == fine.StableKey && loadout.EquippedVariants().Count() == 1, "equip main cannon fills matching slot");
        var bonuses = loadout.ComputeNodeBonuses();
        Check(bonuses["combat.fire.r06.c0"] == 1 && bonuses["combat.fire.r07.c0"] == 1, "Fine tpl0 grants first two eligible nodes +1");
        GearVariant shield; GearCatalog.TryResolve("deflection_shield", 3, GearRarity.Legendary, 0, out shield);
        Check(loadout.Equip(shield) == null && loadout.EquippedVariants().Count() == 2, "second slot holds a second item");
        Check(loadout.Unequip(GearSlot.MainCannon) == fine.StableKey && loadout[GearSlot.MainCannon] == null, "unequip returns old variant and clears slot");
        Check(!GearCatalog.TryGet("gear.uncalibrated.photon_lance", out _), "uncalibrated module ids are not in the calibrated variant catalog");
        Throws<KeyNotFoundException>(() => loadout.Equip(GearCatalog.Get("gear.uncalibrated.photon_lance")), "uncalibrated module cannot be equipped");
    }

    private static void TalentTests()
    {
        Check(AlchemyTalentCatalog.NormalCount == 17 && AlchemyTalentCatalog.KeyCount == 7 && AlchemyTalentCatalog.NormalRankCapacity == 51, "alchemy branch 17 normal ranks51 + 7 key");
        Check(CombatTalentCatalog.NormalNodesPerTree == 52 && CombatTalentCatalog.NormalNodeCount == 156 && CombatTalentCatalog.NormalRankCapacity == 468 && CombatTalentCatalog.Keys.Count == 39 && CombatTalentCatalog.KeysPerTree == 13, "combat 3 trees: 156 normal/468 ranks +39 key");
        Check(CombatTalentCatalog.Keys.Count(k => k.Row == 5) == 3 && CombatTalentCatalog.Keys.Count(k => k.Symbol == "★" && k.Row == 10) == 9 && CombatTalentCatalog.Keys.Count(k => k.Symbol == "★★") == 18 && CombatTalentCatalog.Keys.Count(k => k.Symbol == "◆") == 9, "key mapping counts 3 dawn /9 star row10 /18 double-star /9 crown");
        Check(CombatTalentCatalog.Keys.Where(k => k.Row == 10).All(k => CombatTalentCatalog.Keys.Any(k2 => k2.Row == 15 && k2.Branch == k.Branch && k2.ItemId == k.ItemId)) && CombatTalentCatalog.Keys.Where(k => k.Row == 25).All(k => k.ItemName.StartsWith("冠冕结晶")) && !CombatTalentCatalog.Keys.Any(k => k.ItemId.Contains("boss") || k.ItemId.Contains("carrier") || k.ItemId.Contains("calib")), "same star token reused at 10/15/20; crowns independent of boss drops");
        Check(CombatTalentCatalog.Keys.Where(k => k.Row == 5).Select(k => k.ItemId).Distinct().Count() == 3 && CombatTalentCatalog.Keys.Where(k => k.Row == 10).Select(k => k.ItemId).Distinct().Count() == 9 && CombatTalentCatalog.Keys.Where(k => k.Row == 25).Select(k => k.ItemId).Distinct().Count() == 9, "21 distinct combat vouchers");
        Check(AlchemyTalentCatalog.All.Select(n => n.KeyItemId).Where(x => !string.IsNullOrEmpty(x)).Concat(CombatTalentCatalog.Keys.Select(k => k.ItemId)).Distinct().Count() == 28, "total 28 key items");
        Check(AlchemyTalentCatalog.All.Where(n => n.IsKey).All(n => !string.IsNullOrEmpty(n.KeyItemId) && n.MaxRank == 1) && AlchemyTalentCatalog.All.Where(n => !n.IsKey).All(n => n.MaxRank == 3), "normal max3, key one-step");

        var s = new TalentState();
        Check(LevelPointLedger.InitializeNewSaveAtLevelOne(s) == 1 && s.TalentPoints == 1 && s.MechaLevel == 1, "new save initial level1 grants1 point");
        Check(LevelPointLedger.InitializeNewSaveAtLevelOne(s) == 0 && s.TalentPoints == 1, "initial grant idempotent");
        s = new TalentState(); s.MechaLevel = 4; s.TalentPoints = 0;
        Check(LevelPointLedger.AdvanceToLevel(s, 5) == 3 && s.TalentPoints == 3, "crossing level5 grants base1 + bonus2 =3");
        Check(LevelPointLedger.AdvanceToLevel(s, 5) == 0 && s.TalentPoints == 3, "reapplying same level grants zero");
        s = new TalentState(); s.MechaLevel = 0; s.TalentPoints = 0;
        Check(LevelPointLedger.AdvanceToLevel(s, 50) == 70 && s.TalentPoints == 70, "levels1..50 total = base50 + extra20 =70");
        Check(LevelPointLedger.LegacyTechConversionPoints == 0 && !typeof(TalentState).GetProperties().Any(p => p.Name.IndexOf("Legacy", StringComparison.OrdinalIgnoreCase) >= 0), "no legacy technology conversion points or state in runtime");
        s.AddMilestonePoints(10); s.AddMilestonePoints(10);
        Check(s.TalentPoints == 80 && s.MilestonePointsGranted == 10, "milestone points capped at10 and idempotent; design budget reaches80");
        s.AddMilestonePoints(12); Check(s.TalentPoints == 80, "milestone over-cap ignored");

        s = new TalentState { TalentPoints = 10 };
        Check(s.AllocateAlchemyNormal("TS01", 2) && s.AllocateAlchemyNormal("TS03", 1) && s.TalentPoints == 7, "allocate alchemy normals deducts point per rank");
        Check(!s.AllocateAlchemyNormal("TS01", 2), "cannot exceed rank3");
        Check(s.AllocateAlchemyNormal("TS02", 2) && s.AllocateAlchemyNormal("TS04", 1) && s.TalentPoints == 4, "prereqs for TK02");
        var inv = new Dictionary<string, int> { ["key.alch.tuning_crystal"] = 1 };
        int consumed = 0;
        Check(s.TryUnlockAlchemyKey("TK01", id => inv.ContainsKey(id) ? inv[id] : 0, id => { inv[id]--; consumed++; }), "TK01 unlock consumes specific key item");
        Check(consumed == 1 && inv["key.alch.tuning_crystal"] == 0 && s.TalentPoints == 4 && s.IsAlchemyKeyUnlocked("TK01") && s.EffectiveRank("TK01") == 1, "key costs zero points and unlocks one rank");
        Check(!s.TryUnlockAlchemyKey("TK01", id => 99, id => consumed++), "already unlocked key cannot be consumed again");
        Check(!s.TryUnlockAlchemyKey("TK02", id => 0, id => consumed++), "missing item fails without consuming");
        Check(!s.TryUnlockAlchemyKey("TAK01", id => 99, id => consumed++), "unmet normal prerequisites fail even with item");
        Check(!s.TryUnlockAlchemyKey("TWK01", id => 0, id => consumed++), "TWK01 prereqs unmet");
        s.NormalRanks["TAK01"] = 0;
        s.NormalRanks["TA02"] = 2; s.NormalRanks["TA05"] = 2; s.TalentPoints = 0;
        Check(s.TryUnlockAlchemyKey("TAK01", id => 1, id => { }), "TAK01 can unlock after rank prereqs");
        Check(s.TryUnlockAlchemyKey("TAK02", id => 1, id => { }), "TAK02 requires TAK01 unlocked plus TA05>=2");
        Check(s.EffectiveRank("TS01") == 2 && s.EffectiveRank("TK01") == 1, "alchemy ranks/keys readable");
        var ranks = s.GetAlchemyTalentRanks(); Check(ranks.TS01 == 2 && ranks.TA02 == 2 && ranks.TA05 == 2 && ranks.TAK01 == 1, "alchemy talent ranks projection");

        // Combat key gating + star token reusable three times, equipment never affects key.
        s = new TalentState { TalentPoints = 100 };
        Check(s.AllocateCombatNormal("combat.fire.r01.common", 3) && s.AllocateCombatNormal("combat.fire.r02.common", 1) && s.CombatPointsSpent(CombatTree.Fire) == 4, "combat normal allocation tracked by tree");
        var inv2 = new Dictionary<string, int> { ["key.combat.fire.dawn"] = 1 };
        Check(!s.TryUnlockCombatKey("CK-fire-10-0", id => 1, id => { }), "row10 gated until spent>=9");
        Check(s.TryUnlockCombatKey("CK-fire-5-0", id => inv2.ContainsKey(id) ? inv2[id] : 0, id => inv2[id]--), "row5 unlock spends dawn token not points");
        Check(s.TalentPoints == 96 && s.EffectiveRank("CK-fire-5-0") == 1, "key has zero point cost; effective=1 when unlocked");
        s.AllocateCombatNormal("combat.fire.r03.common", 3); s.AllocateCombatNormal("combat.fire.r04.common", 2);
        Check(s.CombatPointsSpent(CombatTree.Fire) == 9, "spent9 unlocks row10 prerequisite");
        var stars = new Dictionary<string, int> { ["key.combat.lance.star"] = 3 }; int consumedStars = 0;
        Check(s.TryUnlockCombatKey("CK-fire-10-0", id => stars.ContainsKey(id) ? stars[id] : 0, id => { stars[id]--; consumedStars++; }) && consumedStars == 1, "branch row10 consumes one star token");
        s.NormalRanks["combat.fire.r05.common"] = 3; s.NormalRanks["combat.fire.r06.lance"] = 2; // spent14
        Check(s.TryUnlockCombatKey("CK-fire-15-0", id => stars[id], id => { stars[id]--; consumedStars++; }) && consumedStars == 2 && s.Specialization[(int)CombatTree.Fire] == 0, "row15 consumes same branch star token and sets specialization");
        Check(!s.TryUnlockCombatKey("CK-fire-15-1", id => 1, id => { consumedStars++; }) && consumedStars == 2, "other branch specialization locked after row15 choice");
        s.NormalRanks["combat.fire.r07.lance"] = 3; s.NormalRanks["combat.fire.r08.lance"] = 2; // spent19
        Check(s.TryUnlockCombatKey("CK-fire-20-0", id => stars[id], id => { stars[id]--; consumedStars++; }) && consumedStars == 3 && stars["key.combat.lance.star"] == 0, "row20 consumes third star token of same branch");
        Check(!s.TryUnlockCombatKey("CK-fire-25-0", id => 0, id => { }), "row25 needs crown token");
        s.NormalRanks["combat.fire.r09.lance"] = 3; s.NormalRanks["combat.fire.r10.lance"] = 2; // spent24
        var crowns = new Dictionary<string, int> { ["key.combat.lance.crown"] = 1 };
        Check(s.TryUnlockCombatKey("CK-fire-25-0", id => crowns.ContainsKey(id) ? crowns[id] : 0, id => crowns[id]--), "row25 ultimate consumes only crown token, zero points");
        s.NormalRanks["combat.fire.r11.lance"] = 3; s.NormalRanks["combat.fire.r12.lance"] = 3; s.NormalRanks["combat.fire.r13.lance"] = 3; s.NormalRanks["combat.fire.r14.lance"] = 3;
        int before = s.TalentPoints; s.SetGearBonuses(new Dictionary<string, int> { ["combat.fire.r11.lance"] = 5, ["TS01"] = 3, ["CK-fire-25-0"] = 2, ["TAK01"] = 3 });
        Check(s.EffectiveRank("combat.fire.r11.lance") == 6 && s.EffectiveRank("TS01") == s.AllocatedRank("TS01") && s.EffectiveRank("TAK01") == 0 && s.EffectiveRank("CK-fire-25-0") == 1, "gear capped +3 on allocated combat normals only; never boosts alchemy nodes or key nodes");
        Check(s.TalentPoints == before, "equipping/tuning gear does not grant or consume talent points");
        s = new TalentState(); s.SetGearBonuses(new Dictionary<string, int> { ["combat.fire.r06.c0"] = 3 });
        Check(s.EffectiveRank("combat.fire.r06.c0") == 0, "gear bonus inactive on unallocated node");
        s.TalentPoints = 1; s.AllocateCombatNormal("combat.fire.r06.c0", 1);
        Check(s.EffectiveRank("combat.fire.r06.c0") == 4, "gear +3 activates once one point allocated");
    }

    private static void LootTests()
    {
        Check(DarkFogCatalog.Carriers.Length == 8 && DarkFogCatalog.EliteCarriers.Length == 5 && DarkFogCatalog.BossCarriers.Length == 3, "8 carriers = 5 elite high-quality +3 boss key");
        foreach (var c in DarkFogCatalog.Carriers)
        {
            var piece = ComponentPiece.Parse(c.ComponentCode);
            int expectedStars = c.SourceClass == EnemyClass.Boss ? 1 : 0;
            Check(TraitCatalog.All.Any(x => x.Id == c.TraitId) && piece.Element == c.Element && piece.CellCount == 1 && piece.LinkCellCount == expectedStars, "carrier trait/code valid " + c.ItemId);
        }
        var state = new LootState(); var resolver = new LootResolver(4);
        for (int tier = 1; tier <= 5; tier++)
        {
            var res = resolver.ResolveNew(new LootEvent { EventId = "elite-" + tier, EnemyClass = EnemyClass.Elite, Tier = tier }, state);
            var core = DarkFogCatalog.EliteForTier(tier);
            Check(res.Accepted && res.Grants.Count == 2 && res.Grants.Any(g => g.ItemId == core.ItemId && g.Count == 1 && g.Purpose == DropPurpose.Alchemy) && res.Grants.Any(g => g.ItemId == "calib.t" + tier && g.Count == 1 && g.Purpose == DropPurpose.Calibration) && res.Grants.All(g => g.ItemId != DarkFogCatalog.BossEquipmentEssenceId), "elite T" + tier + " guarantees high-quality core + calibration T" + tier + ", no boss essence");
        }
        Check(state.BossCoreWheelIndex == 0 && state.AcceptedEvents == 5, "elite kills do not advance boss wheel");
        var dup = resolver.ResolveNew(new LootEvent { EventId = "elite-5", EnemyClass = EnemyClass.Elite, Tier = 5 }, state);
        Check(!dup.Accepted && dup.Duplicate && dup.Grants.Count == 0 && state.AcceptedEvents == 5, "duplicate eventId grants nothing and changes no state");
        Check(!resolver.ResolveNew(new LootEvent { EventId = "", EnemyClass = EnemyClass.Elite, Tier = 1 }, state).Accepted, "empty eventId rejected");
        Throws<ArgumentOutOfRangeException>(() => resolver.ResolveNew(new LootEvent { EventId = "bad-tier", EnemyClass = EnemyClass.Elite, Tier = 6 }, state), "elite tier outside T1..T5 rejected");
        var normal = resolver.ResolveNew(new LootEvent { EventId = "n1", EnemyClass = EnemyClass.Normal, Tier = 2 }, state);
        Check(normal.Accepted && normal.Grants.Count == 0, "normal kill adds no unconfigured calibration drop");
        var normalDrop = resolver.ResolveNew(new LootEvent { EventId = "n2", EnemyClass = EnemyClass.Normal, Tier = 2 }, state, true);
        Check(normalDrop.Grants.Count == 1 && normalDrop.Grants[0].ItemId == "calib.t2" && normalDrop.Grants[0].Purpose == DropPurpose.Calibration, "normal calibration drop is opt-in/configurable");
        string[] expect = { "carrier.boss.echo", "carrier.boss.heart", "carrier.boss.requiem", "carrier.boss.echo" };
        for (int i = 0; i < 4; i++)
        {
            var res = resolver.ResolveNew(new LootEvent { EventId = "boss-" + i, EnemyClass = EnemyClass.Boss }, state);
            Check(res.Accepted && res.BossCoreWheelIndexUsed == i % 3 && res.Grants.Count == 3, "boss event " + i + " returns exactly three exclusive grants");
            var essence = res.Grants.Single(g => g.ItemId == DarkFogCatalog.BossEquipmentEssenceId);
            var calib = res.Grants.Single(g => g.ItemId == "calib.legend");
            var core = res.Grants.Single(g => g.ItemId == expect[i]);
            Check(essence.Count == 1 && essence.Purpose == DropPurpose.EquipmentSynthesis && calib.Count == 1 && calib.Purpose == DropPurpose.Calibration && core.Count == 1 && core.Purpose == DropPurpose.Alchemy, "boss " + i + " grants equipment source + legendary calibration + independent key trait core");
            Check(res.Grants.All(g => g.ItemId != "mat.boss.essence" || g.Purpose == DropPurpose.EquipmentSynthesis) && res.Grants.Select(g => g.Purpose).Distinct().Count() == 3, "boss purposes strictly exclusive");
        }
        Check(state.BossCoreWheelIndex == 1 && state.AcceptedEvents == 11, "boss wheel cycles 0->1->2->0 then stops at1; duplicate accepted-event count excludes it");
        Check(resolver.RecentEventIds.Count == 4 && !resolver.RecentEventIds.Contains("elite-1"), "bounded dedupe cache evicts oldest");
        // Exhaustive usage matrix for exclusive drops.
        Check(ItemUsagePolicy.AllowedUsages("mat.boss.essence") == ItemUsage.EquipmentSynthesis, "boss essence allowed ONLY for equipment synthesis");
        Check(!ItemUsagePolicy.CanUse("mat.boss.essence", ItemUsage.AlchemyRecipe) && !ItemUsagePolicy.CanUse("mat.boss.essence", ItemUsage.AlchemyTrait) && !ItemUsagePolicy.CanUse("mat.boss.essence", ItemUsage.TalentUnlock) && !ItemUsagePolicy.CanUse("mat.boss.essence", ItemUsage.Calibration), "boss essence cannot be used by alchemy/talent/calibration");
        foreach (var c in DarkFogCatalog.BossCarriers)
        {
            Check(ItemUsagePolicy.AllowedUsages(c.ItemId) == ItemUsage.AlchemyTrait, "boss trait core only AlchemyTrait " + c.ItemId);
            Check(!ItemUsagePolicy.CanUse(c.ItemId, ItemUsage.EquipmentSynthesis) && !ItemUsagePolicy.CanUse(c.ItemId, ItemUsage.AlchemyRecipe) && !ItemUsagePolicy.CanUse(c.ItemId, ItemUsage.Calibration) && !ItemUsagePolicy.CanUse(c.ItemId, ItemUsage.TalentUnlock), "boss trait core cannot equip/recipe/crown/calibrate/unlock");
        }
        foreach (var c in DarkFogCatalog.EliteCarriers)
        {
            Check(ItemUsagePolicy.AllowedUsages(c.ItemId) == (ItemUsage.AlchemyTrait | ItemUsage.AlchemyRecipe) && !ItemUsagePolicy.CanUse(c.ItemId, ItemUsage.EquipmentSynthesis) && !ItemUsagePolicy.CanUse(c.ItemId, ItemUsage.TalentUnlock) && !ItemUsagePolicy.CanUse(c.ItemId, ItemUsage.Calibration), "elite core alchemy only (incl. specific recipe input), never equipment/talent/calibration: " + c.ItemId);
        }
        foreach (var id in new[] { "calib.t1", "calib.t5", "calib.legend" }) Check(ItemUsagePolicy.AllowedUsages(id) == ItemUsage.Calibration, "calibration data only calibration: " + id);
        Check(CombatTalentCatalog.Keys.All(k => ItemUsagePolicy.AllowedUsages(k.ItemId) == ItemUsage.TalentUnlock), "all combat vouchers are talent-unlock-only ordinary items; no boss drop has talent purpose");
        Check(ItemUsagePolicy.CanUse("key.combat.lance.crown", ItemUsage.TalentUnlock) && !ItemUsagePolicy.CanUse("key.combat.lance.crown", ItemUsage.EquipmentSynthesis), "crown token is talent unlock only");
        // TraitCatalog boss carriers are not ingredients for other recipes.
        Check(DarkFogCatalog.BossCarriers.All(c => ItemUsagePolicy.IsBossTraitCarrier(c.ItemId) && ItemUsagePolicy.IsAnyTraitCarrier(c.ItemId)), "boss key cores classified as trait carriers");
    }

    private static void IntegrationSmoke()
    {
        // A small end-to-end synthesis: 3x3 panel, fire + ice stars, TK01 retunes one piece, quality uses talents and selected fused traits.
        var panel = new PanelTemplate("smoke", 3, 3, null, null).WithHint(0, 0, ElementCode.Fire).WithHint(0, 1, ElementCode.Fire);
        var board = new SynthesisBoard(panel);
        int a = board.Place("core.fire", ComponentPiece.SingleCell(ElementCode.Fire, true), 0, false, 0, 0).Value;
        board.Place("core.ice", ComponentPiece.SingleCell(ElementCode.Ice, false), 0, false, 0, 1);
        int id = board.Place("ordinary.fire", ComponentPiece.SingleCell(ElementCode.Fire, false), 0, false, 1, 0).Value;
        var before = board.Analyze();
        Check(before.LinkEdges[4] == 0 && before.HintMatches[4] == 1 && before.HintMatches[1] == 0, "smoke board: ordinary fire adds no link + hint matched");
        Check(board.ApplyLinkMorph(id) && board.Analyze().LinkEdges[4] == 1, "link morph makes second fire piece linked -> one extra link edge with existing star");
        Check(board.ApplyElementTuning(id, ElementCode.Wind) && board.Analyze().LinkEdges[4] == 0 && board.Analyze().LinkEdges[2] == 0, "element tuning to wind breaks fire↔wind links");
        var req = new QualityRequest { Materials = new List<MaterialPortion> { new MaterialPortion(60), new MaterialPortion(80) }, Board = before, FinalTraits = TraitResolver.Resolve(new[] { "quality", "quality-plus" }).FinalTraits, QualityCap = 100 };
        var q = QualityEngine.Evaluate(req);
        Check(q.QMat == 70 && q.PRaw == 15 && q.PEffective == 15 && q.ExtraOutputNormal == 0 && q.QOut > q.QMat, "smoke quality: fused well-made carries 15% and board contributes");
        Check(!ItemUsagePolicy.CanUse(DarkFogCatalog.BossEquipmentEssenceId, ItemUsage.AlchemyRecipe), "integration negative: boss equipment source cannot enter alchemy");
    }
}
