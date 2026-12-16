# Aula Zero: Invasión

Proyecto para Meta Quest 3 (Unity 6000.5.0f1 + Meta XR SDK 210). Todo se prueba **al pulsar Play, sin build**, con las gafas por Quest Link.

- **Aula Zero: Invasión** (`Assets/AulaZero/AulaZero.unity`): el juego. Se juega **solo con las manos**.
- **SalaMesh** (`Assets/SalaMesh/SalaMesh.unity`): prueba de la sala y de las manos: apuntar y lanzar pelotas, sin mandos.

## Abrirlo en otro PC
1. Instalar Unity **6000.5.0f1** y clonar: `git clone https://github.com/PebeCam11/SGI-AulaZero.git`
2. Abrir la carpeta con Unity Hub. La primera vez tarda, porque descarga los paquetes de Meta.
3. Si Unity pregunta por **Meta XR Feature Set**, responder **Yes**.

## Preparación (una vez)
1. **En el visor, fuera de Link:** Ajustes › Entorno físico › Configuración del espacio, y escanear la sala. Por Link no se puede escanear.
2. **En el PC, app Meta Horizon Link:** Settings › Developer (o Beta), activar **Spatial Data over Meta Quest Link** y **Passthrough over Meta Quest Link**. Meta Horizon Link debe ser el runtime OpenXR activo.
3. **En el visor:** Ajustes › Seguimiento del movimiento, activar el **seguimiento de manos**.
4. Reiniciar Unity después de cambiar esos ajustes.

## Aula Zero
**Con gafas:** conectar el visor, entrar en Link, abrir `AulaZero.unity`, pulsar **Play**, ponerse el visor y **dejar los mandos en la mesa**. En cuanto llega la sala aparece el panel de inicio con sus medidas, los gestos y el récord de cada modo. Apuntar con la mano derecha a *Modo libre* u *Oleadas* y pellizcar. La malla que capturó el visor **no se dibuja**, pero sigue funcionando: tapa a los zombis y recibe los disparos. Para verla: menú › Depurar › Malla del aula.

**Sin gafas:** con Link cerrado, Play carga a los 3 s un aula escaneada de ejemplo, con su malla, y manos manejadas por teclado.

| Gesto | Qué hace | Sin gafas |
|---|---|---|
| Mano en pistola y **golpe rápido hacia arriba**, como el retroceso (cualquier mano) | Disparo hacia donde se apuntaba antes del golpe. Para repetir, bajar la mano; un caminante muere con 2 aciertos. Con un zombi a menos de 2 m ayuda más a apuntar y basta un golpe más corto | Clic izquierdo |
| Juntar las dos manos abiertas, palmas hacia delante, y empujar | Rayo cargado: atraviesa a varios zombis | Mantener C y soltar |
| Puño izquierdo levantado delante, sin la palma al cielo | Escudo: para los golpes de frente; la derecha sigue libre | Mantener G |
| Con la barra llena, puño con la palma al cielo y abrir la mano | Ataque definitivo: explosión que alcanza a todos los zombis del aula, estén donde estén (al jefe le quita el 35 %) | Mantener U y soltar |
| **Tocar con el índice derecho el rótulo MENÚ de la muñeca izquierda** (mano izquierda relajada o abierta) | Abre el menú y lo deja fijo delante. Se cierra con *CERRAR* o tocando otra vez el rótulo | Botón MENÚ del inicio |
| Mirarse la palma izquierda (no el puño) | Abre el menú encima de la mano; se cierra al girar la muñeca | Tab y clic |
| Apuntar a una opción del menú y pellizcar con la derecha | La pulsa | Clic |
| Apuntar a una pared y mantener la pinza, 0,7 s | Pone un portal; sobre uno ya puesto, lo quita | Tecla 4, apuntar y mantener el clic |
| Palma abierta al cielo, 1 s | Cierra todos los portales 6 s; después se abren solos. Se puede repetir a los 20 s | Tecla 6 |

Más teclas sin gafas: WASD y botón derecho del ratón para moverse y mirar; Intro pulsa el primer botón del panel; M cambia la malla (oculta, suave, completa, con nombres); 1 a 6, posturas de la mano derecha (con Mayús, de la izquierda).

