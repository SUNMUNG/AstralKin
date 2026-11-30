using System;
using System.Collections;
using System.Collections.Generic;
using AstralKin.Combat;
using AstralKin.Shared;
using UnityEngine;

namespace AstralKin.Player
{
    /// <summary>
    /// 진화의 방. 이 프리팹을 방 안에 놓으면, 플레이어가 영역에 들어왔을 때 진화 갈래를 고르는 화면이 뜬다.
    /// 플레이어마다 따로 고른다 (멀티에서 각자 자기 화면에서 선택).
    /// 어떤 갈래가 나오는지는 층 번호와 EvolutionRules가 정한다. 고를 갈래가 없으면 보상 방이 된다.
    /// 화면은 EvolutionChoiceUI.View(Shared)에 등록된 것을 쓴다.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class EvolutionRoom : MonoBehaviour
    {
        [Tooltip("몇 층의 진화의 방인지 (1~5). 노드 지도(SH)가 방을 놓을 때 넣는다")]
        public int floor = 1;
        [Tooltip("TEMP: 영역을 알려 주는 바닥 표시. 최종 그림이 오면 교체")]
        [SerializeField] SpriteRenderer marker;

        /// <summary>이 방이 보상 방이 됐을 때 (어느 방, 어느 플레이어). 보상 내용은 기획 미정이라 알리기만 한다.</summary>
        public static event Action<EvolutionRoom, PlayerForm> RewardRequested;
        /// <summary>이 방에서 진화했을 때 (어느 방, 어느 플레이어, 새 형태).</summary>
        public static event Action<EvolutionRoom, PlayerForm, CharacterForm> Evolved;

        readonly List<CharacterForm> options = new List<CharacterForm>();
        readonly List<EvolutionOption> viewOptions = new List<EvolutionOption>();
        PlayerForm chooser;
        EvolutionRoomKind chooserKind;
        bool warnedNoView;

        /// <summary>이 PC의 플레이어가 이 방을 이미 썼는지.</summary>
        public bool UsedByLocalPlayer { get; private set; }
        /// <summary>지금 선택 화면이 떠 있는지.</summary>
        public bool Choosing { get; private set; }

        void Awake()
        {
            GetComponent<Collider2D>().isTrigger = true;
            if (marker != null && marker.sprite == null) marker.sprite = ProceduralSprites.Circle(32); // TEMP 도형
            UpdateMarker();
        }

        void OnDisable()
        {
            if (Choosing) Cancel();
        }

        void OnTriggerEnter2D(Collider2D other) => TryOpen(other);
        void OnTriggerStay2D(Collider2D other) => TryOpen(other);

        void TryOpen(Collider2D other)
        {
            if (UsedByLocalPlayer || Choosing) return;
            var motor = other.GetComponentInParent<PlayerMotor>();
            if (motor == null || motor != PlayerMotor.Local || motor.IsDowned) return;
            var form = motor.GetComponent<PlayerForm>();
            if (form == null) return;

            var kind = EvolutionRules.OptionsFor(form, floor, options);
            if (kind == EvolutionRoomKind.Reward)
            {
                MarkUsed(form);
                RewardRequested?.Invoke(this, form);
                return;
            }

            var view = EvolutionChoiceUI.View;
            if (view == null)
            {
                if (!warnedNoView) Debug.LogWarning("EvolutionRoom: 진화 선택 화면(EvolutionChoiceUI.View)이 없습니다.", this);
                warnedNoView = true;
                return;
            }

            Choosing = true;
            chooser = form;
            chooserKind = kind;
            motor.InputEnabled = false; // 고르는 동안은 움직이지 않는다

            viewOptions.Clear();
            foreach (var f in options)
            {
                viewOptions.Add(new EvolutionOption
                {
                    Title = f.displayName,
                    Description = f.description,
                    Preview = f.animSet != null ? f.animSet.Rotation(Dir5.S) : null,
                    Tint = f.tint,
                    IsHidden = f.isHidden
                });
            }
            view.Show(kind == EvolutionRoomKind.HiddenEvolve ? "Hidden Evolution" : "Evolution", viewOptions, OnChosen);
        }

        void OnChosen(int index)
        {
            if (!Choosing || chooser == null) return;
            var form = chooser;
            var pick = options[Mathf.Clamp(index, 0, options.Count - 1)];
            Choosing = false;
            EvolutionChoiceUI.View?.Hide();

            if (chooserKind == EvolutionRoomKind.HiddenEvolve) EvolutionRules.ConsumeEvolutionStone(form);
            MarkUsed(form);
            form.Evolve(pick);
            Evolved?.Invoke(this, form, pick);
            StartCoroutine(UnlockAfter(form.GetComponent<PlayerMotor>(), form.EvolveEffectTime));
        }

        IEnumerator UnlockAfter(PlayerMotor motor, float seconds)
        {
            yield return new WaitForSeconds(seconds);
            if (motor != null && !motor.IsDowned) motor.InputEnabled = true;
        }

        void Cancel()
        {
            Choosing = false;
            EvolutionChoiceUI.View?.Hide();
            if (chooser != null)
            {
                var motor = chooser.GetComponent<PlayerMotor>();
                if (motor != null && !motor.IsDowned) motor.InputEnabled = true;
            }
        }

        void MarkUsed(PlayerForm form)
        {
            UsedByLocalPlayer = true;
            chooser = form;
            form.FormChanged -= OnChooserFormChanged;
            form.FormChanged += OnChooserFormChanged;
            UpdateMarker();
        }

        void OnChooserFormChanged(CharacterForm previous, CharacterForm current)
        {
            // 새 판이 시작돼 1단으로 돌아가면 방도 다시 쓸 수 있다.
            if (chooser != null && chooser.Character != null && current == chooser.Character.baseForm) ResetUse();
        }

        /// <summary>이 방을 다시 쓸 수 있게 한다 (새 판 시작).</summary>
        public void ResetUse()
        {
            UsedByLocalPlayer = false;
            UpdateMarker();
        }

        void UpdateMarker()
        {
            if (marker == null) return;
            marker.color = UsedByLocalPlayer ? new Color(0.5f, 0.5f, 0.6f, 0.15f) : new Color(1f, 0.9f, 0.5f, 0.35f);
        }
    }
}
