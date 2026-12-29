using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using AtelierIcarus.Core;
using DSPCore;
using UnityEngine;
using UnityEngine.UI;

namespace AtelierIcarus
{
    /// <summary>
    /// Player UI for the cloned calibration station. Uses its own PlayerAction_Inspect subscription (a separate field
    /// from AtelierWorkshopUi, never replacing the workshop handler) and closes native function windows before
    /// opening the DSPCore window.
    /// </summary>
    public static class CalibrationStationUi
    {
        internal const string TemplateRandomKey = "ateliericarus.ui.calibration.template.random";
        internal const string TemplateAlphaKey = "ateliericarus.ui.calibration.template.alpha";
        internal const string TemplateBetaKey = "ateliericarus.ui.calibration.template.beta";
        internal const string TemplateGammaKey = "ateliericarus.ui.calibration.template.gamma";
        internal const string TemplateDeltaKey = "ateliericarus.ui.calibration.template.delta";
        internal const string CloseKey = "ateliericarus.ui.calibration.close";

        private static CalibrationStationWindow _window;
        private static PlayerAction_Inspect _hookedInspect;
        private static ModContext _textsMod;
        private static bool _textsRegistered;
        public static bool HookAttached { get { return _hookedInspect != null; } }
        public static bool IsOpen { get { return _window != null && !_window.destroyed && _window.active; } }
        public static int OpenedCount { get; private set; }
        public static int InspectEventCalls { get; private set; }
        public static CalibrationStationWindow WindowForTest { get { return _window; } }

        public static void EnsureInspectHook()
        {
            PlayerAction_Inspect inspect = GameMain.mainPlayer == null || GameMain.mainPlayer.controller == null ? null : GameMain.mainPlayer.controller.actionInspect;
            if (inspect == null || ReferenceEquals(_hookedInspect, inspect)) return;
            _hookedInspect = inspect;
            _hookedInspect.onInspecteeChange += OnInspecteeChange;
            AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [CalibrationStationUi] inspect-hook-attached");
        }

        public static void OnInspecteeChange(EObjectType objType, int objId)
        {
            InspectEventCalls++;
            try
            {
                if (objType != EObjectType.None || objId <= 0) { CloseWindow(); return; }
                PlanetFactory factory = GameMain.localPlanet == null ? null : GameMain.localPlanet.factory;
                if (factory == null || factory.entityPool == null || objId >= factory.entityPool.Length) { CloseWindow(); return; }
                CalibrationStationComponent component;
                if (!CalibrationStationComponent.TryGetForEntity(factory, objId, out component)) { CloseWindow(); return; }
                UIGame ui = UIRoot.instance == null ? null : UIRoot.instance.uiGame;
                if (ui != null) { try { ui.ShutAllFunctionWindow(); } catch (Exception) { } }
                Show(component);
            }
            catch (Exception ex)
            {
                AtelierIcarusPlugin.RuntimeLog?.LogWarning("[Atelier-Icarus] [CalibrationStationUi] inspect-handler error: " + ex.Message);
            }
        }

        public static void Show(CalibrationStationComponent component)
        {
            if (component == null) return;
            ModContext mod = AtelierIcarusPlugin.Mod;
            if (mod == null)
            {
                AtelierIcarusPlugin.RuntimeLog?.LogWarning("[Atelier-Icarus] [CalibrationStationUi] window-create-failed: Mod context is missing");
                return;
            }
            EnsureTexts(mod);
            try { if (GameMain.history != null) AtelierNativeTalentSnapshot.Refresh(GameMain.history); }
            catch (Exception) { }
            try
            {
                if (_window == null || _window.destroyed)
                {
                    _window = mod.CreateWindow<CalibrationStationWindow>("atelier-calibration-station-window", "");
                    AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [CalibrationStationUi] window-created");
                }
                _window.Configure(component);
                if (!_window.active) _window.Open();
                OpenedCount++;
                AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [CalibrationStationUi] window-opened componentEntity=" + component.EntityId + ";twk02Unlocked=" + (AtelierNativeTalentSnapshot.Alchemy.TWK02 != 0));
            }
            catch (Exception ex)
            {
                AtelierIcarusPlugin.RuntimeLog?.LogError("[Atelier-Icarus] [CalibrationStationUi] window-open failed: " + ex.Message);
            }
        }

        public static void CloseWindow()
        {
            if (_window != null && !_window.destroyed && _window.active) _window.Close();
        }

