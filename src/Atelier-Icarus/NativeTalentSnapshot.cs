using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using AtelierIcarus.Core;

namespace AtelierIcarus
{
    /// <summary>Single runtime cache translating native TechStates plus the temporary equipped loadout into Core effect inputs. No legacy wallet fields are read.</summary>
    public static class AtelierNativeTalentSnapshot
    {
        private static readonly CombatStatSheet EmptyCombat = CombatStatAggregator.Aggregate(
            new GearVariant[0], new Dictionary<string, int>(StringComparer.Ordinal), new string[0]);
        public static AlchemyTalentRanks Alchemy { get; private set; } = new AlchemyTalentRanks();
        public static IReadOnlyDictionary<string, int> CombatNormalEffective { get; private set; } = new Dictionary<string, int>(StringComparer.Ordinal);
        public static CombatModifierTotals CombatModifiers { get; private set; } = new CombatModifierTotals();
        public static CombatStatSheet CombatStats { get; private set; } = EmptyCombat;
        public static CombatKeyFlags CombatKeyFlags { get; private set; } = EmptyCombat.KeyFlags;
        public static bool QualityCap999Unlocked { get; private set; }
        public static int QualityCap { get; private set; } = AlchemyQualityCapPolicy.BaseCap;
        public static bool PrismResearchCompleted { get; private set; }
        public static int Revision { get; private set; }
        public static string Signature { get; private set; } = "uninitialized";

        private static EquipLoadout BuildLoadout(out string loadoutSig, bool allowBarrageFlood, out GearVariant[] slotVariants)
        {
            var loadout = new EquipLoadout(); var sig = new StringBuilder();
            slotVariants = new GearVariant[5];
            for (int i = 0; i < 5; i++)
            {
                string key = AtelierIcarusPlugin.RuntimeTalentState != null && AtelierIcarusPlugin.RuntimeTalentState.loadout != null && i < AtelierIcarusPlugin.RuntimeTalentState.loadout.Length ? AtelierIcarusPlugin.RuntimeTalentState.loadout[i] : null;
                sig.Append(key ?? "-").Append('|');
                GearVariant gv;
                if (!string.IsNullOrEmpty(key) && GearCatalog.TryGet(key, out gv) && gv != null)
                {
                    bool nativeSlot = (int)gv.Slot == i;
                    bool barrageFloodSecondary = allowBarrageFlood && i >= 1 && i <= 4 && gv.Slot == GearSlot.Secondary;
                    if (nativeSlot || barrageFloodSecondary)
                    {
                        loadout.EquipAt(i, gv);
                        slotVariants[i] = gv;
                    }
                }
            }
            loadoutSig = sig.ToString(); return loadout;
        }

