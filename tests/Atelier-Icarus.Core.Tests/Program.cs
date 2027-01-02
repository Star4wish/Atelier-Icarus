using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using AtelierIcarus.Core;
#pragma warning disable CS0618 // historical B-stage voucher catalog is kept for migration tests only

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
            ComponentTests, BoardTests, QualityTests, TraitTests, EquipmentTests, GearAssemblyTests, TalentTests, LootTests, WorkshopTests, AlchemyWave4Tests, AlchemyPieceCatalogTests, StarterReagentsAndMigrationTests, IntegrationSmoke, CombatStatAggregatorTests, CombatKeyEffectsTests, DarkFogKillPolicyTests, TalentMilestoneLedgerTests, MultiWorkshopStressTests
        };
        foreach (var test in t)
        {
            try { test(); }
            catch (Exception ex) { failed++; Console.WriteLine("[FAIL] SUITE CRASH " + ex); }
        }
        Console.WriteLine("RESULT passed=" + passed + " failed=" + failed);
        return failed == 0 ? 0 : 1;
    }

    private static void MultiWorkshopStressTests()
    {
        const int count = 8; const int ticks = 500;
        var invs = new AlchemyInventory[count];
        var schemes = new AlchemyScheme[count];
        var talents = new AlchemyTalentRanks[count];
        var productIds = new string[count];
        var caps = new int[count];
        var progress = new int[count];
        var expectedProgress = new int[count];
        var completions = new int[count];
        var grants = new int[count];
        var outageTicks = new int[count];
        var poweredTicks = new int[count];
        var keys = new string[count];
        var ledger = new WorkshopBatchLedger();
        Func<AlchemyInventory, string, int> countItem = (inv, id) =>
        {
            int total = 0;
            for (int s = 0; s < inv.Stacks.Count; s++) { if (inv.Stacks[s].ItemId == id) total += inv.Stacks[s].Count; }
            return total;
        };
        for (int i = 0; i < count; i++)
        {
            keys[i] = "multi-ws-" + i;
            productIds[i] = "workshop.multi.product." + i;
            caps[i] = 12 + i * 3;
            talents[i] = new AlchemyTalentRanks { TW01 = i % 5, TW02 = (i * 2 + 1) % 6, TW04 = i % 6 };
            var req = new AlchemySynthesisRequest
            {
                RecipeKey = "multi.ws.recipe." + i, ProductItemId = productIds[i], Panel = PanelTemplate.Standard(3),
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
                BaseStackCap = caps[i], QualityCap = 100, Talents = new AlchemyTalentRanks(),
            };
            schemes[i] = AlchemyScheme.Capture(req, true, 8 + (i % 4), 500);
            var inv = new AlchemyInventory(); int rem;
            inv.Add(new AlchemyStack("carrier.elite.echo", 200, 80, new[] { "mist_echo" }), 300, out rem);
            inv.Add(new AlchemyStack("carrier.elite.crystal", 100, 70, new[] { "mist_crystal" }), 300, out rem);
            invs[i] = inv;
        }

        bool outageFreezeOk = true, outageNoConsumeOk = true, progressBoundsOk = true, requiredTicksOk = true, powerPolicyOk = true;
        bool perCompletionCountsOk = true, ledgerRuleOk = true, crossProductIsolationOk = true, allRanksActive = true;
        for (int tick = 0; tick < ticks; tick++)
        {
            for (int i = 0; i < count; i++)
            {
                bool powered = ((tick + i * 53) % 137) >= 17;
                if (powered) poweredTicks[i]++; else outageTicks[i]++;
                int beforeEcho = countItem(invs[i], "carrier.elite.echo");
                int beforeCrystal = countItem(invs[i], "carrier.elite.crystal");
                int beforeProgress = progress[i];
                var outcome = AlchemyAutoCycleEngine.Advance(invs[i], schemes[i], talents[i], 100, true, powered, 0, beforeProgress, 0);
                progress[i] = outcome.ProgressTicks;
                if (!powered)
                {
                    if (outcome.Success || outcome.Error != "no_power" || outcome.ProgressTicks != beforeProgress) outageFreezeOk = false;
                    if (countItem(invs[i], "carrier.elite.echo") != beforeEcho || countItem(invs[i], "carrier.elite.crystal") != beforeCrystal) outageNoConsumeOk = false;
                }
                else
                {
                    int expectedTicks = WorkshopTalentPolicy.AutoCycleTicks(8 + (i % 4), talents[i].TW01);
                    if (outcome.RequiredTicks != expectedTicks) requiredTicksOk = false;
                    if (outcome.ProgressTicks < 0 || outcome.ProgressTicks > outcome.RequiredTicks) progressBoundsOk = false;
                    int expectedPower = 500 * Math.Max(25, 100 - 12 * talents[i].TW02) / 100;
                    if (WorkshopTalentPolicy.AutoPower(500, talents[i].TW02) != expectedPower) powerPolicyOk = false;
                }
                if (outcome.Success)
                {
                    completions[i]++;
                    int prodBefore = countItem(invs[i], productIds[i]);
                    var outcomeSynthesis = outcome.Synthesis;
                    var lr = ledger.OnAutomaticCompletion(keys[i], talents[i].TW04, () =>
                    {
                        int rr2;
                        return invs[i].Add(new AlchemyStack(productIds[i], 1, outcomeSynthesis.Quality, outcomeSynthesis.FinalTraits), caps[i], out rr2) == 1;
                    });
                    int avail = expectedProgress[i] + talents[i].TW04;
                    int expectedGrant = 0; int trialProd = prodBefore;
                    while (avail >= 10 && trialProd < caps[i]) { avail -= 10; trialProd++; expectedGrant++; }
                    if (lr.GrantedExtraOutputs != expectedGrant || lr.Progress != avail || lr.HasUngrantedThreshold != (avail >= 10)) ledgerRuleOk = false;
                    grants[i] += expectedGrant;
                    expectedProgress[i] = avail;
                    int prodAfter = countItem(invs[i], productIds[i]);
                    if (prodAfter != prodBefore + expectedGrant || prodAfter != completions[i] + grants[i] || prodAfter > caps[i]) perCompletionCountsOk = false;
                }
                if (countItem(invs[i], "carrier.elite.echo") != 200 - 2 * completions[i]
                    || countItem(invs[i], "carrier.elite.crystal") != 100 - completions[i]) perCompletionCountsOk = false;
                for (int j = 0; j < count; j++)
                {
                    if (j != i && countItem(invs[i], productIds[j]) != 0) crossProductIsolationOk = false;
                }
            }
        }

        bool storageFilledOk = true;
        for (int i = 0; i < count; i++)
        {
            if (countItem(invs[i], productIds[i]) != caps[i]) storageFilledOk = false;
            if (countItem(invs[i], productIds[i]) > caps[i]) perCompletionCountsOk = false;
            if (outageTicks[i] <= 0 || poweredTicks[i] <= 0) allRanksActive = false;
            // Distinct ranks/schemes were actually exercised on every building.
            if (talents[i].TW04 != i % 6 || talents[i].TW01 != i % 5) allRanksActive = false;
        }
        int totalCompletions = 0, totalGrants = 0;
        for (int i = 0; i < count; i++) { totalCompletions += completions[i]; totalGrants += grants[i]; }
        Check(outageFreezeOk && outageNoConsumeOk && allRanksActive, "v1.8 multi-workshop stress: 8 independent buildings over 500 ticks stagger power outages; no_power freezes cycle progress without consuming inputs");
        Check(progressBoundsOk && requiredTicksOk && powerPolicyOk, "v1.8 multi-workshop stress: per-building TW01/TW02 ranks resolve distinct required ticks and power; progress stays within [0..RequiredTicks]");
        Check(perCompletionCountsOk && ledgerRuleOk, "v1.8 multi-workshop stress: each completion consumes exactly 2 echo + 1 crystal and adds exactly one normal product; TW04 ledger grants obey the >=10 rule and product cap");
        Check(crossProductIsolationOk && storageFilledOk && totalGrants > 0 && totalCompletions >= count, "v1.8 multi-workshop stress: zero cross-building state leakage; every building reaches its own distinct product stack cap and TW04 ledger grants occur");
        var snap = ledger.ExportSnapshot();
        var reloaded = WorkshopBatchLedger.FromSnapshot(snap);
        bool ledgerIsolationOk = snap.Count == count;
        for (int i = 0; i < count; i++)
        {
            int p = -1; if (!snap.TryGetValue(keys[i], out p) || p != expectedProgress[i]) ledgerIsolationOk = false;
            if (reloaded.GetOrCreate(keys[i]).Progress != expectedProgress[i]) ledgerIsolationOk = false;
        }
        Check(ledgerIsolationOk && snap.Count == count, "v1.8 multi-workshop stress: TW04 ledger keeps 8 isolated building keys and round-trips exact per-building progress");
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
        Check(x.QBase == 79 && x.BBoard == 31 && x.BCatalyst == 12 && x.BFog == 12, "talented pre-board terms 79/31/+12/+12");
        Check(x.QPre == 134 && x.QF3 == 150 && x.PEffective == 20 && x.Q1 == 150 && x.Q2 == 180 && x.Q3 == 189 && x.QOut == 204, "full talent formula stage ordering");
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
        Check(QualityEngine.Evaluate(three).PRaw == 50 && QualityEngine.Evaluate(three).PEffective == 71, "TA02 + TA06 with three distinct traits");
        var two = SampleQualityRequest(); two.Talents = new AlchemyTalentRanks { TA02 = 3, TA06 = 3 }; two.FinalTraits = new List<string> { "quality", "boss_requiem" };
        Check(QualityEngine.Evaluate(two).PRaw == 35 && QualityEngine.Evaluate(two).PEffective == 50, "TA06 inactive with only two traits: 35 raw + 15 from TA02 = 50");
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
        // ---- v2 roster counts ----
        Check(AlchemyTalentCatalog.NormalCount == 17 && AlchemyTalentCatalog.KeyCount == 7 && AlchemyTalentCatalog.InfiniteCount == 1 && AlchemyTalentCatalog.NormalRankCapacity == 51, "alchemy catalog: 17 normal + 7 key + 1 infinite; normal ranks 51");
        Check(AlchemyTalentCatalog.All.Count == 25, "alchemy catalog: 25 total nodes");
        Check(CombatTalentCatalog.NormalNodesPerTree == 27 && CombatTalentCatalog.NormalNodeCount == 81 && CombatTalentCatalog.NormalRankCapacity == 243 && CombatTalentCatalog.Keys.Count == 30 && CombatTalentCatalog.KeysPerTree == 10, "combat catalog: 81 normal/243 ranks + 30 key (10 per tree)");
        Check(CombatTalentCatalog.InfiniteNodeCount == 7, "combat catalog: 7 infinite nodes");
        Check(AlchemyTalentCatalog.All.Count + CombatTalentCatalog.NormalNodeCount + CombatTalentCatalog.Keys.Count + CombatTalentCatalog.InfiniteNodeCount == 143, "grand total = 143 talents (25 + 81 + 30 + 7)");
        Check(TalentTechPolicy.CanonicalNodeCount == 143, "CanonicalNodeCount = 143 (145 with the 2 independent techs #9219/#9220)");

        // ---- key mapping: dawn/star-I/star-II/crown rows + symbols ----
        Check(CombatTalentCatalog.Keys.Count(k => k.Row == 4 && k.BranchIndex == -1 && k.Symbol == "★") == 3, "3 dawn keys (row4, common branch, ★)");
        Check(CombatTalentCatalog.Keys.Count(k => k.Row == 8 && k.Symbol == "★") == 9, "9 star-I keys (row8, ★)");
        Check(CombatTalentCatalog.Keys.Count(k => k.Row == 12 && k.Symbol == "★★") == 9, "9 star-II keys (row12, ★★)");
        Check(CombatTalentCatalog.Keys.Count(k => k.Row == 15 && k.Symbol == "◆") == 9, "9 crown keys (row15, ◆)");
        Check(CombatTalentCatalog.Keys.Where(k => k.Row == 12).All(k => CombatTalentCatalog.Keys.Any(k2 => k2.Row == 8 && k2.BranchIndex == k.BranchIndex && k2.ItemId == k.ItemId)), "star token reused between row8 and row12 (same branch ItemId)");
        Check(CombatTalentCatalog.Keys.Where(k => k.Row == 15).All(k => k.ItemName.StartsWith("冠冕结晶")) && !CombatTalentCatalog.Keys.Any(k => k.ItemId.Contains("boss") || k.ItemId.Contains("carrier") || k.ItemId.Contains("calib")), "crown item names use 冠冕结晶 prefix; vouchers independent of boss drops");

        // ---- voucher ItemId preservation: 28 distinct ----
        Check(CombatTalentCatalog.Keys.Select(k => k.ItemId).Distinct(StringComparer.Ordinal).Count() == 21, "21 distinct combat vouchers (3 dawn + 9 star + 9 crown)");
        Check(AlchemyTalentCatalog.All.Where(n => n.IsKey).Select(n => n.KeyItemId).Distinct(StringComparer.Ordinal).Count() == 7, "7 distinct alchemy key vouchers");
        Check(AlchemyTalentCatalog.All.Where(n => n.IsKey).Select(n => n.KeyItemId).Concat(CombatTalentCatalog.Keys.Select(k => k.ItemId)).Distinct(StringComparer.Ordinal).Count() == 28, "total 28 key voucher ItemIds");
        Check(AlchemyTalentCatalog.All.Where(n => n.IsKey).All(n => !string.IsNullOrEmpty(n.KeyItemId) && n.MaxRank == 1) && AlchemyTalentCatalog.All.Where(n => !n.IsKey && !n.IsInfinite).All(n => n.MaxRank == 3), "alchemy normal max3, key one-step");
        Check(AlchemyTalentCatalog.All.Single(n => n.IsInfinite).Id == "INF-A1" && AlchemyTalentCatalog.All.Single(n => n.IsInfinite).MaxRank == 10000, "INF-A1 infinite max 10000");

        // ---- infinite catalog ----
        Check(CombatTalentCatalog.InfiniteNodes.Count(i => i.MaxLevel == 10000 && i.RequiresAnyR15) == 6, "6 combat infinite nodes max10000 require any R15");
        var infM3 = CombatTalentCatalog.InfiniteNodes.Single(i => i.NodeId == "combat.mobility.inf.c2");
        Check(infM3.MaxLevel == 40 && !infM3.RequiresAnyR15 && infM3.MinTreeSpent == 12, "INF-M3 max40, no R15 req, mobility spent >= 12");

        // ---- point economy (no 50-level cap) ----
        var s = new TalentState();
        Check(LevelPointLedger.InitializeNewSaveAtLevelOne(s) == 1 && s.TalentPoints == 1 && s.MechaLevel == 1, "new save initial level1 grants1 point");
        Check(LevelPointLedger.InitializeNewSaveAtLevelOne(s) == 0 && s.TalentPoints == 1, "initial grant idempotent");
        s = new TalentState(); s.MechaLevel = 4; s.TalentPoints = 0;
        Check(LevelPointLedger.AdvanceToLevel(s, 5) == 3 && s.TalentPoints == 3, "crossing level5 grants base1 + bonus2 = 3");
        Check(LevelPointLedger.AdvanceToLevel(s, 5) == 0 && s.TalentPoints == 3, "reapplying same level grants zero");
        s = new TalentState(); s.MechaLevel = 0; s.TalentPoints = 0;
        Check(LevelPointLedger.AdvanceToLevel(s, 50) == 70 && s.TalentPoints == 70, "levels1..50 total = 70 (level1 + 10 fives x3 + 39 x1)");
        Check(LevelPointLedger.MaxLevel == 100000, "unlimited mecha level cap 100000");
        Check(TalentTechPolicy.ItemsForLevelTransition(1, 50) == 69 && TalentTechPolicy.ItemsForLevelTransition(1, 100) == 129 && TalentTechPolicy.ItemsForLevelTransition(50, 100) == 60, "point economy: 1->50=69, 1->100=129, levels 51..100 grant 60 (5 tens x3 + 45 x1)");
        Check(TalentTechPolicy.TalentPointStack == 1000 && TalentTechPolicy.ManualItemCostPerLevel() == 1, "TalentPointStack 1000, ManualItemCostPerLevel 1");
        Check(LevelPointLedger.LegacyTechConversionPoints == 0 && !typeof(TalentState).GetProperties().Any(p => p.Name.IndexOf("Legacy", StringComparison.OrdinalIgnoreCase) >= 0), "no legacy technology conversion points or state");
        s.AddMilestonePoints(10); s.AddMilestonePoints(10);
        Check(s.TalentPoints == 80 && s.MilestonePointsGranted == 10, "milestone points capped at10 and idempotent");
        s.AddMilestonePoints(12); Check(s.TalentPoints == 80, "milestone over-cap ignored");

        var resetState = new TalentState { TalentPoints = 10 }; resetState.AllocateAlchemyNormal("TW04", 2); resetState.AllocateAlchemyNormal("TW05", 1); resetState.AllocateCombatNormal("combat.fire.r06.c0", 1);
        resetState.Specialization[0] = 1; resetState.UnlockedKeys.Add("TWK02"); resetState.SetGearBonuses(new Dictionary<string, int> { ["combat.fire.r06.c0"] = 2 });
        int refunded = resetState.ResetNormalTalents();
        Check(refunded == 4 && resetState.TalentPoints == 10 && resetState.NormalRanks.Count == 0 && resetState.Specialization.All(x => x == -1), "reset refunds ordinary allocations and clears specializations");
        Check(resetState.IsAlchemyKeyUnlocked("TWK02") && resetState.GearBonuses.Count == 1 && resetState.EffectiveRank("TWK02") == 1 && resetState.EffectiveRank("combat.fire.r06.c0") == 0, "reset preserves unlocked keys/gear but gear cannot activate unallocated nodes");
        Check(resetState.ResetNormalTalents() == 0 && resetState.TalentPoints == 10, "second reset refunds zero");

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

        // ---- combat key gating: spent 6/12/21/27 + spec lock ----
        s = new TalentState { TalentPoints = 100 };
        var dawn = new Dictionary<string, int> { ["key.combat.fire.dawn"] = 1 };
        Check(!s.TryUnlockCombatKey("CK-fire-4-0", id => dawn.ContainsKey(id) ? dawn[id] : 0, id => dawn[id]--), "dawn key gated until fire spent >= 6");
        s.AllocateCombatNormal("combat.fire.r01.common", 3); s.AllocateCombatNormal("combat.fire.r02.common", 3);
        Check(s.CombatPointsSpent(CombatTree.Fire) == 6 && s.TryUnlockCombatKey("CK-fire-4-0", id => dawn.ContainsKey(id) ? dawn[id] : 0, id => dawn[id]--), "dawn unlocks at fire spent 6 with dawn token");
        Check(s.EffectiveRank("CK-fire-4-0") == 1 && s.TalentPoints == 94, "key zero point cost, effective 1");
        Check(!s.TryUnlockCombatKey("CK-fire-8-0", id => 1, id => { }), "star-I gated until fire spent >= 12");
        s.AllocateCombatNormal("combat.fire.r03.common", 3); s.AllocateCombatNormal("combat.fire.r05.c0", 3);
        var star = new Dictionary<string, int> { ["key.combat.lance.star"] = 3 }; int consumedStars = 0;
        Check(s.CombatPointsSpent(CombatTree.Fire) == 12 && s.TryUnlockCombatKey("CK-fire-8-0", id => star.ContainsKey(id) ? star[id] : 0, id => { star[id]--; consumedStars++; }), "star-I unlocks at spent 12 with star token");
        Check(consumedStars == 1 && s.Specialization[(int)CombatTree.Fire] == -1, "star-I does not set specialization");
        Check(!s.TryUnlockCombatKey("CK-fire-12-0", id => star[id], id => { }), "star-II gated until spent >= 21");
        s.AllocateCombatNormal("combat.fire.r06.c0", 3); s.AllocateCombatNormal("combat.fire.r07.c0", 3); s.AllocateCombatNormal("combat.fire.r09.c0", 3);
        Check(s.CombatPointsSpent(CombatTree.Fire) == 21 && s.TryUnlockCombatKey("CK-fire-12-0", id => star[id], id => { star[id]--; consumedStars++; }), "star-II unlocks at spent 21 and sets specialization");
        Check(consumedStars == 2 && s.Specialization[(int)CombatTree.Fire] == 0, "star-II sets specialization to branch 0");
        Check(!s.TryUnlockCombatKey("CK-fire-12-1", id => 1, id => { consumedStars++; }), "other branch locked after specialization");
        var crown = new Dictionary<string, int> { ["key.combat.lance.crown"] = 1 };
        Check(!s.TryUnlockCombatKey("CK-fire-15-0", id => crown.ContainsKey(id) ? crown[id] : 0, id => crown[id]--), "crown gated until spent >= 27");
        s.AllocateCombatNormal("combat.fire.r10.c0", 3); s.AllocateCombatNormal("combat.fire.r11.c0", 3);
        Check(s.CombatPointsSpent(CombatTree.Fire) == 27 && s.TryUnlockCombatKey("CK-fire-15-0", id => crown.ContainsKey(id) ? crown[id] : 0, id => crown[id]--), "crown unlocks at spent 27 with matching spec");
        Check(s.EffectiveRank("CK-fire-15-0") == 1, "crown key effective 1");

        // ---- gear: normal cap 3 + gear +3 = 6; zero gear on key/infinite/alchemy ----
        var gearState = new TalentState { TalentPoints = 10 };
        gearState.AllocateCombatNormal("combat.fire.r06.c0", 3);
        gearState.SetGearBonuses(new Dictionary<string, int> { ["combat.fire.r06.c0"] = 3, ["TS01"] = 3, ["CK-fire-4-0"] = 2, ["combat.mobility.inf.c2"] = 5 });
        Check(gearState.EffectiveRank("combat.fire.r06.c0") == 6, "normal cap3 + gear3 = effective 6");
        Check(gearState.EffectiveRank("TS01") == 0 && gearState.EffectiveRank("CK-fire-4-0") == 0 && gearState.EffectiveRank("combat.mobility.inf.c2") == 0, "gear never boosts alchemy/key/infinite nodes");
        var gearCap = new TalentState { TalentPoints = 10 };
        gearCap.AllocateCombatNormal("combat.fire.r06.c0", 1);
        gearCap.SetGearBonuses(new Dictionary<string, int> { ["combat.fire.r06.c0"] = 5 });
        Check(gearCap.EffectiveRank("combat.fire.r06.c0") == 4, "gear contribution clamps +3 (base1 + gear3 = 4)");
        var unstudied = new TalentState();
        unstudied.SetGearBonuses(new Dictionary<string, int> { ["combat.fire.r06.c0"] = 3 });
        Check(unstudied.EffectiveRank("combat.fire.r06.c0") == 0, "unstudied node stays 0 despite gear");

        // ---- infinite allocation: INF-A1 (quality-cap-999) + combat infinite (R15) + INF-M3 (mobility 12) ----
        var infA = new TalentState { TalentPoints = 100 };
        Check(!infA.AllocateInfinite("INF-A1", 1, false), "INF-A1 refuses without quality-cap-999");
        Check(infA.AllocateInfinite("INF-A1", 1, true) && infA.EffectiveRank("INF-A1") == 1 && infA.TalentPoints == 99, "INF-A1 allocates with qualityCap999, costs 1 point");
        var infC = new TalentState { TalentPoints = 100 };
        Check(!infC.AllocateInfinite("combat.fire.inf.c0", 1), "combat infinite refuses without R15");
        infC.UnlockedKeys.Add("CK-fire-15-0");
        Check(infC.AllocateInfinite("combat.fire.inf.c0", 1) && infC.EffectiveRank("combat.fire.inf.c0") == 1, "combat infinite allocates after R15");
        var infM = new TalentState { TalentPoints = 100 };
        infM.AllocateCombatNormal("combat.mobility.r01.common", 3); infM.AllocateCombatNormal("combat.mobility.r02.common", 3);
        infM.AllocateCombatNormal("combat.mobility.r03.common", 3); infM.AllocateCombatNormal("combat.mobility.r05.c0", 3);
        Check(infM.CombatPointsSpent(CombatTree.Mobility) == 12 && infM.AllocateInfinite("combat.mobility.inf.c2", 1) && infM.EffectiveRank("combat.mobility.inf.c2") == 1, "INF-M3 allocates at mobility spent 12 with no R15");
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
        Check(NativeTalentGate.Check("TK01", "alchemy", 0, 0, true, 0, -1, gLevel, gKey).StartsWith("ok=alchemy-key"), "v2 gate: alchemy key accepts exact rank thresholds");
        Check(NativeTalentGate.Check("TWK02", "alchemy", 0, 0, true, 0, -1, gLevel, gKey).StartsWith("ok=alchemy-key"), "v2 gate: TWK02 requires TW04>=2 & TW05>=1");
        Check(NativeTalentGate.Check("TWK02", "alchemy", 0, 0, true, 0, -1, id => 1, gKey).StartsWith("locked=alchemy-rank;need=TW04>=2"), "v2 gate: TWK02 rejects rank1 TW04");
        Check(NativeTalentGate.Check("TAK02", "alchemy", 0, 0, true, 0, -1, gLevel, id => false).StartsWith("locked=key-prerequisite;need=TAK01"), "v2 gate: TAK02 requires unlocked TAK01");
        Check(NativeTalentGate.Check("INF-A1", "alchemy", 0, 0, false, 0, -1, gLevel, gKey).StartsWith("locked=quality-cap-999"), "v2 gate: INF-A1 requires QUALITY_CAP_999");
        Check(NativeTalentGate.Check("INF-A1", "alchemy", 0, 0, false, 0, -1, gLevel, id => id == "QUALITY_CAP_999").StartsWith("ok=alchemy-infinite"), "v2 gate: INF-A1 accepts quality-cap-999 key");
        Check(NativeTalentGate.Check("combat.fire.r01.common", "fire", 1, 0, false, 0, -1, gLevel, gKey).StartsWith("ok=combat-row-gate"), "v2 gate: r01 normal needs spent 0");
        Check(NativeTalentGate.Check("combat.fire.r03.common", "fire", 3, 0, false, 3, -1, gLevel, gKey).StartsWith("locked=tree-points;need=4"), "v2 gate: r03 normal needs spent 4");
        Check(NativeTalentGate.Check("CK-fire-4-0", "fire", 4, -1, true, 6, -1, gLevel, gKey).StartsWith("ok=combat-row-gate"), "v2 gate: dawn key accepts spent 6");
        Check(NativeTalentGate.Check("CK-fire-8-0", "fire", 8, 0, true, 12, -1, gLevel, gKey).StartsWith("ok=combat-row-gate"), "v2 gate: star-I accepts spent 12 (no spec lock)");
        Check(NativeTalentGate.Check("CK-fire-12-0", "fire", 12, 0, true, 21, -1, gLevel, gKey).StartsWith("ok=combat-key-specialization"), "v2 gate: star-II accepts spent 21 and sets spec");
        Check(NativeTalentGate.Check("CK-fire-12-1", "fire", 12, 1, true, 21, 0, gLevel, gKey).StartsWith("locked=other-branch-selected"), "v2 gate: star-II other branch locked after spec 0");
        Check(NativeTalentGate.Check("combat.fire.r13.c1", "fire", 13, 1, false, 21, 0, gLevel, gKey).StartsWith("locked=other-branch-selected"), "v2 gate: r13 normal other branch locked");
        Check(NativeTalentGate.Check("CK-fire-15-0", "fire", 15, 0, true, 27, 0, gLevel, gKey).StartsWith("ok=combat-key-specialization"), "v2 gate: crown accepts spent 27 + matching spec");
        Check(NativeTalentGate.Check("CK-fire-15-1", "fire", 15, 1, true, 27, 0, gLevel, gKey).StartsWith("locked=other-branch-selected"), "v2 gate: crown other branch locked");
        Check(NativeTalentGate.Check("combat.fire.inf.c0", "fire", 0, 0, false, 0, -1, gLevel, id => id == "CK-fire-15-0").StartsWith("ok=combat-infinite-r15"), "v2 gate: fire infinite requires any R15");
        Check(NativeTalentGate.Check("combat.fire.inf.c0", "fire", 0, 0, false, 0, -1, gLevel, id => false).StartsWith("locked=combat-infinite-r15"), "v2 gate: fire infinite locked without R15");
        Check(NativeTalentGate.Check("combat.mobility.inf.c2", "mobility", 0, 0, false, 12, -1, gLevel, id => false).StartsWith("ok=combat-infinite-m3"), "v2 gate: INF-M3 needs mobility spent 12, no R15");
        Check(NativeTalentGate.Check("combat.mobility.inf.c2", "mobility", 0, 0, false, 11, -1, gLevel, id => false).StartsWith("locked=infinite-tree-points;need=12"), "v2 gate: INF-M3 locked below mobility 12");
        Check(NativeTalentGate.CheckQualityCap999(id => id == "TW05" ? 1 : 0) && !NativeTalentGate.CheckQualityCap999(id => 0), "v2 gate: #9219 quality-cap-999 requires TW05 >= 1");
        var nativeAlchemy = AlchemyTalentRanks.FromNativeProgress(id => id == "TW05" ? 2 : id == "TS01" ? 5 : 0, id => id == "TWK02");
        Check(nativeAlchemy.TW05 == 2 && nativeAlchemy.TS01 == 5 && nativeAlchemy.TWK02 == 1 && nativeAlchemy.TW04 == 0, "v1.2 native progress adapter maps ordinary completed levels and effective key flags without legacy wallet");
        Check(WorkshopTalentPolicy.ManagedBufferStackCap(64, 0) == 64 && WorkshopTalentPolicy.ManagedBufferStackCap(64, 5) == 164, "v2 TW03: managed buffer stack cap adds +20 per native rank (base64: rank0=64, rank5=164)");
        int bp = 0, extra = 0; for (int i = 0; i < 9; i++) WorkshopTalentPolicy.ApplyBatchCompletion(ref bp, 1, true, out extra); Check(bp == 9 && extra == 0, "v1.2 TW04: rank1 auto completions 1..9 accumulate 9 points with no extra output yet");
        WorkshopTalentPolicy.ApplyBatchCompletion(ref bp, 1, true, out extra); Check(bp == 0 && extra == 1, "v1.2 TW04: rank1 tenth automatic completion requests one extra output and deducts 10 points");
        bp = 9; WorkshopTalentPolicy.ApplyBatchCompletion(ref bp, 2, true, out extra); Check(bp == 1 && extra == 1, "v1.2 TW04: rank2 at progress9 -> 11 requests one extra, keeps 1");
        WorkshopTalentPolicy.ApplyBatchCompletion(ref bp, 5, false, out extra); Check(bp == 1 && extra == 0, "v1.2 TW04: manual completion neither adds nor clears automatic batch progress");
        bp = 9; WorkshopTalentPolicy.ApplyBatchCompletion(ref bp, 15, true, out extra); Check(bp == 4 && extra == 2, "v1.2 TW04: outstanding accumulated rank points may pay multiple extras in one automatic completion (9+15 -> +2, remainder4; ranks capped externally)");
        Check(WorkshopTalentPolicy.AutoCycleTicks(100, 0, 40) == 100 && WorkshopTalentPolicy.AutoCycleTicks(100, 1, 40) == 90 && WorkshopTalentPolicy.AutoCycleTicks(100, 5, 40) == 50, "v2 TW01: automatic cycle time reduces 10%/rank then floors; minPct40 gives 100->90..50 at ranks0/1/5");
        Check(WorkshopTalentPolicy.AutoCycleTicks(7, 3, 40) == 4 && WorkshopTalentPolicy.AutoCycleTicks(1000, 99, 60) == 600, "v2 TW01: fractional result floors (7*70%=4) and configured minimum percentage clamps high ranks (min60 ->60%)");
        Check(WorkshopTalentPolicy.AutoPower(100, 0, 40) == 100 && WorkshopTalentPolicy.AutoPower(100, 1, 40) == 88 && WorkshopTalentPolicy.AutoPower(100, 5, 40) == 40, "v2 TW02: automatic power reduces 12%/rank then floors; minPct40 gives 100->88..40 at ranks0/1/5");
        Check(WorkshopTalentPolicy.AutoPower(39, 2, 40) == 29 && WorkshopTalentPolicy.AutoPower(1000, 99, 50) == 500, "v2 TW02: fractional result floors (39*76%=29) and configured minimum percentage clamps high ranks (min50 ->50%)");
        Check(WorkshopTalentPolicy.AutoCycleTicks(1000, 99) == 250 && WorkshopTalentPolicy.AutoPower(1000, 99) == 250 && WorkshopTalentPolicy.AutoCycleTicks(1000, 5) == 500 && WorkshopTalentPolicy.AutoPower(1000, 5) == 400, "v2 final TW01/TW02 config: MinTimePct=25%, MinPowerPct=25%; base1000 rank5 gives500/400, high rank floors at250");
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
        Check(NativeTalentEffectiveRanks.CombatNormal(3, 3, 3) == 6 && NativeTalentEffectiveRanks.CombatNormal(1, 3, 2) == 3, "v2 effective rank: combat base3+gear3 -> 6 (cap), base1+gear2 -> 3");
        Check(NativeTalentEffectiveRanks.CombatNormal(3, 3, 5) == 6 && NativeTalentEffectiveRanks.CombatNormal(3, 3, -4) == 3 && NativeTalentEffectiveRanks.CombatNormal(9, 3, 3) == 6, "v2 effective rank: gear total clamps +3, negative ignored, native base clamped to max3");
        Check(NativeTalentEffectiveRanks.CombatNormal(0, 3, 3) == 0 && NativeTalentEffectiveRanks.OrdinaryWithoutGear(5, 3) == 3 && NativeTalentEffectiveRanks.OrdinaryWithoutGear(99, 3) == 3, "v2 effective rank: unstudied stays 0; alchemy ignores gear and clamps to max3");
        Check(NativeTalentEffectiveRanks.Key(true) == 1 && NativeTalentEffectiveRanks.Key(false) == 0, "v2 effective rank: key nodes binary");
        Check(NativeTalentEffectiveRanks.CombatInfinite(5, 40) == 5 && NativeTalentEffectiveRanks.CombatInfinite(99, 40) == 40, "v2 effective rank: infinite clamps to own max, zero gear");
        const string gearProbe = "combat.fire.r06.c0"; var loadout = new EquipLoadout(); var probes = GearCatalog.Variants.Where(v => v.Bonuses.Any(b => b.NodeId == gearProbe)).GroupBy(v => v.Slot).Select(g => g.First()).ToList();
        foreach (var pv in probes) loadout.Equip(pv);
        var gearSums = loadout.ComputeNodeBonuses(); int rawGear; gearSums.TryGetValue(gearProbe, out rawGear);
        int expectedEffective = rawGear > 0 ? 1 + Math.Min(3, rawGear) : 1;
        var nativeMap = new Dictionary<string, int> { [gearProbe] = 1, ["combat.fire.r02.common"] = 0, ["combat.survival.r05.c1"] = 5 }; var combatTable = NativeTalentEffectiveRanks.BuildCombatNormalTable(nativeMap.Keys, id => nativeMap[id], gearSums);
        Check(probes.Count > 0 && rawGear > 0 && combatTable[gearProbe] == expectedEffective && combatTable["combat.fire.r02.common"] == 0 && combatTable["combat.survival.r05.c1"] == 3, "v2 effective table: real GearCatalog probe has positive bonus; studied node cap applies; unstudied stays0; base5 clamps to max3");
        var stripped = new EquipLoadout(); var strippedSums = stripped.ComputeNodeBonuses();
        Check(NativeTalentEffectiveRanks.ForCombatNode(gearProbe, 3, gearSums) == 3 + Math.Min(3, rawGear) && NativeTalentEffectiveRanks.ForCombatNode(gearProbe, 3, strippedSums) == 3, "v2 effective table: equip bonus raises studied base3, empty loadout restores base3");
        Check(TalentExperienceLedger.TotalExperienceForLevel(1) == 0 && TalentExperienceLedger.TotalExperienceForLevel(2) == 100 && TalentExperienceLedger.TotalExperienceForLevel(3) == 235, "v1.3 XP curve migrated from Dot: L1=0,L2=100,L3=235");
        Check(TalentExperienceLedger.LevelForExperience(0) == 1 && TalentExperienceLedger.LevelForExperience(99) == 1 && TalentExperienceLedger.LevelForExperience(100) == 2 && TalentExperienceLedger.LevelForExperience(234) == 2 && TalentExperienceLedger.LevelForExperience(235) == 3, "v1.3 XP levels: thresholds100/235 advance exactly one level");
        Check(TalentExperienceLedger.MaximumLevel == 100000, "v2 XP: unlimited maximum level 100000");
        long xp1000 = TalentExperienceLedger.TotalExperienceForLevel(1000);
        Check(xp1000 == 17547435L && xp1000 < int.MaxValue, "v2 XP: TotalExperienceForLevel(1000) = 17,547,435 (below int.MaxValue)");
        long xpOverflow = TalentExperienceLedger.TotalExperienceForLevel(50000);
        Check(xpOverflow > int.MaxValue, "v2 XP: TotalExperienceForLevel(50000) exceeds int.MaxValue -> long required");
        Check(TalentExperienceLedger.LevelForExperience((int)xp1000) == 1000, "v2 XP: LevelForExperience(TotalForLevel(1000)) round-trips to level 1000");
        Check(TalentExperienceLedger.AddExperienceClamped(0, 100) == 100 && TalentExperienceLedger.AddExperienceClamped(int.MaxValue - 5, 100) == int.MaxValue, "v2 XP: AddExperienceClamped clamps at int.MaxValue");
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
            ["combat.fire.r01.common"] = 2, ["combat.fire.r02.common"] = 5, ["combat.fire.r03.common"] = 3,
            ["combat.survival.r01.common"] = 4, ["combat.survival.r02.common"] = 5, ["combat.survival.r03.common"] = 2,
            ["combat.mobility.r01.common"] = 8, ["combat.mobility.r02.common"] = 4, ["combat.mobility.r03.common"] = 3,
            ["combat.fire.r01.c0"] = 99, ["TW05"] = 5 });
        Check(cm.WeaponDamagePct == 8 && cm.WeaponEnergyCostPct == -25 && cm.WeaponFireRatePct == 9, "v2 common combat modifiers: fire damage/cost/rate use effective rank");
        Check(cm.MaxHpPct == 20 && cm.ShieldCapacityPct == 30 && cm.ShieldRechargePct == 12 && cm.WalkSpeedPct == 32 && cm.FlightSpeedPct == 16 && cm.WarpSpeedPct == 9, "v2 common combat modifiers: survival/mobility totals exact");
        var cmEmpty = NativeCombatModifiers.Evaluate(null);
        Check(NativeCombatModifiers.PerRankEffects.Count == 9 && cmEmpty.WeaponDamagePct == 0, "v2 common combat modifiers: exactly 9 mapped terms; null produces zero");
        Check(TalentTechPolicy.EffectiveCombatNormalRank(3, 3, 3) == 6, "v2: cap3 node with gear+3 has effective rank6");
        Check(TalentTechPolicy.EffectiveCombatNormalRank(3, 3, 0) == 3, "v2: removing gear returns effective rank to base3");
        Check(TalentTechPolicy.EffectiveCombatNormalRank(3, 3, 9) == 6 && TalentTechPolicy.EffectiveCombatNormalRank(3, 3, -2) == 3, "v2: gear contribution clamps to +0..+3");
        Check(TalentTechPolicy.EffectiveCombatNormalRank(0, 3, 3) == 0, "v2: gear cannot activate unresearched native technology");
        Check(TalentTechPolicy.EffectiveCombatNormalRank(9, 3, 0) == 3, "v2: base research beyond MaxLevel is clamped");
        Check(TalentTechPolicy.EffectiveAlchemyNormalRank(3, 3) == 3 && TalentTechPolicy.EffectiveAlchemyNormalRank(0, 3) == 0, "v2: alchemy ordinary ranks use native base only");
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

        // Step B2: explicit catalyst item consumption (catalyst present / absent / legacy empty id).
        Func<AlchemyInventory> newCatalystInv = () =>
        {
            var ci = newEngineInventory(); int cr;
            ci.Add(new AlchemyStack("alchemy.base.tuning-catalyst", 2, 90, new[] { "mist_echo" }), 100, out cr);
            ci.Add(new AlchemyStack("alchemy.base.tuning-catalyst", 1, 95, new[] { "mist_crystal" }), 100, out cr);
            return ci;
        };
        var catInv = newCatalystInv();
        var catReq = buildReq(); catReq.CatalystActive = true; catReq.CatalystItemId = "alchemy.base.tuning-catalyst";
        var catRes = AlchemyWorkshopEngine.Execute(catInv, catReq);
        Check(catRes.Success && catRes.Consumed.Count(s => s.ItemId == "alchemy.base.tuning-catalyst") == 1
            && catRes.Consumed.First(s => s.ItemId == "alchemy.base.tuning-catalyst").Count == 1
            && catInv.GetCount("alchemy.base.tuning-catalyst", 95, new[] { "mist_crystal" }) == 0
            && catInv.GetCount("alchemy.base.tuning-catalyst", 90, new[] { "mist_echo" }) == 2,
            "Step B2 catalyst: explicit CatalystItemId consumes exactly 1 highest-quality catalyst and includes it in result.Consumed");

        var noCatInv = newEngineInventory();
        var noCatReq = buildReq(); noCatReq.CatalystActive = true; noCatReq.CatalystItemId = "alchemy.base.tuning-catalyst";
        var noCatRes = AlchemyWorkshopEngine.Execute(noCatInv, noCatReq);
        Check(!noCatRes.Success && noCatRes.Error == "insufficient_catalyst:alchemy.base.tuning-catalyst"
            && noCatInv.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }) == 5
            && noCatInv.GetCount("carrier.elite.crystal", 70, new[] { "mist_crystal" }) == 3
            && noCatInv.GetCount("mat.boss.essence", 60, new string[0]) == 4,
            "Step B2 catalyst: missing catalyst fails with insufficient_catalyst:<id> and leaves inventory unchanged");

        var legacyCatInv = newEngineInventory();
        var legacyCatReq = buildReq(); legacyCatReq.CatalystActive = true; legacyCatReq.CatalystItemId = string.Empty;
        var legacyCatRes = AlchemyWorkshopEngine.Execute(legacyCatInv, legacyCatReq);
        Check(legacyCatRes.Success && legacyCatRes.Consumed.All(s => s.ItemId != "alchemy.base.tuning-catalyst"),
            "Step B2 catalyst: legacy empty CatalystItemId with CatalystActive still succeeds without consuming any catalyst item");

        var inv0 = newEngineInventory(); var inv1 = newEngineInventory();
        var reqTw0 = buildReq(); reqTw0.QualityCap = 999; reqTw0.Talents = new AlchemyTalentRanks();
        var reqTw1 = buildReq(); reqTw1.QualityCap = 999; reqTw1.Talents = new AlchemyTalentRanks { TW05 = 1 };
        var rTw0 = AlchemyWorkshopEngine.Execute(inv0, reqTw0); var rTw1 = AlchemyWorkshopEngine.Execute(inv1, reqTw1);
        Check(rTw0.Success && rTw1.Success && rTw1.Quality == rTw0.Quality + 5 && rTw0.Quality < 999, "v1.7 workshop engine: TW05 effective rank1 adds +5 quality before cap (same request, cap999)");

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
        Check(!a1.Success && a1.InProgress && a1.ProgressTicks == 1 && !a2.Success && a2.ProgressTicks == 2 && !a3.Success && a3.ProgressTicks == 3 && !a4.Success && a4.ProgressTicks == 4 && a1.RequiredTicks == 5,
            "v1.8 auto cycle: unmodified base ticks accumulate deterministically when TW01 rank is 0");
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

    private static void AlchemyWave4Tests()
    {
        Func<AlchemySynthesisRequest> autoRequestFactory = () => new AlchemySynthesisRequest
        {
            RecipeKey = "wave4.auto.tw01", ProductItemId = "workshop.auto.tw01.product", Panel = PanelTemplate.Standard(3),
            Materials = new List<AlchemyMaterialUse>
            {
                new AlchemyMaterialUse { Id = "m0", ItemId = "carrier.elite.echo", Quality = 80, Traits = new List<string> { "mist_echo" } },
                new AlchemyMaterialUse { Id = "m1", ItemId = "carrier.elite.crystal", Quality = 70, Traits = new List<string> { "mist_crystal" } },
            },
            Placements = new List<AlchemyPlacement>
            {
                new AlchemyPlacement { MaterialId = "m0", PieceCode = "5200000000", Row = 0, Col = 0 },
                new AlchemyPlacement { MaterialId = "m1", PieceCode = "1100000000", Row = 0, Col = 1 },
            },
            BaseStackCap = 100, QualityCap = 100, Talents = new AlchemyTalentRanks(),
        };
        Func<AlchemyInventory> autoInventoryFactory = () =>
        {
            var inv = new AlchemyInventory(); int remainder;
            inv.Add(new AlchemyStack("carrier.elite.echo", 10, 80, new[] { "mist_echo" }), 100, out remainder);
            inv.Add(new AlchemyStack("carrier.elite.crystal", 5, 70, new[] { "mist_crystal" }), 100, out remainder);
            return inv;
        };

        var scheme5 = AlchemyScheme.Capture(autoRequestFactory(), true, 5, 500);
        var tw01Ranks = new AlchemyTalentRanks { TW01 = 1 };
        Check(AlchemyAutoCycleEngine.EffectiveCycleTicks(scheme5, new AlchemyTalentRanks()) == 5
            && AlchemyAutoCycleEngine.EffectiveCycleTicks(scheme5, tw01Ranks) == 4
            && scheme5.BaseCycleTicks == 5,
            "wave4 TW01: automatic cycle helper reduces base 5 ticks to 4 at rank1 and leaves stored base ticks unchanged");
        var tw01Inv = autoInventoryFactory(); int progress = 0; AlchemyAutoCycleOutcome outcome = null;
        for (int tick = 0; tick < 3; tick++)
        {
            outcome = AlchemyAutoCycleEngine.Advance(tw01Inv, scheme5, tw01Ranks, 100, true, true, 0, progress, 0);
            progress = outcome.ProgressTicks;
        }
        bool heldAtThree = outcome != null && !outcome.Success && outcome.InProgress && outcome.ProgressTicks == 3 && outcome.RequiredTicks == 4;
        outcome = AlchemyAutoCycleEngine.Advance(tw01Inv, scheme5, tw01Ranks, 100, true, true, 0, progress, 0);
        Check(heldAtThree && outcome.Success && outcome.CycleCompleted && outcome.RequiredTicks == 4,
            "wave4 TW01: Advance exposes reduced required ticks and completes on tick 4 instead of base tick 5");

        Check(AlchemyAutoCycleEngine.EffectiveCyclePower(scheme5, new AlchemyTalentRanks()) == 500
            && AlchemyAutoCycleEngine.EffectiveCyclePower(scheme5, new AlchemyTalentRanks { TW02 = 5 }) == 200
            && scheme5.BaseCyclePower == 500,
            "wave4 TW02: effective power helper reduces 500 kW to 200 kW at rank5 while stored base power stays 500");
        var clampScheme = AlchemyScheme.Capture(autoRequestFactory(), true, 1000, 1000);
        Check(AlchemyAutoCycleEngine.EffectiveCycleTicks(clampScheme, new AlchemyTalentRanks { TW01 = 99 }) == 250
            && AlchemyAutoCycleEngine.EffectiveCyclePower(clampScheme, new AlchemyTalentRanks { TW02 = 99 }) == 250
            && AlchemyAutoCycleEngine.EffectiveCycleTicks(clampScheme, new AlchemyTalentRanks { TW01 = 5 }) == 500
            && AlchemyAutoCycleEngine.EffectiveCyclePower(clampScheme, new AlchemyTalentRanks { TW02 = 5 }) == 400,
            "wave4 TW01/TW02: 25% clamp applies before flooring (1000@rank99->250, 1000@rank5->500/400)");
        var minimumScheme = AlchemyScheme.Capture(autoRequestFactory(), true, 1, 1);
        Check(AlchemyAutoCycleEngine.EffectiveCycleTicks(minimumScheme, new AlchemyTalentRanks { TW01 = 99 }) == 1
            && AlchemyAutoCycleEngine.EffectiveCyclePower(minimumScheme, new AlchemyTalentRanks { TW02 = 99 }) == 1
            && AlchemyAutoCycleEngine.EffectiveCycleTicks(minimumScheme, new AlchemyTalentRanks { TW01 = 99 }) == 1,
            "wave4 TW01/TW02: positive base still keeps at least 1 tick and 1 kW after 25% clamp and floor");

        var manualBaseReq = autoRequestFactory(); manualBaseReq.Talents = new AlchemyTalentRanks();
        var manualReducedReq = autoRequestFactory(); manualReducedReq.Talents = new AlchemyTalentRanks { TW01 = 3, TW02 = 3 };
        var manualBaseInv = autoInventoryFactory(); var manualReducedInv = autoInventoryFactory();
        var manualBase = AlchemyWorkshopEngine.Execute(manualBaseInv, manualBaseReq);
        var manualReduced = AlchemyWorkshopEngine.Execute(manualReducedInv, manualReducedReq);
        Check(manualBase.Success && manualReduced.Success
            && manualBase.Quality == manualReduced.Quality && manualBase.OutputCount == manualReduced.OutputCount
            && manualBase.ExtraOutputs == manualReduced.ExtraOutputs && manualBase.FusionCount == manualReduced.FusionCount
            && manualBase.FinalTraits.SequenceEqual(manualReduced.FinalTraits)
            && manualBaseInv.GetTotalOfItem("carrier.elite.echo") == manualReducedInv.GetTotalOfItem("carrier.elite.echo")
            && manualBaseInv.GetTotalOfItem("carrier.elite.crystal") == manualReducedInv.GetTotalOfItem("carrier.elite.crystal"),
            "wave4 manual alchemy: native TW01/TW02 ranks do not alter manual quality, traits, outputs or material consumption");

        IReadOnlyList<AlchemyRecipe> all = AlchemyRecipeCatalog.All;
        Check(all.Count == 31 && all.Count(r => r.IsVoucher) == 28
            && all.Count(r => r.Category == AlchemyRecipeCategory.BaseIntermediate) == 2
            && all.Count(r => r.Category == AlchemyRecipeCategory.Catalyst) == 1
            && all.Select(r => r.RecipeKey).Distinct(StringComparer.Ordinal).Count() == all.Count
            && all.Select(r => r.OutputItemId).Distinct(StringComparer.Ordinal).Count() == all.Count,
            "wave4 catalog: 28 unique voucher recipes plus 3 representative base/intermediate/catalyst drafts, unique keys and outputs");
        Check(all.All(r => !string.IsNullOrEmpty(r.NameZh) && !string.IsNullOrEmpty(r.NoteZh) && r.NoteZh.Contains("A阶段正式配方") && !r.NameZh.Contains("草稿")
            && !r.NoteZh.Contains("草稿") && !r.NoteZh.Contains("过渡值") && !r.NoteZh.Contains("非定稿") && !r.NoteZh.Contains("未定稿")
            && r.BaseCycleTicks >= 1 && r.BaseCyclePower >= 1 && r.BaseMaterialSlots >= 1 && r.BaseStackCap >= 1 && r.CatalystBonus >= 0),
            "wave4 catalog: every entry has finalized v0.7.0 metadata without draft wording and positive cycle/power/slot/cap numbers");
        Check(all.All(r => HasAnyHint(r.Panel)),
            "wave4 catalog: all 31 recipes carry at least one hint on their 3x3 board");

        var dawn = all.Where(r => r.IsVoucher && r.OutputItemId.EndsWith(".dawn", StringComparison.Ordinal)).ToList();
        var star = all.Where(r => r.IsVoucher && r.OutputItemId.EndsWith(".star", StringComparison.Ordinal)).ToList();
        var crown = all.Where(r => r.IsVoucher && r.OutputItemId.EndsWith(".crown", StringComparison.Ordinal)).ToList();
        var expectedCombatKeys = new HashSet<string>(CombatTalentCatalog.Keys.Select(k => k.ItemId), StringComparer.Ordinal);
        var actualCombatKeys = new HashSet<string>(all.Where(r => r.IsVoucher && r.OutputItemId.StartsWith("key.combat.", StringComparison.Ordinal)).Select(r => r.OutputItemId), StringComparer.Ordinal);
        var expectedAlchemyKeys = new HashSet<string>(AlchemyTalentCatalog.All.Where(n => n.IsKey).Select(n => n.KeyItemId), StringComparer.Ordinal);
        var actualAlchemyKeys = new HashSet<string>(all.Where(r => r.IsVoucher && r.OutputItemId.StartsWith("key.alch.", StringComparison.Ordinal)).Select(r => r.OutputItemId), StringComparer.Ordinal);
        Check(dawn.Count == 3 && star.Count == 9 && crown.Count == 9
            && expectedCombatKeys.SetEquals(actualCombatKeys) && expectedAlchemyKeys.SetEquals(actualAlchemyKeys),
            "wave4 catalog: 3 Dawn Dew, 9 Star Pacts, 9 Crowns and all 7 alchemy key vouchers exactly cover the native key rosters");
        Check(crown.All(r => r.RequiresQualityCap999 && r.ForbidsBossCoreConsumption)
            && all.Count(r => r.RequiresQualityCap999) == 9
            && all.All(r => r.RequiredFixedInputs.All(f => f.ItemId != DarkFogCatalog.BossEquipmentEssenceId && !ItemUsagePolicy.IsBossTraitCarrier(f.ItemId))),
            "wave4 catalog: all 9 Crowns require the 999 quality-cap tech and forbid Boss essence/Boss trait-core inputs");
        Check(dawn.All(r => r.BaseCycleTicks == 240 && r.BaseMaterialSlots == 2 && r.CatalystBonus == 1)
            && star.All(r => r.BaseCycleTicks == 360 && r.BaseMaterialSlots == 3 && r.CatalystBonus == 2)
            && crown.All(r => r.BaseCycleTicks == 600 && r.BaseMaterialSlots == 4 && r.CatalystBonus == 3)
            && dawn.Min(r => r.BaseCycleTicks) < star.Min(r => r.BaseCycleTicks) && star.Min(r => r.BaseCycleTicks) < crown.Min(r => r.BaseCycleTicks),
            "wave4 catalog: dawn < star < crown produce progressive BaseCycleTicks, BaseMaterialSlots and CatalystBonus");

        AlchemyRecipe prism = all.Single(r => r.OutputItemId == "key.alch.calibration_prism");
        TalentNodeDef twk02; AlchemyTalentCatalog.TryGet("TWK02", out twk02);
        Check(prism.RequiresPrismResearch && twk02 != null && twk02.KeyItemId == prism.OutputItemId
            && all.Count(r => r.RequiresPrismResearch) == 1 && prism.Category == AlchemyRecipeCategory.Voucher,
            "wave4 catalog: TWK02 calibration prism is a voucher recipe gated by completed prism research");
        AlchemyRecipe codex = all.Single(r => r.OutputItemId == "key.alch.fusion_codex");
        var fixedIds = codex.RequiredFixedInputs.Select(f => f.ItemId + "x" + f.Count).OrderBy(s => s, StringComparer.Ordinal).ToArray();
        Check(fixedIds.SequenceEqual(new[] { "carrier.elite.crystalx1", "carrier.elite.echox1" })
            && codex.RequiredFixedInputs.Count == 2,
            "wave4 catalog: TAK02 fusion codex has fixed elite echo x1 and elite crystal x1 inputs");

        Check(all.All(r => r.RequiredFixedInputs.All(f => ItemUsagePolicy.CanUse(f.ItemId, ItemUsage.AlchemyRecipe)))
            && all.Where(r => r.IsVoucher).All(r => ItemUsagePolicy.CanUse(r.OutputItemId, ItemUsage.TalentUnlock))
            && all.Where(r => !r.IsVoucher).All(r => ItemUsagePolicy.CanUse(r.OutputItemId, ItemUsage.AlchemyRecipe)),
            "wave4 catalog: fixed inputs satisfy AlchemyRecipe usage policy; voucher outputs are TalentUnlock keys; draft outputs are ordinary recipe items");
        Check(all.All(r => r.Panel != null && r.Panel.Width == 3 && r.Panel.Height == 3 && r.Panel.TotalCells == 9)
            && all.Any(r => r.Panel.HintAt(0, 0) == ElementCode.Fire) && all.Any(r => r.Panel.HintAt(1, 1) == ElementCode.Light),
            "wave4 catalog: all panels are valid 3x3 boards and the representative drafts exercise hint-board support");
        var baseRecipes = all.Where(r => !r.IsVoucher).ToList();
        AlchemyRecipe neutralizer = all.Single(r => r.OutputItemId == "alchemy.base.neutralizer");
        AlchemyRecipe essence = all.Single(r => r.OutputItemId == "alchemy.base.essence");
        AlchemyRecipe tuningCatalyst = all.Single(r => r.OutputItemId == "alchemy.base.tuning-catalyst");
        Check(baseRecipes.Count == 3 && baseRecipes.All(r => r.OutputItemId.StartsWith("alchemy.base.", StringComparison.Ordinal)
                && r.NoteZh.Contains("A阶段正式配方") && !r.NameZh.Contains("草稿"))
            && neutralizer.NameZh == "中和剂" && essence.NameZh == "五色精华" && tuningCatalyst.NameZh == "调律催化剂",
            "wave4 catalog: the 3 base recipes use formal names and A-stage finalized notes");
        Check(neutralizer.BaseCycleTicks == 180 && essence.BaseCycleTicks == 300 && tuningCatalyst.BaseCycleTicks == 360
            && neutralizer.BaseCycleTicks < essence.BaseCycleTicks && essence.BaseCycleTicks < tuningCatalyst.BaseCycleTicks
            && neutralizer.BaseMaterialSlots == 2 && essence.BaseMaterialSlots == 3 && tuningCatalyst.BaseMaterialSlots == 2
            && neutralizer.CatalystBonus == 0 && essence.CatalystBonus == 1 && tuningCatalyst.CatalystBonus == 0,
            "wave4 catalog: base recipes use finalized 180/300/360 cycle progression and 2/3/2 slots with 0/1/0 catalyst bonus");
        AlchemyRecipe byKey; AlchemyRecipe byOutput; string missingError;
        Check(AlchemyRecipeCatalog.TryGet(prism.RecipeKey, out byKey) && ReferenceEquals(byKey, prism)
            && AlchemyRecipeCatalog.TryGetByOutput(prism.OutputItemId, out byOutput) && ReferenceEquals(byOutput, prism)
            && !AlchemyRecipeCatalog.TryGet("missing", out byKey) && !AlchemyRecipeCatalog.TryValidateUse(null, null, true, true, out missingError)
            && missingError == "no_recipe",
            "wave4 catalog: lookup by stable key/output works and invalid recipe validation is rejected");

        AlchemySynthesisRequest crownReq = new AlchemySynthesisRequest
        {
            Panel = crown[0].Panel,
            Materials = new List<AlchemyMaterialUse> { new AlchemyMaterialUse { Id = "m0", ItemId = "carrier.elite.echo", Quality = 80 } },
            Placements = new List<AlchemyPlacement> { new AlchemyPlacement { MaterialId = "m0", PieceCode = "1200000000", Row = 0, Col = 0 } },
        };
        string err;
        bool crownWrongCap = AlchemyRecipeCatalog.TryValidateUse(crown[0], crownReq, false, true, out err);
        string crownWrongCapError = err;
        bool crownOk = AlchemyRecipeCatalog.TryValidateUse(crown[0], crownReq, true, true, out err);
        AlchemySynthesisRequest bossReq = new AlchemySynthesisRequest
        {
            Panel = crown[0].Panel,
            Materials = new List<AlchemyMaterialUse> { new AlchemyMaterialUse { Id = "b0", ItemId = "carrier.boss.echo", Quality = 100, Traits = new List<string> { "boss_origin_echo" } } },
            Placements = new List<AlchemyPlacement> { new AlchemyPlacement { MaterialId = "b0", PieceCode = "5200000000", Row = 0, Col = 0 } },
        };
        bool bossBlocked = !AlchemyRecipeCatalog.TryValidateUse(crown[0], bossReq, true, true, out err) && err == "boss_core_forbidden";
        AlchemySynthesisRequest essenceReq = new AlchemySynthesisRequest
        {
            Panel = crown[0].Panel,
            Materials = new List<AlchemyMaterialUse> { new AlchemyMaterialUse { Id = "e0", ItemId = "mat.boss.essence", Quality = 100 } },
            Placements = new List<AlchemyPlacement> { new AlchemyPlacement { MaterialId = "e0", PieceCode = "1100000000", Row = 0, Col = 0 } },
        };
        bool essenceBlocked = !AlchemyRecipeCatalog.TryValidateUse(crown[0], essenceReq, true, true, out err) && err == "boss_core_forbidden";
        Check(!crownWrongCap && crownWrongCapError == "quality_cap_999_required" && crownOk && bossBlocked && essenceBlocked,
            "wave4 catalog validation: Crown rejects missing 999 cap and Boss core/essence placed inputs, accepts a valid elite-only request");

        AlchemyRecipe prismSame = prism;
        string prismErr;
        bool prismLocked = !AlchemyRecipeCatalog.TryValidateUse(prism, new AlchemySynthesisRequest
        {
            Panel = prism.Panel,
            Materials = new List<AlchemyMaterialUse> { new AlchemyMaterialUse { Id = "m0", ItemId = "carrier.elite.echo", Quality = 80 } },
            Placements = new List<AlchemyPlacement> { new AlchemyPlacement { MaterialId = "m0", PieceCode = "1200000000", Row = 0, Col = 0 } },
        }, false, false, out prismErr) && prismErr == "prism_research_required";
        bool prismOk = AlchemyRecipeCatalog.TryValidateUse(prismSame, new AlchemySynthesisRequest
        {
            Panel = prism.Panel,
            Materials = new List<AlchemyMaterialUse> { new AlchemyMaterialUse { Id = "m0", ItemId = "carrier.elite.echo", Quality = 80 } },
            Placements = new List<AlchemyPlacement> { new AlchemyPlacement { MaterialId = "m0", PieceCode = "1200000000", Row = 0, Col = 0 } },
        }, false, true, out prismErr);
        Check(prismLocked && prismOk, "wave4 catalog validation: TWK02 prism requires completed prism research and passes once unlocked");

        AlchemySynthesisRequest allFixedReq = new AlchemySynthesisRequest
        {
            Panel = codex.Panel,
            Materials = new List<AlchemyMaterialUse>
            {
                new AlchemyMaterialUse { Id = "e", ItemId = "carrier.elite.echo", Quality = 80 },
                new AlchemyMaterialUse { Id = "c", ItemId = "carrier.elite.crystal", Quality = 70 },
            },
            Placements = new List<AlchemyPlacement>
            {
                new AlchemyPlacement { MaterialId = "e", PieceCode = "1100000000", Row = 0, Col = 0 },
                new AlchemyPlacement { MaterialId = "c", PieceCode = "1100000000", Row = 0, Col = 1 },
            },
        };
        bool fixedOk = AlchemyRecipeCatalog.TryValidateUse(codex, allFixedReq, true, true, out err);
        var fixedMissingReq = new AlchemySynthesisRequest
        {
            Panel = codex.Panel,
            Materials = allFixedReq.Materials,
            Placements = new List<AlchemyPlacement> { new AlchemyPlacement { MaterialId = "e", PieceCode = "1100000000", Row = 0, Col = 0 } },
        };
        bool fixedMissing = !AlchemyRecipeCatalog.TryValidateUse(codex, fixedMissingReq, true, true, out err) && err == "missing_fixed_input:carrier.elite.crystal";
        var overwrittenReq = new AlchemySynthesisRequest
        {
            Panel = codex.Panel,
            Materials = allFixedReq.Materials,
            Placements = new List<AlchemyPlacement>
            {
                new AlchemyPlacement { MaterialId = "e", PieceCode = "1100000000", Row = 0, Col = 0 },
                new AlchemyPlacement { MaterialId = "c", PieceCode = "1100000000", Row = 0, Col = 0 },
            },
        };
        bool fixedOverwrittenBlocked = !AlchemyRecipeCatalog.TryValidateUse(codex, overwrittenReq, true, true, out err) && err == "missing_fixed_input:carrier.elite.echo";
        Check(fixedOk && fixedMissing && fixedOverwrittenBlocked,
            "wave4 catalog validation: TAK02 requires both fixed elite inputs to survive on the board; missing/overwritten inputs fail");
    }

    private static void AlchemyPieceCatalogTests()
    {
        Check(AlchemyPieceCatalog.PieceCodeForItem("alchemy.base.neutralizer") == "4200110000" && AlchemyPieceCatalog.ShapeNameZhForItem("alchemy.base.neutralizer") == "火·L三★"
            && AlchemyPieceCatalog.PieceCodeForItem("alchemy.base.essence") == "5121010000" && AlchemyPieceCatalog.ShapeNameZhForItem("alchemy.base.essence") == "光·T四★"
            && AlchemyPieceCatalog.PieceCodeForItem("alchemy.base.tuning-catalyst") == "5010121010" && AlchemyPieceCatalog.ShapeNameZhForItem("alchemy.base.tuning-catalyst") == "光·星十字★",
            "piece catalog: the 3 alchemy.base.* items use the formal piece codes and shape names");

        string[] baseItems = { "alchemy.base.neutralizer", "alchemy.base.essence", "alchemy.base.tuning-catalyst" };
        bool basePieceOk = true;
        foreach (string item in baseItems)
        {
            try { ComponentPiece.Parse(AlchemyPieceCatalog.PieceCodeForItem(item)); }
            catch { basePieceOk = false; }
            if (string.IsNullOrEmpty(AlchemyPieceCatalog.ShapeNameZhForItem(item))) basePieceOk = false;
        }
        Check(basePieceOk, "piece catalog: every alchemy.base.* piece code parses via ComponentPiece.Parse and has a non-empty shape name");

        var expectedCarrierCodes = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["carrier.elite.glow"] = "2100000000",
            ["carrier.elite.crystal"] = "1100100000",
            ["carrier.elite.echo"] = "4100100100",
            ["carrier.elite.star"] = "3100110000",
            ["carrier.elite.essence"] = "5010111010",
            ["carrier.boss.echo"] = "5010111010",
            ["carrier.boss.heart"] = "5010111010",
            ["carrier.boss.requiem"] = "5010111010",
        };
        Check(DarkFogCatalog.Carriers.Length == 8 && expectedCarrierCodes.Count == 8
            && DarkFogCatalog.Carriers.All(c => expectedCarrierCodes.ContainsKey(c.ItemId) && AlchemyPieceCatalog.PieceCodeForItem(c.ItemId) == expectedCarrierCodes[c.ItemId]),
            "piece catalog: all 8 DarkFog carriers map to their element-plus-tier piece codes");

        bool carrierPieceOk = true;
        foreach (TraitCarrierDef carrier in DarkFogCatalog.Carriers)
        {
            try { ComponentPiece.Parse(AlchemyPieceCatalog.PieceCodeForItem(carrier.ItemId)); }
            catch { carrierPieceOk = false; }
            if (string.IsNullOrEmpty(AlchemyPieceCatalog.ShapeNameZhForItem(carrier.ItemId))) carrierPieceOk = false;
        }
        Check(carrierPieceOk, "piece catalog: every DarkFog carrier piece code parses via ComponentPiece.Parse and has a non-empty shape name");

        Check(AlchemyPieceCatalog.ShapeNameZhForItem("carrier.elite.glow") == "单格"
            && AlchemyPieceCatalog.ShapeNameZhForItem("carrier.elite.crystal") == "竖二"
            && AlchemyPieceCatalog.ShapeNameZhForItem("carrier.elite.echo") == "竖三"
            && AlchemyPieceCatalog.ShapeNameZhForItem("carrier.elite.star") == "L三"
            && AlchemyPieceCatalog.ShapeNameZhForItem("carrier.elite.essence") == "十字"
            && AlchemyPieceCatalog.ShapeNameZhForItem("carrier.boss.echo") == "十字",
            "piece catalog: carrier tiers map to 单格/竖二/竖三/L三/十字 shape names");

        Check(AlchemyPieceCatalog.PieceCodeForItem("unknown.item") == "5100000000"
            && AlchemyPieceCatalog.ShapeNameZhForItem("unknown.item") == "单格"
            && AlchemyPieceCatalog.PieceCodeForItem(null) == "5100000000"
            && ComponentPiece.Parse(AlchemyPieceCatalog.PieceCodeForItem(null)).Element == ElementCode.Light,
            "piece catalog: unknown and null items fall back to a single light cell");
    }

    private static void CombatStatAggregatorTests()
    {
        var neutral = CombatStatAggregator.Aggregate(null, null, null);
        Check(neutral.EquippedCount == 0 && neutral.SecondaryCount == 0 && neutral.ConstructionDroneBonus == 0 && neutral.AutoPickupRadiusMeters == 0f,
            "combat neutral: zero equipment/secondary/drone/pickup counts");
        Check(!neutral.HasMainCannonGear && !neutral.HasSecondaryGear && !neutral.HasShieldGear && !neutral.HasArmorGear && !neutral.HasThrusterGear,
            "combat neutral: no gear flags");
        Check(AllMultipliersAreOne(neutral), "combat neutral: every *Multiplier == 1.0 (reflection)");
        Check(AllSheetPercentagesZero(neutral), "combat neutral: every *Pct == 0 (reflection)");
        Check(AllSheetFlagsFalse(neutral), "combat neutral: every bool flag false (reflection)");
        Check(AllFinite(neutral), "combat neutral: no NaN/Infinity");
        Check(neutral.KeyFlags != null && !neutral.KeyFlags.IsUnlocked("CK-fire-4-0") && TrueFlagCount(neutral.KeyFlags) == 0, "combat neutral: no key unlocked");
        var neutralEmpty = CombatStatAggregator.Aggregate(new GearVariant[0], new Dictionary<string, int>(StringComparer.Ordinal), new string[0]);
        Check(!SheetDiffers(neutral, neutralEmpty), "combat neutral: empty list/dictionary/collection equals null neutral");
        var neutralSummary = neutral.ToSummaryZh();
        Check(!string.IsNullOrEmpty(neutralSummary) && neutralSummary.Contains("主炮") && neutralSummary.Contains("副炮") && neutralSummary.Contains("护盾") && neutralSummary.Contains("装甲") && neutralSummary.Contains("推进"),
            "combat neutral: ToSummaryZh safe and covers main/secondary/shield/armor/thruster");
        Check(AllMultipliersAreOne(CombatStatAggregator.Neutral), "combat neutral: Neutral property is identity");

        // ---- Gear MK1-3 base performance (gear node bonuses must NOT be applied by the aggregator) ----
        for (int mk = 1; mk <= 3; mk++)
        {
            var main = TestGear("photon_lance", mk);
            var mainSheet = TestAggregate(new[] { main, null, null, null, null });
            Check(mainSheet.HasMainCannonGear && mainSheet.EquippedCount == 1 && mainSheet.SecondaryCount == 0 && !mainSheet.HasSecondaryGear && !mainSheet.HasShieldGear && !mainSheet.HasArmorGear && !mainSheet.HasThrusterGear,
                "main MK" + mk + " fills only slot0");
            Check(Near(mainSheet.MainCannonDamageMultiplier, CombatStatAggregator.MainCannonDamageMkTable[mk - 1])
                && Near(mainSheet.MainCannonRangeMultiplier, 1.0)
                && Near(mainSheet.MainCannonIntervalMultiplier, 1.0) && Near(mainSheet.MainCannonEnergyCostMultiplier, 1.0) && Near(mainSheet.MainCannonEnergyCapacityMultiplier, 1.0),
                "main MK" + mk + " damage base factor, neutral range/interval/energy");

            var secondary = TestGear("barrage_array", mk);
            var secondarySheet = TestAggregate(new[] { null, secondary, null, null, null });
            Check(secondarySheet.HasSecondaryGear && secondarySheet.SecondaryCount == 1 && secondarySheet.EquippedCount == 1 && !secondarySheet.HasMainCannonGear, "secondary MK" + mk + " fills slot1");
            Check(Near(secondarySheet.SecondaryDamageMultiplier, CombatStatAggregator.SecondaryDpsMkTable[mk - 1])
                && Near(secondarySheet.SecondaryFireRateMultiplier, 1.0)
                && Near(secondarySheet.SecondaryRangeMultiplier, CombatStatAggregator.SecondaryRangeMkTable[mk - 1])
                && Near(secondarySheet.SecondaryEnergyCostMultiplier, 1.0),
                "secondary MK" + mk + " DPS/range base factor, neutral rate/energy");

            var shield = TestGear("deflection_shield", mk);
            var shieldSheet = TestAggregate(new[] { null, null, shield, null, null });
            Check(shieldSheet.HasShieldGear && !shieldSheet.HasArmorGear && !shieldSheet.HasThrusterGear && shieldSheet.EquippedCount == 1 && shieldSheet.ShieldUnlocked, "shield MK" + mk + " fills slot2");
            Check(shieldSheet.FlatShieldCapacity == CombatStatAggregator.ShieldFlatCapMkTable[mk - 1]
                && shieldSheet.ShieldAbsorptionPct == (int)CombatStatAggregator.ShieldAbsorptionMkPctTable[mk - 1]
                && Near(shieldSheet.ShieldRadiusMultiplier, 1.0) && Near(shieldSheet.ShieldRechargeMultiplier, 1.0),
                "shield MK" + mk + " flat cap/absorption base values");

            var armor = TestGear("composite_armor", mk);
            var armorSheet = TestAggregate(new[] { null, null, null, armor, null });
            Check(armorSheet.HasArmorGear && !armorSheet.HasShieldGear && armorSheet.EquippedCount == 1, "armor MK" + mk + " fills slot3");
            Check(Near(armorSheet.MaxHpMultiplier, CombatStatAggregator.ArmorHpMkTable[mk - 1])
                && armorSheet.DamageReductionPct == (int)CombatStatAggregator.ArmorDamageReductionMkPctTable[mk - 1],
                "armor MK" + mk + " HP/DR base values");

            var thruster = TestGear("curvature_thruster", mk);
            var thrusterSheet = TestAggregate(new[] { null, null, null, null, thruster });
            Check(thrusterSheet.HasThrusterGear && thrusterSheet.EquippedCount == 1, "thruster MK" + mk + " fills slot4");
            Check(Near(thrusterSheet.FlatWalkSpeed, CombatStatAggregator.ThrusterFlatWalkMkTable[mk - 1])
                && Near(thrusterSheet.WarpSpeedMultiplier, CombatStatAggregator.ThrusterWarpMkTable[mk - 1])
                && Near(thrusterSheet.MoveEnergyCostMultiplier, 1.0) && Near(thrusterSheet.WarpKeepingEnergyCostMultiplier, 1.0) && Near(thrusterSheet.WarpStartEnergyCostMultiplier, 1.0),
                "thruster MK" + mk + " flat walk + warp base values, neutral energy");
        }

        // ---- Effective-rank pipeline: native base + gear, but only for studied nodes; native max 5 + gear 3 = 8 ----
        Check(NativeTalentEffectiveRanks.CombatNormal(0, NativeTalentEffectiveRanks.CombatNormalMaxLevel, 3) == 0, "pipeline: unstudied node stays 0 despite gear+3");
        Check(NativeTalentEffectiveRanks.CombatNormal(2, 5, 3) == 5, "pipeline: base2 + gear3 = 5");
        Check(NativeTalentEffectiveRanks.CombatNormal(5, 5, 3) == 8, "pipeline: native base5 + gear3 = effective 8 (max+3)");
        Check(TalentTechPolicy.EffectiveCombatNormalRank(5, 5, 3) == 8 && TalentTechPolicy.EffectiveCombatNormalRank(3, 5, 99) == 6 && TalentTechPolicy.EffectiveCombatNormalRank(0, 5, 3) == 0,
            "pipeline: TalentTechPolicy allows native5+gear3=8 and caps gear at +3");

        var talentState = new TalentState { TalentPoints = 30 };
        talentState.SetGearBonuses(new Dictionary<string, int>(StringComparer.Ordinal) { ["combat.fire.r06.c0"] = 2, ["combat.fire.r07.c0"] = 3 });
        Check(talentState.EffectiveRank("combat.fire.r06.c0") == 0, "pipeline: gear bonus inactive on unallocated node");
        Check(talentState.AllocateCombatNormal("combat.fire.r06.c0", 1), "pipeline: allocate one rank");
        Check(talentState.EffectiveRank("combat.fire.r06.c0") == 3, "pipeline: base1 + gear2 = effective 3");
        talentState.SetGearBonuses(new Dictionary<string, int>(StringComparer.Ordinal) { ["combat.fire.r11.c0"] = 5 });
        talentState.NormalRanks["combat.fire.r11.c0"] = 3;
        Check(talentState.EffectiveRank("combat.fire.r11.c0") == 6, "pipeline: TalentState helper caps gear contribution at +3");

        var legendaryMain = TestGear("photon_lance", 1, GearRarity.Legendary, 0);
        var loadout = new EquipLoadout();
        loadout.Equip(legendaryMain);
        var gearBonuses = loadout.ComputeNodeBonuses();
        Check(gearBonuses["combat.fire.r06.c0"] == 3 && gearBonuses["combat.fire.r07.c0"] == 2 && gearBonuses["combat.fire.r11.c0"] == 2 && gearBonuses["combat.fire.r12.c0"] == 1,
            "pipeline: legendary tpl0 main yields gear bonus 3/2/2/1");
        var pipelineTable = NativeTalentEffectiveRanks.BuildCombatNormalTable(
            CombatStatAggregator.CanonicalCombatNormalNodeIds,
            id => id == "combat.fire.r06.c0" ? 1 : 0,
            gearBonuses);
        Check(pipelineTable["combat.fire.r06.c0"] == 4 && pipelineTable["combat.fire.r07.c0"] == 0 && pipelineTable["combat.fire.r11.c0"] == 0 && pipelineTable["combat.fire.r12.c0"] == 0,
            "pipeline: studied node 1+3=4, unstudied gear nodes stay 0");
        var pipelineSheet = TestAggregate(new[] { legendaryMain, null, null, null, null }, pipelineTable, null);
        Check(pipelineSheet.MainCannonDamagePct == 24 && Near(pipelineSheet.MainCannonDamageMultiplier, 1.24) && Near(pipelineSheet.MainCannonRangeMultiplier, 1.0)
            && pipelineSheet.MainCannonCritChancePct == 0 && pipelineSheet.MainCannonIntervalReductionPct == 0,
            "pipeline: aggregator consumes supplied effective ranks (main damage 6*4=24%) and ignores gear-only nodes");
        var capTable = NativeTalentEffectiveRanks.BuildCombatNormalTable(
            CombatStatAggregator.CanonicalCombatNormalNodeIds,
            id => id == "combat.fire.r06.c0" ? 5 : 0,
            gearBonuses);
        Check(capTable["combat.fire.r06.c0"] == 8, "pipeline: native base5 + gear3 = effective 8");
        var capSheet = TestAggregate(new[] { legendaryMain, null, null, null, null }, capTable, null);
        Check(capSheet.MainCannonDamagePct == 48 && Near(capSheet.MainCannonDamageMultiplier, 1.48), "pipeline: effective rank 8 applies 8x per-rank effect (no 3-level ordinary cap)");
        var gearOnlySheet = TestAggregate(new[] { TestGear("photon_lance", 3, GearRarity.Legendary, 0), null, null, null, null }, null, null);
        Check(gearOnlySheet.MainCannonDamagePct == 0 && Near(gearOnlySheet.MainCannonDamageMultiplier, 1.8), "pipeline: no supplied ranks means gear node bonuses contribute 0");
        var rank5 = TestAggregate(null, new Dictionary<string, int>(StringComparer.Ordinal) { ["combat.fire.r01.common"] = 5 }, null);
        Check(rank5.CommonWeaponDamagePct == 20 && Near(rank5.MainCannonDamageMultiplier, 1.20), "pipeline: supplied rank 5 multiplies per-rank 4% -> 20% (no 3-level cap)");
        var rank8 = TestAggregate(null, new Dictionary<string, int>(StringComparer.Ordinal) { ["combat.fire.r03.common"] = 8 }, null);
        Check(rank8.CommonWeaponFireRatePct == 24, "pipeline: supplied rank 8 multiplies per-rank 3% -> 24%");

        // ---- BarrageFlood and multi-secondary aggregation ----
        var gMain1 = TestGear("photon_lance", 1);
        var gSec1 = TestGear("barrage_array", 1);
        var gSec2 = TestGear("barrage_array", 2);
        var gSec3 = TestGear("barrage_array", 3);
        var gSec4 = TestGear("barrage_array", 1);
        var fourSecSlots = new[] { gMain1, gSec1, gSec2, gSec3, gSec4 };
        var noFlood = TestAggregate(fourSecSlots, null, null);
        Check(noFlood.SecondaryCount == 1 && noFlood.EquippedCount == 2 && noFlood.HasSecondaryGear && noFlood.HasMainCannonGear,
            "BarrageFlood locked: only slot1 secondary counts; slots2-4 secondaries ignored");
        Check(Near(noFlood.SecondaryDamageMultiplier, 1.0) && Near(noFlood.SecondaryRangeMultiplier, 0.9) && Near(noFlood.SecondaryFireRateMultiplier, 1.0) && Near(noFlood.SecondaryEnergyCostMultiplier, 1.0),
            "BarrageFlood locked: secondary profile is slot1 MK1 only");
        Check(!noFlood.HasShieldGear && noFlood.ShieldAbsorptionPct == 0, "BarrageFlood locked: secondaries in slots2-4 grant no shield/hidden stats");

        var flood = TestAggregate(fourSecSlots, null, new[] { "CK-fire-25-1" });
        Check(flood.HasBarrageFlood && flood.SecondaryCount == 4 && flood.EquippedCount == 5 && flood.HasSecondaryGear && flood.HasMainCannonGear && !flood.HasShieldGear,
            "BarrageFlood unlocked: slots1-4 hold secondaries; 4 secondaries + main");
        Check(Near(flood.SecondaryDamageMultiplier, 1.0 + 1.3 + 1.7 + 1.0), "BarrageFlood: 4 secondaries sum MK base-DPS factors (5.0)");
        Check(Near(flood.SecondaryFireRateMultiplier, 1.6), "BarrageFlood: +15% per secondary, 4 stacks = +60% fire rate");
        Check(Near(flood.SecondaryRangeMultiplier, 1.0), "BarrageFlood: max valid secondary MK range factor = 1.0");
        Check(Near(flood.SecondaryEnergyCostMultiplier, 4.0), "BarrageFlood: 4 secondaries base energy multiplier = count 4");

        var floodTalents = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["combat.fire.r01.common"] = 2, ["combat.fire.r02.common"] = 1, ["combat.fire.r03.common"] = 1, ["combat.fire.r04.common"] = 2,
            ["combat.fire.r06.c1"] = 1, ["combat.fire.r07.c1"] = 2, ["combat.fire.r08.c1"] = 1, ["combat.fire.r09.c1"] = 1,
            ["combat.fire.r13.c1"] = 3, ["combat.fire.r17.c1"] = 3, ["combat.fire.r21.c1"] = 2, ["combat.fire.r24.c1"] = 2,
        };
        var floodTallied = TestAggregate(fourSecSlots, floodTalents, new[] { "CK-fire-25-1" });
        Check(Near(floodTallied.SecondaryDamageMultiplier, 5.0 * 1.14), "BarrageFlood: DPS sum 5.0 * (1 + 8% common + 6% secondary) = 5.7");
        Check(Near(floodTallied.SecondaryFireRateMultiplier, 1.69), "BarrageFlood: fire rate 1 + (3% common + 6% secondary + 60% flood) = 1.69");
        Check(Near(floodTallied.SecondaryRangeMultiplier, 1.0 * 1.26), "BarrageFlood: range max 1.0 * (1 + 10% common + 16% secondary) = 1.26");
        Check(Near(floodTallied.SecondaryEnergyCostMultiplier, 4 * 0.73), "BarrageFlood: energy 4 * (1 - 5% common - 6% - 16%) = 2.92");
        Check(floodTallied.SecondaryCritChancePct == 8 && floodTallied.SecondarySimultaneousTargets == 2 && floodTallied.SecondarySalvoBonus == 1 && floodTallied.SecondaryMultiTargetEnabled,
            "BarrageFlood: secondary crit 8%, multi-target 2 and salvo +1 at rank3 thresholds");

        var noFloodTallied = TestAggregate(fourSecSlots, floodTalents, null);
        Check(noFloodTallied.SecondaryCount == 1 && Near(noFloodTallied.SecondaryDamageMultiplier, 1.14) && Near(noFloodTallied.SecondaryFireRateMultiplier, 1.09)
            && Near(noFloodTallied.SecondaryRangeMultiplier, 0.9 * 1.26) && Near(noFloodTallied.SecondaryEnergyCostMultiplier, 0.73),
            "BarrageFlood locked: same talents aggregate only slot1 secondary (1.14/1.09/1.134/0.73)");
        var floodOne = TestAggregate(new[] { gMain1, gSec1, null, null, null }, null, new[] { "CK-fire-25-1" });
        Check(floodOne.SecondaryCount == 1 && Near(floodOne.SecondaryFireRateMultiplier, 1.15), "BarrageFlood: one secondary +15% fire rate");
        var floodNone = TestAggregate(new[] { gMain1, null, null, null, null }, null, new[] { "CK-fire-25-1" });
        Check(floodNone.SecondaryCount == 0 && AllSecondaryMultipliersAreOne(floodNone), "BarrageFlood: count0 leaves every Secondary*Multiplier at 1.0");
        var nonFloodKey = TestAggregate(fourSecSlots, null, new[] { "CK-fire-5-0" });
        Check(nonFloodKey.SecondaryCount == 1 && nonFloodKey.EquippedCount == 2, "other fire key does not open slots2-4");
        var floodNoMain = TestAggregate(new[] { null, null, gSec1, gSec2, null }, null, new[] { "CK-fire-25-1" });
        Check(floodNoMain.SecondaryCount == 2 && floodNoMain.EquippedCount == 2 && Near(floodNoMain.SecondaryFireRateMultiplier, 1.30), "BarrageFlood: slots2-3 secondaries without a main cannon count 2, fire rate 1.30");

        // ---- Key flag coverage: 39 canonical IDs -> 39 get-only bool properties, one-hot, IsUnlocked, sheet forwarding ----
        string[][] keyPairs = new[]
        {
            new[] { "CK-fire-5-0", "HasOverloadCore" }, new[] { "CK-fire-10-0", "HasLancePierce" }, new[] { "CK-fire-10-1", "HasDoubleLoading" },
            new[] { "CK-fire-10-2", "HasFormationCommand" }, new[] { "CK-fire-15-0", "HasStellarGunnery" }, new[] { "CK-fire-15-1", "HasAmmoExpert" },
            new[] { "CK-fire-15-2", "HasSwarmQueen" }, new[] { "CK-fire-20-0", "HasSolarProminence" }, new[] { "CK-fire-20-1", "HasBarrageStorm" },
            new[] { "CK-fire-20-2", "HasSwarmTide" }, new[] { "CK-fire-25-0", "HasCoronaVerdict" }, new[] { "CK-fire-25-1", "HasBarrageFlood" },
            new[] { "CK-fire-25-2", "HasSwarmCalamity" }, new[] { "CK-survival-5-0", "HasEmergencyShield" }, new[] { "CK-survival-10-0", "HasPhaseShield" },
            new[] { "CK-survival-10-1", "HasNanoArmor" }, new[] { "CK-survival-10-2", "HasAutoFactory" }, new[] { "CK-survival-15-0", "HasAbsoluteBulwark" },
            new[] { "CK-survival-15-1", "HasImmovable" }, new[] { "CK-survival-15-2", "HasMyriadMachines" }, new[] { "CK-survival-20-0", "HasShieldPrism" },
            new[] { "CK-survival-20-1", "HasIronBody" }, new[] { "CK-survival-20-2", "HasSwarmLogistics" }, new[] { "CK-survival-25-0", "HasEternalBulwark" },
            new[] { "CK-survival-25-1", "HasIndomitableSoul" }, new[] { "CK-survival-25-2", "HasDeusExMachina" }, new[] { "CK-mobility-5-0", "HasDash" },
            new[] { "CK-mobility-10-0", "HasPhaseDash" }, new[] { "CK-mobility-10-1", "HasWarpFold" }, new[] { "CK-mobility-10-2", "HasEnergyHeart" },
            new[] { "CK-mobility-15-0", "HasAeolus" }, new[] { "CK-mobility-15-1", "HasStargate" }, new[] { "CK-mobility-15-2", "HasPerpetualMotion" },
            new[] { "CK-mobility-20-0", "HasSonicBoom" }, new[] { "CK-mobility-20-1", "HasGateOfStars" }, new[] { "CK-mobility-20-2", "HasZeroPointReactor" },
            new[] { "CK-mobility-25-0", "HasBlink" }, new[] { "CK-mobility-25-1", "HasWarpJump" }, new[] { "CK-mobility-25-2", "HasEternalCore" },
        };
        var keyIds = keyPairs.Select(p => p[0]).ToArray();
        Check(keyIds.Length == 39 && keyIds.Distinct(StringComparer.Ordinal).Count() == 39, "key flags: 39 distinct contract key ids");
        Check(CombatStatAggregator.CanonicalCombatKeyNodeIds.Count == 39 && CombatStatAggregator.CanonicalCombatKeyNodeIds.SequenceEqual(keyIds, StringComparer.Ordinal),
            "key flags: canonical key list matches the 39 contract ids");
        Check(typeof(CombatKeyFlags).GetProperties(BindingFlags.Public | BindingFlags.Instance).Count(p => p.PropertyType == typeof(bool)) == 39,
            "key flags: CombatKeyFlags exposes exactly 39 bool properties");
        var emptyFlags = CombatKeyFlags.Empty;
        Check(TrueFlagCount(emptyFlags) == 0 && keyPairs.All(p => !emptyFlags.IsUnlocked(p[0])) && !emptyFlags.IsUnlocked(null) && !emptyFlags.IsUnlocked("combat.fire.r06.c0"),
            "key flags: Empty has all false and IsUnlocked rejects ordinary/null ids");
        foreach (var pair in keyPairs)
        {
            string id = pair[0], prop = pair[1];
            var sheet = CombatStatAggregator.Aggregate(null, null, new[] { id });
            var keyProp = typeof(CombatKeyFlags).GetProperty(prop, BindingFlags.Public | BindingFlags.Instance);
            var sheetProp = typeof(CombatStatSheet).GetProperty(prop, BindingFlags.Public | BindingFlags.Instance);
            bool ok = keyProp != null && sheetProp != null && keyProp.PropertyType == typeof(bool) && sheetProp.PropertyType == typeof(bool)
                && !keyProp.CanWrite && !sheetProp.CanWrite && sheet.KeyFlags != null && sheet.KeyFlags.IsUnlocked(id)
                && (bool)keyProp.GetValue(sheet.KeyFlags) && (bool)sheetProp.GetValue(sheet);
            Check(ok && TrueFlagCount(sheet.KeyFlags) == 1, "key flag " + id + " -> " + prop + " (one-hot, IsUnlocked, sheet forwarding)");
        }
        var allKeysSheet = CombatStatAggregator.Aggregate(null, null, keyIds);
        Check(TrueFlagCount(allKeysSheet.KeyFlags) == 39 && keyPairs.All(p => allKeysSheet.KeyFlags.IsUnlocked(p[0])), "key flags: all 39 ids unlock 39 flags");
        Check(AllMultipliersAreOne(allKeysSheet) && allKeysSheet.ShieldAbsorptionPct == 0 && allKeysSheet.DamageReductionPct == 0 && allKeysSheet.WeaponEnergyReductionPct == 0
            && allKeysSheet.MoveEnergyReductionPct == 0 && allKeysSheet.MainCannonCritChancePct == 0 && allKeysSheet.SecondaryCritChancePct == 0,
            "key flags: flags alone do not change numeric stats (the only key exception is BarrageFlood slots)");
        var oddKeys = CombatStatAggregator.Aggregate(null, null, new[] { "CK-fire-5-0", "CK-fire-5-0", "CK-fire-99-0", "combat.fire.r01.common", "CK-fire-5-0" });
        Check(TrueFlagCount(oddKeys.KeyFlags) == 1 && oddKeys.HasOverloadCore && !oddKeys.KeyFlags.IsUnlocked("CK-fire-99-0") && !oddKeys.KeyFlags.IsUnlocked("combat.fire.r01.common"),
            "key flags: duplicate/unknown/ordinary ids accepted and ignored");

        // ---- 156 ordinary nodes: canonical count/IDs + every node contributes at rank 3 ----
        var expectedNormalIds = ExpectedCombatNormalIds();
        var canonicalNormalIds = CombatStatAggregator.CanonicalCombatNormalNodeIds;
        Check(canonicalNormalIds.Count == 156 && canonicalNormalIds.Distinct(StringComparer.Ordinal).Count() == 156, "ordinary coverage: 156 distinct canonical combat normal ids");
        Check(expectedNormalIds.SequenceEqual(canonicalNormalIds, StringComparer.Ordinal), "ordinary coverage: IDs match the v0.4 r01-r04.common + r06..r24.c0-c2 canonical set");
        Check(canonicalNormalIds.Count(id => id.StartsWith("combat.fire.", StringComparison.Ordinal)) == 52
            && canonicalNormalIds.Count(id => id.StartsWith("combat.survival.", StringComparison.Ordinal)) == 52
            && canonicalNormalIds.Count(id => id.StartsWith("combat.mobility.", StringComparison.Ordinal)) == 52,
            "ordinary coverage: 52 nodes per tree");
        Check(CombatTalentCatalog.NormalNodeCount == 156 && CombatTalentCatalog.NormalNodesPerTree == 52 && canonicalNormalIds.All(CombatTalentCatalog.IsCombatNormalNodeId),
            "ordinary coverage: catalog count 156 and all ids are combat ordinary");
        Check(!canonicalNormalIds.Any(id => id.Contains(".r05.") || id.Contains(".r10.") || id.Contains(".r15.") || id.Contains(".r20.") || id.Contains(".r25.")),
            "ordinary coverage: key rows 5/10/15/20/25 contain no ordinary nodes");
        int covered = 0;
        foreach (string id in canonicalNormalIds)
        {
            var rank3 = new Dictionary<string, int>(StringComparer.Ordinal) { [id] = 3 };
            var nodeSheet = CombatStatAggregator.Aggregate(null, rank3, null);
            bool differs = SheetDiffers(nodeSheet, neutral);
            if (differs) covered++;
            Check(differs && AllFinite(nodeSheet), "ordinary node contributes non-neutral sheet at rank3: " + id);
        }
        Check(covered == 156, "ordinary coverage: all 156 ordinary combat nodes produce a non-neutral sheet");

        // ---- Caps: static DR 60 / low-health-or-ultimate 75, absorption 95, energy 75, crit 60 ----
        Check(CombatStatAggregator.DamageReductionCapPct == 60 && CombatStatAggregator.UltimateOrLowHealthDamageReductionCapPct == 75
            && CombatStatAggregator.ShieldAbsorptionCapPct == 95 && CombatStatAggregator.EnergyCostReductionCapPct == 75 && CombatStatAggregator.CritChanceCapPct == 60,
            "caps: constants 60/75/95/75/60");
        Check(CombatStatAggregator.ClampDamageReductionPct(80) == 60 && CombatStatAggregator.ClampDamageReductionPct(80, true) == 75
            && CombatStatAggregator.ClampDamageReductionPct(45) == 45 && CombatStatAggregator.ClampDamageReductionPct(75, true) == 75
            && CombatStatAggregator.ClampDamageReductionPct(-5) == 0 && CombatStatAggregator.ClampDamageReductionPct(-5, true) == 0
            && CombatStatAggregator.ClampDamageReductionPct(61, true) == 61,
            "caps: ClampDamageReductionPct helper 60 static / 75 ultimate-low-health, negatives 0");

        var drRanks = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["combat.survival.r07.c1"] = 8, ["combat.survival.r11.c1"] = 8, ["combat.survival.r17.c1"] = 8, ["combat.survival.r22.c1"] = 8, ["combat.survival.r04.common"] = 8,
        };
        var drSheet = TestAggregate(new[] { null, null, null, TestGear("composite_armor", 3), null }, drRanks, null);
        Check(drSheet.DamageReductionPct == 60 && Near(drSheet.DamageReduction, 0.60) && drSheet.LowHealthTotalDamageReductionPct == 60, "caps: static damage reduction clamps at 60%");
        drRanks["combat.survival.r09.c1"] = 8;
        var lowHealthSheet = TestAggregate(new[] { null, null, null, TestGear("composite_armor", 3), null }, drRanks, null);
        Check(lowHealthSheet.DamageReductionPct == 60 && lowHealthSheet.LowHealthDamageReductionPct == 24 && lowHealthSheet.LowHealthTotalDamageReductionPct == 75
            && Near(lowHealthSheet.LowHealthTotalDamageReduction, 0.75),
            "caps: low-health DR stays separate from static 60 and helper total clamps at 75%");

        var absorbRanks = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["combat.survival.r08.c0"] = 8, ["combat.survival.r17.c0"] = 8, ["combat.survival.r22.c0"] = 8,
        };
        var absorbSheet = TestAggregate(new[] { null, null, TestGear("deflection_shield", 3), null, null }, absorbRanks, null);
        Check(absorbSheet.ShieldAbsorptionPct == 95 && Near(absorbSheet.ShieldAbsorption, 0.95), "caps: shield absorption clamps at 95%");

        var weaponRanks = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["combat.fire.r02.common"] = 8, ["combat.mobility.r14.c2"] = 8, ["combat.fire.r09.c1"] = 8, ["combat.fire.r21.c1"] = 8,
        };
        var weaponSheet = TestAggregate(null, weaponRanks, null);
        Check(weaponSheet.MainCannonEnergyCostReductionPct == 75 && weaponSheet.SecondaryEnergyCostReductionPct == 75 && weaponSheet.WeaponEnergyReductionPct == 75
            && Near(weaponSheet.MainCannonEnergyCostMultiplier, 0.25),
            "caps: weapon energy reduction clamps at 75% for main and secondary");
        var weaponMid = TestAggregate(null, new Dictionary<string, int>(StringComparer.Ordinal) { ["combat.fire.r02.common"] = 1, ["combat.fire.r09.c1"] = 2 }, null);
        Check(weaponMid.MainCannonEnergyCostReductionPct == 5 && weaponMid.SecondaryEnergyCostReductionPct == 17 && weaponMid.WeaponEnergyReductionPct == 17
            && Near(weaponMid.MainCannonEnergyCostMultiplier, 0.95),
            "caps: WeaponEnergyReductionPct = max(main 5%, secondary 17%)");

        var moveRanks = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["combat.mobility.r04.common"] = 8, ["combat.mobility.r09.c0"] = 8, ["combat.mobility.r07.c1"] = 8, ["combat.mobility.r23.c1"] = 8, ["combat.mobility.r09.c1"] = 8,
        };
        var moveSheet = TestAggregate(null, moveRanks, null);
        Check(moveSheet.MoveEnergyCostReductionPct == 75 && moveSheet.WarpKeepingEnergyCostReductionPct == 75 && moveSheet.WarpStartEnergyCostReductionPct == 75
            && moveSheet.MoveEnergyReductionPct == 75 && Near(moveSheet.MoveEnergyCostMultiplier, 0.25)
            && Near(moveSheet.WarpKeepingEnergyCostMultiplier, 0.25) && Near(moveSheet.WarpStartEnergyCostMultiplier, 0.25),
            "caps: movement/warp energy reductions clamp at 75%");
        var moveMid = TestAggregate(null, new Dictionary<string, int>(StringComparer.Ordinal) { ["combat.mobility.r04.common"] = 2 }, null);
        Check(moveMid.MoveEnergyCostReductionPct == 10 && moveMid.WarpKeepingEnergyCostReductionPct == 10 && moveMid.WarpStartEnergyCostReductionPct == 10
            && moveMid.MoveEnergyReductionPct == 10 && Near(moveMid.MoveEnergyCostMultiplier, 0.90),
            "caps: common movement reduction feeds all three movement cost multipliers (10% -> 0.90)");

        var critSheet = TestAggregate(null, new Dictionary<string, int>(StringComparer.Ordinal) { ["combat.fire.r11.c0"] = 25, ["combat.fire.r24.c1"] = 20 }, null);
        Check(critSheet.MainCannonCritChancePct == 60 && critSheet.SecondaryCritChancePct == 60, "caps: main/secondary crit chance clamp at 60%");
        var critLow = TestAggregate(null, new Dictionary<string, int>(StringComparer.Ordinal) { ["combat.fire.r11.c0"] = 1, ["combat.fire.r24.c1"] = 2 }, null);
        Check(critLow.MainCannonCritChancePct == 3 && critLow.SecondaryCritChancePct == 8, "caps: crit raw per-rank +3%/+4% before cap");
        var negativeRanks = TestAggregate(null, new Dictionary<string, int>(StringComparer.Ordinal) { ["combat.fire.r01.common"] = -5, ["combat.fire.r02.common"] = -2 }, null);
        Check(negativeRanks.CommonWeaponDamagePct == 0 && Near(negativeRanks.MainCannonDamageMultiplier, 1.0) && negativeRanks.MainCannonEnergyCostReductionPct == 0 && negativeRanks.WeaponEnergyReductionPct == 0,
            "caps: negative supplied ranks are ignored defensively (neutral)");

        // ---- Special effect semantics (thresholds, construction, drones, shielding, low-health) ----
        var constructorSheet = TestAggregate(null, new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["combat.survival.r06.c2"] = 3, ["combat.survival.r11.c2"] = 2, ["combat.survival.r16.c2"] = 3, ["combat.survival.r21.c2"] = 1,
            ["combat.survival.r08.c2"] = 2, ["combat.survival.r12.c2"] = 1, ["combat.survival.r17.c2"] = 2, ["combat.survival.r22.c2"] = 3,
        }, null);
        Check(constructorSheet.ConstructionDroneBonus == 13, "specials: ConstructionDroneBonus = 1*3 + 1*2 + 2*3 + 2*1 = 13");
        Check(Math.Abs(constructorSheet.AutoPickupRadiusMeters - 51f) < 1e-4f, "specials: AutoPickupRadiusMeters = 3*2 + 5*1 + 8*2 + 8*3 = 51m");

        var droneSheet = TestAggregate(null, new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["combat.fire.r06.c2"] = 1, ["combat.fire.r16.c2"] = 3, ["combat.fire.r21.c2"] = 1,
            ["combat.fire.r24.c2"] = 1, ["combat.fire.r17.c2"] = 2, ["combat.fire.r13.c2"] = 1,
        }, null);
        Check(droneSheet.CombatDroneCountBonus == 5 && droneSheet.CombatDroneFormationBonus == 1, "specials: combat drones 1+3+1 = 5, rank3 r16.c2 formation +1");
        Check(droneSheet.CombatDroneAttackSpeedPct == 8 && droneSheet.CombatDroneLinkDamagePctPerDrone == 2 && droneSheet.CombatDroneKillEnergyRestorePct == 1,
            "specials: drone attack speed/link damage/energy restore fields");

        var threshold2 = TestAggregate(null, new Dictionary<string, int>(StringComparer.Ordinal) { ["combat.fire.r13.c1"] = 2, ["combat.fire.r17.c1"] = 2 }, null);
        Check(threshold2.SecondarySimultaneousTargets == 1 && threshold2.SecondarySalvoBonus == 0 && !threshold2.SecondaryMultiTargetEnabled, "specials: r13.c1/r17.c1 rank2 below threshold");
        var threshold3 = TestAggregate(null, new Dictionary<string, int>(StringComparer.Ordinal) { ["combat.fire.r13.c1"] = 3, ["combat.fire.r17.c1"] = 3 }, null);
        Check(threshold3.SecondarySimultaneousTargets == 2 && threshold3.SecondarySalvoBonus == 1 && threshold3.SecondaryMultiTargetEnabled, "specials: r13.c1 2 targets + r17.c1 salvo +1 at rank3");

        var rechargeSheet = TestAggregate(null, new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["combat.survival.r13.c0"] = 2, ["combat.survival.r19.c0"] = 1, ["combat.survival.r03.common"] = 1,
        }, null);
        Check(rechargeSheet.ShieldRechargePct == -6 && Near(rechargeSheet.ShieldRechargeMultiplier, 0.94), "specials: shield overclock -10%/rank + recharge +6%/+8% gives 0.94");
        var lowHealthOnly = TestAggregate(null, new Dictionary<string, int>(StringComparer.Ordinal) { ["combat.survival.r09.c1"] = 2 }, null);
        Check(lowHealthOnly.DamageReductionPct == 0 && lowHealthOnly.LowHealthDamageReductionPct == 6 && lowHealthOnly.LowHealthTotalDamageReductionPct == 6,
            "specials: low-health DR is conditional and not folded into static DR");
        var multiLayer = TestAggregate(null, new Dictionary<string, int>(StringComparer.Ordinal) { ["combat.survival.r14.c0"] = 2 }, null);
        Check(multiLayer.ShieldBreakRechargeSeconds == 2, "specials: multi-layer shield exposes 2s post-break recharge");
        var unyielding = TestAggregate(null, new Dictionary<string, int>(StringComparer.Ordinal) { ["combat.survival.r13.c1"] = 2 }, null);
        Check(unyielding.DeathImmunityTier == 2 && unyielding.HasDeathImmunity, "specials: Unyielding exposes tier 2 and HasDeathImmunity");
        var mixedCaps = TestAggregate(new[] { gMain1, gSec1, null, TestGear("composite_armor", 3), TestGear("curvature_thruster", 3) },
            new Dictionary<string, int>(StringComparer.Ordinal) { ["combat.mobility.r04.common"] = 2 }, null);
        Check(mixedCaps.EquippedCount == 4 && mixedCaps.HasMainCannonGear && mixedCaps.HasSecondaryGear && mixedCaps.HasArmorGear && mixedCaps.HasThrusterGear && !mixedCaps.HasShieldGear,
            "specials: independent main/secondary/armor/thruster loadout flags");
        Check(mixedCaps.ToSummaryZh().Contains("副炮1门") && mixedCaps.ToSummaryZh().Contains("已装备"),
            "specials: ToSummaryZh reports gear presence and secondary count");

        // ---- Slot legality and unequip identity ----
        var gShield3 = TestGear("deflection_shield", 3);
        var gArmor3 = TestGear("composite_armor", 3);
        var gThruster3 = TestGear("curvature_thruster", 3);
        var allWrong = TestAggregate(new[] { gShield3, gMain1, gArmor3, gThruster3, gSec1 }, null, null);
        Check(allWrong.EquippedCount == 0 && allWrong.SecondaryCount == 0 && !allWrong.HasMainCannonGear && !allWrong.HasSecondaryGear && !allWrong.HasShieldGear
            && !allWrong.HasArmorGear && !allWrong.HasThrusterGear && !SheetDiffers(allWrong, neutral),
            "slots: wrong-type placements are ignored (no throw, neutral result)");
        var shiftedShield = TestAggregate(new[] { null, null, null, gShield3, null }, null, null);
        Check(!shiftedShield.HasShieldGear && shiftedShield.EquippedCount == 0 && shiftedShield.ShieldAbsorptionPct == 0 && Near(shiftedShield.ShieldCapacityMultiplier, 1.0),
            "slots: shield in slot3 is ignored");
        var shortList = TestAggregate(new[] { gMain1, gSec1 }, null, null);
        Check(shortList.EquippedCount == 2 && shortList.HasMainCannonGear && shortList.HasSecondaryGear && !shortList.HasThrusterGear,
            "slots: short list accepted, missing entries empty");
        var nullEntries = TestAggregate(new[] { null, gSec1, null, gArmor3, null }, null, null);
        Check(nullEntries.EquippedCount == 2 && nullEntries.HasSecondaryGear && nullEntries.HasArmorGear && !nullEntries.HasMainCannonGear,
            "slots: null entries are empty");

        var fullLoadout = new[]
        {
            TestGear("photon_lance", 3), TestGear("barrage_array", 3), TestGear("deflection_shield", 3),
            TestGear("composite_armor", 3), TestGear("curvature_thruster", 3),
        };
        var loaded = TestAggregate(fullLoadout, null, null);
        Check(loaded.EquippedCount == 5 && loaded.SecondaryCount == 1 && loaded.HasMainCannonGear && loaded.HasSecondaryGear && loaded.HasShieldGear
            && loaded.HasArmorGear && loaded.HasThrusterGear, "slots: five legal slots produce count5 and all gear flags");
        Check(SheetDiffers(loaded, neutral) && AllFinite(loaded), "slots: loaded sheet differs from neutral and has no NaN");
        var unequipped = TestAggregate(new GearVariant[5], null, null);
        Check(!SheetDiffers(unequipped, neutral) && AllMultipliersAreOne(unequipped) && AllSheetPercentagesZero(unequipped) && AllSheetFlagsFalse(unequipped),
            "slots: unequip all returns to exact neutral identity");
        Check(loaded.ToSummaryZh().Contains("副炮1门") && loaded.ToSummaryZh().Contains("主炮[已装备]") && loaded.ToSummaryZh().Contains("推进[已装备]"),
            "slots: loaded summary shows counts and equipped sections");
    }

    private static void CombatKeyEffectsTests()
    {
        string[] canonical =
        {
            "CK-fire-5-0", "CK-fire-10-0", "CK-fire-10-1", "CK-fire-10-2", "CK-fire-15-0", "CK-fire-15-1", "CK-fire-15-2",
            "CK-fire-20-0", "CK-fire-20-1", "CK-fire-20-2", "CK-fire-25-0", "CK-fire-25-1", "CK-fire-25-2",
            "CK-survival-5-0", "CK-survival-10-0", "CK-survival-10-1", "CK-survival-10-2", "CK-survival-15-0",
            "CK-survival-15-1", "CK-survival-15-2", "CK-survival-20-0", "CK-survival-20-1", "CK-survival-20-2",
            "CK-survival-25-0", "CK-survival-25-1", "CK-survival-25-2", "CK-mobility-5-0", "CK-mobility-10-0",
            "CK-mobility-10-1", "CK-mobility-10-2", "CK-mobility-15-0", "CK-mobility-15-1", "CK-mobility-15-2",
            "CK-mobility-20-0", "CK-mobility-20-1", "CK-mobility-20-2", "CK-mobility-25-0", "CK-mobility-25-1", "CK-mobility-25-2",
        };
        Check(canonical.Length == 39 && CombatKeyEffects.AllMappedKeyNodeIds.Count == 39
            && canonical.All(id => CombatKeyEffects.AllMappedKeyNodeIds.Contains(id))
            && CombatKeyEffects.AllMappedKeyNodeIds.Distinct(StringComparer.Ordinal).Count() == 39,
            "combat keys: all 39 canonical ids mapped in AllMappedKeyNodeIds");
        Check(canonical.All(id => !string.IsNullOrEmpty(CombatKeyEffects.DescribeKeyEffect(id)))
            && string.IsNullOrEmpty(CombatKeyEffects.DescribeKeyEffect("CK-not-a-key")),
            "combat keys: Chinese description for every canonical id, empty for unknown");

        // ---- Passive multipliers ----
        var stellar = EvaluateKeys(new CombatKeyRuntimeState(), "CK-fire-15-0");
        Check(Near(stellar.MainDamageMultiplier, 1.25) && Near(stellar.MainRangeMultiplier, 1.30) && Near(stellar.MainIntervalMultiplier, 1.1765),
            "combat keys: Stellar Gunnery main damage 1.25 / range 1.30 / interval 1.1765");
        var doubleLoad = EvaluateKeys(new CombatKeyRuntimeState(), "CK-fire-10-1");
        Check(Near(doubleLoad.SecondaryDamageMultiplier, 1.20), "combat keys: Double Loading secondary damage 1.20");
        var bulwark = EvaluateKeys(new CombatKeyRuntimeState(), "CK-survival-15-0");
        Check(Near(bulwark.ShieldCapacityMultiplier, 1.50) && Near(bulwark.ShieldRechargeMultiplier, 0.80)
            && bulwark.BonusShieldAbsorptionPct == 25 && bulwark.ShieldReflectBonusPct == 10,
            "combat keys: Absolute Bulwark shield capacity 1.50 / recharge 0.80 / absorption +25 / reflect +10");
        var immovable = EvaluateKeys(new CombatKeyRuntimeState(), "CK-survival-15-1");
        Check(Near(immovable.MaxHpMultiplier, 1.40) && immovable.BonusStaticDrPct == 15 && Near(immovable.WalkSpeedMultiplier, 0.90),
            "combat keys: Immovable max HP 1.40 / static DR +15 / walk speed 0.90");
        var myriad = EvaluateKeys(new CombatKeyRuntimeState(), "CK-survival-15-2");
        Check(myriad.BonusConstructionDrones == 10 && Math.Abs(myriad.MinAutoPickupRadiusMeters - 50f) < 1e-4f,
            "combat keys: Myriad Machines +10 construction drones / 50m pickup");
        var logistics = EvaluateKeys(new CombatKeyRuntimeState(), "CK-survival-20-2");
        Check(Math.Abs(logistics.MinAutoPickupRadiusMeters - 100f) < 1e-4f, "combat keys: Swarm Logistics 100m pickup");
        var deus = EvaluateKeys(new CombatKeyRuntimeState(), "CK-survival-25-2");
        Check(deus.BonusConstructionDrones == 20 && Math.Abs(deus.MinAutoPickupRadiusMeters - 150f) < 1e-4f,
            "combat keys: Deus Ex Machina +20 construction drones / 150m pickup");
        var energyHeart = EvaluateKeys(new CombatKeyRuntimeState(), "CK-mobility-10-2");
        Check(Near(energyHeart.CoreEnergyCapMultiplier, 1.50) && Near(energyHeart.ShieldEnergyRateMultiplier, 0.50),
            "combat keys: Energy Heart core cap 1.50 / shield energy rate 0.50");
        var aeolus = EvaluateKeys(new CombatKeyRuntimeState(), "CK-mobility-15-0");
        Check(Near(aeolus.WalkSpeedMultiplier, 1.40) && Near(aeolus.FlightSpeedMultiplier, 1.40) && aeolus.KnockbackImmune,
            "combat keys: Aeolus walk/flight 1.40 and knockback immune");
        var stargate = EvaluateKeys(new CombatKeyRuntimeState(), "CK-mobility-15-1");
        Check(Near(stargate.WarpSpeedMultiplier, 2.0) && Near(stargate.WarpEnergyCostMultiplier, 0.50),
            "combat keys: Stargate warp speed 2.0 / warp energy 0.50");
        var perpetual = EvaluateKeys(new CombatKeyRuntimeState(), "CK-mobility-15-2");
        Check(Near(perpetual.CoreEnergyCapMultiplier, 2.0) && Near(perpetual.CoreEnergyRegenMultiplier, 1.50)
            && Near(perpetual.ShieldEnergyRateMultiplier, 0.0),
            "combat keys: Perpetual Motion core cap 2.0 / regen 1.50 / shield energy rate 0");
        var eternalCore = EvaluateKeys(new CombatKeyRuntimeState(), "CK-mobility-25-2");
        Check(Near(eternalCore.MoveEnergyCostMultiplier, 0.50) && Near(eternalCore.WarpEnergyCostMultiplier, 0.50)
            && Near(eternalCore.CoreEnergyRegenMultiplier, 2.0) && Near(eternalCore.ShieldEnergyRateMultiplier, 0.0),
            "combat keys: Eternal Core move/warp cost 0.50 / regen 2.0 / shield energy rate 0");
        var zeroLow = EvaluateKeys(new CombatKeyRuntimeState { CurrentCoreEnergyRatio = 0.49 }, "CK-mobility-20-2");
        var zeroHigh = EvaluateKeys(new CombatKeyRuntimeState { CurrentCoreEnergyRatio = 0.50 }, "CK-mobility-20-2");
        Check(Near(zeroLow.CoreEnergyRegenMultiplier, 3.0) && Near(zeroHigh.CoreEnergyRegenMultiplier, 1.0),
            "combat keys: Zero-Point Reactor regen 3.0 below 50% core, 1.0 at 50%");

        // ---- Caps ----
        var absorbRanks = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["combat.survival.r08.c0"] = 8, ["combat.survival.r17.c0"] = 8, ["combat.survival.r22.c0"] = 8,
        };
        var highAbsorbSheet = TestAggregate(new[] { null, null, TestGear("deflection_shield", 3), null, null }, absorbRanks,
            new[] { "CK-survival-10-0", "CK-survival-15-0" });
        var highAbsorb = CombatKeyEffects.Evaluate(highAbsorbSheet, new CombatKeyRuntimeState());
        Check(highAbsorb.EffectiveShieldAbsorptionPct(highAbsorbSheet) == 95,
            "combat keys: shield absorption clamp at 95");
        var drRanks = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["combat.survival.r07.c1"] = 8, ["combat.survival.r11.c1"] = 8, ["combat.survival.r17.c1"] = 8, ["combat.survival.r22.c1"] = 8, ["combat.survival.r04.common"] = 8,
        };
        var staticDrSheet = TestAggregate(new[] { null, null, null, TestGear("composite_armor", 3), null }, drRanks, new[] { "CK-survival-15-1" });
        var staticDr = CombatKeyEffects.Evaluate(staticDrSheet, new CombatKeyRuntimeState());
        Check(staticDr.EffectiveDamageReductionPct(staticDrSheet) == 60, "combat keys: static DR clamp at 60");
        var lowDrSheet = TestAggregate(new[] { null, null, null, TestGear("composite_armor", 3), null }, drRanks,
            new[] { "CK-survival-15-1", "CK-survival-25-1" });
        var lowDr = CombatKeyEffects.Evaluate(lowDrSheet, new CombatKeyRuntimeState { CurrentHpRatio = 0.29 });
        Check(lowDr.ConditionalDrPct == 60 && lowDr.EffectiveDamageReductionPct(lowDrSheet) == 75,
            "combat keys: conditional low-HP DR clamps at 75");

        // ---- Emergency Shield / Shield Prism / lethal prevention ----
        var emergencySheet = TestAggregate(null, null, new[] { "CK-survival-5-0" });
        var emergencyState = new CombatKeyRuntimeState { CurrentTick = 100 };
        var emergency = CombatKeyEffects.OnShieldBroken(emergencySheet, emergencyState, 1000);
        Check(emergency.Triggered && emergency.RestoredShieldEnergy == 200
            && emergencyState.EmergencyShieldReadyTick == 1900 && emergencyState.ImmuneUntilTick == 160,
            "combat keys: emergency shield restores 20% and sets 1s immunity / 30s CD");
        Check(!CombatKeyEffects.OnShieldBroken(emergencySheet, emergencyState, 1000).Triggered,
            "combat keys: emergency shield rejects trigger during cooldown");

        var prismSheet = TestAggregate(null, null, new[] { "CK-survival-20-0" });
        Check(CombatKeyEffects.ComputeShieldPrismEnergy(prismSheet, 1000, 2) == 600
            && CombatKeyEffects.ComputeShieldPrismEnergy(TestAggregate(null, null, null), 1000, 2) == 0,
            "combat keys: shield prism converts 30% of absorbed damage to core energy");

        var ironSheet = TestAggregate(null, null, new[] { "CK-survival-20-1", "CK-survival-25-1" });
        var lethalState = new CombatKeyRuntimeState();
        var iron = CombatKeyEffects.ResolveLethalPrevention(ironSheet, lethalState, 100, 1000, 500);
        Check(iron.Prevented && iron.NewDamage == 0 && iron.HealToHp == 600 && iron.TriggerKey == "CK-survival-20-1"
            && lethalState.IronBodyReadyTick == 10800 && lethalState.IndomitableSoulReadyTick == 0,
            "combat keys: Iron Body lethal prevention heals 50% and sets 180s CD");
        var indomitable = CombatKeyEffects.ResolveLethalPrevention(ironSheet, lethalState, 100, 1000, 500);
        Check(indomitable.Prevented && indomitable.NewDamage == 0 && indomitable.HealToHp == 400
            && indomitable.TriggerKey == "CK-survival-25-1" && lethalState.IndomitableSoulReadyTick == 7200,
            "combat keys: Indomitable Soul lethal prevention heals 30% and sets 120s CD");
        var noTrigger = CombatKeyEffects.ResolveLethalPrevention(ironSheet, lethalState, 100, 1000, 500);
        Check(!noTrigger.Prevented && noTrigger.NewDamage == 500 && noTrigger.HealToHp == 100,
            "combat keys: no lethal prevention when both keys are cooling down");

        // ---- Active skills: activation, duration and cooldown ----
        string[] activeKeys =
        {
            "CK-fire-5-0", "CK-fire-20-1", "CK-fire-20-2", "CK-fire-25-0", "CK-survival-25-0",
            "CK-mobility-5-0", "CK-mobility-10-0", "CK-mobility-10-1", "CK-mobility-20-1", "CK-mobility-25-0", "CK-mobility-25-1",
        };
        var activeSheet = TestAggregate(null, null, activeKeys);
        var overloadState = new CombatKeyRuntimeState { CurrentTick = 50 };
        Check(CombatKeyEffects.TryActivateSkill("CK-fire-5-0", activeSheet, overloadState).Activated
            && overloadState.OverloadUntilTick == 530 && overloadState.OverloadReadyTick == 2750
            && !CombatKeyEffects.TryActivateSkill("CK-fire-5-0", activeSheet, overloadState).Activated,
            "combat keys: Overload duration 480 / CD 2700 and cooldown lock");
        var overloadBonusSheet = TestAggregate(null, new Dictionary<string, int>(StringComparer.Ordinal) { ["combat.fire.r12.c0"] = 2 }, activeKeys);
        var overloadBonusState = new CombatKeyRuntimeState { CurrentTick = 50 };
        Check(CombatKeyEffects.TryActivateSkill("CK-fire-5-0", overloadBonusSheet, overloadBonusState).Activated
            && overloadBonusState.OverloadUntilTick == 650,
            "combat keys: Overload duration adds +60 ticks per bonus second");
        var barrageState = new CombatKeyRuntimeState { CurrentTick = 50 };
        Check(CombatKeyEffects.TryActivateSkill("CK-fire-20-1", activeSheet, barrageState).Activated
            && barrageState.BarrageStormUntilTick == 410 && barrageState.BarrageStormReadyTick == 1850
            && !CombatKeyEffects.TryActivateSkill("CK-fire-20-1", activeSheet, barrageState).Activated,
            "combat keys: Barrage Storm duration 360 / CD 1800 and cooldown lock");
        var tideState = new CombatKeyRuntimeState { CurrentTick = 50 };
        Check(CombatKeyEffects.TryActivateSkill("CK-fire-20-2", activeSheet, tideState).Activated
            && tideState.SwarmTideUntilTick == 950 && tideState.SwarmTideReadyTick == 3650
            && !CombatKeyEffects.TryActivateSkill("CK-fire-20-2", activeSheet, tideState).Activated,
            "combat keys: Swarm Tide duration 900 / CD 3600 and cooldown lock");
        var coronaState = new CombatKeyRuntimeState { CurrentTick = 50 };
        Check(CombatKeyEffects.TryActivateSkill("CK-fire-25-0", activeSheet, coronaState).Activated
            && coronaState.CoronaVerdictReadyTick == 7250
            && !CombatKeyEffects.TryActivateSkill("CK-fire-25-0", activeSheet, coronaState).Activated,
            "combat keys: Corona Verdict CD 7200 and cooldown lock");
        var eternalState = new CombatKeyRuntimeState { CurrentTick = 50 };
        Check(CombatKeyEffects.TryActivateSkill("CK-survival-25-0", activeSheet, eternalState).Activated
            && eternalState.EternalBulwarkUntilTick == 530 && eternalState.EternalBulwarkReadyTick == 10850
            && !CombatKeyEffects.TryActivateSkill("CK-survival-25-0", activeSheet, eternalState).Activated,
            "combat keys: Eternal Bulwark duration 480 / CD 10800 and cooldown lock");
        var dashState = new CombatKeyRuntimeState { CurrentTick = 50 };
        Check(CombatKeyEffects.TryActivateSkill("CK-mobility-5-0", activeSheet, dashState).Activated
            && dashState.DashReadyTick == 230 && dashState.PhaseDashBuffUntilTick == 170
            && !CombatKeyEffects.TryActivateSkill("CK-mobility-5-0", activeSheet, dashState).Activated,
            "combat keys: Dash CD 180 plus Phase Dash buff 120 and cooldown lock");
        var dashReducedSheet = TestAggregate(null, new Dictionary<string, int>(StringComparer.Ordinal) { ["combat.mobility.r12.c0"] = 8 },
            new[] { "CK-mobility-5-0", "CK-mobility-10-0" });
        var dashReducedState = new CombatKeyRuntimeState { CurrentTick = 0 };
        Check(CombatKeyEffects.TryActivateSkill("CK-mobility-5-0", dashReducedSheet, dashReducedState).Activated
            && dashReducedState.DashReadyTick == 54,
            "combat keys: Dash cooldown reduction clamps at 30% (54 ticks)");
        var foldState = new CombatKeyRuntimeState { CurrentTick = 50 };
        Check(CombatKeyEffects.TryActivateSkill("CK-mobility-10-1", activeSheet, foldState).Activated
            && foldState.WarpFoldReadyTick == 1250
            && !CombatKeyEffects.TryActivateSkill("CK-mobility-10-1", activeSheet, foldState).Activated,
            "combat keys: Warp Fold CD 1200 and cooldown lock");
        var gateState = new CombatKeyRuntimeState { CurrentTick = 50 };
        Check(CombatKeyEffects.TryActivateSkill("CK-mobility-20-1", activeSheet, gateState).Activated
            && gateState.GateOfStarsReadyTick == 7250
            && !CombatKeyEffects.TryActivateSkill("CK-mobility-20-1", activeSheet, gateState).Activated,
            "combat keys: Gate of Stars CD 7200 and cooldown lock");
        var blinkState = new CombatKeyRuntimeState { CurrentTick = 50 };
        Check(CombatKeyEffects.TryActivateSkill("CK-mobility-25-0", activeSheet, blinkState).Activated
            && blinkState.BlinkReadyTick == 950
            && !CombatKeyEffects.TryActivateSkill("CK-mobility-25-0", activeSheet, blinkState).Activated,
            "combat keys: Blink CD 900 and cooldown lock");
        var jumpState = new CombatKeyRuntimeState { CurrentTick = 50 };
        Check(CombatKeyEffects.TryActivateSkill("CK-mobility-25-1", activeSheet, jumpState).Activated
            && jumpState.WarpJumpReadyTick == 18050
            && !CombatKeyEffects.TryActivateSkill("CK-mobility-25-1", activeSheet, jumpState).Activated,
            "combat keys: Warp Jump CD 18000 and cooldown lock");
        Check(!CombatKeyEffects.TryActivateSkill("CK-fire-25-0", TestAggregate(null, null, null), new CombatKeyRuntimeState()).Activated,
            "combat keys: active skill refuses when key is not unlocked");
    }

    private static EffectiveCombatKeyBonuses EvaluateKeys(CombatKeyRuntimeState state, params string[] keys)
    {
        return CombatKeyEffects.Evaluate(TestAggregate(null, null, keys), state);
    }

    private static void DarkFogKillPolicyTests()
    {
        DarkFogKillPolicy.ClearPrototypeClasses();
        try
        {
            Check(DarkFogKillPolicy.TierForLevel(1) == 1 && DarkFogKillPolicy.TierForLevel(6) == 1, "policy: levels 1-6 map to T1");
            Check(DarkFogKillPolicy.TierForLevel(7) == 2 && DarkFogKillPolicy.TierForLevel(12) == 2, "policy: levels 7-12 map to T2");
            Check(DarkFogKillPolicy.TierForLevel(13) == 3 && DarkFogKillPolicy.TierForLevel(18) == 3, "policy: levels 13-18 map to T3");
            Check(DarkFogKillPolicy.TierForLevel(19) == 4 && DarkFogKillPolicy.TierForLevel(24) == 4, "policy: levels 19-24 map to T4");
            Check(DarkFogKillPolicy.TierForLevel(25) == 5 && DarkFogKillPolicy.TierForLevel(30) == 5, "policy: levels 25-30 map to T5");
            Check(DarkFogKillPolicy.TierForLevel(0) == 1 && DarkFogKillPolicy.TierForLevel(-500) == 1, "policy: below-range levels clamp to T1");
            Check(DarkFogKillPolicy.TierForLevel(31) == 5 && DarkFogKillPolicy.TierForLevel(9999) == 5, "policy: above-range levels clamp to T5");
            Check(DarkFogKillPolicy.NormalizeLevel(0) == 1 && DarkFogKillPolicy.NormalizeLevel(30) == 30 && DarkFogKillPolicy.NormalizeLevel(31) == 30, "policy: level normalization clamps to 1..30");

            var normalDrop = DarkFogKillPolicy.Evaluate(1001, false, false, false, 6, 0);
            Check(normalDrop.Event.EnemyClass == EnemyClass.Normal && normalDrop.Event.Tier == 1 && normalDrop.NormalCalibrationDrop,
                "policy: normal roll 0 drops calibration data at boundary level 6");
            var normalNoDrop = DarkFogKillPolicy.Evaluate(1001, false, false, false, 7, 15);
            Check(normalNoDrop.Event.EnemyClass == EnemyClass.Normal && normalNoDrop.Event.Tier == 2 && !normalNoDrop.NormalCalibrationDrop,
                "policy: normal roll 15 misses default 15% drop threshold");
            var normalAtThreshold = DarkFogKillPolicy.Evaluate(1001, false, false, false, 30, 14);
            Check(normalAtThreshold.Event.Tier == 5 && normalAtThreshold.NormalCalibrationDrop, "policy: normal roll 14 meets default 15% threshold");
            Check(DarkFogKillPolicy.NormalCalibrationDropChancePercent == 15, "policy: default normal calibration drop chance is the public 15% constant");
            var customDrop = DarkFogKillPolicy.Evaluate(1001, false, false, false, 7, 9, 10);
            var customNoDrop = DarkFogKillPolicy.Evaluate(1001, false, false, false, 7, 10, 10);
            Check(customDrop.NormalCalibrationDrop && !customNoDrop.NormalCalibrationDrop, "policy: configurable drop chance threshold is deterministic");
            var clampLow = DarkFogKillPolicy.Evaluate(1001, false, false, false, 0, -99, 1);
            var clampHigh = DarkFogKillPolicy.Evaluate(1001, false, false, false, 31, 100, 99);
            Check(clampLow.Event.Tier == 1 && clampLow.NormalCalibrationDrop && clampHigh.Event.Tier == 5 && !clampHigh.NormalCalibrationDrop,
                "policy: roll and level extremes clamp safely");

            var elite = DarkFogKillPolicy.Evaluate(2001, true, true, false, 25, 99);
            Check(elite.Event.EnemyClass == EnemyClass.Elite && elite.Event.Tier == 5 && !elite.NormalCalibrationDrop,
                "policy: elite flag classifies Elite and never sets the normal-only calibration flag");
            var boss = DarkFogKillPolicy.Evaluate(2001, false, false, true, 13, 0);
            Check(boss.Event.EnemyClass == EnemyClass.Boss && boss.Event.Tier == 3 && !boss.NormalCalibrationDrop,
                "policy: boss flag classifies Boss and ignores normal drop roll");
            var both = DarkFogKillPolicy.Evaluate(2001, false, true, true, 7, 0);
            Check(both.Event.EnemyClass == EnemyClass.Boss, "policy: explicit boss flag wins over elite flag");

            DarkFogKillPolicy.RegisterPrototypeClass(4242, EnemyClass.Elite);
            var mappedElite = DarkFogKillPolicy.Evaluate(4242, false, false, false, 19, 99);
            Check(mappedElite.Event.EnemyClass == EnemyClass.Elite && mappedElite.Event.Tier == 4,
                "policy: verified prototype override maps to Elite without explicit flags");
            DarkFogKillPolicy.RegisterPrototypeClass(4243, EnemyClass.Boss);
            Check(DarkFogKillPolicy.Evaluate(4243, true, false, false, 19, 0).Event.EnemyClass == EnemyClass.Boss,
                "policy: verified prototype override maps to Boss");
            DarkFogKillPolicy.ClearPrototypeClasses();
            Check(DarkFogKillPolicy.ResolveClass(4242, false, false, false) == EnemyClass.Normal,
                "policy: clearing prototype overrides restores conservative Normal default");
            var noOverride = DarkFogKillPolicy.Evaluate(4242, false, false, false, 12, 99);
            Check(noOverride.Event.EnemyClass == EnemyClass.Normal && noOverride.Event.Tier == 2,
                "policy: unknown prototypes remain Normal by default");

            Check(DarkFogKillPolicy.ResolveClass(8101, false, false, false) == EnemyClass.Normal,
                "policy: verified DSP 0.10.35 prototypes stay unmapped until explicitly registered");
            Check(DarkFogKillPolicy.RegisterDefaultVerifiedDsp01035Prototypes() == 7,
                "policy: default verified DSP 0.10.35 registration returns seven mappings");
            Check(DarkFogKillPolicy.ResolveClass(8101, false, false, false) == EnemyClass.Boss
                && DarkFogKillPolicy.ResolveClass(8120, false, false, false) == EnemyClass.Boss,
                "policy: verified DSP 0.10.35 boss prototypes 8101 and 8120 map to Boss");
            Check(DarkFogKillPolicy.ResolveClass(8111, false, false, false) == EnemyClass.Elite
                && DarkFogKillPolicy.ResolveClass(8112, false, false, false) == EnemyClass.Elite
                && DarkFogKillPolicy.ResolveClass(8116, false, false, false) == EnemyClass.Elite
                && DarkFogKillPolicy.ResolveClass(8119, false, false, false) == EnemyClass.Elite
                && DarkFogKillPolicy.ResolveClass(8130, false, false, false) == EnemyClass.Elite,
                "policy: verified DSP 0.10.35 elite prototypes 8111/8112/8116/8119/8130 map to Elite");
            Check(DarkFogKillPolicy.ResolveClass(8113, false, false, false) == EnemyClass.Normal
                && DarkFogKillPolicy.ResolveClass(8114, false, false, false) == EnemyClass.Normal
                && DarkFogKillPolicy.ResolveClass(8128, false, false, false) == EnemyClass.Normal
                && DarkFogKillPolicy.ResolveClass(8129, false, false, false) == EnemyClass.Normal,
                "policy: unregistered normal DSP 0.10.35 prototypes 8113/8114/8128/8129 stay Normal");

            var space = DarkFogKillPolicy.Evaluate(5001, true, false, false, 24, 99);
            var ground = DarkFogKillPolicy.Evaluate(5001, false, false, false, 24, 99);
            Check(space.Event.EnemyClass == ground.Event.EnemyClass && space.Event.Tier == ground.Event.Tier && space.Event.Tier == 4,
                "policy: isSpace fact alone never upgrades or downgrades the class or tier");
        }
        finally
        {
            DarkFogKillPolicy.ClearPrototypeClasses();
        }
    }

    private static void TalentMilestoneLedgerTests()
    {
        Check(TalentMilestoneKeys.HivePlanetTypes.Count == 5 && TalentMilestoneKeys.DysonThresholds.Count == 4,
            "ledger: canonical milestones are five hive types plus four Dyson thresholds");
        Check(TalentMilestoneKeys.AllKeys.Count == 9, "ledger: canonical milestone key list has exactly nine entries");
        Check(TalentMilestoneKeys.AllKeys.Count(k => k.StartsWith(TalentMilestoneKeys.HivePrefix, StringComparison.Ordinal)) == 5
            && TalentMilestoneKeys.AllKeys.Count(k => k.StartsWith(TalentMilestoneKeys.DysonPrefix, StringComparison.Ordinal)) == 4,
            "ledger: canonical key prefixes split 5 hive + 4 Dyson");

        var ledger = new TalentMilestoneLedger();
        Check(ledger.TotalGranted == 0 && ledger.PendingKeys.Count == 0 && !ledger.IsFull, "ledger: new instance is empty");
        int recorded = 0;
        foreach (string key in TalentMilestoneKeys.AllKeys)
        {
            Check(ledger.TryRecord(key), "ledger: records canonical milestone " + key);
            recorded++;
            Check(ledger.TotalGranted == recorded, "ledger: total increments for " + key);
        }
        Check(ledger.TotalGranted == 9 && ledger.PendingKeys.Count == 9 && ledger.CompletedKeys.Count == 9 && ledger.IsFull,
            "ledger: five hive + four Dyson milestones cap at nine points");
        Check(!ledger.TryRecord(TalentMilestoneKeys.AllKeys[0]) && ledger.TotalGranted == 9,
            "ledger: duplicate milestone is rejected idempotently");
        Check(!ledger.TryRecord("hive.first.extra") && !ledger.TryRecord(""), "ledger: over-limit and empty keys are rejected");
        Check(ledger.PendingKeys.SequenceEqual(TalentMilestoneKeys.AllKeys), "ledger: pending keys preserve all nine recorded keys");

        string[] snapshot = ledger.ExportSnapshot();
        var rebuilt = TalentMilestoneLedger.FromSnapshot(snapshot);
        Check(rebuilt.TotalGranted == 9 && rebuilt.PendingKeys.SequenceEqual(snapshot), "ledger: snapshot export/import rebuilds nine keys");
        Check(!rebuilt.TryRecord(snapshot[0]) && !rebuilt.TryRecord("tenth"), "ledger: imported ledger still rejects duplicates and overflow");
        var injected = new TalentMilestoneLedger(new[] { "k1", "k1", "k2", "k3", "k4", "k5", "k6", "k7", "k8", "k9", "k10" });
        Check(injected.TotalGranted == 9 && injected.PendingKeys.Count == 9, "ledger: snapshot import enforces the nine-key cap and deduplicates");
        var empty = TalentMilestoneLedger.FromSnapshot(null);
        Check(empty.TotalGranted == 0, "ledger: null snapshot imports as empty");

        Check(DysonSphereMilestonePolicy.ThresholdsReached(0, 0).Count == 0 && DysonSphereMilestonePolicy.ThresholdsReached(5, 0).Count == 0,
            "dyson policy: zero/empty point totals reach no milestone");
        Check(DysonSphereMilestonePolicy.ThresholdsReached(0, 1000).Count == 0, "dyson policy: zero built points reach no milestone");
        Check(DysonSphereMilestonePolicy.ThresholdsReached(249, 1000).Count == 0, "dyson policy: 24.9% reaches no threshold");
        Check(DysonSphereMilestonePolicy.ThresholdsReached(250, 1000).SequenceEqual(new[] { 25 }), "dyson policy: 25% boundary reaches 25");
        Check(DysonSphereMilestonePolicy.ThresholdsReached(500, 1000).SequenceEqual(new[] { 25, 50 }), "dyson policy: 50% boundary reaches 25/50");
        Check(DysonSphereMilestonePolicy.ThresholdsReached(750, 1000).SequenceEqual(new[] { 25, 50, 75 }), "dyson policy: 75% boundary reaches 25/50/75");
        Check(DysonSphereMilestonePolicy.ThresholdsReached(999, 1000).SequenceEqual(new[] { 25, 50, 75 }), "dyson policy: 99.9% stays below 100");
        Check(DysonSphereMilestonePolicy.ThresholdsReached(1000, 1000).SequenceEqual(new[] { 25, 50, 75, 100 }), "dyson policy: 100% boundary reaches all four");
        Check(DysonSphereMilestonePolicy.ThresholdsReached(1200, 1000).Count == 4, "dyson policy: over-complete point totals clamp to all four");
    }

    private static GearVariant TestGear(string baseId, int mark, GearRarity rarity = GearRarity.Fine, int template = 0)
    {
        GearVariant v;
        if (!GearCatalog.TryResolve(baseId, mark, rarity, template, out v) || v == null) throw new InvalidOperationException("test gear missing: " + baseId + " mk" + mark);
        return v;
    }

    private static CombatStatSheet TestAggregate(GearVariant[] slots, Dictionary<string, int> ranks = null, string[] keys = null)
    {
        return CombatStatAggregator.Aggregate(slots, ranks, keys);
    }

    private static bool Near(double a, double b) { return Math.Abs(a - b) < 1e-9; }

    private static bool AllMultipliersAreOne(CombatStatSheet sheet)
    {
        foreach (var p in typeof(CombatStatSheet).GetProperties(BindingFlags.Public | BindingFlags.Instance))
            if (p.PropertyType == typeof(double) && p.Name.EndsWith("Multiplier", StringComparison.Ordinal) && (double)p.GetValue(sheet) != 1.0) return false;
        return true;
    }

    private static bool AllSecondaryMultipliersAreOne(CombatStatSheet sheet)
    {
        return Near(sheet.SecondaryDamageMultiplier, 1.0) && Near(sheet.SecondaryFireRateMultiplier, 1.0)
            && Near(sheet.SecondaryRangeMultiplier, 1.0) && Near(sheet.SecondaryEnergyCostMultiplier, 1.0);
    }

    private static bool AllSheetPercentagesZero(CombatStatSheet sheet)
    {
        foreach (var p in typeof(CombatStatSheet).GetProperties(BindingFlags.Public | BindingFlags.Instance))
            if (p.PropertyType == typeof(int) && p.Name.EndsWith("Pct", StringComparison.Ordinal) && (int)p.GetValue(sheet) != 0) return false;
        return true;
    }

    private static bool AllSheetFlagsFalse(CombatStatSheet sheet)
    {
        foreach (var p in typeof(CombatStatSheet).GetProperties(BindingFlags.Public | BindingFlags.Instance))
            if (p.PropertyType == typeof(bool) && (bool)p.GetValue(sheet)) return false;
        return true;
    }

    private static bool AllFinite(CombatStatSheet sheet)
    {
        foreach (var p in typeof(CombatStatSheet).GetProperties(BindingFlags.Public | BindingFlags.Instance))
            if (p.PropertyType == typeof(double))
            {
                double value = (double)p.GetValue(sheet);
                if (double.IsNaN(value) || double.IsInfinity(value)) return false;
            }
        return true;
    }

    private static bool SheetDiffers(CombatStatSheet a, CombatStatSheet b)
    {
        foreach (var p in typeof(CombatStatSheet).GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (p.PropertyType == typeof(CombatKeyFlags)) continue;
            if (!object.Equals(p.GetValue(a), p.GetValue(b))) return true;
        }
        return false;
    }

    private static int TrueFlagCount(CombatKeyFlags flags)
    {
        int count = 0;
        foreach (var p in typeof(CombatKeyFlags).GetProperties(BindingFlags.Public | BindingFlags.Instance))
            if (p.PropertyType == typeof(bool) && (bool)p.GetValue(flags)) count++;
        return count;
    }

    private static void StarterReagentsAndMigrationTests()
    {
        var starters = AlchemyPieceCatalog.VanillaStarterReagents;
        Check(starters != null && starters.Count == 5, "starter reagents: exactly 5 vanilla elemental reagents");
        int[] expectedVanilla = { 1101, 1110, 1104, 1105, 1111 };
        string[] expectedIds = { "reagent.vanilla.iron", "reagent.vanilla.glass", "reagent.vanilla.copper", "reagent.vanilla.silicon", "reagent.vanilla.prism" };
        ElementCode[] expectedElements = { ElementCode.Fire, ElementCode.Ice, ElementCode.Lightning, ElementCode.Wind, ElementCode.Light };
        int[] expectedQuality = { 40, 40, 40, 45, 50 };
        bool startersOk = starters != null && starters.Count == 5;
        if (startersOk)
        {
            for (int i = 0; i < 5; i++)
            {
                VanillaStarterReagentDef d = starters[i];
                ComponentPiece piece = default(ComponentPiece);
                bool parsed = true;
                try { piece = ComponentPiece.Parse(d.PieceCode); }
                catch { parsed = false; }
                startersOk &= d != null && d.ItemId == expectedIds[i] && d.VanillaItemId == expectedVanilla[i] && d.Element == expectedElements[i]
                    && d.BaseQuality == expectedQuality[i] && !string.IsNullOrEmpty(d.NameZh) && !string.IsNullOrEmpty(d.ShapeNameZh)
                    && AlchemyPieceCatalog.PieceCodeForItem(d.ItemId) == d.PieceCode && AlchemyPieceCatalog.ShapeNameZhForItem(d.ItemId) == d.ShapeNameZh
                    && AlchemyPieceCatalog.TryGetStarterReagent(d.ItemId, out _) && parsed && piece.CellCount == 1;
            }
        }
        Check(startersOk, "starter reagents: all 5 map to valid 1x1 component pieces with fixed quality and Chinese names");
        bool starterElementsOk = starters != null && starters.Count == 5 && starters.All(r =>
        {
            if (r == null) return false;
            try
            {
                ComponentPiece piece = ComponentPiece.Parse(r.PieceCode);
                return piece.Element == r.Element && piece.CellCount == 1;
            }
            catch { return false; }
        });
        Check(starterElementsOk, "starter reagents: every PieceCode leading digit matches its declared Element and encodes exactly one cell");
        VanillaStarterReagentDef missingStarter;
        Check(!AlchemyPieceCatalog.TryGetStarterReagent("reagent.vanilla.unknown", out missingStarter)
            && AlchemyPieceCatalog.PieceCodeForItem("reagent.vanilla.unknown") == AlchemyPieceCatalog.FallbackPieceCode,
            "starter reagents: unknown reagent falls back cleanly");

        var aStageVouchers = AlchemyRecipeCatalog.ByCategory(AlchemyRecipeCategory.Voucher);
        Check(aStageVouchers.Count == 28 && aStageVouchers.Select(r => r.OutputItemId).Distinct(StringComparer.Ordinal).Count() == 28
            && aStageVouchers.All(r => r.IsVoucher), "A-stage migration: 28 unique voucher outputs in the alchemy catalog");

        var transition = VoucherTransitionCatalog.All;
        var transitionOutputs = new HashSet<string>(transition.Select(r => r.OutputItemId), StringComparer.Ordinal);
        var aStageOutputs = new HashSet<string>(aStageVouchers.Select(r => r.OutputItemId), StringComparer.Ordinal);
        Check(transition.Count == 28 && transitionOutputs.SetEquals(aStageOutputs), "A-stage migration: all 28 historical voucher outputs match the retired B catalog");

        Check(AlchemyRecipeCatalog.All.All(r => !r.NoteZh.StartsWith("B阶段", StringComparison.Ordinal) && r.NoteZh.Contains("A阶段正式配方"))
            && AlchemyRecipeCatalog.FinalizedCatalogNoteZh.Contains("仅在炼金工坊调合工作台") && AlchemyRecipeCatalog.FinalizedCatalogNoteZh.Contains("迁移下线"),
            "A-stage migration: finalized note states A-stage-only crafting and B-stage retirement");

        AlchemyRecipe codex = aStageVouchers.Single(r => r.OutputItemId == "key.alch.fusion_codex");
        Check(codex.RequiredFixedInputs.Count == 2
            && codex.RequiredFixedInputs.Any(f => f.ItemId == "carrier.elite.echo" && f.Count == 1)
            && codex.RequiredFixedInputs.Any(f => f.ItemId == "carrier.elite.crystal" && f.Count == 1)
            && codex.RequiredFixedInputs.All(f => f.ItemId != "reagent.vanilla.iron"),
            "A-stage migration: TAK02 still requires both fixed elite fog cores");

        AlchemyRecipe prism;
        Check(AlchemyRecipeCatalog.TryGet("voucher-a.alch.calibration_prism", out prism) && prism.RequiresPrismResearch
            && prism.OutputItemId == "key.alch.calibration_prism", "A-stage migration: prism research unlocks voucher-a.alch.calibration_prism");

        var crown = aStageVouchers.Where(r => r.RequiresQualityCap999).ToList();
        Check(crown.Count == 9 && crown.All(r => r.OutputItemId.EndsWith(".crown", StringComparison.Ordinal)),
            "A-stage migration: exactly 9 crowns require the quality-cap-999 tech");
    }

    private static bool HasAnyHint(PanelTemplate panel)
    {
        if (panel == null) return false;
        for (int r = 0; r < panel.Height; r++)
            for (int c = 0; c < panel.Width; c++)
                if (panel.HintAt(r, c) != ElementCode.None) return true;
        return false;
    }

    private static string[] ExpectedCombatNormalIds()
    {
        var list = new List<string>(156);
        int[] branchRows = { 6, 7, 8, 9, 11, 12, 13, 14, 16, 17, 18, 19, 21, 22, 23, 24 };
        foreach (string tree in new[] { "fire", "survival", "mobility" })
        {
            for (int row = 1; row <= 4; row++) list.Add("combat." + tree + ".r" + row.ToString("00") + ".common");
            foreach (int row in branchRows)
                for (int c = 0; c < 3; c++) list.Add("combat." + tree + ".r" + row.ToString("00") + ".c" + c);
        }
        return list.ToArray();
    }
}
