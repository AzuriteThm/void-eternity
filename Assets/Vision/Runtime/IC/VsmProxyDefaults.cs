// Copyright (c) 2026 Frollsy. MIT.
using System;
namespace InfinityCreating.Play
{
    /// <summary>Factory defaults from obj_gimmick_proxy_Create_0.gml.</summary>
    static class VsmProxyDefaults
    {
        /// <summary>
        /// True for the fields obj_gimmick_proxy create initialises, i.e. the ones a script may
        /// read through get_mod_val even when the chart never touches them.
        /// </summary>
        public static bool Known(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            if (string.Equals(name, "prtrD", StringComparison.OrdinalIgnoreCase)) return true;
            switch (name)
            {
                case "przm":
                case "przmb":
                case "przmc":
                case "przx":
                case "przy":
                case "prct":
                case "prcl":
                case "prcr":
                case "shxs":
                case "shys":
                case "shxp":
                case "shyp":
                    return true;
                default:
                    return false;
            }
        }

        public static double Value(string name)
        {
            if (string.Equals(name, "prtrD", StringComparison.OrdinalIgnoreCase))
                return 320.0;
            switch (name ?? string.Empty)
            {
                case "przm":
                case "przmb":
                case "przmc":
                case "przx":
                case "przy": return 1.0;
                case "prct": return 0.08;
                case "prcl":
                case "prcr": return 0.35;
                case "shxs":
                case "shys": return 0.2;
                case "shxp":
                case "shyp": return 10.0;
                default: return 0.0;
            }
        }
    }
}
