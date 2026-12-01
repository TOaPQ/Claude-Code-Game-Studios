# 모델 참고 자료

> PROTOTYPE - NOT FOR PRODUCTION

`make_models.py`가 만드는 기계, 선반, 동전은 아래 사진을 보고 모양을 잡았습니다.

- 사진은 전부 위키미디어 공용(Wikimedia Commons)에 있는 것이고, **브라우저로 열어 보기만 했습니다.** 파일로 내려받지 않았고, 이 저장소에 넣거나 다시 배포하지 않았습니다. 텍스처나 모델로 쓴 것도 없습니다. 모양, 비례, 재질, 조명을 눈으로 보고 블렌더 스크립트로 새로 만들었습니다.
- 아래 16장이 실제로 본 전부입니다(2026-11-30). 제조사 제품 페이지는 보지 않았습니다.
- 작가와 라이선스는 공용의 파일 정보에 적힌 대로 옮겼습니다.
- **못이 박힌 뒤판은 16장 어디에도 보이지 않았습니다.** 그래서 만들지 않았습니다.
- CC0 텍스처나 HDRI 같은 외부 에셋은 쓰지 않았습니다.

## 기계 (M1~M12)

| 번호 | 페이지 | 작가 · 라이선스 | 여기서 가져온 것 |
|---|---|---|---|
| M1 | [Arcade Coin Pusher, detail](https://commons.wikimedia.org/wiki/File:Arcade_Coin_Pusher,_detail.jpg) | 작가 표기 없음 · CC BY-SA 2.0 | 뒤판이 통째로 인쇄 그림이라는 점, 옆벽이 거울이라 동전이 비친다는 점, 앞쪽 양 귀퉁이의 "LOSE" 칸(옆 틈), 유리와 크롬 틀. → 뒤판 인쇄 판과 햇살 무늬, 옆벽 거울판, 줄무늬 옆 틈 |
| M2 | [HK Dragon Centre Sky Fantasia Coins](https://commons.wikimedia.org/wiki/File:HK_Dragon_Centre_Sky_Fantasia_Coins.JPG) | KamTANGO · CC BY-SA 3.0 | 판 바닥이 펠트가 아니라 검고 반들거리는 판이라는 점, 은색 토큰이 거울이 아니라 뿌연 광택이라는 점, 동전이 모서리로 서서 기대는 모습. → 판 바닥을 어두운 광택판으로, 은화를 새틴 니켈로 |
| M3 | [2p coins on pusher at Butlins, Minehead 2009](https://commons.wikimedia.org/wiki/File:2p_coins_on_pusher_at_Butlins,_Minehead_2009.jpg) | Tk420 · CC BY 3.0 | 위 선반 앞의 투명 아크릴 가림판과 받침쇠, 두꺼운 성형 테두리, 판 앞의 어두운 턱. → 투입구 앞 아크릴 가림판과 받침쇠 |
| M4 | [Coin pusher 2](https://commons.wikimedia.org/wiki/File:Coin_pusher_2.jpg) | Tiia Monto · CC BY-SA 3.0 | 양옆의 색 줄무늬 띠(옆으로 빠지는 길), 판 앞 아래의 거울 같은 금속면, 고르게 퍼진 밝은 조명. → 옆 틈 바닥 줄무늬, 받침 통 뒷벽 금속판 |
| M5 | [Coin pusher 5](https://commons.wikimedia.org/wiki/File:Coin_pusher_5.jpg) | Tiia Monto · CC BY-SA 3.0 | 구멍이 줄지어 뚫린 알루미늄 레일, 뒤판 아래의 그림 타일 줄과 빨간 숫자 표시기, 노란 인쇄 테두리. → 옆벽 위 알루미늄 레일(구멍), 그림 타일 줄, 숫자판, 판 바닥 노란 테두리 |
| M6 | [Coins pusher 3](https://commons.wikimedia.org/wiki/File:Coins_pusher_3.jpg) | Tiia Monto · CC BY-SA 3.0 | 옆판의 별 무늬 인쇄, 붉은 인쇄 바닥. → 인쇄 판 색(보라, 빨강) |
| M7 | [Tropicana coin pusher](https://commons.wikimedia.org/wiki/File:Tropicana_coin_pusher.jpg) | Tiia Monto · CC BY-SA 3.0 | 기계 전체 모습: 빨간 받침대와 그 앞의 지급구, 비스듬한 유리, 전구가 둘린 간판. → 받침대 앞 지급구 두 개, 간판 전구 |
| M8 | [Coin pusher 4](https://commons.wikimedia.org/wiki/File:Coin_pusher_4.jpg) | Tiia Monto · CC BY-SA 3.0 | M5와 같은 기계의 다른 쪽: 알루미늄 레일의 구멍 간격, 크롬 투입 장치. → 레일 구멍 크기와 간격 |
| M9 | [Fantasic Fever3 pusher](https://commons.wikimedia.org/wiki/File:Fantasic_Fever3_pusher.jpg) | TECHNO-INSPECTOR · CC BY-SA 4.0 | 메달 게임기: 어두운 광택 선반, 홈이 난 투명 가림판, 은색과 청동색 메달의 테두리. → 선반 윗면 광택, 가림판 |
| M10 | [Coin pushers, St Annes Pier, Lytham St Annes](https://commons.wikimedia.org/wiki/File:Coin_pushers,_St_Annes_Pier,_Lytham_St_Annes_-_geograph.org.uk_-_5353823.jpg) | Matt Harrop · CC BY-SA 2.0 | 사람 키와 견준 기계 비례, 유리 위쪽의 투입구 판, 각진 조명 간판. → 받침대 앞 동전문(투입구) |
| M11 | [Galaxy Hunter coin pusher](https://commons.wikimedia.org/wiki/File:Galaxy_Hunter_coin_pusher.jpg) | Reconrabbit · CC BY 4.0 | 검은 틀 기둥에 유리를 끼운 윗부분, 뒤판의 큰 원판과 그 뒤 햇살 무늬, 모양을 낸 간판, 판 앞 아래의 LED 띠, 버튼이 있는 앞판. → 검은 틀 기둥과 윗난간, 햇살 무늬, 둥근 왕관 간판, 버튼 |
| M12 | [Castlevania Marble of Souls Danbury R1](https://commons.wikimedia.org/wiki/File:Castlevania_Marble_of_Souls_Danbury_R1.jpg) | Reconrabbit · CC0 | 앞 기둥을 따라 올라가는 LED 띠, 아래 앞판의 동전문과 불 들어오는 버튼, 받침대. → 기둥 LED 띠, 동전문과 버튼, 걸레받이와 발 |

## 토큰 (T1~T4)

| 번호 | 페이지 | 작가 · 라이선스 | 여기서 가져온 것 |
|---|---|---|---|
| T1 | [Arcade Game Tokens](https://commons.wikimedia.org/wiki/File:Arcade_Game_Tokens_(36626399233).jpg) | Lisa Zins · CC BY 2.0 | 민무늬 솟은 테두리, 테두리 바로 안쪽의 방사형 눈금 고리, 살짝 꺼진 바탕, 가운데 돋을새김. 닳은 황동의 뿌연 광택. → 동전 단면, 눈금 고리, 금속 광택을 낮춘 것 |
| T2 | [Sega Coins](https://commons.wikimedia.org/wiki/File:Sega_Coins_(4515835242).jpg) | Stephen Hynds · CC BY-SA 2.0 | 은색과 금색 토큰의 눈금 고리, 굵은 글자 돋을새김의 비스듬한 옆면. → 글자 옆면을 비스듬히 깎은 것, 은화 색 |
| T3 | [Space Coin](https://commons.wikimedia.org/wiki/File:Space_Coin_(5636702538).jpg) | Dave Ginsberg · CC BY 2.0 | 테두리 안쪽 장식 고리의 폭과 테두리 두께의 비례. → 테두리와 고리 폭 |
| T4 | [The Wizard of Oz Coin Pusher Chips](https://commons.wikimedia.org/wiki/File:The_Wizard_of_Oz_Coin_Pusher_Chips.jpg) | TaurusEmerald · CC BY-SA 4.0 | 푸셔 전용 칩은 색 플라스틱에 금박 그림이라는 점. → 특수 동전(씨앗, 물, 토끼 등)을 색 플라스틱 몸통에 금박 글자로 |

## 사진대로 하지 않은 것

- **물리에 쓰는 모양은 그대로입니다.** 판, 옆벽, 옆 틈, 선반, 받침 통의 치수와 위치는 `Data.cs`의 값이고 충돌체는 코드가 만듭니다. 사진의 기계는 옆벽이 앞으로 좁아지거나 대각선 레일이 있지만(M1, M3, M5) 그렇게 바꾸지 않았습니다.
- 앞 유리는 달지 않았습니다. 카메라와 판 사이에 놓이기 때문입니다. 지붕도 같은 이유로 없습니다.
- 받침 통은 실물처럼 닫힌 지급구가 아니라 열린 통입니다. 떨어진 동전이 쌓이는 것을 보여 주려는 것입니다. 지급구는 받침대 앞에 장식으로만 있습니다.
- 룰렛 원판은 M11에서 "뒤판에 큰 원판이 있다"는 것만 확인했고 모양은 그대로 두었습니다.
- 동전의 그림은 실물처럼 그림 돋을새김이 아니라 게임에서 쓰는 숫자와 한글 한 글자입니다.