        public static bool Refresh(GameHistoryData history, bool forceLog = false)
        {
            if (history == null || history.techStates == null || !AtelierTalentTechRegistration.AllRuntimeResolved) return false;
            var sig = new StringBuilder(); var ranks = AtelierTalentTechRegistration.ReadNativeAlchemyRanks(history);
            var unlockedCombatKeys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var spec in AtelierTalentTechRegistration.Specs)
            {
                TechState s; int level = history.techStates.TryGetValue(spec.PreferredId, out s) ? s.curLevel : -1;
                if (spec.Tree == "alchemy")
                {
                    sig.Append(spec.NodeId).Append('=').Append(level).Append(';');
                    if (spec.IsKey) sig.Append(history.TechUnlocked(spec.PreferredId) ? '1' : '0').Append(';');
                }
                else
                {
                    bool keyUnlocked = spec.IsKey && history.TechUnlocked(spec.PreferredId);
                    if (keyUnlocked) unlockedCombatKeys.Add(spec.NodeId);
                    sig.Append(spec.PreferredId).Append(':').Append(level).Append(spec.IsKey ? (keyUnlocked ? "K1;" : "K0;") : ";");
                }
            }
            bool allowBarrageFlood = unlockedCombatKeys.Contains("CK-fire-15-1");
            string loadoutSig; GearVariant[] slotVariants; EquipLoadout loadout = BuildLoadout(out loadoutSig, allowBarrageFlood, out slotVariants); sig.Append("GEAR:").Append(loadoutSig);
            bool cap999 = AtelierTalentTechRegistration.IsQualityCap999Completed(history);
            sig.Append("CAP999:").Append(cap999 ? '1' : '0').Append(';');
            bool prismDone = AtelierTalentTechRegistration.IsPrismResearchCompleted(history);
            sig.Append("PRISM:").Append(prismDone ? '1' : '0').Append(';');
            string next = sig.ToString(); if (next == Signature) return false;
            var gearBonuses = loadout.ComputeNodeBonuses();
            var specByNode = AtelierTalentTechRegistration.Specs.ToDictionary(x => x.NodeId, StringComparer.Ordinal);
            Func<string, int> nativeBase = id => { TechState s; return history.techStates.TryGetValue(specByNode[id].PreferredId, out s) ? s.curLevel : 0; };
            // Combat ordinary nodes (gear applies) via the effective-rank table.
            var combatNormalIds = AtelierTalentTechRegistration.Specs.Where(x => CombatTalentCatalog.IsCombatNormalNodeId(x.NodeId)).Select(x => x.NodeId).ToList();
            var combatTable = NativeTalentEffectiveRanks.BuildCombatNormalTable(combatNormalIds, nativeBase, gearBonuses);
            // The 7 combat infinite nodes: ZERO gear bonus, clamped to their own MaxLevel (40 for INF-M3, 10000 otherwise).
            foreach (var spec in AtelierTalentTechRegistration.Specs)
            {
                if (!CombatTalentCatalog.IsCombatInfiniteNodeId(spec.NodeId)) continue;
                combatTable[spec.NodeId] = NativeTalentEffectiveRanks.CombatInfinite(nativeBase(spec.NodeId), spec.MaxLevel);
            }
            CombatNormalEffective = combatTable; CombatModifiers = NativeCombatModifiers.Evaluate(combatTable);
            CombatStats = CombatStatAggregator.Aggregate(slotVariants, combatTable, unlockedCombatKeys);
            CombatKeyFlags = CombatStats.KeyFlags;
            QualityCap999Unlocked = cap999; QualityCap = AlchemyQualityCapPolicy.Resolve(cap999);
            PrismResearchCompleted = prismDone;
            Signature = next; Alchemy = ranks; Revision++;
            AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [NativeTalentSnapshot] REV " + Revision + " signatureChanged=true;owned=143+2(qualityCap999#" + AtelierTalentTechRegistration.QualityCapTechRuntimeId + ",prismResearch#" + AtelierTalentTechRegistration.PrismResearchTechRuntimeId + ");alchemyNormals=" + AlchemyTalentCatalog.NormalCount + ";alchemyKeys=" + AlchemyTalentCatalog.KeyCount + ";TW01=" + ranks.TW01 + ";TW02=" + ranks.TW02 + ";TW03=" + ranks.TW03 + ";TW04=" + ranks.TW04 + ";TW05=" + ranks.TW05 + ";TWK02=" + ranks.TWK02 + ";INF-A1=" + ranks.INF_A1 + ";qualityCap999=" + (cap999 ? 1 : 0) + ";qualityCap=" + QualityCap + ";prismResearch=" + (prismDone ? 1 : 0) + ";combatTableBuilt=" + CombatNormalEffective.Count + "(normal+infinite);combatCommonModifiers=damagePct" + CombatModifiers.WeaponDamagePct + ",energyCostPct" + CombatModifiers.WeaponEnergyCostPct + ",fireRatePct" + CombatModifiers.WeaponFireRatePct + ",rangePct" + CombatModifiers.WeaponRangePct + ",maxHpPct" + CombatModifiers.MaxHpPct + ",shieldCapPct" + CombatModifiers.ShieldCapacityPct + ",shieldRechargePct" + CombatModifiers.ShieldRechargePct + ",damageTakenPct" + CombatModifiers.DamageTakenPct + ",walkPct" + CombatModifiers.WalkSpeedPct + ",flightPct" + CombatModifiers.FlightSpeedPct + ",warpPct" + CombatModifiers.WarpSpeedPct + ",moveEnergyPct" + CombatModifiers.MoveEnergyCostPct + ";gearNodes=" + gearBonuses.Count + ";loadout=" + loadoutSig.TrimEnd('|') + ";consumer=CoreQualityEngine+CoreCombatEffectiveTable+CoreCombatModifierTotals;source=nativeTechStatesAndEquippedLoadout");
            return true;
        }

