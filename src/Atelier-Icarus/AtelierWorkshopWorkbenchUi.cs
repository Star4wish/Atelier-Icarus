using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using AtelierIcarus.Core;
using DSPCore;
using UnityEngine;
using UnityEngine.UI;

namespace AtelierIcarus
{
    public sealed partial class AtelierWorkshopWindow
    {
        private enum WorkshopView { Inventory = 0, Workbench = 1 }

        /// <summary>UI-side placement state. It never touches the building inventory; it is materialized into a normal
        /// AlchemySynthesisRequest for preview and execution. Piece shapes are engineering drafts declared in this file.</summary>
        private sealed class UiPlacement
        {
            public string MaterialKey = string.Empty;
            public string PieceCode = string.Empty;
            public int Rotation;
            public bool Mirror;
            public int Row;
            public int Col;
            public bool CellOnlyOverwrite;
            public ElementCode TuningElement = ElementCode.None;
            public bool LinkMorph;
        }

        private const int BoardSize = 3;
        private const string InitialWorkbenchStatusZh = "库存与存取：存入/取出雾核、取出K凭证、停止自动；调合工作台：选择配方与材料、点击棋盘放置、预览后执行手动调合或保存自动方案。";

        private int _activeView;
        private GameObject _inventoryViewRoot;
        private GameObject _workbenchViewRoot;
        private UIButton _inventoryTabButton;
        private UIButton _workbenchTabButton;
        private UiPagedList<AlchemyRecipe> _recipeList;
        private UiPagedList<AlchemyStack> _materialList;
        private UIButton[,] _cellButtons;
        private UIButton[] _traitButtons;
        private string[] _traitIds;
        private UIButton _rotateButton;
        private UIButton _mirrorButton;
        private UIButton _cellOnlyButton;
        private UIButton _undoButton;
        private UIButton _clearBoardButton;
        private UIButton _clickModeButton;
        private UIButton _tk01Button;
        private UIButton _tk02Button;
        private UIButton _tk03Button;
        private UIButton _catalystButton;
        private UIButton _executeButton;
        private UIButton _saveAutoButton;
        private UIButton _stopAutoButton;
        private UIButton _refreshButton;
        private Text _recipeSelectionText;
        private Text _materialSelectionText;
        private Text _boardStatusText;
        private Text _traitStatusText;
        private Text _previewText;
        private string _recipeKey = string.Empty;
        private readonly List<UiPlacement> _placements = new List<UiPlacement>();
        private readonly List<string> _selectedTraits = new List<string>();
        private int _selectedPlacementIndex = -1;
        private int _rotation;
        private bool _mirror;
        private bool _cellOnly;
        private bool _useExtraSlot;
        private bool _catalyst;
        private bool _boardSelectMode;
        private float _nextWorkbenchRefresh;

        private void ResetWorkshopViewState()
        {
            _recipeKey = string.Empty;
            ResetRecipeTransientState();
            _activeView = (int)WorkshopView.Inventory;
            _nextWorkbenchRefresh = 0f;
        }

        private void ResetRecipeTransientState()
        {
            _placements.Clear();
            _selectedTraits.Clear();
            _selectedPlacementIndex = -1;
            _rotation = 0;
            _mirror = false;
            _cellOnly = false;
            _useExtraSlot = false;
            _catalyst = false;
            _boardSelectMode = false;
        }

        private void RefreshWorkshopWindow()
        {
            if (_inventoryViewRoot == null || _workbenchViewRoot == null) return;
            ApplyWorkshopViewVisibility();
            UpdateTabLabels();
            if (_list != null) _list.Invalidate();
            if (_recipeList != null) _recipeList.Invalidate();
            if (_materialList != null) _materialList.Invalidate();
            if (_activeView == (int)WorkshopView.Workbench) RefreshWorkbenchPanel();
        }

        private void UpdateWorkshopView()
        {
            if (_inventoryViewRoot == null || _workbenchViewRoot == null) return;
            if (_activeView != (int)WorkshopView.Workbench) return;
            float now = Time.unscaledTime;
            if (now < _nextWorkbenchRefresh) return;
            _nextWorkbenchRefresh = now + 0.25f;
            RefreshWorkbenchPanel();
        }

        private void SelectWorkshopView(int view)
        {
            if (view != (int)WorkshopView.Inventory && view != (int)WorkshopView.Workbench) return;
            _activeView = view;
            ApplyWorkshopViewVisibility();
            UpdateTabLabels();
            if (_inventoryViewRoot == null || _workbenchViewRoot == null) return;
            if (view == (int)WorkshopView.Workbench)
            {
                RefreshNativeSnapshot();
                if (_recipeList != null) _recipeList.Invalidate();
                if (_materialList != null) _materialList.Invalidate();
                RefreshWorkbenchPanel();
            }
            else
            {
                if (_list != null) _list.Invalidate();
            }
        }

        private void ApplyWorkshopViewVisibility()
        {
            if (_inventoryViewRoot != null) _inventoryViewRoot.SetActive(_activeView == (int)WorkshopView.Inventory);
            if (_workbenchViewRoot != null) _workbenchViewRoot.SetActive(_activeView == (int)WorkshopView.Workbench);
        }

        private void UpdateTabLabels()
        {
            SetButtonLabel(_inventoryTabButton, (_activeView == (int)WorkshopView.Inventory ? "● " : string.Empty) + "库存与存取");
            SetButtonLabel(_workbenchTabButton, (_activeView == (int)WorkshopView.Workbench ? "● " : string.Empty) + "调合工作台");
        }

        private void BuildWorkshopWindow()
        {
            _cellButtons = new UIButton[BoardSize, BoardSize];
            RectTransform root = GetComponent<RectTransform>();
            root.sizeDelta = new Vector2(1060f, 760f);
            LayoutGrid inventoryView = BuildInventoryViewLayout();
            LayoutGrid workbenchView = BuildWorkbenchViewLayout();
            inventoryView.OnBuilt(rt => { _inventoryViewRoot = rt.gameObject; });
            workbenchView.OnBuilt(rt => { _workbenchViewRoot = rt.gameObject; });
            LayoutGrid layout = GridDsl.Grid(
                rows: new LayoutTrack[] { GridDsl.Px(68f), GridDsl.Px(34f), GridDsl.Fr(1f), GridDsl.Px(44f) },
                cols: new LayoutTrack[] { GridDsl.Fr(1f) },
                rowGap: 6f,
                children: new LayoutNode[]
                {
                    BuildHeaderLayout(),
                    BuildTabsLayout(),
                    inventoryView.At(2, 0),
                    workbenchView.At(2, 0),
                    BuildFooterLayout()
                });
            GridDsl.BuildLayout(this, root, layout);
            _activeView = (int)WorkshopView.Inventory;
            ApplyWorkshopViewVisibility();
            UpdateTabLabels();
            RefreshWorkshopWindow();
        }

        private LayoutGrid BuildHeaderLayout()
        {
            return GridDsl.ContentCard(
                rows: new LayoutTrack[] { GridDsl.Px(34f), GridDsl.Fr(1f) },
                cols: new LayoutTrack[] { GridDsl.Fr(1f) },
                rowGap: 4f,
                children: new LayoutNode[]
                {
                    GridDsl.TextNode("炼金工坊", fontSize: 24, anchor: TextAnchor.MiddleLeft).At(0, 0),
                    GridDsl.TextNode("正在读取库存...", fontSize: 13, anchor: TextAnchor.MiddleLeft).At(1, 0)
                        .OnBuilt(t => { _summaryText = t; })
                }).At(0, 0);
        }

        private LayoutGrid BuildTabsLayout()
        {
            return GridDsl.Grid(
                rows: new LayoutTrack[] { GridDsl.Px(34f) },
                cols: new LayoutTrack[] { GridDsl.Px(220f), GridDsl.Px(220f), GridDsl.Fr(1f) },
                columnGap: 8f,
                children: new LayoutNode[]
                {
                    GridDsl.ButtonNode("ateliericarus.ui.workshop.tab.inventory", () => SelectWorkshopView((int)WorkshopView.Inventory)).At(0, 0)
                        .OnBuilt(b => { _inventoryTabButton = b; }),
                    GridDsl.ButtonNode("ateliericarus.ui.workshop.tab.workbench", () => SelectWorkshopView((int)WorkshopView.Workbench)).At(0, 1)
                        .OnBuilt(b => { _workbenchTabButton = b; })
                }).At(1, 0);
        }

        private LayoutGrid BuildFooterLayout()
        {
            return GridDsl.ContentCard(
                rows: new LayoutTrack[] { GridDsl.Fr(1f) },
                cols: new LayoutTrack[] { GridDsl.Fr(1f), GridDsl.Px(120f) },
                columnGap: 8f,
                children: new LayoutNode[]
                {
                    GridDsl.TextNode(InitialWorkbenchStatusZh, fontSize: 12, anchor: TextAnchor.MiddleLeft).At(0, 0)
                        .OnBuilt(t => { _statusText = t; }),
                    GridDsl.ButtonNode("ateliericarus.ui.close", () => Close()).At(0, 1)
                }).At(3, 0);
        }

