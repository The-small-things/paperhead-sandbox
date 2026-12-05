using System.Linq;
using AI.Agents;
using UnityEngine;

namespace PaperheadSandbox
{
    /// The spawner arm: place, move and alter things at the crosshair.
    public static class SpawnArm
    {
        public enum Mode { Spawn, Move, Alter }

        public static bool On { get; private set; }
        public static Mode Current = Mode.Spawn;
        public static Item Selected;
        public static float Yaw;
        public static bool Snap = true;
        public static SandboxObject Aimed { get; private set; }

        private static GameObject _marker;
        private static SandboxObject _held;
        private static float _holdDistance;
        private static Vector3 _holdOffset;
        private static readonly System.Collections.Generic.List<GameObject> History = new System.Collections.Generic.List<GameObject>();

        public static void Toggle() => Set(!On);

        public static void Set(bool on)
        {
            if (on == On) return;
            if (on && !Sandbox.Enable()) return;
            On = on;
            var weapons = PPRHD_player_weapon_manager.Instance;
            if (weapons != null) weapons.SwitchWeaponState(!on);
            if (!on)
            {
                Release();
                HideMarker();
                Aimed = null;
            }
        }

        public static void Forget()
        {
            On = false;
            _held = null;
            _marker = null;
            Preview.Forget();
            Selected = null;
            Aimed = null;
            History.Clear();
        }

        public static void Select(Item item)
        {
            Selected = item;
            Current = Mode.Spawn;
            HideMarker();
        }

        public static void Tick()
        {
            if (!On || !Game.Playing) { HideMarker(); return; }
            var camera = Camera.main;
            if (camera == null) return;

            if (Input.GetKeyDown(KeyCode.Alpha1)) SetMode(Mode.Spawn);
            if (Input.GetKeyDown(KeyCode.Alpha2)) SetMode(Mode.Move);
            if (Input.GetKeyDown(KeyCode.Alpha3)) SetMode(Mode.Alter);
            if (Input.GetKeyDown(KeyCode.G)) Snap = !Snap;
            if (Input.GetKeyDown(KeyCode.Z)) Undo();

            if (Selected == null) Selected = Catalog.In(Catalog.Enemies).FirstOrDefault() ?? Catalog.All.FirstOrDefault();

            Vector3 point, normal;
            float distance;
            Aimed = Aim(camera, out point, out normal, out distance);
            float wheel = Input.mouseScrollDelta.y;
            int step = wheel > 0.01f ? 1 : wheel < -0.01f ? -1 : 0;

            if (Input.GetKeyDown(KeyCode.X) && Aimed != null && Aimed != _held)
            {
                SandboxObject.Remove(Aimed.gameObject);
                Aimed = null;
                return;
            }

            switch (Current)
            {
                case Mode.Spawn: TickSpawn(point, normal, step); break;
                case Mode.Move: TickMove(camera, point, distance, step); break;
                case Mode.Alter: TickAlter(step); break;
            }
        }

        private static void SetMode(Mode mode)
        {
            Release();
            HideMarker();
            Current = mode;
        }

        private static void TickSpawn(Vector3 point, Vector3 normal, int step)
        {
            if (Selected == null) return;
            if (step != 0)
            {
                var list = Catalog.In(Selected.Category);
                int index = list.FindIndex(i => i.Id == Selected.Id);
                if (list.Count > 0) Select(list[(index - step + list.Count) % list.Count]);
            }
            if (Input.GetKeyDown(KeyCode.R)) Yaw = (Yaw + 45f) % 360f;

            var position = Placement(Selected, point, normal);
            var camera = Camera.main;
            Quaternion facing = Quaternion.Euler(0f, Yaw, 0f);
            if (Selected.Category != Catalog.Blocks && camera != null)
            {
                // Paper enemies and props are flat, so the preview turns to face you.
                var toCamera = camera.transform.position - position;
                toCamera.y = 0f;
                if (toCamera.sqrMagnitude > 0.01f) facing = Quaternion.LookRotation(toCamera) * Quaternion.Euler(0f, Yaw, 0f);
            }
            if (Preview.Show(Selected, position, facing)) HideDot();
            else ShowMarker(position);
            if (Input.GetMouseButtonDown(0))
            {
                var go = Selected.Spawn(position, facing);
                if (go != null) History.Add(go);
            }
        }

