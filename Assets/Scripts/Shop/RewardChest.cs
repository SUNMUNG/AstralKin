using System.Collections.Generic;
using AstralKin.GameUI;
using AstralKin.Inventory;
using AstralKin.Player;
using UnityEngine;

namespace AstralKin.Shop
{
    /// <summary>
    /// 보상 상자. 이 PC의 플레이어가 다가가면 열린다 (네트워크 오브젝트가 아니다. RoomReward가 PC마다 하나씩 만든다).
    /// - Item: 아이템 하나를 바로 준다 (+ 재화). 아이템은 NK의 인벤토리(PlayerInventory.Acquire)로 들어가고, 넣을 칸은 인벤토리 화면에서 고른다.
    /// - Choice: 아이템 3개를 보여 주고 하나를 고르게 한다 (ChoiceView). 고르는 동안은 움직이지 않는다.
    /// 아이템은 NK의 ItemDrops로 뽑는다 (상자·보스마다 등급 확률이 다르다).
    /// TEMP: 상자 그림과 여는 거리는 임시.
    /// </summary>
    public class RewardChest : MonoBehaviour
    {
        public enum Mode : byte { Item, Choice }

        [SerializeField] SpriteRenderer body;
        [SerializeField] Sprite openSprite;
        [Tooltip("이 거리(유닛) 안으로 들어오면 열린다")]
        [SerializeField] float openRadius = 0.8f;
        [SerializeField] CurrencyPickup currencyPrefab;
        [Tooltip("고르기 상자(엘리트·보스)의 색")]
        [SerializeField] Color choiceTint = new Color(1f, 0.9f, 0.55f, 1f);
        [SerializeField] int choiceCount = 3;
        [Tooltip("보스 보상 선택지에 진화의 돌이 나올 확률 (0~1). 테스트 기획 Q11, 16-3")]
        [Range(0f, 1f)] [SerializeField] float bossStoneChance = 0.2f;

        static readonly string[] GradeNames = { "일반", "희귀", "전설", "신화" };
        static readonly int[] GradeColors = { 0xC0C1DB, 0x6FA0E3, 0xF0BE55, 0xC683ED };

        Mode mode = Mode.Item;
        DropSource source = DropSource.Chest;
        int currencyMin, currencyMax;
        string label = "상자";
        bool opened, choosing, warned;
        /// <summary>고르기 화면을 띄운 플레이어 (고르는 동안 움직이지 못하게 했다가 되돌린다).</summary>
        PlayerMotor chooser;
        /// <summary>고르기 상자가 뽑아 둔 선택지.</summary>
        List<ItemData> rolled;

        /// <summary>이 PC에 있는 보상 상자 전부 (테스트 봇이 찾아간다).</summary>
        public static readonly List<RewardChest> All = new List<RewardChest>();

        public bool Opened => opened;

        void OnEnable() => All.Add(this);

        void OnDisable()
        {
            All.Remove(this);
            // 고르는 중에 상자가 사라지면 (판이 끝나 방이 치워짐 등) 카드를 닫고 움직임을 되돌린다.
            // 예전에는 카드가 마을까지 남아서 마을에서 보상을 고를 수 있었다 (12/9 NK).
            CancelChoice();
        }

        /// <summary>판이 끝났는지 (최종 보스를 깼거나, 판을 끝내고 마을로 돌아옴). 이때부터는 상자를 열 수 없다.</summary>
        static bool RunOver
        {
            get
            {
                var run = AstralKin.Map.RunDirector.Instance;
                return run != null && run.CurrentPhase == AstralKin.Map.RunDirector.Phase.RunCleared;
            }
        }

        /// <summary>
        /// 열지 않은 상자를 치운다 (판이 끝났을 때 RoomReward가 부른다). 고르는 중이면 카드를 닫고 아무것도 주지 않는다.
        /// 판이 끝나면 마을에서 모든 것이 처음으로 돌아가므로, 그 뒤에 받는 보상은 쓸 데가 없다.
        /// </summary>
        public void Discard()
        {
            if (opened) return;
            CancelChoice();
            opened = true;
            Destroy(gameObject);
        }

        void CancelChoice()
        {
            if (!choosing) return;
            choosing = false;
            var view = ChoiceView.Instance;
            if (view != null && view.IsOpen) view.Hide();
            if (chooser != null && !chooser.IsDowned) chooser.InputEnabled = true;
            chooser = null;
        }

        /// <summary>RoomReward가 만든 직후에 부른다.</summary>
        public void Setup(Mode mode, DropSource source, int currencyMin, int currencyMax, string label)
        {
            this.mode = mode;
            this.source = source;
            this.currencyMin = currencyMin;
            this.currencyMax = currencyMax;
            this.label = label;
            if (body != null && mode == Mode.Choice) body.color = choiceTint;
        }

        void Awake()
        {
            if (body == null) body = GetComponentInChildren<SpriteRenderer>();
        }

