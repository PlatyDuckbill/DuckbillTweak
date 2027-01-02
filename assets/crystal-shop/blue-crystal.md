# 푸른 크리스탈과 오리너구리

2027-01-02 · 확장 0.3.1. 툴바 아이콘은 면을 나눠 칠한 세로형 푸른 크리스탈만 사용한다. 마스코트가 든 결정은 세로로 길고 흰빛이 돈다. 마스코트는 DuckbillFisher·Dock·BattleTrace·Tweak 아이콘의 부리, 눈매, 가슴 무늬, 체형에 맞춰 벡터로 다시 그렸다. 팔은 짧게 그려 작은 두 앞발이 몸 가장자리에서 바로 나와 결정 옆을 잡는다. 부리는 윗면이 솟고 끝이 넓고 납작하며 아래에 밝은 띠가 있다. 16·24px에서는 면을 6개로 줄이고 선을 굵게 했다. [크기별 미리보기](blue-crystal-preview.png)

[어머니크리스탈 참고 화면](https://ffxiv.consolegameswiki.com/mediawiki/index.php?title=File:The_mothercrystal_render.png&oldid=490963)은 위키의 2022-12-05 판이다. SQUARE ENIX 저작물로 위키의 사용 허가는 제3자에게 적용되지 않는다. 길쭉한 형태와 파란 발광색을 참고해 별도 벡터 도형을 작성했고, 참고 이미지와 게임 그래픽은 배포 파일에 포함하지 않았다.

[툴바 크리스탈](crystal-icon.cjs), [결정](mother-crystal.cjs), [마스코트](platypus.cjs)는 소스에서 SVG로 조합한다. Node.js 24.22.1과 [sharp 0.35.5](https://github.com/lovell/sharp/tree/v0.35.5)로 저장소 루트에서 `node assets/crystal-shop/render-blue-crystal.cjs`를 실행하면 툴바용 PNG 6개, 관리 화면용 `mascot.svg`, 미리보기를 생성한다. sharp는 Apache-2.0 라이선스의 제작 도구다. ZIP에는 확장에 쓰는 PNG와 `mascot.svg`만 포함한다.