**Partida.** *Libre*: zombis sin fin y, al caer, se reaparece. *Oleadas*: 30 s cada una, con descanso, cada vez más difíciles; cada 3 llega el jefe final (×10 de vida, 1000 puntos), siempre por el punto más lejano del jugador, y hasta la 5 cada una estrena tipos de zombis, que se anuncian y salen los primeros. En la primera oleada, y en los primeros 30 s del modo libre, los zombis salen solo por los portales más lejanos. Los puntos suben con el combo y se guarda el récord. Eliminar un zombi devuelve un 5 % de la vida y eliminar al jefe, un 20 %. Al recibir un golpe, un arco rojo señala de qué lado ha venido (arriba, delante; abajo, detrás); las flechas moradas señalan portales.

**Zombis:** caminante (verde, desde la oleada 1), trepador (naranja, se sube a los muebles, 2), reptante (violeta, a ras de suelo, 2), corredor (amarillo, rápido y débil, 3), saltador (rojo, salta los muebles y un aro avisa de dónde cae, 4) y bruto (azul, grande, lento y pega el doble, 5). En modo libre salen todos. La oleada de cada tipo se cambia en `GameSettings` (*From Wave*). A veces se esconden detrás de un mueble. Las columnas se rodean siempre; si uno lleva 1,5 s sin avanzar (*Zombie Stuck Seconds*), busca otro camino. Al cambiar el jugador de sitio, los portales automáticos se reparten lejos de él. Si algo real los tapa se ve su silueta, y de cerca se transparentan.

**Menú:** mientras está abierto el juego se pausa: zombis, portales y tiempo se paran. Con *Modo › Con el menú abierto: El juego sigue* se puede cambiar todo sin parar la partida; el menú va con el jugador cuando anda. En la pantalla de inicio solo se abre con su botón. Pestañas Modo, Zombis, Gore (0 a 3; empieza en 3), Poderes y Depurar. Cada opción cambia `GameSettings` y dura hasta salir de Play. Los valores iniciales están en `Assets/AulaZero/Resources/GameSettings.asset`.

La oclusión usa la malla del escaneo, no el sensor de profundidad: una persona u objeto que se mueva no tapa a los zombis. Los mensajes de la consola empiezan por `[AULA]`.

### Pruebas automáticas
Menú **SGI › Pruebas**: Todas, o solo Sala, Manos, Partida, Poderes, Zombis, Gore, Menú o Sonido y rendimiento. Se hacen **con las gafas desconectadas**; entran en Play, juegan solas y dejan el resultado en la consola con `[PRUEBA]`.

En modo batch, con el proyecto cerrado en Unity:
```
Unity.exe -batchmode -projectPath . -executeMethod AulaZero.EditorTests.SmokeTests.RunAll -logFile pruebas.log
```
El resultado está en la línea `[PRUEBA] N bien, M mal` de `pruebas.log`.

### Ajustar el disparo
En `GameSettings`, apartado *Manos*: si cuesta disparar, bajar **Recoil Degrees** (12); si se dispara solo al apuntar, subirlo. Con *Show Hand Pose* (menú › Depurar) se ven junto a la mano los grados de cada golpe. En menú › Poderes › Disparo se puede poner automático.

## SalaMesh
1. Conectar el visor por Quest Link (cable o Air Link) y entrar en Link.
2. Abrir `Assets/SalaMesh/SalaMesh.unity` y pulsar **Play**.
3. Ponerse el visor: la malla se ve muy tenue sobre la sala real. El panel de estado se oculta a los 10 s de detectar la sala.

### Comprobar que la sala se ha detectado
Dejar los mandos en la mesa. Junto a cada mano se ve la fuerza de sus pinzas; si no se detecta ninguna, sale un aviso.

| Mano (cualquiera) | Qué hace |
|---|---|
| Apuntar | Ilumina la malla alrededor del punto y dice qué superficie es (suelo, pared, mesa…) y a qué distancia |
| Juntar índice y pulgar | Lanza una pelota que rebota en la sala real |
| Juntar corazón y pulgar | Muestra u oculta la malla completa |

Para verla más o menos en reposo: `Assets/SalaMesh/MallaSala.mat`, propiedad `_BaseAlpha` (0 = invisible).

Si algo falta, el panel y la consola (`[SALA]`) indican qué hacer. Esta escena nunca muestra salas de ejemplo.

Para repetir la configuración: menú **Sala › Configurar proyecto**.

> La malla es la del último escaneo; no se actualiza en vivo si se mueven muebles.
