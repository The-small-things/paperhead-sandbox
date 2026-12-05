using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace PaperheadSandbox
{
    /// A flat grid arena built at runtime high above the loaded level, with its own navmesh.
    public static class Arena
    {
        public const float HalfSize = 60f;
        public static readonly Color FloorColor = new Color(0.62f, 0.60f, 0.55f);
        public static readonly Color WallColor = new Color(0.36f, 0.35f, 0.33f);
        public static readonly Color BlockColor = new Color(0.75f, 0.72f, 0.66f);
        public static readonly Color CrateColor = new Color(0.72f, 0.50f, 0.28f);

        public static bool Exists => _root != null;
        public static Vector3 Origin { get; private set; }
        public static Vector3 SpawnPoint => Origin + new Vector3(0f, 1.5f, -20f);

        private static GameObject _root;
        private static int _layer;
        private static Material _template;
        private static Texture2D _grid;
        private static readonly Dictionary<Color, Material> Materials = new Dictionary<Color, Material>();
        private static readonly List<NavMeshDataInstance> NavInstances = new List<NavMeshDataInstance>();
        private static readonly List<NavMeshData> NavDatas = new List<NavMeshData>();
        private static float _navDueAt = -1f;

        public static void Build()
        {
            var player = Game.Player;
            if (player == null) return;
            if (Exists)
            {
                Return();
                return;
            }

            FindGround(player);
            Origin = player.transform.position + Vector3.up * 600f;
            _root = new GameObject("SandboxArena");
            _root.transform.position = Origin;

            Static("Floor", new Vector3(HalfSize * 2, 2, HalfSize * 2), new Vector3(0, -1, 0), FloorColor);
            Static("Wall N", new Vector3(HalfSize * 2, 8, 1), new Vector3(0, 4, HalfSize), WallColor);
            Static("Wall S", new Vector3(HalfSize * 2, 8, 1), new Vector3(0, 4, -HalfSize), WallColor);
            Static("Wall E", new Vector3(1, 8, HalfSize * 2), new Vector3(HalfSize, 4, 0), WallColor);
            Static("Wall W", new Vector3(1, 8, HalfSize * 2), new Vector3(-HalfSize, 4, 0), WallColor);

            BuildNav();
            Cheats.SunLight = Plugin.ArenaLight.Value;
            Return();
            Plugin.Log.LogInfo("Arena built at " + Origin + " on layer " + LayerMask.LayerToName(_layer)
                               + ", shader " + (_template != null ? _template.shader.name : "none")
                               + ", navmeshes " + NavInstances.Count);
        }

        public static void Return()
        {
            Game.FreePlayer();
            Game.Teleport(SpawnPoint);
            Game.FaceNorth();
        }

        public static void Dispose()
        {
            ClearNav();
            if (_root != null) Object.Destroy(_root);
            _root = null;
            _template = null;
            Materials.Clear();
            _navDueAt = -1f;
        }

        private static float _stuckSince = -1f;

        /// A level script that fires late could switch walking off again, with nothing left to switch it back.
        private static void WatchWalking()
        {
            var input = Exists && Game.Playing ? Game.Input : null;
            if (input == null || input.WASDEnabled)
            {
                _stuckSince = -1f;
                return;
            }
            if (_stuckSince < 0f) _stuckSince = Time.unscaledTime;
            // Longer than any knockback, which also takes walking away for a moment.
            if (Time.unscaledTime - _stuckSince < 4f) return;
            _stuckSince = -1f;
            Game.FreePlayer();
        }

        public static void Tick()
        {
            WatchWalking();
            if (_navDueAt >= 0f && Time.unscaledTime >= _navDueAt)
            {
                _navDueAt = -1f;
                if (Exists) BuildNav();
            }
        }

        public static void NavDirty()
        {
            if (Exists) _navDueAt = Time.unscaledTime + 0.5f;
        }

        /// A box with a collider, on the same layer as the level's floor, textured with a 2m grid.
        public static GameObject MakeBox(string name, Vector3 size, Color color)
        {
            if (_layer == 0 && Game.Player != null) FindGround(Game.Player);
            var go = new GameObject(name) { layer = _layer };
            go.AddComponent<MeshFilter>().sharedMesh = BoxMesh(size);
            go.AddComponent<MeshRenderer>().sharedMaterial = MaterialFor(color);
            go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        private static void Static(string name, Vector3 size, Vector3 offset, Color color)
        {
            var go = MakeBox(name, size, color);
            go.transform.SetParent(_root.transform, false);
            go.transform.localPosition = offset;
        }

        private static void FindGround(PPRHD_player_locomotion_rb player)
        {
            var hits = Physics.RaycastAll(player.transform.position + Vector3.up, Vector3.down, 30f, player.whatIsGround, QueryTriggerInteraction.Ignore);
            foreach (var hit in hits.OrderBy(h => h.distance))
            {
                if (hit.transform.IsChildOf(player.transform)) continue;
                _layer = hit.collider.gameObject.layer;
                var renderer = hit.collider.GetComponentInChildren<MeshRenderer>();
                if (renderer != null && _template == null) _template = renderer.sharedMaterial;
                return;
            }
            _layer = 0;
        }

        private static Material MaterialFor(Color color)
        {
            Material material;
            if (Materials.TryGetValue(color, out material) && material != null) return material;

            var unlit = Shader.Find("HDRP/Unlit");
            if (unlit != null)
            {
                material = new Material(unlit);
                material.SetTexture("_UnlitColorMap", Grid());
                material.SetColor("_UnlitColor", color);
            }
            else
            {
                if (_template == null)
                    _template = Resources.FindObjectsOfTypeAll<Material>().FirstOrDefault(m => m.shader != null && m.shader.name.StartsWith("HDRP/Lit"));
                material = _template != null ? new Material(_template) : new Material(Shader.Find("Sprites/Default"));
                material.mainTexture = Grid();
                if (material.HasProperty("_BaseColorMap")) material.SetTexture("_BaseColorMap", Grid());
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            }
            _template = _template ?? material;
            Materials[color] = material;
            return material;
        }

        private static Texture2D Grid()
        {
            if (_grid != null) return _grid;
            const int n = 128;
            _grid = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 };
            var pixels = new Color32[n * n];
            var random = new System.Random(7);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                bool line = x < 2 || y < 2 || x >= n - 2 || y >= n - 2;
                byte v = line ? (byte)70 : (byte)(225 + random.Next(-12, 13));
                pixels[y * n + x] = new Color32(v, v, v, 255);
            }
            _grid.SetPixels32(pixels);
            _grid.Apply(true);
            _grid.hideFlags = HideFlags.HideAndDontSave;
            return _grid;
        }

        /// Box mesh whose texture repeats every 2 metres, whatever the box size.
        private static Mesh BoxMesh(Vector3 size)
        {
            var h = size * 0.5f;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            Action<Vector3, Vector3, Vector3> face = (normal, right, up) =>
            {
                var centre = Vector3.Scale(normal, h);
                var r = Vector3.Scale(right, h);
                var u = Vector3.Scale(up, h);
                int start = vertices.Count;
                vertices.Add(centre - r - u); vertices.Add(centre - r + u); vertices.Add(centre + r + u); vertices.Add(centre + r - u);
                float w = r.magnitude, t = u.magnitude;
                uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(0, t)); uvs.Add(new Vector2(w, t)); uvs.Add(new Vector2(w, 0));
                for (int i = 0; i < 4; i++) normals.Add(normal);
                triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            };
            face(Vector3.up, Vector3.right, Vector3.forward);
            face(Vector3.down, Vector3.right, Vector3.back);
            face(Vector3.forward, Vector3.left, Vector3.up);
            face(Vector3.back, Vector3.right, Vector3.up);
            face(Vector3.right, Vector3.forward, Vector3.up);
            face(Vector3.left, Vector3.back, Vector3.up);
            var mesh = new Mesh { name = "SandboxBox" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void ClearNav()
        {
            foreach (var instance in NavInstances)
                if (instance.valid) instance.Remove();
            NavInstances.Clear();
            foreach (var data in NavDatas)
                if (data != null) Object.Destroy(data);
            NavDatas.Clear();
        }

        /// Builds one navmesh per enemy size from the arena floor, walls and placed (non-physics) blocks.
        private static void BuildNav()
        {
            var sources = new List<NavMeshBuildSource>();
            foreach (Transform child in _root.transform) AddSource(sources, child.gameObject);
            SandboxObject.Prune();
            foreach (var o in SandboxObject.All)
                if (o.IsBlock && o.gameObject.activeInHierarchy && o.GetComponent<Rigidbody>() == null) AddSource(sources, o.gameObject);

            var bounds = new Bounds(Origin + Vector3.up * 25f, new Vector3(HalfSize * 2 + 4, 70f, HalfSize * 2 + 4));
            var old = NavInstances.ToList();
            var oldData = NavDatas.ToList();
            NavInstances.Clear();
            NavDatas.Clear();
            foreach (var instance in old)
                if (instance.valid) instance.Remove();
            for (int i = 0; i < NavMesh.GetSettingsCount(); i++)
            {
                var settings = NavMesh.GetSettingsByIndex(i);
                var data = new NavMeshData(settings.agentTypeID);
                NavMeshBuilder.UpdateNavMeshData(data, settings, sources, bounds);
                NavInstances.Add(NavMesh.AddNavMeshData(data));
                NavDatas.Add(data);
            }
            foreach (var data in oldData)
                if (data != null) Object.Destroy(data);
        }

        private static void AddSource(List<NavMeshBuildSource> sources, GameObject go)
        {
            var box = go.GetComponent<BoxCollider>();
            if (box == null) return;
            sources.Add(new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Box,
                transform = Matrix4x4.TRS(go.transform.TransformPoint(box.center), go.transform.rotation, Vector3.one),
                size = Vector3.Scale(box.size, go.transform.lossyScale),
                area = 0
            });
        }
    }
}
