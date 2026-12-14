using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using CG.Objects;
using CG.Ship.Modules;
using CG.Ship.Object;
using Gameplay.Factory;
using HarmonyLib;
using Photon.Pun;
using ResourceAssets;
using UI.Core;
using UI.Fabricator;
using UnityEngine;
using UnityEngine.UIElements;

namespace VoidCrewAutoRecycle
{
    [BepInPlugin(Id, "Auto Recycle Tiers", "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "voidcrew.autorecycletiers";
        internal static BepInEx.Logging.ManualLogSource Log;

        private void Awake()
        {
            Log = Logger;
            Settings.Bind(Config);
            new Harmony(Id).PatchAll(typeof(Patches));
            // Void Crew modding guidelines: a mod that changes what other players see or experience is a session mod.
            try { ModdingUtils.RegisterSessionMod(); Log.LogInfo("Registered as a session mod"); }
            catch (Exception ex) { Log.LogWarning("Could not register as a session mod: " + ex.Message); }
            Log.LogInfo("Auto Recycle Tiers loaded");
        }
    }

    // The defaults chosen in Void Manager's F5 menu (or by editing the config file). They are read once at the start of each run.
    internal static class Settings
    {
        public static ConfigEntry<bool> Rank1, Rank2, Rank3, RecycleBlankCrates;
        public static ConfigEntry<string> Items;


        public static void Bind(ConfigFile c)
        {
            Rank1 = c.Bind("Ranks", "Rank1", true, "Auto-recycle Rank 1 items (Mk I / Small) that are ticked in Items.");
            Rank2 = c.Bind("Ranks", "Rank2", true, "Auto-recycle Rank 2 items (Mk II / Medium) that are ticked in Items.");
            Rank3 = c.Bind("Ranks", "Rank3", true, "Auto-recycle Rank 3 items (Mk III / Large) that are ticked in Items.");
            RecycleBlankCrates = c.Bind("Blank crates", "RecycleBlankCrates", false, "Also auto-recycle blank crates.");
            Items = c.Bind("Items", "Selected", "", "Items to auto-recycle, separated by semicolons. Easiest to edit in Void Manager's menu (F5 > Auto Recycle Tiers).");
        }

        public static ConfigEntry<bool> RankEntry(int i) => i == 0 ? Rank1 : i == 1 ? Rank2 : Rank3;

        public static HashSet<string> ReadItems() =>
            new HashSet<string>(Items.Value.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries));

        public static void WriteItems(IEnumerable<string> k) => Items.Value = string.Join(";", k);
    }

    // The selection for the current run. It starts from the defaults and is shared by everyone in the session.
    // Changes made on the fabricator's tab last for the run only; the defaults are set in Void Manager or the config.
    public class TierSelection : MonoBehaviourPun
    {
        public const int RecycleBlank = 1 << 3; // flag bits 0-2 = ranks 1-3, bit 3 = recycle blank crates
        public int Flags;
        public HashSet<string> Keys = new HashSet<string>();
        public event Action Changed;

        private void Awake()
        {
            Flags = (Settings.Rank1.Value ? 1 : 0) | (Settings.Rank2.Value ? 2 : 0) | (Settings.Rank3.Value ? 4 : 0) | (Settings.RecycleBlankCrates.Value ? RecycleBlank : 0);
            Keys = Settings.ReadItems();
        }

        public bool Has(int rank) => rank >= 1 && rank <= 3 && (Flags & (1 << (rank - 1))) != 0;

        public void Request(int flags, IEnumerable<string> keys)
        {
            try { PhotonNetwork.RemoveBufferedRPCs(photonView.ViewID, "SetSelection"); } catch { }
            photonView.RPC("SetSelection", RpcTarget.AllBuffered, flags, keys.ToArray());
        }

        [PunRPC]
        private void SetSelection(int flags, string[] keys, PhotonMessageInfo info)
        {
            Flags = flags;
            Keys = new HashSet<string>(keys);
            Changed?.Invoke();
        }

        public static TierSelection For(FabricatorModule module)
        {
            var sel = module.GetComponent<TierSelection>();
            if (sel == null)
            {
                sel = module.gameObject.AddComponent<TierSelection>();
                module.photonView.RefreshRpcMonoBehaviourCache();
            }
            return sel;
        }
    }

