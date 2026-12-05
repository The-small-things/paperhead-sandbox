using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace PaperheadSandbox
{
    /// Saves and restores what has been placed. Layouts are plain JSON files in BepInEx/config.
    public static class Layouts
    {
        [Serializable]
        public class Entry
        {
            public string category;
            public string id;
            public float[] position;
            public float[] rotation;
            public float[] scale;
            public bool frozen;
        }

        [Serializable]
        public class Layout
        {
            public string level;
            public bool arena;
            public List<Entry> entries = new List<Entry>();
        }

        private static float[] Pack(Vector3 v) => new[] { v.x, v.y, v.z };
        private static float[] Pack(Quaternion q) => new[] { q.x, q.y, q.z, q.w };
        private static Vector3 Unpack(float[] a) => new Vector3(a[0], a[1], a[2]);

        private static string PathFor(int slot) => Path.Combine(Plugin.DataDir, "layout" + slot + ".json");

        public static string Describe(int slot)
        {
            var path = PathFor(slot);
            if (!File.Exists(path)) return "empty";
            return "saved " + File.GetLastWriteTime(path).ToString("d MMM HH:mm");
        }

        public static int Save(int slot)
        {
            var layout = new Layout { level = Game.SceneName, arena = Arena.Exists };
            var origin = Arena.Exists ? Arena.Origin : Vector3.zero;
            SandboxObject.Prune();
            foreach (var o in SandboxObject.All)
            {
                if (o.Id == null || !o.gameObject.activeInHierarchy) continue;
                var agent = o.GetComponent<AI.Agents.AIAgent>();
                if (agent != null && agent.Health != null && agent.Health.IsDead) continue;
                layout.entries.Add(new Entry
                {
                    category = o.Category, id = o.Id, position = Pack(o.transform.position - origin),
                    rotation = Pack(o.transform.rotation), scale = Pack(o.transform.localScale), frozen = o.Frozen
                });
            }
            File.WriteAllText(PathFor(slot), JsonConvert.SerializeObject(layout, Formatting.Indented));
            Plugin.Log.LogInfo("Saved " + layout.entries.Count + " objects to slot " + slot);
            return layout.entries.Count;
        }

        public static string Load(int slot)
        {
            var path = PathFor(slot);
            if (!File.Exists(path)) return "Slot " + slot + " is empty.";
            if (!Sandbox.Enable()) return "Sandbox is not available here.";
            Layout layout;
            try { layout = JsonConvert.DeserializeObject<Layout>(File.ReadAllText(path)); }
            catch (Exception e) { return "Could not read slot " + slot + ": " + e.Message; }
            if (layout == null || layout.entries == null) return "Slot " + slot + " is not a layout file.";
            if (layout.arena && !Arena.Exists) Sandbox.OpenArena();
            if (!layout.arena && (Arena.Exists || layout.level != Game.SceneName))
                return "Slot " + slot + " belongs to level " + layout.level + ", outside the arena.";

            SandboxObject.RemoveSpawned();
            var origin = layout.arena ? Arena.Origin : Vector3.zero;
            int loaded = 0;
            // Blocks first, so enemies have a floor under them.
            layout.entries.Sort((a, b) => (a.category == Catalog.Blocks ? 0 : 1).CompareTo(b.category == Catalog.Blocks ? 0 : 1));
            foreach (var entry in layout.entries)
            {
                var item = Catalog.Find(entry.category, entry.id);
                if (item == null) continue;
                var rotation = new Quaternion(entry.rotation[0], entry.rotation[1], entry.rotation[2], entry.rotation[3]);
                var spawnRotation = entry.category == Catalog.Blocks ? Quaternion.identity : rotation;
                var go = item.Spawn(origin + Unpack(entry.position), spawnRotation);
                if (go == null) continue;
                go.transform.rotation = rotation;
                go.transform.localScale = Unpack(entry.scale);
                if (entry.frozen) go.GetComponent<SandboxObject>().SetFrozen(true);
                loaded++;
            }
            Arena.NavDirty();
            return "Loaded " + loaded + " of " + layout.entries.Count + " objects.";
        }
    }
}