        private static Vector3 Placement(Item item, Vector3 point, Vector3 normal)
        {
            Vector3 position;
            if (item.Category == Catalog.Blocks)
            {
                var half = Quaternion.Euler(0f, Yaw, 0f) * (item.Size * 0.5f);
                float push = Mathf.Abs(normal.x * half.x) + Mathf.Abs(normal.y * item.Size.y * 0.5f) + Mathf.Abs(normal.z * half.z);
                position = point + normal * push;
            }
            else
            {
                float lift = item.Category == Catalog.Pickups ? 0.8f : item.Category == Catalog.Objects ? 0.6f : 0.1f;
                position = point + normal * 0.3f + Vector3.up * lift;
            }
            if (Snap)
            {
                position.x = Mathf.Round(position.x * 2f) * 0.5f;
                position.z = Mathf.Round(position.z * 2f) * 0.5f;
            }
            return position;
        }

        private static void TickMove(Camera camera, Vector3 point, float distance, int step)
        {
            if (_held == null)
            {
                if (Input.GetMouseButtonDown(0) && Aimed != null)
                {
                    _held = Aimed;
                    _holdDistance = distance;
                    _holdOffset = _held.transform.position - point;
                    FreezeState.Set(_held.gameObject, FreezeState.Reason.Held, true);
                }
                return;
            }
            _holdDistance = Mathf.Clamp(_holdDistance + step * 1.5f, 1.5f, 100f);
            var target = camera.transform.position + camera.transform.forward * _holdDistance + _holdOffset;
            if (Snap) target = new Vector3(Mathf.Round(target.x * 2f) * 0.5f, Mathf.Round(target.y * 4f) * 0.25f, Mathf.Round(target.z * 2f) * 0.5f);
            Place(_held, target);
            if (Input.GetKeyDown(KeyCode.R)) _held.transform.Rotate(0f, 45f, 0f, Space.World);
            if (Input.GetKeyDown(KeyCode.T)) _held.transform.Rotate(15f, 0f, 0f, Space.Self);
            if (Input.GetMouseButtonDown(1))
            {
                _held.SetFrozen(true);
                Release();
            }
            else if (!Input.GetMouseButton(0)) Release();
        }

        private static void Place(SandboxObject o, Vector3 position)
        {
            o.transform.position = position;
            var body = o.GetComponent<Rigidbody>();
            if (body != null) body.position = position;
        }

        private static void Release()
        {
            if (_held == null) return;
            var held = _held;
            _held = null;
            Physics.SyncTransforms();
            FreezeState.Set(held.gameObject, FreezeState.Reason.Held, false);
            if (held.IsBlock) Arena.NavDirty();
        }

        private static void TickAlter(int step)
        {
            var o = Aimed;
            if (o == null) return;
            bool changed = false;
            if (Input.GetMouseButtonDown(0)) { o.SetFrozen(!o.Frozen); Game.Message(o.Frozen ? "FROZEN" : "UNFROZEN"); }
            if (Input.GetMouseButtonDown(1)) { SandboxObject.Remove(o.gameObject); Aimed = null; return; }
            if (step != 0)
            {
                var scale = o.transform.localScale * (step > 0 ? 1.15f : 1f / 1.15f);
                if (scale.magnitude > 0.2f && scale.magnitude < 40f) { o.transform.localScale = scale; changed = true; }
            }
            if (Input.GetKeyDown(KeyCode.R)) { o.transform.Rotate(0f, 15f, 0f, Space.World); changed = true; }
            if (Input.GetKeyDown(KeyCode.T)) { o.transform.Rotate(15f, 0f, 0f, Space.Self); changed = true; }
            if (Input.GetKeyDown(KeyCode.C)) Duplicate(o);
            if (changed && o.IsBlock) Arena.NavDirty();
        }

