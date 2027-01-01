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
    public static class CalibrationRuntimeConfig
    {
        public static int StationItemId;
        public static readonly Dictionary<string, int> ModuleIds = new Dictionary<string, int>(StringComparer.Ordinal);
        public static readonly Dictionary<CalibrationTier, int> DataIds = new Dictionary<CalibrationTier, int>();
        public static readonly Dictionary<string, int> VariantIds = new Dictionary<string, int>(StringComparer.Ordinal);
        public static int BossEssenceId;
        public static bool Resolved;
    }

    /// <summary>
    /// First playable calibration loop. Cloned storage building supplies insert/extract inventory; this component scans that storage,
    /// consumes one uncalibrated module + matching calibration data (+boss equipment essence for Legend) after a 3-6 second progress,
    /// and inserts one deterministic RNG outcome variant back into the same storage. Progress/RNG/completed count persist through DSPCore.
/// Production path: station processing is gated by real power and output storage; when native TWK02 is effectively unlocked,
/// the selected alpha/beta/gamma/delta template narrows only the template dimension, while MK and rarity remain random.
    /// </summary>
    public sealed class CalibrationStationComponent : CoreFactoryComponent
    {
        private int progressTicks;
        private ulong rngState = 0x9E3779B97F4A7C15UL;
        private int completedCount;
        private bool loggedError;
        public int ProgressTicks { get { return progressTicks; } }
        public int CompletedCount { get { return completedCount; } }
        public ulong RngState { get { return rngState; } }
        public string LastError { get; private set; }
        public long UpdateCalls { get; private set; }
        public bool LastWasActive { get; private set; }
        public bool LastFoundStorage { get; private set; }
        public bool LastDirectionUnlocked { get; private set; }
        public int LastDirectionSelected { get; private set; } = DirectionalCalibrationPolicy.RandomTemplate;
        public int PowerConsumerId { get; private set; }
        public bool LastPowered { get; private set; }
        public float LastGridServe { get; private set; }
        public int LastNetworkId { get; private set; }
        public bool OutputBlocked { get { return outputBlocked; } }
        public const long WorkEnergyPerTick = 500L; // 30 kW working prototype load
        public const long IdleEnergyPerTick = 80L;  // 4.8 kW idle prototype load
        private long lastDrivenTime = long.MinValue;
        private bool outputBlocked;
        // Test-only outage latch: DetachPowerConsumerForTest sets it so RefreshPowerStatus does not auto-heal the
        // consumer back onto a live grid during the outage window. AttachPowerConsumer clears it; production never sets it.
        private bool detachedForTest;
        private static readonly List<CalibrationStationComponent> ActiveStations = new List<CalibrationStationComponent>();
        public static int RegisteredStationCount { get { lock (ActiveStations) { return ActiveStations.Count; } } }
        public static long TickFactoryCalls;

        public override void OnAdded(int prebuildId)
        {
            lock (ActiveStations) { if (!ActiveStations.Contains(this)) ActiveStations.Add(this); }
            AttachPowerConsumer();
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
                if (existing > 0 && existing < ps.consumerPool.Length && ps.consumerPool[existing].id == existing && ps.consumerPool[existing].entityId == EntityId)
                {
                    PowerConsumerId = existing;
                }
                else
                {
                    PowerConsumerId = ps.NewConsumerComponent(EntityId, WorkEnergyPerTick, IdleEnergyPerTick);
                }
                if (PowerConsumerId > 0)
                {
                    // The clone (2101 small storage) is not a power consumer by default; keeping the factory's render/consumer
                    // cache in sync is required for the new consumer to be picked up (and for saves loaded later to reconnect).
                    try
                    {
                        if (factory.planet != null && factory.planet.factoryLoaded && factory.planet.factoryModel != null)
                            factory.planet.factoryModel.RefreshPowerConsumers();
                    }
                    catch (Exception refreshEx) { RuntimeLog?.LogWarning("[Atelier-Icarus] Calibration station RefreshPowerConsumers failed: " + refreshEx.Message); }
                }
                RuntimeLog?.LogInfo("[Atelier-Icarus] Calibration station power consumer attached: entity=" + EntityId + " pcId=" + PowerConsumerId + " work=" + WorkEnergyPerTick + " idle=" + IdleEnergyPerTick);
                return PowerConsumerId > 0;
            }
            catch (Exception ex) { RuntimeLog?.LogWarning("[Atelier-Icarus] Calibration station power consumer attach failed: " + ex.Message); return false; }
        }

        /// <summary>Sets the required energy per tick on the attached native PowerConsumerComponent (idle vs working load).</summary>
        private void SetPowerDemand(long energyPerTick)
        {
            try
            {
                PowerSystem ps = Factory == null ? null : Factory.powerSystem;
                if (ps == null || ps.consumerPool == null || PowerConsumerId <= 0 || PowerConsumerId >= ps.consumerPool.Length) return;
                if (ps.consumerPool[PowerConsumerId].id != PowerConsumerId || ps.consumerPool[PowerConsumerId].entityId != EntityId) return;
                PowerConsumerComponent pc = ps.consumerPool[PowerConsumerId];
                if (pc.requiredEnergy == energyPerTick) return;
                pc.requiredEnergy = energyPerTick;
                ps.consumerPool[PowerConsumerId] = pc;
            }
            catch (Exception ex) { RuntimeLog?.LogWarning("[Atelier-Icarus] Calibration station demand update failed: " + ex.Message); }
        }

        /// <summary>Validates/attaches the native power consumer and refreshes LastNetworkId/LastGridServe/LastPowered from the live grid.
        /// Safe to call while the factory is paused (e.g. from the station window) and never mutates gameplay state.</summary>
        public void RefreshPowerStatus()
        {
            if (detachedForTest) { LastNetworkId = 0; LastGridServe = 0f; LastPowered = false; return; }
            try
            {
                PlanetFactory factory = Factory;
                PowerSystem ps = factory == null ? null : factory.powerSystem;
                if (ps == null || factory.entityPool == null || EntityId <= 0 || EntityId >= factory.entityPool.Length || ps.consumerPool == null)
                {
                    LastNetworkId = 0; LastGridServe = 0f; LastPowered = false; return;
                }
                bool valid = PowerConsumerId > 0 && PowerConsumerId < ps.consumerPool.Length
                    && ps.consumerPool[PowerConsumerId].id == PowerConsumerId && ps.consumerPool[PowerConsumerId].entityId == EntityId;
                if (!valid)
                {
                    int existing = factory.entityPool[EntityId].powerConId;
                    if (existing > 0 && existing < ps.consumerPool.Length && ps.consumerPool[existing].id == existing && ps.consumerPool[existing].entityId == EntityId)
                    {
                        PowerConsumerId = existing;
                        valid = true;
                    }
                }
                if (!valid)
                {
                    AttachPowerConsumer();
                    valid = PowerConsumerId > 0 && PowerConsumerId < ps.consumerPool.Length
                        && ps.consumerPool[PowerConsumerId].id == PowerConsumerId && ps.consumerPool[PowerConsumerId].entityId == EntityId;
                }
                if (!valid) { LastNetworkId = 0; LastGridServe = 0f; LastPowered = false; return; }
                PowerConsumerComponent pc = ps.consumerPool[PowerConsumerId];
                int networkId = pc.networkId;
                LastNetworkId = networkId;
                float serve = networkId > 0 && ps.networkServes != null && networkId < ps.networkServes.Length ? ps.networkServes[networkId] : 0f;
                LastGridServe = serve;
                LastPowered = serve >= 0.999f;
            }
            catch (Exception ex)
            {
                LastNetworkId = 0; LastGridServe = 0f; LastPowered = false;
                RuntimeLog?.LogWarning("[Atelier-Icarus] Calibration station power refresh failed: " + ex.Message);
            }
        }
        /// <summary>Real detach/reconnect for the opt-in outage/recovery test; also usable for hot maintenance.</summary>
        public bool DetachPowerConsumerForTest()
        {
            try
            {
                PlanetFactory factory = Factory; PowerSystem ps = factory == null ? null : factory.powerSystem;
                if (ps != null && PowerConsumerId > 0 && PowerConsumerId < ps.consumerPool.Length && ps.consumerPool[PowerConsumerId].id == PowerConsumerId && ps.consumerPool[PowerConsumerId].entityId == EntityId)
                    ps.RemoveConsumerComponent(PowerConsumerId);
                if (factory != null && factory.entityPool != null && EntityId > 0 && EntityId < factory.entityPool.Length) factory.entityPool[EntityId].powerConId = 0;
                PowerConsumerId = 0; LastPowered = false; LastGridServe = 0f; detachedForTest = true;
                return true;
            }
            catch (Exception ex) { RuntimeLog?.LogWarning("[Atelier-Icarus] Calibration station power consumer detach failed: " + ex.Message); return false; }
        }
        public override void OnRemoved()
        {
            lock (ActiveStations) { ActiveStations.Remove(this); }
            try
            {
                PlanetFactory factory = Factory; PowerSystem ps = factory == null ? null : factory.powerSystem;
                if (ps != null && PowerConsumerId > 0 && PowerConsumerId < ps.consumerPool.Length && ps.consumerPool[PowerConsumerId].id == PowerConsumerId && ps.consumerPool[PowerConsumerId].entityId == EntityId)
                    ps.RemoveConsumerComponent(PowerConsumerId);
            }
            catch { }
            PowerConsumerId = 0;
        }
        /// <summary>Driven by our FactorySystem.GameTick postfix. DSPCore may also invoke Update for the same time; exact-time de-duplication makes either path safe.</summary>
        public static void TickFactory(PlanetFactory factory, long time, bool isActive)
        {
            TickFactoryCalls++;
            CalibrationStationComponent[] snapshot;
            lock (ActiveStations) { if (ActiveStations.Count == 0) return; snapshot = ActiveStations.ToArray(); }
            for (int i = 0; i < snapshot.Length; i++)
            {
                CalibrationStationComponent station = snapshot[i];
                if (!ReferenceEquals(station.Factory, factory) || station.EntityId <= 0 || factory.entityPool == null || station.EntityId >= factory.entityPool.Length || factory.entityPool[station.EntityId].id != station.EntityId) continue;
                station.Update(time, isActive);
            }
        }

        private StorageComponent FindStorage()
        {
            if (Factory == null || Factory.factoryStorage == null || Factory.entityPool == null || EntityId <= 0 || EntityId >= Factory.entityPool.Length) return null;
            int sid = Factory.entityPool[EntityId].storageId;
            StorageComponent[] pool = Factory.factoryStorage.storagePool;
            if (sid > 0 && pool != null && sid < pool.Length && pool[sid] != null && pool[sid].id == sid) return pool[sid];
            return null;
        }

        /// <summary>Read-only access for CalibrationStationWindow; returns the building-owned storage component.</summary>
        public StorageComponent GetStorageComponent() { return FindStorage(); }

        /// <summary>Find the live station component attached to a selected building entity (same pattern as the workshop).</summary>
        public static bool TryGetForEntity(PlanetFactory factory, int entityId, out CalibrationStationComponent component)
        {
            component = null;
            if (factory == null || entityId <= 0) return false;
            lock (ActiveStations)
            {
                for (int i = 0; i < ActiveStations.Count; i++)
                {
                    CalibrationStationComponent c = ActiveStations[i];
                    if (c != null && c.EntityId == entityId && ReferenceEquals(c.Factory, factory)) { component = c; return true; }
                }
            }
            return false;
        }

        /// <summary>Thread-safe snapshot of every active calibration station component across all loaded factories.</summary>
        public static CalibrationStationComponent[] AllActiveSnapshot()
        {
            lock (ActiveStations)
            {
                var list = new List<CalibrationStationComponent>();
                for (int i = 0; i < ActiveStations.Count; i++) { var c = ActiveStations[i]; if (c != null) list.Add(c); }
                return list.ToArray();
            }
        }

        private static ulong Next(ref ulong x)
        {
            do
            {
                x ^= x >> 12; x ^= x << 25; x ^= x >> 27;
            } while (x == 0);
            return x * 2685821657736338717UL;
        }
        private static int RollPositive(ulong x) { return (int)((x >> 33) & 0x7FFFFFFF); }

        /// <summary>Shared read-only input resolution (same priority as Update: lowest module order, T1..T5 then Legend).</summary>
        private static bool TryFindCalibrationInputs(StorageComponent storage, out GearBaseDef baseDef, out int moduleId, out CalibrationTier tier, out int dataId, out bool needsEssence, out string idleReason)
        {
            baseDef = null; moduleId = 0; tier = 0; dataId = 0; needsEssence = false; idleReason = null;
            if (storage == null || storage.grids == null) { idleReason = "未找到储物仓"; return false; }
            foreach (var b in GearCatalog.Bases)
            {
                int id;
                if (CalibrationRuntimeConfig.ModuleIds.TryGetValue(b.Id, out id) && storage.GetItemCount(id) > 0) { baseDef = b; moduleId = id; break; }
            }
            if (baseDef == null) { idleReason = "缺少未校准模块"; return false; }
            // Lowest ordinary tier present is consumed first; Legend is used only when no T1-T5 data remains.
            foreach (var candidate in new[] { CalibrationTier.T1, CalibrationTier.T2, CalibrationTier.T3, CalibrationTier.T4, CalibrationTier.T5, CalibrationTier.Legend })
            {
                int id;
                if (CalibrationRuntimeConfig.DataIds.TryGetValue(candidate, out id) && storage.GetItemCount(id) > 0) { tier = candidate; dataId = id; break; }
            }
            if (dataId == 0) { idleReason = "缺少校准数据"; return false; }
            needsEssence = CalibrationRules.RequiresBossEquipmentEssence(tier);
            if (needsEssence && storage.GetItemCount(CalibrationRuntimeConfig.BossEssenceId) < 1) { idleReason = "传说校准缺少首领源质"; return false; }
            return true;
        }

        /// <summary>Read-only snapshot for UI/self-test: idle reasons or the active base/tier/progress. Never mutates storage or RNG.</summary>
        public CalibrationJobStatus GetJobStatus()
        {
            var status = new CalibrationJobStatus
            {
                ProgressTicks = progressTicks,
                CompletedCount = completedCount,
                Powered = LastPowered,
                GridServe = LastGridServe,
                NetworkId = LastNetworkId,
                PowerConsumerId = PowerConsumerId,
                OutputBlocked = outputBlocked,
            };
            if (!CalibrationRuntimeConfig.Resolved) { status.IdleReason = "运行时物品尚未解析"; return status; }
            StorageComponent storage = FindStorage();
            status.StorageFound = storage != null && storage.grids != null;
            if (!status.StorageFound) { status.IdleReason = "未找到储物仓"; return status; }
            GearBaseDef baseDef; int moduleId; CalibrationTier tier; int dataId; bool needsEssence; string reason;
            if (!TryFindCalibrationInputs(storage, out baseDef, out moduleId, out tier, out dataId, out needsEssence, out reason))
            {
                status.IdleReason = reason; return status;
            }
            status.HasInputs = true;
            status.BaseId = baseDef.Id; status.ModuleId = moduleId; status.Tier = tier; status.DataId = dataId; status.NeedsEssence = needsEssence;
            status.RequiredTicks = CalibrationRules.DurationTicks(tier);
            if (PowerConsumerId <= 0 || LastNetworkId <= 0) { status.IdleReason = "未接入电网"; return status; }
            if (!LastPowered) { status.IdleReason = "供电不足"; return status; }
            status.Working = true;
            if (outputBlocked || progressTicks >= status.RequiredTicks) { status.IdleReason = "已校准完毕，等待输出空间（储物仓已满）"; return status; }
            return status;
        }

        public override void Update(long time, bool isActive)
        {
            if (time == lastDrivenTime) return;
            lastDrivenTime = time;
            UpdateCalls++; LastWasActive = isActive;
            if (!isActive || !CalibrationRuntimeConfig.Resolved) return;
            try
            {
                // Idle refresh happens before any storage/material early return: a station with an empty storage must still
                // reflect its live grid connection instead of the stale "not powered" default.
                SetPowerDemand(IdleEnergyPerTick);
                RefreshPowerStatus();
                StorageComponent storage = FindStorage();
                LastFoundStorage = storage != null;
                GearBaseDef baseDef; int moduleId; CalibrationTier tier; int dataId; bool needsEssence; string idleReason;
                if (!TryFindCalibrationInputs(storage, out baseDef, out moduleId, out tier, out dataId, out needsEssence, out idleReason))
                {
                    progressTicks = 0; outputBlocked = false; return;
                }
                // Inputs are ready: switch to working load and re-read the live grid before advancing progress.
                SetPowerDemand(WorkEnergyPerTick);
                RefreshPowerStatus();
                if (PowerConsumerId <= 0 || LastNetworkId <= 0) { progressTicks = 0; outputBlocked = false; return; }
                if (!LastPowered) { progressTicks = 0; outputBlocked = false; return; }
                int duration = CalibrationRules.DurationTicks(tier);
                if (progressTicks < duration) { progressTicks++; outputBlocked = false; }
                if (progressTicks < duration) return;
                ulong nextState = rngState; ulong rollA = Next(ref nextState); ulong rollB = Next(ref nextState); ulong rollC = Next(ref nextState);
                PluginSaveState talentSave = AtelierIcarusPlugin.RuntimeTalentState;
                // Production v1.2 source: effective native TWK02 completion from the shared native snapshot, never the legacy wallet key list.
                AtelierNativeTalentSnapshot.Refresh(GameMain.history);
                bool directionUnlocked = AtelierNativeTalentSnapshot.Alchemy.TWK02 != 0;
                int directionTemplate = talentSave == null ? DirectionalCalibrationPolicy.RandomTemplate : talentSave.calibrationTemplate;
                LastDirectionUnlocked = directionUnlocked; LastDirectionSelected = directionTemplate;
                CalibrationOutcome outcome = DirectionalCalibrationPolicy.Resolve(directionUnlocked, directionTemplate, baseDef, tier, RollPositive(rollA), RollPositive(rollB), RollPositive(rollC));
                int variantId;
                if (!CalibrationRuntimeConfig.VariantIds.TryGetValue(outcome.Variant.StableKey, out variantId)) throw new InvalidOperationException("Variant id not resolved: " + outcome.Variant.StableKey);
                int remainInc;
                int added = storage.AddItem(variantId, 1, 0, out remainInc, false);
                if (added < 1) { outputBlocked = true; return; } // output storage full: hold completed progress, do not roll/consume yet
                int inc;
                int tookModule = storage.TakeItem(moduleId, 1, out inc);
                int tookData = storage.TakeItem(dataId, 1, out inc);
                int tookEssence = needsEssence ? storage.TakeItem(CalibrationRuntimeConfig.BossEssenceId, 1, out inc) : 0;
                if (tookModule != 1 || tookData != 1 || (needsEssence && tookEssence != 1))
                {
                    // Defensive rollback only; counts were verified above on the same main-thread tick.
                    storage.TakeItem(variantId, 1, out inc);
                    RuntimeLog?.LogError("[Atelier-Icarus] Calibration rollback: input consume mismatch for " + baseDef.Id + "/" + tier);
                    progressTicks = 0; return;
                }
                rngState = nextState == 0 ? 0x9E3779B97F4A7C15UL : nextState;
                progressTicks = 0; completedCount++; outputBlocked = false;
                storage.NotifyStorageChange();
                RuntimeLog?.LogInfo("[Atelier-Icarus] Calibrated " + baseDef.Id + " with " + tier + " -> " + outcome.Variant.StableKey + " (MK-" + outcome.Mark + " " + outcome.Rarity + " template " + outcome.TemplateIndex + "), completed=" + completedCount + "; talentSavePresent=" + (talentSave != null) + " stateHash=" + (talentSave == null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(talentSave)) + " directionUnlocked=" + directionUnlocked + " selectedTemplate=" + directionTemplate + " rollTemplate=" + RollPositive(rollA));
            }
            catch (Exception ex)
            {
                LastError = ex.GetType().Name + ": " + ex.Message;
                if (!loggedError) { loggedError = true; RuntimeLog?.LogError("[Atelier-Icarus] CalibrationStation error: " + ex); }
            }
        }
        private static ManualLogSource RuntimeLog { get { return AtelierIcarusPlugin.RuntimeLog; } }

        /// <summary>Side-effect-free live contract check on a fresh detached vanilla StorageComponent (not the player's inventory).</summary>
        public static string RunIsolatedStorageContractCheck()
        {
            if (!CalibrationRuntimeConfig.Resolved) return "skipped:not-resolved";
            try
            {
                var storage = new StorageComponent(12);
                int rem;
                int moduleId = CalibrationRuntimeConfig.ModuleIds["photon_lance"];
                int t1 = CalibrationRuntimeConfig.DataIds[CalibrationTier.T1];
                int addedModule = storage.AddItem(moduleId, 1, 0, out rem, false);
                int addedData = storage.AddItem(t1, 2, 0, out rem, false);
                if (addedModule != 1 || addedData != 2 || storage.GetItemCount(moduleId) != 1 || storage.GetItemCount(t1) != 2) return "failed:seed-add";
                var outcome = CalibrationRules.Resolve(GearCatalog.Bases[0], CalibrationTier.T1, false, -1, 12345, 67890, 24680);
                int variantId = CalibrationRuntimeConfig.VariantIds[outcome.Variant.StableKey];
                int addedOutput = storage.AddItem(variantId, 1, 0, out rem, false);
                int inc;
                int tookModule = storage.TakeItem(moduleId, 1, out inc);
                int tookData = storage.TakeItem(t1, 1, out inc);
                bool pass = addedOutput == 1 && tookModule == 1 && tookData == 1 && storage.GetItemCount(variantId) == 1 && storage.GetItemCount(moduleId) == 0 && storage.GetItemCount(t1) == 1;
                return (pass ? "passed" : "failed") + ":detached-storage seed=3 addOutput=" + addedOutput + " tookModule=" + tookModule + " tookData=" + tookData + " leftVariant=" + storage.GetItemCount(variantId) + " leftModule=" + storage.GetItemCount(moduleId) + " leftT1=" + storage.GetItemCount(t1) + " sample=" + outcome.Variant.StableKey;
            }
            catch (Exception ex) { return "failed-exception:" + ex.GetType().Name + ":" + ex.Message; }
        }

        public override void Export(BinaryWriter writer)
        {
            writer.Write(progressTicks); writer.Write(rngState); writer.Write(completedCount);
        }
        public override void Import(BinaryReader reader)
        {
            progressTicks = reader.ReadInt32(); rngState = reader.ReadUInt64(); completedCount = reader.ReadInt32();
        }
        public override void IntoOtherSave()
        {
            progressTicks = 0; rngState = 0x9E3779B97F4A7C15UL; completedCount = 0; loggedError = false;
            lock (ActiveStations) { ActiveStations.Remove(this); }
        }
    }

    /// <summary>Read-only calibration job snapshot for the station window and diagnostics.</summary>
    public sealed class CalibrationJobStatus
    {
        public bool StorageFound;
        public bool HasInputs;
        public string BaseId;
        public int ModuleId;
        public CalibrationTier Tier;
        public int DataId;
        public bool NeedsEssence;
        public int ProgressTicks;
        public int RequiredTicks;
        public bool Working;
        public bool Powered;
        public bool OutputBlocked;
        public float GridServe;
        public int NetworkId;
        public int PowerConsumerId;
        public int CompletedCount;
        public string IdleReason;
    }

    public static class AtelierCalibrationStationRegistration
    {
        public const string BuildingStableKey = "atelier-calibration-station";
        public const string ComponentId = "com.ateliericarus.mod:calibration-station";
        public const string ComponentLocalId = "calibration-station";
        public const string RecipeStableKey = "recipe.build.calibration_station";
        public const string NameKey = "ateliericarus.station.name";
        public const string DescriptionKey = "ateliericarus.station.desc";
        public const string RecipeNameKey = "ateliericarus.recipe.build.calibration_station.name";
        public const string RecipeDescriptionKey = "ateliericarus.recipe.build.calibration_station.desc";
        private const string IconResource = "AtelierIcarus.Icon.building_calibration_station.png";
        public static int BuildingItemId { get; private set; }
        public static void RegisterText(ModContext mod)
        {
            mod.Localization.SetText(NameKey, "zh-CN", "炼金校准台"); mod.Localization.SetText(NameKey, "en-US", "Atelier Calibration Station");
            mod.Localization.SetText(DescriptionKey, "zh-CN", "将未校准模块校准为装备变体的工坊建筑。需要接入电网：工作 30 kW、待机 4.8 kW；供电不足时不会推进。向仓内投入【未校准模块】+【T1–T5 校准数据】自动开始，T1/T2=3秒、T3/T4=4秒、T5=5秒；可选【传说校准数据】，传说另需【首领源质×1】，耗时6秒。每次自动消耗各1件并产出1个合法装备变体，可堆叠数据按低档优先。解锁原生 TWK02「定向校准」后可锁定 α/β/γ/δ 模板，否则仅随机四模板（MK 与稀有度仍随机）。支持分拣器自动存取，也可在界面用四个一键按钮存取材料与成品；解锁 TWK02 后按 F7 打开装备栏穿戴产出变体。");
            mod.Localization.SetText(DescriptionKey, "en-US", "Atelier machine that calibrates uncalibrated modules into gear variants. Requires grid power: 30 kW working / 4.8 kW idle; it will not progress while underpowered. Insert uncalibrated modules plus T1-T5 calibration data (T1/T2=3s, T3/T4=4s, T5=5s) or Legend data plus one boss essence (6s) to auto-calibrate into one valid gear variant, consuming one of each. Holding T1-T5 data consumes the lowest tier first. Native TWK02 'Directional Calibration' unlocks fixed alpha/beta/gamma/delta templates; otherwise all four templates are random (MK and rarity stay random). Supports sorter access and four one-click transfer buttons in the window; press F7 to open the equipment window and equip variants.");
            mod.Localization.SetText(RecipeNameKey, "zh-CN", "制作炼金校准台"); mod.Localization.SetText(RecipeNameKey, "en-US", "Craft Atelier Calibration Station");
            mod.Localization.SetText(RecipeDescriptionKey, "zh-CN", "制造台手搓/组装一台炼金校准台：钢材8、电路板6、处理器2、玻璃4。");
            mod.Localization.SetText(RecipeDescriptionKey, "en-US", "Assemble one Atelier Calibration Station from steel 8, circuit board 6, processor 2 and glass 4.");
        }
        public static void RegisterData(ProtoPhaseContext data, TabSlot sharedTab)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            data.CloneBuilding(BuildingStableKey, 2101)
                .Name(NameKey)
                .Description(DescriptionKey)
                .Grid(sharedTab, row: 8, index: 29)
                .Icon(AtelierIconPaths.ItemPath(IconResource))
                .BuildBar(category: 4, row: 5, index: 9)
                .UnlockAlways()
                .ConfigurePrefab(prefab =>
                {
                    // Cloned 2101 (small storage) is not a power consumer and has no working load; the component needs both.
                    prefab.isPowerConsumer = true;
                    prefab.workEnergyPerTick = CalibrationStationComponent.WorkEnergyPerTick;
                    prefab.idleEnergyPerTick = CalibrationStationComponent.IdleEnergyPerTick;
                    // Optional .dspm model (silent no-op when Assets/Models/calibration_cauldron is absent).
                    AtelierDspmModelLoader.TryApplyBuildingModel(prefab, "calibration_cauldron");
                });
            StationRecipeBuilder(data, sharedTab);
        }
        private static void StationRecipeBuilder(ProtoPhaseContext data, TabSlot sharedTab)
        {
            AtelierRecipeCatalog.ValidateLayout();
            var inputs = new[]
            {
                new ItemAmount(GearAssemblyCatalog.Steel, 8),
                new ItemAmount(1301, 6),
                new ItemAmount(GearAssemblyCatalog.Processor, 2),
                new ItemAmount(GearAssemblyCatalog.Glass, 4)
            };
            var outputs = new[] { new ItemAmount(BuildingStableKey, 1) };
            data.CreateRecipe(new ProtoStableId(RecipeStableKey), ERecipeType.Assemble, 3.0, inputs, outputs)
                .Name(RecipeNameKey)
                .Handcraft(true)
                .Productive(true)
                .Grid(sharedTab, row: AtelierRecipeCatalog.StationRecipeRow, index: AtelierRecipeCatalog.StationRecipeColumn)
                .Configure(proto => { proto.Description = RecipeDescriptionKey; })
                .UnlockByTech(1001);
        }
        public static string DescribeRuntime(ProtoPhaseContext ctx)
        {
            if (ctx == null) return "context-null";
            int stationId;
            if (!ctx.TryGetItemId(BuildingStableKey, out stationId)) return "MISSING station";
            BuildingItemId = stationId;
            CalibrationRuntimeConfig.StationItemId = stationId;
            CalibrationRuntimeConfig.ModuleIds.Clear();
            foreach (var b in GearCatalog.Bases) { int id; if (!ctx.TryGetItemId("gear.uncalibrated." + b.Id, out id)) return "MISSING module " + b.Id; CalibrationRuntimeConfig.ModuleIds[b.Id] = id; }
            CalibrationRuntimeConfig.DataIds.Clear();
            foreach (var tier in new[] { CalibrationTier.T1, CalibrationTier.T2, CalibrationTier.T3, CalibrationTier.T4, CalibrationTier.T5, CalibrationTier.Legend }) { int id; if (!ctx.TryGetItemId(CalibrationRules.CalibrationDataItemId(tier), out id)) return "MISSING data " + tier; CalibrationRuntimeConfig.DataIds[tier] = id; }
            int essence; if (!ctx.TryGetItemId(DarkFogCatalog.BossEquipmentEssenceId, out essence)) return "MISSING boss essence"; CalibrationRuntimeConfig.BossEssenceId = essence;
            CalibrationRuntimeConfig.VariantIds.Clear();
            foreach (var v in GearCatalog.Variants) { int id; if (!ctx.TryGetItemId(v.StableKey, out id)) return "MISSING variant " + v.StableKey; CalibrationRuntimeConfig.VariantIds[v.StableKey] = id; }
            CalibrationRuntimeConfig.Resolved = true;
            RecipeProto stationRecipe = null;
            ctx.TryGetRecipe(RecipeStableKey, out stationRecipe);
            int expectedGrid = AtelierRecipeCatalog.BoundRecipeTabSlot == null ? -1 : AtelierRecipeCatalog.BoundRecipeTabSlot.Value.Value * 1000 + AtelierRecipeCatalog.StationRecipeRow * 100 + AtelierRecipeCatalog.StationRecipeColumn;
            if (stationRecipe != null && (stationRecipe.GridIndex != expectedGrid || stationRecipe.GridIndex / 1000 != AtelierRecipeCatalog.BoundRecipeTabSlot.Value.Value || (stationRecipe.GridIndex % 1000) / 100 != AtelierRecipeCatalog.StationRecipeRow || stationRecipe.GridIndex % 100 != AtelierRecipeCatalog.StationRecipeColumn))
                throw new InvalidOperationException("Calibration station recipe final GridIndex mismatch actual=" + stationRecipe.GridIndex + " expected=" + expectedGrid);
            if (stationRecipe != null && stationRecipe.TimeSpend != 180)
                throw new InvalidOperationException("Calibration station recipe final TimeSpend mismatch actual=" + stationRecipe.TimeSpend + " expected=180");
            return "stationId=" + stationId + "; modules=" + CalibrationRuntimeConfig.ModuleIds.Count + "; data=" + CalibrationRuntimeConfig.DataIds.Count + "; variants=" + CalibrationRuntimeConfig.VariantIds.Count + "; bossEssenceId=" + essence + "; stationRecipe=" + (stationRecipe == null ? "MISSING" : stationRecipe.ID + "@" + stationRecipe.GridIndex + " tabSlot=" + AtelierRecipeCatalog.BoundRecipeTabSlot.Value.Value + " row=" + AtelierRecipeCatalog.StationRecipeRow + " index=" + AtelierRecipeCatalog.StationRecipeColumn + " time=" + stationRecipe.TimeSpend + " hand=" + stationRecipe.Handcraft) + "; ready=true";
        }
    }
}
