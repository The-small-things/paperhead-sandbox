using System.Collections.Generic;
using System.Linq;
using AI.Agents;
using UnityEngine;

namespace PaperheadSandbox
{
    /// Floating health bars over enemies, with a fading "recent damage" segment.
    public static class HealthBars
    {
        private const float MaxDistance = 70f;

        private class Entry
        {
            public AIAgent Agent;
            public float Height = 2f;
            public float Ghost = 1f;
            public float LastValue = -1f;
            public float LastHit = -10f;
            public bool Visible = true;
        }

        private static readonly Dictionary<AIAgent, Entry> Entries = new Dictionary<AIAgent, Entry>();
        private static readonly List<KeyValuePair<float, Entry>> Order = new List<KeyValuePair<float, Entry>>();
        private static readonly List<Rect> Labels = new List<Rect>();
        private static float _nextScan, _nextSight;
        private static int _sightMask = -1;

        public static bool Showing
        {
            get
            {
                var mode = Plugin.HealthBars.Value;
                if (mode == HealthBarMode.Off || !Game.Playing) return false;
                return mode == HealthBarMode.Always || Sandbox.Active;
            }
        }

        public static void Forget() => Entries.Clear();

        public static void Draw(float scale)
        {
            if (Event.current.type != EventType.Repaint || !Showing) return;
            var camera = Camera.main;
            if (camera == null) return;
            float now = Time.unscaledTime;
            if (now >= _nextScan) Rescan(now);
            bool checkSight = now >= _nextSight;
            if (checkSight)
            {
                _nextSight = now + 0.15f;
                if (_sightMask == -1) _sightMask = LayerMask.GetMask("Default");
            }

            Order.Clear();
            foreach (var e in Entries.Values)
                if (e.Agent != null) Order.Add(new KeyValuePair<float, Entry>((e.Agent.transform.position - camera.transform.position).sqrMagnitude, e));
            Order.Sort((a, b) => a.Key.CompareTo(b.Key));
            Labels.Clear();

            foreach (var pair in Order)
            {
                var e = pair.Value;
                var agent = e.Agent;
                // Frozen enemies have their AI switched off, so only the object's own active state counts.
                if (agent == null || !agent.gameObject.activeInHierarchy) continue;
                var health = agent.Health;
                if (health == null || health.IsDead) continue;
                float max = health.HealthAmountMax;
                if (max <= 0f) continue;
                float value = Mathf.Clamp(health.HealthAmount, 0f, max);
                float fraction = value / max;

                var top = agent.transform.position + Vector3.up * (e.Height + 0.35f);
                var screen = camera.WorldToScreenPoint(top);
                if (screen.z < 0.5f || screen.z > MaxDistance) continue;
                if (checkSight)
                    e.Visible = !Physics.Linecast(camera.transform.position, top, _sightMask, QueryTriggerInteraction.Ignore);
                if (!e.Visible) continue;

                // The trailing segment waits a moment after a hit, then drains to the real value.
                if (e.LastValue >= 0f && value < e.LastValue - 0.01f) e.LastHit = now;
                e.LastValue = value;
                if (fraction > e.Ghost) e.Ghost = fraction;
                else if (now - e.LastHit > 0.45f) e.Ghost = Mathf.MoveTowards(e.Ghost, fraction, Time.unscaledDeltaTime * 0.9f);

                float near = Mathf.InverseLerp(MaxDistance, 6f, screen.z);
                float width = Mathf.Lerp(46f, 104f, near);
                float height = Mathf.Lerp(5f, 9f, near);
                float alpha = Mathf.Lerp(0.55f, 1f, near);
                float x = screen.x / scale - width / 2f;
                float y = (Screen.height - screen.y) / scale - height;

                bool frozen = agent.GetComponent<FreezeState>() != null;
                bool invincible = Cheats.InvincibleEnemies || health.Immortal;
                Color bar = frozen ? Ui.Ice
                    : invincible ? new Color(0.75f, 0.72f, 0.66f)
                    : fraction > 0.5f ? Color.Lerp(Ui.Warn, Ui.Good, (fraction - 0.5f) * 2f)
                    : Color.Lerp(Ui.Accent, Ui.Warn, fraction * 2f);

                var outer = new Rect(x - 1.5f, y - 1.5f, width + 3f, height + 3f);
                Ui.Fill(outer, new Color(0f, 0f, 0f, 0.7f * alpha), 3f);
                var inner = new Rect(x, y, width, height);
                Ui.Fill(inner, new Color(0.18f, 0.05f, 0.05f, 0.85f * alpha), 2f);
                if (e.Ghost > fraction)
                    Ui.Fill(new Rect(x, y, width * e.Ghost, height), new Color(1f, 0.93f, 0.8f, 0.9f * alpha), 2f);
                if (fraction > 0f)
                    Ui.Fill(new Rect(x, y, Mathf.Max(2f, width * fraction), height), new Color(bar.r, bar.g, bar.b, alpha), 2f);
                Ui.Fill(new Rect(x, y, width * fraction, height * 0.4f), new Color(1f, 1f, 1f, 0.18f * alpha), 2f);

                // Nearer enemies come first, so when names would collide the nearer one keeps its label.
                if (screen.z < 22f)
                {
                    string label = Ui.Pretty(agent.EnemyType.ToString()) + "   " + Mathf.CeilToInt(value) + " / " + Mathf.CeilToInt(max);
                    if (frozen) label += "   FROZEN";
                    else if (invincible) label += "   INVINCIBLE";
                    float textWidth = Ui.BarText.CalcSize(new GUIContent(label)).x + 8f;
                    var labelRect = new Rect(x + width / 2f - textWidth / 2f, y - 19f, textWidth, 17f);
                    if (!Labels.Any(l => l.Overlaps(labelRect)))
                    {
                        Labels.Add(labelRect);
                        Ui.Shadowed(labelRect, label, Ui.BarText, new Color(1f, 1f, 1f, alpha));
                    }
                }
            }
        }

        private static void Rescan(float now)
        {
            _nextScan = now + 0.5f;
            var live = new HashSet<AIAgent>(Object.FindObjectsOfType<AIAgent>());
            foreach (var gone in Entries.Keys.Where(a => a == null || !live.Contains(a)).ToList()) Entries.Remove(gone);
            foreach (var agent in live)
            {
                if (Entries.ContainsKey(agent)) continue;
                Entries[agent] = new Entry { Agent = agent, Height = MeasureHeight(agent) };
            }
        }

        private static float MeasureHeight(AIAgent agent)
        {
            float top = float.MinValue;
            foreach (var c in agent.GetComponentsInChildren<Collider>())
                if (c.enabled && !c.isTrigger) top = Mathf.Max(top, c.bounds.max.y);
            if (top == float.MinValue)
                foreach (var r in agent.GetComponentsInChildren<Renderer>())
                    top = Mathf.Max(top, r.bounds.max.y);
            if (top == float.MinValue) return 2f;
            return Mathf.Clamp(top - agent.transform.position.y, 0.6f, 9f);
        }
    }

    public enum HealthBarMode { SandboxOnly, Always, Off }
}