        private static void Duplicate(SandboxObject o)
        {
            var item = o.Id == null ? null : Catalog.Find(o.Category, o.Id);
            if (item == null) { Game.Message("CAN'T COPY THIS"); return; }
            var offset = o.IsBlock ? Vector3.up * (item.Size.y * o.transform.localScale.y) : Vector3.right * 1.5f;
            var rotation = o.IsBlock ? Quaternion.identity : Quaternion.Euler(0f, o.transform.eulerAngles.y, 0f);
            var go = item.Spawn(o.transform.position + offset, rotation);
            if (go == null) return;
            if (o.IsBlock) go.transform.rotation = o.transform.rotation;
            go.transform.localScale = o.transform.localScale;
            History.Add(go);
        }

        private static void Undo()
        {
            while (History.Count > 0)
            {
                var go = History[History.Count - 1];
                History.RemoveAt(History.Count - 1);
                if (go == null || !go.activeInHierarchy || go.GetComponent<SandboxObject>() == null) continue;
                SandboxObject.Remove(go);
                return;
            }
        }

        /// Returns the editable object under the crosshair, plus where the crosshair lands.
        private static SandboxObject Aim(Camera camera, out Vector3 point, out Vector3 normal, out float distance)
        {
            var ray = new Ray(camera.transform.position, camera.transform.forward);
            var player = Game.Player;
            var hits = Physics.RaycastAll(ray, 150f, ~0, QueryTriggerInteraction.Collide);
            foreach (var hit in hits.OrderBy(h => h.distance))
            {
                var t = hit.collider.transform;
                if (player != null && t.IsChildOf(player.transform)) continue;
                if (hit.distance < 0.4f) continue;
                if (_held != null && t.IsChildOf(_held.transform)) continue;

                var tag = t.GetComponentInParent<SandboxObject>();
                if (tag == null)
                {
                    var agent = t.GetComponentInParent<AIAgent>();
                    if (agent != null) tag = SandboxObject.Tag(agent.gameObject, Catalog.Enemies, agent.EnemyType.ToString());
                }
                if (tag == null && hit.collider.isTrigger) continue;
                if (tag == null)
                {
                    var body = hit.collider.attachedRigidbody;
                    if (body != null) tag = SandboxObject.Tag(body.gameObject, "Level object", null);
                }
                point = hit.point;
                normal = hit.normal;
                distance = hit.distance;
                return tag;
            }
            distance = 12f;
            point = ray.GetPoint(distance);
            normal = Vector3.up;
            return null;
        }

        private static void ShowMarker(Vector3 position)
        {
            if (_marker == null)
            {
                _marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                _marker.name = "SandboxMarker";
                Object.DestroyImmediate(_marker.GetComponent<Collider>());
                var box = Arena.MakeBox("tmp", Vector3.one, new Color(0.2f, 0.9f, 1f));
                _marker.GetComponent<Renderer>().sharedMaterial = box.GetComponent<Renderer>().sharedMaterial;
                Object.Destroy(box);
                box.SetActive(false);
                _marker.transform.localScale = Vector3.one * 0.25f;
            }
            _marker.SetActive(true);
            _marker.transform.position = position;
            var camera = Camera.main;
            if (camera != null)
                _marker.transform.localScale = Vector3.one * Mathf.Max(0.15f, Vector3.Distance(camera.transform.position, position) * 0.012f);
        }

        private static void HideMarker()
        {
            HideDot();
            Preview.Hide();
        }

        private static void HideDot()
        {
            if (_marker != null) _marker.SetActive(false);
        }
    }
}
