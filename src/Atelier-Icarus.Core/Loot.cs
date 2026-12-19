using System;
using System.Collections.Generic;
using System.Linq;

namespace AtelierIcarus.Core
{
    public enum EnemyClass { Normal, Elite, Boss }
    public enum DropPurpose { EquipmentSynthesis, Calibration, Alchemy, TalentUnlock }

    [Flags]
    public enum ItemUsage { None = 0, EquipmentSynthesis = 1, Calibration = 2, AlchemyTrait = 4, AlchemyRecipe = 8, TalentUnlock = 16 }

    public sealed class TraitCarrierDef
    {
        public string TraitId, ItemId, ItemNameZh, ComponentCode;
        public int BaseQuality, Tier;
        public EnemyClass SourceClass;
        public ElementCode Element { get { return ComponentPiece.Parse(ComponentCode).Element; } }
    }

    public static class DarkFogCatalog
    {
        public const string BossEquipmentEssenceId = "mat.boss.essence";
        public static readonly TraitCarrierDef[] Carriers =
        {
            new TraitCarrierDef { TraitId = "mist_glow", ItemId = "carrier.elite.glow", ItemNameZh = "精英雾核·润泽", BaseQuality = 60, Tier = 1, SourceClass = EnemyClass.Elite, ComponentCode = "2100000000" },
            new TraitCarrierDef { TraitId = "mist_crystal", ItemId = "carrier.elite.crystal", ItemNameZh = "精英雾核·凝晶", BaseQuality = 70, Tier = 2, SourceClass = EnemyClass.Elite, ComponentCode = "1100000000" },
            new TraitCarrierDef { TraitId = "mist_echo", ItemId = "carrier.elite.echo", ItemNameZh = "精英雾核·回响", BaseQuality = 80, Tier = 3, SourceClass = EnemyClass.Elite, ComponentCode = "4100000000" },
            new TraitCarrierDef { TraitId = "mist_star", ItemId = "carrier.elite.star", ItemNameZh = "精英雾核·星华", BaseQuality = 90, Tier = 4, SourceClass = EnemyClass.Elite, ComponentCode = "3100000000" },
            new TraitCarrierDef { TraitId = "mist_essence", ItemId = "carrier.elite.essence", ItemNameZh = "精英雾核·极萃", BaseQuality = 100, Tier = 5, SourceClass = EnemyClass.Elite, ComponentCode = "5100000000" },
            new TraitCarrierDef { TraitId = "boss_origin_echo", ItemId = "carrier.boss.echo", ItemNameZh = "首领特质核心·源质回响", BaseQuality = 100, Tier = 0, SourceClass = EnemyClass.Boss, ComponentCode = "5200000000" },
            new TraitCarrierDef { TraitId = "boss_undying_heart", ItemId = "carrier.boss.heart", ItemNameZh = "首领特质核心·不灭炉心", BaseQuality = 100, Tier = 0, SourceClass = EnemyClass.Boss, ComponentCode = "5200000000" },
            new TraitCarrierDef { TraitId = "boss_requiem", ItemId = "carrier.boss.requiem", ItemNameZh = "首领特质核心·终焉赋格", BaseQuality = 100, Tier = 0, SourceClass = EnemyClass.Boss, ComponentCode = "5200000000" },
        };
        public static readonly TraitCarrierDef[] EliteCarriers = Carriers.Where(c => c.SourceClass == EnemyClass.Elite).ToArray();
        public static readonly TraitCarrierDef[] BossCarriers = Carriers.Where(c => c.SourceClass == EnemyClass.Boss).ToArray();
        public static TraitCarrierDef EliteForTier(int tier) { if (tier < 1 || tier > 5) throw new ArgumentOutOfRangeException(nameof(tier)); return EliteCarriers[tier - 1]; }
        public static string CalibrationItem(CalibrationTier tier) { return tier == CalibrationTier.Legend ? "calib.legend" : "calib.t" + (int)tier; }
    }

    public static class ItemUsagePolicy
    {
        public static bool IsBossTraitCarrier(string itemId) { return itemId != null && itemId.StartsWith("carrier.boss.", StringComparison.Ordinal); }
        public static bool IsAnyTraitCarrier(string itemId) { return itemId != null && itemId.StartsWith("carrier.elite.", StringComparison.Ordinal) || IsBossTraitCarrier(itemId); }
        public static bool IsCalibrationData(string itemId) { return itemId != null && itemId.StartsWith("calib.", StringComparison.Ordinal); }
        public static ItemUsage AllowedUsages(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return ItemUsage.None;
            if (itemId == DarkFogCatalog.BossEquipmentEssenceId) return ItemUsage.EquipmentSynthesis; // exclusively required for legendary calibration/gear
            if (itemId.StartsWith("calib.", StringComparison.Ordinal)) return ItemUsage.Calibration;
            if (itemId.StartsWith("carrier.elite.", StringComparison.Ordinal)) return ItemUsage.AlchemyTrait | ItemUsage.AlchemyRecipe;
            if (itemId.StartsWith("carrier.boss.", StringComparison.Ordinal)) return ItemUsage.AlchemyTrait; // only inherited as key trait; may not be consumed as generic recipe/crown input
            if (itemId.StartsWith("key.", StringComparison.Ordinal)) return ItemUsage.TalentUnlock;
            return ItemUsage.EquipmentSynthesis | ItemUsage.Calibration | ItemUsage.AlchemyTrait | ItemUsage.AlchemyRecipe | ItemUsage.TalentUnlock; // ordinary vanilla/mod material, not one of the exclusive drops
        }
        public static bool CanUse(string itemId, ItemUsage purpose) { return purpose != ItemUsage.None && (AllowedUsages(itemId) & purpose) == purpose; }
    }

