# 테크뇽 AI 학습 시뮬레이터

테크뇽과 사람(휴머노이드) 두 캐릭터의 걷기·점프를 Unity 물리로 학습시키고, 연속 좌표 길찾기 AI(Q-learning·DQN·REINFORCE) 및 일반 탐색 경로와 결합해 사용자 편집이 가능한 장애물 코스를 완주하는 프로젝트입니다.

## Windows 실행 파일로 실행 (GitHub Releases · 저장소 직접 다운로드)

Windows 64비트에서 Unity Hub나 Unity 에디터 설치 없이 바로 실행할 수 있습니다. **GitHub Releases**와 **본 저장소 루트 파일** 두 경로 모두 동일한 최신 실행 파일(`Technyong-Windows-x64.exe`)을 제공합니다.

- **방법 A — GitHub Releases에서 다운로드 (권장)**
  1. GitHub 저장소의 **[최신 릴리즈(Releases) 페이지](https://github.com/jacobpark1127/opensource_termporject/releases/latest)**로 이동합니다.
  2. 하단 **Assets** 목록에서 **[`Technyong-Windows-x64.exe`](https://github.com/jacobpark1127/opensource_termporject/releases/download/v1.0.0/Technyong-Windows-x64.exe)**를 클릭해 다운로드합니다.
- **방법 B — 본 저장소에서 직접 다운로드**
  1. 저장소 루트의 **[`Technyong-Windows-x64.exe`](Technyong-Windows-x64.exe)** 파일을 연 뒤 **View raw**(또는 우측 다운로드 아이콘)를 눌러 내려받습니다.
  2. 저장소를 `git clone`으로 받아 실행할 경우 Git LFS 파일(`*.exe`)이므로 `git lfs pull`을 실행해 실제 실행 파일을 받아야 합니다. (GitHub의 `Code → Download ZIP`에는 LFS 포인터만 포함될 수 있으므로 웹에서 개별 파일 다운로드 또는 GitHub Releases 이용을 권장합니다.)

### 다운로드 후 실행 방법

1. 받은 `Technyong-Windows-x64.exe`를 더블클릭합니다. 실행에 필요한 파일을 임시 폴더(`%TEMP%`)에 자동으로 풀어 게임을 시작하며, 종료 시 임시 파일은 자동 정리됩니다.
   - 처음 실행할 때 Microsoft Defender SmartScreen의 **Windows의 PC 보호** 화면이 뜨면, 이 저장소의 공식 파일인지 확인한 뒤 **추가 정보(More info)** 또는 **자세히 보기**를 누르고 **실행(Run anyway)**을 선택하세요. [Microsoft SmartScreen 안내](https://learn.microsoft.com/windows/apps/package-and-deploy/smartscreen-reputation)
   - 사용자가 저장한 모델·리더보드 기록·맵·설정은 임시 폴더가 아닌 `%USERPROFILE%\AppData\LocalLow\DefaultCompany\opensource\Technyong`에 영구 저장되므로, 앱을 종료했다가 다시 실행해도 모든 데이터가 그대로 유지됩니다.
2. 시작 화면에서 **Start**를 누르고 캐릭터를 선택합니다. 처음 실행한다면 **최종 장애물 달리기**에서 기본 설정으로 **최종 달리기 실행**을 누르면 코스 완주 흐름을 바로 볼 수 있습니다. [화면별 사용법](#실제-실행-화면으로-따라-하기)

## Unity에서 실행

1. Unity Hub에서 `opensource` 프로젝트를 열고 **Unity 6000.6.11f1**을 사용합니다.
2. 프로젝트에는 **Universal RP**, **Input System**, **Unity UI (uGUI)**가 지정돼 있습니다. **Edit → Project Settings → Player → Active Input Handling**은 **Input System Package (New)** 또는 **Both**로 설정합니다. 한글 UI는 운영체제의 한글 글꼴을 사용합니다.
3. **Assets → Scenes → DqnSimulation**을 엽니다. 씬의 **Simulation**에 `SimulationApp`, 캐릭터 프리팹과 바닥 셰이더가 연결돼 있습니다. UI와 월드는 Play 모드에서 생성됩니다.
4. 에디터 상단 **▶ Play**를 누르고 **Game** 탭을 엽니다. 시작 화면의 **Start**부터 아래 순서대로 진행합니다.

![Unity 에디터에서 DqnSimulation 씬을 연 상태와 상단 Play 버튼](docs/screenshots/unity-editor.jpg)

### 실제 실행 화면으로 따라 하기

아래는 현재 버전의 실제 Unity 실행 화면입니다. 예시는 **테크뇽**으로 진행합니다.

#### 1. 시작 및 캐릭터 선택

**Start**를 누른 뒤 **테크뇽** 또는 **사람모델** 카드를 클릭합니다. **학습 선택** 화면에서 걷기, 길찾기, 점프, 최종 장애물 달리기 중 하나를 엽니다. 다른 캐릭터를 써 보려면 메뉴의 **캐릭터 설정**을 누릅니다. 메뉴 화면부터는 우측 상단에 **트로피 아이콘**이 고정 표시되어 언제든 최종 트랙 TOP 5 리더보드를 열고 닫을 수 있습니다.

![Game 탭에서 Play를 누른 뒤 표시되는 시뮬레이터 시작 화면](docs/screenshots/start.png)

![테크뇽과 사람모델을 선택하는 3D 프리뷰 화면](docs/screenshots/character.png)

![걷기 학습, 길찾기 학습 및 알고리즘, 점프 학습, 최종 장애물 달리기 메뉴와 우측 상단 트로피 버튼](docs/screenshots/menu.png)

#### 2. 걷기와 점프 연습

- **걷기 학습**에서 목적지의 X·Z를 입력하거나 **맵에서 걷기 목적지 선택**을 누른 뒤 바닥을 클릭합니다. 주황색 원이 목적지입니다. **시연 실행**을 누르면 기본 동작을 바로 볼 수 있고, **학습 시작**을 누르면 입력한 에피소드 수와 보상 설정으로 학습합니다.
- **점프 학습**에서는 주황색 허들을 기준으로 도약과 착지를 연습합니다. **시연 실행**으로 기본 동작을 확인하거나, **학습 시작**으로 높이·착지 보상 등을 적용해 학습합니다.
- 두 화면 모두 **학습 과정 표시**(빠른 학습 최대 10회 / 전체 보기)와 **조기 종료 사용**(기본 사용) 토글을 제공하며, **저장된 모델 목록에서 불러오기**로 여러 이름으로 보관한 모델을 선택·삭제할 수 있습니다.

![X·Z 목적지, 조기 종료 토글, 학습 시작 및 시연 실행 버튼이 있는 걷기 연습장](docs/screenshots/walk.png)

![주황색 허들과 조기 종료 토글, 물리 학습 설정을 보여 주는 점프 연습장](docs/screenshots/jump.png)

![점프 시연에서 테크뇽이 주황색 허들을 넘는 장면](docs/screenshots/jump-in-motion.png)

학습이 완료되거나 조기 종료되면 중앙 **학습 결과 모달**이 열려 수렴 에피소드(`조기 종료 · 12 / 50회 수렴` 등), 최종 시연 기록, **저장**(이름 입력), **다시 시연**, **이어서 더 학습**, **다음 단계 이동 버튼**을 제공합니다. 아직 저장하지 않은 모델이 있을 때 다음 단계 이동 버튼을 누르면 **저장 확인 팝업(`학습한 모델을 저장하고 넘어갈까요?`)**이 표시됩니다.

![조기 종료 수렴 요약과 이어서 더 학습, 다음 단계 이동 버튼이 표시된 점프 학습 결과 모달](docs/screenshots/training-result.png)

![미저장 모델 상태에서 다음 단계 이동 시 표시되는 저장 확인 팝업](docs/screenshots/save-confirm.png)

![이름별로 저장된 모델을 클릭해 불러오거나 삭제하는 다중 모델 목록 모달](docs/screenshots/model-list.png)

#### 3. 길찾기 비교

길찾기 화면은 시작 시 **추천 코스 1(허들 제외)** 맵을 기본으로 불러옵니다. **맵 편집**에서 추천 코스 1·2 프리셋이나 **최종 코스 맵 불러오기**·장애물 배치를 편집한 뒤 **알고리즘 설정**으로 이동합니다. **AI 학습**에서 Q-learning·DQN·REINFORCE와 **조기 종료 사용** 토글을 설정하거나, **일반 알고리즘**에서 A*·다익스트라·BFS·DFS를 고른 다음 **시뮬레이션 시작**을 누릅니다. AI 학습 화면에는 최종 코스와 맵이 일치해야 사용자 학습 AI를 사용할 수 있다는 안내 배너가 표시됩니다.

![길찾기 AI 방식, 맵 일치 안내 배너, 조기 종료 토글이 표시된 알고리즘 설정 화면](docs/screenshots/navigation.png)

#### 4. 최종 장애물 달리기

1. **최종 장애물 달리기**의 **주행 설정**에서 걷기·점프는 **기본 추천 버전** 또는 **사용자 학습 버전**, 길찾기는 **일반 탐색(A\* 등)** · **추천 AI** · **사용자 AI** 중 선택합니다. **기본 추천 버전** 선택 시 안내 문구는 `기본 추천 버전`으로 표시되고 저장 모델 선택 버튼은 숨겨지며, **사용자 학습 버전**이나 **사용자 AI**를 선택했을 때만 선택된 사용자 모델명과 **저장된 걷기/점프/길찾기 모델 선택** 버튼이 표시됩니다. 직전에 길찾기에서 추천 코스 1·2를 학습했다면 해당 코스가 자동으로 선택됩니다.
2. **코스 맵 편집**에서 **추천 코스 1 (기본)** · **추천 코스 2 (갈림길)** 프리셋이나 **학습한 길찾기 맵 불러오기**를 사용할 수 있습니다. 코스를 수정하면 기존 AI 모델 재학습이 필요할 수 있다는 경고 배너가 표시됩니다.
3. **최종 달리기 실행**을 누르면 캐릭터가 경로를 따라 이동하고 허들 앞에서 점프합니다. 완주 결과 모달에서는 완주 시간, 이동 거리, 충돌 횟수, 점프 성공 여부와 함께 **리더보드에 저장** 버튼을 제공합니다.

![걷기·점프 제어기, 저장된 모델 선택, 길찾기 방식이 배치된 주행 설정 화면](docs/screenshots/course.png)

![코스 수정 경고 배너, 추천 코스 프리셋, 학습한 길찾기 맵 불러오기 도구가 있는 코스 편집 화면](docs/screenshots/course-map.png)

![추천 코스 1에서 분홍색 경로를 따라 달리는 테크뇽](docs/screenshots/course-running.png)

![완주 시간, 이동 거리, 충돌 0회, 허들 점프 성공 및 리더보드에 저장 버튼이 표시되는 최종 주행 기록](docs/screenshots/course-result.png)

이 실행에서 테크뇽은 기본 걷기·점프와 A*로 추천 코스 1을 **27.90초**(이동 거리 **13.32단위**)에 완주했습니다. 결과창에는 **충돌 0회**, **허들 점프: 성공**과 함께 **리더보드에 저장** 버튼이 표시됩니다.

#### 5. 우측 상단 트로피 & 비차단 TOP 5 리더보드

우측 상단 **트로피 버튼**을 누르면 배경 시뮬레이션을 멈추지 않는 **비차단 플로팅 리더보드 창**이 바로 아래에 열립니다. 완주 시간 기준 상위 5개 기록과 사용된 모델 조합을 확인하고, **모델 불러오기** 버튼으로 현재 화면(걷기·점프·길찾기·최종 코스)에 해당 기록의 모델 또는 전체 조합을 즉시 복원할 수 있습니다.

![우측 상단 트로피 버튼으로 펼친 비차단 TOP 5 리더보드 플로팅 창](docs/screenshots/leaderboard.png)

3D 화면에서는 **우클릭 드래그**로 회전, **좌클릭 드래그**로 시점 이동, **마우스 휠**로 확대·축소합니다. 설정 패널이 접혔을 때는 왼쪽 위 **창 열기**를 누르면 다시 펼칠 수 있습니다.

## UI 정돈 · 2x 고선명 텍스트 · `?` 도움말 툴팁 (`UiKit.cs`)

- **차분한 다크 차콜 스튜디오 UI**: 과한 네온 컬러와 카드 중첩을 덜어내고, 중립 다크 차콜 계열 표면 + 단일 스틸 코발트 포인트 컬러 + 1px 구분선 기반의 플랫 섹션 계층으로 정리했습니다(`1440×900` 기준 스케일링, 시작/모델선택/메뉴/모달 전 화면 수평·수직 정확 중앙정렬).
- **고해상도 2× 슈퍼샘플링(SSAA) 텍스트**: OS 한글 동적 글꼴(`32pt`)을 2배 해상도 내부 레이어에서 래스터화해 0.5배 스케일로 선명하게 다운샘플링(`UiKit.CreateCrispText`, `CrispTextLayout`, `InputInner`)하여 1080p·1440×900·에디터 Game 뷰 확대/축소 환경에서도 한글·영문·숫자 번짐이나 깨짐(`□`) 없이 또렷하게 표시합니다.
- **모드 완전 분리 및 하단 여백 제거**: 걷기 학습(걷기 연습장 전용), 점프 학습(단일 허들 연습장 전용), 최종 장애물 달리기(코스 설정·맵 편집)의 UI 섹션과 3D 스테이지를 매 전환 시 명시적으로 분리하고, 세 모드 모두 길찾기 설정창과 동일하게 핵심 실행 버튼을 맨 아래 푸터에 밀착 배치해 대기 중 빈 여백을 제거했습니다(실행 중 지표는 동적 확장).
- **정원(1:1) `?` 도움말 아이콘 & 경계 자동 반전 호버 툴팁**: 길찾기·걷기·점프·코스 설정의 모든 주요 항목 라벨 옆에 `20×20` 정원 스프라이트(`64×64`, `preserveAspect = true`, `flexibleWidth/Height = 0`)를 배치해 어떤 해상도에서도 타원으로 늘어나지 않습니다. 툴팁(`TooltipController`)은 트리거 요소의 화면 사각형을 기준으로 공간이 부족하면 왼쪽·아래·위쪽으로 자동 반전(최소 `10px` 여백)되어 버튼이나 아이콘을 가리지 않으며, Z-order 계층(`툴팁 > 확인·이름 입력 모달 > 결과 모달 > 리더보드 플로팅 창 > 메인 패널`)을 일관되게 유지합니다.

## 백그라운드 고속 학습 + 조기 종료 + 이어서 더 학습

- **물리 학습(걷기·점프) 듀얼 씬 동시 학습 및 조기 종료**:
  - 화면 표시용 물리 씬(`stage`)과 렌더링이 없는 헤드리스 백그라운드 물리 씬(`bgStage`, `LocalPhysicsMode.Physics3D`)을 분리해, 화면에 중간 학습 장면이 재생되는 동안에도 백그라운드에서 프레임당 최대 220틱(10ms 예산)으로 끊김 없이 학습이 계속 진행됩니다.
  - 중간 학습 장면은 전체 학습 횟수와 무관하게 **최대 10회**(`maxPreviews = min(10, episodes)`)만 균등 간격으로 화면에 표시합니다.
  - **조기 종료(`MotorEarlyStopper`, 기본 ON)**: 설정 패널의 **조기 종료 사용** 토글이 켜져 있을 때 최소 6쌍(12회) 이상 학습 후 연속 4쌍 동안 넘어짐 없이 목표에 안정 달성하고 보상 개선이 임계치(1.5%) 미만으로 정체되면 최고 성능 파라미터를 복원해 즉시 조기 종료하고 최종 모델 시연을 재생합니다.
  - 최종 시연 종료 직후 중앙 **학습 결과 전용 팝업창(`trainingResultModal`)**에서 조기 종료 여부(`조기 종료 · 완료/목표회 수렴`), 학습 요약·최종 시연 기록 확인, **저장**(이름 입력), **다시 시연**, **설정으로 돌아가기**, **이어서 더 학습**(기존 최적화 중심 파라미터·누적 에피소드를 유지한 채 남은 에피소드 또는 추가 에피소드 계속 학습), 그리고 다음 단계 이동 버튼(`길찾기 학습 및 알고리즘으로 가기` / `최종 장애물 달리기로 가기`)을 바로 사용할 수 있습니다.
  - 아직 저장하지 않은 학습 모델이 있는 상태에서 다음 단계 이동 버튼을 누르면 **"학습한 모델을 저장하고 넘어갈까요?"** 확인 팝업(`예(저장 후 이동)` / `아니오(저장 안 함)` / `취소`)이 표시됩니다.
  - 실행 중 진행률은 상단 플로팅 HUD에 표시하며, 설정 패널 하단 푸터는 고정 높이 + `RectMask2D`와 상태 안내를 유지해 본문과 겹치지 않습니다.
- **길찾기 AI 동시 백그라운드 학습 · 조기 종료 · 이어서 더 학습**:
  - **빠른 학습** 모드에서 백그라운드 에피소드 루프와 최대 10회 스냅샷 경로 애니메이션을 비동기 병행 실행하며, 백그라운드 학습이 먼저 끝나면 즉시 최종 학습 정책 시연(`PlayPolicy`)으로 전환합니다.
  - **조기 종료(`NavigationEarlyStopper`, 기본 ON)**: 설정 패널의 **조기 종료 사용** 토글이 켜져 있을 때 목표 에피소드의 25% 이상 학습하고 탐험률 `ε <= 0.15`에 도달한 뒤, 주기적 탐욕 평가(`Evaluate()`)가 연속 4회 목적지에 도착하며 가시성 최단 경로 대비 `1.08배` 이내에 근접하거나 개선이 정체되면 `bestCheckpoint`를 복원해 조기 종료합니다.
  - 결과 전용 팝업창(`navigationResultModal`)에서 조기 종료 여부(`조기 종료 · 완료/목표회 수렴`)를 확인하고, **이어서 더 학습**을 누르면 기존 정책 가중치·Q테이블·리플레이 버퍼와 누적 에피소드 기록을 유지한 채 탐험률을 소폭 보정(`ε >= 0.12`)하여 남은 또는 추가 에피소드를 끊김 없이 이어 학습합니다. **점프 학습으로 가기** 버튼 역시 미저장 AI 모델 시 저장 확인 팝업을 제공합니다(일반 탐색 및 저장 완료 시 즉시 이동).

## 다중 모델 저장 관리 · 우측 상단 TOP 5 리더보드 (`ModelLibrary.cs`, `SimulationView.Library.cs`)

- **이름 기반 다중 모델 저장 · 목록 불러오기 · 삭제 및 재시작 영속성**:
  - 걷기·점프·길찾기 AI 모델을 단일 파일 덮어쓰기 대신 사용자가 직접 입력한 이름(기본 제안 이름 자동 제공, 빈 이름·특수문자 차단, 중복 시 덮어쓰기/자동 번호 선택)으로 여러 개 보관(`model-library.json` + `models/*.json`)할 수 있습니다.
  - 각 학습 설정과 최종 장애물 달리기 화면에서 **사용자 학습 버전** / **사용자 AI**를 선택하면 현재 선택된 모델명(없으면 `없음`)과 저장 모델 선택 버튼이 표시되며, 클릭 한 번으로 불러오거나 항목별 **삭제**로 정리할 수 있습니다. 기존 단일 저장 파일(`walk-model-*.json`, `jump-model-*.json`, `navigation-model.json`)도 목록에서 하위 호환 표시되며, 앱을 종료 후 재시작해도 `Application.persistentDataPath/Technyong`에서 모든 모델·리더보드 스냅샷·맵·설정이 그대로 복원됩니다.
- **우측 상단 트로피 아이콘 & 비차단(Non-blocking) TOP 5 리더보드**:
  - 시작 화면과 초기 캐릭터 선택 화면을 제외한 전 화면 우측 상단에 절차적 64×64 트로피 아이콘 버튼이 고정 표시됩니다. 클릭 시 바로 아래(`10px` 간격)에 **비차단 플로팅 리더보드 창**이 열려, 학습·시연·최종 달리기 실행 중에도 시뮬레이션과 배경 3D 카메라 조작을 멈추지 않고 기록을 확인·전환할 수 있습니다(리더보드 열림 중에는 트로피 호버 툴팁 자동 숨김).
  - 최종 장애물 달리기 완주 모달의 **리더보드에 저장**으로 기록 이름과 당시 사용된 걷기·점프·길찾기 모델 스냅샷(`leaderboard/{id}.json`)을 영구 저장하며, 완주 시간 오름차순으로 **상위 5개(TOP 5)**만 자동 정렬·유지합니다.
  - 어느 화면에서든 리더보드 항목의 **모델 불러오기**를 누르면 현재 화면 문맥(걷기·점프·길찾기·최종 코스)에 맞게 해당 기록의 모델 또는 전체 조합이 즉시 복원됩니다.

## 캐릭터 모델 통일 및 분리 최적화

- **테크뇽 (`technyong-short-v4`)**: 참조 시트 비율에 맞춘 단일 절차적 3D 모델을 사용하며, 길찾기 보드와 걷기·점프·최종 코스 물리 관절 모드에서 외형을 동일하게 유지합니다(`StandingHeight = 0.34`, 충돌 반경 `0.32` 이내, 정면 `+Z`, 발바닥 `y = 0`).
- **사람 (`HumanoidCharacter`, `human-hinges-v1`)**: 머리·목·상체·상완·전완·허벅지·정강이·발을 갖춘 휴머노이드 3D 모델이며 길찾기와 전 물리 모드를 동일하게 지원합니다(`StandingHeight = 0.72`).
- **모델별 추천값·파일 분리**:
  - 테크뇽 기본 추천: 걷기 `48에피소드 / 1650틱 / 학습률 0.09`, 점프 `50에피소드 / 360틱 / 학습률 0.09`
  - 사람 기본 추천: 걷기 `40에피소드 / 1100틱 / 학습률 0.075`, 점프 `45에피소드 / 320틱 / 학습률 0.075`
  - 다중 모델 저장은 `model-library.json` 인덱스와 개별 `models/*.json` 파일로 캐릭터·과제별 격리 관리되며, 기존 단일 파일(`walk-model-technyong.json`, `walk-model-human.json`, `jump-model-technyong.json`, `jump-model-human.json`, `navigation-model.json`)과도 하위 호환됩니다. 설정은 `settings-{task}-{character}.json`, 리더보드는 `course-leaderboard.json` 및 `leaderboard/{id}.json`에 영구 저장되며 호환성 검증(`version 3`, `paired-es-gait-v3`)을 거칩니다.

## 걷기와 점프

- 걷기 화면에서는 목적지 X·Z를 입력하거나 **맵에서 걷기 목적지 선택**으로 바닥을 클릭합니다. 점프 화면은 높이 0.18의 장애물을 넘고 착지하는 연습장입니다.
- 학습 방식은 에피소드 보상에 기반한 **쌍대 진화 전략 정책 탐색(`paired-es-gait-v3`)**입니다. 중력 기준 고관절 피치 보정(`hipLocal = hipWorld - torsoPitch`)과 연속 위상 적분 기반 **걷기↔달리기 전환 제어** 위에 신경망(`36 → 14(tanh) → 10`, 직접 입력 668개)이 관절 목표 각도 8개 + 보행 페이스 보정 + 상체 기울기 보정을 더합니다.
- 물리는 **0.01초** 고정 간격으로 계산합니다. 두 에피소드(1쌍)가 완료되면 중지 또는 종료 시 파일 저장을 선택할 수 있으며, 시연에서는 **기본 추천 버전** 또는 **사용자 학습 버전**을 고를 수 있습니다.
- **신경망 초기값 설정**: 기본 상태는 **무작위**이며 화면 진입 시 즉시 668개 무작위 초기값을 생성해 보유합니다. **설정된 무작위 초기값 보기**로 현재 생성된 가중치·편향을 펼쳐 확인할 수 있고, **무작위** 버튼을 다시 누를 때마다 새로운 초기값으로 갱신되며 학습 시작 시 화면에 표시된 바로 그 초기값이 그대로 적용됩니다. **추천값 불러오기**를 적용하면 추천 하이퍼파라미터와 함께 **직접 입력**으로 자동 전환되며 캐릭터·과제별 추천 초기 가중치가 입력칸에 채워집니다.

## 최종 장애물 달리기 · 추천 AI 길찾기 · 결과 모달

1. **길찾기 3종 선택 (`CourseNavMode`)**:
   - **일반 탐색**: 다익스트라, DFS, BFS, A*
   - **추천 AI**: **추천 Q-learning**, **추천 DQN**, **추천 REINFORCE** — 사전 학습 없이도 추천 코스 1·2 및 사용자 편집 코스에서 해당 RL 알고리즘으로 경로를 즉시 산출(`RunningCourse.RecommendedAiRoute`)하고 허들 정렬·도약·착지 구간(`WithHurdle`)과 안전하게 결합합니다.
   - **사용자 AI**: 사용자가 길찾기 모드에서 직접 학습·저장한 정책 모델을 불러와 허들 제외 평가(`MapWithoutHurdles`) + 경로 평활화(`SmoothPolyline`) + 허들 점프 구간(`WithHurdle`) + 왕복 루프 방지로 안전하게 적용합니다. 길찾기 초기 맵은 **추천 코스 1(허들 제외)**이며, 길찾기 맵 편집에서 추천 코스 1·2 프리셋과 **최종 코스 맵 불러오기**, 코스 맵 편집에서 **학습한 길찾기 맵 불러오기**를 양방향 지원합니다. 길찾기에서 추천 코스 1·2를 학습한 뒤 최종 코스에 진입하면 방금 학습한 코스가 자동 선택되며, 맵 불일치·코스 수정 시 재학습 안내 배너가 표시됩니다.
2. **주행 안정화**: 코너 진입 전 자동 감속, 캐릭터별 부드러운 헤딩 선회(`smoothHeading`), 허들 앞 1.35m 직진 정렬(`align`)·자세 안정화(`yawErr` 정렬 검사), 착지 후 직진 자세 복귀(`postLand`), 테크뇽 전용 짧은 다리 점프 관절 토크 튜닝을 통해 추천 코스 1·2에서 두 캐릭터 모두 실제 물리 기반으로 안정 완주합니다.
3. **완주 성공 / 실패 결과 모달 (`courseResultModal`)**:
   - 주행이 완료되면 배경 딤 처리된 중앙 결과 모달에 **완주 성공!**(에메랄드 강조) 또는 **완주 실패**(크림슨 강조 + 실패 사유: `넘어짐`, `점프 구간 실패`, `시간 초과`, `점프 지점 미도달`)와 핵심 지표 카드(완주 시간, 이동 거리, 충돌 횟수, 점프 성공 여부, 캐릭터·걷기/점프/길찾기 조합)를 표시합니다.
   - **다시 달리기 / 다시 도전**(출발지 대기 상태로만 초기화 후 설정 패널 복귀, 사용자가 `최종 달리기 실행` 클릭 시 시작), **설정으로 돌아가기 / 설정 수정**, **학습 선택**, 완주 성공 시 **리더보드에 저장**(기록 이름 입력 후 TOP 5 등록) 버튼을 제공하며, 모달이 열린 동안 배경 클릭과 카메라 조작을 차단합니다(`ModalOpen`).
   - 사용자가 직접 **중지** 버튼을 눌러 중단한 경우에는 실패 팝업을 띄우지 않습니다.
4. **코스 맵 편집**: **추천 코스 1 (기본)**, **추천 코스 2 (갈림길)** 프리셋 불러오기, `6~32` 빈 코스 생성, 벽·상자·기둥·바위·낮은 허들 배치·이동·회전(`−15°`/`+15°`)·삭제·배율(`0.5~2`), `course-map.json` 저장·불러오기를 지원합니다.

## 맵 편집과 카메라

- **맵 편집** / **코스 맵 편집**에서 가로·세로 **6~32** 크기를 지정하고 장애물(최대 64개, 배율 `0.5~2`)과 출발지·목적지를 배치할 수 있습니다.
- 3D 화면에서 **우클릭 드래그**로 회전(`yaw`/`pitch`, 최소 앙각 12°), **좌클릭 드래그**로 바닥 평면 이동(Pan, 범위 제한 적용)을 조작합니다. 편집 모드나 걷기 목적지 선택 중에는 6px 미만 **짧은 좌클릭**이 선택·배치로 동작합니다. **휠**은 최소 `zoom = 0.08`까지 근접 확대(얼굴·관절 클로즈업 지원, `nearClipPlane = 0.03`)·축소하며, **3D / 위에서 보기**는 시점 전환, **카메라 초기화**는 회전·줌·이동된 중심을 복원합니다.

## 길찾기 AI 3종 비교 및 추천 프리셋

캐릭터 위치는 연속 좌표이며, 경계·장애물에 **반경 0.32 단위** 여유를 두고 선분 안전성을 검사합니다. 한 행동에 최대 **0.9단위** 이동하고 목적지 중심 **0.36단위** 이내로 진입하면 성공합니다.

| 알고리즘 | 정책 구조 및 학습 특징 | 기본 추천 프리셋 |
| --- | --- | --- |
| 일반 탐색 (다익스트라 · A* · BFS · DFS) | 가시성 그래프 기반 연속 좌표 최단 거리 / 최소 구간 탐색 | — |
| **Q-learning** | 0.25단위 정밀 상태 이산화(`FineBinCount`), 방문 기반 학습률 감쇠, 역방향 백업 및 자기충돌 부트스트랩 제거 | 도착 `30` · 충돌 `-2.5` · 이동 `-0.04` · `700회` · 최대 `220틱` · 학습률 `0.45` · `ε 1→0.02 (×0.993)` |
| **DQN** | **12 → 32(LeakyReLU) → 8** (680파라미터) Double DQN, Polyak 타깃(`0.02`), 경험 재생(`4000`) + 최단 성공 경로 리플레이(`1024`), 평가 시 유효 행동 마스킹 | 도착 `35` · 충돌 `-2.2` · 이동 `-0.03` · `800회` · 최대 `240틱` · 학습률 `0.009` · `ε 1→0.01 (×0.994)` |
| **REINFORCE (Off-Policy Actor-Critic)** | **12 → 32(LeakyReLU) → 8** (680파라미터) Double Q-Critic + Polyak 타깃 크리틱(`0.02`) + 볼츠만 KL 정책 증류(`PolicyTau 0.08`) + 경험 재생(`4000`) 및 최단 성공 경로 Self-Imitation(`0.15`), 평가 시 유효 행동 마스킹 | 도착 `40` · 충돌 `-2.0` · 이동 `-0.02` · `900회` · 최대 `240틱` · 학습률 `0.009` · `ε 1→0.02 (×0.9945)` |

> **설계 참고 — `ReinforcePolicy`와 순수 Monte-Carlo REINFORCE의 차이**: 순수 온폴리시 Monte-Carlo REINFORCE(Williams, 1992)는 에피소드 단위 수익의 분산이 크고 희소한 목표 도달 보상 환경에서 샘플 효율이 낮아, 연속 좌표 3D 장애물 맵에서 제한된 에피소드(900회) 내에 안정적으로 수렴하기 어렵습니다. 본 프로젝트의 `ReinforcePolicy`(`LearningPolicy.cs`)는 이를 개선하기 위해 Double Q-Critic과 Polyak 타깃 크리틱으로 가치 기준선을 추정하고, 경험 재생 및 최단 성공 경로 버퍼를 활용한 볼츠만 KL 정책 증류와 Self-Imitation Learning을 결합한 **Off-Policy Actor-Critic** 구조로 분산 감소와 수렴 안정성을 확보했습니다.

- **길찾기 신경망 초기값 설정 (DQN · REINFORCE)**: 기본 모드는 **무작위**(680개 Xavier 초기값)이며 **설정된 무작위 초기값 보기**로 현재 값을 확인하고, **무작위** 버튼을 누를 때마다 새 값으로 재생성할 수 있습니다. 학습 시작 시 화면에 생성된 초기값이 그대로 적용되어 결과 화면의 **초기 가중치와 편향**과 100% 일치합니다. **추천값 불러오기**를 적용하면 추천 하이퍼파라미터와 함께 **직접 입력**으로 자동 전환되며 알고리즘별 추천 초기 가중치 680개가 자동 입력됩니다(신경망이 없는 Q-learning은 초기값 영역 숨김 유지).

## 코드 구성

| 파일 | 역할 |
| --- | --- |
| `CharacterPreviewStudio.cs` | 캐릭터 선택창 전용 격리 3D 회전 프리뷰 스튜디오(`RenderTexture` 4x MSAA · 조명 · 생명주기 정리) 및 카드 호버 반짝임·클릭 연출(`CharacterSelectCardFx`) |
| `UiKit.cs` | 절차적 9-slice·원형·트로피 스프라이트, 다크 차콜 스튜디오 팔레트, 2x 슈퍼샘플링 텍스트, 버튼 인터랙션, 진행률 바, 경계 자동 반전 플로팅 툴팁 |
| `SimulationView.cs`, `SimulationView.Features.cs`, `SimulationView.Library.cs` | 모던 HUD UI, `?` 도움말 툴팁, 시작·캐릭터 선택·설정·결과·저장 확인·이름 입력·다중 모델 목록 모달, 우측 상단 트로피 & 비차단 TOP 5 리더보드, Z-order 계층 관리 |
| `ModelLibrary.cs` | 이름 기반 다중 모델 저장·목록·삭제(단일 파일 하위 호환 포함) 및 TOP 5 최종 트랙 리더보드·모델 스냅샷 영구 저장 |
| `ContinuousMap.cs`, `MapEditor.cs` | 연속 좌표, 충돌 판정, 측지 거리 맵(`GeodesicPotential`), 예시 맵, 맵 편집 명령 |
| `VisibilitySearch.cs` | 가시성 그래프(코너 여유 패딩 지원)와 일반 탐색(다익스트라·DFS·BFS·A*) |
| `LearningPolicy.cs`, `DqnTrainer.cs`, `QNetwork.cs` | 길찾기 강화학습(Q-learning·DQN·REINFORCE) 정책·프리셋·신경망(`12→32→8`) |
| `TechnyongCharacter.cs`, `HumanoidCharacter.cs` | 테크뇽(참조 시트 기반) 및 사람(휴머노이드) 절차적 3D 캐릭터 생성 |
| `MotorRig.cs`, `MotorStage.cs`, `MotorContact.cs` | 테크뇽/사람 전용 8관절 물리 리그, 표시용/헤드리스 백그라운드 격리 3D 물리 씬, 충돌 감지 |
| `MotorLearning.cs`, `MotorSimulation.cs` | 모델별 물리 최적값, 듀얼 씬 동시 백그라운드 ES 학습(최대 10회 재생·조기 종료·이어 학습), 시연, 최종 코스 주행(양방향 맵 연동·허들 제외 사용자 AI 평가) 및 결과·리더보드 연동 |
| `RunningCourse.cs` | 추천 코스 1·2 맵 구성, 허들 제외 맵 추출(`MapWithoutHurdles`), 경로 평활화(`SmoothPolyline`), 추천 AI 길찾기(`RecommendedAiRoute`) 및 허들 정렬·점프 구간 연결(`WithHurdle`) |
| `DataFiles.cs` | 걷기·점프 모델, 길찾기 정책(왕복 루프 방지·교차 맵 전이·맵 불일치 안내), 설정, 맵 JSON 직렬화 및 호환성 검사 |
| `SimulationApp.cs`, `SimulationApp.Features.cs` | 화면 흐름, 캐릭터 전환, 길찾기 동시 백그라운드 학습(조기 종료·이어 학습·체크포인트 보존), 양방향 맵 연동 및 화면 문맥별 리더보드 모델 복원 |
| `MapCamera.cs`, `SimulationWorld.cs` | 3D 오빗(우클릭)/이동(좌클릭)/초기화 카메라, 길찾기 보드 |
| `Assets/Tests/Editor/CoreUnitTests.cs` | 외부 패키지 의존성 없는 핵심 알고리즘·조기 종료·허들 경로·다중 모델·리더보드 10종 Editor 자동 단위 테스트 |
| `tools/WindowsLauncher.cs` | Windows 64비트 빌드 zip을 리소스(`TechnyongGame`)로 내장해 임시 폴더에서 실행·정리하는 단일 EXE 런처 |

## 테스트 결과 및 프로젝트 보고서

프로젝트 제작 배경, 기존 시뮬레이션과의 차별점, 그리고 Unity 6000.6.11f1 Windows 64비트 기준 전체 검증 결과(공식 Editor 단위 테스트 **10/10**, 최종 통합 PlayMode 회귀 **18/18**, 2-프로세스 앱 종료→재시작 영구 저장 **24/24**, 다중 해상도 UI 레이아웃 **28/28**, 최종 장애물 달리기 **20/20** 전 조합 + 사용자 학습 AI **3/3** 완주)는 [report-readme.md](report-readme.md)에 정리되어 있습니다.

### 핵심 로직 단위 테스트 실행

외부 테스트 패키지 의존성 없이 핵심 알고리즘과 데이터 호환성을 검증하는 Editor 단위 테스트가 [`Assets/Tests/Editor/CoreUnitTests.cs`](Assets/Tests/Editor/CoreUnitTests.cs)에 포함되어 있습니다.

- **Unity 에디터에서 실행**: 상단 메뉴 **Tools → Technyong → Run Core Unit Tests** 선택 (Console 창에서 통과 결과 확인)
- **CLI(배치모드)에서 실행**:
  ```powershell
  Unity.exe -batchmode -quit -projectPath "<opensource 경로>" -executeMethod CoreUnitTests.RunBatch -logFile test.log
  ```

## 출처 및 라이선스

### 프로젝트 라이선스

- 본 프로젝트의 자체 제작 코드(`Assets/Scripts/`, `Assets/Tests/`, `tools/` 등)는 **[MIT License](LICENSE)**를 따릅니다.
- Unity 패키지 및 아래 제3자 구성요소에는 각 구성요소의 원본 라이선스가 별도로 적용됩니다.

### 사용한 템플릿과 패키지

- 저장소의 [`.gitattributes`](.gitattributes)는 [gitattributes/gitattributes의 Unity 템플릿](https://github.com/gitattributes/gitattributes/blob/master/Unity.gitattributes)을 사용합니다. 원본은 MIT License이며 저작권자는 Alexander Karatarakis입니다. [원본 라이선스 전문](https://github.com/gitattributes/gitattributes/blob/master/LICENSE)
- `.gitignore`는 GitHub의 Unity 템플릿을 출처로 표시하며 CC0-1.0으로 제공됩니다. [원본](https://github.com/github/gitignore/blob/main/Unity.gitignore) · [CC0 전문](https://creativecommons.org/publicdomain/zero/1.0/legalcode)
- Unity 에디터 6000.6.11f1과 프로젝트 템플릿의 `Assets/TutorialInfo` 파일 및 URP 아이콘이 포함됩니다. 이 파일들에서 별도의 라이선스 전문은 확인되지 않았습니다. [Unity 이용약관](https://unity.com/legal/terms-of-service)
- 직접 지정한 Input System 1.20.1, Universal RP 17.6.0, uGUI 2.6.0은 **Unity Companion License**입니다. JetBrains Rider Editor 3.1.0과 Visual Studio Editor 2.0.28은 **MIT License**, Unity Version Control 2.14.0은 **Unity Package Distribution License**, AI Assistant 2.22.0-pre.2·AI Inference 2.6.1·Pipeline 1.0.1은 **Unity 이용약관**을 명시합니다. [Unity Companion License](https://unity.com/legal/licenses/unity-companion-license) · [Unity Package Distribution License](https://unity.com/legal/licenses/unity-package-distribution-license)
- 설치된 패키지의 제3자 고지에는 URP의 NVIDIA FXAA, Render Pipelines Core의 Bullet Physics·RadeonRays·Sobol sampler, AI Inference의 Google.Protobuf·ONNX·MSAGL, Visual Studio Editor의 VSWhere·EnvDTE, Mono.Cecil 및 Newtonsoft.Json 등이 포함됩니다. 저작권 고지와 라이선스 전문은 설치된 패키지의 `LICENSE.md`와 `Third Party Notices.md`에 있습니다. 전체 직접·간접 의존성의 버전은 [packages-lock.json](Packages/packages-lock.json)에 기록되어 있습니다.

### 알고리즘 관련 참고 문헌

다음 문헌은 구현된 알고리즘의 이론을 이해하기 위한 참고 자료입니다. 각 구현은 해당 논문의 기본 알고리즘을 프로젝트 환경에 맞게 변경한 부분이 있습니다.

- Q-learning — Watkins와 Dayan, “Q-learning” (1992). [논문](https://doi.org/10.1007/BF00992698)
- DQN — Mnih 외, “Human-level control through deep reinforcement learning” (2015). [논문](https://doi.org/10.1038/nature14236)
- Double DQN — van Hasselt, Guez와 Silver, “Deep Reinforcement Learning with Double Q-learning” (2016). [논문](https://doi.org/10.1609/aaai.v30i1.10295)
- REINFORCE — Williams, “Simple statistical gradient-following algorithms for connectionist reinforcement learning” (1992). 본 프로젝트의 `ReinforcePolicy`는 순수 온폴리시 Monte-Carlo 방식 대신 Double Q-Critic, Polyak 타깃 크리틱, 볼츠만 KL 정책 증류, Self-Imitation Learning을 결합한 Off-Policy Actor-Critic 변형으로 구현했습니다. [논문](https://doi.org/10.1007/BF00992696)
- 진화 전략 — Salimans 외, “Evolution Strategies as a Scalable Alternative to Reinforcement Learning” (2017). 걷기·점프 정책은 쌍대 노이즈를 이용한 진화 전략으로 학습합니다. [논문](https://arxiv.org/abs/1703.03864)
