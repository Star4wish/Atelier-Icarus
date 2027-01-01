using System;
using System.Collections.Generic;
using System.Linq;
using AtelierIcarus.Core;
using DSPCore;
using UnityEngine;
using UnityEngine.UI;

namespace AtelierIcarus
{
    /// <summary>DSPCore standard UiWindow for the Atelier workshop with two switchable views: the original inventory/transfer
    /// view and the A-stage interactive alchemy workbench (recipe/material selection, board editing, live preview, manual
    /// synthesis and auto-scheme arming). All UI previews are dry runs; only explicit execute buttons mutate real state.</summary>
    public sealed partial class AtelierWorkshopWindow : UiWindow
    {
        private AlchemyWorkshopComponent _component;
        private UiPagedList<AlchemyStack> _list;
        private Text _summaryText;
        private Text _statusText;

        public void Configure(AlchemyWorkshopComponent component)
        {
            bool changed = !ReferenceEquals(_component, component);
            _component = component;
            if (changed) ResetWorkshopViewState();
            RefreshWorkshopWindow();
            if (changed) SelectWorkshopView((int)WorkshopView.Inventory);
        }
        public string SummaryText { get { return _summaryText == null ? string.Empty : _summaryText.text; } }
        public int ListSourceCount { get { return CurrentStacks().Count; } }

        private IReadOnlyList<AlchemyStack> CurrentStacks()
        {
            if (_component == null) return Array.Empty<AlchemyStack>();
            try { return _component.InventorySnapshot(); }
            catch (Exception) { return Array.Empty<AlchemyStack>(); }
        }

        public override void _OnCreate() { BuildWorkshopWindow(); }

        private void OnDeposit()
        {
            if (_component == null) { SetStatus("工坊建筑不存在"); return; }
            SetStatus(AtelierWorkshopActions.DepositCarriers(_component).ToDisplayZh());
            if (_list != null) _list.Invalidate();
        }
        private void OnDepositBasic()
        {
            if (_component == null) { SetStatus("工坊建筑不存在"); return; }
            SetStatus(AtelierWorkshopActions.DepositStarterReagents(_component).ToDisplayZh());
            if (_list != null) _list.Invalidate();
        }
        private void OnWithdraw()
        {
            if (_component == null) { SetStatus("工坊建筑不存在"); return; }
            SetStatus(AtelierWorkshopActions.WithdrawCarriers(_component).ToDisplayZh());
            if (_list != null) _list.Invalidate();
        }
        private void OnRefresh()
        {
            if (_list != null) _list.Invalidate();
            SetStatus("已刷新自管库存");
        }
        private void OnDisarm()
        {
            if (_component == null) { SetStatus("工坊建筑不存在"); return; }
            bool cleared = AtelierWorkshopActions.DisarmAuto(_component);
            SetStatus(cleared ? "已停止自动方案并清除保存的方案" : "当前没有自动方案");
            if (_list != null) _list.Invalidate();
        }
        private void OnImportLegacy()
        {
            if (_component == null) { SetStatus("工坊建筑不存在"); return; }
            WorkshopLegacyMigrationResult res = AtelierWorkshopHost.MigrateLegacyInventory(AtelierIcarusPlugin.RuntimeTalentState, _component);
            SetStatus(res.ToDisplayZh());
            if (_list != null) _list.Invalidate();
        }
        private void OnWithdrawKeys()
        {
            if (_component == null) { SetStatus("工坊建筑不存在"); return; }
            SetStatus(AtelierWorkshopActions.WithdrawFixedKeys(_component).ToDisplayZh());
            if (_list != null) _list.Invalidate();
        }
        private void SetStatus(string text) { if (_statusText != null) _statusText.text = text ?? string.Empty; }

