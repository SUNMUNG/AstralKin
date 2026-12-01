using System.Collections.Generic;
using AstralKin.Enemies;
using UnityEngine;

namespace AstralKin.Combat
{
    /// <summary>
    /// 아이템 효과(성운 등불, 태양풍 망토)로 적 탄환을 지우는 도우미.
    /// 적 탄환은 PC마다 따로 만들어지므로 이 PC의 탄환만 지우면 된다 (내 플레이어는 내 PC의 탄환에만 맞는다).
    /// SH의 EnemyProjectile은 찾아서 지우고, 다른 탄환(NK 시험용 StubBullet 등)은 Register로 등록해 둔다.
    /// </summary>
    public static class ClearableBullets
    {
        static readonly HashSet<MonoBehaviour> registered = new HashSet<MonoBehaviour>();
        static readonly List<MonoBehaviour> scratch = new List<MonoBehaviour>();

        public static void Register(MonoBehaviour bullet) { if (bullet != null) registered.Add(bullet); }
        public static void Unregister(MonoBehaviour bullet) => registered.Remove(bullet);

        /// <summary>center에서 radius 안의 적 탄환을 지운다. 지운 수를 돌려준다.</summary>
        public static int ClearAround(Vector2 center, float radius)
        {
            int count = 0;
            float r2 = radius * radius;
            foreach (var p in Object.FindObjectsByType<EnemyProjectile>())
            {
                if (p == null || ((Vector2)p.transform.position - center).sqrMagnitude > r2) continue;
                Object.Destroy(p.gameObject);
                count++;
            }
            scratch.Clear();
            scratch.AddRange(registered);
            foreach (var b in scratch)
            {
                if (b == null) { registered.Remove(b); continue; }
                if (((Vector2)b.transform.position - center).sqrMagnitude > r2) continue;
                registered.Remove(b);
                Object.Destroy(b.gameObject);
                count++;
            }
            return count;
        }
    }
}
