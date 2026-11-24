# Same Shore: renovación visual y ambiental + controles definitivos de Meta Quest 3

Rama **`feature/visual-overhaul-quest3`** · punto de restauración previo: tag **`restore/pre-visual-overhaul-2026-11-24`**
(`git checkout restore/pre-visual-overhaul-2026-11-24` devuelve el proyecto exactamente al estado anterior).

Todo se genera desde código, como el resto del proyecto: **`Same Shore → Build Scene`** (o
`Tools/Unity/run_batch.ps1 -Method SameShore.EditorTools.SameShoreSceneBuilder.BuildBatch`) reconstruye la escena con
los modelos, materiales, terreno, luces y sistemas nuevos. Los modelos de la carpeta `ModelosNuevos VR` se preparan con
`Tools/Blender/process_new_models.py` (Blender 5.2) y quedan en `Assets/SameShore/Art/Models/New/`.

## 1. Modelos sustituidos

| Antes | Ahora | Integración |
|---|---|---|
| Cuerpo humano por segmentos (primitivas) del jugador | **Humano realista** (RigModels), 20k triángulos, textura 2K | Sin esqueleto en origen: rig de 15 huesos creado en Blender a partir de cortes de la silueta y pesos automáticos. `SkinnedBodyFollow` hace que cada hueso siga a los pivotes que ya resuelven `HumanAvatar` (IK de brazos a los mandos, pasos procedurales, postura sentada). La cabeza se colapsa en primera persona (la cámara son los ojos) y las manos se colapsan mientras se dibujan las manos de los mandos. Proporciones (torso, brazo, antebrazo, muslo, pierna, hombros, cadera) medidas del rig. |
| "El gigante" del Acto II (mismo cuerpo por segmentos + cabeza torneada) | **El mismo humano realista**, con cabeza | Mismo mecanismo con `HumanPuppet` (paseo grabado, agacharse, foto con flash). |
| Cría de tortuga (modelo propio de Blender) | **Tortuga carey** (Sketchfab, riggeada) para el jugador, las 4 hermanas del nido y la cría de la foto | Pose de reposo = fotograma 6 de su ciclo de nado (aletas delanteras extendidas, apoyadas). Cuello y cabeza levantados mirando al horizonte. Escala calculada para que los ojos queden a **7,6 cm** de la arena (diseño del PDF). `HatchlingAvatar` mueve ahora sus huesos de aletas y cabeza. Cabeza del jugador colapsada (la cámara está en sus ojos). Cuerpo desplazado 3,5 cm hacia atrás y centro del CharacterController 4 cm hacia delante para que la cámara no oscile en pendientes. |
| Gaviota (modelo propio con alas separadas) | **Gaviota realista** (Sketchfab, riggeada), 1,3 m de envergadura | `Seagull` aplica el aleteo/plegado procedural sobre los huesos de las alas (ejes del cuerpo, lado detectado por posición). |
| Silla de playa procedural | **Tumbona** del beach kit (marco de madera + lona de rayas) | Altura del asiento medida en la lona; el ancla `ChairSeat` se coloca ahí (la postura sentada sigue funcionando). |
| Sombrilla procedural | **Sombrilla** del beach kit (8 paneles coral/crema) | UV proyectadas por ángulo; mástil clavado 18 cm en la arena; gancho de la guirnalda en el mástil. |
| Nevera procedural | **Nevera** del beach kit (cuerpo azul, tapa blanca, asa) | Las 3 latas del reto se colocan sobre la tapa medida (fuera del asa). |
| Altavoz procedural | **Radio retro (boombox)** con su textura original | Botones *play* y *volumen* (PokeButton) sobre la parte superior del cuerpo; misma fuente de audio. |
| — | **Pelota de playa** (nueva, del kit) | Agarrable y lanzable, física ligera y rebotona; la tortuga puede empujarla. |
| Toalla | Se mantiene la toalla procedural (se adapta al relieve de la arena; la del kit es un plano de 2 triángulos). | |

La basura (latas, botellas, bolsa) no tenía equivalente en la carpeta nueva y se conserva.

## 2. Luces: redistribución y comportamiento de la tortuga

