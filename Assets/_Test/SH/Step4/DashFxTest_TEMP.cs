using System.IO;
using AstralKin.Player;
using UnityEngine;

namespace AstralKin.TestSH
{
    /// <summary>
    /// TEMP: 대시 잔상 확인용 (실행 인자 -shdashtest, RunTest_TEMP가 붙인다).
    /// 내 플레이어가 생기고 잠시 뒤 8방향으로 한 번씩 대시하고, 대시마다 앞뒤 프레임을 PNG로 저장한다.
    /// 시간은 Time.captureFramerate = 60으로 고정해 저장이 느려도 1/60초씩 정확히 흐르게 한다.
    /// 저장 위치는 로그 "[DashFxTest]"에 찍는다. -shquit을 같이 주면 다 찍고 끈다.
    /// </summary>
    public class DashFxTest_TEMP : MonoBehaviour
    {
        static readonly Vector2[] Dirs =
        {
            new Vector2(1, 0), new Vector2(-1, 0), new Vector2(1, -1), new Vector2(-1, 1),
            new Vector2(0, -1), new Vector2(0, 1), new Vector2(1, 1), new Vector2(-1, -1)
        };
        static readonly string[] DirNames = { "E", "W", "SE", "NW", "S", "N", "NE", "SW" };

        const int FramesBefore = 2;
        const int FramesAfter = 40;
        const int GapFrames = 70; // 대시 충전(1초)보다 길게

        public bool QuitWhenDone;

        PlayerMotor attached;
        ScriptInput input;
        string folder;
        int frame;
        int startFrame = -1;

        void Start()
        {
            Time.captureFramerate = 60;
            folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "DashFxShots"));
            Directory.CreateDirectory(folder);
            Debug.Log("[DashFxTest] 저장 위치: " + folder);
        }

        void OnDestroy()
        {
            Time.captureFramerate = 0;
        }

        void Update()
        {
            var motor = PlayerMotor.Local;
            if (motor == null) return;
            if (motor != attached)
            {
                attached = motor;
                input = new ScriptInput();
                motor.OverrideInput(input);
                startFrame = frame + 90; // 1.5초 기다림
            }
            frame++;
            if (startFrame < 0 || frame < startFrame) return;

            int t = frame - startFrame;
            int index = t / GapFrames;
            int local = t % GapFrames;
            if (index >= Dirs.Length)
            {
                input.Set(Vector2.zero, false);
                if (index == Dirs.Length && local == 0) Debug.Log("[DashFxTest] 끝");
                if (QuitWhenDone && local > 10) Application.Quit();
                return;
            }

            int pressAt = FramesBefore;
            input.Set(local == pressAt ? Dirs[index].normalized : Vector2.zero, local == pressAt);
            // 눌린 방향으로 대시하도록 이동 입력은 누르는 프레임에만 준다 (대시 뒤엔 제자리)
            if (local < FramesBefore + FramesAfter)
            {
                string file = Path.Combine(folder, $"{index:00}_{DirNames[index]}_{local:000}.png");
                ScreenCapture.CaptureScreenshot(file);
            }
        }

        class ScriptInput : PlayerInputReader
        {
            Vector2 move;
            bool dash;

            public void Set(Vector2 move, bool dash)
            {
                this.move = move;
                this.dash = dash;
            }

            public override void Read(Camera cam)
            {
                Move = move;
                DashPressed = dash;
                AimWorld = Vector2.zero;
            }
        }
    }
}
