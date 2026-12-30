using UnityEngine;

namespace ForestAnimalSquad
{
    /// <summary>쏘거나 보는 캐릭터 자신을 빼고 가장 가까운 충돌을 찾는다.</summary>
    public static class PhysicsQueries
    {
        static readonly RaycastHit[] Hits = new RaycastHit[32];

        public static bool Raycast(Vector3 origin, Vector3 direction, float distance, LayerMask mask, Transform self, out RaycastHit nearest)
        {
            int count = Physics.RaycastNonAlloc(origin, direction, Hits, distance, mask, QueryTriggerInteraction.Ignore);
            return FindNearest(count, self, out nearest);
        }

        public static bool SphereCast(Vector3 origin, float radius, Vector3 direction, float distance, LayerMask mask, Transform self, out RaycastHit nearest)
        {
            int count = Physics.SphereCastNonAlloc(origin, radius, direction, Hits, distance, mask, QueryTriggerInteraction.Ignore);
            return FindNearest(count, self, out nearest);
        }

        static bool FindNearest(int count, Transform self, out RaycastHit nearest)
        {
            nearest = default;
            float nearestDistance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                // 처음부터 겹쳐 있던 콜라이더는 거리 0, 위치 (0,0,0) 으로 나오므로 쓸 수 없다.
                if (Hits[i].distance <= 0f || Hits[i].distance >= nearestDistance || Hits[i].transform == self)
                    continue;
                nearest = Hits[i];
                nearestDistance = nearest.distance;
            }
            return nearestDistance < float.PositiveInfinity;
        }
    }
}