* **Antes:** la guirnalda iba en zigzag cruzando el pasillo cuatro veces, con postes en mitad del recorrido.
* **Ahora:** 6 postes de madera envejecida **fuera de las crestas de las dunas, a ambos lados del pasillo**. La
  guirnalda sube por el lado derecho desde la sombrilla, **cruza una sola vez, por detrás del nido y en alto
  (≥ 2 m, por encima de la cabeza del humano)**, y baja por el lado izquierdo. Enmarca el área de juego como la
  guirnalda de un chiringuito; no hay nada físico en las trayectorias del humano ni de la tortuga (los postes quedan
  a 0,5–0,9 m por fuera de las crestas y de los límites invisibles de la tortuga).
* **Coste:** solo 4 tramos llevan luz puntual real (alcance 5 m, sin sombras); los otros 2 brillan con halos y
  manchas de luz y actúan como fuentes "perceptuales" (`LightSource.Perceptual`), que atraen a la tortuga sin coste
  de render. La luz azul del horizonte marino (`SeaGlow`) también es ahora perceptual: antes era una luz puntual de
  80 m que iluminaba todos los objetos.
* **Orientación de la tortuga (`LightSource.GetNetPull`, `TurtleController`):**
  - brillo percibido con caída suave de tipo inverso del cuadrado, anulado al alcance de la luz (distancia e
    intensidad);
  - las luces que la tortuga tiene delante pesan más que las que tiene detrás (dirección);
  - **el brillo del horizonte marino es siempre la referencia**: las luces artificiales solo pueden desviar esa
    dirección un máximo de **28°** (confunden y desvían, no mandan); sin vista del horizonte, mandan las artificiales;
  - la dirección percibida se suaviza en el tiempo (0,7 s): nada de virajes bruscos al encenderse una luz;
  - la desviación se aplica sobre todo al rumbo de cada brazada (traslación); el giro automático del cuerpo bajó de
    8 a 2,5 °/s por confort.
  - Si la tortuga se deja llevar hacia los laterales, las bombillas la deslumbran (radio de peligro 1 m): pierde
    algo de fuerza y velocidad, nunca por debajo del 50 %. La linterna del humano y el flash del gigante funcionan
    como antes.

## 3. Sonido

| Canal | Antes (humano / tortuga) | Ahora |
|---|---|---|
| Olas (3 fuentes) | 0,85 / 0,5 | **0,34 / 0,30** (bucles desincronizados: inicio aleatorio y ±5 % de tono, para que no se perciba la repetición) |
| Música del altavoz | niveles 0,22 / 0,36 / 0,5 (máx. 0,85), distancia mínima 1,2 m | **0,45 / 0,65 / 0,85 (máx. 1)**, distancia mínima 2,2 m: más presencia en el campamento |
| Viento | 0,32 / 0,08 | 0,20 / 0,07 |
| Voces lejanas | 0,12 / 0,12 | 0,10 / 0,10 |

Se conservan las diferencias de perspectiva: en la tortuga la música se filtra, distorsiona y domina cerca del
altavoz, las olas se atenúan con ella y vuelven al alejarse.

## 4. Realismo de la playa

* **Arena:** 4 capas nuevas (generadas, los assets del equipo no se tocan): arena seca, arena de duna con
  ondulaciones de viento, **arena húmeda oscura y brillante** (suavidad 0,58) junto al agua y una capa de
  **guijarros/roca** que aparece en la línea de la última marea y en las paredes empinadas de la cala. Se pintan
  por altura sobre el mar, pendiente y ruido (bordes irregulares), con mosaicos de 1,7–7,5 m desfasados: desaparece la
  repetición de 2 m. El terreno usa una sola pasada de 4 capas.
* **Línea de marea:** algas (secas y húmedas) en marañas y 220 guijarros/conchas pequeños, sin invadir el centro del
  pasillo de la tortuga.
* **Contacto con el suelo:** sombras de contacto suaves bajo la tumbona, la nevera, la mesa, la bolsa, la
  sombrilla, la pelota, la papelera y la batería de fuegos; los modelos del kit se hunden 1–2 cm en la arena.
* **Agua:** colores diurnos más naturales (azul verdoso en vez de turquesa saturado); el reflejo lunar nocturno y
  la espuma del oleaje se mantienen.
