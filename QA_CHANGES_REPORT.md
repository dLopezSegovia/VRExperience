# Same Shore · Informe de cambios tras las pruebas con Meta Quest 3

- **Rama:** `feature/qa-quest3-fixes`. Sale de `feature/visual-overhaul-quest3`, cuyo trabajo se conserva entero.
- **Punto de restauración previo:** el tag **`restore/pre-qa-quest3`**. `git checkout restore/pre-qa-quest3` devuelve el proyecto exactamente al estado probado con el visor.
- **Builds nuevas:** `Builds/PCVR_QA_Final/SameShore.exe` y `Builds/Quest3_QA_Final/SameShore.apk` (estado en el §6). Las builds anteriores (`Builds/PCVR`) no se han tocado.
- **Actualización «Skip Objective» (§0):** misma rama, punto de restauración **`restore/pre-skip-objective`**. Builds nuevas: `Builds/PCVR_Skip/SameShore.exe` y `Builds/Quest3_Skip/SameShore.apk` (§0.6); las de `PCVR_QA_Final` y `Quest3_QA_Final` se conservan.

La escena sigue generándose desde código, como en el resto del proyecto: menú `Same Shore → Build Scene`. Todos los cambios están en los scripts y en el constructor, no en ediciones manuales de la escena. `Tools/QA/run_all.ps1` reconstruye la escena, pasa todas las pruebas automáticas y genera la build PCVR. Con `-Apk` genera además la APK.

**Cómo leer el estado de cada punto:**

| Marca | Significado |
|---|---|
| ✅ **Verificado** | Implementado y comprobado con pruebas automáticas en Play Mode y/o con capturas. |
| 🟡 **Implementado** | Implementado y probado en lo que el Editor permite medir, pero su efecto real depende del visor (sensación, confort, legibilidad a través de las lentes, rendimiento a 90 Hz). |
| 🔍 **Visor** | Necesita validación física con las Quest 3 (lista completa en el §8). |

---

## 0. Actualización previa a la próxima prueba: «Skip Objective»

Añadido sobre la versión anterior sin quitar nada: todas las actividades, objetivos, interacciones, mecánicas y cambios
de QA anteriores siguen igual (aún no se han probado en el visor). Punto de restauración justo antes de esta función:
el tag **`restore/pre-skip-objective`**.

### 0.1 Qué hace

| Aspecto | Comportamiento |
|---|---|
| **Dónde está** | Una píldora discreta «» Skip Objective» en el pie del panel de objetivos (el panel de la izquierda), con el mismo estilo que el resto de la UI. Solo aparece cuando el objetivo actual se puede saltar: no se ve en menús, pausa, cinemáticas, subtítulos de transición, fundidos ni en el final. El pie del panel lo explica («Stick click hide · hold skip») y la tarjeta de controles tiene una línea nueva. |
| **Cómo se activa (Quest 3)** | **Mantener pulsado el clic de cualquier stick durante 4 s.** Funciona con dos mandos o con uno solo (izquierdo o derecho) y en las dos fases. Teclado (Desktop Testing): mantener **K** 4 s. |
| **Sin interferir** | Un clic corto del stick sigue mostrando u ocultando los objetivos; ahora cuenta al **soltar** (si se suelta antes de 0,45 s). Un clic largo nunca oculta el panel. Grip, gatillo, A/X, B/Y, Menú y los sticks no cambian. |
| **Evitar saltos accidentales** | (1) 4 s completos; soltar antes lo cancela. (2) La cuenta solo empieza con el stick **centrado**: si el stick pulsado está inclinado más de un 60 % (caminando o reptando con fuerza, cuando se puede hundir sin querer), no cuenta. (3) Después de un salto hay que soltar antes de poder empezar otro: mantenerlo pulsado nunca encadena saltos. (4) No cuenta en pausa, en cinemáticas ni durante un fundido; si se empieza en esos momentos, hay que soltar y volver a empezar. |
| **Respuesta** | Al pasar de 0,45 s, la píldora se rellena de izquierda a derecha con el color de acento y muestra la cuenta atrás («Skipping... 3 s»). Si el panel estaba oculto, se muestra. Un tic suave y un pulso en los mandos cada segundo, y una confirmación (clic + vibración) al saltar. Aparece la pista «Objective skipped · …». |
| **Resultado** | El objetivo pasa a **«skipped»** (icono » gris, etiqueta «skipped»), que es un estado distinto de «hecho»: no suena el sonido de completado, no se cuenta como hecho y su comprobación ya no se evalúa. El siguiente objetivo pasa a ser el actual en el mismo fotograma. Cuando todos los objetivos de una actividad están hechos o saltados, la historia continúa con la siguiente escena. |

### 0.2 No se simula nada en la fase humana

Al saltar un objetivo **no se realiza la acción**: no se coge la bebida, no se lanzan las latas, no aparece el castillo, no
se come el bocadillo, no se lanzan los fuegos, no se cuelga la guirnalda, no se coge ni enciende la linterna y no se hace
la foto. Los mensajes que daban la acción por hecha ahora dependen del estado real («What a castle!», «Beautiful.», el
marcador de las latas). El registro del día (`BeachLog`) anota cada salto como «skipped», nunca como hecho, y el resumen
de la Experiencia Humana añade «Skipped: …». Hay una diferencia con la opción antigua del menú de pausa «Skip this
activity», que se conserva tal cual y que sí completa la actividad automáticamente.

**Dependencias.** Algunos objetivos no tienen sentido sin el anterior y se saltan con él (la pista lo indica):
«Eat your snack» ← «Take the sandwich», «Enjoy the show» ← «Launch the fireworks», «Switch on the lights» ← «Clip it to
every post», «Switch it on» ← «Take your flashlight» y «Take the photo» ← «Take your phone out of your pocket». Los pasos
del castillo y de la guirnalda se saltan uno a uno, porque cada uno es una acción propia que el jugador puede intentar.

