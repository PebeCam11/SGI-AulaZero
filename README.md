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
**Con gafas:** conectar el visor, entrar en Link, abrir `AulaZero.unity`, pulsar **Play**, ponerse el visor y **dejar los mandos en la mesa**. A los 4 s de detectar la sala empiezan a salir zombis del suelo, hasta 3 a la vez, y caminan hacia el jugador. Todavía no atacan ni rodean los muebles.

**Sin gafas:** con Link cerrado, Play carga una sala de prueba a los 3 s.

| Control | Qué hace |
|---|---|
| Apuntar con la mano y juntar índice y pulgar | Dispara (provisional); un zombi muere con 2 aciertos |
| Clic izquierdo | Dispara, solo sin gafas |
| Tecla M | Muestra u oculta la sala detectada: superficies, nombres, medidas y malla |
| WASD y botón derecho del ratón | Moverse y mirar, solo sin gafas |

Los números ajustables están en `Assets/AulaZero/Resources/GameSettings.asset`. Los mensajes de la consola empiezan por `[AULA]`.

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