        public static void Reset()
        {
            CloseWindow();
        }

        internal static string TemplateName(int template)
        {
            switch (template)
            {
                case 0: return "α（alpha）";
                case 1: return "β（beta）";
                case 2: return "γ（gamma）";
                case 3: return "δ（delta）";
                default: return "随机（四模板）";
            }
        }

        private static void EnsureTexts(ModContext mod)
        {
            if (mod == null || mod.Localization == null) return;
            if (_textsRegistered && ReferenceEquals(_textsMod, mod)) return;
            SetText(mod, TemplateRandomKey, "随机", "Random");
            SetText(mod, TemplateAlphaKey, "α", "α");
            SetText(mod, TemplateBetaKey, "β", "β");
            SetText(mod, TemplateGammaKey, "γ", "γ");
            SetText(mod, TemplateDeltaKey, "δ", "δ");
            SetText(mod, CloseKey, "关闭", "Close");
            _textsMod = mod;
            _textsRegistered = true;
        }

        private static void SetText(ModContext mod, string key, string zh, string en)
        {
            mod.Localization.SetText(key, "zh-CN", zh);
            mod.Localization.SetText(key, "en-US", en);
        }
    }

    /// <summary>DSPCore standard UiWindow for the calibration station. Reads only public component/DSPCore APIs; no component behavior changes.</summary>
    public sealed class CalibrationStationWindow : UiWindow
    {
        private const string InitialStatusZh = "供电、进度与储物仓读取自当前校准台；TWK02 解锁后可指定 α/β/γ/δ，否则仅随机四模板。";

        private CalibrationStationComponent _component;
        private UiPagedList<CalibrationStorageEntry> _list;
        private Text _summaryText;
        private Text _templateText;
        private Text _storageSummaryText;
        private Text _statusText;
        private UIButton[] _templateButtons;
        private float _nextRefreshTime;

        public string SummaryText { get { return _summaryText == null ? string.Empty : _summaryText.text; } }
        public string StatusText { get { return _statusText == null ? string.Empty : _statusText.text; } }
        public string StorageSummaryText { get { return _storageSummaryText == null ? string.Empty : _storageSummaryText.text; } }
        public int ListSourceCount { get { return CurrentStorageEntries().Count; } }
        public CalibrationStationComponent ComponentForTest { get { return _component; } }

        public void Configure(CalibrationStationComponent component)
        {
            _component = component;
            RefreshNow();
        }

        public void RefreshNow()
        {
            if (_summaryText != null) _summaryText.text = BuildOperationSummary();
            if (_templateText != null) _templateText.text = BuildTemplateStatus();
            if (_storageSummaryText != null) _storageSummaryText.text = BuildStorageCategorySummary();
            UpdateTemplateButtons();
        }

