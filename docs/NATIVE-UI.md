# 네이티브 UI 계약

## 업적 통합 검색 (2026-12-30 개발본)

- `AchievementLayout`은 설치된 KR `ui/uld/Achievement.uld`의970×660 루트, 직계 내용 루트6/21/46,21아래39번624×454 TreeList(1037),121번 Window(1039)를 확인한다. 실행 중에도 노드 타입·부모·크기·AgentAchievement.AddonId와 공개 FindAgentInterface의 소유권이 모두 맞아야 붙인다. 설치 ClientStructs가 해석한 OpenById 함수 포인터가 없거나 계약이 다르면 업적 검색만 중단한다. 새 고정 RVA/메모리 오프셋이나 전역 DLL/게임 해시 가드는 없다.
- 기존 창 안쪽 상단(748,62)의128×26 ‘업적 검색’ 버튼이 같은 창 안의(80,94)810×508 패널을 연다. 패널에는594×28 입력·폭100의 지우기/돌아가기(간격8)·결과 수와(0,66)810×430의4행 가상 목록을 둔다. 결과 카드는98px 높이/사이8px,48px 아이콘 틀/40px 그림·14px 이름과 점수·12px 상태/조건/보상/분류다. 텍스트는 좌우 열로 정렬하며 긴 원문은 원래 상세로 이동해 확인한다. 중복 툴팁과 초기 하단 띠는 제거했다. 닫힌 검색 패널 전체를 창에서 분리해 자식 충돌이 기본 화면을 가리지 않게 한다.
- 입력은 실제 CollisionNode MouseDown→PostUpdate의 SetFocus로 자기 노드만 지정하고 설치 ClientStructs의 SetMaxByte512/SetMaxChar128/SetMaxLine1을 사용한다. 이 함수의 해석도 기능별 가용 조건에 포함한다. 입력 콜백과 편집 버퍼 읽기를 함께 사용하며 입력 노드에 별도 호버 이벤트/긴 툴팁을 덧붙이지 않는다. 도움말은 빈 검색 화면의 짧은 안내다. 버튼은 자기 충돌 노드의 왼쪽 MouseUp도 받는다. Debug 진단은 입력 원문 대신 글자 수·포커스·충돌 포함 여부·결과 수만 상태 변화 때 기록한다.
- 원본 행1016의 글자8/테두리21을 ULD에서 읽고 PartList/Part/Asset을 따라가 원본 텍스처 경로·영역·9분할 여백을 복사한다. 실제 KR은 Achievement3.tex의412,186/36×72·좌우14/위아래20이다. 글자54의 기본값은 금색8E6A0CFF이므로 최종 본문색으로 사용하지 않고 양피지용 갈색 팔레트를 적용한다. 경로/part/여백을 코드에 고정하지 않으며 파일/시트는 Draw에서 읽지 않는다. 자산은 테마 치환 없이 로드한다.
- 점수 문장/전용 숫자 폰트는 사용자 깨짐 보고 후 제거했다. 원본 시트의0~40 점수를 ‘업적 점수 N’으로 표시한다. 아이콘 틀은1016/이미지6의 Achievement.tex/120,48/48×48이며 ULD의 Wrap/Flip을 복사하고 AutoFit은 켜지 않는다. GameDataProbe는 이미지 존재/경계도 확인한다. 일반 목록의 회색 호버/선택 배경을 숨기고 자신의 카드 프레임에 약한 강조만 적용한다.
- 달성 정보는 공개 IUnlockState.IsAchievementListLoaded가true인 현재 세션에서만 IsAchievementComplete로 읽고 Framework에서 결과별bool?로 복사한다. 미수신/읽기 실패는null이며 미달성false로 바꾸지 않는다. 검색 중500ms 간격으로 갱신하고 상태 변경에 스크롤은 유지한다. 직접 서버 완료 목록/진행도 요청이나 저장 파일/게임 업적 상태 변경은 없다. 닫기/해제/캐릭터·지역 전환/종료는 상태 사전도 비운다.
- 미달성 음영은 관리 표본의 Completed가false인 경우에만 카드 multiply(.92,.92,.90)·아이콘 alpha.80·틀 multiply.88로 적용한다. true/null은 배경/아이콘을 원래 농도로 되돌린다. 글씨와 클릭은 유지하고 Unknown에는 미달성 음영을 쓰지 않는다.
- 검색 화면에서는 내용 루트6/21/46의 가시성과 소유한 하위 컴포넌트의 HasCollision/RespondToMouse를 보관해 잠시 해제한다. 매 PreUpdate/PreRefresh에서 원래 상태를 복원해 게임이 정상적으로 페이지/행을 갱신하고, PostUpdate에서 현재 원본을 다시 확인해 보류한다. 저장 주소는 현재 살아 있는 원본 트리에서 다시 찾은 경우만 복원한다. 충돌 목록은 원본 복원/교체 뒤와 PostDraw에 갱신한다. ‘지우기’는 검색 화면을 유지하며 입력을 비우고, 돌아가기/창 닫기/해제/전환/종료는 원본 표시·입력을 복원한다. 공개 PreReceiveEvent 관찰에서 원래 탭 그룹2의 이벤트일 때 자기 검색만 먼저 닫고, 원래 탭의 게임 콜백을 그대로 처리한다. 이벤트 데이터나 원래 노드 이벤트 등록은 바꾸지 않는다.
- 결과 클릭 콜백은 관리 업적 ID만 예약한다. 다음 갱신에서 결과의 원본 ID·현재 세션·창/Agent·시트 원본 행을 재검사하고 검색을 비운 뒤 설치 ClientStructs의 `AgentAchievement.OpenById`를 호출한다. 필터 순번을 게임에 전달하지 않는다. 직접 선택한 원래 업적 상세의 게임 동작은 따르되 별도 진행도 요청이나 달성 상태 변경은 하지 않는다.
- 전체 KR 자료를 검색하므로 숨겨진 업적도 포함될 수 있음을 빈 검색 화면에 안내한다. 남녀 칭호를 모두 색인하고 같은 표기는 한 번만 표시한다. 달성 여부·보유 여부·진행 수치 필터는 제공하지 않으며 읽지 않은 상태를 미달성으로 바꾸지 않는다. 검색어/결과는 메모리에만 있고 기능 해제 시 색인도 비운다. [확인 범위](VERIFICATION.md#2026-12-30-업적-통합-검색-개발본).

## 채팅 아이템 보유 수량 (2026-12-30 개발본)

스크롤 보존 계약: 비최하단 패널의 재읽기 요청 전에 LogViewer→ChatLogPanel, ScrollBarComponent→OwnerNode, ScrollBarNode→Component가 각각 같은 원본을 가리키며 현재/대기 위치가0..최대 범위인지 확인한다. 읽던 First/LastLineVisible과 현재/대기 스크롤을 복사하고 `PostRequestedUpdate`에서 같은 주소/AddonId·텍스트/스크롤바·텍스트 폭/표시 줄 수를 다시 확인한 뒤 명명된 뷰 필드와 설치 ClientStructs의 `SetScrollPosition`으로 복원한다. 새 고정 오프셋/패턴은 없다. 고정7.57.0.9386과 설치7.58.1.9875의 LogViewer/AtkComponentScrollBar 전체 크기·필드 배치 및 SetScrollPosition 서명/MemberFunction 바인딩은 일치한다. 로컬 KR 함수의 현재/대기 스크롤 쓰기와 썸/내용 갱신 경로도 오프라인으로 대조했다.20:26:22 두 탭의 복원 콜백을 관측했으나 실제 글/스크롤의 화면 유지는 별도 재확인 대기다.

`NativeChatDisplay`는 새 명령 패턴/고정 오프셋을 도입하지 않고 기존 KR `ChatLogRefresh` 계약을 재사용한다. 포맷 함수·탭 갱신 소비 루프·시각 설정 생산자의 패턴이 각각 .text에서 정확히 한 곳이어야 하며 필드 변위·재구축/갱신 호출 대상의 원본 형태·탭 stride 교차 검사를 통과해야 한다. 설치 `RaptureLogModule.FormatLogMessage` 주소와 실제 로컬 구조체의 탭 필드 변위/개수/stride도 맞아야 한다. 실패는 채팅 보유 표시만 중단한다.

원본 메시지를 최대16KiB로 안전하게 복사하고 아이템 링크 종료 뒤에만 임시 표시를 추가한다. 네이티브 포맷의 원본 호출은 한 번이며 임시 문자열은 호출 뒤 해제한다. 원문 로그·클릭 대상·시간·작성자·채팅 수신/전송은 변경하지 않는다. 갱신은 명명된 ChatLog 준비 상태·RaptureLogModule/UIModule 소유 관계·각 패널의 LogViewer 소유 관계를 확인한 뒤 ClientStructs의 탭 재읽기 bool만 설정한다. 텍스트 선택/우클릭 메뉴 사용 중인 패널은 갱신을 미룬다. 종료 시 훅·Framework 이벤트를 해제하고 원문 재읽기를 요청한다.

2026-12-30 실제 KR 실행 파일에 기존 `GameDataProbe native-contract`를 다시 실행해 `ChatLogRefresh Available=True`(reload33E8/tabs530/stride928, 각 패턴 유일·교차 검사 일치)를 확인했다. 이 수치는 진단 결과이며 코드에 고정하지 않는다. 설치 ClientStructs7.58.1.9875의 포맷 서명/탭 필드도 고정 참조의 사용 부분과 대조했다. 화면의 실제 수량·키 해제·분리 탭·모집 목적지와 병행은 아직 확인하지 않았다.

## 휠 줌과 임무 지역 메뉴 (2026-12-14 개발본)

자유부대 호스트 연결 후속: 실제 FreeCompanyMember는 ParentId=0/HostId=본창 ID이고 AgentFreeCompany는 본창을 소유한다. 공개 FindAgentInterface는 HostId를 따르지 않으므로 이 창만 본창의 이름·준비/가시·실제 HostId와 Agent.AddonId/공개 해석·InfoModule과 Agent의 구성원 프록시 일치를 함께 검사해 허용한다. 이 검사는 실행 중 읽은 ID와 설치 구조체를 사용하며 고정 창 ID/오프셋을 두지 않는다.21:16:28 진단의 연결을 확인했고 수정 후 자유부대창 실제 호버 표시도 사용자가 확인했다.

렌더러 개수 후속: 런타임 AtkUldManager.NodeListCount는 ULD의 컴포넌트 루트(ParentId=0)를 제외한다. 실제 Social37/38·LinkShell36/37·CWLS9/10을 관측했으므로 계약은 ULD의 유일한 Type1 루트와 자식 개수를 나누어 검사한다. 단순히 최소 개수를 임의로 낮추거나 원본 검사를 제거하지 않았다. 행/셀의 타입·부모·가시/소유권·이름 연결 조건도 유지한다.

구성원 목록 확대 후속: SocialLocationLayouts의11개 ULD 원본/헤더 계약을 Plugin·GameDataProbe에서 공유한다. 위치 열은 SocialList20/21(기존23/24 자유부대 열에서 정정), LinkShell22/23, FreeCompanyMember19/20, PartyMemberList26/27이다. 위치 없는 서버 초월 링크셸/콘텐츠/서클 등은 검증한 이름 칸만 가리킨다. 리스트/트리 리스트는 설치 ClientStructs의 원래 노드·렌더러를 읽고 수정하지 않는다. 실제 소유 Agent가 해당 Source와 일치해야 하며, 프록시는 CommonList 상속이 확인된 ID만 캐스팅한다. 지역 정보가 없는 서클/차단은 확인 불가를 표시한다. 초보자 채널의 별도 ULD는 설치 자료에 없어 공통 렌더러가 일치할 때만 허용한다. 일반 링크셸의 미표시가 보고되어 현재 행/셀 경계를 진단 중이다.

최신 호버 전환: 임무 지역의 컨텍스트 메뉴 추가는 제거했다. SocialList.uld의 root14/list1013, row1015의 이름8/9/10과 지역23/충돌24/부모22를 설치 원본과 확인한다. 실행 중에도 같은 Text/부모·가시/현재 렌더러 형태, FriendList/Search Agent 소유권과 최상위 충돌을 확인한 뒤 지역 칸의 원래 화면 경계만 사용한다. FriendList는 설치 ClientStructs의 FriendList 포인터, 검색 SocialList는 ULD로 확인한14번 리스트를 읽는다. UI 노드 번호는 ULD/UI 형태 계약이며 실행 파일 오프셋이 아니다. 읽기/형태/이름 연결 실패에는 표시하지 않으며 게임 노드/이벤트를 추가·수정하지 않는다.

메뉴 표현 후속: 단일 결과/일반 지역/미확인은 부모 메뉴의 비활성 정보 행으로 바로 표시하며, 복수 후보만 하위 메뉴 화살표를 사용한다. 복수 후보 페이지는20개 항목에 제목/근거/이전·다음 버튼을 더해 네이티브 한도를 넘지 않는다. 페이지 이동도 현재 기능/캐릭터/지역/세대를 확인하고 기존 관리 결과만 사용한다.

휠 줌은 설치 ClientStructs CameraManager의 활성 일반 Camera와 이름 있는 CameraVirtualTable.GetZoomModeToggleSpeedMultiplier를 사용한다. KR 계산기의 휠 분기에서 이 가상 함수를 호출하는 것을 설치 실행 파일에서 확인했다. GetZoomSpeed는 키보드/아날로그용이므로 변경하지 않는다. 새 시그니처/바이트 패치/고정 RVA/거리 필드 쓰기는 없으며, 반환값만5~100%로 조절한다. Framework의 일반 카메라/소유권·제어 모드·거리 범위·포커스/실제 휠·연출/그룹 포즈 제외를 검사하고 조건이 맞지 않으면 원본 값을 반환한다. 훅은 기능이 켜진 일반 카메라에서만 활성화한다. 실패는 카메라 기능만 중단하며 해제 시 이벤트/훅을 정리한다.

임무 지역은 공개 컨텍스트 메뉴 서비스의 TargetCharacter가 지정한 CharacterData만 SafeMemory 바이트 복사로 읽는다. 목록/대상 ID·서버 대조와 Framework 스레드·현재 세션을 확인하고 수신된 Location/State만 해석한다. 서버 패킷·추가 요청·목록 폴링·게임 UI 데이터 쓰기는 없다. 네이티브 하위 메뉴는 공개 API의 비활성 안내 행으로 표시하며 포인터/게임 span을 콜백에 남기지 않는다. 원래 메뉴와 조회 동작은 유지한다.

## 모집 목적지의 채팅 표시 갱신 (2026-12-13)

가시성/색 후속: 현재 렌더링된 ChatText의 모집 LinkData 중, 설치 ClientStructs `AtkResNode.GetBounds`의 패널 경계와 교차하는 ID/탭만 자동 후보로 복사한다. 이름 있는 노드/구조·기존 KR 링크/스크롤 배치 계약과 체인 검사를 사용하며 별도 고정 오프셋을 만들지 않는다. 가시성 읽기는 마우스 충돌/포커스와 독립적이고 호버 판정은 원래 충돌 조건을 유지한다. 선택/메뉴 중에는 조회 결과의 재읽기만 보류한다. 목적지 앞뒤의 UIForeground3/원래 키 복원은 임시 표시 복사본 안에서만 수행하며 게임 테마 색상표를 따른다.

지연 보완: 하단이 아니라는 이유로 결과를 기다리게 하던 조건과500ms 재읽기 간격을 제거했다. 스크롤은 원래 게임 처리를 따르며 선택/메뉴 보류와 준비/소유권 검사는 유지한다. `ChatLinkReader`가 읽은 모집 ID별 패널 마스크와 불변 매크로 뷰로 읽은 포맷 대상 ID별 탭을 합쳐 변경된 이름이 속한 탭만 다시 읽는다. 기존 줄이라도 호버에서 패널을 알 수 있고, 위치가 확인되지 않은 경우에는4탭을 다시 읽는다. 이는 고정 오프셋/추가 쓰기나 새 네이티브 함수를 도입하지 않는다. 위치 유지는 별도 실기 확인 대상이다.

기존 줄 누락 후속: 포맷 훅 활성 뒤 한 번이라도 지나간 탭만 추적해서는, 그 전에 출력된 줄이 갱신되지 않는다. 이름 변경/제거 시4개 네이티브 탭 모두에 재읽기를 예약하고, 기존 준비 상태·소유권·스크롤/선택 보류 조건을 각각 적용한다. 기존 링크의 ID는 호버에서도 표시 목록에 등록하되 그 자체로 자동 배경 요청을 만들지 않는다.

LogViewer의 bool은 KR 명령이 사용하는1바이트 값이다. `SafeMemory.Read<T>`의 Marshal 경로는 이 값을4바이트 BOOL로 바꿔 복사하므로 주변 값까지 true로 해석할 수 있다. 목적지 기능의 LogViewer/AtkUnitBase/Utf8String 복사는 `ReadBytes(sizeof(T))`+`MemoryMarshal.Read<T>`를 사용한다. 실행 중 모든 탭의 선택/메뉴가 잘못 True이던 상태가 이 수정 뒤False로 바뀐 것을 확인했으며, 이를 이유로 보류 조건을 우회하지 않았다.

`NativeCode.ResolveChatLogRefresh`는 KR 표시 포맷 함수 입구, 탭 재읽기 루프, 시간 표시 설정의 reload 생산자 패턴을 각각 `.text`의 유일한 위치에서 찾는다. 검색 후 원본 바이트 재일치, 시간 설정 read/write 변위 일치, 같은 setter와 루프의 reload 변위 일치, 두 호출 대상의 서로 다른 x64 입구 형태를 확인한다. 결과는 `ChatLogRefreshLayout`으로 전달하며 포맷 함수 주소가 설치 ClientStructs의 `FormatLogMessage`와 같은지, 로컬 실제 구조체의 `ChatTabs`/`ChatTabIsPendingReload` 위치와 탭 크기가 일치하는지도 검사한다. 실패하면 목적지 표시만 사용할 수 없다.

KR2026.11.25 진단 값은 reload33E8/tabs530/stride928이다. 원래 reload 루프는 탭의 기존 표시/줄 수 자료를 다시 구성하고 이후 포맷 함수로 원문 로그를 읽는다. 이 값과 함수 RVA는 실행 중 상수로 쓰지 않는다. 재로드 후 훅 입구 바이트 때문에 실패하지 않도록 공개 ISigScanner의 원본 `.text` 사본으로 계약을 검사하며 실제 훅은 공개 InteropProvider를 쓴다.

`PartyFinderDestination`은 Framework 스레드·현재 RaptureLogModule 소유권·탭0~3·길이/종결이 맞는 문자열을 확인한다. 모집 링크 종료 payload 뒤에만 목적지 TextPayload를 붙여 임시 Utf8String을 만들고 원본 포맷 함수에 빌려 준 뒤 해제한다. 로그 저장 벡터/원문/이벤트/링크 클릭 데이터는 쓰지 않는다. 게임 포맷 함수가 새 표시 문자열의 줄 수와 충돌 영역을 만들도록 하며, 결과를 관리 값에 반영한 Framework 갱신에서 관련 탭의 이름 있는 reload 플래그만 설정한다. 설정 전 ChatLog/Panel의 준비 상태와 LogViewer 소유권을 확인한다. 선택/메뉴 사용 중이면 보류하고, 종료 시에는 훅 없이 원문을 다시 읽도록 요청한다.

요청은 기존 PartyFinderQuery의 네이티브 계약·귀속·간격을 공유한다. 새 이름은 수신 직후 자동 조회/기존 수신 캐시/호버 조회로 얻으며 제목 추측이나 시트 전체 탐색은 하지 않는다. 원래 채팅 수신을 막거나 채팅을 새로 출력하지 않는다. 이 구조의 오프라인 검사 성공과 실제 화면 갱신·링크/스크롤 확인은 별개다.

## 열린 모집 창의 조회와 일반 상세 관찰 (2026-12-10)

사용자가 파티 찾기/상세 창이 열렸을 때 조회 대기가 남는다고 보고했다. 기존 `IsAgentActive`만으로 요청을 거부하던 조건을 제거하고, 관찰된 일반 요청이 없고 KR에서 검증한4종 intent가 모두 꺼진 열린 창의 대기 상태에서만 기존 데이터 요청 함수를 사용한다. 열린 창의 완료된 refresh마다2초를 더 기다리지는 않으며, 닫힌 창은 기존 settling2초를 유지한다. 전역2초/같은 ID10초·미해결 ID 재요청 금지·오류 귀속·원본 전달 조건은 유지한다. OpenListing/Agent 초기화/게임 UI 필드 쓰기는 추가하지 않았다. 창 열림 여부는 송신 진단에만 별도로 기록한다.

일반 상세 응답도 원래 게임에 전달하면서 관리 스냅샷으로 재사용한다. Core 라우터에서 요청 당시의 관찰 동의와 세대를 저장하고, 일치하는 양수ID 일반 응답이 같은 세대일 때만 `ObserveNative`를 준다. 전환/해제/종료의 Retire는 세대를 바꾸며 원래 응답 전달은 유지한다. 표시 자격이 없거나 훅 활성 전에 발생한 요청을 추정해 관찰하지 않는다. 성공 응답만 최대64건 복사하며 실제 파싱/시트 연결은 Framework에서 한다. 원본 호출/자체 응답 소비의 분기는 바꾸지 않았다.

UI는 요청 결과를 송신/해당 ID 응답 대기/일반 조회 사용 중/쿨다운/조회 불가로 구분한다. 자체 요청의2초 제한은 기존 Core 타임아웃을 따르고, 다른 ID의 대기나 송신하지 못한 상태를 로딩으로 표시하지 않는다. 기존 익명 동시 오류/훅 없는 재로드 공백의 제한을 해결했다는 의미는 아니다. 새 네이티브 패턴·고정 오프셋·SDK/API 변경은 없다. [검증과 실기 대기](VERIFICATION.md#2026-12-10-열린-모집-창-조회와-슬롯-표시-정리).

## 직접 조회의 예외 경로 보완 (2026-12-10)

화면 대기와 전송 중 응답의 귀속을 분리한다. 화면 대기는2초 뒤 조회 불가로 끝내고 다른 ID의 조회를 허용한다. 이전 ID/송신 시각은 최대2분/64건 유지해 늦은 양수ID 응답이 게임 UI로 넘어가지 않도록 한다. 같은 ID의 미해결 요청은 겹쳐 보내지 않는다. 타임아웃 뒤 같은 세션의 성공 응답은 표시 자료로 사용할 수 있지만 전환/해제/재로드 전 요청의 표시 자격은 없앤다. 해제 중에는 새 요청/표시를 중단하고 남은 응답의 분리만 유지하며, 기록이 없어지거나2분 한도가 지나면 훅을 끈다.

기존 게임 요청3종은 미리보기 대기 여부와 무관하게 훅 활성 기간 내내 추적한다. 미해결 일반 요청이 있으면 신규 미리보기를 시작하지 않는다. 시작 전 native intent 검사는 open/refresh 외에 identity/own도 포함한다. KR 명령의 고유 패턴에서 읽은 identity load/clear와 own 요청의 clear/result write·수신 load/clear·content helper target을 교차 검사한다. 현재 진단은 open36D0/refresh36CD/identity36D3/own36CE이며 런타임 고정 변위는 아니다. 일반 요청 기록도2분 한도를 적용하고256건 이상이면 직접 조회만 중단한다.

익명 오류 payload의 보류·재생 큐를 제거했다. 양수ID 응답은 일반 요청과 일치하면 우선 원본으로 전달하고, 자체 요청 ID와만 일치하면 소비한다. ID 없는 응답은 일반 요청/intent가 있을 때 게임에 즉시 전달한다. 여러 자체 요청 또는 일반 요청과 동시에 있어 귀속이 모호하면 새 직접 조회를 중단하고 이유를 상태에 남긴다. 이는 **일반 처리를 우선하는 제한 동작이지 정확한 귀속 증명이 아니다**. 자체 실패가 일반 조회의 오류 처리에 영향을 주는 가능성을 제거했다고 주장하지 않는다. 식별 정보가 없는 응답을 임의 추정해 모집 종료로 표시하지 않는다.

수신 훅은 원본 전달 여부를 정하고 구조체만 복사한다. 이름/설명문 해석은 Framework의 `TryTake`에서 수행하며 실패는 해당 미리보기를 조회 불가로 바꾼다. 일반 오류를 별도 큐에 두지 않으므로 파싱 예외가 게임 오류의 해제를 건너뛰는 경로가 없다. 게임 포인터를 프레임 사이에 보관하지 않는다.

개발 재로드/종료는 먼저 새 요청과 표시를 멈추고 최대2초 동안 응답을 정리한 뒤 훅/이벤트를 해제한다. 미해결 자체 ID/송신 시각만 BCL `ulong[]`로 AppDomain에 전달하며 다음 인스턴스는2분 이내·최대64건만 복구한다. 플러그인 타입/델리게이트/포인터/캐릭터 신원/본문/파일은 전달하지 않는다. 완전 언로드 후 이 작은 값 배열은 다음 로드 또는 게임 프로세스 종료까지 남을 수 있다. **수신 훅이 없는 언로드↔로드 공백, 한도를 넘긴 늦은 응답까지 차단하지는 못한다.**

가림 판정은 설치 ClientStructs의 AtkStage/AtkCollisionManager를 SafeMemory로 복사해 현재 최상위 충돌 addon이 해당 ChatLogPanel 또는 ChatLog인지 확인한다. ImGui 마우스 점유는 Draw에서250ms 수명의 관리 표본으로 복사하고 Framework가 참이면 호버를 중단한다. 네이티브/ImGui 상태를 다른 스레드에서 직접 교차 접근하지 않는다. 정상 호버/가린 상태 숨김은 사용자 대표 확인을 받았다. 아래 초기 구현 설명의 익명 오류 보류·무기한 대기는 이 절로 대체한다.

## 미수신 모집 직접 조회 (2026-12-10 개발 중)

`PartyFinderQuery`는 OpenListing 래퍼를 부르지 않고 그 안의 데이터 요청 함수만 호출한다. 설치 KR2026.11.25 분석에서 OpenListing RVA5587E0은 초기화 호출과 Open pending 플래그 쓰기를 포함하며, 요청 본체 RVA97E1E0은 게임의 네트워크 송신 함수를 사용한다. 관련 Content ID/Account ID 요청은97E280/97E320, 상세 응답은 설치 ClientStructs `PopulateListingData`와 일치하는55BBF0이다. 주소는 문서 근거일 뿐 런타임 고정값이 아니다.

`ResolvePartyFinderQuery`는 세 요청 본체·상세 수신·refresh 패턴의 `.text` 유일성과 원본 바이트, 세 요청의 같은 송신 대상/명령 번호, OpenListing/refresh가 같은 요청 함수로 연결되는지, Open intent의 쓰기/수신측 읽기·지우기 변위 일치와 refresh intent 쓰기·읽기 일치를 검사한다. 현재 결과는 open36D0/refresh36CD, 명령31B이며 런타임에서는 해석된 값을 쓴다. 수신 주소는 설치된 ClientStructs 해석 결과와 다시 대조한다. 전역 게임/DLL 해시 가드는 없다.

조회 계약만 `ISigScanner`가 검색에 사용하는 원본 `.text` 사본에서 명령을 다시 읽는다. 공개 훅 백엔드의 재로드 후 입구 점프를 원본 바이트 불일치로 오인하지 않기 위해서다. `SearchBase + (실제 주소 - Module.BaseAddress)`로 대응시키고 .text 범위 안 읽기만 허용한다. 패턴 유일성·원본 바이트·모든 교차 검사는 유지한다. 실제 코드에 훅을 설치/연결하는 일은 InteropProvider가 담당한다. PvP 쓰기/복원 등 다른 계약의 실행 중 바이트 읽기는 이 변경 대상이 아니다.

새 요청은 Framework에서 로그온/지역·캐릭터/임무 영역·창 상태와 pending 플래그를 확인한 뒤 보낸다. 미리보기가 만든 요청은 3종 요청 훅의 원본 경로로 보내 별도 소유권을 가지며, 원래 게임이 보낸 요청은 항상 원본 함수를 호출한다. 수신 훅은 상세를 안전 복사한 다음 Core `PartyFinderQueryRouter`로 귀속을 판별한다. 미리보기 전용 응답은 게임 UI 처리에 넘기지 않고, 사용자가 요청한 응답과 무관한 수신은 원본 처리한다. 같은 ID를 동시에 클릭한 경우 게임 응답을 먼저 전달한다. ID0 실패가 양쪽 요청과 겹치면 관리 구조체 복사만 보류하고, 나머지 응답으로 귀속이 정해지면 게임 몫을 원본에 전달한다. 게임 포인터를 프레임 사이에 보관하거나 Agent/UI 필드를 쓰지 않는다.

동시 미리보기는1개, 전체2초/동일ID10초 간격이다. 표시 대기는2초이며 늦은 응답 소유권은 보존한다. 영역/캐릭터 전환 시 상태를 비우고, 기능 해제 시 새 요청과 표시를 중단한 뒤 이미 보낸 응답만 정리한다. 종료 때 훅과 큐를 모두 해제한다. 실제 신규 조회·기존 클릭/실패 응답 병행·종료/재로드는 아직 실기 대기다. 14:04:59 초기화 접근 위반과 가짜 주소 제거는 [검증 기록](VERIFICATION.md#2026-12-10-미수신-모집-직접-조회와-초기화-크래시)을 따른다.

## 절 에덴 우상 교환의 표시 행 연결 (2026-12-10)

`ShopExchangeItem`은 교환식과 표시 행의 개수가 다르다. 로컬 KR SpecialShop1770902(보상 장비 거래: 또 하나의 미래)는 21교환에 검44721/방패44742 묶음이 있어 22행을 만든다. `AgentShop.ItemReceiveCount == TreeList.Items.Count`를 요구하지 않는다. 원본 행의 UIntValues `[0, compact entry, reward index]`에서 보상 번호 0/1을 구분하며, 모든 보상이 확인된 교환만 계산/필터에 사용한다.

비공개 compact map 위치는 실행 중 `NativeCode.ResolveExchangeItem`에서 KR refresh 쓰기와 첫/두 번째 보상 populator 읽기의 변위가 같을 때만 채택한다. 아이템 ID AtkValue 블록 시작도 refresh 명령에서 도출한다. 네 패턴은 `.text`에서 각각 정확히 1곳이어야 하고 재읽은 원본 바이트가 일치해야 한다. KR2026.11.25 분석 근거는 map 쓰기 RVA12BED21, 첫 보상 읽기12BFCEF, 두 번째 보상 읽기12BFFF7, ID 블록 명령12BEBB1이며 map2CC8/ID블록42A는 진단 결과일 뿐 고정 런타임 오프셋으로 사용하지 않는다.

AtkValues[3]의 보상 배열 capacity, [4]의 교환식 수, ID 블록의 타입/범위를 검사하고 compact map의 원본 번호가 AgentShop 범위에 있는지 확인한다. 해당 ID는 주 보상에서는 AgentShop ID와, 묶음에서는 유일하게 해석된 시트 보상 전체와 대조한다. Core `ExchangeRowMap`은 중복/부분 보상·잘못된 map·다른 아이템을 거부한다. 검과 방패 두 원본 행에 같은 묶음 보유 필터를 적용하지만 비용은 주 보상 행에서 한 번만 발행한다. 원본 행/UIntValues/map/구매 입력은 변경하지 않는다. 이 계약 실패는 ShopExchangeItem 도구만 중단하고 나머지 상점은 유지한다. 새 외부 코드·참조·의존성은 없다.

## 채팅 모집 링크 호버 판별과 상세 요청 (2026-12-10)

아래 캐시 전용 설명은 직접 조회를 제거했던 이전 개발본의 계약이다. 최신 요청/응답 경로는 위 절을 따른다. 읽기 전용 호버 판별은 유지한다.

새 구현은 기존 채팅 링크 이벤트에 리스너를 추가하거나 게임 노드/메모리/툴팁 상태를 변경하지 않는다. Framework에서 `SafeMemory.Read`로 현재 마우스 좌표·게임 창 포커스·충돌 addon과 `ChatLogPanel_0..3.LogViewer.ChatText`의 링크 사각형/ID를 복사한다. 현재 창이 실제 마우스 충돌 대상일 때만, 게임과 같은 signed-short 화면 원점/스크롤 보정으로 판별한다. 읽은 native 포인터를 Draw나 다음 프레임까지 보관하지 않는다. 기존 링크 목록의 Head/Size/Next/Previous와 최대2,048행·순환/길이를 검사하고, 서로 다른 모집이 같은 좌표에 겹치거나 읽기에 실패하면 표시하지 않는다.

공개 구조에 없는 스크롤 보정값은 `NativeCode`의 네 KR 명령 시그니처로 실행 중 찾는다. 원본 쓰기와 마우스 판정/툴팁 앵커가 같은 필드를 쓰는지 대조하고, 설치 ClientStructs의 TextFlags/ScreenX/Y 위치와 SelectEnd~NumberFormat 사이의 미공개 영역에 맞을 때만 읽는다. 조사 기준 KR2026.11.25의 writer RVA1110F41, hit RVA663A1E, X/Y anchor RVA1111474/1111499는 문서상의 분석 위치이며 실행 코드에는 사용하지 않는다. 네 패턴은 현재 .text에 각각1곳이고 일치 변위는X154/Y158이다. 게임/DLL 해시 전역 가드는 없다.

`PartyFinderPreview`는 공개 `IPartyFinderGui.ReceiveListing` 수신 이벤트에서 관리 문자열/시트ID를 최대1,000건 보관하고, Framework에서 최근10초 내 수신된 모집만 요약한다. 채팅 링크 호버는 이 캐시만 조회하며 `AgentLookingForGroup.OpenListing`이나 `LastViewedListing`을 사용하지 않는다. 따라서 호버가 파티 찾기 창을 새로 열지 않으며, 캐시에 없는 ID의 상세는 요청하지 않고 미수신 안내를 보인다. 남은 시간이0인 캐시는 종료 안내를 표시한다. 임무 인스턴스(`BoundByDuty`)에서는 reader와 캐시 수신을 모두 비활성화한다. Draw는250ms 이내 관리 표본만 사용해 ImGui 툴팁을 그린다. 접속/지역/캐릭터 전환·해제/종료 시 원문/표본을 비운다. 기본 꺼짐을 유지한다.

출처는 설치된 Dalamud의 `IPartyFinderGui.ReceiveListing` 계약과 기존 채팅 텍스트 배치 분석이다. API 참조 및 SDK는 변경하지 않았다. 외부 구현/새 의존성/후킹/게임 파일 변경은 없다. 실제 인게임 표시/안정성은 [검증 기록](VERIFICATION.md#2026-12-10-채팅-모집-링크-호버-시-게임-상세-요청)에서 구분한다.

## 우상 묶음 교환과 채팅 모집 링크 (2026-12-09 개발본)

**아래 이벤트 기반 채팅 구현은 철회된 실패 이력이며 유효한 실행 계약이 아니다.**20:28:24 채팅 호버 이후 네이티브 이벤트 전달 중C0000005가 발생해 클래스/생성/구독/Dispose 경로를 제거하고 설정false/토글 비활성화를 적용했다. 이후 위의 별도 읽기 전용 구현을 새로 작성했다. 공개 서비스를 사용해 등록에 성공했다는 사실만으로 리스너 수명과 네이티브 안전성이 입증되지는 않는다. [크래시/복구 기록](VERIFICATION.md#2026-12-09-채팅-파티-모집-미리보기-크래시와-복구본).

- `ExchangeCatalog`는 첫 수신 아이템의 원본 ID별 페이지 구성/개수와 알려진 가격을 검증하고, 모든 묶음 보상·수량·가격이 유일하게 연결될 때만 채택한다. 검/방패 묶음도 하나의 Offer로 유지해 우상을 한 번만 청구한다. 주 아이템의 네이티브 보유량을 동반 보상의 보유량으로 재사용하지 않는다. 필터 행→구매 행 전달이나 KR 명령 시그니처는 변경하지 않았다.
- `PartyFinderPreview`는 `ChatLogPanel_0..3.LogViewer.ChatText`에 공개 `IAddonEventManager`의 `LinkMouseOver/Out/Click` 리스너를 직접 연결한다. 채팅의 LogViewer 수신 경로를 addon `PreReceiveEvent`로만 관찰하던 초기 구현은 호버를 받지 못해 교체했다. 현재 addon/LogViewer 상호 참조·Text 노드와 Utf8String 범위를 검사한다. `LinkData.Payload`는 표시 텍스트를 가리키므로 매크로 시작으로 해석하지 않는다. 네이티브 LinkType/UIntValue1과 원문 SeString의 `PartyFinderPayload.ListingId`를 대조한다. 이벤트/원본 메시지를 수정하거나 소비하지 않으며 해당 UI/링크 형태가 다르면 표시하지 않는다.
- 설명은 `IPartyFinderGui.ReceiveListing`의 관리 값/시트 ID만 복사해 최대1,000건·120초 동안 메모리에 보관한다. 시트 조회·요약 생성/정리는 Framework에서500ms 간격으로 수행한다. Tooltip은 설치 바인딩의 `AtkTooltipManager`로 표시하며 Draw에서 게임 자료를 읽지 않는다. 마우스 이탈/클릭/채팅 종료, 해제/세션 전환/언로드 시 정리하고 호버 이벤트가 유실되더라도30초 후 숨긴다.
- 링크에는 ID만 있어 아직 수신하지 않은 모집을 설명으로 복원할 수 없다. 자동 상세창 요청이나 모집 종료 추정을 하지 않고 미확인/목록 새로고침 안내를 표시한다. 수신 시점과 최신 정보 클릭 안내를 함께 표시한다. 새 기능 기본값은 꺼짐이다.
- 근거는 기존 고정 KR15.0.3.7/ClientStructs7.57.0.9386의 메타데이터·API 문서·공개 서비스 구현 및 로컬 KR 시트다. 후속으로 실제 설치 ClientStructs7.58.1.9875의 LogViewer 필드와 KR2026.11.25 실행 파일의 LogViewer/텍스트 처리 흐름을 읽기 전용으로 대조했다. 조사 주소는 런타임에서 사용하지 않으며 설치 바인딩/공개 서비스만 호출한다. 외부 저장소 구현 복사·새 실행 파일 시그니처/고정 오프셋·의존성 추가 없음. 전체 인게임 계약 확인은 대기다.

## 감정표현 상태 표시 개발본 (2026-11-16)

설정의 소셜 → 감정표현 상태 표시로 개별 선택한다(기본 꺼짐). 본인의 기타 상태 정보와 현재 선택 대상의 강화/약화 상태 영역 내부에 네이티브 IconText 항목을 붙인다. 합친 HUD와 분리한 HUD를 지원하며, 게임이 배치한 빈 상태 칸의 위치·배율을 그대로 따른다. 타이머/중첩 숫자 없이 게임 감정표현 아이콘과 네이티브 툴팁의 이름·내 보유/미보유/확인 불가를 제공한다. 실제 StatusManager/서버 상태 배열과 기존 상태 노드는 수정하지 않는다.

| 역할 | 대상 Addon | KR ULD | 부모/칸 ID | 형태 |
|---|---|---|---|---|
| 본인 기타 | _StatusCustom2 | statuscustom.uld | 부모1, 칸2~21 | IconText16, 24/25×41 |
| 본인 합친 HUD | _Status | status.uld | 부모1, 칸2~31 | 동일 |
| 분리한 대상 상태 | _TargetInfoBuffDebuff | targetinfobuffdebuff.uld | 부모2, 칸3~32 | 동일 |
| 합친 대상 정보 | _TargetInfo | targetinfo.uld | 부모23, 칸24~53 | 동일 |

원본 컴포넌트의 자식2는 높이18의 Text, 자식3은24×32 Image다. 새 항목은 설치 바인딩 AtkComponentIconText.Ctor·AtkUldComponentDataIconText의 Nodes2개로 구성한다. 슬롯24×41은 유지하며 자체 생성한 위쪽 뾰족한 프레임24×32와 원본 이미지20×20·X2/Y8을 사용한다. CollisionNode는24×30이다. 고정 KamiToolKit의 ComponentNode 기반 안에서 동일한 네이티브 타입을 사용하며 원본 submodule은 변경하지 않는다. 화면 전체를 덮는 ImGui/별도 HUD는 만들지 않는다.

- 자료 근거: 설치 KR2026.11.03의 위4개 ULD와 Hud69(기타 상태 정보). tools/GameDataProbe의 emote-status-audit로 Hud·Emote 시트의 실제 이름/아이콘/해금 연결/명령을 읽는다. 이름 있는306행 중 아이콘303·플레이어 명령296행이다. 확인하지 않은 ID/아이콘을 추정하지 않는다.
- 관찰: Framework에서 유효한 본인/대상의 EmoteController.EmoteId·IsEmoting을 읽고 관리 값으로 복사한다. 반복 여부로 제한하지 않고 게임이 감정표현을 재생 중이라고 보고하는 동안만 표시한다. 고정 시간/채팅 문구로 종료를 추정하지 않는다. IsEmoting 주소 미해석은 이 표시만 끈다. 대상/캐릭터·지역 변경, 로딩·로그아웃·해제는 오래된 표본을 비우며 포인터를 표본에 보관하지 않는다.
- IsEmoting 의미는 [FFXIVClientStructs 선언](https://github.com/aers/FFXIVClientStructs/blob/80cb4a7b7e11a6702e2eb8839afd301a918c638e/FFXIVClientStructs/FFXIV/Client/Game/Control/EmoteController.cs)(고정80cb4a7b7e11a6702e2eb8839afd301a918c638e, MIT)과 설치 KR DLL 메타데이터/실행 파일로 대조했다. 선언의 EmoteId 비영 여부와 KR 명령이 일치한다. 구조·시그니처·코드를 새로 복사하지 않았으며 실행 주소는 설치 ClientStructs가 해석한 값만 사용한다.
- 보유: 공개 IUnlockState.IsEmoteUnlocked를 사용한다. 로그인/PlayerState 준비 전에는 읽지 않고 실패는 Unknown이다. 플레이어 명령이 없는 내부/NPC 동작은 UnlockLink0만으로 보유를 확정하지 않는다. CanExecuteEmote는 보유 판정에 사용하지 않는다.
- 표시: ctor 주소·부모/칸·컴포넌트 타입·이미지/텍스트·좌표/배율과 부모 일치를 검사한 뒤 붙인다. 원래 상태 칸은 건드리지 않고 숨겨진 칸 자리에 별도 소유 노드를 배치한다. 칸이 모두 차면 원래 상태를 우선해 감정표현을 숨긴다. 툴팁과 호버 추적은 바깥 컴포넌트가 아닌 실제 CollisionNode에 연결하고, 표시를 켤 때 Addon 충돌 목록을 갱신한다. 표시가 끝나면 자신의 툴팁과 충돌 영역도 닫는다.
- 아이콘 마감: IconImageNode의 기본32×32 텍스처 영역 대신 감정표현 원본40×40 전체를 사용한다. 로컬 KR의 이름/아이콘 있는 행에서 고유 아이콘297개 중296개 기본 파일은40×40이며246325의 기본 경로는 없었다. 없는 파일/로드 미완료 때는 기존 텍스처 준비 가드를 유지한다. 배경색을 재분류/추정하거나 원본을 착색하지 않고 위쪽 뾰족한 은회색 윤곽·중립색 상단으로 통일한다. 호버는 프레임의 AddColor만 올리며 숨김 때 원복한다.
- 프레임 생성/수명: EmoteStatusFrame의 독립적인 다각형·그라데이션을96×128 RGBA로 한 번 계산한다.20×20 그림 영역은 투명하고 프레임은24×32로 축소해 표시한다. 게임 그림/프레임 픽셀을 복제하거나 외부 이미지를 포함하지 않는다. 공개 ITextureProvider.CreateFromRaw·RawImageSpecification.Rgba32로 Framework에서 생성하고 고정 KamiToolKit의 ImGuiImageNode.LoadTexture에 소유권을 넘긴다. 이 타입은 네이티브 AtkImageNode이며 ImGui DrawList를 사용하지 않는다. 생성 실패는 FrameTextureUnavailable로 해당 연결만 끄고 미전달 texture/노드를 정리한다. 전달된 texture는 Addon 종료/플러그인 종료에서 노드와 함께 정리한다. 백그라운드 작업·외부 파일·HTTP는 없다.
- 어댑터 출처: [고정 KamiToolKit](https://github.com/MidoriKami/KamiToolKit/tree/1eaccb5c6d6fcc697f7e1b98b5528580f5edd201)의 Nodes/ImGuiImageNode.cs·Extensions/AtkUldPartExtensions.cs(MIT)의 텍스처 소유권/게임 노드 연결 API를 사용한다. 프레임의 좌표/도형/색은 독립 작성한 장식이며 게임 상태 ID/포인터 오프셋을 의미하지 않는다. 이전 사각 IconA 프레임 조사/실기는 VERIFICATION에 보존한다.
- 수명: AddonController의 setup/update/refresh와 Framework 재확인, PreFinalize/Dispose로 정리한다. 계약 실패는 해당 Addon 연결만 끄고 다른 표시/기능은 유지한다. 재생성 시 다시 확인한다. UI 위치/배율·HUD 분할을 고정 좌표나 실행 파일 오프셋으로 추정하지 않는다.
- 언어: 게임 이름은 게임 시트, 툴팁/설정은 한영 TextKey다. 설정 언어가 바뀌면 현재 항목을 재표시하고 상태를 초기화하지 않는다.
- KR15.0.3.7/설치15.0.3.9의 새 타입/멤버 대조와 잔여 차이는 VERIFICATION을 따른다. 빌드/자료 검사를 실제 HUD 표시·호버·정렬·입력 정상으로 확대하지 않는다.

## 두 테마와 아이콘 선택 후속 수정 (2026-11-15)

- 후속 사용자 승인으로 금속성 광택을 줄였다. 세 플러그인 공통으로 조작부/배경의 명암·윤곽을 낮추고 버튼 위 광택 선을 제거했으며 본문 불투명도를 스모크0.985/펄0.99로 높였다. 별도→정규 빌드/내장 리소스와 오프라인 렌더 확인을 마쳤으며 이 마감본의 실기는 대기다. 게임 UI 기능 코드는 변경하지 않았다.

- 사용자 후속 승인으로 관리 화면은 파판 회색/하양 견본에 어울리는 스모크/펄 두 종만 제공한다. source GameTheme.cs는 Fisher/Calendar와 namespace 외 동일한 팔레트·명암·조작부·내역 표현을 사용한다. 기존 paper 등 밝은 설정은 pearl, 나머지는 smoke로 이행한다. 한영 TextKey/리소스79개와 fallback을 사용한다.
- 측후 성공·측후 실패·콤보 실패 각각의 경계 안에서 결과 켜기, 기술 이름 아이콘, 데미지 숫자 색을 구분한다. 선택기 안과 선택 목록의 각 행에 실제 BitmapFontIcon과 번역한 이름을 표시한다. 숫자 ID는 툴팁에만 둔다.
- 아이콘은 기존15개 ID를 사용하며 로드 때 만든 SeString bytes를 공개 SeStringWrapped와 TargetDrawList/ScreenOffset으로 그린다. 목록 그리기가 후속 옵션의 커서를 밀지 않는다. 색상 확인/취소·기존 설정과 마이그레이션·게임 UI 기능은 유지한다.
- 직접 별도→정규 Debug 빌드·리소스/한영 검사와 오프라인 DrawData의 두 테마/결과 구역/내역·좁은 폭을 확인한다. 오프라인은 SeString 게임 서비스를 사용하지 않아 아이콘 공간은 비어 있으며 실제 목록 아이콘/선택·정렬·개인 값 보존은 게임에서 확인 대기다. 테스트는 추가/실행하지 않는다. 원격 게시도 별도다.

## 관리 화면과 게임 UI 분리 (2026-11-15)

사용자는 설정 화면의 전면 개편을 승인하고, 실제 플레이 중 쓰는 음식/상점/입찰은 게임 자체 기능처럼 보이는 기존 네이티브 UI로 유지하기로 했다.

- 설정·세부 설정·업데이트 내역은 Dalamud ImGui 관리 화면이다. WindowSystem/Draw 구독을 로드 때 등록하고 언로드 때 해제한다. 설정 변경은 Framework에 보내 기존 SavePluginConfig를 사용하며 종료 후 대기 요청은 적용하지 않는다. 관찰용 게임 객체/포인터를 Draw에서 읽지 않는다.
- 관리 화면은 전투(음식/측후·콤보/PvP 말풍선), 상점·입찰, 소셜(감정표현)로 묶는다. 음식 기준과 아이콘/색상은 관련 기능 아래에서 펼친다. 큰 글꼴/좁은 폭에서는 상세 버튼·토글·긴 이름이 다음 줄로 내려간다. 색상 링/HEX의 확인 전 값은 임시이며 취소/바깥 닫기는 저장하지 않는다.
- 기존 버전3 설정과 기능 기본값, 색/아이콘 마이그레이션을 유지한다. 관리 화면 테마/언어만 선택 필드로 추가했다. 공통 스모크/펄를 사용하고 설정의 한영79개 TextKey는 기본 영어/한국어 .resx와 fallback을 사용한다. 선택 아이콘은 공개 SeString 렌더러로 실제 게임 BitmapFontIcon을 미리 본다.
- 상점 필터·필요 재화·입찰 현황·준비 확인 음식·채팅/데미지/감정표현 기능은 기존 KamiToolKit/ClientStructs/공개 서비스 경로를 유지한다. third_party의 고정 revision과 라이선스는 변경하지 않았다.
- 업데이트 내역은 모든 보존 버전(현재 개발 후보 포함11개)을 최신순으로 표시하고 최신 버전만 기본으로 펼친다. 대표 기능 제목/소개/항목/기타 개선으로 한영·Markdown을 맞춘다. 과거의 지원 범위·당시 확인 대기 문구는 현재 상태로 고쳐 쓰지 않는다. 버전별 원래 날짜만 사용하고 개발 후보는 날짜를 추측하지 않는다.
- 메인 관리 화면을 열 때 미확인 내역을 표시하고 하단 버튼에도 새 업데이트를 표시한다. 현재 버전 본문을 그린 뒤 확인/닫기 때 읽음 저장을 예약한다. 로드/접기/언로드만으로 읽음 처리하지 않는다. 저장 실패는 설정 화면에 안내한다.
- 확인: 고정 참조로 직접 별도→정규 Debug 빌드 경고0/오류0, GameDataProbe resources의 실제 DLL 자료/기록 원본 일치·API 참조 검사, 기본/좁은 폭·차콜/페이퍼·세부 설정/내역의 실제 DrawData CPU 렌더. 테스트는 추가·실행하지 않았다. 실제 게임 폰트/DPI·클릭/아이콘/색상 링·기존값 보존/재로드·네이티브 화면과의 공존은 확인 대기다. 원격 게시와 게임 자동 로드는 하지 않았다.


0.1.1.8의 UI는 KamiToolKit의 게임 컴포넌트를 사용한다. 보조 ImGui 목록은 없다. 라이브 native pointer는 각 UI lifecycle/Framework 콜백 안에서만 읽는다. 최종 화면·입력 동작의 실기 확인은 별도다.

## 고정 환경

- 게임: 게임 빌드/실행 파일 SHA 검사는 2026-11-10에 제거했다(아래 2026-11-10 절). 실행 파일 고유 코드는 기능별 KR 명령 시그니처로 실행 중에 찾는다. 분석 기준 빌드: KR2026.10.06(SHA-256 DB9824EF…695728), 재확인 KR2026.11.03(SHA-256 A416573B4FF07C6ECD02AE639346AC534B266D3CCF4370E84A1CAAD60C385ED6).
- 런타임: 모듈 MVID/SHA256 허용 목록은 2026-11-09에 제거했다. 로드는 Dalamud API 레벨 판정에 맡기고 설치된 ClientStructs를 신뢰한다. 이전에 검토한 wasdcxz15.0.3.9/dal4kr15.0.3.7/dal4kr15.0.3.9 기록은 근거로 보존한다.
- KamiToolKit: MIT, revision1eaccb5c6d6fcc697f7e1b98b5528580f5edd201. 소스 수정 없이 submodule로 빌드하며 라이선스를 출력에 포함한다.
- SDK/API 버전은 변경하지 않았다. 아래 절 이전 기록의 "NativeCompatibility/세 모듈 조합 가드"는 당시 구조이며 현재 정책은 2026-11-09 절을 따른다.

### 2026-11-10 게임 SHA 가드 제거와 코드 시그니처 계약

배경: KR 2026.11.03 패치 후 Dalamud 15.0.3.9(FFCS 7.57.0.9415)는 그대로 로드됐고 상점 필터 등 ClientStructs 기능은 정상 동작했다. 남은 게임 SHA 가드 때문에 PvP 말풍선·재화 교환 상점·측후/콤보만 꺼졌다. 사용자 결정(2026-11-10)으로 같은 작성자의 DuckbillFisher [실행 계약 재설계](https://github.com/PlatyDuckbill/DuckbillFisher/blob/a2b223b/docs/development/RUNTIME-CONTRACT-REDESIGN.md)(전역 가드 제거, 하드코딩 오프셋 대신 실행 중 해석과 형태 검사)와 같은 방향으로 바꿨다. 코드 복사는 없다.

| 기능 | 이전 | 현재 계약 (`NativeCode`, 공개 `ISigScanner.ScanAllText`) |
|---|---|---|
| PvP 말풍선 패치 | 고정 RVA + 게임 SHA | 억제 게이트 시그니처와 콘텐츠 종류 분기 시그니처가 .text에서 각각 정확히 1곳, 두 지점이 0x100 안, 2번 패치의 호출 대상이 조사한 bool 조회 함수 형태(인스턴스 → 가상 호출 → `test al,3`)와 일치. 적용 직전 원본 바이트 대조(기존) 유지 |
| 재화 교환 상점 | addon 오프셋 21A0/3B38/320/318 + 게임 SHA | 행 맵 생산(갱신)·소비(행 그리기, 0x40 stride)·툴팁(개수·레코드)·탭 선택(읽기/쓰기) 명령 4곳이 각각 1곳. 같은 필드를 쓰는 두 명령의 변위가 일치해야 하고, 필드가 0x100~0x10000 안에서 서로 겹치지 않아야 함. 기존 AtkValues 개수·페이지 수·행 payload·레코드 ID/아이콘·AgentShop 고유 품목 재검증 유지 |
| 측후·콤보 | 게임 SHA + Receive 해석 | FFCS `ActionEffectHandler.Receive` 해석 + 실행 중 KR 툴팁을 BonusTooltip 모델로 해석(모델 밖 툴팁은 거부). PvP/특수필드 제외 유지 |

- 시그니처는 KR 2026.10.06 분석(`.cache/bubble-disassembly.txt`, 기존 native-contract 명령)에서 만들었고, KR 2026.11.03 실행 파일에서 모두 정확히 1곳에 맞았다. 말풍선 지점은 -0x2C0, 재화 교환 명령은 -0x250 이동했으며 구조와 변위(21A0/3B38/320/318)는 같았다. 이전 실행 파일 원본은 보관하지 않아 새 패턴을 이전 파일에 직접 돌려 보지는 않았다. 대신 보관된 디스어셈블리의 명령/분기 거리가 패턴과 일치한다.
- `GameDataProbe native-contract <exe> <참조 폴더>`는 플러그인과 같은 `NativeCode`(소스 링크)를 실행 파일에 돌려 패치 RVA·원본/대체 바이트·추출 오프셋을 출력한다. 계약 실패 시 오류로 끝난다. 충돌 목록 bit21 등 ClientStructs 기능의 분석 근거 3개는 일치 위치만 보고한다(Gate=None).
- 남는 위험: 패턴이 같아도 게임이 같은 명령의 의미를 바꾸면 잘못 동작할 수 있다. 말풍선은 원래 기본 설정을 따르는 억제 해제뿐이고, 재화 교환은 레코드/아이템 교차 검사로 대부분 원래 화면에 머문다. 측후는 서버 보너스 의미가 바뀌면 틀린 색이 나올 수 있다. 0으로 만들 수 없으며 사용자 결정으로 받아들인다. 패치 후에는 `native-contract`와 `bonus-coverage`/`bonus-replay`로 다시 확인한다.

### 2026-11-09 전역 모듈 가드 제거와 기능별 계약

> 아래 표의 "실행 파일 계약(게임 SHA)" 두 줄은 2026-11-10 절의 코드 시그니처 계약으로 대체됐다.

배경: 0.2.0.1과 0.2.0.4는 게임 변경 없이 dal4kr가 DLL만 재배포해 생긴 전체 차단을 풀기 위한 릴리스였다. 기존 `NativeCompatibility`는 세 모듈 조합 하나가 다르면 KamiToolKit 초기화부터 설정·업데이트 내역·상점·입찰·말풍선까지 모두 끄고 있었다. 같은 작성자의 [DuckbillFisher 590e506](https://github.com/PlatyDuckbill/DuckbillFisher/commit/590e5062d4897bdb75b981c87c6914f22d9949c4)(2026-11-04, 전역 가드 제거·기능별 실행 계약)의 방식을 읽기 전용으로 참고했다. 코드 복사는 `NativeEnvironment`의 보고 형식(게임 버전 파일·모듈 버전/MVID)뿐이며, Fisher의 글로벌 지원·로그 결합 계약은 도입하지 않았다. Tweak은 KR 전용 정책을 유지한다.

| 구분 | 기능 | 판정 |
|---|---|---|
| 보고 전용 | `NativeEnvironment` | 게임 버전 파일, Dalamud·FFCS·Interop 버전/MVID를 로그에 기록. 기능을 막지 않고 해시도 계산하지 않음 |
| 실행 파일 계약 | PvP 말풍선 패치(RVA CD5682/CD568A/CD571E) | `NativeExecutable` 게임 SHA-256·모듈 크기 일치 + 기존 원본 바이트 대조 |
| 실행 파일 계약 | ShopExchangeCurrency 행 연결/선택 탭(addon 오프셋 3B38/21A0/320/318) | 게임 SHA 불일치 시 해당 컨트롤러를 붙이지 않아 원래 화면 그대로 사용 |
| ClientStructs 계약 | 설정·업데이트 내역·필요 재화 화면 | KamiToolKit/설치 바인딩. 항상 열림 |
| ClientStructs 계약 | Shop·InclusionShop·ShopExchangeItem 필터 | 기존 ULD 크기/노드 형태, AgentShop 수량, 원본 인덱스·품목·컨텍스트 재검증 유지 |
| ClientStructs 계약 | 입찰 관측/우클릭 메뉴 | 기존 NeedGreed 형태·로그 형식·행/아이템 재검증 유지 |
| ClientStructs 계약 | 말풍선 표시 순서 | 기존 ULD 형태·레이어 고유 소속 검사 + **신규** 레이어 이동 뒤 이전 레이어에 남지 않았는지 실행 중 확인. 위반 시 재로드 전까지 이 기능만 정지 |

- 정적 근거였던 SetAddonDepthLayer의 이전 소속 제거(RVA67C885)는 실행 중 사후 검사로 대체했다. 설치 FFCS 함수만 호출하며 주소를 직접 호출하지 않는 점은 그대로다.
- 충돌 목록의 DrawFlags bit21(RVA677ABB) 해석은 숨긴 원본 행의 마우스 판정 근거다. 게임 패치로 의미가 바뀌면 숨긴 행이 반응할 수 있으나, 그 행은 자기 원본 인덱스의 기본 동작이며 구매 인덱스를 바꾸지 않는다. 이 위험은 수용하고 실행 파일 계약으로 묶지 않았다.
- 남는 위험: 배포판이 게임과 맞지 않는 ClientStructs를 공급하면 잘못된 값을 읽을 수 있다. 같은 배포판의 모든 플러그인이 같은 위험을 지며, UI 형태·원본 행 검사로 대부분 비활성/Unknown이 된다. 0으로 만들 수는 없다.
- 게임 업데이트 시: PvP 말풍선과 재화 교환 상점 도구만 꺼지고 설정 화면에 안내한다. 새 실행 파일의 바이트/오프셋을 재조사한 뒤 `NativeExecutable`의 해시와 `native-contract` 대조 목록을 함께 갱신한다.
- `GameDataProbe native-contract`는 게임 SHA와 원본 10명령을 계속 강제하고, 모듈 MVID/SHA256은 `Gate=None`으로 보고만 한다. 배포판 간 멤버 차이는 `compare-native-runtime.ps1`로 개발 중 검토한다.

### 2026-10-30 dal4kr15.0.3.9 추가

제보된 Dalamud15.0.3.9/FFCS MVID `0b9687ac-66d1-439f-8785-f7fff74f3d38`는 [dal4kr 배포 revision6f0bb791](https://github.com/dal4kr/Dalamud.Resources/commit/6f0bb791f643566169bb09c6f384a7bb387e47e6)의 실제 DLL과 일치한다. 해당 배포는2026-10-29T14:01:21Z(한국 시각23:01:21)에15.0.3.7에서15.0.3.9로 갱신됐다. SupportedGameVer는2026.10.06.0000.0000으로 동일하다. 기존 wasdcxz15.0.3.9와 같은 버전 표기여도 별개 빌드이며 이전 두 프로필 어느 쪽에도 해당하지 않았다. 실제 친구 PC의 전체 모듈 해시/설치 버전까지 확인한 것은 아니다.

조사 원본은 [고정 Release.zip](https://raw.githubusercontent.com/dal4kr/Dalamud.Resources/6f0bb791f643566169bb09c6f384a7bb387e47e6/Dalamud/latest/Release.zip), 51,025,094바이트/SHA256 `794AE27BC9B560D385A96022E2C35D32CCB1776411A3BC972AFD90166ED75E42`다. `.cache/native-dal4kr-15.0.3.9/runtime`에만 추출했으며 게임/런처 DLL이나 DuckbillFisher 원본은 변경하지 않았다. DLL의 InformationalVersion은 Dalamud `15.0.3.9+ffe397272e589180ddb6d2718635636c02558c83`, FFCS/Interop `1.0.0+ceaa4c9912e295f99f46e1013fe7243bee1235c2`다. 원본 commit_hash.txt에는 Dalamud revision 뒤에 `-dirty`가 있어 완전한 소스 재현을 주장하지 않으며, 지원 근거는 고정 ZIP의 실제 바이트·메타데이터다. Dalamud는AGPL-3.0, FFCS/Interop은MIT이며 SDK DLL은 조사/참조용으로만 사용한다. 제품에 DLL/외부 구현 소스를 복제하지 않았다.

| 모듈 | AssemblyVersion | MVID | SHA256 |
|---|---|---|---|
| Dalamud | 15.0.3.9 | 396f9566-f391-4d29-8022-f414a19bbfc7 | 0E5FBEF4B66B90D9C5C82B890338D07689F9BB7EB8AEAB6287A4FB2AA645EBA6 |
| FFXIVClientStructs | 7.57.0.9758 | 0b9687ac-66d1-439f-8785-f7fff74f3d38 | 271A16276655A828DAE7A8AC213B3890B2B328A12B1FAB2B936E070931A5D7E1 |
| InteropGenerator.Runtime | 1.0.0.0 | fe8269c0-eb0a-43d0-9032-c90f44f3136c | 4FACB44948B84BDB7A8FE9E336A390D92E4EF58684609F04B0F54A349B161A7B |

실제 최종 Debug DLL과 고정 KamiToolKit의 참조를 고정 컴파일 참조wasdcxz15.0.3.7과 비교했다. 핵심245타입 중238개 동일/7개 차이, 관리형 포함291타입 중277개 동일/14개 차이다. 참조1,172멤버(핵심1,056개) 누락0이며 바뀐 참조는 아래 기존3개뿐이다. 비교 스크립트는 차이/상위 참조를 보고하고 실패하므로 자동 통과로 기록하지 않는다.

- `ImRaii.FontDisposable.InternalPush`: 폰트 처리 IL 차이이며 Tweak의 네이티브 UI에서는 호출하지 않는다. 기존 dal4kr에서 보였던 AddonArgs/지도 타입 차이는 사라져 컴파일 기준 및 지원 wasdcxz15.0.3.9와 동일해졌다.
- `ItemOrderModule.GetActiveRetainerSorter`, `RaptureAtkModule.ChangeUiMode`, `AtkUnitBase.UnsubscribeAtkArrayData`와 `IconSubFolder` 상수는 이미 검토한 dal4kr15.0.3.7과 동일하다. 미사용 함수와 한국/중국 아이콘 enum 차이의 기존 근거를 따른다.
- `RaptureHotbarModule.ExecuteSlot`은 기존 dal4kr와 동일한 참조 차이다. 고정 KamiToolKit의 생성하지 않는 HotbarNode에만 있고 Tweak은 실행하지 않는다. `NumberArrayData`의 미사용4함수 추가는 기존 지원 wasdcxz15.0.3.9와 전체 기술 정보가 동일하다.
- Lumina/Lumina.Excel은 기존 지원 dal4kr15.0.3.7과 파일 SHA256 자체가 같다. 따라서7개 시트의 typeHash 차이와 직접 참조 Item.AdditionalData/PreHandler.Target 차이는 기존 검토 그대로다. Lumina1.0.0.0 표기에 대한 상위 AssemblyRef2개도 그대로이며 새 호스트에서의 해결은 실제 로드 확인 대상으로 남긴다.

`15.0.3.9-dal4kr` 프로필은 위 세 모듈의 정확한 MVID/SHA256 전체 조합으로만 선택한다. 게임SHA, 각 화면 형태/품목/원본 행 검증은 유지한다. SDK/API/컴파일 참조/lock/submodule 변경은 없다. 새 조합과 기존 두 조합 각각 같은 KR 실행 파일 SHA/원본10명령/모듈 조합 일치를 오프라인으로 확인했다. 보고서는 `.cache/native-dal4kr-15.0.3.9/final-comparison.json`이다. 실제 게임 로드·화면 확인은 대기다. 사용자 요청으로 게시한0.2.0.4 고정 Release DLL에서도 전체 메타데이터가 조사 결과와 같음을 확인했으며 게시 근거는 [배포 확인](RELEASE.md)을 따른다.

### 0.2.0.1 한국 Dalamud 배포판 차이 대응 (2026-10-28)

기존 경고는 게임 검사 전 FFCS MVID 하나를 개발 환경 값과 비교하면서 발생했다. 같은 한국 게임이어도 dal4kr의 다른 빌드 DLL은 거부됐다. 기존 Fisher 조사 파일을 읽기 전용으로 재사용하되, 낚시 타입의 검증을 Tweak의 UI 지원 근거로 대체하지 않았다.

| 지원 조합 | 모듈 | AssemblyVersion | MVID | SHA256 |
|---|---|---|---|---|
| wasdcxz15.0.3.9 | Dalamud | 15.0.3.9 | 1e8f635a-5365-40f6-b920-830d6a816d43 | 7255103B62A1BB3687492B78E8FAF4B91BD969826B39D76602D0A861C92E158D |
| wasdcxz15.0.3.9 | FFXIVClientStructs | 7.57.0.9415 | 93c1ca2b-80f3-43ef-9d58-ab0e99bb8909 | 052AC3B331F6DFC2A72B58D61506A1A696A68EB13416B3C3D514FAFDF5EB4F40 |
| wasdcxz15.0.3.9 | InteropGenerator.Runtime | 1.0.0.0 | a296f580-78c4-4617-afef-e85be4bdfe55 | 04C4C92CD05506EDFED442EEE9D331734AF7B9E151A572964365B80EF38B9422 |
| dal4kr15.0.3.7 | Dalamud | 15.0.3.7 | b4e06917-bffd-4e12-89da-82bde6b4c73e | B92AC6B5BB51BB874590EB2E5D4BCDD1F9328786AB3D8A5D493583EFFD447926 |
| dal4kr15.0.3.7 | FFXIVClientStructs | 7.57.0.9700 | 3b9613ec-ea8d-4d0e-9c1e-6f91f3b46d50 | 0E9F985538F800F75B4AABADE1C443F3537D93C695BE368852CA44D9A7D3371E |
| dal4kr15.0.3.7 | InteropGenerator.Runtime | 1.0.0.0 | d5357f8d-0f92-464f-8936-de6fe0816b4d | A75408D83A54D2ED59B3BF178A0474772CE86F4046F2645E76C2B84AE232B178 |

출처는 [wasdcxz 고정4157460b](https://github.com/wasdcxz/dalamud.assets/tree/4157460b5b57c6196b6ee66b363dabdbf1d67758)의7.57-15.0.3.9.zip(SHA256258B3C61A15369D0F902A166A31085132C948F5921DDB62829B5FD57A9B2D218)과 [dal4kr 고정8a3c698b](https://github.com/dal4kr/Dalamud.Resources/tree/8a3c698bc4697e8a68013e156417c31a50a5e263)의Dalamud/latest/Release.zip(SHA256EA859A153E3C1235F6E773EF04B94406680E376A835D3BC158C1D5C03E2AC79C)이다. Fisher에 보관된 실제 파일의 세 해시를 다시 읽어 위 조합과 일치함을 확인했다.

원본 소스 revision은 wasdcxz의 Dalamud0bbbf4f5dc1106da40bd51e0f5184a12ffd1024c/FFCS479ea936b7ecbf6436c16941ece9c9ee83cba494, dal4kr의 Dalamudbf26bb431c62f167abf233a0e983d4e059c9dd1b/FFCS5ecda407c82597890b41f704e087381fc7dfb912이다. Dalamud는AGPL-3.0, FFCS/Interop은MIT이다. SDK DLL은 오프라인 참조·메타데이터 조사용이며 제품 ZIP에 포함하지 않고 구현 소스도 복제하지 않았다.

`scripts/compare-native-runtime.ps1`은 실제 DuckbillTweak.dll과 고정 KamiToolKit.dll의 외부 타입 참조(라이브러리의 미사용 노드 포함)를 읽는다. 핵심3모듈의245개와 Lumina/Lumina.Excel의46개, 총291개 루트 타입/중첩 타입의 크기·정렬·필드 오프셋·상수·특성·메서드 시그니처·이름으로 해석한IL·로컬·예외 구간을 비교한다. 실제 사용 멤버는1,163개(핵심3모듈1,047개)이며 존재·구현·두 산출물의 AssemblyRef도 대조한다. 전체 전이 의존성이나 게임 실행을 증명하는 자동 허용 도구는 아니다. 차이가 있으면 보고서를 쓰고 실패하므로 아래 검토를 반드시 병행한다.

컴파일 기준wasdcxz15.0.3.7 대비 dal4kr15.0.3.7은236/245개 동일,9개 차이이며 사용 멤버1,047개 누락0/상위 참조0이다. 차이 검토:

- `AddonArgs`: 관리 backing field/초기화·이름 getter·미사용 pointer helper 차이. Tweak/KamiToolKit이 참조하는 addon pointer getter는 동일하다. 이름 getter/생성자/setter는 호출하지 않는다.
- `ImRaii`: 미사용 PushClipRect 오버로드 및 내부 Font/Header 처리 차이. Tweak의 설정/상점/입찰은 네이티브 UI이며 이 ImGui 디버그 경로를 생성·표시하지 않는다.
- `AgentMap`/`Atk2DAreaMap`: 미사용 지도 tooltip/position 필드·함수 삭제. Tweak은 지도 UI를 사용하지 않는다.
- `ItemOrderModule`/`RaptureAtkModule`/`AtkUnitBase`: 변경 함수는 각각 GetActiveRetainerSorter/ChangeUiMode/UnsubscribeAtkArrayData와 해당 주소 초기화이다. 실제 참조 멤버에는 없으며, 사용하는 필드 오프셋·함수/가상 함수는 동일하다.
- `RaptureHotbarModule.ExecuteSlot`: 유일한 변경 참조 멤버이나 KamiToolKit의 미사용 HotbarNode에만 존재한다. Tweak은 해당 노드를 생성하거나 게임 핫바/행동 실행을 호출하지 않는다.
- `IconSubFolder`: 한국/중국 enum 상수 차이. 고정 KamiToolKit은 한국 상수를 하드코딩하지 않고 현재 TextureResourceManager.IconLanguage를 읽어 동일한 GetIconPath에 전달하며, 실패 시 공통None만 사용한다.

같은 기준 대비 기존wasdcxz15.0.3.9는244/245개 동일, NumberArrayData에 미사용4개 함수만 추가됐다. 사용하는 멤버는 모두 동일하며 두 후보 모두 원본 KR 실행 파일 SHA256과 말풍선/compact map/selected tab의7개 명령이 일치했다. 프로필은 세 모듈 전체 조합으로만 선택하고, 혼합/변형 DLL은 거부한다. 기존 각 화면의 UI 형태·원본 인덱스/품목 재검증·Framework/수명/Unknown 처리는 그대로다. 실제 친구의 현재 DLL이 보관 조합과 같은지와 인게임 대표 동작은 확인 대기다.

추가 관리형 자료 대조: 실제 사용하는 Lumina 타입의 필드/메서드/IL은 모두 같았다. Lumina.Excel의7개 타입(Achievement/Action/ENpcBase/Item/PreHandler/Quest/TopicSelect)은 각 메서드의정수`typeHash`만 달랐다. 타입 후보 배열·행/열 오프셋·Sheet 특성과 호출은 동일하며, 동일한`RowRef.GetFirstValidRowOrUntyped`→`ExcelModule.FindRowInterval`의 캐시 키 인자임을 IL에서 확인했다. 이중 Tweak의 직접 참조는 Item.AdditionalData/PreHandler.Target2개이다. 관리형까지 합친 결과는 dal4kr275/291개 동일·16개 차이, 기존wasdcxz283/291개 동일·8개 차이이며 누락 멤버는 모두0이다.

dal4kr의 Lumina는AssemblyVersion1.0.0.0/MVID43c52c26-69c9-4a75-9af8-5a520f3ad2f1/SHA256B3CDD54311E4AD9D7713389100B7798AF86F444A0C03A2A337DE70723521CD24로 표기된다. 해당 배포판 자체의 Lumina.Excel7.0.0.0(MVIDb63cafa6-ea4f-4c68-9278-1b4af7278a13/SHA256DF7D5E431E897D2096FF14C0280B631396CD6EB297BECD130EBC29A1071942C0)도Lumina7.0.0.0을 참조한다. 따라서 비교 스크립트는 Plugin/KamiToolKit의 Lumina AssemblyRef2개를 추가 검토 대상으로 보고한다. 버전 표기만으로 이 배포판의 로드 실패/성공을 단정하지 않으며, 실제 호스트에서 이 의존성이 해결되는지는 인게임 로드 확인에 포함한다. 다른 직접 비시스템 의존성(Core/KamiToolKit/Lumina.Excel/ImGui/Serilog)의 버전·공개 키는 두 환경에서 충족된다. SDK DLL 수정·혼합 참조·자체 Lumina 배포나 런타임 로더 변경은 하지 않았다.

컴파일은 두 런타임보다 높지 않은wasdcxz15.0.3.7(FFCS7.57.0.9386) 전체 참조를 사용한다. 고정 출처/ZIP 및 세 모듈 SHA는`build/dalamud-reference.json`에 있고 `prepare-dalamud-reference.ps1`이`.cache`에만 복원한다. 현재 설치15.0.3.9로 빌드하면 Dalamud AssemblyRef가15.0.3.9가 되어 친구15.0.3.7에서 로드가 막힐 수 있으므로 csproj에서도 고정 컴파일 버전을 검사한다. `resources`는 실제 Plugin/KamiToolKit 두 DLL의 AssemblyRef도 확인해 높은 버전으로 남은 UI DLL의 혼입을 거부한다. 이는 컴파일용 참조이며wasdcxz15.0.3.7을 새 런타임 지원 대상으로 등록한 것은 아니다. SDK/API/lock/submodule은 변경하지 않았다.

비교 스크립트의 메타데이터 기술 루틴은 동일 저자의 [DuckbillFisher 고정0d8fcd6a](https://github.com/PlatyDuckbill/DuckbillFisher/blob/0d8fcd6a1efc01197d630ff0c32ddbcf59a0878a/scripts/compare-native-runtime.ps1)에서 이식하고 고정 낚시 목록을 실제 Tweak/KamiToolKit 참조 수집·사용 멤버/AssemblyRef 검사로 확장했다. 해당 저장소는 별도 라이선스 파일이 없는 동일 사용자 작업물이며 원본을 변경하지 않았다. 이 개발용 스크립트는 제품 ZIP에 포함하지 않는다.

## 상점

### 일반 길 상점의 실제 데이터 경로 (2026-11-16 개발본)

22:07~22:08 실기 로그에서 일반 Shop의 화면 행은36/20/11/12개인데 AgentShop.ItemReceive/ItemCost는 null·개수0인 것을 확인했다. 기존 코드가 교환 상점 배열을 일반 길 상점에도 요구한 탓에 필터 계산 전에 항상 중단됐다. 일반 상점에는 이 배열 계약을 사용하지 않는다.

설치 ClientStructs의 ShopEventHandler.AgentProxy.Instance가 현재 AgentShop.EventReceiver와 같고 양쪽 AddonId가 현재 Shop과 일치할 때만 Handler를 읽는다. 설치 바인딩의 Handler vtable·Shop 이벤트 종류·일반 모드·매입 탭 아님을 확인한다. Items/VisibleItems span의 실제 길이·개수와 BuyList 행 수, 맵 범위/중복을 검사한다. 표시 행은 VisibleItems로 Items에 연결하며 ItemId/IsHQ·PriceBuy·NumOwned를 관리 값으로 복사한다. NumOwned 음수는 미확인이고 가격이 양수가 아니면 계산/대체 목록을 적용하지 않는다. 길 가격은 낱개 단위이며 StackSize를 보상 묶음 수량으로 사용하지 않는다. 길 보유량은 기존 지갑/관리 인벤토리 경로를 사용한다.

후속 실기22:17~22:19의 mode1/buybackFalse/sortingTrue와 체크된 만물상 화면에서 NeedSorting을 로딩 중으로 취급한 차단이 남아 있음을 확인했다. 이 필드는 로딩 완료 판정에 사용하지 않는다. 현재 KR 코드에서 GilShopItem 로드 시 조건부1 설정, 아이템 자료 로드 후 정렬 호출, 실제 구매 요청의 Items.SubRowId 선택 분기에 계속 사용하며 정렬 뒤0으로 지우지 않는다. 따라서 플래그를 바꾸지 않고 원래 정렬/구매 동작에 맡긴다. 제품은 기존 span·원본 매핑·아이템/가격 검사를 유지한다. 오프라인 조사 위치는 RVA175D79D/175CDB9~175CE18/175F873~175F8A5이며 제품 주소/가드로 사용하지 않는다.

필터 행 외형 후속: 사용자 지느이힐 화면에서 보유 톱은 정상 제외됐으나 분류 아이콘이 실제 아이템 그림으로 바뀌고 배치가 달라졌다. 필터 행의 아이콘 소스를 Item.Icon에서 Handler.Items의 CategoryIcon으로 바꿨다. 로컬 shop.uld component1016과 대조해 행25px, 아이콘X0/Y2·20×20, 이름X27/Y0·250×25, 가격X345/Y0·95×24, 보유X492/Y0·40×24로 맞췄다. 글꼴은 원본과 같은 Axis14px·세로 가운데, 줄 간격0이며 이름의 Ellipsis/Emboss를 유지한다. 실제 아이템ID는 툴팁/검증에 계속 사용하며 표시용 분류 아이콘과 혼동하지 않는다. 게임 파일/ULD 원본은 변경하거나 제품에 복제하지 않았다.

클릭은 필터 행 번호가 아니라 원본 BuyList 행 번호로 전달한다. 클릭 직전에 같은 상점 이벤트ID·VisibleItems 원본 매핑·Items 인덱스·SubRowId·품질 포함 아이템ID·현재 길 가격·원본 비활성 상태를 대조한다. 기존 게임 구매/수량 이벤트로 전달하며 ExecuteBuy 직접 호출은 하지 않는다. 원본 callback 도중 refresh/닫힘으로 입력이 복원되면 finally에서 다시 차단하지 않는다. 컨텍스트 전환/계약 실패/해제 때 이전 표시와 계산 스냅샷을 비운다.

출처: [ShopEventHandler](https://github.com/aers/FFXIVClientStructs/blob/479ea936b7ecbf6436c16941ece9c9ee83cba494/FFXIVClientStructs/FFXIV/Client/Game/Event/ShopEventHandler.cs)·[AgentShop](https://github.com/aers/FFXIVClientStructs/blob/479ea936b7ecbf6436c16941ece9c9ee83cba494/FFXIVClientStructs/FFXIV/Client/UI/Agent/AgentShop.cs), 고정479ea936(MIT). 구조 설명을 참고했고 구현/구조 선언/글로벌 시그니처를 제품에 복사하지 않았다. 세 새 구조의 공개 멤버를 고정 컴파일 참조/현재 설치 DLL과 대조했다. 설치 바인딩의 기존 singleton/vtable 패턴은 현재 KR 실행 파일에서 각각1곳이며 singleton의 AddonId 저장·일반 모드 설정과 handler ctor 형태를 오프라인 대조했다. 런타임은 설치 바인딩이 해석한 주소만 사용하고 고정 RVA/필드 오프셋을 추가하지 않는다. 실제 필터 표시/클릭 확인은 별도다.

### 일반 길 상점의 비사용 필터 목록 분리 (2026-11-16 개발본)

사용자 화면에서 필터가 모두 꺼진 일반 잡화/도구 상점의 아이템 호버·클릭 무반응이 다시 보고됐다. 소장품 접수원은 정상이라는 보고와 구분한다. 일반 Shop만 사용하는 대체 ListNode는 기존에 빈 상태부터 Addon에 연결하고 루트의 IsVisible만 껐다. 목록 크기의 MouseWheel 충돌 노드와 하위 노드가 원본 행 위의 게임 노드/충돌 목록에 남을 수 있는 경로다. 실제 런타임 충돌 목록을 수집해 원인을 확정한 것은 아니다.

이제 실제 제외 행이 있을 때만 렌더를 마친 대체 목록을 연결한다. 전체 표시/제외 행 없음/refresh/계약 실패에서는 원본 입력·투명도를 먼저 복원하고 대체 목록 전체를 DetachNode로 분리한다. 루트 숨김이나 이전 프레임의 표시 상태에만 의존하지 않는다. 최초 컨트롤 배치와 연결/분리 뒤에는 기존 즉시·PostDraw 충돌 갱신을 요청한다. 분리한 노드는 같은 열린 상점 안에서 재사용하고 상점 종료/해제 때 Dispose한다. 원본 배열/품목·가격·수량/원본 구매 인덱스 검증은 유지한다.

고정 KamiToolKit revision1eaccb5c6d6fcc697f7e1b98b5528580f5edd201(MIT)의 BaseTypes/NodeBase/NodeBase.Linking.cs·Extensions/AtkUldManagerExtensions.cs에서 DetachNode의 트리·자식 object list·충돌 목록 제거와 재연결 동작을 확인해 공개 API를 사용했다. 원본 수정이나 구현 복사는 없다. 빌드·자료 검사와 실제 게임 호버/클릭 확인은 구분한다.

### 0.1.1.8 원본 렌더러 풀 대응

0.1.1.6/7의 렌더러 중복 금지 검사는 잘못된 계약이었다. KR SetupItem RVA6A1FF0은 CategoryItemRendererList의 템플릿과 NodeList를 NodeCount+1로 순환 배정한다. 행 수가 화면 행 수보다 많으면 서로 다른 품목이 같은 렌더러를 공유한다. 이를 비정상으로 거부하면 필터가 비활성화되고, 검증만 제거한 채 OwnerNode를 숨기면 표시할 다른 품목도 사라진다.

현재 구현은 원본 Items 벡터/UIntValues/StringValues/ItemIndexMap/인덱스를 유지한다. 카테고리별 원본 렌더러 풀을 확인하고 표시 품목에만 순환 배정한다. 숨긴 품목은 높이0·IsHidden·Disabled와 그림/충돌이 없는 단일 전용 렌더러를 사용한다. 따라서 Height0 항목도 순회하는 native draw가 다른 품목을 중복해서 그리지 않는다. 숨김 전용 렌더러는 고정 KamiToolKit의 ComponentNode로 생성하며 표시 행을 재구성하지 않는다.

평면 구조, 고유 항목, 유효한 풀/노드, 한 뷰포트에 렌더러가 중복 배정되지 않는 용량을 검사한다. 충돌 노드가 없는 평면 SectionHeader 플래그는 허용하되 Group/LastItemInGroup/Depth는 거부한다. 실제 표시 범위의 렌더러만 보이게 하고 refresh/해제 전에 원래 연결/높이/숨김/비활성/표시를 복원한다. 제외 품목이 없으면 변경하지 않는다.

KR Populate RVA6A62C0의 6A631D는 원본 인덱스를 Renderer.ListItemIndex에 저장하며 6A6405–6A6412에서도 같은 인덱스와 현재 행 렌더러를 populator에 전달한다. 이 경로와 native 수량·미리보기·구매 이벤트를 그대로 사용하고 구매 명령/콜백을 생성하지 않는다. 목록 계산/스크롤 보정은 설치된 바인딩을 사용한다. 새 런타임 주소/후크는 추가하지 않았다.

ShopExchangeCurrency의 KR ULD는680×528, node20/component1022 TreeList, header13/구분선19이며 새로운 컨트롤은y92에 들어간다. AgentShop의 addon ID/수신 배열/3배 비용 배열 계약을 검증한다. 0.1.2.10부터는 원본 TreeList와 AgentShop의 전체 개수가 같다는 조건을 제거하고 아래 탭 매핑을 사용한다. 정보 미확인/필터 실패에서는 원본을 복구하고 체크박스를 잠그지 않아 해제할 수 있다.

0.1.2.10 우주 화폐 탭 매핑: 실제 로그의 AgentShop51개에 대해 TreeList가 기타20개/장비31개로 나뉜다. 동일 KR 실행 파일의 refresh RVA12C17A0, 렌더12C2D10, 툴팁12C2B74를 정적으로 확인했다. 원본 행 UIntValues[1]은 compact index이며 addon+21A0의60칸 map을 통해 현재 페이지 품목 index로 연결한다. addon+3B38은 페이지 품목 수, addon+320+index×40의 첫 두 uint는 아이템ID/아이콘이다. AtkValues[3] 수량, [42A+index] 아이템ID, [D4+index] 아이콘과 교차 검증한다. 모든 범위/타입/중복을 검증하고 AgentShop에서는 raw Item ID가 유일한 품목만 연결한다(0.1.2.11 수정). UIntValues[0]=0/[2]=0인 단일 보상 행만 지원하며 모호한 행은 추정하지 않는다. 원본 행 순서·map·UIntValues·구매 이벤트는 수정하지 않는다. 관리 카탈로그는 전체 AgentShop 페이지를 해석한 후 표시된 탭 인덱스만 선택한다. 계산과 숨김은 표시된 TreeList 행 순서를 사용한다.

이 추가 읽기는 기존 정확한 게임 SHA/MVID 가드 뒤의 UI update에서만 수행한다. native-contract 오프라인 검사는 map 기록 RVA12C1B59, 렌더 소비12C2D5F, 아이템ID 읽기12C2BAB의 원본 명령도 대조한다. 런타임 시그니처/후크/게임 입력을 추가하지 않았다.

체크 상태는 Configuration v3에서 제거했다. MerchantService의 addon 수명별 메모리 상태 하나를 원본 상점/재화 창이 공유한다. 0.1.2.11 사용자 정정에 따라 상점 Attach와 실제 탭/분류 변경에서 두 bool을 false로 초기화하고 finalize/기능 해제/세션 변경에서 제거한다. 재화 OpenForShop은 기존 체크를 이어받는다. 같은 탭의 수량/잔액/목록 갱신은 상태를 유지한다. 이름은 모두 '보유 수집품 제외'이며, 마테리아/소모품 등을 유지하는 기존 목적 분류와 짧은 툴팁은 그대로다.

0.1.2.11 실기 실패/수정: 코르보 서책과 우주 화폐의 'no unique agent item'은 AgentShop.ItemIconId와 addon이 렌더하는 icon까지 일치하도록 요구한 추가 조건에서 발생했다. 연결은 품질을 포함한 raw Item ID가 유일한지로 판단한다. addon 내부 AtkValues/record의 ID/아이콘 교차 검사, 범위/중복/map 검증은 유지한다. 아이콘은 표시 자료이며 품목 정체성 키가 아니다. 서책 실제18행의 연결/가격 복원과18→3행 필터 적용을 새 로그에서 확인했다. 원본 행/구매 인덱스는 그대로다.

실제 탭은 화폐 교환 addon+318의 selected tab byte(0..3, setup RVA12C1416/선택12C26CB), InclusionShop은 선택한 category/subcategory/상점ID로 관측한다. 이름이 다른 item exchange 페이지도 구분한다. 단순 PreRefresh/원본 행 수 변화/재화 버튼은 초기화 계기로 사용하지 않는다. 중간0행 TreeList를 정상 계산 페이지로 발행하지 않는다. 대기 중 종류 드롭다운에도 '모든 품목 종류'를 표시한다.

### 이전 0.1.1.6/7 구현과 실패 원인

InclusionShop/ShopExchangeItem의 단순화한 대체 ListNode는 제거된 상태를 유지한다. ULD의 component1024/1025는 TreeList다. 0.1.1.5의 IsHidden/LayoutRefreshPending만으로는 충분하지 않았다. KR CalculateVisibleItemHeightAndCount RVA6A5BB0은 IsHidden을 읽지 않고 Height/Depth/Type으로 높이와 개수를 계산한다. UpdateListItems RVA6A4F70과 Draw RVA6A3840도 Height만큼 위치를 진행시킨다. 해당 원본 실행 파일의 정적 분석으로 확인했다.

0.1.1.6은 평면 목록(Depth0, Group/SectionHeader 없음, 항목·렌더러 중복 없음)만 처리한다. 숨길 항목의 Height를0, IsHidden을true, Disabled 비트를true로 두고 원본 렌더러 OwnerNode의 표시를 끈다. 원래 높이/숨김/비활성 비트/표시 상태는 관리 값으로 저장한다. CalculateVisibleItemHeightAndCount 후 RecalculateVisibleItems(false)를 호출해 전체 높이·스크롤 한계·원본 행 위치를 다시 계산하고 충돌 목록을 갱신한다. 후자는 로컬 vtable 슬롯38/RVA6A5A40에서 스크롤 보정→위치 갱신→행 갱신을 호출함을 대조했다. 새 주소나 후크를 런타임에 추가하지 않았다.

표시되는 원본의 묶음 수량/보유 수/교환 입력/± 버튼/재화 아이콘/색은 재구성하지 않는다. 구매 콜백 전달과 인덱스 재매핑도 하지 않는다. 계산에 사용하는 활성 상태는 필터가 임시로 설정한 Disabled 비트가 아닌 저장된 원래 값을 반환한다.

원본 Items 벡터 수를 agent 전체 표시 행 수와 대조한다. 원본 벡터 순서와 ItemIndexMap은 유지한다. refresh 이전/체크 해제/finalize/해제에서 살아 있는 항목의 저장 상태를 복원한다. 이전 렌더러 주소는 현재 항목의 렌더러와 일치할 때만 사용한다. 구조가 다르면 원본을 복원하고 필터를 비활성화한다. 일반 길 Shop의 component1014는 List이므로 기존 구현을 유지하되 refresh 이전에도 원본 입력을 복원한다. 추가 컨트롤 제거·원래 위치/크기 복원 이후 충돌 목록도 다시 생성한다.

### 기본 계약과 이전 구현

아래 대체 목록/입력 차단 설명은0.1.1.4의 방식이며0.1.1.5에서는 일반 길 Shop에만 적용된다. 교환 상점에는 위 원본 행 필터를 사용한다.

로컬 ULD에서 확인한 루트/노드를 사용한다.

| ULD | 루트 크기 | 목록 노드 | 이동하는 헤더/구분선 |
|---|---|---|---|
| Shop | 584×512 | 16 | 7,12,13 |
| InclusionShop | 760×586 | 19 | 11,17 |
| ShopExchangeItem | 760×556 | 20 | 12,18 |
| ShopExchangeCurrency | 680×528 | 20 | 13,19 |

기존 행 배열/agent 인덱스는 변경하지 않는다. 네이티브 체크박스/종류 선택/버튼을 위한 한 줄을 확보하고, 필터를 사용할 때만 같은 게임 화면 안에 네이티브 행 목록을 표시한다. 필터 해제/탭 변경/게임 화면 종료/플러그인 언로드 시 원래 목록의 위치·높이·투명도·입력 상태를 복원하고 추가 노드를 해제한다.

아이템 표시명은 Item 시트의 ExtractText로 복사한다. 네이티브 Utf8String.ToString 결과를 일반 문자열로 UI에 넣지 않는다(색/아이콘의 STX/ETX payload가 남을 수 있음). 행 렌더를 성공시킨 뒤에만 원본 입력을 차단한다. 관리 렌더 오류는 원본 입력을 먼저 복원하고 해당 화면을 재열기 전까지 반복하지 않는다. 이는 무효 포인터를 예외 처리로 보호한다는 뜻이 아니며 네이티브 수명/형태 검사는 계속 필요하다.

0.1.1.4는 투명도와 IsItemInteractionEnabled 외에 원본 목록/렌더러/하위 컴포넌트의 HasCollision/RespondToMouse를 저장·차단한다. 매 update에서 살아 있는 현재 트리만 대조하고, 해제 시 현재 트리에 여전히 속한 노드의 두 비트만 복원한다. 목록 표시/숨김/행 변경과 입력 복구 뒤에는 UpdateCollisionNodeList를 호출한다. 숨긴 대체 목록의 캐시된 충돌 영역이 원본 스크롤을 가로채지 않도록 하는 처리다. 데이터 갱신만으로 스크롤을 초기화하지 않으며 행 정체성/필터가 바뀔 때만 맨 위로 돌린다. 교환 목록은52px 대신26px 한 줄/22px 아이콘을 사용한다.

ShopExchangeItem은 AgentShop의 addon ID와 수신 품목/비용 배열 크기를 대조한다. 비용 배열은 수신 품목당3개 구조가 일치할 때만 사용한다. 일반 길 Shop의 이 배열 의존은2026-11-16에 위 ShopEventHandler 계약으로 수정했다. 가격을 추측해 다른 품목의 값을 표시하지 않는다.

InclusionShop은 CategoryIndexMap으로 화면 선택→실제 Category를 매핑한다. SelectedSubCategoryIndex는 실제 subcategory이고, ItemIndexMap으로 원본 UI 행→원본 품목을 연결한다. map 범위와 중복을 검사한다. 카테고리/품목 배열을 재정렬하거나 자동 카테고리 선택을 호출하지 않는다.

재화 화면은 검증한 현재 목록의 수신 품목·실제 수량·비용·비용 보유 수를 관리 스냅샷으로 받아 계산한다. 수량0/미확인을1로 추측하지 않는다. 단일 보상에서 원본 품목/품질/비용 키·수량이 모두 일치하는 시트 교환식들의 보상 수량이 하나로 확정될 때만 복구하고, 나머지는 제외 수를 표시한다. 구매 조건은 현재 네이티브 행의 활성 상태 또는 보상/비용이 정확히 일치하는 시트 교환식의 해금 조건 확인으로 판정한다. 퀘스트/업적 ID가 있다는 이유만으로 모두 미확인 처리하지 않고 공개 IUnlockState로 완료를 확인한다. 아직 미확인 조건/축제/공략 조건은 제외한다. 이전 카테고리/다른 화면의 스냅샷은 해제·실패·세션 전환 시 제거한다.

소모품 제외는 로컬 ItemUICategory44(약품),46(요리),55(염료),60(촉매)에 한정한다. 식재료나 일반 기타/수집품을 광범위하게 소비형으로 추측하지 않는다. 이 체크 상태는 상점/재화 화면에서 공유하며 기본은 꺼짐이다.

## 등록과 외형 보관

0.1.1.5는 현재 보관함 정보가 미로드이면 ItemFinderModule의 CharacterContentId가 현재 플레이어와 같은지 확인하고 IsGlamourDresserCached/CabinetState.Loaded를 대조해 게임 캐시를 읽는다. 현재 MirageManager/UIState.Cabinet 정보가 있으면 우선한다. 검색·파일 읽기/쓰기·캐시 적재 요청은 호출하지 않는다. Cabinet 캐시의 비트 범위 밖 행은 미확인으로 남긴다.

환상투영 세트는 MirageStoreSetItem의11개 부위를 확인한다. 현재 정보에서는 IsSetSlotUnlocked를 사용하고, 캐시에서는 missing bit가0인 부위만 포함한다. KR 실행 파일의 IsSetSlotUnlocked RVA892460과 Cabinet.IsItemInCabinet RVAC1BAE0를 오프라인으로 읽어 각각0=보유/1=보유 비트 의미와 Cabinet 행 ID 기준을 대조했다. 런타임에 글로벌 주소를 도입하지 않았다.

낡은 악보는 ItemUICategory94/ItemAction0 재료를 Recipe의 Orchestrion 결과 품목에 연결한다. 이름 문자열로 추측하지 않는다. 결과가 여러 곡이면 모두 등록된 경우만 원본 재료를 보유로 친다. 일부 미등록/미확인은 남긴다. 로컬 시트에서 Blood for Blood14273→14239/Orchestrion18, Starved14274→14240/Orchestrion19를 확인했다.

현재/게임 저장/미확인 상태를 체크박스 툴팁에서 안내한다. 게임 캐시도 없으면 사용자가 보관함을 한 번 열어야 할 수 있다. 자체 기록은 캐릭터/지역/해제 시 계속 비우며 새 스냅샷에서 현재 캐릭터의 게임 캐시를 다시 확인한다.

참고: [ItemFinderModule 필드 계약](https://github.com/aers/FFXIVClientStructs/blob/b72bc1f73e5f2b09ba460a9238fbf3b9a5bbeb3c/FFXIVClientStructs/FFXIV/Client/UI/Misc/ItemFinderModule.cs). 로컬 MVID의 타입/배열/상태를 대조했다. SimpleTweaks 고정 revision의 TrackOutfits는 캐시/세트 비트 의미 조사에 참고했으며 구현 소스를 복사하지 않았다.

이하 기본 등록 API와 현재 정보 읽기 계약은 계속 적용된다. 이전에 미지원으로 남겼던 세트는 위 부위 검사로 보완한다.

공개 IUnlockState의 긍정 등록 판정을 우선한다. ItemAction이 있는 품목은 검사된 네이티브 프로필에서 ExdModule.GetItemRowById → UIState.IsItemActionUnlocked를 읽기 전용으로 사용한다. 설치된 바인딩 XML의 반환 계약은1=등록,2=미등록,3=미확인,4=등록 상태 없음이다.3/기타 실패를 미등록으로 바꾸지 않는다. 코르나고 항아리49805–49820은 KR ItemAction.Action50454를 쓰며 현재 Dalamud IsItemUnlockable의 화이트리스트에 없어 이 경로가 필요하다. XBＭPet 시트를 추정해 매핑하지 않는다.

프로필 검사 이후 Framework500ms 스냅샷에서 MirageManager.PrismBoxLoaded/PrismBoxItemIds와 UIState.Cabinet.IsCabinetLoaded/IsItemInCabinet(Cabinet.RowId)를 읽는다. 실제로 읽은 보관품은 보유에 합치지만 Spendable 재화에는 합치지 않는다. 정보 미로드 또는 해석하지 못한 세트는 부재의 근거로 쓰지 않는다. 보관함 적재 상태를 체크박스 툴팁에서 안내하고, 데이터가 없다면 해당 보관함을 사용자가 한 번 열어야 할 수 있다. 로드 요청/아이템 이동을 자동 실행하지 않으며 캐릭터/지역/해제 시 자체 기록을 비운다.

마우스 좌클릭에서만 원본 인덱스의 ListItemClick을 전달한다. 전달 직전에 addon ID·품목 ID·컨텍스트/비용·비활성 상태를 재확인한다. 필터 행 번호를 구매 인덱스로 사용하지 않는다. 구매 확인 버튼이나 서버 명령을 호출하지 않는다. 원본을 대조할 수 없는 화면은 필터를 비활성화하고 원래 목록을 유지한다.

참고: [AgentShop](https://github.com/aers/FFXIVClientStructs/blob/b72bc1f73e5f2b09ba460a9238fbf3b9a5bbeb3c/FFXIVClientStructs/FFXIV/Client/UI/Agent/AgentShop.cs), [AgentInclusionShop](https://github.com/aers/FFXIVClientStructs/blob/b72bc1f73e5f2b09ba460a9238fbf3b9a5bbeb3c/FFXIVClientStructs/FFXIV/Client/UI/Agent/AgentInclusionShop.cs). 글로벌 소스의 구조 설명만 참고하고 로컬 DLL에서 존재/타입을 대조했다. 글로벌 주소/시그니처를 도입하지 않았다.

## PvP 말풍선

게임 기본 말풍선의 업데이트 경로를 로컬 실행 파일에서 디스어셈블했다. 기본 설정 조회(2C2)와 이후의 말풍선 생성/채널/스타일 처리는 그대로 두고, PvP 안에서만 아래 억제 조건 계산을 조정한다. 전장 종료/기능 해제/언로드 시 직접 바꾼 바이트만 복원한다. 다른 플러그인이 바꾼 바이트는 덮어쓰지 않는다.

| RVA | 원본 바이트 | PvP 활성 시 |
|---|---|---|
| CD5682 | 40 B6 01 | 40 30 F6 |
| CD568A | E8 E1 C6 B6 FF | 31 C0 90 90 90 |
| CD571E | 40 B6 01 | 90 90 90 |

첫 지점은 전투 억제값 설정, 두 번째는 content 상태를 조회하는 호출, 세 번째는 컨텍스트 기반 억제값 설정이다. 세 번째는 이전 기본 설정의 값을 지우지 않고 추가 설정만 생략한다. 이 해석은 정적 제어 흐름 확인이며, 실제 PvP에서 기본 설정을 끈 경우/각 채널/전투 중 동작 확인은 남아 있다. 패치는 Framework에서 켜고 끄며 원래 명령 바이트가 모두 일치할 때만 적용한다.

## 입찰

NeedGreed ULD의 목록6과 현재 바인딩의 AddonNeedGreed.Items를 대조한다. 원래 입찰/포기 버튼과 콜백은 변경하지 않는다. 공개 IAddonEventManager로 렌더러 EventNode/CollisionNodeList의 MouseDown을 구독하고, IAddonLifecycle PreReceiveEvent의 ListItemClick/DoubleClick도 받는다. 마우스 이벤트는 클릭 대상 노드를 현재 렌더러와 대조하고, 목록 이벤트는 오른쪽 버튼과 SelectedIndex/ListItemRenderer를 대조한다. hovered item/툴팁 ID에 의존하지 않는다.

우클릭은 행을 관측할 뿐 소비하지 않는다. PreventOriginal/SetEventIsHandled를 호출하지 않고 기본 메뉴를 그대로 연다. addon ID/원본 행/아이템 ID/시각/화면 세대를 관리 값으로 복사한다. 공개 IContextMenu.OnMenuOpened의 NeedGreed 기본 메뉴에 '입찰 숫자 보기'를 추가한다. 0.1.1.6은 설치 바인딩의 AgentLoot.HoveredSlotIndex를 먼저 확인하되 addon ID·행 범위·HoveredItemId와 원본 행의 raw ID가 모두 일치할 때만 허용한다. 현재 네이티브 컨텍스트를 확인할 수 없을 때만2초 이내 관측을 재검증한다. 관측은 메뉴마다 비워 빠른 연속 우클릭에서 이전 항목이 우선하지 않도록 한다. 미리보기 등 기존 항목을 재구성하거나 제거하지 않는다.

추가 항목을 선택할 때만 화면 요청을 만든다. 메뉴를 고르는 동안의 시간은 제한하지 않지만, 다음 addon update에서 화면 세대/ID/행/아이템이 그대로인지 재검증하며1초가 지난 미처리 요청은 버린다. addon finalize/기능 해제/플러그인 dispose에서 구독과 대기 요청을 제거한다. 바인딩/메뉴 항목 추가/선택/화면 요청을 각각 기록한다. 로그 수신 형식/숫자 기록 시작/귀속 실패 사유도 구분하며 원문·이름·실제 숫자는 기록하지 않는다.

게임 로그로 받은 숫자만 표시한다. 실기1건에서 숫자는 본인의 선택 완료 이후 획득 결과와 같은 시점에 수신됐고 사용자가 표시를 확인했다. 선택 전 숫자나 모든 배분 방식의 수신 시점을 보장하지 않는다. 다른 파티 명단은 공개 IPartyList accessor로 읽고 A/B/C 소속을 추측하지 않는다. 같은 raw item ID의 동시 드롭은 기존 구분 불가 처리를 유지한다. 0.1.1.3 기본 컨텍스트 메뉴와 추가 항목 병행, 화면 위치, 배율/테마, 전리품 배분 방식별 결과는 대표 확인 대기다.

## 재현 검사

```powershell
. ./scripts/enter-dev.ps1
dotnet run --project tools/GameDataProbe -- native-contract '게임 경로/ffxiv_dx11.exe' '확인할 실제 KR Dalamud 런타임 폴더'
dotnet run --project tools/GameDataProbe -- '게임 경로/sqpack' uld ui/uld/Shop.uld
./scripts/compare-native-runtime.ps1 -BaselinePath $env:DALAMUD_HOME -CandidatePath '확인할 실제 KR Dalamud 런타임 폴더' -PluginDirectory src/DuckbillTweak.Plugin/bin/Debug -ReportPath .cache/native-comparison.json
```

이 명령은 디스크의 실행 파일/자료만 읽는다. 게임 프로세스의 메모리를 읽거나 쓰거나 테스트하지 않는다. 빌드/정적 검사 통과를 실기 완료로 기록하지 않는다.

### 0.1.1.7 상점 연결과 설정 적용

재화 화면은 OpenForShop으로 원본 addon ID와 관리 세션 세대를 저장한다. 공개 addon의 ID/ready/visible 및 로그인/캐릭터/지역 상태가 일치할 때만 현재 표시 스냅샷을 사용한다. 읽기 실패에서 카탈로그로 대체하지 않으며, 원본 detach 또는 세션 변경에서 닫는다. 카탈로그는 정확히 일치하는 판매 조건/보상 수량 보완용으로만 남는다. 프레임/refresh 경계에서는 이전 계산 스냅샷을 비운다.

일반 길 상점의 전체 목록은 각 품목 종류의 제외 설정을 개별 적용한다. 제외 결과가 원본 전체와 같으면 원본 행을 유지한다. 필터 행 클릭은 현재 소속·보상 수량·실제 길 가격도 다시 대조한다. ShopExchangeItem 체크 설정은 NPC ID와 수신 품목/비용 품목 구성의 SHA-256 키로 구분한다. 문자열 이름·보유량·선택 수량·가격을 키에 넣지 않는다. 이전 NPC-only 키는 기본값으로만 읽고 새 선택은 개별 키에 저장한다.

## 0.1.1.9 보유 보완과 계산 명세

선택적 AllaganTools.ItemCount IPC는 (uint itemId, ulong characterId, int inventoryType)→uint다. 설치된InventoryTools1.15.0.13의provider와CriticalCommonLib에서 캐릭터 필터/SortedContainer2501(GlamourChest),2500(Armoire)를 대조했다. 게임 보관함 정보가 미확인인 표시 장비만 조회하며 양수만 보유 근거다. 캐릭터/지역 전환·비활성화에서 관리 캐시를 비우고, 미설치/언로드/오류/0은 기존Unknown 판정을 유지한다. IPC나 외부 캐시를 실제 교환 재화 잔액으로 쓰지 않는다. 게임의 현재 정보가 있으면 우선한다.

소모품 분류는 기존ItemUICategory44/46/55/60에 KR ItemAction.Action816(설명서/우대권),944(PvP 소모품/폭죽)를 추가했다. 전체82개 이름/분류와 장비0개를 감사했으며 기타/잡화 전체로 확대하지 않았다.

재화 창은760×586에서 필터y50/84, 계산 기준y118, 예외 안내y146, 재화 헤더y180/표y206–296, 품목 헤더y338/표y364–546, 계산 단위 안내y552를 사용한다. 안내는한 줄/Ellipsis/툴팁으로 분리하여 LineSpacing12에FontSize13인 이전 다중행 겹침을 제거했다. 원본 교환별1회 비용과 보상 수량을 보여 주며 묶음 보상도 비용은1회만 합산한다. 전체 보기/옵션 갱신 중 선택 콜백은 억제한다.

## 0.1.2.0 입찰 상태와 원본 관측

KR LogMessage1231은 Item lnum1/종류lstr2/숫자lnum3,5180은아이템/선택 완료만 포함한다. 후자에는 Need/Greed/Pass 정보가 없어 다른 사람의 포기를 확정하지 않는다. 결과 종류는 한국어 및NEED/GREED를 인식하고 나머지는Unknown으로 남긴다. 종류 원문은 메모리/UI 툴팁에만 두며 로그에는종류 enum만 기록한다.

검사한KR Loot.Instance 시그니처가 로컬VA1410201C6에서142ACFC70을 가리킴을 대조했다. 로컬 항목 수 함수RVA C39100은 첫ItemId의base+18,RollResult의base+34와44(hex) stride를 읽는다. 설치된MVID의Items는16개,첫항목+10,ItemId+8,RollResult+24,크기44(hex)로 일치한다. AgentLoot 갱신RVA1020190의호출/ID·수량·모드 읽기도 대조했다. 새 런타임 고정 주소/스캔/패치/입찰 호출은 도입하지 않고 기존FFCS 바인딩의 읽기만 사용한다. 게임 SHA/MVID 검사 뒤 Framework에서 활성화한다.

NativeLootObserver는 유효한16슬롯 스냅샷과 enum/아이템/슬롯 범위를 확인한다. 등록된 미완료 항목을 상자/슬롯/raw아이템으로 연결하고 본인의RollResult1/2/5만선입찰/입찰/포기로 반영한다. RollValue는 사용하지 않는다. Awarded6을 새 미완료 중복 항목으로 계산하지 않는다. 유효 스냅샷에서2회 연속 사라지면 항목을 종료 표시하며,창을 닫았다는 이유로 종료하지 않는다. 종료 이후3초 이내 결과는 후보가유일할 때만 연결하고 새 동일 아이템과 충돌하면 거부한다.

2026-10-28 지연 열기 수정: 관측기가 기존 기록의 존재를 전제로 하던 동작을 제거했다. Framework에서 새 전리품의 상자/슬롯/raw ID를 발견하면 관리 기록과 당시 명단을 생성한다. 먼저 수신한 아이템 로그의 열린 기록이 유일하고 다른 전리품에 연결되지 않았다면 한 번 연결한다. 뒤늦은5183은 같은 열린 기록을 다시 만들지 않으며, 실제 동시 중복은 네이티브 식별자로 판정한다. 본인 선택은 매 Framework update, 명단/소멸 확인은 기존1초 간격으로 관측한다. 이미 연결된Awarded 슬롯도 기록 연결을 유지하고 종료 표시한다. 현재 슬롯에 남아 있는 기록은10분 정리 대상이 되지 않는다. 창은 기록을 생성하지 않으며 현재 유효 스냅샷의 연결을 통해 완료 기록도 표시한다. 연결이 아직 준비되지 않았다면 원본 행/raw ID/세대를 재검증하면서 최대1초 대기하고, 실패 시 빈 기록을 만들지 않고 진단을 남긴다. 같은 ID의 과거 완료 기록만으로 현재 보상을 추정하지 않는다. 세션/기능 해제 시 연결과 기록을 함께 비운다.

기존 KR 실행 파일의AgentLoot 갱신RVA1020190은 Loot 항목 수 조회에완료 제외=false를 넘기고, 항목 조회RVAC39360은16슬롯/44(hex)stride의 같은 배열을 읽는다. 따라서 원본 목록에 남아 있는Awarded6과 기존 기록의 연결을 유지한다. 이번 수정은 이미 검사한 필드/바인딩만 사용하고 새 오프셋·시그니처·후크는 도입하지 않았다. 출처는 기존 로컬 실행 파일과 고정 KR 바인딩이며 외부 코드 추가는 없다.

관측 명단은 항목별로 남기며 공개파티/연합 accessor로만 갱신한다. 진행 중2회 연속 불참은이탈 표시,재관측은복귀다. 기존 숫자와선택은 유지한다. 없음/부재/미수신을포기나불참권한으로 바꾸지 않는다. 숫자순위는Need가Greed보다우선하고,같은종류에서큰값 우선/동점공동순위다. Unknown/Pass/숫자미수신/중복귀속불가에는 순위가없다. 상위3명 색상과등수를 함께 표시하고 실제획득자 표시는로그만 따른다.

뷰 좌표:420×500 또는1164×500,아이템y48,진행y94,관측통계y120,그룹y148/열제목y174,목록y202–426,설명y438/462. 각열360폭/374간격의8행 높이로추가행은스크롤한다. 각열은고정관측순이며순위에따라명단이움직이지 않는다. 다른연합원두열은실제파티A/B/C가아니다.

0.1.2.1: 현재 원본 행의 Disabled/구매 조건 미확인은 필요 재화 계산의 제외 근거가 아니다. 현재 addon에 표시되고 수량/가격을 읽은 교환식은 비용 예상에 포함하며 구매 가능 여부는 별도로 안내한다. 시트의 숨겨진 다른 교환식을 가져오거나 자동 구매하지 않는다. 품목 분류는 원본 행과 계산 목록에 공통 적용하고 지불 재화에는 적용하지 않는다. 보유 수집품과 제외 재료가 섞인 묶음은 각 보상이 두 제외 조건 중 하나에 해당하면 숨긴다. 원본 행/인덱스/구매 함수의 변경은 없다.

0.1.2.3 재화 창: 기존760×586 안에서 재화 이름176px, 필요80px, 사용 가능/개인 보관/총보유/추가 필요 각90px로 열을 맞췄다. 행은30px 유지, 숫자13px, 이름은 줄임/전체 툴팁. ListItem의 전체 입력 비활성화를 제거하고 선택/MouseDown만 차단하여 위치별 툴팁을 사용할 수 있게 했다. 목록 스크롤/원본 상점 수명 연결을 유지하며 네이티브 구매/이동 입력을 추가하지 않는다. 보관 조회는 관리 스냅샷이고 별도 네이티브 주소/시그니처 변경은 없다.

0.1.2.7 입찰 레이아웃: 순위 열 및 footer/legend 노드를 제거했다. 일반 파티는 그룹 제목 없이 y148열 제목/y172구분선/y176목록, 연합은 y148그룹/y174열 제목/y198구분선/y202목록이다. 이름x2너비180/선택x190너비104/주사위x300너비44, 행28px. 목록1~8행+아래20px로 창을 줄이며 고정 KamiToolKit SetWindowSize로 WindowNode까지 함께 변경한다. 한 번에8행을 넘는 기록은 스크롤한다. 항목별 공개 결과 읽기/본인 선택 읽기/호환성 가드/기존 우클릭 메뉴는 유지한다. 동적 높이 및 새 인원 요약의 실기는 별도 확인 대상이다.

0.1.2.8: AgentShop의 현재 addon/수신·비용 배열 계약은 유지한다. ShopName CString은 검증한 필드에서 최대512바이트만 읽고, 원본 페이지 전체의 raw item ID/수량/기존 확인 비용을 관리 카탈로그에 연결한다. 원본 벡터/행/구매 콜백은 변경하지 않는다. CurrencyManager는 기존 FFCS 읽기 함수만 사용하며 게임 SHA/MVID 검사가 통과한 Framework 설정에서 활성화한다. wallet에서 등록을 확인한 수량을 원본 상점/가방 잔액보다 우선하고, 미확인 화폐형 재화를 가방 부재만으로0 처리하지 않는다.

0.1.2.9는 직전의 원본 배열과 시트 순서가 같다는 가정을 제거했다. AgentShop.ItemReceive의 실제 순서가 시트와 달라도 각 원본 행에 올바른 가격을 돌려주도록 관리 카탈로그만 수정했다. NativeTreeFilter의 원본 벡터/연결/구매 인덱스는 변경하지 않았다. 전체 품목의 다중집합과 각 행의ID/수량/이미 확인된 비용을 사용하며, 정렬된 카탈로그 인덱스를 게임 클릭 인덱스로 보내지 않는다.

## 2026-10-28 표시 순서와 충돌 목록 갱신

로컬 KR 실행 파일/설치 바인딩의 읽기 전용 분석을 추가했다. MiniTalk/NamePlate ULD의 root1·Custom1001 노드2와 실제 레이어 목록 범위를 확인한 뒤, 지원 환경에서 로그인한 동안 별도 옵션 없이 일반 채팅/PvP 공통으로 SetAddonOrderAfter를 사용해 MiniTalk를 이름표 앞에 둔다. PvP 말풍선 허용 패치와 가림 방지를 분리했다. SetAddonDepthLayerAndOrder는 같은 레이어의 순서를 바꾸지 않으므로 살아 있는 원래 인접 화면을 다시 조회해 복원한다. 마지막 항목 복원은 즉시 삽입 두 번으로 원래 이웃 관계를 되돌린다. 지역 변경/로그아웃/플러그인 종료 시 이전 상태를 비운다. 가림 방지는 버그 수정으로 기본 적용하며 추가 옵션/설정 필드는 없다. 기본 말풍선 설정은 유지한다. 오버레이/글로벌 주소는 없다.

KR 충돌 수집677A20은 적용된 표시 상태(DrawFlags bit21)도 읽는다. 상점은 표시 변경 직후 갱신에 더해 PostDraw에서 요청된 화면 주소/ID를 검증하고 한 번 더 충돌 목록을 재생성한다. 이전 행 객체가 사라져도 살아 있는 카테고리 풀의 표시 상태는 복원한다. 풀 표시 복원을 끝낸 뒤 현재 스크롤 위치에 맞춰 네이티브 레이아웃을 계산한다. 화면 종료 시 대기 요청을 비우고 dispose에서 공개 IAddonLifecycle 구독을 해제한다.

분석 지점: SetAddonOrderAfter6816A0/인자6816B4, 목록 삽입67AD70, 표시 순서 계산680D50, 레이어·순서 복원67C8E0, 충돌 목록676900/하위677A20(bit조회677ABB). 제품은 설치된 FFCS 함수를 사용하며 주소를 직접 호출하지 않는다. GameDataProbe native-contract는 기존7개에 원본 명령2개를 추가해9개를 대조한다. 게임 SHA/세 모듈 프로필/화면 형태 가드는 완화하지 않았다.

추가 외부 소스 도입 없음. 기존 고정 SimpleTweaksPlugin c039932e40b0c752c09005cc4fdc362b6b786da4의 IncreaseChatBubbleLines를 말풍선 관리 경로 조사에 참고했으며 AGPL-3.0 구현/시그니처/구조체를 복사하지 않았다. 출처와 고정 revision은 DEVELOPMENT.md의 기존 항목을 따른다. MiniTalk/NamePlate 판정과 순서 함수는 로컬 KR 자료에서 별도로 확인했다. 정적 대조를 인게임 화면 성공으로 간주하지 않는다.

0.2.0.3 최종 검수: 교차 레이어는 SetAddonDepthLayer(로컬 KR67C790, 이전 목록 제거67C885)를 먼저 사용하고, SetAddonOrderAfter는 같은 레이어에서만 호출한다. 순서 함수가 레이어 비트를 먼저 바꾸는6816D3–6816FB 경로를 직접 교차 레이어 이동에 사용하지 않는다. null/중복/용량 검사를 보강했고 원본 명령 검사는10개로 늘렸다. 레이어 이동 후 인접 화면을 기준으로 복원하며 인접 화면이 사라졌다면 레이어만 복원한다. 전체 런타임 메타데이터 차이는 기존 배포 보고서와 전체 설명이 일치하며 새10개 참조는 모두 동일하다. 원래 말풍선 제보의 원인은 미확정이며 표시 순서 보정의 실기 검증은 대기다.


## 밝기와 입체감 설정 (2026-11-15)

사용자 승인으로 같은 스모크/펄에 밝기80~120%(기본100)·입체감0~100%(기본50)를 추가했다. 기본 입체감은 이전/무광 마감 중간이다. 설정의 테마/언어 아래 두 슬라이더와 설명/견본/두 값만 복원을 제공하며 좁은 폭은 세로 배치한다. 견본은 로컬 초안으로 그리고 완료 시 기존 Framework ChangeSettings에서 한 번 저장한다. 초기화는 테마/언어·기능을 바꾸지 않는다. Configuration의 선택 필드는 미지정 시100/50로 초기화하며 로드할 때 범위를 제한한다. 관리 화면 전체와 내역에 같은 밝기/입체감을 적용하며 게임 UI 코드는 바꾸지 않았다.

직접 별도→정규 Debug 빌드 경고0/오류0·내장 자료/원본 일치·한영85키와 좁은 영어 큰 글꼴의 실제 Appearance 메서드 오프라인 렌더를 확인했다. 실제 드래그/적용·복원·재로드 후 설정 보존과 게임 UI는 확인 대기다. 테스트 추가/실행·원격 게시는 하지 않았다.


### 파판 UI 비교 후 면 마감 (2026-11-15)

사용자 비교 캡처의 후속 승인으로 스모크/펄 본문·안쪽 면의 푸른 기를 줄이고 제목줄/본문 위쪽7폰트 높이에만 부드러운 밝기를 줬다. 전체 높이의 아래쪽 그림자는 제거하고 버튼 명암 식·밝기/입체감 저장 값·불투명도는 유지했다. 견본을14폰트/문구 폭과1.75프레임 높이로 줄이고 복원 버튼은 넓으면 옆에, 좁으면 아래에 둔다. 세 저장소의 같은 GameTheme.cs를 적용했으며 별도→정규 빌드 경고0/오류0·리소스/내장 자료와 두 테마/좁은 폭·큰 글꼴의 오프라인 렌더를 확인했다. 실제 배경과의 조화·입력/저장/재로드 및 기존 기능 확인은 대기다. 테스트와 원격 게시는 하지 않았다.


### 색조·제목줄·배경 명암 복원 (2026-11-15)

사용자 캡처의 후속 승인에 따라 따뜻한 색조/상단 밝기 수정을 되돌리고 밝기·입체감을 추가한 직전 버전의 공통 팔레트·제목줄·배경/버튼 명암으로 복원했다. 작아진 견본/반응형 복원 버튼, 조절/저장 값과 게임 기능은 유지한다. 별도→정규 빌드 경고0/오류0·리소스/내장 자료 및 두 테마·좁은 큰 글꼴 오프라인 렌더 확인 완료, 실제 게임에서의 조화·입력/저장/재로드는 확인 대기다. 이전 따뜻한 색조 시도 기록은 현재 계약이 아니며 새 실험은 추가하지 않았다. 테스트와 원격 게시는 하지 않았다.


### 배경 투명도 조절 (2026-11-15)

파판 기본 화면이 더 푸르게 보인다는 사용자 정정 후 색조/밝기/입체감은 유지하고 본문 기본 불투명도만95%로 맞췄다. ThemeTransparency 선택 필드(0~50, 기본5)를 같은 슬라이더/설명/체크 견본과 기존 저장 경로에 연결했다. 누락은5, 읽은 값은 범위로 제한하며 드래그 완료 시 한 번 저장한다. 복원 버튼은 밝기100/입체감50/투명도5만 바꾸고 테마/언어·다른 설정은 유지한다. 팝업/내역과 글자/버튼의 선명도, 게임 기능·기존 자료 형식은 유지한다. 직접 별도→정규 빌드 경고0/오류0·리소스/실제 내장 자료·ko 위성 리소스와 기본/최대 투명도·좁은 큰 글꼴의 두 테마 오프라인 렌더를 확인했다. 실제 게임 배경과의 조화·조절/저장/재로드는 대기다. 테스트 추가/실행·원격 게시는 하지 않았다.


### 공통 설정 배치와 실시간 반영 (2026-11-15)

사용자 승인으로 표면 미리보기/체크 무늬를 제거하고 세부 조정은 새 로드 첫 표시에서 접힌다. 세 공통 GameTheme.cs의 설정 제목/상단 내역 버튼·화면 설정/위 라벨·같은 필드 폭/반응형 열·구역 제목을 사용한다. 드래그 초안은 실제 UI Draw 진입부의 ThemeScope에 전달하고 완료 시 기존 경로로 한 번 저장한다. 화면 이탈/외부 복원·프레임 단절 시 오래된 초안은 버린다. 기존 저장 값/형식·색조·기본100/50/5와 게임 기능은 유지한다. 별도→정규 빌드 경고0/오류0·세 프로젝트 리소스/내장 자료·ko 위성 검사와 접힘/펼침·좁은 영어/큰 글꼴의 두 테마 정적 렌더를 확인했다. 실제 드래그 중 변화/저장·재로드와 기존 날짜/게임 기능 확인은 대기다. 테스트 추가/실행·원격 게시는 하지 않았다.


## 최종 로컬 점검 (2026-11-15)

공통 테마 소스는 네임스페이스 외 Fisher/Calendar와 일치한다. 실시간 초안/저장·세부 설정/하위 카드·내역 읽음 경로를 검토하고, 이전 개발본의 내역을 닫아도 더 높은 읽음 버전을 보존하도록 저장 콜백 실행 시점의 값과 비교했다. 개발 후보의 내장 한영/manifest/Markdown에 같은 안내를 추가하고 영어 설치 설명의 내역 버튼 경로도 현행 표현으로 맞췄다. 직접 별도→정규 Debug 빌드 경고0/오류0·한영86키/형식/ko 위성·실제 DLL 내장 자료/원본 일치·참조 검사를 통과했다. 좁은 영어 스모크 내역과 좁은 영어 펄 전체 상세를 정적 렌더했다. 실제 게임 아이콘·입력/팝업/휠·저장/읽음 재로드는 확인 대기다. 네이티브 게임 접근·설정 형식/버전·공개 자료는 변경하지 않았다. 테스트 추가/실행·푸시/배포는 하지 않았다.

## 기능과 세부 설정의 계층 (2026-11-15)

- 사용자 캡처에 따라 전투/상점·입찰/소셜은 기존 팔레트의 넓은 회색 머리말·금빛 세로선으로 구분한다. 음식 기준, 측후/콤보, 감정표현 박자는 각각 부모 기능 아래 들여쓴 배경 패널과 왼쪽 연결선 안에서만 연다. 소셜은 기존과 같은 세부 설정 버튼으로 토글하며 처음에는 닫힌다. 측후 성공/실패·콤보 실패는 하나의 부모 상세 안에서 작은 머리말/옅은 하위 면으로 구분한다. 공통 읽은 내역 버튼은 세 플러그인 모두 업데이트 내역 보기이며 새 업데이트 표시는 유지한다.
- 상세 높이는 현재 폰트/너비·줄바꿈 높이와 같은 측후 카드 높이 계산을 사용한다. 좁은 폭에서는 기존 한 열 아이콘/색상 필드를 유지한다. 상세/하위 카드는 휠을 부모로 전달하며 별도 내부 스크롤을 만들지 않도록 내용에 맞춘다. 새 Child는 종료를 finally로 보장한다. 구성/원래 타이밍0/40/80/120·값/아이콘 ID/색상/기능 활성 정책은 유지하며 게임 접근 코드는 변경하지 않았다.
- 직접 별도→정규 Debug 경고0/오류0, 실제 DLL의 내장 자료/원본·API 참조 일치와 한영86키/형식/ko 위성 리소스를 확인했다. 넓은 스모크의 전체 상세, 좁은 영어 스모크 한 열 카드와 큰 글꼴 펄의 소셜 상세를 오프라인 렌더했다. 실제 게임 아이콘 공간은 오프라인에서 비어 있으며 클릭/팝업/휠·저장 성공을 대신하지 않는다. 제품 테스트 추가/실행·푸시/배포는 하지 않았다.
- 인게임 대기: 각 세부 설정 열기/닫기→부모 기능 아래 패널/세 결과 카드 구분→아이콘 선택/색 변경·취소→상세 위 휠로 전체 설정 스크롤→소셜 박자 선택/재로드 보존. 버튼 문구와 실시간 화면 조절·업데이트 읽음의 기존 확인 대기, 준비 확인/상점/입찰의 게임 UI 보존 확인 대기는 유지한다.

## 제목줄 클릭 영역 수정 (2026-11-15)

공통 테마의 FramePadding.X로 ImGui1.88의 접기·닫기 영역이 서로 겹쳤다. 제목줄 좌우 FramePadding/ItemInnerSpacing을0으로 두고 본문에서만 이전 여백을 적용/종료 시 복원한다. 현재 색조·본문 배치/기능·저장 값·버전은 유지한다. 설치 네이티브의 정적 영역 계측에서 폰트 배율80/100/125/150%의 겹침12/14/18/22px가 모두0px가 됐고 본문 여백은 유지됐다. 세 프로젝트 별도→정규 Debug 경고0/오류0·리소스1140/244/86키와 실제 Tweak 내장 자료/원본·ko 위성, 스모크 설정/큰 글꼴 펄 내역 정적 렌더를 확인했다. 마우스 입력/제품 테스트는 실행하지 않았다. 재로드 뒤 메뉴·접기·X의 강조/클릭이 서로 넘어가지 않고 접기/펼치기·닫기/다시 열기·제목줄 이동이 정상인지 확인 대기다. 기존 실기 대기는 유지하며 푸시/배포는 하지 않았다.