**Objetivos de desplazamiento.** «Go back to your towel», «Follow the lights to the end of the string», «Return to your
towel» y «Get closer to the little turtle» llevan al jugador al sitio bajo un fundido corto (como ya hacía la opción de
la pausa), porque la escena siguiente ocurre allí (el nido, la foto). Es un cambio de posición, no una acción con
consecuencias.

### 0.3 Las consecuencias se conservan en la fase de la tortuga

La experiencia se basa en que lo que hace el humano lo sufre la tortuga. Si el jugador se salta una actividad, la tortuga
encuentra igualmente su consecuencia: durante el fundido a negro de la transición («Earlier that evening…», unos minutos
antes y desde otro cuerpo) se prepara la playa igual que en la Experiencia Tortuga (`ApplyDefaultBeach`), **solo** para las
actividades saltadas y sin terminar:

| Saltado por el humano | Lo que encuentra la tortuga |
|---|---|
| Latas | Latas en la arena, en su camino |
| Música / subir el volumen | Música sonando en el campamento |
| Castillo (cualquier paso) | El castillo y el hoyo |
| Fuegos | Los fuegos (retumbos bajo la arena) |
| Guirnalda (cualquier paso) | La guirnalda colgada y encendida |
| Linterna / paseo / desplazamientos nocturnos | El gigante hace el recorrido habitual con la linterna (sin saltos de posición) |
| Foto | El gigante hace la foto con flash en el sitio habitual (comportamiento que ya existía) |
| Bocadillo | La bolsa sale volando igualmente (lo hace el viento, no el jugador) |

Lo que el jugador hizo de verdad, o decidió no hacer sin saltarlo (por ejemplo, apagar la música), se mantiene tal cual.
Cada elemento preparado queda en el registro como «staged for the hatchling (skipped by the human)».
Si el equipo prefiere que la tortuga vea exactamente lo que hizo el humano, basta con desmarcar
`ExperienceDirector → Skip Objective → Stage Skipped Consequences`.

### 0.4 Fase de la tortuga

| Objetivo | Al saltarlo |
|---|---|
| «Crawl out of the nest» | Fundido corto: queda justo fuera del nido (1,2 m), mirando al mar, y sigue teniendo el control. |
| «Reach the Shore» | El siguiente paso es el final. Fundido a negro y aparece en la arena mojada de la orilla; el final se reproduce igual que al llegar (ola, alivio, gaviota, pantalla final). Lo que ya le ha pasado no se deshace (fuerza, plástico tragado, deslumbramiento) y lo que no le ha pasado no se simula (no traga la bolsa, no hay flash). Queda en el registro. |

No se puede saltar durante el regreso al último punto de control, un fundido o el final. Si se salta durante un ataque de
gaviota, el ataque se detiene con el final, como al llegar al agua.

### 0.5 Cómo está hecho

- `Scripts/Core/ObjectiveSkip.cs` (nuevo): lee el gesto, calcula el progreso, gestiona la confirmación y los bloqueos (soltar entre saltos, pausa, cinemáticas).
- `XRInput`: el clic del stick distingue entre toque (objetivos, al soltar) y mantener (`SkipHoldSeconds`), con la zona muerta del stick; tecla K.
- `ObjectiveTracker`: nuevo estado `Skipped`, `SkipCurrent()` con dependencias (`Requires`), acción opcional de historia (`OnSkip`), `IsResolved`/`AllResolved` y el evento `Skipped`.
- `ObjectiveHUD`: la píldora (fondo, borde, relleno de progreso y cuenta atrás) y el icono «skipped».
- `ExperienceDirector`: disponibilidad (`SkipObjectiveAvailable`), las escenas avanzan cuando todo está hecho o saltado, mensajes según el estado real, desplazamientos, preparación de consecuencias para la tortuga, y los dos saltos de la tortuga.
- `BeachLog`: lista de objetivos saltados y línea en el resumen. `ControlsHint`: línea nueva en la tarjeta de controles.

### 0.6 Pruebas y builds de esta actualización

Ejecución completa de `Tools/QA/run_all.ps1 -Apk` con el código nuevo (resumen en `Logs/QA_RunAll.txt`):

| Ejecución | Resultado |
|---|---|
| Constructor + validador (escena regenerada) | **VALIDATION OK** |
| `qa` (anterior) | **47/47** |
| `late` (anterior) | **49/49** |
| `turtle` (anterior) | **36/36** |
| `human` (anterior, incluye la opción de la pausa «Skip this activity») | **6/6** |
| **Pruebas anteriores** | **138/138**: el comportamiento existente no cambia |
| `skip` (nueva, `Tests/SkipTests.cs`) | **62/62** |
| **Total** | **200/200** |
| Build PCVR → `Builds/PCVR_Skip/SameShore.exe` | ✅ Correcta: 0 errores, 301 MB. Arranque de 45 s sin visor: Direct3D 11, **0 excepciones**, el proceso sigue vivo y OpenXR informa de que no hay visor (lo esperable). |
| Build Quest 3 → `Builds/Quest3_Skip/SameShore.apk` | ✅ Correcta: 0 errores, 134 MB (Unity informa 1313 MB, que es el tamaño sin comprimir). |

Las builds anteriores (`Builds/PCVR`, `Builds/PCVR_QA_Final`, `Builds/Quest3_QA_Final`) no se han tocado. Tras la APK, la
plataforma activa del proyecto se ha devuelto a Windows.

En la primera ejecución de `skip`, una comprobación falló por un error de la propia prueba: miraba `MusicPlayer.IsOn`,
que en la fase de la tortuga depende de la audición de la cría. Ahora mira `Wanted`, es decir, si la música está
encendida en la playa.

Lo que cubre la prueba `skip`: la píldora visible y legible (≥ 0,95°), que una pulsación corta o en pausa no salta, que
mantener pulsado no encadena saltos, que cada objetivo saltado queda como «skipped» y no como hecho, que ninguna acción
saltada se simula (bebida, latas, castillo, bocadillo, fuegos, guirnalda, linterna y foto, cada uno comprobado), las
dependencias, los desplazamientos de historia, que la bolsa sigue saliendo volando, la preparación de las consecuencias
para la tortuga, el registro, los dos objetivos de la tortuga y el final. Capturas en `Logs/Skip_Views/`.

