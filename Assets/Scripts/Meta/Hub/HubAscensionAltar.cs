using AstralKin.Inventory;
using UnityEngine;

namespace AstralKin.Meta
{
    /// <summary>
    /// 마을 출발 포털 옆의 승천 오브젝트 (12/9 NK: "엔딩 이후에 출발 포털 옆에 오브젝트 하나 배치해서 거기에 상호작용해서 승천 시스템을 이용").
    /// - 엔딩(블랙홀 첫 클리어)을 본 뒤에만 보인다. 그 전에는 없다. 판을 깨고 마을로 돌아왔을 때 바로 나타난다.
    /// - 가까이 가서 상호작용 키(F)를 누르면 승천 창이 열린다 (단계 고르기, 암흑성, 규칙). HubVillage가 HubSpot.Kind.Ascension을 받는다.
    /// - 씬은 고치지 않는다. 마을이 시작될 때 출발 포털(HubSpot Portal) 자리를 읽어 그 옆에 만든다.
    /// TEMP: 그림은 코드로 찍은 임시 도트(DarkStarArt_TEMP)이고, 자리(포털에서 오른쪽 아래)와 안내 글 "승천"도 임시다. 최종 그림이 필요하다 (SH).
    /// </summary>
    public class HubAscensionAltar : MonoBehaviour
    {
        /// <summary>TEMP: 출발 포털 그림 발밑에서 얼마나 떨어진 자리에 놓는지 (유닛). 포털 광장 안, 포털 오른쪽 아래.</summary>
        static readonly Vector2 OffsetFromPortal = new Vector2(2.1f, -1.2f);
        const float Ppu = 32f;

        GameObject altar;
        HubSpot spot;
        SpriteRenderer body;
        bool shown;

        /// <summary>승천 오브젝트가 보이는지: 엔딩을 봤거나 승천 단계가 열려 있다 (시험용 승천 단계를 켰을 때도).</summary>
        public static bool Unlocked =>
            MetaSave.Data.sawEnding || MetaSave.Data.ascension > 0 || MetaSave.AscensionForTest >= 0;

        void OnEnable() => MetaSave.Changed += Apply;
        void OnDisable() => MetaSave.Changed -= Apply;

        void Start()
        {
            Build();
            Apply();
        }

        void Build()
        {
            // 출발 포털 자리: 포털 장소(HubSpot)는 포털 그림의 자식이라 부모가 그림 발밑이다
            HubSpot portal = null;
            foreach (var s in FindObjectsByType<HubSpot>())
                if (s.gameObject.scene == gameObject.scene && s.SpotKind == HubSpot.Kind.Portal) { portal = s; break; }
            if (portal == null)
            {
                Debug.LogWarning("[HubAscensionAltar] 출발 포털을 찾지 못해 승천 오브젝트를 만들지 않았다.");
                return;
            }
            Vector2 foot = portal.transform.parent != null ? (Vector2)portal.transform.parent.position : (Vector2)portal.transform.position + new Vector2(0f, 0.9f);
            Vector2 pos = foot + OffsetFromPortal;
            pos = new Vector2(Mathf.Round(pos.x * Ppu) / Ppu, Mathf.Round(pos.y * Ppu) / Ppu); // 픽셀에 맞춘다

            altar = new GameObject("Hub_AscensionAltar_TEMP");
            altar.transform.SetParent(transform, false);
            altar.transform.position = pos;
            if (portal.transform.parent != null) altar.layer = portal.transform.parent.gameObject.layer;

            body = altar.AddComponent<SpriteRenderer>();
            body.sprite = DarkStarArt_TEMP.Altar();
            body.sortingOrder = Mathf.RoundToInt(-pos.y * Ppu); // 마을 소품과 같은 규칙 (아래에 있을수록 앞)
            var portalSr = portal.transform.parent != null ? portal.transform.parent.GetComponent<SpriteRenderer>() : null;
            if (portalSr != null) body.sortingLayerID = portalSr.sortingLayerID;

            // 발밑 받침돌만 막는다 (다른 소품처럼 발밑 상자)
            var box = altar.AddComponent<BoxCollider2D>();
            box.size = new Vector2(20f / Ppu, 6f / Ppu);
            box.offset = new Vector2(0f, 3f / Ppu);

            // 밤 마을에서 눈에 띄게 둘레를 붉은 보라빛으로 살짝 밝힌다 (TEMP 값). 오브젝트가 꺼지면 빛도 같이 꺼진다
            var glow = new GameObject("MoodLight");
            glow.transform.SetParent(altar.transform, false);
            glow.transform.localPosition = new Vector3(0f, 0.3f, 0f);
            var light = glow.AddComponent<AstralKin.Rooms.MoodLight>();
            light.color = new Vector3(0.75f, 0.36f, 0.55f);
            light.radius = 2.6f;
            light.height = 0.8f;

            var spotGo = new GameObject("Spot");
            spotGo.transform.SetParent(altar.transform, false);
            spotGo.transform.localPosition = new Vector3(0f, -0.4f, 0f);
            spot = spotGo.AddComponent<HubSpot>();
            spot.Setup(HubSpot.Kind.Ascension, "승천", "", 1.3f);

            altar.SetActive(false);
        }

        /// <summary>세이브가 바뀔 때마다: 엔딩을 봤으면 나타난다.</summary>
        void Apply()
        {
            if (altar == null) return;
            bool show = Unlocked;
            if (show == shown) return;
            shown = show;
            altar.SetActive(show);
            if (show && TryGetComponent<HubMinimap>(out var minimap)) minimap.AddSpot(spot); // 미니맵에 점을 더한다
        }

        void Update()
        {
            // 시험용 치트(F1)는 세이브가 바뀌었다고 알리지 않을 수 있어서 여기서도 본다
            if (altar != null && !shown && Unlocked) Apply();
        }
    }
}
