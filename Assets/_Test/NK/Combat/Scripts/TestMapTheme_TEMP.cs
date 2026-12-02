using System;
using System.Collections.Generic;
using System.Reflection;
using AstralKin.Rooms;
using Unity.Netcode;
using UnityEngine;

namespace AstralKin.TestNK
{
    /// <summary>
    /// TEMP: 내 시험 방(CombatTest_TEMP)에 SH의 1차 맵 타일셋을 입힌다. SH의 실제 방이 들어오면 지운다.
    /// - 타일을 고르고 그리는 일은 SH의 MapThemeSkin_TEMP(Assets/_Test/SH/MapTheme)가 한다. 그 코드와 타일셋은 고치지 않고 그대로 쓴다.
    /// - MapThemeSkin_TEMP는 SH의 Room을 찾아서 그리므로, 회색 방(TEMP_GrayRoom)과 같은 크기의 Room을 그림 전용으로 하나 만든다.
    ///   이 Room은 소환(Spawn)하지 않는 보통 오브젝트라 적·문·싸움은 없고, 벽 충돌도 원래 회색 방 것을 쓴다.
    /// - 테마 그림이 깔리면 회색 방 그림을 숨기고, 회색 상자 테마(그림 없음)로 돌아가면 다시 보인다.
    /// - F7/F8: 이전/다음 맵 테마 (MapThemeSkin_TEMP의 키다). 방을 열거나(호스트) 참가한 뒤부터 보인다.
    /// SH 쪽 테스트 코드를 직접 참조하지 않고 이름으로 찾는다. SH가 그 폴더를 지워도 이 씬은 회색 방으로 그대로 돈다.
    /// </summary>
    public class TestMapTheme_TEMP : MonoBehaviour
    {
        const string SkinTypeName = "AstralKin.TestSH.MapThemeSkin_TEMP, Assembly-CSharp";
        const string SkinChildPrefix = "_맵 테마 그림";

        [Tooltip("타일을 입힐 회색 방 (이 오브젝트 아래 SpriteRenderer를 테마가 깔리면 숨긴다)")]
        public string grayRoomName = "TEMP_GrayRoom 20x11 (SH 방 나오면 교체)";
        [Tooltip("회색 방과 같은 크기 (px). 20×11 유닛 = 640×352")]
        public Vector2Int roomSizePx = new Vector2Int(640, 352);
        public int wallPx = 32;

        readonly List<SpriteRenderer> grayRenderers = new List<SpriteRenderer>();
        Room room;
        bool grayVisible = true;

        void Start()
        {
            var gray = GameObject.Find(grayRoomName);
            if (gray != null) gray.GetComponentsInChildren(true, grayRenderers);
            else Debug.LogWarning("[TestMapTheme_TEMP] 회색 방을 찾지 못했다: " + grayRoomName);
        }

        void Update()
        {
            // Room은 네트워크 오브젝트라서, 방을 열 때(StartHost) NGO가 씬에 있는 것을 훑어 소환해 버린다.
            // 그래서 접속이 시작된 뒤에만 만들고, 접속을 끝내면 지운다 (다음에 방을 열 때 소환 대상에 끼지 않게).
            var nm = NetworkManager.Singleton;
            bool listening = nm != null && nm.IsListening;
            if (listening && room == null) CreateRoom();
            else if (!listening && room != null)
            {
                Destroy(room.gameObject);
                room = null;
            }
        }

        void CreateRoom()
        {
            var go = new GameObject("TEMP 맵 테마용 방 (SH Room, 그림 전용)");
            go.SetActive(false);
            go.transform.position = transform.position;
            room = go.AddComponent<Room>();
            SetField(room, "sizePx", roomSizePx);
            SetField(room, "wallPx", wallPx);
            go.SetActive(true);

            // Room이 스스로 만드는 벽 충돌은 끈다 (회색 방의 벽 충돌을 그대로 쓴다)
            var walls = go.transform.Find("Walls (자동 생성)");
            if (walls != null) walls.gameObject.SetActive(false);

            var skinType = Type.GetType(SkinTypeName);
            if (skinType == null)
            {
                Debug.LogWarning("[TestMapTheme_TEMP] SH의 MapThemeSkin_TEMP가 없다. 회색 방으로 둔다.");
                return;
            }
            if (FindAnyObjectByType(skinType) == null)
                new GameObject("MapThemeSkin_TEMP (SH, F7/F8 맵 테마)").AddComponent(skinType);
        }

        void LateUpdate()
        {
            bool themed = false;
            if (room != null)
                foreach (Transform child in room.transform)
                    if (child.gameObject.activeInHierarchy && child.name.StartsWith(SkinChildPrefix)) { themed = true; break; }

            bool wantGray = !themed;
            if (wantGray == grayVisible) return;
            grayVisible = wantGray;
            foreach (var sr in grayRenderers)
                if (sr != null) sr.enabled = wantGray;
        }

        static void SetField<T>(object target, string name, T value)
        {
            var f = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (f != null) f.SetValue(target, value);
            else Debug.LogWarning("[TestMapTheme_TEMP] Room 필드를 찾지 못했다: " + name);
        }
    }
}
