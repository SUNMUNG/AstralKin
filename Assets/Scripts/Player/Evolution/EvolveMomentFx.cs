using System.Collections.Generic;
using AstralKin.Combat;
using AstralKin.Vfx;
using UnityEngine;

namespace AstralKin.Player
{
    /// <summary>
    /// 진화하는 순간 연출 (12/8 SH가 고른 후보 C '별자리 상승').
    /// 발밑에 별 6개짜리 별자리 고리가 깔리고, 빛기둥이 솟고 고리 두 개가 몸을 타고 올라간다.
    /// 그 사이 몸이 하얗게 빛나고(흰 실루엣), 하얀 동안 새 형태의 모습으로 바뀐다 (바꾸는 일은 PlayerForm이 SwapTime에 한다).
    /// 그림: Assets/Art/Effects/Evolve/fx_evolve_back.png(몸 뒤), fx_evolve_front.png(몸 앞). 117x111 칸 20장, 16fps = 1.25초.
    /// 이펙트 색은 새 형태의 effectRamp로 바꾼다 (FxRecolor, 스킬 이펙트와 같은 규칙). ramp가 비어 있으면 그림 색(남색) 그대로.
    /// PlayerForm이 진화할 때 붙이고 Play를 부른다. 다른 사람의 플레이어는 옵션 '다른 사람 이펙트'를 따른다.
    /// </summary>
    [DefaultExecutionOrder(10010)] // 몸 그림·정렬 값(PlayerVisibility 10000)이 이번 프레임 값으로 정해진 뒤에 따라 한다
    public class EvolveMomentFx : MonoBehaviour
    {
        const float PPU = 32f, Fps = 16f;
        const int Frames = 20, FW = 117, FH = 111;
        // 그림 칸 안에서 몸(80x80 대기 그림)의 왼쪽 위가 (19, 20)에 온다. 몸 그림의 발 선은 80x80 칸의 66줄,
        // 기준점은 발 선보다 23px 위 (StarChildSkillFx.FootBelowPivot과 같은 값).
        const float PivotX = (19f + 40f) / FW;
        const float PivotY = (FH - (20f + 66f - 23f)) / FH;

        /// <summary>연출 전체 길이 (초).</summary>
        public const float Duration = Frames / Fps;
        /// <summary>새 형태로 바뀌는 때 (초). 몸이 가장 하얀 때.</summary>
        public const float SwapTime = 0.5f * Duration;
        // 흰 실루엣을 켜고 끄는 때 (초). 페이지 목업(0.45~0.55 가장 하얌)에 맞춘 값. 반투명 없이 켜고 끄기만 한다.
        const float WhiteOn = 0.4f * Duration, WhiteOff = 0.62f * Duration;

        SpriteRenderer body, backR, frontR, whiteR;
        PlayerMotor motor;
        Texture2D backSrc, frontSrc;
        Shader fillShader;
        Material fillMat;
        FxRecolor recolor;
        Sprite[] back, front;
        readonly List<Object> made = new List<Object>();
        float start = -1f;

        public bool Ready => backSrc != null && frontSrc != null && body != null;

        public void Init(SpriteRenderer bodyRenderer, PlayerMotor m, Texture2D backSheet, Texture2D frontSheet, Shader fill)
        {
            body = bodyRenderer; motor = m; backSrc = backSheet; frontSrc = frontSheet; fillShader = fill;
            if (!Ready) return;
            backR = MakeLayer("EvolveFx back");
            frontR = MakeLayer("EvolveFx front");
            whiteR = MakeLayer("EvolveFx white");
        }

        /// <summary>연출을 처음부터 재생한다. ramp = 새 형태의 이펙트 색 (비어 있으면 그림 색 그대로).</summary>
        public void Play(Color[] ramp)
        {
            if (!Ready) return;
            if (!FxRecolor.Same(recolor, ramp) || back == null)
            {
                Clear();
                if (recolor != null) recolor.Release();
                recolor = FxRecolor.From(ramp);
                back = Slice(backSrc);
                front = Slice(frontSrc);
            }
            start = Time.time;
        }

        Sprite[] Slice(Texture2D src)
        {
            var tex = recolor != null ? recolor.Texture(src) : src;
            int cols = Mathf.Max(1, tex.width / FW);
            var frames = new Sprite[Frames];
            for (int f = 0; f < Frames; f++)
            {
                frames[f] = Sprite.Create(tex, new Rect(f % cols * FW, tex.height - (f / cols + 1) * FH, FW, FH), new Vector2(PivotX, PivotY), PPU, 0u, SpriteMeshType.FullRect);
                frames[f].hideFlags = HideFlags.HideAndDontSave;
                made.Add(frames[f]);
            }
            return frames;
        }

        SpriteRenderer MakeLayer(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(body.transform, false);
            var r = AstralKin.Vfx.FxGlow.Apply(go.AddComponent<SpriteRenderer>());
            r.enabled = false;
            return r;
        }

        void LateUpdate()
        {
            if (start < 0f || !Ready) return;
            float t = Time.time - start;
            int f = Mathf.FloorToInt(t * Fps);
            bool on = f >= 0 && f < Frames && back != null && front != null && (motor == null || !motor.IsDowned);
            if (!on)
            {
                start = -1f;
                backR.enabled = frontR.enabled = whiteR.enabled = false;
                return;
            }
            // 다른 사람의 플레이어면 옵션 '다른 사람 이펙트'를 따른다 (줄임 = 옅게, 끔 = 그리지 않음).
            float a = motor != null && motor.IsRemote ? OtherPlayerFx.Alpha : 1f;
            backR.sprite = back[f];
            frontR.sprite = front[f];
            Place(backR, -2, a);
            Place(frontR, 3, a);

            // 흰 실루엣: 몸 그림을 한 색으로 채우는 셰이더(구르기 무적 테두리와 같은 것). 옅게 그릴 수 없어서 '줄임'·'끔'이면 그리지 않는다.
            bool white = t >= WhiteOn && t < WhiteOff && a >= 1f && body.sprite != null && FillMaterial() != null;
            whiteR.enabled = white;
            if (white)
            {
                whiteR.sprite = body.sprite;
                whiteR.flipX = body.flipX;
                whiteR.sharedMaterial = fillMat;
                whiteR.color = new Color32(0xf6, 0xfd, 0xfd, 0xff);
                whiteR.sortingLayerID = body.sortingLayerID;
                whiteR.sortingOrder = body.sortingOrder + 2; // 발밑 고리 앞쪽(+1)보다 위, 앞 이펙트(+3)보다 아래
            }
        }

        void Place(SpriteRenderer r, int orderOffset, float a)
        {
            r.enabled = a > 0f;
            r.color = new Color(1f, 1f, 1f, a);
            r.sortingLayerID = body.sortingLayerID;
            r.sortingOrder = body.sortingOrder + orderOffset;
        }

        Material FillMaterial()
        {
            if (fillMat != null) return fillMat;
            var sh = fillShader != null ? fillShader : Shader.Find("AstralKin/RollFxFill");
            if (sh == null) return null;
            fillMat = new Material(sh) { name = "EvolveFxWhite", hideFlags = HideFlags.DontSave };
            return fillMat;
        }

        void Clear()
        {
            foreach (var o in made) if (o != null) Destroy(o);
            made.Clear();
            back = front = null;
        }

        void OnDestroy()
        {
            foreach (var r in new[] { backR, frontR, whiteR }) if (r != null) Destroy(r.gameObject);
            Clear();
            if (recolor != null) recolor.Release();
            if (fillMat != null) Destroy(fillMat);
        }
    }
}
