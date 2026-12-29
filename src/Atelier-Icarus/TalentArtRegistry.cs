using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DSPCore;

namespace AtelierIcarus
{
    /// <summary>
    /// Registers the Seedream 5.5 talent/technology theme illustrations embedded as AtelierIcarus.TechIcon.*.png.
    /// Every planned talent node already has a binding in AtelierTalentArtBindings; the upgrade UI is a later slice.
    /// During a partial art/quota run missing illustrations are counted and skipped rather than breaking gameplay startup.
    /// </summary>
    public static class AtelierTalentArtRegistry
    {
        public static int AvailableResourceCount { get; private set; }
        public static int RegisteredIconCount { get; private set; }
        public static int BoundNodeCount { get { return AtelierTalentArtBindings.All.Count; } }

        public static void Register(ModContext mod, Assembly assembly)
        {
            if (mod == null || assembly == null) throw new ArgumentNullException();
            var keys = AtelierTalentArtBindings.LibraryIconKeys.Distinct(StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal).ToList();
            AvailableResourceCount = keys.Count(k => assembly.GetManifestResourceInfo(AtelierTalentArtBindings.ResourcePrefix + k + ".png") != null);
            var mountedPaths = new HashSet<string>(AtelierIconPaths.MountTechIcons(mod), StringComparer.Ordinal);
            int registered = 0;
            foreach (var key in keys)
            {
                string resource = AtelierTalentArtBindings.ResourcePrefix + key + ".png";
                if (assembly.GetManifestResourceInfo(resource) == null) continue;
                if (mountedPaths.Contains(AtelierIconPaths.TechPath(resource))) registered++;
            }
            RegisteredIconCount = registered;
        }
    }
}