        public override void _OnCreate()
        {
            _templateButtons = new UIButton[5];
            RectTransform root = GetComponent<RectTransform>();
            root.sizeDelta = new Vector2(WindowWidth, WindowHeight);
            LayoutGrid layout = GridDsl.Grid(
                rows: new LayoutTrack[] { GridDsl.Px(116f), GridDsl.Px(180f), GridDsl.Fr(1f), GridDsl.Px(50f) },
                cols: new LayoutTrack[] { GridDsl.Fr(1f) },
                rowGap: 10f,
                children: new LayoutNode[]
                {
                    GridDsl.ContentCard(
                        rows: new LayoutTrack[] { GridDsl.Px(32f), GridDsl.Fr(1f) },
                        cols: new LayoutTrack[] { GridDsl.Fr(1f) },
                        rowGap: 4f,
                        children: new LayoutNode[]
                        {
                            GridDsl.TextNode("炼金校准台", fontSize: 24, anchor: TextAnchor.MiddleLeft).At(0, 0),
                            GridDsl.TextNode("正在读取校准台状态...", fontSize: 13, anchor: TextAnchor.UpperLeft, wrap: true).At(1, 0)
                                .OnBuilt(t => { _summaryText = t; })
                        }).At(0, 0),
                    GridDsl.Grid(
                        rows: new LayoutTrack[] { GridDsl.Fr(1f) },
                        cols: new LayoutTrack[] { GridDsl.Fr(0.58f), GridDsl.Fr(0.42f) },
                        columnGap: 12f,
                        children: new LayoutNode[]
                        {
                            BuildTemplateCard().At(0, 0),
                            BuildStorageSummaryCard().At(0, 1)
                        }).At(1, 0),
                    GridDsl.ContentCard(
                        rows: new LayoutTrack[] { GridDsl.Px(28f), GridDsl.Fr(1f) },
                        cols: new LayoutTrack[] { GridDsl.Fr(1f) },
                        rowGap: 4f,
                        children: new LayoutNode[]
                        {
                            GridDsl.TextNode("储物仓内容（实时）", fontSize: 15, anchor: TextAnchor.MiddleLeft).At(0, 0),
                            GridDsl.Node((wnd, cell) =>
                            {
                                float width = cell.sizeDelta.x > 0f ? cell.sizeDelta.x : 900f;
                                float height = cell.sizeDelta.y > 0f ? cell.sizeDelta.y : 340f;
                                _list = Ui.PagedList<CalibrationStorageEntry>(cell, 0f, 0f, width, height,
                                    keySelector: e => e.GridIndex + "|" + e.ItemId,
                                    bind: BindStorageSlot,
                                    configure: o =>
                                    {
                                        o.ObjectName = "calibration-storage-paged";
                                        o.PageSize = 6;
                                        o.EmptyText = "储物仓为空";
                                    });
                                _list.Source = CurrentStorageEntries;
                                _list.RefreshInterval = 0.5f;
                            }).At(1, 0).Name("calibration-storage-list")
                        }).At(2, 0),
                    GridDsl.ContentCard(
                        rows: new LayoutTrack[] { GridDsl.Fr(1f) },
                        cols: new LayoutTrack[] { GridDsl.Fr(1f), GridDsl.Px(110f) },
                        children: new LayoutNode[]
                        {
                            GridDsl.TextNode(InitialStatusZh, fontSize: 13, anchor: TextAnchor.MiddleLeft).At(0, 0)
                                .OnBuilt(t => { _statusText = t; }),
                            GridDsl.ButtonNode(CalibrationStationUi.CloseKey, () => Close()).At(0, 1)
                        }).At(3, 0)
                });
            GridDsl.BuildLayout(this, root, layout);
            RefreshNow();
        }

        protected override void _OnUpdate()
        {
            base._OnUpdate();
            float now = Time.unscaledTime;
            if (now < _nextRefreshTime) return;
            _nextRefreshTime = now + 0.25f;
            RefreshNow();
        }

        private LayoutGrid BuildTemplateCard()
        {
            return GridDsl.ContentCard(
                rows: new LayoutTrack[] { GridDsl.Px(28f), GridDsl.Fr(1f), GridDsl.Px(38f) },
                cols: new LayoutTrack[] { GridDsl.Fr(1f) },
                rowGap: 4f,
                children: new LayoutNode[]
                {
                    GridDsl.TextNode("TWK02 定向校准模板", fontSize: 15, anchor: TextAnchor.MiddleLeft).At(0, 0),
                    GridDsl.TextNode("当前模板读取中...", fontSize: 12, anchor: TextAnchor.UpperLeft, wrap: true).At(1, 0)
                        .OnBuilt(t => { _templateText = t; }),
                    GridDsl.Grid(
                        rows: new LayoutTrack[] { GridDsl.Px(36f) },
                        cols: new LayoutTrack[] { GridDsl.Fr(1f), GridDsl.Fr(1f), GridDsl.Fr(1f), GridDsl.Fr(1f), GridDsl.Fr(1f) },
                        columnGap: 4f,
                        children: new LayoutNode[]
                        {
                            GridDsl.ButtonNode(CalibrationStationUi.TemplateRandomKey, () => SelectTemplate(-1)).At(0, 0)
                                .OnBuilt(b => { _templateButtons[0] = b; }),
                            GridDsl.ButtonNode(CalibrationStationUi.TemplateAlphaKey, () => SelectTemplate(0)).At(0, 1)
                                .OnBuilt(b => { _templateButtons[1] = b; }),
                            GridDsl.ButtonNode(CalibrationStationUi.TemplateBetaKey, () => SelectTemplate(1)).At(0, 2)
                                .OnBuilt(b => { _templateButtons[2] = b; }),
                            GridDsl.ButtonNode(CalibrationStationUi.TemplateGammaKey, () => SelectTemplate(2)).At(0, 3)
                                .OnBuilt(b => { _templateButtons[3] = b; }),
                            GridDsl.ButtonNode(CalibrationStationUi.TemplateDeltaKey, () => SelectTemplate(3)).At(0, 4)
                                .OnBuilt(b => { _templateButtons[4] = b; })
                        }).At(2, 0)
                });
        }

