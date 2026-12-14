using System;
using System.Collections.Generic;
using System.Linq;
using ResourceAssets;
using UnityEngine;
using VoidManager;
using VoidManager.CustomGUI;
using VoidManager.MPModChecks;

namespace VoidCrewAutoRecycle
{
    // Makes the mod show up in Void Manager's mod list (F5).
    public class AutoRecycleVoidPlugin : VoidPlugin
    {
        public override MultiplayerType MPType => MultiplayerType.Session;
        public override string Author => "Aalnius";
        public override string Description => "Auto-recycles chosen items when they are put into the fabricator.";
    }

    // The default selection, applied at the start of each run.
    public class DefaultsMenu : ModSettingsMenu
    {
        private HashSet<string> keys = new HashSet<string>();
        private Vector2 scroll;
        private string error;

        public override string Name() => "Auto recycle defaults";

        public override void OnOpen()
        {
            keys = Settings.ReadItems();
            error = null;
        }

        public override void Draw()
        {
            GUILayout.Label("These are the defaults each run starts with. You can still adjust them during a run on the fabricator's Auto Recycle tab (unlocked with the fabricator upgrade).");
            GUILayout.Space(6);

            GUILayout.Label("Ranks to recycle (items that come in three ranks)");
            GUILayout.BeginHorizontal();
            string[] names = { "Rank 1 (Mk I / Small)", "Rank 2 (Mk II / Medium)", "Rank 3 (Mk III / Large)" };
            for (int i = 0; i < 3; i++)
            {
                var entry = Settings.RankEntry(i);
                entry.Value = GUILayout.Toggle(entry.Value, names[i]);
            }
            GUILayout.EndHorizontal();
            Settings.RecycleBlankCrates.Value = GUILayout.Toggle(Settings.RecycleBlankCrates.Value, "Recycle blank crates");
            GUILayout.Space(6);

            List<Entry> entries;
            try { entries = Catalog.Entries; }
            catch (Exception ex) { error = "The item list is not available yet: " + ex.Message; entries = null; }
            if (entries == null) { GUILayout.Label(error); return; }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Select all", GUILayout.Width(120))) { keys = new HashSet<string>(entries.Select(e => e.Key)); Settings.WriteItems(keys); }
            if (GUILayout.Button("Unselect all", GUILayout.Width(120))) { keys.Clear(); Settings.WriteItems(keys); }
            GUILayout.EndHorizontal();

            scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(380));
            PurchasableItemSubCategory? last = null;
            int column = 0;
            bool changed = false;
            foreach (var e in entries)
            {
                if (last != e.Category)
                {
                    if (column != 0) { GUILayout.EndHorizontal(); column = 0; }
                    last = e.Category;
                    int g = Groups.IndexOf(e.Category);
                    GUILayout.Space(6);
                    GUILayout.Label("<b>" + (g >= 0 ? Groups.All[g].Value : "Other") + "</b>");
                }
                if (column == 0) GUILayout.BeginHorizontal();
                bool on = keys.Contains(e.Key);
                bool now = GUILayout.Toggle(on, e.Ranked ? e.Name + " (ranked)" : e.Name, GUILayout.Width(260));
                if (now != on) { if (now) keys.Add(e.Key); else keys.Remove(e.Key); changed = true; }
                if (++column == 2) { GUILayout.EndHorizontal(); column = 0; }
            }
            if (column != 0) GUILayout.EndHorizontal();
            GUILayout.EndScrollView();
            if (changed) Settings.WriteItems(keys);
        }
    }
}
