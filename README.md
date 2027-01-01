# Poolrooms URP

타일 복도에서 큰 실내 수영장, 깊은 수조와 수중 통로까지 걷고 헤엄쳐 한 바퀴 도는 1인칭 공간입니다. 이야기도 적도 없습니다. 빛과 물, 울림만 있습니다.

*A walkable, swimmable first-person poolrooms space made with Unity 6.7 URP (DX12). No story, no monsters, just light, water and echo.*

![큰 수영장](Docs/images/shots/B2_west_edge.jpg)

**[Windows용 다운로드와 전체 영상 →](https://github.com/Legerdo/poolrooms-urp/releases/latest)**

## 움직이는 모습

GIF는 모두 배포용 빌드가 고정 경로를 자동으로 걷는 모습을 녹화한 것입니다.

<table>
<tr>
<td width="50%" valign="top"><img src="Docs/images/gif/b_pool_edge.gif" width="100%" alt="풀 가장자리 걷기"><br>풀 가장자리를 옆으로 걷기. 기둥이 화면을 벗어나도 반사가 끊기지 않습니다</td>
<td width="50%" valign="top"><img src="Docs/images/gif/c_dive.gif" width="100%" alt="입수"><br>계단으로 걸어 들어가 잠수</td>
</tr>
<tr>
<td width="50%" valign="top"><img src="Docs/images/gif/c_look_up.gif" width="100%" alt="물속에서 올려다보기"><br>물속에서 올려다본 천장등과 굴절</td>
<td width="50%" valign="top"><img src="Docs/images/gif/b_surfacing.gif" width="100%" alt="수면으로 올라오기"><br>수중 통로를 지나 수면으로</td>
</tr>
<tr>
<td width="50%" valign="top"><img src="Docs/images/gif/a_corridor.gif" width="100%" alt="복도"><br>물이 고인 타일 복도</td>
<td width="50%" valign="top"><img src="Docs/images/shots/B6_water_level.jpg" width="100%" alt="수면 높이에서"><br>수면에 떠서 본 수영장 (정지 화면)</td>
</tr>
</table>

![젖은 타일과 마른 타일](Docs/images/wet_dry.jpg)

물이 고인 곳은 등이 또렷하게, 마른 타일은 흐리게 비칩니다.

## 공간

| 복도 끝 | 큰 수영장 | 꺾인 복도 |
|---|---|---|
| ![](Docs/images/shots/A4_exit.jpg) | ![](Docs/images/shots/B1_reveal.jpg) | ![](Docs/images/shots/A3_bend.jpg) |
| **깊은 수조** | **수조 안** | **수중 통로** |
| ![](Docs/images/shots/C2_tank.jpg) | ![](Docs/images/shots/C4_under.jpg) | ![](Docs/images/shots/C6_tunnel.jpg) |

## 실행

1. [릴리즈](https://github.com/Legerdo/poolrooms-urp/releases/latest)에서 `Poolrooms-v1.0.0-win64.zip`을 받아 압축을 풉니다.
2. `Poolrooms.exe`를 실행합니다. 설치, 인터넷 연결, 계정이 필요 없습니다.

64비트 Windows와 DirectX 12 그래픽카드가 필요합니다. 실행과 성능은 Windows 11, RTX 5080에서만 확인했습니다. 서명되지 않은 프로그램이라 Windows가 경고를 띄울 수 있습니다.

| 조작 | 키 |
|---|---|
| 이동 / 빠르게 | WASD 또는 방향키 / Shift |
| 보기 | 마우스 (게임패드 지원) |
| 물속에서 올라가기 / 내려가기 | Space / Ctrl 또는 C (바라보는 방향으로 헤엄칩니다) |
| 감도·시야각·음량, 끝내기 | Esc |

## 만든 방법

- **물:** 빛이 물속을 지나는 거리만큼 붉은빛부터 흡수합니다. 물속 장면은 굴절 때문에 떠 보이는 눈 위치에서 따로 그려, 난간과 계단이 수면에서 끊기지 않습니다.
- **반사:** 큰 수면은 평면 반사, 바닥은 SSR과 반사 프로브, 벽은 프로브를 씁니다. 같은 경로에서 세 방식을 비교해 골랐습니다.
- **빛:** 라이트맵에 구운 간접광, 움직이는 물체용 APV, GTAO, AgX, 고정 노출을 씁니다.
- **소리:** 발소리, 물소리, 울림을 모두 코드로 합성했습니다. 방마다 잔향이 다르고 벽과 문에 따라 가려집니다. 배경 음악은 없습니다.
- **형태:** 벽, 계단, 수조를 C#으로 생성합니다. 모든 치수가 0.15 m의 배수라 타일 줄눈이 모서리에서 만납니다.

![처음과 최종](Docs/images/before_after.jpg)

왼쪽은 처음 완성한 전체 레벨, 오른쪽은 최종입니다. 왼쪽은 밝은 부분이 잘리는 캡처 오류가 섞여 있어 차이가 실제보다 커 보입니다([설명](Docs/RENDERING_DECISIONS.md#6-잘못된-캡처-비교할-때-주의)).

## 성능

Ryzen 7 9800X3D, RTX 5080, 2560×1440, 업스케일링 없음. 전체 경로를 5분 30초씩 세 번 돈 값입니다.

| | 기준 | 1회 | 2회 | 3회 |
|---|---|---|---|---|
| 평균 FPS | | 406 | 421 | 397 |
| 프레임 시간 P95 (ms) | 16.67 이하 | 3.38 | 3.28 | 3.43 |
| GPU 시간 P95 (ms) | 14 이하 | 2.72 | 2.62 | 2.74 |
| CPU 메인 P95 (ms) | 12 이하 | 1.28 | 1.25 | 1.29 |
| 전용 VRAM 최대 (GiB) | 14 이하 | 1.72 | 1.72 | 1.72 |
| 33.3 ms를 넘은 프레임 | | 0 | 0 | 1 |

가장 느린 프레임은 37.55 ms였고 원인은 확정하지 못했습니다. 사람의 화면·청취 평가와 재부팅 직후 첫 실행은 아직 확인하지 않았습니다. 자세한 내용은 [검증 결과](Docs/VERIFICATION.md)에 있습니다.

## 프로젝트 열기

Unity **6000.7.1f1**로 이 폴더를 열고 `Assets/Pools/Scenes/Poolrooms.unity`를 엽니다. 구운 빛 데이터가 들어 있어 바로 실행됩니다.

<details>
<summary>다시 만들기와 측정 명령</summary>

`Tools/*.sh`는 Git Bash, Unity CLI, 열려 있는 에디터가 필요합니다. 녹화에는 ffmpeg가, 분석에는 Python(numpy, Pillow)이 필요합니다.

| 할 일 | 명령 |
|---|---|
| 레벨 생성 + 최종 베이크 | `bash Tools/bake.sh "Pools.EditorTools.PoolsAssets.Configure(); Pools.EditorTools.PoolsLevel.Build(false)"` 후 `python Tools/make_manifest.py` |
| 고정 시점 19장 | `bash Tools/shots.sh Level Level/새폴더 Planar` |
| EditMode 테스트 | `unity command test run --mode editor --filter Pools.Tests.EditMode --filter-type assembly` |
| PlayMode 테스트 | `bash Tools/playtests.sh` |
| Windows 빌드 | `bash Tools/build.sh` |
| 경로 1회 녹화 (영상+소리) | `powershell -ExecutionPolicy Bypass -File Tools\record.ps1 -Out Captures\Video\planar` |
| README의 GIF | `bash Tools/make_gifs.sh Captures/Video/planar/route.mp4 Docs/images/gif` |
| 성능 1회 측정 (5분) | `powershell -ExecutionPolicy Bypass -File Tools\bench.ps1 -Out Bench\run1 -Seconds 300` |
| 측정값 판정 | `python Tools/analyze_bench.py Bench/run1 Bench/run2 Bench/run3` |
| 텍스처·소리 재생성 | `python Tools/generate_textures.py .`, `python Tools/generate_audio.py .` |

EditMode 테스트 중 `ReferencePhotographsStayOutsideTheProject`는 프로젝트 옆의 `References` 폴더에 있는 참고 사진과 에셋을 대조합니다. 사진은 저작권 때문에 올리지 않았으므로 이 저장소만 받으면 14개 중 이 1개가 실패합니다.

플레이어 옵션: `-poolsRoute` 고정 경로 자동 주행, `-poolsReflection probe|ssr|planar`, `-poolsBench 폴더 -poolsSeconds n -poolsWarmup n`, `-poolsRecord 폴더 -poolsFfmpeg 경로`, `-poolsFps n`.

</details>

## 문서

- [ART_BIBLE](Docs/ART_BIBLE.md): 치수, 참고 이미지 관찰, 색과 빛
- [렌더링 결정](Docs/RENDERING_DECISIONS.md): 반사·굴절 비교, 실제 패스 순서, 고친 결함과 재현 방법
- [검증 결과](Docs/VERIFICATION.md): 테스트, 성능 측정표, 확인하지 않은 항목
- [ASSET_MANIFEST.csv](ASSET_MANIFEST.csv): 에셋별 출처, 라이선스, 해시

## 출처와 권리

- 콘크리트 표면에 [ambientCG](https://ambientcg.com)의 CC0 1.0 텍스처(Concrete034)를 썼습니다. 타일을 포함한 나머지 텍스처, 소리, 형태는 이 프로젝트에서 코드로 만들었습니다.
- POOLS의 공식 스크린샷은 분위기를 관찰하는 데만 썼고, 저장소와 빌드에 들어 있지 않습니다. 이 프로젝트는 POOLS 및 그 제작사와 관계가 없습니다.
- 이 저장소의 코드와 자체 제작 에셋에는 아직 오픈소스 라이선스를 정하지 않았습니다.
