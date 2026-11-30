# AstralKin 협업 규칙 (AI 어시스턴트용)

이 파일은 AstralKin 저장소에서 일하는 AI 코딩 어시스턴트가 따라야 할 규칙이다.
사용자는 Git/GitHub와 협업이 처음일 수 있다. **명령을 대신 실행하기 전에 지금 무엇을 왜 하는지 한두 문장으로 설명하고**, 아래 체크리스트를 작업 시작과 끝마다 먼저 상기시켜라. 사용자와는 한국어로 대화한다.

## 1. 프로젝트와 저장소 구조

- Unity 프로젝트 (에디터 버전 `6000.6.9f1`, `ProjectSettings/ProjectVersion.txt` 기준). 다른 버전으로 열지 않는다. 버전이 다르면 작업 전에 사용자에게 알려라.
- 원격 저장소: `https://github.com/SUNMUNG/AstralKin` (비공개)
- 인원: 2명
  - **SUNMUNG**: 저장소 관리자. PR을 리뷰하고 머지한다.
  - **gkshrnr89**: 협업자. 브랜치에서 작업하고 PR을 보낸다.
- 큰 바이너리(이미지, 사운드, 모델, 영상, 폰트 등)는 **Git LFS**로 관리된다 (`.gitattributes` 참고).

## 2. 저장소에 걸린 규칙 (GitHub 룰셋 "main 보호")

이 규칙은 GitHub가 강제한다. 우회하려 하지 말고, 막히면 사용자에게 이유를 설명하라.

- `main`에 **직접 push 불가**. 모든 변경은 브랜치 → Pull Request(PR)로만 들어간다.
- PR 머지에는 **승인 1개** 필요, 코드오너(SUNMUNG) 리뷰 필요.
- PR에 새 커밋을 올리면 **기존 승인이 취소**된다 (다시 승인받아야 함).
- 리뷰 코멘트가 **모두 해결(Resolve)** 되어야 머지 가능.
- 머지 방식은 **Squash 머지만** 가능. 머지 후 원격 브랜치는 자동 삭제된다.
- `main`에 force push, `main` 삭제 불가.

## 3. 절대 하지 말 것

- `main` 브랜치에서 직접 커밋하거나 `git push origin main` 하지 않는다.
- `git push --force`를 쓰지 않는다. 내 브랜치를 rebase해서 꼭 필요하면 `git push --force-with-lease`만, 그리고 사용자에게 먼저 설명하고 동의를 받는다.
- `git reset --hard`, `git clean -fd`, `git checkout -- .` 처럼 **작업 내용을 지우는 명령**은 사용자 동의 없이 실행하지 않는다. 실행 전에 무엇이 사라지는지 말하라.
- 비밀번호, API 키, 토큰, 개인 정보, `.env` 파일을 커밋하지 않는다. 발견하면 커밋하지 말고 사용자에게 알린다.
- `Library/`, `Temp/`, `Obj/`, `Logs/`, `UserSettings/`, `Build/` 등 `.gitignore`에 있는 폴더를 강제로(`git add -f`) 추가하지 않는다.
- 사용자가 요청하지 않은 대규모 리팩터링, 폴더 이동, 패키지 추가/업그레이드, Unity 버전 변경을 하지 않는다. 필요해 보이면 먼저 제안만 한다.
- 다른 사람이 작업 중인 씬(.unity)이나 프리팹을 사전 합의 없이 크게 고치지 않는다 (아래 5절).

## 4. 작업 흐름 체크리스트

### 4-1. 처음 한 번만 (환경 세팅)

1. Git LFS 설치 확인: `git lfs version` → 없으면 설치 후 `git lfs install`
2. 내 정보 설정 (아직 안 했다면):
   `git config --global user.name "<이름>"` / `git config --global user.email "<GitHub에 등록한 이메일>"`
3. Unity Smart Merge 등록 (씬/프리팹 충돌 자동 병합용). `.gitattributes`가 `merge=unityyamlmerge`를 쓰므로 각자 PC에서 한 번 설정해야 한다. 경로는 Unity Hub에 설치된 에디터 경로에 맞춘다 (Windows 기본 예시):
   ```
   git config --global merge.unityyamlmerge.name "Unity SmartMerge"
   git config --global merge.unityyamlmerge.driver "\"C:/Program Files/Unity/Hub/Editor/6000.6.9f1/Editor/Data/Tools/UnityYAMLMerge.exe\" merge -p %O %B %A %A"
   git config --global merge.unityyamlmerge.recursive binary
   ```
   경로에 파일이 실제로 있는지 먼저 확인하라.
