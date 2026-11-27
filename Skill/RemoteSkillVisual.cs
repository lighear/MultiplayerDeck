using GameDataEditor;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace MultiplayerDeck
{
    internal static class RemoteSkillVisual
    {
        internal static void Play(BattleSystem battle, string skillKey, List<BattleTarget> targets)
        {
            var path = new GDESkillData(skillKey).Particle_Path;
            if (string.IsNullOrEmpty(path)) return;
            var actors = targets.Select(target => target.Resolve(battle)).Where(actor => actor != null).Distinct().ToList();
            if (actors.Count == 0) return;

            // The game owns the addressable handle until battle teardown.
            var load = AddressableLoadManager.LoadManagedAsset<GameObject>(path, AddressableLoadManager.ManageType.Battle);
            load.Completed += result =>
            {
                if (battle == null || battle != BattleSystem.instance) return;
                if (result.Status != AsyncOperationStatus.Succeeded || result.Result == null)
                {
                    Debug.LogWarning("[MultiplayerDeck] Missing skill visual " + path);
                    return;
                }
                var prefab = result.Result;
                if (prefab.GetComponentInChildren<ParticleSystem>(true) == null) return;
                foreach (var actor in actors)
                    if (actor != null && !actor.IsDead) PlayAt(battle, prefab, actor.GetTopPos());
            };
        }

        private static void PlayAt(BattleSystem battle, GameObject prefab, Vector3 position)
        {
            // SkillParticle.Awake registers live attacks. Strip scripts before the clone can enter the scene.
            var root = new GameObject("Remote skill particles");
            root.SetActive(false);
            root.transform.SetParent(battle.transform, false);
            root.transform.position = position;
            var controller = prefab.GetComponent<SkillParticle>();
            float lifetime = controller != null && controller.Deadtime > 0f ? controller.Deadtime : 3f;
            Object.Destroy(root, Mathf.Clamp(lifetime, 0.5f, 10f));
            var effect = Object.Instantiate(prefab, root.transform, false);
            effect.transform.localPosition = Vector3.zero;
            foreach (var script in effect.GetComponentsInChildren<MonoBehaviour>(true))
                if (script != null) Object.DestroyImmediate(script);

            if (effect.GetComponentsInChildren<MonoBehaviour>(true).Any(script => script != null)) return;
            foreach (var behaviour in effect.GetComponentsInChildren<Behaviour>(true))
                if (behaviour != null) behaviour.enabled = false;
            foreach (var collider in effect.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (var collider in effect.GetComponentsInChildren<Collider2D>(true)) collider.enabled = false;
            foreach (var body in effect.GetComponentsInChildren<Rigidbody>(true)) body.isKinematic = true;
            foreach (var body in effect.GetComponentsInChildren<Rigidbody2D>(true)) body.simulated = false;

            var systems = effect.GetComponentsInChildren<ParticleSystem>(true);
            foreach (var particles in systems)
            {
                var collision = particles.collision;
                collision.enabled = false;
                var triggers = particles.trigger;
                triggers.enabled = false;
            }
            effect.SetActive(true);
            root.SetActive(true);
            if (!systems.Any(system => system.isPlaying))
            {
                var first = systems.FirstOrDefault(system => system.gameObject.activeInHierarchy);
                if (first != null) first.Play(true);
            }
        }
    }
}
