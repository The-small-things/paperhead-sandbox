using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace PaperheadSandbox
{
    public class Item
    {
        public string Category;
        public string Id;
        public string Label;
        public Vector3 Size = Vector3.one;
        /// What the spawner arm's see-through preview is made from; null for blocks, which build their own.
        public GameObject Prefab;
        public Func<Vector3, Quaternion, GameObject> Create;

        public GameObject Spawn(Vector3 position, Quaternion rotation)
        {
            try
            {
                var go = Create(position, rotation);
                if (go == null) return null;
                SandboxObject.Tag(go, Category, Id);
                if (Category == Catalog.Blocks) Arena.NavDirty();
                return go;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Could not spawn " + Category + "/" + Id + ": " + e);
                return null;
            }
        }
    }

    /// Everything the spawner arm can place, gathered from the game's own data.
    public static class Catalog
    {
        public const string Enemies = "Enemies";
        public const string Blocks = "Blocks";
        public const string Objects = "Objects";
        public const string Pickups = "Pickups";
        public const string Props = "Level props";

        public static readonly string[] Categories = { Enemies, Blocks, Objects, Pickups, Props };

        private static List<Item> _items;

        public static void Invalidate() => _items = null;

        public static List<Item> All => _items ?? (_items = Build());

        public static List<Item> In(string category) => All.Where(i => i.Category == category).ToList();

        public static Item Find(string category, string id) => All.FirstOrDefault(i => i.Category == category && i.Id == id);

        private static List<Item> Build()
        {
            var items = new List<Item>();
            AddBlocks(items);
            var data = PPRHD_Game.Data;
            var used = new HashSet<GameObject>();
            if (data != null)
            {
                foreach (var entry in data.EnemyArchetypesList)
                {
                    if (entry == null || entry.EnemyPrefab == null) continue;
                    var type = entry.EnemyType;
                    used.Add(entry.EnemyPrefab);
                    if (items.Any(i => i.Category == Enemies && i.Id == type.ToString())) continue;
                    items.Add(new Item
                    {
                        Category = Enemies, Id = type.ToString(), Label = Ui.Pretty(type.ToString()), Prefab = entry.EnemyPrefab,
                        Create = (p, r) =>
                        {
                            var manager = UnityEngine.Object.FindObjectOfType<PPRHD_EnemyManager>();
                            var agent = manager == null ? null : manager.SpawnEnemy(type, p, r);
                            if (agent == null) return null;
                            agent.RunDefaultState();
                            if (Cheats.FreezeEnemies) FreezeState.Set(agent.GameObject, FreezeState.Reason.AllEnemies, true);
                            return agent.GameObject;
                        }
                    });
                }
                foreach (var pair in data.SpawnableObjects)
                {
                    if (pair.Value == null) continue;
                    var prefab = pair.Value;
                    used.Add(prefab);
                    items.Add(new Item { Category = Objects, Id = pair.Key.ToString(), Label = Ui.Pretty(pair.Key.ToString()), Prefab = prefab, Create = (p, r) => Instantiate(prefab, p, r) });
                }
                foreach (var pair in data.PickUpArchetypes)
                {
                    if (pair.Value == null) continue;
                    var type = pair.Key;
                    used.Add(pair.Value);
                    items.Add(new Item
                    {
                        Category = Pickups, Id = type.ToString(), Label = Ui.Pretty(type.ToString()), Prefab = pair.Value,
                        Create = (p, r) =>
                        {
                            var game = PPRHD_Game.Instance;
                            var pickup = game == null ? null : game.SpawnPickup(type, p);
                            return pickup == null ? null : pickup.gameObject;
                        }
                    });
                }
            }
            AddProps(items, used);
            return items;
        }

        /// Prefabs the game knows how to recreate from a save: doors, jump pads, machines and so on.
        private static void AddProps(List<Item> items, HashSet<GameObject> used)
        {
            try
            {
                var container = Game.Resolve<Saves.IToBeSavedContainer>() as Saves.ToBeSavedContainer;
                if (container == null) return;
                var list = AccessTools.Field(typeof(Saves.ToBeSavedContainer), "objectsInfo").GetValue(container) as IEnumerable;
                var props = new List<Item>();
                foreach (Saves.ToBeSavedContainer.Info info in list)
                {
                    if (info == null || info.Obj == null) continue;
                    var prefab = info.Obj.gameObject;
                    if (used.Contains(prefab) || prefab.GetComponent<AI.Agents.AIAgent>() != null) continue;
                    props.Add(new Item { Category = Props, Id = info.Id.ToString(), Label = prefab.name, Prefab = prefab, Create = (p, r) => Instantiate(prefab, p, r) });
                }
                items.AddRange(props.OrderBy(i => i.Label));
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Level props unavailable: " + e.Message);
            }
        }

        private static GameObject Instantiate(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            var container = Game.Container;
            var go = container != null
                ? container.InstantiatePrefab(prefab, position, rotation, null)
                : UnityEngine.Object.Instantiate(prefab, position, rotation);
            go.SetActive(true);
            return go;
        }

        private static void AddBlocks(List<Item> items)
        {
            Block(items, "cube", "Cube 2m", new Vector3(2, 2, 2), false, 0f);
            Block(items, "big_cube", "Cube 4m", new Vector3(4, 4, 4), false, 0f);
            Block(items, "wall", "Wall", new Vector3(8, 5, 0.5f), false, 0f);
            Block(items, "platform", "Platform", new Vector3(8, 0.5f, 8), false, 0f);
            Block(items, "ramp", "Ramp", new Vector3(5, 0.4f, 10), false, -22f);
            Block(items, "pillar", "Pillar", new Vector3(1.5f, 10, 1.5f), false, 0f);
            Block(items, "crate", "Physics crate", new Vector3(1.2f, 1.2f, 1.2f), true, 0f);
            Block(items, "beam", "Physics beam", new Vector3(4, 0.5f, 0.5f), true, 0f);
        }

        private static void Block(List<Item> items, string id, string label, Vector3 size, bool physics, float pitch)
        {
            var bounds = pitch == 0f ? size : new Vector3(size.x, size.y + Mathf.Abs(Mathf.Sin(pitch * Mathf.Deg2Rad)) * size.z, size.z);
            items.Add(new Item
            {
                Category = Blocks, Id = id, Label = label, Size = bounds,
                Create = (p, r) =>
                {
                    var go = Arena.MakeBox("Sandbox " + id, size, physics ? Arena.CrateColor : Arena.BlockColor);
                    go.transform.SetPositionAndRotation(p, r * Quaternion.Euler(pitch, 0f, 0f));
                    if (physics) go.AddComponent<Rigidbody>().mass = 20f;
                    return go;
                }
            });
        }
    }
}
