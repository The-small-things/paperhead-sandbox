using System.Collections.Generic;
using AI.Agents;
using UnityEngine;

namespace PaperheadSandbox
{
    /// Marks something the sandbox can edit. Objects with an Id can also be saved and duplicated.
    public class SandboxObject : MonoBehaviour
    {
        public static readonly List<SandboxObject> All = new List<SandboxObject>();

        public string Category;
        public string Id;
        public bool Frozen;

        public bool IsBlock => Category == Catalog.Blocks;

        public static SandboxObject Tag(GameObject go, string category, string id)
        {
            var tag = go.GetComponent<SandboxObject>() ?? go.AddComponent<SandboxObject>();
            tag.Category = category;
            tag.Id = id;
            if (!All.Contains(tag)) All.Add(tag);
            return tag;
        }

        public static void Prune() => All.RemoveAll(o => o == null);

        public void SetFrozen(bool frozen)
        {
            Frozen = frozen;
            FreezeState.Set(gameObject, FreezeState.Reason.Individually, frozen);
        }

        public static void Remove(GameObject go)
        {
            if (go == null) return;
            var tag = go.GetComponent<SandboxObject>();
            bool wasBlock = tag != null && tag.IsBlock;
            if (tag != null)
            {
                All.Remove(tag);
                Object.Destroy(tag);
            }
            FreezeState.Clear(go);
            var pool = Game.Resolve<Pool>();
            if (pool != null && pool.IsPooled(go))
            {
                pool.Despawn(go);
                return;
            }
            go.SetActive(false);
            Object.Destroy(go);
            if (wasBlock) Arena.NavDirty();
        }

        public static void RemoveSpawned()
        {
            Prune();
            foreach (var o in All.ToArray())
                if (o != null) Remove(o.gameObject);
        }
    }

    /// Holds an enemy or physics object still, and puts everything back afterwards.
    public class FreezeState : MonoBehaviour
    {
        public enum Reason { Individually = 1, AllEnemies = 2, Held = 4 }

        private int _reasons;
        private bool _agentEnabled, _sensorEnabled, _kinematic;
        private float _animatorSpeed = 1f;
        private AIAgent _agent;
        private PPRHD_AI_Sensor _sensor;
        private Animator _animator;
        private UnityEngine.AI.NavMeshAgent _nav;
        private Rigidbody _body;
        private bool _navEnabled;

        public static void Set(GameObject go, Reason reason, bool on)
        {
            var state = go.GetComponent<FreezeState>();
            if (on)
            {
                if (state == null)
                {
                    state = go.AddComponent<FreezeState>();
                    state.Capture();
                }
                state._reasons |= (int)reason;
            }
            else if (state != null)
            {
                state._reasons &= ~(int)reason;
                if (state._reasons == 0) state.Release();
            }
        }

        public static void Clear(GameObject go)
        {
            var state = go.GetComponent<FreezeState>();
            if (state != null) state.Release();
        }

        private void Capture()
        {
            _agent = GetComponent<AIAgent>();
            _sensor = GetComponent<PPRHD_AI_Sensor>();
            _body = GetComponent<Rigidbody>();
            _nav = GetComponent<UnityEngine.AI.NavMeshAgent>();
            _animator = _agent != null ? GetComponentInChildren<Animator>() : null;
            if (_agent != null) { _agentEnabled = _agent.enabled; _agent.enabled = false; }
            if (_sensor != null) { _sensorEnabled = _sensor.enabled; _sensor.enabled = false; }
            if (_animator != null) { _animatorSpeed = _animator.speed; _animator.speed = 0f; }
            if (_nav != null) { _navEnabled = _nav.enabled; _nav.enabled = false; }
            if (_body != null)
            {
                _kinematic = _body.isKinematic;
                if (!_kinematic)
                {
                    _body.linearVelocity = Vector3.zero;
                    _body.angularVelocity = Vector3.zero;
                }
                _body.isKinematic = true;
            }
        }

        private void Release()
        {
            if (_body != null) _body.isKinematic = _kinematic;
            if (_animator != null) _animator.speed = _animatorSpeed;
            if (_agent != null)
            {
                if (_agent.Health != null && !_agent.Health.IsDead)
                {
                    if (_nav != null) _nav.enabled = _navEnabled;
                    _agent.enabled = _agentEnabled;
                    try
                    {
                        _agent.SnapToPosition(transform.position);
                        _agent.RestoreNavMeshControl();
                    }
                    catch (System.Exception e)
                    {
                        Plugin.Log.LogDebug("Navmesh restore: " + e.Message);
                    }
                }
            }
            if (_sensor != null) _sensor.enabled = _sensorEnabled;
            DestroyImmediate(this);
        }
    }
}
