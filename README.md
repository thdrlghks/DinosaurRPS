# Dinosaur RPS

공룡의 가위바위보 토너먼트. 닭 튜토리얼, 8강, 용암 4강, 인간과의 우주 결승으로 이어집니다.

## 실행

- Unity **6000.2.10f1**, Windows x64.
- Unity Hub에서 이 폴더를 열고 패키지 임포트를 기다립니다.
- `Assets/Scenes/00MainMenu.unity`를 열어 Play를 누릅니다.
- 전투만 확인하려면 `Tutorial`, `QuarterFinals`, `06Lava`, `FinalRound`를 직접 열어도 됩니다.
- 시작할 때 승리 춤만 반복하던 개발용 자동 테스트는 제거했습니다. 정상 게임은 Play로 바로 시작합니다.

## 조작과 규칙

| 입력 | 동작 |
|---|---|
| Q | 가위 |
| W | 보 — 튜토리얼에서는 획득 전 잠김 |
| E | 바위 |
| Esc | 설정 / 취소하고 계속하기 |
| Enter / Space 또는 화면 버튼 | 튜토리얼 안내·완료된 결과·완료된 영상에서 계속 |
| 영상 오류 화면 R / Enter / M | 다시 시도 / 계속 / 메인 메뉴 |

튜토리얼은 1승, 이후 경기는 2승을 먼저 얻으면 끝납니다. 무승부는 점수와 체력을 바꾸지 않습니다. 손 선택은 선택 시간이 열렸을 때 변경할 수 있습니다. 정상 영상은 완료 후 다음 버튼으로 진행합니다.

마스터 음량과 효과음 음량은 설정에서 미리 들을 수 있습니다. **적용**하면 저장하고, **취소/Esc**는 이전 값으로 돌아갑니다. 전적은 로컬 PlayerPrefs에 저장하며, 재실행해도 경기 시작·종료 시각을 유지합니다.

## 진행 경로

`00MainMenu → 01Start → Tutorial → 02TutorialEnd → QuarterFinals → 05Start4 → 06Lava → 07End4 → 08Start2 → FinalRound → 10End2 → VictoryAnimation`

결승 패배는 `BadAnimation`, 이전 경기 패배는 결과 확인 후 메인 메뉴로 이동합니다. 두 엔딩에도 메뉴 복귀 버튼이 있습니다. `03QuarterFirst`, `09Space` 등 보관용 씬은 현재 빌드에서 제외합니다.

## 편집과 빌드

- Build Profiles에서 Windows x64와 활성 씬 목록을 사용합니다. 기본 화면은 1600×900이며 창 크기를 조절할 수 있습니다.
- `Assets/Resources/SettingController.prefab`이 공통 설정·13개 효과음 이벤트를 관리합니다.
- 네 전투 씬의 `Stage Ambience`에서 배경 루프를 교체할 수 있습니다. 현재 루프는 낮은 음량의 합성 배경음입니다.
- `Round Feedback Canvas`는 라운드 결과 문구를 표시합니다. 4강에서는 양쪽 손 이미지와 한글 패 이름을 함께 보여 줍니다.
- 4강 벨로시랩터의 기존 정적 FBX에는 대기·세 손 선택·승리·패배·무승부의 몸체 반응을 추가했습니다. 가위바위보의 패는 화면 이미지와 이름으로 구분하며, 원본 모델 파일과 메시를 보존했습니다.
- 엔딩 영상 교체 방법은 [ENDING_AND_VIDEO_RECOVERY.md](ENDING_AND_VIDEO_RECOVERY.md), 결승 구성은 [HUMAN_SPACE_FINAL.md](HUMAN_SPACE_FINAL.md)를 참조하세요.
- `Tools > Dinosaur RPS`의 씬 생성 명령은 장면을 다시 저작하는 개발 도구입니다. 일반 실행·영상 교체에는 필요하지 않습니다.
- `com.unity.pipeline`은 편집기 검증용 연결 패키지입니다. 이번 점검은 Unity CLI 1.0.1을 사용했습니다.

현재 검증 범위와 남은 출시 준비 항목은 [RELEASE_READINESS.md](RELEASE_READINESS.md)에 기록합니다.

현재 Editor에서는 6개 경기 종료 경로와 마지막 UI 변경 이후 3개 경기 재검사가 통과했습니다. 최종 Windows 빌드 완료와 생성된 실행 파일 검증은 대기 중입니다.