        void Update()
        {
            if (opened) return;
            if (RunOver) { Discard(); return; }
            if (choosing)
            {
                // 다른 곳에서 카드를 닫았으면 (판 결과 화면이 뜰 때 등) 고르기를 그만두고 움직임을 되돌린다. 상자는 그대로 둔다.
                var view = ChoiceView.Instance;
                if (view == null || !view.IsOpen) CancelChoice();
                return;
            }
            var motor = PlayerMotor.Local;
            if (motor == null || motor.IsDowned) return;
            if (Vector2.Distance(motor.transform.position, transform.position) > openRadius) return;
            var inventory = motor.GetComponent<PlayerInventory>();
            if (inventory == null || ItemDrops.Database == null)
            {
                if (!warned) Debug.LogWarning("[RewardChest] 인벤토리나 아이템 목록이 없어서 열 수 없습니다.", this);
                warned = true;
                return;
            }
            if (mode == Mode.Choice) OpenChoice(motor, inventory);
            else OpenItem(inventory);
        }

        void OpenItem(PlayerInventory inventory)
        {
            var item = ItemDrops.Roll(source);
            AstralKin.Combat.ItemReveal.SetSource(transform.position); // 12/10: 아이템이 상자에서 나타나는 연출
            if (item != null) inventory.Acquire(item);
            int coins = currencyMax > 0 ? Random.Range(currencyMin, currencyMax + 1) : 0;
            DropCurrency(coins);
            Debug.Log($"[RewardChest] {label} 열림: {(item != null ? item.displayName : "없음")}, 재화 {coins}");
            MarkOpened();
        }

        void OpenChoice(PlayerMotor motor, PlayerInventory inventory)
        {
            // 카드가 중간에 닫혔다가 다시 열려도 같은 선택지를 보여 준다 (다시 열어 새로 뽑는 것을 막는다)
            if (rolled == null) rolled = RollDistinct(choiceCount);
            var items = rolled;
            if (items.Count == 0) { MarkOpened(); return; }
            var view = ChoiceView.Instance;
            if (view == null)
            {
                AstralKin.Combat.ItemReveal.SetSource(transform.position);
                inventory.Acquire(items[0]);
                Debug.Log($"[RewardChest] {label}: 고르기 화면이 없어서 첫 아이템을 줌: {items[0].displayName}");
                MarkOpened();
                return;
            }
            var cards = new List<ChoiceView.Card>();
            foreach (var it in items) cards.Add(ToCard(it));
            choosing = true;
            chooser = motor;
            motor.InputEnabled = false;
            view.ShowCards($"{label}: 아이템 하나를 고르세요", cards, index =>
            {
                if (!choosing) return; // 이미 취소된 고르기
                choosing = false;
                chooser = null;
                if (motor != null && !motor.IsDowned) motor.InputEnabled = true;
                if (index < 0 || index >= items.Count) return;
                var pick = items[index];
                var inv = motor != null ? motor.GetComponent<PlayerInventory>() : null;
                AstralKin.Combat.ItemReveal.SetSource(transform.position); // 고른 아이템이 상자에서 나타난다
                if (inv != null) inv.Acquire(pick);
                Debug.Log($"[RewardChest] {label} 고름: {pick.displayName} ({GradeName(pick.grade)})");
                MarkOpened();
            });
        }

        List<ItemData> RollDistinct(int count)
        {
            var list = new List<ItemData>();
            for (int tries = 0; tries < count * 10 && list.Count < count; tries++)
            {
                var it = ItemDrops.Roll(source);
                if (it != null && !list.Contains(it)) list.Add(it);
            }
            // Q11: 보스 보상 선택지에 가끔 진화의 돌이 나와서 아이템 대신 고를 수 있다
            if (source == DropSource.Boss && list.Count > 0 && Random.value < bossStoneChance && ItemDrops.Database != null)
            {
                foreach (var it in ItemDrops.Database.items)
                {
                    if (it == null || it.kind != ItemKind.EvolutionStone) continue;
                    list[list.Count - 1] = it;
                    break;
                }
            }
            return list;
        }

        /// <summary>아이템을 고르기 화면의 카드로 바꾼다 (시작 아이템 고르기도 쓴다).</summary>
        public static ChoiceView.Card ToCard(ItemData it)
        {
            var color = ChoiceView.Hex(GradeColors[Mathf.Clamp((int)it.grade, 0, 3)]);
            string synergy = it.SynergyLabel; // 12/8 NK: 시너지를 설명 첫 줄에
            return new ChoiceView.Card
            {
                Title = it.displayName,
                Description = string.IsNullOrEmpty(synergy) ? it.SummaryText : synergy + "\n" + it.SummaryText,
                Preview = it.icon,
                Tint = it.icon != null ? Color.white : color,
                Frame = color,
                Badge = GradeName(it.grade),
                Item = it // 12/8 SH: 금빛 카드가 등급·시너지 칩과 설명을 아이템에서 바로 그린다
            };
        }

        static string GradeName(ItemGrade g) => GradeNames[Mathf.Clamp((int)g, 0, 3)];

        void DropCurrency(int amount)
        {
            if (currencyPrefab == null || amount <= 0) return;
            for (int i = 0; i < amount; i++)
            {
                Vector2 scatter = Random.insideUnitCircle * 0.6f;
                var pickup = Instantiate(currencyPrefab, (Vector2)transform.position + scatter, Quaternion.identity);
                pickup.Amount = 1;
            }
        }

        void MarkOpened()
        {
            opened = true;
            if (body == null) return;
            if (openSprite != null) body.sprite = openSprite;
            body.color = new Color(body.color.r * 0.7f, body.color.g * 0.7f, body.color.b * 0.7f, 1f);
        }
    }
}
