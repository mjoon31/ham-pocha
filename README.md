<p align="center"><img src="https://mjoon31.github.io/mjoon31/assets/media/ham-pocha/app-icon.png" width="150" height="150" alt="햄포차 앱 아이콘"></p>

<h1 align="center">햄포차 <small>| Ham Pocha</small></h1>

<p align="center"><strong>오전에는 숲에서 재료를 모으고, 오후에는 포장마차를 엽니다.</strong></p>

<p align="center">
  <kbd>Android | 가로 화면</kbd> &nbsp; <kbd>싱글 플레이</kbd> &nbsp; <kbd>개인 개발 | AI 협업</kbd> &nbsp; <kbd>정식 출시</kbd>
</p>

<p align="center"><strong>장르</strong> 캐주얼 경영 시뮬레이션</p>
<p align="center"><strong>담당 역할</strong> 게임 설계 | AI 작업 지시와 검수 | Android 실기기 테스트</p>
<p align="center"><strong>기술 스택</strong> Unity 2022.3.62f3 | C# | URP | Firebase</p>
<p align="center"><strong>초기 개발 기간</strong> 2026.11.05 ~ 11.06, 11.11 ~ 11.23<br><strong>후속 개발 기간</strong> 2026.11.24 ~ 12.12<br>2026.12.12 Google Play 정식 출시</p>

<p align="center">
  <a href="https://mjoon31.github.io/mjoon31/projects/ham-pocha/">프로젝트 상세 소개</a>
  &nbsp;|&nbsp;
  <a href="https://mjoon31.github.io/mjoon31/projects/ham-pocha/#resources">프로젝트 자료</a>
  &nbsp;|&nbsp;
  <a href="https://github.com/mjoon31/ham-pocha/wiki">개발 위키</a>
  <br>
  <a href="https://github.com/mjoon31/ham-pocha/wiki/AI-Collaboration">AI 협업 과정과 주요 사례</a>
  &nbsp;|&nbsp;
  <a href="https://github.com/mjoon31/ham-pocha/tree/main/Assets/02_Scripts">공개 코드 보기</a>
  &nbsp;|&nbsp;
  <a href="https://github.com/mjoon31/ham-pocha/blob/main/Docs/Issue_Records/README.md">작업 기록</a>
  &nbsp;|&nbsp;
  <a href="https://github.com/mjoon31/ham-pocha/issues">개발 이슈</a>
</p>

---

햄포차는 햄스터가 숲에서 재료를 모아, 마을의 포차를 운영하는 캐주얼 경영 시뮬레이션 게임입니다. 손님의 주문을 받아 직접 조리하고 서빙하며, 판매로 얻은 골드와 경험치로 레시피를 강화해 새 메뉴와 야시장을 개방하여 운영합니다.

