using UnityEngine;

namespace AstralKin.Combat
{
    /// <summary>
    /// 화면 흔들림. 큰 타격(강공격, 내가 맞음, 궁극기 유성, 보스 처치)에만 짧게 흔든다.
    /// 흔들림 값(trauma, 0~1)을 더하면 실제 시간으로 줄어들고, 화면은 그 값의 제곱만큼 흔들린다
    /// (약한 것은 거의 안 흔들리고 센 것만 확 흔들린다. 히트스톱으로 시간이 멈춰도 흔들림은 계속 줄어든다).
    /// 카메라 위치만 옮긴다 (몸이나 판정은 움직이지 않는다). 방 카메라(RoomCamera)가 매 프레임 읽어서 픽셀 단위로 더한다.
    /// 수치는 기획서에 없어서 TEMP(미정이라 임시값).
    /// </summary>
    public static class CameraShake
    {
        /// <summary>옵션의 화면 흔들림 세기 (0 = 끔, 1 = 100%).</summary>
        public static float Strength = 1f;

        /// <summary>TEMP(미정이라 임시값): 가장 세게 흔들릴 때 화면이 밀리는 거리 (게임 화면 640×360 기준 픽셀).</summary>
        public const float MaxOffsetPixels = 5f;

        /// <summary>TEMP(미정이라 임시값): 1초에 줄어드는 흔들림 값. 1.6이면 가장 센 흔들림도 0.6초쯤에 멈춘다.</summary>
        const float Decay = 1.6f;

        // TEMP(미정이라 임시값): 상황별 흔들림 값. 제곱해서 쓰므로 0.5 → 최대의 25%, 0.8 → 64%.
        public const float HeavyHit = 0.55f;
        public const float LocalHurt = 0.5f;
        public const float Meteor = 0.6f;
        /// <summary>TEMP: 이 반지름(유닛) 이상인 유성이 Meteor만큼 흔든다. 더 작으면 반지름에 비례해 약하게.</summary>
        public const float MeteorFullRadius = 2.6f;
        public const float BossDeath = 0.85f;

        static float trauma;
        static float phase;
        static int sampledFrame = -1;
        static Vector2 lastOffset;

        public static float Trauma => trauma;

        /// <summary>흔들림을 더한다. 여러 번 겹치면 쌓이고(최대 1), 다시 처음부터가 아니라 이어서 줄어든다.</summary>
        public static void Add(float amount)
        {
            if (Strength <= 0f || amount <= 0f) return;
            trauma = Mathf.Clamp01(trauma + amount);
        }

        /// <summary>흔들림을 바로 멈춘다 (씬이 바뀔 때 등).</summary>
        public static void Clear()
        {
            trauma = 0f;
            lastOffset = Vector2.zero;
        }

        /// <summary>
        /// 이번 프레임의 화면 밀림 (픽셀, 소수). 한 프레임에 여러 번 불러도 한 번만 줄어든다.
        /// 매 프레임 무작위로 튀면 지지직거리므로, 서로 다른 빠르기의 사인파를 더해 부드럽게 흔든다.
        /// </summary>
        public static Vector2 SamplePixels()
        {
            if (sampledFrame == Time.frameCount) return lastOffset;
            sampledFrame = Time.frameCount;
            if (trauma <= 0f)
            {
                lastOffset = Vector2.zero;
                return lastOffset;
            }
            float dt = Time.unscaledDeltaTime;
            trauma = Mathf.Max(0f, trauma - Decay * dt);
            phase += dt * 30f;
            float shake = trauma * trauma * Mathf.Clamp01(Strength);
            float x = 0.6f * Mathf.Sin(phase * 1.7f) + 0.4f * Mathf.Sin(phase * 3.1f + 1.3f);
            float y = 0.6f * Mathf.Sin(phase * 2.3f + 0.7f) + 0.4f * Mathf.Sin(phase * 3.7f + 2.1f);
            lastOffset = new Vector2(x, y * 0.7f) * (MaxOffsetPixels * shake);
            return lastOffset;
        }
    }
}
