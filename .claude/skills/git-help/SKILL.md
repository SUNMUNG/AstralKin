---
name: git-help
description: AstralKin에서 Git을 처음 세팅할 때(LFS, Unity Smart Merge), 충돌(conflict)이 났을 때, main에 잘못 커밋했거나 push가 거부되는 등 실수를 되돌려야 할 때 쓴다.
---

# Git 도움말 (처음 세팅 · 충돌 · 실수)

사용자는 Git이 익숙하지 않을 수 있다. 명령을 실행하기 전에 무엇을 왜 하는지 한두 문장으로 말하고, 작업을 지우는 명령은 동의를 받은 뒤에만 실행한다.

## 1. 처음 한 번만 (환경 세팅)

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

## 2. 충돌(conflict)이 났을 때

1. 당황하지 않게 사용자에게 상황을 설명한다: "같은 파일의 같은 부분을 두 사람이 고쳐서 Git이 어느 쪽을 쓸지 묻는 상태"
2. `git status`로 충돌 파일 목록을 보여준다.
3. 코드(.cs) 충돌: `<<<<<<<`, `=======`, `>>>>>>>` 표시를 찾아 두 변경의 의도를 모두 살려 합친다. 확신이 없으면 사용자에게 어느 쪽이 맞는지 묻는다.
4. 씬/프리팹/에셋 충돌: Smart Merge 결과를 확인하고, 수동 편집은 피한다. 한쪽을 선택하려면 `git checkout --ours <파일>` (내 것) 또는 `git checkout --theirs <파일>` (main 쪽) 후 Unity에서 확인. 어느 쪽을 버리는지 반드시 사용자에게 먼저 말한다.
5. 해결 후 `git add <파일>` → `git commit` → Unity에서 열어 정상 동작 확인 → `git push`.
6. 해결이 어렵거나 무엇을 버려야 할지 판단이 안 서면 멈추고, SUNMUNG에게 물어보라고 사용자에게 권한다. `git merge --abort`로 병합 전 상태로 되돌릴 수 있다.

## 3. 실수했을 때

- main에서 실수로 커밋했다 (push 전): 그 커밋을 새 브랜치로 옮긴다.
  ```
  git switch -c <새-브랜치명>
  git switch main
  git reset --hard origin/main
  ```
  (`reset --hard` 전에 커밋이 새 브랜치에 들어갔는지 `git log <새-브랜치명>`으로 확인하고 사용자에게 설명)
- push가 거부됐다: 대부분 main에 push하려 했거나 원격이 앞서 있어서다. 메시지를 읽어 사용자에게 설명하고 force push로 해결하지 않는다.
- 비밀 정보를 커밋했다: push 전이면 커밋에서 제거. push 후라면 즉시 사용자와 SUNMUNG에게 알리고, 해당 키는 폐기/재발급해야 한다.