4. Unity 설정 확인: Edit > Project Settings > Editor 에서 Version Control Mode = `Visible Meta Files`, Asset Serialization Mode = `Force Text`.

### 4-2. 작업 시작할 때 (매번)

1. `git status` 로 커밋 안 된 변경이 없는지 확인. 있으면 사용자에게 어떻게 할지 묻는다 (커밋 / 임시 보관 `git stash` / 버리기).
2. main 최신화:
   ```
   git switch main
   git pull
   ```
3. 작업용 브랜치 만들기 (main에서 분기):
   ```
   git switch -c <타입>/<짧은-설명>
   ```
   브랜치 이름 규칙: 영어 소문자와 `-`만 사용.
   - `feature/` 새 기능 (예: `feature/player-jump`)
   - `fix/` 버그 수정 (예: `fix/enemy-spawn-null`)
   - `art/` 그래픽·사운드 등 리소스 추가
   - `chore/` 설정, 정리, 문서
4. 하나의 브랜치에는 **하나의 작업 주제**만 담는다. 작업은 작게, PR은 자주.
5. 씬이나 프리팹을 크게 건드릴 예정이면 상대방에게 "OO 씬 작업합니다"라고 미리 알리도록 사용자에게 권한다.

### 4-3. 작업 중

- 의미 있는 단위로 자주 커밋한다. 커밋 전 `git status`와 `git diff`로 의도한 파일만 들어가는지 확인한다.
- 커밋 메시지 형식: `<타입>: <무엇을 했는지 한국어 한 줄>`
  - 예: `feat: 플레이어 점프 추가`, `fix: 적 생성 시 null 오류 수정`, `art: 배경 타일 추가`, `chore: 입력 설정 정리`
- **에셋을 추가/이동/삭제하면 같은 이름의 `.meta` 파일도 함께 커밋**한다. `.meta`가 빠지면 상대방 쪽에서 참조가 깨진다.
- 에셋 이동/이름 변경은 **반드시 Unity 에디터 안에서** 한다 (탐색기에서 옮기면 .meta 연결이 깨진다).
- 커밋 전에 Unity에서 씬/프리팹을 저장(Ctrl+S)했는지 확인한다.
- 컴파일 에러가 있는 상태로 push하지 않는다. Unity 콘솔에 빨간 에러가 없는지 확인을 권한다.
- 하루 작업이 끝나면 완성 전이라도 내 브랜치를 push해서 백업한다: `git push -u origin <브랜치명>` (처음 한 번 `-u`, 이후엔 `git push`).

### 4-4. 작업 끝날 때 (PR 보내기)

1. 마지막으로 main 변경 반영 (충돌을 내 쪽에서 미리 해결하기 위해):
   ```
   git fetch origin
   git merge origin/main
   ```
   충돌이 나면 6절을 따른다. 해결 후 Unity에서 프로젝트를 열어 에러가 없는지 확인.
2. push: `git push`
3. PR 생성 (GitHub 웹 또는 `gh pr create`). base는 `main`.
   - **제목**: 커밋 메시지 형식과 동일 (Squash 머지 시 이 제목이 main의 커밋 메시지가 된다)
   - **본문**에 포함: 무엇을 했는지, 왜 했는지, 테스트 방법(어떤 씬에서 무엇을 해보면 되는지), 스크린샷/GIF(시각적 변경일 때), 건드린 씬·프리팹 목록
4. 리뷰 요청은 CODEOWNERS 설정으로 SUNMUNG에게 자동으로 간다.
5. 리뷰 코멘트를 받으면 같은 브랜치에서 수정 → 커밋 → push. PR에 자동 반영된다. 새 커밋이 올라가면 승인이 취소되므로 다시 리뷰를 요청한다. 고친 코멘트에는 답글을 달아 무엇을 고쳤는지 알린다.

### 4-5. PR이 머지된 뒤

