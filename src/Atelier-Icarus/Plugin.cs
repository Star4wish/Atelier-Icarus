using System;
using System.Collections.Generic;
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
        [CoreSaveField("schema")]
        public int schemaVersion = 1;
        [CoreSaveField("mecha-level")]
        public int mechaLevel = 1;
        [CoreSaveField("talent-points")]
        public int talentPoints;
        [CoreSaveField("milestone-points")]
        public int milestonePointsGranted;
        [CoreSaveField("normal-ranks")]
        public Dictionary<string, int> normalRanks = new Dictionary<string, int>(StringComparer.Ordinal);
        [CoreSaveField("unlocked-keys")]
        public List<string> unlockedKeys = new List<string>();
        [CoreSaveField("boss-wheel")]
        public int bossCoreWheelIndex;
        [CoreSaveField("accepted-loot-events")]
        public int acceptedLootEvents;
        [CoreSaveField("recent-loot-event-ids")]
        public List<string> recentLootEventIds = new List<string>();
    }

    /// <summary>
    /// Plugin-side adapter over the pure core. Runtime-only skeleton in v0.1.0-alpha:
    /// it proves BepInEx5 + DSPCore binding, DSPCore save/interop and exposes core status/loot resolution.
    /// Gameplay Harmony patches and final UI are not yet wired here and must not be claimed as active.
    /// </summary>
    public sealed class EngineHost
    {
        private readonly PluginSaveState state;
        private readonly LootState loot;
        private readonly LootResolver resolver;
        public EngineHost(PluginSaveState state)
        {
            this.state = state ?? throw new ArgumentNullException(nameof(state));
            if (state.recentLootEventIds == null) state.recentLootEventIds = new List<string>();
            loot = new LootState { BossCoreWheelIndex = state.bossCoreWheelIndex, AcceptedEvents = state.acceptedLootEvents };
            resolver = new LootResolver(state.recentLootEventIds, 256);
        }
        public string Status()
        {
            return "mod=Atelier-Icarus;guid=" + AtelierIcarusPlugin.PluginGuid + ";stage=core-alpha;"
                + "alchemyNormalNodes=" + AlchemyTalentCatalog.NormalCount + ";alchemyKeyNodes=" + AlchemyTalentCatalog.KeyCount + ";alchemyRankCapacity=" + AlchemyTalentCatalog.NormalRankCapacity + ";"
                + "combatNormalNodes=" + CombatTalentCatalog.NormalNodeCount + ";combatRankCapacity=" + CombatTalentCatalog.NormalRankCapacity + ";combatKeyNodes=" + CombatTalentCatalog.Keys.Count + ";"
                + "gearVariants=" + GearCatalog.Variants.Count + ";uncalibratedKits=" + GearCatalog.UncalibratedModules.Count + ";calibrationTiers=6;"
                + "traits=" + TraitCatalog.All.Count + ";carriers=" + DarkFogCatalog.Carriers.Length + ";keyItems=" + KeyItemCount() + ";"
                + "bossEquipmentEssence=equipment-only;bossTraitCores=alchemy-only;legacyTechConversionPoints=0;"
                + "bossWheel=" + loot.BossCoreWheelIndex + ";acceptedLootEvents=" + state.acceptedLootEvents + ";saveSchema=" + state.schemaVersion;
        }
        private static int KeyItemCount()
        {
            return AlchemyTalentCatalog.All.Where(n => n.IsKey).Select(n => n.KeyItemId).Concat(CombatTalentCatalog.Keys.Select(k => k.ItemId)).Distinct().Count();
        }
        public string SimulateLoot(string argument)
        {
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
                state.bossCoreWheelIndex = loot.BossCoreWheelIndex;
                state.acceptedLootEvents = loot.AcceptedEvents;
                state.recentLootEventIds = resolver.RecentEventIds.ToList();
                return "accepted=" + res.Accepted + ";duplicate=" + res.Duplicate + ";wheelUsed=" + res.BossCoreWheelIndexUsed + ";bossWheel=" + loot.BossCoreWheelIndex
                    + ";grants=" + string.Join("+", res.Grants.Select(g => g.ItemId + "x" + g.Count + "[" + g.Purpose + "]"));
            }
            catch (Exception ex) when (ex is FormatException || ex is ArgumentOutOfRangeException || ex is OverflowException)
            {
                return "error=invalid_event:" + ex.Message;
            }
        }
    }

    [BepInPlugin(PluginGuid, DisplayName, Version)]
    [BepInDependency(DSPCorePlugin.PluginGuid)]
    public sealed class AtelierIcarusPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.ateliericarus.mod";
        public const string DisplayName = "伊卡洛斯的炼金工房";
        public const string Version = "0.1.0";
        public static AtelierIcarusPlugin Instance { get; private set; }
        public PluginSaveState State { get; private set; }
        public EngineHost Host { get; private set; }

        private void Awake()
        {
            Instance = this;
            try
            {
                ModContext mod = DspCore.Bind(this);
                mod.SetDisplayName(DisplayName);
                mod.BlockCompetitiveUpload();
                State = mod.SaveAuto<PluginSaveState>(1);
                Host = new EngineHost(State);
                mod.RegisterCommand<string, string>(PluginGuid + ":status", arg => Host.Status(), "Returns Atelier-Icarus core/runtime stage status.");
                mod.RegisterCommand<string, string>(PluginGuid + ":loot.simulate", arg => Host.SimulateLoot(arg), "Debug-only deterministic loot resolver input: 'Boss|eventId' or 'Elite:3|eventId'.");
                Logger.LogInfo("[Atelier-Icarus] BepInEx5 + DSPCore bound guid=" + PluginGuid + " version=" + Version + "; " + Host.Status());
                Logger.LogInfo("[Atelier-Icarus] Runtime stage: CORE-ALPHA. Core rules are tested offline; player-side five-slot UI/patches and full gameplay UI are NOT yet active.");
            }
            catch (Exception ex)
            {
                Logger.LogError("[Atelier-Icarus] Awake failed: " + ex);
            }
        }
    }

}
