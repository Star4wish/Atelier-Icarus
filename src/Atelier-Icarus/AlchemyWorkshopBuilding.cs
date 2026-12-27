using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AtelierIcarus.Core;
using BepInEx.Logging;
using DSPCore;
using UnityEngine;

namespace AtelierIcarus
{
    /// <summary>
    /// Real cloned alchemy-workshop building component: owns this building's self-managed AlchemyStack inventory, TW04 batch progress and an optional
    /// explicit auto scheme persisted through DSPCore component Export/Import (per building). Manual synthesis uses the formal native snapshot talents/quality cap.
    /// Auto replay requires TWK01 and power; TW01/TW02 production values remain deferred by user decision.
    /// </summary>
    public sealed class AlchemyWorkshopComponent : CoreFactoryComponent
    {
        private readonly List<AlchemyStack> inventory = new List<AlchemyStack>();
        private int batchProgress;
        private int powerConsumerId;
        private long lastDrivenTime = long.MinValue;
        private AlchemyScheme autoScheme;
        private int cycleProgressTicks;
        private long lastAutoSnapshotTime = long.MinValue;
        private string lastLoggedAutoStatus = string.Empty;
        private const long IdleEnergyPerTick = 80L;
        private const long DefaultWorkEnergyPerTick = 500L;
        private static readonly List<AlchemyWorkshopComponent> ActiveWorkshops = new List<AlchemyWorkshopComponent>();
        public static int RegisteredWorkshopCount { get { lock (ActiveWorkshops) { return ActiveWorkshops.Count; } } }
        public int BatchProgress { get { return batchProgress; } }
        public int PowerConsumerId { get { return powerConsumerId; } }
        public bool HasAutoScheme { get { return autoScheme != null; } }
        public int CycleProgressTicks { get { return cycleProgressTicks; } }
        public int AutoCycleRequiredTicks { get { return autoScheme == null ? 0 : autoScheme.BaseCycleTicks; } }
        public int AutoCyclePower { get { return autoScheme == null ? 0 : autoScheme.BaseCyclePower; } }
        public long UpdateCalls { get; private set; }
        public int AutoCompletedCount { get; private set; }
        public int AutoTw04GrantedTotal { get; private set; }
        public string AutoLastStatus { get; private set; } = "idle";
        public bool LastPowered { get; private set; }
        public float LastGridServe { get; private set; }

