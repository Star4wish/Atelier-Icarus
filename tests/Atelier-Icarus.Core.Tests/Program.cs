using System;
using System.Collections.Generic;
using System.IO;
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
            ComponentTests, BoardTests, QualityTests, TraitTests, EquipmentTests, GearAssemblyTests, TalentTests, LootTests, WorkshopTests, IntegrationSmoke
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
        Check(CalibrationRules.DurationTicks(CalibrationTier.T1) == 180 && CalibrationRules.DurationTicks(CalibrationTier.T2) == 180 && CalibrationRules.DurationTicks(CalibrationTier.T3) == 240 && CalibrationRules.DurationTicks(CalibrationTier.T4) == 240 && CalibrationRules.DurationTicks(CalibrationTier.T5) == 300 && CalibrationRules.DurationTicks(CalibrationTier.Legend) == 360, "calibration durations T1..T5/Legend = 3/3/4/4/5/6s");
        Check(!CalibrationRules.RequiresBossEquipmentEssence(CalibrationTier.T5) && CalibrationRules.RequiresBossEquipmentEssence(CalibrationTier.Legend), "only legendary calibration requires boss equipment essence");
        var directionalTalent = new TalentState();
        Check(!DirectionalCalibrationPolicy.IsKeyUnlocked(directionalTalent) && !DirectionalCalibrationPolicy.IsKeyUnlocked(null), "TWK02 directional calibration locked by default and null-safe");
        directionalTalent.UnlockedKeys.Add(DirectionalCalibrationPolicy.RequiredKeyId);
        Check(DirectionalCalibrationPolicy.IsKeyUnlocked(directionalTalent), "TWK02 recognized only after key unlock");
        for (int tr = 0; tr < 16; tr++)
        {
            var directed = DirectionalCalibrationPolicy.Resolve(true, 2, baseDef, CalibrationTier.T4, tr, tr / 4, tr % 2);
            Check(directed.TemplateIndex == 2 && directed.Variant.TemplateIndex == 2, "TWK02 direction locks selected template despite template roll " + tr);
        }
        var dA = DirectionalCalibrationPolicy.Resolve(true, 2, baseDef, CalibrationTier.T4, 0, 0, 0);
        var dB = DirectionalCalibrationPolicy.Resolve(true, 2, baseDef, CalibrationTier.T4, 3, 1, 1);
        Check(dA.TemplateIndex == dB.TemplateIndex && dA.Rarity == GearRarity.Fine && dB.Rarity == GearRarity.Rare && dA.Mark != dB.Mark, "TWK02 leaves rarity and MK random");
        Check(DirectionalCalibrationPolicy.Resolve(false, 2, baseDef, CalibrationTier.T2, 3, 0, 1).TemplateIndex == 3, "locked TWK02 ignores selected template and keeps four-template roll");
        Check(DirectionalCalibrationPolicy.Resolve(true, -1, baseDef, CalibrationTier.T1, 2, 0, 0).TemplateIndex == 2, "unselected directional mode remains random");
        Check(DirectionalCalibrationPolicy.Resolve(true, 4, baseDef, CalibrationTier.T1, 1, 0, 0).TemplateIndex == 1, "invalid template selection safely falls back to random without out-of-range");
        Throws<ArgumentOutOfRangeException>(() => CalibrationRules.Resolve(baseDef, CalibrationTier.T1, true, 4, 0, 0, 0), "raw locked template still validates 0..3");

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
        var resetState = new TalentState { TalentPoints = 10 }; resetState.AllocateAlchemyNormal("TW04", 2); resetState.AllocateAlchemyNormal("TW05", 1); resetState.AllocateCombatNormal("combat.fire.r06.c0", 1);
        resetState.Specialization[0] = 1; resetState.UnlockedKeys.Add("TWK02"); resetState.SetGearBonuses(new Dictionary<string, int> { ["combat.fire.r06.c0"] = 2 });
        int refunded = resetState.ResetNormalTalents();
        Check(refunded == 4 && resetState.TalentPoints == 10 && resetState.NormalRanks.Count == 0 && resetState.Specialization.All(x => x == -1), "reset refunds ordinary allocations and clears specializations");
        Check(resetState.IsAlchemyKeyUnlocked("TWK02") && resetState.GearBonuses.Count == 1 && resetState.EffectiveRank("TWK02") == 1 && resetState.EffectiveRank("combat.fire.r06.c0") == 0, "reset preserves unlocked keys/gear but gear cannot activate unallocated nodes");
        Check(resetState.ResetNormalTalents() == 0 && resetState.TalentPoints == 10, "second reset refunds zero (no duplicate refund)");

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

    private static void GearAssemblyTests()
    {
        var recipes = GearAssemblyCatalog.All;
        Check(recipes.Count == 15, "assembly catalogue has 15 recipes = 5 bases x 3 stages");
        Check(recipes.Select(r => r.StableKey).Distinct().Count() == 15 && recipes.Select(r => r.OutputItemId).Distinct().Count() == 15, "assembly keys and outputs unique");
        var framed = recipes.Where(r => r.StableKey.EndsWith(".frame")).ToList();
        var cored = recipes.Where(r => r.StableKey.EndsWith(".core")).ToList();
        var finals = recipes.Where(r => r.StableKey.EndsWith(".module")).ToList();
        Check(framed.Count == 5 && cored.Count == 5 && finals.Count == 5, "five frames, five control cores, five uncalibrated module recipes");
        Check(GearCatalog.Bases.All(b => finals.Count(r => r.BaseId == b.Id) == 1 && finals.Any(r => r.OutputItemId == "gear.uncalibrated." + b.Id)), "every gear base has its final uncalibrated recipe");
        Check(framed.All(r => r.Inputs.Count == 3 && r.Inputs.All(i => i.ItemId > 1000 && i.Count > 0)) && cored.All(r => r.Inputs.Count == 3 && r.Inputs.All(i => i.ItemId > 1000 && i.Count > 0)), "intermediate recipes consume only positive vanilla item IDs");
        Check(finals.All(r => r.Inputs.Count == 3 && r.Inputs[0].ItemId == GearAssemblyCatalog.SymbolicFrame && r.Inputs[0].Count == 1 && r.Inputs[1].ItemId == GearAssemblyCatalog.SymbolicCore && r.Inputs[1].Count == 1 && r.Inputs[2].ItemId == GearAssemblyCatalog.Diamond && r.Inputs[2].Count == 2 && r.Seconds == 8), "final assembly = frame1 + core1 + diamond2 in 8s");
        Check(finals.All(r => r.Source == (r.BaseId == "photon_lance" ? "v0.4-exact" : "project-completion-derived")), "main cannon marked v0.4-exact, remaining four marked completion-derived");
        var mainFrame = recipes.Single(r => r.StableKey == "assembly.photon_lance.frame");
        var mainCore = recipes.Single(r => r.StableKey == "assembly.photon_lance.core");
        Check(mainFrame.Inputs.Select(i => i.ItemId + "x" + i.Count).SequenceEqual(new[] { "1101x20", "1104x10", "1105x5" }) && mainFrame.Seconds == 4, "main cannon frame exact: iron20 copper10 high-purity-silicon5, 4s");
        Check(mainCore.Inputs.Select(i => i.ItemId + "x" + i.Count).SequenceEqual(new[] { "1301x10", "1303x2", "1106x5" }) && mainCore.Seconds == 6, "weapon control core exact: circuit-board10 processor2 titanium5, 6s");
        Check(framed.Concat(cored).All(r => r.Source == (r.BaseId == "photon_lance" ? "v0.4-exact" : "project-completion")), "source labels distinguish documented vs completed tuning");
        Check(framed.All(r => r.OutputItemId == "component." + r.BaseId + ".frame") && cored.All(r => r.OutputItemId == "component." + r.BaseId + ".core"), "intermediate output ids are consistent with final symbolic inputs");
        Check(recipes.All(r => r.NameZh.Length > 0 && r.NameEn.Length > 0 && r.Seconds >= 4 && r.Seconds <= 8), "all recipes have bilingual names and sane times");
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
        // v1.2 native talent technology policy: base is capped by MaxLevel, temporary gear may raise effective beyond it.
        Check(TalentTechPolicy.ManualItemCostPerLevel() == 1, "v1.2: one talent-point item per ordinary manual research level");
        Check(TalentTechPolicy.ItemsForLevelTransition(1, 5) == 6 && TalentTechPolicy.ItemsForLevelTransition(1, 50) == 69, "v1.2 level item grants: 1->5 = 6 items, 1->50 = 69 items (plus initial 1 = 70)");
        Check(TalentTechPolicy.ItemsForLevelTransition(5, 5) == 0 && TalentTechPolicy.ItemsForLevelTransition(5, 4) == 0 && TalentTechPolicy.ItemsForLevelTransition(5, 10) == 7, "v1.2 level item grants are idempotent/non-revoking and reward each crossed 5-multiple (5->10 = 4 normal + 1 base at 10 + 2 bonus = 7)");
        Func<string, int> gLevel = id => id == "TS01" ? 2 : id == "TS03" ? 1 : id == "TW04" ? 2 : id == "TW05" ? 1 : id == "TA05" ? 2 : id == "TAK01" ? 1 : 0;
        Func<string, bool> gKey = id => id == "TAK01";
        Check(NativeTalentGate.Check("TK01", "alchemy", 0, 0, true, 0, -1, gLevel, gKey).StartsWith("ok=alchemy-key"), "v1.2 gate: alchemy key accepts exact rank thresholds");
        Check(NativeTalentGate.Check("TWK02", "alchemy", 0, 0, true, 0, -1, gLevel, gKey).StartsWith("ok=alchemy-key"), "v1.2 gate: TWK02 requires TW04>=2 & TW05>=1");
        Check(NativeTalentGate.Check("TWK02", "alchemy", 0, 0, true, 0, -1, id => id == "TW04" ? 1 : 1, gKey).StartsWith("locked=alchemy-rank;need=TW04>=2"), "v1.2 gate: TWK02 rejects rank1 TW04");
        Check(NativeTalentGate.Check("TAK02", "alchemy", 0, 0, true, 0, -1, gLevel, id => false).StartsWith("locked=key-prerequisite;need=TAK01"), "v1.2 gate: TAK02 requires unlocked TAK01");
        Check(NativeTalentGate.Check("combat.fire.r05", "fire", 5, 1, true, 3, -1, gLevel, gKey).StartsWith("locked=tree-points;need=4;spent=3"), "v1.2 gate: row5 key rejects only 3 spent normal levels");
        Check(NativeTalentGate.Check("combat.fire.r05", "fire", 5, 1, true, 4, -1, gLevel, gKey).StartsWith("ok=combat-row-gate"), "v1.2 gate: row5 key accepts 4 spent normal levels");
        Check(NativeTalentGate.Check("CK-fire-15-0", "fire", 15, 0, true, 14, -1, gLevel, gKey).StartsWith("ok=combat-key-specialization"), "v1.2 gate: row15 key selects first unselected branch at spent14");
        Check(NativeTalentGate.Check("combat.fire.r16.c1", "fire", 16, 1, true, 15, -1, gLevel, gKey).StartsWith("locked=branch-not-specialized"), "v1.2 gate: rows >15 reject before specialization");
        Check(NativeTalentGate.Check("CK-fire-20-1", "fire", 20, 2, true, 19, 0, gLevel, gKey).StartsWith("locked=other-branch-selected"), "v1.2 gate: row20 other branch locked after specialization");
        Check(NativeTalentGate.Check("CK-fire-25-1", "fire", 25, 2, true, 24, 2, gLevel, gKey).StartsWith("ok=combat-row-gate"), "v1.2 gate: matching specialized branch row25 accepts spent24");
        var nativeAlchemy = AlchemyTalentRanks.FromNativeProgress(id => id == "TW05" ? 2 : id == "TS01" ? 5 : 0, id => id == "TWK02");
        Check(nativeAlchemy.TW05 == 2 && nativeAlchemy.TS01 == 5 && nativeAlchemy.TWK02 == 1 && nativeAlchemy.TW04 == 0, "v1.2 native progress adapter maps ordinary completed levels and effective key flags without legacy wallet");
        Check(WorkshopTalentPolicy.ManagedBufferStackCap(64, 0) == 64 && WorkshopTalentPolicy.ManagedBufferStackCap(64, 5) == 104, "v1.2 TW03: managed buffer stack cap adds +8 per native rank (base64: rank0=64, rank5=104; at old cap3=88)");
        int bp = 0, extra = 0; for (int i = 0; i < 9; i++) WorkshopTalentPolicy.ApplyBatchCompletion(ref bp, 1, true, out extra); Check(bp == 9 && extra == 0, "v1.2 TW04: rank1 auto completions 1..9 accumulate 9 points with no extra output yet");
        WorkshopTalentPolicy.ApplyBatchCompletion(ref bp, 1, true, out extra); Check(bp == 0 && extra == 1, "v1.2 TW04: rank1 tenth automatic completion requests one extra output and deducts 10 points");
        bp = 9; WorkshopTalentPolicy.ApplyBatchCompletion(ref bp, 2, true, out extra); Check(bp == 1 && extra == 1, "v1.2 TW04: rank2 at progress9 -> 11 requests one extra, keeps 1");
        WorkshopTalentPolicy.ApplyBatchCompletion(ref bp, 5, false, out extra); Check(bp == 1 && extra == 0, "v1.2 TW04: manual completion neither adds nor clears automatic batch progress");
        bp = 9; WorkshopTalentPolicy.ApplyBatchCompletion(ref bp, 15, true, out extra); Check(bp == 4 && extra == 2, "v1.2 TW04: outstanding accumulated rank points may pay multiple extras in one automatic completion (9+15 -> +2, remainder4; ranks capped externally)");
        Check(WorkshopTalentPolicy.AutoCycleTicks(100, 0, 40) == 100 && WorkshopTalentPolicy.AutoCycleTicks(100, 1, 40) == 96 && WorkshopTalentPolicy.AutoCycleTicks(100, 5, 40) == 80, "v1.2 TW01: automatic cycle time reduces 4%/rank then floors; example minPct40 gives 100->96..80 at ranks0/1/5");
        Check(WorkshopTalentPolicy.AutoCycleTicks(7, 3, 40) == 6 && WorkshopTalentPolicy.AutoCycleTicks(1000, 99, 60) == 600, "v1.2 TW01: fractional result floors (7*88%=6) and configured minimum percentage clamps high ranks (min60 ->60%)");
        Check(WorkshopTalentPolicy.AutoPower(100, 0, 40) == 100 && WorkshopTalentPolicy.AutoPower(100, 1, 40) == 95 && WorkshopTalentPolicy.AutoPower(100, 5, 40) == 75, "v1.2 TW02: automatic power reduces 5%/rank then floors; example minPct40 gives 100->95..75 at ranks0/1/5");
        Check(WorkshopTalentPolicy.AutoPower(39, 2, 40) == 35 && WorkshopTalentPolicy.AutoPower(1000, 99, 50) == 500, "v1.2 TW02: fractional result floors (39*90%=35) and configured minimum percentage clamps high ranks (min50 ->50%)");
        Check(WorkshopTalentPolicy.AutoCycleTicks(1000, 99) == 250 && WorkshopTalentPolicy.AutoPower(1000, 99) == 250 && WorkshopTalentPolicy.AutoCycleTicks(1000, 5) == 800 && WorkshopTalentPolicy.AutoPower(1000, 5) == 750, "v1.2 final TW01/TW02 config: MinTimePct=25%, MinPowerPct=25%, clamp percent then floor; base1000 rank5 gives800/750, high rank floors at250");
        Check(WorkshopTalentPolicy.AutoCycleTicks(1, 99) == 1 && WorkshopTalentPolicy.AutoPower(1, 99) == 1 && WorkshopTalentPolicy.AutoCycleTicks(0, 99) == 0 && WorkshopTalentPolicy.AutoPower(0, 99) == 0, "v1.2 final TW01/TW02: positive time/power always at least1 tick/1 kW even after clamp+floor; zero base stays0");
        int attempts = 0; var blocked = WorkshopTalentPolicy.ApplyBatchCompletionTransactional(9, 5, true, () => { attempts++; return false; });
        Check(blocked.Progress == 14 && blocked.GrantedExtraOutputs == 0 && blocked.HasUngrantedThreshold && attempts == 1, "v1.2 TW04 transactional: full output grants nothing, deducts no points, retains pending threshold14 for retry");
        attempts = 0; var partial = WorkshopTalentPolicy.ApplyBatchCompletionTransactional(19, 15, true, () => { attempts++; return attempts <= 2; });
        Check(partial.Progress == 14 && partial.GrantedExtraOutputs == 2 && partial.HasUngrantedThreshold && attempts == 3, "v1.2 TW04 transactional: space for only 2 extras grants2 and deducts20, retaining 14 pending points");
        var retry = WorkshopTalentPolicy.ApplyBatchCompletionTransactional(partial.Progress, 0, true, () => true);
        Check(retry.Progress == 4 && retry.GrantedExtraOutputs == 1 && !retry.HasUngrantedThreshold, "v1.2 TW04 transactional: retry grants the retained pending extra once without duplicate points");
        attempts = 0; var manualTx = WorkshopTalentPolicy.ApplyBatchCompletionTransactional(9, 5, false, () => { attempts++; return true; });
        Check(manualTx.Progress == 9 && manualTx.GrantedExtraOutputs == 0 && !manualTx.HasUngrantedThreshold && attempts == 0, "v1.2 TW04 transactional: manual completion leaves pending progress unchanged at9 and never calls output allocator");
        var buildingA = new WorkshopBatchProgressState(9); var buildingB = new WorkshopBatchProgressState();
        var taskA = buildingA.OnAutomaticCompletion(2, () => true);
        var taskB = buildingB.OnManualCompletion();
        Check(taskA.GrantedExtraOutputs == 1 && buildingA.ExportedProgress == 1 && taskB.GrantedExtraOutputs == 0 && buildingB.ExportedProgress == 0, "v1.2 TW04 per-building state: building A progress9+rank2 grants1 keeps1; independent building B manual stays0");
        var restoredA = new WorkshopBatchProgressState(buildingA.ExportedProgress);
        for (int i = 0; i < 4; i++) restoredA.OnAutomaticCompletion(2, () => true);
        var finalA = restoredA.OnAutomaticCompletion(2, () => true);
        Check(buildingA.ExportedProgress == 1 && restoredA.ExportedProgress == 1 && finalA.GrantedExtraOutputs == 1, "v1.2 TW04 per-building persistence DTO: restore A progress1 then five more rank2 completions -> 1,3,5,7,9,11 grants1 back to1; original snapshot untouched");
        Check(NativeTalentEffectiveRanks.CombatNormal(5, 5, 2) == 7 && NativeTalentEffectiveRanks.CombatNormal(1, 5, 2) == 3, "v1.2 effective rank: combat base5+gear2 -> 7 (temporary over MaxLevel), base1+gear2 -> 3");
        Check(NativeTalentEffectiveRanks.CombatNormal(5, 5, 5) == 8 && NativeTalentEffectiveRanks.CombatNormal(5, 5, -4) == 5 && NativeTalentEffectiveRanks.CombatNormal(9, 5, 3) == 8, "v1.2 effective rank: gear total clamps +3 (base5 -> max8), negative ignored, native base clamped to MaxLevel before gear");
        Check(NativeTalentEffectiveRanks.CombatNormal(0, 5, 3) == 0 && NativeTalentEffectiveRanks.OrdinaryWithoutGear(5, 5) == 5 && NativeTalentEffectiveRanks.OrdinaryWithoutGear(99, 5) == 5, "v1.2 effective rank: unstudied combat node cannot be activated by gear; alchemy/no-gear ordinary ignores equipment and clamps to MaxLevel");
        Check(NativeTalentEffectiveRanks.Key(true) == 1 && NativeTalentEffectiveRanks.Key(false) == 0, "v1.2 effective rank: key nodes binary effective unlock, never numeric gear bonus");
        const string gearProbe = "combat.fire.r06.c0"; var loadout = new EquipLoadout(); var probes = GearCatalog.Variants.Where(v => v.Bonuses.Any(b => b.NodeId == gearProbe)).GroupBy(v => v.Slot).Select(g => g.First()).ToList();
        foreach (var pv in probes) loadout.Equip(pv);
        var gearSums = loadout.ComputeNodeBonuses(); int rawGear; gearSums.TryGetValue(gearProbe, out rawGear);
        int expectedEffective = rawGear > 0 ? 1 + Math.Min(3, rawGear) : 1;
        var nativeMap = new Dictionary<string, int> { [gearProbe] = 1, ["combat.fire.r02.common"] = 0, ["combat.survival.r05.common"] = 5 }; var combatTable = NativeTalentEffectiveRanks.BuildCombatNormalTable(nativeMap.Keys, id => nativeMap[id], gearSums);
        Check(probes.Count > 0 && rawGear > 0 && combatTable[gearProbe] == expectedEffective && combatTable["combat.fire.r02.common"] == 0 && combatTable["combat.survival.r05.common"] == 5, "v1.2 effective table: real GearCatalog probe has positive bonus; cap per-node applies only to studied combat normal; unstudied remains0");
        var stripped = new EquipLoadout(); var strippedSums = stripped.ComputeNodeBonuses();
        Check(NativeTalentEffectiveRanks.ForCombatNode(gearProbe, 5, gearSums) == 5 + Math.Min(3, rawGear) && NativeTalentEffectiveRanks.ForCombatNode(gearProbe, 5, strippedSums) == 5, "v1.2 effective table: equip bonus raises studied base5, empty loadout restores base5 without changing base");
        Check(TalentExperienceLedger.TotalExperienceForLevel(1) == 0 && TalentExperienceLedger.TotalExperienceForLevel(2) == 100 && TalentExperienceLedger.TotalExperienceForLevel(3) == 235, "v1.3 XP curve migrated from Dot: L1=0,L2=100,L3=235");
        Check(TalentExperienceLedger.LevelForExperience(0) == 1 && TalentExperienceLedger.LevelForExperience(99) == 1 && TalentExperienceLedger.LevelForExperience(100) == 2 && TalentExperienceLedger.LevelForExperience(234) == 2 && TalentExperienceLedger.LevelForExperience(235) == 3, "v1.3 XP levels: thresholds100/235 advance exactly one level");
        int xpCap = TalentExperienceLedger.TotalExperienceForLevel(50);
        Check(xpCap > 0 && TalentExperienceLedger.LevelForExperience(xpCap) == 50 && TalentExperienceLedger.LevelForExperience(xpCap + 999999) == 50 && TalentExperienceLedger.AddExperienceClamped(xpCap - 5, 100) == xpCap, "v1.3 XP capped at level50 total; overflow awards clamp without overflow");
        var vb = VoucherTransitionCatalog.All;
        Check(vb.Count == 28 && vb.Select(r => r.OutputItemId).Distinct(StringComparer.Ordinal).Count() == 28 && vb.Select(r => r.StableKey).Distinct(StringComparer.Ordinal).Count() == 28, "B transitional voucher catalog: 28 recipes, 28 unique stable keys and 28 distinct voucher outputs");
        Check(vb.All(r => r.Inputs.Count > 0 && r.Inputs.All(i => (i.VanillaItemId == 0 || (i.VanillaItemId >= 1101 && i.VanillaItemId <= 1402)) && (i.VanillaItemId == 0) == !string.IsNullOrEmpty(i.LocalItemKey) && i.Count > 0) && r.Seconds > 0), "B transitional voucher catalog: every recipe has positive provisional native-material or local-key inputs and seconds");
        Check(vb.Count(r => r.RequiresQualityCap999Tech) == 9 && vb.Count(r => r.ResearchUnlockConsumesRareVariant) == 1 && vb.Single(r => r.ResearchUnlockConsumesRareVariant).OutputItemId == "key.alch.calibration_prism" && vb.Single(r => r.RequiresFixedEliteFogCores).OutputItemId == "key.alch.fusion_codex", "B transitional voucher catalog: all 9 crowns require quality-cap999 tech; prism uses rare-variant research material (not a persisted recipe gate)");
        var codexCore = vb.Single(r => r.OutputItemId == "key.alch.fusion_codex");
        Check(codexCore.Inputs.Any(i => i.LocalItemKey == "carrier.elite.echo" && i.Count == 1) && codexCore.Inputs.Any(i => i.LocalItemKey == "carrier.elite.crystal" && i.Count == 1), "B transitional fusion codex uses existing self-made elite carriers: carrier.elite.echo(T3) and carrier.elite.crystal(T2), no new items or icons required");
        Check(AlchemyQualityCapPolicy.Resolve(false) == 100 && AlchemyQualityCapPolicy.Resolve(true) == 999 && AlchemyQualityCapPolicy.Clamp(999, false) == 100 && AlchemyQualityCapPolicy.Clamp(999, true) == 999 && AlchemyQualityCapPolicy.Clamp(1234, true) == 999 && AlchemyQualityCapPolicy.Clamp(-5, true) == 0, "v1.3 alchemy quality cap: 100 before quality-cap tech, 999 after; calculated quality clamps to active cap");
        bool capGate = false; try { AlchemyQualityCapPolicy.RequireQualityCap999(false, "crown-craft"); } catch (InvalidOperationException) { capGate = true; }
        Check(capGate && vb.Where(r => r.RequiresQualityCap999Tech).All(r => r.OutputItemId.StartsWith("key.combat.", StringComparison.Ordinal) && r.OutputItemId.EndsWith(".crown", StringComparison.Ordinal)), "v1.3 quality-cap999 gate rejects locked crown action; all 9 marked crown recipes are combat crown vouchers, not stack or proliferator points");
        bool capUnlockedAllowed = true; try { AlchemyQualityCapPolicy.RequireQualityCap999(true, "crown-craft"); } catch (Exception) { capUnlockedAllowed = false; }
        Check(AlchemyQualityCapPolicy.BaseCap == 100 && AlchemyQualityCapPolicy.UnlockedCap == 999 && capUnlockedAllowed && AlchemyQualityCapPolicy.Clamp(180, false) == 100 && AlchemyQualityCapPolicy.Clamp(180, true) == 180 && AlchemyQualityCapPolicy.Clamp(1000, true) == 999, "v1.4 quality-cap999 tech policy: 100 before completion, 999 after; gate allows completed action and clamps 180/1000 correctly");
        var capProbeBoard = new BoardAnalysis { Filled = new int[6], HintMatches = new int[6], LinkEdges = new int[6], FilledTotal = 0, FullRows = 0, FullCols = 0, UsableCells = 25 };
        int qLocked = QualityEngine.Evaluate(new QualityRequest { Materials = new List<MaterialPortion> { new MaterialPortion(180) }, Board = capProbeBoard, QualityCap = 100 }).QOut;
        int qUnlocked = QualityEngine.Evaluate(new QualityRequest { Materials = new List<MaterialPortion> { new MaterialPortion(180) }, Board = capProbeBoard, QualityCap = AlchemyQualityCapPolicy.Resolve(true) }).QOut;
        Check(qLocked == 100 && qUnlocked == 180, "v1.4 quality engine probe: material180 clamps to 100 under base cap and stays 180 under resolved 999 cap");
        var prismSpec = vb.Single(r => r.OutputItemId == "key.alch.calibration_prism");
        Check(prismSpec.ResearchUnlockConsumesRareVariant && prismSpec.UnlockTechStableKey == CalibrationPrismResearchPolicy.TechStableKey && prismSpec.ResearchCostItemStableKey == CalibrationPrismResearchPolicy.CostItemStableKey && CalibrationPrismResearchPolicy.PrismRecipeStableKey == prismSpec.StableKey && CalibrationPrismResearchPolicy.PrismOutputItemKey == prismSpec.OutputItemId, "v1.4 calibration prism research gate: prism recipe is bound to the research tech and its rare-variant cost item, no other recipe carries that gate");
        GearVariant prismCostVariant;
        bool prismCostVariantOk = GearCatalog.TryGet(CalibrationPrismResearchPolicy.CostItemStableKey, out prismCostVariant) && prismCostVariant.Rarity == GearRarity.Rare && prismCostVariant.Mark == CalibrationPrismResearchPolicy.CostMark && prismCostVariant.TemplateIndex == CalibrationPrismResearchPolicy.CostTemplate && prismCostVariant.Base.Id == CalibrationPrismResearchPolicy.CostBaseId && CalibrationPrismResearchPolicy.IsExpectedCostItem(CalibrationPrismResearchPolicy.CostItemStableKey) && !CalibrationPrismResearchPolicy.IsExpectedCostItem("gear.photon_lance.mk1.fine.tpl0");
        Check(prismCostVariantOk && CalibrationPrismResearchPolicy.ResearchCostCount(CalibrationPrismResearchPolicy.HashNeeded, CalibrationPrismResearchPolicy.CostItemPoints) == CalibrationPrismResearchPolicy.ResearchCostItemCount && CalibrationPrismResearchPolicy.ResearchCostItemCount == 1 && CalibrationPrismResearchPolicy.PreferredTechId == 9220 && CalibrationPrismResearchPolicy.MaxLevel == 1, "v1.4 prism research cost: real Rare variant gear.photon_lance.mk1.rare.tpl0 resolves; 120 hash * 30 points / 3600 = exactly 1 real item; tech id 9220 max1");
        Check(CalibrationPrismResearchPolicy.RecipeLockedUntilResearch(false) && !CalibrationPrismResearchPolicy.RecipeLockedUntilResearch(true) && vb.Where(r => r.ResearchUnlockConsumesRareVariant).All(r => r.UnlockTechStableKey == CalibrationPrismResearchPolicy.TechStableKey && r.ResearchCostItemStableKey == CalibrationPrismResearchPolicy.CostItemStableKey), "v1.4 prism research gate: recipe locked before research completion and unlocked afterwards via native TechState only; exactly one flagged recipe");
        bool rejectsNonCombat = false; try { NativeTalentEffectiveRanks.ForCombatNode("TW04", 5, gearSums); } catch (ArgumentException) { rejectsNonCombat = true; }
        Check(rejectsNonCombat, "v1.2 effective table: non-combat-normal node rejected so alchemy/key can never receive combat gear bonuses");
        var ledger = new WorkshopBatchLedger(); var la = ledger.OnAutomaticCompletion("building-A", 12, () => true); ledger.OnManualCompletion("building-B");
        var snap = ledger.ExportSnapshot(); var reloadedLedger = WorkshopBatchLedger.FromSnapshot(snap); var lb = reloadedLedger.OnAutomaticCompletion("building-B", 9, () => true);
        Check(la.GrantedExtraOutputs == 1 && la.Progress == 2 && snap["building-A"] == 2 && snap["building-B"] == 0 && lb.Progress == 9 && lb.GrantedExtraOutputs == 0 && reloadedLedger.ExportSnapshot()["building-A"] == 2, "v1.2 TW04 ledger: A rank12 grants1+rem2, B manual0 isolated; export/reload preserves2/0, B gains9 without affecting A");
        bool invalidKey = false; try { ledger.GetOrCreate("  "); } catch (ArgumentException) { invalidKey = true; }
        Check(invalidKey && ledger.Remove("building-B") && !ledger.ExportSnapshot().ContainsKey("building-B"), "v1.2 TW04 ledger: blank building key rejected and removed building has no exported progress");
        var cm = NativeCombatModifiers.Evaluate(new Dictionary<string, int> {
            ["combat.fire.r01.common"] = 8, ["combat.fire.r02.common"] = 5, ["combat.fire.r03.common"] = 3, ["combat.fire.r04.common"] = 2,
            ["combat.survival.r01.common"] = 4, ["combat.survival.r02.common"] = 5, ["combat.survival.r03.common"] = 2, ["combat.survival.r04.common"] = 6,
            ["combat.mobility.r01.common"] = 8, ["combat.mobility.r02.common"] = 4, ["combat.mobility.r03.common"] = 3, ["combat.mobility.r04.common"] = 8,
            ["combat.fire.r01.c0"] = 99, ["TW05"] = 5 });
        Check(cm.WeaponDamagePct == 32 && cm.WeaponEnergyCostPct == -25 && cm.WeaponFireRatePct == 9 && cm.WeaponRangePct == 10, "v1.2 common combat modifiers: fire damage/cost/rate/range use effective rank incl gear override (e.g effective8*4=32)");
        Check(cm.MaxHpPct == 20 && cm.ShieldCapacityPct == 30 && cm.ShieldRechargePct == 12 && cm.DamageTakenPct == -12 && cm.WalkSpeedPct == 32 && cm.FlightSpeedPct == 16 && cm.WarpSpeedPct == 9 && cm.MoveEnergyCostPct == -40, "v1.2 common combat modifiers: survival/mobility totals exact; non-common/key/alchemy ids ignored");
        var cmEmpty = NativeCombatModifiers.Evaluate(null);
        Check(NativeCombatModifiers.PerRankEffects.Count == 12 && cmEmpty.WeaponDamagePct == 0 && cmEmpty.MoveEnergyCostPct == 0, "v1.2 common combat modifiers: exactly 12 mapped terms and null effective ranks produce zero modifiers");
        Check(TalentTechPolicy.EffectiveCombatNormalRank(5, 5, 2) == 7, "v1.2: cap5 node with gear+2 has effective rank7 while equipped");
        Check(TalentTechPolicy.EffectiveCombatNormalRank(5, 5, 0) == 5, "v1.2: removing gear returns effective rank to base5");
        Check(TalentTechPolicy.EffectiveCombatNormalRank(3, 5, 9) == 6 && TalentTechPolicy.EffectiveCombatNormalRank(3, 5, -2) == 3, "v1.2: gear contribution clamps to +0..+3 independently of base");
        Check(TalentTechPolicy.EffectiveCombatNormalRank(0, 5, 3) == 0, "v1.2: gear cannot activate unresearched native technology");
        Check(TalentTechPolicy.EffectiveCombatNormalRank(9, 5, 0) == 5, "v1.2: base research beyond MaxLevel is clamped before temporary bonus");
        Check(TalentTechPolicy.EffectiveAlchemyNormalRank(5, 5) == 5 && TalentTechPolicy.EffectiveAlchemyNormalRank(0, 5) == 0, "v1.2: alchemy ordinary ranks use native base only and ignore gear");
    }

    private static void WorkshopTests()
    {
        int rem;
        var inv = new AlchemyInventory();
        int added = inv.Add(new AlchemyStack("item.a", 30, 50, new[] { "quality" }), 100, out rem);
        Check(added == 30 && rem == 0 && inv.StackKinds == 1 && inv.GetCount("item.a", 50, new[] { "quality" }) == 30, "v1.7 workshop inventory: first stack added");
        added = inv.Add(new AlchemyStack("item.a", 20, 50, new[] { "quality" }), 100, out rem);
        Check(added == 20 && inv.StackKinds == 1 && inv.GetCount("item.a", 50, new[] { "quality" }) == 50, "v1.7 workshop inventory: same item+quality+trait set merges");
        added = inv.Add(new AlchemyStack("item.a", 5, 51, new[] { "quality" }), 100, out rem);
        Check(added == 5 && inv.StackKinds == 2, "v1.7 workshop inventory: different quality stays a separate stack");
        added = inv.Add(new AlchemyStack("item.a", 5, 50, new[] { "quality-plus", "quality" }), 100, out rem);
        Check(added == 5 && inv.StackKinds == 3 && inv.GetCount("item.a", 50, new[] { "quality", "quality-plus" }) == 5, "v1.7 workshop inventory: different trait set separate; trait order canonical");
        added = inv.Add(new AlchemyStack("item.a", 60, 50, new[] { "quality" }), 100, out rem);
        Check(added == 50 && rem == 10 && inv.GetCount("item.a", 50, new[] { "quality" }) == 100, "v1.7 workshop inventory: per-key cap merges 50 and returns remainder 10");
        var capInv = new AlchemyInventory();
        capInv.Add(new AlchemyStack("item.b", 10, 80, new string[0]), 18, out rem);
        capInv.Add(new AlchemyStack("item.b", 12, 80, new string[0]), 18, out rem);
        Check(capInv.GetCount("item.b", 80, new string[0]) == 18 && rem == 4, "v1.7 workshop inventory: TW03-style cap 18 yields 18 with remainder 4");
        Check(!inv.TryConsume("item.a", 50, new[] { "quality" }, 101) && inv.GetCount("item.a", 50, new[] { "quality" }) == 100, "v1.7 workshop inventory: failed consume leaves count untouched");
        bool consumed = inv.TryConsume("item.a", 50, new[] { "quality" }, 40) && inv.GetCount("item.a", 50, new[] { "quality" }) == 60;
        Check(consumed, "v1.7 workshop inventory: consume only the exact item+quality+trait identity");

        Func<AlchemyInventory> newEngineInventory = () =>
        {
            var i = new AlchemyInventory(); int r;
            i.Add(new AlchemyStack("carrier.elite.echo", 5, 80, new[] { "mist_echo" }), 100, out r);
            i.Add(new AlchemyStack("carrier.elite.crystal", 3, 70, new[] { "mist_crystal" }), 100, out r);
            i.Add(new AlchemyStack("mat.boss.essence", 4, 60, new string[0]), 100, out r);
            return i;
        };
        Func<AlchemySynthesisRequest> buildReq = () => new AlchemySynthesisRequest
        {
            RecipeKey = "test.recipe",
            ProductItemId = "workshop.test.product",
            Panel = PanelTemplate.Standard(3),
            Materials = new List<AlchemyMaterialUse>
            {
                new AlchemyMaterialUse { Id = "m0", ItemId = "carrier.elite.echo", Quality = 80, Traits = new List<string> { "mist_echo" } },
                new AlchemyMaterialUse { Id = "m1", ItemId = "carrier.elite.crystal", Quality = 70, Traits = new List<string> { "mist_crystal" } },
                new AlchemyMaterialUse { Id = "m2", ItemId = "mat.boss.essence", Quality = 60, Traits = new List<string>() },
            },
            Placements = new List<AlchemyPlacement>
            {
                new AlchemyPlacement { MaterialId = "m0", PieceCode = "5200000000", Row = 0, Col = 0 },
                new AlchemyPlacement { MaterialId = "m0", PieceCode = "5200000000", Row = 0, Col = 1 },
                new AlchemyPlacement { MaterialId = "m1", PieceCode = "1100000000", Row = 1, Col = 0 },
            },
            BaseStackCap = 100, QualityCap = 100, Talents = new AlchemyTalentRanks(),
        };
        var engineInv = newEngineInventory();
        var res = AlchemyWorkshopEngine.Execute(engineInv, buildReq());
        var refBoard = new SynthesisBoard(PanelTemplate.Standard(3));
        refBoard.Place("p0", ComponentPiece.Parse("5200000000"), 0, false, 0, 0);
        refBoard.Place("p1", ComponentPiece.Parse("5200000000"), 0, false, 0, 1);
        refBoard.Place("p2", ComponentPiece.Parse("1100000000"), 0, false, 1, 0);
        var refRes = TraitResolver.Resolve(new[] { "mist_echo", "mist_crystal" }, 3, 1);
        var refQe = QualityEngine.Evaluate(new QualityRequest
        {
            Materials = new List<MaterialPortion> { new MaterialPortion(80, 2), new MaterialPortion(70, 1) }, Board = refBoard.Analyze(),
            Talents = new AlchemyTalentRanks(), FinalTraits = refRes.FinalTraits, FusionCount = refRes.FusionCount, CatalystActive = false, CatalystTableBonus = 0,
            DarkFogIngredientUsed = true, QualityCap = 100, Tuning = QualityTuning.Default,
        });
        Check(res.Success && res.Quality == refQe.QOut && res.OutputCount == 1 + refQe.ExtraOutputTotal && res.ExtraOutputs == refQe.ExtraOutputTotal && res.FusionCount == 0
            && res.FinalTraits.SequenceEqual(new[] { "mist_crystal", "mist_echo" }), "v1.7 workshop engine: deterministic manual synthesis matches independent QualityEngine (placed materials quality/traits, fog ingredient flag, extra outputs)");
        Check(engineInv.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }) == 3 && engineInv.GetCount("carrier.elite.crystal", 70, new[] { "mist_crystal" }) == 2
            && engineInv.GetCount("mat.boss.essence", 60, new string[0]) == 4 && engineInv.GetCount("workshop.test.product", res.Quality, res.FinalTraits) == res.OutputCount,
            "v1.7 workshop engine: consumes 2+1 placed pieces across identities, unused material untouched, product enters self-managed inventory");
        var res2 = AlchemyWorkshopEngine.Execute(engineInv, buildReq());
        Check(res2.Success && res2.Quality == res.Quality && res2.FinalTraits.SequenceEqual(res.FinalTraits)
            && engineInv.GetCount("workshop.test.product", res.Quality, res.FinalTraits) == 2 * res.OutputCount
            && engineInv.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }) == 1 && engineInv.GetCount("carrier.elite.crystal", 70, new[] { "mist_crystal" }) == 1,
            "v1.7 workshop engine: repeated identical craft merges product by item+quality+trait set and consumes second batch");
        var resFail = AlchemyWorkshopEngine.Execute(engineInv, buildReq());
        Check(!resFail.Success && resFail.Error.StartsWith("insufficient_inventory", StringComparison.Ordinal) && engineInv.GetCount("workshop.test.product", res.Quality, res.FinalTraits) == 2 * res.OutputCount && engineInv.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }) == 1,
            "v1.7 workshop engine: insufficient inventory fails transactionally and leaves product/material counts unchanged");

        var inv0 = newEngineInventory(); var inv1 = newEngineInventory();
        var reqTw0 = buildReq(); reqTw0.QualityCap = 999; reqTw0.Talents = new AlchemyTalentRanks();
        var reqTw1 = buildReq(); reqTw1.QualityCap = 999; reqTw1.Talents = new AlchemyTalentRanks { TW05 = 1 };
        var rTw0 = AlchemyWorkshopEngine.Execute(inv0, reqTw0); var rTw1 = AlchemyWorkshopEngine.Execute(inv1, reqTw1);
        Check(rTw0.Success && rTw1.Success && rTw1.Quality == rTw0.Quality + 2 && rTw0.Quality < 999, "v1.7 workshop engine: TW05 effective rank1 adds +2 quality before cap (same request, cap999)");

        Func<AlchemyInventory> newTraitInv = () =>
        {
            var i = new AlchemyInventory(); int r; var traits = new[] { "quality", "quality-plus-plus", "mist_glow", "mist_crystal" };
            foreach (var t in traits) i.Add(new AlchemyStack("mat.t4", 1, 60, new[] { t }), 100, out r);
            return i;
        };
        Func<AlchemyTalentRanks, AlchemySynthesisRequest> traitReq = talents => new AlchemySynthesisRequest
        {
            RecipeKey = "test.traits", ProductItemId = "workshop.test.traitproduct", Panel = PanelTemplate.Standard(3),
            Materials = new[] { "quality", "quality-plus-plus", "mist_glow", "mist_crystal" }.Select((t, idx) => new AlchemyMaterialUse { Id = "t" + idx, ItemId = "mat.t4", Quality = 60, Traits = new List<string> { t } }).ToList(),
            Placements = new List<AlchemyPlacement>
            {
                new AlchemyPlacement { MaterialId = "t0", PieceCode = "1100000000", Row = 0, Col = 0 },
                new AlchemyPlacement { MaterialId = "t1", PieceCode = "1100000000", Row = 0, Col = 1 },
                new AlchemyPlacement { MaterialId = "t2", PieceCode = "1100000000", Row = 1, Col = 0 },
                new AlchemyPlacement { MaterialId = "t3", PieceCode = "1100000000", Row = 1, Col = 1 },
            },
            BaseStackCap = 100, QualityCap = 999, Talents = talents,
        };
        var tr3 = AlchemyWorkshopEngine.Execute(newTraitInv(), traitReq(new AlchemyTalentRanks()));
        var tr4 = AlchemyWorkshopEngine.Execute(newTraitInv(), traitReq(new AlchemyTalentRanks { TAK01 = 1 }));
        Check(tr3.Success && tr3.TraitSelectionTruncated && tr3.FinalTraits.Count == 3 && tr4.Success && !tr4.TraitSelectionTruncated && tr4.FinalTraits.Count == 4,
            "v1.7 workshop engine: trait distinction cap defaults to 3 (truncation flagged) and TAK01 raises it to 4");

        var tkReqLocked = traitReq(new AlchemyTalentRanks());
        tkReqLocked.PlanOps = new List<AlchemyPlanOp> { new AlchemyPlanOp { Kind = AlchemyPlanOpKind.ElementTuning, PlacementIndex = 0, Element = ElementCode.Fire } };
        var tkLocked = AlchemyWorkshopEngine.Execute(newTraitInv(), tkReqLocked);
        var tkReqOpen = traitReq(new AlchemyTalentRanks { TK01 = 1 });
        tkReqOpen.PlanOps = new List<AlchemyPlanOp> { new AlchemyPlanOp { Kind = AlchemyPlanOpKind.ElementTuning, PlacementIndex = 0, Element = ElementCode.Fire } };
        var tkOpen = AlchemyWorkshopEngine.Execute(newTraitInv(), tkReqOpen);
        var morphLocked = traitReq(new AlchemyTalentRanks());
        morphLocked.PlanOps = new List<AlchemyPlanOp> { new AlchemyPlanOp { Kind = AlchemyPlanOpKind.LinkMorph, PlacementIndex = 0 } };
        var morphLockedRes = AlchemyWorkshopEngine.Execute(newTraitInv(), morphLocked);
        Check(!tkLocked.Success && tkLocked.Error == "TK01_locked" && tkOpen.Success && !morphLockedRes.Success && morphLockedRes.Error == "TK02_locked",
            "v1.7 workshop engine: explicit planOps require native TK01/TK02 unlocks; locked ops fail without mutation");

        Func<AlchemySynthesisRequest> autoReq = () => new AlchemySynthesisRequest
        {
            RecipeKey = "auto.test", ProductItemId = "workshop.auto.product", Panel = PanelTemplate.Standard(3),
            Materials = new List<AlchemyMaterialUse>
            {
                new AlchemyMaterialUse { Id = "m0", ItemId = "carrier.elite.echo", Quality = 80, Traits = new List<string> { "mist_echo" } },
                new AlchemyMaterialUse { Id = "m1", ItemId = "carrier.elite.crystal", Quality = 70, Traits = new List<string> { "mist_crystal" } },
            },
            Placements = new List<AlchemyPlacement>
            {
                new AlchemyPlacement { MaterialId = "m0", PieceCode = "5200000000", Row = 0, Col = 0 },
                new AlchemyPlacement { MaterialId = "m0", PieceCode = "5200000000", Row = 0, Col = 1 },
                new AlchemyPlacement { MaterialId = "m1", PieceCode = "1100000000", Row = 1, Col = 0 },
            },
            BaseStackCap = 100, QualityCap = 100, Talents = new AlchemyTalentRanks(),
        };
        Throws<InvalidOperationException>(() => AlchemyScheme.Capture(autoReq(), false, 5, 500), "v1.8 auto scheme: capture requires native TWK01 unlock");
        var scheme = AlchemyScheme.Capture(autoReq(), true, 5, 500);
        byte[] schemeBytes; using (var ws = new MemoryStream()) { using (var w = new BinaryWriter(ws)) scheme.WriteTo(w); schemeBytes = ws.ToArray(); }
        AlchemyScheme readScheme; using (var rs = new MemoryStream(schemeBytes)) using (var r = new BinaryReader(rs)) readScheme = AlchemyScheme.ReadFrom(r);
        Check(readScheme.RecipeKey == "auto.test" && readScheme.ProductItemId == "workshop.auto.product" && readScheme.Panel.Width == 3 && readScheme.Materials.Count == 2
            && readScheme.Materials[0].Traits.SequenceEqual(new[] { "mist_echo" }) && readScheme.Materials[0].Quality == 80 && readScheme.Placements.Count == 3 && readScheme.BaseCycleTicks == 5 && readScheme.BaseCyclePower == 500,
            "v1.8 auto scheme: binary roundtrip preserves panel/materials/traits/placements/base ticks/power");
        var replay = readScheme.ToRequest(new AlchemyTalentRanks { TW05 = 1 }, 999);
        Check(replay.RecipeKey == "auto.test" && replay.QualityCap == 999 && replay.Talents.TW05 == 1 && replay.Materials.Count == 2 && replay.Placements.Count == 3,
            "v1.8 auto scheme: ToRequest replays explicit placements with fresh snapshot talents/quality cap");
        Func<AlchemyInventory> autoInv = () => { var i = new AlchemyInventory(); int rr; i.Add(new AlchemyStack("carrier.elite.echo", 10, 80, new[] { "mist_echo" }), 100, out rr); i.Add(new AlchemyStack("carrier.elite.crystal", 5, 70, new[] { "mist_crystal" }), 100, out rr); return i; };
        var ai = autoInv();
        var noPow = AlchemyAutoCycleEngine.Advance(ai, scheme, new AlchemyTalentRanks(), 100, true, false, 0, 0, 0);
        Check(!noPow.Success && !noPow.CycleCompleted && noPow.Error == "no_power" && noPow.ProgressTicks == 0 && !noPow.InProgress && ai.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }) == 10,
            "v1.8 auto cycle: no power holds without progress or consumption");
        var lockedAuto = AlchemyAutoCycleEngine.Advance(ai, scheme, new AlchemyTalentRanks(), 100, false, true, 0, 0, 0);
        Check(!lockedAuto.Success && lockedAuto.Error == "TWK01_locked" && lockedAuto.ProgressTicks == 0, "v1.8 auto cycle: locked TWK01 refuses auto replay");
        var a1 = AlchemyAutoCycleEngine.Advance(ai, scheme, new AlchemyTalentRanks(), 100, true, true, 0, 0, 0);
        var a2 = AlchemyAutoCycleEngine.Advance(ai, scheme, new AlchemyTalentRanks(), 100, true, true, 0, a1.ProgressTicks, a1.Tw04Progress);
        var a3 = AlchemyAutoCycleEngine.Advance(ai, scheme, new AlchemyTalentRanks(), 100, true, true, 0, a2.ProgressTicks, a2.Tw04Progress);
        var a4 = AlchemyAutoCycleEngine.Advance(ai, scheme, new AlchemyTalentRanks(), 100, true, true, 0, a3.ProgressTicks, a3.Tw04Progress);
        var a5 = AlchemyAutoCycleEngine.Advance(ai, scheme, new AlchemyTalentRanks(), 100, true, true, 0, a4.ProgressTicks, a4.Tw04Progress);
        Check(!a1.Success && a1.InProgress && a1.ProgressTicks == 1 && !a2.Success && a2.ProgressTicks == 2 && !a3.Success && a3.ProgressTicks == 3 && !a4.Success && a4.ProgressTicks == 4,
            "v1.8 auto cycle: fixed base ticks accumulate deterministically (TW01/TW02 not applied)");
        Check(a5.Success && a5.CycleCompleted && a5.ProgressTicks == 0 && a5.Synthesis.Success && a5.Tw04Progress == 0 && a5.Tw04Granted == 0 && a5.Synthesis.Quality == 90
            && ai.GetCount("workshop.auto.product", 90, a5.Synthesis.FinalTraits) == a5.Synthesis.OutputCount && ai.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }) == 8
            && ai.GetCount("carrier.elite.crystal", 70, new[] { "mist_crystal" }) == 4,
            "v1.8 auto cycle: completion replays scheme transactionally, consumes placed materials and adds normal product; TWK01 only");
        var ai2 = autoInv(); int pTicks = 0, twp = 0; AlchemyAutoCycleOutcome last = null; AlchemySynthesisResult lastSyn = null; int completions = 0, grantedTotal = 0;
        for (int step = 0; step < 12; step++)
        {
            last = AlchemyAutoCycleEngine.Advance(ai2, scheme, new AlchemyTalentRanks(), 100, true, true, 5, pTicks, twp);
            pTicks = last.ProgressTicks; twp = last.Tw04Progress;
            if (last.Success) { completions++; grantedTotal += last.Tw04Granted; lastSyn = last.Synthesis; }
        }
        Check(completions == 2 && grantedTotal == 1 && twp == 0 && lastSyn != null && ai2.GetCount("workshop.auto.product", lastSyn.Quality, lastSyn.FinalTraits) == 2 * lastSyn.OutputCount + 1
            && ai2.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }) == 6 && ai2.GetCount("carrier.elite.crystal", 70, new[] { "mist_crystal" }) == 3,
            "v1.8 auto cycle TW04: each auto completion accrues rank points, 10-point threshold grants one extra product and deducts 10; product count = 2*normal + 1");
        var ai3 = new AlchemyInventory(); int rr3; ai3.Add(new AlchemyStack("carrier.elite.echo", 3, 80, new[] { "mist_echo" }), 100, out rr3); ai3.Add(new AlchemyStack("carrier.elite.crystal", 2, 70, new[] { "mist_crystal" }), 100, out rr3);
        pTicks = 0; twp = 0; int comp3 = 0; last = null;
        for (int step = 0; step < 12; step++)
        {
            last = AlchemyAutoCycleEngine.Advance(ai3, scheme, new AlchemyTalentRanks(), 100, true, true, 5, pTicks, twp);
            pTicks = last.ProgressTicks; twp = last.Tw04Progress;
            if (last.Success) comp3++;
        }
        Check(comp3 == 1 && last != null && !last.Success && last.HeldWaiting && last.Error.StartsWith("insufficient_inventory", StringComparison.Ordinal) && pTicks == 5
            && ai3.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }) == 1 && ai3.GetCount("carrier.elite.crystal", 70, new[] { "mist_crystal" }) == 1,
            "v1.8 auto cycle: insufficient materials hold completed tick progress and do not consume remaining materials");
        var tightReq = autoReq(); tightReq.BaseStackCap = 1;
        var tightScheme = AlchemyScheme.Capture(tightReq, true, 1, 0);
        var ai4 = autoInv();
        var fullTw = AlchemyAutoCycleEngine.Advance(ai4, tightScheme, new AlchemyTalentRanks(), 100, true, true, 5, 0, 5);
        int ai4Product = fullTw.Synthesis == null ? -1 : ai4.GetCount("workshop.auto.product", fullTw.Synthesis.Quality, fullTw.Synthesis.FinalTraits);
        Check(fullTw.Success && fullTw.CycleCompleted && fullTw.Tw04Granted == 0 && fullTw.Tw04Progress == 10 && fullTw.Tw04HasUngrantedThreshold && ai4Product == 1
            && ai4.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }) == 8 && ai4.GetCount("carrier.elite.crystal", 70, new[] { "mist_crystal" }) == 4,
            "v1.8 auto cycle TW04: product storage full blocks the extra grant, retains >=10 progress and still commits normal product once");
        var fullHold = AlchemyAutoCycleEngine.Advance(ai4, tightScheme, new AlchemyTalentRanks(), 100, true, true, 5, 0, 10);
        Check(!fullHold.Success && fullHold.HeldWaiting && fullHold.Error == "output_storage_full" && fullHold.ProgressTicks == 1 && fullHold.Tw04Progress == 10
            && ai4.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }) == 8 && ai4.GetCount("carrier.elite.crystal", 70, new[] { "mist_crystal" }) == 4 && ai4Product == 1,
            "v1.8 auto cycle: full product storage holds a completed cycle without consuming materials or losing TW04 threshold");
        var ai5 = autoInv();
        var m1 = AlchemyAutoCycleEngine.Advance(ai5, scheme, new AlchemyTalentRanks(), 100, true, true, 0, 0, 0);
        var m2 = AlchemyAutoCycleEngine.Advance(ai5, scheme, new AlchemyTalentRanks(), 100, true, true, 0, m1.ProgressTicks, m1.Tw04Progress);
        var mOff = AlchemyAutoCycleEngine.Advance(ai5, scheme, new AlchemyTalentRanks(), 100, true, false, 0, m2.ProgressTicks, m2.Tw04Progress);
        var mOff2 = AlchemyAutoCycleEngine.Advance(ai5, scheme, new AlchemyTalentRanks(), 100, true, false, 0, mOff.ProgressTicks, mOff.Tw04Progress);
        var m3 = AlchemyAutoCycleEngine.Advance(ai5, scheme, new AlchemyTalentRanks(), 100, true, true, 0, mOff2.ProgressTicks, mOff2.Tw04Progress);
        var m4 = AlchemyAutoCycleEngine.Advance(ai5, scheme, new AlchemyTalentRanks(), 100, true, true, 0, m3.ProgressTicks, m3.Tw04Progress);
        var m5 = AlchemyAutoCycleEngine.Advance(ai5, scheme, new AlchemyTalentRanks(), 100, true, true, 0, m4.ProgressTicks, m4.Tw04Progress);
        Check(m1.ProgressTicks == 1 && m2.ProgressTicks == 2 && mOff.Error == "no_power" && mOff.ProgressTicks == 2 && !mOff.Success && mOff2.ProgressTicks == 2
            && m3.ProgressTicks == 3 && m4.ProgressTicks == 4 && m5.Success && m5.ProgressTicks == 0 && ai5.GetCount("workshop.auto.product", m5.Synthesis.Quality, m5.Synthesis.FinalTraits) == m5.Synthesis.OutputCount
            && ai5.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }) == 8 && ai5.GetCount("carrier.elite.crystal", 70, new[] { "mist_crystal" }) == 4,
            "v1.8 auto cycle: outage mid-cycle freezes nonzero cycle progress and resumes to completion after power returns");

        Func<AlchemySynthesisRequest> tk03Req = () => new AlchemySynthesisRequest
        {
            RecipeKey = "test.tk03.extra", ProductItemId = "workshop.tk03.product", Panel = PanelTemplate.Standard(3),
            Materials = new List<AlchemyMaterialUse>
            {
                new AlchemyMaterialUse { Id = "m0", ItemId = "carrier.elite.echo", Quality = 80, Traits = new List<string> { "mist_echo" } },
                new AlchemyMaterialUse { Id = "m1", ItemId = "carrier.elite.crystal", Quality = 70, Traits = new List<string> { "mist_crystal" } },
                new AlchemyMaterialUse { Id = "m2", ItemId = "mat.boss.essence", Quality = 60, Traits = new List<string>() },
            },
            Placements = new List<AlchemyPlacement>
            {
                new AlchemyPlacement { MaterialId = "m0", PieceCode = "5200000000", Row = 0, Col = 0 },
                new AlchemyPlacement { MaterialId = "m0", PieceCode = "5200000000", Row = 0, Col = 1 },
                new AlchemyPlacement { MaterialId = "m1", PieceCode = "1100000000", Row = 1, Col = 0 },
                new AlchemyPlacement { MaterialId = "m2", PieceCode = "1100000000", Row = 2, Col = 0 },
            },
            BaseStackCap = 100, QualityCap = 100, BaseMaterialSlots = 2, Talents = new AlchemyTalentRanks(),
        };
        Func<AlchemyInventory> tkInv = () => { var i = new AlchemyInventory(); int rr; i.Add(new AlchemyStack("carrier.elite.echo", 2, 80, new[] { "mist_echo" }), 100, out rr); i.Add(new AlchemyStack("carrier.elite.crystal", 1, 70, new[] { "mist_crystal" }), 100, out rr); i.Add(new AlchemyStack("mat.boss.essence", 1, 60, new string[0]), 100, out rr); return i; };
        var withinReq = tk03Req(); withinReq.BaseMaterialSlots = 3;
        var withinInv = tkInv(); var within = AlchemyWorkshopEngine.Execute(withinInv, withinReq);
        Check(within.Success && withinInv.GetCount("workshop.tk03.product", within.Quality, within.FinalTraits) == within.OutputCount,
            "v1.9 TK03: materials within BaseMaterialSlots execute without TK03/extra op");
        var needSlotInv = tkInv(); var needSlot = AlchemyWorkshopEngine.Execute(needSlotInv, tk03Req());
        Check(!needSlot.Success && needSlot.Error == "extra_ingredient_slot_required" && needSlotInv.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }) == 2,
            "v1.9 TK03: exceeding BaseMaterialSlots without an extra-ingredient op fails without consuming");
        var lockedReq = tk03Req(); lockedReq.PlanOps = new List<AlchemyPlanOp> { new AlchemyPlanOp { Kind = AlchemyPlanOpKind.AddExtraIngredient, PlacementIndex = 3 } };
        var lockedInv = tkInv(); var lockedRes = AlchemyWorkshopEngine.Execute(lockedInv, lockedReq);
        Check(!lockedRes.Success && lockedRes.Error == "TK03_locked", "v1.9 TK03: AddExtraIngredient op requires native TK03 unlock");
        var openReq = tk03Req(); openReq.Talents = new AlchemyTalentRanks { TK03 = 1 }; openReq.PlanOps = new List<AlchemyPlanOp> { new AlchemyPlanOp { Kind = AlchemyPlanOpKind.AddExtraIngredient, PlacementIndex = 3 } };
        var openInv = tkInv(); var openRes = AlchemyWorkshopEngine.Execute(openInv, openReq);
        Check(openRes.Success && openInv.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }) == 0 && openInv.GetCount("carrier.elite.crystal", 70, new[] { "mist_crystal" }) == 0
            && openInv.GetCount("mat.boss.essence", 60, new string[0]) == 0 && openInv.GetCount("workshop.tk03.product", openRes.Quality, openRes.FinalTraits) == openRes.OutputCount,
            "v1.9 TK03: unlocked extra ingredient op allows BaseMaterialSlots+1 placed material and consumes it");
        var twoOpsReq = tk03Req(); twoOpsReq.Talents = new AlchemyTalentRanks { TK03 = 1 };
        twoOpsReq.PlanOps = new List<AlchemyPlanOp> { new AlchemyPlanOp { Kind = AlchemyPlanOpKind.AddExtraIngredient, PlacementIndex = 1 }, new AlchemyPlanOp { Kind = AlchemyPlanOpKind.AddExtraIngredient, PlacementIndex = 3 } };
        var twoOps = AlchemyWorkshopEngine.Execute(tkInv(), twoOpsReq);
        Check(!twoOps.Success && twoOps.Error == "TK03_extra_ingredient_already_declared", "v1.9 TK03: at most one AddExtraIngredient op per synthesis");
        var tooManyReq = tk03Req(); tooManyReq.BaseMaterialSlots = 1; tooManyReq.Talents = new AlchemyTalentRanks { TK03 = 1 };
        tooManyReq.PlanOps = new List<AlchemyPlanOp> { new AlchemyPlanOp { Kind = AlchemyPlanOpKind.AddExtraIngredient, PlacementIndex = 3 } };
        var tooMany = AlchemyWorkshopEngine.Execute(tkInv(), tooManyReq);
        Check(!tooMany.Success && tooMany.Error == "too_many_materials_for_slots", "v1.9 TK03: TK03 grants only one extra slot beyond BaseMaterialSlots");
        var elemReq = tk03Req(); elemReq.Talents = new AlchemyTalentRanks { TK03 = 1 };
        elemReq.PlanOps = new List<AlchemyPlanOp> { new AlchemyPlanOp { Kind = AlchemyPlanOpKind.AddExtraIngredient, PlacementIndex = 3, Element = ElementCode.Fire } };
        var elemRes = AlchemyWorkshopEngine.Execute(tkInv(), elemReq);
        Check(!elemRes.Success && elemRes.Error == "extra_ingredient_bad_element", "v1.9 TK03: AddExtraIngredient op rejects an element payload");
        var tkScheme = AlchemyScheme.Capture(openReq, true, 1, 0);
        byte[] tkBytes; using (var tms = new MemoryStream()) { using (var tw = new BinaryWriter(tms)) tkScheme.WriteTo(tw); tkBytes = tms.ToArray(); }
        AlchemyScheme tkRead; using (var tms2 = new MemoryStream(tkBytes)) using (var tr = new BinaryReader(tms2)) tkRead = AlchemyScheme.ReadFrom(tr);
        Check(tkRead.BaseMaterialSlots == 2 && tkRead.PlanOps.Count == 1 && tkRead.PlanOps[0].Kind == AlchemyPlanOpKind.AddExtraIngredient && tkRead.PlanOps[0].PlacementIndex == 3,
            "v1.9 TK03: scheme binary roundtrip preserves BaseMaterialSlots and AddExtraIngredient binding");
        var tkAutoLocked = AlchemyAutoCycleEngine.Advance(tkInv(), tkRead, new AlchemyTalentRanks(), 100, true, true, 0, 0, 0);
        Check(!tkAutoLocked.Success && tkAutoLocked.Error == "TK03_locked" && tkAutoLocked.ProgressTicks == 1,
            "v1.9 TK03: auto replay of a scheme with extra-ingredient op still requires native TK03");
        var tkAutoInv = tkInv(); var tkAutoOpen = AlchemyAutoCycleEngine.Advance(tkAutoInv, tkRead, new AlchemyTalentRanks { TK03 = 1 }, 100, true, true, 0, 0, 0);
        Check(tkAutoOpen.Success && tkAutoOpen.Synthesis != null && tkAutoInv.GetCount("workshop.tk03.product", tkAutoOpen.Synthesis.Quality, tkAutoOpen.Synthesis.FinalTraits) == tkAutoOpen.Synthesis.OutputCount
            && tkAutoInv.GetCount("mat.boss.essence", 60, new string[0]) == 0,
            "v1.9 TK03: auto replay with TK03 unlocked executes the bound extra ingredient");
        bool captureNoOpThrew = false;
        try { AlchemyScheme.Capture(tk03Req(), true, 1, 0); }
        catch (ArgumentException ex) { captureNoOpThrew = ex.Message == "extra_ingredient_slot_required"; }
        Check(captureNoOpThrew, "v1.9 TK03: scheme capture rejects exceeding BaseMaterialSlots without AddExtraIngredient");
        var tkTooManyReq = tk03Req(); tkTooManyReq.BaseMaterialSlots = 1;
        tkTooManyReq.PlanOps = new List<AlchemyPlanOp> { new AlchemyPlanOp { Kind = AlchemyPlanOpKind.AddExtraIngredient, PlacementIndex = 3 } };
        bool captureTooManyThrew = false;
        try { AlchemyScheme.Capture(tkTooManyReq, true, 1, 0); }
        catch (ArgumentException ex) { captureTooManyThrew = ex.Message == "too_many_materials_for_slots"; }
        Check(captureTooManyThrew, "v1.9 TK03: scheme capture rejects more than BaseMaterialSlots+1 placed materials");
        var withinScheme = AlchemyScheme.Capture(withinReq, true, 1, 0);
        Check(withinScheme.BaseMaterialSlots == 3 && withinScheme.PlanOps.Count == 0 && withinScheme.Materials.Count == 3,
            "v1.9 TK03: scheme capture accepts materials within BaseMaterialSlots without extra op");
        var coveredSlotReq = new AlchemySynthesisRequest
        {
            RecipeKey = "test.covered.slot", ProductItemId = "workshop.covered.slot.product", Panel = PanelTemplate.Standard(3),
            Materials = new List<AlchemyMaterialUse>
            {
                new AlchemyMaterialUse { Id = "m0", ItemId = "carrier.elite.echo", Quality = 80, Traits = new List<string> { "mist_echo" } },
                new AlchemyMaterialUse { Id = "m1", ItemId = "carrier.elite.crystal", Quality = 70, Traits = new List<string> { "mist_crystal" } },
                new AlchemyMaterialUse { Id = "m2", ItemId = "mat.boss.essence", Quality = 60, Traits = new List<string>() },
            },
            Placements = new List<AlchemyPlacement>
            {
                new AlchemyPlacement { MaterialId = "m2", PieceCode = "1100000000", Row = 0, Col = 0 },
                new AlchemyPlacement { MaterialId = "m0", PieceCode = "1100000000", Row = 0, Col = 0 },
                new AlchemyPlacement { MaterialId = "m1", PieceCode = "1100000000", Row = 1, Col = 0 },
            },
            BaseMaterialSlots = 2, BaseStackCap = 100, QualityCap = 100, Talents = new AlchemyTalentRanks(),
        };
        var coveredScheme = AlchemyScheme.Capture(coveredSlotReq, true, 1, 0);
        Check(coveredScheme.BaseMaterialSlots == 2 && coveredScheme.Placements.Count == 3 && coveredScheme.PlanOps.Count == 0,
            "v1.10 scheme capture slot validation counts surviving placements only (overwritten material needs no extra op)");
        var badPlaceReq = tk03Req(); badPlaceReq.Placements[0].Row = 9;
        bool badPlaceThrew = false;
        try { AlchemyScheme.Capture(badPlaceReq, true, 1, 0); }
        catch (ArgumentException ex) { badPlaceThrew = ex.Message == "placement_rejected:0"; }
        Check(badPlaceThrew, "v1.10 scheme capture rejects placements the board cannot accept");
        var ovReq = new AlchemySynthesisRequest
        {
            RecipeKey = "test.overwrite", ProductItemId = "workshop.overwrite.product", Panel = PanelTemplate.Standard(3),
            Materials = new List<AlchemyMaterialUse>
            {
                new AlchemyMaterialUse { Id = "m0", ItemId = "carrier.elite.echo", Quality = 80, Traits = new List<string> { "mist_echo" } },
                new AlchemyMaterialUse { Id = "m1", ItemId = "carrier.elite.crystal", Quality = 70, Traits = new List<string> { "mist_crystal" } },
            },
            Placements = new List<AlchemyPlacement>
            {
                new AlchemyPlacement { MaterialId = "m0", PieceCode = "1100000000", Row = 0, Col = 0 },
                new AlchemyPlacement { MaterialId = "m1", PieceCode = "1100000000", Row = 0, Col = 0 },
            },
            BaseStackCap = 100, QualityCap = 100, Talents = new AlchemyTalentRanks(),
        };
        var ovInv = new AlchemyInventory(); int ovr;
        ovInv.Add(new AlchemyStack("carrier.elite.echo", 1, 80, new[] { "mist_echo" }), 100, out ovr);
        ovInv.Add(new AlchemyStack("carrier.elite.crystal", 1, 70, new[] { "mist_crystal" }), 100, out ovr);
        var ovRes = AlchemyWorkshopEngine.Execute(ovInv, ovReq);
        Check(ovRes.Success && ovInv.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }) == 1
            && ovInv.GetCount("carrier.elite.crystal", 70, new[] { "mist_crystal" }) == 0
            && ovInv.GetCount("workshop.overwrite.product", ovRes.Quality, ovRes.FinalTraits) == ovRes.OutputCount,
            "v1.10 overwrite: fully removed placement no longer contributes traits/quality or consumes material");
        var cellOvReq = new AlchemySynthesisRequest
        {
            RecipeKey = "test.celloverwrite", ProductItemId = "workshop.celloverwrite.product", Panel = PanelTemplate.Standard(3),
            Materials = new List<AlchemyMaterialUse>
            {
                new AlchemyMaterialUse { Id = "m0", ItemId = "carrier.elite.echo", Quality = 80, Traits = new List<string> { "mist_echo" } },
                new AlchemyMaterialUse { Id = "m1", ItemId = "carrier.elite.crystal", Quality = 70, Traits = new List<string> { "mist_crystal" } },
            },
            Placements = new List<AlchemyPlacement>
            {
                new AlchemyPlacement { MaterialId = "m0", PieceCode = "4100100100", Row = 0, Col = 0 },
                new AlchemyPlacement { MaterialId = "m1", PieceCode = "1100000000", Row = 0, Col = 0, CellOnlyOverwrite = true },
            },
            BaseStackCap = 100, QualityCap = 100, Talents = new AlchemyTalentRanks(),
        };
        var cellOvInv = new AlchemyInventory(); int cor;
        cellOvInv.Add(new AlchemyStack("carrier.elite.echo", 1, 80, new[] { "mist_echo" }), 100, out cor);
        cellOvInv.Add(new AlchemyStack("carrier.elite.crystal", 1, 70, new[] { "mist_crystal" }), 100, out cor);
        var cellOvRes = AlchemyWorkshopEngine.Execute(cellOvInv, cellOvReq);
        Check(cellOvRes.Success && cellOvInv.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }) == 0
            && cellOvInv.GetCount("carrier.elite.crystal", 70, new[] { "mist_crystal" }) == 0
            && cellOvInv.GetCount("workshop.celloverwrite.product", cellOvRes.Quality, cellOvRes.FinalTraits) == cellOvRes.OutputCount,
            "v1.10 overwrite: cell-only partial overwrite keeps the remaining placement contributing and consumed");
        var tkOvReq = new AlchemySynthesisRequest
        {
            RecipeKey = "test.tk03.overwrite", ProductItemId = "workshop.tk03.overwrite.product", Panel = PanelTemplate.Standard(3),
            Materials = new List<AlchemyMaterialUse>
            {
                new AlchemyMaterialUse { Id = "m0", ItemId = "carrier.elite.echo", Quality = 80, Traits = new List<string> { "mist_echo" } },
                new AlchemyMaterialUse { Id = "m1", ItemId = "carrier.elite.crystal", Quality = 70, Traits = new List<string> { "mist_crystal" } },
                new AlchemyMaterialUse { Id = "m2", ItemId = "mat.boss.essence", Quality = 60, Traits = new List<string>() },
            },
            Placements = new List<AlchemyPlacement>
            {
                new AlchemyPlacement { MaterialId = "m2", PieceCode = "1100000000", Row = 0, Col = 0 },
                new AlchemyPlacement { MaterialId = "m0", PieceCode = "1100000000", Row = 0, Col = 0 },
                new AlchemyPlacement { MaterialId = "m1", PieceCode = "1100000000", Row = 1, Col = 0 },
                new AlchemyPlacement { MaterialId = "m2", PieceCode = "1100000000", Row = 2, Col = 0 },
            },
            PlanOps = new List<AlchemyPlanOp> { new AlchemyPlanOp { Kind = AlchemyPlanOpKind.AddExtraIngredient, PlacementIndex = 3 } },
            BaseMaterialSlots = 2, BaseStackCap = 100, QualityCap = 100, Talents = new AlchemyTalentRanks { TK03 = 1 },
        };
        var tkOvInv = new AlchemyInventory(); int tor;
        tkOvInv.Add(new AlchemyStack("carrier.elite.echo", 1, 80, new[] { "mist_echo" }), 100, out tor);
        tkOvInv.Add(new AlchemyStack("carrier.elite.crystal", 1, 70, new[] { "mist_crystal" }), 100, out tor);
        tkOvInv.Add(new AlchemyStack("mat.boss.essence", 1, 60, new string[0]), 100, out tor);
        var tkOvRes = AlchemyWorkshopEngine.Execute(tkOvInv, tkOvReq);
        Check(tkOvRes.Success && tkOvInv.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }) == 0
            && tkOvInv.GetCount("carrier.elite.crystal", 70, new[] { "mist_crystal" }) == 0
            && tkOvInv.GetCount("mat.boss.essence", 60, new string[0]) == 0
            && tkOvInv.GetCount("workshop.tk03.overwrite.product", tkOvRes.Quality, tkOvRes.FinalTraits) == tkOvRes.OutputCount,
            "v1.10 TK03/overwrite: extra ingredient needs only one surviving piece (overwritten duplicate is not consumed or counted)");
    }
}
