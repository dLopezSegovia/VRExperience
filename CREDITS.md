# Same Shore: créditos y licencias de recursos

## Recursos externos añadidos en esta rama

Todos proceden de **Poly Haven** (https://polyhaven.com) y tienen licencia **CC0 1.0 (dominio público)**.
Pueden usarse, modificarse y redistribuirse sin atribución obligatoria; aun así los citamos.
Se descargaron a 1k, se optimizaron con `Tools/Blender/make_assets.py` (diezmado, mapas EXR → PNG y
roughness → mapa metallic/smoothness de URP) y se guardaron en `Assets/SameShore/Art/ThirdParty/PolyHaven/`.

| Asset | Uso en la escena | Autores | URL |
|---|---|---|---|
| coast_rocks_01 | Rocas grandes de la orilla | Rob Tuytel, Rico Cilliers | https://polyhaven.com/a/coast_rocks_01 |
| sand_rocks_small_01 | Rocas pequeñas, obstáculos | Rob Tuytel, Rico Cilliers | https://polyhaven.com/a/sand_rocks_small_01 |
| can_rusted | Latas (basura) | Rahul Chaudhary | https://polyhaven.com/a/can_rusted |
| small_plastic_torch | Modelo de la linterna | Abiyyu Panggalih | https://polyhaven.com/a/small_plastic_torch |
| lambis_shell | Conchas | Kuutti Siitonen | https://polyhaven.com/a/lambis_shell |
| dead_quiver_branch_01 | Madera de deriva, postes del nido | Greg Zaal, Jenelle van Heerden | https://polyhaven.com/a/dead_quiver_branch_01 |
| grass_medium_01 | Hierba de las dunas | Rob Tuytel, Rico Cilliers | https://polyhaven.com/a/grass_medium_01 |
| plastic_container | Envase de comida (basura) | PierreB3D | https://polyhaven.com/a/plastic_container |
| street_lamp_01 | Descargado; no se usa en la escena actual | Josh Dean | https://polyhaven.com/a/street_lamp_01 |

## Recursos creados para el proyecto (sin licencias de terceros)

- **Modelos** (`Assets/SameShore/Art/Models`): cría de tortuga con aletas articuladas, gaviota con alas
  separadas, botellas PET (entera y aplastada), botella de vidrio, bolsa de plástico y castillo de arena.
  Se modelan proceduralmente con `Tools/Blender/make_assets.py` (Blender 5.2).
- **Sonido** (`Assets/SameShore/Audio`): olas (normales y cercanas), viento, música lejana del hotel,
  voces amortiguadas, pisadas en arena, aletas, arrastre de arena, gaviotas, aleteo, latido, arena vertida,
  clic de linterna, golpes y transiciones. Se sintetizan con `Tools/Audio/synth_audio.py` (numpy/scipy).
- **Texturas y mallas generadas** (`Assets/SameShore/Generated`): luna creciente, fachada del hotel,
  huellas, interfaz, malla del océano y franja de orilla. Las crea el constructor de escena.
- **Shaders** (`Assets/SameShore/Shaders`): océano, oleaje en la orilla, fundido VR, visión de la cría,
  overlay de interfaz y objetos lejanos del cielo.

## Storyboard v2 (rama `feature/same-shore-storyboard-v2`): todo es propio

- **Objetos de playa** generados por código en el constructor de escena (`MeshKit`, `SameShoreSceneBuilder.Story.cs`):
  toalla, sombrilla, silla de playa, nevera, mesita, latas, café, gafas de sol, altavoz con botones,
  bolsa de playa, sándwich, cubo y pala, torres y murallas del castillo, papelera, batería de fuegos y
  su mando, postes y guirnalda con bombillas, carrete, móvil y la cabeza del "gigante".
  Texturas de rayas y el punto luminoso de los fuegos: procedurales (`Assets/SameShore/Generated`).
- **Sonidos nuevos** (`Tools/Audio/synth_audio_v3.py`, numpy/scipy): música del altavoz (ukelele sintetizado,
  melodía propia), lanzamiento, explosión y eco de fuegos artificiales, latas, sorbo, mordisco, envoltorio,
  ráfaga de viento, pala, arena, cubo, castillo terminado, enganche y encendido de luces, obturador, flash,
  botón, arcada de la tortuga, plástico, aleteo rápido y ataque de gaviota.
- **Cielo día → atardecer → noche** (`Shaders/SkyCycle.shader`): degradado procedural con sol; la mitad
  nocturna usa el HDRI CC0 `qwantani_night_puresky` que ya estaba en el proyecto.
- Se reutilizan los modelos propios anteriores (cría, gaviota, botella PET, bolsa de plástico, cuerpo humano)
  y los de Poly Haven de la tabla (rocas, conchas, madera, hierba, linterna).

## Recursos que ya estaban en el proyecto

- Silla `plastic_monobloc_chair_01`, texturas de arena `aerial_beach_01` / `sand_03` y cielo
  `qwantani_night_puresky`: Poly Haven, CC0.
- `StylizedWoodenBucket` y `IgniteCoders/Simple Water Shader`: paquetes importados por el equipo. Revisad
  su licencia original (Unity Asset Store EULA) antes de redistribuirlos en un repositorio público.
  En la escena nueva el agua de IgniteCoders está desactivada (se sustituye por el océano propio).
- Texturas `hawksbill.*` en `Assets/3D Models/textures`: el modelo al que pertenecen no está en el
  repositorio, así que no se usan. No consta su origen ni su licencia.
- Fuente LiberationSans (TextMesh Pro): SIL Open Font License.

## Renovación visual (rama `feature/visual-overhaul-quest3`, 24-11-2026)

Modelos nuevos aportados por el equipo (`ModelosNuevos VR`), preparados con `Tools/Blender/process_new_models.py`
y guardados en `Assets/SameShore/Art/Models/New/`:

| Modelo | Uso | Autor / origen | Licencia |
|---|---|---|---|
| *Model 50A - Hawksbill Sea Turtle* | La cría (jugador), sus hermanas del nido y la cría de la foto | DigitalLife3D, https://sketchfab.com/3d-models/model-50a-hawksbill-sea-turtle-e69458ef8176402d919df421e444da86 | **CC BY-NC 4.0** (atribución, no comercial) |
| *Seagull* | Gaviotas (posadas, ataques, final) | kenchoo, https://sketchfab.com/3d-models/seagull-1d3b3cea037f4fb3bc9fbd72013bb94a | **CC BY-NC-SA 4.0** (atribución, no comercial, compartir igual: la versión modificada se distribuye con la misma licencia) |
| Humano (`UCYNCGX3HB4PNVXGKHHKI5C9B`) | Cuerpo del jugador en primera persona y "el gigante" del Acto II | RigModels.com | **Uso personal / estudiantes**; cualquier uso comercial requiere licencia Premium de RigModels |
| *Beach kit* (Rodin) | Tumbona, sombrilla, nevera, radio (boombox) y pelota de playa | Generado con Rodin (Hyper3D) por el equipo | Según los términos de la cuenta de Rodin del equipo |

Modificaciones propias: escala y orientación, decimación (humano 60k → 20k triángulos; radio, nevera y tumbona
reducidas a 5-7k), **rig de 15 huesos y pesos automáticos para el humano** (el original no tenía esqueleto), pose de
reposo de la tortuga tomada de su ciclo de nado (aletas extendidas para reptar), eliminación de la córnea
transparente, nuevos materiales y UV proyectadas para el kit (solo la radio traía textura propia).
El ejecutable `Animate3D.exe` que venía con el humano **no se ha usado ni ejecutado**.

Texturas nuevas generadas por el constructor (sin terceros): arena seca, de duna, húmeda y franja de guijarros/roca
(a partir de las texturas CC0 de Poly Haven que ya estaban en el proyecto), rayas de la sombrilla, la tumbona y la pelota.