---

## 1. Resumen de problemas, soluciones y estado

### Prioridad 1: interfaz y perspectiva

| # | Problema observado | Causa encontrada | Solución | Estado |
|---|---|---|---|---|
| 1 | Textos torcidos e inclinados; interfaz incómoda | Los textos se dibujaban con *ZTest Always* encima de todo, incluidas las manos aunque estuvieran más cerca. Ese conflicto entre la profundidad estéreo y la oclusión se percibe como texto "mal colocado". Además: paneles a 1,15–1,4 m con letra de 0,7–1,1°, la tarjeta de controles a ~15 cm del mando delante de los ojos y un HUD de objetivos que regeneraba los textos en cada fotograma. | Sistema de UI nuevo (`VRUI.cs`, `UITheme`), descrito en el §2.1: paneles anclados al mundo, sin alabeo ni cabeceo copiados de la cabeza, a 1,6–2,1 m, letra calculada por ángulo (cuerpo ≥ 1,5°, mínimo absoluto 1°). Panel de objetivos, tarjeta de controles, menú, pausa, subtítulos, pistas y pantalla final rediseñados. El mensaje final dura más. | ✅ Verificado (distancia, alabeo 0,0° y tamaño mínimo medidos en las pruebas) · 🔍 legibilidad con lentes |
| 2 | Cuerpo humano molesto: se ve demasiado el pecho, piernas y brazos raros | (a) El cuello se colocaba con el giro de la cabeza pero sin su cabeceo: al mirar abajo, todo el torso avanzaba bajo la cámara. (b) Cada hueso se forzaba a la posición del solver, así que la piel se estiraba entre huesos (brazos fuera de alcance, hombros). (c) Pasos nerviosos. | Cuello calculado desde el pivote de la cabeza (atlas) con cabeceo limitado. El pecho queda detrás de los ojos (medido: −14 cm al mirar abajo). Torso más estrecho solo en el cuerpo en primera persona (copia de la malla; el gigante conserva el modelo completo). IK de dos huesos sobre las longitudes reales del rig, sin estiramientos (medido: brazo 0,362 → 0,362 m). El brazo entero se oculta solo cuando pasa a menos de 20 cm de la cámara. Pasos más tranquilos. | ✅ Verificado (medidas) · 🔍 sensación de embodiment |
| 3 | La tortuga no se siente pequeña | Investigado: la percepción 1:20 depende de que, al escalar el rig, también se reduzca la separación entre las cámaras de los ojos (IPD). Si el runtime mantiene los 63 mm reales con los ojos a 7,6 cm del suelo, el cerebro ve una playa de tamaño normal desde una persona tumbada, que es lo que describieron. Esto no se puede medir sin visor. Además, la recalibración de altura solo saltaba con 70 cm reales de diferencia vertical. | `StereoWorldScale`: en cada fotograma mide la separación real de los ojos en las matrices de vista que URP va a usar y, solo si no está escalada, acerca los dos ojos a su punto medio en la proporción del rig (gancho de layout XR de SRP Core). La cámara central, el seguimiento, la proyección y el culling no cambian, y el humano no se ve afectado. Cada caso queda registrado en `Player.log`. La tolerancia vertical baja a 24 cm reales: si el jugador se levanta o se sienta, los ojos de la tortuga no suben. Las escalas físicas no cambian (humano 1,75 m, ojos de la tortuga a 7,4–7,8 cm). | 🟡 Implementado (el gancho se instala, verificado) · 🔍 confirmar en el log qué caso aplica |
| 4 | La cabeza del humano parece separada del cuello (vista desde la tortuga) | El hueso de la cabeza del gigante se colocaba en un pivote 2 cm por encima de la articulación y con su propia inclinación, y los vértices del cuello (repartidos entre torso y cabeza) se abrían. A escala 1:20, 2 cm se perciben como ~40 cm. | La cabeza sigue al pivote solo en rotación y queda unida al cuello en su posición de reposo. Mismo arreglo para todos los huesos hijos. | ✅ Verificado (desplazamiento de la cabeza respecto a su articulación: 0,0 mm) + captura |

### Prioridad 2: interacciones y controles