        private static void BindSlot(int index, AlchemyStack item, UiPagedSlot slot)
        {
            AtelierItemSpec spec;
            VanillaStarterReagentDef starter;
            string name = AtelierContentCatalog.TryGet(item.ItemId, out spec) ? spec.NameZh
                : (AlchemyPieceCatalog.TryGetStarterReagent(item.ItemId, out starter) ? starter.NameZh : item.ItemId);
            slot.Title.text = name + " ×" + item.Count;
            slot.Subtitle.text = "品质 " + item.Quality + " · 特性 " + (item.Traits == null || item.Traits.Count == 0 ? "无" : string.Join("、", item.Traits));
            slot.Status.text = item.ItemId;
            slot.ClearIcon();
            slot.HideProgress();
        }

        protected override void _OnUpdate()
        {
            base._OnUpdate();
            int kinds = 0, total = 0; string summary;
            if (_component == null) summary = "工坊建筑不存在";
            else
            {
                var snap = _component.InventorySnapshot();
                kinds = snap.Count; for (int i = 0; i < snap.Count; i++) total += snap[i].Count;
                summary = "自管库存 " + kinds + " 种 / " + total + " 件 · TW04进度 " + _component.BatchProgress + " · 品质上限 " + AtelierNativeTalentSnapshot.QualityCap + " · 自动:" + AtelierWorkshopActions.DescribeAutoState(_component);
            }
            if (_summaryText != null) _summaryText.text = summary;
            UpdateWorkshopView();
        }
    }

    /// <summary>Opens the DSPCore workshop window when the player inspects an alchemy-workshop building entity.
    /// Subscribes to PlayerAction_Inspect.onInspecteeChange after UIGame's own handler, so the native storage window is closed first.</summary>
    public static class AtelierWorkshopUi
    {
        private static AtelierWorkshopWindow _window;
        private static PlayerAction_Inspect _hookedInspect;
        public static bool IsOpen { get { return _window != null && !_window.destroyed && _window.active; } }
        public static bool HookAttached { get { return _hookedInspect != null; } }
        public static int OpenedCount { get; private set; }
        public static int InspectEventCalls { get; private set; }
        public static AtelierWorkshopWindow WindowForTest { get { return _window; } }

        public static void EnsureInspectHook()
        {
            PlayerAction_Inspect inspect = GameMain.mainPlayer == null || GameMain.mainPlayer.controller == null ? null : GameMain.mainPlayer.controller.actionInspect;
            if (inspect == null || ReferenceEquals(_hookedInspect, inspect)) return;
            _hookedInspect = inspect;
            _hookedInspect.onInspecteeChange += OnInspecteeChange;
            AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [AlchemyWorkshopUi] inspect-hook-attached");
        }

        public static void OnInspecteeChange(EObjectType objType, int objId)
        {
            InspectEventCalls++;
            try
            {
                if (objType != EObjectType.None || objId <= 0) { CloseWindow(); return; }
                PlanetFactory factory = GameMain.localPlanet == null ? null : GameMain.localPlanet.factory;
                if (factory == null || factory.entityPool == null || objId >= factory.entityPool.Length) { CloseWindow(); return; }
                AlchemyWorkshopComponent comp;
                if (!AlchemyWorkshopComponent.TryGetForEntity(factory, objId, out comp)) { CloseWindow(); return; }
                UIGame ui = UIRoot.instance == null ? null : UIRoot.instance.uiGame;
                if (ui != null) { try { ui.ShutAllFunctionWindow(); } catch (Exception) { } }
                Show(comp);
            }
            catch (Exception ex) { AtelierIcarusPlugin.RuntimeLog?.LogWarning("[Atelier-Icarus] [AlchemyWorkshopUi] inspect-handler error: " + ex.Message); }
        }

        public static void Show(AlchemyWorkshopComponent component)
        {
            if (component == null) return;
            if (_window == null || _window.destroyed)
            {
                ModContext mod = AtelierIcarusPlugin.Mod;
                if (mod == null)
                {
                    AtelierIcarusPlugin.RuntimeLog?.LogWarning("[Atelier-Icarus] [AlchemyWorkshopUi] window-create-failed: Mod context is missing");
                    return;
                }
                _window = mod.CreateWindow<AtelierWorkshopWindow>("atelier-workshop-window", "");
                AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [AlchemyWorkshopUi] window-created");
            }
            try { if (GameMain.history != null) AtelierNativeTalentSnapshot.Refresh(GameMain.history); }
            catch (Exception) { }
            _window.Configure(component);
            if (!_window.active) _window.Open();
            OpenedCount++;
            AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [AlchemyWorkshopUi] window-opened componentEntity=" + component.EntityId + ";inventoryKinds=" + component.InventorySnapshot().Count + ";active=" + _window.active);
        }

