# 효과음 출처 (TEMP, NK 2026-12-09)

`Resources/Sfx_TEMP/`의 효과음 55개는 모두 **PixelLab**(https://www.pixellab.ai)의 소리 생성 기능(`create_sound_effect`)으로 2026-12-09에 NK 계정에서 만든 **임시 소리**다. 무료·외부 소리 에셋은 섞여 있지 않다.
PixelLab 이용 약관상 만든 결과물은 만든 사람이 쓰고 배포할 수 있다. 최종 소리는 SH가 정한다. 최종 소리가 나오면 같은 이름(`sfx_<이름>_TEMP`)의 파일을 바꾸거나 `Assets/Scripts/Sound/Sfx.cs`의 표를 고친다.

## 만든 뒤 손본 것 (모든 파일 공통)

- 스테레오 → 모노, 30~50Hz 아래를 잘랐다, 앞뒤 무음을 잘랐다, 앞 3ms·뒤 40ms 이상 페이드, 소리 크기를 서로 비슷하게 맞췄다 (16비트 44.1kHz WAV).
- `stardust_short`: 길게 난 한 음을 "삐-삑" 두 번으로 잘랐다 (0.25초). `ping`: 일정하게 난 음에 빠른 감쇠를 걸었다. `deny`: 앞 0.28초만 남겼다.
- 처음 만든 것이 무음이거나 너무 작거나 너무 높은 소리만 난 7개(`ui_close`, `inv_place`, `interact`, `charge_full`, `skill_heal`, `meta_buy`, `coin`)는 프롬프트를 바꿔 다시 만든 것을 썼다. 아래 표는 실제로 쓴 프롬프트다.
- 각 WAV 끝에 C2PA(콘텐츠 출처 표시) 정보가 5.7KB쯤 붙어 있다. "Claude가 사용자 요청으로 건넨 파일"이라는 표시이고, 소리 데이터는 그대로다.
- AI(Claude)는 소리를 들을 수 없어 파형(길이·크기·무음·음높이)만 점검했다. **사람 귀로 듣는 확인은 아직 안 했다.** 게임 중 F4(시험 패널)로 하나씩 들어 볼 수 있다.

## 목록

| 파일 | 쓰는 곳 | PixelLab 이름 | 요청 길이(초) | 프롬프트 |
|---|---|---|---|---|
| `sfx_attack_TEMP.wav` | 기본 공격 | AstralKin sfx_attack TEMP | 0.5 | quick light magical sword swing whoosh, airy blade slash, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_heavy_TEMP.wav` | 강공격 | AstralKin sfx_heavy TEMP | 0.9 | heavy charged sword slash release, deep powerful whoosh ending in a shimmering impact, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_charge_start_TEMP.wav` | 강공격 모으기 시작 | AstralKin sfx_charge_start TEMP | 0.8 | energy charging up, magical hum rising in pitch, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_charge_full_TEMP.wav` | 강공격 가득 모임 | AstralKin sfx_charge_full TEMP v2 | 1.0 | charge complete notification, single bright bell ding, mid-high pitch, 8-bit chiptune, clean, no voice, no background music |
| `sfx_skill_q_TEMP.wav` | Q 검기 | AstralKin sfx_skill_q TEMP | 0.8 | crescent energy wave projectile fired, bright whoosh with sparkling tail, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_skill_heal_TEMP.wav` | E 회복 | AstralKin sfx_skill_heal TEMP v2 | 1.0 | healing spell, gentle ascending harp arpeggio with a warm soft tone, 16-bit RPG heal sound effect, clean, no voice, no background music |
| `sfx_skill_dash_TEMP.wav` | E 돌진 베기 | AstralKin sfx_skill_dash TEMP | 0.7 | fast dash slash, sharp whoosh followed by a blade cut, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_ult_TEMP.wav` | R 사용 | AstralKin sfx_ult TEMP | 1.5 | ultimate skill activation, cosmic energy rising then a starburst explosion, epic, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_ult_ready_TEMP.wav` | R 게이지 가득 | AstralKin sfx_ult_ready TEMP | 0.7 | ultimate ready notification, shining two-note chime with sparkle, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_dash_TEMP.wav` | 대시 | AstralKin sfx_dash TEMP | 0.5 | quick dodge roll, short soft air swish, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_hurt_TEMP.wav` | 피격 | AstralKin sfx_hurt TEMP | 0.5 | player takes damage, short low thud with a soft digital crunch, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_down_TEMP.wav` | 쓰러짐 | AstralKin sfx_down TEMP | 1.2 | player defeated, sad descending tones fading out, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_revive_TEMP.wav` | 일어남 | AstralKin sfx_revive TEMP | 1.2 | revive, hopeful ascending chime with sparkle, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_stardust_short_TEMP.wav` | 별가루 부족 | AstralKin sfx_stardust_short TEMP | 0.5 | not enough energy, short soft low double beep, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_enemy_hit_TEMP.wav` | 적 피격 | AstralKin sfx_enemy_hit TEMP | 0.5 | sword hits a small monster, short punchy thwack impact, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_enemy_die_TEMP.wav` | 적 처치 | AstralKin sfx_enemy_die TEMP | 0.5 | small monster defeated, soft pop and poof with a tiny sparkle, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_boss_appear_TEMP.wav` | 보스 싸움 시작 | AstralKin sfx_boss_appear TEMP | 1.6 | boss appears, ominous deep rumble and a low dark horn hit, cosmic menace, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_boss_die_TEMP.wav` | 보스 처치 | AstralKin sfx_boss_die TEMP | 1.6 | boss defeated, big explosion then crumbling and a bright sparkle shower, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_fight_start_TEMP.wav` | 싸움 시작 | AstralKin sfx_fight_start TEMP | 0.7 | battle start alert, heavy doors slam shut with a short tense sting, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_room_clear_TEMP.wav` | 방 클리어 | AstralKin sfx_room_clear TEMP | 1.2 | room cleared, cheerful victory jingle of three ascending notes, short retro chiptune jingle, 16-bit game, no voice |
| `sfx_map_clear_TEMP.wav` | 맵 클리어 | AstralKin sfx_map_clear TEMP | 2.4 | stage clear fanfare, triumphant melody with a sparkling finish, short retro chiptune jingle, 16-bit game, no voice |
| `sfx_run_clear_TEMP.wav` | 판 클리어 | AstralKin sfx_run_clear TEMP | 3.2 | final victory fanfare, grand triumphant melody with a starry shimmering ending, short retro chiptune jingle, 16-bit game, no voice |
| `sfx_game_over_TEMP.wav` | 전멸 | AstralKin sfx_game_over TEMP | 2.0 | game over, somber slow descending melody, short retro chiptune jingle, 16-bit game, no voice |
| `sfx_result_TEMP.wav` | 결과 화면 | AstralKin sfx_result TEMP | 1.2 | results screen appears, calm soft tally chime sequence, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_coin_TEMP.wav` | 재화 줍기 | AstralKin sfx_coin TEMP v3b | 0.6 | collecting a small gem, one short bright bell pling, high pitch, quick decay, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_item_get_TEMP.wav` | 아이템 얻음 | AstralKin sfx_item_get TEMP | 0.6 | item pickup, bright cheerful two-note chime, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_item_get_high_TEMP.wav` | 전설·신화·진화의 돌 얻음 | AstralKin sfx_item_get_high TEMP | 1.0 | legendary item obtained, shimmering magical ascending arpeggio, glorious, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_consumable_use_TEMP.wav` | 소모품 사용 | AstralKin sfx_consumable_use TEMP | 1.0 | drinking a potion, short gulp followed by a sparkle, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_deny_TEMP.wav` | 안 됨 (재화 부족 등) | AstralKin sfx_deny TEMP | 0.5 | action denied, short soft low error buzz, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_evolve_TEMP.wav` | 진화 | AstralKin sfx_evolve TEMP | 1.6 | evolution transformation, rising magical swell ending in a bright starburst, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_interact_TEMP.wav` | F로 쓰기 (마을 시설, 봉인된 벽) | AstralKin sfx_interact TEMP v2 | 1.0 | interact confirm, single bright soft marimba note blip, mid-high pitch, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_chest_open_TEMP.wav` | 상자 열림 | AstralKin sfx_chest_open TEMP | 0.8 | treasure chest opening, wooden creak and latch click then a sparkle, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_cards_show_TEMP.wav` | 고르기 카드 뜸 | AstralKin sfx_cards_show TEMP | 0.6 | three cards dealt quickly, soft paper swishes, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_card_pick_TEMP.wav` | 카드 고름 | AstralKin sfx_card_pick TEMP | 0.5 | card selected, confirm chime with a soft sparkle, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_door_pass_TEMP.wav` | 다음 방으로 | AstralKin sfx_door_pass TEMP | 0.5 | moving through a doorway into the next room, short soft transition whoosh, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_portal_open_TEMP.wav` | 포털 열림 | AstralKin sfx_portal_open TEMP | 1.4 | magic portal opening, swirling cosmic energy with a rising hum, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_warp_TEMP.wav` | 포털 이동 (판 시작, 다음 맵) | AstralKin sfx_warp TEMP | 1.2 | teleport warp, fast swirling whoosh with a shimmering tail, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_wall_hit_TEMP.wav` | 금 간 벽 때림 | AstralKin sfx_wall_hit TEMP | 0.5 | hitting a cracked stone wall, dull rocky knock with small debris, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_wall_break_TEMP.wav` | 금 간 벽 부서짐 | AstralKin sfx_wall_break TEMP | 1.0 | stone wall crumbling and breaking apart, rocks falling, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_seal_open_TEMP.wav` | 봉인된 벽 열림 | AstralKin sfx_seal_open TEMP | 1.0 | magical seal unlocking, glassy shatter followed by a mystical chime, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_ping_TEMP.wav` | 핑 | AstralKin sfx_ping TEMP | 0.5 | map ping marker, one clear friendly sonar blip, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_shop_open_TEMP.wav` | 상점 열기 | AstralKin sfx_shop_open TEMP | 0.7 | entering a shop, small friendly door bell jingle, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_buy_TEMP.wav` | 사기 (재화 씀) | AstralKin sfx_buy TEMP | 0.5 | purchase, coins clinking, short cha-ching, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_slot_spin_TEMP.wav` | 슬롯머신 도는 중 | AstralKin sfx_slot_spin TEMP | 1.0 | slot machine reels spinning, fast ticking rattle, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_slot_stop_TEMP.wav` | 슬롯머신 멈춤 | AstralKin sfx_slot_stop TEMP | 0.6 | slot machine stops, reward ding with a short sparkle, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_inv_place_TEMP.wav` | 궤도에 넣기 | AstralKin sfx_inv_place TEMP v2 | 1.0 | placing an item into an inventory slot, soft wooden tap click with a tiny chime, clearly audible, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_inv_remove_TEMP.wav` | 궤도에서 빼기 | AstralKin sfx_inv_remove TEMP | 0.5 | item taken out of a slot, soft short pop, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_inv_rotate_TEMP.wav` | 고리 돌리기 | AstralKin sfx_inv_rotate TEMP | 0.5 | dial ring rotating one notch, soft mechanical ratchet click, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_spoke_lock_TEMP.wav` | 줄기 잠금 | AstralKin sfx_spoke_lock TEMP | 0.5 | small lock clicking shut, metallic latch, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_synergy_on_TEMP.wav` | 시너지 켜짐 | AstralKin sfx_synergy_on TEMP | 0.8 | synergy activated, bright harmonic power chime rising, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_meta_buy_TEMP.wav` | 별빛으로 구매 | AstralKin sfx_meta_buy TEMP v2 | 1.0 | upgrade unlocked, bright ascending three-note chime, 16-bit RPG level up blip, short, clean, no voice, no background music |
| `sfx_ui_hover_TEMP.wav` | 버튼 위에 올림 | AstralKin sfx_ui_hover TEMP | 1.0 | menu cursor hover, one very short soft tick, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_ui_click_TEMP.wav` | 버튼 누름 | AstralKin sfx_ui_click TEMP | 0.5 | menu button click, one short crisp click, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_ui_open_TEMP.wav` | 창 열기 | AstralKin sfx_ui_open TEMP | 0.5 | menu window opening, short soft upward swish, retro 16-bit pixel game sound effect, clean, no voice, no background music |
| `sfx_ui_close_TEMP.wav` | 창 닫기 | AstralKin sfx_ui_close TEMP v2 | 1.0 | menu window closing, short soft descending two-note blip, clearly audible, retro 16-bit pixel game sound effect, clean, no voice, no background music |