        private LayoutGrid BuildInventoryViewLayout()
        {
            return GridDsl.Grid(
                rows: new LayoutTrack[] { GridDsl.Fr(1f), GridDsl.Px(44f) },
                cols: new LayoutTrack[] { GridDsl.Fr(1f) },
                rowGap: 8f,
                children: new LayoutNode[]
                {
                    GridDsl.ContentCard(
                        rows: new LayoutTrack[] { GridDsl.Px(28f), GridDsl.Fr(1f) },
                        cols: new LayoutTrack[] { GridDsl.Fr(1f) },
                        rowGap: 6f,
                        children: new LayoutNode[]
                        {
                            GridDsl.TextNode("自管库存（每建筑独立，随建筑组件存档）", fontSize: 15, anchor: TextAnchor.MiddleLeft).At(0, 0),
                            GridDsl.Node((wnd, cell) =>
                            {
                                float width = cell.sizeDelta.x > 0f ? cell.sizeDelta.x : 900f;
                                float height = cell.sizeDelta.y > 0f ? cell.sizeDelta.y : 400f;
                                _list = Ui.PagedList<AlchemyStack>(cell, 0f, 0f, width, height,
                                    keySelector: s => s.ItemId + "|" + s.Quality + "|" + s.TraitKey,
                                    bind: BindSlot,
                                    configure: o => { o.ObjectName = "workshop-inventory-paged"; o.PageSize = 8; o.EmptyText = "暂无自管库存（可存入精英/Boss雾核）"; });
                                _list.Source = CurrentStacks;
                                _list.RefreshInterval = 0.5f;
                            }).At(1, 0).Name("workshop-inventory-list")
                        }).At(0, 0),
                    GridDsl.Grid(
                        rows: new LayoutTrack[] { GridDsl.Px(40f) },
                        cols: new LayoutTrack[] { GridDsl.Fr(1f), GridDsl.Fr(1f), GridDsl.Fr(1f), GridDsl.Fr(1f), GridDsl.Fr(1f), GridDsl.Fr(1f) },
                        columnGap: 8f,
                        children: new LayoutNode[]
                        {
                            GridDsl.ButtonNode("ateliericarus.ui.workshop.deposit", OnDeposit).At(0, 0),
                            GridDsl.ButtonNode("ateliericarus.ui.workshop.withdraw", OnWithdraw).At(0, 1),
                            GridDsl.ButtonNode("ateliericarus.ui.workshop.refresh", OnRefresh).At(0, 2),
                            GridDsl.ButtonNode("ateliericarus.ui.workshop.disarm", OnDisarm).At(0, 3),
                            GridDsl.ButtonNode("ateliericarus.ui.workshop.importlegacy", OnImportLegacy).At(0, 4),
                            GridDsl.ButtonNode("ateliericarus.ui.workshop.withdrawkeys", OnWithdrawKeys).At(0, 5)
                        }).At(1, 0)
                });
        }

        private LayoutGrid BuildWorkbenchViewLayout()
        {
            LayoutGrid top = GridDsl.Grid(
                rows: new LayoutTrack[] { GridDsl.Fr(1f) },
                cols: new LayoutTrack[] { GridDsl.Fr(0.50f), GridDsl.Fr(0.50f), GridDsl.Fr(0.95f) },
                columnGap: 10f,
                children: new LayoutNode[]
                {
                    BuildRecipeCard().At(0, 0),
                    BuildMaterialCard().At(0, 1),
                    BuildBoardCard().At(0, 2)
                });
            LayoutGrid middle = GridDsl.Grid(
                rows: new LayoutTrack[] { GridDsl.Fr(1f) },
                cols: new LayoutTrack[] { GridDsl.Fr(0.95f), GridDsl.Fr(1.05f) },
                columnGap: 10f,
                children: new LayoutNode[]
                {
                    BuildTraitCard().At(0, 0),
                    BuildPreviewCard().At(0, 1)
                });
            LayoutGrid actions = BuildActionBar();
            return GridDsl.Grid(
                rows: new LayoutTrack[] { GridDsl.Px(246f), GridDsl.Fr(1f), GridDsl.Px(104f) },
                cols: new LayoutTrack[] { GridDsl.Fr(1f) },
                rowGap: 6f,
                children: new LayoutNode[]
                {
                    top.At(0, 0),
                    middle.At(1, 0),
                    actions.At(2, 0)
                });
        }

        private LayoutGrid BuildRecipeCard()
        {
            return GridDsl.ContentCard(
                rows: new LayoutTrack[] { GridDsl.Px(24f), GridDsl.Px(18f), GridDsl.Fr(1f) },
                cols: new LayoutTrack[] { GridDsl.Fr(1f) },
                rowGap: 2f,
                children: new LayoutNode[]
                {
                    GridDsl.TextNode("配方列表（" + AlchemyRecipeCatalog.All.Count + " 条，工程草稿；点选行）", fontSize: 14, anchor: TextAnchor.MiddleLeft).At(0, 0),
                    GridDsl.TextNode("尚未选择配方", fontSize: 11, anchor: TextAnchor.MiddleLeft).At(1, 0)
                        .OnBuilt(t => { _recipeSelectionText = t; }),
                    GridDsl.Node((wnd, cell) =>
                    {
                        float width = cell.sizeDelta.x > 0f ? cell.sizeDelta.x : 250f;
                        float height = cell.sizeDelta.y > 0f ? cell.sizeDelta.y : 150f;
                        _recipeList = Ui.PagedList<AlchemyRecipe>(cell, 0f, 0f, width, height,
                            keySelector: r => r.RecipeKey,
                            bind: BindRecipeSlot,
                            configure: o => { o.ObjectName = "workshop-recipe-paged"; o.PageSize = 2; o.EmptyText = "没有炼金配方"; });
                        _recipeList.Source = CurrentRecipes;
                        _recipeList.RefreshInterval = 0.5f;
                    }).At(2, 0).Name("workshop-recipe-list")
                });
        }

        private LayoutGrid BuildMaterialCard()
        {
            return GridDsl.ContentCard(
                rows: new LayoutTrack[] { GridDsl.Px(24f), GridDsl.Px(18f), GridDsl.Fr(1f) },
                cols: new LayoutTrack[] { GridDsl.Fr(1f) },
                rowGap: 2f,
                children: new LayoutNode[]
                {
                    GridDsl.TextNode("可用材料（自管库存；点选后放置）", fontSize: 14, anchor: TextAnchor.MiddleLeft).At(0, 0),
                    GridDsl.TextNode("未选择材料", fontSize: 11, anchor: TextAnchor.MiddleLeft).At(1, 0)
                        .OnBuilt(t => { _materialSelectionText = t; }),
                    GridDsl.Node((wnd, cell) =>
                    {
                        float width = cell.sizeDelta.x > 0f ? cell.sizeDelta.x : 250f;
                        float height = cell.sizeDelta.y > 0f ? cell.sizeDelta.y : 150f;
                        _materialList = Ui.PagedList<AlchemyStack>(cell, 0f, 0f, width, height,
                            keySelector: s => StackKey(s),
                            bind: BindMaterialSlot,
                            configure: o => { o.ObjectName = "workshop-material-paged"; o.PageSize = 2; o.EmptyText = "没有可用的炼金材料"; });
                        _materialList.Source = CurrentMaterialStacks;
                        _materialList.RefreshInterval = 0.5f;
                    }).At(2, 0).Name("workshop-material-list")
                });
        }

        private LayoutGrid BuildBoardCard()
        {
            var buttons = new LayoutNode[BoardSize * BoardSize];
            for (int row = 0; row < BoardSize; row++)
            {
                for (int col = 0; col < BoardSize; col++)
                {
                    int r = row, c = col;
                    buttons[row * BoardSize + col] = GridDsl.ButtonNode("ateliericarus.ui.workshop.cell", () => OnBoardCellClicked(r, c))
                        .At(row, col).OnBuilt(b => { _cellButtons[r, c] = b; });
                }
            }
            LayoutGrid board = GridDsl.Grid(
                rows: new LayoutTrack[] { GridDsl.Fr(1f), GridDsl.Fr(1f), GridDsl.Fr(1f) },
                cols: new LayoutTrack[] { GridDsl.Fr(1f), GridDsl.Fr(1f), GridDsl.Fr(1f) },
                rowGap: 4f,
                columnGap: 4f,
                children: buttons);
            return GridDsl.ContentCard(
                rows: new LayoutTrack[] { GridDsl.Px(24f), GridDsl.Fr(1f), GridDsl.Px(32f) },
                cols: new LayoutTrack[] { GridDsl.Fr(1f) },
                rowGap: 4f,
                children: new LayoutNode[]
                {
                    GridDsl.TextNode("合成棋盘 3×3（片形为工程草稿）", fontSize: 14, anchor: TextAnchor.MiddleLeft).At(0, 0),
                    board.At(1, 0),
                    GridDsl.TextNode("请选择配方与材料", fontSize: 11, anchor: TextAnchor.UpperLeft, wrap: true).At(2, 0)
                        .OnBuilt(t => { _boardStatusText = t; })
                });
        }