        public override void OnAdded(int prebuildId)
        {
            lock (ActiveWorkshops) { if (!ActiveWorkshops.Contains(this)) ActiveWorkshops.Add(this); }
            AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [AlchemyWorkshop] component-added entity=" + EntityId + " active=" + RegisteredWorkshopCount);
            AttachPowerConsumer();
        }
        public override void OnRemoved()
        {
            lock (ActiveWorkshops) { ActiveWorkshops.Remove(this); }
            try
            {
                PlanetFactory factory = Factory; PowerSystem ps = factory == null ? null : factory.powerSystem;
                if (ps != null && powerConsumerId > 0 && powerConsumerId < ps.consumerPool.Length && ps.consumerPool[powerConsumerId].id == powerConsumerId && ps.consumerPool[powerConsumerId].entityId == EntityId)
                    ps.RemoveConsumerComponent(powerConsumerId);
            }
            catch { }
            powerConsumerId = 0;
        }
        public bool AttachPowerConsumer()
        {
            try
            {
                PlanetFactory factory = Factory;
                if (factory == null || factory.powerSystem == null || factory.entityPool == null || EntityId <= 0 || EntityId >= factory.entityPool.Length) return false;
                int existing = factory.entityPool[EntityId].powerConId;
                PowerSystem ps = factory.powerSystem;
                long work = autoScheme != null && autoScheme.BaseCyclePower > 0 ? autoScheme.BaseCyclePower : DefaultWorkEnergyPerTick;
                if (existing > 0 && existing < ps.consumerPool.Length && ps.consumerPool[existing].id == existing && ps.consumerPool[existing].entityId == EntityId) powerConsumerId = existing;
                else powerConsumerId = ps.NewConsumerComponent(EntityId, work, IdleEnergyPerTick);
                AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [AlchemyWorkshop] power consumer attached: entity=" + EntityId + " pcId=" + powerConsumerId + " work=" + work + " idle=" + IdleEnergyPerTick);
                return powerConsumerId > 0;
            }
            catch (Exception ex) { AtelierIcarusPlugin.RuntimeLog?.LogWarning("[Atelier-Icarus] [AlchemyWorkshop] power consumer attach failed: " + ex.Message); return false; }
        }
        /// <summary>Developer stress-test helper: really remove this building's power consumer so outage handling can be exercised in-game.</summary>
        public bool DetachPowerConsumerForTest()
        {
            try
            {
                PlanetFactory factory = Factory; PowerSystem ps = factory == null ? null : factory.powerSystem;
                if (ps != null && powerConsumerId > 0 && powerConsumerId < ps.consumerPool.Length && ps.consumerPool[powerConsumerId].id == powerConsumerId && ps.consumerPool[powerConsumerId].entityId == EntityId)
                    ps.RemoveConsumerComponent(powerConsumerId);
                if (factory != null && factory.entityPool != null && EntityId > 0 && EntityId < factory.entityPool.Length) factory.entityPool[EntityId].powerConId = 0;
                powerConsumerId = 0; LastPowered = false; LastGridServe = 0f;
                return true;
            }
            catch (Exception ex) { AtelierIcarusPlugin.RuntimeLog?.LogWarning("[Atelier-Icarus] [AlchemyWorkshop] power consumer detach failed: " + ex.Message); return false; }
        }
        public override void IntoOtherSave()
        {
            inventory.Clear(); batchProgress = 0; autoScheme = null; cycleProgressTicks = 0; AutoCompletedCount = 0; AutoLastStatus = "idle"; lastLoggedAutoStatus = string.Empty;
            lock (ActiveWorkshops) { ActiveWorkshops.Remove(this); }
        }
        public override void Export(BinaryWriter writer)
        {
            writer.Write(inventory.Count);
            for (int i = 0; i < inventory.Count; i++)
            {
                AlchemyStack s = inventory[i] ?? new AlchemyStack();
                writer.Write(s.ItemId ?? string.Empty); writer.Write(s.Count); writer.Write(s.Quality);
                List<string> traits = s.Traits ?? new List<string>();
                writer.Write(traits.Count);
                for (int j = 0; j < traits.Count; j++) writer.Write(traits[j] ?? string.Empty);
            }
            writer.Write(batchProgress);
            writer.Write((byte)(autoScheme != null ? 1 : 0));
            if (autoScheme != null) { autoScheme.WriteTo(writer); writer.Write(cycleProgressTicks); }
        }
        public override void Import(BinaryReader reader)
        {
            inventory.Clear();
            int n = reader.ReadInt32(); if (n < 0 || n > 100000) throw new InvalidDataException("Bad workshop inventory count");
            for (int i = 0; i < n; i++)
            {
                string itemId = reader.ReadString(); int count = reader.ReadInt32(); int quality = reader.ReadInt32();
                int traitCount = reader.ReadInt32(); if (traitCount < 0 || traitCount > 64) throw new InvalidDataException("Bad workshop trait count");
                var traits = new List<string>(traitCount);
                for (int j = 0; j < traitCount; j++) traits.Add(reader.ReadString());
                if (count > 0) inventory.Add(new AlchemyStack(itemId, count, quality, traits));
            }
            batchProgress = reader.ReadInt32(); if (batchProgress < 0) batchProgress = 0;
            autoScheme = null; cycleProgressTicks = 0; lastLoggedAutoStatus = string.Empty;
            if (reader.BaseStream.Position < reader.BaseStream.Length)
            {
                byte hasScheme = reader.ReadByte();
                if (hasScheme == 1)
                {
                    autoScheme = AlchemyScheme.ReadFrom(reader);
                    cycleProgressTicks = reader.ReadInt32(); if (cycleProgressTicks < 0) cycleProgressTicks = 0;
                }
            }
            AutoLastStatus = autoScheme == null ? "idle" : "restored"; lastLoggedAutoStatus = string.Empty;
        }
        public void ArmAutoScheme(AlchemyScheme scheme)
        {
            if (scheme == null) throw new ArgumentNullException(nameof(scheme));
            AtelierNativeTalentSnapshot.Refresh(GameMain.history);
            if (AtelierNativeTalentSnapshot.Alchemy.TWK01 <= 0)
                throw new InvalidOperationException("TWK01_locked: arming an automatic scheme requires native TWK01.");
            autoScheme = scheme; cycleProgressTicks = 0; AutoLastStatus = "armed"; lastLoggedAutoStatus = string.Empty;
        }
        public void DisarmAutoScheme() { autoScheme = null; cycleProgressTicks = 0; AutoLastStatus = "idle"; lastLoggedAutoStatus = string.Empty; }
        /// <summary>Developer persistence-harness helper: install an explicit scheme plus initial cycle/TW04 progress for a cross-process save test.</summary>
        public void SeedAutoStateForPersistenceTest(AlchemyScheme scheme, int initialCycleTicks, int initialBatchProgress)
        {
            if (scheme == null) throw new ArgumentNullException(nameof(scheme));
            if (initialCycleTicks < 0) throw new ArgumentOutOfRangeException(nameof(initialCycleTicks));
            if (initialBatchProgress < 0) throw new ArgumentOutOfRangeException(nameof(initialBatchProgress));
            autoScheme = scheme; cycleProgressTicks = initialCycleTicks; batchProgress = initialBatchProgress; AutoLastStatus = "persist-seeded"; lastLoggedAutoStatus = string.Empty;
        }
        /// <summary>Per-building auto tick: drives cycle ticks, power gate, explicit-scheme replay and TW04 transactional extras. Deduplicated per time.</summary>
        public AlchemyAutoCycleOutcome TickAutoCycle(long time, bool isActive)
        {
            if (time == lastDrivenTime) return null;
            lastDrivenTime = time; UpdateCalls++;
            PowerSystem ps = Factory == null ? null : Factory.powerSystem;
            if (!isActive || !CalibrationRuntimeConfig.Resolved || autoScheme == null)
            {
                if (ps != null && powerConsumerId > 0 && powerConsumerId < ps.consumerPool.Length && ps.consumerPool[powerConsumerId].id == powerConsumerId && ps.consumerPool[powerConsumerId].entityId == EntityId)
                {
                    PowerConsumerComponent pcIdle = ps.consumerPool[powerConsumerId]; pcIdle.requiredEnergy = IdleEnergyPerTick; ps.consumerPool[powerConsumerId] = pcIdle;
                }
                AutoLastStatus = autoScheme == null ? "idle" : (isActive ? AutoLastStatus : "inactive");
                return null;
            }
            bool attemptNow = cycleProgressTicks + 1 >= autoScheme.BaseCycleTicks;
            if (attemptNow && (lastAutoSnapshotTime < 0 || time - lastAutoSnapshotTime >= 30))
            {
                AtelierNativeTalentSnapshot.Refresh(GameMain.history);
                lastAutoSnapshotTime = time;
            }
            long need = autoScheme.BaseCyclePower;
            bool powered = true; float serve = 1f;
            if (need > 0)
            {
                if (ps == null || powerConsumerId <= 0 || powerConsumerId >= ps.consumerPool.Length || ps.consumerPool[powerConsumerId].id != powerConsumerId || ps.consumerPool[powerConsumerId].entityId != EntityId)
                {
                    powered = false; serve = 0f;
                }
                else
                {
                    PowerConsumerComponent pc = ps.consumerPool[powerConsumerId]; pc.requiredEnergy = need; ps.consumerPool[powerConsumerId] = pc;
                    int networkId = pc.networkId;
                    serve = networkId > 0 && networkId < ps.networkServes.Length ? ps.networkServes[networkId] : 0f;
                    powered = serve >= 0.999f;
                }
            }
            LastPowered = powered; LastGridServe = serve;
            AlchemyInventory inv = AlchemyInventory.FromSnapshot(inventory);
            AlchemyAutoCycleOutcome o = AlchemyAutoCycleEngine.Advance(inv, autoScheme, AtelierNativeTalentSnapshot.Alchemy, AtelierNativeTalentSnapshot.QualityCap,
                AtelierNativeTalentSnapshot.Alchemy.TWK01 != 0, powered, AtelierNativeTalentSnapshot.Alchemy.TW04, cycleProgressTicks, batchProgress);
            cycleProgressTicks = o.ProgressTicks; batchProgress = o.Tw04Progress; AutoLastStatus = o.Error;
            if (o.Success)
            {
                inventory.Clear(); inventory.AddRange(inv.ExportSnapshot()); AutoCompletedCount++; AutoTw04GrantedTotal += o.Tw04Granted;
                AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [AlchemyWorkshopAuto] completed entity=" + EntityId + ";quality=" + o.Synthesis.Quality + ";output=" + o.Synthesis.OutputCount + ";extraOutputs=" + o.Synthesis.ExtraOutputs + ";tw04Granted=" + o.Tw04Granted + ";tw04Progress=" + batchProgress + ";tw04Held=" + o.Tw04HasUngrantedThreshold + ";baseTicks=" + autoScheme.BaseCycleTicks + ";basePower=" + autoScheme.BaseCyclePower + ";powered=" + powered + ";twk01=true");
                lastLoggedAutoStatus = "completed";
            }
            else if (o.HeldWaiting && !string.Equals(lastLoggedAutoStatus, "held:" + o.Error, StringComparison.Ordinal))
            {
                lastLoggedAutoStatus = "held:" + o.Error;
                AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [AlchemyWorkshopAuto] held entity=" + EntityId + ";reason=" + o.Error + ";cycleProgress=" + cycleProgressTicks + "/" + o.RequiredTicks + ";tw04Progress=" + batchProgress + ";powered=" + powered);
            }
            return o;
        }
        public static void TickFactory(PlanetFactory factory, long time, bool isActive)
        {
            AlchemyWorkshopComponent[] snapshot;
            lock (ActiveWorkshops) { if (ActiveWorkshops.Count == 0) return; snapshot = ActiveWorkshops.ToArray(); }
            for (int i = 0; i < snapshot.Length; i++)
            {
                AlchemyWorkshopComponent c = snapshot[i];
                if (c == null || !ReferenceEquals(c.Factory, factory)) continue;
                try { c.TickAutoCycle(time, isActive); }
                catch (Exception ex) { AtelierIcarusPlugin.RuntimeLog?.LogError("[Atelier-Icarus] [AlchemyWorkshopAuto] tick error entity=" + c.EntityId + ": " + ex); }
            }
        }
        public List<AlchemyStack> InventorySnapshot() { return inventory.Select(s => s.Clone()).ToList(); }
        public void SetInventorySnapshot(IEnumerable<AlchemyStack> stacks)
        {
            inventory.Clear();
            if (stacks == null) return;
            var inv = AlchemyInventory.FromSnapshot(stacks);
            inventory.AddRange(inv.ExportSnapshot());
        }
        /// <summary>Manual synthesis into this building's self-managed inventory; native snapshot talents/quality cap are read fresh, failures leave inventory untouched.</summary>
        public AlchemySynthesisResult ExecuteManual(AlchemySynthesisRequest request)
        {
            if (request == null) return AlchemySynthesisResult.Fail("null_request");
            AtelierNativeTalentSnapshot.Refresh(GameMain.history);
            if (request.Talents == null) request.Talents = AtelierNativeTalentSnapshot.Alchemy;
            request.QualityCap = AtelierNativeTalentSnapshot.QualityCap;
            var inv = AlchemyInventory.FromSnapshot(inventory);
            AlchemySynthesisResult result = AlchemyWorkshopEngine.Execute(inv, request);
            if (result.Success)
            {
                inventory.Clear(); inventory.AddRange(inv.ExportSnapshot());
            }
            return result;
        }
        public static bool TryGetForEntity(PlanetFactory factory, int entityId, out AlchemyWorkshopComponent component)
        {
            component = null; if (factory == null || entityId <= 0) return false;
            lock (ActiveWorkshops)
            {
                for (int i = 0; i < ActiveWorkshops.Count; i++)
                {
                    AlchemyWorkshopComponent c = ActiveWorkshops[i];
                    if (c != null && c.EntityId == entityId && ReferenceEquals(c.Factory, factory)) { component = c; return true; }
                }
            }
            return false;
        }
        public static AlchemyWorkshopComponent[] ActiveSnapshotForFactory(PlanetFactory factory)
        {
            if (factory == null) return Array.Empty<AlchemyWorkshopComponent>();
            lock (ActiveWorkshops)
            {
                var list = new List<AlchemyWorkshopComponent>();
                for (int i = 0; i < ActiveWorkshops.Count; i++) { var c = ActiveWorkshops[i]; if (c != null && ReferenceEquals(c.Factory, factory)) list.Add(c); }
                return list.ToArray();
            }
        }
        private static ManualLogSource RuntimeLog { get { return AtelierIcarusPlugin.RuntimeLog; } }
    }