        public static void CloseWindow()
        {
            if (_window != null && !_window.destroyed && _window.active) _window.Close();
        }
    }

    public sealed class WorkshopTransferResult
    {
        public bool Ok;
        public string Action = string.Empty;
        public string Error = string.Empty;
        public int Moved, Kinds, SkippedFull, PackageFullRemain, InventoryStacks, InventoryTotal;

        public string ToCode()
        {
            if (!Ok) return Action + ";ok=False;error=" + Error;
            return Action + ";ok=True;moved=" + Moved + ";kinds=" + Kinds + ";skippedFull=" + SkippedFull + ";packageFullRemain=" + PackageFullRemain + ";inventoryStacks=" + InventoryStacks + ";inventoryTotal=" + InventoryTotal;
        }
        public string ToDisplayZh()
        {
            if (!Ok) return "操作失败：" + (Error == "no_workshop" ? "未选中工坊建筑" : Error == "no_player" ? "玩家背包不可用" : Error);
            if (Action == "deposit")
            {
                if (Moved > 0) return "已存入雾核 " + Moved + " 件（" + Kinds + " 种）" + (SkippedFull > 0 ? "；另有 " + SkippedFull + " 件因堆叠上限未存入" : "");
                return SkippedFull > 0 ? "自管库存中该雾核堆叠已满，未存入" : "背包中没有可存入的精英/Boss雾核素材";
            }
            if (Action == "depositbasic")
            {
                if (Moved > 0) return "已存入基础矿材 " + Moved + " 件（" + Kinds + " 种）" + (SkippedFull > 0 ? "；另有 " + SkippedFull + " 件因堆叠上限未存入" : "");
                return SkippedFull > 0 ? "自管库存中基础矿材堆叠已满，未存入" : "背包中没有可存入的基础矿材（铁块/玻璃/铜块/高纯硅块/棱镜）";
            }
            if (Action == "withdrawkeys")
            {
                if (Moved > 0) return "已取出K类凭证 " + Moved + " 件（" + Kinds + " 种；固定普通物品，品质/特性不随行）" + (PackageFullRemain > 0 ? "；背包已满，余 " + PackageFullRemain + " 件留在自管库存" : "");
                return PackageFullRemain > 0 ? "背包已满，无法取出凭证（件数保留在自管库存）" : "自管库存中没有可取出的K类凭证（key.* 固定成品）";
            }
            if (Moved > 0) return "已取出雾核 " + Moved + " 件（" + Kinds + " 种）" + (PackageFullRemain > 0 ? "；背包已满，余 " + PackageFullRemain + " 件留在自管库存" : "");
            return PackageFullRemain > 0 ? "背包已满，无法取出雾核（件数保留在自管库存）" : "自管库存中没有可取出的雾核";
        }
    }

