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
            if (skillKey == GDEItemKeys.Skill_S_LbossFirst_NextPhase_Lucy ||
                skillKey == GDEItemKeys.Skill_S_LbossFirst_NextPhase_LucyP2 || AzarBattleVisuals.Suppress(skillKey)) return;
            var actors = targets.Select(target => target.Resolve(battle)).OfType<BattleEnemy>().Distinct().ToList();
            if (actors.Count == 0) return;
            var path = new GDESkillData(skillKey).Particle_Path;
            if (string.IsNullOrEmpty(path)) return;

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
                actors.RemoveAll(actor => actor == null || actor.IsDead);
                if (actors.Count == 0) return;
                var controller = prefab.GetComponent<SkillParticle>();
                bool allHit = controller != null && (controller.AllHitForce || controller.AllHit && actors.Count > 1);
                foreach (var actor in actors)
                {
                    PlayAt(battle, prefab, actor, controller, allHit);
                    if (allHit) break;
                }
            };
        }

        // These visual components create their sprite materials when enabled.
        private static bool CreatesSpriteMaterial(Behaviour component) =>
            component is _2dxFX_BlurHQ || component is _2dxFX_BlurHQX || component is _2dxFX_Pixel ||
            component is _2dxFX_Liquid;

        private static void PlayAt(BattleSystem battle, GameObject prefab, BattleEnemy target, SkillParticle controller, bool allHit)
        {
            // SkillParticle.Awake registers live attacks. Strip scripts before the clone can enter the scene.
            var root = new GameObject("Remote skill particles");
            root.SetActive(false);
            root.transform.SetParent(battle.transform, false);
            Vector3 position = target.GetTopPos();
            var head = target.MyUIObject?.custom?.Head;
            if (controller != null)
            {
                if (allHit)
                {
                    var enemies = battle.EnemyTeam.AliveChars;
                    if (enemies.Count > 0)
                        position = new Vector3(battle.MonsterPos.transform.position.x,
                            enemies.Average(e => e.GetPos().y), enemies.Min(e => e.GetPos().z));
                }
                if (controller.SpacialCG_NoChangePosition) position = prefab.transform.position;
                else if (controller.GroundOut) position.y = 0.1f;
                else if (!allHit && controller.HeadOut && head != null) position = head.position;
            }
            root.transform.position = position;
            float lifetime = controller != null && controller.Deadtime > 0f ? controller.Deadtime : 3f;
            Object.Destroy(root, Mathf.Clamp(lifetime, 0.5f, 10f));
            var effect = Object.Instantiate(prefab, root.transform, false);
            effect.transform.localPosition = Vector3.zero;
            var clone = effect.GetComponent<SkillParticle>();
            if (clone != null && clone.GroundOut && clone.HitPosObject != null)
            {
                var hit = clone.HitPosObject.transform;
                if (clone.HeadOut && head != null) hit.position = new Vector3(0, head.position.y, 0);
                else hit.localPosition = new Vector3(0, target.GetTopPos().y, 0);
            }
            foreach (var script in effect.GetComponentsInChildren<MonoBehaviour>(true))
                if (script != null && !CreatesSpriteMaterial(script)) Object.DestroyImmediate(script);

            if (effect.GetComponentsInChildren<MonoBehaviour>(true).Any(s => s != null && !CreatesSpriteMaterial(s))) return;
            foreach (var behaviour in effect.GetComponentsInChildren<Behaviour>(true))
            {
                if (behaviour == null || CreatesSpriteMaterial(behaviour)) continue;
                if (behaviour is Animator animator && animator.runtimeAnimatorController != null &&
                    animator.GetBehaviours<StateMachineBehaviour>().Length == 0)
                {
                    animator.fireEvents = false;
                    animator.applyRootMotion = false;
                }
                else if (behaviour is Animation animation && animation.Cast<AnimationState>().All(s => s.clip.events.Length == 0))
                    continue;
                else if (behaviour is Camera) Object.DestroyImmediate(behaviour);
                else behaviour.enabled = false;
            }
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