        private LayoutGrid BuildStorageSummaryCard()
        {
            return GridDsl.ContentCard(
                rows: new LayoutTrack[] { GridDsl.Px(28f), GridDsl.Fr(1f) },
                cols: new LayoutTrack[] { GridDsl.Fr(1f) },
                rowGap: 4f,
                children: new LayoutNode[]
                {
                    GridDsl.TextNode("储物仓摘要", fontSize: 15, anchor: TextAnchor.MiddleLeft).At(0, 0),
                    GridDsl.TextNode("正在读取储物仓...", fontSize: 12, anchor: TextAnchor.UpperLeft, wrap: true).At(1, 0)
                        .OnBuilt(t => { _storageSummaryText = t; })
                });
        }

        private void SelectTemplate(int templateIndex)
        {
            if (_component == null) { SetStatus("校准台不存在"); return; }
            bool unlocked = AtelierNativeTalentSnapshot.Alchemy.TWK02 != 0;
            if (templateIndex >= 0 && !unlocked)
            {
                SetStatus("原生 TWK02「定向校准」尚未解锁：只能使用随机四模板");
                RefreshNow();
                return;
            }
            EngineHost host = AtelierIcarusPlugin.Instance == null ? null : AtelierIcarusPlugin.Instance.Host;
            if (host == null) { SetStatus("插件宿主尚未初始化"); return; }
            string argument = templateIndex < 0 ? "off" : templateIndex == 0 ? "a" : templateIndex == 1 ? "b" : templateIndex == 2 ? "c" : "d";
            string result;
            try { result = host.SelectCalibrationTemplate(argument); }
            catch (Exception ex) { SetStatus("模板选择失败：" + ex.Message); return; }
            if (!string.IsNullOrEmpty(result) && result.StartsWith("error=TWK02-locked", StringComparison.Ordinal))
                SetStatus("原生 TWK02「定向校准」尚未解锁：只能使用随机四模板");
            else if (!string.IsNullOrEmpty(result) && result.StartsWith("error=", StringComparison.Ordinal))
                SetStatus("模板选择失败：" + result);
            else
                SetStatus(templateIndex < 0 ? "已恢复随机四模板" : "已选择定向模板 " + CalibrationStationUi.TemplateName(templateIndex));
            RefreshNow();
        }

        private string BuildOperationSummary()
        {
            if (_component == null) return "校准台不存在";
            StorageComponent storage = _component.GetStorageComponent();
            int required = RequiredTicksFor(storage);
            string progress = _component.ProgressTicks + "/" + (required > 0 ? required.ToString(CultureInfo.InvariantCulture) : "—") + " ticks";
            return "供电：" + (_component.LastPowered ? "已供电" : "未供电或电网不足") + "（电网供给 " + Percent(_component.LastGridServe) + "）"
                + " ｜ 当前进度：" + progress + " ｜ 累计完成：" + _component.CompletedCount;
        }

        private string BuildTemplateStatus()
        {
            PluginSaveState state = AtelierIcarusPlugin.RuntimeTalentState;
            int selected = state == null ? -1 : state.calibrationTemplate;
            bool unlocked = AtelierNativeTalentSnapshot.Alchemy.TWK02 != 0;
            return "当前：" + CalibrationStationUi.TemplateName(selected) + " ｜ "
                + (unlocked ? "原生 TWK02 已解锁，可指定 α/β/γ/δ" : "原生 TWK02「定向校准」未解锁：仅随机四模板");
        }

        private string BuildStorageCategorySummary()
        {
            StorageComponent storage = _component == null ? null : _component.GetStorageComponent();
            if (storage == null) return "未找到对应储物仓";
            if (!CalibrationRuntimeConfig.Resolved) return "运行时物品尚未解析";
            int modules = 0;
            foreach (int id in CalibrationRuntimeConfig.ModuleIds.Values) modules += storage.GetItemCount(id);
            int t1 = DataCount(storage, CalibrationTier.T1), t2 = DataCount(storage, CalibrationTier.T2), t3 = DataCount(storage, CalibrationTier.T3);
            int t4 = DataCount(storage, CalibrationTier.T4), t5 = DataCount(storage, CalibrationTier.T5), legend = DataCount(storage, CalibrationTier.Legend);
            int essence = CalibrationRuntimeConfig.BossEssenceId > 0 ? storage.GetItemCount(CalibrationRuntimeConfig.BossEssenceId) : 0;
            int productKinds = 0, productCount = 0;
            var countedIds = new HashSet<int>();
            foreach (int id in CalibrationRuntimeConfig.VariantIds.Values)
            {
                if (!countedIds.Add(id)) continue;
                int count = storage.GetItemCount(id);
                if (count > 0) { productKinds++; productCount += count; }
            }
            var sb = new StringBuilder();
            sb.Append("未校准模块 ").Append(modules).Append(" 件 ｜ 校准数据 T1 ").Append(t1).Append(" / T2 ").Append(t2).Append(" / T3 ").Append(t3)
              .Append(" / T4 ").Append(t4).Append(" / T5 ").Append(t5).Append(" / 传说 ").Append(legend)
              .Append(" ｜ 首领源质 ").Append(essence).Append(" ｜ 已校准成品 ").Append(productKinds).Append(" 种 / ").Append(productCount).Append(" 件");
            return sb.ToString();
        }