| # | Problema | Solución | Estado |
|---|---|---|---|
| 5 | Los círculos de interacción no se entienden | Eliminados: el anillo de *hover* de las manos, los anillos de los ganchos y las marcas de suelo permanentes del castillo, que ahora solo salen cuando hacen falta. En su lugar, contorno luminoso (`Highlighter` + shader `SameShore/Outline`, de casco invertido y grosor angular constante). Brillo suave sobre el objeto del objetivo actual, más intenso sobre el que la mano va a coger o apuntar, y como máximo 4 a la vez. Desaparece solo cuando deja de pedirse. También en la fase de la tortuga ("medusa"). Coste: una llamada de dibujo por objeto resaltado; nunca se resaltan objetos con *static batching*. | ✅ Verificado |
| 6 | Cuesta alcanzar objetos | Agarre a distancia en `VRHand`: cono alrededor del mando (hasta 3,2 m), con línea de visión, el mejor alineado gana y la selección es "pegajosa" entre objetos juntos. Al pulsar el grip, el objeto vuela a la mano por un arco que sube por encima de lo que haya en medio. Se mantiene el agarre directo. Los botones del mundo también se pulsan apuntando + gatillo. | ✅ Verificado (tirón desde 0,79 m, el objeto acaba en la mano) · 🔍 sensibilidad del cono |
| 7 | Jugar con un solo mando | `ControlScheme`: modos Automático (por defecto), Dos mandos, Solo izquierdo y Solo derecho. Se elige en el menú principal y en la pausa y se recuerda entre sesiones. El modo Automático pasa a un solo mando si solo uno está conectado durante 1,5 s. Con un mando: stick arriba/abajo camina y a los lados gira. Pausa con Menú o manteniendo B/Y (el mando derecho no tiene botón Menú). Objetivos con el clic de cualquier stick. Bindings revisados: B/Y pulsado muestra la tarjeta de controles y mantenido abre la pausa. | ✅ Verificado (lógica de modos) · 🔍 con un mando real |
| 8 | No se entiende el llenado del cubo; nº de paladas variable | Causa de la variación: tras la primera torre el cubo pasaba de necesitar 3 paladas a 2, y el gatillo podía cavar o verter desde 1,8–2,6 m. Ahora siempre son 3, cada palada es 1/3 y el verter es más tolerante. Se vierte sin soltar la pala (inclinarla sobre el cubo o pulsar el gatillo a menos de 0,75 m). Indicador `PailGauge` sobre el cubo (VACÍO · 1/3 · LLENO) con sonido, vibración y color al completarse. | ✅ Verificado (3 paladas exactas, el indicador cuadra) |
| 9 | No se sabe encender la linterna | A/X de cualquiera de los dos mandos (botón propio de la linterna, con un piloto que parpadea en ámbar mientras espera), el gatillo como antes, o agitándola (umbral de velocidad, giro brusco y 1,1 s de *cooldown*). Clic, vibración y piloto encendido. Sus efectos sobre la tortuga no cambian. | ✅ Verificado · 🔍 umbral de agitado |
| 10 | Objetos perdidos | El sistema anterior solo existía en la linterna y la teletransportaba incluso en la mano a 10 m de la toalla. `RecoverableItem` está en todos los agarrables: vuelve a su sitio si está bajo la arena, en el mar o lejos de su sitio y del jugador durante 2,5 s. Nunca mientras se sostiene, nunca en la fase de la tortuga y nunca si está "retirado" (latas ya lanzadas, cubo colocado, móvil en el bolsillo, guirnalda terminada). | ✅ Verificado |

### Prioridad 3: teléfono y fotos

| # | Problema | Solución | Estado |
|---|---|---|---|
| 11 | El móvil queda flotando | `PhonePocket`: bolsillo virtual en la cadera del lado del mando principal. Sigue la posición y el giro del cuerpo, no el brazo ni el cabeceo. Se coge con un agarre normal y, al soltarlo cerca, vuelve al bolsillo. Si se suelta en otro sitio, cae y regresa solo. | ✅ Verificado |
| 12 | Fotos automáticas | El obturador es explícito: A/X o gatillo con el móvil en la mano. Cada disparo da sonido, flash, destello de pantalla y vibración. Validación: la tortuga debe estar dentro del encuadre (con margen), a ≤ 3,6 m y visible (rayos sin obstáculos). Solo una foto válida completa el objetivo y pasa a la fase de la tortuga; si no, aparece una pista. | ✅ Verificado (foto al cielo = no válida, foto a la tortuga = válida) |

### Prioridad 4: la tortuga

| # | Problema | Solución | Estado |
|---|---|---|---|
| 13 | Los jugadores se desvían a los lados | Rastros de las crías hermanas: tres huellas tenues desde el nido hasta la espuma. Resplandor del horizonte marino de noche delante del pasillo. Las olas cercanas suenan delante (más espaciales). Postes con luces a los lados como límite visual (ya existían). Sin paredes invisibles nuevas. | 🟡 Implementado · 🔍 comprobar con jugadores |
| 14 | Falta motivación para llegar al mar | Música de tensión adaptativa (§1.24), vulnerabilidad (latido, ataques anticipables) y llegada al agua con alivio claro: la ola la cubre, la tensión se resuelve en un acorde mayor cálido, se limpian los tintes de daño, una vibración suave y "The sea. You made it." | ✅ Verificado (secuencia) · 🔍 efecto emocional |
| 15 | Objetivo "Get past the hole" | Sustituido. Objetivo único "**REACH THE SHORE**" con distancia y fuerza. El hoyo sigue existiendo y depende de lo que hizo el humano. | ✅ Verificado |
| 16 | No se entiende que comer plástico es malo | La bolsa entra en la boca y desaparece (tragada). Tinte rojo oscuro desde los bordes con dos latidos lentos, sin destellos (`HurtFeedback`). Sonido de malestar, dos pulsos moderados en los mandos y lentitud. | ✅ Verificado + captura |
| 17 | Ataques de la gaviota | Aleteo en 3D (bucle con Doppler), sonidos espaciales de aproximación y ataque, frenada con las alas abiertas antes del impacto, vibración direccional en el mando del lado de la gaviota y tinte rojo al recibir el golpe. La música entra en modo peligro. Sin giros de cámara ni sacudidas. **Pantalla blanca:** había dos causas. (1) Dos destellos superpuestos (el flash blanco del gigante y un golpe) dejaban el color del fundido en blanco para siempre, y los fundidos posteriores (checkpoint, recalibración, captura) salían blancos. (2) La gaviota, blanca y de 1,3 m, atravesaba la cámara a 8 cm. Arreglos: el destello es una capa aparte que nunca cambia el color del fundido; el picado apunta por encima del caparazón; en la captura la gaviota la sujeta por encima y detrás de los ojos; y su cuerpo se oculta si la cámara queda a < 20 cm. | ✅ Verificado (sin velo blanco en ataque ni captura) · 🔍 confort |
| 18 | La gaviota vuela hacia atrás | Medido en el rig: la cadena cuello/cabeza apunta a −Z y la cola y las patas a +Z, así que el FBX ya mira a +Z y el giro de 180° del constructor lo ponía al revés. Corregido (afecta a todas las gaviotas, en las dos fases). | ✅ Verificado (cabeza delante en el 84 % de los fotogramas de vuelo; el resto es el retraso de giro en los tirones; antes, ~0 %) |
| 19 | El cuello de la tortuga gira raro | El cuello visible no seguía la mirada: la cámara giraba 1:1 y el cuello se quedaba rígido. Ahora sigue la mirada solo en el modelo: guiñada ±38°, cabeceo −14°/+16°, ≤ 70°/s y suavizado. La cámara sigue a 1:1 y el cuerpo solo gira con el stick. | ✅ Verificado |

