---
name: merge-and-build
description: 열린 PR 여러 개를 한꺼번에 main에 머지하고, 컴파일 확인과 Windows 빌드(멀티 시험용 zip)까지 할 때 쓴다. SUNMUNG이 머지나 빌드를 직접 요청했을 때만.
disable-model-invocation: true
---

# PR 한꺼번에 머지 + 빌드

머지는 되돌리기 어렵다. **SUNMUNG이 이번에 머지(또는 빌드)를 직접 요청했을 때만** 한다. 다른 세션이 같은 일을 시작했으면 한쪽을 바로 멈춘다.

## 1. 머지 전: 한 번에 합쳐서 컴파일

1. 열린 PR 목록과 각 PR의 head 커밋을 모은다. 아직 작업 중인 PR(작성 스레드·작성자가 "머지해도 된다"고 하지 않은 것)은 빼고 사용자에게 알린다.
2. main에서 통합 브랜치(예: `claude/merge-batch-<날짜>`)를 만들고 PR head를 머지할 순서대로 하나씩 `git merge` 한다.
   - 충돌은 여기서 한 번만 푼다. 두 쪽 의도를 모두 살린다 (예: 같은 함수에 두 PR이 각각 기능을 넣었으면 둘 다 남긴다).
   - 쌓인(stacked) PR은 아래 PR이 먼저 들어가야 한다.
3. 통합 브랜치를 push하고, PC에서 **새 git worktree**로 받아 배치모드로 컴파일한다. 사용자가 Unity를 열어 둔 원래 폴더나 다른 세션의 worktree는 브랜치를 바꾸지 않는다.
   - `git worktree add <새 폴더> origin/<통합 브랜치> --detach`
   - `Library` 폴더를 이미 있는 다른 worktree에서 복사하면 처음 가져오기가 수십 분에서 1~2분으로 준다.
   - `Unity.exe -batchmode -quit -projectPath <새 폴더> -logFile <로그>` 후 로그에서 `error CS`가 0개인지 본다. 경고는 새로 생긴 것만 보고한다.
   - 원격(Remote Control) 세션에는 "컴파일만, 머지하지 말 것"이라고 분명히 적고, 보고를 받으면 그 세션을 멈춘다.

## 2. 머지

1. 정한 순서대로 Squash 머지한다. 관리자 우회 머지: `gh api -X PUT repos/SUNMUNG/AstralKin/pulls/<번호>/merge -f merge_method=squash`.
2. 앞 PR이 들어가서 다음 PR이 충돌하면, 그 PR 브랜치에 `origin/main`을 머지하고 충돌 파일은 통합 브랜치의 결과를 그대로 가져온다.
3. 쌓인 PR은 머지 전에 base를 `main`으로 바꾼다 (`gh api -X PATCH repos/SUNMUNG/AstralKin/pulls/<번호> -f base=main`).
4. 다 끝나면 `git diff origin/main <통합 브랜치>`가 비어 있는지 확인한다. 비어 있으면 컴파일한 트리 = main이다.

## 3. 빌드 (요청받았을 때)

- 저장소에는 전체 게임 빌드 스크립트가 없다 (`BuildStep4_TEMP`는 시험 씬 전용). 명령줄로 뽑는다:
  `Unity.exe -batchmode -quit -projectPath <main과 같은 worktree> -buildTarget Win64 -buildWindows64Player <PC 홈>\AstralKin_Builds\AstralKin_<날짜>\AstralKin.exe -logFile <로그>`
- 씬: Title, Hub, SampleScene (Build Settings 순서 그대로). 릴리스 빌드.
- 폴더를 `AstralKin_<날짜>.zip`으로 묶는다 (zip 안 맨 위 폴더 `AstralKin_<날짜>\`). 이전 zip은 지우지 않는다.
- 빠른 확인: `AstralKin.exe -nosteam -savename smoke<날짜>`로 실행해 타이틀이 뜨는지, `%USERPROFILE%\AppData\LocalLow\DefaultCompany\AstralKin\Player.log`에 에러·예외가 없는지 본다. 마을까지 들어가 보려면 화면 조작이 필요하다 (명령줄로 타이틀→마을을 건너뛰는 방법이 없다).

## 4. 보고

- 머지한 PR 번호와 순서, 새 main 커밋, 뺀 PR과 이유.
- 컴파일 결과(`error CS` 개수, 새 경고), 빌드 zip 경로와 크기, 확인한 것과 확인 못 한 것(예: 마을·던전은 안 들어가 봄).
- 남은 임시 브랜치나 worktree가 있으면 지워도 되는지 묻는다.