        private LayoutGrid BuildTraitCard()
        {
            TraitDef[] defs = TraitCatalog.All.ToArray();
            _traitIds = new string[defs.Length];
            _traitButtons = new UIButton[defs.Length];
            int rows = Math.Max(1, (defs.Length + 3) / 4);
            var rowTracks = new LayoutTrack[rows];
            for (int i = 0; i < rows; i++) rowTracks[i] = GridDsl.Fr(1f);
            var colTracks = new LayoutTrack[] { GridDsl.Fr(1f), GridDsl.Fr(1f), GridDsl.Fr(1f), GridDsl.Fr(1f) };
            var buttons = new List<LayoutNode>(defs.Length);
            for (int i = 0; i < defs.Length; i++)
            {
                int index = i;
                _traitIds[i] = defs[i].Id;
                buttons.Add(GridDsl.ButtonNode("ateliericarus.ui.workshop.trait", () => OnTraitButtonClicked(index))
                    .At(i / 4, i % 4).OnBuilt(b => { _traitButtons[index] = b; }));
            }
            LayoutGrid traitGrid = GridDsl.Grid(
                rows: rowTracks,
                cols: colTracks,
                rowGap: 3f,
                columnGap: 4f,
                children: buttons.ToArray());
            return GridDsl.ContentCard(
                rows: new LayoutTrack[] { GridDsl.Px(18f), GridDsl.Px(16f), GridDsl.Fr(1f) },
                cols: new LayoutTrack[] { GridDsl.Fr(1f) },
                rowGap: 2f,
                children: new LayoutNode[]
                {
                    GridDsl.TextNode("特性选择（仅当前已放置材料可选）", fontSize: 14, anchor: TextAnchor.MiddleLeft).At(0, 0),
                    GridDsl.TextNode("特性上限 3；TAK01 解锁后为 4", fontSize: 11, anchor: TextAnchor.MiddleLeft).At(1, 0)
                        .OnBuilt(t => { _traitStatusText = t; }),
                    traitGrid.At(2, 0)
                });
        }

        private LayoutGrid BuildPreviewCard()
        {
            return GridDsl.ContentCard(
                rows: new LayoutTrack[] { GridDsl.Px(20f), GridDsl.Fr(1f) },
                cols: new LayoutTrack[] { GridDsl.Fr(1f) },
                rowGap: 2f,
                children: new LayoutNode[]
                {
                    GridDsl.TextNode("实时预览（只读，不修改库存）", fontSize: 14, anchor: TextAnchor.MiddleLeft).At(0, 0),
                    GridDsl.TextNode("请选择配方与材料", fontSize: 11, anchor: TextAnchor.UpperLeft, wrap: true).At(1, 0)
                        .OnBuilt(t => { _previewText = t; })
                });
        }

        private LayoutGrid BuildActionBar()
        {
            return GridDsl.Grid(
                rows: new LayoutTrack[] { GridDsl.Px(30f), GridDsl.Px(30f), GridDsl.Px(30f) },
                cols: new LayoutTrack[] { GridDsl.Fr(1f), GridDsl.Fr(1f), GridDsl.Fr(1f), GridDsl.Fr(1f), GridDsl.Fr(1f) },
                rowGap: 5f,
                columnGap: 6f,
                children: new LayoutNode[]
                {
                    GridDsl.ButtonNode("ateliericarus.ui.workshop.rotate", OnRotateNext).At(0, 0).OnBuilt(b => { _rotateButton = b; }),
                    GridDsl.ButtonNode("ateliericarus.ui.workshop.mirror", OnToggleMirror).At(0, 1).OnBuilt(b => { _mirrorButton = b; }),
                    GridDsl.ButtonNode("ateliericarus.ui.workshop.cellonly", OnToggleCellOnly).At(0, 2).OnBuilt(b => { _cellOnlyButton = b; }),
                    GridDsl.ButtonNode("ateliericarus.ui.workshop.undo", OnUndo).At(0, 3).OnBuilt(b => { _undoButton = b; }),
                    GridDsl.ButtonNode("ateliericarus.ui.workshop.clearboard", OnClearBoard).At(0, 4).OnBuilt(b => { _clearBoardButton = b; }),
                    GridDsl.ButtonNode("ateliericarus.ui.workshop.clickmode", OnToggleClickMode).At(1, 0).OnBuilt(b => { _clickModeButton = b; }),
                    GridDsl.ButtonNode("ateliericarus.ui.workshop.tk01", OnTuneSelected).At(1, 1).OnBuilt(b => { _tk01Button = b; }),
                    GridDsl.ButtonNode("ateliericarus.ui.workshop.tk02", OnMorphSelected).At(1, 2).OnBuilt(b => { _tk02Button = b; }),
                    GridDsl.ButtonNode("ateliericarus.ui.workshop.tk03", OnToggleExtraSlot).At(1, 3).OnBuilt(b => { _tk03Button = b; }),
                    GridDsl.ButtonNode("ateliericarus.ui.workshop.catalyst", OnToggleCatalyst).At(1, 4).OnBuilt(b => { _catalystButton = b; }),
                    GridDsl.ButtonNode("ateliericarus.ui.workshop.execute", OnExecuteManual).At(2, 0).OnBuilt(b => { _executeButton = b; }),
                    GridDsl.ButtonNode("ateliericarus.ui.workshop.saveauto", OnSaveAndArmAuto).At(2, 1).OnBuilt(b => { _saveAutoButton = b; }),
                    GridDsl.ButtonNode("ateliericarus.ui.workshop.disarm", OnStopAuto).At(2, 2).OnBuilt(b => { _stopAutoButton = b; }),
                    GridDsl.ButtonNode("ateliericarus.ui.workshop.refresh", OnRefreshWorkbench).At(2, 3).OnBuilt(b => { _refreshButton = b; })
                });
        }

        private static IReadOnlyList<AlchemyRecipe> CurrentRecipes()
        {
            return AlchemyRecipeCatalog.All;
        }

        private IReadOnlyList<AlchemyStack> CurrentMaterialStacks()
        {
            if (_component == null) return Array.Empty<AlchemyStack>();
            List<AlchemyStack> snapshot;
            try { snapshot = _component.InventorySnapshot(); }
            catch (Exception) { return Array.Empty<AlchemyStack>(); }
            var result = new List<AlchemyStack>();
            for (int i = 0; i < snapshot.Count; i++)
            {
                AlchemyStack stack = snapshot[i];
                if (stack == null || stack.Count <= 0 || string.IsNullOrEmpty(stack.ItemId)) continue;
                if (!ItemUsagePolicy.CanUse(stack.ItemId, ItemUsage.AlchemyRecipe)) continue;
                result.Add(stack);
            }
            return result;
        }

        private static void BindRecipeSlot(int index, AlchemyRecipe recipe, UiPagedSlot slot)
        {
            string reason = RecipeLockReason(recipe);
            slot.Title.text = recipe.NameZh + " · " + CategoryName(recipe.Category);
            slot.Subtitle.text = "周期草稿 " + recipe.BaseCycleTicks + " / 功率 " + recipe.BaseCyclePower
                + " · 槽 " + recipe.BaseMaterialSlots + " · 触媒 +" + recipe.CatalystBonus;
            slot.Status.text = string.IsNullOrEmpty(reason) ? "工程草稿" : "锁定：" + reason;
            slot.ClearIcon();
            slot.HideProgress();
        }

        private static void BindMaterialSlot(int index, AlchemyStack stack, UiPagedSlot slot)
        {
            slot.Title.text = ItemDisplayName(stack.ItemId) + " ×" + stack.Count;
            slot.Subtitle.text = "品质 " + stack.Quality + " · 特性 " + TraitListText(stack.Traits);
            slot.Status.text = "片形草稿：" + DraftShapeName(stack) + " · " + DraftElementName(stack);
            slot.ClearIcon();
            slot.HideProgress();
        }

        private static string StackKey(AlchemyStack stack)
        {
            if (stack == null) return string.Empty;
            IEnumerable<string> traits = stack.Traits == null ? Enumerable.Empty<string>() : stack.Traits.OrderBy(t => t, StringComparer.Ordinal);
            return stack.ItemId + "|" + stack.Quality + "|" + string.Join(",", traits);
        }

        private static string RecipeLockReason(AlchemyRecipe recipe)
        {
            if (recipe == null) return "未选择配方";
            var reasons = new List<string>();
            if (recipe.RequiresQualityCap999 && !AtelierNativeTalentSnapshot.QualityCap999Unlocked) reasons.Add("需完成999品质上限科技");
            if (recipe.RequiresPrismResearch && !AtelierNativeTalentSnapshot.PrismResearchCompleted) reasons.Add("需完成校准棱镜研究");
            return reasons.Count == 0 ? string.Empty : string.Join("；", reasons);
        }