### Prioridad 5: entorno y efectos

| # | Problema | Solución | Estado |
|---|---|---|---|
| 20 | Postes demasiado altos | Ganchos laterales a 1,25 m (antes 1,62) y los dos del cruce a 1,5 m (antes 2,2). Menos caída en el cruce. Los postes siguen con colisión. Los ganchos se resaltan con el contorno (gancho y poste). | ✅ Implementado + capturas · 🔍 postura |
| 21 | Guirnaldas en el agua | El carrete estaba tumbado: era un cilindro en una playa en pendiente y, al tocarlo, rodaba hasta el mar. Ahora está de pie sobre su pestaña, con amortiguación, y es recuperable. | ✅ Verificado |
| 22 | Orilla poco natural | Banda de la orilla (−2 m a +4,2 m, ±11 m alrededor del pasillo) mezclada hacia una rampa uniforme con la pendiente medida de la propia playa, conservando un 15 % de micro-relieve. La franja de espuma se genera sobre el terreno resultante. El resto de la playa no cambia. | 🟡 Implementado · 🔍 a altura de tortuga |
| 23 | Humo de los fuegos | El humo usaba el material del polvo de arena. Ahora tiene textura y material de humo propios: cada explosión deja una nube gris que deriva con la brisa y se disuelve en 7–10 s, los cohetes dejan estela y la batería gastada echa hilos de humo. Chispas como *billboards* estirados en lugar de estelas por partícula, con menos partículas. Estéreo: todos los shaders propios tienen las macros de *single pass instanced*, y los fuegos usan los shaders de partículas de URP sin *soft particles*. | ✅ Verificado (material, sin estelas) · 🔍 ambos ojos |

### Prioridad 6: sonido

| # | Solución | Estado |
|---|---|---|
| 24 | Música nueva y original (`Tools/Audio/synth_audio_qa.py`). Base: dron grave sin resolver y latido irregular que crece con el recorrido. Capa de peligro sincronizada: trémolos de segunda menor y tambores, que sube con gaviotas, deslumbramiento, el gigante y los golpes. Alivio al llegar al mar. Cerca del campamento, se aparta bajo la música del humano. La fase humana mantiene su ambiente agradable. | ✅ Verificado (nivel de tensión 0,34 y amenaza 0,85 durante el ataque) · 🔍 escucha |
| 25 | Olas humanas a 0,28 (antes 0,34). Olas de la tortuga más direccionales. Gaviota más presente y espacial. Fuegos con su retardo físico. Sonidos puntuales en un *pool* sin asignaciones. | 🟡 · 🔍 |

---

## 2. Detalles técnicos

### 2.1 Interfaz para VR

- **Colocación.** `LazyFollow` sigue la cabeza solo en guiñada y con histéresis (se recoloca a partir de 22–34°). Toma la altura de los ojos suavizada, nunca la de la mirada. Siempre mira a los ojos con el "arriba" del mundo, así que el alabeo es siempre 0. El desplazamiento sigue al cuerpo con una zona muerta de 8 cm. Los menús fijos solo se recolocan si se pierden de vista más de 2,5 s.
- **Distancias.** Menú 2,0 m · subtítulos 1,8 m · historia 2,0 m · pistas 1,7 m (−12°) · objetivos 1,6 m (−27° a la izquierda) · controles 1,6 m (+35° a la derecha) · pausa 1,6 m · final 2,1 m.
- **Tipografía.** `UITheme.FontFor(grados, distancia)` con la medida real de TMP (0,12 m por unidad). Títulos de 4,6–5,2°, cuerpo de 1,6–2°, metadatos ≥ 1°. Contorno fino oscuro para leer sobre la arena clara y el mar nocturno.
- **Profundidad.** Fase humana: los paneles respetan la profundidad del mundo (una mano delante tapa el texto, como debe ser) y su fondo escribe profundidad, así que los letreros del mundo no lo atraviesan. Fase tortuga: se dibujan encima (no hay manos y la arena está a centímetros).
- **Estilo.** Rectángulos redondeados con borde sutil, acento cálido de arena y atardecer para el humano, acento de mar a la luz de la luna para la tortuga, botones con *hover*, aro de foco y tic sonoro.
- **Objetivos.** Lista compacta que se reduce al objetivo actual tras 12 s sin cambios y se despliega al mirarla. La flecha indica la dirección. El texto solo se reconstruye cuando cambia, sin basura por fotograma.
- **Lectura.** Toda pista o subtítulo dura al menos su tiempo de lectura (1,4 s + 0,3 s por palabra). El final: "For you, it was just another perfect day." 6,5 s y "But what was it like for her?" 6 s (antes 4 y 3,6). La pantalla final aparece línea a línea y los botones solo tras 3–7 s de lectura.

### 2.2 Cuerpo en primera persona y gigante

`SkinnedBodyFollow`: la cadera se coloca en su pivote, la cabeza sigue solo en rotación, y brazos y piernas se resuelven con IK analítica de dos huesos sobre las longitudes reales del rig, con el codo o la rodilla hacia el pivote del solver y la torsión tomada de los pivotes. `HumanAvatar`: cuello desde el pivote de la cabeza con cabeceo limitado a −50°/+70° y sin alabeo. Constructor: torso adelgazado en una copia de la malla solo para el jugador (756 vértices, profundidad ×0,5 delante y ×0,8 detrás, anchura ×0,8, transiciones suaves, sin costuras).

### 2.3 Escala de la tortuga (`StereoWorldScale`)

En el visor, el `Player.log` mostrará una de estas dos líneas:
- `eye separation already scaled by the runtime (3.15 mm)`: el runtime ya escalaba la IPD. Entonces la causa estaba en la comparación de alturas y en las referencias de la escena; el ajuste de recalibración vertical y la cercanía del gigante siguen aplicando.
- `eye separation NOT scaled by the runtime (63.0 mm at rig scale 0.050): corrected x0.050`: era la causa principal y ahora está corregida.