    internal static class Groups
    {
        public static readonly KeyValuePair<PurchasableItemSubCategory, string>[] All =
        {
            new KeyValuePair<PurchasableItemSubCategory, string>(PurchasableItemSubCategory.AnimusCrates_Offensive, "Animus crates: offensive"),
            new KeyValuePair<PurchasableItemSubCategory, string>(PurchasableItemSubCategory.AnimusCrates_Defensive, "Animus crates: defensive"),
            new KeyValuePair<PurchasableItemSubCategory, string>(PurchasableItemSubCategory.AnimusCrates_Tactical, "Animus crates: tactical"),
            new KeyValuePair<PurchasableItemSubCategory, string>(PurchasableItemSubCategory.AnimusCrates_Utility, "Animus crates: utility"),
            new KeyValuePair<PurchasableItemSubCategory, string>(PurchasableItemSubCategory.Resources_Ammo, "Resources: ammo"),
            new KeyValuePair<PurchasableItemSubCategory, string>(PurchasableItemSubCategory.Resources_Support, "Resources: support"),
            new KeyValuePair<PurchasableItemSubCategory, string>(PurchasableItemSubCategory.Resources_Materials, "Resources: materials"),
            new KeyValuePair<PurchasableItemSubCategory, string>(PurchasableItemSubCategory.Mods_Offensive, "Mods: offensive"),
            new KeyValuePair<PurchasableItemSubCategory, string>(PurchasableItemSubCategory.Mods_Relic, "Mods: relics"),
            new KeyValuePair<PurchasableItemSubCategory, string>(PurchasableItemSubCategory.Other_Basic, "Other items"),
        };

        // Quest and unique items are deliberately not listed.
        public static int IndexOf(PurchasableItemSubCategory c)
        {
            for (int i = 0; i < All.Length; i++) if (All[i].Key == c) return i;
            return -1;
        }
    }

    internal static class Patches
    {
        [HarmonyPostfix, HarmonyPatch(typeof(FabricatorModule), "Awake")]
        private static void ModuleAwake(FabricatorModule __instance) => TierSelection.For(__instance);

        // The item being checked (the check itself only receives a guid, and composite weapons share one).
        private static CarryableObject pending;

        [HarmonyPrefix, HarmonyPatch(typeof(CarryableFactoryLogic), "TryAutoRecycle")]
        private static void BeforeTryAutoRecycle(CarryableObject obj) { pending = obj; }

        [HarmonyPostfix, HarmonyPatch(typeof(CarryableFactoryLogic), "TryAutoRecycle")]
        private static void AfterTryAutoRecycle() { pending = null; }

        // The game only auto-recycles items on the fabricator prefab's list (alloy clusters).
        // Extend it with the chosen items, behind the same fabricator-level check.
        [HarmonyPostfix, HarmonyPatch(typeof(CarryableFactoryLogic), nameof(CarryableFactoryLogic.CanAutoRecycleItem))]
        private static void CanAutoRecycle(CarryableFactoryLogic __instance, GUIDUnion guid, ref bool __result)
        {
            if (__result) return;
            try
            {
                var fab = __instance.Fabricator;
                if (fab == null || !fab.CanAutoRecycleOnTier(fab.CurrentTier)) return;
                if (!ModdingUtils.IsCurrentSessionModded()) return;

                // Only the fabricator's controller decides, so clients don't each request a recycle.
                var pun = __instance.GetComponent<CarryableFactoryLogicPUN>();
                if (pun == null || !pun.photonView.AmController) return;

                // Anything arriving while a print is in progress is the freshly made item: leave it alone.
                // Taking it out and putting it back in afterwards recycles it normally.
                if (__instance.PrintState != CarryableFactoryProcessState.Inactive) return;

                var sel = TierSelection.For(fab);
                if (CarryableFactoryUtils.IsBlankCrate(guid))
                {
                    __result = (sel.Flags & TierSelection.RecycleBlank) != 0;
                    return;
                }

                // Composite weapons are identified by the weapon they hold, not by the shared crate.
                var lookup = guid;
                if (pending is CompositeWeaponBuildBox weaponBox && pending.assetGuid == guid) lookup = weaponBox.WeaponDataRef.AssetGuid;

                if (!Catalog.TryGet(lookup, out var key, out var rank, out var ranked) || !sel.Keys.Contains(key)) return;
                // Ranked items (Mk1-3) are only recycled at the ranks that are ticked.
                if (ranked && rank >= 1 && !sel.Has(rank)) return;
                __result = true;
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning("Auto-recycle check failed: " + ex.Message);
            }
        }