* **Noche:** ambiente un poco más alto y luna 0,66 (compensa la eliminación de la luz del horizonte); **luces de
  barcos de pesca** en el horizonte (solo de noche, `NightOnly`), edificios lejanos alejados y difuminados por la
  niebla (antes eran cajas grises sobre el acantilado).
* **Nido:** el montículo usa la misma arena que la playa (antes era una lámina marrón).

## 5. Optimización para Quest 3

* `QuestPerformance` (en el visor): **90 Hz** si el runtime lo ofrece, **foveated rendering fijo alto + dinámico**,
  CPU/GPU *SustainedHigh*, **sin bloom** en el visor (el brillo de la guirnalda lo dan los halos), *culling* de la capa
  `SmallDetail` (conchas, guijarros, algas, hierba) a 35 m.
* **Static batching** de 704 objetos fijos (decorado, pasillo, línea de marea, postes, edificios).
* Texturas nuevas en **ASTC 6x6** en Android (humano 2K, resto 1K), compresión de mallas, instancing en materiales
  compartidos, mallas decimadas (humano 60k → 20k; radio, nevera y tumbona 5–7k), skinning a 2 huesos por vértice.
* Terreno: *pixel error* 6, *basemap* a 70 m, dibujo instanciado, sin proyectar sombras.
* `Same Shore → Quest 3 → Configure Project`: IL2CPP ARM64, API 32+, solo Vulkan, espacio lineal, render
  multihilo, ASTC, OpenXR *Single Pass Instanced* (multiview), perfiles **Meta Quest Touch Plus** y Oculus Touch,
  desactivadas las funciones de realidad mixta de AR Foundation (cámara, planos, malla, oclusión, anclas…), nivel de
  calidad del visor con asset URP del proyecto: MSAA 4x, sin HDR, escala 1,0, sombras de 1 cascada a 22 m sin
  suavizado, máx. 4 luces por objeto, SRP Batcher. **El nivel de calidad del visor apuntaba al asset URP por defecto
  del paquete**; ahora usa `Assets/Settings/Mobile_RPAsset.asset`.
* No se usa iluminación horneada ni light probes: la misma escena pasa de día a atardecer y noche en tiempo real
  (`DayCycle`), así que un lightmap fijo sería incorrecto en dos de los tres momentos. Se usa ambiente trilight +
  una direccional (sol/luna) + ≤ 4 luces locales.

## 6. Controles definitivos (Touch Plus)

| Acción | Humano | Tortuga | Teclado/ratón (Editor) |
|---|---|---|---|
| Moverse | Stick izq. | Stick adelante/atrás (cualquiera) | WASD |
| Girar | Stick der. (saltos de 30°) | Stick izq./der. **(ahora se puede reptar con un stick y girar con el otro)** | Ratón / A-D |
| Agarrar, sostener, lanzar | Grip | — | E / clic izq. |
| Usar lo sostenido | Gatillo | Morder: gatillo | F / clic der. · E |
| Botones del mundo | Tocar o rayo + gatillo | — | Apuntar + E |
| Impulso | — | A / X | Espacio |
| Objetivos + tarjeta de controles | Clic stick izq. | Clic stick izq. | H |
| Pausa: reanudar, saltar actividad / checkpoint, reiniciar, menú | Botón Menú | Botón Menú | Esc / P |

* **Tarjeta de controles** (`ControlsHint`) sobre el mando izquierdo: aparece 25 s al empezar cada fase, al mirar el
  mando izquierdo como un reloj, o con el clic del stick izquierdo. En el Editor muestra el teclado.
* **Confort:** giro por saltos para el humano, **viñeta de confort** (`ComfortVignette`) que estrecha la periferia
  solo durante el movimiento artificial (caminar con el stick, reptar y girar de la tortuga) y nunca por el
  movimiento real de la cabeza; giro automático del cuerpo de la tortuga reducido; ninguna rotación forzada de cámara.
* Conflicto corregido: en la fase tortuga solo se leía el stick con más recorrido (`AnyStick`), por lo que no se podía
  reptar con uno y girar con el otro. Ahora cada eje toma el stick que más lo empuja (`XRInput.TurtleStick`).

## 7. Builds