Si este ajuste provocara cualquier problema, `StereoWorldScale.Enabled = false` lo desactiva sin tocar nada más.

### 2.4 Tortuga: recorrido y final

La ruta, los disparadores, el hoyo, las latas y la bolsa no cambian de sitio. La orientación se refuerza con los rastros de las hermanas y el resplandor del horizonte. Nuevo final: alivio (4,2 s) → la gaviota (como en el diseño del equipo) → negro → pantalla final. `ExperienceDirector.gullTakesHerAtEnd = false` deja un final de alivio puro en el que se aleja nadando, por si el equipo lo prefiere tras probarlo.

---

## 3. Rendimiento y estabilidad

**Investigación** (Editor y configuración; las cifras reales a 90 Hz solo se pueden medir en el visor):

1. **Configuración PCVR** (la de Link, donde se notaron los tirones): el `PC_RPAsset` copiaba las texturas de profundidad y opacas en cada fotograma de cada ojo, aunque ningún shader las usa. Además tenía HDR, 4 cascadas de sombras con sombras suaves, sombras en luces adicionales y **MSAA desactivado**. Ahora: sin copias, sin HDR, MSAA 4×, 2 cascadas a 35 m y sin sombras en luces adicionales.
2. **Partículas:** cada partícula de los fuegos llevaba su propia estela (el coste crece con las partículas). Ahora son *billboards* estirados, con menos partículas y humo limitado a 260.
3. **Basura (GC):** cada sonido creaba y destruía un GameObject; ahora hay un *pool*. El HUD reconstruía cadenas y textos en cada fotograma; ahora solo cuando cambian. La mano escaneaba renderers con asignación de memoria al pasar por encima de un objeto; ahora usa los colliders en caché. Resultado en Play Mode (Editor): ~1–1,6 KB/fotograma de media en todo el recorrido.
4. **Contornos:** un dibujo extra solo para los ≤ 4 objetos resaltados, mallas suavizadas en caché y nada para objetos con *static batching*.
5. **Luces:** sin cambios en número (4 luces reales en la guirnalda, sin sombras).
6. **Diagnóstico:** `PerfMonitor` escribe cada 10 s en `Player.log` el tiempo de fotograma medio y peor, el % fuera de presupuesto, los tirones (> 2× presupuesto, con el momento en que ocurren), la memoria asignada por fotograma, las recolecciones de GC y el estado del ajuste estéreo. En builds de desarrollo añade llamadas de dibujo, SetPass y triángulos.

Los tirones de 50–550 ms que aparecen en el Editor coinciden con cargas de escena y la compilación de shaders. Son propios del Editor y no del juego, pero conviene confirmarlo en el visor con el log.

**Arranque PCVR (crasheos previos):** Windows usa explícitamente **Direct3D 11**; antes la API era automática y Unity 6 puede elegir D3D12, con menos recorrido en OpenXR/Link. Se ha quitado el **loader de XR Simulation** que estaba tras OpenXR en Standalone y se ha desactivado la capa API de OpenXR de **Meta XR Simulator** (`XrApiLayer_METAX_operator.dll`). Single Pass Instanced, perfiles Touch Plus y Touch, y ejecución en segundo plano para Link.

---

## 4. Pruebas realizadas

Todas las pruebas se ejecutan en Unity 6000.6.4f1 en modo batch, sin visor, con entrada simulada (Desktop Testing:
teclado y ratón sobre los mismos `VRGrabbable`, `PokeButton` y `VRHand`). Informes: `Docs/QA/Test_test_*.txt`;
resumen de la última ejecución: `Logs/QA_RunAll.txt`.

| Ejecución | Qué cubre | Resultado |
|---|---|---|
| Constructor + validador | Escena regenerada, sin scripts perdidos ni referencias nulas | **VALIDATION OK** |
| `qa` (nuevo, `Tests/QATests.cs`) | Todo lo de este informe que se puede medir: UI (distancia, alabeo, tamaño de letra mínimo en menú, objetivos, pistas, final), modos de mando, ajuste estéreo, cuerpo (pecho detrás de los ojos, brazos sin estirarse, el cuerpo se dibuja), contorno del objeto del objetivo (≤ 4 a la vez), agarre a distancia, destellos superpuestos que dejan el fundido en negro, recuperación de objetos (pelota en el mar), cubo (3 paladas exactas, indicador), linterna (botón, agitado y *cooldown*), bolsillo (en reposo, al caminar, al soltar), foto inválida y válida, "REACH THE SHORE", música, cuello de la tortuga, orientación de la gaviota, ausencia de velo blanco en el ataque, cuello del gigante, plástico, humo, alivio, captura, pantalla final y asignaciones de memoria | **47/47** |
| `late` (existente, adaptado) | Linterna, nido, paseo nocturno, foto, Acto II completo hasta la pantalla final | **49/49** |
| `turtle` (existente, adaptado) | Experiencia de la tortuga con la playa por defecto: cámara a 7,4–7,8 cm, límites, gaviotas, luces, música, hoyo, bolsa, gigante y flash, final, menú | **36/36** |
| `human` (existente) | Todas las actividades saltables dejando su rastro, continuidad al Acto II | **6/6** |
| **Total** | | **138/138** |
| `skip` (nuevo, §0) | «Skip Objective» de principio a fin | **62/62** |
| **Total con la actualización** | | **200/200** |

Cambios en las pruebas antiguas (solo donde el comportamiento ha cambiado a propósito): el HUD ya no es un *Canvas*; el
título es "REACH THE SHORE"; la foto exige disparo explícito; la bolsa se traga; el final incluye el alivio; el
deslumbramiento se mide sobre la capa de destello (antes sobre el fundido).

