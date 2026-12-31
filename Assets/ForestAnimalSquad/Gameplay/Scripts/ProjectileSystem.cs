using System.Collections.Generic;
using UnityEngine;

namespace ForestAnimalSquad
{
    /// <summary>날아가는 탄 전부를 틱마다 움직이고 명중을 판정한다. Rigidbody 는 쓰지 않는다.</summary>
    public sealed class ProjectileSystem : MonoBehaviour
    {
        const int MaxMarks = 64;

        struct Projectile
        {
            public AmmoDefinition Ammo;
            public PlayerCharacter Owner;
            public Vector3 PreviousPosition;
            public Vector3 Position;
            public Vector3 Velocity;
            public float Age;
            public MeshRenderer Visual;
        }

        [SerializeField] Mesh sphereMesh;
        [SerializeField] LayerMask hitMask = Physics.DefaultRaycastLayers;

        readonly List<Projectile> active = new List<Projectile>();
        readonly Stack<MeshRenderer> freeVisuals = new Stack<MeshRenderer>();
        readonly List<MeshRenderer> marks = new List<MeshRenderer>();
        readonly Collider[] splashHits = new Collider[32];
        readonly HashSet<Health> splashed = new HashSet<Health>();
        int nextMark;

        public void Spawn(AmmoDefinition ammo, Vector3 position, Vector3 velocity, PlayerCharacter owner)
        {
            MeshRenderer visual = freeVisuals.Count > 0 ? freeVisuals.Pop() : CreateVisual("Projectile");
            visual.sharedMaterial = ammo.material;
            visual.transform.position = position;
            visual.transform.localScale = Vector3.one * (ammo.radius * 2f);
            visual.gameObject.SetActive(true);

            active.Add(new Projectile
            {
                Ammo = ammo,
                Owner = owner,
                PreviousPosition = position,
                Position = position,
                Velocity = velocity,
                Visual = visual,
            });
        }

        public void Tick(float dt)
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                Projectile projectile = active[i];
                Vector3 gravity = Vector3.down * projectile.Ammo.gravity;
                Vector3 step = projectile.Velocity * dt + gravity * (0.5f * dt * dt);
                float distance = step.magnitude;

                // 한 틱에 1m 가까이 움직이므로, 지나간 구간 전체를 검사해야 얇은 벽을 뚫지 않는다.
                bool hitSomething = distance > 0f && PhysicsQueries.SphereCast(projectile.Position,
                    projectile.Ammo.radius, step / distance, distance, hitMask, projectile.Owner.transform, out RaycastHit hit)
                    && ApplyHit(projectile, hit);

                projectile.Age += dt;
                if (hitSomething || projectile.Age >= projectile.Ammo.lifetime)
                {
                    projectile.Visual.gameObject.SetActive(false);
                    freeVisuals.Push(projectile.Visual);
                    active[i] = active[active.Count - 1];
                    active.RemoveAt(active.Count - 1);
                    continue;
                }

                projectile.PreviousPosition = projectile.Position;
                projectile.Position += step;
                projectile.Velocity += gravity * dt;
                active[i] = projectile;
            }
        }

        public void Present(float alpha)
        {
            foreach (Projectile projectile in active)
                projectile.Visual.transform.position = Vector3.Lerp(projectile.PreviousPosition, projectile.Position, alpha);
        }

        bool ApplyHit(in Projectile projectile, in RaycastHit hit)
        {
            var info = new DamageInfo(projectile.Ammo.damage, projectile.Velocity.normalized, projectile.Owner);
            Health target = hit.collider.GetComponentInParent<Health>();

            bool damaged = projectile.Ammo.splashRadius > 0f
                ? ApplySplash(hit.point, projectile.Ammo.splashRadius, info)
                : target != null && target.TakeDamage(info);

            if (damaged)
                projectile.Owner.NotifyHit();
            if (target == null)
                PlaceMark(hit, projectile.Ammo); // 움직이는 대상에는 자국을 붙이지 않는다.
            return true;
        }

        // 벽 뒤까지 닿는지는 아직 검사하지 않는다.
        bool ApplySplash(Vector3 center, float radius, in DamageInfo info)
        {
            bool damaged = false;
            splashed.Clear();
            int count = Physics.OverlapSphereNonAlloc(center, radius, splashHits, hitMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Health health = splashHits[i].GetComponentInParent<Health>();
                if (health != null && splashed.Add(health)) // 콜라이더가 여러 개여도 한 번만 맞는다.
                    damaged |= health.TakeDamage(info);
            }
            return damaged;
        }

        void PlaceMark(in RaycastHit hit, AmmoDefinition ammo)
        {
            MeshRenderer mark;
            if (marks.Count < MaxMarks)
            {
                mark = CreateVisual("Mark");
                marks.Add(mark);
            }
            else
            {
                mark = marks[nextMark]; // 가장 오래된 자국을 다시 쓴다.
                nextMark = (nextMark + 1) % MaxMarks;
            }

            mark.sharedMaterial = ammo.material;
            mark.transform.SetPositionAndRotation(hit.point, Quaternion.FromToRotation(Vector3.up, hit.normal));
            mark.transform.localScale = new Vector3(ammo.markSize, 0.01f, ammo.markSize);
        }

        MeshRenderer CreateVisual(string visualName)
        {
            var go = new GameObject(visualName);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = sphereMesh;
            return go.AddComponent<MeshRenderer>();
        }
    }
}