이 저장소에는 공개 대상으로 정한 코드와 개발 기록을 모았습니다. 빌드별로 확인한 내용은 [검증 기록](https://github.com/mjoon31/ham-pocha/wiki/Validation-and-Status)에서 볼 수 있습니다.

## 숲에서 포차까지

| 숲에서 | 포차 안에서 | 야시장에서 |
| --- | --- | --- |
| 계절 숲마다 다른 재료를 채집하고 몬스터를 상대합니다. 미니맵으로 출입구와 수집 대상을 찾고, 밤에 몬스터가 추격하면 채집을 계속할지 마을로 돌아갈지 판단합니다. | 재료를 냉장고에 넣고, 손님의 주문에 맞춰 조리대에 재료를 투입하여 조리합니다. 완성한 음식은 손님에게 직접 전달합니다. | 야시장 화로에서 꼬치를 조리하며, 완성된 꼬치는 자동으로 진열되고, 손님은 구매한 뒤 테이블에서 식사합니다. |

기본 시간 배율에서 게임 속 하루는 실제 **10분**이며, 메뉴나 안내로 멈춘 시간은 포함하지 않습니다. 06시부터 자정 전까지 문을 열 수 있고, 마감 결산을 확인한 뒤 같은 날 다시 열 수 있습니다. 자정에는 이미 받은 실내 주문을 마무리한 뒤 결산합니다. **햄스터 8레벨, 고기 버거 해금, 5,000골드**를 갖추면 야시장을 열 수 있습니다. 장사를 마친 뒤에는 결산에서 판매 결과를 보고, 집에서 가구를 배치하거나 침대에서 쉬며 다음 날을 준비합니다.

[영업 흐름](https://github.com/mjoon31/ham-pocha/wiki/Core-Loop-and-Business)

## 개발 기록

**Unity 2022.3.62f3 | C# | URP**로 제작했습니다.

- **씬 전환과 영업 상태** - 공통 시스템은 Main 씬에 두고 집, 마을, 숲을 필요에 따라 불러옵니다. 포차 실내와 야외 사이에서 카메라와 조작 대상을 바꿔도 조리와 손님 행동이 이어집니다. [씬 연결](Docs/Architecture/Scene_Flow.md)
- **레시피와 성장** - 메뉴의 재료, 조리 시간, 기본 가격과 아이콘을 ScriptableObject로 관리합니다. 조리, 메뉴 선택, 강화 화면에서 같은 데이터를 사용하고, 성장 단계에 맞춰 판매가와 비용을 계산합니다.
- **탐험과 미니맵** - 일반 탐험에서 숲을 새로 방문하면 채집물과 몬스터를 재배치합니다. 같은 방문을 이어갈 때는 저장한 수집 상태를 불러오고 미니맵에도 남은 수집 대상을 표시합니다. 미완료 튜토리얼에서 숲으로 돌아갈 때도 진행하던 수집을 이어갈 수 있습니다.
- **가구 배치와 접근 경로** - 가구가 차지하는 격자와 입구, 침대까지의 접근 경로를 검사합니다. 침대는 벽 옆에도 놓을 수 있으며, 양쪽 출구가 모두 막히지 않도록 새 가구의 배치를 제한합니다.
- **계정별 진행 저장** - 로컬 JSON과 Firebase를 연결해 계정별 진행을 저장하고 다시 불러옵니다. 업데이트와 앱 재시작 후의 저장 상태, 클라우드 복원 결과는 [빌드별 검증 기록](https://github.com/mjoon31/ham-pocha/wiki/Validation-and-Status)에서 볼 수 있습니다.

[시스템 아키텍처](https://github.com/mjoon31/ham-pocha/wiki/System-Architecture)

### 공개 코드 읽는 순서

1. [영업일과 마감](Assets/02_Scripts/Gameplay/Session/GameSessionState.cs)에서 영업 상태를 보고, [마감과 야외 예약 검사](Docs/Test/Logs/2026-11-21_pocha-close-and-outdoor-queue.md)에서 당시 검사한 경계 조건을 확인할 수 있습니다.
2. [재료 입고와 조리 상태](Assets/02_Scripts/Gameplay/Business/KitchenStock.cs), [포차 상호작용과 서빙](Assets/02_Scripts/Gameplay/Business/PochaKitchen.cs), [판매 보상과 결산](Assets/02_Scripts/Gameplay/Business/CookingStation.cs) 순서로 재고, 조리, 주문 결과의 연결을 볼 수 있습니다.
3. [저장 ID 도구](Assets/02_Scripts/Editor/SaveIdSetup.cs)와 [사용 안내](Docs/Editor_Tools/SaveIdSetup.md)에서 기존 ID를 보존하는 등록 절차를 볼 수 있습니다.

### AI 협업과 검수

- **기획과 결정** - 게임 방향과 우선순위, 기능별 완료 기준은 직접 정했습니다. AI가 정리한 대안을 검토하고 적용할 방식과 범위를 선택했습니다.
- **구현과 재수정** - AI에는 기존 Unity 코드와 에셋을 확인하고 구현, 수정, 검사하는 작업을 맡겼습니다. Android 실기기에서 플레이 흐름과 조작을 직접 확인하고, 발견한 문제를 재현 조건과 함께 전달했습니다. AI의 수정 뒤에는 다시 플레이하며 결과를 확인했습니다. 이슈와 테스트 기록에는 개발자 판단, 실제 변경, 검수 주체와 결과를 나누어 남겼습니다. [작업 과정](Docs/Issue_Records/README.md)
- **반복 작업의 도구화** - 프리팹의 격자 등록과 배치, 저장 ID 부여, UI 용도별 공통 스타일 적용처럼 반복되는 작업을 AI와 함께 도구로 만들고 보완했습니다. 배치할 때는 점유 칸과 충돌을 확인하고, 저장 ID는 기존 값을 유지하며 누락된 대상에만 부여하도록 했습니다. UI는 변경할 항목을 확인한 뒤 선택해서 적용하도록 했습니다. [격자 일괄 등록 검증](Docs/Test/Logs/2026-11-21_grid-registration.md), [저장 ID 도구](Docs/Editor_Tools/SaveIdSetup.md)
- **공개 범위와 변경 관리** - 공개할 파일을 정하고 원본과 같은 커밋 단위와 메시지로 반영하도록 자동화했습니다. [공개 동기화 과정](Docs/Issue_Records/Records/IR-20261106-003_public-sync.md)

[역할과 작업 흐름](https://github.com/mjoon31/ham-pocha/wiki/AI-Workflow) | [AI 협업 과정과 주요 사례](https://github.com/mjoon31/ham-pocha/wiki/AI-Collaboration) | [AI 구현과 변경 관리](https://github.com/mjoon31/ham-pocha/wiki/AI-Implementation-Management)

| 자료 | 확인할 내용 |
| --- | --- |
| [기술 기준선](Docs/Architecture/Technical_Baseline.md) | 개발 환경과 기술 선택 |
| [씬 연결](Docs/Architecture/Scene_Flow.md) &#124; [첫 영업일 검증](Docs/Test/Logs/2026-11-23_first-day-flow.md) | 게임 흐름과 첫 영업일에서 확인한 범위 |
| [격자 일괄 등록 검증](Docs/Test/Logs/2026-11-21_grid-registration.md) | 신규 프리팹 등록, 재실행과 한 번에 되돌리기 |
| [작업 과정](Docs/Issue_Records/README.md) | 요청, 결정, 수정과 재검증 |
| [테스트 기록](Docs/Test/Logs/README.md) | Unity와 Android에서 확인한 범위 |
| [문서 목차](Docs/README.md) | 기획, 기술, 검증 자료의 진입점 |

### 정식 출시

2026년 12월 12일, 햄포차 Android 1.1.1을 Google Play에 정식 출시했습니다. [Google Play에서 보기](https://play.google.com/store/apps/details?id=com.mjoon31.hampocha&hl=ko&gl=KR) · [빌드별 테스트 결과](https://github.com/mjoon31/ham-pocha/wiki/Validation-and-Status)

플레이 영상, 스크린샷과 프로젝트 자료는 [프로젝트 상세 소개](https://mjoon31.github.io/mjoon31/projects/ham-pocha/)와 [프로젝트 자료](https://mjoon31.github.io/mjoon31/projects/ham-pocha/#resources)에 모았습니다.
