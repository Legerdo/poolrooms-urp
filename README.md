# Poolrooms URP

Unity 6.7 URP로 구현한 1인칭 풀룸 탐험 프로젝트. 타일 복도, 실내 수영장, 깊은 수조와 수중 통로를 걷거나 헤엄칠 수 있습니다.

*First-person poolrooms exploration in Unity 6.7 URP with walking and swimming.*

[Windows 다운로드](https://github.com/Legerdo/poolrooms-urp/releases/latest) · [MIT License](LICENSE)

![Poolrooms](Docs/images/shots/B2_west_edge.jpg)

## Features

- 1인칭 이동, 수영 및 잠수
- 평면 반사, SSR, 반사 프로브 및 수중 굴절
- 베이크 조명, APV, GTAO 및 AgX 톤매핑
- 절차적 타일·계단·수조 생성
- 합성 환경음, 공간 잔향 및 차폐

## Gameplay

<table>
<tr>
<td width="50%"><img src="Docs/images/gif/b_pool_edge.gif" width="100%" alt="Poolside"><br>풀 가장자리</td>
<td width="50%"><img src="Docs/images/gif/c_dive.gif" width="100%" alt="Diving"><br>잠수</td>
</tr>
<tr>
<td width="50%"><img src="Docs/images/gif/c_look_up.gif" width="100%" alt="Underwater"><br>수중 시점</td>
<td width="50%"><img src="Docs/images/gif/b_surfacing.gif" width="100%" alt="Surfacing"><br>수면으로 이동</td>
</tr>
</table>

| 복도 | 수영장 | 깊은 수조 |
|:---:|:---:|:---:|
| ![](Docs/images/shots/A4_exit.jpg) | ![](Docs/images/shots/B1_reveal.jpg) | ![](Docs/images/shots/C2_tank.jpg) |

## Run

1. [Releases](https://github.com/Legerdo/poolrooms-urp/releases/latest)에서 Windows ZIP 다운로드
2. 압축 해제 후 `Poolrooms.exe` 실행

Windows x64 및 DirectX 12 지원 GPU가 필요합니다. 미서명 실행 파일은 Windows 보안 경고가 표시될 수 있습니다.

| 조작 | 입력 |
|---|---|
| 이동 / 달리기 | WASD 또는 방향키 / Shift |
| 시점 | 마우스 (게임패드 지원) |
| 수영 상승 / 하강 | Space / Ctrl 또는 C |
| 설정 및 종료 | Esc |

## Development

- Unity **6000.7.1f1**, URP 17.7.0
- 시작 씬: `Assets/Pools/Scenes/Poolrooms.unity`
- 빌드 및 테스트: `Tools/`
- 외부 참고 사진을 대조하는 EditMode 테스트 1개는 참고 사진 없이 실행하면 실패합니다.

## Performance

Ryzen 7 9800X3D / RTX 5080 / 2560×1440 / 업스케일링 없음. 고정 경로 3회 측정.

| 항목 | 측정값 |
|---|---:|
| 평균 FPS | 397–421 |
| 프레임 시간 P95 | 3.28–3.43 ms |
| GPU 시간 P95 | 2.62–2.74 ms |
| 최대 전용 VRAM | 1.72 GiB |

측정 환경 및 상세 결과: [Verification](Docs/VERIFICATION.md)

## Documentation

- [Art direction](Docs/ART_BIBLE.md)
- [Rendering](Docs/RENDERING_DECISIONS.md)
- [Verification](Docs/VERIFICATION.md)
- [Asset manifest](ASSET_MANIFEST.csv)

## License

프로젝트의 코드와 자체 제작 에셋은 [MIT License](LICENSE)로 배포합니다.

[ambientCG Concrete034](https://ambientcg.com/view?id=Concrete034) 텍스처는 CC0 1.0입니다. Unity 및 기타 외부 의존성에는 각각의 라이선스가 적용됩니다.

POOLS와는 별개의 프로젝트이며, 원작의 참고 이미지 및 에셋은 포함하지 않습니다.
