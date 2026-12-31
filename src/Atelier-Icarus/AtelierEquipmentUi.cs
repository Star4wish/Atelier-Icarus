using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using AtelierIcarus.Core;
using DSPCore;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace AtelierIcarus
{
    /// <summary>
    /// Player-facing five-slot equipment window. Every equip/unequip is a real main-package transaction; an old
    /// item that cannot be returned because the package is full triggers a rollback, never item loss.
    /// </summary>
    public static class AtelierEquipmentUi
    {
        internal const string SlotMainKey = "ateliericarus.ui.equipment.slot.main";
        internal const string SlotSecondaryKey = "ateliericarus.ui.equipment.slot.secondary";
        internal const string SlotShieldKey = "ateliericarus.ui.equipment.slot.shield";
        internal const string SlotArmorKey = "ateliericarus.ui.equipment.slot.armor";
        internal const string SlotThrusterKey = "ateliericarus.ui.equipment.slot.thruster";
        internal const string EquipKey = "ateliericarus.ui.equipment.equip";
        internal const string UnequipKey = "ateliericarus.ui.equipment.unequip";
        internal const string RefreshKey = "ateliericarus.ui.equipment.refresh";
        internal const string CloseKey = "ateliericarus.ui.equipment.close";
        private const string OpenKey = "ateliericarus.ui.equipment.open";
        private const string WindowId = "atelier-equipment-window";
        private const string OpenMechaButtonName = "AtelierIcarusEquipmentOpenButton";

        private static AtelierEquipmentWindow _window;
        private static object _hotkey;
        private static bool _installed;

        public static bool IsOpen
        {
            get { return _window != null && !_window.destroyed && _window.active; }
        }

        public static void Install()
        {
            if (_installed) return;
            ModContext mod = AtelierIcarusPlugin.Mod;
            if (mod == null)
            {
                LogWarning("install skipped: Mod context is missing");
                return;
            }
            RegisterTexts(mod);

            MethodInfo onCreate = AccessTools.Method(typeof(UIMechaWindow), "_OnCreate");
            if (onCreate == null) throw new MissingMethodException(typeof(UIMechaWindow).FullName, "_OnCreate");
            Harmony harmony = new Harmony(AtelierIcarusPlugin.PluginGuid + ".equipmentui");
            MethodInfo postfix = AccessTools.Method(typeof(AtelierEquipmentUi), nameof(OnMechaWindowCreatePostfix));
            if (postfix == null) throw new MissingMethodException(typeof(AtelierEquipmentUi).FullName, nameof(OnMechaWindowCreatePostfix));
            harmony.Patch(onCreate, postfix: new HarmonyMethod(postfix));
            try
            {
                _hotkey = mod.BindKey(AtelierIcarusPlugin.PluginGuid + ":equipment.window", "伊卡洛斯装备", "F7", OnHotkeyPressed);
            }
            catch
            {
                try { harmony.Unpatch(onCreate, HarmonyPatchType.Postfix, harmony.Id); }
                catch (Exception) { }
                _hotkey = null;
                throw;
            }

            _installed = true;
            LogInfo("INSTALLED hotkey=F7;handle=" + (_hotkey != null ? "registered" : "missing") + ";mechaWindowButton=postfix");
        }

        public static void Reset()
        {
            CloseWindow();
        }

        public static void ResetState()
        {
            Reset();
        }

        public static void Show()
        {
            if (DSPGame.IsMenuDemo || GameMain.mainPlayer == null) return;
            ModContext mod = AtelierIcarusPlugin.Mod;
            if (mod == null)
            {
                LogWarning("window-create-failed: Mod context is missing");
                return;
            }
            RegisterTexts(mod);
            EnsureSnapshotFresh();
            try
            {
                if (_window == null || _window.destroyed)
                {
                    _window = mod.CreateWindow<AtelierEquipmentWindow>(WindowId, "");
                    LogInfo("window-created");
                }
                if (!_window.active) _window.Open();
                _window.RefreshNow();
            }
            catch (Exception ex)
            {
                LogError("window-create/open failed: " + ex.Message);
            }
        }

        public static void CloseWindow()
        {
            if (_window != null && !_window.destroyed && _window.active) _window.Close();
        }

        /// <summary>Native Mecha window injection: inserts exactly one top-anchored button and never relies on the window's changing height.</summary>
        public static void OnMechaWindowCreatePostfix(UIMechaWindow __instance)
        {
            if (__instance == null || AtelierIcarusPlugin.Mod == null) return;
            RectTransform root = __instance.rectTrans;
            if (root == null) return;
            if (root.Find(OpenMechaButtonName) != null) return;
            try
            {
                UIButton button = Ui.Button(root, 0f, 0f, OpenKey, OnOpenButtonClicked, 104f, 14, OpenMechaButtonName);
                if (button == null) return;
                Ui.SetText(button, OpenKey);
                RectTransform buttonRect = button.transform as RectTransform;
                if (buttonRect != null)
                {
                    buttonRect.anchorMin = new Vector2(1f, 1f);
                    buttonRect.anchorMax = new Vector2(1f, 1f);
                    buttonRect.pivot = new Vector2(1f, 1f);
                    buttonRect.anchoredPosition = new Vector2(-108f, -14f);
                    buttonRect.sizeDelta = new Vector2(88f, 26f);
                }
                button.transform.SetAsLastSibling();
                LogInfo("mecha-window button injected");
            }
            catch (Exception ex)
            {
                LogError("mecha-window button injection failed: " + ex.Message);
            }
        }

        public static bool SlotAccepts(int slotIndex, GearVariant variant)
        {
            if (variant == null || slotIndex < 0 || slotIndex > 4) return false;
            if ((int)variant.Slot == slotIndex) return true;
            if (slotIndex >= 1 && slotIndex <= 4 && variant.Slot == GearSlot.Secondary)
            {
                CombatKeyFlags keys = AtelierNativeTalentSnapshot.CombatKeyFlags;
                return keys != null && keys.HasBarrageFlood;
            }
            return false;
        }

        public static bool TryEquipVariant(int slotIndex, string stableKey, out string message)
        {
            GearVariant variant;
            if (!GearCatalog.TryGet(stableKey, out variant) || variant == null)
            {
                message = "未知装备变体";
                return false;
            }
            return TryEquipVariant(slotIndex, variant, out message);
        }

        public static bool TryEquipVariant(int slotIndex, GearVariant variant, out string message)
        {
            message = string.Empty;
            if (variant == null) { message = "未知装备变体"; return false; }
            if (slotIndex < 0 || slotIndex > 4) { message = "无效的装备槽位"; return false; }
            if (DSPGame.IsMenuDemo) { message = "菜单演示模式下不能更换装备"; return false; }
            Player player = GameMain.mainPlayer;
            StorageComponent package = player == null ? null : player.package;
            if (player == null || package == null) { message = "玩家背包不可用"; return false; }
            PluginSaveState state = AtelierIcarusPlugin.RuntimeTalentState;
            if (state == null || state.loadout == null || state.loadout.Length != 5)
            {
                message = "装备存档状态不可用";
                return false;
            }

            EnsureSnapshotFresh();
            if (!SlotAccepts(slotIndex, variant))
            {
                if (slotIndex >= 1 && slotIndex <= 4 && variant.Slot == GearSlot.Secondary)
                    message = "槽位 " + (slotIndex + 1) + " 需要先解锁“弹幕洪流”才能装配副炮";
                else
                    message = "槽位 " + (slotIndex + 1) + "（" + SlotName(slotIndex) + "）不能装配该装备";
                return false;
            }

            int targetId;
            if (!AtelierRuntimeItemMap.TryGet(variant.StableKey, out targetId))
            {
                message = "目标装备尚未解析为实际物品";
                return false;
            }

            string oldKey = state.loadout[slotIndex];
            if (!string.IsNullOrEmpty(oldKey) && string.Equals(oldKey, variant.StableKey, StringComparison.Ordinal))
            {
                message = "该槽位已经装备相同变体";
                return true;
            }

            GearVariant oldVariant = null;
            int oldId = 0;
            if (!string.IsNullOrEmpty(oldKey))
            {
                if (!GearCatalog.TryGet(oldKey, out oldVariant) || oldVariant == null)
                {
                    message = "当前槽位的装备数据无效，换装已中止";
                    return false;
                }
                if (!AtelierRuntimeItemMap.TryGet(oldKey, out oldId))
                {
                    message = "当前槽位的装备尚未解析为实际物品，换装已中止";
                    return false;
                }
            }

            int targetInc;
            int taken = package.TakeItem(targetId, 1, out targetInc);
            if (taken != 1)
            {
                message = "背包中没有可用的目标装备，换装未执行";
                return false;
            }

            if (oldVariant != null)
            {
                int oldRemain;
                int oldAdded;
                try
                {
                    oldAdded = package.AddItem(oldId, 1, 0, out oldRemain, false);
                }
                catch (Exception ex)
                {
                    RollbackTarget(package, targetId, targetInc);
                    LogError("equip old-item return threw: " + ex.Message);
                    message = "背包操作异常，换装已撤销";
                    return false;
                }
                if (oldAdded != 1)
                {
                    bool rolledBack = RollbackTarget(package, targetId, targetInc);
                    message = rolledBack
                        ? "背包已满，无法退回旧装备，换装已撤销"
                        : "背包已满，无法退回旧装备，换装已撤销；但目标装备退回失败，请立即反馈";
                    return false;
                }
            }

            state.loadout[slotIndex] = variant.StableKey;
            bool synced = ApplyEquippedState();
            message = "已装备 " + GearLabel(variant) + " 到槽位 " + (slotIndex + 1) + "（" + SlotName(slotIndex) + "）"
                + (synced ? string.Empty : "；属性同步出现异常，详见日志");
            return true;
        }

        public static bool TryUnequipSlot(int slotIndex, out string message)
        {
            message = string.Empty;
            if (slotIndex < 0 || slotIndex > 4) { message = "无效的装备槽位"; return false; }
            if (DSPGame.IsMenuDemo) { message = "菜单演示模式下不能卸下装备"; return false; }
            Player player = GameMain.mainPlayer;
            StorageComponent package = player == null ? null : player.package;
            if (player == null || package == null) { message = "玩家背包不可用"; return false; }
            PluginSaveState state = AtelierIcarusPlugin.RuntimeTalentState;
            if (state == null || state.loadout == null || state.loadout.Length != 5)
            {
                message = "装备存档状态不可用";
                return false;
            }

            string oldKey = state.loadout[slotIndex];
            if (string.IsNullOrEmpty(oldKey)) { message = "该槽位为空"; return false; }
            GearVariant oldVariant;
            if (!GearCatalog.TryGet(oldKey, out oldVariant) || oldVariant == null)
            {
                message = "当前槽位的装备数据无效，卸装已中止";
                return false;
            }
            int oldId;
            if (!AtelierRuntimeItemMap.TryGet(oldKey, out oldId))
            {
                message = "当前槽位的装备尚未解析为实际物品，卸装已中止";
                return false;
            }

            int remain;
            int added;
            try
            {
                added = package.AddItem(oldId, 1, 0, out remain, false);
            }
            catch (Exception ex)
            {
                LogError("unequip return threw: " + ex.Message);
                message = "背包操作异常，卸装已中止";
                return false;
            }
            if (added != 1)
            {
                message = "背包已满，卸装已中止，装备仍保留在槽位";
                return false;
            }

            state.loadout[slotIndex] = null;
            bool synced = ApplyEquippedState();
            message = "已卸下 " + GearLabel(oldVariant) + "（槽位 " + (slotIndex + 1) + "）"
                + (synced ? string.Empty : "；属性同步出现异常，详见日志");
            return true;
        }

        internal static void EnsureSnapshotFresh()
        {
            try
            {
                if (GameMain.history != null) AtelierNativeTalentSnapshot.Refresh(GameMain.history);
            }
            catch (Exception ex)
            {
                LogWarning("snapshot refresh failed: " + ex.Message);
            }
        }

        private static bool ApplyEquippedState()
        {
            bool ok = true;
            try
            {
                AtelierIcarusPlugin plugin = AtelierIcarusPlugin.Instance;
                if (plugin == null || plugin.Host == null)
                {
                    LogError("SyncGearBonuses unavailable: Host is missing");
                    ok = false;
                }
                else
                {
                    plugin.Host.SyncGearBonuses();
                }
            }
            catch (Exception ex)
            {
                LogError("SyncGearBonuses failed: " + ex.Message);
                ok = false;
            }
            try
            {
                if (GameMain.history != null) AtelierNativeTalentSnapshot.Refresh(GameMain.history);
            }
            catch (Exception ex)
            {
                LogError("snapshot refresh after gear change failed: " + ex.Message);
                ok = false;
            }
            try
            {
                if (GameMain.mainPlayer != null && GameMain.mainPlayer.mecha != null)
                    MechaStatBridge.Recompute(GameMain.mainPlayer.mecha);
            }
            catch (Exception ex)
            {
                LogError("MechaStatBridge.Recompute failed: " + ex.Message);
                ok = false;
            }
            return ok;
        }

        private static bool RollbackTarget(StorageComponent package, int itemId, int inc)
        {
            int remain;
            int added = 0;
            try
            {
                added = package.AddItem(itemId, 1, inc, out remain, false);
            }
            catch (Exception ex)
            {
                LogError("rollback target throw: " + ex.Message);
            }
            if (added == 1) return true;

            try
            {
                added = package.AddItem(itemId, 1, 0, out remain, false);
            }
            catch (Exception ex)
            {
                LogError("rollback target fallback throw: " + ex.Message);
            }
            if (added == 1)
            {
                LogWarning("rollback target succeeded without original inc; itemId=" + itemId);
                return true;
            }
            LogError("rollback target failed; itemId=" + itemId + "; item may still be in the package");
            return false;
        }

        private static void RegisterTexts(ModContext mod)
        {
            if (mod == null || mod.Localization == null) return;
            SetText(mod, OpenKey, "装备", "Gear");
            SetText(mod, SlotMainKey, "主炮", "Main");
            SetText(mod, SlotSecondaryKey, "副炮", "Secondary");
            SetText(mod, SlotShieldKey, "护盾", "Shield");
            SetText(mod, SlotArmorKey, "装甲", "Armor");
            SetText(mod, SlotThrusterKey, "推进", "Thruster");
            SetText(mod, EquipKey, "装备选中物品", "Equip Selected");
            SetText(mod, UnequipKey, "卸装目标槽位", "Unequip Slot");
            SetText(mod, RefreshKey, "刷新", "Refresh");
            SetText(mod, CloseKey, "关闭", "Close");
        }

        private static void SetText(ModContext mod, string key, string zh, string en)
        {
            mod.Localization.SetText(key, "zh-CN", zh);
            mod.Localization.SetText(key, "en-US", en);
        }

        internal static string SlotName(int slotIndex)
        {
            switch (slotIndex)
            {
                case 0: return "主炮";
                case 1: return "副炮";
                case 2: return "护盾";
                case 3: return "装甲";
                default: return "推进";
            }
        }

        internal static string RarityLabel(GearRarity rarity)
        {
            switch (rarity)
            {
                case GearRarity.Fine: return "精良";
                case GearRarity.Rare: return "稀有";
                default: return "传说";
            }
        }

        internal static string GearLabel(GearVariant variant)
        {
            if (variant == null || variant.Base == null) return "未知装备";
            return variant.Base.NameZh + " MK" + variant.Mark + " " + RarityLabel(variant.Rarity);
        }

        internal static string BonusSummary(GearVariant variant, int maxCount)
        {
            if (variant == null || variant.Bonuses == null || variant.Bonuses.Count == 0) return "无节点加成";
            StringBuilder sb = new StringBuilder();
            int shown = 0;
            for (int i = 0; i < variant.Bonuses.Count; i++)
            {
                NodeRankBonus bonus = variant.Bonuses[i];
                if (bonus == null) continue;
                if (shown > 0) sb.Append('、');
                TalentArtBinding art;
                string name = AtelierTalentArtBindings.TryGet(bonus.NodeId, out art) && art != null && !string.IsNullOrEmpty(art.NameZh)
                    ? art.NameZh : bonus.NodeId;
                sb.Append(name).Append('+').Append(bonus.Ranks);
                shown++;
                if (maxCount > 0 && shown >= maxCount)
                {
                    if (shown < variant.Bonuses.Count) sb.Append('…');
                    break;
                }
            }
            return sb.Length == 0 ? "无节点加成" : sb.ToString();
        }

        private static void OnHotkeyPressed()
        {
            if (IsOpen) CloseWindow();
            else Show();
        }

        private static void OnOpenButtonClicked()
        {
            Show();
        }

        private static void LogInfo(string message)
        {
            try { AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [EquipmentUi] " + message); }
            catch (Exception) { }
        }

        private static void LogWarning(string message)
        {
            try { AtelierIcarusPlugin.RuntimeLog?.LogWarning("[Atelier-Icarus] [EquipmentUi] " + message); }
            catch (Exception) { }
        }

        private static void LogError(string message)
        {
            try { AtelierIcarusPlugin.RuntimeLog?.LogError("[Atelier-Icarus] [EquipmentUi] " + message); }
            catch (Exception) { }
        }
    }

    /// <summary>DSPCore standard window for the five equipment slots, real-package variant list and combat stats summary.</summary>
    public sealed class AtelierEquipmentWindow : UiWindow
    {
        private const string InitialStatusZh = "选择目标槽位，在右侧背包列表选中变体后点击“装备选中物品”；背包已满时道具不会丢失。";

        private UiPagedList<GearVariant> _list;
        private Text _summaryText;
        private Text _slotText;
        private Text _targetText;
        private Text _statusText;
        private int _targetSlot;
        private float _nextTextRefresh;

        public void RefreshNow()
        {
            if (_summaryText != null)
            {
                CombatStatSheet stats = AtelierNativeTalentSnapshot.CombatStats;
                _summaryText.text = stats == null ? "战斗属性尚未刷新" : stats.ToSummaryZh();
            }
            if (_targetText != null)
            {
                _targetText.text = "目标槽位：" + AtelierEquipmentUi.SlotName(_targetSlot) + "（" + (_targetSlot + 1) + "/5）";
            }
            if (_slotText != null) _slotText.text = BuildSlotsSummary();
        }

        public override void _OnCreate()
        {
            RectTransform root = GetComponent<RectTransform>();
            root.sizeDelta = new Vector2(WindowWidth, WindowHeight);
            LayoutGrid layout = GridDsl.Grid(
                rows: new LayoutTrack[] { GridDsl.Px(124f), GridDsl.Fr(1f), GridDsl.Px(38f), GridDsl.Px(44f) },
                cols: new LayoutTrack[] { GridDsl.Fr(1f) },
                rowGap: 10f,
                children: new LayoutNode[]
                {
                    GridDsl.ContentCard(
                        rows: new LayoutTrack[] { GridDsl.Px(30f), GridDsl.Fr(1f) },
                        cols: new LayoutTrack[] { GridDsl.Fr(1f) },
                        rowGap: 4f,
                        children: new LayoutNode[]
                        {
                            GridDsl.TextNode("伊卡洛斯 · 五槽装备", fontSize: 24, anchor: TextAnchor.MiddleLeft).At(0, 0),
                            GridDsl.TextNode("战斗属性加载中...", fontSize: 12, anchor: TextAnchor.UpperLeft, wrap: true).At(1, 0)
                                .OnBuilt(t => { _summaryText = t; })
                        }).At(0, 0),
                    GridDsl.Grid(
                        rows: new LayoutTrack[] { GridDsl.Fr(1f) },
                        cols: new LayoutTrack[] { GridDsl.Fr(0.9f), GridDsl.Fr(1.1f) },
                        columnGap: 12f,
                        children: new LayoutNode[]
                        {
                            BuildSlotsCard().At(0, 0),
                            BuildInventoryCard().At(0, 1)
                        }).At(1, 0),
                    GridDsl.Grid(
                        rows: new LayoutTrack[] { GridDsl.Px(38f) },
                        cols: new LayoutTrack[] { GridDsl.Fr(1f), GridDsl.Fr(1f), GridDsl.Fr(1f), GridDsl.Px(110f) },
                        columnGap: 8f,
                        children: new LayoutNode[]
                        {
                            GridDsl.ButtonNode(AtelierEquipmentUi.EquipKey, OnEquip).At(0, 0),
                            GridDsl.ButtonNode(AtelierEquipmentUi.UnequipKey, OnUnequip).At(0, 1),
                            GridDsl.ButtonNode(AtelierEquipmentUi.RefreshKey, OnRefresh).At(0, 2),
                            GridDsl.ButtonNode(AtelierEquipmentUi.CloseKey, () => Close()).At(0, 3)
                        }).At(2, 0),
                    GridDsl.ContentCard(
                        rows: new LayoutTrack[] { GridDsl.Fr(1f) },
                        cols: new LayoutTrack[] { GridDsl.Fr(1f) },
                        children: new LayoutNode[]
                        {
                            GridDsl.TextNode(InitialStatusZh, fontSize: 13, anchor: TextAnchor.MiddleLeft).At(0, 0)
                                .OnBuilt(t => { _statusText = t; })
                        }).At(3, 0)
                });
            GridDsl.BuildLayout(this, root, layout);
            RefreshNow();
        }

        private LayoutGrid BuildSlotsCard()
        {
            return GridDsl.ContentCard(
                rows: new LayoutTrack[] { GridDsl.Px(28f), GridDsl.Px(34f), GridDsl.Px(22f), GridDsl.Fr(1f) },
                cols: new LayoutTrack[] { GridDsl.Fr(1f) },
                rowGap: 4f,
                children: new LayoutNode[]
                {
                    GridDsl.TextNode("已装备（5 槽）", fontSize: 15, anchor: TextAnchor.MiddleLeft).At(0, 0),
                    GridDsl.Grid(
                        rows: new LayoutTrack[] { GridDsl.Px(32f) },
                        cols: new LayoutTrack[] { GridDsl.Fr(1f), GridDsl.Fr(1f), GridDsl.Fr(1f), GridDsl.Fr(1f), GridDsl.Fr(1f) },
                        columnGap: 4f,
                        children: new LayoutNode[]
                        {
                            GridDsl.ButtonNode(AtelierEquipmentUi.SlotMainKey, () => SelectSlot(0)).At(0, 0),
                            GridDsl.ButtonNode(AtelierEquipmentUi.SlotSecondaryKey, () => SelectSlot(1)).At(0, 1),
                            GridDsl.ButtonNode(AtelierEquipmentUi.SlotShieldKey, () => SelectSlot(2)).At(0, 2),
                            GridDsl.ButtonNode(AtelierEquipmentUi.SlotArmorKey, () => SelectSlot(3)).At(0, 3),
                            GridDsl.ButtonNode(AtelierEquipmentUi.SlotThrusterKey, () => SelectSlot(4)).At(0, 4)
                        }).At(1, 0),
                    GridDsl.TextNode("目标槽位：主炮（1/5）", fontSize: 13, anchor: TextAnchor.MiddleLeft).At(2, 0)
                        .OnBuilt(t => { _targetText = t; }),
                    GridDsl.TextNode("正在读取装备槽位...", fontSize: 12, anchor: TextAnchor.UpperLeft, wrap: true).At(3, 0)
                        .OnBuilt(t => { _slotText = t; })
                });
        }

        private LayoutGrid BuildInventoryCard()
        {
            return GridDsl.ContentCard(
                rows: new LayoutTrack[] { GridDsl.Px(28f), GridDsl.Px(20f), GridDsl.Fr(1f) },
                cols: new LayoutTrack[] { GridDsl.Fr(1f) },
                rowGap: 4f,
                children: new LayoutNode[]
                {
                    GridDsl.TextNode("真实背包中的可装备变体", fontSize: 15, anchor: TextAnchor.MiddleLeft).At(0, 0),
                    GridDsl.TextNode("点击选中一行，再按“装备选中物品”", fontSize: 12, anchor: TextAnchor.MiddleLeft).At(1, 0),
                    GridDsl.Node((wnd, cell) =>
                    {
                        float width = cell.sizeDelta.x > 0f ? cell.sizeDelta.x : 560f;
                        float height = cell.sizeDelta.y > 0f ? cell.sizeDelta.y : 360f;
                        _list = Ui.PagedList<GearVariant>(cell, 0f, 0f, width, height,
                            keySelector: v => v.StableKey,
                            bind: BindSlot,
                            configure: o =>
                            {
                                o.ObjectName = "equipment-inventory-paged";
                                o.PageSize = 6;
                                o.EmptyText = "背包中没有可装备的变体";
                            });
                        _list.Source = CurrentInventory;
                        _list.RefreshInterval = 0.5f;
                    }).At(2, 0).Name("equipment-inventory-list")
                });
        }

        protected override void _OnUpdate()
        {
            base._OnUpdate();
            float now = Time.unscaledTime;
            if (now < _nextTextRefresh) return;
            _nextTextRefresh = now + 0.2f;
            RefreshNow();
        }

        private void SelectSlot(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex > 4) return;
            _targetSlot = slotIndex;
            RefreshNow();
        }

        private void OnEquip()
        {
            if (_list == null)
            {
                SetStatus("背包列表尚未就绪");
                return;
            }
            string key = _list.SelectedKey;
            if (string.IsNullOrEmpty(key))
            {
                SetStatus("请先在背包列表中选择一个装备变体");
                return;
            }
            string message;
            try
            {
                AtelierEquipmentUi.TryEquipVariant(_targetSlot, key, out message);
            }
            catch (Exception ex)
            {
                AtelierIcarusPlugin.RuntimeLog?.LogError("[Atelier-Icarus] [EquipmentUi] equip exception: " + ex);
                message = "换装过程中出现异常，已中止；请查看日志";
            }
            SetStatus(message);
            if (_list != null) _list.Invalidate();
            RefreshNow();
        }

        private void OnUnequip()
        {
            string message;
            try
            {
                AtelierEquipmentUi.TryUnequipSlot(_targetSlot, out message);
            }
            catch (Exception ex)
            {
                AtelierIcarusPlugin.RuntimeLog?.LogError("[Atelier-Icarus] [EquipmentUi] unequip exception: " + ex);
                message = "卸装过程中出现异常，已中止；请查看日志";
            }
            SetStatus(message);
            if (_list != null) _list.Invalidate();
            RefreshNow();
        }

        private void OnRefresh()
        {
            AtelierEquipmentUi.EnsureSnapshotFresh();
            if (_list != null) _list.Invalidate();
            RefreshNow();
            SetStatus("已刷新装备列表与战斗属性");
        }

        private string BuildSlotsSummary()
        {
            PluginSaveState state = AtelierIcarusPlugin.RuntimeTalentState;
            string[] loadout = state == null ? null : state.loadout;
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < 5; i++)
            {
                if (i > 0) sb.Append('\n');
                sb.Append(i == _targetSlot ? ">" : " ").Append(' ');
                sb.Append(AtelierEquipmentUi.SlotName(i)).Append(": ");
                string key = loadout != null && i < loadout.Length ? loadout[i] : null;
                if (string.IsNullOrEmpty(key))
                {
                    sb.Append("空");
                    continue;
                }
                GearVariant variant;
                if (!GearCatalog.TryGet(key, out variant) || variant == null)
                {
                    sb.Append("无效数据");
                    continue;
                }
                sb.Append(AtelierEquipmentUi.GearLabel(variant));
                sb.Append(" | ").Append(AtelierEquipmentUi.BonusSummary(variant, 0));
            }
            return sb.ToString();
        }

        private static IReadOnlyList<GearVariant> CurrentInventory()
        {
            Player player = GameMain.mainPlayer;
            StorageComponent package = player == null ? null : player.package;
            if (package == null) return Array.Empty<GearVariant>();
            List<GearVariant> list = new List<GearVariant>();
            for (int i = 0; i < GearCatalog.Variants.Count; i++)
            {
                GearVariant variant = GearCatalog.Variants[i];
                int itemId;
                if (!AtelierRuntimeItemMap.TryGet(variant.StableKey, out itemId)) continue;
                if (package.GetItemCount(itemId) > 0) list.Add(variant);
            }
            return list;
        }

        private static void BindSlot(int index, GearVariant item, UiPagedSlot slot)
        {
            slot.Title.text = AtelierEquipmentUi.GearLabel(item);
            slot.Subtitle.text = AtelierEquipmentUi.SlotName((int)item.Slot) + " · " + AtelierEquipmentUi.BonusSummary(item, 2);
            int count = 0;
            int itemId;
            if (GameMain.mainPlayer != null && GameMain.mainPlayer.package != null
                && AtelierRuntimeItemMap.TryGet(item.StableKey, out itemId))
            {
                count = GameMain.mainPlayer.package.GetItemCount(itemId);
            }
            slot.Status.text = "背包 ×" + count;
            slot.ClearIcon();
            slot.HideProgress();
        }

        private void SetStatus(string text)
        {
            if (_statusText != null) _statusText.text = text ?? string.Empty;
        }
    }
}
