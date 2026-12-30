# 구조와 참고 자료

## 2026-12-30 업적 통합 검색

Core `AchievementSearchIndex`는 복사된 텍스트의 Unicode FormKC·공백 제거·대문자 정규화와 다중 검색어 AND 매칭만 수행한다. 완전한 이름→이름 부분 일치→칭호→기타 일치 순으로 정렬하며 같은 우선순위는 원본 ID 순이다. Plugin `AchievementCatalog`는 KR Achievement→Title(남녀 모두)/Item/AchievementCategory를 관리 값으로 복사한다. 분류가 없는 비어 있는 원본 행은 제외하고 이름이 있는 원본4,005행을 포함한다. 플레이어 달성 상태는 정적 카탈로그와 분리해 Plugin에서만 관리하며 보유 여부는 수집하지 않는다.

`NativeAchievementSearch`는 Framework·Addon lifecycle에서만 게임 시트/Agent/노드를 읽고, 기본 꺼짐 설정을 켠 뒤 실제 업적 창이 보일 때 색인을 한 번 만든다. 검색 입력은150ms 후, Enter는 다음 갱신에 반영한다. Draw 경로는 추가하지 않았다. 창 상단의 검색 버튼으로 KamiToolKit SearchInputNode·ListNode를 소유한 패널을 같은 창에 붙이며 결과는98px 카드/8px 간격의 가상화한4행만 만든다. 검색 결과에 아이콘 틀·이름·달성 여부·여러 줄 조건·숫자 점수·칭호/보상·분류를 좌우 열로 정렬한다. 확인된 미달성만 배경/아이콘을 옅게 어둡히고 Unknown에는 음영을 넣지 않는다. 긴 원문은 행 선택으로 원래 상세에서 확인하고 중복 호버 툴팁은 사용하지 않는다. 원래 목록이나 업적 상태를 재정렬/수정하지 않는다. [네이티브 계약](NATIVE-UI.md#업적-통합-검색-2026-12-30-개발본).

장식 제거/가독성 후속: 사용자 화면의 여러 점수 문장은 atlas 이미지에 FitTexture/AutoFit을 켜 part 대신 전체 텍스처가 표시된 오류다. 점수 문장/전용 숫자 폰트는 제거하고 보통 글꼴의 ‘업적 점수 N’으로 단순화했다. 남기는 아이콘 틀은 AutoFit 없이 ULD의 wrap/flip/part 영역을 그대로 사용한다. ULD 글자54의 원본 색도8E6A0CFF인 금색이어서 기본값을 본문색처럼 쓰지 않는다. 양피지용 진한/본문/보조 갈색 팔레트를 사용하고 달성 상태만 제한적으로 구별한다. 자산은 HUD 테마 치환 없이 로드한다. 일반 SelectableNode의 회색 호버/선택 배경 대신 약한 프레임 강조를 쓰고 큰 중복 툴팁과 입력 길이 숫자는 숨긴다. 달성 판정·검색·원본 ID 이동은 유지한다. 아래 점수 문장 도입 기록은 이 후속으로 대체됐다.

달성/점수 후속: IUnlockState.IsAchievementListLoaded를 먼저 확인하고 수신된 경우에만 IsAchievementComplete로 현재 결과의 원본 행을 읽는다. 공개 메서드는 미로딩 때false를 반환할 수 있어 읽기 실패/미수신/전환은 bool?의null로 보존하고 ‘확인 불가’로 표시한다. 검색 중500ms마다 Framework에서 스냅샷을 새로 만들며 검색어가 바뀌면 즉시 갱신한다. 상태 갱신은 스크롤을 유지하고 검색어 변경만 맨 위로 돌린다. 닫기/해제/전환/종료에 달성 사전을 비우며 별도 서버 요청/파일 저장은 없다. 점수 값은 원본 시트, 문장 이미지는1014/이미지3, 글꼴은1014/텍스트2, 아이콘 틀은1016/이미지6에서 읽는다. 기존 고정 KR 서비스 선언/IL과 로컬 ULD가 근거이며 새 외부 코드/에셋/시그니처/오프셋은 없다.

입력 무반응/외형 후속: 초기 하단 입력의 클릭·키 입력 실패는 사용자 화면/보고로 확인됐으며 단일 원인은 확정하지 않았다. KTK 원본을 변경하지 않고 실제 CollisionNode의 MouseDown에서 자기 입력 노드 포커스를 예약하고 설치 ClientStructs의 SetMaxByte/SetMaxChar/SetMaxLine으로 입력 버퍼 한도를 설정한다. 콜백 외에도 Framework에서 실제 편집 문자열을 읽어 결과 갱신이 콜백 하나에만 의존하지 않게 했다. 버튼은 자기 CollisionNode MouseUp과 네이티브 ButtonClick 양쪽을 받되 콜백은 멱등적인 관리 요청만 예약한다. 결과 행도 왼쪽 MouseUp으로 원본 ID만 예약한다. 긴 입력 호버 안내는 제거했다. Appearance는 KR ULD의 원본 행1016/글자8/테두리21→part→asset을 읽어 UIColor54와 Achievement3.tex의 카드 테두리를 사용한다. 새 시그니처/오프셋/외부 에셋은 없다.

근거는 `build/dalamud-reference.json`의 고정 KR revision `a96111f929280b45c84eb7fdf689830177627779`, 설치 ClientStructs의 AgentAchievement/OpenById 메타데이터, 로컬 KR Achievement ULD/시트다. 기존 고정 KamiToolKit의 입력·리스트 API를 사용했고 원본을 변경하지 않았다. 외부 구현을 새로 참고/복사하거나 새 패키지/SDK/API/시그니처/오프셋을 도입하지 않았다. GameDataProbe `achievement-search-data [검색어...]`는 같은 카탈로그/색인/ULD 계약을 사용하되 원본 행과 텍스트·보상·칭호 표기를 직접 대조한다. 게임 자료는 저장소에 복사하지 않는다.

## 2026-12-30 채팅 아이템 링크 보유 수량

스크롤 위치 유지 후속: 수량을 켜고 끌 때 설정하는 `ChatTabIsPendingReload`는 게임의 탭 재구축을 요청하며, 위쪽 로그를 읽는 중에도 네이티브 뷰가 최하단으로 초기화될 수 있다. `NativeChatDisplay`는 재구축 요청 전에 패널 주소/ID·텍스트·스크롤바·뷰 크기와 First/LastLineVisible·현재/대기 스크롤 위치를 관리 값으로 보관한다. 공개 `IAddonLifecycle.PostRequestedUpdate`에서 원래 패널/소유 관계/뷰 크기가 일치하고 재읽기 플래그가 소비된 경우에만 읽던 줄과 비최하단 상태를 복원한다. 설치 ClientStructs의 `AtkComponentScrollBar.SetScrollPosition`으로 현재 위치/내용 오프셋을 갱신하고 명명된 대기 위치도 복원한다. 최하단 뷰는 건드리지 않으며 텍스트 선택·우클릭·스크롤바 드래그는 갱신을 미룬다. 같은 탭의 복원이 대기 중이면 다음 재구축을 겹치지 않는다. PreFinalize는 이전 패널 표본을 비운다. 종료는 먼저 비활성화/원문 갱신을 요청하고 최대1초 동안 배열 갱신/복원을 기다린 뒤 모든 리스너와 훅을 해제한다. 바쁜 UI의 미처리 갱신을 종료 직전에 강제로 새로 예약하지 않는다. 디버그 복원 로그에는 탭/줄/위치만 남긴다.

`ChatItemCount`는 기본 꺼짐의 독립 트윅이다. 공개 `IKeyState`의 Ctrl/Alt/Shift 눌림과 게임 포커스를 Framework에서 확인한다. 키를 누르는 동안 선택 범위의 `IGameInventory` span을 500ms마다 관리 사전으로 복사하며 소지품과 장비를 나눠 합산한다. 빈/잘못된 컨테이너는 부분 합계에서도 제외하고 완전성을 낮춘다. 링크의 기본 아이템 ID로 일반·HQ·수집품을 합산하며 중요 아이템은 다른 인벤토리이므로 표시하지 않는다.

보관 수량은 기존 `StoredInventoryBridge`의 공개 Allagan Tools IPC 검증 경로에서 복사한다. 기존 상점 재화/소유 판정은 유지하고 `(기본 아이템 ID, 초코보 가방 또는 집사)` 수량 사전을 별도로 발행한다. 현재 캐릭터의 보관 가방과 소속 집사의 소지품·착용 장비·재화만 포함하며 현재 소지품/장비의 캐시·장터 출품·공유/외형 보관함은 넣지 않는다. 2초 읽기 제한을 유지하고 키 해제만으로 제한을 초기화하지 않는다. 기능 해제·캐릭터/지역 전환·종료 때 보관 기록까지 비운다. IPC는 기록의 완전성/갱신 시각을 반환하지 않으므로 기록을 선택하면 전체 수량은 항상 Unknown이다. 최신 사용자 요청으로 물음표도 제거해 읽힌 수량을 `(416)`처럼 숫자만 표시한다. 일부 읽기/보관 기록이 실제 전체 수량과 다를 수 있음을 세부 설정에서 안내한다. 미확인이고 알려진 양도 없으면 Label은 null을 반환해 링크 장식을 생략하며, 완전한 읽기만 `(0)`을 표시할 수 있다. 미확인을 0 또는 보장된 하한으로 바꾸지 않는다.

`NativeChatDisplay`는 기존 모집 목적지의 `NativeCode.ResolveChatLogRefresh` 계약과 같은 실행 지점을 사용한다. 설치 ClientStructs의 포맷 함수·탭 필드·stride를 계약과 대조하고 통과할 때만 독립 Dalamud 훅을 만든다. 임시 Utf8String을 원본 함수에 한 번 전달하고 호출 뒤 해제한다. 원문 기록·시각·작성자·링크 payload는 보존하며 수신/발신 채팅 이벤트를 추가하지 않는다. 모집 목적지 훅과의 화면상 병행은 실기 대기다.

아이템이 없는 줄은 읽기 전용 매크로 뷰로 건너뛴다. 아이템 줄도 원본 SeString의 재인코딩이 정확히 같을 때만 링크 종료 뒤 회색 수량을 추가하고 앞의 글자색을 복원한다. 열려 있거나 겹친 링크·큰/해석 불가 문자열은 원문을 유지한다. 키/수량/선택 범위/언어 변경 때 네 탭을 재읽도록 요청하되 텍스트 선택/우클릭 메뉴가 열린 탭은 입력 종료까지 미룬다. 키 해제·창 포커스 상실·UI 숨김·기능 해제는 표시만 해제하며 로그는 남기지 않는다. Draw는 설정과 관리 상태만 읽는다.

API 근거: 고정 KR15.0.3.7의 `Dalamud.xml`/DLL과 설치15.0.4.1의 키/아이템 공개 메서드 시그니처를 대조했다. [IKeyState](https://dalamud.dev/api/Dalamud.Plugin.Services/Interfaces/IKeyState/)·[ItemPayload](https://dalamud.dev/api/Dalamud.Game.Text.SeStringHandling.Payloads/Classes/ItemPayload/) 문서는 API 의미 확인에만 참고했고 외부 구현을 복사하지 않았다. Allagan Tools 반환 형식/컨테이너 번호는 이 문서의 기존 InventoryTools70a9f410d9a8ab97bef6bcf795415ea2d7c75097·CriticalCommonLib34d364ea938e585b4f7eeab5b36e4261fdd817d0(GPL-3.0) IPC 자료 근거를 그대로 사용한다. 새 외부 코드·종속성·시그니처/고정 오프셋·SDK/API 변경은 없다.

## 2026-12-14 줌 세분화와 임무 지역 확인

미니게임 후보 간소화: DutyLocationCatalog가 초기화 시 수신 지역용 카탈로그를 만든다. 동일 지역의 여러 미니게임 단계/규칙은 검증한 콘텐츠 분류에 한해 공통 시트 이름으로 묶고, 초코보 경주는 유일한 코스 이름을 남긴다. 북부편과 다른 종류의 복수 후보는 유지한다. GameDataProbe는 같은 카탈로그를 사용해 원본7복수지역 중6축약·1유지를 감사한다. Draw에서 시트 조회/축약이나 파일 읽기를 하지 않는다. [검증](VERIFICATION.md#2026-12-14-미니게임-임무-후보-간소화).

자유부대 소유권 후속: 구성원 하위 창은 ParentId 대신 HostId로 본창에 연결돼 공개 FindAgentInterface에서 Agent를 찾지 못했다. FreeCompanyMember만 명명된 FreeCompany 호스트의 준비/가시·실제 ID·기대 Agent·구성원 프록시 일치를 교차 검사해 허용한다. 기존 목록의 직접 Agent 검사와 모든 행/셀 계약은 유지하며 조사용 일회성 진단은 제거했다. [실제 연결과 검증](VERIFICATION.md#2026-12-14-자유부대-구성원-창-소유권-연결-수정).

툴팁 간결화 후속: 일반 지역/오프라인/임무 근거 없는 정보 없음은 Framework에서 표본을 발행하지 않는다. 실제 콘텐츠 또는 수신 임무 상태가 있는 경우만 표시하며, Draw는 이름/짧은 추정·후보 표지만 그린다. 미확인의 긴 사유/근거·제목·구분선은 제거했다. 임무 상태가 확실한 미확인만 ‘확인 불가’를 표시하며 기존 Core 판정·서버 요청 경로는 바꾸지 않았다.

링크셸 미표시 수정: 실행 중 행 UldManager.NodeListCount는 컴포넌트 루트를 제외하므로 ULD의 NodeCount 총합과 직접 비교하면 한 개 차이로 모든 행이 탈락한다. 실제 FriendList37/38·LinkShell36/37·CWLS9/10을 관측했고, 공유 계약이 원본의 유일한 루트와 나머지 자식 수를 따로 확인하도록 수정했다. 최소/최대 개수 및 셀의 노드 타입·부모·가시·좌표·대상 연결 검사는 유지한다. [원인과 검증](VERIFICATION.md#2026-12-14-구성원-목록-확대와-링크셸-미표시-조사).

구성원 목록 확대 후속: SocialLocationLayouts는 설치 ULD의 리스트/행/이름/위치·충돌 노드와 헤더를 기술하고 Plugin과 GameDataProbe가 같은 형태 검사를 사용한다. 헤더의 KR Addon 문구가 현재 위치/지역·접속인지도 대조한다. 이 조사에서 SocialList20/21이 실제 위치이고 기존23/24는 자유부대 열임을 확인해 수정했다. Source 표는 원래 Agent와 검증한 CommonList 파생 프록시를 연결하며 위치 없는 목록은 이름 호버를 쓴다. 자유부대 최대512행·트리형 파티 목록을 지원하고 스크롤 인덱스를 캐릭터 인덱스로 사용하지 않는다.

서클/차단처럼 CommonList 지역을 제공하지 않는 목록은 이름 칸에서 확인 불가를 표시한다. 동명이인/수신 행 없음도 확인 불가로 남긴다. 초보자 채널은 설치 자료에 별도 ULD가 없어 같은 Agent가 소유한 화면에서 검증된 공통 행 구조가 일치하는 경우만 허용한다. Source/행/텍스트 형태를 해제해 억지로 통과시키지 않는다. 실제 링크셸 미표시 보고를 받아 행/셀 진단 중이며, 코드/자료 검사를 화면 표시 성공으로 확대하지 않는다.

현재 위치 호버 후속(최신): 사용자가 현재 위치 칸의 툴팁을 선택해 우클릭 메뉴 구독/추가를 제거했다. SocialLocationHoverReader는 설치 SocialList.uld의 리스트/이름/지역 텍스트·충돌 노드 형태를 초기화에서 확인한다. Framework에서50ms마다 게임 포커스·충돌 최상위 addon·원래 Agent 소유권·가시 영역/현재 렌더러를 확인하고, 가리킨 지역 칸 행의 표시 이름을 수신 친구/검색 목록과 유일하게 연결한다. 렌더러 인덱스를 원본 캐릭터 인덱스로 쓰지 않으며, 이름/렌더러 인덱스를 재검사하고 동명이인/모호함에는 표시하지 않는다. 이름 비교는 메모리 안에서만 수행하며 로그에 이름/ID를 쓰지 않는다.

DutyLocationLookup은 같은 대상/지역/상태가250ms 유지되면 기존 Core 결과를 관리 표본으로 발행한다. Draw는 관리 결과·짧게 복사한 마우스 점유 상태만 사용하며 기본 테마 툴팁을 표시한다. 후보12개 초과는 두 열로 전체 표시한다. 위치 칸 밖·다른 창의 가림·ImGui 마우스 점유·해제/로그아웃/지역·캐릭터 전환·종료 시 결과를 비운다. 별도 요청/게임 노드 쓰기/새 네이티브 시그니처/오프셋은 없다. 초기 호버 개발본 계약 활성화와 최신 빌드/자료 검사만 확인했으며 실제 적중/표시는 별도 확인 대기다. [검증](VERIFICATION.md#2026-12-14-현재-위치-칸의-호버-툴팁).

메뉴 직접 표시 후속: 사용자 요청으로 부모 메뉴에 단일 콘텐츠/일반 지역/확인 불가를 직접 표시한다. 복수 후보만 ‘첫 후보 외 N개’ 하위 메뉴를 쓰고,20개 단위의 이전/다음 후보로 전체를 노출한다. 추정 접두어와 네이티브 메뉴의 정보 행/세션 검사를 유지한다. 새 데이터 수집이나 요청 경로는 없으며 관리 결과의 표현만 바꿨다. [검증](VERIFICATION.md#2026-12-14-임무-지역-결과의-메뉴-직접-표시).

NativeCameraWheelZoom은 일반 Camera의 설치 ClientStructs 가상 함수 GetZoomModeToggleSpeedMultiplier를 Dalamud InteropProvider로 후킹한다. 키보드/패드용 GetZoomSpeed와 별도인 KR 휠 분기임을 오프라인 명령으로 확인했다. 기본25%,5~100% 설정이며 원래 카메라의 입력 판정·최소/최대 거리·저장 자료를 변경하지 않는다. 특수/연출/그룹 포즈 카메라·이동/로그아웃은 중단한다. 디버그 진단은 적용한 배율/휠/원본·결과 수치만5초 간격으로 남긴다.

DutyLocationLookup은 초기화에서 Lumina TerritoryType/ContentFinderCondition을 관리 색인으로 옮기고 공개 컨텍스트 메뉴의 수신 CharacterData만 복사한다. Core DutyLocationResolver는 수신 지역·SharingDuty/SimilarDuty 상태와 내 임무 여부만 해석하며, 실제 지역이 숨겨지면 근거 없는 콘텐츠를 만들지 않는다. 같은 지역을 공유하는 이름은 후보로 유지한다. 결과는 네이티브 하위 메뉴에 넣고 기능 해제/세션 전환 후 예전 메뉴를 열지 못하도록 한다. 서버 조회/폴링/플레이어 이력 저장은 없다. Debug에는 소스 addon·지역 ID/상태/판정·후보 개수만 기록하며 캐릭터 이름/ID는 기록하지 않는다.

근거는 고정 KR 컴파일 참조 revision `a96111f929280b45c84eb7fdf689830177627779`의 공개 Dalamud/ClientStructs 선언·IL, 현재 설치 ClientStructs 메타데이터, 설치 KR2026.11.25 실행 파일과 시트다. 외부 구현의 참고/복사나 새 의존성/SDK/API/submodule 변경은 없다. GameDataProbe의 duty-location-data는 원본 콘텐츠→지역 연결과 복수 후보/누락을 검사한다. 자동 테스트·인게임 확인과 오프라인 자료 검사는 구분한다. [검증](VERIFICATION.md#2026-12-14-줌-세분화와-타인의-임무-지역-개발본).

## 2026-12-13 모집 링크의 목적지와 자동 조회

실패 안내/오류 출력 후속(2026-12-14): 목적지 결과에 `PartyFinderNotice`를 함께 전달하여 실패는 ‘조회 불가’, 남은 시간0이 확인된 경우는 ‘모집 종료’를 회색으로 표시한다. `PartyFinderQuery`는 설치 KR LogMessage959/974의 원문 일치를 각각 확인하고 공개 LogMessage/채팅 처리/토스트 이벤트로 자동·호버의 해당 오류만 억제한다. 일반 요청/intent가 없고 단독 자체 요청 또는 소비된 자체 실패 직후2초 기록이 있어야 하며, 일반 전송은 그 기록을 즉시 무효화한다. 임의 오류 전체를 막거나 원본 네이티브 요청을 바꾸지 않는다. 실제974 채팅/토스트 경로를 확인하고 사용자가 자동 오류 억제·수동 클릭 오류 유지를 확인했다. 고정 KR 참조와 설치 게임 시트 외에 새 외부 코드/자료는 도입하지 않았다. [검증](VERIFICATION.md#2026-12-14-자동-조회-오류-출력과-실패-안내).

호버 없는 표시/회색 후속: 사용자 요청으로 수신 링크 외에 현재 채팅 화면에 보이는 링크도 자동 후보에 넣는다. `ChatLinkReader.Read(collectVisible)`는 hover 충돌과 별도로 준비/표시 상태·소유권·원본 링크/배치 계약을 확인하고, 설치 ClientStructs의 읽기용 GetBounds 경계와 교차하는 ID/탭만 최대32개 반환한다. Framework의250ms 스캔이며 마우스가 다른 곳에 있거나 ImGui를 쓰는 동안에도 데이터를 읽을 수 있다. 새로 보인 ID만 큐에 합치고 계속 보이는 ID는 캐시 만료만으로 재요청하지 않는다. 지역/캐릭터 전환·해제 시 가시성 자료도 비운다. 목적지는 게임 UIColor3을 사용하며 기존 UIForeground 키를 복원해 뒤의 본문에 색이 번지지 않도록 했다. 로컬 KR 색상표를 `GameDataProbe ui-colors`로 확인했으며 고정 컴파일 참조 이외의 새 외부 구현/자료는 도입하지 않았다. [검증](VERIFICATION.md#2026-12-13-화면의-모집-자동-조회와-회색-목적지).

반영 지연 후속: 사용자가 실제 목적지 표시를 확인한 뒤 느리다고 했다. 로그에서33ms 응답 후 하단 조건으로 약5초 보류된 것을 확인해 하단 대기와500ms 간격을 제거했다. 선택/메뉴 보류는 유지하며 스크롤은 네이티브 재읽기에 맡긴다. 호버 판별에서 관찰한 모든 같은 ID의 패널과 표시 포맷의 탭을 기억해 관련 탭만 갱신하고, 위치 미확인만4탭으로 보완한다. 표시 포맷의 일반 줄은 기존 Lumina 불변 매크로 뷰로 먼저 걸러 관리 SeString 전체 파싱을 피한다. 목적지가 켜졌을 때 요청은100ms, 카드 Draw는350ms 대기다. 전송 간격/귀속/실패 정책과 네이티브 계약은 유지한다. 이 최적화는 새 외부 구현 도입 없이 고정 참조의 기존 API를 사용했다. [검증](VERIFICATION.md#2026-12-13-목적지-반영-지연-축소).

실기 누락 후속: 새 수신 이벤트와 별도로 호버한 기존 링크 ID도 표시 목록에 등록한다. 호버로 처음 등록된 과거 ID에는 자동 요청 자격을 주지 않고 원래350ms 호버 조회를 따른다. 이름 변경은 훅이 이미 관찰한 탭에 한정하지 않고4탭에 재읽기를 예약한다. 기능 활성 전에 출력된 줄도 갱신 대상이 되어야 하기 때문이다. 목적지만 켠 상태에서도 호버는 조회할 수 있지만 카드 Draw는 미리보기 설정을 따른다. [실기/빌드 구분](VERIFICATION.md#2026-12-13-기존-모집-링크의-목적지-누락-보완).

추가 실기 진단에서 LogViewer의1바이트 선택/메뉴 bool을 `SafeMemory.Read<T>`의 `Marshal.PtrToStructure<T>` 경로가4바이트 BOOL로 해석해 항상 보류하던 문제를 확인했다. 목적지 기능의 구조체 읽기는 기존 ChatLinkReader의 unmanaged 복사 방식처럼 `ReadBytes(sizeof(T))`와 `MemoryMarshal.Read<T>`를 사용한다. 네이티브 필드 위치·스크롤/선택/메뉴 보류 정책은 유지한다. 다른 기능 전체의 메모리 읽기를 일괄 수정하지 않았다.

사용자는 채팅 본문 링크 옆 목적지를 원했고, 조회 전/호버 후/호버 없는 자동 조회를 함께 검토하도록 했다. 공개 `IChatGui`에는 이미 출력한 줄을 바꾸는 API가 없어, 원문을 지연하거나 다시 출력하지 않고 `RaptureLogModule.FormatLogMessage`의 표시용 메시지 인자만 복사해 장식한다. 원본 포맷 함수는 정확히 한 번 호출하며 인원/시간/발신자/관계/원래 링크 payload는 바꾸지 않는다. 관리 SeString 재인코딩이 원문 바이트와 일치하지 않으면 장식하지 않는다.

`PartyFinderDestination`은 공개 `ChatMessageUnhandled`의 새 링크 ID와 화면에서 새로 보인 링크 ID를 받아 Framework에서 기존 `PartyFinderPreview`의 캐시/전송을 사용한다. 같은 ID는 합치고 실제 송신 뒤 자동 재시도하지 않는다. 일반 요청은 기존 전송 계약이 우선하고, 호버 대상이 있으면 자동 큐를 양보한다. 새 기능만 켜도 동작하며 기본 꺼짐이다. 화면 밖의 과거 채팅 전체를 요청하지 않으며 같은 ID를 포함한 줄이 게임에 의해 다시 표시될 때는 이번 세션에서 확인한 목적지를 붙일 수 있다. 이름은 조회 당시 값으로 수신 후 최대10분/256 ID 보관한다. 호버/일반 상세의 더 최신 성공이 오면 같은 ID의 이름을 갱신한다. 종료가 확인된 목록은 이름을 제거하며 단순 타임아웃을 종료로 바꾸지 않는다.

이름 변경/만료/해제 시 관련 탭의 네이티브 재읽기를 예약한다. 새 결과 표시는 선택/링크 메뉴를 사용하는 동안 미루며, 종료 시에는 훅 해제 후 원문으로 다시 표시하도록 예약한다. 실제 스크롤/선택/복사/색상 동작과 타 플러그인과의 조합은 실기 확인 전이다. 조회와 표시 오류는 각각 해당 기능 상태에 남긴다. 직접 조회의 기존 익명 오류/재로드 지연 응답 제한은 해결했다고 하지 않는다.

근거는 고정 컴파일 참조 Dalamud15.0.3.7/FFXIVClientStructs7.57.0.9386의 API·XML·메타데이터와 로컬 KR2026.11.25.0000.0000 실행 파일이다. 고정 번들 식별은 `build/dalamud-reference.json`을 따른다. 기존 기록의 Dalamud AGPL-3.0/ClientStructs MIT 선언을 참고했으며 새 외부 구현 복사·자료 도입·패키지·SDK/API 변경은 없다. 추가 KR 패턴은 로컬 실행 파일에서 별도 도출했고, 고정 RVA/게임 SHA/DLL MVID 가드로 사용하지 않는다. [네이티브 계약](NATIVE-UI.md#모집-목적지의-채팅-표시-갱신-2026-12-13).

2026-12-10 역할색 농도 후속: 사용자가 테두리로 참여를 구별하므로 빈자리에도 색이 있는 편이 낫겠다고 했다. 확인된 허용 직업들이 같은 역할에 속하면 빈자리 표시 값에도 Role을 전달하고, 옅은 역할색 평면 바탕을 그린다. 찬 자리의 진한 그라데이션/금색 실선과 빈자리의 회색 실선을 유지한다. 혼합 역할/미확인은 임의 역할색을 부여하지 않는다. 색은 확인된 아이콘의 역할이며 모집 조건이 모두 확인됐다는 뜻은 아니다. 원문/줄바꿈·크기·조회/구성 판정·SDK/API·외부 자료/의존성 변경은 없다. [검증](VERIFICATION.md#2026-12-10-빈자리의-옅은-역할색).

2026-12-10 여백 요청: `PartyFinderPreviewUi.MeasureWidth`의 구성 표시 폭은 직업 슬롯 열을 기준으로 정한다. 일반8칸은12.46글꼴 높이 단위로 맞추고, 긴 제목/모집글/모집자 때문에 옆 여백을 확장하지 않고 줄바꿈한다. 복수 역할은 기존 최소 아이콘 크기/화면 폭 제한을 따르며, 구성이 없는 안내 화면은10~16글꼴 높이 단위다. 글꼴·슬롯/아이콘 크기·간격·색·조회/구성 판정은 바꾸지 않았다. [검증](VERIFICATION.md#2026-12-10-모집-미리보기의-슬롯-기준-폭-조정).

2026-12-10 테두리 후속: 사용자2/8 화면에서 모서리만 남긴 빈자리 선이 애매하게 보인다는 피드백과 빈자리 무색 처리 유지 의사를 받았다. 무색/참여 역할색은 유지하고 빈자리를 얇은 회색 실선으로 바꿨다. 슬롯 간격0.12→0.18글꼴 높이 단위와 프레임/아이콘의 픽셀 정렬만 조정했다. 조회/구성 판정·원본 아이콘은 변경하지 않았다. [확인](VERIFICATION.md#2026-12-10-빈자리-무색-유지와-테두리-정돈).

2026-12-10 열린 파티찾기/상세 창 후속: UI 활성 자체를 거부하던 분기를 제거하고 일반 요청/4종 intent가 없는 대기 상태에서만 기존 데이터 요청을 허용한다. 열린 창의 완료된 refresh에는 settling을 덧붙이지 않는다. Core 라우터는 일반 요청의 관찰 동의/세대와 `ObserveNative`만 추가하며 원본 전달/자체 소비 결정을 유지한다. 전환/해제 시 관찰 세대를 폐기하고 일반 상세 성공을 최대64스냅샷으로 Framework에 전달한다. 미리보기 상태는 해당 ID의 송신/2초 응답 대기·일반 조회 사용 중·쿨다운·조회 불가로 구별한다. 빈자리 배경/물음표 배지를 제거하고 참여 칸의 깊은 역할색 그라데이션/금색 실선과 빈자리의 모서리 테두리를 쓴다. Unknown은 대시/짧은 안내로 유지한다. 근거는 기존 고정 KR 참조·원래 요청/수신 계약·사용자 화면/상태 로그이며 새 외부 구현/SDK/API/의존성 도입은 없다. [계약](NATIVE-UI.md#열린-모집-창의-조회와-일반-상세-관찰-2026-12-10)·[검증](VERIFICATION.md#2026-12-10-열린-모집-창-조회와-슬롯-표시-정리).

2026-12-10 미수신 모집 직접 조회: `Core/Social/PartyFinderQueryRouter`는 요청/응답 귀속만 다루며 게임 참조가 없다. `Plugin/Social/PartyFinderQuery`는 KR에서 찾은 데이터 요청3종과 설치 ClientStructs의 상세 수신 함수를 사용한다. OpenListing의 UI intent를 건드리지 않고 ID로 구분되는 응답을 분리한다. 후속 검수에서2초 표시 대기/2분 귀속 기록·일반 요청 선행 추적·4종 intent·Framework 문자열 해석·최상위 addon/ImGui 가림 판정을 추가했다. 재로드 전달은 프로세스 메모리의 BCL 값 배열만 사용한다. 익명 동시 오류와 훅 없는 언로드 공백의 한계는 남기며 전부 해결했다고 표시하지 않는다. 새 외부 구현/의존성 도입은 없다. [최신 계약](NATIVE-UI.md#직접-조회의-예외-경로-보완-2026-12-10)·[후속 검증/남은 한계](VERIFICATION.md#2026-12-10-직접-조회-예외-경로와-가림-판정-보완).

후속 재로드 조사에서 같은 고정 Dalamud revision의 [ISigScanner 선언](https://github.com/goatcorp/Dalamud/blob/2f9bd33961e590f42de00913b9a62fd148888d2d/Dalamud/Plugin/Services/ISigScanner.cs), [SigScanner](https://github.com/goatcorp/Dalamud/blob/2f9bd33961e590f42de00913b9a62fd148888d2d/Dalamud/Game/SigScanner.cs), [Hook API](https://github.com/goatcorp/Dalamud/blob/2f9bd33961e590f42de00913b9a62fd148888d2d/Dalamud/Hooking/Hook.cs)를 참고했다. 라이선스 AGPL-3.0, API 의미/검색 주소 변환/훅 수명 확인만 했고 구현을 복사하거나 변환하지 않았다. 조회 코드의 원본 바이트 읽기는 공개 `SearchBase/Module/TextSectionOffset/TextSectionSize`로 별도 작성했다.

공개 API/구조 선언 비교 출처: Dalamud [IPartyFinderGui](https://github.com/goatcorp/Dalamud/blob/2f9bd33961e590f42de00913b9a62fd148888d2d/Dalamud/Plugin/Services/IPartyFinderGui.cs)와 [PartyFinderListing](https://github.com/goatcorp/Dalamud/blob/2f9bd33961e590f42de00913b9a62fd148888d2d/Dalamud/Game/Gui/PartyFinder/Types/PartyFinderListing.cs), 고정`2f9bd33961e590f42de00913b9a62fd148888d2d`·[AGPL-3.0](https://github.com/goatcorp/Dalamud/blob/2f9bd33961e590f42de00913b9a62fd148888d2d/LICENSE); FFXIVClientStructs [AgentLookingForGroup](https://github.com/aers/FFXIVClientStructs/blob/72cb1757f701357f9b7d3c7d9785866ab5c5efaa/FFXIVClientStructs/FFXIV/Client/UI/Agent/AgentLookingForGroup.cs)와 InfoProxyCrossRealm, 고정`72cb1757f701357f9b7d3c7d9785866ab5c5efaa`·[MIT](https://github.com/aers/FFXIVClientStructs/blob/72cb1757f701357f9b7d3c7d9785866ab5c5efaa/LICENSE). 공개 선언과 설치 메타데이터의 계약만 확인했으며 구현/글로벌 시그니처를 복사·변환하지 않았다. 새 KR 패턴과 라우터는 로컬 실행 파일 분석을 근거로 별도 작성했고 외부 코드/패키지/SDK 도입은 없다.

2026-12-10 우상 계산 후속: 실제 로그의 `ShopExchangeItem source=22/receive=21`은 시트 해석 이전의 잘못된 개수 검사였다. `Core/Shops/ExchangeRowMap`은 compact map과 개별 보상 ID를 관리 값으로 검증하고, Plugin은 KR 명령에서 찾은 map/AtkValue 블록을 사용해 원본 행을 복사한다. 검/방패는 같은 교환식으로 계산하되 원본 두 행과 구매 입력을 유지한다. `exchange-catalog-audit`도 시트의 주 보상만 나열하던 검사에서 실제 묶음 보상 행을 펼쳐 같은 Core 연결기로 검증하도록 확장했다. 설치된 KR 실행 파일·시트와 기존 고정 ClientStructs 계약이 근거이며 외부 코드·SDK/API·의존성 추가는 없다. [계약](NATIVE-UI.md#절-에덴-우상-교환의-표시-행-연결-2026-12-10).

후속 부작용 점검에서 감사의 기대 행을 복원 결과가 아닌 원본 시트에서 추출하도록 보완했다. 기존 단일 보상 범위와 수량/가격을 비교하고 일부 교환식만 남기는 compact map도 대조한다. 이는 오프라인 자료 감사이며 실제 구매·마우스 입력 검사와 구분한다. [대표 확인/점검](VERIFICATION.md#2026-12-10-우상-수정-후-대표-확인과-부작용-점검).

2026-12-10 개발본: PF 창을 먼저 열지 않고 채팅 모집 링크에서 상세를 받도록 했다. `AgentLookingForGroup.OpenListing(ulong)` 요청 후 Agent `LastViewedListing`을 framework에서 안전 복사한다. Agent event와 OpenListing이 같은 KR request helper/InfoProxy를 쓰는지 검사해 상세 버퍼 변위를 도출한다. UI를 열지 않고 350ms hover 후 요청하며 동일 ID 2분·전체 2초 간격으로 제한한다. 인게임 상세 응답은 아직 확인 전이다. 참고한 FCS API/source는 [AgentLookingForGroup](https://ffxiv.wildwolf.dev/api/FFXIVClientStructs.FFXIV.Client.UI.Agent.AgentLookingForGroup.html) 및 [구조체 정의](https://github.com/aers/FFXIVClientStructs/blob/main/FFXIVClientStructs/FFXIV/Client/UI/Agent/AgentLookingForGroup.cs)이며 외부 코드 복사·SDK 변경·의존성 추가는 없다. [계약](NATIVE-UI.md#채팅-모집-링크-호버-판별과-상세-요청-2026-12-10)·[검증](VERIFICATION.md#2026-12-10-채팅-모집-링크-호버-시-게임-상세-요청).

2026-12-09 재개발본: 사용자 요청으로 채팅 미리보기를 새로 작성했다. `ChatLinkReader`는 기존 링크 사각형/ID와 게임이 판정한 마우스 충돌 대상을 SafeMemory로 복사하는 읽기 전용 판별기다. `NativeCode.ResolveChatTextLayout`은 KR 쓰기/판정/툴팁 앵커의 네 패턴과 변위를 교차 검사한다. `PartyFinderPreview`는 공개 모집 수신/Framework의 관리 값과 ImGui 표시만 사용한다. 실패 구현의 네이티브 이벤트 등록/해제·툴팁 호출·소스 포인터 파싱은 사용하지 않는다. 새 구현은 처음 꺼지도록 설정을 마이그레이션한다. 근거는 설치/고정 KR 참조 메타데이터와 로컬 실행 파일 분석이며 외부 코드/라이선스/의존성 추가는 없다. [새 계약](NATIVE-UI.md#채팅-모집-링크-읽기-전용-판별-2026-12-09-재구현)·[검증](VERIFICATION.md#2026-12-09-채팅-모집-미리보기-읽기-전용-재구현).

2026-12-09 복구본: 아래에 기록한 채팅 모집 미리보기는 호버 후 네이티브 접근 위반 보고로 중단했다. `PartyFinderPreview` 제품 소스/생성/구독/해제 경로를 제거하고 설정 로드시false 저장·토글 비활성화·한영 중단 안내를 적용했다. 실패 구현은 무시된 로컬 캐시에만 보관하며 검증된 코드로 재사용하지 않는다. 우상 계산 변경은 유지한다. [크래시/복구 기록](VERIFICATION.md#2026-12-09-채팅-파티-모집-미리보기-크래시와-복구본).

2026-12-09 개발본: `Core/Shops/ExchangeCatalog`의 단일 보상 페이지 제한을 제거하고 모든 묶음 보상/가격의 유일성을 확인한다. `NativeExchangeController`는 이를 하나의 교환으로 전달한다. `Plugin/Social/PartyFinderPreview`는 공개 모집 수신 서비스와 채팅 링크 addon 이벤트를 연결하며 설정/상태/한영 설명을 별도로 제공한다. 소스 근거는 기존 고정 KR 참조 DLL(공개 API 문서·메타데이터·SlotsAvailable 구현 대조)과 설치 게임 시트다. 새 외부 코드·라이선스·의존성 도입은 없으며 [네이티브 계약](NATIVE-UI.md#우상-묶음-교환과-채팅-모집-링크-2026-12-09-개발본)과 [검증/실기 대기](VERIFICATION.md#2026-12-09-우상-계산과-채팅-파티-모집-미리보기-개발본)를 구분한다.

0.2.0.1의 배포판별 MVID/SHA256 조합, 실제 UI 타입·함수 차이와 고정 컴파일 참조, Fisher 스크립트의 출처·가공 내역은 [네이티브 UI 계약](NATIVE-UI.md)에 기록했다. 빌드 도구는 고정 참조를`.cache`에만 복원하고 게임/런처를 변경하지 않는다. Core/게임 접근·UI 수명·저장 정책과 KamiToolKit 원본은 변경하지 않았다.

0.2.0.0 배포 구조 참고: 동일 사용자 저장소 DuckbillFisher, HEAD11a085b161d287f0e3ee2f4186e06fc3e8e5f880의 README, docs/development/DISTRIBUTION.md, scripts/prepare-release.ps1/package-files.ps1, UI/ChangelogWindow.cs를 읽었다. 설치 Changelog·영문 릴리스·내장 한영 안내와 고정 ZIP 확인→Release→설치 목록 게시 흐름을 참고했으며 해당 저장소는 변경하지 않았다. DuckbillTweak는 ImGui 대신 네이티브 업데이트 화면을 독립 작성하고, 로컬 JSON을 내장하여 런타임 HTTP 없이 최근10개를 표시한다. 공개 규격은2026-10-27 Dalamud 공식 metadata/custom-repositories 문서를 대조했다. 기존 KamiToolKit MIT 고지를 패키지에 포함하며 외부 의존성은 추가하지 않았다.

0.1.2.12 분류 근거: 설치된 KR Item28724는UICategory61/ItemSearchCategory60(둘 다 잡화),ItemAction0/AdditionalData0이며 전문화 기술 사용 시 소비된다는 설명을 가진다. 공개 시트의 일반 아이템 사용/제작 재료/교환 비용 링크로 표현되지 않는 용도이므로 Plugin 분류기에 검토된 기술 소모품 ID 예외 하나를 둔다. 한국어 이름/설명 문자열을 런타임 판단에 사용하거나 잡화 전체를 숨기지 않는다. 구형12659–12666은 시트의 실제 교환 비용 참조로 이미 ExchangeMaterial이다. Core 규칙/게임 메모리 읽기/외부 코드/종속성은 변경하지 않았다.

0.1.2.10은 위에 기록된 고정 VanillaPlus StickyShopCategories의 열기/종료 수명을 재참고했으나, 사용자 요청에 따라 그 기능의 저장 동작은 채택하지 않았다. 외부 구현을 복사하지 않았다. 상점 체크는 메모리에만 공유하고 Configuration v3에는 기능 on/off만 남긴다. 우주 화폐 행 매핑은 로컬 KR 실행 파일의 refresh/renderer/tooltip을 직접 대조한 별도 구현이다. 추가 필드/명령의 근거와 읽기 범위는 NATIVE-UI.md에 기록했다.

## 코드 구조

- 2026-11-15 음식 알리미: `Core/Food/FoodCheck`는 순수 콘텐츠 분류/음식 시간 모델, `Plugin/Food/FoodReminder`는 Framework의 500ms 상태 복사와 초읽기 알림, `NativeFoodReadyCheck`는 네이티브 준비 확인의 200ms 표시 갱신이다. `GameDataProbe <sqpack> food-data`는 실제 식사 Status/콘텐츠 분류와 같은 Core 분류의 지역별 개수를 출력한다. `uld ... details`는 컴포넌트 내부 노드도 출력한다. 외부 구현을 새로 참고하거나 복사하지 않았으며, 기존 고정 Dalamud/FFXIVClientStructs API 메타데이터와 로컬 KR ULD/시트만 조사했다. 코드/데이터 출처는 기존 빌드 참조와 설치 게임 자료이고, 새로운 의존성은 없다.
- 후속 준비 확인 미표시 조사에서 [FFXIVClientStructs AgentReadyCheck 선언](https://github.com/aers/FFXIVClientStructs/blob/80cb4a7b7e11a6702e2eb8839afd301a918c638e/FFXIVClientStructs/FFXIV/Client/UI/Agent/AgentReadyCheck.cs)을 참고했다. 고정 revision `80cb4a7b7e11a6702e2eb8839afd301a918c638e`, MIT([라이선스](https://github.com/aers/FFXIVClientStructs/blob/80cb4a7b7e11a6702e2eb8839afd301a918c638e/LICENSE)). 구조 선언 확인만 했으며 코드·시그니처·오프셋을 복사하거나 KR에 도입하지 않았다. 창 ID 조건 제거의 근거는 글로벌 선언이 아니라 실제 KR 실행 로그의 Addon134/AgentAddon0 관측이다.
- 초읽기 조사에서도 같은 고정 revision의 [AgentCountDownSettingDialog 선언](https://github.com/aers/FFXIVClientStructs/blob/80cb4a7b7e11a6702e2eb8839afd301a918c638e/FFXIVClientStructs/FFXIV/Client/UI/Agent/AgentCountDownSettingDialog.cs)(MIT)을 참고하고 설치된 KR 메타데이터의 동일 필드를 대조했다. 복사·의존성·시그니처 추가 없음. Debug `Food countdown`은 감지/콘텐츠 범위/부족 인원/출력 여부만 상태 변화 때 기록한다. `GameDataProbe <sqpack> food-data <지역ID>`는 지역 이름·콘텐츠·분류·음식 경고 종류를 실제 KR 시트와 Core 분류로 조회한다.

- `src/DuckbillTweak.Core`: 보유 상태, 품목 필터, 교환식 선택과 재화 합계, 전리품 관측 기록. 게임 의존성 없음.
- `src/DuckbillTweak.Plugin`: Dalamud 서비스 수명, 설정/명령, Framework에서 관리 값으로 복사하는 관측기와 네이티브 게임 화면.
- `tools/GameDataProbe`: 설치된 게임 데이터를 오프라인으로 읽는 도구. 전리품 로그 매크로와 재화 참조를 검사.
- `scripts/build.ps1`: 잠금 파일 복원/빌드 후 GameDataProbe resources로 실제 DLL의 내장 자료를 검사. 리소스 검사는 PE 메타데이터/바이트만 읽으며 게임 서비스나 플러그인 생성자를 실행하지 않음.
- `data`: 버전을 지정한 특수 화폐 ID 관계. 런타임 원격 요청 없음.

각 기능은 설정값에 따라 독립적으로 동작하며, Plugin.DisposeAsync가 Framework에서 네이티브 노드/이벤트/패치를 복원한 뒤 화면과 라이브러리 해제를 기다린다. 설정은 Dalamud 플러그인 설정에 저장한다. 채팅/입찰/보유량 관측은 파일로 저장하지 않는다.

상인 카탈로그/가격은 NPC 변경 시 읽는다. 인벤토리/수집품 상태는 상점/재화 화면이 열렸을 때500ms 간격, 파티 명단은1초 간격이다. 네이티브 상점 상태는 addon update에서300ms 간격으로 복사한다. ImGui Draw나 별도 채팅 오브젝트/좌표 관측기는 없다. [네이티브 계약](NATIVE-UI.md)에 구조와 제한을 기록한다.

미확인 비용을 합계에서 빠뜨려 완전한 합계처럼 표시하지 않는다. 해당 교환식을 선택하면 부분 합계 경고가 나온다. 현재 원본 상점에 표시된 판매는 구매 조건 충족 여부와 비용 계산을 분리하며, 조건 미확인도 예상 필요량에 포함하고 안내한다. 단가 할인이나 최저 비용 경로 최적화는 하지 않는다.

## 조사한 프로젝트

2026-10-26에 아래 고정 revision을 읽었다. 캐시의 참고 저장소는 Git에 포함하지 않는다. AGPL/GPL 프로젝트의 구현을 제품 소스로 복사하지 않았다. MIT KamiToolKit은 별도 의존성으로 도입했다.

| 참고 대상 | 고정 revision | 라이선스/참고 내용 |
|---|---|---|
| [VanillaPlus](https://github.com/MidoriKami/VanillaPlus/tree/17bddd82ca73e099f1a7af9b00c4ee13fa8a701c) | 17bddd82ca73e099f1a7af9b00c4ee13fa8a701c | AGPL-3.0. 기능별 설정·시작/종료와 상점/전리품 기능 구분 |
| [SimpleTweaksPlugin](https://github.com/Caraxi/SimpleTweaksPlugin/tree/c039932e40b0c752c09005cc4fdc362b6b786da4) | c039932e40b0c752c09005cc4fdc362b6b786da4 | AGPL-3.0. 개별 트윅·일반 전투 말풍선·TrackOutfits의 게임 캐시/세트 비트 의미 조사. 구현 복사/글로벌 패치·시그니처 도입 없음, KR 실행 파일 별도 분석 |
| [LootView](https://github.com/GitHixy/LootView/tree/11032cb108f433406ac0f8ed704f77b530024e19) | 11032cb108f433406ac0f8ed704f77b530024e19 | GPL-3.0. 공개 IChatGui.LogMessage 사용 가능성 조사. 구현은 로컬 KR 매크로 계약을 기준으로 작성 |
| [CriticalCommonLib](https://github.com/Critical-Impact/CriticalCommonLib/tree/34d364ea938e585b4f7eeab5b36e4261fdd817d0) | 34d364ea938e585b4f7eeab5b36e4261fdd817d0 | 상점 자료 위치 조사만 수행. 코드/의존성 미도입 |
| [AllaganLib](https://github.com/Critical-Impact/AllaganLib/tree/c34734f75e369777e7ac36dc57c09a8fc3e78fd4) | c34734f75e369777e7ac36dc57c09a8fc3e78fd4 | 조사 시 루트 라이선스 파일 없음. 코드 미도입. 특수 화폐와 아이템 사이 숫자 관계만 자료로 전사 후 로컬 시트에 대조 |
| [EXDSchema SpecialShop](https://github.com/xivdev/EXDSchema/blob/a1e24a0c72058353f30f23beb996792cdb926868/SpecialShop.yml) | a1e24a0c72058353f30f23beb996792cdb926868 | CostType3의 SpecialBucketId 의미 확인. 스키마/코드 미도입 |
| [KamiToolKit](https://github.com/MidoriKami/KamiToolKit/tree/1eaccb5c6d6fcc697f7e1b98b5528580f5edd201) | 1eaccb5c6d6fcc697f7e1b98b5528580f5edd201 | MIT. 게임 UI 컴포넌트/화면 생성용 source submodule. 원본 소스 수정 없음, 라이선스 출력 포함 |

동일 PC의 DuckbillFisher는 SDK/참조 선택, Core/Plugin 분리, 공개 인벤토리 API 사용과 한국 클라이언트 확인 범위 구분을 참고했다. 해당 저장소는 변경하지 않았다.

## 재화 계약

현재 KR SpecialShop의 비용별 CostType을 사용한다. 0은 일반 아이템,1은 HQ,2는 TomestonesItem.Tomestones→Item,3은 특수 화폐 매핑이다. 옛 shop-wide UseCurrencyType만으로 비용 종류를 정하지 않는다. CostType2 해석은 로컬 석판 교환식과 TomestonesItem의 관계를 대조한 결과이며 인게임 대표 확인은 남아 있다.

ID8223은 현재 한국 Item 시트에 이름이 없으므로 비용을 미확인으로 표시한다. 특수 화폐 표는 게임 버전 파일이 일치할 때만 적용하며 이름 없는 매핑을 제거한다. 열린 상점에서는 검증한 현재 목록의 실제 수량/비용을 사용한다. 퀘스트/업적은 공개 IUnlockState의 완료 상태로 확인하며 단순히 ID가 있다는 이유로 모두 제외하지 않는다.

수집품 등록은 공개 IUnlockState의 긍정 판정을 우선하고, 검사된 프로필에서 네이티브 IsItemActionUnlocked의1/2/3/4 상태를 구분한다. KR 코르나고 항아리의 Action50454는 공개 IsItemUnlockable 목록에 없음을 설치 DLL IL과 오프라인 Item 시트에서 대조했다. 보관된 외형도 보유로 보겠다는 사용자 요청에 따라 로드된 환상투영함/추억의 보관함을 읽되 재화 수량과 분리한다. 세부 가드와 미확인 처리는 [네이티브 계약](NATIVE-UI.md)에 기록한다.

`GameDataProbe <sqpack> items <이름>`, `npc <이름>`, `kornago-audit`는 로컬 시트의 품목/동작·NPC 연결·퀘스트 조건·소모품 분류를 읽는 오프라인 조사다. 게임 프로세스나 자동 테스트를 실행하지 않는다.

`GameDataProbe <sqpack> positional-actions`는 KR Action/ActionTransient 매크로 원문에서 측면·후방 공격 조건 스킬 후보를 뽑는다. `dump <직업 약칭|시작ID-끝ID>`는 툴팁 원문을 출력한다. `combo-actions`는 툴팁에 콤보 위력이 있는 스킬 후보를 뽑는다. `bonus-coverage`는 플러그인과 같은 Core 툴팁 해석기(BonusTooltip)로 측후·콤보 후보 전체를 직업·레벨별로 평가해 위력·상태별 바이트 또는 거부 사유를 보여 준다. `bonus-replay <로그 사본>`은 `/dbtw probe` 기록을 같은 해석기와 판정에 다시 넣어 측후·콤보 정답·불일치 수를 센다. `territory-uses`는 지역 용도 번호와 예시 지명을 보여 준다. `gfd-icons <png> <id,...>`는 게임 인라인 아이콘(gfdata.gfd + fonticon 텍스처)을 확대한 PNG로 뽑아 아이콘 선택을 눈으로 검토하게 한다. `emotes [이름|ID]`는 감정표현별 ActionTimeline(키·슬롯·반복 여부)과 EmoteMode를 보여 준다. 모두 오프라인 조사이며 게임 프로세스를 실행하지 않는다.

0.1.1.5 교환 필터는 IsHidden/LayoutRefreshPending만 사용했으나, 0.1.1.6의 KR 실행 코드 정적 점검에서 높이 계산/배치가 IsHidden을 참조하지 않음을 발견했다. 원본 항목의 Height/IsHidden/Disabled/렌더러 표시를 저장·조정·복원하고, 네이티브 높이·스크롤 재계산을 수행하도록 보완했다. AtkValues/ItemIndexMap/수량 컨트롤/구매 경로는 바꾸지 않는다. 근거 RVA와 함수 관계는 [네이티브 계약](NATIVE-UI.md)에 기록했다. `uld` 출력은 InclusionShop1024/ShopExchangeItem1025=TreeList, Shop1014=List를 대조한다. `ownership-audit`는 낡은 악보14273/14274의 완성 악보 연결과 뿔24337의 보관 분류를 확인한다. 뿔은 Cabinet 행이 없어 환상투영함에서 판정한다.

0.1.1.6 자체 점검에서 위 고정 revision의 VanillaPlus `Features/StickyShopCategories/StickyShopCategories.cs`와 `Utilities/Inventory.cs`, SimpleTweaks `Tweaks/Tooltips/TrackOutfits.cs`, LootView README의 Need/Greed 공개 시점을 재참고했다. 개념/수명/데이터 의미만 대조했고 구현을 복사하지 않았다. [FFCS TreeList 구조](https://github.com/aers/FFXIVClientStructs/blob/b72bc1f73e5f2b09ba460a9238fbf3b9a5bbeb3c/FFXIVClientStructs/FFXIV/Component/GUI/AtkComponentTreeList.cs)와 설치 DLL/로컬 실행 파일을 함께 사용했다. 새 서드파티 코드나 종속성은 도입하지 않았다.

보관함 현재 정보가 미로드이면 ItemFinderModule의 캐릭터 ID/캐시 상태를 확인해 게임 저장 정보를 읽는다. 자체 디스크 캐시를 만들거나 아이템 찾기 검색을 실행하지 않는다. 세트/Cabinet 비트는 설치 바인딩/XML과 KR 실행 파일의 읽기 함수에 대조했다.

## 전리품 계약

KR LogMessage1231은 lnum1=아이템, lstr2=입찰 종류, lnum3=숫자다. Dalamud 매개변수 인덱스는0부터 시작한다. 5183은 전리품 추가,5180은 선택 완료,1232/1233/5187/5188은 획득/분배다. 설치된 시트의 매크로가 필요한 참조를 포함하는지 확인한다.

다른 사람의 숫자는 입찰이 끝나 게임이 결과 로그를 보낸 이후 표시된다. 진행 중 다른 사람의 숫자를 미리 읽는 기능으로 설명하지 않는다. 참고한 LootView 고정 revision의 README Need/Greed rolls 설명도 결과 확정 후 공개를 명시한다. 로컬 실기에서도 선택5180 이후 숫자1231과 획득1232가 함께 수신됐다.

공개 로그에는 보상 슬롯 키가 없으므로 같은 raw item ID의 동시 드롭을 구분하지 않는다. SourceEntity의 이름과 HomeWorldId를 키로 사용하고 이름만 같은 플레이어를 합치지 않는다. 전리품에 없는 일반 획득 로그는 입찰 관측에 연결하지 않는다. 기능 활성화 이전이나 접속/지역 전환 이전의 기록은 복원하지 않는다.

0.1.1.7에서는 SimpleTweaks 고정 c039932e40b0c752c09005cc4fdc362b6b786da4의 `Tweaks/UiAdjustment/LootWindowDuplicateUniqueItemIndicator.cs`(Enhanced Loot Window), VanillaPlus 고정17bddd82ca73e099f1a7af9b00c4ee13fa8a701c의 `Features/StickyShopCategories/StickyShopCategories.cs`와 `Features/ArmourySearchBar/ArmourySearchBar.cs`를 참고했다. 등록과 물리적 보유 구분, 목록별 상태, 탭·갱신·해제 흐름을 검토했으며 AGPL 구현을 복사하지 않았다. 공개 API/설치된 KR 바인딩을 사용해 별도로 작성했고 새 네이티브 주소·후크는 추가하지 않았다.

0.1.1.8은 위 고정 KamiToolKit의 ComponentNode 생성/해제와 NativeListController의 원본 populator 수명을 참고했다. VanillaPlus StickyShopCategories와 AllaganLib ShopMonitorService의 addon 분류도 로컬 고정 소스에서 재확인했다. AGPL/라이선스 미명시 코드의 구현 복사나 새로운 의존성은 없다. 필터의 렌더러 풀/원본 인덱스 의미는 한국 실행 파일과 설치된 바인딩을 직접 대조하여 작성했다. 당시의 잘못된 중복 렌더러 가정과 교정한 계약은 NATIVE-UI.md에 기록했다.

0.1.1.9 참고 추가: [InventoryTools IPCService](https://github.com/Critical-Impact/InventoryTools/blob/70a9f410d9a8ab97bef6bcf795415ea2d7c75097/InventoryTools/IPC/IPCService.cs), revision70a9f410d9a8ab97bef6bcf795415ea2d7c75097, GPL-3.0. 공개 호출 계약과 보유 범위만 참고했으며 구현은 복사하지 않았다. 설치된InventoryTools1.15.0.13/동봉CriticalCommonLib의IL과도 대조했다. 런타임 종속성 추가/어셈블리 로딩/외부 플러그인 파일 읽기 없이 Dalamud 공개 IPC만 선택적으로 호출한다. 위 고정SimpleTweaks TrackOutfits도 게임 캐시와 현재 정보 구분을 재참고했다.

0.1.2.0은 위 고정LootView11032cb108f433406ac0f8ed704f77b530024e19의README, LootTrackingService.LogMessages.cs/Recording.cs/Rolls.cs/RollActions.cs에서공개결과와본인선택의시점·표현을참고했다. GPL 구현은복사하지않았으며입찰함수/자동UI숨김도도입하지않았다. 타인의Decided를결과미수신만으로Pass로바꾸는처리는이저장소의Unknown계약과맞지않아사용하지않는다. 실제읽기필드는설치된KR바인딩과로컬실행파일을별도로대조했고구현은독립적으로작성했다.

0.1.2.1은 설치된 KR Item/ItemUICategory/SpecialShop 데이터와 동일한 바인딩을 사용한다. 네이티브 읽기 필드·시그니처·버전 가드는 변경하지 않았다. 분류 정책은 Core의 관리 값 연산, 시트 연결은 Plugin의 ShopItemClassifier에 둔다. GameDataProbe는 같은 분류기 소스를 링크하여 복제 규칙의 불일치를 피한다. 새 외부 구현/의존성은 도입하지 않았다. 게임 자료의 전체 이름/설명/아이콘을 저장소로 추출하지 않는다.

0.1.2.2 분류 근거는 설치된 KR2026.10.06 Item/ItemAction/ItemUICategory/SpecialShop/Recipe/RacingChocoboItem 시트다. 추가 소모 동작851,852,2483,2634,2645,3800,5136,9994,17290,31315,32865,34493,36120,47023의 모든 해당 Item 설명을 오프라인 대조했다. 게임 이름 접미사 판정/외부 구현 복사/새 종속성/새 네이티브 메모리 접근은 없다. HousingFurniture/HousingYardObject/TreasureHuntRank 참조 타입과 실제 제작 재료를 이용한다. 소모 동작과 등록 동작이 다른 것을 확인했으며 알 수 없는 Action/추가 데이터는 기타로 보존한다. 감사 도구도 생산 분류기 소스를 그대로 링크한다.

0.1.2.3 추가 참고: [CriticalCommonLib InventoryItem.ToNumeric](https://github.com/Critical-Impact/CriticalCommonLib/blob/34d364ea938e585b4f7eeab5b36e4261fdd817d0/Models/InventoryItem.cs), [InventoryType](https://github.com/Critical-Impact/CriticalCommonLib/blob/34d364ea938e585b4f7eeab5b36e4261fdd817d0/Enums/InventoryType.cs), [CharacterMonitor](https://github.com/Critical-Impact/CriticalCommonLib/blob/34d364ea938e585b4f7eeab5b36e4261fdd817d0/Services/CharacterMonitor.cs), 고정34d364ea938e585b4f7eeab5b36e4261fdd817d0/GPL-3.0. 위 InventoryTools 고정70a9f410d9a8ab97bef6bcf795415ea2d7c75097의 IPCService도 재대조했다. 공개 반환 배열 형식/열거값/소유자 범위만 참조했고 구현을 복사하거나 DLL 의존성을 추가하지 않았다. 설치된1.15.0.13의 IL과 함께 확인했다. 보관 기록은 사용자 플러그인의 공개 IPC로만 읽으며 개인 설정 파일/데이터베이스/게임 메모리를 추가로 읽지 않는다. 기록 최신 시각과 전체 적재 여부는 반환되지 않아 완전한 실시간 재고로 취급하지 않는다.

0.1.2.8 참고: [FFCS CurrencyManager](https://github.com/aers/FFXIVClientStructs/blob/b72bc1f73e5f2b09ba460a9238fbf3b9a5bbeb3c/FFXIVClientStructs/FFXIV/Client/Game/CurrencyManager.cs), 위 고정b72bc1f73e5f2b09ba460a9238fbf3b9a5bbeb3c/MIT. ItemBucket의 예시와 공개 읽기 함수 의미를 참고했고 설치된 KR DLL/실행 코드와 별도로 대조했다. 구현 복사/새 native address/새 런타임 종속성은 없다. NativeCurrencyReader는 이미 존재하는 설치 바인딩을 기존 한국 프로필 가드 뒤에서 읽기 전용으로 호출한다. Core ExchangeCatalog는 SpecialShop에서 복사한 관리 값만 다루며 현재 페이지 전체를 연결한다. 게임/화폐 이름별 예외가 아니라 구조·ID·가격/수량을 기준으로 한다. 미래의 다른 addon/패킷/가격 인코딩을 추측 지원하거나 게임 업데이트 가드를 건너뛰지는 않는다.

2026-11-09 KamiToolKit `ColorPickerAddon` 대체: 고정 KamiToolKit의 색상 선택 창은 확인 버튼 글자를 Addon 시트 572번에서 가져온다. 글로벌에서는 "Confirm"이지만 KR 클라이언트에서는 "받은 의뢰 확인"이라, 사용자가 확인 방법을 알 수 없었다(0.2.1.0 사용자 보고). KamiToolKit 원본은 수정하지 않았다. 대신 `Native/NativeColorPickerAddon.cs`가 같은 `ColorPickerNode`(색상 링·사각형·알파·HEX 입력)에 한국어 확인/기본값/취소 버튼을 붙인 창을 제공한다. 확인 없이 닫히면 취소로 처리하며, 원본 창의 재사용 시 취소 신호 누락 문제도 함께 피한다. 0.2.1.0의 "변경이 안 됨" 보고의 실제 원인은 닫힌 창에 `NativeAddon.Title`을 설정할 때 WindowNode 컴포넌트가 이미 해제되어 NullReferenceException이 난 것이었다(dalamud.log, 첫 열기 이후 매번). 제목은 창 설정 시점(`OnSetup`)에만 적용한다.

## 기능별 동작 상태 안내 (2026-11-16)

Plugin.UpdateFeatureStatuses가 Framework에서 기능 설정·로그인/지역 상태와 각 서비스의 기존 관리 상태를 FeatureState/FeatureStatus로 복사한다. SettingsWindow는 불변 FeatureStatuses 표본만 읽고 한영 TextKey로 표시한다. 표본이2초 이상 오래됐으면 확인 대기로 표시한다. 종료 시 구독을 해제하고 캐릭터/지역 조건을 매번 다시 평가한다.

음식은 초기화 실패/관찰 실패/준비 확인 표시 실패/표본 대기를 구분한다. 측후는 기존 계약 유효성·제외 지역·현재 직업/레벨의 활성 여부를 표시한다. PvP 말풍선은 적용된 패치와 기존 실패 플래그를 사용하며, 재화 교환 계약 실패는 다른 상점 도구와 구분한다. 입찰·상점의 사용 준비됨은 개별 상점/전리품의 성공을 보장하는 표시가 아니다. 소셜은 명시적으로 선택한 따라하기의 박자 대기 중 상태를 보여준다.

실행 계약을 재검사하거나 게임 동작을 추가하지 않는다. 실패 진단은 기존 코드 또는 주소 해석/자료 누락 코드만 호버로 표시하고 예외 전문·플레이어 정보는 노출하지 않는다. UI는 상태 코드로 판단하며 번역 문구로 상태를 판정하지 않는다.

상태 점은 글꼴 기호 대신 현재 글자 크기에 비례하는 원으로 그린다. 준비/정상 대기/관찰/실행은 초록, 접속·이동/관찰 표본 대기·지원 범위 밖·부분 지원/미확인은 노랑, 실패는 빨강, 꺼짐은 회색이다. 스모크·펄 각각의 대비를 고려한 색을 쓰며 기존 한영 상태 문구를 유지한다. 진단 코드는 점이나 문구에 마우스를 올려 확인한다.

PvP지역 밖과 우클릭 따라하기 선택 전은 정상적인 사용 준비 상태로 초록을 표시한다. 조건 진입 전이라는 이유만으로 경고색을 표시하지 않으며, 한영 상태 문구도 사용 준비됨으로 안내한다.

## 2026-12-10 모집 미리보기 아이콘과 구성 카드

`Plugin/Social/PartyFinderRoster`는 관리 값으로 복사한 직업·64비트 허용 조건·참여 여부를 해석한다. 공개 목록의8칸과 상세 응답의48칸을 구별하고, 상세 참여자 ID는 Framework에서 참여 여부로만 변환한다. 인원 수·직업 유무·참여 여부가 맞을 때만 빈자리를 판정한다. 8칸을 넘는 그룹은 전체 인원=파티 수×8인 형태만 A~F로 나누며 다른 형태는 확인된 직업 일부만 표시한다. 공개 `PartyFinderSlot`의 indexer가 `conv.u4`로 높은 비트를 누락하는 것을 고정 DLL의 IL에서 확인했으므로 공개 `Accepting`은 확인된 허용 직업의 부분집합으로 표시한다. private 필드 접근이나 별도 패킷 훅을 추가하지 않았다.

`PartyFinderPreviewUi`는 Framework에서 만든 카드의 문자열/아이콘 번호/구성만 그린다. 콘텐츠 아이콘은 `ContentFinderCondition` 또는 `ContentRoulette`의 `ContentType.Icon`, 직업은 기존 `62000 + ClassJob.RowId`, 역할은 원본62581/62582/62583을 사용한다. 직업 비트→시트 행은 공개 `JobFlagsExtensions.ClassJob`으로 연결하며 알 수 없는 비트/직업을 임의 역할로 바꾸지 않는다. 복수 허용 역할은 함께 표시한다. 카드에 목적/참여 조건 배지·인원·모집자·요구 아이템 레벨·설명을 배치하고 공통 스모크/펄 테마를 따른다. Draw에서는 시트/게임 span/파일을 읽지 않으며 공개 TextureProvider의 공유 텍스처만 사용한다. 기존 조회·가림·해제·전환 수명과 기본 꺼짐 설정은 유지한다.

근거는 `build/dalamud-reference.json`의 고정 KR 참조 revision `a96111f929280b45c84eb7fdf689830177627779`(Dalamud15.0.3.7/FCS7.57.0.9386), 로컬 KR 실행 파일의 기존 상세 렌더 코드, 설치 게임의 시트/텍스처다. 고정/보관 KR15.0.3.9/현재 설치 FCS에서 상세 배열의 형태도 대조했다. 새 외부 코드 참고·복사, SDK/API/의존성/submodule 변경은 없다. `GameDataProbe party-preview-data`에 역할/콘텐츠 아이콘과 직업 역할 자료 검사를 추가했다. [빌드/오프라인 검사와 실기 대기](VERIFICATION.md#2026-12-10-모집-미리보기-아이콘과-구성-카드).

후속 사용자 화면 피드백으로 전체 폭을32→23, 직업/역할 아이콘을1.7→1.15, 슬롯 높이를3.35→1.65글꼴 높이 단위로 줄였다. 슬롯은 아이콘 개수만큼만 폭을 쓰고 여러 역할이 한 줄의 폭을 넘을 때 함께 축소한다. 참여 여부는 직업/역할과 별도로 참여한 칸의 금색 두꺼운 테두리와 빈 칸의 옅은 테두리로 표시한다. 모집/약칭 라벨과 정상 상태 안내는 제거했으며 `Uncertain` 값으로만 물음표 배지를 결정한다. Unknown을 빈자리로 바꾸거나 번역 문자열로 상태를 판별하지 않는다. 모집자/최소 IL은 한 줄, 배지/여백도 줄였다. 데이터 조회/구성 판정은 바꾸지 않았다. [축소본 확인](VERIFICATION.md#2026-12-10-모집-카드-축소와-참여-테두리).

추가 UX 수정은 고정23폭 대신 제목/인원·구성·설명·보조 정보의 실제 글자 폭을 측정해 보통12~18글꼴 높이 단위로 맞춘다. 여러 역할을 허용하는 슬롯이 많으면 역할 아이콘의0.8배 크기를 확보할 폭까지 넓힌다. 아이콘1.0/슬롯1.4로 축소하고, 제목/인원→구성→설명→보조 정보 순으로 배치했다. 모집자/최소 IL은0.9배 크기의 하단 정보로 이동하고, 실제 수신한 최소 IL0(요구 없음)은 생략한다. 조건은 상자 대신 구분점으로 묶고 A~F는 슬롯 옆에 배치해 세로 공간을 줄였다. 본문 글자 크기·참여 테두리·Unknown 표시는 유지한다. 새 외부 코드/자료·의존성은 없다. [내용 폭과 정보 우선순위 검증](VERIFICATION.md#2026-12-10-모집-미리보기의-내용-폭과-정보-우선순위).

직업 칸 배경 요청은 Framework에서 확인한 `ClassJob.Role`을 슬롯 표시 값에 함께 복사하여 적용한다. 탱커(1)는 파랑·힐러(4)는 초록·딜러(2/3)는 빨강 바탕이며 금색 참여 테두리는 별도로 유지한다. 첫 구현은 참여한 칸에만 묶였으나 후속 화면 피드백으로 직업이 지정된 빈칸과 확인된 허용 직업들이 같은 역할에 속하는 칸에도 적용했다. 배경색은 알려진 아이콘의 역할을 나타내며 모집 조건 전체를 알아냈다는 의미는 아니다. 부분 정보의 물음표/안내는 유지하고, 역할이 섞이거나 직업 미확인이면 중립색을 쓴다. 어두운 첫 색감은 더 선명한 색/0.94 불투명도로 수정했다. 추가 게임 접근·자료·의존성·설정은 없다. [누락 원인과 수정](VERIFICATION.md#2026-12-10-직업-지정-빈칸의-배경색-누락-수정).

## 2026-12-10 모집 미리보기 줄바꿈 규칙

사용자가 상태 안내의 `조회할 수 / 없습니다` 끊김을 지적하고 아래 규칙을 승인했다.

1. 상세 카드와 상태 안내의 폭을 분리한다. 상세는 슬롯 열+작은 읽기 여유를 기준으로 하며, 상태는 해당 언어의 모든 고정 안내 줄을 읽을 공통 폭을 쓴다.
2. 상태 안내는 의미 단위의1~2줄로 직접 작성한다. 조회 불가는 `모집 정보를 확인할 수 없습니다.` / `잠시 후 다시 확인해 주세요.`다. 조회 실패로 모집 종료를 확정하지 않는다.
3. 어절/공백·구분기호 경계를 우선하고 `할 수 없습니다`, `확인해 주세요`, `아이템 레벨` 등의 묶음을 보호한다. 모집글의 실제 개행과 단어/기호는 원본 값에 보존하며 표시용 개행만 만든다.
4. 마지막 줄에 짧은 끝말만 남으면 앞 어절과 함께 재배치한다. 작성자가 직접 넣은 개행은 합치지 않고, 앞 어절까지 주어진 폭에 들어갈 때만 옮긴다.
5. 인원은 오른쪽 한 줄, `이름@서버`/최소 IL은 각각 한 묶음으로 유지한다. 보조 정보 둘을 한 줄에 둘 수 없으면 이름/최소 IL 사이에서 나눈다.
6. 보호된 묶음/단일 토큰을 담을 최소 폭까지 화면 안에서만 확장한다. 화면보다 긴 토큰만 Unicode text element 단위로 나누어 surrogate/결합 문자를 자르지 않는다. 준비한 문자열을 ImGui가 다시 자동 줄바꿈하지 않게 한다.

`Core/Text/ReadableTextWrap`는 문자열/측정 delegate만 받는 순수 해석기다. UI는 현재 글꼴의 실제 폭을 전달하고, `PartyFinderPreviewMessages`가 한영 고정 상태 문구를 모은다. `PartyFinderCardKind`로 상태/상세를 구별하며 번역 문자열을 상태 코드로 해석하지 않는다. 표시용 캐시는 현재 카드/글꼴/폭에만 묶고, 전환/해제 때 세대를 바꿔 루트 참조를 버린다. Draw만 캐시 내용을 수정하며 Framework는 ImGui를 호출하지 않는다. 늦은 이전 세대가 캐시를 재등록하지 못하게 검사한다. Core는 Dalamud/Lumina/ImGui/게임에 의존하지 않으며 새 외부 코드/자료·패키지·SDK/API 변경은 없다. [검증/실기 대기](VERIFICATION.md#2026-12-10-승인한-줄바꿈-규칙-적용).