        private static int vanillaTabCount = 4;
        private const string HeaderName = "AutoRecycleTiersHeader";
        private const string PanelName = "AutoRecycleTiersTab";

        [HarmonyPrefix, HarmonyPatch(typeof(FabricatorTerminal), "OnTabSelected")]
        private static bool TabSelected(int tabIndex) => tabIndex < vanillaTabCount;

        [HarmonyPostfix, HarmonyPatch(typeof(FabricatorTerminal), "SetupNewTabs")]
        private static void SetupTabs(FabricatorTerminal __instance)
        {
            try
            {
                var tabs = (TabsRibbon)AccessTools.Field(typeof(FabricatorTerminal), "tabs").GetValue(__instance);
                if (tabs == null) return;
                SetupPage(tabs, __instance.UIDoc.rootVisualElement, __instance.Fabricator);
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError("Could not set up the auto-recycle page: " + ex);
            }
        }

        private static void SetupPage(TabsRibbon tabs, VisualElement root, FabricatorModule fab)
        {
            // Like the recycling itself, the page only exists while the session is marked as a session mod.
            bool unlocked = fab.CanAutoRecycleOnTier(fab.CurrentTier) && ModdingUtils.IsCurrentSessionModded();
            var header = tabs.Headers.Find(h => h.name == HeaderName);
            if (header != null)
            {
                header.style.display = unlocked ? DisplayStyle.Flex : DisplayStyle.None;
                return;
            }
            if (!unlocked) return;
            var container = tabs.TabContainer ?? root.Q("RecycleTab")?.parent;
            if (container == null) return;
            // Keep panel positions in step with header positions.
            while (container.childCount < tabs.Headers.Count)
            {
                var filler = new VisualElement();
                filler.style.display = DisplayStyle.None;
                container.Add(filler);
            }
            if (container.childCount != tabs.Headers.Count) return;
            vanillaTabCount = tabs.Headers.Count;

            var selection = TierSelection.For(fab);

            header = new Label("AUTO RECYCLE") { name = HeaderName };
            var sibling = root.Q("Fabricator_Tab_Upgrade_Ribbon");
            if (sibling != null)
                foreach (var cls in sibling.GetClasses())
                    if (cls != "tabs-header__selected") header.AddToClassList(cls);

            // Layout: settings in a narrow column on the left, the item list filling the rest of the page on the right.
            var panel = new VisualElement { name = PanelName };
            panel.style.display = DisplayStyle.None;
            panel.style.flexDirection = FlexDirection.Row;
            panel.style.flexGrow = 1;
            panel.style.paddingLeft = panel.style.paddingRight = 32;
            panel.style.paddingTop = panel.style.paddingBottom = 16;

            var side = new VisualElement();
            side.style.width = 380;
            side.style.flexShrink = 0;
            side.style.marginRight = 32;
            panel.Add(side);

            var rankToggles = new Toggle[3];
            var itemToggles = new Dictionary<string, Toggle>();
            Toggle blankToggle = null;

            void Commit()
            {
                int flags = 0;
                for (int i = 0; i < 3; i++) if (rankToggles[i].value) flags |= 1 << i;
                if (blankToggle.value) flags |= TierSelection.RecycleBlank;
                selection.Request(flags, itemToggles.Where(kv => kv.Value.value).Select(kv => kv.Key));
            }

            side.Add(MakeLabel("AUTO RECYCLE", 30));
            side.Add(MakeLabel("Ticked items are recycled as soon as they are put into the fabricator. Items it has just made are never recycled automatically. Changes here last for this run; set your defaults in Void Manager (F5).", 15));

            side.Add(MakeLabel("Ranks to recycle", 20));
            side.Add(MakeLabel("Applies to items that come in three ranks.", 14));
            var rankNames = new[] { "Rank 1  (Mk I / Small)", "Rank 2  (Mk II / Medium)", "Rank 3  (Mk III / Large)" };
            for (int i = 0; i < 3; i++)
            {
                var t = StyleToggle(new Toggle(rankNames[i]) { value = (selection.Flags & (1 << i)) != 0 });
                t.RegisterValueChangedCallback(_ => Commit());
                rankToggles[i] = t;
                side.Add(t);
            }

            var blankTitle = MakeLabel("Blank crates", 20);
            blankTitle.style.marginTop = 16;
            side.Add(blankTitle);
            blankToggle = StyleToggle(new Toggle("Recycle blank crates") { value = (selection.Flags & TierSelection.RecycleBlank) != 0 });
            blankToggle.RegisterValueChangedCallback(_ => Commit());
            side.Add(blankToggle);

            var selTitle = MakeLabel("Items", 20);
            selTitle.style.marginTop = 16;
            side.Add(selTitle);
            void SetAll(bool on)
            {
                foreach (var t in itemToggles.Values) t.SetValueWithoutNotify(on);
                Commit();
            }
            var buttons = new VisualElement();
            buttons.style.flexDirection = FlexDirection.Row;
            buttons.Add(StyleButton(new Button(() => SetAll(true)) { text = "Select all" }));
            buttons.Add(StyleButton(new Button(() => SetAll(false)) { text = "Unselect all" }));
            side.Add(buttons);

            var list = new ScrollView();
            list.style.flexGrow = 1;
            list.style.flexShrink = 1;
            list.style.minHeight = 300;
            list.style.maxHeight = 780;
            VisualElement row = null;
            PurchasableItemSubCategory? lastCategory = null;
            foreach (var entry in Catalog.Entries)
            {
                if (lastCategory != entry.Category)
                {
                    lastCategory = entry.Category;
                    int g = Groups.IndexOf(entry.Category);
                    var heading = MakeLabel(g >= 0 ? Groups.All[g].Value : "Other", 20);
                    heading.style.marginTop = list.childCount == 0 ? 0 : 14;
                    heading.style.paddingBottom = 4;
                    heading.style.borderBottomWidth = 1;
                    heading.style.borderBottomColor = new Color(1f, 1f, 1f, 0.25f);
                    list.Add(heading);
                    row = new VisualElement();
                    row.style.flexDirection = FlexDirection.Row;
                    row.style.flexWrap = Wrap.Wrap;
                    list.Add(row);
                }
                var t = StyleToggle(new Toggle(entry.Ranked ? entry.Name + "  (ranked)" : entry.Name) { value = selection.Keys.Contains(entry.Key) });
                t.style.width = Length.Percent(33);
                t.RegisterValueChangedCallback(_ => Commit());
                itemToggles[entry.Key] = t;
                row.Add(t);
            }
            panel.Add(list);

            selection.Changed += () =>
            {
                for (int i = 0; i < 3; i++) rankToggles[i].SetValueWithoutNotify((selection.Flags & (1 << i)) != 0);
                blankToggle.SetValueWithoutNotify((selection.Flags & TierSelection.RecycleBlank) != 0);
                foreach (var kv in itemToggles) kv.Value.SetValueWithoutNotify(selection.Keys.Contains(kv.Key));
            };

            container.Add(panel);
            tabs.AddHeader(header);
        }

