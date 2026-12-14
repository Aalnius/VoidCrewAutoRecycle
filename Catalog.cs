using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using CG.Objects;
using CG.Ship.Object;
using Client.Player.Interactions;
using Gameplay.Factory;
using ResourceAssets;

namespace VoidCrewAutoRecycle
{
    internal sealed class Entry
    {
        public string Key;       // "i:<guid>" for a plain item, "c:<n>" for a family of ranked items (Mk1-3)
        public string Name;
        public PurchasableItemSubCategory Category;
        public bool Ranked;
    }

    // Everything the fabricator can recycle, with ranked items (Mk1-3) folded into one entry each.
    internal static class Catalog
    {
        // Some families are ranked by size (Small/Medium/Large, Minor/Medium/Large) instead of Mk numbers.
        private static readonly Regex SizeWord = new Regex(@"\b(Small|Medium|Large|Minor)\b\s*", RegexOptions.IgnoreCase);
        private static readonly Regex MkSuffix = new Regex(@"[\s\-]*\bMk\.?\s*(IV|I{1,3}|V|\d+)\b", RegexOptions.IgnoreCase);

        private struct Info { public string Key; public int Rank; public bool Ranked; }

        private static List<Entry> entries;
        private static readonly Dictionary<GUIDUnion, Info> byGuid = new Dictionary<GUIDUnion, Info>();

        public static List<Entry> Entries
        {
            get { if (entries == null) Build(); return entries; }
        }

        // rank = 1-3 for ranked items, 0 when the item has no rank.
        public static bool TryGet(GUIDUnion guid, out string key, out int rank, out bool ranked)
        {
            if (entries == null) Build();
            if (byGuid.TryGetValue(guid, out var info)) { key = info.Key; rank = info.Rank; ranked = info.Ranked; return true; }
            key = null; rank = 0; ranked = false; return false;
        }

        private static bool Chain(GUIDUnion guid, out int chain, out int pos)
        {
            var chains = DataTable<UpgradableAssetDataTable>.Instance.UpgradableAssets;
            for (int c = 0; c < chains.Length; c++)
            {
                if (chains[c].Assets.Length < 2) continue;
                for (int i = 0; i < chains[c].Assets.Length; i++)
                    if (chains[c].Assets[i].AssetGuid == guid) { chain = c; pos = i; return true; }
            }
            chain = pos = -1;
            return false;
        }

        private static void Build()
        {
            entries = new List<Entry>();
            var byKey = new Dictionary<string, Entry>();
            var carryables = ResourceAssetContainer<CarryableContainer, CarryableObject, CarryableDef>.Instance;
            foreach (var def in ResourceAssetContainer<CraftingDataContainer, UnityEngine.Object, CraftableItemDef>.Instance.AssetDescriptions)
            {
                try
                {
                    var rules = def.CraftingRules;
                    if (!rules.CanBeRecycled || rules.Recycle.Amount <= 0) continue;
                    var guid = def.AssetGuid;
                    if (CarryableFactoryUtils.IsBlankCrate(guid)) continue;
                    if (!carryables.TryGetByGuid(guid, out var carryable)) continue;
                    // Composite weapons (Benediction Cannon etc.) all share one crate; they are listed below by weapon.
                    if (carryable.Asset is CompositeWeaponBuildBox) continue;
                    var category = carryable.Category;
                    if (category == PurchasableItemSubCategory.Special_Quest || category == PurchasableItemSubCategory.Special_Unique) continue;

                    var name = (carryable.ContextInfo as ContextInfo)?.HeaderText;
                    if (string.IsNullOrWhiteSpace(name)) continue;

                    // Ranked items are listed in upgrade chains, either directly or (for module crates) by the module they build.
                    bool ranked = Chain(guid, out var chain, out var pos);
                    if (!ranked && carryable.Asset is BuildBox box) ranked = Chain(box.moduleRef.AssetGuid, out chain, out pos);

                    string key = ranked ? "c:" + chain : "i:" + guid;
                    Add(byKey, guid, key, ranked, pos, name, category);
                }
                catch (Exception ex)
                {
                    Plugin.Log.LogWarning("Skipped an item while building the list: " + ex.Message);
                }
            }
            AddWeapons(byKey);
            entries = entries.OrderBy(e => CategoryOrder(e.Category)).ThenBy(e => e.Name).ToList();
            Plugin.Log.LogInfo("Auto-recycle list built: " + entries.Count + " entries (" + entries.Count(e => e.Ranked) + " ranked)");
        }

        private static void Add(Dictionary<string, Entry> byKey, GUIDUnion guid, string key, bool ranked, int pos, string name, PurchasableItemSubCategory category)
        {
            byGuid[guid] = new Info { Key = key, Ranked = ranked, Rank = ranked && pos < 3 ? pos + 1 : 0 };
            if (byKey.ContainsKey(key)) return;
            if (ranked)
            {
                var stripped = Regex.Replace(SizeWord.Replace(MkSuffix.Replace(name, ""), ""), @"\s{2,}", " ").Trim();
                if (stripped.Length > 0) name = stripped;
            }
            var entry = new Entry { Key = key, Name = name, Category = category, Ranked = ranked };
            byKey[key] = entry;
            entries.Add(entry);
        }

        // Composite weapons share one generic crate, so each weapon is identified by its own weapon guid.
        private static void AddWeapons(Dictionary<string, Entry> byKey)
        {
            try
            {
                foreach (var def in ResourceAssetContainer<CompositeWeaponDataContainer, Gameplay.CompositeWeapons.CompositeWeaponData, CompositeWeaponDataDef>.Instance.AssetDescriptions)
                {
                    var name = (def.ContextInfo as ContextInfo)?.HeaderText;
                    if (string.IsNullOrWhiteSpace(name)) continue;
                    bool ranked = Chain(def.AssetGuid, out var chain, out var pos);
                    Add(byKey, def.AssetGuid, ranked ? "c:" + chain : "i:" + def.AssetGuid, ranked, pos, name, def.Category);
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning("Could not list composite weapons: " + ex.Message);
            }
        }

        public static int CategoryOrder(PurchasableItemSubCategory c)
        {
            int i = Groups.IndexOf(c);
            return i >= 0 ? i : 100;
        }
    }
}