        private static string CategoryName(AlchemyRecipeCategory category)
        {
            switch (category)
            {
                case AlchemyRecipeCategory.Voucher: return "凭证";
                case AlchemyRecipeCategory.BaseIntermediate: return "中间物草稿";
                case AlchemyRecipeCategory.Catalyst: return "触媒草稿";
                default: return category.ToString();
            }
        }

        private AlchemyRecipe ActiveRecipeOrNull()
        {
            AlchemyRecipe recipe;
            if (!string.IsNullOrEmpty(_recipeKey) && AlchemyRecipeCatalog.TryGet(_recipeKey, out recipe)) return recipe;
            return null;
        }

        private void SyncRecipeSelection()
        {
            if (_recipeList == null) return;
            string selected = _recipeList.SelectedKey;
            if (string.IsNullOrEmpty(selected) || string.Equals(selected, _recipeKey, StringComparison.Ordinal)) return;
            AlchemyRecipe recipe;
            if (!AlchemyRecipeCatalog.TryGet(selected, out recipe)) return;
            _recipeKey = selected;
            ResetRecipeTransientState();
        }

        private AlchemyStack SelectedMaterialOrNull()
        {
            if (_materialList == null || string.IsNullOrEmpty(_materialList.SelectedKey)) return null;
            string key = _materialList.SelectedKey;
            IReadOnlyList<AlchemyStack> stacks = CurrentMaterialStacks();
            for (int i = 0; i < stacks.Count; i++)
                if (string.Equals(StackKey(stacks[i]), key, StringComparison.Ordinal)) return stacks[i];
            return null;
        }

        private bool TrySimulateBoard(AlchemyRecipe recipe, out SynthesisBoard board, out int[] owners, out HashSet<int> survivingOwners, out string error)
        {
            board = new SynthesisBoard(recipe.Panel);
            owners = new int[_placements.Count];
            survivingOwners = new HashSet<int>();
            error = string.Empty;
            for (int i = 0; i < _placements.Count; i++)
            {
                UiPlacement p = _placements[i];
                ComponentPiece piece;
                try { piece = ComponentPiece.Parse(p.PieceCode); }
                catch (Exception) { error = "invalid_piece:" + i; return false; }
                int? owner;
                try { owner = board.Place("ui" + i, piece, p.Rotation, p.Mirror, p.Row, p.Col, p.CellOnlyOverwrite); }
                catch (ArgumentException) { error = "placement_rotation:" + i; return false; }
                if (!owner.HasValue) { error = "placement_rejected:" + i; return false; }
                owners[i] = owner.Value;
            }
            IReadOnlyList<int> cells = board.SnapshotOwners();
            for (int i = 0; i < cells.Count; i++) if (cells[i] >= 0) survivingOwners.Add(cells[i]);
            AlchemyTalentRanks talents = AtelierNativeTalentSnapshot.Alchemy;
            for (int i = 0; i < _placements.Count; i++)
            {
                if (!survivingOwners.Contains(owners[i])) continue;
                if (_placements[i].TuningElement != ElementCode.None && talents.TK01 > 0) board.ApplyElementTuning(owners[i], _placements[i].TuningElement);
                if (_placements[i].LinkMorph && talents.TK02 > 0) board.ApplyLinkMorph(owners[i]);
            }
            return true;
        }

        private HashSet<string> CollectAvailableTraits(int[] owners, HashSet<int> survivingOwners)
        {
            var usedKeys = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < _placements.Count; i++)
                if (survivingOwners.Contains(owners[i])) usedKeys.Add(_placements[i].MaterialKey);
            var available = new HashSet<string>(StringComparer.Ordinal);
            IReadOnlyList<AlchemyStack> stacks = CurrentMaterialStacks();
            for (int i = 0; i < stacks.Count; i++)
            {
                if (!usedKeys.Contains(StackKey(stacks[i]))) continue;
                if (stacks[i].Traits == null) continue;
                for (int j = 0; j < stacks[i].Traits.Count; j++) if (!string.IsNullOrEmpty(stacks[i].Traits[j])) available.Add(stacks[i].Traits[j]);
            }
            return available;
        }

