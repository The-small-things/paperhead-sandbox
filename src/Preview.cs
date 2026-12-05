using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace PaperheadSandbox
{
    /// A see-through, lifeless copy of the selected item, shown where the spawner arm will place it.
    public static class Preview
    {
        private static readonly Color Tint = new Color(0.55f, 0.92f, 1f, 0.55f);

        private static GameObject _root;
        private static Item _item;
        private static Material _ghost;
        private static bool _ghostFailed;
        private static readonly Dictionary<Texture, Material> Ghosts = new Dictionary<Texture, Material>();

        /// Shows the preview; false if this item has no preview (the arm then falls back to a marker).
        public static bool Show(Item item, Vector3 position, Quaternion rotation)
        {
            if (item == null) { Hide(); return false; }
            if (_item != item || _root == null) Build(item);
            if (_root == null) return false;
            _root.SetActive(true);
            _root.transform.SetPositionAndRotation(position, rotation);
            return true;
        }

        public static void Hide()
        {
            if (_root != null) _root.SetActive(false);
        }

        public static void Forget()
        {
            if (_root != null) Object.Destroy(_root);
            _root = null;
            _item = null;
        }

        private static void Build(Item item)
        {
            Forget();
            _item = item;
            GameObject model = null;
            try
            {
                if (item.Category == Catalog.Blocks)
                    model = item.Create(Vector3.zero, Quaternion.identity);
                else if (item.Prefab != null)
                    model = InactiveCopy(item.Prefab);
                if (model == null) return;

                float height = item.Category == Catalog.Blocks ? 0f : StandingHeight(model);
                Strip(model);
                _root = new GameObject("SandboxPreview");
                model.transform.SetParent(_root.transform, true);
                if (item.Category != Catalog.Blocks)
                {
                    // Prefabs can be saved away from the origin; the spawned copy's root lands on the aim point.
                    model.transform.localPosition = Vector3.zero;
                    model.transform.localRotation = Quaternion.identity;
                }
                foreach (var t in _root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 2; // Ignore Raycast
                Ghostify(model);
                model.SetActive(true);
                if (item.Category != Catalog.Blocks) Fit(item, model, height);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("No preview for " + item.Label + ": " + e.Message);
                if (model != null) Object.Destroy(model);
                if (_root != null) Object.Destroy(_root);
                _root = null;
            }
        }

        /// How tall the thing really stands, from its navmesh agent or capsule; 0 if it has neither.
        private static float StandingHeight(GameObject go)
        {
            var nav = go.GetComponentInChildren<UnityEngine.AI.NavMeshAgent>(true);
            if (nav != null && nav.height > 0.1f) return nav.height * Mathf.Abs(nav.transform.lossyScale.y);
            var capsule = go.GetComponentInChildren<CapsuleCollider>(true);
            if (capsule != null && capsule.height > 0.1f) return capsule.height * Mathf.Abs(capsule.transform.lossyScale.y);
            var controller = go.GetComponentInChildren<CharacterController>(true);
            if (controller != null && controller.height > 0.1f) return controller.height * Mathf.Abs(controller.transform.lossyScale.y);
            return 0f;
        }

        /// Scales enemies to their real height and stands everything on the aim point.
        private static void Fit(Item item, GameObject model, float height)
        {
            Bounds bounds;
            if (!VisibleBounds(model, out bounds)) return;
            if (AutoTest.Running)
            {
                Plugin.Log.LogInfo("Preview " + item.Label + ": bounds " + bounds.center.ToString("0.00") + " size " + bounds.size.ToString("0.00") + ", standing height " + height.ToString("0.00"));
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                    Plugin.Log.LogInfo("  " + r.GetType().Name + " " + PathOf(r.transform, model.transform) + " enabled " + r.enabled + " active " + r.gameObject.activeInHierarchy +
                                        " centre " + r.bounds.center.ToString("0.00") + " size " + r.bounds.size.ToString("0.00"));
            }
            if (height > 0.1f && bounds.size.y > 0.01f)
            {
                float factor = Mathf.Clamp(height / bounds.size.y, 0.02f, 50f);
                model.transform.localScale *= factor;
                if (!VisibleBounds(model, out bounds)) return;
            }
            var root = model.transform.parent;
            var shift = root.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            model.transform.position += shift;
        }

        private static bool VisibleBounds(GameObject go, out Bounds bounds)
        {
            bounds = default(Bounds);
            bool any = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r.bounds.size.sqrMagnitude < 1e-6f) continue;
                if (!any) { bounds = r.bounds; any = true; }
                else bounds.Encapsulate(r.bounds);
            }
            return any;
        }

        private static string PathOf(Transform t, Transform root)
        {
            var path = t.name;
            while (t.parent != null && t != root) { t = t.parent; path = t.name + "/" + path; }
            return path;
        }

        /// Copies a prefab without waking it up: its scripts never run, so it can't count as an enemy, play sounds and so on.
        private static GameObject InactiveCopy(GameObject prefab)
        {
            bool wasActive = prefab.activeSelf;
            prefab.SetActive(false);
            try
            {
                var copy = Object.Instantiate(prefab);
                copy.name = "SandboxPreviewModel";
                return copy;
            }
            finally
            {
                prefab.SetActive(wasActive);
            }
        }

        /// Keeps only what draws: transforms, meshes and renderers. The animator goes too: enemy animations
        /// move and scale the model's root, which would undo the fitting and send the preview flying.
        private static void Strip(GameObject go)
        {
            for (int pass = 0; pass < 4; pass++)
            {
                bool left = false;
                foreach (var c in go.GetComponentsInChildren<Component>(true))
                {
                    if (c == null || c is Transform || c is MeshFilter) continue;
                    if (c is Renderer && !(c is ParticleSystemRenderer) && !(c is TrailRenderer) && !(c is LineRenderer)) continue;
                    // Scripts first: they are what other components depend on.
                    if (pass == 0 && !(c is MonoBehaviour)) { left = true; continue; }
                    Object.DestroyImmediate(c);
                    if (c != null) left = true;
                }
                if (!left) break;
            }
        }

        private static void Ghostify(GameObject go)
        {
            foreach (var renderer in go.GetComponentsInChildren<Renderer>(true))
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                var sprite = renderer as SpriteRenderer;
                var originals = renderer.sharedMaterials;
                var replaced = new Material[originals.Length];
                for (int i = 0; i < originals.Length; i++)
                {
                    Texture texture = sprite != null && sprite.sprite != null ? sprite.sprite.texture : MainTexture(originals[i]);
                    replaced[i] = GhostFor(texture) ?? originals[i];
                }
                renderer.sharedMaterials = replaced;
            }
        }

        private static Texture MainTexture(Material m)
        {
            if (m == null) return null;
            foreach (var name in new[] { "_BaseColorMap", "_UnlitColorMap", "_MainTex", "_BaseMap", "_ColorMap" })
                if (m.HasProperty(name) && m.GetTexture(name) != null) return m.GetTexture(name);
            return null;
        }

        private static Material GhostFor(Texture texture)
        {
            var key = texture ?? Texture2D.whiteTexture;
            Material m;
            if (Ghosts.TryGetValue(key, out m) && m != null) return m;
            var template = Template();
            if (template == null) return null;
            m = new Material(template) { name = "SandboxPreviewGhost", hideFlags = HideFlags.HideAndDontSave };
            m.SetTexture("_UnlitColorMap", key);
            Ghosts[key] = m;
            return m;
        }

        /// HDRP's unlit shader switched to alpha-blended transparency, tinted ice blue.
        private static Material Template()
        {
            if (_ghost != null || _ghostFailed) return _ghost;
            var shader = Shader.Find("HDRP/Unlit");
            if (shader == null) { _ghostFailed = true; return null; }
            var m = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            m.SetColor("_UnlitColor", Tint);
            m.SetFloat("_SurfaceType", 1f);
            m.SetFloat("_BlendMode", 0f);
            m.SetFloat("_AlphaCutoffEnable", 0f);
            m.SetFloat("_DoubleSidedEnable", 1f);
            m.SetFloat("_CullMode", (float)CullMode.Off);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_TransparentZWrite", 0f);
            try
            {
                UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(m);
            }
            catch (Exception e)
            {
                Plugin.Log.LogDebug("ValidateMaterial: " + e.Message);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.EnableKeyword("_BLENDMODE_ALPHA");
                m.EnableKeyword("_DOUBLESIDED_ON");
                m.SetFloat("_SrcBlend", (float)BlendMode.One);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_AlphaSrcBlend", (float)BlendMode.One);
                m.SetFloat("_AlphaDstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.renderQueue = (int)RenderQueue.Transparent;
            }
            _ghost = m;
            return m;
        }
    }
}