```
git switch main
git pull
git branch -d <머지된-브랜치명>
```
Squash 머지라서 `-d`가 "not fully merged"로 거부될 수 있다. GitHub에서 PR이 **Merged** 상태인 것을 확인했다면 `git branch -D <브랜치명>`으로 지워도 된다 (사용자에게 확인 후).
`git fetch --prune` 으로 원격에서 삭제된 브랜치 정보도 정리한다.
다음 작업은 다시 4-2부터.

## 5. Unity 특화 주의사항

- **씬(.unity)과 프리팹(.prefab)은 충돌이 가장 잘 나는 파일**이다. 두 사람이 같은 씬을 동시에 고치지 않도록 한다. 공용 씬은 프리팹으로 쪼개서 각자 다른 프리팹을 작업하는 구조를 권한다.
- 충돌 시 Smart Merge(4-1의 3번)가 자동 병합을 시도한다. 안 되면 한쪽 버전을 선택하고 나머지를 Unity에서 다시 작업하는 편이 안전하다.
- `ProjectSettings/`와 `Packages/manifest.json` 변경은 프로젝트 전체에 영향이 있다. 의도한 변경인지 확인하고 PR 본문에 꼭 적는다.
- Git LFS 대상 파일이 일반 파일로 커밋되지 않도록 한다. `git lfs status`로 확인 가능. 새로운 확장자의 큰 파일(대략 수 MB 이상)을 추가하면 `.gitattributes`에 LFS 규칙이 있는지 확인하고, 없으면 사용자에게 알린다.
- GitHub는 100MB가 넘는 파일을 거부한다. LFS로도 너무 큰 파일은 사용자와 상의한다.
- Asset Store 에셋이나 외부 패키지를 추가하면 용량과 라이선스를 PR 본문에 적는다.

## 6. 충돌(conflict)이 났을 때

1. 당황하지 않게 사용자에게 상황을 설명한다: "같은 파일의 같은 부분을 두 사람이 고쳐서 Git이 어느 쪽을 쓸지 묻는 상태"
2. `git status`로 충돌 파일 목록을 보여준다.
3. 코드(.cs) 충돌: `<<<<<<<`, `=======`, `>>>>>>>` 표시를 찾아 두 변경의 의도를 모두 살려 합친다. 확신이 없으면 사용자에게 어느 쪽이 맞는지 묻는다.
4. 씬/프리팹/에셋 충돌: Smart Merge 결과를 확인하고, 수동 편집은 피한다. 한쪽을 선택하려면 `git checkout --ours <파일>` (내 것) 또는 `git checkout --theirs <파일>` (main 쪽) 후 Unity에서 확인. 어느 쪽을 버리는지 반드시 사용자에게 먼저 말한다.
5. 해결 후 `git add <파일>` → `git commit` → Unity에서 열어 정상 동작 확인 → `git push`.
6. 해결이 어렵거나 무엇을 버려야 할지 판단이 안 서면 멈추고, SUNMUNG에게 물어보라고 사용자에게 권한다. `git merge --abort`로 병합 전 상태로 되돌릴 수 있다.

## 7. 실수했을 때

- main에서 실수로 커밋했다 (push 전): 그 커밋을 새 브랜치로 옮긴다.
  ```
  git switch -c <새-브랜치명>
  git switch main
  git reset --hard origin/main
  ```
  (`reset --hard` 전에 커밋이 새 브랜치에 들어갔는지 `git log <새-브랜치명>`으로 확인하고 사용자에게 설명)
- push가 거부됐다: 대부분 main에 push하려 했거나 원격이 앞서 있어서다. 메시지를 읽어 사용자에게 설명하고 force push로 해결하지 않는다.
- 비밀 정보를 커밋했다: push 전이면 커밋에서 제거. push 후라면 즉시 사용자와 SUNMUNG에게 알리고, 해당 키는 폐기/재발급해야 한다.

## 8. 커뮤니케이션

- PR은 작게 (가능하면 하루 작업 이내 분량). 큰 작업은 여러 PR로 나눈다.
- 무엇을 할지 애매하면 GitHub Issue나 메신저로 SUNMUNG과 먼저 맞춘 뒤 시작하도록 권한다.
- 사용자가 모르는 Git 용어를 쓰면 짧게 풀어서 설명한다.