    public sealed class LootEvent
    {
        public string EventId { get; set; }
        public EnemyClass EnemyClass { get; set; }
        /// <summary>1..5 for elite/normal, ignored for boss.</summary>
        public int Tier { get; set; }
    }

    public sealed class LootGrant
    {
        public string ItemId { get; set; }
        public int Count { get; set; }
        public DropPurpose Purpose { get; set; }
    }

    public sealed class LootResolution
    {
        public bool Accepted { get; internal set; }
        public bool Duplicate { get; internal set; }
        public string EventId { get; internal set; }
        public int BossCoreWheelIndexUsed { get; internal set; } = -1;
        public List<LootGrant> Grants { get; internal set; } = new List<LootGrant>();
    }

    /// <summary>Persisted loot state only. Boss spawn timers, enemy AI, combat and drop chances belong to other providers/config.</summary>
    public sealed class LootState
    {
        public int BossCoreWheelIndex { get; set; }
        public int AcceptedEvents { get; set; }
    }

    public sealed class LootResolver
    {
        private readonly int recentCapacity;
        private readonly List<string> recent = new List<string>();
        public LootResolver(int recentCapacity = 256)
        {
            if (recentCapacity < 1) throw new ArgumentOutOfRangeException();
            this.recentCapacity = recentCapacity;
        }
        /// <summary>Restore only the de-duplication cache from a save; never replays grants or advances the boss wheel.</summary>
        public LootResolver(IEnumerable<string> restoredRecentIds, int recentCapacity = 256) : this(recentCapacity)
        {
            if (restoredRecentIds == null) return;
            foreach (var id in restoredRecentIds)
            {
                if (string.IsNullOrWhiteSpace(id) || recent.Contains(id)) continue;
                recent.Add(id);
                if (recent.Count > this.recentCapacity) recent.RemoveAt(0);
            }
        }
        public IReadOnlyList<string> RecentEventIds { get { return recent; } }

        public LootResolution ResolveNew(LootEvent evt, LootState state, bool normalCalibrationDrop = false)
        {
            if (evt == null) throw new ArgumentNullException(nameof(evt));
            if (string.IsNullOrWhiteSpace(evt.EventId)) return new LootResolution { Accepted = false, Duplicate = false, EventId = evt.EventId };
            if (recent.Contains(evt.EventId)) return new LootResolution { Accepted = false, Duplicate = true, EventId = evt.EventId };
            if ((evt.EnemyClass == EnemyClass.Elite || evt.EnemyClass == EnemyClass.Normal) && (evt.Tier < 1 || evt.Tier > 5)) throw new ArgumentOutOfRangeException(nameof(evt.Tier));
            if (state == null) throw new ArgumentNullException(nameof(state));
            var res = new LootResolution { Accepted = true, EventId = evt.EventId };
            var tier = (CalibrationTier)evt.Tier;
            if (evt.EnemyClass == EnemyClass.Normal)
            {
                if (normalCalibrationDrop) res.Grants.Add(new LootGrant { ItemId = DarkFogCatalog.CalibrationItem(tier), Count = 1, Purpose = DropPurpose.Calibration });
            }
            else if (evt.EnemyClass == EnemyClass.Elite)
            {
                var core = DarkFogCatalog.EliteForTier(evt.Tier);
                res.Grants.Add(new LootGrant { ItemId = core.ItemId, Count = 1, Purpose = DropPurpose.Alchemy });
                res.Grants.Add(new LootGrant { ItemId = DarkFogCatalog.CalibrationItem(tier), Count = 1, Purpose = DropPurpose.Calibration });
            }
            else
            {
                int wheel = state.BossCoreWheelIndex % 3;
                res.BossCoreWheelIndexUsed = wheel;
                // Three independent, strictly exclusive categories. The equipment source is NEVER a trait carrier.
                res.Grants.Add(new LootGrant { ItemId = DarkFogCatalog.BossEquipmentEssenceId, Count = 1, Purpose = DropPurpose.EquipmentSynthesis });
                res.Grants.Add(new LootGrant { ItemId = DarkFogCatalog.CalibrationItem(CalibrationTier.Legend), Count = 1, Purpose = DropPurpose.Calibration });
                res.Grants.Add(new LootGrant { ItemId = DarkFogCatalog.BossCarriers[wheel].ItemId, Count = 1, Purpose = DropPurpose.Alchemy });
                state.BossCoreWheelIndex = (wheel + 1) % 3;
            }
            state.AcceptedEvents++;
            recent.Add(evt.EventId);
            if (recent.Count > recentCapacity) recent.RemoveAt(0);
            return res;
        }
    }

    public static class EquipmentRecipePolicy
    {
        public const string PrimaryGearInput = "gear.uncalibrated";
        /// <summary>v1.1 baseline: each of the five legendary calibration recipes also consumes exactly one boss essence.</summary>
        public static bool RequiresBossEssenceForLegendaryCalibration { get { return true; } }
        public static bool CanPlaceIntoEquipmentMaterialSlot(string itemId)
        {
            return ItemUsagePolicy.CanUse(itemId, ItemUsage.EquipmentSynthesis);
        }
    }
}
