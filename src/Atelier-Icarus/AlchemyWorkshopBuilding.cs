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
    /// Auto replay requires TWK01 and power; automatic cycle ticks and power are reduced by native TW01/TW02 under the finalized 25% floor policy.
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
        // Test-only outage latch: DetachPowerConsumerForTest sets it so RefreshPowerStatus does not auto-heal the
        // consumer back onto a live grid during the outage window. AttachPowerConsumer clears it; production never sets it.
        private bool detachedForTest;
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
        public int EffectiveCycleRequiredTicks { get { return autoScheme == null ? 0 : AlchemyAutoCycleEngine.EffectiveCycleTicks(autoScheme, AtelierNativeTalentSnapshot.Alchemy); } }
        public int EffectiveCyclePower { get { return autoScheme == null ? 0 : AlchemyAutoCycleEngine.EffectiveCyclePower(autoScheme, AtelierNativeTalentSnapshot.Alchemy); } }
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
            detachedForTest = false;
            try
            {
                PlanetFactory factory = Factory;
                if (factory == null || factory.powerSystem == null || factory.entityPool == null || EntityId <= 0 || EntityId >= factory.entityPool.Length) return false;
                int existing = factory.entityPool[EntityId].powerConId;
                PowerSystem ps = factory.powerSystem;
                int effectivePower = EffectiveCyclePower;
                long work = autoScheme != null && effectivePower > 0 ? effectivePower : DefaultWorkEnergyPerTick;
                if (existing > 0 && existing < ps.consumerPool.Length && ps.consumerPool[existing].id == existing && ps.consumerPool[existing].entityId == EntityId) powerConsumerId = existing;
                else powerConsumerId = ps.NewConsumerComponent(EntityId, work, IdleEnergyPerTick);
                if (powerConsumerId > 0)
                {
                    // The clone (2101 small storage) is not a power consumer by default; keeping the factory's render/consumer
                    // cache in sync is required for the new consumer to be picked up (and for saves loaded later to reconnect).
                    try
                    {
                        if (factory.planet != null && factory.planet.factoryLoaded && factory.planet.factoryModel != null)
                            factory.planet.factoryModel.RefreshPowerConsumers();
                    }
                    catch (Exception refreshEx) { AtelierIcarusPlugin.RuntimeLog?.LogWarning("[Atelier-Icarus] [AlchemyWorkshop] RefreshPowerConsumers failed: " + refreshEx.Message); }
                }
                AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [AlchemyWorkshop] power consumer attached: entity=" + EntityId + " pcId=" + powerConsumerId + " work=" + work + " idle=" + IdleEnergyPerTick);
                return powerConsumerId > 0;
            }
            catch (Exception ex) { AtelierIcarusPlugin.RuntimeLog?.LogWarning("[Atelier-Icarus] [AlchemyWorkshop] power consumer attach failed: " + ex.Message); return false; }
        }
        /// <summary>Validates/attaches the native power consumer and refreshes LastGridServe/LastPowered from the live grid.
        /// Safe to call while the factory is paused (e.g. from the workshop window) and never mutates inventory/gameplay state.</summary>
        public void RefreshPowerStatus()
        {
            if (detachedForTest) { LastGridServe = 0f; LastPowered = false; return; }
            try
            {
                PlanetFactory factory = Factory;
                PowerSystem ps = factory == null ? null : factory.powerSystem;
                if (ps == null || factory.entityPool == null || EntityId <= 0 || EntityId >= factory.entityPool.Length || ps.consumerPool == null)
                {
                    LastGridServe = 0f; LastPowered = false; return;
                }
                bool valid = powerConsumerId > 0 && powerConsumerId < ps.consumerPool.Length
                    && ps.consumerPool[powerConsumerId].id == powerConsumerId && ps.consumerPool[powerConsumerId].entityId == EntityId;
                if (!valid)
                {
                    int existing = factory.entityPool[EntityId].powerConId;
                    if (existing > 0 && existing < ps.consumerPool.Length && ps.consumerPool[existing].id == existing && ps.consumerPool[existing].entityId == EntityId)
                    {
                        powerConsumerId = existing;
                        valid = true;
                    }
                }
                if (!valid)
                {
                    AttachPowerConsumer();
                    valid = powerConsumerId > 0 && powerConsumerId < ps.consumerPool.Length
                        && ps.consumerPool[powerConsumerId].id == powerConsumerId && ps.consumerPool[powerConsumerId].entityId == EntityId;
                }
                if (!valid) { LastGridServe = 0f; LastPowered = false; return; }
                PowerConsumerComponent pc = ps.consumerPool[powerConsumerId];
                int networkId = pc.networkId;
                float serve = networkId > 0 && ps.networkServes != null && networkId < ps.networkServes.Length ? ps.networkServes[networkId] : 0f;
                LastGridServe = serve;
                LastPowered = serve >= 0.999f;
            }
            catch (Exception ex)
            {
                LastGridServe = 0f; LastPowered = false;
                AtelierIcarusPlugin.RuntimeLog?.LogWarning("[Atelier-Icarus] [AlchemyWorkshop] power refresh failed: " + ex.Message);
            }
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
                powerConsumerId = 0; LastPowered = false; LastGridServe = 0f; detachedForTest = true;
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
            // Refresh native ranks at a bounded cadence so changed TW01/TW02 ranks take effect for both the
            // effective cycle gate and the effective power demand without reading game tech state every tick.
            if (lastAutoSnapshotTime < 0 || time - lastAutoSnapshotTime >= 30)
            {
                AtelierNativeTalentSnapshot.Refresh(GameMain.history);
                lastAutoSnapshotTime = time;
            }
            RefreshPowerStatus();
            int requiredTicks = EffectiveCycleRequiredTicks;
            bool attemptNow = cycleProgressTicks + 1 >= requiredTicks;
            long need = EffectiveCyclePower;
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
                AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [AlchemyWorkshopAuto] completed entity=" + EntityId + ";quality=" + o.Synthesis.Quality + ";output=" + o.Synthesis.OutputCount + ";extraOutputs=" + o.Synthesis.ExtraOutputs + ";tw04Granted=" + o.Tw04Granted + ";tw04Progress=" + batchProgress + ";tw04Held=" + o.Tw04HasUngrantedThreshold + ";baseTicks=" + autoScheme.BaseCycleTicks + ";effectiveTicks=" + requiredTicks + ";basePower=" + autoScheme.BaseCyclePower + ";effectivePower=" + need + ";powered=" + powered + ";twk01=true");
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
        /// <summary>Thread-safe snapshot of every active workshop component across all loaded factories.</summary>
        public static AlchemyWorkshopComponent[] AllActiveSnapshot()
        {
            lock (ActiveWorkshops)
            {
                var list = new List<AlchemyWorkshopComponent>();
                for (int i = 0; i < ActiveWorkshops.Count; i++) { var c = ActiveWorkshops[i]; if (c != null) list.Add(c); }
                return list.ToArray();
            }
        }
        private static ManualLogSource RuntimeLog { get { return AtelierIcarusPlugin.RuntimeLog; } }
    }

    public static class AtelierAlchemyWorkshopRegistration
    {
        public const string BuildingStableKey = "atelier-alchemy-workshop";
        public const string ComponentId = "com.ateliericarus.mod:alchemy-workshop";
        public const string ComponentLocalId = "alchemy-workshop";
        public const string RecipeStableKey = "recipe.build.alchemy_workshop";
        public const string NameKey = "ateliericarus.workshop.name";
        public const string DescriptionKey = "ateliericarus.workshop.desc";
        public const string RecipeNameKey = "ateliericarus.recipe.build.alchemy_workshop.name";
        public const string RecipeDescriptionKey = "ateliericarus.recipe.build.alchemy_workshop.desc";
        private const string IconResource = "AtelierIcarus.Icon.building_alchemy_workshop.png";
        public static int BuildingItemId { get; private set; }
        public static int RecipeRuntimeId { get; private set; }
        public static string RuntimeSummary { get; private set; } = "not-resolved";

        public static void RegisterText(ModContext mod)
        {
            mod.Localization.SetText(NameKey, "zh-CN", "炼金工坊"); mod.Localization.SetText(NameKey, "en-US", "Atelier");
            mod.Localization.SetText(DescriptionKey, "zh-CN", "炼金工坊：每建筑独立自管库存、自动方案与TW04进度随组件存档；真实供电与自动复放需原生TWK01。检查可打开双视图：库存存取（含存入基础矿材/雾核素材、导入旧库存、停止自动）；调合工作台可选定稿A阶段配方与材料，在3×3棋盘放置、旋转、镜像、撤销、清空，使用TK01/TK02/TK03、特性与触媒并实时预览，执行手动调合或保存自动方案。全部28种K类凭证与3种基础中间物/触媒仅在炼金工坊调合工作台制作，B阶段制造台过渡配方已全面下线。");
            mod.Localization.SetText(DescriptionKey, "en-US", "Atelier building: per-building self-managed inventory, saved auto scheme and TW04 progress persist in the component; real power draw and per-tick explicit scheme replay require native TWK01. Inspect it for two switchable views: inventory/transfer (including basic-reagent and fog-core deposits, legacy import, stop auto), or the alchemy workbench with finalized A-stage recipes and materials, a 3x3 placement board (rotate, mirror, undo, clear), TK01/TK02/TK03, trait and catalyst controls, live dry-run preview, manual synthesis and saved auto-scheme arming. All 28 K-class vouchers and the 3 base intermediates/catalysts are crafted exclusively in the Atelier workbench; the B-stage assembler transitional recipes are fully retired.");
            mod.Localization.SetText(RecipeNameKey, "zh-CN", "制作炼金工坊"); mod.Localization.SetText(RecipeNameKey, "en-US", "Build Atelier");
            mod.Localization.SetText(RecipeDescriptionKey, "zh-CN", "制造台手搓/组装一座炼金工坊：钢材×6、电路板×6、玻璃×6、棱镜×4，耗时6秒。");
            mod.Localization.SetText(RecipeDescriptionKey, "en-US", "Assemble one Atelier from steel 6, circuit board 6, glass 6 and prism 4 in 6s.");
            mod.Localization.SetText("ateliericarus.ui.close", "zh-CN", "关闭"); mod.Localization.SetText("ateliericarus.ui.close", "en-US", "Close");
            mod.Localization.SetText("ateliericarus.ui.workshop.deposit", "zh-CN", "存入雾核素材"); mod.Localization.SetText("ateliericarus.ui.workshop.deposit", "en-US", "Deposit Fog Cores");
            mod.Localization.SetText("ateliericarus.ui.workshop.withdraw", "zh-CN", "取出雾核素材"); mod.Localization.SetText("ateliericarus.ui.workshop.withdraw", "en-US", "Withdraw Fog Cores");
            mod.Localization.SetText("ateliericarus.ui.workshop.depositbasic", "zh-CN", "存入基础矿材"); mod.Localization.SetText("ateliericarus.ui.workshop.depositbasic", "en-US", "Deposit Basic Reagents");
            mod.Localization.SetText("ateliericarus.ui.workshop.refresh", "zh-CN", "刷新"); mod.Localization.SetText("ateliericarus.ui.workshop.refresh", "en-US", "Refresh");
            mod.Localization.SetText("ateliericarus.ui.workshop.disarm", "zh-CN", "停止自动"); mod.Localization.SetText("ateliericarus.ui.workshop.disarm", "en-US", "Stop Auto");
            mod.Localization.SetText("ateliericarus.ui.workshop.importlegacy", "zh-CN", "导入旧库存"); mod.Localization.SetText("ateliericarus.ui.workshop.importlegacy", "en-US", "Import Legacy");
            mod.Localization.SetText("ateliericarus.ui.workshop.withdrawkeys", "zh-CN", "取出凭证"); mod.Localization.SetText("ateliericarus.ui.workshop.withdrawkeys", "en-US", "Withdraw Vouchers");
            mod.Localization.SetText("ateliericarus.ui.workshop.tab.inventory", "zh-CN", "库存与存取"); mod.Localization.SetText("ateliericarus.ui.workshop.tab.inventory", "en-US", "Inventory & Storage");
            mod.Localization.SetText("ateliericarus.ui.workshop.tab.workbench", "zh-CN", "调合工作台"); mod.Localization.SetText("ateliericarus.ui.workshop.tab.workbench", "en-US", "Alchemy Workbench");
            mod.Localization.SetText("ateliericarus.ui.workshop.rotate", "zh-CN", "旋转90°"); mod.Localization.SetText("ateliericarus.ui.workshop.rotate", "en-US", "Rotate 90°");
            mod.Localization.SetText("ateliericarus.ui.workshop.mirror", "zh-CN", "镜像"); mod.Localization.SetText("ateliericarus.ui.workshop.mirror", "en-US", "Mirror");
            mod.Localization.SetText("ateliericarus.ui.workshop.cellonly", "zh-CN", "仅清重叠格"); mod.Localization.SetText("ateliericarus.ui.workshop.cellonly", "en-US", "Cell-only Overwrite");
            mod.Localization.SetText("ateliericarus.ui.workshop.undo", "zh-CN", "撤销"); mod.Localization.SetText("ateliericarus.ui.workshop.undo", "en-US", "Undo");
            mod.Localization.SetText("ateliericarus.ui.workshop.clearboard", "zh-CN", "清空棋盘"); mod.Localization.SetText("ateliericarus.ui.workshop.clearboard", "en-US", "Clear Board");
            mod.Localization.SetText("ateliericarus.ui.workshop.clickmode", "zh-CN", "点击模式"); mod.Localization.SetText("ateliericarus.ui.workshop.clickmode", "en-US", "Click Mode");
            mod.Localization.SetText("ateliericarus.ui.workshop.tk01", "zh-CN", "TK01调律"); mod.Localization.SetText("ateliericarus.ui.workshop.tk01", "en-US", "TK01 Tune");
            mod.Localization.SetText("ateliericarus.ui.workshop.tk02", "zh-CN", "TK02星结赋形"); mod.Localization.SetText("ateliericarus.ui.workshop.tk02", "en-US", "TK02 Link Morph");
            mod.Localization.SetText("ateliericarus.ui.workshop.tk03", "zh-CN", "TK03额外槽"); mod.Localization.SetText("ateliericarus.ui.workshop.tk03", "en-US", "TK03 Extra Slot");
            mod.Localization.SetText("ateliericarus.ui.workshop.catalyst", "zh-CN", "触媒"); mod.Localization.SetText("ateliericarus.ui.workshop.catalyst", "en-US", "Catalyst");
            mod.Localization.SetText("ateliericarus.ui.workshop.execute", "zh-CN", "执行手动调合"); mod.Localization.SetText("ateliericarus.ui.workshop.execute", "en-US", "Execute Manual Synthesis");
            mod.Localization.SetText("ateliericarus.ui.workshop.saveauto", "zh-CN", "保存并启用自动方案"); mod.Localization.SetText("ateliericarus.ui.workshop.saveauto", "en-US", "Save & Arm Auto Scheme");
            mod.Localization.SetText("ateliericarus.ui.workshop.cell", "zh-CN", "·"); mod.Localization.SetText("ateliericarus.ui.workshop.cell", "en-US", "·");
            mod.Localization.SetText("ateliericarus.ui.workshop.trait", "zh-CN", "特性"); mod.Localization.SetText("ateliericarus.ui.workshop.trait", "en-US", "Trait");
        }
        public static void RegisterData(ProtoPhaseContext data, TabSlot sharedTab)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            data.CloneBuilding(BuildingStableKey, 2101)
                .Name(NameKey)
                .Description(DescriptionKey)
                .Grid(sharedTab, row: 8, index: 30)
                .Icon(AtelierIconPaths.ItemPath(IconResource))
                .BuildBar(category: 4, row: 5, index: 10)
                .UnlockAlways()
                .ConfigurePrefab(prefab =>
                {
                    prefab.isPowerConsumer = true;
                    prefab.workEnergyPerTick = 500L;
                    prefab.idleEnergyPerTick = 80L;
                    AtelierDspmModelLoader.TryApplyBuildingModel(prefab, "alchemy_workshop");
                });
            AtelierRecipeCatalog.ValidateLayout();
            data.CreateRecipe(
                    new ProtoStableId(RecipeStableKey),
                    ERecipeType.Assemble,
                    6.0,
                    new[] { new ItemAmount(1103, 6), new ItemAmount(1301, 6), new ItemAmount(1110, 6), new ItemAmount(1111, 4) },
                    new[] { new ItemAmount(BuildingStableKey, 1) })
                .Name(RecipeNameKey)
                .Handcraft(true)
                .Productive(true)
                .Grid(sharedTab, row: AtelierRecipeCatalog.WorkshopRecipeRow, index: AtelierRecipeCatalog.WorkshopRecipeColumn)
                .Configure(proto => { proto.Description = RecipeDescriptionKey; })
                .UnlockByTech(1001);
        }
        public static string DescribeRuntime(ProtoPhaseContext ctx)
        {
            if (ctx == null) return "context-null";
            int buildingId;
            if (!ctx.TryGetItemId(BuildingStableKey, out buildingId)) return "MISSING building";
            RecipeProto recipeProto = null;
            ctx.TryGetRecipe(RecipeStableKey, out recipeProto);
            BuildingItemId = buildingId; RecipeRuntimeId = recipeProto == null ? 0 : recipeProto.ID;
            string gridInfo = "MISSING";
            if (recipeProto != null)
            {
                int tabValue = AtelierRecipeCatalog.BoundRecipeTabSlot == null ? -1 : AtelierRecipeCatalog.BoundRecipeTabSlot.Value.Value;
                int expected = tabValue * 1000 + AtelierRecipeCatalog.WorkshopRecipeRow * 100 + AtelierRecipeCatalog.WorkshopRecipeColumn;
                if (recipeProto.GridIndex != expected) throw new InvalidOperationException("Alchemy workshop recipe GridIndex mismatch actual=" + recipeProto.GridIndex + " expected=" + expected);
                if (recipeProto.TimeSpend != 360) throw new InvalidOperationException("Alchemy workshop recipe TimeSpend mismatch actual=" + recipeProto.TimeSpend + " expected=360");
                gridInfo = recipeProto.ID + "@" + recipeProto.GridIndex + "(expected " + expected + ")";
            }
            RuntimeSummary = "workshopBuildingId=" + buildingId + ";component=" + ComponentId + ";recipe=" + gridInfo + ";ui=inventoryAndWorkbench;auto=explicitSchemeOnly";
            return RuntimeSummary;
        }
    }
}