        public static string Describe(string nodeId)
        {
            Refresh(GameMain.history);
            string id = (nodeId ?? string.Empty).Trim().ToUpperInvariant();
            if (id == "QUALITY_CAP_999" || id == "QUALITYCAP999" || id == "CAP999" || id == "QUALITYCAP")
                return "ok=native-snapshot;revision=" + Revision + ";node=QUALITY_CAP_999;key=false;completed=" + (QualityCap999Unlocked ? 1 : 0) + ";qualityCap=" + QualityCap + ";source=nativeTechStatesOnly;legacyWallet=false";
            if (id == "PRISM_RESEARCH" || id == "PRISMRESEARCH" || id == "PRISM")
                return "ok=native-snapshot;revision=" + Revision + ";node=PRISM_RESEARCH;key=false;completed=" + (PrismResearchCompleted ? 1 : 0) + ";source=nativeTechStatesOnly;legacyWallet=false";
            if (!AlchemyTalentCatalog.TryGet(id, out TalentNodeDef def)) return "error=unknown_alchemy_node";
            int rank = !def.IsKey ? (id == "INF-A1" ? Alchemy.INF_A1 : id == "TS01" ? Alchemy.TS01 : id == "TS02" ? Alchemy.TS02 : id == "TS03" ? Alchemy.TS03 : id == "TS04" ? Alchemy.TS04 : id == "TS05" ? Alchemy.TS05 : id == "TS06" ? Alchemy.TS06 : id == "TA01" ? Alchemy.TA01 : id == "TA02" ? Alchemy.TA02 : id == "TA03" ? Alchemy.TA03 : id == "TA04" ? Alchemy.TA04 : id == "TA05" ? Alchemy.TA05 : id == "TA06" ? Alchemy.TA06 : id == "TW01" ? Alchemy.TW01 : id == "TW02" ? Alchemy.TW02 : id == "TW03" ? Alchemy.TW03 : id == "TW04" ? Alchemy.TW04 : Alchemy.TW05) : (id == "TK01" ? Alchemy.TK01 : id == "TK02" ? Alchemy.TK02 : id == "TK03" ? Alchemy.TK03 : id == "TAK01" ? Alchemy.TAK01 : id == "TAK02" ? Alchemy.TAK02 : id == "TWK01" ? Alchemy.TWK01 : Alchemy.TWK02);
            return "ok=native-snapshot;revision=" + Revision + ";node=" + id + ";key=" + def.IsKey + ";value=" + rank + ";source=nativeTechStatesOnly;legacyWallet=false;qualityEngineConsumer=true";
        }

        public static string DescribeCombat(string nodeId)
        {
            Refresh(GameMain.history);
            string id = (nodeId ?? string.Empty).Trim(); var spec = AtelierTalentTechRegistration.Specs.FirstOrDefault(x => string.Equals(x.NodeId, id, StringComparison.OrdinalIgnoreCase));
            if (spec == null || spec.Tree == "alchemy") return "error=unknown_combat_node";
            if (spec.IsKey) { var h = GameMain.history; bool unlocked = h != null && h.TechUnlocked(spec.PreferredId); return "ok=native-snapshot;revision=" + Revision + ";node=" + spec.NodeId + ";key=true;effectiveBinary=" + (unlocked ? 1 : 0) + ";gearApplied=false;source=nativeTechStatesOnly"; }
            int effective; if (!CombatNormalEffective.TryGetValue(spec.NodeId, out effective)) effective = 0;
            GearVariant[] describeSlots; bool allowBarrageForDescribe = CombatKeyFlags != null && CombatKeyFlags.HasBarrageFlood;
            string loadoutSig; EquipLoadout loadout = BuildLoadout(out loadoutSig, allowBarrageForDescribe, out describeSlots); int gear; loadout.ComputeNodeBonuses().TryGetValue(spec.NodeId, out gear);
            return "ok=native-snapshot;revision=" + Revision + ";node=" + spec.NodeId + ";key=false;effectiveRank=" + effective + ";gearBonus=" + gear + ";maxLevel=" + spec.MaxLevel + ";loadout=" + loadoutSig.TrimEnd('|') + ";source=nativeTechStatesAndEquippedLoadout";
        }
    }
}
