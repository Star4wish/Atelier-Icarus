using System;
using System.Collections.Generic;
using DSPCore;

namespace AtelierIcarus
{
    /// <summary>
    /// DSPCore 0.3.0 icon bridge. The public API mounts embedded PNGs through
    /// Mod.Resources.MountResourceAssembly(...) and returns virtual paths; builders and
    /// RegisterTab consume those virtual paths. Resource prefixes keep their trailing dot,
    /// while virtual prefixes must be relative, slash-terminated paths.
    /// </summary>
    internal static class AtelierIconPaths
    {
        public const string ItemResourcePrefix = "AtelierIcarus.Icon.";
        public const string TechResourcePrefix = "AtelierIcarus.TechIcon.";
        public const string ItemVirtualPrefix = "ateliericarus/icons/";
        public const string TechVirtualPrefix = "ateliericarus/techicons/";
        // 0.3.0 requires a 1-6 ASCII alphanumeric icon tag for visible items.
        public const string ItemIconTag = "AI";

        private static IReadOnlyList<string> _itemIcons;
        private static IReadOnlyList<string> _techIcons;

        public static IReadOnlyList<string> MountItemIcons(ModContext mod)
        {
            if (mod == null) throw new ArgumentNullException(nameof(mod));
            if (_itemIcons != null) return _itemIcons;
            _itemIcons = mod.Resources.MountResourceAssembly(ItemResourcePrefix, ItemVirtualPrefix);
            return _itemIcons;
        }

        public static IReadOnlyList<string> MountTechIcons(ModContext mod)
        {
            if (mod == null) throw new ArgumentNullException(nameof(mod));
            if (_techIcons != null) return _techIcons;
            _techIcons = mod.Resources.MountResourceAssembly(TechResourcePrefix, TechVirtualPrefix);
            return _techIcons;
        }

        public static string ItemPath(string resourceName)
        {
            return ItemVirtualPrefix + Strip(resourceName, ItemResourcePrefix);
        }

        public static string TechPath(string resourceName)
        {
            return TechVirtualPrefix + Strip(resourceName, TechResourcePrefix);
        }

        private static string Strip(string resourceName, string resourcePrefix)
        {
            if (string.IsNullOrWhiteSpace(resourceName))
                throw new ArgumentException("An embedded icon resource name is required.", nameof(resourceName));
            string name = resourceName.StartsWith(resourcePrefix, StringComparison.Ordinal)
                ? resourceName.Substring(resourcePrefix.Length)
                : resourceName;
            if (name.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                name = name.Substring(0, name.Length - 4);
            if (name.Length == 0)
                throw new ArgumentException("An embedded icon resource name is required.", nameof(resourceName));
            return name;
        }
    }
}