    public static class AtelierAlchemyWorkshopRegistration
    {
        public const string BuildingStableKey = "atelier-alchemy-workshop";
        public const string ComponentId = "com.ateliericarus.mod:alchemy-workshop";
        public const string RecipeStableKey = "recipe.build.alchemy_workshop";
        public const string NameKey = "ateliericarus.workshop.name";
        public const string DescriptionKey = "ateliericarus.workshop.desc";
        public const string RecipeNameKey = "ateliericarus.recipe.build.alchemy_workshop.name";
        public const string RecipeDescriptionKey = "ateliericarus.recipe.build.alchemy_workshop.desc";
        private const string IconResource = "AtelierIcarus.Icon.tab.png";
        public static int BuildingItemId { get; private set; }
        public static int RecipeRuntimeId { get; private set; }
        public static string RuntimeSummary { get; private set; } = "not-resolved";

        public static void RegisterText(ModContext mod)
        {
            mod.Text(NameKey, "zh-CN", "炼金工坊"); mod.Text(NameKey, "en-US", "Atelier");
            mod.Text(DescriptionKey, "zh-CN", "炼金工坊原型建筑：每建筑独立自管库存、自动方案存储与TW04进度随组件存档；带真实供电消耗与按tick自动复放（保存方案需原生TWK01）。点击可打开DSPCore窗口查看库存/自动状态、存取已定义的精英与Boss雾核、取出K类凭证、导入旧插件库存、停止自动方案。仍无玩家手动调合/保存自动方案界面与炼金配方/触媒/M类物品目录；TW01/TW02生产参数按用户决定暂缓。");
            mod.Text(DescriptionKey, "en-US", "Prototype Atelier building: per-building self-managed inventory, saved auto scheme and TW04 progress persist in the component; real power draw and per-tick explicit scheme replay (saving a scheme requires native TWK01). Inspect it to open a DSPCore window showing inventory/auto state, deposit/withdraw defined elite/boss fog cores, withdraw fixed K-class vouchers, import legacy plugin inventory, or stop the auto scheme. No manual-synthesis/save-scheme UI, recipe/catalyst catalog or M-class item catalog yet; TW01/TW02 production values remain deferred.");
            mod.Text(RecipeNameKey, "zh-CN", "制作炼金工坊（原型）"); mod.Text(RecipeNameKey, "en-US", "Build Atelier (Prototype)");
            mod.Text(RecipeDescriptionKey, "zh-CN", "制造台手搓/组装一座炼金工坊原型建筑：铁块×12、电路板×4、玻璃×4，耗时12秒。过渡原型成本，非定稿。");
            mod.Text(RecipeDescriptionKey, "en-US", "Assemble one prototype Atelier from iron ingot 12, circuit board 4 and glass 4 in 12s. Transitional prototype cost, not final.");
            mod.Text("ateliericarus.ui.close", "zh-CN", "关闭"); mod.Text("ateliericarus.ui.close", "en-US", "Close");
            mod.Text("ateliericarus.ui.workshop.deposit", "zh-CN", "存入雾核素材"); mod.Text("ateliericarus.ui.workshop.deposit", "en-US", "Deposit Fog Cores");
            mod.Text("ateliericarus.ui.workshop.withdraw", "zh-CN", "取出雾核素材"); mod.Text("ateliericarus.ui.workshop.withdraw", "en-US", "Withdraw Fog Cores");
            mod.Text("ateliericarus.ui.workshop.refresh", "zh-CN", "刷新"); mod.Text("ateliericarus.ui.workshop.refresh", "en-US", "Refresh");
            mod.Text("ateliericarus.ui.workshop.disarm", "zh-CN", "停止自动"); mod.Text("ateliericarus.ui.workshop.disarm", "en-US", "Stop Auto");
            mod.Text("ateliericarus.ui.workshop.importlegacy", "zh-CN", "导入旧库存"); mod.Text("ateliericarus.ui.workshop.importlegacy", "en-US", "Import Legacy");
            mod.Text("ateliericarus.ui.workshop.withdrawkeys", "zh-CN", "取出凭证"); mod.Text("ateliericarus.ui.workshop.withdrawkeys", "en-US", "Withdraw Vouchers");
        }
        public static void RegisterData(ProtoPhaseContext data, TabSlot sharedTab)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            var assembly = typeof(AtelierIcarusPlugin).Assembly;
            ItemProto workshop = data.CloneBuilding(BuildingStableKey, 2101, NameKey)
                .Description(DescriptionKey)
                .Grid(sharedTab, row: 8, index: 30)
                .IconFromEmbedded(assembly, IconResource)
                .BuildBar(category: 4, row: 5, index: 10)
                .UnlockAlways()
                .Build();
            AtelierRecipeCatalog.ValidateLayout();
            data.CreateRecipe(RecipeStableKey, ERecipeType.Assemble, 720, RecipeNameKey)
                .Input(1101, 12)
                .Input(1301, 4)
                .Input(1110, 4)
                .Output(BuildingStableKey, 1)
                .TimeSpend(720)
                .Handcraft(true)
                .Productive(true)
                .Grid(sharedTab, row: AtelierRecipeCatalog.WorkshopRecipeRow, index: AtelierRecipeCatalog.WorkshopRecipeColumn)
                .Configure(proto => { proto.Description = RecipeDescriptionKey; })
                .UnlockByTech(1001)
                .Build();
        }
        public static string DescribeRuntime(ProtoPhaseContext ctx)
        {
            if (ctx == null) return "context-null";
            int buildingId;
            if (!ctx.TryResolveItemId(BuildingStableKey, out buildingId)) return "MISSING building";
            RecipeProto recipeProto = ctx.FindRecipe(RecipeStableKey);
            BuildingItemId = buildingId; RecipeRuntimeId = recipeProto == null ? 0 : recipeProto.ID;
            string gridInfo = "MISSING";
            if (recipeProto != null)
            {
                int tabValue = AtelierRecipeCatalog.BoundRecipeTabSlot == null ? -1 : AtelierRecipeCatalog.BoundRecipeTabSlot.Value.Value;
                int expected = tabValue * 1000 + AtelierRecipeCatalog.WorkshopRecipeRow * 100 + AtelierRecipeCatalog.WorkshopRecipeColumn;
                if (recipeProto.GridIndex != expected) throw new InvalidOperationException("Alchemy workshop recipe GridIndex mismatch actual=" + recipeProto.GridIndex + " expected=" + expected);
                gridInfo = recipeProto.ID + "@" + recipeProto.GridIndex + "(expected " + expected + ")";
            }
            RuntimeSummary = "workshopBuildingId=" + buildingId + ";component=" + ComponentId + ";recipe=" + gridInfo + ";ui=readonlyWindow;auto=explicitSchemeOnly";
            return RuntimeSummary;
        }
    }
}