**Arranque de la build PCVR** (`Builds/PCVR_QA_Final/SameShore.exe`, sin visor conectado, 45 s): arranca en
**Direct3D 11.0**, OpenXR informa de que no hay runtime ni visor (`XR_ERROR_INITIALIZATION_FAILED`, lo esperable), el
menú funciona en la ventana espejo, **0 excepciones** en `Player.log` y el proceso sigue vivo.

**Rendimiento en el Editor** (no representativo del visor, sirve para la basura de memoria y los picos): media de ~0,9 ms
de CPU por fotograma en la escena, **1,6 KB/fotograma** de memoria asignada de media durante todo el recorrido
(humano y tortuga). Los picos de 50–550 ms coinciden con cargas de escena y compilación de shaders del Editor.

**Iteraciones a partir de las capturas** (problemas detectados en las propias capturas y corregidos antes de la build
final): botones del menú con etiquetas solapadas; tarjeta de controles encima de la pista; letreros del mundo que se
dibujaban sobre los paneles; progreso del HUD pegado al texto; tripa y pecho en primera persona todavía grandes; el
hombro y el brazo tapando la cámara al hacer la foto; el anillo del castillo todavía visible; resplandor del horizonte
demasiado tenue; la pelota recuperada volvía a rodar (ahora queda aparcada hasta que se coge); y el cuerpo en primera
persona desaparecía al regenerar la escena (la malla se sobrescribía comprimida; ahora se crea de nuevo y hay una
prueba que lo vigila).

---

## 5. Capturas comparativas

`Docs/QA/` (generadas con `Tools/QA/make_sheets.py`; "antes" = la build probada con el visor, "después" = esta versión):

| Comparación | Archivo |
|---|---|
| Salida del nido: un solo objetivo, nueva UI, rastros | `Docs/QA/cmp_nest.jpg` |
| Las luces desde 8 cm | `Docs/QA/cmp_lights.jpg` |
| Latas y hoyo | `Docs/QA/cmp_hole.jpg` |
| La "medusa": contorno y dolor | `Docs/QA/cmp_bag.jpg` |
| El gigante desde 8 cm (cuello) | `Docs/QA/cmp_giant.jpg` |
| La foto | `Docs/QA/cmp_phone.jpg` |
| Pantalla final | `Docs/QA/cmp_end.jpg` |
| Las 16 vistas QA (las dos perspectivas: menú, UI, cuerpo, contorno, indicador del cubo, linterna, foto, tortuga hacia el mar, mirando abajo, gaviota, gigante, plástico, alivio, final) | `Docs/QA/qa_views_contact.jpg` |
| Vistas de la historia completa | `Docs/QA/story_views_contact.jpg` |

Originales a tamaño completo: `Logs/QA_Views/` y `Logs/Views/`; "antes": `Logs/Overhaul/views_late/`.

---

## 6. Builds

| Build | Ruta | Resultado |
|---|---|---|
| **PCVR** (Windows x64, Meta Horizon Link / Air Link, OpenXR, Direct3D 11, Single Pass Instanced) | `Builds/PCVR_QA_Final/SameShore.exe` | ✅ **Correcta**: 0 errores, 300 MB, 15,5 min. Arranque de 45 s sin visor: D3D11, 0 excepciones (detalle en el §4). |
| **Quest 3 APK** (Android ARM64, IL2CPP, Vulkan, OpenXR, multiview, ASTC) | `Builds/Quest3_QA_Final/SameShore.apk` | ✅ **Correcta**: 0 errores, 134 MB, 15,3 min. El módulo Android, el SDK, el NDK y OpenJDK ya están instalados en 6000.6.4f1. |
| **PCVR con «Skip Objective»** | `Builds/PCVR_Skip/SameShore.exe` | ✅ **Correcta** (§0.6). |
| **Quest 3 APK con «Skip Objective»** | `Builds/Quest3_Skip/SameShore.apk` | ✅ **Correcta** (§0.6). |
| Builds anteriores | `Builds/PCVR/` | Sin tocar. |

**Probar con Link:** encender Meta Horizon Link (o Air Link) y ejecutar `Builds/PCVR_Skip/SameShore.exe` (la versión más reciente). El runtime
OpenXR activo debe ser el de Meta: Meta Horizon Link → Ajustes → General → *OpenXR Runtime* → *Set Meta Horizon Link as
active*.

**Instalar la APK:** `adb install -r Builds/Quest3_Skip/SameShore.apk` (o con Meta Quest Developer Hub). Aparece en
Biblioteca → Orígenes desconocidos.

**Registros para la próxima sesión:** PC: `%USERPROFILE%\AppData\LocalLow\CSIM UPF\Same Shore\Player.log`. Quest:
`adb logcat -s Unity`. Buscar `[SameShore][Perf]` (rendimiento) y `StereoWorldScale` (escala de la tortuga).

Tras la APK, la plataforma activa del proyecto se ha devuelto a Windows. Para regenerar todo: `powershell -File
Tools/QA/run_all.ps1 -Apk` (unos 90 min, sobre todo por la compilación de shaders).

---

## 7. Controles definitivos de Meta Quest 3

| Acción | Humano (dos mandos) | Humano (un mando) | Tortuga | Teclado (Editor) |
|---|---|---|---|---|
| Moverse | Stick izq. | Stick arriba/abajo | Stick adelante/atrás (cualquiera) | WASD |
| Girar | Stick der. (30°) | Stick izq./der. (30°) | Stick izq./der. (lento) | Ratón / A-D |
| Agarrar (cerca o **apuntando a distancia**) | Grip | Grip | — | E / clic izq. |
| Usar lo que sostienes | Gatillo | Gatillo | Morder: gatillo | F / clic der. |
| Botón del objeto (linterna, foto) | A / X | A / X | — | F |
| Linterna | A/X, gatillo o **agitarla** | Igual | — | F |
| Pulsar botones del mundo | Tocar, o apuntar + gatillo | Igual | — | Apuntar + E |
| Impulso | — | — | A / X | Espacio |
| Objetivos | Clic de cualquier stick | Clic del stick | Igual | H |
| Tarjeta de controles | B / Y (pulsar) o mirar el mando | Igual | Igual | — |
| Pausa | Menú ≡ o **mantener B/Y** | Mantener B/Y | Igual | Esc / P |
| **Saltar objetivo** (§0) | **Mantener 4 s el clic de un stick** (centrado) | Igual | Igual | Mantener K 4 s |

