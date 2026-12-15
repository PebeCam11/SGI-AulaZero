# My project

Proyecto para Meta Quest 3 (Unity 6000.5.0f1 + Meta XR SDK 210). Todo se prueba **al pulsar Play, sin build**, con las gafas por Quest Link.

- **Aula Zero: Invasión** (`Assets/AulaZero/AulaZero.unity`): el juego, en desarrollo. Se juega **solo con las manos**.
- **SalaMesh** (`Assets/SalaMesh/SalaMesh.unity`): prueba de la sala y de las manos: apuntar y lanzar pelotas, sin mandos.

## Abrirlo en otro PC
1. Instalar Unity **6000.5.0f1** y clonar: `git clone https://github.com/henrypebesbperu/My-project.git`
2. Abrir la carpeta con Unity Hub. La primera vez tarda, porque descarga los paquetes de Meta.
3. Si Unity pregunta por **Meta XR Feature Set**, responder **Yes**.

## Preparación (una vez)
1. **En el visor, fuera de Link:** Ajustes › Entorno físico › Configuración del espacio, y escanear la sala. Por Link no se puede escanear.
2. **En el PC, app Meta Horizon Link:** Settings › Developer (o Beta), activar **Spatial Data over Meta Quest Link** y **Passthrough over Meta Quest Link**. Meta Horizon Link debe ser el runtime OpenXR activo.
3. **En el visor:** Ajustes › Seguimiento del movimiento, activar el **seguimiento de manos**.
4. Reiniciar Unity después de cambiar esos ajustes.

## Aula Zero
**Con gafas:** conectar el visor, entrar en Link, abrir `AulaZero.unity`, pulsar **Play**, ponerse el visor y **dejar los mandos en la mesa**. A los 6 s de detectar la sala se abre el primer portal. Los zombis salen por puertas, ventanas y paredes, rodean los muebles y pegan de cerca.

**Sin gafas:** con Link cerrado, Play carga una sala de prueba a los 3 s, con manos manejadas por teclado.

| Gesto | Qué hace | Sin gafas |
|---|---|---|
| Mano en pistola y bajar el pulgar (cualquier mano) | Dispara; un zombi muere con 2 aciertos | Clic izquierdo |
| Palma izquierda abierta hacia la cara, 0,8 s | Abre o cierra el menú; el juego queda en pausa | Tab |
| Apuntar a una pared y mantener la pinza, 0,7 s | Pone un portal; sobre uno ya puesto, lo quita | Tecla 4 o 3, apuntar con el ratón y mantener el clic |
| Palma abierta al cielo, 1 s | Cierra todos los portales o los vuelve a abrir | Tecla 6 |

Más teclas sin gafas: WASD y botón derecho del ratón para moverse y mirar; 1 pistola, 2 puño, 3 mano abierta, 4 pinza, 5 palma a la cara, 6 palma al cielo (con Mayús, la mano izquierda; repetir la tecla la relaja). Con M se ve la sala detectada.

**Menú:** número, velocidad, tamaño y daño de los zombis, tiempo entre ellos, ayuda al apuntar, sangre, disparo con el pulgar o automático, qué cosas reales tapan a los zombis, portales y vista de la sala detectada. Los botones se pulsan con la punta del índice, o apuntando y cerrando la pinza. Los cambios duran hasta salir de Play.

**Qué usa de la sala real**
- **Malla y muebles:** rutas de los zombis, oclusión (lo que queda detrás no se ve) y manchas de sangre, que chorrean por las paredes y gotean del techo.
- **Puertas, ventanas y paredes:** por donde salen los zombis. Antes avisan con luz, una grieta y un gruñido.
- **Manos:** tapan a los zombis que quedan detrás.

La oclusión usa la malla del escaneo, no el sensor de profundidad: una persona u objeto que se mueva no tapa a los zombis.

Los valores iniciales están en `Assets/AulaZero/Resources/GameSettings.asset`. Los mensajes de la consola empiezan por `[AULA]`.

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