* **Windows PCVR (Quest Link / Air Link):** `Builds/PCVR/SameShore.exe` (ver resultado abajo).
* **APK para el visor:** no se puede generar en este equipo: la instalación de Unity 6000.6.4f1 **no tiene el módulo
  Android Build Support** y no hay Unity Hub para añadirlo sin intervención. Pasos: Unity Hub → Installs →
  6000.6.4f1 → Add modules → *Android Build Support* (+ OpenJDK + Android SDK & NDK) → abrir el proyecto →
  `Same Shore → Quest 3 → Build APK` (configura el proyecto y deja `Builds/Quest/SameShore.apk`) → instalar con
  `adb install -r Builds/Quest/SameShore.apk` o Meta Quest Developer Hub.

## 8. Resultados de las pruebas (Unity 6000.6.4f1, modo batch, sin visor)

* Constructor + validador: **VALIDATION OK** (sin scripts perdidos ni referencias nulas), sin errores de compilación,
  sin materiales rosas (todos los modelos nuevos se reasignan a materiales URP/Lit del proyecto).
* Pruebas en Play Mode con entrada simulada (`SameShoreSmokeTest`):
  - `-Mode turtle`: **36/36** (cámara en los ojos a 8,3 cm, límites del pasillo, ataques de gaviota, atracción y
    deslumbramiento de las luces con tope del 50 %, música, hoyo, bolsa, gigante y flash, final, menú).
  - `-Mode late`: **48/48** (linterna, nido, paseo nocturno grabado, foto con flash y Acto II completo).
  - `-Mode human`: **6/6** (todas las actividades se pueden saltar dejando su rastro; la guirnalda queda con 6 tramos;
    continúa en el Acto II con la misma playa).
  - No se ha vuelto a ejecutar el modo `full` (más de 20 min con lanzamientos de latas simulados) ni `xr`.
* **Build Windows PCVR**: `Builds/PCVR/SameShore.exe` correcta (367 MB, 0 errores). Arranque de 45 s sin visor:
  0 excepciones de scripts (OpenXR no inicializa sin runtime/visor conectado, como es de esperar).
* Capturas: `Logs/Overhaul/` (carpeta `Logs` ignorada por Git): `iter1`…`iter7` son las iteraciones de render
  (vista general de día/noche, campamento, primeros planos del kit, cría y nido, vista hacia el mar, recorrido de la
  tortuga), `views_turtle`, `views_late` y `views_human` son vistas en Play Mode (la guirnalda encendida a ambos
  lados desde 8 cm y desde los ojos del humano, el gigante, el final), y `sheet*.png` las hojas comparativas por
  iteración (`sheet1_*` = primera integración, `s6_*`/`s7` = estado final). Las capturas antiguas de `Logs/Views`
  (estado previo) se regeneraron con las pruebas; para comparar con el estado anterior basta con abrir el tag
  `restore/pre-visual-overhaul-2026-11-24`.

## 9. Pendiente / requiere comprobación física con las Quest 3

* **APK**: falta el módulo Android de Unity (ver §7). La configuración está aplicada; la build es un clic.
* **Rendimiento real a 90 Hz** en el visor (no se puede medir en el Editor): vigilar con OVR Metrics Tool el coste de
  las 4 luces de la guirnalda, el post-procesado de la visión de la cría y la cámara del móvil. Palancas rápidas si
  no llega: escala de render 0,9 en `Mobile_RPAsset`, `spanRealLight` a 2 tramos en la guirnalda, 72/80 Hz en
  `QuestPerformance.preferredRefreshRate`.
* El rig del humano es automático: revisar en el visor hombros y codos en poses extremas (brazos por encima de la
  cabeza) y que las manos colapsadas no dejen ver el muñón con los mandos en la mano.
* Pose de los objetos sostenidos con los mandos Touch Plus reales (linterna, móvil, pala), lanzamiento de la
  pelota y las latas, y tamaño/legibilidad de la tarjeta de controles.
* Intensidad de la viñeta de confort (0,38) y la desviación máxima por luces (28°) son valores de diseño: ajustar
  tras probar con varias personas.
* Las gaviotas posadas pliegan las alas solo en ejecución (en las capturas de editor aparecen con las alas extendidas).
* Licencias: los modelos de la tortuga y la gaviota son **no comerciales** y el humano es de **uso personal/estudiante**:
  válidos para el máster, no para distribución comercial (ver `CREDITS.md`).
