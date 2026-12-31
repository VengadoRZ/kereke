<div align="center">

<img src="Assets/Icons/KerekeLogo.png" width="160" alt="Kereke Logo" />

# KEREKE

**Videojuego táctico de disparos en primera persona (FPS) por rondas para Windows**

[![Plataforma](https://img.shields.io/badge/Plataforma-Windows%2064--bit-0078D6?style=for-the-badge&logo=windows)](https://github.com/VengadoRZ/kereke/releases/latest)
[![Motor](https://img.shields.io/badge/Unity%206-C%23%20%7C%20URP-000000?style=for-the-badge&logo=unity)](https://unity.com/)
[![Multijugador](https://img.shields.io/badge/Multijugador-LAN%20%7C%20Steam%20%7C%20Bots-2EA44F?style=for-the-badge)](https://github.com/VengadoRZ/kereke/releases/latest)

### ⬇️ Descarga directa para Windows

[![Descargar Instalador](https://img.shields.io/badge/Descargar_Kereke_Instalador.exe-v1.0_(~171_MB)-2EA44F?style=for-the-badge&logo=windows)](https://github.com/VengadoRZ/kereke/releases/latest/download/Kereke_Instalador.exe)
[![Ver Releases](https://img.shields.io/badge/Ver_todas_las_versiones-Releases-1F6FEB?style=for-the-badge&logo=github)](https://github.com/VengadoRZ/kereke/releases)

</div>

---

## 🎯 ¿Qué es Kereke?

**Kereke** es un shooter táctico en primera persona de enfrentamientos por rondas (**Terroristas vs. Policías SWAT**) construido en **Unity 6 (URP)** y **C#**, pensado para ofrecer partidas rápidas en **solitario contra bots**, en **red local (LAN)** o **en línea mediante Steam**, manteniendo buen rendimiento incluso en computadores portátiles con **8 GB de RAM**.

---

## ✨ Características principales

- **Formato competitivo MR12:** Partidas a 12 victorias (extensión a 15 en empate 11–11), cambio de bando automático tras 6 rondas y fase de compra de 15 segundos.
- **3 modos de juego:**
  - **Solo vs Bots:** Inteligencia artificial autónoma sobre *NavMesh* en dificultades *Fácil*, *Normal* y *Difícil*.
  - **Red Local (LAN):** Descubrimiento automático de salas por UDP en la misma red.
  - **En línea (Steam):** Creación de salas e invitación mediante *Steam Relay* conservando tu nombre de perfil.
- **4 mapas diferenciados:**
  - `Dust2` — Pasillos amplios, líneas largas de tiro y zonas de plantado **A / B**.
  - `Inferno` — Rutas cerradas, enfrentamientos rápidos, escaleras practicables y zonas **A / B**.
  - `Complejo Táctico` — Mapa de entrenamiento y combate urbano con señalización clara hacia **A / B**.
  - `Mansión` — Eliminación directa por equipos (sin bomba C4).
- **Arsenal y economía táctica:**
  - **Armas:** Remington 870, AK-47, Carabina M4A1, Francotirador L96A1, Pistola Mark 23 y Cuchillo Mariposa.
  - **Utilidades y equipo:** Granada Fragmentaria (HE con animación 3D), Granada Aturdidora (Flash), Granada de Humo, Chaleco / Casco y Kit de Desactivación (SWAT).
  - **Objetos compartibles:** Suelta armas, granadas, C4 o kit con `G` (o al morir) y recógelos con `E`; puedes llevar hasta 2 granadas del mismo tipo recogiéndolas del suelo.
- **Tutorial interactivo de combate:** Campo práctico guiado para probar movimiento, disparo, granada de humo, tienda y bots.
- **Optimización y controles independientes:** Perfiles gráficos (`Bajo`, `Medio`, `Alto`), cambio de resolución, límite de FPS y mezcla independiente de volumen general, disparos y pasos.

---

## 📸 Capturas del juego

<div align="center">
<table>
  <tr>
    <td align="center">
      <img src=".github/media/menu.jpg" width="420" alt="Menú principal de Kereke" /><br/>
      <sub><b>Menú principal</b></sub>
    </td>
    <td align="center">
      <img src=".github/media/lobby.jpg" width="420" alt="Sala de partida" /><br/>
      <sub><b>Sala de partida (Solo vs Bots / Local / Steam)</b></sub>
    </td>
  </tr>
  <tr>
    <td align="center">
      <img src=".github/media/tienda.jpg" width="420" alt="Tienda táctica" /><br/>
      <sub><b>Tienda táctica de equipamiento</b></sub>
    </td>
    <td align="center">
      <img src=".github/media/gameplay.jpg" width="420" alt="Vista en primera persona" /><br/>
      <sub><b>Combate en primera persona y HUD táctico</b></sub>
    </td>
  </tr>
</table>
</div>

---

## 🚀 Instalación rápida (Windows)

1. Descarga **[`Kereke_Instalador.exe`](https://github.com/VengadoRZ/kereke/releases/latest/download/Kereke_Instalador.exe)** desde la sección de [Releases](https://github.com/VengadoRZ/kereke/releases/latest).
2. Ejecuta el instalador y sigue el asistente (crea automáticamente la carpeta de instalación y el acceso directo en el escritorio).
3. Inicia **Kereke** desde el escritorio. *(Si vas a jugar en línea por Steam, mantén Steam abierto antes de abrir el juego).*

> **Nota sobre Windows SmartScreen:** Al tratarse de un ejecutable independiente sin firma comercial, Windows puede mostrar *"Windows protegió su PC"*. Haz clic en **Más información** → **Ejecutar de todas formas**.

---

## 🎮 Controles básicos

| Acción | Tecla |
| :--- | :--- |
| Moverse / Saltar | `W A S D` / `Espacio` |
| Agacharse / Sigilo | `Ctrl` / `Shift` |
| Disparar / Apuntar (Mira) | `Clic Izquierdo` / `Clic Derecho` |
| Recargar | `R` |
| Cambiar arma (Principal / Pistola / Cuchillo / Granadas / C4) | `1` · `2` · `3` · `4` · `5` |
| Tienda de compra | `B` |
| Tirar arma o granada / Recoger objeto / Plantar o desactivar C4 | `G` / `E` |
| Tabla de puntuaciones | `Tab` |
| Pausa / Menú | `Esc` |

---

## 💻 Requisitos recomendados

- **Sistema operativo:** Windows 10 / 11 (64 bits)
- **Memoria RAM:** 8 GB (usar perfil gráfico **Bajo** en equipos con gráficos integrados)
- **Almacenamiento:** ~500 MB libres en disco
- **Red (opcional):** Conexión LAN o cliente de Steam para partidas multijugador

---

## 🛠️ Compilación desde el código fuente

- **Motor:** Unity 6 (`Universal Render Pipeline`)
- **Carpeta principal de scripts:** `Assets/Starter Assets/Runtime/FirstPersonController/Scripts/`
- **Generación de ejecutable e instalador:**
  - Compilación de mapas verificados y binario Windows desde el menú de editor (`BuildKerekeWindows`) hacia `Builds/Kereke.exe`.
  - Empaquetado del instalador con [`Tools/BuildKerekeInstaller.ps1`](Tools/BuildKerekeInstaller.ps1) hacia `Dist/Kereke_Instalador.exe`.