        private static int DataCount(StorageComponent storage, CalibrationTier tier)
        {
            int id;
            return CalibrationRuntimeConfig.DataIds.TryGetValue(tier, out id) ? storage.GetItemCount(id) : 0;
        }

        private static int RequiredTicksFor(StorageComponent storage)
        {
            if (storage == null || !CalibrationRuntimeConfig.Resolved) return 0;
            bool hasModule = false;
            foreach (int id in CalibrationRuntimeConfig.ModuleIds.Values)
                if (storage.GetItemCount(id) > 0) { hasModule = true; break; }
            if (!hasModule) return 0;
            foreach (CalibrationTier tier in new[] { CalibrationTier.T1, CalibrationTier.T2, CalibrationTier.T3, CalibrationTier.T4, CalibrationTier.T5, CalibrationTier.Legend })
            {
                int dataId;
                if (!CalibrationRuntimeConfig.DataIds.TryGetValue(tier, out dataId) || storage.GetItemCount(dataId) <= 0) continue;
                if (tier == CalibrationTier.Legend && (CalibrationRuntimeConfig.BossEssenceId <= 0 || storage.GetItemCount(CalibrationRuntimeConfig.BossEssenceId) < 1)) return 0;
                return CalibrationRules.DurationTicks(tier);
            }
            return 0;
        }

        private IReadOnlyList<CalibrationStorageEntry> CurrentStorageEntries()
        {
            if (_component == null) return Array.Empty<CalibrationStorageEntry>();
            StorageComponent storage = _component.GetStorageComponent();
            if (storage == null || storage.grids == null) return Array.Empty<CalibrationStorageEntry>();
            var list = new List<CalibrationStorageEntry>();
            for (int i = 0; i < storage.grids.Length; i++)
            {
                var grid = storage.grids[i];
                if (grid.itemId > 0 && grid.count > 0)
                    list.Add(new CalibrationStorageEntry { GridIndex = i, ItemId = grid.itemId, Count = grid.count });
            }
            return list;
        }

        private static void BindStorageSlot(int index, CalibrationStorageEntry item, UiPagedSlot slot)
        {
            slot.Title.text = ItemName(item.ItemId) + " ×" + item.Count;
            slot.Subtitle.text = "储物格 #" + item.GridIndex;
            slot.Status.text = "物品 #" + item.ItemId;
            slot.ClearIcon();
            slot.HideProgress();
        }

        private static string ItemName(int itemId)
        {
            try
            {
                ItemProto proto = LDB.items.Select(itemId);
                if (proto != null && !string.IsNullOrEmpty(proto.name)) return proto.name;
            }
            catch (Exception) { }
            return "物品 #" + itemId;
        }

        private static string Percent(float value)
        {
            float clamped = Mathf.Clamp01(value);
            return (clamped * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%";
        }

        private void UpdateTemplateButtons()
        {
            if (_templateButtons == null) return;
            bool unlocked = AtelierNativeTalentSnapshot.Alchemy.TWK02 != 0;
            for (int i = 0; i < _templateButtons.Length; i++)
            {
                UIButton button = _templateButtons[i];
                if (button == null || button.button == null) continue;
                button.button.interactable = i == 0 || unlocked;
            }
        }

        private void SetStatus(string text)
        {
            if (_statusText != null) _statusText.text = text ?? string.Empty;
        }
    }

    /// <summary>One non-empty grid of the station's storage; used only by the window's paged list.</summary>
    public sealed class CalibrationStorageEntry
    {
        public int GridIndex;
        public int ItemId;
        public int Count;
    }
}