    /// <summary>Player-facing material transfer between the real player package and a workshop building's self-managed inventory for defined mist carriers only.
    /// Uses fixed carrier BaseQuality/TraitId from DarkFogCatalog; never converts dynamic M-class stacks back to vanilla items. TW04 progress/inventory remain transactional.</summary>
    public static class AtelierWorkshopActions
    {
        public static bool DisarmAuto(AlchemyWorkshopComponent component)
        {
            if (component == null || !component.HasAutoScheme) return false;
            component.DisarmAutoScheme();
            return true;
        }
        public static string DescribeAutoState(AlchemyWorkshopComponent component)
        {
            if (component == null) return "无工坊";
            if (!component.HasAutoScheme) return "无方案";
            string err = component.AutoLastStatus ?? string.Empty;
            string progress = component.CycleProgressTicks + "/" + Math.Max(1, component.EffectiveCycleRequiredTicks);
            if (err == "restored") return "已恢复 " + progress;
            if (err.Length == 0 || err == "armed" || err == "persist-seeded" || err == "in_progress" || err == "ready")
                return "进行中 " + progress;
            if (err == "idle" || err == "ok") return (component.CycleProgressTicks > 0 ? "运行 " : "就绪 ") + progress;
            return "保持(" + err + ") " + progress;
        }
        public static WorkshopTransferResult DepositCarriers(AlchemyWorkshopComponent component)
        {
            var res = new WorkshopTransferResult { Action = "deposit" };
            if (component == null) { res.Error = "no_workshop"; return res; }
            if (GameMain.mainPlayer == null || GameMain.mainPlayer.package == null) { res.Error = "no_player"; return res; }
            StorageComponent pkg = GameMain.mainPlayer.package;
            AtelierNativeTalentSnapshot.Refresh(GameMain.history);
            int cap = WorkshopTalentPolicy.ManagedBufferStackCap(100, AtelierNativeTalentSnapshot.Alchemy.TW03);
            AlchemyInventory inv = AlchemyInventory.FromSnapshot(component.InventorySnapshot());
            foreach (TraitCarrierDef c in DarkFogCatalog.Carriers)
            {
                int itemId;
                if (!AtelierRuntimeItemMap.TryGet(c.ItemId, out itemId)) continue;
                int have = pkg.GetItemCount(itemId); if (have <= 0) continue;
                string[] traits = { c.TraitId };
                int existing = inv.GetCount(c.ItemId, c.BaseQuality, traits);
                int room = cap - existing;
                if (room <= 0) { res.SkippedFull += have; continue; }
                int want = Math.Min(have, room);
                int sprayInc; int took = pkg.TakeItem(itemId, want, out sprayInc);
                if (took <= 0) continue;
                int remainder; int added = inv.Add(new AlchemyStack(c.ItemId, took, c.BaseQuality, traits), cap, out remainder);
                res.Moved += added; if (added > 0) res.Kinds++;
                if (took - added > 0)
                {
                    int back; pkg.AddItem(itemId, took - added, 0, out back, false);
                    res.SkippedFull += took - added;
                }
            }
            if (res.Moved > 0) component.SetInventorySnapshot(inv.ExportSnapshot());
            res.InventoryStacks = inv.StackKinds; res.InventoryTotal = inv.TotalItems; res.Ok = true;
            return res;
        }

        /// <summary>Deposit the five vanilla elemental starter reagents (iron/glass/copper/silicon/prism) from the player package
        /// into this workshop's self-managed inventory as reagent.vanilla.* with fixed base quality and no traits. Each item is
        /// moved up to the managed stack cap and any overflow is returned to the package (transactional rollback).</summary>
        public static WorkshopTransferResult DepositStarterReagents(AlchemyWorkshopComponent component)
        {
            var res = new WorkshopTransferResult { Action = "depositbasic" };
            if (component == null) { res.Error = "no_workshop"; return res; }
            if (GameMain.mainPlayer == null || GameMain.mainPlayer.package == null) { res.Error = "no_player"; return res; }
            StorageComponent pkg = GameMain.mainPlayer.package;
            AtelierNativeTalentSnapshot.Refresh(GameMain.history);
            int cap = WorkshopTalentPolicy.ManagedBufferStackCap(100, AtelierNativeTalentSnapshot.Alchemy.TW03);
            AlchemyInventory inv = AlchemyInventory.FromSnapshot(component.InventorySnapshot());
            foreach (VanillaStarterReagentDef def in AlchemyPieceCatalog.VanillaStarterReagents)
            {
                if (def == null || def.VanillaItemId <= 0 || string.IsNullOrEmpty(def.ItemId)) continue;
                int have = pkg.GetItemCount(def.VanillaItemId);
                if (have <= 0) continue;
                string[] traits = new string[0];
                int existing = inv.GetCount(def.ItemId, def.BaseQuality, traits);
                int room = cap - existing;
                if (room <= 0) { res.SkippedFull += have; continue; }
                int want = Math.Min(have, room);
                int sprayInc; int took = pkg.TakeItem(def.VanillaItemId, want, out sprayInc);
                if (took <= 0) continue;
                int remainder; int added = inv.Add(new AlchemyStack(def.ItemId, took, def.BaseQuality, traits), cap, out remainder);
                if (took - added > 0)
                {
                    int back; pkg.AddItem(def.VanillaItemId, took - added, 0, out back, false);
                    res.SkippedFull += took - added;
                }
                res.Moved += added; if (added > 0) res.Kinds++;
            }
            if (res.Moved > 0) component.SetInventorySnapshot(inv.ExportSnapshot());
            res.InventoryStacks = inv.StackKinds; res.InventoryTotal = inv.TotalItems; res.Ok = true;
            return res;
        }

