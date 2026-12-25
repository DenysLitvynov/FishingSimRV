# Caseta y sonido (tareas 9 y 10)

`Caseta_Interior.blend` es el modelo original del interior; `sonidos.py` genera los efectos y la música nuevos.
En Unity todo se monta desde **Tools > Serene Lake RV > Caseta y sonido**.

## Prefabs (`Assets/Prefabs/Caseta`)

| Prefab | Para qué | Notas |
|---|---|---|
| `Caseta_Completa` | Es el que está en la escena Menu | Contiene los cuatro siguientes, ya colocados |
| `Caseta_Interior` | Paredes, muebles y decoración | `Suelo (teletransporte)` tiene el collider para la TeleportationArea |
| `Caseta_Cana` | Jugar | `Cana_Menu` es la caña del juego, con sus colliders |
| `Caseta_Tele` | Vídeo 360º | `Tele_Pantalla` tiene UV de 0 a 1: admite una RenderTexture |
| `Caseta_Radio` | Ajustes | Ya funciona: perillas y panel |
| `Caseta_Pizarra` | Tutorial | Solo el modelo; `UIAnchor` coincide con el de `Pizarra_Tutorial_3D` |
| `Caseta_Cartel` | Rótulo de madera | Cambia el texto del hijo `Texto` |

El revestimiento y los muebles llevan la luz horneada en la textura (material Unlit): añadir luces no les afecta.

## Sonido

- Los clips están en `Assets/MenuRV/Resources/SereneLakeAudio`.
- Si creas un `AudioSource` por código, añade `AudioJuego.Enrutar(fuente, AudioJuego.Canal.Efectos)`;
  si lo pones en una escena o prefab, elige un grupo de `MezclaSereneLake`. Si no, ignora los volúmenes de la radio.
- Otro panel de ajustes (por ejemplo, la pausa) puede usar `AudioJuego.Leer`, `AudioJuego.Fijar` y el evento `AudioJuego.Cambiado`.