        private int DistinctUsedMaterials(int[] owners, HashSet<int> survivingOwners)
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < _placements.Count; i++)
                if (survivingOwners.Contains(owners[i])) keys.Add(_placements[i].MaterialKey);
            return keys.Count;
        }

        private bool TryBuildSynthesisRequest(AlchemyRecipe recipe, out AlchemySynthesisRequest request, out string error)
        {
            request = null;
            error = string.Empty;
            if (recipe == null) { error = "no_recipe"; return false; }
            if (_placements.Count == 0) { error = "no_placements"; return false; }
            AlchemyTalentRanks talents = AtelierNativeTalentSnapshot.Alchemy;
            var req = new AlchemySynthesisRequest
            {
                RecipeKey = recipe.RecipeKey,
                ProductItemId = recipe.OutputItemId,
                Panel = recipe.Panel,
                CatalystActive = _catalyst,
                CatalystTableBonus = recipe.CatalystBonus,
                CatalystItemId = _catalyst && recipe.CatalystBonus > 0 ? "alchemy.base.tuning-catalyst" : string.Empty,
                Talents = talents,
                QualityCap = AtelierNativeTalentSnapshot.QualityCap,
                BaseStackCap = recipe.BaseStackCap,
                BaseMaterialSlots = recipe.BaseMaterialSlots,
            };
            IReadOnlyList<AlchemyStack> stacks = CurrentMaterialStacks();
            for (int i = 0; i < stacks.Count; i++)
            {
                AlchemyStack stack = stacks[i];
                req.Materials.Add(new AlchemyMaterialUse
                {
                    Id = StackKey(stack),
                    ItemId = stack.ItemId,
                    Quality = stack.Quality,
                    Traits = stack.Traits == null ? new List<string>() : new List<string>(stack.Traits),
                });
            }
            for (int i = 0; i < _placements.Count; i++)
            {
                UiPlacement p = _placements[i];
                req.Placements.Add(new AlchemyPlacement
                {
                    MaterialId = p.MaterialKey,
                    PieceCode = p.PieceCode,
                    Rotation = p.Rotation,
                    Mirror = p.Mirror,
                    Row = p.Row,
                    Col = p.Col,
                    CellOnlyOverwrite = p.CellOnlyOverwrite,
                });
            }
            SynthesisBoard board;
            int[] owners;
            HashSet<int> survivingOwners;
            if (!TrySimulateBoard(recipe, out board, out owners, out survivingOwners, out error)) return false;

            HashSet<string> available = CollectAvailableTraits(owners, survivingOwners);
            _selectedTraits.RemoveAll(t => !available.Contains(t));
            for (int i = 0; i < _placements.Count; i++)
            {
                if (!survivingOwners.Contains(owners[i])) continue;
                if (_placements[i].TuningElement != ElementCode.None && talents.TK01 > 0)
                    req.PlanOps.Add(new AlchemyPlanOp { Kind = AlchemyPlanOpKind.ElementTuning, PlacementIndex = i, Element = _placements[i].TuningElement });
                if (_placements[i].LinkMorph && talents.TK02 > 0)
                    req.PlanOps.Add(new AlchemyPlanOp { Kind = AlchemyPlanOpKind.LinkMorph, PlacementIndex = i, Element = ElementCode.None });
            }
            if (_useExtraSlot && talents.TK03 > 0 && recipe.BaseMaterialSlots > 0)
            {
                var distinctKeys = new List<string>();
                for (int i = 0; i < _placements.Count; i++)
                {
                    if (!survivingOwners.Contains(owners[i])) continue;
                    string key = _placements[i].MaterialKey;
                    if (!distinctKeys.Contains(key)) distinctKeys.Add(key);
                }
                if (distinctKeys.Count > recipe.BaseMaterialSlots)
                {
                    string extraKey = distinctKeys[recipe.BaseMaterialSlots];
                    int target = -1;
                    for (int i = 0; i < _placements.Count; i++)
                        if (survivingOwners.Contains(owners[i]) && string.Equals(_placements[i].MaterialKey, extraKey, StringComparison.Ordinal)) target = i;
                    if (target >= 0) req.PlanOps.Add(new AlchemyPlanOp { Kind = AlchemyPlanOpKind.AddExtraIngredient, PlacementIndex = target, Element = ElementCode.None });
                }
            }
            req.SelectedTraits = _selectedTraits.Count == 0 ? null : new List<string>(_selectedTraits);
            request = req;
            return true;
        }

        private void RefreshWorkbenchPanel()
        {
            if (_cellButtons == null) return;
            AlchemyTalentRanks talents = AtelierNativeTalentSnapshot.Alchemy;
            SyncRecipeSelection();
            AlchemyRecipe recipe = ActiveRecipeOrNull();
            string lockReason = recipe == null ? string.Empty : RecipeLockReason(recipe);
            bool usable = recipe != null && string.IsNullOrEmpty(lockReason);
            SynthesisBoard board = null;
            int[] owners = null;
            var survivingOwners = new HashSet<int>();
            string simulationError = string.Empty;
            bool simulated = false;
            if (recipe != null)
            {
                simulated = TrySimulateBoard(recipe, out board, out owners, out survivingOwners, out simulationError);
                if (simulated && _selectedPlacementIndex >= 0 && (_selectedPlacementIndex >= owners.Length || !survivingOwners.Contains(owners[_selectedPlacementIndex])))
                    _selectedPlacementIndex = -1;
            }

            _selectedTraits.RemoveAll(t => !TraitCatalog.TryGet(t, out _));
            UpdateTraitButtons(recipe, usable, usable && simulated ? CollectAvailableTraits(owners, survivingOwners) : new HashSet<string>(StringComparer.Ordinal), talents);
            UpdateBoardButtons(recipe, lockReason, usable, simulated ? board : null, owners, survivingOwners, simulationError);
            UpdateActionButtons(recipe, lockReason, usable, talents);
            UpdateTraitStatus(talents);
            UpdateBoardStatus(recipe, lockReason, usable, board, owners, survivingOwners, simulationError);
            UpdateRecipeSelectionText(recipe, lockReason, talents);
            UpdateMaterialSelectionText();
            UpdatePreviewText(recipe, lockReason, usable, board, owners, survivingOwners, simulationError, talents);
        }

        private void UpdateRecipeSelectionText(AlchemyRecipe recipe, string lockReason, AlchemyTalentRanks talents)
        {
            if (_recipeSelectionText == null) return;
            if (recipe == null) { _recipeSelectionText.text = "未选择配方（点选列表行）"; return; }
            int ticks = WorkshopTalentPolicy.AutoCycleTicks(recipe.BaseCycleTicks, talents.TW01);
            int power = WorkshopTalentPolicy.AutoPower(recipe.BaseCyclePower, talents.TW02);
            _recipeSelectionText.text = "已选：" + recipe.NameZh + " · 自动 " + recipe.BaseCycleTicks + "→" + ticks + " tick / " + recipe.BaseCyclePower + "→" + power + " kW"
                + (string.IsNullOrEmpty(lockReason) ? string.Empty : " · 锁定");
        }

        private void UpdateMaterialSelectionText()
        {
            if (_materialSelectionText == null) return;
            AlchemyStack stack = SelectedMaterialOrNull();
            _materialSelectionText.text = stack == null
                ? "未选择材料（点选列表行）"
                : "已选：" + ItemDisplayName(stack.ItemId) + "（" + DraftShapeName(stack) + "·" + DraftElementName(stack) + "）";
        }

        private void UpdateTraitStatus(AlchemyTalentRanks talents)
        {
            if (_traitStatusText == null) return;
            int cap = talents.TAK01 > 0 ? 4 : 3;
            _traitStatusText.text = "特性上限 " + cap + "（TAK01 " + (talents.TAK01 > 0 ? "已解锁" : "未解锁") + "） · 已选 " + _selectedTraits.Count + "/" + cap;
        }

        private void UpdateTraitButtons(AlchemyRecipe recipe, bool usable, HashSet<string> available, AlchemyTalentRanks talents)
        {
            if (_traitButtons == null || _traitIds == null) return;
            int cap = talents.TAK01 > 0 ? 4 : 3;
            for (int i = 0; i < _traitButtons.Length; i++)
            {
                string id = _traitIds[i];
                bool selected = _selectedTraits.Contains(id);
                bool present = available.Contains(id);
                string label = TraitShortName(id);
                if (selected) label = "✓ " + label;
                bool interactable = usable && present && (selected || _selectedTraits.Count < cap);
                SetButton(_traitButtons[i], label, interactable);
            }
        }

        private void UpdateBoardButtons(AlchemyRecipe recipe, string lockReason, bool usable, SynthesisBoard board, int[] owners, HashSet<int> survivingOwners, string simulationError)
        {
            if (_cellButtons == null) return;
            int selectedOwner = -1;
            if (usable && owners != null && _selectedPlacementIndex >= 0 && _selectedPlacementIndex < owners.Length && survivingOwners.Contains(owners[_selectedPlacementIndex]))
                selectedOwner = owners[_selectedPlacementIndex];
            for (int row = 0; row < BoardSize; row++)
            {
                for (int col = 0; col < BoardSize; col++)
                {
                    UIButton button = _cellButtons[row, col];
                    if (button == null) continue;
                    string label = "·";
                    if (recipe != null)
                    {
                        if (recipe.Panel.IsBlocked(row, col)) label = "×";
                        else if (board != null)
                        {
                            int owner = board.OwnerAt(row, col);
                            if (owner >= 0)
                            {
                                label = ElementName(board.ElementAt(row, col));
                                if (board.IsLinkAt(row, col)) label += "★";
                                if (owner == selectedOwner) label = "▶" + label;
                            }
                            else
                            {
                                ElementCode hint = recipe.Panel.HintAt(row, col);
                                if (hint != ElementCode.None) label = "(" + ElementName(hint) + ")";
                            }
                        }
                        else if (!string.IsNullOrEmpty(lockReason)) label = "锁";
                        else if (!string.IsNullOrEmpty(simulationError)) label = "!";
                    }
                    SetButton(button, label, usable && string.IsNullOrEmpty(simulationError));
                }
            }
        }

        private void UpdateActionButtons(AlchemyRecipe recipe, string lockReason, bool usable, AlchemyTalentRanks talents)
        {
            bool tk01 = talents.TK01 > 0;
            bool tk02 = talents.TK02 > 0;
            bool tk03 = talents.TK03 > 0;
            bool twk01 = talents.TWK01 > 0;
            bool hasPlacements = _placements.Count > 0;
            string recipeLockLabel = string.IsNullOrEmpty(lockReason) ? string.Empty : "（配方锁定）";
            SetButton(_rotateButton, "旋转90°（下次 " + _rotation + "°）", usable);
            SetButton(_mirrorButton, "镜像：" + (_mirror ? "开" : "关") + "（下次）", usable);
            SetButton(_cellOnlyButton, "仅清重叠格：" + (_cellOnly ? "开" : "关"), usable);
            SetButton(_undoButton, "撤销", usable && hasPlacements);
            SetButton(_clearBoardButton, "清空棋盘", usable && hasPlacements);
            SetButton(_clickModeButton, "点击模式：" + (_boardSelectMode ? "选择" : "放置"), usable);
            SetButton(_tk01Button, tk01 ? "TK01调律" : "TK01调律（未解锁）", usable && tk01);
            SetButton(_tk02Button, tk02 ? "TK02星结赋形" : "TK02星结赋形（未解锁）", usable && tk02);
            SetButton(_tk03Button, tk03 ? ("TK03额外槽：" + (_useExtraSlot ? "开" : "关")) : "TK03额外槽（未解锁）", usable && tk03);
            SetButton(_catalystButton, "触媒：" + (_catalyst ? "开" : "关") + "（+" + (recipe == null ? 0 : recipe.CatalystBonus) + "）", usable);
            SetButton(_executeButton, "执行手动调合" + recipeLockLabel, usable);
            SetButton(_saveAutoButton,
                !twk01 ? "保存并启用（需TWK01）" : ("保存并启用自动方案" + recipeLockLabel),
                usable && twk01);
            SetButton(_stopAutoButton, "停止自动", true);
            SetButton(_refreshButton, "刷新", true);
        }

        private void UpdateBoardStatus(AlchemyRecipe recipe, string lockReason, bool usable, SynthesisBoard board, int[] owners, HashSet<int> survivingOwners, string simulationError)
        {
            if (_boardStatusText == null) return;
            if (recipe == null)
            {
                _boardStatusText.text = "请先选择配方；选配方与材料后点击棋盘格放置。片形为工程草稿，旋转/镜像作用于下次放置。";
                return;
            }
            if (!usable)
            {
                _boardStatusText.text = "配方锁定：" + lockReason;
                return;
            }
            if (!string.IsNullOrEmpty(simulationError))
            {
                _boardStatusText.text = "棋盘模拟失败：" + DescribeSynthesisError(simulationError, recipe);
                return;
            }
            if (_boardSelectMode)
            {
                _boardStatusText.text = "选择模式：点击棋盘上已放置的材料片，再使用 TK01 调律或 TK02 星结赋形。";
                return;
            }
            AlchemyStack stack = SelectedMaterialOrNull();
            int used = board == null || owners == null ? 0 : DistinctUsedMaterials(owners, survivingOwners);
            if (stack == null)
            {
                _boardStatusText.text = "已放 " + _placements.Count + " 片 / 存活材料 " + used + " 种 · 基础槽 " + recipe.BaseMaterialSlots + " · 请在材料列表选择材料。";
                return;
            }
            _boardStatusText.text = "已放 " + _placements.Count + " 片 / 存活材料 " + used + " 种 · 基础槽 " + recipe.BaseMaterialSlots
                + " · 待放置：" + ItemDisplayName(stack.ItemId) + "（" + DraftShapeName(stack) + "·" + DraftElementName(stack) + "）"
                + " · 旋转 " + _rotation + "° · 镜像 " + (_mirror ? "开" : "关") + " · 仅清重叠 " + (_cellOnly ? "开" : "关");
        }

        private void UpdatePreviewText(AlchemyRecipe recipe, string lockReason, bool usable, SynthesisBoard board, int[] owners, HashSet<int> survivingOwners, string simulationError, AlchemyTalentRanks talents)
        {
            if (_previewText == null) return;
            var sb = new StringBuilder();
            if (recipe == null)
            {
                _previewText.text = "请选择配方；选定后可在此看到实时预览。\n配方数值为工程草稿；片形为工程草稿；TW01/TW02 仅影响自动周期，手动调合不受影响。";
                return;
            }
            int ticks = WorkshopTalentPolicy.AutoCycleTicks(recipe.BaseCycleTicks, talents.TW01);
            int power = WorkshopTalentPolicy.AutoPower(recipe.BaseCyclePower, talents.TW02);
            sb.Append("配方：").Append(recipe.NameZh).Append("（").Append(CategoryName(recipe.Category)).Append("）\n");
            sb.Append("自动周期：").Append(recipe.BaseCycleTicks).Append("→").Append(ticks).Append(" tick；功率：")
                .Append(recipe.BaseCyclePower).Append("→").Append(power).Append(" kW（TW01=").Append(talents.TW01)
                .Append("，TW02=").Append(talents.TW02).Append("；25%保底；仅自动）\n");
            sb.Append("基础槽：").Append(recipe.BaseMaterialSlots).Append(" · 触媒加成 +").Append(recipe.CatalystBonus)
                .Append(" · TK03额外槽：").Append(talents.TK03 > 0 ? (_useExtraSlot ? "开" : "关") : "未解锁").Append("\n");
            IReadOnlyList<AlchemyFixedInput> fixedInputs = recipe.RequiredFixedInputs;
            if (fixedInputs == null || fixedInputs.Count == 0) sb.Append("固定输入：无\n");
            else
            {
                sb.Append("固定输入：");
                for (int i = 0; i < fixedInputs.Count; i++)
                {
                    if (i > 0) sb.Append("、");
                    sb.Append(ItemDisplayName(fixedInputs[i].ItemId)).Append("×").Append(fixedInputs[i].Count);
                }
                sb.Append("\n");
            }
            if (!usable)
            {
                sb.Append("状态：锁定（").Append(lockReason).Append("）");
                _previewText.text = sb.ToString();
                return;
            }
            if (_component == null) { sb.Append("状态：工坊建筑不存在"); _previewText.text = sb.ToString(); return; }
            if (_placements.Count == 0) { sb.Append("状态：尚未放置材料片；点击棋盘放置所选材料。"); _previewText.text = sb.ToString(); return; }
            if (!string.IsNullOrEmpty(simulationError)) { sb.Append("错误：").Append(DescribeSynthesisError(simulationError, recipe)); _previewText.text = sb.ToString(); return; }
            AlchemySynthesisRequest req;
            string buildError;
            if (!TryBuildSynthesisRequest(recipe, out req, out buildError))
            {
                sb.Append("错误：").Append(DescribeSynthesisError(buildError, recipe));
                _previewText.text = sb.ToString();
                return;
            }
            string validationError;
            if (!AlchemyRecipeCatalog.TryValidateUse(recipe, req, AtelierNativeTalentSnapshot.QualityCap999Unlocked, AtelierNativeTalentSnapshot.PrismResearchCompleted, out validationError))
            {
                sb.Append("校验错误：").Append(DescribeSynthesisError(validationError, recipe));
                _previewText.text = sb.ToString();
                return;
            }
            try
            {
                AlchemyInventory clone = AlchemyInventory.FromSnapshot(_component.InventorySnapshot());
                AlchemySynthesisResult result = AlchemyWorkshopEngine.Execute(clone, req);
                if (!result.Success)
                {
                    sb.Append("预览失败：").Append(DescribeSynthesisError(result.Error, recipe));
                }
                else
                {
                    sb.Append("预览：成功（只读，不扣库存）\n");
                    sb.Append("预测品质：QOut ").Append(result.Quality).Append(" / ").Append(req.QualityCap).Append("\n");
                    sb.Append("预测特性：").Append(TraitListText(result.FinalTraits)).Append("（融合 ").Append(result.FusionCount)
                        .Append(" 次，深度上限 ").Append(talents.TAK02 > 0 ? 2 : 1).Append("）\n");
                    sb.Append("额外产出：").Append(result.ExtraOutputs).Append(" 件；总产出：").Append(result.OutputCount).Append(" 件\n");
                    sb.Append("已用材料：");
                    if (result.Consumed == null || result.Consumed.Count == 0) sb.Append("无");
                    else
                    {
                        for (int i = 0; i < result.Consumed.Count; i++)
                        {
                            if (i > 0) sb.Append("、");
                            sb.Append(ItemDisplayName(result.Consumed[i].ItemId)).Append("×").Append(result.Consumed[i].Count).Append("（品").Append(result.Consumed[i].Quality).Append("）");
                        }
                    }
                    if (result.TraitSelectionTruncated) sb.Append("\n提示：特性已按上限截断");
                }
            }
            catch (Exception ex)
            {
                sb.Append("预览异常：").Append(ex.Message);
            }
            _previewText.text = sb.ToString();
        }

        private void OnBoardCellClicked(int row, int col)
        {
            SyncRecipeSelection();
            AlchemyRecipe recipe = ActiveRecipeOrNull();
            if (recipe == null) { SetStatus("请先选择配方"); return; }
            string lockReason = RecipeLockReason(recipe);
            if (!string.IsNullOrEmpty(lockReason)) { SetStatus("配方锁定：" + lockReason); return; }
            if (!recipe.Panel.Inside(row, col)) return;
            if (recipe.Panel.IsBlocked(row, col)) { SetStatus("该格被配方面板阻挡"); return; }

            SynthesisBoard board;
            int[] owners;
            HashSet<int> surviving;
            string error;
            if (!TrySimulateBoard(recipe, out board, out owners, out surviving, out error))
            {
                SetStatus("棋盘状态异常：" + DescribeSynthesisError(error, recipe));
                RefreshWorkshopNow();
                return;
            }
            if (_boardSelectMode)
            {
                int owner = board.OwnerAt(row, col);
                if (owner < 0) { SetStatus("该格没有已放置的材料片"); return; }
                int found = -1;
                for (int i = 0; i < owners.Length; i++) if (owners[i] == owner && surviving.Contains(owner)) { found = i; break; }
                _selectedPlacementIndex = found;
                SetStatus(found >= 0 ? "已选中盘面片，可执行 TK01 调律或 TK02 星结赋形" : "无法定位该材料片");
                RefreshWorkshopNow();
                return;
            }

            AlchemyStack material = SelectedMaterialOrNull();
            if (material == null) { SetStatus("请先在材料列表中选择一个材料"); return; }
            var placement = new UiPlacement
            {
                MaterialKey = StackKey(material),
                PieceCode = DraftPieceCode(material),
                Rotation = _rotation,
                Mirror = _mirror,
                Row = row,
                Col = col,
                CellOnlyOverwrite = _cellOnly,
            };
            _placements.Add(placement);
            if (!TrySimulateBoard(recipe, out board, out owners, out surviving, out error))
            {
                _placements.RemoveAt(_placements.Count - 1);
                SetStatus("不能在该格放置：越界或被阻挡");
                return;
            }
            _selectedPlacementIndex = _placements.Count - 1;
            SetStatus("已放置 " + ItemDisplayName(material.ItemId) + "（" + DraftShapeName(material) + "）到第 " + (row + 1) + " 行第 " + (col + 1) + " 列");
            RefreshWorkshopNow();
        }

        private void OnTraitButtonClicked(int index)
        {
            if (_traitIds == null || index < 0 || index >= _traitIds.Length) return;
            SyncRecipeSelection();
            AlchemyRecipe recipe = ActiveRecipeOrNull();
            if (recipe == null) return;
            if (!string.IsNullOrEmpty(RecipeLockReason(recipe))) return;
            SynthesisBoard board;
            int[] owners;
            HashSet<int> surviving;
            string error;
            if (!TrySimulateBoard(recipe, out board, out owners, out surviving, out error)) return;
            HashSet<string> available = CollectAvailableTraits(owners, surviving);
            string id = _traitIds[index];
            if (_selectedTraits.Contains(id)) { _selectedTraits.Remove(id); RefreshWorkshopNow(); return; }
            if (!available.Contains(id)) { SetStatus("该特性不在当前已放置材料中"); return; }
            int cap = AtelierNativeTalentSnapshot.Alchemy.TAK01 > 0 ? 4 : 3;
            if (_selectedTraits.Count >= cap) { SetStatus("特性选择已达上限 " + cap); return; }
            _selectedTraits.Add(id);
            RefreshWorkshopNow();
        }

        private void OnRotateNext()
        {
            _rotation = (_rotation + 90) % 360;
            SetStatus("下次放置旋转：" + _rotation + "°");
            RefreshWorkshopNow();
        }

        private void OnToggleMirror()
        {
            _mirror = !_mirror;
            SetStatus("下次放置镜像：" + (_mirror ? "开" : "关"));
            RefreshWorkshopNow();
        }

        private void OnToggleCellOnly()
        {
            _cellOnly = !_cellOnly;
            SetStatus("下次放置仅清重叠格：" + (_cellOnly ? "开" : "关"));
            RefreshWorkshopNow();
        }

        private void OnUndo()
        {
            if (_placements.Count == 0) { SetStatus("没有可撤销的放置"); return; }
            _placements.RemoveAt(_placements.Count - 1);
            _selectedPlacementIndex = -1;
            SetStatus("已撤销最后一次放置");
            RefreshWorkshopNow();
        }

        private void OnClearBoard()
        {
            _placements.Clear();
            _selectedPlacementIndex = -1;
            _selectedTraits.Clear();
            SetStatus("已清空棋盘与特性选择");
            RefreshWorkshopNow();
        }

        private void OnToggleClickMode()
        {
            _boardSelectMode = !_boardSelectMode;
            SetStatus(_boardSelectMode ? "点击模式：选择已有片（用于 TK01/TK02）" : "点击模式：放置所选材料");
            RefreshWorkshopNow();
        }

        private void OnTuneSelected()
        {
            AlchemyTalentRanks talents = AtelierNativeTalentSnapshot.Alchemy;
            if (talents.TK01 <= 0) { SetStatus("需先解锁原生 TK01「调律结晶」"); return; }
            if (_selectedPlacementIndex < 0 || _selectedPlacementIndex >= _placements.Count) { SetStatus("请先切换到选择模式并点击棋盘上的已有材料片"); return; }
            ComponentPiece piece;
            try { piece = ComponentPiece.Parse(_placements[_selectedPlacementIndex].PieceCode); }
            catch (Exception) { SetStatus("盘面片形数据无效"); return; }
            ElementCode current = _placements[_selectedPlacementIndex].TuningElement == ElementCode.None
                ? piece.Element
                : _placements[_selectedPlacementIndex].TuningElement;
            ElementCode next = current == ElementCode.Light ? ElementCode.Ice : (ElementCode)((int)current + 1);
            _placements[_selectedPlacementIndex].TuningElement = next;
            SetStatus("TK01 元素调律：选中片目标元素 → " + ElementName(next));
            RefreshWorkshopNow();
        }

        private void OnMorphSelected()
        {
            AlchemyTalentRanks talents = AtelierNativeTalentSnapshot.Alchemy;
            if (talents.TK02 <= 0) { SetStatus("需先解锁原生 TK02「星结凝露」"); return; }
            if (_selectedPlacementIndex < 0 || _selectedPlacementIndex >= _placements.Count) { SetStatus("请先切换到选择模式并点击棋盘上的已有材料片"); return; }
            if (_placements[_selectedPlacementIndex].LinkMorph) { SetStatus("该片已经星结赋形"); return; }
            _placements[_selectedPlacementIndex].LinkMorph = true;
            SetStatus("TK02 星结赋形：选中片已转为星结");
            RefreshWorkshopNow();
        }

        private void OnToggleExtraSlot()
        {
            AlchemyTalentRanks talents = AtelierNativeTalentSnapshot.Alchemy;
            if (talents.TK03 <= 0) { SetStatus("需先解锁原生 TK03「余槽晶核」"); return; }
            _useExtraSlot = !_useExtraSlot;
            SetStatus("TK03 额外槽：" + (_useExtraSlot ? "开" : "关") + "（仅当存活材料超过基础槽位时使用）");
            RefreshWorkshopNow();
        }

        private void OnToggleCatalyst()
        {
            AlchemyRecipe recipe = ActiveRecipeOrNull();
            if (recipe == null) { SetStatus("请先选择配方"); return; }
            _catalyst = !_catalyst;
            SetStatus("触媒：" + (_catalyst ? "开" : "关") + "（该配方目录草稿加成 +" + recipe.CatalystBonus + "）");
            RefreshWorkshopNow();
        }

        private void OnExecuteManual()
        {
            if (_component == null) { SetStatus("工坊建筑不存在"); return; }
            RefreshNativeSnapshot();
            SyncRecipeSelection();
            AlchemyRecipe recipe = ActiveRecipeOrNull();
            if (recipe == null) { SetStatus("请先选择配方"); return; }
            string lockReason = RecipeLockReason(recipe);
            if (!string.IsNullOrEmpty(lockReason)) { SetStatus("配方锁定：" + lockReason); return; }
            AlchemySynthesisRequest req;
            string error;
            if (!TryBuildSynthesisRequest(recipe, out req, out error)) { SetStatus("无法执行：" + DescribeSynthesisError(error, recipe)); RefreshWorkshopNow(); return; }
            if (!AlchemyRecipeCatalog.TryValidateUse(recipe, req, AtelierNativeTalentSnapshot.QualityCap999Unlocked, AtelierNativeTalentSnapshot.PrismResearchCompleted, out error))
            {
                SetStatus("配方校验失败：" + DescribeSynthesisError(error, recipe));
                RefreshWorkshopNow();
                return;
            }
            try
            {
                AlchemySynthesisResult result = _component.ExecuteManual(req);
                if (!result.Success)
                {
                    SetStatus("手动调合失败：" + DescribeSynthesisError(result.Error, recipe));
                }
                else
                {
                    SetStatus("手动调合成功：" + recipe.NameZh + " · 品质 " + result.Quality + " / " + AtelierNativeTalentSnapshot.QualityCap
                        + " · 产出 " + result.OutputCount + " 件 · 额外产出 " + result.ExtraOutputs + " 件");
                    _placements.Clear();
                    _selectedTraits.Clear();
                    _selectedPlacementIndex = -1;
                    _boardSelectMode = false;
                }
            }
            catch (Exception ex)
            {
                SetStatus("手动调合异常：" + ex.Message);
            }
            InvalidateAllLists();
            RefreshWorkshopNow();
        }

        private void OnSaveAndArmAuto()
        {
            if (_component == null) { SetStatus("工坊建筑不存在"); return; }
            RefreshNativeSnapshot();
            SyncRecipeSelection();
            AlchemyRecipe recipe = ActiveRecipeOrNull();
            if (recipe == null) { SetStatus("请先选择配方"); return; }
            string lockReason = RecipeLockReason(recipe);
            if (!string.IsNullOrEmpty(lockReason)) { SetStatus("配方锁定：" + lockReason); return; }
            if (AtelierNativeTalentSnapshot.Alchemy.TWK01 <= 0) { SetStatus("需先解锁原生 TWK01「自驱机括」才能保存并启用自动方案"); return; }
            AlchemySynthesisRequest req;
            string error;
            if (!TryBuildSynthesisRequest(recipe, out req, out error)) { SetStatus("无法保存：" + DescribeSynthesisError(error, recipe)); RefreshWorkshopNow(); return; }
            if (!AlchemyRecipeCatalog.TryValidateUse(recipe, req, AtelierNativeTalentSnapshot.QualityCap999Unlocked, AtelierNativeTalentSnapshot.PrismResearchCompleted, out error))
            {
                SetStatus("配方校验失败：" + DescribeSynthesisError(error, recipe));
                RefreshWorkshopNow();
                return;
            }
            try
            {
                AlchemyScheme scheme = AlchemyScheme.Capture(req, true, recipe.BaseCycleTicks, recipe.BaseCyclePower);
                _component.ArmAutoScheme(scheme);
                int ticks = AlchemyAutoCycleEngine.EffectiveCycleTicks(scheme, AtelierNativeTalentSnapshot.Alchemy);
                int power = AlchemyAutoCycleEngine.EffectiveCyclePower(scheme, AtelierNativeTalentSnapshot.Alchemy);
                SetStatus("已保存并启用自动方案：基础 " + scheme.BaseCycleTicks + " tick / " + scheme.BaseCyclePower + " kW，TW01/TW02 后实际 " + ticks + " tick / " + power + " kW");
            }
            catch (Exception ex)
            {
                string message = ex.Message ?? string.Empty;
                if (message.StartsWith("TWK01_locked", StringComparison.Ordinal)) SetStatus("需先解锁原生 TWK01「自驱机括」才能保存并启用自动方案");
                else SetStatus("保存并启用失败：" + DescribeSynthesisError(message, recipe));
            }
            InvalidateAllLists();
            RefreshWorkshopNow();
        }

        private void OnStopAuto()
        {
            if (_component == null) { SetStatus("工坊建筑不存在"); return; }
            bool cleared = AtelierWorkshopActions.DisarmAuto(_component);
            SetStatus(cleared ? "已停止自动方案并清除保存的方案" : "当前没有自动方案");
            RefreshWorkshopNow();
        }

        private void OnRefreshWorkbench()
        {
            RefreshNativeSnapshot();
            InvalidateAllLists();
            RefreshWorkshopNow();
            SetStatus("已刷新配方、材料、盘面预览与原生解锁状态");
        }

        private void RefreshWorkshopNow()
        {
            _nextWorkbenchRefresh = Time.unscaledTime + 0.15f;
            if (_activeView == (int)WorkshopView.Workbench) RefreshWorkbenchPanel();
        }

        private void InvalidateAllLists()
        {
            if (_list != null) _list.Invalidate();
            if (_recipeList != null) _recipeList.Invalidate();
            if (_materialList != null) _materialList.Invalidate();
        }

        private static void RefreshNativeSnapshot()
        {
            if (GameMain.history == null) return;
            try { AtelierNativeTalentSnapshot.Refresh(GameMain.history); }
            catch (Exception) { }
        }

        private static void SetButton(UIButton button, string label, bool interactable)
        {
            if (button == null) return;
            if (!string.IsNullOrEmpty(label)) Ui.SetText(button, label);
            if (button.button != null) button.button.interactable = interactable;
        }

        private static void SetButtonLabel(UIButton button, string label)
        {
            if (button != null && !string.IsNullOrEmpty(label)) Ui.SetText(button, label);
        }

        private static string ItemDisplayName(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return "（空）";
            AtelierItemSpec spec;
            if (AtelierContentCatalog.TryGet(itemId, out spec) && spec != null && !string.IsNullOrEmpty(spec.NameZh)) return spec.NameZh;
            AlchemyRecipe recipe;
            if (AlchemyRecipeCatalog.TryGetByOutput(itemId, out recipe) && recipe != null) return recipe.NameZh;
            for (int i = 0; i < DarkFogCatalog.Carriers.Length; i++)
                if (string.Equals(DarkFogCatalog.Carriers[i].ItemId, itemId, StringComparison.Ordinal)) return DarkFogCatalog.Carriers[i].ItemNameZh;
            if (string.Equals(itemId, DarkFogCatalog.BossEquipmentEssenceId, StringComparison.Ordinal)) return "首领源质";
            return itemId;
        }

        private static string TraitListText(IEnumerable<string> traits)
        {
            if (traits == null) return "无";
            var names = new List<string>();
            foreach (string trait in traits) if (!string.IsNullOrEmpty(trait)) names.Add(TraitDisplayName(trait));
            return names.Count == 0 ? "无" : string.Join("、", names);
        }

        private static string TraitDisplayName(string traitId)
        {
            TraitDef def;
            return TraitCatalog.TryGet(traitId, out def) ? def.WorkingNameZh : traitId;
        }

        private static string TraitShortName(string traitId)
        {
            switch (traitId)
            {
                case "quality": return "品质+5";
                case "quality-plus": return "品质+10";
                case "quality-plus-plus": return "品质+15";
                case "well-made": return "优秀";
                case "pro-artisan": return "专家";
                case "super-quality": return "超级";
                case "ultimate-quality": return "究极";
                case "quintessence": return "究极之力";
                case "mist_glow": return "润泽";
                case "mist_crystal": return "凝晶";
                case "mist_echo": return "回响";
                case "mist_star": return "星华";
                case "mist_essence": return "极萃";
                case "boss_origin_echo": return "源质回响";
                case "boss_undying_heart": return "不灭炉心";
                case "boss_requiem": return "终焉赋格";
                default: return traitId;
            }
        }

        private static string ElementName(ElementCode element)
        {
            switch (element)
            {
                case ElementCode.Ice: return "冰";
                case ElementCode.Wind: return "风";
                case ElementCode.Lightning: return "雷";
                case ElementCode.Fire: return "火";
                case ElementCode.Light: return "光";
                default: return "无";
            }
        }

        private static TraitCarrierDef CarrierForStack(AlchemyStack stack)
        {
            if (stack == null) return null;
            for (int i = 0; i < DarkFogCatalog.Carriers.Length; i++)
                if (string.Equals(DarkFogCatalog.Carriers[i].ItemId, stack.ItemId, StringComparison.Ordinal)) return DarkFogCatalog.Carriers[i];
            return null;
        }

        private static string DraftPieceCode(AlchemyStack stack)
        {
            TraitCarrierDef carrier = CarrierForStack(stack);
            string element = carrier == null ? "5" : carrier.ComponentCode.Substring(0, 1);
            if (carrier == null) return element + "100000000";
            switch (carrier.Tier)
            {
                case 2: return element + "100100000";
                case 3: return element + "100100100";
                case 4: return element + "100110000";
                case 5: return element + "010111010";
                case 0: return element + "010111010";
                default: return element + "100000000";
            }
        }

        private static string DraftShapeName(AlchemyStack stack)
        {
            TraitCarrierDef carrier = CarrierForStack(stack);
            if (carrier == null) return "单格";
            switch (carrier.Tier)
            {
                case 2: return "竖二";
                case 3: return "竖三";
                case 4: return "L三";
                case 5: return "十字";
                case 0: return "十字";
                default: return "单格";
            }
        }

        private static string DraftElementName(AlchemyStack stack)
        {
            ComponentPiece piece = ComponentPiece.Parse(DraftPieceCode(stack));
            return ElementName(piece.Element);
        }

        private static string DescribeSynthesisError(string error, AlchemyRecipe recipe)
        {
            if (string.IsNullOrEmpty(error)) return "未知错误";
            switch (error)
            {
                case "quality_cap_999_required": return "需完成999品质上限科技";
                case "prism_research_required": return "需完成校准棱镜研究";
                case "boss_core_forbidden": return "该配方不得消耗 Boss 源质或 Boss 特性核";
                case "extra_ingredient_slot_required": return "存活材料超过基础槽位：需解锁并开启 TK03 额外槽";
                case "too_many_materials_for_slots": return "存活材料超过基础槽位 + TK03 额外槽";
                case "extra_ingredient_not_placed": return "TK03 额外槽绑定的材料未被有效放置";
                case "no_placed_materials": return "棋盘上没有存活的材料片";
                case "no_placements": return "尚未放置材料片";
                case "no_materials": return "没有可用材料";
                case "no_recipe": return "未选择配方";
                case "TK01_locked": return "需先解锁原生 TK01「调律结晶」";
                case "TK02_locked": return "需先解锁原生 TK02「星结凝露」";
                case "TK03_locked": return "需先解锁原生 TK03「余槽晶核」";
                case "plan_op_tuning_failed": return "选中的盘面片已失效，无法调律";
                case "plan_op_morph_failed": return "选中的盘面片已失效，无法星结赋形";
                case "trait_cap_exceeded": return "所选特性数量超过当前上限";
                case "trait_resolve_failed": return "特性融合失败";
                case "output_storage_full": return "自管库存中的产物堆叠已满";
                case "consume_failed": return "材料扣除失败（库存已变化）";
                case "placement_rejected": return "棋盘放置越界或被阻挡";
                case "missing_product": return "配方产物数据不完整";
                case "missing_panel": return "配方面板数据不完整";
                case "no_workshop": return "工坊建筑不存在";
            }
            if (error.StartsWith("insufficient_inventory:", StringComparison.Ordinal)) return "自管库存不足，或材料品质/特性与放置时不一致";
            if (error.StartsWith("insufficient_catalyst:", StringComparison.Ordinal))
                return "缺少调律催化剂（" + error.Substring("insufficient_catalyst:".Length) + "）";
            if (error.StartsWith("selected_trait_not_in_used_materials:", StringComparison.Ordinal)) return "所选特性不在当前存活材料中：" + error.Substring("selected_trait_not_in_used_materials:".Length);
            if (error.StartsWith("missing_fixed_input:", StringComparison.Ordinal))
            {
                string id = error.Substring("missing_fixed_input:".Length);
                int count = 1;
                if (recipe != null && recipe.RequiredFixedInputs != null)
                    for (int i = 0; i < recipe.RequiredFixedInputs.Count; i++)
                        if (string.Equals(recipe.RequiredFixedInputs[i].ItemId, id, StringComparison.Ordinal)) { count = recipe.RequiredFixedInputs[i].Count; break; }
                return "缺少配方固定投入：" + ItemDisplayName(id) + "×" + count;
            }
            if (error.StartsWith("unknown_placement_material:", StringComparison.Ordinal) || error.StartsWith("invalid_placement:", StringComparison.Ordinal))
                return "棋盘上存在无效的材料引用";
            if (error.StartsWith("placement_rejected:", StringComparison.Ordinal) || error.StartsWith("placement_rotation:", StringComparison.Ordinal))
                return "棋盘放置无效（越界或被阻挡）";
            if (error.StartsWith("invalid_piece:", StringComparison.Ordinal)) return "盘面片形数据无效";
            if (error.StartsWith("invalid_material:", StringComparison.Ordinal) || error.StartsWith("material_trait:", StringComparison.Ordinal))
                return "材料数据无效";
            return error;
        }
    }
}
