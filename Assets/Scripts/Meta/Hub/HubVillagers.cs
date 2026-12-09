using System.Collections.Generic;
using AstralKin.Player;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace AstralKin.Meta
{
    /// <summary>
    /// 마을(별씨 마을) 길을 걸어 다니는 주민 6명. 꾸밈용이라 각 PC에서 따로 돌고 네트워크로 맞추지 않는다.
    /// - 그림: Art/Characters/Villagers/Resources/Villagers/Villager_*.png (64×64 8칸 가로 줄: 정면, 오른쪽 앞, 오른쪽, 오른쪽 뒤, 뒤, 왼쪽 뒤, 왼쪽, 왼쪽 앞).
    /// - 돌길 칸을 한 칸씩 걷는다 (분수처럼 막힌 칸은 빼고, 가장 큰 이어진 길 위에서만 시작한다). 가끔 멈춰 쉬고, 쉴 때 내 캐릭터가 3유닛 안에 오면 그쪽을 본다.
    /// - 걷기 그림은 아직 없어서, 걸을 때 1px씩 통통 뛰게만 한다 (12/8 사용자: 애니메이션 없이 그대로 넣기).
    /// 예전 무료 그림 주민(NpcSkin_TEMP, #101에서 지움)과 같은 움직임이다.
    /// </summary>
    public class HubVillagers : MonoBehaviour
    {
        static readonly string[] Sheets =
        {
            "Villager_StardustKid", "Villager_Granny", "Villager_Gardener",
            "Villager_Stargazer", "Villager_Courier", "Villager_Native",
        };

        // Hub_Path_Meta.json에서 네 모서리 중 둘 이상이 돌길인 타일 (길 가장자리까지 걷는다).
        // 별돌 광장(Hub_Plaza, 12/8 새 그림)도 같은 칸 배치라 같은 번호를 걷는다.
        static readonly HashSet<string> PathSprites = MakePathSprites("Hub_Path", "Hub_Plaza");

        static HashSet<string> MakePathSprites(params string[] sets)
        {
            int[] ids = { 1, 2, 3, 4, 5, 6, 7, 9, 10, 11, 14 };
            var all = new HashSet<string>();
            foreach (var s in sets)
                foreach (int i in ids) all.Add($"{s}_{i:00}");
            return all;
        }
        const float Ppu = 32f;
        const float Speed = 1.0f;       // TEMP: 걷는 속도 (유닛/초). 플레이어보다 한참 느리게
        const float RestChance = 0.12f;  // TEMP: 한 칸 걸을 때마다 쉴 확률
        const float LookRange = 3f;      // 내 캐릭터 쪽을 보는 거리
        const float BodyScale = 1f;      // 플레이어 프리팹 Visual과 같은 배율. 12/10 시험: 0.75배는 도트가 2px·3px로 섞여(짭도트) 1배로 바꿈

        class Walker
        {
            public Transform root;
            public SpriteRenderer body;
            public Sprite[] dirs;
            public System.Random rng;
            public Vector3Int cell, last;
            public Vector3 goal;
            public float restUntil;
            public float walked;
            public int dir;
        }

        readonly List<Walker> walkers = new List<Walker>();
        readonly HashSet<Vector3Int> path = new HashSet<Vector3Int>();
        Tilemap ground;

        static readonly Vector3Int[] Steps =
        {
            new Vector3Int(0, 1, 0), new Vector3Int(0, -1, 0), new Vector3Int(-1, 0, 0), new Vector3Int(1, 0, 0),
            new Vector3Int(1, 1, 0), new Vector3Int(1, -1, 0), new Vector3Int(-1, 1, 0), new Vector3Int(-1, -1, 0),
        };

        void Start()
        {
            var groundGo = GameObject.Find("Grid/Ground");
            ground = groundGo != null ? groundGo.GetComponent<Tilemap>() : null;
            if (ground == null) { Debug.LogWarning("[HubVillagers] Grid/Ground가 없어 주민을 놓지 않았다."); return; }
            FindPath();
            if (path.Count == 0) { Debug.LogWarning("[HubVillagers] 걸을 돌길 칸이 없다."); return; }

            var cells = LargestPart();
            cells.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            var root = new GameObject("Villagers").transform;
            root.SetParent(transform, false);
            for (int i = 0; i < Sheets.Length; i++)
            {
                var dirs = LoadDirs(Sheets[i]);
                if (dirs == null) continue;
                var start = cells[(i * cells.Count / Sheets.Length + cells.Count / (2 * Sheets.Length)) % cells.Count];
                walkers.Add(Spawn(root, Sheets[i], dirs, start, i * 101 + 7));
            }
            Debug.Log($"[HubVillagers] 돌길 {path.Count}칸, 주민 {walkers.Count}명");
        }

        void FindPath()
        {
            var b = ground.cellBounds;
            var probe = new List<Collider2D>(8);
            var filter = new ContactFilter2D { useTriggers = false };
            foreach (var p in b.allPositionsWithin)
            {
                var s = ground.GetSprite(p);
                if (s == null || !PathSprites.Contains(s.name)) continue;
                // 분수·건물처럼 움직이지 않는 충돌체가 있는 칸은 뺀다 (플레이어 같은 움직이는 것은 무시)
                int n = Physics2D.OverlapBox(ground.GetCellCenterWorld(p), new Vector2(0.6f, 0.6f), 0f, filter, probe);
                bool blocked = false;
                for (int k = 0; k < n && k < probe.Count; k++)
                {
                    var rb = probe[k].attachedRigidbody;
                    if (rb == null || rb.bodyType == RigidbodyType2D.Static) { blocked = true; break; }
                }
                if (!blocked) path.Add(p);
            }
        }

        /// <summary>대각선까지 이어진 돌길 덩어리 중 가장 큰 것. 작은 조각에 갇혀 맴돌지 않게 여기서만 시작한다.</summary>
        List<Vector3Int> LargestPart()
        {
            var seen = new HashSet<Vector3Int>();
            var best = new List<Vector3Int>();
            var stack = new Stack<Vector3Int>();
            foreach (var c in path)
            {
                if (!seen.Add(c)) continue;
                var part = new List<Vector3Int>();
                stack.Push(c);
                while (stack.Count > 0)
                {
                    var p = stack.Pop();
                    part.Add(p);
                    foreach (var d in Steps)
                    {
                        var n = p + d;
                        if (CanStep(p, d) && seen.Add(n)) stack.Push(n);
                    }
                }
                if (part.Count > best.Count) best = part;
            }
            return best;
        }

        bool CanStep(Vector3Int from, Vector3Int d)
        {
            if (!path.Contains(from + d)) return false;
            // 대각선은 양옆 두 칸도 돌길일 때만 (모서리를 가로지르지 않게)
            return d.x == 0 || d.y == 0 || (path.Contains(from + new Vector3Int(d.x, 0, 0)) && path.Contains(from + new Vector3Int(0, d.y, 0)));
        }

        static Sprite[] LoadDirs(string sheet)
        {
            var tex = Resources.Load<Texture2D>("Villagers/" + sheet);
            if (tex == null) { Debug.LogWarning("[HubVillagers] 그림이 없다: " + sheet); return null; }
            tex.filterMode = FilterMode.Point;
            int size = tex.height;
            int count = Mathf.Min(8, tex.width / size);
            if (count < 8) { Debug.LogWarning("[HubVillagers] 8방향 그림이 아니다: " + sheet); return null; }
            var dirs = new Sprite[8];
            for (int d = 0; d < 8; d++)
            {
                dirs[d] = Sprite.Create(tex, new Rect(d * size, 0, size, size), new Vector2(0.5f, 4f / 64f), Ppu, 0, SpriteMeshType.FullRect);
                dirs[d].name = sheet + "_" + d;
            }
            return dirs;
        }

        Walker Spawn(Transform parent, string name, Sprite[] dirs, Vector3Int cell, int seed)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = ground.GetCellCenterWorld(cell);
            var bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(go.transform, false);
            bodyGo.transform.localScale = new Vector3(BodyScale, BodyScale, 1f);
            var sr = bodyGo.AddComponent<SpriteRenderer>();
            var rng = new System.Random(seed);
            var w = new Walker
            {
                root = go.transform, body = sr, dirs = dirs, rng = rng,
                cell = cell, last = cell, goal = go.transform.position,
                dir = 0, restUntil = Time.time + (float)rng.NextDouble() * 2f,
            };
            sr.sprite = dirs[0];
            HubMoodLighting.AddPersonShadow(go.transform); // 발밑 타원 그림자
            return w;
        }

        void Update()
        {
            var me = PlayerMotor.Local;
            foreach (var w in walkers)
            {
                bool moving = false;
                if (Time.time >= w.restUntil)
                {
                    Vector3 to = w.goal - w.root.position;
                    if (to.sqrMagnitude < 0.0004f)
                    {
                        w.root.position = w.goal;
                        if (w.rng.NextDouble() < RestChance) w.restUntil = Time.time + 1f + (float)w.rng.NextDouble() * 2f;
                        else PickNext(w);
                    }
                    else
                    {
                        w.root.position = Vector3.MoveTowards(w.root.position, w.goal, Speed * Time.deltaTime);
                        w.walked += Speed * Time.deltaTime;
                        w.dir = Dir(to);
                        moving = true;
                    }
                }
                if (!moving && me != null)
                {
                    Vector2 look = me.transform.position - w.root.position;
                    if (look.sqrMagnitude < LookRange * LookRange && look.sqrMagnitude > 0.01f) w.dir = Dir(look);
                }

                w.body.sprite = w.dirs[w.dir];
                // 걷기 그림이 없어서 걸음마다 1px 통통 (한 칸에 두 번)
                bool up = moving && Mathf.FloorToInt(w.walked * 4f) % 2 == 1;
                w.body.transform.localPosition = new Vector3(0f, up ? BodyScale / Ppu : 0f, 0f);
                w.body.sortingOrder = Mathf.RoundToInt(-w.root.position.y * Ppu);
            }
        }

        void PickNext(Walker w)
        {
            var options = new List<Vector3Int>(8);
            Vector3Int straight = w.cell - w.last;
            foreach (var d in Steps)
            {
                if (CanStep(w.cell, d) && !Taken(w, w.cell + d) && !Crossing(w, d)) options.Add(w.cell + d);
            }
            if (options.Count == 0) return;
            Vector3Int next;
            var ahead = w.cell + straight;
            if (straight != Vector3Int.zero && options.Contains(ahead) && w.rng.NextDouble() < 0.6)
                next = ahead; // 같은 방향을 조금 더 좋아한다 (왔다 갔다만 하지 않게)
            else
            {
                if (options.Count > 1) options.Remove(w.last); // 막다른 길이 아니면 바로 되돌아가지 않는다
                next = options[w.rng.Next(options.Count)];
            }
            w.last = w.cell;
            w.cell = next;
            w.goal = ground.GetCellCenterWorld(next);
        }

        /// <summary>다른 주민이 서 있거나, 가려는 칸이거나, 아직 떠나는 중인 칸이면 고르지 않는다 (주민끼리 포개지지 않게).</summary>
        bool Taken(Walker self, Vector3Int c)
        {
            foreach (var o in walkers)
            {
                if (o == self) continue;
                if (o.cell == c) return true;
                if (o.last == c && (o.root.position - o.goal).sqrMagnitude > 0.0004f) return true;
            }
            return false;
        }

        /// <summary>대각선으로 가는데 다른 주민이 반대 대각선으로 지나는 중이면 (가운데서 만나므로) 고르지 않는다.</summary>
        bool Crossing(Walker self, Vector3Int d)
        {
            if (d.x == 0 || d.y == 0) return false;
            var a = self.cell + new Vector3Int(d.x, 0, 0);
            var b = self.cell + new Vector3Int(0, d.y, 0);
            foreach (var o in walkers)
            {
                if (o == self || (o.root.position - o.goal).sqrMagnitude <= 0.0004f) continue;
                if ((o.last == a && o.cell == b) || (o.last == b && o.cell == a)) return true;
            }
            return false;
        }

        /// <summary>방향 벡터를 그림 칸 번호로 (0 정면 → 반시계로 오른쪽 앞, 오른쪽, … 왼쪽 앞).</summary>
        static int Dir(Vector2 v)
        {
            float angle = Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg; // 오른쪽 0, 위 90
            int i = Mathf.RoundToInt((angle + 90f) / 45f);
            return ((i % 8) + 8) % 8;
        }
    }
}
