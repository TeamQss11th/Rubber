# Rubber 모던 빌라 낮 조명과 재질 분석

## 요약

당장 효과가 가장 클 작업은 **풀사이드 선베드의 환경 반사와 표면별 Smoothness를 복원하는 것**이다. 빌라에 실제 배치된 `Lounger`는 컬러와 노멀 텍스처가 있지만 재질에서 환경 반사가 꺼져 있고 Smoothness가 0이다. 이 상태에서는 조명을 강하게 해도 천·프레임·모서리의 하이라이트가 제대로 구분되기 어렵다.

해변 낮 장면은 태양의 직접광, 하늘과 주변 표면의 간접광, 재질에 따라 달라지는 반사를 함께 맞춰야 한다. 장면 전체에서 석재와 물의 대비를 먼저 잡고, 같은 조명 아래에서 소품의 재질을 판별한다.

## 레퍼런스와 확인 범위

이번에 전달된 유튜브 링크의 시작점은 6:08:29다. 재생과 프레임 추출에 실패해 해당 영상의 전체 장면이나 특정 시각을 직접 확인하지 못했다. 아래 레퍼런스 관찰은 **이전에 분석한 별도 영상 기록과 Placid Plastic Duck Simulator 공개 이미지**를 사용한다. 원작의 광원 개수, GI 방식, 그림자 필터, 수면 반사 구현은 공개 화면에서 확정할 수 없다. [새 영상](https://www.youtube.com/watch?v=f7A7hFz40YU&t=22109s) · [기존 분석 영상](https://www.youtube.com/watch?v=PBwfOoNpiN8) · [기존 작업 기록](VillaShadingDirection.md)

| 관찰 대상 | 화면에서 확인할 시각적 특징 | Rubber에서 재현할 항목 |
| --- | --- | --- |
| 해안 데크와 낮 수영장 | 기존 영상 기록의 04:58과 39:51. 넓은 데크와 벽은 밝고 낮은 채도를 가지며 청록 수영장, 잔디, 오리가 또렷하게 분리된다. 공개 풀사이드 사진에서도 햇빛을 받는 바닥과 물속 디테일이 함께 읽힌다. | 중립에 가까운 따뜻한 태양, 약간 차가운 하늘광, 낮은 채도의 석재와 일관된 노출. [낮 스크린샷을 볼 수 있는 Steam 페이지](https://store.steampowered.com/app/1999360/Placid_Plastic_Duck_Simulator/) |
| 의자와 소품 | 공개 PlayStation 이미지의 의자는 밝은 나무 프레임과 줄무늬 천이 구분된다. 소품을 쉽게 읽을 수 있는 이유에는 반사 외에 색의 분리, 시트의 실루엣과 프레임 구조도 포함된다. | 선베드 천과 프레임을 한 재질 안에서 마스크로 분리하고 봉제선·베벨이 빛에 반응하게 한다. [PlayStation 공개 이미지](https://image.api.playstation.com/vulcan/ap/rnd/202509/1714/e0c8753cec31315e579b40f8592a930108a96341a0754f2f.jpg) |
| 수중 벽과 계단 | 기존 영상 기록의 29:53. 물결이 있어도 줄눈과 계단 끝을 읽을 수 있다. 공개 수영장 이미지에서도 빛이 밝은 면과 수중 구조에 각각 남는다. | 타일과 줄눈, 풀 테두리 석재의 거칠기를 다르게 잡고, 수면 아래 투과와 굴절을 따로 조정한다. [PlayStation 공개 이미지](https://image.api.playstation.com/vulcan/ap/rnd/202412/1911/426f91383a89b7210e014976ad434dbba06fa6125ec28333.jpg) |
| 그림자와 야간 | 기존 영상의 09:57 및 24:54 기록에는 따뜻한 건물 조명과 차가운 풀 조명의 분리가 있다. 공개 정지 화면으로 판단할 수 있는 품질은 경계와 접지감까지다. 움직임 중 캐스케이드 전환, 깜박임, 블러 폭은 직접 확인해야 한다. | 낮에는 짧고 형태가 읽히는 그림자와 밝은 그늘을 만들고, 야간은 별도 조건에서 기존 대비가 유지되는지 검증한다. [Steam 공개 이미지](https://shared.fastly.steamstatic.com/store_item_assets/steam/apps/1999360/ss_7445acfb508c61c0d07617a8e3d458d601625198.1920x1080.jpg) |

## 1. 의자가 찰흙처럼 보이는 이유와 해결 순서

빌라 복제 씬에서 원본 프리팹 직접 참조를 세면 `Lounger` 6개, `DiningChair` 6개, `DiningChairB Variant` 12개, `GardenChair` 2개가 나온다. 이름이 비슷한 `LoungeChair`는 이 씬에 직접 참조되지 않는다. 현재 F7은 벽·바닥·소파·풀 타일·난간만 바꾸므로 선베드와 식탁 의자는 기존 재질을 계속 사용한다. [테스트 씬](../Assets/_Project/Scenes/Test/ModernVillaShadingPreview.unity)

| 항목 | 프로젝트에서 확인한 상태 | 첫 실험 |
| --- | --- | --- |
| 선베드 `mv_Lounger` | URP Lit, Base Map·Normal Map·Metallic Map 연결. `_EnvironmentReflections=0`, `_Smoothness=0`. 현재 URP Lit은 맵의 알파에 Smoothness 값을 곱한다. | 테스트 머티리얼에 환경 반사를 켜고, 동일 구도에서 `Smoothness`만 바꾼 화면을 먼저 찍는다. 천과 프레임이 함께 광택을 얻으면 다음 단계에서 마스크로 분리한다. [재질](../Assets/Modern%20Villa/Materials/mv_Lounger.mat) |
| 선베드 원본 `mv_lounger_s.png` | 2048×2048의 전체를 12픽셀 간격으로 샘플링했을 때 알파가 모두 255였다. RGB는 그레이스케일이며 값이 달라진다. 원래 RGB의 용도가 매끈함인지 반사 강도인지는 UV 영역과 에셋 작업 파일을 확인해야 한다. | UV별로 천·목재·프레임을 확인한다. 알파가 일정하므로 이 맵을 URP의 Smoothness 채널에 그대로 넣으면 재질별 광택 차이를 얻기 어렵다. 검증한 RGB를 재매핑하거나 Roughness/Material ID 마스크를 제작한다. |
| 의자 `mv_Dining_furniture`와 정자 `mv_pavillon_furniture` | 환경 반사 꺼짐과 Smoothness 0이 동일하다. | 선베드에서 검증한 재질 분리 방식을 각각에 적용한다. 에셋별 UV와 재질 종류를 확인한다. |

재질마다 달라지는 것은 밝기뿐 아니라 반사 모양이다. **Normal Map**은 직조·나뭇결·요철에서 하이라이트가 흔들리는 방향을 정하고, **Smoothness**는 하이라이트의 폭을 정한다. **Metallic**은 노출 금속에만 사용한다. 표면에 페인트나 코팅이 보이는 프레임은 비금속값부터 시작한다. 천과 스티치의 실루엣이나 프레임의 큰 모서리 면이 빠졌다면 그 디테일은 별도의 아트 작업으로 기록한다. [URP Lit Shader Graph 블록](https://docs.unity3d.com/kr/current/Manual/urp/prebuilt-shader-graphs-urp-lit.html)

| 실제 재질 후보 | Smoothness 1차 범위 | 세부 조정 |
| --- | ---: | --- |
| 직조 천과 쿠션 | 0.12–0.28 | 잔 결은 약한 Detail Normal. 바느질선·접힌 부분은 Base Color와 Normal에 담고, 천이 넓게 젖은 것처럼 보이지 않게 한다. |
| 목재 또는 도장 프레임 | 0.30–0.50 | 나뭇결에 따라 광택을 조금 바꾼다. 도장 표면은 각이 빛을 받을 때 프레임의 굴곡이 읽혀야 한다. |
| 실제 노출 금속 | 0.50–0.70 | 환경 반사가 들어온 상태에서 Metallic을 올린다. 브러시 결은 실제 사용되는 프레임에만 시험한다. |
| 외벽·데크·풀 테두리 석재 | 0.12–0.28 | 낮은 노멀 강도와 넓은 반사로 결을 남긴다. 큰 벽의 태양 림라이트는 0을 유지한다. |
| 청록 세라믹 / 줄눈 | 0.50–0.70 / 0.10–0.25 | 현재 `Pool Tile Mask`로 두 표면의 반사를 나눈다. 경계나 밉맵에서 색 기반 마스크가 무너지면 전용 텍스처 마스크로 전환한다. |

수치는 일차 비교 후보이며 영상에서 추출한 값이 아니다. Shader Graph의 공통 Metallic/Smoothness/AO 마스크를 추가할 때 URP Lit의 R/G/A 관례를 따르면 기존 재질과 옮기기 쉽다. UV와 채널이 검증된 재질부터 추가하고, 기존 재질은 맵 미할당 시 현재 속성값으로 동작하게 한다. 지금의 `VillaSunRim`은 태양 방향에 반응하는 얇은 강조로 사용한다. 기본 입체감과 하늘·건물의 반사는 URP Lit 응답으로 만든다. [채널 패킹](https://docs.unity3d.com/6000.0/Documentation/Manual/urp/shaders-in-universalrp-channel-packed-texture.html) · [현재 Shader Graph](../Assets/_Project/Art/Shaders/ShaderGraph/Villa%20Surface%20Lit.shadergraph)

## 2. 환경 반사와 해변 햇빛

- **환경 반사의 실제 입력부터 확인한다.** PC URP에서 Reflection Probe Blending, Box Projection, Reflection Probe Atlas가 켜져 있다. 복제 씬의 Reflection Probe 8개 중 `m_CustomBakedTexture`에 큐브맵이 명시된 것은 2개이고, 개별 Probe의 Box Projection은 8개 모두 꺼져 있다. 이 값만으로 런타임에 실제 어느 큐브맵을 샘플링하는지는 확정할 수 없다. 풀사이드 선베드의 Renderer 설정과 Probe 영향 범위, 밝은 하늘과 벽이 큐브맵에 있는지 에디터에서 확인한다. [Reflection Probes in URP](https://docs.unity.com/en-us/engine/6000.0/manual/lighting-overview/lighting/reflection-probes/introduction)
- **풀사이드와 처마 아래의 반사를 구분한다.** 풀사이드에는 하늘과 밝은 석재가 있는 테스트용 정적 HDR 큐브맵을 하나 적용해서 A/B 한다. 지붕이나 벽이 가까운 구역은 별도 작은 Probe로 벽 반사 위치와 전환을 확인한다. Box Projection은 가까운 벽이 반사되는 구역부터 비교한다. 기존 `VillaTimeOfDay`는 반사 강도를 시간에 따라 바꾸므로, 시간에 따라 큐브맵 내용 자체가 빗나가는지는 낮 장면을 검증한 뒤 확인한다. [Box Projection](https://docs.unity3d.com/6000.4/Documentation/ScriptReference/ReflectionProbe-boxProjection.html) · [VillaTimeOfDay](../Assets/_Project/Scripts/World/VillaTimeOfDay.cs)
- **직사광은 해변의 한낮 방향을 유지한다.** 복제 씬 정오 설정은 고도 65°, 강도 1.2, RGB 1 / 0.96 / 0.88이며 별도 Showroom의 맑은 낮 프리셋은 57°, 5900 K, 강도 1.45다. 비교는 57–65°와 중립에 가까운 따뜻한 백색에서 시작한다. 강도를 조절하면서 흰 벽의 결, 눈에 띄는 물 반사, 오리의 노랑이 각각 살아 있는지 확인한다. 태양 RGB 틴트와 색온도를 둘 다 따뜻하게 설정하면 주황 성분이 겹치기 쉬우므로 한 가지 색 제어로 비교한다.
- **그늘에 들어오는 빛의 방향과 색을 만든다.** 차분한 하늘광으로 그늘의 위쪽을, 밝은 모래색 데크에서 반사되는 간접광으로 그늘의 아래쪽과 벽의 밑면을 살린다. 빌라 복제 씬은 기존 라이트맵과 APV를 이미 사용하므로, 태양을 돌려 보는 실험과 새 태양·환경으로 간접광을 베이크하는 실험을 각각 검증한다. 정적 벽과 풀 구조는 라이트맵, 움직이는 오리와 소품은 APV에서 그늘의 밝기와 색이 이어지는지 확인한다. 바뀐 태양과 기존 베이크의 밝은 패턴이 모순되면 최종 프리셋을 같은 낮 조명으로 다시 베이크한다. [Unity Light Modes](https://docs.unity.com/en-us/engine/6000.3/manual/lighting-overview/lighting-light-sources/components/configuring/light-modes/introduction)
- **카메라의 톤매핑과 노출은 비교 중 고정한다.** 중립적인 톤매핑을 비교 기준으로 잡고, 흰 외벽과 태양이 비친 영역에 색과 명도 차가 유지되는지 확인한다. 재질의 `Exposure`는 텍스처 중간톤, 톤매핑은 최종 HDR 화면, 태양 강도는 빛 자체에 쓰인다. 세 설정을 한 번에 움직이면 원인을 분리하기 어렵다. [URP TonemappingMode](https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@15.0/api/UnityEngine.Rendering.Universal.TonemappingMode.html)

## 3. 좋은 그림자를 판별하는 기준

PC URP는 주광원 Shadow Atlas 2048, 캐스케이드 4개, Shadow Distance 50 m, Soft Shadows High다. 빌라가 손전등처럼 보이는 문제는 이 설정에서 해상도를 올리는 것만으로 해결하기 어렵다. 화면에 겹친 두 종류의 어둠을 따로 확인한다.

1. 난간·의자 다리처럼 바닥에 붙는 부분은 접점이 또렷해야 한다. 접점에 틈이 있거나 선베드가 떠 보일 때는 높은 해상도로 바꾸기 전에 Normal Bias와 Depth Bias를 하나씩 점검한다. 값을 지나치게 줄이면 표면에 줄무늬형 자기 그림자가 생길 수 있다.
2. 파라솔·처마의 넓은 그림자는 외곽이 완만하고 내부 재질이 읽혀야 한다. 이 중 경계는 실시간 그림자 필터와 캐스케이드, 그 안의 밝기와 색은 주로 간접광에 의존한다. 고정 구도에서 그림자 해상도보다 거리·분할 범위를 먼저 조절하고, 이동 중 그림자가 튀는지 확인한다.
3. 풀 벽의 곡면과 물가 경계는 햇빛과 그늘 사이에 밝기 단계가 있어야 한다. 벽 전체를 밝게 밀면 난간·계단의 깊이감이 줄어든다. 라이트맵에 얼룩이나 빛샘이 보이면 조명 값을 더 올리기 전에 UV, 베이크 해상도, 벽 두께와 APV 누출을 확인한다. [URP 그림자 문제 해결](https://docs.unity.com/en-us/engine/6000.0/manual/lighting-overview/lighting/shadows-in-urp/shadows-troubleshooting-urp) · [Shadow Cascades](https://docs.unity3d.com/6000.4/Documentation/Manual/shadow-cascades.html) · [URP Asset 설정](https://docs.unity.cn/Components/urp/universalrp-asset.html)

## 4. 수영장 벽이 밝고 부드럽게 보이는 조건

- **수면 위 석재와 수면 아래 타일을 따로 본다.** 물을 숨긴 비교에서 타일 자체의 채도, 줄눈, 벽과 바닥의 간접광이 먼저 읽혀야 한다. 풀 가장자리 석재에는 넓고 약한 반사를, 유약 타일에는 상대적으로 좁은 반사를 둔다. 빛띠가 수영장 벽 전체를 따라가면 `Sun Rim`의 폭과 타일 마스크를 낮춘다.
- **얕은 쪽은 투과를 남기고 깊은 쪽은 색을 쌓는다.** 기존 수면 셰이더는 Scene Depth를 사용해 깊이 착색과 흡수, 굴절, 프레넬, 환경 반사, 태양 하이라이트를 계산한다. 기존 노브로 흡수와 굴절을 한 번에 하나씩 낮춰 타일과 계단을 먼저 정리한다. 위에서 봤을 때 계단과 줄눈이 보이고, 낮은 각도에서만 하늘과 주변 반사가 더 강해지는지 확인한다.
- **카우스틱은 물속에 햇빛 흔들림이 필요한 경우에만 추가한다.** 타일이 읽힌 뒤 얕고 태양이 비치는 영역에 작은 물결빛을 시험한다. 물 아래 마스크와 깊이 감쇠가 있어야 데크, 실내 벽, 짙은 그림자까지 같은 무늬가 번지지 않는다. 전체 화면 블룸은 수면 경계와 흰 벽의 텍스처가 확인된 뒤 다룬다. [수면 셰이더](../Assets/_Project/Scripts/World/VillaPoolWater.shader)

## 구현 및 검증 순서

1. **선베드 한 종류를 먼저 완성한다.** 같은 수영장 카메라와 정오 조명에서 원본, 환경 반사 복원, 천·프레임 마스크 추가를 순서대로 비교한다. 선베드 옆면, 쿠션과 프레임의 접합부, 다리 아래 그림자를 각각 본다.
2. **데크와 처마를 함께 찍고 햇빛과 간접광을 맞춘다.** 노출을 고정한 채 밝은 외벽과 어두운 외벽의 재질이 같은 물체로 읽혀야 한다. 데크 위 오리가 배경보다 먼저 보이고, 그늘 속 소품의 색과 형태가 남아 있어야 한다.
3. **시점을 세 개로 고정해 풀을 검증한다.** 데크 높이에서는 물과 벽이 구분되고, 수면 가까이에서는 반사가 증가하며, 내려다볼 때는 줄눈과 수중 계단의 단차가 보이는지 확인한다. 마지막에 낮에서 밤으로 넘어갈 때 외벽과 수면이 과하게 빛나지 않는지 확인한다.
4. **프레임 비용을 기록한다.** 기존 F9 벤치마크의 두 구도와 동일한 해상도에서 GPU 시간·프레임 시간 p95를 함께 비교한다. 공통 마스크나 디테일 샘플은 필요한 재질에만 넣고, 반사 Probe는 정적 캡처부터 검증한다. 물을 별도 카메라로 다시 렌더하는 평면 반사는 기존 반사가 기준을 충족하지 못할 때 부하를 별도로 측정한다. [렌더링 벤치마크](VillaRenderBenchmark.md)

보고서는 `feature/villa-surface-shading`의 빌라 테스트 자산과 공개 레퍼런스를 대조한 결과다. 새 영상의 프레임과 현재 변경 상태의 Game 뷰는 이 보고서에서 직접 검증하지 못했다.
