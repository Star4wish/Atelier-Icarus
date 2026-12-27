using System;

namespace AtelierIcarus.Core
{
    /// <summary>Atelier alchemy quality ceiling: 0..100 before the quality-cap technology, 0..999 after it.
    /// This is the mod's own alchemy quality scale, not vanilla proliferator points or stack size.</summary>
    public static class AlchemyQualityCapPolicy
    {
        public const int BaseCap = 100;
        public const int UnlockedCap = 999;
        public static int Resolve(bool qualityCap999TechCompleted) { return qualityCap999TechCompleted ? UnlockedCap : BaseCap; }
        public static int Clamp(int calculatedQuality, bool qualityCap999TechCompleted)
        {
            int cap = Resolve(qualityCap999TechCompleted);
            return calculatedQuality < 0 ? 0 : (calculatedQuality > cap ? cap : calculatedQuality);
        }
        /// <summary>Use when the quality-cap technology is itself required to be researchable/craftable.</summary>
        public static void RequireQualityCap999(bool qualityCap999TechCompleted, string action)
        {
            if (!qualityCap999TechCompleted) throw new InvalidOperationException("Quality-cap technology (999) not completed; blocked: " + (action ?? "alchemy quality action"));
        }
    }
}