        private static Label MakeLabel(string text, int size)
        {
            var l = new Label(text);
            l.style.color = Color.white;
            l.style.fontSize = size;
            l.style.whiteSpace = WhiteSpace.Normal;
            l.style.marginBottom = 8;
            return l;
        }

        // Checkbox with its label on the left filling the row, so every row lines up.
        private static Toggle StyleToggle(Toggle t)
        {
            t.style.marginLeft = 0;
            t.style.marginTop = t.style.marginBottom = 2;
            var label = t.Q<Label>();
            if (label != null)
            {
                label.style.color = Color.white;
                label.style.fontSize = 15;
                label.style.flexGrow = 1;
                label.style.minWidth = 0;
                label.style.width = StyleKeyword.Auto;
                label.style.whiteSpace = WhiteSpace.Normal;
            }
            return t;
        }

        private static Button StyleButton(Button b)
        {
            b.style.color = Color.white;
            b.style.fontSize = 15;
            b.style.marginLeft = 0;
            b.style.marginRight = 8;
            b.style.paddingLeft = b.style.paddingRight = 14;
            b.style.paddingTop = b.style.paddingBottom = 6;
            b.style.backgroundColor = new Color(0.1f, 0.3f, 0.26f, 0.9f);
            b.style.borderTopWidth = b.style.borderBottomWidth = b.style.borderLeftWidth = b.style.borderRightWidth = 1;
            var edge = new Color(1f, 1f, 1f, 0.35f);
            b.style.borderTopColor = b.style.borderBottomColor = b.style.borderLeftColor = b.style.borderRightColor = edge;
            return b;
        }
    }
}
