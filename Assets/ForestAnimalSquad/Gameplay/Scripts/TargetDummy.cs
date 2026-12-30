using UnityEngine;

namespace ForestAnimalSquad
{
    /// <summary>맞으면 흔들리고, 체력이 다하면 넘어졌다가 다시 일어나는 과녁.</summary>
    [RequireComponent(typeof(Health))]
    public sealed class TargetDummy : MonoBehaviour
    {
        [SerializeField] Transform body;
        [SerializeField] float respawnDelay = 2.5f;
        [Tooltip("0 보다 크면 좌우로 움직인다 (m)")]
        [SerializeField] float moveDistance;
        [SerializeField] float moveSpeed = 3f;

        Health health;
        Collider[] colliders;
        Vector3 origin;
        Vector3 tiltAxis = Vector3.right;
        float wobble;
        float fall;
        float downTime;
        float travel;

        void Awake()
        {
            health = GetComponent<Health>();
            colliders = GetComponentsInChildren<Collider>();
            origin = transform.position;
        }

        void OnEnable() => health.Damaged += OnDamaged;
        void OnDisable() => health.Damaged -= OnDamaged;

        public void Tick(float dt)
        {
            if (health.IsDead)
            {
                downTime += dt;
                if (downTime >= respawnDelay)
                {
                    health.Restore();
                    SetCollidersEnabled(true);
                }
            }
            else if (moveDistance > 0f)
            {
                travel += moveSpeed * dt;
                transform.position = origin + transform.right * (Mathf.PingPong(travel, moveDistance * 2f) - moveDistance);
            }

            fall = Mathf.MoveTowards(fall, health.IsDead ? 1f : 0f, dt * 4f);
            wobble = Mathf.MoveTowards(wobble, 0f, dt * 2.5f);
            float angle = fall * 88f + Mathf.Sin(wobble * 18f) * wobble * 14f * (1f - fall);
            body.rotation = Quaternion.AngleAxis(angle, tiltAxis) * transform.rotation;
        }

        void OnDamaged(DamageInfo info)
        {
            wobble = 1f;
            var push = new Vector3(info.Direction.x, 0f, info.Direction.z);
            if (push.sqrMagnitude > 0.0001f)
                tiltAxis = Vector3.Cross(Vector3.up, push.normalized); // 맞은 방향으로 넘어진다.

            if (!health.IsDead)
                return;
            downTime = 0f;
            SetCollidersEnabled(false);
        }

        void SetCollidersEnabled(bool value)
        {
            foreach (Collider item in colliders)
                item.enabled = value;
        }
    }
}
