# 오리 컬렉션 2024–2035

[Blender 원본](DuckCollection.blend) · [Blender 렌더](Lineup.png) · [게임 씬](../../Assets/_Project/Scenes/Main/GameplayScene.unity) · [게임 프리팹](../../Assets/_Project/Prefabs/Ducks/Collection)

기본 프리팹이 참조하는 `Art/RubberDuckModels/Models/RubberDuck.fbx`를 Blender 5.2에서 불러와 같은 비율로 작업했다. 게임의 로컬 정면은 +Z다. 새 오리는 `GameplayScene`의 `Villa Duck Hunt - 35`에 있다. 구형 두 인스턴스와 수집 데이터 참조 1024·1025를 교체했고 다른 씬에서 쓰는 원본은 유지했다.

| ID | 오리 | 게임에서 확인하기 |
|---|---|---|
| 2024 | 코코넛 | 야자수 잎 아래에서 코코넛을 찾는다. 나무에 달린 인스턴스만 처음에 고정된다. |
| 2025 | 잔디 | 연두색 몸통과 작은 새싹이 풀에 섞여 있다. |
| 2026 | 꽃 | 분홍색 몸통과 흰 꽃 장식. |
| 2027 | 돌 | 동굴 안쪽 바위 사이에서 이끼와 광물 무늬를 찾는다. |
| 2028 | 자석 | 4.5m 안의 강철 오리 또는 금속을 조준해 좌클릭한다. 자석이 물체에 직접 닿아도 붙는다. 붙은 오리를 집으면 분리된다. |
| 2029 | 제트 | 좌클릭으로 엔진을 켜고 끈다. 켜면 이동 속도와 던지는 속도가 1.7배가 되며 시점이 완만하게 돈다. 짧게 내려놓을 때는 추진하지 않는다. |
| 2030 | 강철 | 질량 4kg, 운반 속도 0.4배. 들고 있을수록 시야가 흐려지고 22초가 지나면 놓친다. 물에 가라앉아도 수집된다. |
| 2031 | 요리사 | 흰 조리모와 뒤집개. |
| 2032 | 가수 | 헤드폰과 마이크를 갖춘 연보라색 오리. 들고 좌클릭하면 꽥꽥 소리로 〈작은 별〉을 연주한다. 다시 누르거나 내려놓으면 멈춘다. |
| 2033 | 문워크 | 흰 중절모, 검정 재킷과 흰 셔츠가 특징이다. 집으면 세 가지 장난감 소리가 번갈아 나오고 들고 있는 동안 S로 후진할 수 있다. |
| 2034 | 불오리 | 그릴 하부 문을 열고 꺼낸다. 물에 닿으면 불이 꺼지고 검게 그을린다. |
| 2035 | 바텐더 | 해변 바 카운터에 있다. 들고 좌클릭하면 셰이커를 흔든다. |

G로 내려놓는다. 에디터 플레이 중 H로 기존 위치 안내를 열 수 있다. 금속으로 인식해야 하는 새 소품에는 충돌체와 `MagneticSurface`를 붙일 수 있다.

가수는 프로젝트의 `Audio/Effects/duck_2001_02.wav`에서 첫 울음만 잘라 음높이를 조절한다. 선율은 [모차르트 K.265, 1878년 Breitkopf & Härtel 판의 주제](https://vmirror.imslp.org/files/imglnks/usimg/b/b3/IMSLP56885-PMLP55775-Mozart_Werke_Breitkopf_Serie_21_KV265.pdf#page=1) 윗성부를 사용했다.

## 모델 편집

이 폴더의 Blender 원본과 스크립트는 2024–2033을 포함한다. 2034–2035의 모델은 [게임 모델 폴더](../../Assets/_Project/Art/RubberDuckModels/Models)에 있는 `FireDuck.fbx`, `CinderDuck.fbx`, `BartenderDuck.fbx`, `ShakerDuck.fbx`다.

`DuckCollection.blend`의 컬렉션별로 각 소품을 편집할 수 있다. 스크립트에서 원본을 재생성하려면 프로젝트 루트에서 Blender를 실행한다. 이 작업은 같은 폴더의 .blend와 미리보기를 덮어쓰므로 Blender에서 직접 바꾼 내용은 별도 파일로 보관한다.

```powershell
& 'C:/Program Files/Blender Foundation/Blender 5.2/blender.exe' -b --factory-startup --python-exit-code 1 -P output/duck_collection/build.py
```

`designs.py`에 오리별 모델링 코드가 있다. `finish.py`는 게임용 메시를 합치고 색상표 UV를 생성한다. 다시 내보내면 결과물은 `output/duck_collection/export`에 생성된다. 색상표를 바꾸면 FBX 10개와 DuckEnamel.png를 세트로 교체한다. 게임 파일은 `Assets/_Project/Art/RubberDuckModels`의 Models, Textures, Materials 폴더에 있다. Unity 재질은 기본 오리의 Villa Reflective Lit 셰이더를 공유한다.

## 확인 기록

35마리 버전에서는 불오리와 바텐더 오리의 수영장 투척과 점수 등록, 재투척 시 중복 방지, 35/35 완료 이벤트 1회를 플레이 모드에서 확인했다.

Unity 6000.4.0f1의 `script recompile`, `script run`, `editor.playmode start`, `script eval`, `editor.playmode stop`, `console status`로 확인했다. 33개 고유 ID, 10곳의 줍기 광선, 코코넛 획득과 낙하, 자석 부착과 회수, 제트 토글과 불꽃, 강철 침강과 점수, 문워크 방향 제한, 노래와 정지, 내려놓은 후 속도 복구, 33/33 완료 이벤트 1회를 확인했다. 별도 플레이어 빌드는 실행하지 않았다.

작업에 참고한 Unity CLI 문서는 `unity-cli.md`, `diagnostics-maintenance.md`, `integration-advanced.md`, `common-workflows.md`, `playmode-verification-loop.md`다. Unity Pipeline에서는 `unity-pipeline.md`, `connectivity.md`, `commands/` 아래의 `editor-lifecycle-and-observability.md`, `runtime.md`, `scripts.md`, `build-and-compilation.md`, `prefabs.md`, `assets-and-files.md`, `scenes.md`를 참고했다.
