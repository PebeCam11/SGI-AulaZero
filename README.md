# My project

Proyecto de prueba (Unity 6000.5.0f1 + Meta XR SDK 210) que muestra, **al pulsar Play y sin build**, la malla de la sala escaneada con un Meta Quest 3.

## Preparación (una vez)
1. **En el visor, fuera de Link:** Ajustes › Entorno físico › Configuración del espacio, y escanear la sala. Por Link no se puede escanear.
2. **En el PC, app Meta Horizon Link:** Settings › Developer (o Beta), activar **Spatial Data over Meta Quest Link** y **Passthrough over Meta Quest Link**. Meta Horizon Link debe ser el runtime OpenXR activo.
3. Reiniciar Unity después de cambiar esos ajustes.

## Uso
1. Conectar el visor por Quest Link (cable o Air Link) y entrar en Link.
2. Abrir `Assets/SalaMesh/SalaMesh.unity` y pulsar **Play**.
3. Ponerse el visor: la malla se ve muy tenue sobre la sala real. El panel de estado se oculta a los 10 s de detectar la sala.

### Comprobar que la sala se ha detectado
| Mando (cualquiera) | Qué hace |
|---|---|
| Apuntar | Ilumina la malla alrededor del punto y dice qué superficie es (suelo, pared, mesa…) y a qué distancia |
| Gatillo | Lanza una pelota que rebota en la sala real |
| A / X | Muestra u oculta la malla completa |

Para verla más o menos en reposo: `Assets/SalaMesh/MallaSala.mat`, propiedad `_BaseAlpha` (0 = invisible).

Si algo falta, el panel y la consola (`[SALA]`) indican qué hacer. La app nunca muestra salas de ejemplo.

Si Unity pregunta por **Meta XR Feature Set**, responder **Yes**. Para repetir la configuración: menú **Sala › Configurar proyecto**.

> La malla es la del último escaneo; no se actualiza en vivo si se mueven muebles.
