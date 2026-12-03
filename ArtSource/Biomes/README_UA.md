# Набір біомів — партія 1 (Claude, 2026-12-02, зроблено в хмарі без ПК)

Усе оригінальне, згенероване скриптами (Blender 5.3 як Python-модуль `bpy` + numpy). Нічого не взято з PEAK чи інших ігор.
Дизайн світу: `docs/design/WORLD_7_BIOMES_UA.md`.

## Як перезібрати
```
python paint_textures.py ../../Assets/World/Biomes/Textures     # мальовані текстури (~40 с)
python biome_kit.py ../..                                         # моделі + FBX + BiomeKit_Batch1.blend (~1 хв)
python preview.py ../.. --samples 48                              # прев'ю й діорами в docs/team/shots/biomes
```
(або `blender -b -P biome_kit.py -- <repo>`)

## Що є
| Модель | Біом | LOD | Трикутники | Матеріали |
|---|---|---|---|---|
| BM_Spruce_Carpathian_A / _B | 1 Долина | LOD0, LOD1 | див. `biome_kit_batch1.json` | BM_Bark, BM_Needles (alpha) |
| BM_Cliff_Limestone | 1 Долина | LOD0, LOD1 | | BM_Limestone (+мох) |
| BM_Pinnacle_Limestone («Кам'яний Палець») | 1 Долина | LOD0, LOD1 | | BM_Limestone |
| BM_Boulder_A / _B | усі | LOD0 | | BM_Limestone |
| BM_Fern_A | 1, 2, 5 | LOD0 | | BM_Fern (alpha) |
| BM_GiantMushroom_A («Королівська Шапка») | 2 Нетрі | LOD0 | | BM_MushCap, BM_MushGills (emission), BM_MushStem |
| BM_RuinColumn_Whole / _Broken, BM_RuinArch | 5 Сходи Велетнів | LOD0 | | BM_RuinStone (+мох) |
| BM_SaltCluster_A | 3 Соляні Печери | LOD0 | | BM_Salt |

## Контракт для Unity (зробити на ПК)
- Метри, scale 1, pivot на землі, FBX: Forward −Z, Up Y, без leaf bones.
- Вершинний колір `Col`: **RGB = запечена AO** (м'яка, 0.15–1), **A = маска моху**.
  Шейдер: `Base = Albedo × Col.rgb`; для каменю/руїн/кори `Base = lerp(Base, Moss × 0.65, Col.a)` (мох — `T_Moss`, тайл ×2.5).
- Хвоя й папороть: Alpha Clip 0.35, двосторонні, нормалі вже «сферичні» (від стовбура назовні) — світло м'яке, без смуг.
- Гриб: `T_GiantMushroom_Gills_Emission` → Emission (теплий помаранч, сила 2–3). Вночі це орієнтир і «безпечне місце».
- Текстури: BaseColor (sRGB) + Normal (OpenGL, Y+, як у Unity). Mip maps увімкнути, для карток — «Mip Maps Preserve Coverage».