        public static WorkshopTransferResult WithdrawCarriers(AlchemyWorkshopComponent component)
        {
            var res = new WorkshopTransferResult { Action = "withdraw" };
            if (component == null) { res.Error = "no_workshop"; return res; }
            if (GameMain.mainPlayer == null || GameMain.mainPlayer.package == null) { res.Error = "no_player"; return res; }
            StorageComponent pkg = GameMain.mainPlayer.package;
            AlchemyInventory inv = AlchemyInventory.FromSnapshot(component.InventorySnapshot());
            foreach (TraitCarrierDef c in DarkFogCatalog.Carriers)
            {
                int itemId;
                if (!AtelierRuntimeItemMap.TryGet(c.ItemId, out itemId)) continue;
                string[] traits = { c.TraitId };
                int have = inv.GetCount(c.ItemId, c.BaseQuality, traits); if (have <= 0) continue;
                int sprayRemain; int added = pkg.AddItem(itemId, have, 0, out sprayRemain, false);
                if (added > 0) { inv.TryConsume(c.ItemId, c.BaseQuality, traits, added); res.Moved += added; res.Kinds++; }
                res.PackageFullRemain += have - added;
            }
            if (res.Moved > 0) component.SetInventorySnapshot(inv.ExportSnapshot());
            res.InventoryStacks = inv.StackKinds; res.InventoryTotal = inv.TotalItems; res.Ok = true;
            return res;
        }
        /// <summary>Deliver fixed K-class key items (key.*) from the self-managed inventory into the real player package.
        /// K items are fixed ordinary goods, so dynamic quality/traits are intentionally stripped; non-key dynamic stacks stay inside.</summary>
        public static WorkshopTransferResult WithdrawFixedKeys(AlchemyWorkshopComponent component)
        {
            var res = new WorkshopTransferResult { Action = "withdrawkeys" };
            if (component == null) { res.Error = "no_workshop"; return res; }
            if (GameMain.mainPlayer == null || GameMain.mainPlayer.package == null) { res.Error = "no_player"; return res; }
            StorageComponent pkg = GameMain.mainPlayer.package;
            AlchemyInventory inv = AlchemyInventory.FromSnapshot(component.InventorySnapshot());
            var stacks = new List<AlchemyStack>(inv.Stacks);
            foreach (AlchemyStack s in stacks)
            {
                if (s == null || string.IsNullOrEmpty(s.ItemId) || !s.ItemId.StartsWith("key.", StringComparison.Ordinal)) continue;
                int itemId;
                if (!AtelierRuntimeItemMap.TryGet(s.ItemId, out itemId)) continue;
                int have = s.Count; if (have <= 0) continue;
                int sprayRemain; int added = pkg.AddItem(itemId, have, 0, out sprayRemain, false);
                if (added > 0) { inv.TryConsume(s.ItemId, s.Quality, s.Traits, added); res.Moved += added; res.Kinds++; }
                res.PackageFullRemain += have - added;
            }
            if (res.Moved > 0) component.SetInventorySnapshot(inv.ExportSnapshot());
            res.InventoryStacks = inv.StackKinds; res.InventoryTotal = inv.TotalItems; res.Ok = true;
            return res;
        }
    }
}