El modo de mando se elige en el menú principal y en la pausa ("Controls: Automatic / Two controllers / Left controller only / Right controller only").

---

## 8. Pendiente de comprobar físicamente con las Quest 3

1. **Escala de la tortuga:** leer en `Player.log` la línea `StereoWorldScale` (§2.3) y comprobar si el humano y el mobiliario se sienten gigantes. Si el caso es "NOT scaled", comparar con `Enabled = false` para confirmar la diferencia.
2. **Interfaz:** legibilidad a través de las lentes, distancias (¿algún panel demasiado lejos?) y que la tarjeta de controles no tape objetos.
3. **Cuerpo:** comodidad al mirar abajo sentado y de pie, al agacharse y al estirarse. Que la ocultación del brazo a menos de 20 cm de la cámara no moleste (al beber y al sacar fotos).
4. **Agarre a distancia:** tamaño del cono (12°) y alcance (3,2 m); comprobar que no se cogen objetos sin querer.
5. **Un mando:** jugar la experiencia completa solo con el derecho y solo con el izquierdo.
6. **Linterna:** umbral del agitado (1,7 m/s y giro brusco); que caminar no la encienda.
7. **Gaviota:** confort de la captura (subida de 3 m en 3,8 s, sin giros), anticipación por sonido y vibración, y que no vuelva a verse el blanco.
8. **Música:** el tono emocional y la mezcla con la música del humano en el campamento.
9. **Orilla y rastros:** naturalidad desde 8 cm y si los jugadores dejan de desviarse.
10. **Rendimiento:** 90 Hz estables en Link (y en la APK). Revisar las líneas `[Perf]` del log en el nido, la guirnalda, el campamento, la gaviota y el final. Palancas si no llega: escala de render 0,9, `spanRealLight` a 2 tramos, 80/72 Hz en `QuestPerformance`.
11. **Fuegos:** que el humo se vea igual en los dos ojos.
12. **Postes:** postura cómoda al enganchar la guirnalda a 1,25 m.
13. **Skip Objective:** que el clic mantenido del stick sea cómodo en los dos mandos y en un solo mando; que no salte nunca sin querer al caminar o reptar (zona muerta del 60 %); que la cuenta atrás y la vibración se entiendan; y que un clic corto siga mostrando u ocultando los objetivos sin retraso molesto (ahora actúa al soltar).

---

## 9. Archivos

**Nuevos:** `Scripts/Core/ControlScheme.cs`, `StereoWorldScale.cs`, `PerfMonitor.cs` · `Scripts/Interaction/Highlighter.cs`,
`RecoverableItem.cs` · `Scripts/Story/PailGauge.cs`, `PhonePocket.cs` · `Scripts/Turtle/HurtFeedback.cs`, `TurtleScore.cs` ·
`Shaders/Outline.shader` · `Editor/QABuild.cs`, `QAProbe.cs`, `SameShoreSceneBuilder.QA.cs` · `Tests/QATests.cs` ·
`Tools/Audio/synth_audio_qa.py`, `Tools/QA/run_all.ps1`, `Tools/QA/make_sheets.py` · audio nuevo:
`turtle_tension_base_loop.wav`, `turtle_tension_danger_loop.wav`, `turtle_relief.wav`, `gull_wingbeat_loop.wav`,
`pain_groan.wav`.

**Modificados:** `Scripts/UI/VRUI.cs` (reescrito), `ObjectiveHUD.cs` (reescrito), `ControlsHint.cs` (reescrito),
`ObjectiveMarker.cs` · `Scripts/Core/ExperienceDirector.cs`, `ObjectiveTracker.cs`, `ScreenFader.cs`, `XRInput.cs`,
`SameShoreAssets.cs` · `Scripts/Human/HumanAvatar.cs`, `SkinnedBodyFollow.cs` · `Scripts/Interaction/VRHand.cs`,
`VRGrabbable.cs`, `VRGrab.cs`, `FlashlightUse.cs` · `Scripts/Story/PhoneCamera.cs`, `SandcastleSite.cs`, `TurtleStory.cs`,
`GullEncounters.cs`, `LightGarland.cs`, `FireworksShow.cs`, `CanTossGame.cs`, `HumanPuppet.cs` ·
`Scripts/Environment/Seagull.cs` · `Scripts/Turtle/HatchlingAvatar.cs`, `TurtleVitality.cs` · `Shaders/UIOverlay.shader` ·
`Editor/SameShoreSceneBuilder*.cs`, `ProceduralArt.cs` · `Tests/StoryTests.cs`, `SmokeTestRunner.cs`, `TestInput.cs` ·
scripts del equipo (cambios mínimos y comentados): `Assets/Scripts/PlayerPhaseSwitcher.cs` (tolerancia vertical),
`SmoothLocomotion.cs` (sticks según el modo de mando) · ajustes: `Assets/Settings/PC_RPAsset.asset`, `Assets/XR/*`,
`ProjectSettings/ProjectSettings.asset` · escena y recursos generados (`Assets/SameShore/Scenes`, `Generated`,
`Resources`) · `README.md` (enlace a este informe).

**Actualización «Skip Objective»:** nuevos `Scripts/Core/ObjectiveSkip.cs` y `Tests/SkipTests.cs`; modificados `ExperienceDirector.cs`, `ObjectiveTracker.cs`, `XRInput.cs`, `BeachLog.cs`, `ObjectiveHUD.cs`, `ControlsHint.cs`, `Tests/SmokeTestRunner.cs`, `Editor/QABuild.cs` (carpetas de build nuevas) y `Tools/QA/run_all.ps1` (escenario `skip`).

**Historial:** `git log restore/pre-qa-quest3..feature/qa-quest3-fixes`.
