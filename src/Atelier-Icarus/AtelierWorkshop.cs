using System;
using System.Collections.Generic;
using System.Linq;
using AtelierIcarus.Core;

namespace AtelierIcarus
{
    /// <summary>Plugin-side bridge for self-managed alchemy workshop inventory. Real per-building AlchemyWorkshopComponent inventories are authoritative
    /// for status once buildings exist; the AIC2 plugin-level workshopStacks field remains as a legacy/fallback store (no automatic physical migration).</summary>
    public static class AtelierWorkshopHost
    {
        public static WorkshopLegacyMigrationResult MigrateLegacyInventory(PluginSaveState state, AlchemyWorkshopComponent component)
        {
            var res = new WorkshopLegacyMigrationResult();
            if (component == null) { res.Error = "no_workshop"; return res; }
            if (state == null) { res.Error = "no_state"; return res; }
            List<AlchemyStack> legacy = Stacks(state);
            AtelierNativeTalentSnapshot.Refresh(GameMain.history);
            int cap = WorkshopTalentPolicy.ManagedBufferStackCap(100, AtelierNativeTalentSnapshot.Alchemy.TW03);
            AlchemyInventory inv = AlchemyInventory.FromSnapshot(component.InventorySnapshot());
            var remainder = new List<AlchemyStack>();
            foreach (AlchemyStack s in legacy)
            {
                if (s == null || s.Count <= 0 || string.IsNullOrEmpty(s.ItemId)) continue;
                int rem;
                int added = inv.Add(s.Clone(), cap, out rem);
                if (added > 0) { res.MovedItems += added; res.MovedStacks++; }
                if (rem > 0) { remainder.Add(new AlchemyStack(s.ItemId, rem, s.Quality, s.Traits)); res.RemainderItems += rem; }
            }
            if (res.MovedItems > 0) component.SetInventorySnapshot(inv.ExportSnapshot());
            state.workshopStacks = remainder;
            res.LegacyStacksLeft = remainder.Count; res.TargetStacks = inv.StackKinds; res.TargetTotalItems = inv.TotalItems; res.Ok = true;
            return res;
        }
        public static string MigrateLegacyInventoryCommand(PluginSaveState state, string arg)
        {
            int entityId = 0; if (!string.IsNullOrWhiteSpace(arg)) int.TryParse(arg.Trim(), out entityId);
            PlanetFactory factory = GameMain.localPlanet == null ? null : GameMain.localPlanet.factory;
            if (entityId <= 0)
            {
                AlchemyWorkshopComponent[] active = AlchemyWorkshopComponent.ActiveSnapshotForFactory(factory);
                if (active.Length == 0) return "legacyMigrate;ok=False;error=no_active_workshop";
                if (active.Length > 1) return "legacyMigrate;ok=False;error=multiple_active_workshops_specify_entityId";
                entityId = active[0].EntityId;
            }
            AlchemyWorkshopComponent comp;
            if (factory == null || !AlchemyWorkshopComponent.TryGetForEntity(factory, entityId, out comp) || comp == null)
                return "legacyMigrate;ok=False;error=workshop_not_found";
            return MigrateLegacyInventory(state, comp).ToCode();
        }
        public static List<AlchemyStack> Stacks(PluginSaveState state)
        {
            if (state == null) return new List<AlchemyStack>();
            if (state.workshopStacks == null) state.workshopStacks = new List<AlchemyStack>();
            return state.workshopStacks;
        }
        public static AlchemyInventory LoadInventory(PluginSaveState state)
        {
            return AlchemyInventory.FromSnapshot(Stacks(state));
        }
        public static void SaveInventory(PluginSaveState state, AlchemyInventory inventory)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            state.workshopStacks = inventory == null ? new List<AlchemyStack>() : inventory.ExportSnapshot();
        }
        /// <summary>Manual synthesis via the Core engine using the formal native snapshot talents and quality cap. Commits state inventory only on success.</summary>
        public static AlchemySynthesisResult ExecuteManual(PluginSaveState state, AlchemySynthesisRequest request)
        {
            if (state == null || request == null) return AlchemySynthesisResult.Fail("null_argument");
            AtelierNativeTalentSnapshot.Refresh(GameMain.history);
            if (request.Talents == null) request.Talents = AtelierNativeTalentSnapshot.Alchemy;
            request.QualityCap = AtelierNativeTalentSnapshot.QualityCap;
            AlchemyInventory inv = LoadInventory(state);
            AlchemySynthesisResult result = AlchemyWorkshopEngine.Execute(inv, request);
            if (result.Success) SaveInventory(state, inv);
            return result;
        }
        public static string InventoryStatus(PluginSaveState state)
        {
            PlanetFactory factory = GameMain.localPlanet == null ? null : GameMain.localPlanet.factory;
            AlchemyWorkshopComponent[] buildings = AlchemyWorkshopComponent.ActiveSnapshotForFactory(factory);
            if (buildings.Length > 0)
            {
                int totalStacks = 0, totalItems = 0, autoBuildings = 0; var parts = new List<string>();
                AlchemyWorkshopComponent[] allActive = AlchemyWorkshopComponent.AllActiveSnapshot();
                int globalActiveBuildings = allActive.Length;
                var globalFactories = new HashSet<PlanetFactory>();
                for (int gi = 0; gi < allActive.Length; gi++) { PlanetFactory gf = allActive[gi] == null ? null : allActive[gi].Factory; if (gf != null) globalFactories.Add(gf); }
                for (int i = 0; i < buildings.Length; i++)
                {
                    AlchemyWorkshopComponent c = buildings[i];
                    AlchemyInventory inv = AlchemyInventory.FromSnapshot(c.InventorySnapshot());
                    totalStacks += inv.StackKinds; totalItems += inv.TotalItems; if (c.HasAutoScheme) autoBuildings++;
                    string items = inv.Stacks.Count == 0 ? "empty" : string.Join(";", inv.Stacks.Select(s => FormatStack(s)));
                    parts.Add("#" + c.EntityId + "{stacks=" + inv.StackKinds + ";totalItems=" + inv.TotalItems + ";items=" + items + ";batchProgress=" + c.BatchProgress
                        + ";hasScheme=" + (c.HasAutoScheme ? "true" : "false") + ";cycleProgress=" + c.CycleProgressTicks + ";requiredTicks=" + c.AutoCycleRequiredTicks
                        + ";basePower=" + c.AutoCyclePower + ";auto=" + AtelierWorkshopActions.DescribeAutoState(c) + "}");
                }
                int legacyStacks = state == null || state.workshopStacks == null ? 0 : state.workshopStacks.Count;
                return "ok=workshopBuildings;activeBuildings=" + buildings.Length + ";stacks=" + totalStacks + ";totalItems=" + totalItems + ";autoBuildings=" + autoBuildings
                    + ";legacyAic2Stacks=" + legacyStacks + ";globalActiveBuildings=" + globalActiveBuildings + ";globalFactories=" + globalFactories.Count
                    + ";buildings=[" + string.Join(",", parts) + "]";
            }
            AlchemyInventory legacyInv = LoadInventory(state);
            string legacyItems = legacyInv.Stacks.Count == 0 ? "empty" : string.Join(";", legacyInv.Stacks.Select(s => FormatStack(s)));
            AlchemyWorkshopComponent[] allLegacyActive = AlchemyWorkshopComponent.AllActiveSnapshot();
            var legacyFactories = new HashSet<PlanetFactory>();
            for (int gi = 0; gi < allLegacyActive.Length; gi++) { PlanetFactory gf = allLegacyActive[gi] == null ? null : allLegacyActive[gi].Factory; if (gf != null) legacyFactories.Add(gf); }
            return "ok=workshopLegacyInventory;activeBuildings=0;stacks=" + legacyInv.StackKinds + ";totalItems=" + legacyInv.TotalItems + ";items=" + legacyItems + ";actualWorkshopBuilding=false"
                + ";globalActiveBuildings=" + allLegacyActive.Length + ";globalFactories=" + legacyFactories.Count;
        }
        private static string FormatStack(AlchemyStack s)
        {
            if (s == null) return string.Empty;
            return s.ItemId + "x" + s.Count + "@q" + s.Quality + (s.Traits == null || s.Traits.Count == 0 ? string.Empty : "[+" + string.Join(",", s.Traits) + "]");
        }
    }

    public sealed class WorkshopLegacyMigrationResult
    {
        public bool Ok;
        public string Error = string.Empty;
        public int MovedStacks, MovedItems, RemainderItems, LegacyStacksLeft, TargetStacks, TargetTotalItems;
        public string ToCode()
        {
            if (!Ok) return "legacyMigrate;ok=False;error=" + Error;
            return "legacyMigrate;ok=True;movedStacks=" + MovedStacks + ";movedItems=" + MovedItems + ";remainderItems=" + RemainderItems
                + ";legacyStacksLeft=" + LegacyStacksLeft + ";targetStacks=" + TargetStacks + ";targetTotalItems=" + TargetTotalItems;
        }
        public string ToDisplayZh()
        {
            if (!Ok) return "导入旧库存失败：" + (Error == "no_state" ? "存档状态不可用" : Error == "no_workshop" ? "未选中工坊建筑" : Error);
            if (MovedItems == 0) return RemainderItems > 0 ? "旧库存无法导入（工坊堆叠已满，保留 " + RemainderItems + " 件在旧库存）" : "没有可导入的旧库存";
            return "已导入旧库存 " + MovedItems + " 件（" + MovedStacks + " 种）" + (RemainderItems > 0 ? "；其余 " + RemainderItems + " 件保留在旧库存" : "");
        }
    }
}
