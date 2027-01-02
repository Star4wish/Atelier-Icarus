using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using DSPCore;
using AtelierIcarus.Core;
using UnityEngine;

namespace AtelierIcarus
{
    [Serializable]
    public sealed class PluginSaveState
    {
        // DSPCore 0.3.0 removed the public CoreSaveFieldAttribute schema marker.
        // AIC2 stays an explicit PluginStateCodec stream registered through mod.Save.Register(...).
        public int schemaVersion = 1;
        public int mechaLevel = 1;
        public int talentPoints;
        public int milestonePointsGranted;
        public Dictionary<string, int> normalRanks = new Dictionary<string, int>(StringComparer.Ordinal);
        public List<string> unlockedKeys = new List<string>();
        public int bossCoreWheelIndex;
        public int acceptedLootEvents;
        public List<string> recentLootEventIds = new List<string>();
        public int calibrationTemplate = DirectionalCalibrationPolicy.RandomTemplate;
        public Dictionary<string, int> gearBonuses = new Dictionary<string, int>(StringComparer.Ordinal);
        public int[] specializations = { -1, -1, -1 };
        public bool progressionInitialized;
        public bool talentPointItemInitialized;
        public int talentItemLevel = 1;
        public int talentPointItemsPending;
        public Dictionary<string, int> workshopBatchProgress = new Dictionary<string, int>(StringComparer.Ordinal);
        public int talentExperience;
        public List<AlchemyStack> workshopStacks = new List<AlchemyStack>();
        public string[] loadout = { null, null, null, null, null };
        public List<PendingLootItem> pendingLootItems = new List<PendingLootItem>();
        public List<string> completedMilestoneKeys = new List<string>();
    }

    /// <summary>
    /// Plugin-side adapter over the pure core. Runtime-only skeleton in v0.1.0-alpha:
    /// it proves BepInEx5 + DSPCore binding, DSPCore save/interop and exposes core status/loot resolution.
    /// Gameplay Harmony patches and final UI are not yet wired here and must not be claimed as active.
    /// </summary>
    public sealed class EngineHost
    {
        private readonly PluginSaveState state;
        private LootState loot;
        private LootResolver resolver;
        public EngineHost(PluginSaveState state)
        {
            this.state = state ?? throw new ArgumentNullException(nameof(state));
            if (state.recentLootEventIds == null) state.recentLootEventIds = new List<string>();
            loot = new LootState { BossCoreWheelIndex = state.bossCoreWheelIndex, AcceptedEvents = state.acceptedLootEvents };
            resolver = new LootResolver(state.recentLootEventIds, 256);
        }
        public string Status()
        {
            return "mod=Atelier-Icarus;guid=" + AtelierIcarusPlugin.PluginGuid + ";stage=prototype-alpha;"
                + "alchemyNormalNodes=" + AlchemyTalentCatalog.NormalCount + ";alchemyKeyNodes=" + AlchemyTalentCatalog.KeyCount + ";alchemyRankCapacity=" + AlchemyTalentCatalog.NormalRankCapacity + ";"
                + "combatNormalNodes=" + CombatTalentCatalog.NormalNodeCount + ";combatRankCapacity=" + CombatTalentCatalog.NormalRankCapacity + ";combatKeyNodes=" + CombatTalentCatalog.Keys.Count + ";"
                + "gearVariants=" + GearCatalog.Variants.Count + ";uncalibratedKits=" + GearCatalog.UncalibratedModules.Count + ";calibrationTiers=6;"
                + "traits=" + TraitCatalog.All.Count + ";carriers=" + DarkFogCatalog.Carriers.Length + ";keyItems=" + KeyItemCount() + ";"
                + "bossEquipmentEssence=equipment-only;bossTraitCores=alchemy-only;legacyTechConversionPoints=0;"
                + "bossWheel=" + loot.BossCoreWheelIndex + ";acceptedLootEvents=" + state.acceptedLootEvents + ";saveSchema=" + state.schemaVersion
                + ";contentItems=" + AtelierContentCatalog.RegisteredItemCount + ";contentTabs=" + AtelierContentCatalog.RegisteredPageCount
                + ";contentRecipes=" + AtelierRecipeCatalog.RegisteredRecipeCount + ";recipeTab=" + AtelierRecipeCatalog.RegisteredRecipeTab;
        }
        private static int KeyItemCount()
        {
            return AlchemyTalentCatalog.All.Where(n => n.IsKey).Select(n => n.KeyItemId).Concat(CombatTalentCatalog.Keys.Select(k => k.ItemId)).Distinct().Count();
        }
        public string SimulateLoot(string argument)
        {
            PluginSaveState live = AtelierIcarusPlugin.RuntimeTalentState ?? state;
            SyncLootRuntime(live);
            // Debug-only deterministic resolver input: "Boss|event-1", "Elite:3|event-2", "Normal:2|event-3[:drop]".
            if (string.IsNullOrWhiteSpace(argument)) return "error=usage:<Boss|Elite:Tier|Normal:Tier|eventId[:drop]>";
            string[] parts = argument.Trim().Split('|');
            if (parts.Length != 2 || string.IsNullOrWhiteSpace(parts[1])) return "error=usage_eventId_required";
            string[] head = parts[0].Split(':');
            var evt = new LootEvent { EventId = parts[1].Trim() };
            bool normalDrop = head.Length >= 3 && string.Equals(head[2], "drop", StringComparison.OrdinalIgnoreCase);
            try
            {
                if (string.Equals(head[0], "Boss", StringComparison.OrdinalIgnoreCase)) evt.EnemyClass = EnemyClass.Boss;
                else if (string.Equals(head[0], "Elite", StringComparison.OrdinalIgnoreCase)) { evt.EnemyClass = EnemyClass.Elite; evt.Tier = int.Parse(head[1]); }
                else if (string.Equals(head[0], "Normal", StringComparison.OrdinalIgnoreCase)) { evt.EnemyClass = EnemyClass.Normal; evt.Tier = int.Parse(head[1]); }
                else return "error=class_must_be_Normal_Elite_or_Boss";
                var res = resolver.ResolveNew(evt, loot, normalDrop);
                live.bossCoreWheelIndex = loot.BossCoreWheelIndex;
                live.acceptedLootEvents = loot.AcceptedEvents;
                live.recentLootEventIds = resolver.RecentEventIds.ToList();
                return "accepted=" + res.Accepted + ";duplicate=" + res.Duplicate + ";wheelUsed=" + res.BossCoreWheelIndexUsed + ";bossWheel=" + loot.BossCoreWheelIndex
                    + ";grants=" + string.Join("+", res.Grants.Select(g => g.ItemId + "x" + g.Count + "[" + g.Purpose + "]"));
            }
            catch (Exception ex) when (ex is FormatException || ex is ArgumentOutOfRangeException || ex is OverflowException)
            {
                return "error=invalid_event:" + ex.Message;
            }
        }
        internal void SyncLootRuntime(PluginSaveState live = null)
        {
            live = live ?? AtelierIcarusPlugin.RuntimeTalentState ?? state;
            loot = new LootState { BossCoreWheelIndex = live.bossCoreWheelIndex, AcceptedEvents = live.acceptedLootEvents };
            resolver = new LootResolver(live.recentLootEventIds ?? new List<string>(), 256);
        }
        private static bool TryParseLootEvent(string argument, out LootEvent evt, out bool normalDrop)
        {
            evt = null; normalDrop = false;
            if (string.IsNullOrWhiteSpace(argument)) return false;
            string[] parts = argument.Trim().Split('|'); if (parts.Length != 2 || string.IsNullOrWhiteSpace(parts[1])) return false;
            string[] head = parts[0].Split(':'); evt = new LootEvent { EventId = parts[1].Trim() };
            normalDrop = head.Length >= 3 && string.Equals(head[2], "drop", StringComparison.OrdinalIgnoreCase);
            if (string.Equals(head[0], "Boss", StringComparison.OrdinalIgnoreCase)) evt.EnemyClass = EnemyClass.Boss;
            else if (string.Equals(head[0], "Elite", StringComparison.OrdinalIgnoreCase)) { evt.EnemyClass = EnemyClass.Elite; int tier; if (head.Length < 2 || !int.TryParse(head[1], out tier)) return false; evt.Tier = tier; }
            else if (string.Equals(head[0], "Normal", StringComparison.OrdinalIgnoreCase)) { evt.EnemyClass = EnemyClass.Normal; int tier; if (head.Length < 2 || !int.TryParse(head[1], out tier)) return false; evt.Tier = tier; }
            else return false;
            return true;
        }
        /// <summary>Resolve a trusted enemy-kill event, deliver every grant atomically to the real player package, then commit loot state/dedupe. Manual/debug semantics retained.</summary>
        public string GrantLootEvent(string argument)
        {
            LootEvent evt; bool normalDrop;
            if (!TryParseLootEvent(argument, out evt, out normalDrop)) return "error=usage:<Boss|Elite:Tier|Normal:Tier[:drop]>|eventId";
            return GrantLootEventCore(evt, normalDrop, false);
        }
        /// <summary>Automatic kill bridge entry: same event commit/dedupe, but undelivered grants are stored in pendingLootItems instead of rolling back the event.</summary>
        public string GrantLootEvent(string argument, bool deferUndelivered)
        {
            LootEvent evt; bool normalDrop;
            if (!TryParseLootEvent(argument, out evt, out normalDrop)) return "error=usage:<Boss|Elite:Tier|Normal:Tier[:drop]>|eventId";
            return GrantLootEventCore(evt, normalDrop, deferUndelivered);
        }
        private string GrantLootEventCore(LootEvent evt, bool normalDrop, bool deferUndelivered)
        {
            if (GameMain.mainPlayer == null || GameMain.mainPlayer.package == null) return "error=player_package_unavailable";
            PluginSaveState live = AtelierIcarusPlugin.RuntimeTalentState ?? state;
            SyncLootRuntime(live);
            if (!deferUndelivered)
                AtelierIcarusPlugin.RuntimeLog?.LogInfo("[LootRuntime] grant event=" + evt.EventId + " hostStateHash=" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(state) + " liveStateHash=" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(live) + " liveRecent=" + (live.recentLootEventIds == null ? 0 : live.recentLootEventIds.Count) + " resolverRecent=" + resolver.RecentEventIds.Count + " contains=" + resolver.RecentEventIds.Contains(evt.EventId) + " liveWheel=" + live.bossCoreWheelIndex + " liveAccepted=" + live.acceptedLootEvents);
            var trialState = new LootState { BossCoreWheelIndex = loot.BossCoreWheelIndex, AcceptedEvents = loot.AcceptedEvents };
            var trial = new LootResolver(resolver.RecentEventIds, 256).ResolveNew(evt, trialState, normalDrop);
            if (!trial.Accepted) return "accepted=False;duplicate=" + trial.Duplicate + ";delivered=0;reason=duplicate_event_or_rejected";
            var delivered = new List<(int id, int count)>();
            var pending = new List<PendingLootItem>();
            foreach (var grant in trial.Grants)
            {
                int runtimeId;
                if (!AtelierRuntimeItemMap.TryGet(grant.ItemId, out runtimeId))
                {
                    if (deferUndelivered) { AddPendingItem(pending, grant.ItemId, grant.Count); continue; }
                    foreach (var d in delivered) { int inc; GameMain.mainPlayer.package.TakeItem(d.id, d.count, out inc); }
                    return "error=runtime_item_unresolved;item=" + grant.ItemId;
                }
                int remain;
                int added = GameMain.mainPlayer.package.AddItem(runtimeId, grant.Count, 0, out remain, false);
                if (deferUndelivered)
                {
                    if (added > 0) delivered.Add((runtimeId, added));
                    if (added < grant.Count) AddPendingItem(pending, grant.ItemId, grant.Count - added);
                }
                else
                {
                    if (added != grant.Count)
                    {
                        foreach (var d in delivered) { int inc; GameMain.mainPlayer.package.TakeItem(d.id, d.count, out inc); }
                        if (added > 0) { int inc; GameMain.mainPlayer.package.TakeItem(runtimeId, added, out inc); }
                        return "error=player_package_delivery_failed;item=" + grant.ItemId + ";wanted=" + grant.Count + ";added=" + added + ";rolledBack=True;eventCommitted=False";
                    }
                    delivered.Add((runtimeId, grant.Count));
                }
            }
            var committed = resolver.ResolveNew(evt, loot, normalDrop);
            live.bossCoreWheelIndex = loot.BossCoreWheelIndex; live.acceptedLootEvents = loot.AcceptedEvents; live.recentLootEventIds = resolver.RecentEventIds.ToList();
            if (deferUndelivered)
            {
                CommitPendingItems(live, pending);
                if (pending.Count > 0)
                    AtelierIcarusPlugin.RuntimeLog?.LogWarning("[Atelier-Icarus] [LootRuntime] PENDING items stored;event=" + evt.EventId + ";items=" + DescribePending(pending) + ";statePendingKinds=" + (live.pendingLootItems == null ? 0 : live.pendingLootItems.Count));
            }
            string result = "accepted=True;duplicate=False;eventId=" + evt.EventId + ";wheelUsed=" + committed.BossCoreWheelIndexUsed + ";bossWheel=" + live.bossCoreWheelIndex + ";delivered=" + string.Join("+", delivered.Select(d => d.id + "x" + d.count)) + ";grants=" + string.Join("+", committed.Grants.Select(g => g.ItemId + "x" + g.Count + "[" + g.Purpose + "]"));
            if (deferUndelivered) result += ";pending=" + DescribePending(pending) + ";deferred=True";
            return result;
        }
        private static void AddPendingItem(List<PendingLootItem> list, string itemId, int count)
        {
            if (list == null || string.IsNullOrEmpty(itemId) || count <= 0) return;
            for (int i = 0; i < list.Count; i++)
            {
                PendingLootItem item = list[i];
                if (item == null || item.ItemId != itemId) continue;
                item.Count = checked(item.Count + count);
                return;
            }
            list.Add(new PendingLootItem(itemId, count));
        }
        private static void CommitPendingItems(PluginSaveState live, List<PendingLootItem> pending)
        {
            if (live == null || pending == null || pending.Count == 0) return;
            if (live.pendingLootItems == null) live.pendingLootItems = new List<PendingLootItem>();
            for (int i = 0; i < pending.Count; i++)
            {
                PendingLootItem p = pending[i];
                if (p != null) AddPendingItem(live.pendingLootItems, p.ItemId, p.Count);
            }
        }
        private static string DescribePending(List<PendingLootItem> pending)
        {
            if (pending == null || pending.Count == 0) return string.Empty;
            return string.Join("+", pending.Where(p => p != null && !string.IsNullOrEmpty(p.ItemId) && p.Count > 0).Select(p => p.ItemId + "x" + p.Count));
        }
        /// <summary>Retries persisted pendingLootItems against the real package; stable keys are resolved every attempt. Does not replay emits or advance the boss wheel.</summary>
        public string RetryPendingLootItems()
        {
            PluginSaveState live = AtelierIcarusPlugin.RuntimeTalentState ?? state;
            if (live == null || live.pendingLootItems == null || live.pendingLootItems.Count == 0) return "no-pending";
            if (GameMain.mainPlayer == null || GameMain.mainPlayer.package == null) return "pending-blocked=player_package_unavailable";
            StorageComponent package = GameMain.mainPlayer.package;
            int delivered = 0, remaining = 0, unresolved = 0, kinds = 0;
            for (int i = live.pendingLootItems.Count - 1; i >= 0; i--)
            {
                PendingLootItem item = live.pendingLootItems[i];
                if (item == null || string.IsNullOrEmpty(item.ItemId) || item.Count <= 0) { live.pendingLootItems.RemoveAt(i); continue; }
                int runtimeId;
                if (!AtelierRuntimeItemMap.TryGet(item.ItemId, out runtimeId)) { unresolved += item.Count; remaining += item.Count; continue; }
                try
                {
                    int remainInc;
                    int added = package.AddItem(runtimeId, item.Count, 0, out remainInc, false);
                    if (added > 0) { item.Count -= added; delivered += added; kinds++; }
                    if (item.Count > 0) remaining += item.Count;
                    else live.pendingLootItems.RemoveAt(i);
                }
                catch (Exception ex)
                {
                    remaining += item.Count;
                    AtelierIcarusPlugin.RuntimeLog?.LogWarning("[Atelier-Icarus] [LootRuntime] pending retry failed item=" + item.ItemId + ";error=" + ex.Message);
                }
            }
            string result = "delivered=" + delivered + ";remaining=" + remaining + ";unresolved=" + unresolved + ";kinds=" + kinds;
            if (delivered > 0) AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [LootRuntime] PENDING-DELIVERED " + result);
            return result;
        }
        /// <summary>Trusted milestone reward path: adds real talent.point items to the existing pending counter and attempts immediate package delivery.</summary>
        public string GrantMilestoneTalentItems(int count)
        {
            if (count <= 0) return "error=invalid_count";
            PluginSaveState live = AtelierIcarusPlugin.RuntimeTalentState ?? state;
            if (live == null) return "error=state_unavailable";
            if (live.talentPointItemsPending < 0) live.talentPointItemsPending = 0;
            int before = live.talentPointItemsPending;
            try { live.talentPointItemsPending = checked(live.talentPointItemsPending + count); }
            catch (OverflowException) { return "error=pending_overflow"; }
            int delivered = 0, inventoryBefore = 0;
            if (live.talentPointItemsPending > 0 && AtelierTalentTechRegistration.TalentPointRuntimeId > 0 && GameMain.mainPlayer != null && GameMain.mainPlayer.package != null)
            {
                StorageComponent pkg = GameMain.mainPlayer.package;
                int id = AtelierTalentTechRegistration.TalentPointRuntimeId;
                int remain;
                inventoryBefore = pkg.GetItemCount(id);
                delivered = pkg.AddItem(id, live.talentPointItemsPending, 0, out remain, false);
                if (delivered > 0) live.talentPointItemsPending -= delivered;
            }
            string result = "ok=milestoneGrant;requested=" + count + ";pendingBefore=" + before + ";delivered=" + delivered + ";pendingAfter=" + live.talentPointItemsPending + ";inventoryBefore=" + inventoryBefore + ";inventoryAfter=" + (AtelierTalentTechRegistration.TalentPointRuntimeId > 0 && GameMain.mainPlayer != null && GameMain.mainPlayer.package != null ? GameMain.mainPlayer.package.GetItemCount(AtelierTalentTechRegistration.TalentPointRuntimeId) : -1);
            AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [TalentPointItem] " + result);
            return result;
        }
        /// <summary>Interop selection for TWK02: accepts a/b/c/d, alpha/beta/gamma/delta or 0..3; empty/off resets to random.</summary>
        public string SelectCalibrationTemplate(string argument)
        {
            string raw = (argument ?? string.Empty).Trim().ToLowerInvariant();
            if (raw.Length == 0 || raw == "off" || raw == "random" || raw == "none" || raw == "clear")
            {
                state.calibrationTemplate = DirectionalCalibrationPolicy.RandomTemplate;
                return "calibrationTemplate=off;mode=random-four-templates";
            }
            AtelierNativeTalentSnapshot.Refresh(GameMain.history);
            bool unlocked = AtelierNativeTalentSnapshot.Alchemy.TWK02 != 0;
            if (!unlocked) return "error=TWK02-locked;calibrationTemplate=off;mode=random-four-templates";
            int selected;
            switch (raw)
            {
                case "a": case "alpha": case "α": case "0": selected = 0; break;
                case "b": case "beta": case "β": case "1": selected = 1; break;
                case "c": case "gamma": case "γ": case "2": selected = 2; break;
                case "d": case "delta": case "δ": case "3": selected = 3; break;
                default: return "error=usage:<a|b|c|d|alpha|beta|gamma|delta|0..3|off>";
            }
            state.calibrationTemplate = selected;
            return "calibrationTemplate=" + selected + ";mode=direction-locked;MK=random;rarity=random";
        }
        public string TalentStatus()
        {
            TalentState t = TalentPersistence.Load(state);
            return "talentPoints=" + t.TalentPoints + ";mechaLevel=" + t.MechaLevel + ";alchemyNormalAllocated=" + AlchemyTalentCatalog.All.Where(n => !n.IsKey).Sum(n => t.AllocatedRank(n.Id)) + ";alchemyKeys=" + string.Join(",", t.UnlockedKeys.Where(id => AlchemyTalentCatalog.TryGet(id, out var d) && d.IsKey).OrderBy(x => x)) + ";alchemyDirectional=" + DirectionalCalibrationPolicy.IsKeyUnlocked(t) + ";runtimeKeyIdsResolved=" + TalentRuntimeConfig.Resolved;
        }
        /// <summary>One-time durable initialization of the mod progression ledger. Does not grant any legacy/offline points.</summary>
        public bool EnsureProgressionInitialized()
        {
            if (state.progressionInitialized) return false;
            TalentState t = TalentPersistence.Load(state);
            int granted = LevelPointLedger.InitializeNewSaveAtLevelOne(t);
            TalentPersistence.Store(t, state);
            state.progressionInitialized = true;
            AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [ProgressionInit] ONE-TIME initialized=true grantedPoints=" + granted + " level=" + t.MechaLevel + " points=" + t.TalentPoints + " legacyConversion=0");
            return true;
        }
        /// <summary>Alchemy normal allocation backend for the future upgrade-page UI. Argument: "&lt;nodeId&gt; [levels]" e.g. "TW04 2".</summary>
        public string AllocateAlchemyNormal(string argument)
        {
            string[] parts = (argument ?? string.Empty).Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 1 || parts.Length > 2) return "error=usage:<alchemyNormalNodeId>_<levels1..3>";
            int levels = 1;
            if (parts.Length == 2 && (!int.TryParse(parts[1], out levels) || levels <= 0)) return "error=invalid_levels";
            TalentNodeDef def;
            if (!AlchemyTalentCatalog.TryGet(parts[0], out def) || def.IsKey) return "error=unknown_or_key_node:" + parts[0] + " (use talent.unlock for keys)";
            TalentState t = TalentPersistence.Load(state); int before = t.AllocatedRank(def.Id);
            if (before + levels > def.MaxRank) return "error=max_rank;node=" + def.Id + ";rank=" + before + ";max=" + def.MaxRank;
            if (t.TalentPoints < levels) return "error=insufficient_points;points=" + t.TalentPoints + ";needed=" + levels;
            if (!t.AllocateAlchemyNormal(def.Id, levels)) return "error=allocation_rejected";
            TalentPersistence.Store(t, state);
            return "ok=allocated;node=" + def.Id + ";levels=" + levels + ";rank=" + t.AllocatedRank(def.Id) + ";pointsLeft=" + t.TalentPoints + ";pointsSpent=" + levels;
        }
        /// <summary>Alchemy key unlock backend: prerequisite/rank checks in Core, then consume exactly one real item from the player's package.</summary>
        public string UnlockAlchemyKey(string nodeId)
        {
            nodeId = (nodeId ?? string.Empty).Trim();
            TalentNodeDef def;
            if (!AlchemyTalentCatalog.TryGet(nodeId, out def) || !def.IsKey) return "error=unknown_alchemy_key:" + nodeId;
            TalentState t = TalentPersistence.Load(state);
            if (t.IsAlchemyKeyUnlocked(def.Id)) return "error=already_unlocked;node=" + def.Id;
            int runtimeId;
            if (!TalentRuntimeConfig.TryGetItemId(def.KeyItemId, out runtimeId)) return "error=runtime_item_unresolved;key=" + def.KeyItemId;
            if (GameMain.mainPlayer == null || GameMain.mainPlayer.package == null) return "error=player_package_unavailable";
            int have = GameMain.mainPlayer.package.GetItemCount(runtimeId);
            if (have < 1) return "error=missing_key_item;node=" + def.Id + ";item=" + def.KeyItemId + "#" + runtimeId + ";have=" + have;
            bool ok = t.TryUnlockAlchemyKey(def.Id, _ => GameMain.mainPlayer.package.GetItemCount(runtimeId), _ => { int inc; int taken = GameMain.mainPlayer.package.TakeItem(runtimeId, 1, out inc); if (taken != 1) throw new InvalidOperationException("Key item consumption failed for " + def.Id); });
            if (!ok) return "error=prerequisite_or_consumption;node=" + def.Id + ";requiredKey=" + def.KeyItemId + ";inventoryBefore=" + have;
            TalentPersistence.Store(t, state);
            return "ok=unlocked;node=" + def.Id + ";consumed=" + def.KeyItemId + "#" + runtimeId + "x1;inventoryAfter=" + GameMain.mainPlayer.package.GetItemCount(runtimeId) + ";unlockedKeys=" + string.Join(",", t.UnlockedKeys.OrderBy(x => x));
        }
        /// <summary>Level event backend: crossing each level grants +1, crossing a multiple of5 also grants +2; same/lower level grants0.</summary>
        public string AdvanceMechaLevel(string argument)
        {
            int requested;
            if (!int.TryParse((argument ?? string.Empty).Trim(), out requested) || requested < 1) return "error=invalid_level";
            TalentState t = TalentPersistence.Load(state);
            if (requested < t.MechaLevel) return "error=level_cannot_decrease;current=" + t.MechaLevel + ";requested=" + requested;
            int target = Math.Min(LevelPointLedger.MaxLevel, requested);
            int beforeLevel = t.MechaLevel, beforePoints = t.TalentPoints, awarded;
            try { awarded = LevelPointLedger.AdvanceToLevel(t, target); }
            catch (InvalidOperationException ex) { return "error=" + ex.Message; }
            TalentPersistence.Store(t, state);
            return "ok=level;from=" + beforeLevel + ";to=" + t.MechaLevel + ";requested=" + requested + ";awardedPoints=" + awarded + ";pointsBefore=" + beforePoints + ";pointsAfter=" + t.TalentPoints + ";legacyConversion=0";
        }
        /// <summary>v1.2 trusted level-event backend: crossing levels grants real talent.point inventory items.
        /// Pending quantity is persisted and retried when package space becomes available. No abstract wallet is used.</summary>
        public string GrantTalentItemsForLevel(string argument)
        {
            int requested; if (!int.TryParse(argument, out requested) || requested < 1 || requested > LevelPointLedger.MaxLevel) return "error=invalid_level_1_to_" + LevelPointLedger.MaxLevel;
            int from = Math.Max(1, Math.Min(LevelPointLedger.MaxLevel, state.talentItemLevel));
            if (requested < from) return "error=level_cannot_decrease;currentItemLevel=" + from + ";requested=" + requested;
            int award = TalentTechPolicy.ItemsForLevelTransition(from, requested);
            if (requested > from) state.talentItemLevel = requested;
            if (state.talentPointItemsPending < 0) state.talentPointItemsPending = 0;
            state.talentPointItemsPending = checked(state.talentPointItemsPending + award);
            int beforeInventory = 0, added = 0;
            if (state.talentPointItemsPending > 0 && AtelierTalentTechRegistration.TalentPointRuntimeId > 0 && GameMain.mainPlayer != null && GameMain.mainPlayer.package != null)
            {
                var pkg = GameMain.mainPlayer.package; int id = AtelierTalentTechRegistration.TalentPointRuntimeId, remain; beforeInventory = pkg.GetItemCount(id);
                added = pkg.AddItem(id, state.talentPointItemsPending, 0, out remain, false);
                if (added > 0) state.talentPointItemsPending -= added;
            }
            string result = "ok=levelEvent;fromItemLevel=" + from + ";toItemLevel=" + state.talentItemLevel + ";awardedItems=" + award + ";deliveredItems=" + added + ";pendingItems=" + state.talentPointItemsPending + ";inventoryBefore=" + beforeInventory + ";inventoryAfter=" + (AtelierTalentTechRegistration.TalentPointRuntimeId > 0 && GameMain.mainPlayer != null && GameMain.mainPlayer.package != null ? GameMain.mainPlayer.package.GetItemCount(AtelierTalentTechRegistration.TalentPointRuntimeId) : -1) + ";legacyWalletPoints=" + state.talentPoints;
            AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [TalentPointItem] LEVEL-GRANT " + result);
            return result;
        }
        /// <summary>Trusted XP event backend: research +100 and kills +5 feed this in normal gameplay. Level-ups grant real talent-point items.</summary>
        public string AddTalentExperience(string argument)
        {
            int amount; if (!int.TryParse(argument, out amount) || amount <= 0 || amount > 1000000) return "error=invalid_experience_amount";
            return AddTalentExperienceAmount(amount);
        }
        internal string AddTalentExperienceAmount(int amount)
        {
            int oldXp = Math.Max(0, state.talentExperience), oldLevel = TalentExperienceLedger.LevelForExperience(oldXp);
            int newXp = TalentExperienceLedger.AddExperienceClamped(oldXp, amount), newLevel = TalentExperienceLedger.LevelForExperience(newXp);
            state.talentExperience = newXp; string levelResult = "unchanged";
            if (newLevel > oldLevel)
            {
                if (state.talentItemLevel < oldLevel) state.talentItemLevel = oldLevel;
                levelResult = GrantTalentItemsForLevel(newLevel.ToString());
            }
            string result = "ok=experience;amount=" + amount + ";xpBefore=" + oldXp + ";xpAfter=" + newXp + ";levelBefore=" + oldLevel + ";levelAfter=" + newLevel + ";itemLedgerLevel=" + state.talentItemLevel + ";pendingItems=" + state.talentPointItemsPending + ";levelGrant=[" + levelResult + "]";
            AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [TalentExperience] " + result);
            return result;
        }
        internal string RetryPendingTalentItems()
        {
            if (state.talentPointItemsPending <= 0 || AtelierTalentTechRegistration.TalentPointRuntimeId <= 0 || GameMain.mainPlayer == null || GameMain.mainPlayer.package == null) return "no-pending";
            var pkg = GameMain.mainPlayer.package; int remain; int added = pkg.AddItem(AtelierTalentTechRegistration.TalentPointRuntimeId, state.talentPointItemsPending, 0, out remain, false);
            if (added > 0) { state.talentPointItemsPending -= added; string msg = "PENDING-DELIVERED added=" + added + ";pendingRemaining=" + state.talentPointItemsPending + ";inventoryCount=" + pkg.GetItemCount(AtelierTalentTechRegistration.TalentPointRuntimeId); AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [TalentPointItem] " + msg); return msg; }
            return "pending-still-blocked:" + state.talentPointItemsPending;
        }
        /// <summary>Refund only ordinary allocations; unlocked key talents remain and key items are never returned.</summary>
        public string ResetTalents(string argument)
        {
            TalentState t = TalentPersistence.Load(state); int beforePoints = t.TalentPoints, beforeRanks = t.NormalRanks.Count;
            int refunded = t.ResetNormalTalents(); TalentPersistence.Store(t, state);
            return "ok=reset;refunded=" + refunded + ";pointsBefore=" + beforePoints + ";pointsAfter=" + t.TalentPoints + ";normalRanksBefore=" + beforeRanks + ";normalRanksAfter=" + t.NormalRanks.Count + ";specializationsCleared=true;unlockedKeysPreserved=" + t.UnlockedKeys.Count + ";keyItemsNotReturned=true;legacyConversion=0";
        }
        /// <summary>Read-only confirmation preview; actual reset still runs Core refund logic atomically.</summary>
        public string ResetPreviewText()
        {
            TalentState t = TalentPersistence.Load(state);
            int refund = t.NormalRanks.Values.Sum(v => v > 0 ? v : 0);
            int specs = t.Specialization.Count(v => v >= 0);
            int keys = t.UnlockedKeys.Count;
            return "Refund preview: +" + refund + " ordinary point(s); " + specs + " specialization(s) will clear; " + keys + " unlocked key(s) stay unlocked; consumed key vouchers are NOT returned; legacy conversion 0.";
        }
        public string AllocateCombatNormal(string argument)
        {
            string[] parts = (argument ?? string.Empty).Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 1 || parts.Length > 2) return "error=usage:<combatNormalNodeId>_<levels1..3>";
            int levels = 1; if (parts.Length == 2 && (!int.TryParse(parts[1], out levels) || levels <= 0)) return "error=invalid_levels";
            if (!CombatTalentCatalog.IsCombatNormalNodeId(parts[0])) return "error=unknown_combat_normal_node:" + parts[0];
            TalentState t = TalentPersistence.Load(state); int rank = t.AllocatedRank(parts[0]);
            if (rank + levels > CombatTalentCatalog.NormalMaxRank) return "error=max_rank;node=" + parts[0] + ";rank=" + rank + ";max=" + CombatTalentCatalog.NormalMaxRank;
            if (t.TalentPoints < levels) return "error=insufficient_points;points=" + t.TalentPoints + ";needed=" + levels;
            if (!t.AllocateCombatNormal(parts[0], levels)) return "error=allocation_rejected";
            TalentPersistence.Store(t, state);
            return "ok=allocated;node=" + parts[0] + ";levels=" + levels + ";rank=" + t.AllocatedRank(parts[0]) + ";pointsLeft=" + t.TalentPoints + ";tree=" + parts[0].Split('.')[1];
        }
        public string CombatTalentStatus()
        {
            TalentState t = TalentPersistence.Load(state);
            return "talentPoints=" + t.TalentPoints + ";fireSpent=" + t.CombatPointsSpent(CombatTree.Fire) + ";survivalSpent=" + t.CombatPointsSpent(CombatTree.Survival) + ";mobilitySpent=" + t.CombatPointsSpent(CombatTree.Mobility) + ";fireSpecialization=" + t.Specialization[(int)CombatTree.Fire] + ";survivalSpecialization=" + t.Specialization[(int)CombatTree.Survival] + ";mobilitySpecialization=" + t.Specialization[(int)CombatTree.Mobility] + ";combatKeys=" + CombatTalentCatalog.Keys.Count(k => t.UnlockedKeys.Contains(k.NodeId)) + ";alchemyKeys=" + AlchemyTalentCatalog.All.Count(n => n.IsKey && t.UnlockedKeys.Contains(n.Id)) + ";gearBonuses=" + t.GearBonuses.Count;
        }
        /// <summary>Compact text for the opt-in Unity IMGUI upgrade prototype; not the final vanilla-page UI.</summary>
        public string UpgradePanelText()
        {
            TalentState t = TalentPersistence.Load(state);
            int alchemyRanks = t.NormalRanks.Where(kv => AlchemyTalentCatalog.TryGet(kv.Key, out TalentNodeDef d) && !d.IsKey).Sum(kv => kv.Value);
            int combatKeys = CombatTalentCatalog.Keys.Count(k => t.UnlockedKeys.Contains(k.NodeId));
            int alchemyKeys = AlchemyTalentCatalog.All.Count(n => n.IsKey && t.UnlockedKeys.Contains(n.Id));
            return "Shared talent points: " + t.TalentPoints + "   Mecha level: " + t.MechaLevel + "\n"
                + "FIRE    spent " + t.CombatPointsSpent(CombatTree.Fire) + "   spec " + SpecName(t.Specialization[0]) + "   keys " + CombatTalentCatalog.Keys.Count(k => k.Tree == CombatTree.Fire && t.UnlockedKeys.Contains(k.NodeId)) + "/13\n"
                + "SURVIVAL spent " + t.CombatPointsSpent(CombatTree.Survival) + "   spec " + SpecName(t.Specialization[1]) + "   keys " + CombatTalentCatalog.Keys.Count(k => k.Tree == CombatTree.Survival && t.UnlockedKeys.Contains(k.NodeId)) + "/13\n"
                + "MOBILITY spent " + t.CombatPointsSpent(CombatTree.Mobility) + "   spec " + SpecName(t.Specialization[2]) + "   keys " + CombatTalentCatalog.Keys.Count(k => k.Tree == CombatTree.Mobility && t.UnlockedKeys.Contains(k.NodeId)) + "/13\n"
                + "ALCHEMY normal ranks " + alchemyRanks + "/51   keys " + alchemyKeys + "/7   specialization " + t.Specialization.Select(SpecName).Aggregate((a, b) => a + "/" + b) + "\n"
                + "Combat keys total " + combatKeys + "/39   gear-bonused nodes " + t.GearBonuses.Count + "\n"
                + "Prototype backend overlay only. Final unified vanilla Tech > Upgrade UI is NOT implemented.\n";
        }
        private static string SpecName(int v) { return v < 0 ? "none" : v.ToString(); }
        public string UnlockCombatKey(string nodeId)
        {
            nodeId = (nodeId ?? string.Empty).Trim(); CombatKeyDef def;
            if (!CombatTalentCatalog.TryGetKey(nodeId, out def)) return "error=unknown_combat_key:" + nodeId;
            TalentState t = TalentPersistence.Load(state); if (t.UnlockedKeys.Contains(def.NodeId)) return "error=already_unlocked;node=" + def.NodeId;
            int runtimeId; if (!AtelierRuntimeItemMap.TryGet(def.ItemId, out runtimeId)) return "error=runtime_item_unresolved;item=" + def.ItemId;
            if (GameMain.mainPlayer == null || GameMain.mainPlayer.package == null) return "error=player_package_unavailable";
            var pkg = GameMain.mainPlayer.package; int have = pkg.GetItemCount(runtimeId);
            if (have < 1) return "error=missing_key_item;node=" + def.NodeId + ";item=" + def.ItemId + "#" + runtimeId + ";have=0";
            bool ok = t.TryUnlockCombatKey(def.NodeId, _ => pkg.GetItemCount(runtimeId), _ => { int inc; if (pkg.TakeItem(runtimeId, 1, out inc) != 1) throw new InvalidOperationException("Combat voucher consume failed"); });
            if (!ok) return "error=prerequisite_or_specialization;node=" + def.NodeId + ";inventoryBefore=" + have + ";consumed=0";
            TalentPersistence.Store(t, state);
            return "ok=unlocked;node=" + def.NodeId + ";tree=" + def.Tree + ";row=" + def.Row + ";branch=" + def.Branch + ";consumed=" + def.ItemId + "#" + runtimeId + "x1;inventoryAfter=" + pkg.GetItemCount(runtimeId) + ";points=" + t.TalentPoints + ";unlockedKeys=" + t.UnlockedKeys.Count;
        }
        /// <summary>Milestone backend driven by a trusted event aggregator reporting the total unique milestones reached (0..10).</summary>
        public string UpdateMilestonePoints(string argument)
        {
            int desired;
            if (!int.TryParse((argument ?? string.Empty).Trim(), out desired) || desired < 0) return "error=invalid_milestone_total";
            TalentState t = TalentPersistence.Load(state);
            int beforeGranted = t.MilestonePointsGranted, beforePoints = t.TalentPoints;
            t.AddMilestonePoints(desired);
            TalentPersistence.Store(t, state);
            int awarded = t.TalentPoints - beforePoints;
            return "ok=milestone;requested=" + desired + ";grantedBefore=" + beforeGranted + ";grantedAfter=" + t.MilestonePointsGranted + ";awardedPoints=" + awarded + ";pointsBefore=" + beforePoints + ";pointsAfter=" + t.TalentPoints + ";cap=" + t.MaxMilestonePoints + ";idempotentNoRevoke=true";
        }
        internal static EquipLoadout LoadLoadout(PluginSaveState save, bool allowBarrageFlood = false)
        {
            var l = new EquipLoadout();
            if (save.loadout == null) { save.loadout = new string[5]; return l; }
            if (save.loadout.Length != 5) Array.Resize(ref save.loadout, 5);
            for (int i = 0; i < 5; i++)
            {
                GearVariant v;
                if (string.IsNullOrEmpty(save.loadout[i]) || !GearCatalog.TryGet(save.loadout[i], out v)) { save.loadout[i] = null; continue; }
                bool nativeSlot = (int)v.Slot == i;
                bool barrageSecondary = allowBarrageFlood && i >= 1 && i <= 4 && v.Slot == GearSlot.Secondary;
                if (nativeSlot || barrageSecondary) l.EquipAt(i, v);
                // Keep a valid but currently disallowed entry in the save. The snapshot ignores it and an unlocked
                // BarrageFlood can use it again; clearing here would drop the only record of a consumed real item.
            }
            return l;
        }
        private static bool BarrageFloodUnlockedForRuntime()
        {
            if (GameMain.history == null || !AtelierTalentTechRegistration.AllRuntimeResolved) return false;
            AtelierNativeTalentSnapshot.Refresh(GameMain.history);
            return AtelierNativeTalentSnapshot.CombatKeyFlags != null && AtelierNativeTalentSnapshot.CombatKeyFlags.HasBarrageFlood;
        }
        private static string DescribeLoadout(EquipLoadout l)
        {
            string[] names = { "MainCannon", "Secondary", "Shield", "Armor", "Thruster" };
            string slots = ""; for (int i = 0; i < 5; i++) { if (i > 0) slots += ","; slots += names[i] + "=" + (l[i] ?? "empty"); }
            var bonuses = l.ComputeNodeBonuses();
            return slots + ";nodeBonuses=" + (bonuses.Count == 0 ? "none" : string.Join(",", bonuses.OrderBy(k => k.Key).Select(k => k.Key + "+" + k.Value)));
        }
        public void SyncGearBonuses()
        {
            bool allowBarrageFlood = BarrageFloodUnlockedForRuntime();
            TalentState t = TalentPersistence.Load(state);
            t.SetGearBonuses(LoadLoadout(state, allowBarrageFlood).ComputeNodeBonuses());
            TalentPersistence.Store(t, state);
            if (GameMain.history != null && AtelierTalentTechRegistration.AllRuntimeResolved) AtelierNativeTalentSnapshot.Refresh(GameMain.history);
        }
        public string EquipmentEffectiveRank(string argument)
        {
            string nodeId = (argument ?? string.Empty).Trim(); TalentState t = TalentPersistence.Load(state); int allocated = t.AllocatedRank(nodeId), effective = t.EffectiveRank(nodeId), gear; t.GearBonuses.TryGetValue(nodeId, out gear);
            return "node=" + nodeId + ";allocated=" + allocated + ";gear=" + gear + ";effective=" + effective + ";cappedByCore=true";
        }
        public string EquipmentStatus() { PluginSaveState s = state; EquipLoadout l = LoadLoadout(s, BarrageFloodUnlockedForRuntime()); return "slots=5;equipped=" + l.EquippedVariants().Count() + ";" + DescribeLoadout(l); }
        public string EquipGear(string argument)
        {
            string key = (argument ?? string.Empty).Trim(); GearVariant v;
            if (!GearCatalog.TryGet(key, out v)) return "error=unknown_variant:" + key;
            EquipLoadout l = LoadLoadout(state, BarrageFloodUnlockedForRuntime()); string previous = l.Equip(v);
            for (int i = 0; i < 5; i++) state.loadout[i] = l[i];
            SyncGearBonuses();
            return "ok=equipped;slot=" + v.Slot + ";variant=" + v.StableKey + ";previous=" + (previous ?? "empty") + ";" + DescribeLoadout(l);
        }
        public string UnequipGear(string argument)
        {
            string raw = (argument ?? string.Empty).Trim(); string n = raw.ToLowerInvariant(); int idx;
            switch (n) { case "maincannon": case "main": case "0": idx = 0; break; case "secondary": case "sidecannon": case "side": case "1": idx = 1; break; case "shield": case "2": idx = 2; break; case "armor": case "3": idx = 3; break; case "thruster": case "4": idx = 4; break; default: return "error=unknown_slot:" + raw; }
            EquipLoadout l = LoadLoadout(state, BarrageFloodUnlockedForRuntime()); string previous = l[(GearSlot)idx]; l.Unequip((GearSlot)idx);
            for (int i = 0; i < 5; i++) state.loadout[i] = l[i];
            SyncGearBonuses();
            return "ok=unequipped;slot=" + (GearSlot)idx + ";previous=" + (previous ?? "empty") + ";" + DescribeLoadout(l);
        }
    }

        [BepInPlugin(PluginGuid, DisplayName, Version)]
        [BepInDependency(DSPCorePlugin.PluginGuid)]
        [BepInDependency("dot.dsp.mutators", BepInDependency.DependencyFlags.HardDependency)]
        public sealed class AtelierIcarusPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.ateliericarus.mod";
        public const string DisplayName = "伊卡洛斯的炼金工房";
        public const string Version = "0.7.0";
        public static BepInEx.Logging.ManualLogSource RuntimeLog { get; private set; }
        public static AtelierIcarusPlugin Instance { get; private set; }
        public static ModContext Mod { get; private set; }
        public PluginSaveState State { get; private set; }
        public static PluginSaveState RuntimeTalentState { get; private set; }
        public EngineHost Host { get; private set; }
        private bool _liveCalibrationSelfTest;
        private bool _liveTestStarted;
        private bool _liveTestFinished;
        private int _liveTestEntityId;
        private DateTime _liveTestDeadline;
        private int _liveTestModuleId;
        private int _liveTestDataId;
        private int _liveTestPhase;
        private long _liveTestOutageStartTick;
        private long _liveTestOutageTicks;
        private bool _liveTestSnapshotDone;
        private int _liveTestSnapshotProgress;
        private bool _persistSeed;
        private bool _persistVerify;
        private bool _persistStarted;
        private bool _persistVerifyChecked;
        private bool _persistLoadTriggered;
        private bool _persistReloadLogged;
        private bool _persistFinished;
        private bool _persistQuitRequested;
        private int _persistEntityId;
        private int _persistSeedProgress;
        private int _persistRestoredProgress;
        private long _persistResumeCalls;
        private bool _legendSelfTest;
        private bool _legendStarted;
        private bool _legendFinished;
        private bool _legendEssenceAdded;
        private int _legendEntityId;
        private long _legendEssenceAddedCalls;
        private DateTime _legendDeadline;
        private bool _matrixSelfTest;
        private bool _matrixStarted;
        private bool _matrixFinished;
        private int _matrixEntityId;
        private int _matrixJobIndex;
        private long _matrixBaselineCalls;
        private ulong _matrixBaselineRng;
        private DateTime _matrixDeadline;
        private bool _directionSelfTest;
        private bool _directionAddedKey;
        private bool _directionAddedNativeKey; private TechState _directionOriginalNativeKey;
        private bool _directionArmed;
        private int _directionOriginalTemplate = -1;
        private string _directionSetupLog;
        private static readonly CalibrationTier[] MatrixTiers = { CalibrationTier.T1, CalibrationTier.T2, CalibrationTier.T3, CalibrationTier.T4, CalibrationTier.T5 };
        private static readonly int[] MatrixExpectedTicks = { 180, 180, 240, 240, 300 };
        private bool _fullOutputSelfTest;
        private bool _fullOutputStarted;
        private bool _fullOutputFinished;
        private int _fullOutputEntityId;
        private int _fullOutputPhase;
        private int _fullOutputCapacity;
        private int _fullOutputFilled;
        private int _fullOutputFillerFreed;
        private long _fullOutputBaselineCalls;
        private DateTime _fullOutputDeadline;
        private bool _talentBackendSelfTest;
        private bool _talentBackendTestDone;
        private bool _talentLevelSelfTest;
        private bool _talentLevelTestDone;
        private bool _talentMilestoneSelfTest;
        private bool _talentMilestoneTestDone;
        private bool _equipmentSelfTest;
        private bool _equipmentTestDone;
        private bool _equipmentPersistSeed;
        private bool _equipmentPersistVerify;
        private bool _equipmentPersistSeedDone;
        private bool _combatTalentSelfTest;
        private bool _combatTalentTestDone;
        private bool _combatKeySelfTest;
        private bool _combatKeyTestDone;
        private bool _enableSkillHotkeys;
        private bool _darkFogCombatLiveSelfTest;
        private bool _darkFogCombatLiveTestDone;
        private bool _realDarkFogCombatSelfTest;
        private bool _realDarkFogCombatTestDone;
        private int _realDarkFogCombatPhase;
        private long _realDarkFogCombatPhaseTick;
        private RealDarkFogCombatTestCtx _realDarkFogCombatCtx;

        private sealed class RealDarkFogCombatTestCtx
        {
            public PlanetFactory Factory;
            public int BaseId;
            public int BaseEnemyId;
            public int EnemyCountAtBase;
            public string PlanetName;
            public Vector3 OrigPos;
            public Quaternion OrigRot;
            public Quaternion OrigURot;
            public int OrigHp;
            public long OrigShield;
            public double OrigCoreEnergy;
            public Dictionary<int, TechState> TechOriginals = new Dictionary<int, TechState>();
            public Dictionary<int, bool> TechExisted = new Dictionary<int, bool>();
            public string[] Loadout;
            public Dictionary<string, int> GearBonuses;
            public Dictionary<int, int> Package;
            public int OrigXp, OrigLevel, OrigWheel, OrigAccepted;
            public int OrigMilestoneGranted, OrigTalentPoints, OrigTalentPending;
            public List<string> OrigRecent, OrigMilestoneKeys;
            public List<PendingLootItem> OrigPending;
            public System.Reflection.FieldInfo[] StateFields;
            public object[] StateValues;
            public List<int> KillIds = new List<int>();
            public int KillIndex;
            public long NextKillTick;
            public int SkillsActivated;
            public bool BulwarkActivated;
        }
        private bool _prototypeUpgradePanel;
        private bool _upgradePanelVisible;
        private bool _confirmReset;
        private Rect _upgradePanelRect = new Rect(42, 72, 650, 485);
        private Texture2D _upgradePanelBackground;
        private string _upgradePanelMessage = "Ready. Choose an action or press F9 to hide.";
        private bool _lootSelfTest;
        private bool _lootTestDone;
        private bool _lootPersistSeed;
        private bool _lootPersistVerify;
        private bool _lootPersistSeedDone;
        private bool _talentTechSpikeSeed;
        private bool _talentTechSpikeSeedDone;
        private int _talentTechSpikeGrantCount = 1;
        private long _lastTalentPointGrantRetryTick = -1;
        private long _lastPendingTalentItemRetryTick = -1;
        private bool _talentItemLevelSelfTest;
        private bool _talentItemLevelSelfTestDone;
        private bool _talentXpSelfTest;
        private bool _talentXpSelfTestDone;
        private bool _talentPendingSelfTest;
        private bool _talentPendingSelfTestDone;
        private bool _talentPendingAutoSelfTest;
        private bool _talentPendingAutoTestDone;
        private int _talentPendingAutoStage;
        private int _paOrigLevel, _paOrigPending, _paOrigInventory, _paOrigFiller, _paOrigSize;
        private long _paStartTick, _paWaitTick = -1;
        private bool _talentPendingPersistSeed, _talentPendingPersistVerify, _talentPendingPersistSeedDone, _talentPendingPersistVerifyDone;
        private int _tppVerifyOrigSize, _tppVerifyOrigInventory;
        private long _tppVerifyStartTick;
        private bool _tppVerifySpaceAdded;
        private bool _oldTechUiDiagnostic;
        private bool _oldTechUiInvokeTab1;
        private bool _oldTechUiForcePage;
        private bool _oldTechUiActionDone;
        private int _lastObservedTechTreePage = -1;
        private bool _lastObservedTechTreeActive;
        private bool _oldTechUiGeometryLogged;
        private bool _nativeTalentGateSelfTest;
        private bool _nativeTalentGateSelfTestDone;
        private bool _nativeTalentGateDifferentialSelfTest, _nativeTalentGateDifferentialDone;
        private bool _nativeTalentResearchSelfTest, _nativeTalentResearchStarted, _nativeTalentResearchDone;
        private TechState _nrOriginalState; private int[] _nrOriginalQueue; private int _nrOriginalCurrent, _nrOriginalInventory, _nrLoadedInventory, _nrOriginalLabPoints, _nrOriginalSize;
        private bool _nativeKeyResearchSelfTest, _nativeKeyResearchStarted, _nativeKeyResearchDone;
        private TechState _krTw04State, _krTw05State, _krKeyState;
        private int[] _krOriginalQueue; private int _krOriginalCurrent, _krOrigTalentInv, _krOrigVoucherInv, _krOrigSize, _krLoadedTalentInv, _krLoadedVoucherInv, _krVoucherId, _krTw04Id, _krTw05Id;
        private bool _nativeTalentEffectBridgeSelfTest, _nativeTalentEffectBridgeDone;
        private bool _qualityCap999SelfTest, _qualityCap999SelfTestDone;
        private bool _calibrationPrismResearchSelfTest, _calibrationPrismResearchSelfTestDone, _calibrationPrismResearchStarted;
        private TechState _cprOriginalTech; private int[] _cprOriginalQueue; private int _cprOriginalCurrent, _cprOrigVariantInv, _cprOrigSize, _cprLoadedInv, _cprVariantId, _cprTechId; private long _cprStartTick;
        private bool _cprOriginalCompleted, _cprAStageLockedBefore;
        private bool _voucherBRegistrationSelfTest, _voucherBRegistrationSelfTestDone;
        private bool _workshopCoreSelfTest, _workshopCoreSelfTestDone;
        private bool _alchemyWorkshopBuildingSelfTest, _alchemyWorkshopBuildingSelfTestDone;
        private int _awsPhase, _awsEntityId, _awsBeforeCount; private long _awsSpawnTick;
        private bool _alchemyWorkshopUiSelfTest, _alchemyWorkshopUiSelfTestDone;
        private int _awuPhase, _awuEntityId, _awuBeforeCount; private long _awuSpawnTick; private bool _awuOpened;
        private bool _awuTransferOk; private string _awuTransferDetail = "";
        private bool _awuLegacyOk; private string _awuLegacyDetail = "";
        private bool _awuKeysOk; private string _awuKeysDetail = "";
        private bool _workshopAutoStressSelfTest, _workshopAutoStressSelfTestDone;
        private int _wstPhase, _wstEntityId, _wstBeforeCount, _wstBaseCompleted, _wstBaseGranted, _wstResumeCompletions;
        private long _wstSpawnTick, _wstStageStartTick; private AlchemyWorkshopComponent _wstComp;
        private TechState _wstOrigTwk01, _wstOrigTw04; private int _wstTwk01Id, _wstTw04Id; private bool _wstTechSaved;
        private bool _wstOutageOk, _wstPowerOk, _wstTightOk, _wstSecondOk; private string _wstOutageDetail = "", _wstPowerDetail = "", _wstTightDetail = "", _wstSecondDetail = "";
        private int _wstSecondEntityId; private long _wstSecondStartTick, _wstSecondSpawnTick; private AlchemyWorkshopComponent _wstSecondComp;
        private bool _multiPlanetStressSelfTest, _multiPlanetStressSelfTestDone;
        private int _mpfPhase;
        private int _mpfLocalWsAId, _mpfLocalWsBId, _mpfLocalCalibId, _mpfRemoteWsAId, _mpfRemoteWsBId, _mpfRemoteCalibId;
        private int _mpfSrcBoxId, _mpfDstBoxId, _mpfSorterInId, _mpfSorterOutId, _mpfLocalTurbineId, _mpfLocalTowerId, _mpfRemoteTurbineId, _mpfRemoteTowerId;
        private int _mpfModuleItemId, _mpfDataItemId, _mpfSorterItemId, _mpfVariantId;
        private int _mpfTotalWorkshopsBefore, _mpfTotalStationsBefore;
        private PlanetFactory _mpfLocalFactory, _mpfRemoteFactory; private PlanetData _mpfRemotePlanet; private bool _mpfRemoteFactoryCreated; private string _mpfRemotePlanetName = "";
        private Vector3 _mpfLocalUp, _mpfLocalFwd, _mpfLocalRight; private float _mpfLocalRadius;
        private AlchemyWorkshopComponent _mpfLocalWsAComp, _mpfLocalWsBComp, _mpfRemoteWsAComp, _mpfRemoteWsBComp;
        private CalibrationStationComponent _mpfLocalCalibComp, _mpfRemoteCalibComp;
        private TechState _mpfOrigTwk01, _mpfOrigTwk04; private int _mpfTwk01Id, _mpfTwk04Id; private bool _mpfTechSaved;
        private long _mpfStartTick, _mpfArmTick, _mpfStageStartTick, _mpfLastProgressLogTick;
        private System.Diagnostics.Stopwatch _mpfWatch;
        private bool _mpfSawModuleInCal, _mpfSawDataInCal, _mpfSorterOutSpawned;
        private int _mpfGlobalWorkshops, _mpfGlobalFactories, _mpfLocalWsDone, _mpfRemoteWsDone, _mpfLocalCalibDone, _mpfRemoteCalibDone;
        private bool _mpfInserterInOk, _mpfInserterCalibOk, _mpfInserterOutOk, _mpfRemoteServeOk;
        private string _mpfDetail = "";
        private bool _alchemyWorkshopUiPreview, _alchemyWorkshopUiPreviewDone;
        private int _awpPhase, _awpEntityId, _awpCauldronEntityId, _awpKeyItemId, _awpKeyOrigCount = -1; private bool _awpKeyRestored, _awpPackageRestored, _awpLegacyRestored; private long _awpOpenTick;
        private Dictionary<int, int> _awpOrigPkg = new Dictionary<int, int>(); private PluginSaveState _awpLegacyState; private List<AlchemyStack> _awpOrigLegacyStacks;
        private int _awpTurbineEntityId; private bool _awpCalibrationSeeded, _awpVfxLogged;
        private bool _enableBuildingVfx;
        private int _lastPlanetId = -1;
        private bool _buildingVfxErrorLogged;
        private bool _workshopAutoSelfTest, _workshopAutoSelfTestDone;
        private int _awaPhase, _awaEntityId, _awaBeforeCount; private long _awaSpawnTick, _awaStartTick;
        private AlchemyWorkshopComponent _awaComp; private TechState _awaOrigTwk01, _awaOrigTw04; private int _awaTwk01Id, _awaTw04Id;
        private bool _awaTechSaved, _awaCaptureLockedThrew, _awaNativeArmLocked; private int _awaTwk01On, _awaTw04On, _awaExpectedQuality, _awaExpectedOutput; private List<string> _awaExpectedTraits;
        private bool _workshopPersistSeed, _workshopPersistVerify, _workshopPersistFinished;
        private bool _workshopPersistSeedStarted, _workshopPersistQuitRequested, _workshopPersistLoadTriggered, _workshopPersistVerifyChecked, _workshopPersistRestoredOk, _wPersistTechSaved;
        private int _workshopPersistEntityId, _workshopPersistSecondEntityId, _workshopPersistResumeCalls, _wPersistTwk01Id, _wPersistTw04Id, _wPersistTk03Id;
        private TechState _wPersistOrigTwk01, _wPersistOrigTw04, _wPersistOrigTk03;
        private long _workshopPersistEnableTick; private DateTime _workshopPersistDeadline; private string _workshopPersistRestoredDetail = "";
        private long _lastNativeTalentSnapshotRefreshTick = -1;
        private int _lastMechaStatRevision = -1;
        private bool _nativeWorkshopPolicyBridgeSelfTest, _nativeWorkshopPolicyBridgeDone;
        private bool _nativeAlchemyAllNodesSelfTest, _nativeAlchemyAllNodesDone;
        private bool _nativeCombatSnapshotGearSelfTest, _nativeCombatSnapshotGearDone;
        private bool _nativeCombatModifiersSnapshotSelfTest, _nativeCombatModifiersSnapshotDone;
        private bool _workshopLedgerPersistenceSelfTest, _workshopLedgerPersistenceDone;
        private bool _workshopLedgerDiskSeed, _workshopLedgerDiskSeedDone, _workshopLedgerDiskVerify, _workshopLedgerDiskVerifyDone;
        private bool _developLegacyStateRepair;
        private GameHistoryData _talentExperienceHistory;
        private int _lastObservedTalentTw04Level = -1;
        private int _lastObservedTalentPointCount = -1;
        private bool _lastObservedTalentTw04Unlocked;
        private int _lastObservedTalentLabPoints = -1;
        private int _lastObservedTalentCurrentTech = -1;
        private int _talentSpikeOriginalPackageSize = -1;
        private bool _progressionInitChecked;
        private static long _tickPostfixCalls;
        private static long _lastDrivenGameTick = -1;
        private static long _lastDrivenWorkshopTick = -1;

        /// <summary>Calibration station fallback driver: observed DSPCore active counters but no automatic callback on our component, so own the per-tick drive with time de-duplication.</summary>
        public static void AfterFactorySystemGameTick(FactorySystem __instance, long time, bool isActive)
        {
            _tickPostfixCalls++;
            if (__instance != null && __instance.factory != null)
            {
                CalibrationStationComponent.TickFactory(__instance.factory, time, isActive);
                AlchemyWorkshopComponent.TickFactory(__instance.factory, time, isActive);
            }
        }

        /// <summary>Opt-in developer end-to-end test; default false. Spawns a temporary entity in a test save and removes it after PASS/FAIL.</summary>
        private void OnGUI()
        {
            if (!_prototypeUpgradePanel || Host == null || AtelierIcarusPlugin.RuntimeTalentState == null) return;
            Event e = Event.current;
            if (e != null && e.type == EventType.KeyDown && e.keyCode == KeyCode.F9)
            {
                _upgradePanelVisible = !_upgradePanelVisible; _confirmReset = false;
                Logger.LogInfo("[Atelier-Icarus] [UpgradePanel] visible=" + _upgradePanelVisible);
                e.Use();
            }
            if (!_upgradePanelVisible) return;
            _upgradePanelRect = GUILayout.Window(GetInstanceID(), _upgradePanelRect, DrawUpgradePanel, string.Empty);
        }
        private void UpgradePanelAction(Func<string> action)
        {
            try { _upgradePanelMessage = action() ?? "no result"; Logger.LogInfo("[Atelier-Icarus] [UpgradePanel] " + _upgradePanelMessage); }
            catch (Exception ex) { _upgradePanelMessage = "error=" + ex.GetType().Name; Logger.LogError("[Atelier-Icarus] [UpgradePanel] " + ex); }
        }
        private void DrawUpgradePanel(int windowId)
        {
            try
            {
                if (_upgradePanelBackground == null) { _upgradePanelBackground = new Texture2D(1, 1, TextureFormat.RGBA32, false); _upgradePanelBackground.SetPixel(0, 0, new Color(0.055f, 0.075f, 0.105f, 1f)); _upgradePanelBackground.Apply(); }
                GUI.DrawTexture(new Rect(0, 0, _upgradePanelRect.width, _upgradePanelRect.height), _upgradePanelBackground, ScaleMode.StretchToFill);
                GUILayout.Label("ATELIER ICARUS  /  UPGRADE PROTOTYPE  [F9 hide]", GUILayout.Width(620));
                GUILayout.Space(4);
                GUILayout.Label(Host.UpgradePanelText(), GUILayout.MinWidth(620));
                GUILayout.Space(4);
                GUILayout.Label("Test actions - persist to AIC2 on save; NOT on the vanilla Tech > Upgrade page");
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Fire r06.c0 +1")) { UpgradePanelAction(() => Host.AllocateCombatNormal("combat.fire.r06.c0 1")); }
                if (GUILayout.Button("Survival r06.c0 +1")) { UpgradePanelAction(() => Host.AllocateCombatNormal("combat.survival.r06.c0 1")); }
                if (GUILayout.Button("Mobility r06.c0 +1")) { UpgradePanelAction(() => Host.AllocateCombatNormal("combat.mobility.r06.c0 1")); }
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Alchemy TW04 +1")) { UpgradePanelAction(() => Host.AllocateAlchemyNormal("TW04 1")); }
                if (GUILayout.Button("Alchemy TW05 +1")) { UpgradePanelAction(() => Host.AllocateAlchemyNormal("TW05 1")); }
                GUILayout.EndHorizontal();
                GUILayout.Space(4);
                GUILayout.Label("Key unlock attempts (real prerequisites + real voucher inventory; no free grants):");
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("TK01")) { UpgradePanelAction(() => Host.UnlockAlchemyKey("TK01")); }
                if (GUILayout.Button("TK02")) { UpgradePanelAction(() => Host.UnlockAlchemyKey("TK02")); }
                if (GUILayout.Button("TK03")) { UpgradePanelAction(() => Host.UnlockAlchemyKey("TK03")); }
                if (GUILayout.Button("TAK01")) { UpgradePanelAction(() => Host.UnlockAlchemyKey("TAK01")); }
                if (GUILayout.Button("TAK02")) { UpgradePanelAction(() => Host.UnlockAlchemyKey("TAK02")); }
                if (GUILayout.Button("TWK01")) { UpgradePanelAction(() => Host.UnlockAlchemyKey("TWK01")); }
                if (GUILayout.Button("TWK02")) { UpgradePanelAction(() => Host.UnlockAlchemyKey("TWK02")); }
                if (GUILayout.Button("Fire CK-4")) { UpgradePanelAction(() => Host.UnlockCombatKey("CK-fire-4-0")); }
                GUILayout.EndHorizontal();
                GUILayout.Space(4);
                if (!_confirmReset)
                {
                    if (GUILayout.Button("Reset ordinary talents...")) { _confirmReset = true; }
                }
                else
                {
                    GUILayout.Label("Confirm: refund all ordinary ranks, clear specializations; unlocked keys stay, vouchers are NOT returned.");
                    GUILayout.Label(Host.ResetPreviewText());
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("CONFIRM RESET ordinary points")) { _confirmReset = false; UpgradePanelAction(() => Host.ResetTalents(null)); }
                    if (GUILayout.Button("Cancel")) { _confirmReset = false; }
                    GUILayout.EndHorizontal();
                }
                GUILayout.Space(4);
                GUILayout.Label("Key unlock buttons are not in this prototype; use talent.unlock/talent.combat.unlock verification backend. No Mecha effect is written.");
                GUILayout.Space(4);
                GUILayout.Label("Last action: " + _upgradePanelMessage, GUILayout.MinWidth(620));
                if (GUILayout.Button("Close")) { _upgradePanelVisible = false; _confirmReset = false; }
            }
            catch (Exception ex) { GUILayout.Label("Panel error: " + ex.GetType().Name); Logger.LogError("[Atelier-Icarus] [UpgradePanel] " + ex); }
            GUI.DragWindow();
        }
        private void EnsureTalentExperienceEvents(bool saveCompatible)
        {
            GameHistoryData current = GameMain.isRunning ? GameMain.history : null;
            if (!saveCompatible || current == null || AtelierIcarusPlugin.RuntimeTalentState == null)
            {
                if (_talentExperienceHistory != null) { _talentExperienceHistory.onTechUnlocked -= OnNativeTechUnlockedForTalentXp; _talentExperienceHistory = null; }
                TalentExperienceRuntime.World = null; int ignored; while (TalentExperienceRuntime.Pending.TryDequeue(out ignored)) { }
                TalentExperienceRuntime.ClearKillFacts(); return;
            }
            if (_talentExperienceHistory != current)
            {
                if (_talentExperienceHistory != null) _talentExperienceHistory.onTechUnlocked -= OnNativeTechUnlockedForTalentXp;
                _talentExperienceHistory = current; _talentExperienceHistory.onTechUnlocked += OnNativeTechUnlockedForTalentXp;
                TalentExperienceRuntime.World = GameMain.data; int ignored2; while (TalentExperienceRuntime.Pending.TryDequeue(out ignored2)) { }
                TalentExperienceRuntime.ClearKillFacts();
                Logger.LogInfo("[Atelier-Icarus] [TalentExperience] EVENTS-ATTACHED research=100;kill=5;excludedOwnedTalentTechs=true;world=" + (GameMain.data == null ? -1 : GameMain.data.GetHashCode()));
            }
            int queued = TalentExperienceRuntime.DrainAmount();
            if (queued > 0 && GameMain.gameTick > 20)
            {
                var live = AtelierIcarusPlugin.RuntimeTalentState; int before = live.talentExperience, levelBefore = live.talentItemLevel;
                string r = Host.AddTalentExperienceAmount(queued);
                Logger.LogInfo("[Atelier-Icarus] [TalentExperience] DRAIN queuedAwards=" + queued + ";xp=" + before + "→" + live.talentExperience + ";itemLevel=" + levelBefore + "→" + live.talentItemLevel + ";result=" + r);
            }
        }
        private void OnNativeTechUnlockedForTalentXp(int techId, int level, bool unlockedDirect)
        {
            if (techId <= 0 || unlockedDirect) return;
            // Our owned techs (143 talents plus the two independent techs #9219 quality-cap and #9220 prism-research) consume own resources; exclude them so spending cannot farm XP back.
            if (AtelierTalentTechRegistration.IsOwnedTechId(techId)) return;
            TalentExperienceRuntime.Pending.Enqueue(TalentExperienceLedger.ResearchExperience);
        }
        private void Update()
        {
            if (GameMain.isRunning && GameMain.history != null && AtelierTalentTechRegistration.AllRuntimeResolved) AtelierSaveCompatibility.Audit(GameMain.history);
            bool saveCompatible = AtelierSaveCompatibility.IsCompatible;
            EnsureTalentExperienceEvents(saveCompatible);
            UpdateCombatSkillHotkeys();
            if (saveCompatible && GameMain.history != null) AtelierTalentTechRegistration.SyncIndependentTechCompletions(GameMain.history);
            if (saveCompatible)
            {
                AtelierWorkshopUi.EnsureInspectHook();
                CalibrationStationUi.EnsureInspectHook();
                if (GameMain.isRunning && !DSPGame.IsMenuDemo)
                {
                    try { DarkFogLootBridge.Update(); }
                    catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [DarkFogLoot] update failed " + ex); }
                    try { TalentMilestoneTracker.Update(); }
                    catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [TalentMilestone] update failed " + ex); }
                }
            }
            if (!_progressionInitChecked && GameMain.isRunning && GameMain.gameTick > 20 && GameMain.localPlanet != null && GameMain.localPlanet.factoryLoaded && AtelierIcarusPlugin.RuntimeTalentState != null && Host != null && saveCompatible)
            {
                _progressionInitChecked = true;
                try { bool changed = Host.EnsureProgressionInitialized(); if (!changed) Logger.LogInfo("[Atelier-Icarus] [ProgressionInit] already initialized=true points=" + AtelierIcarusPlugin.RuntimeTalentState.talentPoints + " level=" + AtelierIcarusPlugin.RuntimeTalentState.mechaLevel + "; no regrant"); }
                catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [ProgressionInit] FAILED " + ex); }
            }
            if ((_persistSeed || _persistVerify) && !_persistFinished) { try { PersistHarnessUpdate(); } catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [Persist] EXCEPTION " + ex); _persistFinished = true; } }
            if ((_workshopPersistSeed || _workshopPersistVerify) && !_workshopPersistFinished) { try { WorkshopPersistHarnessUpdate(); } catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [WorkshopPersist] EXCEPTION " + ex); RestoreWorkshopPersistNativeState(); _workshopPersistFinished = true; } }
            // DSPCore 0.2.0 only hooks the serial FactorySystem.GameTick; this save uses the parallel dispatch path.
            // Drive attached calibration components once per real simulation gameTick from our main-thread Update instead.
            bool holdForPersistCapture = _persistVerify && !_persistVerifyChecked;
            if (!holdForPersistCapture && CalibrationStationComponent.RegisteredStationCount > 0 && GameMain.isRunning && GameMain.data != null && GameMain.data.factories != null && GameMain.data.factoryCount > 0)
            {
                long simTick = GameMain.gameTick;
                if (_lastDrivenGameTick < 0) _lastDrivenGameTick = simTick - 1;
                long delta = simTick - _lastDrivenGameTick;
                if (delta > 0 && delta <= 600)
                {
                    // A render frame may span several simulation ticks. Drive each omitted tick exactly once for every loaded factory
                    // (not just the local planet): remote factories created in memory are ticked by GameLogic too.
                    for (long t = _lastDrivenGameTick + 1; t <= simTick; t++)
                    {
                        int factoryCount = Math.Min(GameMain.data.factoryCount, GameMain.data.factories.Length);
                        for (int fi = 0; fi < factoryCount; fi++)
                        {
                            PlanetFactory f = GameMain.data.factories[fi];
                            if (f == null) continue;
                            CalibrationStationComponent.TickFactory(f, t, true);
                        }
                    }
                    _lastDrivenGameTick = simTick;
                }
                else if (delta > 600)
                {
                    // Long hitch/world swap: do not fast-forward minutes of processing; resume from the current tick.
                    _lastDrivenGameTick = simTick - 1;
                }
            }
            if (!holdForPersistCapture && AlchemyWorkshopComponent.RegisteredWorkshopCount > 0 && GameMain.isRunning && GameMain.data != null && GameMain.data.factories != null && GameMain.data.factoryCount > 0)
            {
                long simTickW = GameMain.gameTick;
                if (_lastDrivenWorkshopTick < 0) _lastDrivenWorkshopTick = simTickW - 1;
                long deltaW = simTickW - _lastDrivenWorkshopTick;
                if (deltaW > 0 && deltaW <= 600)
                {
                    for (long t = _lastDrivenWorkshopTick + 1; t <= simTickW; t++)
                    {
                        int factoryCountW = Math.Min(GameMain.data.factoryCount, GameMain.data.factories.Length);
                        for (int fi = 0; fi < factoryCountW; fi++)
                        {
                            PlanetFactory f = GameMain.data.factories[fi];
                            if (f == null) continue;
                            AlchemyWorkshopComponent.TickFactory(f, t, true);
                        }
                    }
                    _lastDrivenWorkshopTick = simTickW;
                }
                else if (deltaW > 600) _lastDrivenWorkshopTick = simTickW - 1;
            }
            // 3D building VFX run after the custom component tick drivers so working/power state is current this frame.
            int vfxPlanetId = GameMain.isRunning && GameMain.localPlanet != null ? GameMain.localPlanet.id : -1;
            if (vfxPlanetId != _lastPlanetId)
            {
                _lastPlanetId = vfxPlanetId;
                try { AtelierBuildingVfxManager.ClearAll(); }
                catch (Exception ex) { LogBuildingVfxErrorOnce("planet-change clear failed " + ex); }
            }
            try
            {
                if (!GameMain.isRunning) AtelierBuildingVfxManager.ClearAll();
                AtelierBuildingVfxManager.Update(_enableBuildingVfx, Logger);
            }
            catch (Exception ex) { LogBuildingVfxErrorOnce("update failed " + ex); }
            if (_legendSelfTest && !_legendFinished)
            {
                try { LegendSelfTestUpdate(); }
                catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [LegendSelfTest] EXCEPTION " + ex); _legendFinished = true; }
            }
            if (_matrixSelfTest && !_matrixFinished)
            {
                try { MatrixSelfTestUpdate(); }
                catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [TierMatrix] EXCEPTION " + ex); _matrixFinished = true; }
            }
            if (_fullOutputSelfTest && !_fullOutputFinished)
            {
                try { FullOutputSelfTestUpdate(); }
                catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [FullOutput] EXCEPTION " + ex); _fullOutputFinished = true; }
            }
            if (_talentBackendSelfTest && !_talentBackendTestDone)
            {
                try { TalentBackendSelfTestUpdate(); }
                catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [TalentBackendTest] EXCEPTION " + ex); _talentBackendTestDone = true; }
            }
            if (_talentLevelSelfTest && !_talentLevelTestDone)
            {
                try { TalentLevelEventSelfTestUpdate(); }
                catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [TalentLevelTest] EXCEPTION " + ex); _talentLevelTestDone = true; }
            }
            if (_talentMilestoneSelfTest && !_talentMilestoneTestDone)
            {
                try { TalentMilestoneBackendSelfTestUpdate(); }
                catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [TalentMilestoneTest] EXCEPTION " + ex); _talentMilestoneTestDone = true; }
            }
            if (_equipmentSelfTest && !_equipmentTestDone && GameMain.isRunning && GameMain.gameTick > 20)
            {
                try { EquipmentBackendSelfTestUpdate(); }
                catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [EquipmentBackendTest] EXCEPTION " + ex); _equipmentTestDone = true; }
            }
            if (GameMain.isRunning && GameMain.gameTick > 20 && GameMain.history != null && GameMain.history.techStates != null && GameMain.mainPlayer != null && AtelierTalentTechRegistration.AllRuntimeResolved)
            {
                if (!saveCompatible && _developLegacyStateRepair)
                {
                    NativeTalentStateRepair.EnsureMissing(GameMain.history); saveCompatible = AtelierSaveCompatibility.Audit(GameMain.history);
                }
                if (saveCompatible && (_lastNativeTalentSnapshotRefreshTick < 0 || GameMain.gameTick - _lastNativeTalentSnapshotRefreshTick >= 30))
                {
                    _lastNativeTalentSnapshotRefreshTick = GameMain.gameTick;
                    AtelierNativeTalentSnapshot.Refresh(GameMain.history);
                }
                if (saveCompatible && GameMain.mainPlayer != null && GameMain.mainPlayer.mecha != null
                    && AtelierNativeTalentSnapshot.Revision > 0
                    && AtelierNativeTalentSnapshot.Revision != _lastMechaStatRevision)
                {
                    _lastMechaStatRevision = AtelierNativeTalentSnapshot.Revision;
                    try { MechaStatBridge.Recompute(GameMain.mainPlayer.mecha); }
                    catch (Exception statEx) { Logger.LogError("[Atelier-Icarus] [MechaStatBridge] recompute failed " + statEx); }
                }
            }
            ObserveTalentTechSpike();
            if (_talentTechSpikeSeed && !_talentTechSpikeSeedDone && (!_persistVerify || _persistReloadLogged) && GameMain.isRunning && GameMain.gameTick > 3600 && GameMain.history != null && GameMain.mainPlayer != null && GameMain.mainPlayer.package != null && AtelierTalentTechRegistration.TalentPointRuntimeId > 0)
            {
                try { TalentTechSpikeSeedUpdate(); }
                catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [TalentTechSpike] SEED-EXCEPTION " + ex); _talentTechSpikeSeedDone = true; }
            }
            if (saveCompatible && GameMain.isRunning && GameMain.gameTick > 1800 && AtelierIcarusPlugin.RuntimeTalentState != null && AtelierIcarusPlugin.RuntimeTalentState.progressionInitialized && !AtelierIcarusPlugin.RuntimeTalentState.talentPointItemInitialized && AtelierTalentTechRegistration.TalentPointRuntimeId > 0 && GameMain.mainPlayer != null && GameMain.mainPlayer.package != null)
                EnsureInitialTalentPointItemGrant();
            if (saveCompatible && GameMain.isRunning && !_talentPendingPersistSeed && !(_talentPendingPersistVerify && !_tppVerifySpaceAdded) && GameMain.gameTick > 1800 && AtelierIcarusPlugin.RuntimeTalentState != null && AtelierIcarusPlugin.RuntimeTalentState.talentPointItemsPending > 0 && GameMain.mainPlayer != null && GameMain.mainPlayer.package != null)
            {
                long t = GameMain.gameTick; if (_lastPendingTalentItemRetryTick < 0 || t - _lastPendingTalentItemRetryTick >= 60) { _lastPendingTalentItemRetryTick = t; Host.RetryPendingTalentItems(); }
            }
            if (_talentItemLevelSelfTest && !_talentItemLevelSelfTestDone && GameMain.isRunning && GameMain.gameTick > 3600 && GameMain.mainPlayer != null && GameMain.mainPlayer.package != null && AtelierIcarusPlugin.RuntimeTalentState != null && AtelierTalentTechRegistration.TalentPointRuntimeId > 0)
            {
                try { TalentItemLevelSelfTestUpdate(); } catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [TalentItemLevelTest] EXCEPTION " + ex); _talentItemLevelSelfTestDone = true; }
            }
            if (_talentXpSelfTest && !_talentXpSelfTestDone && saveCompatible && GameMain.isRunning && GameMain.gameTick > 3600 && UnityEngine.Time.realtimeSinceStartup > 140f && GameMain.mainPlayer != null && GameMain.mainPlayer.package != null && AtelierIcarusPlugin.RuntimeTalentState != null && AtelierTalentTechRegistration.TalentPointRuntimeId > 0 && AtelierIcarusPlugin.RuntimeTalentState.progressionInitialized)
            {
                try { TalentExperienceSelfTestUpdate(); } catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [TalentExperienceTest] EXCEPTION " + ex); _talentXpSelfTestDone = true; }
            }
            if (_talentPendingSelfTest && !_talentPendingSelfTestDone && GameMain.isRunning && GameMain.gameTick > 3600 && GameMain.mainPlayer != null && GameMain.mainPlayer.package != null && AtelierIcarusPlugin.RuntimeTalentState != null && AtelierTalentTechRegistration.TalentPointRuntimeId > 0 && CalibrationRuntimeConfig.Resolved)
            {
                try { TalentPendingSelfTestUpdate(); } catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [TalentPendingTest] EXCEPTION " + ex); _talentPendingSelfTestDone = true; }
            }
            if (_talentPendingAutoSelfTest && !_talentPendingAutoTestDone && GameMain.isRunning && GameMain.gameTick > 3600 && GameMain.mainPlayer != null && GameMain.mainPlayer.package != null && AtelierIcarusPlugin.RuntimeTalentState != null && AtelierTalentTechRegistration.TalentPointRuntimeId > 0 && CalibrationRuntimeConfig.Resolved)
            {
                try { TalentPendingAutoUpdate(); } catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [TalentPendingAutoTest] EXCEPTION " + ex); _talentPendingAutoTestDone = true; Logger.LogInfo("[Atelier-Icarus] [TalentPendingAutoTest] FAIL exception; manual cleanup may be incomplete"); }
            }
            if (_talentPendingPersistSeed && !_talentPendingPersistSeedDone && GameMain.isRunning && GameMain.gameTick > 3600 && UnityEngine.Time.realtimeSinceStartup > 140f && GameMain.mainPlayer != null && GameMain.mainPlayer.package != null && AtelierIcarusPlugin.RuntimeTalentState != null && AtelierTalentTechRegistration.TalentPointRuntimeId > 0 && CalibrationRuntimeConfig.Resolved)
            {
                try { TalentPendingPersistSeedUpdate(); } catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [TalentPendingPersist] SEED-EXCEPTION " + ex); _talentPendingPersistSeedDone = true; }
            }
            if (_talentPendingPersistVerify && !_talentPendingPersistVerifyDone && _persistReloadLogged && GameMain.isRunning && GameMain.mainPlayer != null && GameMain.mainPlayer.package != null && AtelierIcarusPlugin.RuntimeTalentState != null && AtelierTalentTechRegistration.TalentPointRuntimeId > 0)
            {
                try { TalentPendingPersistVerifyUpdate(); } catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [TalentPendingPersist] VERIFY-EXCEPTION " + ex); _talentPendingPersistVerifyDone = true; }
            }
            if (_nativeTalentGateSelfTest && !_nativeTalentGateSelfTestDone && GameMain.isRunning && GameMain.gameTick > 3600 && GameMain.history != null && AtelierTalentTechRegistration.AllRuntimeResolved && CalibrationRuntimeConfig.Resolved && !_persistVerify)
            {
                try { NativeTalentGateSelfTestUpdate(); _nativeTalentGateSelfTestDone = true; } catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [NativeTalentGateTest] EXCEPTION " + ex); _nativeTalentGateSelfTestDone = true; }
            }
            if (_qualityCap999SelfTest && !_qualityCap999SelfTestDone && GameMain.isRunning && GameMain.gameTick > 3600 && UnityEngine.Time.realtimeSinceStartup > 140f && GameMain.history != null && AtelierTalentTechRegistration.AllRuntimeResolved && CalibrationRuntimeConfig.Resolved && !_persistVerify)
            {
                try { QualityCap999TechSelfTestUpdate(); }
                catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [QualityCap999Test] EXCEPTION " + ex); _qualityCap999SelfTestDone = true; }
            }
            if (_calibrationPrismResearchSelfTest && !_calibrationPrismResearchSelfTestDone && GameMain.isRunning && GameMain.gameTick > 3600 && UnityEngine.Time.realtimeSinceStartup > 140f && GameMain.history != null && AtelierTalentTechRegistration.AllRuntimeResolved && CalibrationRuntimeConfig.Resolved && !_persistVerify && AtelierSaveCompatibility.IsCompatible && GameMain.mainPlayer != null && GameMain.mainPlayer.package != null)
            {
                try { CalibrationPrismResearchSelfTestUpdate(); }
                catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [CalibrationPrismResearchTest] EXCEPTION " + ex); _calibrationPrismResearchSelfTestDone = true; }
            }
            if (_voucherBRegistrationSelfTest && !_voucherBRegistrationSelfTestDone && GameMain.isRunning && GameMain.gameTick > 3600 && UnityEngine.Time.realtimeSinceStartup > 140f && GameMain.history != null && GameMain.mainPlayer != null && GameMain.mainPlayer.package != null && AtelierTalentTechRegistration.AllRuntimeResolved && CalibrationRuntimeConfig.Resolved && !_persistVerify && AtelierSaveCompatibility.IsCompatible)
            {
                try { VoucherBRegistrationSelfTestUpdate(); }
                catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [VoucherBRegistrationTest] EXCEPTION " + ex); _voucherBRegistrationSelfTestDone = true; }
            }
            if (_workshopCoreSelfTest && !_workshopCoreSelfTestDone && GameMain.isRunning && GameMain.gameTick > 3600 && UnityEngine.Time.realtimeSinceStartup > 140f && GameMain.history != null && AtelierTalentTechRegistration.AllRuntimeResolved && CalibrationRuntimeConfig.Resolved && !_persistVerify && AtelierSaveCompatibility.IsCompatible && AtelierIcarusPlugin.RuntimeTalentState != null)
            {
                try { WorkshopCoreSelfTestUpdate(); }
                catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [WorkshopCoreTest] EXCEPTION " + ex); _workshopCoreSelfTestDone = true; }
            }
            if (_workshopAutoSelfTest && !_workshopAutoSelfTestDone && GameMain.isRunning && GameMain.gameTick > 3600 && UnityEngine.Time.realtimeSinceStartup > 140f && GameMain.localPlanet != null && GameMain.localPlanet.factoryLoaded && GameMain.localPlanet.factory != null && GameMain.history != null && GameMain.mainPlayer != null && AtelierTalentTechRegistration.AllRuntimeResolved && CalibrationRuntimeConfig.Resolved && !_persistVerify && AtelierSaveCompatibility.IsCompatible && AtelierAlchemyWorkshopRegistration.BuildingItemId > 0)
            {
                try { WorkshopAutoSelfTestUpdate(); }
                catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [AlchemyWorkshopAutoTest] EXCEPTION " + ex); RestoreWorkshopAutoNativeState(); CleanupWorkshopAutoSelfTestEntity(); _workshopAutoSelfTestDone = true; }
            }            if (_workshopAutoStressSelfTest && !_workshopAutoStressSelfTestDone && GameMain.isRunning && GameMain.gameTick > 3600 && UnityEngine.Time.realtimeSinceStartup > 140f && GameMain.localPlanet != null && GameMain.localPlanet.factoryLoaded && GameMain.localPlanet.factory != null && GameMain.history != null && GameMain.mainPlayer != null && AtelierTalentTechRegistration.AllRuntimeResolved && CalibrationRuntimeConfig.Resolved && !_persistVerify && AtelierSaveCompatibility.IsCompatible && AtelierAlchemyWorkshopRegistration.BuildingItemId > 0)
            {
                try { WorkshopAutoStressSelfTestUpdate(); }
                catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [AlchemyWorkshopStressTest] EXCEPTION " + ex); RestoreWorkshopStressNativeState(); CleanupWorkshopStressSelfTestEntity(); _workshopAutoStressSelfTestDone = true; }
            }
            if (_multiPlanetStressSelfTest && !_multiPlanetStressSelfTestDone && GameMain.isRunning && GameMain.gameTick > 3600 && UnityEngine.Time.realtimeSinceStartup > 140f && GameMain.localPlanet != null && GameMain.localPlanet.factoryLoaded && GameMain.localPlanet.factory != null && GameMain.data != null && GameMain.history != null && GameMain.mainPlayer != null && AtelierTalentTechRegistration.AllRuntimeResolved && CalibrationRuntimeConfig.Resolved && !_persistVerify && AtelierSaveCompatibility.IsCompatible && AtelierAlchemyWorkshopRegistration.BuildingItemId > 0)
            {
                try { MultiPlanetStressSelfTestUpdate(); }
                catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [MultiPlanetStressTest] EXCEPTION " + ex); try { FinishMultiPlanetStressCleanupAndLog(false, "exception=" + ex.GetType().Name); } catch { _multiPlanetStressSelfTestDone = true; } }
            }
            if (_alchemyWorkshopBuildingSelfTest && !_alchemyWorkshopBuildingSelfTestDone && GameMain.isRunning && GameMain.gameTick > 3600 && UnityEngine.Time.realtimeSinceStartup > 140f && GameMain.localPlanet != null && GameMain.localPlanet.factoryLoaded && GameMain.localPlanet.factory != null && GameMain.history != null && GameMain.mainPlayer != null && AtelierTalentTechRegistration.AllRuntimeResolved && CalibrationRuntimeConfig.Resolved && !_persistVerify && AtelierSaveCompatibility.IsCompatible && AtelierAlchemyWorkshopRegistration.BuildingItemId > 0)
            {
                try { AlchemyWorkshopBuildingSelfTestUpdate(); }
                catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [AlchemyWorkshopBuildingTest] EXCEPTION " + ex); CleanupAlchemyWorkshopSelfTestEntity(); _alchemyWorkshopBuildingSelfTestDone = true; }
            }
            if (_alchemyWorkshopUiSelfTest && !_alchemyWorkshopUiSelfTestDone && GameMain.isRunning && GameMain.gameTick > 3600 && UnityEngine.Time.realtimeSinceStartup > 140f && GameMain.localPlanet != null && GameMain.localPlanet.factoryLoaded && GameMain.localPlanet.factory != null && GameMain.history != null && GameMain.mainPlayer != null && AtelierTalentTechRegistration.AllRuntimeResolved && CalibrationRuntimeConfig.Resolved && !_persistVerify && AtelierSaveCompatibility.IsCompatible && AtelierAlchemyWorkshopRegistration.BuildingItemId > 0)
            {
                try { AlchemyWorkshopUiSelfTestUpdate(); }
                catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [AlchemyWorkshopUiTest] EXCEPTION " + ex); AtelierWorkshopUi.CloseWindow(); CleanupAlchemyWorkshopUiSelfTestEntity(); _alchemyWorkshopUiSelfTestDone = true; }
            }
            if (_alchemyWorkshopUiPreview && !_alchemyWorkshopUiPreviewDone && GameMain.isRunning && GameMain.gameTick > 180 && GameMain.localPlanet != null && GameMain.localPlanet.factoryLoaded && GameMain.localPlanet.factory != null && GameMain.mainPlayer != null && !_persistVerify && AtelierSaveCompatibility.IsCompatible && AtelierAlchemyWorkshopRegistration.BuildingItemId > 0)
            {
                try { AlchemyWorkshopUiPreviewUpdate(); }
                catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [AlchemyWorkshopUiPreview] EXCEPTION " + ex); AtelierWorkshopUi.CloseWindow(); CleanupAlchemyWorkshopUiPreviewEntity(); _alchemyWorkshopUiPreviewDone = true; }
            }
            if (_nativeTalentGateDifferentialSelfTest && !_nativeTalentGateDifferentialDone && GameMain.isRunning && GameMain.gameTick > 3600 && UnityEngine.Time.realtimeSinceStartup > 140f && GameMain.localPlanet != null && GameMain.localPlanet.factoryLoaded && GameMain.history != null && AtelierTalentTechRegistration.AllRuntimeResolved && CalibrationRuntimeConfig.Resolved && !_persistVerify)
            {
                try { NativeTalentGateDifferentialUpdate(); } catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [NativeTalentGateDiff] EXCEPTION " + ex); } finally { NativeTalentGatePatch.DebugBypassGate = false; _nativeTalentGateDifferentialDone = true; }
            }
            if (_nativeTalentResearchSelfTest && !_nativeTalentResearchDone && GameMain.isRunning && GameMain.gameTick > 3600 && UnityEngine.Time.realtimeSinceStartup > 140f && GameMain.localPlanet != null && GameMain.localPlanet.factoryLoaded && GameMain.history != null && GameMain.mainPlayer != null && GameMain.mainPlayer.package != null && AtelierTalentTechRegistration.AllRuntimeResolved && CalibrationRuntimeConfig.Resolved && !_persistVerify)
            {
                try { NativeTalentResearchSelfTestUpdate(); } catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [NativeTalentResearchTest] EXCEPTION " + ex); _nativeTalentResearchDone = true; }
            }
            if (_nativeKeyResearchSelfTest && !_nativeKeyResearchDone && GameMain.isRunning && GameMain.gameTick > 3600 && UnityEngine.Time.realtimeSinceStartup > 140f && GameMain.localPlanet != null && GameMain.localPlanet.factoryLoaded && GameMain.history != null && GameMain.mainPlayer != null && GameMain.mainPlayer.package != null && AtelierTalentTechRegistration.AllRuntimeResolved && CalibrationRuntimeConfig.Resolved && !_persistVerify)
            {
                try { NativeKeyResearchSelfTestUpdate(); } catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [NativeKeyResearchTest] EXCEPTION " + ex + "; restoring snapshots in finally attempted next"); }
            }
            if (_nativeTalentEffectBridgeSelfTest && !_nativeTalentEffectBridgeDone && GameMain.isRunning && GameMain.gameTick > 3600 && UnityEngine.Time.realtimeSinceStartup > 140f && GameMain.history != null && AtelierTalentTechRegistration.AllRuntimeResolved && CalibrationRuntimeConfig.Resolved && !_persistVerify)
            {
                try { NativeTalentEffectBridgeUpdate(); } catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [NativeTalentEffectBridge] EXCEPTION " + ex); _nativeTalentEffectBridgeDone = true; }
            }
            if (_nativeWorkshopPolicyBridgeSelfTest && !_nativeWorkshopPolicyBridgeDone && GameMain.isRunning && GameMain.gameTick > 3600 && UnityEngine.Time.realtimeSinceStartup > 140f && GameMain.localPlanet != null && GameMain.localPlanet.factoryLoaded && GameMain.history != null && AtelierTalentTechRegistration.AllRuntimeResolved && CalibrationRuntimeConfig.Resolved && !_persistVerify)
            {
                try { NativeWorkshopPolicyBridgeUpdate(); } catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [NativeWorkshopPolicyBridge] EXCEPTION " + ex); _nativeWorkshopPolicyBridgeDone = true; }
            }
            if (_nativeAlchemyAllNodesSelfTest && !_nativeAlchemyAllNodesDone && GameMain.isRunning && GameMain.gameTick > 3600 && UnityEngine.Time.realtimeSinceStartup > 140f && GameMain.localPlanet != null && GameMain.localPlanet.factoryLoaded && GameMain.history != null && AtelierTalentTechRegistration.AllRuntimeResolved && CalibrationRuntimeConfig.Resolved && !_persistVerify)
            {
                try { NativeAlchemyAllNodesSelfTestUpdate(); } catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [NativeAlchemySnapshotAll] EXCEPTION " + ex); _nativeAlchemyAllNodesDone = true; }
            }
            if (_nativeCombatSnapshotGearSelfTest && !_nativeCombatSnapshotGearDone && GameMain.isRunning && GameMain.gameTick > 3600 && UnityEngine.Time.realtimeSinceStartup > 140f && GameMain.localPlanet != null && GameMain.localPlanet.factoryLoaded && GameMain.history != null && AtelierTalentTechRegistration.AllRuntimeResolved && CalibrationRuntimeConfig.Resolved && !_persistVerify)
            {
                try { NativeCombatSnapshotGearUpdate(); } catch (Exception ex) { _nativeCombatSnapshotGearDone = true; Logger.LogError("[Atelier-Icarus] [NativeCombatSnapshotGear] EXCEPTION " + ex); }
            }
            if (_nativeCombatModifiersSnapshotSelfTest && !_nativeCombatModifiersSnapshotDone && GameMain.isRunning && GameMain.gameTick > 3600 && UnityEngine.Time.realtimeSinceStartup > 140f && GameMain.localPlanet != null && GameMain.localPlanet.factoryLoaded && GameMain.history != null && AtelierTalentTechRegistration.AllRuntimeResolved && CalibrationRuntimeConfig.Resolved && !_persistVerify)
            {
                try { NativeCombatModifiersSnapshotUpdate(); } catch (Exception ex) { _nativeCombatModifiersSnapshotDone = true; Logger.LogError("[Atelier-Icarus] [NativeCombatModifiersSnapshot] EXCEPTION " + ex); }
            }
            if (_workshopLedgerPersistenceSelfTest && !_workshopLedgerPersistenceDone && GameMain.isRunning && GameMain.gameTick > 3600 && AtelierIcarusPlugin.RuntimeTalentState != null && AtelierTalentTechRegistration.AllRuntimeResolved && CalibrationRuntimeConfig.Resolved && !_persistVerify)
            {
                try { WorkshopLedgerPersistenceUpdate(); } catch (Exception ex) { _workshopLedgerPersistenceDone = true; Logger.LogError("[Atelier-Icarus] [WorkshopLedgerPersist] EXCEPTION " + ex); }
            }
            if (_workshopLedgerDiskSeed && !_workshopLedgerDiskSeedDone && GameMain.isRunning && UnityEngine.Time.realtimeSinceStartup > 140f && GameMain.localPlanet != null && GameMain.localPlanet.factoryLoaded && AtelierIcarusPlugin.RuntimeTalentState != null && AtelierTalentTechRegistration.AllRuntimeResolved && CalibrationRuntimeConfig.Resolved && !_persistVerify)
            {
                _workshopLedgerDiskSeedDone = true; var s = AtelierIcarusPlugin.RuntimeTalentState; s.workshopBatchProgress = new Dictionary<string, int>(StringComparer.Ordinal) { ["entity:1001"] = 2, ["entity:1002"] = 9 };
                Logger.LogInfo("[Atelier-Icarus] [WorkshopLedgerDisk] SEED-READY entries=[entity:1001=2,entity:1002=9]; awaiting graceful down to persist AIC2 tail");
            }
            if (_workshopLedgerDiskVerify && !_workshopLedgerDiskVerifyDone && _persistReloadLogged && GameMain.isRunning && AtelierIcarusPlugin.RuntimeTalentState != null && AtelierTalentTechRegistration.AllRuntimeResolved)
            {
                _workshopLedgerDiskVerifyDone = true; var s = AtelierIcarusPlugin.RuntimeTalentState; var d = s.workshopBatchProgress ?? new Dictionary<string, int>();
                bool readOk = d.Count == 2 && d.ContainsKey("entity:1001") && d["entity:1001"] == 2 && d.ContainsKey("entity:1002") && d["entity:1002"] == 9;
                var ledger = WorkshopBatchLedger.FromSnapshot(d); var r = ledger.OnAutomaticCompletion("entity:1002", 1, () => true);
                bool pass = readOk && r.GrantedExtraOutputs == 1 && r.Progress == 0 && ledger.ExportSnapshot()["entity:1001"] == 2;
                Logger.LogInfo("[Atelier-Icarus] [WorkshopLedgerDisk] " + (pass ? "PASS" : "FAIL") + " restoredFromLastExit=true;entries=" + string.Join(",", d.OrderBy(k => k.Key).Select(k => k.Key + "=" + k.Value)) + ";fromSnapshotAuto1002rank1=granted1,remainder0;other1001=2;cleanupBaseline=true;realBuilding=false");
                s.workshopBatchProgress = new Dictionary<string, int>(StringComparer.Ordinal); Logger.LogInfo("[Atelier-Icarus] [WorkshopLedgerDisk] CLEANUP baselineProgressCount=" + s.workshopBatchProgress.Count + " awaiting graceful down to save clean baseline");
            }
            if ((_oldTechUiDiagnostic || _oldTechUiInvokeTab1 || _oldTechUiForcePage) && GameMain.isRunning && GameMain.gameTick > 120 && UIRoot.instance != null && UIRoot.instance.uiGame != null && UIRoot.instance.uiGame.techTree != null)
            {
                try { OldTechUiDiagnosticUpdate(UIRoot.instance.uiGame.techTree); } catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [OldTechUiDiag] EXCEPTION " + ex); _oldTechUiActionDone = true; }
            }
            if (_equipmentPersistSeed && !_equipmentPersistSeedDone && GameMain.isRunning && GameMain.gameTick > 20 && GameMain.localPlanet != null && GameMain.localPlanet.factoryLoaded && AtelierIcarusPlugin.RuntimeTalentState != null)
            {
                try { EquipmentPersistSeedUpdate(); }
                catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [EquipPersist] SEED-EXCEPTION " + ex); _equipmentPersistSeedDone = true; }
            }
            if (_combatTalentSelfTest && !_combatTalentTestDone && GameMain.isRunning && GameMain.gameTick > 20 && GameMain.mainPlayer != null && GameMain.mainPlayer.package != null && CalibrationRuntimeConfig.Resolved)
            {
                try { CombatTalentBackendSelfTestUpdate(); }
                catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [CombatTalentTest] EXCEPTION " + ex); _combatTalentTestDone = true; }
            }
            if (_combatKeySelfTest && !_combatKeyTestDone && GameMain.isRunning && GameMain.gameTick > 20 && GameMain.mainPlayer != null && GameMain.mainPlayer.mecha != null && GameMain.history != null && AtelierTalentTechRegistration.AllRuntimeResolved && AtelierSaveCompatibility.IsCompatible)
            {
                try { CombatKeySelfTestUpdate(); }
                catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [CombatKeyTest] EXCEPTION " + ex); _combatKeyTestDone = true; }
            }
            if (_darkFogCombatLiveSelfTest && !_darkFogCombatLiveTestDone && GameMain.isRunning && GameMain.gameTick > 20 && GameMain.mainPlayer != null && GameMain.mainPlayer.mecha != null && GameMain.mainPlayer.package != null && GameMain.history != null && AtelierTalentTechRegistration.AllRuntimeResolved && CalibrationRuntimeConfig.Resolved && AtelierRuntimeItemMap.ItemIds.Count > 0 && AtelierSaveCompatibility.IsCompatible)
            {
                try { DarkFogCombatLiveSelfTestUpdate(); }
                catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [DarkFogCombatTest] EXCEPTION " + ex); _darkFogCombatLiveTestDone = true; }
            }
            if (_realDarkFogCombatSelfTest && !_realDarkFogCombatTestDone && GameMain.isRunning && GameMain.gameTick > 3600 && UnityEngine.Time.realtimeSinceStartup > 140f && GameMain.localPlanet != null && GameMain.localPlanet.factoryLoaded && GameMain.localPlanet.factory != null && GameMain.mainPlayer != null && GameMain.mainPlayer.mecha != null && GameMain.mainPlayer.package != null && GameMain.history != null && AtelierTalentTechRegistration.AllRuntimeResolved && CalibrationRuntimeConfig.Resolved && !_persistVerify && AtelierSaveCompatibility.IsCompatible && AtelierIcarusPlugin.RuntimeTalentState != null && Host != null)
            {
                try { RealDarkFogCombatSelfTestUpdate(); }
                catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [RealDarkFogCombatTest] EXCEPTION " + ex); RealDarkFogCombatSelfTestAbort(); }
            }
            if (_lootSelfTest && !_lootTestDone && GameMain.isRunning && GameMain.gameTick > 20 && GameMain.mainPlayer != null && GameMain.mainPlayer.package != null && CalibrationRuntimeConfig.Resolved && AtelierRuntimeItemMap.ItemIds.Count > 0)
            {
                try { LootBackendSelfTestUpdate(); }
                catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [LootBackendTest] EXCEPTION " + ex); _lootTestDone = true; }
            }
            if (_lootPersistSeed && !_lootPersistSeedDone && GameMain.isRunning && GameMain.gameTick > 20 && GameMain.mainPlayer != null && GameMain.mainPlayer.package != null && CalibrationRuntimeConfig.Resolved && AtelierRuntimeItemMap.ItemIds.Count > 0)
            {
                try { LootPersistSeedUpdate(); }
                catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [LootPersist] SEED-EXCEPTION " + ex); _lootPersistSeedDone = true; }
            }
            if (!_liveCalibrationSelfTest || _liveTestFinished || !CalibrationRuntimeConfig.Resolved) return;
            try
            {
                if (!GameMain.isRunning || GameMain.mainPlayer == null || GameMain.localPlanet == null || GameMain.localPlanet.factory == null) return;
                PlanetFactory factory = GameMain.localPlanet.factory;
                if (!_liveTestStarted)
                {
                    int stationId = CalibrationRuntimeConfig.StationItemId;
                    ItemProto item = LDB.items.Select(stationId);
                    if (item == null) throw new InvalidOperationException("Station proto not found: " + stationId);
                    Vector3 p = GameMain.mainPlayer.position;
                    Vector3 up = p.normalized;
                    Vector3 fwd = Vector3.ProjectOnPlane(GameMain.mainPlayer.forward, up).normalized;
                    if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.Cross(up, Vector3.right).normalized;
                    Vector3 spot = (p + fwd * 8f).normalized * (GameMain.localPlanet.realRadius + 0.2f);
                    EntityData ed = default(EntityData);
                    ed.protoId = (short)stationId; ed.modelIndex = (short)item.ModelIndex; ed.pos = spot; ed.rot = Quaternion.LookRotation(fwd, up); ed.alt = spot.magnitude; ed.localized = true;
                    int eid = factory.AddEntityDataWithComponents(ed, 0);
                    if (eid <= 0) throw new InvalidOperationException("AddEntityDataWithComponents returned " + eid);
                    _liveTestEntityId = eid;
                    EntityData entity = factory.entityPool[eid];
                    if (entity.storageId <= 0) throw new InvalidOperationException("Spawned station has no StorageComponent id.");
                    StorageComponent storage = factory.factoryStorage.storagePool[entity.storageId];
                    CalibrationStationComponent component;
                    if (!factory.TryGetComponent(eid, out component) || component == null) throw new InvalidOperationException("CalibrationStationComponent was not attached to spawned station.");
                    _liveTestModuleId = CalibrationRuntimeConfig.ModuleIds["photon_lance"];
                    _liveTestDataId = CalibrationRuntimeConfig.DataIds[CalibrationTier.T1];
                    int rem;
                    int a = storage.AddItem(_liveTestModuleId, 2, 0, out rem, false);
                    int b = storage.AddItem(_liveTestDataId, 2, 0, out rem, false);
                    if (a != 2 || b != 2) throw new InvalidOperationException("Could not seed two calibration kits into test station storage.");
                    _liveTestDeadline = DateTime.UtcNow.AddSeconds(22);
                    _liveTestStarted = true;
                    _lastDrivenGameTick = GameMain.gameTick;
                    Logger.LogInfo("[Atelier-Icarus] [LiveSelfTest] START stationEntity=" + eid + " storageId=" + entity.storageId + " componentAttached=true initialPcId=" + component.PowerConsumerId + " workEnergy=" + CalibrationStationComponent.WorkEnergyPerTick + " idleEnergy=" + CalibrationStationComponent.IdleEnergyPerTick + " moduleId=" + _liveTestModuleId + " dataId=" + _liveTestDataId + " seedKits=2 expectedTicksPerJob=" + CalibrationRules.DurationTicks(CalibrationTier.T1) + " plannedJobs=2");
                    if (!component.DetachPowerConsumerForTest()) throw new InvalidOperationException("Could not detach station power consumer for outage phase.");
                    _liveTestOutageStartTick = GameMain.gameTick;
                    _liveTestPhase = 1;
                    Logger.LogInfo("[Atelier-Icarus] [LiveSelfTest] OUTAGE-BEGIN real consumer detached pcId=" + component.PowerConsumerId + " entity.powerConId=" + factory.entityPool[eid].powerConId + " planTicks=60");
                    return;
                }
                EntityData se = factory.entityPool[_liveTestEntityId];
                StorageComponent st = factory.factoryStorage.storagePool[se.storageId];
                CalibrationStationComponent c;
                factory.TryGetComponent(_liveTestEntityId, out c);
                if (_liveTestPhase == 1)
                {
                    if (c == null) throw new InvalidOperationException("Component disappeared during outage phase.");
                    _liveTestOutageTicks = GameMain.gameTick - _liveTestOutageStartTick;
                    if (_liveTestOutageTicks < 60 && DateTime.UtcNow <= _liveTestDeadline) return;
                    bool outagePass = c.CompletedCount == 0 && c.ProgressTicks == 0 && c.UpdateCalls > 0 && !c.LastPowered && c.PowerConsumerId == 0 && factory.entityPool[_liveTestEntityId].powerConId == 0 && st.GetItemCount(_liveTestModuleId) == 2 && st.GetItemCount(_liveTestDataId) == 2;
                    Logger.LogInfo("[Atelier-Icarus] [LiveSelfTest] OUTAGE-" + (outagePass ? "PASS" : "FAIL") + " elapsedSimTicks=" + _liveTestOutageTicks + " updateCalls=" + c.UpdateCalls + " progress=" + c.ProgressTicks + " completed=" + c.CompletedCount + " powered=" + c.LastPowered + " gridServe=" + c.LastGridServe + " leftModule=" + st.GetItemCount(_liveTestModuleId) + " leftData=" + st.GetItemCount(_liveTestDataId));
                    if (!outagePass) { CleanupLiveTestEntity(factory); return; }
                    if (!c.AttachPowerConsumer()) throw new InvalidOperationException("Could not reconnect station power consumer.");
                    _liveTestPhase = 2;
                    _liveTestDeadline = DateTime.UtcNow.AddSeconds(22);
                    Logger.LogInfo("[Atelier-Icarus] [LiveSelfTest] RECONNECTED pcId=" + c.PowerConsumerId + " entity.powerConId=" + factory.entityPool[_liveTestEntityId].powerConId + " waiting for natural calibration ticks");
                    return;
                }
                if (_liveTestPhase == 2 && !_liveTestSnapshotDone && c != null && c.CompletedCount == 0 && c.ProgressTicks >= 90)
                {
                    // Exercise the exact BinaryWriter/BinaryReader contract DSPCore uses during a mid-job save/load.
                    byte[] first;
                    using (var ms = new System.IO.MemoryStream())
                    {
                        using (var writer = new System.IO.BinaryWriter(ms, System.Text.Encoding.UTF8, true)) c.Export(writer);
                        first = ms.ToArray();
                    }
                    var restored = new CalibrationStationComponent();
                    using (var rs = new System.IO.MemoryStream(first))
                    using (var reader = new System.IO.BinaryReader(rs)) restored.Import(reader);
                    byte[] second;
                    using (var ms = new System.IO.MemoryStream())
                    {
                        using (var writer = new System.IO.BinaryWriter(ms, System.Text.Encoding.UTF8, true)) restored.Export(writer);
                        second = ms.ToArray();
                    }
                    bool sameBytes = Convert.ToBase64String(first) == Convert.ToBase64String(second);
                    bool sameFields = restored.ProgressTicks == c.ProgressTicks && restored.RngState == c.RngState && restored.CompletedCount == c.CompletedCount;
                    _liveTestSnapshotProgress = c.ProgressTicks;
                    _liveTestSnapshotDone = true;
                    Logger.LogInfo("[Atelier-Icarus] [LiveSelfTest] SNAPSHOT-" + (sameBytes && sameFields && c.ProgressTicks > 0 && c.ProgressTicks < 180 ? "PASS" : "FAIL") + " midProgress=" + c.ProgressTicks + " restoredProgress=" + restored.ProgressTicks + " rngEqual=" + (restored.RngState == c.RngState) + " rng=" + c.RngState.ToString("X16") + " completed=" + restored.CompletedCount + " bytes=" + first.Length + " reexportIdentical=" + sameBytes);
                }
                if (c != null && c.CompletedCount >= 2)
                {
                    int variants = 0; int distinct = 0; string samples = "";
                    foreach (var kv in CalibrationRuntimeConfig.VariantIds) { int count = st.GetItemCount(kv.Value); if (count > 0) { variants += count; distinct++; if (samples.Length > 0) samples += ","; samples += kv.Key + "x" + count; } }
                    bool directionLocked = c.LastDirectionUnlocked && DirectionalCalibrationPolicy.IsValidTemplateSelection(c.LastDirectionSelected);
                    bool pass = st.GetItemCount(_liveTestModuleId) == 0 && st.GetItemCount(_liveTestDataId) == 0 && variants == 2 && distinct >= 1 && string.IsNullOrEmpty(c.LastError);
                    var postRestore = new CalibrationStationComponent();
                    using (var postMs = new System.IO.MemoryStream())
                    {
                        using (var postWriter = new System.IO.BinaryWriter(postMs, System.Text.Encoding.UTF8, true)) c.Export(postWriter);
                        byte[] postBytes = postMs.ToArray();
                        postMs.Position = 0;
                        using (var postReader = new System.IO.BinaryReader(postMs)) postRestore.Import(postReader);
                        bool postSnapshot = postRestore.CompletedCount == c.CompletedCount && postRestore.CompletedCount == 2 && postRestore.ProgressTicks == 0 && postRestore.RngState == c.RngState && c.RngState != 0x9E3779B97F4A7C15UL && postBytes.Length == 16;
                        Logger.LogInfo("[Atelier-Icarus] [LiveSelfTest] POST-SNAPSHOT-" + (postSnapshot ? "PASS" : "FAIL") + " completed=" + postRestore.CompletedCount + " progress=" + postRestore.ProgressTicks + " rng=" + postRestore.RngState.ToString("X16") + " rngAdvanced=" + (postRestore.RngState != 0x9E3779B97F4A7C15UL) + " rngEqual=" + (postRestore.RngState == c.RngState) + " bytes=" + postBytes.Length);
                        pass = pass && postSnapshot;
                    }
                    Logger.LogInfo("[Atelier-Icarus] [LiveSelfTest] " + (pass ? "PASS" : "FAIL") + " stationEntity=" + _liveTestEntityId + " componentAttached=true pcId=" + c.PowerConsumerId + " powered=" + c.LastPowered + " gridServe=" + c.LastGridServe + " updateCalls=" + c.UpdateCalls + " completed=" + c.CompletedCount + " progress=" + c.ProgressTicks + " snapshotDone=" + _liveTestSnapshotDone + " snapshotProgress=" + _liveTestSnapshotProgress + " leftModule=" + st.GetItemCount(_liveTestModuleId) + " leftData=" + st.GetItemCount(_liveTestDataId) + " outputVariants=" + variants + " distinctVariants=" + distinct + " directionLocked=" + directionLocked + " selectedTemplate=" + c.LastDirectionSelected + " samples=" + samples + " error=" + (c.LastError ?? "none"));
                    CleanupLiveTestEntity(factory);
                }
                else if (DateTime.UtcNow > _liveTestDeadline)
                {
                    Logger.LogWarning("[Atelier-Icarus] [LiveSelfTest] TIMEOUT phase=" + _liveTestPhase + " stationEntity=" + _liveTestEntityId + " componentAttached=" + (c != null) + " progress=" + (c == null ? -1 : c.ProgressTicks) + " completed=" + (c == null ? -1 : c.CompletedCount) + " updateCalls=" + (c == null ? -1 : c.UpdateCalls) + " lastActive=" + (c == null ? "?" : c.LastWasActive.ToString()) + " storageFound=" + (c == null ? "?" : c.LastFoundStorage.ToString()) + " powered=" + (c == null ? "?" : c.LastPowered.ToString()) + " gridServe=" + (c == null ? -1f : c.LastGridServe) + " pcId=" + (c == null ? -1 : c.PowerConsumerId) + " lastError=" + ((c == null ? "component-missing" : c.LastError) ?? "none") + " tickFactoryCalls=" + CalibrationStationComponent.TickFactoryCalls + " registeredStations=" + CalibrationStationComponent.RegisteredStationCount + " leftModule=" + st.GetItemCount(_liveTestModuleId) + " leftData=" + st.GetItemCount(_liveTestDataId));
                    CleanupLiveTestEntity(factory);
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("[Atelier-Icarus] [LiveSelfTest] EXCEPTION " + ex);
                try { if (_liveTestEntityId > 0 && GameMain.localPlanet != null && GameMain.localPlanet.factory != null) CleanupLiveTestEntity(GameMain.localPlanet.factory); } catch { }
                _liveTestFinished = true;
            }
        }
        private void RestoreWorkshopPersistNativeState()
        {
            if (_wPersistTechSaved && GameMain.history != null)
            {
                if (_wPersistTwk01Id > 0) GameMain.history.techStates[_wPersistTwk01Id] = _wPersistOrigTwk01;
                if (_wPersistTw04Id > 0) GameMain.history.techStates[_wPersistTw04Id] = _wPersistOrigTw04;
                if (_wPersistTk03Id > 0) GameMain.history.techStates[_wPersistTk03Id] = _wPersistOrigTk03;
                AtelierNativeTalentSnapshot.Refresh(GameMain.history);
            }
            _wPersistTechSaved = false;
        }
        private void WorkshopPersistHarnessUpdate()
        {
            if (!GameMain.isRunning || GameMain.mainPlayer == null || GameMain.localPlanet == null || !GameMain.localPlanet.factoryLoaded || GameMain.localPlanet.factory == null) return;
            PlanetFactory factory = GameMain.localPlanet.factory;
            if (_workshopPersistSeed)
            {
                if (_workshopPersistQuitRequested) { if (++_workshopPersistResumeCalls > 180) { _workshopPersistFinished = true; Logger.LogWarning("[Atelier-Icarus] [WorkshopPersist] seed quit timeout"); } return; }
                if (!_workshopPersistSeedStarted)
                {
                    if (AtelierAlchemyWorkshopRegistration.BuildingItemId <= 0 || GameMain.gameTick < 60) return;
                    int workshopId = AtelierAlchemyWorkshopRegistration.BuildingItemId; ItemProto item = LDB.items.Select(workshopId);
                    if (item == null) throw new InvalidOperationException("seed item proto missing");
                    Vector3 p = GameMain.mainPlayer.position; Vector3 up = p.normalized; Vector3 fwd = Vector3.ProjectOnPlane(GameMain.mainPlayer.forward, up).normalized; if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.Cross(up, Vector3.right).normalized;
                    Vector3 spotA = (p + fwd * 10f).normalized * (GameMain.localPlanet.realRadius + 0.2f);
                    EntityData edA = default(EntityData); edA.protoId = (short)workshopId; edA.modelIndex = (short)item.ModelIndex; edA.pos = spotA; edA.rot = Quaternion.LookRotation(fwd, up); edA.alt = spotA.magnitude; edA.localized = true;
                    int eidA = factory.AddEntityDataWithComponents(edA, 0); if (eidA <= 0) throw new InvalidOperationException("seed spawn A failed");
                    _workshopPersistEntityId = eidA;
                    AlchemyWorkshopComponent compA;
                    if (!AlchemyWorkshopComponent.TryGetForEntity(factory, eidA, out compA) || compA == null) throw new InvalidOperationException("seed component A not attached");
                    Vector3 spotB = (p + fwd * 14f).normalized * (GameMain.localPlanet.realRadius + 0.2f);
                    EntityData edB = default(EntityData); edB.protoId = (short)workshopId; edB.modelIndex = (short)item.ModelIndex; edB.pos = spotB; edB.rot = Quaternion.LookRotation(fwd, up); edB.alt = spotB.magnitude; edB.localized = true;
                    int eidB = factory.AddEntityDataWithComponents(edB, 0); if (eidB <= 0) throw new InvalidOperationException("seed spawn B failed");
                    _workshopPersistSecondEntityId = eidB;
                    AlchemyWorkshopComponent compB;
                    if (!AlchemyWorkshopComponent.TryGetForEntity(factory, eidB, out compB) || compB == null) throw new InvalidOperationException("seed component B not attached");
                    var seedA = new AlchemyInventory(); int rem;
                    seedA.Add(new AlchemyStack("carrier.elite.echo", 5, 80, new[] { "mist_echo" }), 100, out rem);
                    seedA.Add(new AlchemyStack("carrier.elite.crystal", 3, 70, new[] { "mist_crystal" }), 100, out rem);
                    seedA.Add(new AlchemyStack("mat.boss.essence", 4, 60, new string[0]), 100, out rem);
                    compA.SetInventorySnapshot(seedA.ExportSnapshot());
                    var seedB = new AlchemyInventory();
                    seedB.Add(new AlchemyStack("carrier.elite.echo", 3, 80, new[] { "mist_echo" }), 100, out rem);
                    seedB.Add(new AlchemyStack("carrier.elite.crystal", 2, 70, new[] { "mist_crystal" }), 100, out rem);
                    seedB.Add(new AlchemyStack("mat.boss.essence", 2, 60, new string[0]), 100, out rem);
                    compB.SetInventorySnapshot(seedB.ExportSnapshot());
                    Func<AlchemySynthesisRequest> buildReqA = () => new AlchemySynthesisRequest
                    {
                        RecipeKey = "workshop.persist.selftest", ProductItemId = "workshop.autoselftest.product", Panel = PanelTemplate.Standard(3),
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
                    Func<AlchemySynthesisRequest> buildReqB = () => new AlchemySynthesisRequest
                    {
                        RecipeKey = "workshop.persist.selftest.b", ProductItemId = "workshop.persist.productB", Panel = PanelTemplate.Standard(3),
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
                        PlanOps = new List<AlchemyPlanOp> { new AlchemyPlanOp { Kind = AlchemyPlanOpKind.AddExtraIngredient, PlacementIndex = 3 } },
                    };
                    compA.SeedAutoStateForPersistenceTest(AlchemyScheme.Capture(buildReqA(), true, 5, 0), 3, 5);
                    compB.SeedAutoStateForPersistenceTest(AlchemyScheme.Capture(buildReqB(), true, 3, 0), 1, 0);
                    _workshopPersistSeedStarted = true;
                    Logger.LogInfo("[Atelier-Icarus] [WorkshopPersist] SEED-READY entityA=" + eidA + ";stacksA=3;echoA=5;crystalA=3;essenceA=4;batchProgressA=" + compA.BatchProgress + ";cycleProgressA=" + compA.CycleProgressTicks + ";hasSchemeA=" + compA.HasAutoScheme
                        + ";entityB=" + eidB + ";stacksB=3;echoB=3;crystalB=2;essenceB=2;batchProgressB=" + compB.BatchProgress + ";cycleProgressB=" + compB.CycleProgressTicks + ";hasSchemeB=" + compB.HasAutoScheme + ";nativeTwk01=" + AtelierNativeTalentSnapshot.Alchemy.TWK01 + ";requesting graceful Application.Quit to persist full game");
                    _workshopPersistQuitRequested = true; _workshopPersistFinished = true;
                    UnityEngine.Application.Quit();
                    return;
                }
                return;
            }
            if (_workshopPersistVerify)
            {
                if (!_workshopPersistLoadTriggered)
                {
                    _workshopPersistLoadTriggered = true;
                    Logger.LogInfo("[Atelier-Icarus] [WorkshopPersist] VERIFY-REQUEST-LOAD via DSPGame.StartGame(GameSave.LastExit='_lastexit_') from disk");
                    DSPGame.StartGame(GameSave.LastExit);
                    Logger.LogInfo("[Atelier-Icarus] [WorkshopPersist] VERIFY-LOAD-REQUESTED awaiting restored factory/components");
                    return;
                }
                if (!_workshopPersistVerifyChecked)
                {
                    int workshopId = AtelierAlchemyWorkshopRegistration.BuildingItemId; if (workshopId <= 0) return;
                    AlchemyWorkshopComponent[] active = AlchemyWorkshopComponent.ActiveSnapshotForFactory(factory);
                    if (active == null || active.Length < 2) return;
                    AlchemyWorkshopComponent a = null, b = null;
                    for (int i = 0; i < active.Length; i++)
                    {
                        AlchemyWorkshopComponent c = active[i]; if (c == null) continue;
                        var iv = AlchemyInventory.FromSnapshot(c.InventorySnapshot());
                        int e = iv.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }), cr = iv.GetCount("carrier.elite.crystal", 70, new[] { "mist_crystal" }), es = iv.GetCount("mat.boss.essence", 60, new string[0]);
                        if (es == 4 && e == 5 && cr == 3) a = c; else if (es == 2 && e == 3 && cr == 2) b = c;
                    }
                    if (a == null || b == null) return;
                    var invA = AlchemyInventory.FromSnapshot(a.InventorySnapshot()); var invB = AlchemyInventory.FromSnapshot(b.InventorySnapshot());
                    int aEcho = invA.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }); int aCrystal = invA.GetCount("carrier.elite.crystal", 70, new[] { "mist_crystal" }); int aEssence = invA.GetCount("mat.boss.essence", 60, new string[0]);
                    int bEcho = invB.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }); int bCrystal = invB.GetCount("carrier.elite.crystal", 70, new[] { "mist_crystal" }); int bEssence = invB.GetCount("mat.boss.essence", 60, new string[0]);
                    int nativeTwk01 = AtelierNativeTalentSnapshot.Alchemy.TWK01;
                    bool aOk = aEcho == 5 && aCrystal == 3 && aEssence == 4 && invA.StackKinds == 3 && a.BatchProgress == 5 && a.CycleProgressTicks == 3 && a.HasAutoScheme;
                    bool bOk = bEcho == 3 && bCrystal == 2 && bEssence == 2 && invB.StackKinds == 3 && b.BatchProgress == 0 && b.CycleProgressTicks == 1 && b.HasAutoScheme;
                    bool restoredOk = aOk && bOk && nativeTwk01 == 0;
                    _workshopPersistRestoredOk = restoredOk; _workshopPersistEntityId = a.EntityId; _workshopPersistSecondEntityId = b.EntityId;
                    _workshopPersistRestoredDetail = "restoredA[entity=" + a.EntityId + ";echo=" + aEcho + ";crystal=" + aCrystal + ";essence=" + aEssence + ";stacks=" + invA.StackKinds + ";batchProgress=" + a.BatchProgress + ";cycleProgress=" + a.CycleProgressTicks + ";hasScheme=" + a.HasAutoScheme + ";ok=" + aOk + "];restoredB[entity=" + b.EntityId + ";echo=" + bEcho + ";crystal=" + bCrystal + ";essence=" + bEssence + ";stacks=" + invB.StackKinds + ";batchProgress=" + b.BatchProgress + ";cycleProgress=" + b.CycleProgressTicks + ";hasScheme=" + b.HasAutoScheme + ";ok=" + bOk + "];restoredOk=" + restoredOk;
                    Logger.LogInfo("[Atelier-Icarus] [WorkshopPersist] VERIFY-RESTORED " + _workshopPersistRestoredDetail + ";pcIdA=" + a.PowerConsumerId + ";pcIdB=" + b.PowerConsumerId + ";nativeTwk01BeforeTemp=" + nativeTwk01 + ";updateCallsA=" + a.UpdateCalls + ";updateCallsB=" + b.UpdateCalls);
                    var twk01 = AtelierTalentTechRegistration.Specs.First(x => x.NodeId == "TWK01"); var tw04 = AtelierTalentTechRegistration.Specs.First(x => x.NodeId == "TW04"); var tk03 = AtelierTalentTechRegistration.Specs.First(x => x.NodeId == "TK03");
                    _wPersistTwk01Id = twk01.PreferredId; _wPersistTw04Id = tw04.PreferredId; _wPersistTk03Id = tk03.PreferredId;
                    _wPersistOrigTwk01 = GameMain.history.TechState(_wPersistTwk01Id); _wPersistOrigTw04 = GameMain.history.TechState(_wPersistTw04Id); _wPersistOrigTk03 = GameMain.history.TechState(_wPersistTk03Id); _wPersistTechSaved = true;
                    var s1 = _wPersistOrigTwk01; s1.unlocked = true; s1.maxLevel = Math.Max(1, s1.maxLevel); s1.curLevel = 1; GameMain.history.techStates[_wPersistTwk01Id] = s1;
                    var s4 = _wPersistOrigTw04; s4.unlocked = true; s4.maxLevel = Math.Max(5, s4.maxLevel); s4.curLevel = 5; GameMain.history.techStates[_wPersistTw04Id] = s4;
                    var s3 = _wPersistOrigTk03; s3.unlocked = true; s3.maxLevel = Math.Max(1, s3.maxLevel); s3.curLevel = 1; GameMain.history.techStates[_wPersistTk03Id] = s3;
                    AtelierNativeTalentSnapshot.Refresh(GameMain.history);
                    _workshopPersistVerifyChecked = true; _workshopPersistEnableTick = GameMain.gameTick; _workshopPersistDeadline = DateTime.UtcNow.AddSeconds(25);
                    return;
                }
                AlchemyWorkshopComponent ca, cb;
                if (!AlchemyWorkshopComponent.TryGetForEntity(factory, _workshopPersistEntityId, out ca) || ca == null || !AlchemyWorkshopComponent.TryGetForEntity(factory, _workshopPersistSecondEntityId, out cb) || cb == null)
                {
                    _workshopPersistFinished = true; RestoreWorkshopPersistNativeState();
                    Logger.LogWarning("[Atelier-Icarus] [WorkshopPersist] VERIFY component disappeared");
                    return;
                }
                int aId = ca.EntityId, bId = cb.EntityId;
                bool aHeld = (ca.AutoLastStatus ?? string.Empty).StartsWith("insufficient_inventory", StringComparison.Ordinal);
                bool bHeld = (cb.AutoLastStatus ?? string.Empty).StartsWith("insufficient_inventory", StringComparison.Ordinal);
                if (!(aHeld && bHeld) && DateTime.UtcNow <= _workshopPersistDeadline) return;
                int ticksToTerminal = (int)(GameMain.gameTick - _workshopPersistEnableTick);
                var invA2 = AlchemyInventory.FromSnapshot(ca.InventorySnapshot()); var invB2 = AlchemyInventory.FromSnapshot(cb.InventorySnapshot());
                int echoA = invA2.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }); int crystalA = invA2.GetCount("carrier.elite.crystal", 70, new[] { "mist_crystal" }); int essenceA = invA2.GetCount("mat.boss.essence", 60, new string[0]);
                int productA = invA2.GetCount("workshop.autoselftest.product", 90, new[] { "mist_crystal", "mist_echo" });
                int echoB = invB2.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }); int crystalB = invB2.GetCount("carrier.elite.crystal", 70, new[] { "mist_crystal" }); int essenceB = invB2.GetCount("mat.boss.essence", 60, new string[0]);
                int productB = invB2.GetTotalOfItem("workshop.persist.productB");
                bool aDone = aHeld && ca.AutoCompletedCount == 2 && ca.AutoTw04GrantedTotal == 1 && ca.BatchProgress == 5 && ca.CycleProgressTicks == ca.EffectiveCycleRequiredTicks && echoA == 1 && crystalA == 1 && essenceA == 4 && productA == 3;
                bool bDone = bHeld && cb.AutoCompletedCount == 1 && cb.AutoTw04GrantedTotal == 0 && cb.BatchProgress == 5 && cb.CycleProgressTicks == cb.EffectiveCycleRequiredTicks && echoB == 1 && crystalB == 1 && essenceB == 1 && productB == 1;
                string aggStatus = AtelierWorkshopHost.InventoryStatus(AtelierIcarusPlugin.RuntimeTalentState ?? State);
                bool aggOk = aggStatus.Contains("ok=workshopBuildings;activeBuildings=2;stacks=8;totalItems=13;autoBuildings=2;") && aggStatus.Contains("#" + aId + "{") && aggStatus.Contains("#" + bId + "{");
                Logger.LogInfo("[Atelier-Icarus] [WorkshopPersist] INTEROP2 " + aggStatus);
                bool pass = _workshopPersistRestoredOk && aDone && bDone && aggOk && ticksToTerminal >= 1 && ticksToTerminal <= 180;
                string detail = _workshopPersistRestoredDetail + ";autoCompletedA=" + ca.AutoCompletedCount + ";tw04GrantedA=" + ca.AutoTw04GrantedTotal + ";batchProgressAfterA=" + ca.BatchProgress + ";cycleProgressAfterA=" + ca.CycleProgressTicks + ";echoAfterA=" + echoA + ";crystalAfterA=" + crystalA + ";essenceAfterA=" + essenceA + ";productCountA=" + productA
                    + ";autoCompletedB=" + cb.AutoCompletedCount + ";tw04GrantedB=" + cb.AutoTw04GrantedTotal + ";batchProgressAfterB=" + cb.BatchProgress + ";cycleProgressAfterB=" + cb.CycleProgressTicks + ";echoAfterB=" + echoB + ";crystalAfterB=" + crystalB + ";essenceAfterB=" + essenceB + ";productCountB=" + productB
                    + ";ticksToTerminal=" + ticksToTerminal + ";autoLastStatusA=" + ca.AutoLastStatus + ";autoLastStatusB=" + cb.AutoLastStatus + ";aDone=" + aDone + ";bDone=" + bDone + ";interopAggOk=" + aggOk;
                try { ca.DisarmAutoScheme(); cb.DisarmAutoScheme(); } catch { }
                RestoreWorkshopPersistNativeState();
                bool cleanupOk = false;
                try
                {
                    factory.RemoveEntityWithComponents(bId, false); factory.RemoveEntityWithComponents(aId, false);
                    AlchemyWorkshopComponent c2, c3;
                    cleanupOk = !AlchemyWorkshopComponent.TryGetForEntity(factory, aId, out c2) && !AlchemyWorkshopComponent.TryGetForEntity(factory, bId, out c3);
                }
                catch (Exception ex) { Logger.LogWarning("[Atelier-Icarus] [WorkshopPersist] cleanup failed: " + ex.Message); }
                int twk01After = AtelierNativeTalentSnapshot.Alchemy.TWK01; int tk03After = AtelierNativeTalentSnapshot.Alchemy.TK03;
                Logger.LogInfo("[Atelier-Icarus] [WorkshopPersist] RESUME-" + (pass && cleanupOk && twk01After == 0 && tk03After == 0 ? "PASS" : "FAIL") + " " + detail + ";twk01AfterRestore=" + twk01After + ";tk03AfterRestore=" + tk03After + ";nativeRestored=" + (twk01After == 0 && tk03After == 0) + ";cleanupOk=" + cleanupOk + ";activeEnd=" + AlchemyWorkshopComponent.RegisteredWorkshopCount);
                _workshopPersistFinished = true;
            }
        }        private void PersistHarnessUpdate()
        {
            if (!GameMain.isRunning || GameMain.mainPlayer == null || GameMain.localPlanet == null || GameMain.localPlanet.factory == null) return;
            PlanetFactory factory = GameMain.localPlanet.factory;
            if (_persistVerify && _persistLoadTriggered && !_persistReloadLogged && AtelierIcarusPlugin.RuntimeTalentState != null)
            {
                _persistReloadLogged = true;
                PluginSaveState reloaded = AtelierIcarusPlugin.RuntimeTalentState;
                Logger.LogInfo("[Atelier-Icarus] [Persist] RELOAD-PROGRESSION initialized=" + reloaded.progressionInitialized + " level=" + reloaded.mechaLevel + " points=" + reloaded.talentPoints + " milestones=" + reloaded.milestonePointsGranted + " normalRanks=" + (reloaded.normalRanks == null ? 0 : reloaded.normalRanks.Count) + " unlockedKeys=" + (reloaded.unlockedKeys == null ? 0 : reloaded.unlockedKeys.Count));
                if (_lootPersistVerify)
                {
                    var pkg = GameMain.mainPlayer.package; int essence; AtelierRuntimeItemMap.TryGet("mat.boss.essence", out essence); int leg = CalibrationRuntimeConfig.DataIds[CalibrationTier.Legend]; int carrier; AtelierRuntimeItemMap.TryGet(DarkFogCatalog.BossCarriers[0].ItemId, out carrier);
                    int essenceBeforeDup = pkg.GetItemCount(essence), legBeforeDup = pkg.GetItemCount(leg), carrierBeforeDup = pkg.GetItemCount(carrier);
                    string dup = Host.GrantLootEvent("Boss|persist-loot-1");
                    bool dupUnchanged = pkg.GetItemCount(essence) == essenceBeforeDup && pkg.GetItemCount(leg) == legBeforeDup && pkg.GetItemCount(carrier) == carrierBeforeDup;
                    bool pass = reloaded.bossCoreWheelIndex == 1 && reloaded.acceptedLootEvents == 1 && reloaded.recentLootEventIds != null && reloaded.recentLootEventIds.Contains("persist-loot-1") && pkg.GetItemCount(essence) >= 1 && pkg.GetItemCount(leg) >= 1 && pkg.GetItemCount(carrier) >= 1 && dup.Contains("duplicate=True;delivered=0") && dupUnchanged;
                    Logger.LogInfo("[Atelier-Icarus] [LootPersist] VERIFY-" + (pass ? "PASS" : "FAIL") + " wheel=" + reloaded.bossCoreWheelIndex + " accepted=" + reloaded.acceptedLootEvents + " recent=" + (reloaded.recentLootEventIds == null ? 0 : reloaded.recentLootEventIds.Count) + " inventoryEssence=" + pkg.GetItemCount(essence) + " legendData=" + pkg.GetItemCount(leg) + " carrier=" + pkg.GetItemCount(carrier) + " duplicateAfterReload=[" + dup + "]");
                    int inc; pkg.TakeItem(essence, 1, out inc); pkg.TakeItem(leg, 1, out inc); pkg.TakeItem(carrier, 1, out inc);
                    reloaded.bossCoreWheelIndex = 0; reloaded.acceptedLootEvents = 0; reloaded.recentLootEventIds = new List<string>(); Host.SyncLootRuntime();
                    Logger.LogInfo("[Atelier-Icarus] [LootPersist] VERIFY-CLEANUP removed delivered test items x3 restored wheel=" + reloaded.bossCoreWheelIndex + " accepted=" + reloaded.acceptedLootEvents + " recent=0");
                }
                if (_equipmentPersistVerify)
                {
                    int equipped = reloaded.loadout == null ? 0 : reloaded.loadout.Count(x => !string.IsNullOrEmpty(x)); TalentState et = TalentPersistence.Load(reloaded); string node = "combat.fire.r06.c0";
                    Logger.LogInfo("[Atelier-Icarus] [EquipPersist] VERIFY-RESTORED equipped=" + equipped + " loadout=" + (reloaded.loadout == null ? "null" : string.Join(",", reloaded.loadout.Select(x => x ?? "empty"))) + " gearBonuses=" + (reloaded.gearBonuses == null ? 0 : reloaded.gearBonuses.Count) + " allocatedNode=" + node + " allocated=" + et.AllocatedRank(node) + " effective=" + et.EffectiveRank(node) + " capOk=" + (et.GearBonuses.Values.All(v => v <= 3)));
                    reloaded.loadout = new string[5]; reloaded.gearBonuses = new Dictionary<string, int>(StringComparer.Ordinal); if (reloaded.normalRanks != null) reloaded.normalRanks.Remove(node);
                    Logger.LogInfo("[Atelier-Icarus] [EquipPersist] VERIFY-CLEANUP cleared test loadout/gearBonuses and node=" + node + " remainingRanks=" + (reloaded.normalRanks == null ? 0 : reloaded.normalRanks.Count));
                }
            }
            if (_persistSeed)
            {
                if (_persistQuitRequested)
                {
                    if (++ _persistResumeCalls > 180) { _persistFinished = true; Logger.LogWarning("[Atelier-Icarus] [Persist] seed quit timeout"); }
                    return;
                }
                if (!_persistStarted)
                {
                    int stationId = CalibrationRuntimeConfig.StationItemId; ItemProto item = LDB.items.Select(stationId);
                    Vector3 p = GameMain.mainPlayer.position; Vector3 up = p.normalized; Vector3 fwd = Vector3.ProjectOnPlane(GameMain.mainPlayer.forward, up).normalized;
                    if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.Cross(up, Vector3.right).normalized;
                    Vector3 spot = (p + fwd * 10f).normalized * (GameMain.localPlanet.realRadius + 0.2f);
                    EntityData ed = default(EntityData); ed.protoId = (short)stationId; ed.modelIndex = (short)item.ModelIndex; ed.pos = spot; ed.rot = Quaternion.LookRotation(fwd, up); ed.alt = spot.magnitude; ed.localized = true;
                    int eid = factory.AddEntityDataWithComponents(ed, 0); if (eid <= 0) throw new InvalidOperationException("persist seed spawn failed");
                    _persistEntityId = eid; StorageComponent st = factory.factoryStorage.storagePool[factory.entityPool[eid].storageId];
                    CalibrationStationComponent c; if (!factory.TryGetComponent(eid, out c) || c == null) throw new InvalidOperationException("persist seed component not attached");
                    int rem; int moduleId = CalibrationRuntimeConfig.ModuleIds["photon_lance"]; int dataId = CalibrationRuntimeConfig.DataIds[CalibrationTier.T1];
                    if (st.AddItem(moduleId, 1, 0, out rem, false) != 1 || st.AddItem(dataId, 1, 0, out rem, false) != 1) throw new InvalidOperationException("persist seed storage failed");
                    _persistStarted = true; _liveTestModuleId = moduleId; _liveTestDataId = dataId;
                    Logger.LogInfo("[Atelier-Icarus] [Persist] SEED-SPAWNED entity=" + eid + " pcId=" + c.PowerConsumerId + " module=" + moduleId + " data=" + dataId);
                    return;
                }
                CalibrationStationComponent comp; if (!factory.TryGetComponent(_persistEntityId, out comp) || comp == null) throw new InvalidOperationException("persist seed component vanished");
                if (comp.ProgressTicks >= 90 && comp.CompletedCount == 0)
                {
                    _persistSeedProgress = comp.ProgressTicks;
                    _persistQuitRequested = true;
                    Logger.LogInfo("[Atelier-Icarus] [Persist] SEED-READY entity=" + _persistEntityId + " progress=" + comp.ProgressTicks + " completed=" + comp.CompletedCount + " rng=" + comp.RngState.ToString("X16") + " requesting graceful Application.Quit to persist full game");
                    UnityEngine.Application.Quit();
                }
                return;
            }
            if (_persistVerify)
            {
                if (!_persistLoadTriggered)
                {
                    _persistLoadTriggered = true;
                    Logger.LogInfo("[Atelier-Icarus] [Persist] VERIFY-REQUEST-LOAD via DSPGame.StartGame(GameSave.LastExit='_lastexit_') from disk");
                    DSPGame.StartGame(GameSave.LastExit);
                    Logger.LogInfo("[Atelier-Icarus] [Persist] VERIFY-LOAD-REQUESTED awaiting restored factory/component");
                    return;
                }
                if (!_persistVerifyChecked)
                {
                    int stationId = CalibrationRuntimeConfig.StationItemId; int found = 0; CalibrationStationComponent comp = null;
                    for (int i = 1; i < factory.entityPool.Length; i++) if (factory.entityPool[i].id == i && factory.entityPool[i].protoId == stationId) { found = i; factory.TryGetComponent(i, out comp); if (comp != null) break; }
                    if (found == 0) return;
                    if (comp == null) return;
                    EntityData e = factory.entityPool[found]; StorageComponent st = factory.factoryStorage.storagePool[e.storageId];
                    _liveTestModuleId = CalibrationRuntimeConfig.ModuleIds["photon_lance"];
                    _liveTestDataId = CalibrationRuntimeConfig.DataIds[CalibrationTier.T1];
                    _persistEntityId = found; _persistRestoredProgress = comp.ProgressTicks; _persistResumeCalls = comp.UpdateCalls; _persistVerifyChecked = true;
                    int variants = 0; foreach (var kv in CalibrationRuntimeConfig.VariantIds) variants += st.GetItemCount(kv.Value);
                    Logger.LogInfo("[Atelier-Icarus] [Persist] VERIFY-RESTORED entity=" + found + " pcId=" + comp.PowerConsumerId + " progress=" + comp.ProgressTicks + " seedProgress=" + _persistSeedProgress + " completed=" + comp.CompletedCount + " rng=" + comp.RngState.ToString("X16") + " leftModule=" + st.GetItemCount(_liveTestModuleId) + " leftData=" + st.GetItemCount(_liveTestDataId) + " existingVariants=" + variants + " updateCallsAtRestore=" + comp.UpdateCalls + " timingDriverHeldForCapture=True");
                    return;
                }
                CalibrationStationComponent c; if (!factory.TryGetComponent(_persistEntityId, out c) || c == null) { _persistFinished = true; Logger.LogWarning("[Atelier-Icarus] [Persist] VERIFY component disappeared"); return; }
                if (c.CompletedCount >= 1)
                {
                    EntityData e = factory.entityPool[_persistEntityId]; StorageComponent st = factory.factoryStorage.storagePool[e.storageId];
                    int variants = 0; string sample = ""; foreach (var kv in CalibrationRuntimeConfig.VariantIds) { int n = st.GetItemCount(kv.Value); if (n > 0) { variants += n; sample = kv.Key; } }
                    bool pass = _persistRestoredProgress >= 90 && _persistRestoredProgress < 180 && st.GetItemCount(_liveTestModuleId) == 0 && st.GetItemCount(_liveTestDataId) == 0 && variants == 1 && string.IsNullOrEmpty(c.LastError);
                    Logger.LogInfo("[Atelier-Icarus] [Persist] RESUME-" + (pass ? "PASS" : "FAIL") + " restoredProgress=" + _persistRestoredProgress + " completed=" + c.CompletedCount + " finalRng=" + c.RngState.ToString("X16") + " updateCallsAfterRestore=" + (c.UpdateCalls - _persistResumeCalls) + " expectedRemaining=" + (180 - _persistRestoredProgress) + " leftModule=" + st.GetItemCount(_liveTestModuleId) + " leftData=" + st.GetItemCount(_liveTestDataId) + " outputVariants=" + variants + " sample=" + sample + " error=" + (c.LastError ?? "none"));
                    try { factory.RemoveEntityWithComponents(_persistEntityId, false); Logger.LogInfo("[Atelier-Icarus] [Persist] cleanup removed verified station entity=" + _persistEntityId); } catch (Exception ex) { Logger.LogWarning("[Atelier-Icarus] [Persist] cleanup failed: " + ex.Message); }
                    _persistFinished = true;
                }
            }
        }
        private void LegendSelfTestUpdate()
        {
            if (!CalibrationRuntimeConfig.Resolved || !_legendStarted)
            {
                if (!GameMain.isRunning || GameMain.mainPlayer == null || GameMain.localPlanet == null || GameMain.localPlanet.factory == null || !CalibrationRuntimeConfig.Resolved) return;
                PlanetFactory f = GameMain.localPlanet.factory; int stationId = CalibrationRuntimeConfig.StationItemId; ItemProto item = LDB.items.Select(stationId);
                Vector3 p = GameMain.mainPlayer.position; Vector3 up = p.normalized; Vector3 fwd = Vector3.ProjectOnPlane(GameMain.mainPlayer.forward, up).normalized; if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.Cross(up, Vector3.right).normalized;
                Vector3 spot = (p + fwd * 12f).normalized * (GameMain.localPlanet.realRadius + 0.2f);
                EntityData ed = default(EntityData); ed.protoId = (short)stationId; ed.modelIndex = (short)item.ModelIndex; ed.pos = spot; ed.rot = Quaternion.LookRotation(fwd, up); ed.alt = spot.magnitude; ed.localized = true;
                int eid = f.AddEntityDataWithComponents(ed, 0); if (eid <= 0) throw new InvalidOperationException("legend selftest spawn failed");
                _legendEntityId = eid; StorageComponent st = f.factoryStorage.storagePool[f.entityPool[eid].storageId]; CalibrationStationComponent c;
                if (!f.TryGetComponent(eid, out c) || c == null) throw new InvalidOperationException("legend selftest component not attached");
                int rem; int moduleId = CalibrationRuntimeConfig.ModuleIds["photon_lance"]; int legendId = CalibrationRuntimeConfig.DataIds[CalibrationTier.Legend];
                if (st.AddItem(moduleId, 1, 0, out rem, false) != 1 || st.AddItem(legendId, 1, 0, out rem, false) != 1) throw new InvalidOperationException("legend selftest seed failed");
                _legendStarted = true; _liveTestModuleId = moduleId; _liveTestDataId = legendId; _lastDrivenGameTick = GameMain.gameTick; _legendDeadline = DateTime.UtcNow.AddSeconds(25);
                Logger.LogInfo("[Atelier-Icarus] [LegendSelfTest] START entity=" + eid + " pcId=" + c.PowerConsumerId + " module=" + moduleId + " legendData=" + legendId + " essenceSeeded=0 expectedWorkTicks=360");
                return;
            }
            PlanetFactory factory = GameMain.localPlanet == null ? null : GameMain.localPlanet.factory; if (factory == null || _legendEntityId <= 0 || _legendEntityId >= factory.entityPool.Length) return;
            CalibrationStationComponent comp; if (!factory.TryGetComponent(_legendEntityId, out comp) || comp == null) throw new InvalidOperationException("legend selftest component vanished");
            StorageComponent storage = factory.factoryStorage.storagePool[factory.entityPool[_legendEntityId].storageId]; int essenceId = CalibrationRuntimeConfig.BossEssenceId;
            if (!_legendEssenceAdded)
            {
                if (comp.UpdateCalls < 61 && DateTime.UtcNow <= _legendDeadline) return;
                bool gatePass = comp.CompletedCount == 0 && comp.ProgressTicks == 0 && comp.UpdateCalls >= 61 && storage.GetItemCount(_liveTestModuleId) == 1 && storage.GetItemCount(_liveTestDataId) == 1 && storage.GetItemCount(essenceId) == 0;
                Logger.LogInfo("[Atelier-Icarus] [LegendSelfTest] NO-ESSENCE-" + (gatePass ? "PASS" : "FAIL") + " updateCalls=" + comp.UpdateCalls + " progress=" + comp.ProgressTicks + " completed=" + comp.CompletedCount + " leftModule=" + storage.GetItemCount(_liveTestModuleId) + " leftLegend=" + storage.GetItemCount(_liveTestDataId) + " essence=" + storage.GetItemCount(essenceId));
                if (!gatePass) { CleanupLegendTest(factory); return; }
                int rem; int added = storage.AddItem(essenceId, 1, 0, out rem, false);
                if (added != 1) throw new InvalidOperationException("legend selftest could not add essence");
                _legendEssenceAdded = true; _legendEssenceAddedCalls = comp.UpdateCalls; _legendDeadline = DateTime.UtcNow.AddSeconds(25);
                Logger.LogInfo("[Atelier-Icarus] [LegendSelfTest] ESSENCE-ADDED id=" + essenceId + " count=" + storage.GetItemCount(essenceId) + " baselineCalls=" + _legendEssenceAddedCalls);
                return;
            }
            if (comp.CompletedCount >= 1)
            {
                int variants = 0; int distinct = 0; string samples = "";
                foreach (var kv in CalibrationRuntimeConfig.VariantIds) { int n = storage.GetItemCount(kv.Value); if (n > 0) { variants += n; distinct++; if (samples.Length > 0) samples += ","; samples += kv.Key + "x" + n; } }
                long deltaCalls = comp.UpdateCalls - _legendEssenceAddedCalls;
                bool pass = comp.CompletedCount == 1 && comp.ProgressTicks == 0 && deltaCalls == 360 && storage.GetItemCount(_liveTestModuleId) == 0 && storage.GetItemCount(_liveTestDataId) == 0 && storage.GetItemCount(essenceId) == 0 && variants == 1 && distinct == 1 && string.IsNullOrEmpty(comp.LastError);
                Logger.LogInfo("[Atelier-Icarus] [LegendSelfTest] " + (pass ? "PASS" : "FAIL") + " completed=" + comp.CompletedCount + " workCallsAfterEssence=" + deltaCalls + " expected=360 leftModule=" + storage.GetItemCount(_liveTestModuleId) + " leftLegend=" + storage.GetItemCount(_liveTestDataId) + " leftEssence=" + storage.GetItemCount(essenceId) + " outputVariants=" + variants + " distinctVariants=" + distinct + " samples=" + samples + " rng=" + comp.RngState.ToString("X16") + " error=" + (comp.LastError ?? "none"));
                CleanupLegendTest(factory);
            }
            else if (DateTime.UtcNow > _legendDeadline) { Logger.LogWarning("[Atelier-Icarus] [LegendSelfTest] TIMEOUT progress=" + comp.ProgressTicks + " updateCalls=" + comp.UpdateCalls + " completed=" + comp.CompletedCount + " powered=" + comp.LastPowered + " error=" + (comp.LastError ?? "none")); CleanupLegendTest(factory); }
        }
        private void CleanupLegendTest(PlanetFactory factory)
        {
            try { if (_legendEntityId > 0) factory.RemoveEntityWithComponents(_legendEntityId, false); Logger.LogInfo("[Atelier-Icarus] [LegendSelfTest] cleanup removed temporary entity=" + _legendEntityId); } catch (Exception ex) { Logger.LogWarning("[Atelier-Icarus] [LegendSelfTest] cleanup failed: " + ex.Message); }
            _legendEntityId = 0; _legendFinished = true;
        }
        private void MatrixSelfTestUpdate()
        {
            if (_directionSelfTest && !_directionArmed && CalibrationRuntimeConfig.Resolved && GameMain.isRunning && GameMain.localPlanet != null && GameMain.localPlanet.factory != null)
            {
                PluginSaveState directionState = AtelierIcarusPlugin.RuntimeTalentState;
                if (directionState == null) throw new InvalidOperationException("direction test state missing");
                _directionOriginalTemplate = directionState.calibrationTemplate;
                AtelierTalentTechRegistration.NativeTalentSpec keySpec = AtelierTalentTechRegistration.Specs.First(x => x.NodeId == DirectionalCalibrationPolicy.RequiredKeyId);
                var nativeHistory = GameMain.history; TechState originalKey;
                if (!nativeHistory.techStates.TryGetValue(keySpec.PreferredId, out originalKey)) { originalKey = new TechState(false, 0, keySpec.MaxLevel, 0L, 0L, 0); nativeHistory.techStates[keySpec.PreferredId] = originalKey; }
                AtelierNativeTalentSnapshot.Refresh(nativeHistory, true);
                bool hadKey = AtelierNativeTalentSnapshot.Alchemy.TWK02 != 0; _directionAddedKey = !hadKey; _directionAddedNativeKey = !hadKey; _directionOriginalNativeKey = originalKey;
                string lockedAttempt = hadKey ? "already-unlocked-in-save(untouched)" : Host.SelectCalibrationTemplate("gamma");
                if (_directionAddedNativeKey) { var completed = originalKey; completed.maxLevel = Math.Max(1, keySpec.MaxLevel); completed.curLevel = completed.maxLevel; completed.unlocked = true; nativeHistory.techStates[keySpec.PreferredId] = completed; AtelierNativeTalentSnapshot.Refresh(nativeHistory); }
                string selection = Host.SelectCalibrationTemplate("gamma");
                _directionArmed = true;
                _directionSetupLog = "lockedAttempt=" + lockedAttempt + "; originalNativeCurMaxUnlocked=" + originalKey.curLevel + "/" + originalKey.maxLevel + "/" + originalKey.unlocked + "; afterNativeTWK02Complete=" + selection + "; calibrationTemplate=" + directionState.calibrationTemplate + "; nativeEffectiveKey=" + (AtelierNativeTalentSnapshot.Alchemy.TWK02 != 0) + "; effectiveAtSetup=" + nativeHistory.TechUnlocked(keySpec.PreferredId) + "; stateHash=" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(directionState);
                Logger.LogInfo("[Atelier-Icarus] [TierMatrix] TWK02 test setup at post-load runtime: " + _directionSetupLog);
            }
            if (!_matrixStarted)
            {
                if (!CalibrationRuntimeConfig.Resolved || !GameMain.isRunning || GameMain.mainPlayer == null || GameMain.localPlanet == null || GameMain.localPlanet.factory == null || (_directionSelfTest && !_directionArmed)) return;
                PlanetFactory f = GameMain.localPlanet.factory; int stationId = CalibrationRuntimeConfig.StationItemId; ItemProto item = LDB.items.Select(stationId);
                Vector3 p = GameMain.mainPlayer.position; Vector3 up = p.normalized; Vector3 fwd = Vector3.ProjectOnPlane(GameMain.mainPlayer.forward, up).normalized; if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.Cross(up, Vector3.right).normalized;
                Vector3 spot = (p + fwd * 13f).normalized * (GameMain.localPlanet.realRadius + 0.2f);
                EntityData ed = default(EntityData); ed.protoId = (short)stationId; ed.modelIndex = (short)item.ModelIndex; ed.pos = spot; ed.rot = Quaternion.LookRotation(fwd, up); ed.alt = spot.magnitude; ed.localized = true;
                int eid = f.AddEntityDataWithComponents(ed, 0); if (eid <= 0) throw new InvalidOperationException("matrix spawn failed");
                _matrixEntityId = eid; StorageComponent st = f.factoryStorage.storagePool[f.entityPool[eid].storageId]; CalibrationStationComponent c;
                if (!f.TryGetComponent(eid, out c) || c == null) throw new InvalidOperationException("matrix component not attached");
                _matrixStarted = true; _matrixJobIndex = 0; _matrixBaselineCalls = c.UpdateCalls; _matrixBaselineRng = c.RngState; _lastDrivenGameTick = GameMain.gameTick; _matrixDeadline = DateTime.UtcNow.AddSeconds(45);
                SeedMatrixJob(st, MatrixTiers[0]);
                Logger.LogInfo("[Atelier-Icarus] [TierMatrix] START entity=" + eid + " pcId=" + c.PowerConsumerId + " tiers=T1,T2,T3,T4,T5 expectedWorkTicks=180,180,240,240,300");
                return;
            }
            PlanetFactory factory = GameMain.localPlanet == null ? null : GameMain.localPlanet.factory; if (factory == null || _matrixEntityId <= 0 || _matrixEntityId >= factory.entityPool.Length) return;
            CalibrationStationComponent comp; if (!factory.TryGetComponent(_matrixEntityId, out comp) || comp == null) throw new InvalidOperationException("matrix component vanished");
            StorageComponent storage = factory.factoryStorage.storagePool[factory.entityPool[_matrixEntityId].storageId];
            int tiersDone = comp.CompletedCount;
            if (tiersDone > _matrixJobIndex)
            {
                CalibrationTier tier = MatrixTiers[_matrixJobIndex];
                long workCalls = comp.UpdateCalls - _matrixBaselineCalls;
                int expected = MatrixExpectedTicks[_matrixJobIndex];
                int variants = CountMatrixOutputs(storage, out string samples);
                int occupiedOutputSlots = 0;
                foreach (var grid in storage.grids) if (grid.count > 0 && CalibrationRuntimeConfig.VariantIds.ContainsValue(grid.itemId)) occupiedOutputSlots++;
                int wrongTemplate = 0;
                if (_directionSelfTest) foreach (var kv in CalibrationRuntimeConfig.VariantIds) { int n = storage.GetItemCount(kv.Value); if (n > 0 && GearCatalog.Get(kv.Key).TemplateIndex != 2) wrongTemplate += n; }
                bool tierOk = tiersDone == _matrixJobIndex + 1 && workCalls == expected && comp.RngState != _matrixBaselineRng && variants == _matrixJobIndex + 1 && (!_directionSelfTest || wrongTemplate == 0) && storage.GetItemCount(_liveTestModuleId) == 0 && storage.GetItemCount(_liveTestDataId) == 0 && string.IsNullOrEmpty(comp.LastError);
                Logger.LogInfo("[Atelier-Icarus] [TierMatrix] JOB-" + tier + "-" + (tierOk ? "PASS" : "FAIL") + " completed=" + tiersDone + " workCalls=" + workCalls + " expected=" + expected + " rng=" + comp.RngState.ToString("X16") + " rngChanged=" + (comp.RngState != _matrixBaselineRng) + " outputs=" + variants + " occupiedOutputSlots=" + occupiedOutputSlots + " directionMode=" + (_directionSelfTest ? "TWK02-selected-gamma(2)" : "off-random-four") + " wrongTemplateOutputs=" + wrongTemplate + " samples=" + samples + " error=" + (comp.LastError ?? "none"));
                if (!tierOk) { CleanupMatrixTest(factory); return; }
                _matrixJobIndex++;
                if (_matrixJobIndex >= MatrixTiers.Length)
                {
                    Logger.LogInfo("[Atelier-Icarus] [TierMatrix] MATRIX-PASS jobs=5 expectedWorkTicks=180+180+240+240+300=1140 actualWorkCalls=" + comp.UpdateCalls + " totalOutputs=" + variants + " occupiedOutputSlots=" + occupiedOutputSlots + " directionMode=" + (_directionSelfTest ? "TWK02-selected-gamma(2)" : "off-random-four") + (_directionSetupLog == null ? "" : " directionSetup=[" + _directionSetupLog + "]") + " distinctSamples=" + samples + " finalRng=" + comp.RngState.ToString("X16") + " error=none");
                    CleanupMatrixTest(factory); return;
                }
                _matrixBaselineCalls = comp.UpdateCalls; _matrixBaselineRng = comp.RngState;
                SeedMatrixJob(storage, MatrixTiers[_matrixJobIndex]);
                return;
            }
            if (DateTime.UtcNow > _matrixDeadline) { Logger.LogWarning("[Atelier-Icarus] [TierMatrix] TIMEOUT jobIndex=" + _matrixJobIndex + " completed=" + comp.CompletedCount + " progress=" + comp.ProgressTicks + " updateCalls=" + comp.UpdateCalls + " powered=" + comp.LastPowered + " error=" + (comp.LastError ?? "none")); CleanupMatrixTest(factory); }
        }
        private void SeedMatrixJob(StorageComponent storage, CalibrationTier tier)
        {
            _liveTestModuleId = CalibrationRuntimeConfig.ModuleIds["photon_lance"]; _liveTestDataId = CalibrationRuntimeConfig.DataIds[tier]; int rem;
            if (storage.AddItem(_liveTestModuleId, 1, 0, out rem, false) != 1 || storage.AddItem(_liveTestDataId, 1, 0, out rem, false) != 1) throw new InvalidOperationException("matrix seed storage failed for " + tier);
        }
        private static int CountMatrixOutputs(StorageComponent storage, out string samples)
        {
            int total = 0; samples = "";
            foreach (var kv in CalibrationRuntimeConfig.VariantIds) { int n = storage.GetItemCount(kv.Value); if (n > 0) { total += n; if (samples.Length > 0) samples += ","; samples += kv.Key + "x" + n; } }
            return total;
        }
        private void CleanupMatrixTest(PlanetFactory factory)
        {
            try { if (_matrixEntityId > 0) factory.RemoveEntityWithComponents(_matrixEntityId, false); Logger.LogInfo("[Atelier-Icarus] [TierMatrix] cleanup removed temporary entity=" + _matrixEntityId); } catch (Exception ex) { Logger.LogWarning("[Atelier-Icarus] [TierMatrix] cleanup failed: " + ex.Message); }
            PluginSaveState directionState = AtelierIcarusPlugin.RuntimeTalentState;
            if (_directionSelfTest && directionState != null)
            {
                if (_directionAddedNativeKey)
                {
                    AtelierTalentTechRegistration.NativeTalentSpec keySpec = AtelierTalentTechRegistration.Specs.First(x => x.NodeId == DirectionalCalibrationPolicy.RequiredKeyId);
                    GameMain.history.techStates[keySpec.PreferredId] = _directionOriginalNativeKey; AtelierNativeTalentSnapshot.Refresh(GameMain.history, true); _directionAddedNativeKey = false;
                }
                directionState.calibrationTemplate = _directionOriginalTemplate;
                Logger.LogInfo("[Atelier-Icarus] [TierMatrix] restored talent state after direction test: nativeTWK02Effective=" + (AtelierNativeTalentSnapshot.Alchemy.TWK02 != 0) + "; selectedTemplate=" + directionState.calibrationTemplate + "; stateHash=" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(directionState));
            }
            _matrixEntityId = 0; _matrixFinished = true;
        }
        private void FullOutputSelfTestUpdate()
        {
            if (!CalibrationRuntimeConfig.Resolved || !GameMain.isRunning || GameMain.localPlanet == null || GameMain.localPlanet.factory == null) return;
            PlanetFactory factory = GameMain.localPlanet.factory;
            if (!_fullOutputStarted)
            {
                if (GameMain.mainPlayer == null) return;
                int stationId = CalibrationRuntimeConfig.StationItemId; ItemProto item = LDB.items.Select(stationId);
                Vector3 p = GameMain.mainPlayer.position; Vector3 up = p.normalized; Vector3 fwd = Vector3.ProjectOnPlane(GameMain.mainPlayer.forward, up).normalized; if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.Cross(up, Vector3.right).normalized;
                Vector3 spot = (p + fwd * 14f).normalized * (GameMain.localPlanet.realRadius + 0.2f);
                EntityData ed = default(EntityData); ed.protoId = (short)stationId; ed.modelIndex = (short)item.ModelIndex; ed.pos = spot; ed.rot = Quaternion.LookRotation(fwd, up); ed.alt = spot.magnitude; ed.localized = true;
                int eid = factory.AddEntityDataWithComponents(ed, 0); if (eid <= 0) throw new InvalidOperationException("full-output spawn failed");
                _fullOutputEntityId = eid; EntityData ent = factory.entityPool[eid]; StorageComponent st = factory.factoryStorage.storagePool[ent.storageId]; CalibrationStationComponent c;
                if (!factory.TryGetComponent(eid, out c) || c == null) throw new InvalidOperationException("full-output component not attached");
                _liveTestModuleId = CalibrationRuntimeConfig.ModuleIds["photon_lance"]; _liveTestDataId = CalibrationRuntimeConfig.DataIds[CalibrationTier.T1]; int rem;
                if (st.AddItem(_liveTestModuleId, 1, 0, out rem, false) != 1 || st.AddItem(_liveTestDataId, 1, 0, out rem, false) != 1) throw new InvalidOperationException("full-output required input seed failed");
                var candidates = new List<int>();
                foreach (var kv in CalibrationRuntimeConfig.ModuleIds) if (kv.Value != _liveTestModuleId) candidates.Add(kv.Value);
                foreach (var kv in CalibrationRuntimeConfig.DataIds) if (kv.Value != _liveTestDataId) candidates.Add(kv.Value);
                candidates.Add(CalibrationRuntimeConfig.BossEssenceId);
                candidates.AddRange(new[] { 1101, 1103, 1104, 1105, 1106, 1107, 1109, 1110, 1111, 1112, 1203, 1204, 1301, 1303, 1402, 1404, 1405, 1406, 1407, 1408 });
                _fullOutputCapacity = st.size; _fullOutputFilled = 0;
                foreach (int filler in candidates)
                {
                    int added = st.AddItem(filler, 1, 0, out rem, false);
                    if (added != 1) break;
                    _fullOutputFilled++;
                    if (_fullOutputFillerFreed == 0 && filler != _liveTestModuleId && filler != _liveTestDataId) _fullOutputFillerFreed = filler;
                }
                int occupied = 0; foreach (var g in st.grids) if (g.count > 0) occupied++;
                _fullOutputStarted = true; _fullOutputBaselineCalls = c.UpdateCalls; _fullOutputDeadline = DateTime.UtcNow.AddSeconds(35); _lastDrivenGameTick = GameMain.gameTick;
                Logger.LogInfo("[Atelier-Icarus] [FullOutput] START entity=" + eid + " pcId=" + c.PowerConsumerId + " storageSize=" + st.size + " occupiedSlots=" + occupied + " fillerAdded=" + _fullOutputFilled + " fillerToFree=" + _fullOutputFillerFreed + " module=" + _liveTestModuleId + "x1 data=" + _liveTestDataId + "x1 expectedFullAtTick=180 holdExtra=60");
                return;
            }
            if (_fullOutputEntityId <= 0 || _fullOutputEntityId >= factory.entityPool.Length) return;
            CalibrationStationComponent comp; if (!factory.TryGetComponent(_fullOutputEntityId, out comp) || comp == null) throw new InvalidOperationException("full-output component vanished");
            StorageComponent storage = factory.factoryStorage.storagePool[factory.entityPool[_fullOutputEntityId].storageId];
            if (_fullOutputPhase == 0)
            {
                long calls = comp.UpdateCalls - _fullOutputBaselineCalls;
                if (comp.CompletedCount > 0) { Logger.LogWarning("[Atelier-Icarus] [FullOutput] HOLD-FAIL completed early output while full"); CleanupFullOutputTest(factory); return; }
                if (calls >= 240 || DateTime.UtcNow > _fullOutputDeadline)
                {
                    int variants = CountMatrixOutputs(storage, out string samples);
                    bool hold = comp.CompletedCount == 0 && comp.ProgressTicks == 180 && comp.UpdateCalls - _fullOutputBaselineCalls >= 240 && comp.LastPowered && variants == 0 && storage.GetItemCount(_liveTestModuleId) == 1 && storage.GetItemCount(_liveTestDataId) == 1 && string.IsNullOrEmpty(comp.LastError);
                    Logger.LogInfo("[Atelier-Icarus] [FullOutput] HOLD-" + (hold ? "PASS" : "FAIL") + " updateCalls=" + comp.UpdateCalls + " deltaCalls=" + calls + " progress=" + comp.ProgressTicks + " completed=" + comp.CompletedCount + " powered=" + comp.LastPowered + " leftModule=" + storage.GetItemCount(_liveTestModuleId) + " leftData=" + storage.GetItemCount(_liveTestDataId) + " outputs=" + variants + " samples=" + samples + " error=" + (comp.LastError ?? "none"));
                    if (!hold) { CleanupFullOutputTest(factory); return; }
                    int inc; int removed = storage.TakeItem(_fullOutputFillerFreed, 1, out inc);
                    if (removed != 1) throw new InvalidOperationException("full-output failed to free filler slot");
                    int occupiedAfter = 0; foreach (var g in storage.grids) if (g.count > 0) occupiedAfter++;
                    _fullOutputPhase = 1; _fullOutputBaselineCalls = comp.UpdateCalls; _fullOutputDeadline = DateTime.UtcNow.AddSeconds(15);
                    Logger.LogInfo("[Atelier-Icarus] [FullOutput] FREED-SLOT filler=" + _fullOutputFillerFreed + " removed=" + removed + " occupiedSlots=" + occupiedAfter + " baselineCalls=" + _fullOutputBaselineCalls);
                }
                return;
            }
            if (comp.CompletedCount >= 1)
            {
                int variants = CountMatrixOutputs(storage, out string samples); long deltaCalls = comp.UpdateCalls - _fullOutputBaselineCalls;
                bool pass = comp.CompletedCount == 1 && comp.ProgressTicks == 0 && deltaCalls == 1 && variants == 1 && storage.GetItemCount(_liveTestModuleId) == 0 && storage.GetItemCount(_liveTestDataId) == 0 && storage.GetItemCount(_fullOutputFillerFreed) == 0 && comp.RngState == 0x44DA53DEC8EB16D8UL && string.IsNullOrEmpty(comp.LastError);
                Logger.LogInfo("[Atelier-Icarus] [FullOutput] RELEASE-" + (pass ? "PASS" : "FAIL") + " workCallsAfterSlotFreed=" + deltaCalls + " expected=1 completed=" + comp.CompletedCount + " progress=" + comp.ProgressTicks + " leftModule=" + storage.GetItemCount(_liveTestModuleId) + " leftData=" + storage.GetItemCount(_liveTestDataId) + " outputVariants=" + variants + " samples=" + samples + " rng=" + comp.RngState.ToString("X16") + " error=" + (comp.LastError ?? "none"));
                CleanupFullOutputTest(factory);
            }
            else if (DateTime.UtcNow > _fullOutputDeadline) { Logger.LogWarning("[Atelier-Icarus] [FullOutput] RELEASE-TIMEOUT progress=" + comp.ProgressTicks + " completed=" + comp.CompletedCount + " updateCalls=" + comp.UpdateCalls + " error=" + (comp.LastError ?? "none")); CleanupFullOutputTest(factory); }
        }
        private void CleanupFullOutputTest(PlanetFactory factory)
        {
            try { if (_fullOutputEntityId > 0) factory.RemoveEntityWithComponents(_fullOutputEntityId, false); Logger.LogInfo("[Atelier-Icarus] [FullOutput] cleanup removed temporary entity=" + _fullOutputEntityId); } catch (Exception ex) { Logger.LogWarning("[Atelier-Icarus] [FullOutput] cleanup failed: " + ex.Message); }
            _fullOutputEntityId = 0; _fullOutputFinished = true;
        }
        private void TalentBackendSelfTestUpdate()
        {
            if (!CalibrationRuntimeConfig.Resolved || !TalentRuntimeConfig.Resolved || !GameMain.isRunning || GameMain.mainPlayer == null || GameMain.mainPlayer.package == null) return;
            PluginSaveState s = AtelierIcarusPlugin.RuntimeTalentState; if (s == null) throw new InvalidOperationException("runtime talent state missing");
            int origPoints = s.talentPoints; int origTemplate = s.calibrationTemplate;
            var origRanks = s.normalRanks == null ? new Dictionary<string, int>() : new Dictionary<string, int>(s.normalRanks);
            var origUnlocked = s.unlockedKeys == null ? new List<string>() : new List<string>(s.unlockedKeys);
            int prismId = TalentRuntimeConfig.AlchemyKeyItemIds["key.alch.calibration_prism"]; int tuningId = TalentRuntimeConfig.AlchemyKeyItemIds["key.alch.tuning_crystal"];
            int origPrism = GameMain.mainPlayer.package.GetItemCount(prismId); int origTuning = GameMain.mainPlayer.package.GetItemCount(tuningId);
            AtelierTalentTechRegistration.NativeTalentSpec nativeTwk02 = AtelierTalentTechRegistration.Specs.First(x => x.NodeId == "TWK02");
            bool nativeTwk02Existed = GameMain.history.techStates.ContainsKey(nativeTwk02.PreferredId); TechState nativeTwk02Original = GameMain.history.TechState(nativeTwk02.PreferredId); bool nativeTwk02FixtureActive = false;
            _talentBackendTestDone = true;
            try
            {
                // In-memory only: establish a clean known ledger for negative/positive command checks. Restored below.
                s.talentPoints = 0; s.normalRanks = new Dictionary<string, int>(StringComparer.Ordinal); s.unlockedKeys = new List<string>(); s.calibrationTemplate = DirectionalCalibrationPolicy.RandomTemplate;
                string insufficient = Host.AllocateAlchemyNormal("TW04 1");
                s.talentPoints = 10;
                string invalidLevel = Host.AllocateAlchemyNormal("TW04 0");
                string overRank = Host.AllocateAlchemyNormal("TW04 4");
                string keyAsNormal = Host.AllocateAlchemyNormal("TWK02 1");
                string missingPrereqItem = Host.UnlockAlchemyKey("TWK02");
                int rem; int addTune = GameMain.mainPlayer.package.AddItem(tuningId, 1, 0, out rem); if (addTune != 1) throw new InvalidOperationException("could not seed tuning key item for negative prerequisite test");
                string failedPrereq = Host.UnlockAlchemyKey("TK01");
                bool noConsumeOnFail = GameMain.mainPlayer.package.GetItemCount(tuningId) == origTuning + 1 && !s.unlockedKeys.Contains("TK01");
                int inc; GameMain.mainPlayer.package.TakeItem(tuningId, 1, out inc);
                string alloc04 = Host.AllocateAlchemyNormal("TW04 2"); string alloc05 = Host.AllocateAlchemyNormal("TW05 1");
                string tooMany = Host.AllocateAlchemyNormal("TW06 1");
                bool pointsOk = s.talentPoints == 7 && s.normalRanks.ContainsKey("TW04") && s.normalRanks["TW04"] == 2 && s.normalRanks.ContainsKey("TW05") && s.normalRanks["TW05"] == 1;
                int addPrism = GameMain.mainPlayer.package.AddItem(prismId, 1, 0, out rem); if (addPrism != 1) throw new InvalidOperationException("could not seed calibration prism for unlock test");
                string unlock = Host.UnlockAlchemyKey("TWK02");
                bool unlockOk = s.unlockedKeys.Contains("TWK02") && GameMain.mainPlayer.package.GetItemCount(prismId) == origPrism && s.talentPoints == 7;
                var nativeTwk02Fixture = nativeTwk02Original; nativeTwk02Fixture.maxLevel = Math.Max(1, nativeTwk02.MaxLevel); nativeTwk02Fixture.curLevel = nativeTwk02Fixture.maxLevel; nativeTwk02Fixture.unlocked = true;
                GameMain.history.techStates[nativeTwk02.PreferredId] = nativeTwk02Fixture; AtelierNativeTalentSnapshot.Refresh(GameMain.history); nativeTwk02FixtureActive = true;
                string direction = Host.SelectCalibrationTemplate("gamma");
                if (nativeTwk02Existed) GameMain.history.techStates[nativeTwk02.PreferredId] = nativeTwk02Original; else GameMain.history.techStates.Remove(nativeTwk02.PreferredId);
                AtelierNativeTalentSnapshot.Refresh(GameMain.history); nativeTwk02FixtureActive = false;
                var roundTrip = TalentPersistence.Load(s);
                bool loadOk = roundTrip.AllocatedRank("TW04") == 2 && roundTrip.AllocatedRank("TW05") == 1 && roundTrip.IsAlchemyKeyUnlocked("TWK02") && DirectionalCalibrationPolicy.IsKeyUnlocked(roundTrip) && s.calibrationTemplate == 2;
                string reset = Host.ResetTalents(null); var afterReset = TalentPersistence.Load(s);
                bool resetOk = reset.StartsWith("ok=reset") && s.talentPoints == 10 && afterReset.NormalRanks.Count == 0 && afterReset.IsAlchemyKeyUnlocked("TWK02") && DirectionalCalibrationPolicy.IsKeyUnlocked(afterReset) && afterReset.EffectiveRank("TWK02") == 1;
                string resetAgain = Host.ResetTalents(null); bool resetIdempotent = resetAgain.Contains("refunded=0") && s.talentPoints == 10 && TalentPersistence.Load(s).IsAlchemyKeyUnlocked("TWK02");
                bool pass = insufficient.StartsWith("error=insufficient_points") && invalidLevel.StartsWith("error=invalid_levels") && overRank.StartsWith("error=max_rank") && keyAsNormal.StartsWith("error=unknown_or_key_node") && missingPrereqItem.StartsWith("error=missing_key_item") && failedPrereq.StartsWith("error=prerequisite_or_consumption") && noConsumeOnFail && alloc04.StartsWith("ok=allocated") && alloc05.StartsWith("ok=allocated") && tooMany.StartsWith("error=unknown_or_key_node") && pointsOk && unlockOk && direction.StartsWith("calibrationTemplate=2") && loadOk && resetOk && resetIdempotent;
                Logger.LogInfo("[Atelier-Icarus] [TalentBackendTest] " + (pass ? "PASS" : "FAIL") + " insufficient=[" + insufficient + "] invalidLevel=[" + invalidLevel + "] overRank=[" + overRank + "] keyAsNormal=[" + keyAsNormal + "] missingItem=[" + missingPrereqItem + "] failedPrereq=[" + failedPrereq + "] noConsumeOnFail=" + noConsumeOnFail + " alloc04=[" + alloc04 + "] alloc05=[" + alloc05 + "] tooMany=[" + tooMany + "] pointsOk=" + pointsOk + " prismSeeded=" + addPrism + " unlock=[" + unlock + "] unlockOk=" + unlockOk + " direction=[" + direction + "] adapterRoundTrip=" + loadOk + " reset=[" + reset + "] resetOk=" + resetOk + " resetAgain=[" + resetAgain + "] resetIdempotent=" + resetIdempotent);
            }
            finally
            {
                if (nativeTwk02FixtureActive) { if (nativeTwk02Existed) GameMain.history.techStates[nativeTwk02.PreferredId] = nativeTwk02Original; else GameMain.history.techStates.Remove(nativeTwk02.PreferredId); AtelierNativeTalentSnapshot.Refresh(GameMain.history); }
                int inc;
                while (GameMain.mainPlayer.package.GetItemCount(prismId) > origPrism) GameMain.mainPlayer.package.TakeItem(prismId, 1, out inc);
                while (GameMain.mainPlayer.package.GetItemCount(tuningId) > origTuning) GameMain.mainPlayer.package.TakeItem(tuningId, 1, out inc);
                s.talentPoints = origPoints; s.normalRanks = origRanks; s.unlockedKeys = origUnlocked; s.calibrationTemplate = origTemplate;
                Logger.LogInfo("[Atelier-Icarus] [TalentBackendTest] RESTORED points=" + s.talentPoints + " TW04=" + (s.normalRanks.ContainsKey("TW04") ? s.normalRanks["TW04"] : 0) + " TW05=" + (s.normalRanks.ContainsKey("TW05") ? s.normalRanks["TW05"] : 0) + " TWK02=" + s.unlockedKeys.Contains("TWK02") + " template=" + s.calibrationTemplate + " prismInventory=" + GameMain.mainPlayer.package.GetItemCount(prismId) + " tuningInventory=" + GameMain.mainPlayer.package.GetItemCount(tuningId));
            }
        }
        private void TalentLevelEventSelfTestUpdate()
        {
            if (!CalibrationRuntimeConfig.Resolved || !GameMain.isRunning) return;
            PluginSaveState s = AtelierIcarusPlugin.RuntimeTalentState; if (s == null) throw new InvalidOperationException("runtime talent state missing");
            int origPoints = s.talentPoints, origLevel = s.mechaLevel;
            var origRanks = s.normalRanks == null ? new Dictionary<string, int>() : new Dictionary<string, int>(s.normalRanks);
            var origUnlocked = s.unlockedKeys == null ? new List<string>() : new List<string>(s.unlockedKeys);
            _talentLevelTestDone = true;
            try
            {
                s.talentPoints = 0; s.mechaLevel = 1; s.normalRanks = new Dictionary<string, int>(StringComparer.Ordinal); s.unlockedKeys = new List<string>();
                string invalid = Host.AdvanceMechaLevel("abc"); string zero = Host.AdvanceMechaLevel("0");
                string to5 = Host.AdvanceMechaLevel("5");
                bool level5Ok = s.mechaLevel == 5 && s.talentPoints == 6;
                string repeat5 = Host.AdvanceMechaLevel("5");
                bool repeatOk = s.mechaLevel == 5 && s.talentPoints == 6;
                string decrease = Host.AdvanceMechaLevel("4");
                bool decreaseOk = decrease.StartsWith("error=level_cannot_decrease") && s.mechaLevel == 5 && s.talentPoints == 6;
                string to100 = Host.AdvanceMechaLevel("100");
                bool level100Ok = s.mechaLevel == 100 && s.talentPoints == 129;
                string above = Host.AdvanceMechaLevel("101");
                bool noCapOk = s.mechaLevel == 101 && s.talentPoints == 130;
                var fresh = new TalentState(); int init1 = LevelPointLedger.InitializeNewSaveAtLevelOne(fresh); int initAgain = LevelPointLedger.InitializeNewSaveAtLevelOne(fresh);
                bool initOk = init1 == 1 && initAgain == 0 && fresh.TalentPoints == 1 && fresh.MechaLevel == 1;
                var loaded = TalentPersistence.Load(s);
                bool roundTrip = loaded.MechaLevel == 101 && loaded.TalentPoints == 130;
                bool pass = invalid.StartsWith("error=invalid_level") && zero.StartsWith("error=invalid_level") && to5.StartsWith("ok=level") && level5Ok && repeat5.Contains("awardedPoints=0") && repeatOk && decreaseOk && to100.Contains("awardedPoints=123") && level100Ok && above.Contains("requested=101") && noCapOk && initOk && roundTrip;
                Logger.LogInfo("[Atelier-Icarus] [TalentLevelTest] " + (pass ? "PASS" : "FAIL") + " invalid=[" + invalid + "] zero=[" + zero + "] to5=[" + to5 + "] level5Ok=" + level5Ok + " repeat5=[" + repeat5 + "] repeatNoDoubleGrant=" + repeatOk + " decrease=[" + decrease + "] decreaseRejected=" + decreaseOk + " to100=[" + to100 + "] level100Ok=" + level100Ok + " above=[" + above + "] noCapAt101=" + noCapOk + " newSaveInit=" + init1 + " initAgain=" + initAgain + " initOk=" + initOk + " adapterRoundTrip=" + roundTrip + " legacyConversion=" + LevelPointLedger.LegacyTechConversionPoints);
            }
            finally
            {
                s.talentPoints = origPoints; s.mechaLevel = origLevel; s.normalRanks = origRanks; s.unlockedKeys = origUnlocked;
                Logger.LogInfo("[Atelier-Icarus] [TalentLevelTest] RESTORED level=" + s.mechaLevel + " points=" + s.talentPoints + " ranks=" + s.normalRanks.Count + " unlocked=" + s.unlockedKeys.Count);
            }
        }
        private void TalentMilestoneBackendSelfTestUpdate()
        {
            if (!CalibrationRuntimeConfig.Resolved || !GameMain.isRunning) return;
            PluginSaveState s = AtelierIcarusPlugin.RuntimeTalentState; if (s == null) throw new InvalidOperationException("runtime talent state missing");
            int origPoints = s.talentPoints, origGranted = s.milestonePointsGranted, origLevel = s.mechaLevel;
            _talentMilestoneTestDone = true;
            try
            {
                s.talentPoints = 0; s.milestonePointsGranted = 0; s.mechaLevel = 1;
                string bad = Host.UpdateMilestonePoints("abc"); string neg = Host.UpdateMilestonePoints("-1");
                string m5 = Host.UpdateMilestonePoints("5"); bool fiveOk = s.milestonePointsGranted == 5 && s.talentPoints == 5;
                string m5repeat = Host.UpdateMilestonePoints("5"); bool repeatOk = s.milestonePointsGranted == 5 && s.talentPoints == 5;
                string m3lower = Host.UpdateMilestonePoints("3"); bool lowerOk = s.milestonePointsGranted == 5 && s.talentPoints == 5;
                string m10 = Host.UpdateMilestonePoints("10"); bool tenOk = s.milestonePointsGranted == 10 && s.talentPoints == 10;
                string m12 = Host.UpdateMilestonePoints("12"); bool capOk = s.milestonePointsGranted == 10 && s.talentPoints == 10;
                string lv50 = Host.AdvanceMechaLevel("50"); bool combined = s.mechaLevel == 50 && s.talentPoints == 79;
                var loaded = TalentPersistence.Load(s); bool roundTrip = loaded.MilestonePointsGranted == 10 && loaded.TalentPoints == 79 && loaded.MechaLevel == 50;
                bool pass = bad.StartsWith("error=invalid_milestone_total") && neg.StartsWith("error=invalid_milestone_total") && m5.Contains("awardedPoints=5") && fiveOk && m5repeat.Contains("awardedPoints=0") && repeatOk && m3lower.Contains("awardedPoints=0") && m3lower.Contains("grantedAfter=5") && lowerOk && m10.Contains("awardedPoints=5") && tenOk && m12.Contains("awardedPoints=0") && capOk && lv50.StartsWith("ok=level") && combined && roundTrip;
                Logger.LogInfo("[Atelier-Icarus] [TalentMilestoneTest] " + (pass ? "PASS" : "FAIL") + " invalid=[" + bad + "] negative=[" + neg + "] to5=[" + m5 + "] repeat5=[" + m5repeat + "] lower3=[" + m3lower + "] to10=[" + m10 + "] over12=[" + m12 + "] level50=[" + lv50 + "] reachableKnown79=" + combined + " adapterRoundTrip=" + roundTrip);
            }
            finally
            {
                s.talentPoints = origPoints; s.milestonePointsGranted = origGranted; s.mechaLevel = origLevel;
                Logger.LogInfo("[Atelier-Icarus] [TalentMilestoneTest] RESTORED level=" + s.mechaLevel + " points=" + s.talentPoints + " milestones=" + s.milestonePointsGranted);
            }
        }
        private void EquipmentBackendSelfTestUpdate()
        {
            _equipmentTestDone = true; PluginSaveState s = AtelierIcarusPlugin.RuntimeTalentState; if (s == null) throw new InvalidOperationException("runtime state missing");
            string[] original = s.loadout == null ? new string[5] : (string[])s.loadout.Clone();
            var originalRanks = s.normalRanks == null ? new Dictionary<string, int>() : new Dictionary<string, int>(s.normalRanks);
            var originalGearBonuses = s.gearBonuses == null ? new Dictionary<string, int>() : new Dictionary<string, int>(s.gearBonuses);
            try
            {
                s.loadout = new string[5]; s.normalRanks = new Dictionary<string, int>(StringComparer.Ordinal); s.gearBonuses = new Dictionary<string, int>(StringComparer.Ordinal); var chosen = new GearVariant[5];
                for (int slot = 0; slot < 5; slot++)
                {
                    GearSlot gs = (GearSlot)slot; chosen[slot] = GearCatalog.Variants.First(v => v.Slot == gs);
                    string r = Host.EquipGear(chosen[slot].StableKey);
                    if (!r.StartsWith("ok=equipped") || s.loadout[slot] != chosen[slot].StableKey) throw new InvalidOperationException("equip failed slot " + slot + ": " + r);
                }
                string status = Host.EquipmentStatus(); EquipLoadout loaded = EngineHost.LoadLoadout(s); var bonuses = loaded.ComputeNodeBonuses();
                bool capOk = bonuses.Values.All(v => v > 0 && v <= 3);
                string replace = Host.EquipGear(chosen[0].StableKey); bool replaceOk = replace.Contains("previous=" + chosen[0].StableKey);
                string remove = Host.UnequipGear("armor"); bool removeOk = s.loadout[3] == null && remove.Contains("previous=" + chosen[3].StableKey);
                var finalBonuses = EngineHost.LoadLoadout(s).ComputeNodeBonuses();
                string allocatedNode = finalBonuses.Keys.OrderBy(k => k, StringComparer.Ordinal).First(); string unallocatedNode = finalBonuses.Keys.OrderBy(k => k, StringComparer.Ordinal).Last();
                s.normalRanks[allocatedNode] = 1; Host.EquipGear(chosen[0].StableKey);
                TalentState effectiveState = TalentPersistence.Load(s); int allocEff = effectiveState.EffectiveRank(allocatedNode), unallocEff = effectiveState.EffectiveRank(unallocatedNode); int expectedAlloc = Math.Min(6, 1 + finalBonuses[allocatedNode]);
                bool effectiveOk = allocEff == expectedAlloc && allocEff == 2 && unallocEff == 0 && effectiveState.AllocatedRank(unallocatedNode) == 0 && effectiveState.GearBonuses.Count == finalBonuses.Count;
                PluginSaveState copy = new PluginSaveState(); using (var ms = new System.IO.MemoryStream()) { PluginStateCodec.Export(new BinaryWriter(ms, System.Text.Encoding.UTF8, true), s); ms.Position = 0; bool imported = PluginStateCodec.Import(new BinaryReader(ms), copy); bool same = imported && copy.loadout.Length == 5; for (int i = 0; i < 5; i++) same &= copy.loadout[i] == s.loadout[i]; var copyLoaded = EngineHost.LoadLoadout(copy); bool bonusSame = copyLoaded.ComputeNodeBonuses().Count == finalBonuses.Count && copyLoaded.ComputeNodeBonuses().All(kv => finalBonuses.TryGetValue(kv.Key, out int n) && n == kv.Value); bool pass = same && bonusSame && status.Contains("equipped=5") && capOk && replaceOk && removeOk; Logger.LogInfo("[Atelier-Icarus] [EquipmentBackendTest] " + (pass ? "PASS" : "FAIL") + " equipped5=true nodeBonusCapOk=" + capOk + " bonusesBeforeUnequip=" + string.Join(",", bonuses.OrderBy(k => k.Key).Select(k => k.Key + "+" + k.Value)) + " retentionAfterArmorUnequip=" + bonuses.Count + "->" + finalBonuses.Count + " replacementPreviousOk=" + replaceOk + " unequipArmorOk=" + removeOk + " codecRoundTrip=" + same + " bonusesRoundTrip=" + bonusSame + " status=[" + status + "]"); }
                bool effectivePass = effectiveOk && s.gearBonuses.Count == finalBonuses.Count; Logger.LogInfo("[Atelier-Icarus] [EquipmentEffectiveTest] " + (effectivePass ? "PASS" : "FAIL") + " allocatedNode=" + allocatedNode + " allocated=1 gear=" + finalBonuses[allocatedNode] + " effective=" + allocEff + " expected=" + expectedAlloc + " unallocatedNode=" + unallocatedNode + " unallocatedEffective=" + unallocEff + " persistedGearBonuses=" + s.gearBonuses.Count + " hostProbe=[" + Host.EquipmentEffectiveRank(allocatedNode) + "]");
            }
            finally { s.loadout = original; s.normalRanks = originalRanks; s.gearBonuses = originalGearBonuses; Logger.LogInfo("[Atelier-Icarus] [EquipmentBackendTest] RESTORED loadout=" + string.Join(",", s.loadout.Select(x => x ?? "empty")) + " ranks=" + s.normalRanks.Count + " gearBonuses=" + s.gearBonuses.Count); }
        }
        private void ObserveTalentTechSpike()
        {
            if (!GameMain.isRunning || GameMain.gameTick <= 20 || GameMain.history == null || GameMain.mainPlayer == null || GameMain.mainPlayer.package == null || AtelierTalentTechRegistration.TalentPointRuntimeId <= 0) return;
            TechState state = GameMain.history.TechState(AtelierTalentTechRegistration.Tw04PreferredId);
            int count = GameMain.mainPlayer.package.GetItemCount(AtelierTalentTechRegistration.TalentPointRuntimeId);
            Mecha mecha = GameMain.mainPlayer.mecha; MechaLab lab = mecha == null ? null : mecha.lab;
            int labPoints = lab == null || lab.itemPoints == null ? -1 : lab.itemPoints.GetCount(AtelierTalentTechRegistration.TalentPointRuntimeId);
            int currentTech = GameMain.history.currentTech;
            if (state.curLevel == _lastObservedTalentTw04Level && state.unlocked == _lastObservedTalentTw04Unlocked && count == _lastObservedTalentPointCount && labPoints == _lastObservedTalentLabPoints && currentTech == _lastObservedTalentCurrentTech) return;
            if (_talentSpikeOriginalPackageSize > 0 && count == 0 && labPoints <= 0 && state.curLevel >= 1 && GameMain.mainPlayer.package.size != _talentSpikeOriginalPackageSize)
            {
                int restoreFrom = GameMain.mainPlayer.package.size; GameMain.mainPlayer.package.SetSize(_talentSpikeOriginalPackageSize);
                Logger.LogInfo("[Atelier-Icarus] [TalentTechSpike] SEED-RESTORE-SIZE from=" + restoreFrom + " to=" + _talentSpikeOriginalPackageSize + " afterResearchLevel=" + state.curLevel);
                _talentSpikeOriginalPackageSize = -1;
            }
            _lastObservedTalentTw04Level = state.curLevel; _lastObservedTalentTw04Unlocked = state.unlocked; _lastObservedTalentPointCount = count; _lastObservedTalentLabPoints = labPoints; _lastObservedTalentCurrentTech = currentTech;
            int[] queue = GameMain.history.techQueue ?? new int[0]; string q = string.Join(",", queue.Where(x => x > 0).Take(8));
            Logger.LogInfo("[Atelier-Icarus] [TalentTechSpike] OBSERVE tw04TechId=" + AtelierTalentTechRegistration.Tw04PreferredId + " curLevel=" + state.curLevel + " maxLevel=" + state.maxLevel + " unlocked=" + state.unlocked + " hashUploaded=" + state.hashUploaded + " hashNeeded=" + state.hashNeeded + " talentPoint#=" + AtelierTalentTechRegistration.TalentPointRuntimeId + " inventoryCount=" + count + " currentTech=" + currentTech + " queue=[" + q + "] labPoints9139=" + labPoints + " researchPower=" + (mecha == null ? "null" : mecha.researchPower.ToString("0.###")) + " source=nativeTechState+realPackage+MechaLabBuffer");
        }
        private void TalentTechSpikeSeedUpdate()
        {
            _talentTechSpikeSeedDone = true; var pkg = GameMain.mainPlayer.package; int id = AtelierTalentTechRegistration.TalentPointRuntimeId; int remain;
            TechProto proto = LDB.techs.Select(AtelierTalentTechRegistration.Tw04PreferredId);
            bool nativeStateAlreadyPresent = GameMain.history.techStates.ContainsKey(AtelierTalentTechRegistration.Tw04PreferredId);
            if (!nativeStateAlreadyPresent && proto != null)
            {
                // Test-only emulation of new-save initialization for this unsupported legacy archive.
                // It installs only the untouched zero-progress state; it never consumes items or advances levels.
                GameMain.history.techStates[proto.ID] = new TechState(false, proto.Level, proto.MaxLevel, 0L, proto.GetHashNeeded(proto.Level), 0);
                Logger.LogInfo("[Atelier-Icarus] [TalentTechSpike] SEED-INIT-MISSING-STATE techId=" + proto.ID + " level=" + proto.Level + " maxLevel=" + proto.MaxLevel + " hashNeeded=" + proto.GetHashNeeded(proto.Level) + " (unsupported legacy archive emulation only)");
            }
            int added = pkg.AddItem(id, _talentTechSpikeGrantCount, 0, out remain, false);
            if (added == 0)
            {
                int originalSize = pkg.size; pkg.SetSize(originalSize + _talentTechSpikeGrantCount + 4); _talentSpikeOriginalPackageSize = originalSize;
                added = pkg.AddItem(id, _talentTechSpikeGrantCount, 0, out remain, false);
                Logger.LogInfo("[Atelier-Icarus] [TalentTechSpike] SEED-RESIZE-TEST-ONLY original=" + originalSize + " expanded=" + pkg.size + " addedAfterResize=" + added);
            }
            Logger.LogInfo("[Atelier-Icarus] [TalentTechSpike] SEED added=" + added + " itemId=" + id + " inventoryCount=" + pkg.GetItemCount(id) + " purpose=real-backpack manual research probe");
        }
        private void EnsureInitialTalentPointItemGrant()
        {
            PluginSaveState save = AtelierIcarusPlugin.RuntimeTalentState; long tick = GameMain.gameTick; if (_lastTalentPointGrantRetryTick == tick) return; long previousAttempt = _lastTalentPointGrantRetryTick; _lastTalentPointGrantRetryTick = tick;
            int runtimeId = AtelierTalentTechRegistration.TalentPointRuntimeId; var pkg = GameMain.mainPlayer.package; int remain;
            int grant = AtelierTalentTechRegistration.InitialTalentPointItems; int added = pkg.AddItem(runtimeId, grant, 0, out remain, false);
            if (added == grant)
            {
                save.talentPointItemInitialized = true;
                Logger.LogInfo("[Atelier-Icarus] [TalentPointItem] INITIAL-GRANT added=" + added + " itemId=" + runtimeId + " inventoryCount=" + pkg.GetItemCount(runtimeId) + " idempotenceMarker=true source=normal-plugin-grant breakdown=level1Base1+openingGift1");
            }
            else if (added > 0)
            {
                if (save.talentPointItemsPending < 0) save.talentPointItemsPending = 0;
                save.talentPointItemsPending += grant - added; save.talentPointItemInitialized = true;
                Logger.LogWarning("[Atelier-Icarus] [TalentPointItem] INITIAL-GRANT-PARTIAL added=" + added + " shortfall=" + (grant - added) + " queuedPending=" + save.talentPointItemsPending + " itemId=" + runtimeId + " inventoryCount=" + pkg.GetItemCount(runtimeId) + " idempotenceMarker=true");
            }
            else if (previousAttempt < 0 || tick - previousAttempt >= 300) Logger.LogWarning("[Atelier-Icarus] [TalentPointItem] INITIAL-GRANT-PENDING added=" + added + " itemId=" + runtimeId + " reason=player-package-full-or-unavailable; will retry");
        }
        private void TalentItemLevelSelfTestUpdate()
        {
            _talentItemLevelSelfTestDone = true; PluginSaveState s = AtelierIcarusPlugin.RuntimeTalentState; var pkg = GameMain.mainPlayer.package; int id = AtelierTalentTechRegistration.TalentPointRuntimeId;
            int originalItemLevel = s.talentItemLevel, originalPending = s.talentPointItemsPending, originalInventory = pkg.GetItemCount(id);
            try
            {
                s.talentItemLevel = 1; s.talentPointItemsPending = 0;
                string decline = Host.GrantTalentItemsForLevel("0"); bool declineOk = decline.StartsWith("error=invalid_level_1_to_" + LevelPointLedger.MaxLevel) && s.talentItemLevel == 1 && s.talentPointItemsPending == 0;
                string to5 = Host.GrantTalentItemsForLevel("5"); int afterFirst = pkg.GetItemCount(id);
                int deliveredFirst = afterFirst - originalInventory; bool firstOk = to5.Contains("awardedItems=6") && deliveredFirst + s.talentPointItemsPending == 6 && deliveredFirst >= 0 && deliveredFirst <= 6;
                string repeat = Host.GrantTalentItemsForLevel("5");
                int afterRepeat = pkg.GetItemCount(id); bool repeatOk = repeat.Contains("awardedItems=0") && afterRepeat == afterFirst && s.talentItemLevel == 5;
                string decrease = Host.GrantTalentItemsForLevel("4"); bool decreaseOk = decrease.StartsWith("error=level_cannot_decrease") && s.talentItemLevel == 5;
                string to100 = Host.GrantTalentItemsForLevel("100"); int after100 = pkg.GetItemCount(id); int awarded100 = s.talentPointItemsPending + (after100 - originalInventory); bool capOk = to100.Contains("awardedItems=123") && awarded100 == 129 && s.talentItemLevel == 100;
                bool pass = declineOk && firstOk && repeatOk && decreaseOk && capOk;
                Logger.LogInfo("[Atelier-Icarus] [TalentItemLevelTest] " + (pass ? "PASS" : "FAIL") + " declineOk=" + declineOk + " to5=[" + to5 + "] firstOk=" + firstOk + " deliveredFirst=" + deliveredFirst + " repeat=[" + repeat + "] repeatOk=" + repeatOk + " decreaseOk=" + decreaseOk + " to100=[" + to100 + "] awardedTotalTo100=" + awarded100 + " expected129=" + capOk + " inventoryNow=" + after100);
            }
            finally
            {
                int remove = pkg.GetItemCount(id) - originalInventory; if (remove > 0) { int inc; pkg.TakeItem(id, remove, out inc); }
                s.talentItemLevel = originalItemLevel; s.talentPointItemsPending = originalPending;
                Logger.LogInfo("[Atelier-Icarus] [TalentItemLevelTest] RESTORED itemLevel=" + s.talentItemLevel + " pending=" + s.talentPointItemsPending + " inventory=" + pkg.GetItemCount(id));
            }
        }
        private void TalentExperienceSelfTestUpdate()
        {
            _talentXpSelfTestDone = true; var s = AtelierIcarusPlugin.RuntimeTalentState; var pkg = GameMain.mainPlayer.package; int id = AtelierTalentTechRegistration.TalentPointRuntimeId;
            int origXp = s.talentExperience, origLevel = s.talentItemLevel, origPending = s.talentPointItemsPending, origInventory = pkg.GetItemCount(id);
            try
            {
                s.talentExperience = 0; s.talentItemLevel = 1; s.talentPointItemsPending = 0;
                string r100 = Host.AddTalentExperienceAmount(TalentExperienceLedger.ResearchExperience); int inv100 = pkg.GetItemCount(id);
                bool ok100 = s.talentExperience == 100 && TalentExperienceLedger.LevelForExperience(s.talentExperience) == 2 && s.talentItemLevel == 2 && (inv100 - origInventory) + s.talentPointItemsPending == 1 && r100.Contains("awardedItems=1");
                string r135 = Host.AddTalentExperienceAmount(135); int inv235 = pkg.GetItemCount(id);
                bool ok235 = s.talentExperience == 235 && TalentExperienceLedger.LevelForExperience(s.talentExperience) == 3 && s.talentItemLevel == 3 && (inv235 - origInventory) + s.talentPointItemsPending == 2 && r135.Contains("awardedItems=1");
                Logger.LogInfo("[Atelier-Icarus] [TalentExperienceTest] " + (ok100 && ok235 ? "PASS" : "FAIL") + " injection=Host.AddTalentExperienceAmount;events=[research100,kill5] curve=PASS proofOnlyNoKill; xp0→100→235;level1→2→3;levelPositiveGrants=2;inventoryDelta=" + (inv235 - origInventory) + ";pending=" + s.talentPointItemsPending + ";r100=[" + r100 + "];r135=[" + r135 + "]");
            }
            finally
            {
                int excess = pkg.GetItemCount(id) - origInventory; if (excess > 0) { int inc; pkg.TakeItem(id, excess, out inc); }
                s.talentExperience = origXp; s.talentItemLevel = origLevel; s.talentPointItemsPending = origPending;
                Logger.LogInfo("[Atelier-Icarus] [TalentExperienceTest] RESTORED xp=" + s.talentExperience + ";itemLevel=" + s.talentItemLevel + ";pending=" + s.talentPointItemsPending + ";inventory=" + pkg.GetItemCount(id));
            }
        }
        private void TalentPendingSelfTestUpdate()
        {
            _talentPendingSelfTestDone = true; PluginSaveState s = AtelierIcarusPlugin.RuntimeTalentState; var pkg = GameMain.mainPlayer.package; int id = AtelierTalentTechRegistration.TalentPointRuntimeId;
            int originalLevel = s.talentItemLevel, originalPending = s.talentPointItemsPending, originalInventory = pkg.GetItemCount(id), fillId = GearAssemblyCatalog.Steel, filled = 0, originalFiller = pkg.GetItemCount(fillId), originalSize = pkg.size;
            try
            {
                s.talentItemLevel = 1; s.talentPointItemsPending = 0;
                pkg.SetSize(originalSize + 12);
                for (int i = 0; i < 1000; i++) { int remain; int a = pkg.AddItem(fillId, 100, 0, out remain, false); filled += a; if (a < 100) break; }
                int fillerAtFull = pkg.GetItemCount(fillId);
                string blocked = Host.GrantTalentItemsForLevel("5"); int invBlocked = pkg.GetItemCount(id);
                bool blockedOk = filled > 0 && blocked.Contains("deliveredItems=0") && s.talentPointItemsPending == 6 && invBlocked == originalInventory;
                int inc; int removed = pkg.TakeItem(fillId, filled, out inc); filled -= removed;
                int fillerAfterFree = pkg.GetItemCount(fillId);
                string released = Host.RetryPendingTalentItems(); int invReleased = pkg.GetItemCount(id);
                bool releasedOk = released.StartsWith("PENDING-DELIVERED added=6") && s.talentPointItemsPending == 0 && invReleased == originalInventory + 6;
                bool pass = filled == 0 && blockedOk && releasedOk;
                Logger.LogInfo("[Atelier-Icarus] [TalentPendingTest] " + (pass ? "PASS" : "FAIL") + " originalSize=" + originalSize + " expandedSize=" + (originalSize + 12) + " originalSteel=" + originalFiller + " filledSteel=" + (filled + removed) + " steelAtFull=" + fillerAtFull + " takeReturned=" + removed + " takeRemainder=" + inc + " steelAfterFree=" + fillerAfterFree + " unreclaimedSteel=" + filled + "; blocked=[" + blocked + "] blockedOk=" + blockedOk + " invBlocked=" + invBlocked + " pendingBlocked=6; released=[" + released + "] releasedOk=" + releasedOk + " invReleased=" + invReleased + " pendingReleased=" + s.talentPointItemsPending);
            }
            finally
            {
                int excessSteel = pkg.GetItemCount(fillId) - originalFiller; if (excessSteel > 0) { int inc; pkg.TakeItem(fillId, excessSteel, out inc); }
                int added = pkg.GetItemCount(id) - originalInventory; if (added > 0) { int inc; pkg.TakeItem(id, added, out inc); }
                s.talentItemLevel = originalLevel; s.talentPointItemsPending = originalPending;
                if (pkg.size != originalSize) pkg.SetSize(originalSize);
                Logger.LogInfo("[Atelier-Icarus] [TalentPendingTest] RESTORED itemLevel=" + s.talentItemLevel + " pending=" + s.talentPointItemsPending + " talentInventory=" + pkg.GetItemCount(id) + " steelInventory=" + pkg.GetItemCount(fillId) + " expectedSteel=" + originalFiller + " packageSize=" + pkg.size + " expectedSize=" + originalSize);
            }
        }
        private void TalentPendingAutoUpdate()
        {
            PluginSaveState s = AtelierIcarusPlugin.RuntimeTalentState; var pkg = GameMain.mainPlayer.package; int id = AtelierTalentTechRegistration.TalentPointRuntimeId, fillId = GearAssemblyCatalog.Steel;
            if (_talentPendingAutoStage == 0)
            {
                _paOrigLevel = s.talentItemLevel; _paOrigPending = s.talentPointItemsPending; _paOrigInventory = pkg.GetItemCount(id); _paOrigFiller = pkg.GetItemCount(fillId); _paOrigSize = pkg.size; _paStartTick = GameMain.gameTick;
                s.talentItemLevel = 1; s.talentPointItemsPending = 0; pkg.SetSize(_paOrigSize + 12);
                int filled = 0; for (int i = 0; i < 1000; i++) { int remain; int a = pkg.AddItem(fillId, 100, 0, out remain, false); filled += a; if (a < 100) break; }
                string blocked = Host.GrantTalentItemsForLevel("5"); int inc; int removed = pkg.TakeItem(fillId, filled, out inc);
                bool prep = filled > 0 && removed == filled && s.talentPointItemsPending == 6 && pkg.GetItemCount(id) == _paOrigInventory;
                Logger.LogInfo("[Atelier-Icarus] [TalentPendingAutoTest] STAGE0 " + (prep ? "WAIT-AUTO-RETRY" : "PREP-FAIL") + " filledSteel=" + filled + " removedSteel=" + removed + " fillRemainder=" + inc + " pending=" + s.talentPointItemsPending + " talentInventory=" + pkg.GetItemCount(id) + " blocked=[" + blocked + "] packageSize=" + pkg.size);
                _talentPendingAutoStage = prep ? 1 : 2; _paWaitTick = GameMain.gameTick; if (!prep) { _talentPendingAutoTestDone = true; }
                return;
            }
            if (_talentPendingAutoStage == 1)
            {
                int current = pkg.GetItemCount(id); bool delivered = s.talentPointItemsPending == 0 && current == _paOrigInventory + 6;
                bool timeout = GameMain.gameTick - _paWaitTick > 300;
                if (delivered) Logger.LogInfo("[Atelier-Icarus] [TalentPendingAutoTest] PASS auto-delivered=6 elapsedTicks=" + (GameMain.gameTick - _paWaitTick) + " inventory=" + current + " pending=" + s.talentPointItemsPending + " noManualRetryCall=true");
                else if (!timeout) return;
                else Logger.LogInfo("[Atelier-Icarus] [TalentPendingAutoTest] FAIL timeoutTicks=" + (GameMain.gameTick - _paWaitTick) + " inventory=" + current + " pending=" + s.talentPointItemsPending);
                _talentPendingAutoStage = 2; _talentPendingAutoTestDone = true;
            }
            if (_talentPendingAutoStage == 2 && _talentPendingAutoTestDone)
            {
                int excessSteel = pkg.GetItemCount(fillId) - _paOrigFiller; if (excessSteel > 0) { int inc; pkg.TakeItem(fillId, excessSteel, out inc); }
                int excessTalent = pkg.GetItemCount(id) - _paOrigInventory; if (excessTalent > 0) { int inc; pkg.TakeItem(id, excessTalent, out inc); }
                s.talentItemLevel = _paOrigLevel; s.talentPointItemsPending = _paOrigPending;
                if (pkg.size != _paOrigSize) pkg.SetSize(_paOrigSize);
                Logger.LogInfo("[Atelier-Icarus] [TalentPendingAutoTest] RESTORED itemLevel=" + s.talentItemLevel + " pending=" + s.talentPointItemsPending + " talentInventory=" + pkg.GetItemCount(id) + " steelInventory=" + pkg.GetItemCount(fillId) + " packageSize=" + pkg.size + "/" + _paOrigSize);
                _talentPendingAutoStage = 3;
            }
        }
        private void TalentPendingPersistSeedUpdate()
        {
            _talentPendingPersistSeedDone = true; var s = AtelierIcarusPlugin.RuntimeTalentState; var pkg = GameMain.mainPlayer.package; int id = AtelierTalentTechRegistration.TalentPointRuntimeId, fillId = GearAssemblyCatalog.Steel, originalSize = pkg.size, originalSteel = pkg.GetItemCount(fillId), originalTalent = pkg.GetItemCount(id);
            // Controlled debug injection: in-memory full-package -> pending6 -> auto-delivery has already been verified with real items.
            // Here we isolate AIC2 disk persistence of the pending ledger; no real item or package capacity is changed by seed.
            s.talentItemLevel = 5; s.talentPointItemsPending = 6;
            bool pass = s.talentPointItemsPending == 6 && s.talentItemLevel == 5 && pkg.GetItemCount(id) == originalTalent && pkg.GetItemCount(fillId) == originalSteel && pkg.size == originalSize;
            Logger.LogInfo("[Atelier-Icarus] [TalentPendingPersist] SEED-READY pass=" + pass + " controlledPendingInjection=6 itemLevel=5 pending=" + s.talentPointItemsPending + " talentInventory=" + pkg.GetItemCount(id) + " size=" + pkg.size + " steelInventory=" + pkg.GetItemCount(fillId) + " awaiting graceful down to persist AIC2");
        }
        private void TalentPendingPersistVerifyUpdate()
        {
            var s = AtelierIcarusPlugin.RuntimeTalentState; var pkg = GameMain.mainPlayer.package; int id = AtelierTalentTechRegistration.TalentPointRuntimeId;
            if (!_tppVerifySpaceAdded)
            {
                _tppVerifyOrigSize = pkg.size; _tppVerifyOrigInventory = pkg.GetItemCount(id); _tppVerifyStartTick = GameMain.gameTick;
                Logger.LogInfo("[Atelier-Icarus] [TalentPendingPersist] VERIFY-DISK-RESTORED pending=" + s.talentPointItemsPending + " itemLevel=" + s.talentItemLevel + " talentInventory=" + _tppVerifyOrigInventory + " packageSize=" + _tppVerifyOrigSize + " autoRetryOnly=true");
                if (s.talentPointItemsPending != 6 || s.talentItemLevel != 5) { Logger.LogInfo("[Atelier-Icarus] [TalentPendingPersist] VERIFY-FAIL retained fields mismatch expected pending6/itemLevel5"); _talentPendingPersistVerifyDone = true; return; }
                pkg.SetSize(_tppVerifyOrigSize + 8); _tppVerifySpaceAdded = true; return;
            }
            if (s.talentPointItemsPending > 0)
            {
                if (GameMain.gameTick - _tppVerifyStartTick > 300) { Logger.LogInfo("[Atelier-Icarus] [TalentPendingPersist] VERIFY-FAIL auto retry timeout ticks=" + (GameMain.gameTick - _tppVerifyStartTick) + " pending=" + s.talentPointItemsPending); _talentPendingPersistVerifyDone = true; }
                return;
            }
            int current = pkg.GetItemCount(id); bool pass = current == _tppVerifyOrigInventory + 6;
            Logger.LogInfo("[Atelier-Icarus] [TalentPendingPersist] VERIFY-" + (pass ? "PASS" : "FAIL") + " autoDelivered=6 elapsedTicks=" + (GameMain.gameTick - _tppVerifyStartTick) + " pending=0 inventory=" + current + " originalInventory=" + _tppVerifyOrigInventory + " manualRetryCalled=false");
            int excess = current - _tppVerifyOrigInventory; if (excess > 0) { int inc; pkg.TakeItem(id, excess, out inc); }
            if (pkg.size != _tppVerifyOrigSize) pkg.SetSize(_tppVerifyOrigSize);
            s.talentPointItemsPending = 0; s.talentItemLevel = 1; _talentPendingPersistVerifyDone = true;
            Logger.LogInfo("[Atelier-Icarus] [TalentPendingPersist] VERIFY-CLEANUP itemLevel=1 pending=0 talentInventory=" + pkg.GetItemCount(id) + " packageSize=" + pkg.size + "/" + _tppVerifyOrigSize);
        }
        private void NativeTalentGateSelfTestUpdate()
        {
            int allowed = 0, blocked = 0; var reasons = new Dictionary<string, int>(StringComparer.Ordinal); var samples = new List<string>();
            foreach (var spec in AtelierTalentTechRegistration.Specs)
            {
                string verdict = AtelierTalentTechRegistration.CheckNativeGate(spec.PreferredId); if (verdict.StartsWith("ok=")) allowed++; else { blocked++; string key = verdict.Split(';')[0]; int n; reasons.TryGetValue(key, out n); reasons[key] = n + 1; }
                if (spec.NodeId == "TW04" || spec.NodeId == "TS01" || spec.NodeId == "TK01" || spec.NodeId == "TWK02" || spec.NodeId == "TAK02" || spec.NodeId == "combat.fire.r01.common" || spec.NodeId == "CK-fire-4-0" || spec.NodeId == "combat.fire.r06.c0" || spec.NodeId == "CK-fire-15-0" || spec.NodeId == "combat.fire.r14.c0") samples.Add(spec.NodeId + "#" + spec.PreferredId + "=" + verdict);
            }
            int nativeTw04 = GameMain.history.CanEnqueueTech(AtelierTalentTechRegistration.Tw04PreferredId) ? 1 : 0, nativeRow1 = GameMain.history.CanEnqueueTech(9001) ? 1 : 0; bool ignoreFullKey = GameMain.history.CanEnqueueTechIgnoreFull(9004);
            Logger.LogInfo("[Atelier-Icarus] [NativeTalentGateTest] READONLY allowed=" + allowed + "/145;blocked=" + blocked + ";reasons={" + string.Join(",", reasons.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => k.Key + "=" + k.Value)) + "};nativeCanEnqueue(TW04=" + nativeTw04 + ",firstFire9001=" + nativeRow1 + ",row4key9004IgnoreFull=" + ignoreFullKey + ");samples=[" + string.Join(" | ", samples) + "];mutatedState=false");
        }
        private void NativeTalentGateDifferentialUpdate()
        {
            var h = GameMain.history; TechProto allowedProto = LDB.techs.Select(9001); TechProto keyProto = LDB.techs.Select(9218); TechProto rowProto = LDB.techs.Select(9036);
            if (allowedProto == null || keyProto == null || rowProto == null) { Logger.LogInfo("[Atelier-Icarus] [NativeTalentGateDiff] FAIL missing-owned-protos"); return; }
            var originalKeyPre = keyProto.PreTechs; var originalRowPre = rowProto.PreTechs; var originalBypass = NativeTalentGatePatch.DebugBypassGate;
            try
            {
                NativeTalentGatePatch.DebugBypassGate = false;
                bool allowedTrue = h.CanEnqueueTechIgnoreFull(9001); string keyVerdict = AtelierTalentTechRegistration.CheckNativeGate(9218), rowVerdict = AtelierTalentTechRegistration.CheckNativeGate(9036);
                keyProto.PreTechs = Array.Empty<int>(); rowProto.PreTechs = Array.Empty<int>();
                bool keyGated = h.CanEnqueueTechIgnoreFull(9218), rowGated = h.CanEnqueueTechIgnoreFull(9036);
                NativeTalentGatePatch.DebugBypassGate = true;
                bool keyWithoutGate = h.CanEnqueueTechIgnoreFull(9218), rowWithoutGate = h.CanEnqueueTechIgnoreFull(9036);
                NativeTalentGatePatch.DebugBypassGate = false;
                bool pass = allowedTrue && !keyGated && keyWithoutGate && !rowGated && rowWithoutGate;
                string patchInfo = "";
                try { var info = HarmonyLib.Harmony.GetPatchInfo(HarmonyLib.AccessTools.Method(typeof(GameHistoryData), nameof(GameHistoryData.CanEnqueueTechIgnoreFull))); patchInfo = info == null ? "null" : string.Join(",", info.Prefixes.Select(p => p.owner)) + ";owners=" + (info.Owners == null ? 0 : info.Owners.Count); } catch (Exception infoEx) { patchInfo = "info-error:" + infoEx.Message; }
                Logger.LogInfo("[Atelier-Icarus] [NativeTalentGateDiff] " + (pass ? "PASS" : "FAIL") + " allowedRow1GatePactive=" + allowedTrue + " keyTWK02 verdict=[" + keyVerdict + "] gated=" + keyGated + " nativeWithoutGate=" + keyWithoutGate + " row16Fire verdict=[" + rowVerdict + "] gated=" + rowGated + " nativeWithoutGate=" + rowWithoutGate + "; counters calls=" + NativeTalentGatePatch.GatePrefixCalls + " rejected=" + NativeTalentGatePatch.GateRejected + " bypassHits=" + NativeTalentGatePatch.GateBypassHits + "; harmonyPrefixes=[" + patchInfo + "]; preTechsTemporarilyClearedAndRestored=true; techStateQueueItemsUntouched=true; debugBypassRestored=" + (originalBypass == false));
            }
            finally { keyProto.PreTechs = originalKeyPre; rowProto.PreTechs = originalRowPre; NativeTalentGatePatch.DebugBypassGate = originalBypass; }
        }
        private void NativeTalentResearchSelfTestUpdate()
        {
            int techId = 9001, itemId = AtelierTalentTechRegistration.TalentPointRuntimeId; var h = GameMain.history; var pkg = GameMain.mainPlayer.package; var lab = GameMain.mainPlayer.mecha == null ? null : GameMain.mainPlayer.mecha.lab;
            if (!_nativeTalentResearchStarted)
            {
                TechState initial = h.TechState(techId); _nrOriginalState = initial; _nrOriginalQueue = h.techQueue == null ? Array.Empty<int>() : (int[])h.techQueue.Clone(); _nrOriginalCurrent = h.currentTech; _nrOriginalInventory = pkg.GetItemCount(itemId); _nrOriginalSize = pkg.size; _nrOriginalLabPoints = lab == null || lab.itemPoints == null ? -1 : lab.itemPoints.GetCount(itemId);
                if (initial.curLevel != 0 || initial.unlocked || initial.maxLevel != 5 || _nrOriginalCurrent != 0) { Logger.LogInfo("[Atelier-Icarus] [NativeTalentResearchTest] FAIL precondition tech9001 cur=" + initial.curLevel + " unlocked=" + initial.unlocked + " max=" + initial.maxLevel + " currentTech=" + _nrOriginalCurrent); _nativeTalentResearchDone = true; return; }
                int want = 10; if (_nrOriginalInventory < want) { int need = want - _nrOriginalInventory; int remain; int added = pkg.AddItem(itemId, need, 0, out remain, false); if (added < need) { pkg.SetSize(_nrOriginalSize + 16); added += pkg.AddItem(itemId, need - added, 0, out remain, false); } }
                _nrLoadedInventory = pkg.GetItemCount(itemId);
                TechProto proto = LDB.techs.Select(techId); bool can = h.CanEnqueueTech(techId), canIgnore = h.CanEnqueueTechIgnoreFull(techId); string verdict = AtelierTalentTechRegistration.CheckNativeGate(techId);
                Logger.LogInfo("[Atelier-Icarus] [NativeTalentResearchTest] PRESTART nativeCanEnqueue=" + can + ";ignoreFull=" + canIgnore + ";gate=[" + verdict + "];row2BeforeGate=[" + AtelierTalentTechRegistration.CheckNativeGate(9002) + "];row2BeforeNativeIgnore=" + h.CanEnqueueTechIgnoreFull(9002) + ";row1UnlockedAtLevel0=" + h.TechUnlocked(9001, false) + ";protoItems=[" + string.Join(",", proto.Items) + "];itemPoints=[" + string.Join(",", proto.ItemPoints) + "];hashNeeded=" + proto.HashNeeded + ";inventoryLoaded=" + pkg.GetItemCount(itemId) + " (original=" + _nrOriginalInventory + ");labPoints=" + (lab == null || lab.itemPoints == null ? -1 : lab.itemPoints.GetCount(itemId)));
                if (!can) { Logger.LogInfo("[Atelier-Icarus] [NativeTalentResearchTest] FAIL native-cannot-start"); _nativeTalentResearchDone = true; return; }
                h.EnqueueTech(techId); _nativeTalentResearchStarted = true;
                Logger.LogInfo("[Atelier-Icarus] [NativeTalentResearchTest] STARTED currentTech=" + h.currentTech + ";queue=[" + string.Join(",", h.techQueue) + "];stateCur=" + h.TechState(techId).curLevel);
                return;
            }
            TechState now = h.TechState(techId); if (now.curLevel < 1) return;
            int inventoryAtDone = pkg.GetItemCount(itemId), labAtDone = lab == null || lab.itemPoints == null ? -1 : lab.itemPoints.GetCount(itemId); int actualNetConsumed = _nrLoadedInventory - inventoryAtDone;
            h.RemoveTechInQueue(0); h.PauseTechQueue(); if (h.techQueue != null && _nrOriginalQueue != null) Array.Copy(_nrOriginalQueue, h.techQueue, Math.Min(h.techQueue.Length, _nrOriginalQueue.Length));
            string row2AtCur1Gate = AtelierTalentTechRegistration.CheckNativeGate(9002); bool row1AtCur1Unlocked = h.TechUnlocked(9001, false), row1AtCur1MaxUnlocked = h.TechUnlocked(9001, true), row2AtCur1NativeIgnore = h.CanEnqueueTechIgnoreFull(9002);
            h.techStates[techId] = _nrOriginalState;
            int restore = _nrOriginalInventory - pkg.GetItemCount(itemId); int rem; if (restore > 0) pkg.AddItem(itemId, restore, 0, out rem, false); else if (restore < 0) { int inc; pkg.TakeItem(itemId, -restore, out inc); }
            if (pkg.size != _nrOriginalSize) pkg.SetSize(_nrOriginalSize);
            Logger.LogInfo("[Atelier-Icarus] [NativeTalentResearchTest] PASS observedCurLevel=" + now.curLevel + ";observedUnlocked=" + now.unlocked + ";observedHash=" + now.hashUploaded + "/" + now.hashNeeded + ";originalInventory=" + _nrOriginalInventory + ";inventoryLoaded=" + _nrLoadedInventory + ";inventoryAtDone=" + inventoryAtDone + ";actualNetItemsConsumed=" + actualNetConsumed + ";labPointsAtDone=" + labAtDone + ";row1UnlockedAtFirstLevel=" + row1AtCur1Unlocked + ";row1UnlockedRequiringMax=" + row1AtCur1MaxUnlocked + ";row2AtRow1Level1 gate=[" + row2AtCur1Gate + "] nativeIgnore=" + row2AtCur1NativeIgnore + ";restoredStateCur=" + h.TechState(techId).curLevel + ";restoredRow2NativeIgnore=" + h.CanEnqueueTechIgnoreFull(9002) + ";restoredInventory=" + pkg.GetItemCount(itemId) + ";restoredCurrentTech=" + h.currentTech + ";restoredPackageSize=" + pkg.size + "/" + _nrOriginalSize + ";nativeManualRoute=true");
            _nativeTalentResearchDone = true;
        }
        private void NativeKeyResearchSelfTestUpdate()
        {
            var h = GameMain.history; var pkg = GameMain.mainPlayer.package; var lab = GameMain.mainPlayer.mecha == null ? null : GameMain.mainPlayer.mecha.lab; int keyId = 9218, talentId = AtelierTalentTechRegistration.TalentPointRuntimeId, voucherId = TalentRuntimeConfig.AlchemyKeyItemIds["key.alch.calibration_prism"];
            if (!_nativeKeyResearchStarted)
            {
                _krTw04Id = AtelierTalentTechRegistration.Specs.First(x => x.NodeId == "TW04").PreferredId;
                _krTw05Id = AtelierTalentTechRegistration.Specs.First(x => x.NodeId == "TW05").PreferredId;
                _krVoucherId = voucherId; _krTw04State = h.TechState(_krTw04Id); _krTw05State = h.TechState(_krTw05Id); _krKeyState = h.TechState(keyId); _krOriginalQueue = h.techQueue == null ? Array.Empty<int>() : (int[])h.techQueue.Clone(); _krOriginalCurrent = h.currentTech;
                _krOrigTalentInv = pkg.GetItemCount(talentId); _krOrigVoucherInv = pkg.GetItemCount(voucherId); _krOrigSize = pkg.size;
                if (_krKeyState.curLevel != 0 || _krKeyState.unlocked || _krKeyState.maxLevel != 1 || _krOriginalCurrent != 0 || _krVoucherId <= 0) { Logger.LogInfo("[Atelier-Icarus] [NativeKeyResearchTest] FAIL precondition key cur=" + _krKeyState.curLevel + " max=" + _krKeyState.maxLevel + " unlocked=" + _krKeyState.unlocked + " current=" + _krOriginalCurrent + " voucherId=" + voucherId); _nativeKeyResearchDone = true; return; }
                // Only temporary in-memory preparation so the key's documented rank thresholds are reached; restored after observing the native key research.
                var t4 = _krTw04State; t4.curLevel = Math.Max(t4.curLevel, Math.Min(2, t4.maxLevel)); h.techStates[_krTw04Id] = t4;
                var t5 = _krTw05State; t5.curLevel = Math.Max(t5.curLevel, Math.Min(1, t5.maxLevel)); h.techStates[_krTw05Id] = t5;
                int rem; if (_krOrigVoucherInv < 1) { pkg.AddItem(voucherId, 1, 0, out rem, false); if (pkg.GetItemCount(voucherId) < 1) { pkg.SetSize(_krOrigSize + 8); pkg.AddItem(voucherId, 1, 0, out rem, false); } }
                if (_krOrigTalentInv < 2) { pkg.AddItem(talentId, 2 - _krOrigTalentInv, 0, out rem, false); }
                _krLoadedTalentInv = pkg.GetItemCount(talentId); _krLoadedVoucherInv = pkg.GetItemCount(voucherId);
                string verdict = AtelierTalentTechRegistration.CheckNativeGate(keyId); bool can = h.CanEnqueueTech(keyId);
                Logger.LogInfo("[Atelier-Icarus] [NativeKeyResearchTest] PRESTART key=TWK02#9218 voucherId=" + voucherId + ";gate=[" + verdict + "];nativeCanEnqueue=" + can + ";tempRanks TW04=" + h.TechState(_krTw04Id).curLevel + "/unlocked=" + h.TechState(_krTw04Id).unlocked + " TW05=" + h.TechState(_krTw05Id).curLevel + "/unlocked=" + h.TechState(_krTw05Id).unlocked + ";talentLoaded=" + _krLoadedTalentInv + "(orig" + _krOrigTalentInv + ");voucherLoaded=" + _krLoadedVoucherInv + "(orig" + _krOrigVoucherInv + ");labTalent=" + (lab == null || lab.itemPoints == null ? -1 : lab.itemPoints.GetCount(talentId)) + ";labVoucher=" + (lab == null || lab.itemPoints == null ? -1 : lab.itemPoints.GetCount(voucherId)));
                if (!can) { Logger.LogInfo("[Atelier-Icarus] [NativeKeyResearchTest] FAIL native-cannot-start"); _nativeKeyResearchDone = true; return; }
                h.EnqueueTech(keyId); _nativeKeyResearchStarted = true;
                Logger.LogInfo("[Atelier-Icarus] [NativeKeyResearchTest] STARTED currentTech=" + h.currentTech + ";queue=[" + string.Join(",", h.techQueue) + "];stateCur=" + h.TechState(keyId).curLevel);
                return;
            }
            TechState now = h.TechState(keyId); if (now.curLevel < 1 && !now.unlocked) return;
            int talentAtDone = pkg.GetItemCount(talentId), voucherAtDone = pkg.GetItemCount(voucherId), labTalentDone = lab == null || lab.itemPoints == null ? -1 : lab.itemPoints.GetCount(talentId), labVoucherDone = lab == null || lab.itemPoints == null ? -1 : lab.itemPoints.GetCount(voucherId);
            bool effectiveKeyUnlocked = h.TechUnlocked(keyId, false), effectiveKeyMaxUnlocked = h.TechUnlocked(keyId, true);
            h.RemoveTechInQueue(0); h.PauseTechQueue(); if (h.techQueue != null && _krOriginalQueue != null) Array.Copy(_krOriginalQueue, h.techQueue, Math.Min(h.techQueue.Length, _krOriginalQueue.Length));
            h.techStates[_krTw04Id] = _krTw04State; h.techStates[_krTw05Id] = _krTw05State; h.techStates[keyId] = _krKeyState;
            RestoreInventoryCount(pkg, talentId, _krOrigTalentInv); RestoreInventoryCount(pkg, voucherId, _krOrigVoucherInv); if (pkg.size != _krOrigSize) pkg.SetSize(_krOrigSize);
            bool pass = _krLoadedVoucherInv - voucherAtDone == 1 && _krLoadedTalentInv - talentAtDone == 0 && now.curLevel == 1 && now.maxLevel == 1 && labVoucherDone == 0 && labTalentDone == 0;
            Logger.LogInfo("[Atelier-Icarus] [NativeKeyResearchTest] " + (pass ? "PASS" : "FAIL") + " observedCurLevel=" + now.curLevel + ";observedRawUnlocked=" + now.unlocked + ";observedEffectiveUnlocked=" + effectiveKeyUnlocked + ";observedEffectiveMaxUnlocked=" + effectiveKeyMaxUnlocked + ";observedMax=" + now.maxLevel + ";talentLoaded=" + _krLoadedTalentInv + "→" + talentAtDone + ";talentConsumed=" + (_krLoadedTalentInv - talentAtDone) + ";voucherLoaded=" + _krLoadedVoucherInv + "→" + voucherAtDone + ";voucherConsumed=" + (_krLoadedVoucherInv - voucherAtDone) + ";labTalentAtDone=" + labTalentDone + ";labVoucherAtDone=" + labVoucherDone + ";restoredTW04cur=" + h.TechState(_krTw04Id).curLevel + ";restoredTW05cur=" + h.TechState(_krTw05Id).curLevel + ";restoredKeycur=" + h.TechState(keyId).curLevel + ";restoredTalentInv=" + pkg.GetItemCount(talentId) + ";restoredVoucherInv=" + pkg.GetItemCount(voucherId) + ";restoredCurrent=" + h.currentTech + ";restoredSize=" + pkg.size + "/" + _krOrigSize + ";nativeManualRoute=true");
            _nativeKeyResearchDone = true;
        }
        private static void RestoreInventoryCount(StorageComponent pkg, int itemId, int target)
        {
            int current = pkg.GetItemCount(itemId), delta = target - current; if (delta > 0) { int remain; pkg.AddItem(itemId, delta, 0, out remain, false); } else if (delta < 0) { int inc; pkg.TakeItem(itemId, -delta, out inc); }
        }
        private void NativeTalentEffectBridgeUpdate()
        {
            _nativeTalentEffectBridgeDone = true; var h = GameMain.history; AtelierTalentTechRegistration.NativeTalentSpec tw05 = AtelierTalentTechRegistration.Specs.First(x => x.NodeId == "TW05"); TechState original = h.TechState(tw05.PreferredId);
            var board = new BoardAnalysis { Filled = new int[6], HintMatches = new int[6], LinkEdges = new int[6], FilledTotal = 10, FullRows = 1, FullCols = 1, UsableCells = 25 };
            Func<int> eval = () => { var req = new QualityRequest { Materials = new List<MaterialPortion> { new MaterialPortion(50) }, Board = board, Talents = AtelierNativeTalentSnapshot.Alchemy, QualityCap = AtelierNativeTalentSnapshot.QualityCap, Tuning = QualityTuning.Default }; var br = QualityEngine.Evaluate(req); return br.QOut; };
            try
            {
                AtelierNativeTalentSnapshot.Refresh(h, true); int rev0 = AtelierNativeTalentSnapshot.Revision;
                var s0 = original; s0.curLevel = 0; h.techStates[tw05.PreferredId] = s0; AtelierNativeTalentSnapshot.Refresh(h); int q0 = eval(); int r0 = AtelierNativeTalentSnapshot.Alchemy.TW05; int revA = AtelierNativeTalentSnapshot.Revision;
                var s1 = original; s1.curLevel = 1; h.techStates[tw05.PreferredId] = s1; AtelierNativeTalentSnapshot.Refresh(h); int q1 = eval(); int r1 = AtelierNativeTalentSnapshot.Alchemy.TW05; int rev1 = AtelierNativeTalentSnapshot.Revision;
                var s2 = original; s2.curLevel = 2; h.techStates[tw05.PreferredId] = s2; AtelierNativeTalentSnapshot.Refresh(h); int q2 = eval(); int r2 = AtelierNativeTalentSnapshot.Alchemy.TW05; int rev2 = AtelierNativeTalentSnapshot.Revision;
                h.techStates[tw05.PreferredId] = original; AtelierNativeTalentSnapshot.Refresh(h); int restored = AtelierNativeTalentSnapshot.Alchemy.TW05; int revR = AtelierNativeTalentSnapshot.Revision;
                bool pass = r0 == 0 && r1 == 1 && r2 == 2 && q1 - q0 == 2 && q2 - q1 == 2 && rev1 > revA && rev2 > rev1 && revR > rev2 && restored == original.curLevel;
                Logger.LogInfo("[Atelier-Icarus] [NativeTalentEffectBridge] " + (pass ? "PASS" : "FAIL") + " sharedSnapshotCache=true;revision=" + revA + "→" + rev1 + "→" + rev2 + "→" + revR + ";formula=QualityEngine.QOut(min(cap,Q3+2*TW05));nativeTW05=0->1->2;mappedRanks=" + r0 + "→" + r1 + "→" + r2 + ";qualityOut=" + q0 + "→" + q1 + "→" + q2 + ";delta=" + (q1 - q0) + "," + (q2 - q1) + ";restoredCur=" + restored + ";writesToWorkshop=false");
            }
            finally { h.techStates[tw05.PreferredId] = original; }
        }
        private void QualityCap999TechSelfTestUpdate()
        {
            _qualityCap999SelfTestDone = true;
            var h = GameMain.history;
            int capId = AtelierTalentTechRegistration.QualityCapTechRuntimeId;
            if (h == null || capId <= 0 || h.techStates == null || !h.techStates.ContainsKey(capId)) { Logger.LogInfo("[Atelier-Icarus] [QualityCap999Test] FAIL missingRuntimeTech capId=" + capId); return; }
            TechState original = h.TechState(capId);
            Func<QualityBreakdown> eval = () =>
            {
                var probeBoard = new BoardAnalysis { Filled = new int[6], HintMatches = new int[6], LinkEdges = new int[6], FilledTotal = 0, FullRows = 0, FullCols = 0, UsableCells = 25 };
                var req = new QualityRequest { Materials = new List<MaterialPortion> { new MaterialPortion(180) }, Board = probeBoard, Talents = AtelierNativeTalentSnapshot.Alchemy, QualityCap = AtelierNativeTalentSnapshot.QualityCap, Tuning = QualityTuning.Default };
                return QualityEngine.Evaluate(req);
            };
            try
            {
                TechProto proto = LDB.techs.Select(capId);
                bool flagsOk = proto != null && proto.page == 1 && !proto.IsLabTech && proto.Published && !proto.IsHiddenTech && !proto.IsObsolete && proto.MaxLevel == AtelierTalentTechRegistration.QualityCapTechMaxLevel;
                int tpId = AtelierTalentTechRegistration.TalentPointRuntimeId;
                bool costOk = proto != null && proto.Items != null && proto.Items.Length == 1 && proto.Items[0] == tpId && tpId > 0 && proto.ItemPoints != null && proto.ItemPoints.Length == 1 && proto.ItemPoints[0] == AtelierTalentTechRegistration.QualityCapTechItemPoints;
                bool noPrereq = proto != null && proto.PreTechs != null && proto.PreTechs.Length == 0;
                bool oldWhitelistExcluded = !AtelierOldTechReplacement.VanillaOldMechaTechIds.Contains(AtelierTalentTechRegistration.QualityCapTechPreferredId);
                var s0 = original; s0.maxLevel = Math.Max(1, original.maxLevel); s0.curLevel = 0; s0.unlocked = false; h.techStates[capId] = s0;
                AtelierNativeTalentSnapshot.Refresh(h);
                int capBefore = AtelierNativeTalentSnapshot.QualityCap; bool unlockedBefore = AtelierNativeTalentSnapshot.QualityCap999Unlocked; int qBefore = eval().QOut;
                var s1 = s0; s1.curLevel = s1.maxLevel; h.techStates[capId] = s1;
                AtelierNativeTalentSnapshot.Refresh(h);
                int capAfter = AtelierNativeTalentSnapshot.QualityCap; bool unlockedAfter = AtelierNativeTalentSnapshot.QualityCap999Unlocked; int qAfter = eval().QOut;
                bool xpExcluded = AtelierTalentTechRegistration.IsOwnedTechId(capId);
                bool saveOk = AtelierSaveCompatibility.Audit(h);
                // Phase B: complete-145 save missing the #9219 tech state must get ONLY a zero-progress #9219 state via the save guard.
                h.techStates.Remove(capId);
                bool capMissingBeforeAudit = !h.techStates.ContainsKey(capId);
                bool backfillAudit = AtelierSaveCompatibility.Audit(h);
                TechState backfilled;
                bool backfillOk = capMissingBeforeAudit && backfillAudit && h.techStates.TryGetValue(capId, out backfilled) && backfilled.curLevel == 0 && backfilled.maxLevel >= 1 && !backfilled.unlocked && AtelierSaveCompatibility.QualityCapZeroStateBackfilled;
                // Phase C: with any of the 145 native talent states missing, the same save must stay incompatible and must NOT receive the #9219 state.
                int specId = AtelierTalentTechRegistration.Specs[0].PreferredId;
                TechState specOriginal = h.techStates[specId];
                bool incompleteRefused;
                try
                {
                    h.techStates.Remove(capId); h.techStates.Remove(specId);
                    bool incompleteAudit = AtelierSaveCompatibility.Audit(h);
                    incompleteRefused = !incompleteAudit && AtelierSaveCompatibility.MissingCount == 1 && AtelierSaveCompatibility.QualityCapStateMissing && !AtelierSaveCompatibility.QualityCapZeroStateBackfilled && !h.techStates.ContainsKey(capId);
                }
                finally
                {
                    h.techStates[specId] = specOriginal;
                }
                AtelierSaveCompatibility.Audit(h); // complete 145 again -> the guard backfills only the zero-progress #9219 state
                bool pass = flagsOk && costOk && noPrereq && oldWhitelistExcluded && capBefore == 100 && !unlockedBefore && capAfter == 999 && unlockedAfter && qBefore == 100 && qAfter == 180 && xpExcluded && saveOk && backfillOk && incompleteRefused;
                Logger.LogInfo("[Atelier-Icarus] [QualityCap999Test] " + (pass ? "PASS" : "FAIL") + " techId=" + capId + ";page1=" + (proto != null && proto.page == 1) + ";labfalse=" + (proto != null && !proto.IsLabTech) + ";published=" + (proto != null && proto.Published) + ";hidden=" + (proto != null && proto.IsHiddenTech) + ";obsolete=" + (proto != null && proto.IsObsolete) + ";max=" + (proto == null ? -1 : proto.MaxLevel) + ";costTalentPoint=" + costOk + ";noPrereq=" + noPrereq + ";oldWhitelistExcluded=" + oldWhitelistExcluded + ";cap=" + capBefore + "→" + capAfter + ";unlocked=" + unlockedBefore + "→" + unlockedAfter + ";probeQOut=" + qBefore + "→" + qAfter + ";xpExcluded=" + xpExcluded + ";saveCompatible=" + saveOk + ";backfillOnlyComplete145=" + backfillOk + ";incomplete145RefusedNoBackfill=" + incompleteRefused + ";probe=Material180+emptyBoard;inventoryMutation=false;actualWorkshop=false;nativeStateWillBeRestored=true");
            }
            finally
            {
                h.techStates[capId] = original;
                AtelierNativeTalentSnapshot.Refresh(h);
                Logger.LogInfo("[Atelier-Icarus] [QualityCap999Test] RESTORED techId=" + capId + ";cur=" + h.TechState(capId).curLevel + "/" + h.TechState(capId).maxLevel + ";qualityCap=" + AtelierNativeTalentSnapshot.QualityCap + ";revision=" + AtelierNativeTalentSnapshot.Revision + ";inventoryUntouched=true");
            }
        }
        private void RestoreCalibrationPrismSelfTestState(GameHistoryData h, StorageComponent pkg, bool restoreQueue)
        {
            if (restoreQueue)
            {
                if (h.techQueue != null && _cprOriginalQueue != null) Array.Copy(_cprOriginalQueue, h.techQueue, Math.Min(h.techQueue.Length, _cprOriginalQueue.Length));
                try { h.PauseTechQueue(); } catch (Exception) { }
            }
            h.techStates[_cprTechId] = _cprOriginalTech;
            RestoreInventoryCount(pkg, _cprVariantId, _cprOrigVariantInv);
            if (pkg.size != _cprOrigSize) pkg.SetSize(_cprOrigSize);
        }
        private void CalibrationPrismResearchSelfTestUpdate()
        {
            var h = GameMain.history; var pkg = GameMain.mainPlayer.package;
            int techId = AtelierTalentTechRegistration.PrismResearchTechRuntimeId;
            int variantId;
            if (!AtelierRuntimeItemMap.TryGet(CalibrationPrismResearchPolicy.CostItemStableKey, out variantId)) { Logger.LogInfo("[Atelier-Icarus] [CalibrationPrismResearchTest] FAIL missingRuntimeVariantItem();"); _calibrationPrismResearchSelfTestDone = true; return; }
            AlchemyRecipe prismRecipe;
            if (!AlchemyRecipeCatalog.TryGetByOutput(CalibrationPrismResearchPolicy.PrismOutputItemKey, out prismRecipe) || prismRecipe == null
                || !prismRecipe.RequiresPrismResearch || prismRecipe.RecipeKey != "voucher-a.alch.calibration_prism")
            { Logger.LogInfo("[Atelier-Icarus] [CalibrationPrismResearchTest] FAIL aStagePrismRecipeMissing key=voucher-a.alch.calibration_prism"); _calibrationPrismResearchSelfTestDone = true; return; }
            if (techId <= 0) { Logger.LogInfo("[Atelier-Icarus] [CalibrationPrismResearchTest] FAIL unresolved techId=" + techId); _calibrationPrismResearchSelfTestDone = true; return; }
            var prismRequest = new AlchemySynthesisRequest
            {
                Panel = prismRecipe.Panel,
                Materials = new List<AlchemyMaterialUse> { new AlchemyMaterialUse { Id = "m0", ItemId = "reagent.vanilla.iron", Quality = 40 } },
                Placements = new List<AlchemyPlacement> { new AlchemyPlacement { MaterialId = "m0", PieceCode = "1100000000", Row = 0, Col = 0 } },
            };
            if (!_calibrationPrismResearchStarted)
            {
                _cprTechId = techId; _cprVariantId = variantId;
                TechState initial = h.TechState(techId);
                _cprOriginalTech = initial;
                _cprOriginalQueue = h.techQueue == null ? Array.Empty<int>() : (int[])h.techQueue.Clone();
                _cprOriginalCurrent = h.currentTech;
                _cprOrigVariantInv = pkg.GetItemCount(variantId);
                _cprOrigSize = pkg.size;
                _cprOriginalCompleted = AtelierTalentTechRegistration.IsPrismResearchCompleted(h);
                bool canBeforeOverride = h.CanEnqueueTech(techId);
                // Deterministic in-memory baseline: the research tech starts incomplete; original TechState is restored at the end.
                var zero = initial; zero.curLevel = 0; zero.unlocked = false; zero.maxLevel = Math.Max(1, initial.maxLevel); zero.hashUploaded = 0; h.techStates[techId] = zero;
                TechProto tech = LDB.techs.Select(techId);
                bool techOk = tech != null && tech.page == 1 && !tech.IsLabTech && tech.Published && !tech.IsHiddenTech && !tech.IsObsolete && tech.MaxLevel == AtelierTalentTechRegistration.PrismResearchTechMaxLevel
                    && tech.Items != null && tech.Items.Length == 1 && tech.Items[0] == variantId && tech.ItemPoints != null && tech.ItemPoints.Length == 1 && tech.ItemPoints[0] == AtelierTalentTechRegistration.PrismResearchTechItemPoints
                    && tech.PreTechs != null && tech.PreTechs.Length == 0
                    && (tech.UnlockRecipes == null || tech.UnlockRecipes.Length == 0);
                string lockedError;
                bool lockedBefore = !AlchemyRecipeCatalog.TryValidateUse(prismRecipe, prismRequest, true, false, out lockedError) && lockedError == "prism_research_required";
                _cprAStageLockedBefore = lockedBefore;
                int remaining; if (pkg.GetItemCount(variantId) < 1) { int added = pkg.AddItem(variantId, 1, 0, out remaining, false); if (added < 1) { pkg.SetSize(_cprOrigSize + 8); added += pkg.AddItem(variantId, 1 - added, 0, out remaining, false); } }
                _cprLoadedInv = pkg.GetItemCount(variantId);
                bool queueIdle = _cprOriginalCurrent == 0 && (_cprOriginalQueue == null || _cprOriginalQueue.All(x => x == 0));
                bool canAfterOverride = h.CanEnqueueTech(techId);
                bool canIgnoreAfterOverride = h.CanEnqueueTechIgnoreFull(techId);
                TechState debugState = h.TechState(techId);
                bool can = queueIdle && canAfterOverride;
                Logger.LogInfo("[Atelier-Icarus] [CalibrationPrismResearchTest] PRESTART techId=" + techId + ";variantId=" + variantId + ";aStageRecipe=" + prismRecipe.RecipeKey + ";techOk=" + techOk + ";lockedBefore=" + lockedBefore + ";nativeCanEnqueueBeforeOverride=" + canBeforeOverride + ";nativeCanEnqueue=" + can + ";nativeCanEnqueueIgnoreFull=" + canIgnoreAfterOverride + ";currentTech=" + _cprOriginalCurrent + ";queue=[" + string.Join(",", _cprOriginalQueue ?? Array.Empty<int>()) + "];queueLen=" + (h.techQueue == null ? -1 : h.techQueue.Length) + ";maxQueue=" + h.MaxTechQueueCount() + ";queuedCount=" + h.TechQueuedCount(techId) + ";stateContains=" + h.techStates.ContainsKey(techId) + ";stateCur=" + debugState.curLevel + "/" + debugState.maxLevel + ";stateUnlocked=" + debugState.unlocked + ";stateHash=" + debugState.hashUploaded + "/" + debugState.hashNeeded + ";preTechs=" + (tech == null || tech.PreTechs == null ? -1 : tech.PreTechs.Length) + ";preTechsImplicit=" + (tech == null || tech.PreTechsImplicit == null ? -1 : tech.PreTechsImplicit.Length) + ";variantLoaded=" + _cprLoadedInv + "(orig=" + _cprOrigVariantInv + ");unlockRecipes=" + (tech == null || tech.UnlockRecipes == null ? 0 : tech.UnlockRecipes.Length));
                if (!techOk || !lockedBefore || !can) { Logger.LogInfo("[Atelier-Icarus] [CalibrationPrismResearchTest] FAIL precondition techOk=" + techOk + " lockedBefore=" + lockedBefore + " can=" + can + " canBeforeOverride=" + canBeforeOverride + " canIgnoreAfter=" + canIgnoreAfterOverride + " queueIdle=" + queueIdle); RestoreCalibrationPrismSelfTestState(h, pkg, false); _calibrationPrismResearchSelfTestDone = true; return; }
                h.EnqueueTech(techId); _calibrationPrismResearchStarted = true; _cprStartTick = GameMain.gameTick;
                Logger.LogInfo("[Atelier-Icarus] [CalibrationPrismResearchTest] STARTED currentTech=" + h.currentTech + ";queue=[" + string.Join(",", h.techQueue ?? Array.Empty<int>()) + "];stateCur=" + h.TechState(techId).curLevel);
                return;
            }
            TechState now = h.TechState(techId);
            if (now.curLevel < 1)
            {
                if (GameMain.gameTick - _cprStartTick > 3600) { RestoreCalibrationPrismSelfTestState(h, pkg, true); Logger.LogInfo("[Atelier-Icarus] [CalibrationPrismResearchTest] FAIL timeout waiting for research stateCur=" + h.TechState(techId).curLevel); _calibrationPrismResearchSelfTestDone = true; }
                return;
            }
            int variantAtDone = pkg.GetItemCount(variantId);
            bool prismCompletedNative = AtelierTalentTechRegistration.IsPrismResearchCompleted(h);
            AtelierTalentTechRegistration.SyncIndependentTechCompletions(h);
            string unlockedError;
            bool unlockedAfter = AlchemyRecipeCatalog.TryValidateUse(prismRecipe, prismRequest, true, prismCompletedNative, out unlockedError);
            var lab = GameMain.mainPlayer.mecha == null ? null : GameMain.mainPlayer.mecha.lab;
            int labAtDone = lab == null || lab.itemPoints == null ? -1 : lab.itemPoints.GetCount(variantId);
            RestoreCalibrationPrismSelfTestState(h, pkg, true);
            bool restoredLocked = !AlchemyRecipeCatalog.TryValidateUse(prismRecipe, prismRequest, true, AtelierTalentTechRegistration.IsPrismResearchCompleted(h), out unlockedError);
            bool gateRestored = restoredLocked == !_cprOriginalCompleted;
            int consumed = _cprLoadedInv - variantAtDone;
            bool pass = now.curLevel >= 1 && now.maxLevel == AtelierTalentTechRegistration.PrismResearchTechMaxLevel && consumed == 1 && prismCompletedNative && _cprAStageLockedBefore && unlockedAfter && gateRestored;
            Logger.LogInfo("[Atelier-Icarus] [CalibrationPrismResearchTest] " + (pass ? "PASS" : "FAIL") + " observedCurLevel=" + now.curLevel + ";observedMaxLevel=" + now.maxLevel + ";observedUnlocked=" + now.unlocked + ";variantLoaded=" + _cprLoadedInv + "→" + variantAtDone + ";variantConsumed=" + consumed + ";expectedConsumed=1;labVariantAtDone=" + labAtDone + ";aStageRecipe=" + prismRecipe.RecipeKey + ";lockedBefore=" + _cprAStageLockedBefore + ";unlockedAfter=" + unlockedAfter + ";nativeCompleted=" + prismCompletedNative + ";gateRestored=" + gateRestored + ";originalCompleted=" + _cprOriginalCompleted + ";persistentRareMarker=none;bStageRecipe=none;restoredTechCur=" + h.TechState(techId).curLevel + ";restoredVariantInv=" + pkg.GetItemCount(variantId) + ";restoredSize=" + pkg.size + "/" + _cprOrigSize + ";restoredCurrent=" + h.currentTech + ";nativeManualRoute=true");
            _calibrationPrismResearchSelfTestDone = true;
        }
        private void VoucherBRegistrationSelfTestUpdate()
        {
            _voucherBRegistrationSelfTestDone = true;
            var h = GameMain.history;
            var pkg = GameMain.mainPlayer == null ? null : GameMain.mainPlayer.package;
            var problems = new List<string>();
            int tabValue = AtelierRecipeCatalog.BoundRecipeTabSlot == null ? -1 : AtelierRecipeCatalog.BoundRecipeTabSlot.Value.Value;
            if (tabValue < 0) problems.Add("noTabSlot");
            if (AtelierRecipeCatalog.VoucherRuntimeIds.Count != 0) problems.Add("voucherRuntimeIds=" + AtelierRecipeCatalog.VoucherRuntimeIds.Count);

            RecipeProto[] all = LDB.recipes.dataArray;
            int bStageRecipes = 0;
            for (int i = 0; i < all.Length; i++)
            {
                RecipeProto p = all[i];
                if (p == null || string.IsNullOrEmpty(p.Name)) continue;
                if (p.Name.StartsWith("ateliericarus.recipe.voucher-b.", StringComparison.Ordinal)) bStageRecipes++;
            }
            if (bStageRecipes != 0) problems.Add("bStageRecipes=" + bStageRecipes);

            int tabRecipes = 0, pageDuplicates = 0, allDuplicates = 0;
            var pageGrid = new Dictionary<int, int>();
            var allGrid = new Dictionary<int, int>();
            for (int i = 0; i < all.Length; i++)
            {
                RecipeProto p = all[i];
                if (p == null || p.GridIndex <= 0) continue;
                int seen; allGrid.TryGetValue(p.GridIndex, out seen); allGrid[p.GridIndex] = seen + 1;
                if (p.GridIndex / 1000 != tabValue) continue;
                int pageSeen; pageGrid.TryGetValue(p.GridIndex, out pageSeen); pageGrid[p.GridIndex] = pageSeen + 1;
                if (p.Name != null && p.Name.StartsWith("ateliericarus.recipe.", StringComparison.Ordinal)) tabRecipes++;
            }
            foreach (var kv in pageGrid) if (kv.Value > 1) pageDuplicates++;
            foreach (var kv in allGrid) if (kv.Value > 1) allDuplicates++;
            if (tabRecipes != 17) problems.Add("tabRecipes=" + tabRecipes);
            if (pageDuplicates != 0) problems.Add("pageDuplicates=" + pageDuplicates);
            if (allDuplicates != 0) problems.Add("allRecipeDuplicates=" + allDuplicates);

            var voucherKeys = new List<string>();
            foreach (var k in CombatTalentCatalog.Keys) if (!voucherKeys.Contains(k.ItemId)) voucherKeys.Add(k.ItemId);
            foreach (var n in AlchemyTalentCatalog.All) if (n.IsKey && !voucherKeys.Contains(n.KeyItemId)) voucherKeys.Add(n.KeyItemId);
            int voucherItems = 0;
            foreach (string itemId in voucherKeys)
            {
                int id;
                if (AtelierRuntimeItemMap.TryGet(itemId, out id) && id > 0 && LDB.items.Select(id) != null) voucherItems++; else problems.Add("voucherItem:" + itemId);
            }
            if (voucherItems != 28) problems.Add("voucherItems=" + voucherItems);

            bool craftWithdrawOk = false; string craftDetail = "noPackage";
            if (pkg != null)
            {
                int keyId;
                if (AtelierRuntimeItemMap.TryGet("key.combat.fire.dawn", out keyId))
                {
                    int[] reagentVanillaIds = { 1101, 1110, 1104, 1105, 1111 };
                    var origCounts = new Dictionary<int, int>();
                    foreach (int id in reagentVanillaIds) origCounts[id] = pkg.GetItemCount(id);
                    int origKeyCount = pkg.GetItemCount(keyId);
                    int origSize = pkg.size;
                    // Standalone temporary component: never added to ActiveWorkshops, so no world entity needs removal.
                    var comp = new AlchemyWorkshopComponent();
                    try
                    {
                        if (origSize + 8 < 2000) pkg.SetSize(origSize + 8);
                        int remaining;
                        if (pkg.GetItemCount(1101) < 1) pkg.AddItem(1101, 1, 0, out remaining, false);
                        bool ironReady = pkg.GetItemCount(1101) >= 1;
                        var dep = AtelierWorkshopActions.DepositStarterReagents(comp);
                        var inv = AlchemyInventory.FromSnapshot(comp.InventorySnapshot());
                        bool depOk = dep.Ok && dep.Action == "depositbasic" && ironReady && inv.GetCount("reagent.vanilla.iron", 40, new string[0]) >= 1;
                        AlchemyRecipe recipe;
                        bool recipeOk = AlchemyRecipeCatalog.TryGet("voucher-a.combat-fire-dawn", out recipe) && recipe != null && recipe.OutputItemId == "key.combat.fire.dawn";
                        bool craftOk = false; string craftError = "recipe-missing";
                        if (recipeOk)
                        {
                            var req = new AlchemySynthesisRequest
                            {
                                RecipeKey = recipe.RecipeKey,
                                ProductItemId = recipe.OutputItemId,
                                Panel = recipe.Panel,
                                BaseStackCap = recipe.BaseStackCap,
                                BaseMaterialSlots = recipe.BaseMaterialSlots,
                                Materials = new List<AlchemyMaterialUse> { new AlchemyMaterialUse { Id = "m0", ItemId = "reagent.vanilla.iron", Quality = 40 } },
                                Placements = new List<AlchemyPlacement> { new AlchemyPlacement { MaterialId = "m0", PieceCode = AlchemyPieceCatalog.PieceCodeForItem("reagent.vanilla.iron"), Row = 1, Col = 1 } },
                            };
                            var result = comp.ExecuteManual(req);
                            craftOk = result != null && result.Success;
                            craftError = result == null ? "null-result" : result.Error;
                        }
                        var wr = AtelierWorkshopActions.WithdrawFixedKeys(comp);
                        int keyAdded = pkg.GetItemCount(keyId) - origKeyCount;
                        craftWithdrawOk = depOk && recipeOk && craftOk && wr.Ok && wr.Moved >= 1 && keyAdded == 1;
                        craftDetail = "deposit=[" + dep.ToCode() + "];depOk=" + depOk + ";craftRecipe=voucher-a.combat-fire-dawn;craftOk=" + craftOk + ";craftError=" + craftError + ";withdraw=[" + wr.ToCode() + "];keyAdded=" + keyAdded;
                    }
                    finally
                    {
                        foreach (int id in reagentVanillaIds) RestoreInventoryCount(pkg, id, origCounts[id]);
                        RestoreInventoryCount(pkg, keyId, origKeyCount);
                        if (pkg.size != origSize) pkg.SetSize(origSize);
                        comp.SetInventorySnapshot(new List<AlchemyStack>());
                    }
                }
                else problems.Add("keyCombatFireDawnRuntimeIdMissing");
            }

            bool crownGateOk = false, prismGateOk = false, codexGateOk = false;
            AlchemyRecipe crownRecipe = AlchemyRecipeCatalog.ByCategory(AlchemyRecipeCategory.Voucher).FirstOrDefault(r => r.RequiresQualityCap999);
            AlchemyRecipe prismRecipe;
            AlchemyRecipeCatalog.TryGetByOutput(CalibrationPrismResearchPolicy.PrismOutputItemKey, out prismRecipe);
            AlchemyRecipe codexRecipe;
            AlchemyRecipeCatalog.TryGetByOutput("key.alch.fusion_codex", out codexRecipe);
            int capId = AtelierTalentTechRegistration.QualityCapTechRuntimeId;
            int prismTechId = AtelierTalentTechRegistration.PrismResearchTechRuntimeId;
            if (crownRecipe != null && capId > 0 && h.techStates.ContainsKey(capId))
            {
                var crownReq = new AlchemySynthesisRequest
                {
                    Panel = crownRecipe.Panel,
                    Materials = new List<AlchemyMaterialUse> { new AlchemyMaterialUse { Id = "m0", ItemId = "carrier.elite.echo", Quality = 80 } },
                    Placements = new List<AlchemyPlacement> { new AlchemyPlacement { MaterialId = "m0", PieceCode = "1200000000", Row = 0, Col = 0 } },
                };
                TechState origCap = h.techStates[capId];
                try
                {
                    var off = origCap; off.curLevel = 0; off.unlocked = false; off.maxLevel = Math.Max(1, origCap.maxLevel); off.hashUploaded = 0; h.techStates[capId] = off;
                    string e1;
                    bool before = !AlchemyRecipeCatalog.TryValidateUse(crownRecipe, crownReq, AtelierTalentTechRegistration.IsQualityCap999Completed(h), true, out e1) && e1 == "quality_cap_999_required";
                    var on = off; on.curLevel = on.maxLevel; on.unlocked = false; h.techStates[capId] = on;
                    string e2;
                    bool after = AlchemyRecipeCatalog.TryValidateUse(crownRecipe, crownReq, AtelierTalentTechRegistration.IsQualityCap999Completed(h), true, out e2);
                    crownGateOk = before && after;
                }
                finally { h.techStates[capId] = origCap; }
            }
            if (prismRecipe != null && prismTechId > 0 && h.techStates.ContainsKey(prismTechId))
            {
                var prismReq = new AlchemySynthesisRequest
                {
                    Panel = prismRecipe.Panel,
                    Materials = new List<AlchemyMaterialUse> { new AlchemyMaterialUse { Id = "m0", ItemId = "carrier.elite.echo", Quality = 80 } },
                    Placements = new List<AlchemyPlacement> { new AlchemyPlacement { MaterialId = "m0", PieceCode = "1200000000", Row = 0, Col = 0 } },
                };
                TechState origPrism = h.techStates[prismTechId];
                try
                {
                    var off = origPrism; off.curLevel = 0; off.unlocked = false; off.maxLevel = Math.Max(1, origPrism.maxLevel); off.hashUploaded = 0; h.techStates[prismTechId] = off;
                    string e1;
                    bool before = !AlchemyRecipeCatalog.TryValidateUse(prismRecipe, prismReq, true, AtelierTalentTechRegistration.IsPrismResearchCompleted(h), out e1) && e1 == "prism_research_required";
                    var on = off; on.curLevel = on.maxLevel; on.unlocked = false; h.techStates[prismTechId] = on;
                    string e2;
                    bool after = AlchemyRecipeCatalog.TryValidateUse(prismRecipe, prismReq, true, AtelierTalentTechRegistration.IsPrismResearchCompleted(h), out e2);
                    prismGateOk = before && after;
                }
                finally { h.techStates[prismTechId] = origPrism; }
            }
            if (codexRecipe != null)
            {
                var bothReq = new AlchemySynthesisRequest
                {
                    Panel = codexRecipe.Panel,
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
                string e;
                bool bothOk = AlchemyRecipeCatalog.TryValidateUse(codexRecipe, bothReq, true, true, out e);
                var missingReq = new AlchemySynthesisRequest
                {
                    Panel = codexRecipe.Panel,
                    Materials = bothReq.Materials,
                    Placements = new List<AlchemyPlacement> { new AlchemyPlacement { MaterialId = "e", PieceCode = "1100000000", Row = 0, Col = 0 } },
                };
                bool missingOk = !AlchemyRecipeCatalog.TryValidateUse(codexRecipe, missingReq, true, true, out e) && e == "missing_fixed_input:carrier.elite.crystal";
                codexGateOk = bothOk && missingOk;
            }
            bool gatesOk = crownGateOk && prismGateOk && codexGateOk;
            if (!gatesOk) problems.Add("gates crown=" + crownGateOk + ",prism=" + prismGateOk + ",codex=" + codexGateOk);

            bool migrated = bStageRecipes == 0;
            bool pass = migrated && tabRecipes == 17 && pageDuplicates == 0 && allDuplicates == 0 && voucherItems == 28 && craftWithdrawOk && gatesOk && problems.Count == 0;
            string summary = "migratedToAStage=" + migrated + ";bStageRecipes=" + bStageRecipes + ";tabRecipes=" + tabRecipes + ";voucherItems=" + voucherItems + "/28"
                + ";craftWithdrawOk=" + craftWithdrawOk + ";gatesOk=" + gatesOk + ";pageDuplicates=" + pageDuplicates + ";allRecipeDuplicates=" + allDuplicates;
            Logger.LogInfo("[Atelier-Icarus] [VoucherBRegistrationTest] " + (pass ? "PASS" : "FAIL") + " " + summary + ";" + craftDetail
                + ";crownGateOk=" + crownGateOk + ";prismGateOk=" + prismGateOk + ";codexFixedCoreGateOk=" + codexGateOk
                + ";voucherRuntimeIds=" + AtelierRecipeCatalog.VoucherRuntimeIds.Count
                + ";problems=" + problems.Count + (problems.Count == 0 ? "" : "[" + string.Join(",", problems.Take(12)) + "]") + ";persistentRareMarker=none");
        }
        private void CleanupAlchemyWorkshopSelfTestEntity()
        {
            try
            {
                if (_awsEntityId > 0 && GameMain.localPlanet != null && GameMain.localPlanet.factory != null) GameMain.localPlanet.factory.RemoveEntityWithComponents(_awsEntityId, false);
            }
            catch (Exception ex) { Logger.LogWarning("[Atelier-Icarus] [AlchemyWorkshopBuildingTest] cleanup failed: " + ex.Message); }
            _awsEntityId = 0;
        }
        private void CleanupAlchemyWorkshopUiSelfTestEntity()
        {
            try
            {
                if (_awuEntityId > 0 && GameMain.localPlanet != null && GameMain.localPlanet.factory != null) GameMain.localPlanet.factory.RemoveEntityWithComponents(_awuEntityId, false);
            }
            catch (Exception ex) { Logger.LogWarning("[Atelier-Icarus] [AlchemyWorkshopUiTest] cleanup failed: " + ex.Message); }
            _awuEntityId = 0;
        }
        private void CleanupAlchemyWorkshopUiPreviewEntity()
        {
            try
            {
                if (_awpEntityId > 0 && GameMain.localPlanet != null && GameMain.localPlanet.factory != null) GameMain.localPlanet.factory.RemoveEntityWithComponents(_awpEntityId, false);
                if (_awpCauldronEntityId > 0 && GameMain.localPlanet != null && GameMain.localPlanet.factory != null) GameMain.localPlanet.factory.RemoveEntityWithComponents(_awpCauldronEntityId, false);
                if (_awpTurbineEntityId > 0 && GameMain.localPlanet != null && GameMain.localPlanet.factory != null) GameMain.localPlanet.factory.RemoveEntityWithComponents(_awpTurbineEntityId, false);
            }
            catch (Exception ex) { Logger.LogWarning("[Atelier-Icarus] [AlchemyWorkshopUiPreview] cleanup failed: " + ex.Message); }
            AtelierBuildingVfxManager.SetForcedVisible(_awpEntityId, false);
            AtelierBuildingVfxManager.SetForcedVisible(_awpCauldronEntityId, false);
            RestoreAlchemyWorkshopUiPreviewPackage();
            _awpEntityId = 0;
            _awpCauldronEntityId = 0;
            _awpTurbineEntityId = 0;
            try { AtelierBuildingVfxManager.PruneDeadRigs(); }
            catch (Exception ex) { LogBuildingVfxErrorOnce("preview prune failed " + ex); }
        }
        private bool RestoreAlchemyWorkshopUiPreviewPackage()
        {
            bool ok = true;
            try
            {
                if (GameMain.mainPlayer != null && GameMain.mainPlayer.package != null)
                {
                    var pkg = GameMain.mainPlayer.package;
                    foreach (var kv in _awpOrigPkg)
                    {
                        int cur = pkg.GetItemCount(kv.Key);
                        if (cur > kv.Value) { int inc; pkg.TakeItem(kv.Key, cur - kv.Value, out inc); }
                        else if (cur < kv.Value) { int remInc; pkg.AddItem(kv.Key, kv.Value - cur, 0, out remInc, false); }
                        if (pkg.GetItemCount(kv.Key) != kv.Value) ok = false;
                    }
                }
                else ok = false;
            }
            catch (Exception ex) { Logger.LogWarning("[Atelier-Icarus] [AlchemyWorkshopUiPreview] package-restore failed: " + ex.Message); ok = false; }
            _awpPackageRestored = ok; _awpKeyRestored = ok;
            _awpKeyItemId = 0; _awpKeyOrigCount = -1;
            try
            {
                if (_awpLegacyState != null)
                {
                    _awpLegacyState.workshopStacks = _awpOrigLegacyStacks ?? new List<AlchemyStack>();
                    _awpLegacyRestored = true;
                }
                else _awpLegacyRestored = false;
            }
            catch (Exception ex) { Logger.LogWarning("[Atelier-Icarus] [AlchemyWorkshopUiPreview] legacy-restore failed: " + ex.Message); _awpLegacyRestored = false; }
            _awpLegacyState = null; _awpOrigLegacyStacks = null;
            return ok && _awpLegacyRestored;
        }
        private void AlchemyWorkshopUiPreviewUpdate()
        {
            PlanetFactory factory = GameMain.localPlanet.factory;
            if (_awpPhase == 0)
            {
                int workshopId = AtelierAlchemyWorkshopRegistration.BuildingItemId;
                ItemProto item = LDB.items.Select(workshopId);
                if (item == null) { _alchemyWorkshopUiPreviewDone = true; return; }
                Vector3 p = GameMain.mainPlayer.position; Vector3 up = p.normalized; Vector3 fwd = Vector3.ProjectOnPlane(GameMain.mainPlayer.forward, up).normalized; if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.Cross(up, Vector3.right).normalized;
                Vector3 sunDir = GameMain.localPlanet.runtimeLocalSunDirection;
                float sunDot = sunDir.sqrMagnitude > 0.01f ? Vector3.Dot(up, sunDir.normalized) : 0f;
                bool sunlitPlaced = false;
                Quaternion spotRot = Quaternion.LookRotation(fwd, up);
                float spotRadius = GameMain.localPlanet.realRadius + 0.2f;
                Vector3 spot = (p + fwd * 8f).normalized * spotRadius;
                // Sunlit debug placement: when the player stands in shadow, move the preview building to a clear
                // dry-land spot on the day-side hemisphere so both sides of the workshop window are readable.
                if (sunDir.sqrMagnitude > 0.01f && sunDot < 0.25f)
                {
                    Vector3 dayUp = sunDir.normalized;
                    Vector3 dayFwd = Vector3.Cross(dayUp, Math.Abs(dayUp.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                    float[] sunRadii = { 0f, 10f, 20f, 35f, 55f, 80f };
                    float[] sunYaws = { 0f, 45f, 90f, 135f, 180f, 225f, 270f, 315f };
                    for (int ri = 0; ri < sunRadii.Length && !sunlitPlaced; ri++)
                    {
                        for (int yi = 0; yi < sunYaws.Length; yi++)
                        {
                            Vector3 dir = Quaternion.AngleAxis(sunYaws[yi], dayUp) * dayFwd;
                            Vector3 candDir = (dayUp * GameMain.localPlanet.realRadius + dir * sunRadii[ri]).normalized;
                            float terrainH = GameMain.localPlanet.data == null ? GameMain.localPlanet.realRadius : GameMain.localPlanet.data.QueryHeight(candDir);
                            if (GameMain.localPlanet.data != null && terrainH < GameMain.localPlanet.realRadius - 0.1f) continue;
                            Vector3 candidate = candDir * (Math.Max(GameMain.localPlanet.realRadius, terrainH) + 0.15f);
                            bool clear = true;
                            if (factory != null && factory.entityPool != null)
                            {
                                for (int ei = 0; ei < factory.entityPool.Length; ei++)
                                {
                                    EntityData other = factory.entityPool[ei];
                                    if (other.id <= 0) continue;
                                    if ((other.pos - candidate).sqrMagnitude < 36f) { clear = false; break; }
                                }
                            }
                            if (!clear) continue;
                            spot = candidate;
                            spotRot = Quaternion.LookRotation(Vector3.ProjectOnPlane(dayFwd, candDir).normalized, candDir);
                            sunlitPlaced = true;
                            break;
                        }
                    }
                }
                if (!sunlitPlaced)
                {
                    float[] spotDistances = { 8f, 12f, 16f, 20f, 26f };
                    float[] spotYaws = { 0f, 45f, 90f, 135f, 180f, 225f, 270f, 315f };
                    bool spotFound = false;
                    for (int si = 0; si < spotDistances.Length && !spotFound; si++)
                    {
                        for (int yi = 0; yi < spotYaws.Length; yi++)
                        {
                            Vector3 dir = Quaternion.AngleAxis(spotYaws[yi], up) * fwd;
                            Vector3 candidate = (p + dir * spotDistances[si]).normalized * spotRadius;
                            bool clear = true;
                            if (factory != null && factory.entityPool != null)
                            {
                                for (int ei = 0; ei < factory.entityPool.Length; ei++)
                                {
                                    EntityData other = factory.entityPool[ei];
                                    if (other.id <= 0) continue;
                                    if ((other.pos - candidate).sqrMagnitude < 36f) { clear = false; break; }
                                }
                            }
                            if (clear) { spot = candidate; spotFound = true; break; }
                        }
                    }
                }
                Logger.LogInfo("[Atelier-Icarus] [AlchemyWorkshopUiPreview] spot sunlit=" + sunlitPlaced + " sunDot=" + sunDot.ToString("0.###") + " pos=" + spot);
                EntityData ed = default(EntityData); ed.protoId = (short)workshopId; ed.modelIndex = (short)item.ModelIndex; ed.pos = spot; ed.rot = spotRot; ed.alt = spot.magnitude; ed.localized = true;
                _awpEntityId = factory.AddEntityDataWithComponents(ed, 0);
                AtelierBuildingVfxManager.SetForcedVisible(_awpEntityId, true);
                int cauldronId = AtelierCalibrationStationRegistration.BuildingItemId;
                ItemProto cItem = cauldronId > 0 ? LDB.items.Select(cauldronId) : null;
                if (cItem != null)
                {
                    Vector3 cSide = Vector3.Cross(spot.normalized, fwd).normalized;
                    if (cSide.sqrMagnitude < 0.01f) cSide = Vector3.right;
                    Vector3 cDir = (spot + cSide * 4.2f).normalized;
                    float cTerrainH = GameMain.localPlanet.data != null ? GameMain.localPlanet.data.QueryHeight(cDir) : GameMain.localPlanet.realRadius;
                    Vector3 cSpot = cDir * (Math.Max(GameMain.localPlanet.realRadius, cTerrainH) + 0.15f);
                    Vector3 cFwd = Vector3.ProjectOnPlane(fwd, cDir).normalized;
                    if (cFwd.sqrMagnitude < 0.01f) cFwd = Vector3.Cross(cDir, Vector3.right).normalized;
                    EntityData ced = default(EntityData); ced.protoId = (short)cauldronId; ced.modelIndex = (short)cItem.ModelIndex; ced.pos = cSpot; ced.rot = Quaternion.LookRotation(cFwd, cDir); ced.alt = cSpot.magnitude; ced.localized = true;
                    _awpCauldronEntityId = factory.AddEntityDataWithComponents(ced, 0);
                    AtelierBuildingVfxManager.SetForcedVisible(_awpCauldronEntityId, true);
                }
                _awpTurbineEntityId = SpawnAlchemyWorkshopUiPreviewTurbine(factory, spot, spotRot);
                _awpPhase = 1; return;
            }
            AlchemyWorkshopComponent comp;
            if (!AlchemyWorkshopComponent.TryGetForEntity(factory, _awpEntityId, out comp)) return;
            if (_awpPhase == 1)
            {
                _awpOrigPkg.Clear(); _awpPackageRestored = false; _awpLegacyRestored = false;
                foreach (var itemKey in new[] { "carrier.elite.echo", "carrier.elite.crystal", "carrier.elite.glow", "key.alch.auto_gear" })
                {
                    int trackedId; if (AtelierRuntimeItemMap.TryGet(itemKey, out trackedId) && GameMain.mainPlayer != null && GameMain.mainPlayer.package != null)
                        _awpOrigPkg[trackedId] = GameMain.mainPlayer.package.GetItemCount(trackedId);
                }
                int keyId; if (AtelierRuntimeItemMap.TryGet("key.alch.auto_gear", out keyId) && GameMain.mainPlayer != null && GameMain.mainPlayer.package != null)
                { _awpKeyItemId = keyId; _awpKeyOrigCount = GameMain.mainPlayer.package.GetItemCount(keyId); }
                else { _awpKeyItemId = 0; _awpKeyOrigCount = -1; }
                int glowId, glowAdded = -1;
                if (AtelierRuntimeItemMap.TryGet("carrier.elite.glow", out glowId) && GameMain.mainPlayer != null && GameMain.mainPlayer.package != null)
                { int gRem; glowAdded = GameMain.mainPlayer.package.AddItem(glowId, 2, 0, out gRem, false); }
                _awpLegacyState = AtelierIcarusPlugin.RuntimeTalentState ?? State;
                _awpOrigLegacyStacks = new List<AlchemyStack>();
                if (_awpLegacyState != null)
                {
                    if (_awpLegacyState.workshopStacks != null) for (int li = 0; li < _awpLegacyState.workshopStacks.Count; li++) _awpOrigLegacyStacks.Add(_awpLegacyState.workshopStacks[li].Clone());
                    _awpLegacyState.workshopStacks = new List<AlchemyStack> { new AlchemyStack("carrier.elite.echo", 1, 80, new[] { "mist_echo" }) };
                }
                else _awpLegacyRestored = true;
                var seed = new AlchemyInventory(); int rem;
                seed.Add(new AlchemyStack("carrier.elite.echo", 5, 80, new[] { "mist_echo" }), 100, out rem);
                seed.Add(new AlchemyStack("carrier.elite.crystal", 3, 70, new[] { "mist_crystal" }), 100, out rem);
                seed.Add(new AlchemyStack("mat.boss.essence", 4, 60, new string[0]), 100, out rem);
                seed.Add(new AlchemyStack("workshop.selftest.product", 2, 90, new[] { "mist_echo", "mist_crystal" }), 100, out rem);
                comp.SetInventorySnapshot(seed.ExportSnapshot());
                var previewReq = new AlchemySynthesisRequest
                {
                    RecipeKey = "workshop.preview.scheme", ProductItemId = "workshop.selftest.product", Panel = PanelTemplate.Standard(3),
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
                comp.SeedAutoStateForPersistenceTest(AlchemyScheme.Capture(previewReq, true, 5, 0), 0, 0);
                AtelierWorkshopUi.EnsureInspectHook();
                AtelierWorkshopUi.OnInspecteeChange(EObjectType.None, _awpEntityId);
                _awpOpenTick = GameMain.gameTick; _awpPhase = 2;
                Logger.LogInfo("[Atelier-Icarus] [AlchemyWorkshopUiPreview] opened entity=" + _awpEntityId + ";holdTicks=3600;stacks=4;keyOrig=" + _awpKeyOrigCount + ";glowSeed=" + glowAdded + ";legacySeed=1;scheme=1;cauldronEntity=" + _awpCauldronEntityId + ";turbineEntity=" + _awpTurbineEntityId);
                return;
            }
            if (!_awpCalibrationSeeded && SeedAlchemyWorkshopUiPreviewCalibrationJob(factory)) _awpCalibrationSeeded = true;
            if (!_awpVfxLogged && GameMain.gameTick >= _awpOpenTick + 10)
            {
                _awpVfxLogged = true;
                int calProgress = -1; bool calPowered = false, calBlocked = false;
                CalibrationStationComponent cal;
                if (CalibrationStationComponent.TryGetForEntity(factory, _awpCauldronEntityId, out cal))
                { calProgress = cal.ProgressTicks; calPowered = cal.LastPowered; calBlocked = cal.OutputBlocked; }
                Logger.LogInfo("[Atelier-Icarus] [AlchemyWorkshopUiPreview] vfxRigs=" + AtelierBuildingVfxManager.ActiveRigCount + ";vfxShader=" + AtelierBuildingVfxManager.ActiveShaderName
                    + ";turbineEntity=" + _awpTurbineEntityId + ";calJobSeeded=" + _awpCalibrationSeeded + ";calProgress=" + calProgress + ";calPowered=" + calPowered + ";calBlocked=" + calBlocked
                    + ";wsAuto=" + comp.HasAutoScheme + ";wsPowered=" + comp.LastPowered);
            }
            if (GameMain.gameTick - _awpOpenTick > 3600)
            {
                int entityBefore = _awpEntityId, cauldronBefore = _awpCauldronEntityId, turbineBefore = _awpTurbineEntityId;
                AtelierWorkshopUi.CloseWindow(); CleanupAlchemyWorkshopUiPreviewEntity();
                AtelierBuildingVfxManager.PruneDeadRigs();
                Logger.LogInfo("[Atelier-Icarus] [AlchemyWorkshopUiPreview] closed-clean entity=" + entityBefore + ";cauldronEntity=" + cauldronBefore + ";turbineEntity=" + turbineBefore + ";activeEnd=" + AlchemyWorkshopComponent.RegisteredWorkshopCount + ";keyRestoredOk=" + _awpKeyRestored + ";pkgRestoredOk=" + _awpPackageRestored + ";legacyRestoredOk=" + _awpLegacyRestored);
                Logger.LogInfo("[Atelier-Icarus] [AlchemyWorkshopUiPreview] vfxRigsEnd=" + AtelierBuildingVfxManager.ActiveRigCount + ";vfxShader=" + AtelierBuildingVfxManager.ActiveShaderName);
                _alchemyWorkshopUiPreviewDone = true;
            }
        }
        private int SpawnAlchemyWorkshopUiPreviewTurbine(PlanetFactory factory, Vector3 spot, Quaternion spotRot)
        {
            if (factory == null) return 0;
            const int windTurbineProtoId = 2203;
            ItemProto turbineItem = LDB.items.Select(windTurbineProtoId);
            if (turbineItem == null) { Logger.LogWarning("[Atelier-Icarus] [AlchemyWorkshopUiPreview] wind turbine proto missing: " + windTurbineProtoId); return 0; }
            float radius = GameMain.localPlanet.realRadius;
            Vector3 up = spot.sqrMagnitude > 1e-6f ? spot.normalized : Vector3.up;
            Vector3 fwd = Vector3.ProjectOnPlane(spotRot * Vector3.forward, up);
            if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.Cross(up, Vector3.right);
            fwd.Normalize();
            // Search around the preview spot for a dry, unobstructed landing site ~7 m away so the turbine powers both
            // the workshop and the cauldron; no player inventory or save data is touched by this temporary entity.
            float[] distances = { 7f, 6.5f, 7.5f, 6f };
            float[] yaws = { 0f, 30f, -30f, 60f, -60f, 90f, -90f, 120f, -120f, 150f, -150f, 180f };
            bool found = false;
            Vector3 chosen = spot;
            for (int di = 0; di < distances.Length && !found; di++)
            {
                for (int yi = 0; yi < yaws.Length; yi++)
                {
                    Vector3 dir = Quaternion.AngleAxis(yaws[yi], up) * fwd;
                    Vector3 candidateDir = (up * radius + dir * distances[di]).normalized;
                    float terrainHeight = GameMain.localPlanet.data == null ? radius : GameMain.localPlanet.data.QueryHeight(candidateDir);
                    if (GameMain.localPlanet.data != null && terrainHeight < radius - 0.1f) continue;
                    Vector3 candidate = candidateDir * (Math.Max(radius, terrainHeight) + 0.2f);
                    bool clear = true;
                    if (factory.entityPool != null)
                    {
                        for (int ei = 0; ei < factory.entityPool.Length; ei++)
                        {
                            EntityData other = factory.entityPool[ei];
                            if (other.id <= 0) continue;
                            if ((other.pos - candidate).sqrMagnitude < 25f) { clear = false; break; }
                        }
                    }
                    if (!clear) continue;
                    chosen = candidate;
                    found = true;
                    break;
                }
            }
            if (!found)
            {
                Logger.LogWarning("[Atelier-Icarus] [AlchemyWorkshopUiPreview] turbine placement failed: no dry clear spot near " + spot);
                return 0;
            }
            Vector3 turbineUp = chosen.normalized;
            Vector3 turbineFwd = Vector3.ProjectOnPlane(fwd, turbineUp);
            if (turbineFwd.sqrMagnitude < 1e-6f) turbineFwd = Vector3.Cross(turbineUp, Vector3.right);
            turbineFwd.Normalize();
            EntityData ed = default(EntityData);
            ed.protoId = (short)windTurbineProtoId; ed.modelIndex = (short)turbineItem.ModelIndex; ed.pos = chosen;
            ed.rot = Quaternion.LookRotation(turbineFwd, turbineUp); ed.alt = chosen.magnitude; ed.localized = true;
            int id = factory.AddEntityDataWithComponents(ed, 0);
            Logger.LogInfo("[Atelier-Icarus] [AlchemyWorkshopUiPreview] turbine id=" + id + ";proto=" + windTurbineProtoId + ";pos=" + chosen + ";dist=" + Vector3.Distance(spot, chosen).ToString("0.###"));
            return id;
        }
        private bool SeedAlchemyWorkshopUiPreviewCalibrationJob(PlanetFactory factory)
        {
            if (factory == null || _awpCauldronEntityId <= 0 || !CalibrationRuntimeConfig.Resolved) return false;
            CalibrationStationComponent station;
            if (!CalibrationStationComponent.TryGetForEntity(factory, _awpCauldronEntityId, out station) || station == null) return false;
            if (station.ProgressTicks > 0 || station.CompletedCount > 0) return true;
            StorageComponent storage = station.GetStorageComponent();
            if (storage == null || storage.grids == null) return false;
            int moduleId = 0, dataId = 0, remain;
            foreach (GearBaseDef baseDef in GearCatalog.Bases)
            {
                if (CalibrationRuntimeConfig.ModuleIds.TryGetValue(baseDef.Id, out moduleId) && moduleId > 0) break;
            }
            if (moduleId <= 0 || !CalibrationRuntimeConfig.DataIds.TryGetValue(CalibrationTier.T1, out dataId) || dataId <= 0) return false;
            // Only the temporary cauldron's own storage is seeded (never the player package or legacy save state).
            if (storage.GetItemCount(moduleId) < 1) storage.AddItem(moduleId, 1, 0, out remain, false);
            if (storage.GetItemCount(dataId) < 1) storage.AddItem(dataId, 1, 0, out remain, false);
            storage.NotifyStorageChange();
            Logger.LogInfo("[Atelier-Icarus] [AlchemyWorkshopUiPreview] cauldron job seed entity=" + _awpCauldronEntityId + ";module=" + moduleId + ";data=" + dataId + ";moduleCount=" + storage.GetItemCount(moduleId) + ";dataCount=" + storage.GetItemCount(dataId));
            return true;
        }
        private void CleanupWorkshopStressSelfTestEntity()
        {
            try
            {
                PlanetFactory f = GameMain.localPlanet == null ? null : GameMain.localPlanet.factory;
                if (f != null && _wstSecondEntityId > 0) f.RemoveEntityWithComponents(_wstSecondEntityId, false);
                if (f != null && _wstEntityId > 0) f.RemoveEntityWithComponents(_wstEntityId, false);
            }
            catch (Exception ex) { Logger.LogWarning("[Atelier-Icarus] [AlchemyWorkshopStressTest] cleanup failed: " + ex.Message); }
            _wstEntityId = 0; _wstComp = null; _wstSecondEntityId = 0; _wstSecondComp = null;
        }
        private void FinishWorkshopStressCleanupAndLog(bool evaluated)
        {
            AlchemyWorkshopComponent ca = _wstComp; AlchemyWorkshopComponent cb = _wstSecondComp;
            try { if (ca != null) ca.DisarmAutoScheme(); if (cb != null) cb.DisarmAutoScheme(); } catch { }
            CleanupWorkshopStressSelfTestEntity();
            RestoreWorkshopStressNativeState();
            int activeEnd = AlchemyWorkshopComponent.RegisteredWorkshopCount; bool cleanupOk = activeEnd == _wstBeforeCount;
            bool pass = evaluated && _wstOutageOk && _wstPowerOk && _wstTightOk && _wstSecondOk && cleanupOk;
            Logger.LogInfo("[Atelier-Icarus] [AlchemyWorkshopStressTest] " + (pass ? "PASS" : "FAIL") + " " + _wstOutageDetail + ";" + _wstPowerDetail + ";" + _wstTightDetail + ";" + _wstSecondDetail + ";nativeRestored=true;twk01AfterRestore=" + AtelierNativeTalentSnapshot.Alchemy.TWK01 + ";activeBefore=" + _wstBeforeCount + ";activeEnd=" + activeEnd + ";cleanupOk=" + cleanupOk);
            _workshopAutoStressSelfTestDone = true;
        }
        private void RestoreWorkshopStressNativeState()
        {
            if (_wstTechSaved && GameMain.history != null)
            {
                if (_wstTwk01Id > 0) GameMain.history.techStates[_wstTwk01Id] = _wstOrigTwk01;
                if (_wstTw04Id > 0) GameMain.history.techStates[_wstTw04Id] = _wstOrigTw04;
                AtelierNativeTalentSnapshot.Refresh(GameMain.history);
            }
            _wstTechSaved = false;
        }
        private void WorkshopAutoStressSelfTestUpdate()
        {
            PlanetFactory factory = GameMain.localPlanet.factory;
            if (_wstPhase == 0)
            {
                _wstBeforeCount = AlchemyWorkshopComponent.RegisteredWorkshopCount;
                int workshopId = AtelierAlchemyWorkshopRegistration.BuildingItemId;
                ItemProto item = LDB.items.Select(workshopId);
                if (item == null) { Logger.LogInfo("[Atelier-Icarus] [AlchemyWorkshopStressTest] FAIL item-proto-missing"); _workshopAutoStressSelfTestDone = true; return; }
                Vector3 p = GameMain.mainPlayer.position; Vector3 up = p.normalized; Vector3 fwd = Vector3.ProjectOnPlane(GameMain.mainPlayer.forward, up).normalized; if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.Cross(up, Vector3.right).normalized;
                Vector3 spot = (p + fwd * 3f).normalized * (GameMain.localPlanet.realRadius + 0.2f);
                EntityData ed = default(EntityData); ed.protoId = (short)workshopId; ed.modelIndex = (short)item.ModelIndex; ed.pos = spot; ed.rot = Quaternion.LookRotation(fwd, up); ed.alt = spot.magnitude; ed.localized = true;
                _wstEntityId = factory.AddEntityDataWithComponents(ed, 0); _wstSpawnTick = GameMain.gameTick; _wstPhase = 1;
                return;
            }
            if (_wstPhase == 1)
            {
                AlchemyWorkshopComponent comp;
                if (!AlchemyWorkshopComponent.TryGetForEntity(factory, _wstEntityId, out comp) || comp == null)
                {
                    if (GameMain.gameTick - _wstSpawnTick > 120) { Logger.LogInfo("[Atelier-Icarus] [AlchemyWorkshopStressTest] FAIL component-not-attached"); CleanupWorkshopStressSelfTestEntity(); _workshopAutoStressSelfTestDone = true; }
                    return;
                }
                var twk01 = AtelierTalentTechRegistration.Specs.First(x => x.NodeId == "TWK01");
                var tw04 = AtelierTalentTechRegistration.Specs.First(x => x.NodeId == "TW04");
                _wstTwk01Id = twk01.PreferredId; _wstTw04Id = tw04.PreferredId;
                _wstOrigTwk01 = GameMain.history.TechState(_wstTwk01Id); _wstOrigTw04 = GameMain.history.TechState(_wstTw04Id); _wstTechSaved = true;
                var s1 = _wstOrigTwk01; s1.unlocked = true; s1.maxLevel = Math.Max(1, s1.maxLevel); s1.curLevel = 1; GameMain.history.techStates[_wstTwk01Id] = s1;
                var s4 = _wstOrigTw04; s4.unlocked = true; s4.maxLevel = Math.Max(5, s4.maxLevel); s4.curLevel = 5; GameMain.history.techStates[_wstTw04Id] = s4;
                AtelierNativeTalentSnapshot.Refresh(GameMain.history);
                var seed = new AlchemyInventory(); int rem;
                seed.Add(new AlchemyStack("carrier.elite.echo", 5, 80, new[] { "mist_echo" }), 100, out rem);
                seed.Add(new AlchemyStack("carrier.elite.crystal", 3, 70, new[] { "mist_crystal" }), 100, out rem);
                comp.SetInventorySnapshot(seed.ExportSnapshot()); comp.DisarmAutoScheme();
                Func<AlchemySynthesisRequest> buildReq = () => new AlchemySynthesisRequest
                {
                    RecipeKey = "workshop.stress.selftest", ProductItemId = "workshop.autoselftest.product", Panel = PanelTemplate.Standard(3),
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
                var outageScheme = AlchemyScheme.Capture(buildReq(), true, 2, 500);
                bool detached = comp.DetachPowerConsumerForTest();
                comp.ArmAutoScheme(outageScheme);
                _wstComp = comp; _wstStageStartTick = GameMain.gameTick; _wstPhase = 2;
                Logger.LogInfo("[Atelier-Icarus] [AlchemyWorkshopStressTest] ARMED-OUTAGE entity=" + _wstEntityId + ";detached=" + detached + ";pcIdAfterDetach=" + comp.PowerConsumerId + ";baseTicks=2;basePower=500;twk01=" + AtelierNativeTalentSnapshot.Alchemy.TWK01 + ";tw04=" + AtelierNativeTalentSnapshot.Alchemy.TW04);
                return;
            }
            if (_wstComp == null) { _workshopAutoStressSelfTestDone = true; return; }
            AlchemyWorkshopComponent c = _wstComp;
            if (_wstPhase == 2)
            {
                if (GameMain.gameTick - _wstStageStartTick < 8) return;
                var inv = AlchemyInventory.FromSnapshot(c.InventorySnapshot());
                int echo = inv.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }); int crystal = inv.GetCount("carrier.elite.crystal", 70, new[] { "mist_crystal" });
                _wstOutageOk = c.AutoCompletedCount == 0 && c.CycleProgressTicks == 0 && c.AutoLastStatus == "no_power" && !c.LastPowered && c.PowerConsumerId == 0 && echo == 5 && crystal == 3 && c.UpdateCalls > 0;
                _wstOutageDetail = "outageOk=" + _wstOutageOk + ";outageCompletions=" + c.AutoCompletedCount + ";outageProgress=" + c.CycleProgressTicks + ";outageStatus=" + c.AutoLastStatus + ";outagePowered=" + c.LastPowered + ";outageEcho=" + echo + ";outageCrystal=" + crystal + ";outageUpdateCalls=" + c.UpdateCalls;
                bool attached = c.AttachPowerConsumer();
                _wstStageStartTick = GameMain.gameTick; _wstPhase = 3;
                Logger.LogInfo("[Atelier-Icarus] [AlchemyWorkshopStressTest] OUTAGE-" + (_wstOutageOk ? "PASS" : "FAIL") + " " + _wstOutageDetail + ";reattached=" + attached + ";pcId=" + c.PowerConsumerId);
                return;
            }
            if (_wstPhase == 3)
            {
                int delta = c.AutoCompletedCount;
                if (delta < 1 && GameMain.gameTick - _wstStageStartTick < 45) return;
                var inv = AlchemyInventory.FromSnapshot(c.InventorySnapshot());
                int echo = inv.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }); int crystal = inv.GetCount("carrier.elite.crystal", 70, new[] { "mist_crystal" });
                int product = inv.GetCount("workshop.autoselftest.product", 90, new[] { "mist_crystal", "mist_echo" });
                bool one = delta == 1 && product == 1 && echo == 3 && crystal == 2 && c.AutoTw04GrantedTotal == 0 && c.BatchProgress == 5;
                bool two = delta == 2 && product == 3 && echo == 1 && crystal == 1 && c.AutoTw04GrantedTotal == 1 && c.BatchProgress == 0;
                bool statusOk = c.AutoLastStatus == "ok" || c.AutoLastStatus == "in_progress" || c.AutoLastStatus == "ready";
                _wstPowerOk = c.LastPowered && (one || two) && statusOk;
                _wstResumeCompletions = delta;
                _wstPowerDetail = "powerResumeOk=" + _wstPowerOk + ";powered=" + c.LastPowered + ";gridServe=" + c.LastGridServe + ";resumeCompletions=" + delta + ";product=" + product + ";echo=" + echo + ";crystal=" + crystal + ";tw04Granted=" + c.AutoTw04GrantedTotal + ";batchProgress=" + c.BatchProgress + ";autoStatus=" + c.AutoLastStatus + ";ticksAfterReattach=" + (GameMain.gameTick - _wstStageStartTick);
                Logger.LogInfo("[Atelier-Icarus] [AlchemyWorkshopStressTest] POWER-" + (_wstPowerOk ? "PASS" : "FAIL") + " " + _wstPowerDetail);
                c.DisarmAutoScheme();
                var seed2 = new AlchemyInventory(); int rem2;
                seed2.Add(new AlchemyStack("carrier.elite.echo", 10, 80, new[] { "mist_echo" }), 100, out rem2);
                seed2.Add(new AlchemyStack("carrier.elite.crystal", 5, 70, new[] { "mist_crystal" }), 100, out rem2);
                c.SetInventorySnapshot(seed2.ExportSnapshot());
                Func<AlchemySynthesisRequest> tightReq = () => new AlchemySynthesisRequest
                {
                    RecipeKey = "workshop.stress.tight", ProductItemId = "workshop.autoselftest.product", Panel = PanelTemplate.Standard(3),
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
                    BaseStackCap = 1, QualityCap = 100, Talents = new AlchemyTalentRanks(),
                };
                var tightScheme = AlchemyScheme.Capture(tightReq(), true, 1, 0);
                _wstBaseCompleted = c.AutoCompletedCount; _wstBaseGranted = c.AutoTw04GrantedTotal;
                c.SeedAutoStateForPersistenceTest(tightScheme, 0, 5);
                _wstStageStartTick = GameMain.gameTick; _wstPhase = 4;
                return;
            }
            if (_wstPhase == 4)
            {
                bool held = (c.AutoLastStatus ?? string.Empty).StartsWith("output_storage_full", StringComparison.Ordinal);
                if (!held && GameMain.gameTick - _wstStageStartTick < 25) return;
                var inv = AlchemyInventory.FromSnapshot(c.InventorySnapshot());
                int echo = inv.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }); int crystal = inv.GetCount("carrier.elite.crystal", 70, new[] { "mist_crystal" });
                int product = inv.GetCount("workshop.autoselftest.product", 90, new[] { "mist_crystal", "mist_echo" });
                int completedDelta = c.AutoCompletedCount - _wstBaseCompleted; int grantedDelta = c.AutoTw04GrantedTotal - _wstBaseGranted;
                _wstTightOk = held && completedDelta == 1 && grantedDelta == 0 && c.BatchProgress == 10 && c.CycleProgressTicks == 1 && product == 1 && echo == 8 && crystal == 4 && c.LastPowered;
                _wstTightDetail = "tightOk=" + _wstTightOk + ";heldStatus=" + c.AutoLastStatus + ";completedDelta=" + completedDelta + ";grantedDelta=" + grantedDelta + ";tw04Progress=" + c.BatchProgress + ";cycleProgress=" + c.CycleProgressTicks + ";product=" + product + ";echo=" + echo + ";crystal=" + crystal + ";powered=" + c.LastPowered + ";ticksAfterArm=" + (GameMain.gameTick - _wstStageStartTick);
                Logger.LogInfo("[Atelier-Icarus] [AlchemyWorkshopStressTest] TIGHT-" + (_wstTightOk ? "PASS" : "FAIL") + " " + _wstTightDetail);
                int workshopId = AtelierAlchemyWorkshopRegistration.BuildingItemId; ItemProto item2 = LDB.items.Select(workshopId);
                if (item2 == null) { _wstSecondDetail = "secondItemMissing"; FinishWorkshopStressCleanupAndLog(false); return; }
                Vector3 p2 = GameMain.mainPlayer.position; Vector3 up2 = p2.normalized; Vector3 fwd2 = Vector3.ProjectOnPlane(GameMain.mainPlayer.forward, up2).normalized; if (fwd2.sqrMagnitude < 0.01f) fwd2 = Vector3.Cross(up2, Vector3.right).normalized;
                Vector3 spot2 = (p2 + fwd2 * 6f).normalized * (GameMain.localPlanet.realRadius + 0.2f);
                EntityData ed2 = default(EntityData); ed2.protoId = (short)workshopId; ed2.modelIndex = (short)item2.ModelIndex; ed2.pos = spot2; ed2.rot = Quaternion.LookRotation(fwd2, up2); ed2.alt = spot2.magnitude; ed2.localized = true;
                _wstSecondEntityId = GameMain.localPlanet.factory.AddEntityDataWithComponents(ed2, 0); _wstSecondSpawnTick = GameMain.gameTick; _wstPhase = 5;
                Logger.LogInfo("[Atelier-Icarus] [AlchemyWorkshopStressTest] SPAWN-SECOND entity=" + _wstSecondEntityId);
                return;
            }
            if (_wstPhase == 5)
            {
                AlchemyWorkshopComponent cB;
                if (!AlchemyWorkshopComponent.TryGetForEntity(GameMain.localPlanet.factory, _wstSecondEntityId, out cB) || cB == null)
                {
                    if (GameMain.gameTick - _wstSecondSpawnTick > 120) { _wstSecondDetail = "secondComponentNotAttached"; Logger.LogInfo("[Atelier-Icarus] [AlchemyWorkshopStressTest] FAIL second-component-not-attached"); FinishWorkshopStressCleanupAndLog(false); }
                    return;
                }
                var seedB = new AlchemyInventory(); int remB;
                seedB.Add(new AlchemyStack("carrier.elite.echo", 3, 80, new[] { "mist_echo" }), 100, out remB);
                seedB.Add(new AlchemyStack("carrier.elite.crystal", 2, 70, new[] { "mist_crystal" }), 100, out remB);
                cB.SetInventorySnapshot(seedB.ExportSnapshot()); cB.DisarmAutoScheme();
                Func<AlchemySynthesisRequest> reqB = () => new AlchemySynthesisRequest
                {
                    RecipeKey = "workshop.stress.second", ProductItemId = "workshop.autoselftest.product", Panel = PanelTemplate.Standard(3),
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
                cB.ArmAutoScheme(AlchemyScheme.Capture(reqB(), true, 3, 0));
                _wstSecondComp = cB; _wstSecondStartTick = GameMain.gameTick; _wstPhase = 6;
                Logger.LogInfo("[Atelier-Icarus] [AlchemyWorkshopStressTest] ARMED-SECOND entity=" + _wstSecondEntityId + ";baseTicks=3;basePower=0;echo=3;crystal=2");
                return;
            }
            if (_wstPhase == 6)
            {
                AlchemyWorkshopComponent cB = _wstSecondComp; AlchemyWorkshopComponent cA = _wstComp;
                if (cB == null || cA == null) { _wstSecondDetail = "componentMissingAtSecondEval"; FinishWorkshopStressCleanupAndLog(false); return; }
                bool bHeld = (cB.AutoLastStatus ?? string.Empty).StartsWith("insufficient_inventory", StringComparison.Ordinal);
                if (!bHeld && GameMain.gameTick - _wstSecondStartTick < 35) return;
                var invB = AlchemyInventory.FromSnapshot(cB.InventorySnapshot());
                int bEcho = invB.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }); int bCrystal = invB.GetCount("carrier.elite.crystal", 70, new[] { "mist_crystal" });
                int bProduct = invB.GetCount("workshop.autoselftest.product", 90, new[] { "mist_crystal", "mist_echo" });
                bool bOk = cB.AutoCompletedCount == 1 && cB.AutoTw04GrantedTotal == 0 && cB.BatchProgress == 5 && cB.CycleProgressTicks == cB.EffectiveCycleRequiredTicks && bHeld && bEcho == 1 && bCrystal == 1 && bProduct == 1;
                var invA = AlchemyInventory.FromSnapshot(cA.InventorySnapshot());
                int aEcho = invA.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }); int aCrystal = invA.GetCount("carrier.elite.crystal", 70, new[] { "mist_crystal" });
                int aProduct = invA.GetCount("workshop.autoselftest.product", 90, new[] { "mist_crystal", "mist_echo" });
                bool aStill = aEcho == 8 && aCrystal == 4 && aProduct == 1 && cA.BatchProgress == 10 && cA.CycleProgressTicks == cA.EffectiveCycleRequiredTicks && (cA.AutoLastStatus ?? string.Empty).StartsWith("output_storage_full", StringComparison.Ordinal);
                string aggStatus = AtelierWorkshopHost.InventoryStatus(AtelierIcarusPlugin.RuntimeTalentState ?? State);
                                bool aggOk = aggStatus.Contains("ok=workshopBuildings;activeBuildings=2;stacks=6;totalItems=16;autoBuildings=2;") && aggStatus.Contains("#" + _wstEntityId + "{") && aggStatus.Contains("#" + _wstSecondEntityId + "{");
                bool multiLegacyCmdOk = false; string multiLegacyCmd = ""; string multiLegacyExplicitCmd = "";
                var legacyStressState = AtelierIcarusPlugin.RuntimeTalentState ?? State;
                if (legacyStressState != null)
                {
                    var origLegacyStress = new List<AlchemyStack>();
                    if (legacyStressState.workshopStacks != null) for (int i = 0; i < legacyStressState.workshopStacks.Count; i++) origLegacyStress.Add(legacyStressState.workshopStacks[i].Clone());
                    try
                    {
                        legacyStressState.workshopStacks = new List<AlchemyStack> { new AlchemyStack("carrier.elite.echo", 1, 80, new[] { "mist_echo" }) };
                        string r = AtelierWorkshopHost.MigrateLegacyInventoryCommand(legacyStressState, "");
                        multiLegacyCmd = r;
                        bool omittedLegacyOk = r == "legacyMigrate;ok=False;error=multiple_active_workshops_specify_entityId" && legacyStressState.workshopStacks != null && legacyStressState.workshopStacks.Count == 1 && legacyStressState.workshopStacks[0].Count == 1;
                        var explicitBefore = cA.InventorySnapshot();
                        string r2 = AtelierWorkshopHost.MigrateLegacyInventoryCommand(legacyStressState, _wstEntityId.ToString());
                        multiLegacyExplicitCmd = r2;
                        var invExplicit = AlchemyInventory.FromSnapshot(cA.InventorySnapshot());
                        bool explicitLegacyOk = r2 == "legacyMigrate;ok=True;movedStacks=1;movedItems=1;remainderItems=0;legacyStacksLeft=0;targetStacks=3;targetTotalItems=14"
                            && legacyStressState.workshopStacks != null && legacyStressState.workshopStacks.Count == 0
                            && invExplicit.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }) == 9 && invExplicit.TotalItems == 14;
                        cA.SetInventorySnapshot(explicitBefore);
                        multiLegacyCmdOk = omittedLegacyOk && explicitLegacyOk;
                    }
                    finally { legacyStressState.workshopStacks = origLegacyStress; }
                }
                Logger.LogInfo("[Atelier-Icarus] [AlchemyWorkshopStressTest] INTEROP2 " + aggStatus);
                _wstSecondOk = bOk && aStill && aggOk && multiLegacyCmdOk;
                _wstSecondDetail = "secondOk=" + bOk + ";twoBuildingIndependentOk=" + (bOk && aStill) + ";interopAggOk=" + aggOk + ";bCompleted=" + cB.AutoCompletedCount + ";bProgress=" + cB.CycleProgressTicks + ";bTw04=" + cB.BatchProgress + ";bStatus=" + cB.AutoLastStatus + ";bProduct=" + bProduct + ";bEcho=" + bEcho + ";bCrystal=" + bCrystal + ";aProduct=" + aProduct + ";aBatch=" + cA.BatchProgress + ";aCycle=" + cA.CycleProgressTicks + ";multiLegacyCmdOk=" + multiLegacyCmdOk + ";multiLegacyCmd=[" + multiLegacyCmd + "];multiLegacyExplicitCmd=[" + multiLegacyExplicitCmd + "]";
                FinishWorkshopStressCleanupAndLog(true);
            }
        }
        private static Vector3 MpfSurface(Vector3 centerDir, Vector3 fwd, Vector3 right, float radius, float alongFwd, float alongRight)
        {
            // centerDir is a unit vector while alongFwd/alongRight are metres: scale the unit vector by the planet
            // radius before adding the tangent-plane offsets, otherwise buildings scatter far beyond power range.
            Vector3 dir = (centerDir * radius + fwd * alongFwd + right * alongRight).normalized;
            return dir * (radius + 0.2f);
        }
        private static PlanetData MpfPickRemotePlanet(PlanetData local)
        {
            // Prefer a solid planet with usable wind in the same system, then one anywhere in the galaxy; a zero-wind
            // planet (e.g. Vocano) yields no wind-turbine capacity and no live power on the remote factory. Only when
            // no wind planet exists anywhere do we fall back to the highest-wind fresh-world candidate.
            PlanetData bestLocal = null; float bestLocalWind = -1f;
            if (GameMain.localStar != null && GameMain.localStar.planets != null)
            {
                for (int i = 0; i < GameMain.localStar.planets.Length; i++)
                {
                    PlanetData pl = GameMain.localStar.planets[i];
                    if (pl == null || local == null || pl.id == local.id || pl.type == EPlanetType.Gas) continue;
                    if (pl.windStrength > bestLocalWind) { bestLocalWind = pl.windStrength; bestLocal = pl; }
                }
            }
            if (bestLocal != null && bestLocalWind > 0.2f) return bestLocal;
            PlanetData bestWindPlanet = null; float bestWind = 0.2f;
            PlanetData best = null; float anyWind = -1f;
            if (GameMain.galaxy != null && GameMain.galaxy.stars != null)
            {
                for (int s = 0; s < GameMain.galaxy.stars.Length; s++)
                {
                    StarData st = GameMain.galaxy.stars[s];
                    if (st == null || st.planets == null) continue;
                    for (int i = 0; i < st.planets.Length; i++)
                    {
                        PlanetData pl = st.planets[i];
                        if (pl == null || local == null || pl.id == local.id || pl.type == EPlanetType.Gas) continue;
                        if (pl.windStrength > bestWind) { bestWind = pl.windStrength; bestWindPlanet = pl; }
                        if (pl.windStrength > anyWind) { anyWind = pl.windStrength; best = pl; }
                    }
                }
            }
            if (bestWindPlanet != null) return bestWindPlanet;
            if (bestLocal != null) return bestLocal;
            return best;
        }
        private static string MpfPowerDiag(PlanetFactory factory, int turbineId, int consumerEntityId)
        {
            if (factory == null || factory.powerSystem == null || factory.entityPool == null) return "rGenNet=-1;rGenCap=0;rWsANet=-1;rWsAServe=0";
            PowerSystem ps = factory.powerSystem;
            int genId = turbineId > 0 && turbineId < factory.entityPool.Length ? factory.entityPool[turbineId].powerGenId : 0;
            int conId = consumerEntityId > 0 && consumerEntityId < factory.entityPool.Length ? factory.entityPool[consumerEntityId].powerConId : 0;
            int genNet = -1; long genCap = 0L;
            if (genId > 0 && genId < ps.genPool.Length) { genNet = ps.genPool[genId].networkId; genCap = ps.genPool[genId].capacityCurrentTick; }
            int wsNet = -1; float wsServe = 0f;
            if (conId > 0 && conId < ps.consumerPool.Length) wsNet = ps.consumerPool[conId].networkId;
            if (wsNet >= 0 && ps.networkServes != null && wsNet < ps.networkServes.Length) wsServe = ps.networkServes[wsNet];
            return "rGenNet=" + genNet + ";rGenCap=" + genCap + ";rWsANet=" + wsNet + ";rWsAServe=" + wsServe;
        }
        private static int MpfSpawn(PlanetFactory factory, int itemId, Vector3 pos, Vector3 up, Vector3 fwd)
        {
            ItemProto proto = LDB.items.Select(itemId);
            if (factory == null || proto == null) return 0;
            EntityData ed = default(EntityData);
            ed.protoId = (short)itemId; ed.modelIndex = (short)proto.ModelIndex; ed.pos = pos;
            ed.rot = Quaternion.LookRotation(fwd, up); ed.alt = pos.magnitude; ed.localized = true;
            return factory.AddEntityDataWithComponents(ed, 0);
        }
        private void ArmMpfWorkshop(AlchemyWorkshopComponent comp, string productId, string recipeKey, int echo, int crystal, int baseTicks)
        {
            var seed = new AlchemyInventory(); int rem;
            seed.Add(new AlchemyStack("carrier.elite.echo", echo, 80, new[] { "mist_echo" }), 100, out rem);
            seed.Add(new AlchemyStack("carrier.elite.crystal", crystal, 70, new[] { "mist_crystal" }), 100, out rem);
            comp.SetInventorySnapshot(seed.ExportSnapshot());
            comp.DisarmAutoScheme();
            var req = new AlchemySynthesisRequest
            {
                RecipeKey = recipeKey, ProductItemId = productId, Panel = PanelTemplate.Standard(3),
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
            comp.ArmAutoScheme(AlchemyScheme.Capture(req, true, baseTicks, 500));
        }
        private void MultiPlanetStressSelfTestUpdate()
        {
            if (_mpfPhase == 0)
            {
                _mpfTotalWorkshopsBefore = AlchemyWorkshopComponent.RegisteredWorkshopCount;
                _mpfTotalStationsBefore = CalibrationStationComponent.RegisteredStationCount;
                _mpfStartTick = GameMain.gameTick;
                _mpfWatch = System.Diagnostics.Stopwatch.StartNew();
                _mpfLocalFactory = GameMain.localPlanet.factory;
                PlanetData remote = MpfPickRemotePlanet(GameMain.localPlanet);
                if (remote == null) { FinishMultiPlanetStressCleanupAndLog(false, "no-remote-solid-planet"); return; }
                _mpfRemotePlanet = remote;
                _mpfRemotePlanetName = remote.name + "#" + remote.id;
                _mpfRemoteFactory = remote.factory;
                if (_mpfRemoteFactory == null)
                {
                    _mpfRemoteFactory = GameMain.data.GetOrCreateFactory(remote);
                    _mpfRemoteFactoryCreated = _mpfRemoteFactory != null;
                }
                if (_mpfRemoteFactory == null || _mpfRemoteFactory.powerSystem == null || _mpfRemoteFactory.factoryStorage == null || _mpfRemoteFactory.factorySystem == null || _mpfRemoteFactory.entityPool == null)
                { FinishMultiPlanetStressCleanupAndLog(false, "remote-factory-unavailable"); return; }

                ItemProto windItem = LDB.items.Select(2203); ItemProto towerItem = LDB.items.Select(2201);
                ItemProto workshopItem = LDB.items.Select(AtelierAlchemyWorkshopRegistration.BuildingItemId);
                int calibItemId = AtelierCalibrationStationRegistration.BuildingItemId;
                ItemProto stationItem = LDB.items.Select(calibItemId);
                if (windItem == null || towerItem == null || workshopItem == null || stationItem == null)
                { FinishMultiPlanetStressCleanupAndLog(false, "item-proto-missing;wind=" + (windItem != null) + ";tower=" + (towerItem != null) + ";workshop=" + (workshopItem != null) + ";station=" + (stationItem != null)); return; }
                if (!CalibrationRuntimeConfig.ModuleIds.TryGetValue("photon_lance", out _mpfModuleItemId) || !CalibrationRuntimeConfig.DataIds.TryGetValue(CalibrationTier.T1, out _mpfDataItemId))
                { FinishMultiPlanetStressCleanupAndLog(false, "calibration-item-ids-missing"); return; }

                var twk01 = AtelierTalentTechRegistration.Specs.First(x => x.NodeId == "TWK01");
                var tw04 = AtelierTalentTechRegistration.Specs.First(x => x.NodeId == "TW04");
                _mpfTwk01Id = twk01.PreferredId; _mpfTwk04Id = tw04.PreferredId;
                _mpfOrigTwk01 = GameMain.history.TechState(_mpfTwk01Id); _mpfOrigTwk04 = GameMain.history.TechState(_mpfTwk04Id); _mpfTechSaved = true;
                var s1 = _mpfOrigTwk01; s1.unlocked = true; s1.maxLevel = Math.Max(1, s1.maxLevel); s1.curLevel = 1; GameMain.history.techStates[_mpfTwk01Id] = s1;
                var s4 = _mpfOrigTwk04; s4.unlocked = true; s4.maxLevel = Math.Max(2, s4.maxLevel); s4.curLevel = 2; GameMain.history.techStates[_mpfTwk04Id] = s4;
                AtelierNativeTalentSnapshot.Refresh(GameMain.history);

                Vector3 lp = GameMain.mainPlayer.position; Vector3 lup = lp.normalized;
                Vector3 lfwd = Vector3.ProjectOnPlane(GameMain.mainPlayer.forward, lup).normalized; if (lfwd.sqrMagnitude < 0.01f) lfwd = Vector3.Cross(lup, Vector3.right).normalized;
                _mpfLocalUp = lup; _mpfLocalFwd = lfwd; _mpfLocalRight = Vector3.Cross(lup, lfwd).normalized; _mpfLocalRadius = GameMain.localPlanet.realRadius;
                Vector3 rup = Vector3.forward; Vector3 rfwd = Vector3.up; Vector3 rright = Vector3.right; float rradius = remote.realRadius;

                int workshopId = AtelierAlchemyWorkshopRegistration.BuildingItemId;
                int sorterItemId = LDB.items.Select(2013) != null ? 2013 : 2011;
                _mpfSorterItemId = sorterItemId;
                // Power first (turbine + tower); consumers attach to the tower network when spawned.
                _mpfLocalTurbineId = MpfSpawn(_mpfLocalFactory, 2203, MpfSurface(lup, lfwd, _mpfLocalRight, _mpfLocalRadius, 7.5f, 0f), lup, lfwd);
                _mpfLocalTowerId = MpfSpawn(_mpfLocalFactory, 2201, MpfSurface(lup, lfwd, _mpfLocalRight, _mpfLocalRadius, 5.5f, 0f), lup, lfwd);
                _mpfRemoteTurbineId = MpfSpawn(_mpfRemoteFactory, 2203, MpfSurface(rup, rfwd, rright, rradius, 7.5f, 0f), rup, rfwd);
                _mpfRemoteTowerId = MpfSpawn(_mpfRemoteFactory, 2201, MpfSurface(rup, rfwd, rright, rradius, 5.5f, 0f), rup, rfwd);
                _mpfLocalWsAId = MpfSpawn(_mpfLocalFactory, workshopId, MpfSurface(lup, lfwd, _mpfLocalRight, _mpfLocalRadius, 0f, 4.2f), lup, lfwd);
                _mpfLocalWsBId = MpfSpawn(_mpfLocalFactory, workshopId, MpfSurface(lup, lfwd, _mpfLocalRight, _mpfLocalRadius, 0f, 6.4f), lup, lfwd);
                _mpfRemoteWsAId = MpfSpawn(_mpfRemoteFactory, workshopId, MpfSurface(rup, rfwd, rright, rradius, 0f, 4.2f), rup, rfwd);
                _mpfRemoteWsBId = MpfSpawn(_mpfRemoteFactory, workshopId, MpfSurface(rup, rfwd, rright, rradius, 0f, 6.4f), rup, rfwd);
                _mpfLocalCalibId = MpfSpawn(_mpfLocalFactory, calibItemId, MpfSurface(lup, lfwd, _mpfLocalRight, _mpfLocalRadius, 0f, 0f), lup, lfwd);
                _mpfRemoteCalibId = MpfSpawn(_mpfRemoteFactory, calibItemId, MpfSurface(rup, rfwd, rright, rradius, 0f, 0f), rup, rfwd);
                _mpfSrcBoxId = MpfSpawn(_mpfLocalFactory, 2101, MpfSurface(lup, lfwd, _mpfLocalRight, _mpfLocalRadius, -3f, 0f), lup, lfwd);
                _mpfDstBoxId = MpfSpawn(_mpfLocalFactory, 2101, MpfSurface(lup, lfwd, _mpfLocalRight, _mpfLocalRadius, 3f, 0f), lup, lfwd);
                _mpfSorterInId = MpfSpawn(_mpfLocalFactory, sorterItemId, MpfSurface(lup, lfwd, _mpfLocalRight, _mpfLocalRadius, -1.5f, 0f), lup, lfwd);
                if (_mpfLocalTurbineId <= 0 || _mpfLocalTowerId <= 0 || _mpfRemoteTurbineId <= 0 || _mpfRemoteTowerId <= 0 || _mpfLocalWsAId <= 0 || _mpfLocalWsBId <= 0 || _mpfRemoteWsAId <= 0 || _mpfRemoteWsBId <= 0 || _mpfLocalCalibId <= 0 || _mpfRemoteCalibId <= 0 || _mpfSrcBoxId <= 0 || _mpfDstBoxId <= 0 || _mpfSorterInId <= 0)
                { FinishMultiPlanetStressCleanupAndLog(false, "spawn-failed"); return; }

                int sorterInId = _mpfLocalFactory.entityPool[_mpfSorterInId].inserterId;
                _mpfLocalFactory.WriteObjectConn(_mpfSorterInId, 1, false, _mpfSrcBoxId, -1);
                _mpfLocalFactory.WriteObjectConn(_mpfSorterInId, 0, true, _mpfLocalCalibId, -1);
                _mpfLocalFactory.factorySystem.SetInserterPickTarget(sorterInId, _mpfSrcBoxId, 0);
                _mpfLocalFactory.factorySystem.SetInserterInsertTarget(sorterInId, _mpfLocalCalibId, 0);

                int rem;
                StorageComponent srcStorage = _mpfLocalFactory.factoryStorage.storagePool[_mpfLocalFactory.entityPool[_mpfSrcBoxId].storageId];
                srcStorage.AddItem(_mpfModuleItemId, 3, 0, out rem, false);
                srcStorage.AddItem(_mpfDataItemId, 3, 0, out rem, false);
                StorageComponent remoteCalStorage = _mpfRemoteFactory.factoryStorage.storagePool[_mpfRemoteFactory.entityPool[_mpfRemoteCalibId].storageId];
                remoteCalStorage.AddItem(_mpfModuleItemId, 2, 0, out rem, false);
                remoteCalStorage.AddItem(_mpfDataItemId, 2, 0, out rem, false);

                _mpfArmTick = GameMain.gameTick; _mpfPhase = 1;
                Logger.LogInfo("[Atelier-Icarus] [MultiPlanetStressTest] SETUP localTurbine=" + _mpfLocalTurbineId + ";localTower=" + _mpfLocalTowerId + ";remoteTurbine=" + _mpfRemoteTurbineId + ";remoteTower=" + _mpfRemoteTowerId
                    + ";localWsA=" + _mpfLocalWsAId + ";localWsB=" + _mpfLocalWsBId + ";localCalib=" + _mpfLocalCalibId + ";remoteWsA=" + _mpfRemoteWsAId + ";remoteWsB=" + _mpfRemoteWsBId + ";remoteCalib=" + _mpfRemoteCalibId
                    + ";srcBox=" + _mpfSrcBoxId + ";dstBox=" + _mpfDstBoxId + ";sorterIn=" + _mpfSorterInId + ";sorterInComponent=" + sorterInId + ";sorterItem=" + sorterItemId
                    + ";remotePlanet=" + _mpfRemotePlanetName + ";remoteFactoryCreated=" + _mpfRemoteFactoryCreated + ";module=" + _mpfModuleItemId + ";data=" + _mpfDataItemId
                    + ";rWind=" + remote.windStrength + ";" + MpfPowerDiag(_mpfRemoteFactory, _mpfRemoteTurbineId, _mpfRemoteWsAId));
                return;
            }
            if (_mpfPhase == 1)
            {
                AlchemyWorkshopComponent la = null, lb = null, ra = null, rb = null; CalibrationStationComponent lc = null, rc = null;
                bool all = AlchemyWorkshopComponent.TryGetForEntity(_mpfLocalFactory, _mpfLocalWsAId, out la) && la != null
                    && AlchemyWorkshopComponent.TryGetForEntity(_mpfLocalFactory, _mpfLocalWsBId, out lb) && lb != null
                    && AlchemyWorkshopComponent.TryGetForEntity(_mpfRemoteFactory, _mpfRemoteWsAId, out ra) && ra != null
                    && AlchemyWorkshopComponent.TryGetForEntity(_mpfRemoteFactory, _mpfRemoteWsBId, out rb) && rb != null
                    && CalibrationStationComponent.TryGetForEntity(_mpfLocalFactory, _mpfLocalCalibId, out lc) && lc != null
                    && CalibrationStationComponent.TryGetForEntity(_mpfRemoteFactory, _mpfRemoteCalibId, out rc) && rc != null;
                if (!all)
                {
                    if (GameMain.gameTick - _mpfArmTick > 120) FinishMultiPlanetStressCleanupAndLog(false, "component-not-attached");
                    return;
                }
                _mpfLocalWsAComp = la; _mpfLocalWsBComp = lb; _mpfRemoteWsAComp = ra; _mpfRemoteWsBComp = rb; _mpfLocalCalibComp = lc; _mpfRemoteCalibComp = rc;
                ArmMpfWorkshop(la, "workshop.mpf.local.a", "ws.mpf.local.a", 6, 4, 10);
                ArmMpfWorkshop(lb, "workshop.mpf.local.b", "ws.mpf.local.b", 5, 5, 15);
                ArmMpfWorkshop(ra, "workshop.mpf.remote.a", "ws.mpf.remote.a", 7, 3, 12);
                ArmMpfWorkshop(rb, "workshop.mpf.remote.b", "ws.mpf.remote.b", 4, 6, 18);
                _mpfStageStartTick = GameMain.gameTick; _mpfPhase = 2;
                Logger.LogInfo("[Atelier-Icarus] [MultiPlanetStressTest] ARMED localA=" + _mpfLocalWsAId + ";localB=" + _mpfLocalWsBId + ";remoteA=" + _mpfRemoteWsAId + ";remoteB=" + _mpfRemoteWsBId
                    + ";baseTicks=10,15,12,18;basePower=500;twk01=" + AtelierNativeTalentSnapshot.Alchemy.TWK01 + ";tw04=" + AtelierNativeTalentSnapshot.Alchemy.TW04
                    + ";localPoweredA=" + la.LastPowered + ";remotePoweredA=" + ra.LastPowered + ";localServeA=" + la.LastGridServe + ";remoteServeA=" + ra.LastGridServe
                    + ";rWind=" + (_mpfRemotePlanet != null ? _mpfRemotePlanet.windStrength : 0f) + ";" + MpfPowerDiag(_mpfRemoteFactory, _mpfRemoteTurbineId, _mpfRemoteWsAId));
                return;
            }
            if (_mpfPhase == 2)
            {
                AlchemyWorkshopComponent la = _mpfLocalWsAComp, lb = _mpfLocalWsBComp, ra = _mpfRemoteWsAComp, rb = _mpfRemoteWsBComp;
                CalibrationStationComponent lc = _mpfLocalCalibComp, rc = _mpfRemoteCalibComp;
                if (la == null || lb == null || ra == null || rb == null || lc == null || rc == null) { FinishMultiPlanetStressCleanupAndLog(false, "component-null"); return; }

                StorageComponent localCalStorage = lc.GetStorageComponent();
                if (localCalStorage != null)
                {
                    if (localCalStorage.GetItemCount(_mpfModuleItemId) > 0) _mpfSawModuleInCal = true;
                    if (localCalStorage.GetItemCount(_mpfDataItemId) > 0) _mpfSawDataInCal = true;
                }
                if (!_mpfSorterOutSpawned && lc.CompletedCount >= 1 && _mpfVariantId <= 0 && localCalStorage != null)
                {
                    foreach (int vid in CalibrationRuntimeConfig.VariantIds.Values) { if (localCalStorage.GetItemCount(vid) > 0) { _mpfVariantId = vid; break; } }
                    if (_mpfVariantId > 0)
                    {
                        _mpfSorterOutId = MpfSpawn(_mpfLocalFactory, _mpfSorterItemId, MpfSurface(_mpfLocalUp, _mpfLocalFwd, _mpfLocalRight, _mpfLocalRadius, 1.5f, 0f), _mpfLocalUp, _mpfLocalFwd);
                        if (_mpfSorterOutId > 0)
                        {
                            int so = _mpfLocalFactory.entityPool[_mpfSorterOutId].inserterId;
                            _mpfLocalFactory.factorySystem.inserterPool[so].filter = _mpfVariantId;
                            _mpfLocalFactory.WriteObjectConn(_mpfSorterOutId, 1, false, _mpfLocalCalibId, -1);
                            _mpfLocalFactory.WriteObjectConn(_mpfSorterOutId, 0, true, _mpfDstBoxId, -1);
                            _mpfLocalFactory.factorySystem.SetInserterPickTarget(so, _mpfLocalCalibId, 0);
                            _mpfLocalFactory.factorySystem.SetInserterInsertTarget(so, _mpfDstBoxId, 0);
                            _mpfSorterOutSpawned = true;
                            Logger.LogInfo("[Atelier-Icarus] [MultiPlanetStressTest] sorterOutSpawned entity=" + _mpfSorterOutId + ";inserter=" + so + ";filter=" + _mpfVariantId);
                        }
                    }
                }

                int localWsDone = la.AutoCompletedCount + lb.AutoCompletedCount;
                int remoteWsDone = ra.AutoCompletedCount + rb.AutoCompletedCount;
                int localCalibDone = lc.CompletedCount;
                int remoteCalibDone = rc.CompletedCount;
                AlchemyWorkshopComponent[] allWs = AlchemyWorkshopComponent.AllActiveSnapshot();
                int globalWs = allWs.Length;
                var gfac = new HashSet<PlanetFactory>();
                for (int i = 0; i < allWs.Length; i++) { if (allWs[i] != null && allWs[i].Factory != null) gfac.Add(allWs[i].Factory); }
                int globalFac = gfac.Count;
                bool inserterInOk = _mpfSawModuleInCal && _mpfSawDataInCal && localCalibDone >= 1;
                bool inserterCalibOk = localCalibDone >= 1;
                bool inserterOutOk = false;
                StorageComponent dstStorage = _mpfLocalFactory.factoryStorage.storagePool[_mpfLocalFactory.entityPool[_mpfDstBoxId].storageId];
                if (dstStorage != null) { foreach (int vid in CalibrationRuntimeConfig.VariantIds.Values) { if (dstStorage.GetItemCount(vid) > 0) { inserterOutOk = true; break; } } }

                long elapsed = GameMain.gameTick - _mpfStartTick;
                if (elapsed > 0 && elapsed % 120 == 0 && elapsed != _mpfLastProgressLogTick)
                {
                    _mpfLastProgressLogTick = elapsed;
                    Logger.LogInfo("[Atelier-Icarus] [MultiPlanetStressTest] progress elapsedTicks=" + elapsed + ";localWsDone=" + localWsDone + ";remoteWsDone=" + remoteWsDone
                        + ";localCalibDone=" + localCalibDone + ";remoteCalibDone=" + remoteCalibDone + ";sawModule=" + _mpfSawModuleInCal + ";sawData=" + _mpfSawDataInCal
                        + ";sorterOut=" + _mpfSorterOutSpawned + ";dstVariant=" + inserterOutOk + ";localPowered=" + la.LastPowered + "/" + lb.LastPowered
                        + ";remotePowered=" + ra.LastPowered + "/" + rb.LastPowered + ";localServe=" + la.LastGridServe + ";remoteServe=" + ra.LastGridServe
                        + ";rWind=" + (_mpfRemotePlanet != null ? _mpfRemotePlanet.windStrength : 0f) + ";" + MpfPowerDiag(_mpfRemoteFactory, _mpfRemoteTurbineId, _mpfRemoteWsAId)
                        + ";elapsedMs=" + _mpfWatch.ElapsedMilliseconds);
                }

                bool remoteServeOk = ra.LastGridServe >= 0.999f && rb.LastGridServe >= 0.999f;
                bool pass = globalWs >= 4 && globalFac >= 2 && la.AutoCompletedCount >= 1 && lb.AutoCompletedCount >= 1 && ra.AutoCompletedCount >= 1 && rb.AutoCompletedCount >= 1
                    && localCalibDone >= 1 && remoteCalibDone >= 1 && inserterInOk && inserterCalibOk && inserterOutOk && remoteServeOk;
                bool timeout = elapsed > 900;
                if (!pass && !timeout) return;
                _mpfLocalWsDone = localWsDone; _mpfRemoteWsDone = remoteWsDone; _mpfLocalCalibDone = localCalibDone; _mpfRemoteCalibDone = remoteCalibDone;
                _mpfGlobalWorkshops = globalWs; _mpfGlobalFactories = globalFac;
                _mpfInserterInOk = inserterInOk; _mpfInserterCalibOk = inserterCalibOk; _mpfInserterOutOk = inserterOutOk; _mpfRemoteServeOk = remoteServeOk;
                StorageComponent srcStorage2 = _mpfLocalFactory.factoryStorage.storagePool[_mpfLocalFactory.entityPool[_mpfSrcBoxId].storageId];
                int dstModule = dstStorage == null ? -1 : dstStorage.GetItemCount(_mpfModuleItemId);
                int dstData = dstStorage == null ? -1 : dstStorage.GetItemCount(_mpfDataItemId);
                int srcModuleLeft = srcStorage2 == null ? -1 : srcStorage2.GetItemCount(_mpfModuleItemId);
                int srcDataLeft = srcStorage2 == null ? -1 : srcStorage2.GetItemCount(_mpfDataItemId);
                _mpfDetail = "localWsA=" + la.AutoCompletedCount + ";localWsB=" + lb.AutoCompletedCount + ";remoteWsA=" + ra.AutoCompletedCount + ";remoteWsB=" + rb.AutoCompletedCount
                    + ";localCalibCompleted=" + localCalibDone + ";remoteCalibCompleted=" + remoteCalibDone
                    + ";srcModuleLeft=" + srcModuleLeft + ";srcDataLeft=" + srcDataLeft + ";dstModule=" + dstModule + ";dstData=" + dstData
                    + ";variantId=" + _mpfVariantId + ";sorterOut=" + _mpfSorterOutId + ";localPowered=" + la.LastPowered + "/" + lb.LastPowered
                    + ";remotePowered=" + ra.LastPowered + "/" + rb.LastPowered + ";localServe=" + la.LastGridServe + ";remoteServe=" + ra.LastGridServe
                    + ";remoteServeOk=" + remoteServeOk + ";rWind=" + (_mpfRemotePlanet != null ? _mpfRemotePlanet.windStrength : 0f) + ";" + MpfPowerDiag(_mpfRemoteFactory, _mpfRemoteTurbineId, _mpfRemoteWsAId)
                    + ";remoteFactoryCreated=" + _mpfRemoteFactoryCreated + ";remoteFactoryLoaded=" + _mpfRemotePlanet.factoryLoaded + ";remoteFactoryCount=" + GameMain.data.factoryCount;
                Logger.LogInfo("[Atelier-Icarus] [MultiPlanetStressTest] RESULT " + (pass ? "PASS" : "FAIL") + " ticks=" + elapsed + " " + _mpfDetail);
                FinishMultiPlanetStressCleanupAndLog(pass, null);
                return;
            }
        }
        private void CleanupMultiPlanetStressEntities()
        {
            try
            {
                PlanetFactory lf = _mpfLocalFactory != null ? _mpfLocalFactory : (GameMain.localPlanet == null ? null : GameMain.localPlanet.factory);
                if (lf != null)
                {
                    int[] ids = { _mpfSorterOutId, _mpfSorterInId, _mpfDstBoxId, _mpfSrcBoxId, _mpfLocalCalibId, _mpfLocalWsBId, _mpfLocalWsAId, _mpfLocalTowerId, _mpfLocalTurbineId };
                    for (int i = 0; i < ids.Length; i++) { if (ids[i] > 0) { try { lf.RemoveEntityWithComponents(ids[i], false); } catch { } } }
                }
                PlanetFactory rf = _mpfRemoteFactory;
                if (rf != null)
                {
                    int[] ids = { _mpfRemoteCalibId, _mpfRemoteWsBId, _mpfRemoteWsAId, _mpfRemoteTowerId, _mpfRemoteTurbineId };
                    for (int i = 0; i < ids.Length; i++) { if (ids[i] > 0) { try { rf.RemoveEntityWithComponents(ids[i], false); } catch { } } }
                }
            }
            catch (Exception ex) { Logger.LogWarning("[Atelier-Icarus] [MultiPlanetStressTest] cleanup failed: " + ex.Message); }
            _mpfLocalWsAId = 0; _mpfLocalWsBId = 0; _mpfLocalCalibId = 0; _mpfSrcBoxId = 0; _mpfDstBoxId = 0; _mpfSorterInId = 0; _mpfSorterOutId = 0; _mpfLocalTurbineId = 0; _mpfLocalTowerId = 0;
            _mpfRemoteWsAId = 0; _mpfRemoteWsBId = 0; _mpfRemoteCalibId = 0; _mpfRemoteTurbineId = 0; _mpfRemoteTowerId = 0;
            _mpfLocalWsAComp = null; _mpfLocalWsBComp = null; _mpfRemoteWsAComp = null; _mpfRemoteWsBComp = null;
            _mpfLocalCalibComp = null; _mpfRemoteCalibComp = null;
        }
        private void RestoreMultiPlanetStressTech()
        {
            if (_mpfTechSaved && GameMain.history != null)
            {
                if (_mpfTwk01Id > 0) GameMain.history.techStates[_mpfTwk01Id] = _mpfOrigTwk01;
                if (_mpfTwk04Id > 0) GameMain.history.techStates[_mpfTwk04Id] = _mpfOrigTwk04;
                AtelierNativeTalentSnapshot.Refresh(GameMain.history);
            }
            _mpfTechSaved = false;
        }
        private void FinishMultiPlanetStressCleanupAndLog(bool evaluated, string failure)
        {
            AlchemyWorkshopComponent la = _mpfLocalWsAComp, lb = _mpfLocalWsBComp, ra = _mpfRemoteWsAComp, rb = _mpfRemoteWsBComp;
            CalibrationStationComponent lc = _mpfLocalCalibComp, rc = _mpfRemoteCalibComp;
            try { if (la != null) la.DisarmAutoScheme(); } catch { }
            try { if (lb != null) lb.DisarmAutoScheme(); } catch { }
            try { if (ra != null) ra.DisarmAutoScheme(); } catch { }
            try { if (rb != null) rb.DisarmAutoScheme(); } catch { }
            if (evaluated)
            {
                if (lc != null) _mpfLocalCalibDone = lc.CompletedCount;
                if (rc != null) _mpfRemoteCalibDone = rc.CompletedCount;
                if (_mpfLocalWsAComp == null && la != null) _mpfLocalWsDone = la.AutoCompletedCount;
            }
            CleanupMultiPlanetStressEntities();
            RestoreMultiPlanetStressTech();
            int activeWsEnd = AlchemyWorkshopComponent.RegisteredWorkshopCount;
            int activeStEnd = CalibrationStationComponent.RegisteredStationCount;
            bool cleanupOk = activeWsEnd == _mpfTotalWorkshopsBefore && activeStEnd == _mpfTotalStationsBefore;
            bool pass = evaluated && failure == null && cleanupOk && _mpfGlobalWorkshops >= 4 && _mpfGlobalFactories >= 2 && _mpfLocalWsDone >= 2 && _mpfRemoteWsDone >= 2
                && _mpfLocalCalibDone >= 1 && _mpfRemoteCalibDone >= 1 && _mpfInserterInOk && _mpfInserterCalibOk && _mpfInserterOutOk && _mpfRemoteServeOk;
            long elapsedTicks = _mpfStartTick > 0 ? GameMain.gameTick - _mpfStartTick : 0;
            long elapsedMs = _mpfWatch != null ? _mpfWatch.ElapsedMilliseconds : 0;
            string detail = _mpfDetail;
            if (!string.IsNullOrEmpty(failure)) detail = (detail.Length > 0 ? detail + ";" : "") + failure;
            Logger.LogInfo("[Atelier-Icarus] [MultiPlanetStressTest] " + (pass ? "PASS" : "FAIL")
                + " globalWorkshops=" + _mpfGlobalWorkshops + ";globalFactories=" + _mpfGlobalFactories + ";localWsDone=" + _mpfLocalWsDone + ";remoteWsDone=" + _mpfRemoteWsDone
                + ";localCalibDone=" + _mpfLocalCalibDone + ";remoteCalibDone=" + _mpfRemoteCalibDone + ";inserterInOk=" + _mpfInserterInOk + ";inserterCalibOk=" + _mpfInserterCalibOk
                + ";inserterOutOk=" + _mpfInserterOutOk + ";remoteServeOk=" + _mpfRemoteServeOk + ";elapsedMs=" + elapsedMs + ";elapsedTicks=" + elapsedTicks + ";remotePlanet=" + _mpfRemotePlanetName
                + ";cleanupOk=" + cleanupOk + ";activeWsBefore=" + _mpfTotalWorkshopsBefore + ";activeWsEnd=" + activeWsEnd + ";activeStBefore=" + _mpfTotalStationsBefore + ";activeStEnd=" + activeStEnd
                + ";" + detail);
            _multiPlanetStressSelfTestDone = true;
        }
        private void CleanupWorkshopAutoSelfTestEntity()
        {
            try { if (_awaEntityId > 0 && GameMain.localPlanet != null && GameMain.localPlanet.factory != null) GameMain.localPlanet.factory.RemoveEntityWithComponents(_awaEntityId, false); }
            catch (Exception ex) { Logger.LogWarning("[Atelier-Icarus] [AlchemyWorkshopAutoTest] cleanup failed: " + ex.Message); }
            _awaEntityId = 0; _awaComp = null;
        }
        private void RestoreWorkshopAutoNativeState()
        {
            if (_awaTechSaved && GameMain.history != null)
            {
                if (_awaTwk01Id > 0) GameMain.history.techStates[_awaTwk01Id] = _awaOrigTwk01;
                if (_awaTw04Id > 0) GameMain.history.techStates[_awaTw04Id] = _awaOrigTw04;
                AtelierNativeTalentSnapshot.Refresh(GameMain.history);
            }
            _awaTechSaved = false;
        }
        private void WorkshopAutoSelfTestUpdate()
        {
            PlanetFactory factory = GameMain.localPlanet.factory;
            if (_awaPhase == 0)
            {
                _awaBeforeCount = AlchemyWorkshopComponent.RegisteredWorkshopCount;
                int workshopId = AtelierAlchemyWorkshopRegistration.BuildingItemId;
                ItemProto item = LDB.items.Select(workshopId);
                if (item == null) { Logger.LogInfo("[Atelier-Icarus] [AlchemyWorkshopAutoTest] FAIL item-proto-missing id=" + workshopId); _workshopAutoSelfTestDone = true; return; }
                Vector3 p = GameMain.mainPlayer.position; Vector3 up = p.normalized; Vector3 fwd = Vector3.ProjectOnPlane(GameMain.mainPlayer.forward, up).normalized; if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.Cross(up, Vector3.right).normalized;
                Vector3 spot = (p + fwd * 8f).normalized * (GameMain.localPlanet.realRadius + 0.2f);
                EntityData ed = default(EntityData); ed.protoId = (short)workshopId; ed.modelIndex = (short)item.ModelIndex; ed.pos = spot; ed.rot = Quaternion.LookRotation(fwd, up); ed.alt = spot.magnitude; ed.localized = true;
                int eid = factory.AddEntityDataWithComponents(ed, 0);
                _awaEntityId = eid; _awaSpawnTick = GameMain.gameTick; _awaPhase = 1;
                return;
            }
            if (_awaPhase == 1)
            {
                AlchemyWorkshopComponent comp;
                if (!AlchemyWorkshopComponent.TryGetForEntity(factory, _awaEntityId, out comp))
                {
                    if (GameMain.gameTick - _awaSpawnTick > 120) { Logger.LogInfo("[Atelier-Icarus] [AlchemyWorkshopAutoTest] FAIL component-not-attached entity=" + _awaEntityId); CleanupWorkshopAutoSelfTestEntity(); _workshopAutoSelfTestDone = true; }
                    return;
                }
                var twk01 = AtelierTalentTechRegistration.Specs.First(x => x.NodeId == "TWK01");
                var tw04 = AtelierTalentTechRegistration.Specs.First(x => x.NodeId == "TW04");
                _awaTwk01Id = twk01.PreferredId; _awaTw04Id = tw04.PreferredId;
                _awaOrigTwk01 = GameMain.history.TechState(_awaTwk01Id); _awaOrigTw04 = GameMain.history.TechState(_awaTw04Id);
                _awaTechSaved = true;
                AtelierNativeTalentSnapshot.Refresh(GameMain.history);
                int nativeBeforeArm = AtelierNativeTalentSnapshot.Alchemy.TWK01;
                var seed = new AlchemyInventory(); int rem;
                seed.Add(new AlchemyStack("carrier.elite.echo", 5, 80, new[] { "mist_echo" }), 100, out rem);
                seed.Add(new AlchemyStack("carrier.elite.crystal", 3, 70, new[] { "mist_crystal" }), 100, out rem);
                comp.SetInventorySnapshot(seed.ExportSnapshot()); comp.DisarmAutoScheme();
                Func<AlchemySynthesisRequest> buildReq = () => new AlchemySynthesisRequest
                {
                    RecipeKey = "workshop.auto.selftest", ProductItemId = "workshop.autoselftest.product", Panel = PanelTemplate.Standard(3),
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
                bool lockedThrew = false; try { AlchemyScheme.Capture(buildReq(), false, 5, 0); } catch (InvalidOperationException ex) { lockedThrew = ex.Message.StartsWith("TWK01_locked", StringComparison.Ordinal); }
                var scheme = AlchemyScheme.Capture(buildReq(), true, 5, 0);
                bool armLocked = false; try { comp.ArmAutoScheme(scheme); } catch (InvalidOperationException ex) { armLocked = ex.Message.StartsWith("TWK01_locked", StringComparison.Ordinal); }
                _awaNativeArmLocked = nativeBeforeArm == 0 && armLocked;
                var s1 = _awaOrigTwk01; s1.unlocked = true; s1.maxLevel = Math.Max(1, s1.maxLevel); s1.curLevel = 1; GameMain.history.techStates[_awaTwk01Id] = s1;
                var s4 = _awaOrigTw04; s4.unlocked = true; s4.maxLevel = Math.Max(5, s4.maxLevel); s4.curLevel = 5; GameMain.history.techStates[_awaTw04Id] = s4;
                AtelierNativeTalentSnapshot.Refresh(GameMain.history);
                _awaTwk01On = AtelierNativeTalentSnapshot.Alchemy.TWK01; _awaTw04On = AtelierNativeTalentSnapshot.Alchemy.TW04;
                var expInv = new AlchemyInventory(); int er;
                expInv.Add(new AlchemyStack("carrier.elite.echo", 5, 80, new[] { "mist_echo" }), 100, out er);
                expInv.Add(new AlchemyStack("carrier.elite.crystal", 3, 70, new[] { "mist_crystal" }), 100, out er);
                var expSyn = AlchemyWorkshopEngine.Execute(expInv, scheme.ToRequest(AtelierNativeTalentSnapshot.Alchemy, AtelierNativeTalentSnapshot.QualityCap));
                _awaExpectedQuality = expSyn.Quality; _awaExpectedOutput = expSyn.OutputCount; _awaExpectedTraits = expSyn.FinalTraits == null ? null : new List<string>(expSyn.FinalTraits);
                _awaCaptureLockedThrew = lockedThrew;
                comp.ArmAutoScheme(scheme);
                _awaComp = comp; _awaStartTick = GameMain.gameTick; _awaPhase = 2;
                Logger.LogInfo("[Atelier-Icarus] [AlchemyWorkshopAutoTest] ARMED entity=" + _awaEntityId + ";twk01=" + _awaTwk01On + ";tw04=" + _awaTw04On + ";baseTicks=5;basePower=0;captureLockedThrew=" + lockedThrew + ";nativeArmLocked=" + _awaNativeArmLocked + ";expectedQuality=" + _awaExpectedQuality + ";expectedNormalOutput=" + _awaExpectedOutput + ";expectedTraits=" + (_awaExpectedTraits == null ? "null" : string.Join("|", _awaExpectedTraits)));
                return;
            }
            if (_awaPhase == 2)
            {
                if (GameMain.gameTick - _awaStartTick < 35) return;
                AlchemyWorkshopComponent comp = _awaComp; bool pass = false; string detail = "";
                int productCount = 0, echoLeft = -1, crystalLeft = -1, expectedProduct = 2 * _awaExpectedOutput + 1; bool countsOk = false, autoOk = false, codecOk = false;
                try
                {
                    if (comp == null) throw new Exception("component-lost");
                    var inv = AlchemyInventory.FromSnapshot(comp.InventorySnapshot());
                    echoLeft = inv.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }); crystalLeft = inv.GetCount("carrier.elite.crystal", 70, new[] { "mist_crystal" });
                    productCount = _awaExpectedTraits == null ? 0 : inv.GetCount("workshop.autoselftest.product", _awaExpectedQuality, _awaExpectedTraits);
                    countsOk = echoLeft == 1 && crystalLeft == 1 && productCount == expectedProduct;
                    int expectedEffectiveTicks = comp.EffectiveCycleRequiredTicks;
                    autoOk = comp.AutoCompletedCount == 2 && comp.AutoTw04GrantedTotal == 1 && comp.BatchProgress == 0 && comp.CycleProgressTicks == expectedEffectiveTicks && comp.LastPowered && comp.HasAutoScheme && comp.UpdateCalls >= 25 && (comp.AutoLastStatus ?? string.Empty).StartsWith("insufficient_inventory", StringComparison.Ordinal);
                    using (var ms = new MemoryStream())
                    {
                        using (var bw = new BinaryWriter(ms)) comp.Export(bw);
                        byte[] bytes = ms.ToArray();
                        comp.DisarmAutoScheme(); comp.SetInventorySnapshot(new List<AlchemyStack>());
                        using (var ms2 = new MemoryStream(bytes)) using (var br = new BinaryReader(ms2)) comp.Import(br);
                        var invAfter = AlchemyInventory.FromSnapshot(comp.InventorySnapshot());
                        int prodAfter = _awaExpectedTraits == null ? 0 : invAfter.GetCount("workshop.autoselftest.product", _awaExpectedQuality, _awaExpectedTraits);
                        codecOk = comp.HasAutoScheme && comp.CycleProgressTicks == comp.EffectiveCycleRequiredTicks && comp.BatchProgress == 0 && prodAfter == expectedProduct
                            && invAfter.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }) == 1 && invAfter.GetCount("carrier.elite.crystal", 70, new[] { "mist_crystal" }) == 1;
                    }
                    string interopStatus = AtelierWorkshopHost.InventoryStatus(AtelierIcarusPlugin.RuntimeTalentState ?? State);
                    bool interopOk = interopStatus.Contains("ok=workshopBuildings") && interopStatus.Contains("activeBuildings=1") && interopStatus.Contains("hasScheme=true") && interopStatus.Contains("autoBuildings=1") && interopStatus.Contains("batchProgress=0");
                    Logger.LogInfo("[Atelier-Icarus] [AlchemyWorkshopAutoTest] INTEROP " + interopStatus);
                    bool disarmActionOk = AtelierWorkshopActions.DisarmAuto(comp) && !comp.HasAutoScheme && !AtelierWorkshopActions.DisarmAuto(comp);
                    byte[] oldBytes;
                    using (var oms = new MemoryStream())
                    {
                        using (var obw = new BinaryWriter(oms)) { obw.Write(1); obw.Write("workshop.old.item"); obw.Write(2); obw.Write(77); obw.Write(1); obw.Write("mist_crystal"); obw.Write(7); }
                        oldBytes = oms.ToArray();
                    }
                    using (var oms2 = new MemoryStream(oldBytes)) using (var obr = new BinaryReader(oms2)) comp.Import(obr);
                    var oldInv = AlchemyInventory.FromSnapshot(comp.InventorySnapshot());
                    bool oldEofOk = !comp.HasAutoScheme && comp.BatchProgress == 7 && comp.CycleProgressTicks == 0 && comp.AutoLastStatus == "idle" && oldInv.StackKinds == 1 && oldInv.GetCount("workshop.old.item", 77, new[] { "mist_crystal" }) == 2;
                    pass = countsOk && autoOk && codecOk && _awaCaptureLockedThrew && _awaNativeArmLocked && interopOk && disarmActionOk && oldEofOk;
                    detail = "autoCompletions=" + comp.AutoCompletedCount + ";autoTw04Granted=" + comp.AutoTw04GrantedTotal + ";tw04Progress=" + comp.BatchProgress + ";cycleProgressTicks=" + comp.CycleProgressTicks + ";autoLastStatus=" + comp.AutoLastStatus + ";updateCalls=" + comp.UpdateCalls + ";lastPowered=" + comp.LastPowered + ";expectedQuality=" + _awaExpectedQuality + ";expectedNormalOutput=" + _awaExpectedOutput + ";expectedProductTotal=" + expectedProduct + ";productCount=" + productCount + ";echoLeft=" + echoLeft + ";crystalLeft=" + crystalLeft + ";countsOk=" + countsOk + ";autoOk=" + autoOk + ";codecOk=" + codecOk + ";captureLockedThrew=" + _awaCaptureLockedThrew + ";nativeArmLocked=" + _awaNativeArmLocked + ";hasSchemeAfterDisarm=" + comp.HasAutoScheme + ";baseTicks=5;basePower=0;interopOk=" + interopOk + ";disarmActionOk=" + disarmActionOk + ";oldEofOk=" + oldEofOk;
                }
                finally { AtelierWorkshopUi.CloseWindow(); CleanupWorkshopAutoSelfTestEntity(); RestoreWorkshopAutoNativeState(); }
                int activeEnd = AlchemyWorkshopComponent.RegisteredWorkshopCount; bool cleanupOk = activeEnd == _awaBeforeCount; pass = pass && cleanupOk;
                Logger.LogInfo("[Atelier-Icarus] [AlchemyWorkshopAutoTest] " + (pass ? "PASS" : "FAIL") + " " + detail + ";twk01On=" + _awaTwk01On + ";tw04On=" + _awaTw04On + ";nativeRestored=true;activeBefore=" + _awaBeforeCount + ";activeEnd=" + activeEnd + ";cleanupOk=" + cleanupOk);
                _workshopAutoSelfTestDone = true;
            }
        }        private void AlchemyWorkshopUiSelfTestUpdate()
        {
            PlanetFactory factory = GameMain.localPlanet.factory;
            if (_awuPhase == 0)
            {
                _awuBeforeCount = AlchemyWorkshopComponent.RegisteredWorkshopCount;
                int workshopId = AtelierAlchemyWorkshopRegistration.BuildingItemId;
                ItemProto item = LDB.items.Select(workshopId);
                if (item == null) { Logger.LogInfo("[Atelier-Icarus] [AlchemyWorkshopUiTest] FAIL item-proto-missing id=" + workshopId); _alchemyWorkshopUiSelfTestDone = true; return; }
                Vector3 p = GameMain.mainPlayer.position; Vector3 up = p.normalized; Vector3 fwd = Vector3.ProjectOnPlane(GameMain.mainPlayer.forward, up).normalized; if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.Cross(up, Vector3.right).normalized;
                Vector3 spot = (p + fwd * 8f).normalized * (GameMain.localPlanet.realRadius + 0.2f);
                EntityData ed = default(EntityData); ed.protoId = (short)workshopId; ed.modelIndex = (short)item.ModelIndex; ed.pos = spot; ed.rot = Quaternion.LookRotation(fwd, up); ed.alt = spot.magnitude; ed.localized = true;
                int eid = factory.AddEntityDataWithComponents(ed, 0);
                _awuEntityId = eid; _awuSpawnTick = GameMain.gameTick; _awuPhase = 1;
                return;
            }
            AlchemyWorkshopComponent comp;
            if (!AlchemyWorkshopComponent.TryGetForEntity(factory, _awuEntityId, out comp))
            {
                if (GameMain.gameTick - _awuSpawnTick > 120) { Logger.LogInfo("[Atelier-Icarus] [AlchemyWorkshopUiTest] FAIL component-not-attached entity=" + _awuEntityId); CleanupAlchemyWorkshopUiSelfTestEntity(); _alchemyWorkshopUiSelfTestDone = true; }
                return;
            }
            if (_awuPhase == 1)
            {
                bool transferOk = false; string transferDetail = "";
                var pkg = GameMain.mainPlayer == null ? null : GameMain.mainPlayer.package;
                if (pkg != null)
                {
                    var carrierOrig = new Dictionary<int, int>();
                    foreach (var c in DarkFogCatalog.Carriers) { int cid; if (AtelierRuntimeItemMap.TryGet(c.ItemId, out cid)) carrierOrig[cid] = pkg.GetItemCount(cid); }
                    int origSize = pkg.size; int glowId;
                    if (AtelierRuntimeItemMap.TryGet("carrier.elite.glow", out glowId))
                    {
                        int glowOrig = pkg.GetItemCount(glowId); int addNeed = Math.Max(0, 2 - glowOrig);
                        if (addNeed > 0) { int remain; int added = pkg.AddItem(glowId, addNeed, 0, out remain, false); if (added < addNeed) { pkg.SetSize(origSize + 8); added += pkg.AddItem(glowId, addNeed - added, 0, out remain, false); } }
                        int glowReady = pkg.GetItemCount(glowId); int packageCarriersBefore = 0;
                        foreach (var kv in carrierOrig) packageCarriersBefore += pkg.GetItemCount(kv.Key);
                        comp.SetInventorySnapshot(new List<AlchemyStack>());
                        var dep = AtelierWorkshopActions.DepositCarriers(comp);
                        var invDep = AlchemyInventory.FromSnapshot(comp.InventorySnapshot());
                        bool depOk = dep.Ok && dep.Action == "deposit" && dep.Moved == packageCarriersBefore && invDep.GetCount("carrier.elite.glow", 60, new[] { "mist_glow" }) == glowReady && pkg.GetItemCount(glowId) == 0;
                        var wdr = AtelierWorkshopActions.WithdrawCarriers(comp);
                        bool wdrOk = wdr.Ok && wdr.Action == "withdraw" && wdr.Moved == packageCarriersBefore && comp.InventorySnapshot().Count == 0 && pkg.GetItemCount(glowId) == glowReady;
                        bool othersRestored = true;
                        foreach (var kv in carrierOrig) { if (kv.Key == glowId) continue; if (pkg.GetItemCount(kv.Key) != kv.Value) othersRestored = false; }
                        if (pkg.GetItemCount(glowId) > glowOrig) { int inc; pkg.TakeItem(glowId, pkg.GetItemCount(glowId) - glowOrig, out inc); }
                        if (pkg.size != origSize) pkg.SetSize(origSize);
                        bool packageRestored = pkg.GetItemCount(glowId) == glowOrig;
                        transferOk = depOk && wdrOk && othersRestored && packageRestored;
                        transferDetail = "deposit=[" + dep.ToCode() + "];withdraw=[" + wdr.ToCode() + "];packageCarriersBefore=" + packageCarriersBefore + ";glowReady=" + glowReady + ";depOk=" + depOk + ";wdrOk=" + wdrOk + ";othersRestored=" + othersRestored + ";packageRestored=" + packageRestored;
                    }
                    else transferDetail = "glowIdMissing";
                }
                else transferDetail = "noPackage";
                _awuTransferOk = transferOk; _awuTransferDetail = transferDetail;
                bool legacyOk = false; string legacyDetail = "";
                var legacyState = AtelierIcarusPlugin.RuntimeTalentState;
                if (legacyState != null)
                {
                    var origLegacy = legacyState.workshopStacks == null ? new List<AlchemyStack>() : legacyState.workshopStacks.Select(s => s.Clone()).ToList();
                    legacyState.workshopStacks = new List<AlchemyStack>
                    {
                        new AlchemyStack("carrier.elite.echo", 105, 80, new[] { "mist_echo" }),
                        new AlchemyStack("mat.boss.essence", 2, 60, new string[0]),
                    };
                    comp.SetInventorySnapshot(new List<AlchemyStack>());
                    var mig = AtelierWorkshopHost.MigrateLegacyInventory(legacyState, comp);
                    var invMig = AlchemyInventory.FromSnapshot(comp.InventorySnapshot());
                    bool migOk = mig.Ok && mig.MovedItems == 102 && mig.MovedStacks == 2 && mig.RemainderItems == 5 && mig.LegacyStacksLeft == 1 && mig.TargetStacks == 2 && mig.TargetTotalItems == 102
                        && legacyState.workshopStacks != null && legacyState.workshopStacks.Count == 1 && legacyState.workshopStacks[0].ItemId == "carrier.elite.echo" && legacyState.workshopStacks[0].Count == 5
                        && invMig.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }) == 100 && invMig.GetCount("mat.boss.essence", 60, new string[0]) == 2;
                    string legacyStatus = AtelierWorkshopHost.InventoryStatus(legacyState);
                    bool legacyStatusOk = legacyStatus.Contains("ok=workshopBuildings;activeBuildings=1;stacks=2;totalItems=102;autoBuildings=0;legacyAic2Stacks=1;");
                    comp.SetInventorySnapshot(new List<AlchemyStack>());
                    legacyState.workshopStacks = new List<AlchemyStack> { new AlchemyStack("carrier.elite.echo", 2, 80, new[] { "mist_echo" }) };
                    string cmdResult = AtelierWorkshopHost.MigrateLegacyInventoryCommand(legacyState, _awuEntityId.ToString());
                    bool cmdOk = cmdResult.Contains("legacyMigrate;ok=True;movedStacks=1;movedItems=2;remainderItems=0;legacyStacksLeft=0;targetStacks=1;targetTotalItems=2")
                        && legacyState.workshopStacks != null && legacyState.workshopStacks.Count == 0;
                    comp.SetInventorySnapshot(new List<AlchemyStack>());
                    legacyState.workshopStacks = new List<AlchemyStack> { new AlchemyStack("carrier.elite.echo", 2, 80, new[] { "mist_echo" }) };
                    string omittedResult = AtelierWorkshopHost.MigrateLegacyInventoryCommand(legacyState, "");
                    bool omittedOk = omittedResult.Contains("legacyMigrate;ok=True;movedStacks=1;movedItems=2;remainderItems=0;legacyStacksLeft=0;targetStacks=1;targetTotalItems=2")
                        && legacyState.workshopStacks != null && legacyState.workshopStacks.Count == 0;
                    comp.SetInventorySnapshot(new List<AlchemyStack>());
                    legacyState.workshopStacks = new List<AlchemyStack> { new AlchemyStack("carrier.elite.echo", 1, 80, new[] { "mist_echo" }) };
                    string invalidResult = AtelierWorkshopHost.MigrateLegacyInventoryCommand(legacyState, "999999");
                    bool invalidOk = invalidResult == "legacyMigrate;ok=False;error=workshop_not_found" && legacyState.workshopStacks.Count == 1 && legacyState.workshopStacks[0].Count == 1;
                    legacyOk = migOk && legacyStatusOk && cmdOk && omittedOk && invalidOk;
                    legacyDetail = "migrate=[" + mig.ToCode() + "];statusOk=" + legacyStatusOk + ";migOk=" + migOk + ";cmd=[" + cmdResult + "];cmdOk=" + cmdOk + ";omitted=[" + omittedResult + "];omittedOk=" + omittedOk + ";invalid=[" + invalidResult + "];invalidOk=" + invalidOk;
                    legacyState.workshopStacks = origLegacy;
                    comp.SetInventorySnapshot(new List<AlchemyStack>());
                }
                else legacyDetail = "noRuntimeState";
                _awuLegacyOk = legacyOk; _awuLegacyDetail = legacyDetail;
                bool keysOk = false; string keysDetail = "";
                var pkgKeys = GameMain.mainPlayer == null ? null : GameMain.mainPlayer.package;
                if (pkgKeys != null)
                {
                    int keyIdA, keyIdB;
                    if (AtelierRuntimeItemMap.TryGet("key.alch.auto_gear", out keyIdA) && AtelierRuntimeItemMap.TryGet("key.alch.tuning_crystal", out keyIdB))
                    {
                        int origSizeK = pkgKeys.size; int origA = pkgKeys.GetItemCount(keyIdA), origB = pkgKeys.GetItemCount(keyIdB);
                        if (origSizeK + 8 < 2000) pkgKeys.SetSize(origSizeK + 8);
                        comp.SetInventorySnapshot(new List<AlchemyStack>
                        {
                            new AlchemyStack("key.alch.auto_gear", 2, 95, new[] { "mist_echo" }),
                            new AlchemyStack("key.alch.tuning_crystal", 1, 60, new[] { "quality" }),
                            new AlchemyStack("workshop.nonkey.product", 1, 90, new[] { "mist_crystal" }),
                        });
                        var wrKeys = AtelierWorkshopActions.WithdrawFixedKeys(comp);
                        var invK = AlchemyInventory.FromSnapshot(comp.InventorySnapshot());
                        bool wrOk = wrKeys.Ok && wrKeys.Moved == 3 && wrKeys.Kinds == 2 && wrKeys.PackageFullRemain == 0
                            && pkgKeys.GetItemCount(keyIdA) == origA + 2 && pkgKeys.GetItemCount(keyIdB) == origB + 1
                            && invK.StackKinds == 1 && invK.Stacks.Count == 1 && invK.Stacks[0].ItemId == "workshop.nonkey.product"
                            && invK.GetCount("workshop.nonkey.product", 90, new[] { "mist_crystal" }) == 1;
                        bool unlockOk = false; string unlockDetail = "";
                        var tstate = AtelierIcarusPlugin.RuntimeTalentState;
                        if (tstate != null)
                        {
                            var origRanks = tstate.normalRanks == null ? new Dictionary<string, int>() : new Dictionary<string, int>(tstate.normalRanks, StringComparer.Ordinal);
                            var origUnlocked = tstate.unlockedKeys == null ? new List<string>() : new List<string>(tstate.unlockedKeys);
                            int origPoints = tstate.talentPoints, origMechaLv = tstate.mechaLevel, origMilestone = tstate.milestonePointsGranted;
                            try
                            {
                                if (tstate.normalRanks == null) tstate.normalRanks = new Dictionary<string, int>(StringComparer.Ordinal);
                                if (tstate.unlockedKeys == null) tstate.unlockedKeys = new List<string>();
                                tstate.normalRanks["TW01"] = 1; tstate.normalRanks["TW02"] = 1;
                                tstate.unlockedKeys.RemoveAll(x => x == "TWK01");
                                int beforeUnlockItem = pkgKeys.GetItemCount(keyIdA);
                                string unlock = Host.UnlockAlchemyKey("TWK01");
                                int afterUnlockItem = pkgKeys.GetItemCount(keyIdA);
                                unlockOk = unlock.StartsWith("ok=unlocked;node=TWK01;", StringComparison.Ordinal) && afterUnlockItem == beforeUnlockItem - 1
                                    && tstate.unlockedKeys.Contains("TWK01");
                                unlockDetail = "unlock=[" + unlock + "];unlockOk=" + unlockOk + ";before=" + beforeUnlockItem + ";after=" + afterUnlockItem;
                            }
                            finally
                            {
                                tstate.normalRanks = origRanks; tstate.unlockedKeys = origUnlocked;
                                tstate.talentPoints = origPoints; tstate.mechaLevel = origMechaLv; tstate.milestonePointsGranted = origMilestone;
                            }
                        }
                        else unlockDetail = "noRuntimeState";
                        keysOk = wrOk && unlockOk;
                        keysDetail = "withdrawKeys=[" + wrKeys.ToCode() + "];wrOk=" + wrOk + ";addedA=" + (pkgKeys.GetItemCount(keyIdA) - origA) + ";addedB=" + (pkgKeys.GetItemCount(keyIdB) - origB) + ";nonKeyLeft=" + invK.Stacks.Count + ";" + unlockDetail;
                        if (pkgKeys.GetItemCount(keyIdA) > origA) { int inc; pkgKeys.TakeItem(keyIdA, pkgKeys.GetItemCount(keyIdA) - origA, out inc); }
                        if (pkgKeys.GetItemCount(keyIdB) > origB) { int inc2; pkgKeys.TakeItem(keyIdB, pkgKeys.GetItemCount(keyIdB) - origB, out inc2); }
                        if (pkgKeys.size != origSizeK) pkgKeys.SetSize(origSizeK);
                        comp.SetInventorySnapshot(new List<AlchemyStack>());
                    }
                    else keysDetail = "keyIdsMissing";
                }
                else keysDetail = "noPackage";
                _awuKeysOk = keysOk; _awuKeysDetail = keysDetail;
                var seed = new AlchemyInventory(); int rem;
                seed.Add(new AlchemyStack("carrier.elite.echo", 5, 80, new[] { "mist_echo" }), 100, out rem);
                seed.Add(new AlchemyStack("carrier.elite.crystal", 3, 70, new[] { "mist_crystal" }), 100, out rem);
                seed.Add(new AlchemyStack("mat.boss.essence", 4, 60, new string[0]), 100, out rem);
                comp.SetInventorySnapshot(seed.ExportSnapshot());
                AtelierWorkshopUi.EnsureInspectHook();
                AtelierWorkshopUi.OnInspecteeChange(EObjectType.None, _awuEntityId);
                var w = AtelierWorkshopUi.WindowForTest;
                _awuOpened = AtelierWorkshopUi.IsOpen && w != null && !w.destroyed && w.ListSourceCount == 3;
                _awuPhase = 2;
                return;
            }
            bool pass = false; string detail = "";
            try
            {
                var w = AtelierWorkshopUi.WindowForTest;
                bool stillOpen = AtelierWorkshopUi.IsOpen && w != null && !w.destroyed;
                string summary = stillOpen ? w.SummaryText : "";
                bool summaryOk = summary.Contains("自管库存 3 种 / 12 件") && summary.Contains("TW04进度 0") && summary.Contains("品质上限 100") && summary.Contains("自动:无方案");
                bool listOk = stillOpen && w.ListSourceCount == 3;
                AtelierWorkshopUi.OnInspecteeChange(EObjectType.None, 0);
                bool closedOnDeselect = !AtelierWorkshopUi.IsOpen;
                bool hookOk = AtelierWorkshopUi.HookAttached;
                pass = _awuOpened && stillOpen && summaryOk && listOk && closedOnDeselect && hookOk && _awuTransferOk && _awuLegacyOk && _awuKeysOk;
                detail = "windowOpened=" + _awuOpened + ";stillOpen=" + stillOpen + ";listOk=" + listOk + ";summaryOk=" + summaryOk + ";summary=[" + summary + "];closedOnDeselect=" + closedOnDeselect + ";hookAttached=" + hookOk + ";inspectCalls=" + AtelierWorkshopUi.InspectEventCalls + ";openedCount=" + AtelierWorkshopUi.OpenedCount + ";transferOk=" + _awuTransferOk + ";" + _awuTransferDetail + ";legacyOk=" + _awuLegacyOk + ";legacy=[" + _awuLegacyDetail + "];keysOk=" + _awuKeysOk + ";keys=[" + _awuKeysDetail + "]";
            }
            finally { AtelierWorkshopUi.CloseWindow(); CleanupAlchemyWorkshopUiSelfTestEntity(); }
            int activeEnd = AlchemyWorkshopComponent.RegisteredWorkshopCount; bool cleanupOk = activeEnd == _awuBeforeCount;
            pass = pass && cleanupOk;
            Logger.LogInfo("[Atelier-Icarus] [AlchemyWorkshopUiTest] " + (pass ? "PASS" : "FAIL") + " " + detail + ";activeBefore=" + _awuBeforeCount + ";activeEnd=" + activeEnd + ";cleanupOk=" + cleanupOk + ";dspCoreUiWindow=true;inventoryAndWorkbench=true");
            _alchemyWorkshopUiSelfTestDone = true;
        }
        private void AlchemyWorkshopBuildingSelfTestUpdate()
        {
            PlanetFactory factory = GameMain.localPlanet.factory;
            if (_awsPhase == 0)
            {
                _awsBeforeCount = AlchemyWorkshopComponent.RegisteredWorkshopCount;
                int workshopId = AtelierAlchemyWorkshopRegistration.BuildingItemId;
                ItemProto item = LDB.items.Select(workshopId);
                if (item == null) { Logger.LogInfo("[Atelier-Icarus] [AlchemyWorkshopBuildingTest] FAIL item-proto-missing id=" + workshopId); _alchemyWorkshopBuildingSelfTestDone = true; return; }
                Vector3 p = GameMain.mainPlayer.position; Vector3 up = p.normalized; Vector3 fwd = Vector3.ProjectOnPlane(GameMain.mainPlayer.forward, up).normalized; if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.Cross(up, Vector3.right).normalized;
                Vector3 spot = (p + fwd * 8f).normalized * (GameMain.localPlanet.realRadius + 0.2f);
                EntityData ed = default(EntityData); ed.protoId = (short)workshopId; ed.modelIndex = (short)item.ModelIndex; ed.pos = spot; ed.rot = Quaternion.LookRotation(fwd, up); ed.alt = spot.magnitude; ed.localized = true;
                int eid = factory.AddEntityDataWithComponents(ed, 0);
                _awsEntityId = eid; _awsSpawnTick = GameMain.gameTick; _awsPhase = 1;
                Logger.LogInfo("[Atelier-Icarus] [AlchemyWorkshopBuildingTest] SPAWN entity=" + eid + " workshopItemId=" + workshopId + " modelIndex=" + item.ModelIndex + " activeBefore=" + _awsBeforeCount);
                return;
            }
            AlchemyWorkshopComponent comp;
            if (!AlchemyWorkshopComponent.TryGetForEntity(factory, _awsEntityId, out comp))
            {
                if (GameMain.gameTick - _awsSpawnTick > 120) { Logger.LogInfo("[Atelier-Icarus] [AlchemyWorkshopBuildingTest] FAIL component-not-attached entity=" + _awsEntityId + " active=" + AlchemyWorkshopComponent.RegisteredWorkshopCount); CleanupAlchemyWorkshopSelfTestEntity(); _alchemyWorkshopBuildingSelfTestDone = true; }
                return;
            }
            bool pass = false; string detail = "";
            try
            {
                bool recipeExists = AtelierAlchemyWorkshopRegistration.RecipeRuntimeId > 0 && LDB.recipes.Select(AtelierAlchemyWorkshopRegistration.RecipeRuntimeId) != null;
                bool activeDuring = AlchemyWorkshopComponent.RegisteredWorkshopCount == _awsBeforeCount + 1;
                var seed = new AlchemyInventory(); int rem;
                seed.Add(new AlchemyStack("carrier.elite.echo", 5, 80, new[] { "mist_echo" }), 100, out rem);
                seed.Add(new AlchemyStack("carrier.elite.crystal", 3, 70, new[] { "mist_crystal" }), 100, out rem);
                seed.Add(new AlchemyStack("mat.boss.essence", 4, 60, new string[0]), 100, out rem);
                comp.SetInventorySnapshot(seed.ExportSnapshot());
                Func<AlchemySynthesisRequest> buildReq = () => new AlchemySynthesisRequest
                {
                    RecipeKey = "selftest.building", ProductItemId = "workshop.building.product", Panel = PanelTemplate.Standard(3), BaseStackCap = 100,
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
                    Talents = null,
                };
                var r1 = comp.ExecuteManual(buildReq());
                var expBoard = new SynthesisBoard(PanelTemplate.Standard(3));
                expBoard.Place("p0", ComponentPiece.Parse("5200000000"), 0, false, 0, 0);
                expBoard.Place("p1", ComponentPiece.Parse("5200000000"), 0, false, 0, 1);
                expBoard.Place("p2", ComponentPiece.Parse("1100000000"), 0, false, 1, 0);
                AtelierNativeTalentSnapshot.Refresh(GameMain.history);
                var expTr = TraitResolver.Resolve(new[] { "mist_echo", "mist_crystal" }, 3, 1);
                var expQe = QualityEngine.Evaluate(new QualityRequest { Materials = new List<MaterialPortion> { new MaterialPortion(80, 2), new MaterialPortion(70, 1) }, Board = expBoard.Analyze(), Talents = AtelierNativeTalentSnapshot.Alchemy, FinalTraits = expTr.FinalTraits, FusionCount = expTr.FusionCount, CatalystActive = false, CatalystTableBonus = 0, DarkFogIngredientUsed = true, QualityCap = AtelierNativeTalentSnapshot.QualityCap, Tuning = QualityTuning.Default });
                bool craft1 = r1.Success && r1.Quality == expQe.QOut && r1.OutputCount == 1 + expQe.ExtraOutputTotal && r1.FinalTraits.SequenceEqual(new[] { "mist_crystal", "mist_echo" });
                var inv1 = AlchemyInventory.FromSnapshot(comp.InventorySnapshot());
                bool inv1Ok = inv1.GetCount("workshop.building.product", r1.Quality, r1.FinalTraits) == r1.OutputCount && inv1.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }) == 3 && inv1.GetCount("carrier.elite.crystal", 70, new[] { "mist_crystal" }) == 2 && inv1.GetCount("mat.boss.essence", 60, new string[0]) == 4;
                var r2 = comp.ExecuteManual(buildReq());
                var inv2 = AlchemyInventory.FromSnapshot(comp.InventorySnapshot());
                bool craft2Merge = r2.Success && r2.Quality == r1.Quality && inv2.GetCount("workshop.building.product", r1.Quality, r1.FinalTraits) == 2 * r1.OutputCount && inv2.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }) == 1 && inv2.GetCount("carrier.elite.crystal", 70, new[] { "mist_crystal" }) == 1;
                var rFail = comp.ExecuteManual(buildReq());
                var invFail = AlchemyInventory.FromSnapshot(comp.InventorySnapshot());
                bool craftFailAtomic = !rFail.Success && rFail.Error.StartsWith("insufficient_inventory", StringComparison.Ordinal) && invFail.GetCount("workshop.building.product", r1.Quality, r1.FinalTraits) == 2 * r1.OutputCount && invFail.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }) == 1;
                int kindsBefore = comp.InventorySnapshot().Count;
                byte[] bytes;
                using (var ms = new MemoryStream())
                {
                    var bw = new BinaryWriter(ms); comp.Export(bw); bw.Flush(); bytes = ms.ToArray();
                }
                comp.SetInventorySnapshot(new List<AlchemyStack>());
                bool cleared = comp.InventorySnapshot().Count == 0;
                using (var ms2 = new MemoryStream(bytes))
                {
                    var br = new BinaryReader(ms2); comp.Import(br);
                }
                var restoredInv = AlchemyInventory.FromSnapshot(comp.InventorySnapshot());
                bool compCodecOk = cleared && comp.InventorySnapshot().Count == kindsBefore && restoredInv.GetCount("workshop.building.product", r1.Quality, r1.FinalTraits) == 2 * r1.OutputCount && restoredInv.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }) == 1 && comp.BatchProgress == 0;
                pass = recipeExists && activeDuring && craft1 && inv1Ok && craft2Merge && craftFailAtomic && compCodecOk;
                detail = "recipeExists=" + recipeExists + ";activeDuring=" + activeDuring + ";quality=" + (r1.Success ? r1.Quality.ToString() : "-") + "/expected" + expQe.QOut + ";outputCount=" + r1.OutputCount + ";traits=[" + string.Join(",", r1.FinalTraits) + "];craft2Merge=" + craft2Merge + ";failAtomic=" + craftFailAtomic + ";componentCodecRoundtrip=" + compCodecOk + ";batchProgress=" + comp.BatchProgress + ";nativeSnapshotTalents=true;entity=" + _awsEntityId;
            }
            finally
            {
                CleanupAlchemyWorkshopSelfTestEntity();
            }
            int activeEnd = AlchemyWorkshopComponent.RegisteredWorkshopCount;
            bool cleanupOk = activeEnd == _awsBeforeCount;
            pass = pass && cleanupOk;
            Logger.LogInfo("[Atelier-Icarus] [AlchemyWorkshopBuildingTest] " + (pass ? "PASS" : "FAIL") + " " + detail + ";activeBefore=" + _awsBeforeCount + ";activeEnd=" + activeEnd + ";cleanupOk=" + cleanupOk + ";ui=false;auto=false;tw01tw02Deferred=true");
            _alchemyWorkshopBuildingSelfTestDone = true;
        }
        private static void SetNativeTech(GameHistoryData h, int techId, TechState template, int curLevel)
        {
            var s = template; s.maxLevel = Math.Max(1, template.maxLevel); s.curLevel = Math.Max(0, Math.Min(curLevel, s.maxLevel)); s.unlocked = false; s.hashUploaded = 0; h.techStates[techId] = s;
        }
        private void WorkshopCoreSelfTestUpdate()
        {
            _workshopCoreSelfTestDone = true;
            var h = GameMain.history; var state = AtelierIcarusPlugin.RuntimeTalentState;
            if (h == null || state == null) { Logger.LogInfo("[Atelier-Icarus] [WorkshopCoreTest] FAIL null_history_or_state"); return; }
            var tw05Spec = AtelierTalentTechRegistration.Specs.First(x => x.NodeId == "TW05");
            var tw03Spec = AtelierTalentTechRegistration.Specs.First(x => x.NodeId == "TW03");
            TechState origTw05 = h.TechState(tw05Spec.PreferredId), origTw03 = h.TechState(tw03Spec.PreferredId);
            var origStacks = AtelierWorkshopHost.Stacks(state).Select(s => s.Clone()).ToList();
            string origBatch = string.Join(",", (state.workshopBatchProgress ?? new Dictionary<string, int>()).OrderBy(k => k.Key).Select(k => k.Key + "=" + k.Value));
            bool pass = false; string detail = "";
            try
            {
                SetNativeTech(h, tw05Spec.PreferredId, origTw05, 0); SetNativeTech(h, tw03Spec.PreferredId, origTw03, 0);
                AtelierNativeTalentSnapshot.Refresh(h);
                int cap0 = AtelierNativeTalentSnapshot.QualityCap; int tw05base = AtelierNativeTalentSnapshot.Alchemy.TW05, tw03base = AtelierNativeTalentSnapshot.Alchemy.TW03;
                var legacyCmdOrig = AtelierWorkshopHost.Stacks(state).Select(s => s.Clone()).ToList();
                bool zeroLegacyCmdOk = false; string zeroLegacyCmdDetail = "";
                try
                {
                    state.workshopStacks = new List<AlchemyStack> { new AlchemyStack("carrier.elite.echo", 1, 80, new[] { "mist_echo" }) };
                    string z0 = AtelierWorkshopHost.MigrateLegacyInventoryCommand(state, "");
                    string z1 = AtelierWorkshopHost.MigrateLegacyInventoryCommand(state, "   ");
                    zeroLegacyCmdOk = z0 == "legacyMigrate;ok=False;error=no_active_workshop" && z1 == "legacyMigrate;ok=False;error=no_active_workshop"
                        && state.workshopStacks != null && state.workshopStacks.Count == 1 && state.workshopStacks[0].Count == 1;
                    zeroLegacyCmdDetail = "zeroCmd=[" + z0 + "];wsCmd=[" + z1 + "];zeroLegacyCmdOk=" + zeroLegacyCmdOk;
                }
                finally { state.workshopStacks = legacyCmdOrig; }
                state.workshopStacks = new List<AlchemyStack>();
                var seed = new AlchemyInventory(); int rem;
                seed.Add(new AlchemyStack("carrier.elite.echo", 5, 80, new[] { "mist_echo" }), 100, out rem);
                seed.Add(new AlchemyStack("carrier.elite.crystal", 3, 70, new[] { "mist_crystal" }), 100, out rem);
                seed.Add(new AlchemyStack("mat.boss.essence", 4, 60, new string[0]), 100, out rem);
                AtelierWorkshopHost.SaveInventory(state, seed);
                Func<AlchemySynthesisRequest> buildReq = () => new AlchemySynthesisRequest
                {
                    RecipeKey = "selftest.workshop", ProductItemId = "workshop.selftest.product", Panel = PanelTemplate.Standard(3), BaseStackCap = 100,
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
                    Talents = null,
                };
                var r1 = AtelierWorkshopHost.ExecuteManual(state, buildReq());
                var expBoard = new SynthesisBoard(PanelTemplate.Standard(3));
                expBoard.Place("p0", ComponentPiece.Parse("5200000000"), 0, false, 0, 0);
                expBoard.Place("p1", ComponentPiece.Parse("5200000000"), 0, false, 0, 1);
                expBoard.Place("p2", ComponentPiece.Parse("1100000000"), 0, false, 1, 0);
                var expTr = TraitResolver.Resolve(new[] { "mist_echo", "mist_crystal" }, 3, 1);
                var expQe = QualityEngine.Evaluate(new QualityRequest { Materials = new List<MaterialPortion> { new MaterialPortion(80, 2), new MaterialPortion(70, 1) }, Board = expBoard.Analyze(), Talents = AtelierNativeTalentSnapshot.Alchemy, FinalTraits = expTr.FinalTraits, FusionCount = expTr.FusionCount, CatalystActive = false, CatalystTableBonus = 0, DarkFogIngredientUsed = true, QualityCap = AtelierNativeTalentSnapshot.QualityCap, Tuning = QualityTuning.Default });
                bool craft1 = r1.Success && r1.Quality == expQe.QOut && r1.OutputCount == 1 + expQe.ExtraOutputTotal && r1.FinalTraits.SequenceEqual(new[] { "mist_crystal", "mist_echo" });
                var invAfter1 = AtelierWorkshopHost.LoadInventory(state);
                bool inv1Ok = invAfter1.GetCount("workshop.selftest.product", r1.Quality, r1.FinalTraits) == r1.OutputCount && invAfter1.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }) == 3 && invAfter1.GetCount("carrier.elite.crystal", 70, new[] { "mist_crystal" }) == 2 && invAfter1.GetCount("mat.boss.essence", 60, new string[0]) == 4;
                var r2 = AtelierWorkshopHost.ExecuteManual(state, buildReq());
                var invAfter2 = AtelierWorkshopHost.LoadInventory(state);
                bool craft2Merge = r2.Success && r2.Quality == r1.Quality && invAfter2.GetCount("workshop.selftest.product", r1.Quality, r1.FinalTraits) == 2 * r1.OutputCount && invAfter2.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }) == 1 && invAfter2.GetCount("carrier.elite.crystal", 70, new[] { "mist_crystal" }) == 1;
                var rFail = AtelierWorkshopHost.ExecuteManual(state, buildReq());
                var invAfterFail = AtelierWorkshopHost.LoadInventory(state);
                bool craftFailAtomic = !rFail.Success && rFail.Error.StartsWith("insufficient_inventory", StringComparison.Ordinal) && invAfterFail.GetCount("workshop.selftest.product", r1.Quality, r1.FinalTraits) == 2 * r1.OutputCount && invAfterFail.GetCount("carrier.elite.echo", 80, new[] { "mist_echo" }) == 1;
                SetNativeTech(h, tw05Spec.PreferredId, origTw05, 1);
                AtelierNativeTalentSnapshot.Refresh(h);
                var invTw = new AlchemyInventory();
                invTw.Add(new AlchemyStack("carrier.elite.echo", 5, 80, new[] { "mist_echo" }), 100, out rem);
                invTw.Add(new AlchemyStack("carrier.elite.crystal", 3, 70, new[] { "mist_crystal" }), 100, out rem);
                invTw.Add(new AlchemyStack("mat.boss.essence", 4, 60, new string[0]), 100, out rem);
                AtelierWorkshopHost.SaveInventory(state, invTw);
                var rTw = AtelierWorkshopHost.ExecuteManual(state, buildReq());
                bool tw05Ok = AtelierNativeTalentSnapshot.Alchemy.TW05 == 1 && rTw.Success && rTw.Quality == r1.Quality + 2 && rTw.Quality == Math.Min(cap0, expQe.QOut + 2);
                SetNativeTech(h, tw03Spec.PreferredId, origTw03, 1);
                AtelierNativeTalentSnapshot.Refresh(h);
                int cap18 = WorkshopTalentPolicy.ManagedBufferStackCap(10, AtelierNativeTalentSnapshot.Alchemy.TW03);
                var capIn = new AlchemyInventory(); capIn.Add(new AlchemyStack("item.tw03test", 12, 50, new string[0]), cap18, out rem);
                int capRem; var capFull = new AlchemyInventory(); capFull.Add(new AlchemyStack("item.tw03test", 18, 50, new string[0]), cap18, out capRem); capFull.Add(new AlchemyStack("item.tw03test", 5, 50, new string[0]), cap18, out capRem);
                bool tw03Ok = AtelierNativeTalentSnapshot.Alchemy.TW03 == 1 && cap18 == 18 && capIn.GetCount("item.tw03test", 50, new string[0]) == 12 && capRem == 5 && capFull.GetCount("item.tw03test", 50, new string[0]) == 18;
                var temp = new PluginSaveState(); temp.workshopStacks = AtelierWorkshopHost.Stacks(state).Select(s => s.Clone()).ToList();
                byte[] bytes;
                using (var ms = new MemoryStream())
                {
                    var bw = new BinaryWriter(ms);
                    PluginStateCodec.Export(bw, temp); bw.Flush(); bytes = ms.ToArray();
                }
                var back = new PluginSaveState();
                using (var ms2 = new MemoryStream(bytes))
                {
                    var br = new BinaryReader(ms2);
                    PluginStateCodec.Import(br, back);
                }
                bool codecOk = back.workshopStacks != null && back.workshopStacks.Count == temp.workshopStacks.Count && back.workshopStacks.Count > 0 && Enumerable.Range(0, temp.workshopStacks.Count).All(i => back.workshopStacks[i].ItemId == temp.workshopStacks[i].ItemId && back.workshopStacks[i].Count == temp.workshopStacks[i].Count && back.workshopStacks[i].Quality == temp.workshopStacks[i].Quality && back.workshopStacks[i].Traits.SequenceEqual(temp.workshopStacks[i].Traits));
                string batchAfter = string.Join(",", (state.workshopBatchProgress ?? new Dictionary<string, int>()).OrderBy(k => k.Key).Select(k => k.Key + "=" + k.Value));
                bool batchUntouched = batchAfter == origBatch;
                string legacyStatus = AtelierWorkshopHost.InventoryStatus(state);
                bool statusOk = legacyStatus.Contains("ok=workshopLegacyInventory") && legacyStatus.Contains("activeBuildings=0") && legacyStatus.Contains("actualWorkshopBuilding=false");
                Logger.LogInfo("[Atelier-Icarus] [WorkshopCoreTest] LEGACY-STATUS " + legacyStatus);
                pass = tw05base == 0 && tw03base == 0 && cap0 == 100 && craft1 && inv1Ok && craft2Merge && craftFailAtomic && tw05Ok && tw03Ok && codecOk && batchUntouched && statusOk && zeroLegacyCmdOk;
                detail = "quality=" + (r1.Success ? r1.Quality.ToString() : "-") + "/expected" + expQe.QOut + ";outputCount=" + r1.OutputCount + ";extra=" + r1.ExtraOutputs + ";traits=[" + string.Join(",", r1.FinalTraits) + "];tw05Base=" + tw05base + ";" + zeroLegacyCmdDetail + ";tw05Quality=" + (rTw.Success ? rTw.Quality.ToString() : "-") + ";tw03Cap18=" + cap18 + ";craft2Merge=" + craft2Merge + ";failAtomic=" + craftFailAtomic + ";codecRoundtrip=" + codecOk + ";batchUntouched=" + batchUntouched + ";manualOnly=true;actualWorkshopBuilding=false;nativeSnapshotTalents=true";
            }
            finally
            {
                h.techStates[tw05Spec.PreferredId] = origTw05; h.techStates[tw03Spec.PreferredId] = origTw03;
                AtelierNativeTalentSnapshot.Refresh(h);
                state.workshopStacks = origStacks;
            }
            Logger.LogInfo("[Atelier-Icarus] [WorkshopCoreTest] " + (pass ? "PASS" : "FAIL") + " " + detail + ";restoredStacks=" + state.workshopStacks.Count + ";restoredTw05Cur=" + h.TechState(tw05Spec.PreferredId).curLevel + ";restoredTw03Cur=" + h.TechState(tw03Spec.PreferredId).curLevel);
        }
        private void NativeWorkshopPolicyBridgeUpdate()
        {
            _nativeWorkshopPolicyBridgeDone = true; var h = GameMain.history;
            var wanted = new Dictionary<string, int> { ["TW01"] = 3, ["TW02"] = 2, ["TW03"] = 1, ["TW04"] = 2, ["TW05"] = 1 };
            var originals = new Dictionary<int, TechState>(); var ids = new Dictionary<string, int>();
            try
            {
                foreach (var kv in wanted)
                {
                    var spec = AtelierTalentTechRegistration.Specs.First(x => x.NodeId == kv.Key); ids[kv.Key] = spec.PreferredId;
                    TechState original = h.TechState(spec.PreferredId); originals[spec.PreferredId] = original;
                    var modified = original; modified.curLevel = Math.Min(kv.Value, Math.Max(1, original.maxLevel > 0 ? original.maxLevel : spec.MaxLevel)); modified.maxLevel = original.maxLevel > 0 ? original.maxLevel : spec.MaxLevel;
                    h.techStates[spec.PreferredId] = modified;
                }
                AtelierNativeTalentSnapshot.Refresh(h);
                var r = AtelierNativeTalentSnapshot.Alchemy;
                int timeTicks = WorkshopTalentPolicy.AutoCycleTicks(100, r.TW01, 50);
                int power = WorkshopTalentPolicy.AutoPower(100, r.TW02, 40);
                int stackCap = WorkshopTalentPolicy.ManagedBufferStackCap(64, r.TW03);
                int progress = 9, extraOutputs; int remainder = WorkshopTalentPolicy.ApplyBatchCompletion(ref progress, r.TW04, true, out extraOutputs);
                var board = new BoardAnalysis { Filled = new int[6], HintMatches = new int[6], LinkEdges = new int[6], FilledTotal = 10, FullRows = 1, FullCols = 1, UsableCells = 25 };
                var qReq = new QualityRequest { Materials = new List<MaterialPortion> { new MaterialPortion(50) }, Board = board, Talents = r, QualityCap = AtelierNativeTalentSnapshot.QualityCap, Tuning = QualityTuning.Default };
                int quality = QualityEngine.Evaluate(qReq).QOut;
                bool pass = r.TW01 == 3 && r.TW02 == 2 && r.TW03 == 1 && r.TW04 == 2 && r.TW05 == 1 && timeTicks == 88 && power == 90 && stackCap == 72 && remainder == 1 && extraOutputs == 1 && quality == 58;
                Logger.LogInfo("[Atelier-Icarus] [NativeWorkshopPolicyBridge] " + (pass ? "PASS" : "FAIL") + " ranks=[" + r.TW01 + "," + r.TW02 + "," + r.TW03 + "," + r.TW04 + "," + r.TW05 + "];TW01_ticks base100 rank3 minPct50→" + timeTicks + ";TW02_power base100 rank2 minPct40→" + power + ";TW03_stackCap base64 rank1→" + stackCap + ";TW04_progress start9+rank2→remainder" + remainder + ",requestedExtra" + extraOutputs + ";TW05_quality baseScenario→" + quality + ";exampleMinPctAreTestInputsOnly=true;inventoryMutation=false;actualWorkshop=false;nativeStateRestoredPending=true");
            }
            finally
            {
                foreach (var kv in originals) h.techStates[kv.Key] = kv.Value;
                AtelierNativeTalentSnapshot.Refresh(h);
                Logger.LogInfo("[Atelier-Icarus] [NativeWorkshopPolicyBridge] RESTORED nativeRanks=[" + AtelierNativeTalentSnapshot.Alchemy.TW01 + "," + AtelierNativeTalentSnapshot.Alchemy.TW02 + "," + AtelierNativeTalentSnapshot.Alchemy.TW03 + "," + AtelierNativeTalentSnapshot.Alchemy.TW04 + "," + AtelierNativeTalentSnapshot.Alchemy.TW05 + "] inventoryUntouched=true");
            }
        }
        private void NativeAlchemyAllNodesSelfTestUpdate()
        {
            _nativeAlchemyAllNodesDone = true; var h = GameMain.history; var originals = new Dictionary<int, TechState>(); var expected = new Dictionary<string, int>(StringComparer.Ordinal); int normalOrdinal = 0;
            var alchemySpecs = AtelierTalentTechRegistration.Specs.Where(x => x.Tree == "alchemy").ToList();
            try
            {
                foreach (var spec in alchemySpecs)
                {
                    TechState original = h.TechState(spec.PreferredId); originals[spec.PreferredId] = original; TechState modified = original;
                    if (spec.IsKey) { modified.maxLevel = Math.Max(1, spec.MaxLevel); modified.curLevel = modified.maxLevel; modified.unlocked = true; expected[spec.NodeId] = 1; }
                    else { normalOrdinal++; int level = ((normalOrdinal - 1) % 5) + 1; modified.maxLevel = Math.Max(1, spec.MaxLevel); modified.curLevel = level; expected[spec.NodeId] = level; }
                    h.techStates[spec.PreferredId] = modified;
                }
                AtelierNativeTalentSnapshot.Refresh(h);
                var ranks = AtelierNativeTalentSnapshot.Alchemy; var mismatch = new List<string>();
                foreach (var kv in expected) { var field = typeof(AlchemyTalentRanks).GetField(kv.Key); int got = field == null ? -999 : Convert.ToInt32(field.GetValue(ranks)); if (field == null || got != kv.Value) mismatch.Add(kv.Key + ":expected" + kv.Value + ",got" + got); }
                Logger.LogInfo("[Atelier-Icarus] [NativeAlchemySnapshotAll] " + (mismatch.Count == 0 && expected.Count == 24 ? "PASS" : "FAIL") + " checked=" + (expected.Count - mismatch.Count) + "/" + expected.Count + ";normalMapped=17;keyMapped=7;mismatches=" + mismatch.Count + (mismatch.Count == 0 ? "" : "[" + string.Join(",", mismatch) + "]") + ";source=nativeTechStatesOnly;inventoryUntouched=true;actualWorkshop=false");
            }
            finally
            {
                foreach (var kv in originals) h.techStates[kv.Key] = kv.Value;
                AtelierNativeTalentSnapshot.Refresh(h);
                var after = AtelierNativeTalentSnapshot.Alchemy; Logger.LogInfo("[Atelier-Icarus] [NativeAlchemySnapshotAll] RESTORED nonZeroRanks=" + new[] { after.TS01, after.TS06, after.TA06, after.TW05, after.TK01, after.TWK02 }.Where(x => x != 0).Count() + ";testedProbeFields=[TS01,TS06,TA06,TW05,TK01,TWK02];inventoryUntouched=true");
            }
        }
        private void NativeCombatSnapshotGearUpdate()
        {
            _nativeCombatSnapshotGearDone = true; const string probe = "combat.fire.r06.c0"; var h = GameMain.history; var s = AtelierIcarusPlugin.RuntimeTalentState; var spec = AtelierTalentTechRegistration.Specs.First(x => x.NodeId == probe);
            string[] origLoadout = s.loadout == null ? new string[5] : (string[])s.loadout.Clone(); TechState origState = h.TechState(spec.PreferredId); bool origExisted = h.techStates.ContainsKey(spec.PreferredId);
            var origGearBonuses = s.gearBonuses == null ? new Dictionary<string, int>() : new Dictionary<string, int>(s.gearBonuses);
            var probeVariant = GearCatalog.Variants.FirstOrDefault(v => v.Bonuses.Any(b => b.NodeId == probe));
            try
            {
                if (probeVariant == null) { Logger.LogInfo("[Atelier-Icarus] [NativeCombatSnapshotGear] FAIL no-real-gear-variant-with-probe-bonus"); return; }
                var st = origState; st.maxLevel = Math.Max(1, spec.MaxLevel); st.curLevel = 1; h.techStates[spec.PreferredId] = st;
                AtelierNativeTalentSnapshot.Refresh(h); int revBaseline = AtelierNativeTalentSnapshot.Revision;
                // Real production Host path: SyncGearBonuses must refresh the formal snapshot before EquipGear returns. No manual Refresh before reading.
                string equipResult = Host.EquipGear(probeVariant.StableKey);
                int revEquipped = AtelierNativeTalentSnapshot.Revision; int effEquipped; AtelierNativeTalentSnapshot.CombatNormalEffective.TryGetValue(probe, out effEquipped);
                var actualLoadout = new EquipLoadout(); if (s.loadout != null) for (int i = 0; i < s.loadout.Length && i < 5; i++) if (!string.IsNullOrEmpty(s.loadout[i])) { GearVariant gv; if (GearCatalog.TryGet(s.loadout[i], out gv)) actualLoadout.Equip(gv); }
                int rawGear; actualLoadout.ComputeNodeBonuses().TryGetValue(probe, out rawGear); int expected = 1 + Math.Min(3, Math.Max(0, rawGear));
                string unequipResult = Host.UnequipGear(probeVariant.Slot.ToString().ToLowerInvariant());
                int revStripped = AtelierNativeTalentSnapshot.Revision; int effStripped; AtelierNativeTalentSnapshot.CombatNormalEffective.TryGetValue(probe, out effStripped);
                bool immediateEquip = equipResult.StartsWith("ok=equipped") && revEquipped > revBaseline && effEquipped == expected;
                bool immediateUnequip = unequipResult.StartsWith("ok=unequipped") && revStripped > revEquipped && effStripped == 1 && (s.loadout == null || string.IsNullOrEmpty(s.loadout[(int)probeVariant.Slot]));
                Logger.LogInfo("[Atelier-Icarus] [NativeCombatSnapshotGear] " + (immediateEquip && immediateUnequip ? "PASS" : "FAIL") + " hostEquipPath=true;manualRefreshBetween=false;probe=" + probe + ";nativeBase=1;realVariant=" + probeVariant.StableKey + ";rawGearTotal=" + rawGear + ";revisions=" + revBaseline + "→" + revEquipped + "→" + revStripped + ";effectiveEquipped=" + effEquipped + ";expected=" + expected + ";effectiveAfterUnequip=" + effStripped + ";stateAfterUnequip=" + h.TechState(spec.PreferredId).curLevel + ";equipResult=[" + equipResult.Substring(0, Math.Min(120, equipResult.Length)) + "];unequipResult=[" + unequipResult.Substring(0, Math.Min(120, unequipResult.Length)) + "]");
            }
            finally
            {
                s.loadout = origLoadout; s.gearBonuses = origGearBonuses; if (origExisted) h.techStates[spec.PreferredId] = origState; else h.techStates.Remove(spec.PreferredId);
                AtelierNativeTalentSnapshot.Refresh(h);
                Logger.LogInfo("[Atelier-Icarus] [NativeCombatSnapshotGear] RESTORED loadout=" + string.Join(",", (s.loadout ?? new string[5]).Select(x => x ?? "-")) + ";gearBonuses=" + (s.gearBonuses == null ? 0 : s.gearBonuses.Count) + ";nativeCur=" + h.TechState(spec.PreferredId).curLevel + ";revision=" + AtelierNativeTalentSnapshot.Revision);
            }
        }
        private void NativeCombatModifiersSnapshotUpdate()
        {
            _nativeCombatModifiersSnapshotDone = true; var h = GameMain.history; var wanted = new Dictionary<string, int> { ["combat.fire.r01.common"] = 2, ["combat.survival.r02.common"] = 3, ["combat.mobility.r03.common"] = 4 };
            var originals = new Dictionary<int, TechState>(); var specs = new Dictionary<string, AtelierTalentTechRegistration.NativeTalentSpec>();
            try
            {
                foreach (var kv in wanted) { var spec = AtelierTalentTechRegistration.Specs.First(x => x.NodeId == kv.Key); specs[kv.Key] = spec; TechState orig = h.TechState(spec.PreferredId); originals[spec.PreferredId] = orig; var mod = orig; mod.maxLevel = Math.Max(1, spec.MaxLevel); mod.curLevel = kv.Value; h.techStates[spec.PreferredId] = mod; }
                AtelierNativeTalentSnapshot.Refresh(h); var m = AtelierNativeTalentSnapshot.CombatModifiers;
                bool pass = m.WeaponDamagePct == 8 && m.ShieldCapacityPct == 18 && m.WarpSpeedPct == 12 && m.WeaponEnergyCostPct == 0 && m.WeaponFireRatePct == 0 && m.WeaponRangePct == 0 && m.MaxHpPct == 0 && m.ShieldRechargePct == 0 && m.DamageTakenPct == 0 && m.WalkSpeedPct == 0 && m.FlightSpeedPct == 0 && m.MoveEnergyCostPct == 0;
                Logger.LogInfo("[Atelier-Icarus] [NativeCombatModifiersSnapshot] " + (pass ? "PASS" : "FAIL") + " nativeRanks=[fire.r01.common2,survival.r02.common3,mobility.r03.common4];totals=[damagePct" + m.WeaponDamagePct + ",energyCostPct" + m.WeaponEnergyCostPct + ",fireRatePct" + m.WeaponFireRatePct + ",rangePct" + m.WeaponRangePct + ",maxHpPct" + m.MaxHpPct + ",shieldCapPct" + m.ShieldCapacityPct + ",shieldRechargePct" + m.ShieldRechargePct + ",damageTakenPct" + m.DamageTakenPct + ",walkPct" + m.WalkSpeedPct + ",flightPct" + m.FlightSpeedPct + ",warpPct" + m.WarpSpeedPct + ",moveEnergyPct" + m.MoveEnergyCostPct + "];revision=" + AtelierNativeTalentSnapshot.Revision + ";mechaMutation=false;inventoryMutation=false");
            }
            finally
            {
                foreach (var kv in originals) h.techStates[kv.Key] = kv.Value;
                AtelierNativeTalentSnapshot.Refresh(h); var r = AtelierNativeTalentSnapshot.CombatModifiers;
                Logger.LogInfo("[Atelier-Icarus] [NativeCombatModifiersSnapshot] RESTORED damagePct=" + r.WeaponDamagePct + ";shieldCapPct=" + r.ShieldCapacityPct + ";moveEnergyPct=" + r.MoveEnergyCostPct + ";revision=" + AtelierNativeTalentSnapshot.Revision);
            }
        }
        private void WorkshopLedgerPersistenceUpdate()
        {
            _workshopLedgerPersistenceDone = true; var s = AtelierIcarusPlugin.RuntimeTalentState;
            var orig = s.workshopBatchProgress == null ? new Dictionary<string, int>(StringComparer.Ordinal) : new Dictionary<string, int>(s.workshopBatchProgress, StringComparer.Ordinal);
            try
            {
                s.workshopBatchProgress = new Dictionary<string, int>(StringComparer.Ordinal) { ["entity:1001"] = 2, ["entity:1002"] = 9 };
                byte[] bytes; using (var ms = new MemoryStream()) { using (var bw = new BinaryWriter(ms, System.Text.Encoding.UTF8, true)) PluginStateCodec.Export(bw, s); bytes = ms.ToArray(); }
                var imported = new PluginSaveState(); using (var ms = new MemoryStream(bytes)) using (var br = new BinaryReader(ms, System.Text.Encoding.UTF8, true)) { if (!PluginStateCodec.Import(br, imported)) throw new InvalidDataException("magic rejected"); }
                var ledger = WorkshopBatchLedger.FromSnapshot(imported.workshopBatchProgress); var res = ledger.OnAutomaticCompletion("entity:1002", 1, () => true);
                bool pass = bytes.Length > 0 && imported.workshopBatchProgress != null && imported.workshopBatchProgress.Count == 2 && imported.workshopBatchProgress["entity:1001"] == 2 && imported.workshopBatchProgress["entity:1002"] == 9 && res.Progress == 0 && res.GrantedExtraOutputs == 1 && ledger.ExportSnapshot()["entity:1001"] == 2;
                Logger.LogInfo("[Atelier-Icarus] [WorkshopLedgerPersist] " + (pass ? "PASS" : "FAIL") + " codec=AIC2;serializedBytes=" + bytes.Length + ";roundTrip=entity1001→2,entity1002→9;fromSnapshotThenAuto(1002,+rank1)=granted1,remainder0;otherEntityUnchanged2;inMemoryCodecOnly=true;realBuildingIntegration=false");
            }
            finally { s.workshopBatchProgress = orig; }
        }
        private void OldTechUiDiagnosticUpdate(UITechTree tree)
        {
            int page = tree.page; bool active = tree.active;
            if (_oldTechUiDiagnostic && (page != _lastObservedTechTreePage || active != _lastObservedTechTreeActive))
            {
                _lastObservedTechTreePage = page; _lastObservedTechTreeActive = active;
                Logger.LogInfo("[Atelier-Icarus] [OldTechUiDiag] OBSERVE active=" + active + " page=" + page + " tab1Interactable=" + tree.tabButton1.interactable + " tabButtonText1=" + tree.tabButtonText1.text + " graphGroup1Active=" + tree.graphGroup1.gameObject.activeSelf);
            }
            if (_oldTechUiDiagnostic && page == 1 && !_oldTechUiGeometryLogged && tree.nodes != null)
            {
                _oldTechUiGeometryLogged = true; int total = tree.nodes.Count, activeNodes = 0; float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue; string sample = "";
                foreach (var kv in tree.nodes) { var n = kv.Value; if (n == null || n.techProto == null || n.techProto.page != 1) continue; if (n.gameObject.activeSelf) activeNodes++; Vector3 lp = n.transform.localPosition; minX = Math.Min(minX, lp.x); maxX = Math.Max(maxX, lp.x); minY = Math.Min(minY, lp.y); maxY = Math.Max(maxY, lp.y); if (kv.Key == 9000 || kv.Key == 9001 || kv.Key == 9004 || kv.Key == 9218) sample += " #" + kv.Key + ":proto(" + n.techProto.Position.x + "," + n.techProto.Position.y + ")local(" + lp.x + "," + lp.y + ")active=" + n.gameObject.activeSelf + "visible=" + n.DetermineTechVisible(); }
                Logger.LogInfo("[Atelier-Icarus] [OldTechUiDiag] GEOMETRY nodeDict=" + total + ";page1Active=" + activeNodes + ";localX=" + minX + ".." + maxX + ";localY=" + minY + ".." + maxY + ";graphScale=" + tree.graphGroup1.localScale.x + ";graphPos=" + tree.graphGroup1.anchoredPosition.x + "," + tree.graphGroup1.anchoredPosition.y + ";" + sample);
            }
            if (active && !_oldTechUiActionDone && (_oldTechUiInvokeTab1 || _oldTechUiForcePage))
            {
                _oldTechUiActionDone = true; int before = page;
                if (_oldTechUiInvokeTab1) { tree.tabButton1.onClick.Invoke(); Logger.LogInfo("[Atelier-Icarus] [OldTechUiDiag] INVOKED original tabButton1.onClick pageBefore=" + before + " pageAfter=" + tree.page + " interactable=" + tree.tabButton1.interactable); }
                if (_oldTechUiForcePage && tree.page != 1) { tree.page = 1; Logger.LogInfo("[Atelier-Icarus] [OldTechUiDiag] FORCED native UITechTree.page before=" + before + " after=" + tree.page); }
                Logger.LogInfo("[Atelier-Icarus] [OldTechUiDiag] AFTER action active=" + tree.active + " page=" + tree.page + " graphGroup0Active=" + tree.graphGroup0.gameObject.activeSelf + " graphGroup1Active=" + tree.graphGroup1.gameObject.activeSelf + " tab1Interactable=" + tree.tabButton1.interactable);
            }
        }
        private void EquipmentPersistSeedUpdate()
        {
            _equipmentPersistSeedDone = true; PluginSaveState s = AtelierIcarusPlugin.RuntimeTalentState; s.loadout = new string[5]; s.normalRanks = new Dictionary<string, int>(StringComparer.Ordinal); s.gearBonuses = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int slot = 0; slot < 5; slot++) { GearSlot gs = (GearSlot)slot; GearVariant v = GearCatalog.Variants.First(x => x.Slot == gs); string r = Host.EquipGear(v.StableKey); if (!r.StartsWith("ok=equipped")) throw new InvalidOperationException("seed equip failed " + r); }
            string node = "combat.fire.r06.c0"; s.normalRanks[node] = 1; Host.EquipGear(s.loadout[0]); TalentState t = TalentPersistence.Load(s);
            Logger.LogInfo("[Atelier-Icarus] [EquipPersist] SEED-READY equipped=5 gearBonuses=" + s.gearBonuses.Count + " allocatedNode=" + node + " allocated=" + t.AllocatedRank(node) + " effective=" + t.EffectiveRank(node) + " requesting graceful Application.Quit");
            UnityEngine.Application.Quit();
        }
        private void CombatTalentBackendSelfTestUpdate()
        {
            _combatTalentTestDone = true; PluginSaveState s = AtelierIcarusPlugin.RuntimeTalentState; var pkg = GameMain.mainPlayer.package;
            int origPoints = s.talentPoints, origLevel = s.mechaLevel; var origRanks = s.normalRanks == null ? new Dictionary<string, int>() : new Dictionary<string, int>(s.normalRanks); var origUnlocked = s.unlockedKeys == null ? new List<string>() : new List<string>(s.unlockedKeys);
            int dawnId; if (!AtelierRuntimeItemMap.TryGet("key.combat.fire.dawn", out dawnId)) { Logger.LogWarning("[Atelier-Icarus] [CombatTalentTest] FAIL dawn runtime id unresolved"); return; }
            int origDawn = pkg.GetItemCount(dawnId);
            int originalPackageSize = pkg.size;
            var combatVoucherBaseline = new Dictionary<int, int>();
            foreach (var ck in CombatTalentCatalog.Keys) { int rid; if (AtelierRuntimeItemMap.TryGet(ck.ItemId, out rid) && !combatVoucherBaseline.ContainsKey(rid)) combatVoucherBaseline[rid] = pkg.GetItemCount(rid); }
            try
            {
                if (origDawn < 1) pkg.SetSize(originalPackageSize + 16);
                s.talentPoints = 10; s.normalRanks = new Dictionary<string, int>(StringComparer.Ordinal); s.unlockedKeys = new List<string>();
                string wrong = Host.AllocateCombatNormal("TW04 1"); string noKey = Host.UnlockCombatKey("CK-fire-4-0");
                string a1 = Host.AllocateCombatNormal("combat.fire.r06.c0 3"); string a2 = Host.AllocateCombatNormal("combat.fire.r06.c1 1"); bool allocOk = a1.StartsWith("ok=allocated") && a2.StartsWith("ok=allocated") && s.talentPoints == 6 && s.normalRanks["combat.fire.r06.c0"] == 3 && s.normalRanks["combat.fire.r06.c1"] == 1 && noKey.StartsWith("error=missing_key_item");
                int rem; int dawnBeforeAdd = pkg.GetItemCount(dawnId); int added = pkg.AddItem(dawnId, 1, 0, out rem, false); if (added != 1) throw new InvalidOperationException("cannot seed combat voucher for test; dawnId=" + dawnId + " added=" + added + " remainInc=" + rem + " countBefore=" + dawnBeforeAdd + " origDawn=" + origDawn + " packageSize=" + pkg.size + " originalPackageSize=" + originalPackageSize);
                string unlock = Host.UnlockCombatKey("CK-fire-4-0"); var loaded = TalentPersistence.Load(s);
                bool unlockOk = unlock.StartsWith("ok=unlocked") && loaded.UnlockedKeys.Contains("CK-fire-4-0") && pkg.GetItemCount(dawnId) == origDawn && s.talentPoints == 6;
                string reset = Host.ResetTalents(null); bool resetOk = reset.Contains("refunded=4") && s.talentPoints == 10 && s.normalRanks.Count == 0 && s.unlockedKeys.Contains("CK-fire-4-0");
                s.talentPoints = 80; string[] nodes = { "combat.fire.r06.c0", "combat.fire.r06.c1", "combat.fire.r07.c0", "combat.fire.r07.c1", "combat.fire.r08.c0", "combat.fire.r08.c1", "combat.fire.r09.c0", "combat.fire.r09.c1" };
                string allocErr = ""; foreach (var n in nodes) { string ar = Host.AllocateCombatNormal(n + " 3"); if (!ar.StartsWith("ok=allocated")) allocErr += ar + ";"; }
                bool deepAlloc = string.IsNullOrEmpty(allocErr) && s.normalRanks.Count == 8 && s.talentPoints == 56 && TalentPersistence.Load(s).CombatPointsSpent(CombatTree.Fire) == 24;
                string chainLog = ""; bool chainOk = true;
                foreach (int row in new[] { 10, 15, 20, 25 })
                {
                    CombatKeyDef kd = CombatTalentCatalog.Keys.First(k => k.Tree == CombatTree.Fire && k.Row == row && k.BranchIndex == 0); int kod; if (!AtelierRuntimeItemMap.TryGet(kd.ItemId, out kod)) { chainOk = false; chainLog += "unresolved:" + kd.ItemId + ";"; continue; }
                    int beforeVoucher = pkg.GetItemCount(kod); int add = pkg.AddItem(kod, 1, 0, out rem, false); if (add != 1) { chainOk = false; chainLog += "seedfail:" + kd.ItemId + ";"; continue; }
                    string ur = Host.UnlockCombatKey(kd.NodeId); bool okRow = ur.StartsWith("ok=unlocked") && pkg.GetItemCount(kod) == beforeVoucher && s.talentPoints == 56 && s.unlockedKeys.Contains(kd.NodeId); chainOk &= okRow; chainLog += "row" + row + "=" + okRow + ":" + kd.NodeId + ":" + kd.ItemId + ";";
                    if (row == 15) chainOk &= TalentPersistence.Load(s).Specialization[0] == 0;
                }
                string negLog = ""; bool negOk = true;
                foreach (int negRow in new[] { 15, 20 })
                {
                    CombatKeyDef locked = CombatTalentCatalog.Keys.First(k => k.Tree == CombatTree.Fire && k.Row == negRow && k.BranchIndex == 1); int lid; if (!AtelierRuntimeItemMap.TryGet(locked.ItemId, out lid)) { negOk = false; negLog += "unresolved:" + locked.ItemId + ";"; continue; }
                    int baseCount = pkg.GetItemCount(lid); int seedResult = pkg.AddItem(lid, 1, 0, out rem, false); if (seedResult != 1) { negOk = false; negLog += "seedfail" + negRow + ":" + locked.ItemId + ":" + seedResult + ";"; continue; }
                    string rejected = Host.UnlockCombatKey(locked.NodeId); bool okNeg = rejected.StartsWith("error=prerequisite_or_specialization") && pkg.GetItemCount(lid) == baseCount + 1 && !s.unlockedKeys.Contains(locked.NodeId) && s.talentPoints == 56 && TalentPersistence.Load(s).Specialization[0] == 0; negOk &= okNeg; negLog += "wrongRow" + negRow + "=" + okNeg + ":" + rejected + ":voucherRemains=" + (pkg.GetItemCount(lid) == baseCount + 1) + ";";
                }
                string dupKey = Host.UnlockCombatKey("CK-fire-10-0"); bool dupKeyOk = dupKey.StartsWith("error=already_unlocked") && s.talentPoints == 56 && s.unlockedKeys.Count == 5; negOk &= dupKeyOk; negLog += "duplicateRow10=" + dupKeyOk + ":" + dupKey + ";";
                string combatStatus = Host.CombatTalentStatus();
                bool statusOk = combatStatus.Contains("talentPoints=56;fireSpent=24;survivalSpent=0;mobilitySpent=0;fireSpecialization=0;") && combatStatus.Contains(";combatKeys=5;") && combatStatus.Contains(";gearBonuses=0");
                var persisted = new PluginSaveState(); using (var cms = new System.IO.MemoryStream()) { PluginStateCodec.Export(new System.IO.BinaryWriter(cms, System.Text.Encoding.UTF8, true), s); cms.Position = 0; bool imported = PluginStateCodec.Import(new System.IO.BinaryReader(cms), persisted); TalentState pt = TalentPersistence.Load(persisted); bool codecOk = imported && pt.CombatPointsSpent(CombatTree.Fire) == 24 && pt.Specialization[0] == 0 && pt.UnlockedKeys.Count == 5 && pt.AllocatedRank("combat.fire.r09.c1") == 3; Logger.LogInfo("[Atelier-Icarus] [CombatTalentTest] CODEC-ROUNDTRIP-" + (codecOk ? "PASS" : "FAIL") + " fireSpent=" + pt.CombatPointsSpent(CombatTree.Fire) + " specialization=" + pt.Specialization[0] + " unlockedKeys=" + pt.UnlockedKeys.Count); statusOk &= codecOk; }
                string deepReset = Host.ResetTalents(null); bool deepResetOk = deepReset.Contains("refunded=24") && s.talentPoints == 80 && s.normalRanks.Count == 0 && s.unlockedKeys.Count == 5 && TalentPersistence.Load(s).Specialization.All(x => x == -1);
                string afterResetStatus = Host.CombatTalentStatus(); bool afterStatusOk = afterResetStatus.Contains("talentPoints=80;fireSpent=0;survivalSpent=0;mobilitySpent=0;fireSpecialization=-1;survivalSpecialization=-1;mobilitySpecialization=-1;combatKeys=5;");
                bool pass = wrong.StartsWith("error=unknown_combat_normal_node") && noKey.StartsWith("error=missing_key_item") && allocOk && unlockOk && resetOk && deepAlloc && chainOk && negOk && statusOk && deepResetOk && afterStatusOk;
                Logger.LogInfo("[Atelier-Icarus] [CombatTalentTest] " + (pass ? "PASS" : "FAIL") + " wrongAlloc=[" + wrong + "] missingVoucher=[" + noKey + "] alloc3=[" + a1 + "] alloc1=[" + a2 + "] allocOk=" + allocOk + " voucherAdded=" + added + " unlock=[" + unlock + "] unlockOk=" + unlockOk + " reset=[" + reset + "] resetOk=" + resetOk + " deepAlloc24=" + deepAlloc + " chain=[" + chainLog + "] chainOk=" + chainOk + " negative=[" + negLog + "] negOk=" + negOk + " preResetStatus=[" + combatStatus + "] statusOk=" + statusOk + " deepReset=[" + deepReset + "] deepResetOk=" + deepResetOk + " afterResetStatus=[" + afterResetStatus + "] afterStatusOk=" + afterStatusOk);
            }
            finally
            {
                int inc; foreach (var b in combatVoucherBaseline) { while (pkg.GetItemCount(b.Key) > b.Value) pkg.TakeItem(b.Key, 1, out inc); }
                if (pkg.size != originalPackageSize) pkg.SetSize(originalPackageSize);
                s.talentPoints = origPoints; s.mechaLevel = origLevel; s.normalRanks = origRanks; s.unlockedKeys = origUnlocked;
                Logger.LogInfo("[Atelier-Icarus] [CombatTalentTest] RESTORED points=" + s.talentPoints + " ranks=" + s.normalRanks.Count + " unlocked=" + s.unlockedKeys.Count + " dawnInventory=" + pkg.GetItemCount(dawnId));
            }
        }
        private void CombatKeySelfTestUpdate()
        {
            _combatKeyTestDone = true;
            Mecha mecha = GameMain.mainPlayer.mecha; var h = GameMain.history;
            bool pass = true; string detail = "";
            var mechaSnapshots = new List<KeyValuePair<System.Reflection.FieldInfo, object>>();
            foreach (var field in typeof(Mecha).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
            {
                if (field.IsInitOnly || field.IsLiteral) continue;
                if (field.Name != "hp" && field.Name != "coreEnergy" && field.Name != "coreEnergyCap" && !field.Name.StartsWith("energyShield", StringComparison.Ordinal)) continue;
                object value = field.GetValue(mecha); if (value is Array array) value = array.Clone();
                mechaSnapshots.Add(new KeyValuePair<System.Reflection.FieldInfo, object>(field, value));
            }
            var stateFields = typeof(CombatKeyRuntimeState).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
            var stateValues = new object[stateFields.Length];
            for (int i = 0; i < stateFields.Length; i++) stateValues[i] = stateFields[i].GetValue(CombatKeyRuntime.State);
            var keyUnlocks = new Dictionary<string, bool>(StringComparer.Ordinal)
            {
                ["CK-survival-4-0"] = true, ["CK-survival-8-0"] = true, ["CK-survival-12-0"] = true,
                ["CK-survival-15-1"] = true, ["CK-survival-15-2"] = true,
                // Keep Iron Body (CK-survival-12-1) off so the deterministic lethal test exercises Indomitable Soul (CK-survival-15-1) only.
                ["CK-survival-12-1"] = false,
            };
            var originalStates = new Dictionary<int, TechState>(); var existed = new Dictionary<int, bool>();
            try
            {
                foreach (var kv in keyUnlocks)
                {
                    var spec = AtelierTalentTechRegistration.Specs.First(x => x.NodeId == kv.Key);
                    TechState original; bool had = h.techStates.TryGetValue(spec.PreferredId, out original);
                    existed[spec.PreferredId] = had; if (had) originalStates[spec.PreferredId] = original;
                    var modified = original; modified.unlocked = kv.Value; modified.maxLevel = Math.Max(1, spec.MaxLevel);
                    modified.curLevel = kv.Value ? modified.maxLevel : 0;
                    h.techStates[spec.PreferredId] = modified;
                }
                AtelierNativeTalentSnapshot.Refresh(h);
                CombatKeyRuntime.Reset();
                long now = GameMain.gameTick; CombatKeyRuntime.State.CurrentTick = now;

                // 1) Shield Prism (CK-survival-8-0) absorption + 35% of absorbed damage converted to core energy.
                mecha.energyShieldCapacity = 1000000L; mecha.energyShieldEnergy = 1000000L; mecha.energyShieldEnergyRate = 1L;
                mecha.energyShieldRecoverCD = 7; mecha.coreEnergy = 0.0; mecha.coreEnergyCap = 1000000.0;
                int shieldDamage = 100000; bool shieldResult = false; long energyBefore = mecha.energyShieldEnergy;
                bool shieldHandled = CombatPatches.EnergyShieldResistPrefix(mecha, ref shieldDamage, ref shieldResult);
                long absorbed = energyBefore - mecha.energyShieldEnergy;
                double absorption = absorbed / 100000.0;
                long prismExpected = (long)(absorbed * 0.35);
                bool absorptionOk = !shieldHandled && shieldResult && absorption >= 0.60 - 1e-9 && absorption <= 0.95 + 1e-9;
                bool prismOk = prismExpected > 0L && Math.Abs(mecha.coreEnergy - prismExpected) < 1e-9;
                pass &= absorptionOk && prismOk;

                // 2) Breaking the shield triggers Emergency Phase Shield (CK-survival-4-0): 30% capacity restored, 1.5s immunity, 25s cooldown.
                mecha.energyShieldCapacity = 100000L; mecha.energyShieldEnergy = 1L; mecha.energyShieldEnergyRate = 1L; mecha.energyShieldRecoverCD = 7;
                int breakDamage = 1000000; bool breakResult = false;
                bool breakHandled = CombatPatches.EnergyShieldResistPrefix(mecha, ref breakDamage, ref breakResult);
                long breakRestored = mecha.energyShieldEnergy;
                bool emergencyOk = !breakHandled && breakResult && breakRestored == 30000L && mecha.energyShieldRecoverCD == 7
                    && CombatKeyRuntime.State.EmergencyShieldReadyTick == now + 1500L && CombatKeyRuntime.State.ImmuneUntilTick == now + 90L
                    && CombatKeyRuntime.IsDamageImmune(now);
                pass &= emergencyOk;
                int immuneDamage = 123; bool immuneResult = false;
                bool immuneHandled = CombatPatches.EnergyShieldResistPrefix(mecha, ref immuneDamage, ref immuneResult);
                bool immunityOk = !immuneHandled && immuneResult && immuneDamage == 0 && mecha.energyShieldEnergy == 30000L;
                pass &= immunityOk;

                // 3) Undying War God (CK-survival-15-1): lethal prevention locks at 1 HP for 5s fury (300 ticks), 90s CD (5400 ticks).
                CombatKeyRuntime.Reset(); CombatKeyRuntime.State.CurrentTick = GameMain.gameTick;
                CombatStatSheet stats = AtelierNativeTalentSnapshot.CombatStats;
                int lowHp = Math.Max(1, mecha.hpMax / 10); mecha.hp = lowHp;
                int probeDamage = Math.Max(1, lowHp - 1); int originalProbeDamage = probeDamage;
                CombatPatches.TakeDamagePrefix(mecha, ref probeDamage);
                int drPct = CombatKeyEffects.Evaluate(stats, CombatKeyRuntime.State).EffectiveDamageReductionPct(stats);
                int expectedDamage = Math.Max(1, (int)(originalProbeDamage * (1.0 - drPct / 100.0)));
                bool drOk = drPct >= 0 && drPct <= CombatStatAggregator.UltimateOrLowHealthDamageReductionCapPct && probeDamage == expectedDamage && mecha.hp == lowHp;
                pass &= drOk;

                mecha.hp = 1; int lethalDamage = Math.Max(1, mecha.hpMax) * 4;
                CombatPatches.TakeDamagePrefix(mecha, ref lethalDamage);
                bool lethalOk = lethalDamage == 0 && mecha.hp == 1
                    && CombatKeyRuntime.State.UndyingFuryReadyTick == GameMain.gameTick + 5400L
                    && CombatKeyRuntime.State.UndyingFuryUntilTick == GameMain.gameTick + 300L;
                pass &= lethalOk;

                detail = "absorption=" + absorption.ToString("0.###") + ";prismDelta=" + mecha.coreEnergy.ToString("0") + ";breakRestored=" + breakRestored
                    + ";immuneZero=" + (immuneHandled ? "handled" : immuneDamage.ToString()) + ";drPct=" + drPct
                    + ";probeDamage=" + probeDamage + "/" + expectedDamage + ";lethalHeal=" + mecha.hp + "/" + mecha.hpMax;
            }
            catch (Exception ex)
            {
                pass = false; detail = "exception=" + ex.GetType().Name + ":" + ex.Message;
            }
            finally
            {
                foreach (var kv in originalStates) h.techStates[kv.Key] = kv.Value;
                foreach (var kv in existed) if (!kv.Value) h.techStates.Remove(kv.Key);
                AtelierNativeTalentSnapshot.Refresh(h);
                foreach (var kv in mechaSnapshots) kv.Key.SetValue(mecha, kv.Value);
                CombatKeyRuntime.Reset();
                for (int i = 0; i < stateFields.Length; i++) stateFields[i].SetValue(CombatKeyRuntime.State, stateValues[i]);
                Logger.LogInfo("[Atelier-Icarus] [CombatKeyTest] RESTORED hp=" + mecha.hp + " shield=" + mecha.energyShieldEnergy + " keys=" + keyUnlocks.Count);
            }
            Logger.LogInfo("[Atelier-Icarus] [CombatKeyTest] " + (pass ? "PASS" : "FAIL") + " phaseShield+shieldPrism+emergencyShield+immovable+indomitableSoul;" + detail);
        }
        private void UpdateCombatSkillHotkeys()
        {
            if (!_enableSkillHotkeys || !GameMain.isRunning || VFInput.inputing || !AtelierSaveCompatibility.IsCompatible) return;
            if (!UnityEngine.Input.GetKey(UnityEngine.KeyCode.LeftAlt) && !UnityEngine.Input.GetKey(UnityEngine.KeyCode.RightAlt)) return;
            string nodeId = null;
            if (UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.Alpha1)) nodeId = "CK-fire-4-0";
            else if (UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.Alpha2)) nodeId = "CK-mobility-4-0";
            else if (UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.Alpha3)) nodeId = "CK-fire-15-0";
            else if (UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.Alpha4)) nodeId = "CK-survival-15-0";
            if (nodeId == null) return;
            CombatKeyRuntime.TryActivateSkillWithTip(nodeId);
        }

        private static Dictionary<int, int> SnapshotPackageItemCounts(StorageComponent package)
        {
            var counts = new Dictionary<int, int>();
            if (package == null || package.grids == null) return counts;
            for (int i = 0; i < package.grids.Length; i++)
            {
                StorageComponent.GRID grid = package.grids[i];
                if (grid.itemId <= 0 || grid.count <= 0) continue;
                int current;
                counts.TryGetValue(grid.itemId, out current);
                counts[grid.itemId] = current + grid.count;
            }
            return counts;
        }

        private static bool RestorePackageItemCounts(StorageComponent package, Dictionary<int, int> snapshot)
        {
            if (package == null) return snapshot == null || snapshot.Count == 0;
            snapshot = snapshot ?? new Dictionary<int, int>();
            var ids = new HashSet<int>(snapshot.Keys);
            Dictionary<int, int> current = SnapshotPackageItemCounts(package);
            foreach (var kv in current) ids.Add(kv.Key);
            // Remove test-added surplus first so freed slots are available for restoring consumed items.
            foreach (int id in ids)
            {
                int want; snapshot.TryGetValue(id, out want);
                for (int guard = 0; guard < 4096; guard++)
                {
                    int have = package.GetItemCount(id);
                    if (have <= want) break;
                    int inc;
                    int taken = package.TakeItem(id, have - want, out inc);
                    if (taken <= 0 && package.GetItemCount(id) >= have) break;
                }
            }
            foreach (int id in ids)
            {
                int want; snapshot.TryGetValue(id, out want);
                for (int guard = 0; guard < 4096; guard++)
                {
                    int have = package.GetItemCount(id);
                    if (have >= want) break;
                    int remain;
                    int added = package.AddItem(id, want - have, 0, out remain, false);
                    if (added <= 0 && package.GetItemCount(id) <= have) break;
                }
            }
            bool ok = true;
            foreach (int id in ids)
            {
                int want; snapshot.TryGetValue(id, out want);
                if (package.GetItemCount(id) != want) ok = false;
            }
            return ok;
        }

        private void DarkFogCombatLiveSelfTestUpdate()
        {
            _darkFogCombatLiveTestDone = true;
            Mecha mecha = GameMain.mainPlayer.mecha;
            GameHistoryData h = GameMain.history;
            StorageComponent pkg = GameMain.mainPlayer.package;
            PluginSaveState state = AtelierIcarusPlugin.RuntimeTalentState;
            if (state == null)
            {
                Logger.LogInfo("[Atelier-Icarus] [DarkFogCombatTest] FAIL skills4Ok=False;cooldownOk=False;bulwarkImmuneOk=False;killsAccepted=0;eliteBossTableOk=False;delivered=0;duplicateBlocked=False;milestoneOk=False;state=unavailable");
                return;
            }

            bool pass = false;
            bool skills4Ok = false, cooldownOk = false, bulwarkImmuneOk = false, wheelOk = false;
            bool eliteBossTableOk = false, duplicateBlocked = false, milestoneOk = false, restoredOk = false;
            int killsAccepted = 0, delivered = 0;
            string detail = "";

            int origHp = mecha.hp;
            long origShield = mecha.energyShieldEnergy;
            double origCoreEnergy = mecha.coreEnergy;

            var stateFields = typeof(CombatKeyRuntimeState).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
            var stateValues = new object[stateFields.Length];
            for (int i = 0; i < stateFields.Length; i++) stateValues[i] = stateFields[i].GetValue(CombatKeyRuntime.State);

            string[] skillNodes = { "CK-fire-4-0", "CK-mobility-4-0", "CK-fire-15-0", "CK-survival-15-0" };
            var originalTechStates = new Dictionary<int, TechState>();
            var techExisted = new Dictionary<int, bool>();
            foreach (string node in skillNodes)
            {
                var spec = AtelierTalentTechRegistration.Specs.First(x => x.NodeId == node);
                TechState original; bool had = h.techStates.TryGetValue(spec.PreferredId, out original);
                techExisted[spec.PreferredId] = had;
                if (had) originalTechStates[spec.PreferredId] = original;
            }

            int origWheel = state.bossCoreWheelIndex;
            int origAccepted = state.acceptedLootEvents;
            var origRecent = state.recentLootEventIds == null ? new List<string>() : new List<string>(state.recentLootEventIds);
            var origPendingLoot = state.pendingLootItems == null ? new List<PendingLootItem>() : new List<PendingLootItem>(state.pendingLootItems);
            var origMilestoneKeys = state.completedMilestoneKeys == null ? new List<string>() : new List<string>(state.completedMilestoneKeys);
            int origMilestoneGranted = state.milestonePointsGranted;
            int origTalentPoints = state.talentPoints;
            int origTalentPending = state.talentPointItemsPending;
            long origMilestoneTick = TalentMilestoneTracker.LastCheckTickForSelfTest;

            Dictionary<int, int> packageSnapshot = SnapshotPackageItemCounts(pkg);
            int totalBefore = 0; foreach (var kv in packageSnapshot) totalBefore += kv.Value;

            try
            {
                // A. Active skills + immunity: temporarily unlock four active nodes, then exercise the real runtime entry.
                foreach (string node in skillNodes)
                {
                    var spec = AtelierTalentTechRegistration.Specs.First(x => x.NodeId == node);
                    TechState modified;
                    if (!h.techStates.TryGetValue(spec.PreferredId, out modified)) modified = default(TechState);
                    modified.maxLevel = Math.Max(1, spec.MaxLevel);
                    modified.curLevel = modified.maxLevel;
                    modified.unlocked = true;
                    h.techStates[spec.PreferredId] = modified;
                }
                AtelierNativeTalentSnapshot.Refresh(h);
                CombatKeyRuntime.Reset();
                MechaStatBridge.ApplyCurrent(mecha);
                int activated = 0;
                foreach (string node in skillNodes)
                {
                    var activation = CombatKeyRuntime.TryActivateSkill(node);
                    if (activation.Activated) activated++;
                }
                skills4Ok = activated == skillNodes.Length;
                var repeat = CombatKeyRuntime.TryActivateSkill("CK-fire-4-0");
                cooldownOk = !repeat.Activated && !string.IsNullOrEmpty(repeat.Reason) && repeat.Reason.IndexOf("cooldown", StringComparison.Ordinal) >= 0;
                bool immuneNow = CombatKeyRuntime.IsDamageImmune(GameMain.gameTick);
                int hpBefore = mecha.hp;
                mecha.TakeDamage(5000);
                bulwarkImmuneOk = immuneNow && mecha.hp == hpBefore;

                // B. Live verified Dark Fog prototypes -> kill facts -> DarkFogLootBridge.Update -> real inventory.
                TalentExperienceRuntime.ClearKillFacts();
                TalentExperienceRuntime.PendingKills.Enqueue(new DarkFogKillFact { EventId = "p4-selftest-normal", EnemyProtoId = 8128, IsSpace = false, IsElite = false, IsBoss = false, HiveOrBaseLevel = 10, Roll0To99 = 0 });
                TalentExperienceRuntime.PendingKills.Enqueue(new DarkFogKillFact { EventId = "p4-selftest-elite", EnemyProtoId = 8111, IsSpace = true, IsElite = false, IsBoss = false, HiveOrBaseLevel = 20, Roll0To99 = 99 });
                TalentExperienceRuntime.PendingKills.Enqueue(new DarkFogKillFact { EventId = "p4-selftest-boss", EnemyProtoId = 8101, IsSpace = true, IsElite = false, IsBoss = false, HiveOrBaseLevel = 25, Roll0To99 = 99 });
                int eliteRuntimeId = 0;
                bool hasEliteRuntime = AtelierRuntimeItemMap.TryGet(DarkFogCatalog.EliteForTier(4).ItemId, out eliteRuntimeId);
                int eliteBefore = hasEliteRuntime ? pkg.GetItemCount(eliteRuntimeId) : 0;
                int bossEssenceBefore = pkg.GetItemCount(CalibrationRuntimeConfig.BossEssenceId);
                int acceptedBefore = state.acceptedLootEvents;
                DarkFogLootBridge.Update();
                killsAccepted = state.acceptedLootEvents - acceptedBefore;
                int totalAfter = 0; foreach (var kv in SnapshotPackageItemCounts(pkg)) totalAfter += kv.Value;
                delivered = totalAfter - totalBefore;
                wheelOk = state.bossCoreWheelIndex == ((origWheel % 3) + 1) % 3;
                int eliteAfter = hasEliteRuntime ? pkg.GetItemCount(eliteRuntimeId) : 0;
                int bossEssenceAfter = pkg.GetItemCount(CalibrationRuntimeConfig.BossEssenceId);
                eliteBossTableOk = hasEliteRuntime && eliteAfter - eliteBefore >= 1 && bossEssenceAfter - bossEssenceBefore >= 1;
                int acceptedBeforeDuplicate = state.acceptedLootEvents;
                TalentExperienceRuntime.PendingKills.Enqueue(new DarkFogKillFact { EventId = "p4-selftest-boss", EnemyProtoId = 8101, IsSpace = true, IsElite = false, IsBoss = false, HiveOrBaseLevel = 25, Roll0To99 = 99 });
                DarkFogLootBridge.Update();
                duplicateBlocked = state.acceptedLootEvents == acceptedBeforeDuplicate;

                // C. Real milestone tracker: remove any prior Ocean key for one deterministic grant, then repeat for zero extra.
                string oceanKey = TalentMilestoneKeys.HiveFirstKey("Ocean");
                if (state.completedMilestoneKeys == null) state.completedMilestoneKeys = new List<string>();
                state.completedMilestoneKeys.RemoveAll(k => string.Equals(k, oceanKey, StringComparison.Ordinal));
                int talentPointId = AtelierTalentTechRegistration.TalentPointRuntimeId;
                int talentBefore = talentPointId > 0 ? pkg.GetItemCount(talentPointId) : -1;
                TalentMilestoneTracker.NotifyGroundBaseKilled(EPlanetType.Ocean);
                TalentMilestoneTracker.FlushForSelfTest();
                bool oceanRecorded = state.completedMilestoneKeys.Contains(oceanKey);
                int talentAfter = talentPointId > 0 ? pkg.GetItemCount(talentPointId) : -1;
                TalentMilestoneTracker.NotifyGroundBaseKilled(EPlanetType.Ocean);
                TalentMilestoneTracker.FlushForSelfTest();
                int talentAfterRepeat = talentPointId > 0 ? pkg.GetItemCount(talentPointId) : -1;
                milestoneOk = talentPointId > 0 && oceanRecorded && talentAfter - talentBefore == 1 && talentAfterRepeat - talentAfter == 0;

                pass = skills4Ok && cooldownOk && bulwarkImmuneOk && wheelOk && killsAccepted == 3 && eliteBossTableOk && delivered > 0 && duplicateBlocked && milestoneOk;
            }
            catch (Exception ex)
            {
                pass = false;
                detail = ";exception=" + ex.GetType().Name + ":" + ex.Message;
                Logger.LogError("[Atelier-Icarus] [DarkFogCombatTest] EXCEPTION " + ex);
            }
            finally
            {
                try
                {
                    foreach (var kv in originalTechStates) h.techStates[kv.Key] = kv.Value;
                    foreach (var kv in techExisted) if (!kv.Value) h.techStates.Remove(kv.Key);
                    AtelierNativeTalentSnapshot.Refresh(h);

                    mecha.hp = origHp;
                    mecha.energyShieldEnergy = origShield;
                    mecha.coreEnergy = origCoreEnergy;

                    CombatKeyRuntime.Reset();
                    for (int i = 0; i < stateFields.Length; i++) stateFields[i].SetValue(CombatKeyRuntime.State, stateValues[i]);

                    state.bossCoreWheelIndex = origWheel;
                    state.acceptedLootEvents = origAccepted;
                    state.recentLootEventIds = origRecent;
                    state.pendingLootItems = origPendingLoot;
                    state.completedMilestoneKeys = origMilestoneKeys;
                    state.milestonePointsGranted = origMilestoneGranted;
                    state.talentPoints = origTalentPoints;
                    state.talentPointItemsPending = origTalentPending;
                    Host.SyncLootRuntime();

                    TalentExperienceRuntime.ClearKillFacts();
                    TalentMilestoneTracker.ResetState();
                    TalentMilestoneTracker.LastCheckTickForSelfTest = origMilestoneTick;

                    restoredOk = RestorePackageItemCounts(pkg, packageSnapshot);

                    AtelierNativeTalentSnapshot.Refresh(h);
                    MechaStatBridge.ApplyCurrent(mecha);
                }
                catch (Exception restoreEx)
                {
                    restoredOk = false;
                    Logger.LogError("[Atelier-Icarus] [DarkFogCombatTest] RESTORE-EXCEPTION " + restoreEx);
                }
                Logger.LogInfo("[Atelier-Icarus] [DarkFogCombatTest] RESTORED hp=" + mecha.hp + " shield=" + mecha.energyShieldEnergy + " accepted=" + state.acceptedLootEvents + " wheel=" + state.bossCoreWheelIndex + " restoredOk=" + restoredOk);
            }
            Logger.LogInfo("[Atelier-Icarus] [DarkFogCombatTest] " + ((pass && restoredOk) ? "PASS" : "FAIL") + " skills4Ok=" + skills4Ok + ";cooldownOk=" + cooldownOk + ";bulwarkImmuneOk=" + bulwarkImmuneOk + ";killsAccepted=" + killsAccepted + ";eliteBossTableOk=" + eliteBossTableOk + ";delivered=" + delivered + ";duplicateBlocked=" + duplicateBlocked + ";milestoneOk=" + milestoneOk + ";wheelOk=" + wheelOk + detail);
        }

        private void RealDarkFogCombatSelfTestUpdate()
        {
            long tick = GameMain.gameTick;
            if (_realDarkFogCombatPhase == 0)
            {
                RealDarkFogCombatTestBegin();
                return;
            }
            RealDarkFogCombatTestCtx ctx = _realDarkFogCombatCtx;
            if (ctx == null)
            {
                _realDarkFogCombatTestDone = true; _realDarkFogCombatPhase = 4;
                Logger.LogInfo("[Atelier-Icarus] [RealDarkFogCombatTest] FAIL CTX_MISSING");
                return;
            }
            if (GameMain.localPlanet == null || GameMain.localPlanet.factory == null || GameMain.mainPlayer == null || GameMain.mainPlayer.mecha == null)
            {
                RealDarkFogCombatSelfTestAbort();
                return;
            }
            if (_realDarkFogCombatPhase == 1)
            {
                long elapsed = tick - _realDarkFogCombatPhaseTick;
                // Fire skills already run so the shield takes real hits before Eternal Bulwark grants immunity.
                if (!ctx.BulwarkActivated && (CombatPatches.RealShieldResistHits > 0 || elapsed >= 120))
                {
                    ctx.BulwarkActivated = true;
                    if (CombatKeyRuntime.TryActivateSkill("CK-survival-15-0").Activated) ctx.SkillsActivated++;
                    if (CombatKeyRuntime.TryActivateSkill("CK-mobility-4-0").Activated) ctx.SkillsActivated++;
                    Logger.LogInfo("[Atelier-Icarus] [RealDarkFogCombatTest] progress elapsedTicks=" + elapsed + ";realShieldHits=" + CombatPatches.RealShieldResistHits + ";realTakeDamageHits=" + CombatPatches.RealTakeDamageHits + ";skillsActivated=" + ctx.SkillsActivated);
                }
                if (elapsed < 300) return;
                BuildRealDarkFogKillTargets(ctx);
                if (ctx.KillIds.Count < 2)
                {
                    RealDarkFogCombatSelfTestFinish(false, "not_enough_live_enemies_at_base");
                    return;
                }
                _realDarkFogCombatPhase = 2; ctx.KillIndex = 0; ctx.NextKillTick = tick;
                return;
            }
            if (_realDarkFogCombatPhase == 2)
            {
                if (tick < ctx.NextKillTick) return;
                if (ctx.KillIndex < ctx.KillIds.Count)
                {
                    int enemyId = ctx.KillIds[ctx.KillIndex];
                    DamageRealDarkFogEnemy(ctx.Factory, enemyId);
                    ctx.KillIndex++;
                    ctx.NextKillTick = tick + 3;
                    Logger.LogInfo("[Atelier-Icarus] [RealDarkFogCombatTest] kill-applied targetId=" + enemyId + ";index=" + ctx.KillIndex + "/" + ctx.KillIds.Count + ";tick=" + tick);
                    return;
                }
                _realDarkFogCombatPhase = 3; _realDarkFogCombatPhaseTick = tick;
                return;
            }
            if (_realDarkFogCombatPhase == 3)
            {
                if (tick - _realDarkFogCombatPhaseTick < 40) return;
                RealDarkFogCombatSelfTestFinish(false, null);
            }
        }

        private void RealDarkFogCombatSelfTestAbort()
        {
            RealDarkFogCombatTestCtx ctx = _realDarkFogCombatCtx;
            _realDarkFogCombatTestDone = true;
            _realDarkFogCombatPhase = 4;
            bool restoredOk = RestoreRealDarkFogCombatState(ctx);
            _realDarkFogCombatCtx = null;
            Logger.LogInfo("[Atelier-Icarus] [RealDarkFogCombatTest] FAIL exception;restoredOk=" + restoredOk);
        }

        private bool RealDarkFogCombatTestBegin()
        {
            PlanetFactory factory; int baseId; int baseEnemyId;
            if (!TryFindLiveDarkFogBase(out factory, out baseId, out baseEnemyId))
            {
                _realDarkFogCombatTestDone = true; _realDarkFogCombatPhase = 4;
                Logger.LogInfo("[Atelier-Icarus] [RealDarkFogCombatTest] FAIL NO_LIVE_DARK_FOG_BASES");
                return false;
            }
            Player player = GameMain.mainPlayer;
            Mecha mecha = player.mecha;
            GameHistoryData history = GameMain.history;
            PluginSaveState state = AtelierIcarusPlugin.RuntimeTalentState;
            StorageComponent pkg = player.package;
            var ctx = new RealDarkFogCombatTestCtx();
            ctx.Factory = factory; ctx.BaseId = baseId; ctx.BaseEnemyId = baseEnemyId;
            ctx.EnemyCountAtBase = CountRealDarkFogBaseEnemies(factory, baseId, baseEnemyId);
            ctx.PlanetName = factory.planet == null || string.IsNullOrEmpty(factory.planet.name) ? "unknown" : factory.planet.name;
            ctx.OrigPos = player.position;
            ctx.OrigRot = player.transform.rotation;
            ctx.OrigURot = player.uRotation;
            ctx.OrigHp = mecha.hp; ctx.OrigShield = mecha.energyShieldEnergy; ctx.OrigCoreEnergy = mecha.coreEnergy;
            ctx.Loadout = state.loadout == null ? new string[5] : (string[])state.loadout.Clone();
            ctx.GearBonuses = state.gearBonuses == null ? new Dictionary<string, int>(StringComparer.Ordinal) : new Dictionary<string, int>(state.gearBonuses, StringComparer.Ordinal);
            ctx.Package = SnapshotPackageItemCounts(pkg);
            ctx.OrigXp = state.talentExperience; ctx.OrigLevel = state.talentItemLevel;
            ctx.OrigWheel = state.bossCoreWheelIndex; ctx.OrigAccepted = state.acceptedLootEvents;
            ctx.OrigRecent = state.recentLootEventIds == null ? new List<string>() : new List<string>(state.recentLootEventIds);
            ctx.OrigPending = state.pendingLootItems == null ? new List<PendingLootItem>() : new List<PendingLootItem>(state.pendingLootItems);
            ctx.OrigMilestoneKeys = state.completedMilestoneKeys == null ? new List<string>() : new List<string>(state.completedMilestoneKeys);
            ctx.OrigMilestoneGranted = state.milestonePointsGranted; ctx.OrigTalentPoints = state.talentPoints; ctx.OrigTalentPending = state.talentPointItemsPending;
            ctx.StateFields = typeof(CombatKeyRuntimeState).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
            ctx.StateValues = new object[ctx.StateFields.Length];
            for (int i = 0; i < ctx.StateFields.Length; i++) ctx.StateValues[i] = ctx.StateFields[i].GetValue(CombatKeyRuntime.State);

            string[] skillNodes = { "CK-fire-4-0", "CK-fire-12-1", "CK-survival-4-0", "CK-survival-15-0", "CK-survival-12-0", "CK-survival-15-2", "CK-mobility-4-0" };
            foreach (string node in skillNodes)
            {
                var spec = AtelierTalentTechRegistration.Specs.First(x => x.NodeId == node);
                TechState original; bool had = history.techStates.TryGetValue(spec.PreferredId, out original);
                ctx.TechExisted[spec.PreferredId] = had;
                if (had) ctx.TechOriginals[spec.PreferredId] = original;
            }

            _realDarkFogCombatCtx = ctx;
            CombatPatches.ResetTelemetry();
            DarkFogLootBridge.ResetTelemetry();
            TalentExperienceRuntime.ClearKillFacts();
            ctx.SkillsActivated = 0; ctx.BulwarkActivated = false;

            foreach (string node in skillNodes)
            {
                var spec = AtelierTalentTechRegistration.Specs.First(x => x.NodeId == node);
                TechState modified;
                if (!history.techStates.TryGetValue(spec.PreferredId, out modified)) modified = default(TechState);
                modified.maxLevel = Math.Max(1, spec.MaxLevel);
                modified.curLevel = modified.maxLevel;
                modified.unlocked = true;
                history.techStates[spec.PreferredId] = modified;
            }
            AtelierNativeTalentSnapshot.Refresh(history);

            if (state.loadout == null || state.loadout.Length != 5) state.loadout = new string[5];
            for (int i = 0; i < 5; i++) state.loadout[i] = null;
            for (int slot = 0; slot < 5; slot++)
            {
                GearVariant best = null;
                for (int i = 0; i < GearCatalog.Variants.Count; i++)
                {
                    GearVariant v = GearCatalog.Variants[i];
                    if ((int)v.Slot != slot || v.Mark < 2) continue;
                    if (best == null || v.Mark > best.Mark) best = v;
                }
                if (best == null)
                {
                    for (int i = 0; i < GearCatalog.Variants.Count; i++)
                    {
                        GearVariant v = GearCatalog.Variants[i];
                        if ((int)v.Slot != slot) continue;
                        if (best == null || v.Mark > best.Mark) best = v;
                    }
                }
                if (best != null) Host.EquipGear(best.StableKey);
            }
            if (Host != null) Host.SyncGearBonuses();
            AtelierNativeTalentSnapshot.Refresh(history);
            MechaStatBridge.ApplyCurrent(mecha);

            if (baseEnemyId <= 0 || baseEnemyId >= factory.enemyPool.Length) throw new InvalidOperationException("Dark Fog base core enemy index invalid");
            EnemyData core = factory.enemyPool[baseEnemyId];
            if (core.id != baseEnemyId) throw new InvalidOperationException("Dark Fog base core enemy disappeared");
            Vector3 center = new Vector3((float)core.pos.x, (float)core.pos.y, (float)core.pos.z);
            Vector3 up = center.normalized;
            Vector3 tangent = Vector3.ProjectOnPlane(player.position - center, up);
            if (tangent.sqrMagnitude < 1f) tangent = Vector3.Cross(up, Vector3.right);
            tangent.Normalize();
            Vector3 testPos = center + tangent * 45f + up * 2f;
            player.position = testPos;
            Quaternion facing = Quaternion.LookRotation(center - testPos, up);
            player.transform.rotation = facing;
            player.uRotation = facing;

            CombatKeyRuntime.Reset();
            if (CombatKeyRuntime.TryActivateSkill("CK-fire-4-0").Activated) ctx.SkillsActivated++;
            if (CombatKeyRuntime.TryActivateSkill("CK-mobility-4-0").Activated) ctx.SkillsActivated++;

            _realDarkFogCombatPhase = 1; _realDarkFogCombatPhaseTick = GameMain.gameTick;
            Logger.LogInfo("[Atelier-Icarus] [RealDarkFogCombatTest] SETUP basePlanet=" + ctx.PlanetName + ";baseId=" + baseId + ";enemyCountAtBase=" + ctx.EnemyCountAtBase + ";skillsActivated=" + ctx.SkillsActivated + ";loadout=" + string.Join(",", state.loadout.Select(x => x ?? "empty")));
            return true;
        }

        private void RealDarkFogCombatSelfTestFinish(bool forceFail, string failDetail)
        {
            RealDarkFogCombatTestCtx ctx = _realDarkFogCombatCtx;
            PluginSaveState state = AtelierIcarusPlugin.RuntimeTalentState;
            long shieldHits = CombatPatches.RealShieldResistHits;
            long absorbed = CombatPatches.RealShieldAbsorbedTotal;
            long takeHits = CombatPatches.RealTakeDamageHits;
            long reduced = CombatPatches.RealDamageReducedTotal;
            long virtualAmmo = CombatPatches.RealVirtualAmmoSuppressed;
            long kills = DarkFogLootBridge.RealKillsProcessed;
            long normalKills = DarkFogLootBridge.RealNormalKills;
            long eliteKills = DarkFogLootBridge.RealEliteKills;
            long bossKills = DarkFogLootBridge.RealBossKills;
            long delivered = DarkFogLootBridge.RealItemsDelivered;
            int xpDelta = state == null || ctx == null ? 0 : state.talentExperience - ctx.OrigXp;
            int levelDelta = state == null || ctx == null ? 0 : state.talentItemLevel - ctx.OrigLevel;
            int skills = ctx == null ? 0 : ctx.SkillsActivated;
            string basePlanet = ctx == null ? "none" : ctx.PlanetName;
            int baseId = ctx == null ? 0 : ctx.BaseId;
            int enemyCount = ctx == null ? 0 : ctx.EnemyCountAtBase;

            bool pass = !forceFail && ctx != null && shieldHits > 0 && kills >= 2 && skills >= 4 && (xpDelta > 0 || levelDelta > 0) && delivered > 0;
            bool restoredOk = RestoreRealDarkFogCombatState(ctx);
            _realDarkFogCombatTestDone = true; _realDarkFogCombatPhase = 4; _realDarkFogCombatCtx = null;
            Logger.LogInfo("[Atelier-Icarus] [RealDarkFogCombatTest] " + ((pass && restoredOk) ? "PASS" : "FAIL")
                + " realShieldHits=" + shieldHits + ";realAbsorbed=" + absorbed + ";realTakeDamageHits=" + takeHits
                + ";realDamageReduced=" + reduced + ";realVirtualAmmo=" + virtualAmmo
                + ";realKills=" + kills + ";normalKills=" + normalKills + ";eliteKills=" + eliteKills + ";bossKills=" + bossKills
                + ";xpDelta=" + xpDelta + ";lootDelivered=" + delivered + ";skillsActivated=" + skills
                + ";basePlanet=" + basePlanet + ";baseId=" + baseId + ";enemyCountAtBase=" + enemyCount
                + (restoredOk ? "" : ";restoredOk=False")
                + (string.IsNullOrEmpty(failDetail) ? "" : ";detail=" + failDetail));
        }

        private bool RestoreRealDarkFogCombatState(RealDarkFogCombatTestCtx ctx)
        {
            if (ctx == null) return false;
            bool ok = false;
            try
            {
                GameHistoryData history = GameMain.history;
                PluginSaveState state = AtelierIcarusPlugin.RuntimeTalentState;
                Player player = GameMain.mainPlayer;
                Mecha mecha = player == null ? null : player.mecha;
                StorageComponent pkg = player == null ? null : player.package;
                if (history != null)
                {
                    foreach (var kv in ctx.TechOriginals) history.techStates[kv.Key] = kv.Value;
                    foreach (var kv in ctx.TechExisted) if (!kv.Value) history.techStates.Remove(kv.Key);
                    AtelierNativeTalentSnapshot.Refresh(history);
                }
                if (state != null)
                {
                    state.talentExperience = ctx.OrigXp;
                    state.talentItemLevel = ctx.OrigLevel;
                    state.bossCoreWheelIndex = ctx.OrigWheel;
                    state.acceptedLootEvents = ctx.OrigAccepted;
                    state.recentLootEventIds = ctx.OrigRecent;
                    state.pendingLootItems = ctx.OrigPending;
                    state.completedMilestoneKeys = ctx.OrigMilestoneKeys;
                    state.milestonePointsGranted = ctx.OrigMilestoneGranted;
                    state.talentPoints = ctx.OrigTalentPoints;
                    state.talentPointItemsPending = ctx.OrigTalentPending;
                    state.loadout = ctx.Loadout;
                    state.gearBonuses = ctx.GearBonuses;
                    if (Host != null) { Host.SyncLootRuntime(); Host.SyncGearBonuses(); }
                }
                if (player != null)
                {
                    player.position = ctx.OrigPos;
                    player.transform.rotation = ctx.OrigRot;
                    player.uRotation = ctx.OrigURot;
                }
                if (mecha != null)
                {
                    mecha.hp = ctx.OrigHp;
                    mecha.energyShieldEnergy = ctx.OrigShield;
                    mecha.coreEnergy = ctx.OrigCoreEnergy;
                }
                CombatKeyRuntime.Reset();
                for (int i = 0; i < ctx.StateFields.Length; i++) ctx.StateFields[i].SetValue(CombatKeyRuntime.State, ctx.StateValues[i]);
                if (history != null) AtelierNativeTalentSnapshot.Refresh(history);
                if (mecha != null) MechaStatBridge.ApplyCurrent(mecha);
                TalentExperienceRuntime.ClearKillFacts();
                ok = pkg != null && RestorePackageItemCounts(pkg, ctx.Package);
            }
            catch (Exception ex)
            {
                ok = false;
                Logger.LogError("[Atelier-Icarus] [RealDarkFogCombatTest] RESTORE-EXCEPTION " + ex);
            }
            return ok;
        }

        private static bool TryFindLiveDarkFogBase(out PlanetFactory factory, out int baseId, out int baseEnemyId)
        {
            factory = null; baseId = 0; baseEnemyId = 0;
            int bestCount = -1;
            PlanetFactory localFactory = GameMain.localPlanet == null ? null : GameMain.localPlanet.factory;
            ScanRealDarkFogBases(localFactory, ref factory, ref baseId, ref baseEnemyId, ref bestCount);
            GameData data = GameMain.data;
            if (data != null && data.factories != null)
            {
                int count = Math.Min(data.factoryCount, data.factories.Length);
                for (int i = 0; i < count; i++)
                {
                    PlanetFactory f = data.factories[i];
                    if (f == null || ReferenceEquals(f, localFactory)) continue;
                    ScanRealDarkFogBases(f, ref factory, ref baseId, ref baseEnemyId, ref bestCount);
                }
            }
            return baseEnemyId > 0;
        }

        private static void ScanRealDarkFogBases(PlanetFactory f, ref PlanetFactory bestFactory, ref int bestBaseId, ref int bestEnemyId, ref int bestCount)
        {
            if (f == null || f.enemySystem == null || f.enemyPool == null) return;
            var bases = f.enemySystem.bases;
            if (bases == null) return;
            int cursor = bases.cursor;
            DFGBaseComponent[] buffer = bases.buffer;
            if (buffer == null) return;
            int limit = Math.Min(cursor, buffer.Length);
            for (int i = 1; i < limit; i++)
            {
                DFGBaseComponent b = buffer[i];
                if (b == null || b.id != i || b.enemyId <= 0) continue;
                if (b.enemyId >= f.enemyPool.Length) continue;
                EnemyData core = f.enemyPool[b.enemyId];
                if (core.id != b.enemyId || core.isInvincible) continue;
                int enemies = CountRealDarkFogBaseEnemies(f, i, b.enemyId);
                if (enemies > bestCount)
                {
                    bestCount = enemies; bestFactory = f; bestBaseId = i; bestEnemyId = b.enemyId;
                }
            }
        }

        private static int CountRealDarkFogBaseEnemies(PlanetFactory f, int baseId, int baseEnemyId)
        {
            int count = 0;
            if (f == null || f.enemyPool == null) return 0;
            int limit = Math.Min(f.enemyCursor, f.enemyPool.Length);
            for (int i = 1; i < limit; i++)
            {
                EnemyData e = f.enemyPool[i];
                if (e.id != i) continue;
                if (e.id == baseEnemyId || e.owner == baseId || e.dfGBaseId == baseId) count++;
            }
            return count;
        }

        private static void BuildRealDarkFogKillTargets(RealDarkFogCombatTestCtx ctx)
        {
            ctx.KillIds.Clear();
            PlanetFactory f = ctx.Factory;
            if (f == null || f.enemyPool == null) return;
            var normals = new List<int>(); var elites = new List<int>(); var bosses = new List<int>(); var others = new List<int>();
            int limit = Math.Min(f.enemyCursor, f.enemyPool.Length);
            for (int i = 1; i < limit; i++)
            {
                EnemyData e = f.enemyPool[i];
                if (e.id != i) continue;
                bool inBase = e.id == ctx.BaseEnemyId || e.owner == ctx.BaseId || e.dfGBaseId == ctx.BaseId;
                if (!inBase || e.isInvincible) continue;
                if (i == ctx.BaseEnemyId) bosses.Add(i);
                else if (e.protoId == 8130) elites.Add(i);
                else if (e.protoId == 8128 || e.protoId == 8129 || e.dynamic) normals.Add(i);
                else others.Add(i);
            }
            if (normals.Count > 0) ctx.KillIds.Add(normals[0]);
            if (elites.Count > 0 && !ctx.KillIds.Contains(elites[0])) ctx.KillIds.Add(elites[0]);
            else if (bosses.Count > 0 && !ctx.KillIds.Contains(bosses[0])) ctx.KillIds.Add(bosses[0]);
            for (int i = 0; i < normals.Count && ctx.KillIds.Count < 2; i++) if (!ctx.KillIds.Contains(normals[i])) ctx.KillIds.Add(normals[i]);
            for (int i = 0; i < elites.Count && ctx.KillIds.Count < 2; i++) if (!ctx.KillIds.Contains(elites[i])) ctx.KillIds.Add(elites[i]);
            for (int i = 0; i < others.Count && ctx.KillIds.Count < 2; i++) if (!ctx.KillIds.Contains(others[i])) ctx.KillIds.Add(others[i]);
            for (int i = 0; i < bosses.Count && ctx.KillIds.Count < 2; i++) if (!ctx.KillIds.Contains(bosses[i])) ctx.KillIds.Add(bosses[i]);
        }

        private static void DamageRealDarkFogEnemy(PlanetFactory f, int enemyId)
        {
            if (f == null || f.skillSystem == null || f.enemyPool == null) return;
            if (enemyId <= 0 || enemyId >= f.enemyPool.Length || f.enemyPool[enemyId].id != enemyId) return;
            SkillTarget target = default(SkillTarget);
            target.type = ETargetType.Enemy; target.id = enemyId; target.astroId = f.planetId;
            SkillTarget caster = default(SkillTarget);
            caster.type = ETargetType.Player; caster.id = 1; caster.astroId = f.planetId;
            f.skillSystem.DamageObject(1000000000, 1, ref target, ref caster);
        }

        private void LootBackendSelfTestUpdate()
        {
            _lootTestDone = true; PluginSaveState s = AtelierIcarusPlugin.RuntimeTalentState; var pkg = GameMain.mainPlayer.package;
            int origWheel = s.bossCoreWheelIndex, origAccepted = s.acceptedLootEvents; var origRecent = s.recentLootEventIds == null ? new List<string>() : new List<string>(s.recentLootEventIds);
            var ids = new List<int>(); ids.Add(CalibrationRuntimeConfig.BossEssenceId); ids.Add(CalibrationRuntimeConfig.DataIds[CalibrationTier.Legend]); ids.Add(CalibrationRuntimeConfig.DataIds[CalibrationTier.T3]); ids.Add(CalibrationRuntimeConfig.DataIds[CalibrationTier.T2]);
            foreach (var b in DarkFogCatalog.BossCarriers) { int rid; if (AtelierRuntimeItemMap.TryGet(b.ItemId, out rid)) ids.Add(rid); }
            int eliteId; if (AtelierRuntimeItemMap.TryGet(DarkFogCatalog.EliteForTier(3).ItemId, out eliteId)) ids.Add(eliteId);
            var originalCounts = ids.Distinct().ToDictionary(id => id, id => pkg.GetItemCount(id));
            try
            {
                s.bossCoreWheelIndex = 0; s.acceptedLootEvents = 0; s.recentLootEventIds = new List<string>(); Host.SyncLootRuntime();
                string boss1 = Host.GrantLootEvent("Boss|selftest-boss-1"); bool boss1Ok = pkg.GetItemCount(CalibrationRuntimeConfig.BossEssenceId) == originalCounts[CalibrationRuntimeConfig.BossEssenceId] + 1 && pkg.GetItemCount(CalibrationRuntimeConfig.DataIds[CalibrationTier.Legend]) == originalCounts[CalibrationRuntimeConfig.DataIds[CalibrationTier.Legend]] + 1 && s.acceptedLootEvents == 1 && s.bossCoreWheelIndex == 1 && s.recentLootEventIds.Contains("selftest-boss-1");
                string dup = Host.GrantLootEvent("Boss|selftest-boss-1"); bool dupOk = dup.Contains("duplicate=True") && s.acceptedLootEvents == 1 && pkg.GetItemCount(CalibrationRuntimeConfig.BossEssenceId) == originalCounts[CalibrationRuntimeConfig.BossEssenceId] + 1;
                string boss2 = Host.GrantLootEvent("Boss|selftest-boss-2"); bool boss2Ok = boss2.Contains("wheelUsed=1") && s.bossCoreWheelIndex == 2 && s.acceptedLootEvents == 2;
                string elite = Host.GrantLootEvent("Elite:3|selftest-elite-1"); bool eliteOk = pkg.GetItemCount(CalibrationRuntimeConfig.DataIds[CalibrationTier.T3]) == originalCounts[CalibrationRuntimeConfig.DataIds[CalibrationTier.T3]] + 1 && s.acceptedLootEvents == 3 && elite.Contains(DarkFogCatalog.EliteForTier(3).ItemId);
                string normalNo = Host.GrantLootEvent("Normal:2|selftest-normal-nodrop"); bool normalNoOk = normalNo.Contains("delivered=;") && pkg.GetItemCount(CalibrationRuntimeConfig.DataIds[CalibrationTier.T2]) == originalCounts[CalibrationRuntimeConfig.DataIds[CalibrationTier.T2]] && s.acceptedLootEvents == 4;
                string normalDrop = Host.GrantLootEvent("Normal:2:drop|selftest-normal-drop"); bool normalDropOk = pkg.GetItemCount(CalibrationRuntimeConfig.DataIds[CalibrationTier.T2]) == originalCounts[CalibrationRuntimeConfig.DataIds[CalibrationTier.T2]] + 1 && s.acceptedLootEvents == 5;
                var imported = new PluginSaveState(); bool importedOk;
                using (var ms = new System.IO.MemoryStream())
                {
                    PluginStateCodec.Export(new System.IO.BinaryWriter(ms, System.Text.Encoding.UTF8, true), s); ms.Position = 0;
                    importedOk = PluginStateCodec.Import(new System.IO.BinaryReader(ms), imported);
                }
                bool lootCodecOk = importedOk && imported.bossCoreWheelIndex == 2 && imported.acceptedLootEvents == 5 && imported.recentLootEventIds.Count == 5 && imported.recentLootEventIds.Contains("selftest-boss-1") && imported.recentLootEventIds.Contains("selftest-normal-drop");
                var restoredHost = new EngineHost(imported); int essenceBeforeDup = pkg.GetItemCount(CalibrationRuntimeConfig.BossEssenceId);
                string restoredDup = restoredHost.GrantLootEvent("Boss|selftest-boss-1");
                bool restoredDedupeOk = restoredDup.Contains("duplicate=True;delivered=0") && pkg.GetItemCount(CalibrationRuntimeConfig.BossEssenceId) == essenceBeforeDup && imported.acceptedLootEvents == 5 && imported.bossCoreWheelIndex == 2;
                bool pass = boss1Ok && dupOk && boss2Ok && eliteOk && normalNoOk && normalDropOk && lootCodecOk && restoredDedupeOk;
                Logger.LogInfo("[Atelier-Icarus] [LootBackendTest] " + (pass ? "PASS" : "FAIL") + " boss1Ok=" + boss1Ok + " [" + boss1 + "] duplicateNoReGrant=" + dupOk + " [" + dup + "] boss2Wheel1=" + boss2Ok + " eliteOk=" + eliteOk + " normalNoDropNoGrant=" + normalNoOk + " normalDropOk=" + normalDropOk + " accepted=" + s.acceptedLootEvents + " wheel=" + s.bossCoreWheelIndex + " recent=" + s.recentLootEventIds.Count + " codecLootFieldsOk=" + lootCodecOk + " restoredHostDuplicateRejected=" + restoredDedupeOk + " [" + restoredDup + "]");
            }
            finally
            {
                foreach (var kv in originalCounts) { int inc; while (pkg.GetItemCount(kv.Key) > kv.Value) pkg.TakeItem(kv.Key, 1, out inc); }
                s.bossCoreWheelIndex = origWheel; s.acceptedLootEvents = origAccepted; s.recentLootEventIds = origRecent; Host.SyncLootRuntime();
                Logger.LogInfo("[Atelier-Icarus] [LootBackendTest] RESTORED wheel=" + s.bossCoreWheelIndex + " accepted=" + s.acceptedLootEvents + " recent=" + s.recentLootEventIds.Count + " originalInventoryCountsRestored=true");
            }
        }
        private void LootPersistSeedUpdate()
        {
            _lootPersistSeedDone = true; PluginSaveState s = AtelierIcarusPlugin.RuntimeTalentState; s.bossCoreWheelIndex = 0; s.acceptedLootEvents = 0; s.recentLootEventIds = new List<string>(); Host.SyncLootRuntime();
            string r = Host.GrantLootEvent("Boss|persist-loot-1");
            Logger.LogInfo("[Atelier-Icarus] [LootPersist] SEED-READY result=[" + r + "] stateWheel=" + s.bossCoreWheelIndex + " accepted=" + s.acceptedLootEvents + " recent=" + s.recentLootEventIds.Count + " invoking explicit GameSave.SaveCurrentGame(LastExit)");
            bool saved = GameSave.SaveCurrentGame(GameSave.LastExit);
            Logger.LogInfo("[Atelier-Icarus] [LootPersist] SEED-SAVE result=" + saved + " save=" + GameSave.LastExit);
            if (saved) UnityEngine.Application.Quit();
        }
        private void CleanupLiveTestEntity(PlanetFactory factory)
        {
            try { factory.RemoveEntityWithComponents(_liveTestEntityId, false); Logger.LogInfo("[Atelier-Icarus] [LiveSelfTest] cleanup removed temporary station entity=" + _liveTestEntityId); }
            catch (Exception ex) { Logger.LogWarning("[Atelier-Icarus] [LiveSelfTest] cleanup failed: " + ex.Message); }
            _liveTestEntityId = 0; _liveTestFinished = true;
        }
        private static string LifecycleDiagnostics()
        {
            try
            {
                var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
                Type runtime = typeof(ModContext).Assembly.GetType("DSPCore.EntityLifecycleRuntime");
                string counts = "rtype-null";
                if (runtime != null)
                {
                    counts = "activeUpdate=" + (runtime.GetField("activeUpdateCount", flags)?.GetValue(null) ?? "?") + " total=" + (runtime.GetField("totalComponentCount", flags)?.GetValue(null) ?? "?") + " pending=" + (runtime.GetField("hasPending", flags)?.GetValue(null) ?? "?");
                    var gf = runtime.GetMethod("GetHookFlags", flags);
                    if (gf != null)
                    {
                        object hf = gf.Invoke(null, new object[] { typeof(CalibrationStationComponent) });
                        counts += " hookFlags=" + (hf == null ? "null" : hf.GetType().GetProperty("HasUpdate")?.GetValue(hf) + "/" + hf.GetType().GetProperty("HasPowerUpdate")?.GetValue(hf) + "/" + hf.GetType().GetProperty("HasPostUpdate")?.GetValue(hf));
                    }
                }
                var mi = typeof(CalibrationStationComponent).GetMethod("Update", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public, null, new[] { typeof(long), typeof(bool) }, null);
                string declared = mi == null ? "method-null" : mi.DeclaringType.FullName;
                string patches = "harmony-unknown";
                try
                {
                    var gm = typeof(FactorySystem).GetMethod("GameTick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic, null, new[] { typeof(long), typeof(bool) }, null);
                    var hy = Type.GetType("HarmonyLib.Harmony, 0Harmony"); if (hy == null) hy = Type.GetType("HarmonyLib.Harmony, HarmonyLib");
                    var pi = hy?.GetMethod("GetPatchInfo", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);
                    object p = pi?.Invoke(null, new object[] { gm });
                    var posts = p?.GetType().GetProperty("Postfixes")?.GetValue(p) as System.Collections.IEnumerable;
                    string owners = "";
                    if (posts != null) foreach (object o in posts) { var owner = o.GetType().GetField("owner")?.GetValue(o) ?? o.GetType().GetProperty("owner")?.GetValue(o); owners += owner + ","; }
                    patches = "gameTickResolved=" + (gm != null) + " postfixes=" + (owners.Length == 0 ? "none" : owners);
                }
                catch (Exception pe) { patches = "harmony-probe-err:" + pe.GetType().Name; }
                return counts + " override=" + declared + " " + patches;
            }
            catch (Exception ex) { return "probe-error:" + ex.GetType().Name + ":" + ex.Message; }
        }

        private void Awake()
        {
            Instance = this;
            RuntimeLog = Logger;
            ResetCombatRuntime("awake");
            try
            {
                _liveCalibrationSelfTest = Config.Bind("Debug", "CalibrationStationLiveSelfTest", false, "Developer only: spawn a temporary calibration station in the current test save, feed it once, verify output, then remove it.").Value;
                _persistSeed = Config.Bind("Debug", "CalibrationStationPersistSeed", false, "Developer only: seed a persistent station mid-job and gracefully quit so the real game save/DSPCore component payload can be tested.").Value;
                _persistVerify = Config.Bind("Debug", "CalibrationStationPersistVerify", false, "Developer only: after relaunch, log restored mid-job component fields, resume naturally, verify output, then remove the test station.").Value;
            _workshopPersistSeed = Config.Bind("Debug", "WorkshopPersistSeed", false, "Developer only: spawn a real workshop entity with seeded inventory, explicit auto scheme, TW04 progress 5 and cycle progress 3, then gracefully quit so the real game save/dspcore persists it.").Value;
            _workshopPersistVerify = Config.Bind("Debug", "WorkshopPersistVerify", false, "Developer only: after relaunch, load _lastexit_ from disk, verify restored workshop component fields, temporarily enable native TWK01/TW04 to resume one auto completion, then restore and clean up.").Value;                _legendSelfTest = Config.Bind("Debug", "CalibrationStationLegendSelfTest", false, "Developer only: verify Legendary data requires a boss equipment essence, then consumes module+data+essence and completes in 360 natural ticks.").Value;
                _matrixSelfTest = Config.Bind("Debug", "CalibrationStationTierMatrixSelfTest", false, "Developer only: run T1..T5 sequential jobs on one real station and verify each duration, deduction, RNG advance and output.").Value;
                _fullOutputSelfTest = Config.Bind("Debug", "CalibrationStationFullOutputSelfTest", false, "Developer only: fill all real storage slots, verify completed job holds progress and inputs without consuming, free one slot, then verify single-tick release/output.").Value;
                _talentBackendSelfTest = Config.Bind("Debug", "TalentBackendSelfTest", false, "Developer only: exercise allocate/unlock Interop backend in memory and against the real player package, then restore state and inventory.").Value;
                _talentLevelSelfTest = Config.Bind("Debug", "TalentLevelEventSelfTest", false, "Developer only: exercise idempotent level-event point awards in memory, then restore state.").Value;
                _talentMilestoneSelfTest = Config.Bind("Debug", "TalentMilestoneEventSelfTest", false, "Developer only: exercise cumulative milestone point awards/cap/combined 79 total in memory, then restore state.").Value;
                _equipmentSelfTest = Config.Bind("Debug", "EquipmentBackendSelfTest", false, "Developer only: exercise five-slot equip/replace/unequip, capped bonuses and AIC2 codec roundtrip in memory, then restore loadout.").Value;
                _equipmentPersistSeed = Config.Bind("Debug", "EquipmentPersistSeed", false, "Developer only: seed five equipped variants + one allocated node in memory and gracefully quit to test real disk persistence.").Value;
                _equipmentPersistVerify = Config.Bind("Debug", "EquipmentPersistVerify", false, "Developer only with PersistVerify: log real restored loadout/gear bonuses/effective rank then clear test equipment state.").Value;
                _combatTalentSelfTest = Config.Bind("Debug", "CombatTalentBackendSelfTest", false, "Developer only: exercise combat normal allocation, missing-voucher rejection, real voucher unlock, reset and restore.").Value;
                _combatKeySelfTest = Config.Bind("Debug", "CombatKeySelfTest", false, "Developer only: live Mecha self-test for shield absorption/prism/emergency break and low-HP DR/lethal prevention, restoring all state.").Value;
                _enableSkillHotkeys = Config.Bind("Combat", "EnableSkillHotkeys", true, "Enable Alt+1..Alt+4 active combat skill hotkeys: 1 极限射频 (CK-fire-4-0), 2 矢量推进超频 (CK-mobility-4-0), 3 日冕裁决 (CK-fire-15-0), 4 不灭星穹 (CK-survival-15-0).").Value;
                _darkFogCombatLiveSelfTest = Config.Bind("Debug", "DarkFogCombatLiveSelfTest", false, "Developer only: live end-to-end active-skill, Dark Fog loot and milestone self-test, restoring all state and inventory.").Value;
                _realDarkFogCombatSelfTest = Config.Bind("Debug", "RealDarkFogCombatSelfTest", false, "Developer only: fight a live Dark Fog ground base with real skills/gear, real damage, real kills, real XP and real loot; restores all player/save state and exits without saving.").Value;
                _talentTechSpikeSeed = Config.Bind("Debug", "TalentTechSpikeSeed", false, "Developer only: insert one real talent.point item into player inventory for native MechaLab manual-research spike; does not modify TechState.").Value;
                _talentTechSpikeGrantCount = Config.Bind("Debug", "TalentTechSpikeGrantCount", 1, "Developer test-only count of talent.point items inserted by TalentTechSpikeSeed.").Value;
        _talentItemLevelSelfTest = Config.Bind("Debug", "TalentItemLevelSelfTest", false, "Developer only: exercise real inventory item grants for level1->5->100, idempotence/pending accounting, then remove test items and restore ledger.").Value;
        _talentXpSelfTest = Config.Bind("Debug", "TalentExperienceSelfTest", false, "Developer only: exercise XP curve/level-up real item grants from 0->100->235 and restore; no save migration.").Value;
                _talentPendingSelfTest = Config.Bind("Debug", "TalentItemPendingSelfTest", false, "Developer only: fill real package with steel, verify level item grants stay pending with no loss, free space and verify pending delivery, then clean up ledger/inventory.").Value;
                _talentPendingAutoSelfTest = Config.Bind("Debug", "TalentPendingAutoSelfTest", false, "Developer only: full-package pending state then free slots and wait for production Update retry, without manual Retry call; verifies and restores.").Value;
                _talentPendingPersistSeed = Config.Bind("Debug", "TalentPendingPersistSeed", false, "Developer only: leave AIC2 pending=6/itemLevel5 with real inventory full-rejected grant, clean temp steel/size, then await graceful quit for disk reload test.").Value;
                _talentPendingPersistVerify = Config.Bind("Debug", "TalentPendingPersistVerify", false, "Developer only with PersistVerify: verify disk-restored pending=6 then add temp slots and wait auto retry, verify, cleanup.").Value;
                _oldTechUiDiagnostic = Config.Bind("Debug", "OldTechUiDiagnostic", false, "Developer only: log native UITechTree active/page/tab state while old-tech hiding is verified; does not change UI.").Value;
                _oldTechUiInvokeTab1 = Config.Bind("Debug", "OldTechUiInvokeTab1", false, "Developer only: invoke the original native UITechTree tabButton1.onClick once when the window is active, to isolate input automation from UI logic.").Value;
                _oldTechUiForcePage = Config.Bind("Debug", "OldTechUiForcePage", false, "Developer only: set native UITechTree.page=1 once when window active, to verify rendering independently of pointer input.").Value;
                _nativeTalentGateSelfTest = Config.Bind("Debug", "NativeTalentGateSelfTest", false, "Developer only: read-only evaluate native talent rank/branch gates and call native CanEnqueueTech, without changing state/items/queue.").Value;
                _nativeTalentGateDifferentialSelfTest = Config.Bind("Debug", "NativeTalentGateDifferentialSelfTest", false, "Developer only: transient in-memory PreTech removal + gate bypass calls native CanEnqueueTechIgnoreFull to prove true->false->true differential; restores arrays.").Value;
                _nativeTalentResearchSelfTest = Config.Bind("Debug", "NativeTalentResearchSelfTest", false, "Developer only: start real native EnqueueTech for allowed row1 ordinary talent #9001, observe level/inventory consumption, then pause/restore queue, TechState and package.").Value;
                _nativeKeyResearchSelfTest = Config.Bind("Debug", "NativeKeyResearchSelfTest", false, "Developer only: temporary minimum ranks for TWK02, real voucher in package, native EnqueueTech key, observe voucher1/talent0 consumption, then restore all.").Value;
                _nativeTalentEffectBridgeSelfTest = Config.Bind("Debug", "NativeTalentEffectBridgeSelfTest", false, "Developer only: read real native alchemy TechState into Core QualityEngine, vary TW05 0/1/2, verify +2 quality per level, restore state.").Value;
                _qualityCap999SelfTest = Config.Bind("Debug", "QualityCap999TechSelfTest", false, "Developer only: in-memory verify the independent #9219 quality-cap-999 tech registration, snapshot cap 100->999, QualityEngine clamp, XP exclusion and save audit, then restore TechState.").Value;
                _calibrationPrismResearchSelfTest = Config.Bind("Debug", "CalibrationPrismResearchSelfTest", false, "Developer only: verify the prism-research native tech consumes ONE real Rare gear variant via native EnqueueTech/MechaLab, completes natively, unlocks the A-stage calibration prism recipe gate, then restores TechState/queue/inventory.").Value;
                _voucherBRegistrationSelfTest = Config.Bind("Debug", "VoucherBRegistrationSelfTest", false, "Developer only: A-stage migration audit: 0 B-stage voucher recipes, 17/17 tab recipes, 28 voucher items, real workshop craft/withdraw of voucher-a.combat-fire-dawn, crown/prism/TAK02 gates, then restore package/techStates.").Value;
                _workshopCoreSelfTest = Config.Bind("Debug", "WorkshopCoreSelfTest", false, "Developer only: exercise self-managed workshop inventory, deterministic manual synthesis via formal native snapshot talents (TW05/TW03), product merge, transactional failure and AIC2 codec roundtrip, then restore state.").Value;
                _alchemyWorkshopBuildingSelfTest = Config.Bind("Debug", "AlchemyWorkshopBuildingSelfTest", false, "Developer only: spawn the real cloned alchemy-workshop building, verify its component attaches, runs manual synthesis into per-building self-managed inventory, roundtrips component Export/Import, then removes the test entity.").Value;
                _alchemyWorkshopUiSelfTest = Config.Bind("Debug", "AlchemyWorkshopUiSelfTest", false, "Developer only: spawn a workshop entity, seed its component inventory, invoke the inspect handler to open the DSPCore UiWindow, verify summary/list binding and close-on-deselect, then clean up.").Value;
                _alchemyWorkshopUiPreview = Config.Bind("Debug", "AlchemyWorkshopUiPreview", false, "Developer only: keep the seeded workshop window visible for 1800 ticks for a screenshot, then close and remove the preview entity.").Value;
                _enableBuildingVfx = Config.Bind("Visuals", "EnableBuildingVfx", true, "Enable lightweight 3D building animations and VFX for the Atelier calibration cauldron and alchemy workshop (spinning astrolabe/halo rings, rising orbs and sparks, crystal glows). Local planet only with a 180 m draw range; disable to remove all 3D VFX.").Value;
            _workshopAutoSelfTest = Config.Bind("Debug", "WorkshopAutoSelfTest", false, "Developer only: temporarily set native TWK01/TW04 ranks, spawn a workshop, arm an explicit auto scheme (base 5 ticks), verify 2 automatic completions with one TW04 extra output, held-on-insufficient state, scheme Export/Import roundtrip, then restore and clean up.").Value;                _nativeWorkshopPolicyBridgeSelfTest = Config.Bind("Debug", "NativeWorkshopPolicyBridgeSelfTest", false, "Developer only: temporary native ranks TW01..TW05, snapshot to WorkshopTalentPolicy pure outputs (example min percentages), restore; no inventory/workshop mutation.").Value;
            _workshopAutoStressSelfTest = Config.Bind("Debug", "WorkshopAutoStressSelfTest", false, "Developer only: real-component auto stress test: detach power and verify outage holds without ticking; reattach real grid power and verify auto resumes; then use product stack cap 1 to verify TW04 storage-full retention and output_storage_full cycle hold.").Value;
            _multiPlanetStressSelfTest = Config.Bind("Debug", "MultiPlanetStressSelfTest", false, "Developer only: real-component multi-planet stress test: spawn workshops and a calibration station on the local factory and on a second solid planet factory, with temporary wind power, and feed a real sorter chain (storage -> sorter -> calibration station -> sorter -> storage); verify completions on both planets, restore tech and remove all spawned entities.").Value;                _nativeAlchemyAllNodesSelfTest = Config.Bind("Debug", "NativeAlchemySnapshotAllNodesSelfTest", false, "Developer only: temporary all 17 alchemy normal levels and 7 completed keys, verify all 24 AlchemyTalentRanks fields through shared snapshot then restore; no items/workshop.").Value;
                _nativeCombatSnapshotGearSelfTest = Config.Bind("Debug", "NativeCombatSnapshotGearSelfTest", false, "Developer only: temporarily equip real GearCatalog variants into memory loadout and set one combat native base, verify snapshot effective rank, then restore loadout/native state.").Value;
                _nativeCombatModifiersSnapshotSelfTest = Config.Bind("Debug", "NativeCombatModifiersSnapshotSelfTest", false, "Developer only: temporary native levels on 3 common combat nodes, verify nonzero cached CombatModifiers totals, then restore; no Mecha/items.").Value;
                _workshopLedgerPersistenceSelfTest = Config.Bind("Debug", "WorkshopLedgerPersistenceSelfTest", false, "Developer only: in-memory AIC2 codec roundtrip of workshopBatchProgress then WorkshopBatchLedger FromSnapshot, restore dictionary; no disk/building.").Value;
                _workshopLedgerDiskSeed = Config.Bind("Debug", "WorkshopLedgerDiskSeed", false, "Developer only: seed nonempty workshopBatchProgress entries in live state and wait for graceful down/LastExit reload verification.").Value;
                _workshopLedgerDiskVerify = Config.Bind("Debug", "WorkshopLedgerDiskVerify", false, "Developer only with PersistVerify: verify disk-restored workshopBatchProgress, run Ledger from snapshot, clear to baseline.").Value;
                _developLegacyStateRepair = Config.Bind("Debug", "DevelopLegacyStateRepair", false, "Developer-only migration for older development snapshots; never enabled for normal production saves.").Value;
                _prototypeUpgradePanel = Config.Bind("UI", "PrototypeUpgradePanel", false, "Deprecated v0.7 F9 IMGUI test overlay. Disabled by default after v1.2 native talent-tech redesign; not a player progression path.").Value;
                _lootSelfTest = Config.Bind("Debug", "LootBackendSelfTest", false, "Developer only: resolve real kill events, insert grants into player package, verify dedupe/wheel/inventory, then rollback test state and items.").Value;
                _lootPersistSeed = Config.Bind("Debug", "LootPersistSeed", false, "Developer only: deliver one Boss event to real inventory/state and gracefully quit to persist AIC2 loot fields.").Value;
                _lootPersistVerify = Config.Bind("Debug", "LootPersistVerify", false, "Developer only with PersistVerify: verify disk-restored loot inventory/state/dedupe, remove the three test grants, restore empty loot state.").Value;
                _directionSelfTest = Config.Bind("Debug", "CalibrationStationDirectionalSelfTest", false, "Developer only: temporarily unlock TWK02 in memory, select gamma, run the T1..T5 matrix, require every output template=2, then restore talent state.").Value;
                ModContext mod = DspCore.Bind(this);
                Mod = mod;
                mod.SetDisplayName(DisplayName);
                DSPCore.Achievements.SetCompetitiveUploadBlocked(mod, true);
                State = new PluginSaveState();
                PluginSaveState liveState = State;
                RuntimeTalentState = State;
                mod.Save.Register(
                    reader =>
                    {
                        Logger.LogInfo("[Atelier-Icarus] [PluginStateCodec] IMPORT-BEGIN");
                        if (reader == null)
                        {
                            Logger.LogInfo("[Atelier-Icarus] [PluginStateCodec] IMPORT-NULL reset-defaults");
                            PluginStateCodec.Reset(AtelierIcarusPlugin.RuntimeTalentState ?? liveState);
                        }
                        else
                        {
                            try
                            {
                                if (!PluginStateCodec.Import(reader, AtelierIcarusPlugin.RuntimeTalentState ?? liveState))
                                    PluginStateCodec.Reset(AtelierIcarusPlugin.RuntimeTalentState ?? liveState);
                            }
                            catch (InvalidDataException)
                            {
                                PluginStateCodec.Reset(AtelierIcarusPlugin.RuntimeTalentState ?? liveState);
                            }
                        }
                        ResetCombatRuntime("load");
                        IntoOtherSave();
                        Logger.LogInfo("[Atelier-Icarus] [PluginStateCodec] IMPORT-DONE initialized=" + liveState.progressionInitialized + " points=" + liveState.talentPoints + " level=" + liveState.mechaLevel);
                    },
                    writer =>
                    {
                        Logger.LogInfo("[Atelier-Icarus] [PluginStateCodec] EXPORT initialized=" + liveState.progressionInitialized + " points=" + liveState.talentPoints + " level=" + liveState.mechaLevel);
                        var exportState = AtelierIcarusPlugin.RuntimeTalentState ?? liveState;
                        AtelierIcarusPlugin.RuntimeLog?.LogInfo("[StateDiag] EXPORT hash=" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(exportState) + " closureHash=" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(liveState) + " wheel=" + exportState.bossCoreWheelIndex + " accepted=" + exportState.acceptedLootEvents + " recent=" + (exportState.recentLootEventIds == null ? 0 : exportState.recentLootEventIds.Count) + " initialized=" + exportState.progressionInitialized + " points=" + exportState.talentPoints);
                        PluginStateCodec.Export(writer, exportState);
                    },
                    null);
                Host = new EngineHost(State);
                if (_directionSelfTest) _matrixSelfTest = true;
                AtelierContentCatalog.Register(mod);
                AtelierTalentTechRegistration.Register(mod);
                try
                {
                    var talentHarmony = new HarmonyLib.Harmony(PluginGuid);
                    var nativeCan = HarmonyLib.AccessTools.Method(typeof(GameHistoryData), nameof(GameHistoryData.CanEnqueueTech));
                    var nativeCanIgnore = HarmonyLib.AccessTools.Method(typeof(GameHistoryData), nameof(GameHistoryData.CanEnqueueTechIgnoreFull));
                    var capCan = new HarmonyLib.HarmonyMethod(HarmonyLib.AccessTools.Method(typeof(TalentTechCapPatch), "CanEnqueueTechPrefix"));
                    var capIgnore = new HarmonyLib.HarmonyMethod(HarmonyLib.AccessTools.Method(typeof(TalentTechCapPatch), "CanEnqueueTechIgnoreFullPrefix"));
                    var gateCan = new HarmonyLib.HarmonyMethod(HarmonyLib.AccessTools.Method(typeof(NativeTalentGatePatch), "CanEnqueueTechPrefix"));
                    var gateIgnore = new HarmonyLib.HarmonyMethod(HarmonyLib.AccessTools.Method(typeof(NativeTalentGatePatch), "CanEnqueueTechIgnoreFullPrefix"));
                    var nativeUnlocked = HarmonyLib.AccessTools.Method(typeof(GameHistoryData), nameof(GameHistoryData.TechUnlocked), new[] { typeof(int), typeof(bool) });
                    var unlockedPatch = new HarmonyLib.HarmonyMethod(HarmonyLib.AccessTools.Method(typeof(NativeTalentGatePatch), "TechUnlockedPrefix"));
                    var groundKill = HarmonyLib.AccessTools.Method(typeof(PlanetFactory), "KillEnemyFinally", new[] { typeof(int), typeof(CombatStat).MakeByRefType() });
                    var spaceKill = HarmonyLib.AccessTools.Method(typeof(SpaceSector), "KillEnemyFinal", new[] { typeof(int), typeof(CombatStat).MakeByRefType() });
                    var groundKillPrefix = new HarmonyLib.HarmonyMethod(HarmonyLib.AccessTools.Method(typeof(TalentExperienceRuntime), "GroundKill"));
                    var spaceKillPrefix = new HarmonyLib.HarmonyMethod(HarmonyLib.AccessTools.Method(typeof(TalentExperienceRuntime), "SpaceKill"));
                    talentHarmony.Patch(nativeCan, prefix: capCan); talentHarmony.Patch(nativeCanIgnore, prefix: capIgnore);
                    talentHarmony.Patch(nativeCan, prefix: gateCan); talentHarmony.Patch(nativeCanIgnore, prefix: gateIgnore);
                    talentHarmony.Patch(nativeUnlocked, prefix: unlockedPatch);
                    talentHarmony.Patch(groundKill, prefix: groundKillPrefix); talentHarmony.Patch(spaceKill, prefix: spaceKillPrefix);
                    string mounted = "";
                    foreach (var target in new[] { nativeCan, nativeCanIgnore })
                    {
                        var pi = HarmonyLib.Harmony.GetPatchInfo(target); int own = pi == null || pi.Prefixes == null ? 0 : pi.Prefixes.Count(p => p.owner == PluginGuid); mounted += target.Name + "=" + own + "/2;";
                        if (own != 2) throw new InvalidOperationException("Explicit Harmony registration failed for " + target.Name + " own=" + own + "; owners=" + (pi == null || pi.Owners == null ? "null" : string.Join(",", pi.Owners)));
                    }
                    var unlockedInfo = HarmonyLib.Harmony.GetPatchInfo(nativeUnlocked); int ownUnlocked = unlockedInfo == null || unlockedInfo.Prefixes == null ? 0 : unlockedInfo.Prefixes.Count(p => p.owner == PluginGuid); mounted += "TechUnlocked=" + ownUnlocked + "/1;";
                    if (ownUnlocked != 1) throw new InvalidOperationException("Explicit Harmony registration failed for TechUnlocked own=" + ownUnlocked);
                    foreach (var killTarget in new[] { groundKill, spaceKill })
                    {
                        var ki = HarmonyLib.Harmony.GetPatchInfo(killTarget); int ownKill = ki == null || ki.Prefixes == null ? 0 : ki.Prefixes.Count(p => p.owner == PluginGuid); mounted += killTarget.Name + "=" + ownKill + "/1;";
                        if (ownKill != 1) throw new InvalidOperationException("Explicit Harmony registration failed for XP kill hook " + killTarget.Name + " own=" + ownKill);
                    }
                    Logger.LogInfo("[Atelier-Icarus] [TalentTechCapPatch] EXPLICIT-INSTALLED owned talent cap+gate+ordinary-first-level-unlock prefixes verified: " + mounted);
                }
                catch (Exception patchEx) { Logger.LogError("[Atelier-Icarus] [TalentTechCapPatch] install failed " + patchEx); }
                mod.RegisterComponentForItem<CalibrationStationComponent>(AtelierCalibrationStationRegistration.ComponentLocalId, AtelierCalibrationStationRegistration.BuildingStableKey);
                mod.RegisterComponentForItem<AlchemyWorkshopComponent>(AtelierAlchemyWorkshopRegistration.ComponentLocalId, AtelierAlchemyWorkshopRegistration.BuildingStableKey);
                Logger.LogInfo("[Atelier-Icarus] Calibration tick driver installed: main-thread GameMain.gameTick counter (parallel-factory-safe), deduplicated per station/time");
                AtelierTalentArtRegistry.Register(mod, typeof(AtelierIcarusPlugin).Assembly);
                try { CombatPatches.Install(); }
                catch (Exception combatPatchEx) { Logger.LogError("[Atelier-Icarus] [CombatPatches] install failed " + combatPatchEx); }
                try { AtelierEquipmentUi.Install(); }
                catch (Exception equipmentUiEx) { Logger.LogError("[Atelier-Icarus] [EquipmentUi] install failed " + equipmentUiEx); }
                mod.RegisterCommand<string, string>("status", arg => Host.Status(), "Returns Atelier-Icarus core/runtime stage status.");
                mod.RegisterCommand<string, string>("loot.simulate", arg => Host.SimulateLoot(arg), "Debug-only deterministic loot resolver input: 'Boss|eventId' or 'Elite:3|eventId'.");
                mod.RegisterCommand<string, string>("loot.grant", arg => Host.GrantLootEvent(arg), "Trusted kill-event backend: resolves guarantees/dedupe, inserts every grant into the real player package atomically, then commits state.");
                mod.RegisterCommand<string, string>("combat-activate-skill", arg => CombatKeyRuntime.TryActivateSkill(arg).Reason, "Activate one active combat key skill by node id (CK-fire-4-0, CK-mobility-4-0, CK-fire-15-0, CK-survival-15-0); applies buffs immediately.");
                mod.RegisterCommand<string, string>("calibration.template", arg => Host.SelectCalibrationTemplate(arg), "TWK02 directional calibration selection: a/b/c/d (0..3) or off; rejected until the key is unlocked.");
                mod.RegisterCommand<string, string>("talent.status", arg => Host.TalentStatus(), "Returns persistent alchemy talent allocation and key unlock status.");
                mod.RegisterCommand<string, string>("talent.allocate", arg => Host.AllocateAlchemyNormal(arg), "Alchemy normal-node backend: '<nodeId> [levels]' spends persisted talent points atomically.");
                mod.RegisterCommand<string, string>("talent.unlock", arg => Host.UnlockAlchemyKey(arg), "Alchemy key-node backend: '<keyNodeId>' checks prerequisites and consumes exactly one real player-inventory key item.");
                mod.RegisterCommand<string, string>("talent.level", arg => Host.AdvanceMechaLevel(arg), "Idempotent level-event backend: target level 1..100000; each crossed level +1 and each crossed multiple of5 (<=50) or multiple of10 (>50) another+2. No legacy conversion.");
                mod.RegisterCommand<string, string>("talent.items.level", arg => Host.GrantTalentItemsForLevel(arg), "v1.2 trusted level-event backend: grants real talent.point inventory items, 1 per crossed level +2 extra on each 5-multiple, idempotent, pending on full package.");
                mod.RegisterCommand<string, string>("talent.experience.add", arg => Host.AddTalentExperience(arg), "Trusted XP input: positive integer XP; normal path uses research +100 and player kills +5. Levels award real talent points.");
                mod.RegisterCommand<string, string>("talent.native.snapshot", arg => { string r = AtelierNativeTalentSnapshot.Describe(arg); return r.StartsWith("ok=", StringComparison.Ordinal) ? r : AtelierNativeTalentSnapshot.DescribeCombat(arg); }, "Read-only native talent snapshot: alchemy node id returns native rank/key; combat ordinary id returns effective rank including temporary gear; key returns binary effective unlock.");
                mod.RegisterCommand<string, string>("talent.milestone", arg => Host.UpdateMilestonePoints(arg), "Milestone event backend: cumulative unique milestone total 0..10; only increases, awards difference once and caps at10.");
                mod.RegisterCommand<string, string>("talent.reset", arg => Host.ResetTalents(arg), "Refund spent ordinary ranks and clear specializations; unlocked keys/gear stay, no Legacy conversion.");
                mod.RegisterCommand<string, string>("talent.combat.allocate", arg => Host.AllocateCombatNormal(arg), "Combat-tree normal allocation backend '<nodeId> [levels]'; shares persisted talent points.");
                mod.RegisterCommand<string, string>("talent.combat.unlock", arg => Host.UnlockCombatKey(arg), "Combat key voucher backend '<keyNodeId>'; enforces per-tree spent points/specialization and consumes one real inventory voucher.");
                mod.RegisterCommand<string, string>("talent.combat.status", arg => Host.CombatTalentStatus(), "Read-only combat progression summary: shared points, per-tree spent/specialization, unlocked key counts, gear bonus count.");
                mod.RegisterCommand<string, string>("equipment.status", arg => Host.EquipmentStatus(), "Returns five-slot persisted loadout and capped node bonuses from Core EquipLoadout.");
                mod.RegisterCommand<string, string>("equipment.equip", arg => Host.EquipGear(arg), "Equip a validated gear variant stable key into its dedicated slot; persists only the five stable keys.");
                mod.RegisterCommand<string, string>("equipment.unequip", arg => Host.UnequipGear(arg), "Unequip slot: maincannon/secondary/shield/armor/thruster or 0..4.");
                mod.RegisterCommand<string, string>("equipment.effective", arg => Host.EquipmentEffectiveRank(arg), "Returns allocated/gear/effective rank for a node via Core TalentState; gear only boosts allocated combat normal nodes.");
                mod.RegisterCommand<string, string>("workshop.inventory.status", arg => AtelierWorkshopHost.InventoryStatus(AtelierIcarusPlugin.RuntimeTalentState ?? State), "Read-only workshop status: active per-building AlchemyWorkshopComponent inventories/TW04/auto scheme state when buildings exist; legacy AIC2 workshopStacks fallback otherwise.");
                mod.RegisterCommand<string, string>("workshop.legacy.migrate", arg => AtelierWorkshopHost.MigrateLegacyInventoryCommand(AtelierIcarusPlugin.RuntimeTalentState ?? State, arg), "Move legacy AIC2 workshopStacks into one active building component inventory (specify entityId or omit when exactly one active workshop). Preserves item+quality+traits identity; remainder stays in legacy inventory.");
                mod.DataPostLoad(ctx =>
                {
                    Logger.LogInfo("[Atelier-Icarus] Assembly recipes at PostLoad: " + AtelierRecipeCatalog.DescribeRuntime(ctx));
                    Logger.LogInfo("[Atelier-Icarus] Voucher recipes at PostLoad: " + AtelierRecipeCatalog.DescribeVoucherRuntime(ctx));
                    Logger.LogInfo("[Atelier-Icarus] Calibration station at PostLoad: " + AtelierCalibrationStationRegistration.DescribeRuntime(ctx));
                    Logger.LogInfo("[Atelier-Icarus] Alchemy workshop at PostLoad: " + AtelierAlchemyWorkshopRegistration.DescribeRuntime(ctx));
                    RecipeProto stationRecipeForAudit;
                    ctx.TryGetRecipe(AtelierCalibrationStationRegistration.RecipeStableKey, out stationRecipeForAudit);
                    Logger.LogInfo("[Atelier-Icarus] [RecipeTabs] " + AtelierRecipeCatalog.AuditFinalRecipeTabs(ctx, stationRecipeForAudit));
                    Logger.LogInfo("[Atelier-Icarus] [OldTechReplacement] POSTLOAD " + AtelierOldTechReplacement.DescribeRuntime(ctx));
                    Logger.LogInfo("[Atelier-Icarus] Calibration storage contract: " + CalibrationStationComponent.RunIsolatedStorageContractCheck());
                    Logger.LogInfo("[Atelier-Icarus] Talent runtime keys at PostLoad: " + TalentRuntimeConfig.Resolve(ctx));
                    Logger.LogInfo("[Atelier-Icarus] Atelier runtime item ids resolved=" + AtelierRuntimeItemMap.Resolve(ctx) + "/" + AtelierContentCatalog.Items.Count);
                    AtelierTalentTechRegistration.ResolveRuntime(ctx);
                    Logger.LogInfo("[Atelier-Icarus] [TalentTechSpike] " + AtelierTalentTechRegistration.RuntimeSummary);
                    Logger.LogInfo("[Atelier-Icarus] Talent initial state at PostLoad: " + Host.TalentStatus());
                    DarkFogLootBridge.LogEnemyPrototypes();
                    DarkFogLootBridge.InitializeVerifiedPrototypes();
                });
                Logger.LogInfo("[Atelier-Icarus] BepInEx5 + DSPCore bound guid=" + PluginGuid + " version=" + Version + "; " + Host.Status());
                Logger.LogInfo("[Atelier-Icarus] Content: registered items=" + AtelierContentCatalog.RegisteredItemCount + " plusMachines=2 pages=" + AtelierContentCatalog.RegisteredPageCount + " tabs=" + AtelierContentCatalog.RegisteredTabs + " recipes=15equipment+1station+1workshop recipeTab=" + AtelierRecipeCatalog.RegisteredRecipeTab + " finalArtItems=" + AtelierContentCatalog.RegisteredFinalIconCount + "/" + AtelierContentCatalog.RegisteredItemCount + " embeddedFiles=" + AtelierContentCatalog.EmbeddedIconCount + " talentArt=" + AtelierTalentArtRegistry.RegisteredIconCount + "/" + AtelierTalentArtRegistry.AvailableResourceCount + " boundNodes=" + AtelierTalentArtRegistry.BoundNodeCount + "; stage=PROTOTYPE-ALPHA.");
                Logger.LogInfo("[Atelier-Icarus] Runtime stage: PROTOTYPE-ALPHA v0.7.0 (DSPCore 0.3.0; 241 items + 2 custom 3D buildings [calibration_cauldron, alchemy_workshop]; 143 native talent techs + #9219 qualityCap999 + #9220 prismResearch; 99 hidden / 101 retained upgrade-page relayout incl. Drive Engine 2901..2906; 30 combat key effects; 7 verified Dark Fog elite/boss prototype mappings; real tuning-catalyst consumption; verified on DSP 0.10.35.29642). Authoritative status: PROGRESS.md and docs/伊卡洛斯的炼金工房-完整开发文档.md.");
            }
            catch (Exception ex)
            {
                Logger.LogError("[Atelier-Icarus] Awake failed: " + ex);
            }
        }

        /// <summary>Resets bridge/UI state on plugin startup, save load and unload. Safe to call repeatedly.</summary>
        private void ResetCombatRuntime(string reason)
        {
            _lastNativeTalentSnapshotRefreshTick = -1;
            _lastMechaStatRevision = -1;
            try { MechaStatBridge.ResetBaseline(); }
            catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [MechaStatBridge] " + reason + " reset failed " + ex); }
            try { AtelierEquipmentUi.Reset(); }
            catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [EquipmentUi] " + reason + " reset failed " + ex); }
            try { CalibrationStationUi.Reset(); }
            catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [CalibrationStationUi] " + reason + " reset failed " + ex); }
            try { DarkFogLootBridge.ResetState(); }
            catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [DarkFogLoot] " + reason + " reset failed " + ex); }
            try { TalentMilestoneTracker.ResetState(); }
            catch (Exception ex) { Logger.LogError("[Atelier-Icarus] [TalentMilestone] " + reason + " reset failed " + ex); }
        }

        /// <summary>DSPCore save/new-game boundary (and plugin unload): drop every transient VFX rig so no visual state
        /// from a previous planet/save can survive. Mirrors the component-level IntoOtherSave reset.</summary>
        private void IntoOtherSave()
        {
            try { AtelierBuildingVfxManager.ClearAll(); }
            catch (Exception ex) { LogBuildingVfxErrorOnce("IntoOtherSave clear failed " + ex); }
        }
        private void LogBuildingVfxErrorOnce(string message)
        {
            if (_buildingVfxErrorLogged) return;
            _buildingVfxErrorLogged = true;
            Logger.LogError("[Atelier-Icarus] [BuildingVfx] " + message);
        }
        private void OnDestroy()
        {
            ResetCombatRuntime("destroy");
            IntoOtherSave();
        }
    }

}