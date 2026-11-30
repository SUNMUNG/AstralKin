using AstralKin.Rooms;
using AstralKin.Shop;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace AstralKin.TestSH
{
    /// <summary>
    /// TEMP: SH 2단계 테스트용. 화면 위 가운데에 웨이브, 남은 적, 걸린 시간(목표 약 30초)을 보여 준다.
    /// Backspace: 처음부터 다시. 노드 지도(4단계)가 나오면 지운다.
    /// </summary>
    public class RoomDebug_TEMP : MonoBehaviour
    {
        [SerializeField] Room room;

        GUIStyle style;

        void Awake()
        {
            if (room == null) room = FindAnyObjectByType<Room>();
            RunCurrency.ResetRun();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.backspaceKey.wasPressedThisFrame) Restart();
        }

        static void Restart()
        {
            var scene = SceneManager.GetActiveScene();
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            SceneManager.LoadScene(scene.buildIndex);
#endif
        }

        void OnGUI()
        {
            if (room == null) return;
            style ??= new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.UpperCenter, normal = { textColor = Color.white } };
            string text = room.CurrentState switch
            {
                Room.State.Idle => "준비",
                Room.State.Fighting => $"웨이브 {room.WaveIndex + 1}/{room.WaveCount} · 남은 적 {room.AliveCount} · {room.Elapsed:0.0}초",
                _ => $"방 클리어! {room.Elapsed:0.0}초 (목표 약 30초) · 문이 열렸어요 · Backspace: 다시"
            };
            GUI.Label(new Rect(0, 8, Screen.width, 24), text, style);
        }
    }
}
