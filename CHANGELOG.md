# Historial de cambios

Formato basado en [Keep a Changelog](https://keepachangelog.com/es-ES/1.1.0/); versiones con [SemVer](https://semver.org/lang/es/).
Cada versión publicada tiene su etiqueta git (`vX.Y.Z`) y su release en GitHub: son los puntos de retorno.

## [Sin publicar]

### Seguridad
- **Atestación de procedencia** del MSI y del zip al crear una versión: `gh attestation verify` confirma que el
  archivo salió del workflow de este repositorio. No es firma de código: los avisos de Windows no cambian. *(Claude Duet)*

### Documentación
- **PulsoWin está en la Microsoft Store** ([9P191S8158QX](https://apps.microsoft.com/detail/9P191S8158QX)). El README
  muestra la insignia oficial, una sección «Instalar» que compara la Store con el MSI/zip (la Store no incluye lo que
  pide administrador) y la sección de firma ya no dice que falta publicarla.

## [0.5.0] — 2026-12-03

### Agregado
- **Modo claro / nocturno** con un botón en la cabecera (sol / luna). El cambio se ve con un círculo que crece
  desde el botón (≈0,5 s; directo si Windows tiene las animaciones apagadas) y la elección se guarda en
  `%LOCALAPPDATA%\PulsoWin\tema.txt`. El héroe animado y el Modo Gadget siguen oscuros.
- **ACTUALIZAR muestra el avance.** Una barra arriba con el total («2 de 5 · 40 %») y otra en cada fila mientras
  esa actualización se instala, con el porcentaje de descarga que dibuja winget. Si winget no informa una cifra,
  la barra se mueve sin porcentaje.
- **Botón «Cancelar» en ACTUALIZAR.** Detiene la actualización en curso (cierra winget) y salta las que faltan;
  la pestaña queda usable al instante. Las de Windows no se cortan a medias: la cancelación se aplica al
  terminar ese paso.
- **ACTUALIZAR: «Marcar todo» y contador** («3 de 7 marcadas»), además de la casilla de la cabecera,
  Ctrl/Shift + clic y el clic derecho de siempre.
- **RED: «↩ Volver a por interfaz».** Después de «Ver por proceso» se puede volver: cierra el proceso auxiliar con
  permiso de administrador y su sesión ETW. Para volver a ver por proceso se pide otra vez.
- **Confirmación con el estilo de la app** en vez del cuadro gris de Windows: tema claro u oscuro, lista de lo que
  se hará y el foco en «Cancelar» para que Enter no confirme sin querer.

### Cambiado
- **Paquete de la Microsoft Store sin `allowElevation`** (la certificación rechazó esa capacidad restringida).
  Dentro del MSIX la app detecta su identidad de paquete (`AppPackage`) y no ofrece nada que pida administrador:
  la pestaña RED queda por interfaz (sin «Ver por proceso») y los parches de Windows se instalan desde
  Configuración › Windows Update. El MSI y el zip no cambian.
- **Paquete de la Microsoft Store sin `unvirtualizedResources`** (la certificación la rechazó, política 10.6.3).
  La escritura en AppData queda virtualizada y el limpiador sigue liberando espacio: desde Windows 10 1903 los
  archivos que ya existen en AppData se borran en su lugar. Lo que crea la app (idioma, bitácoras y respaldo de
  cookies) queda en la carpeta privada del paquete y Windows lo borra al desinstalar, salvo los archivos que ya
  existían en `%LOCALAPPDATA%\PulsoWin` (por ejemplo, de la versión de GitHub); `PRIVACY.md` lo explica.
- **La versión de la Store no borra cookies.** Con AppData virtualizada, los archivos de transacción de SQLite y el
  respaldo quedarían en la carpeta privada del paquete, invisibles para el navegador: un corte o un navegador que
  abre a mitad de la escritura podría dañar las cookies. Dentro del paquete la casilla se desactiva con un aviso;
  temporales y cachés se siguen limpiando. El MSI y el zip no cambian.

### Corregido
- **La casilla «seleccionar todo» de ACTUALIZAR no hacía nada**: no marcaba las filas ni seguía su estado (en
  LIMPIAR sí funcionaba). Ahora las dos tablas usan la misma plantilla de cabecera, que siempre encuentra su tabla.
- Las barras de avance son redondeadas, con degradado y un destello cuando no hay porcentaje.
- **ACTUALIZAR: la barra total ya no se queda quieta** mientras se instala algo que no informa cifra (Windows
  Update, o winget después de descargar): se mueve sin porcentaje y vuelve a la cifra cuando la hay.
- **RED: si al volver a «por interfaz» esa vista no se puede abrir**, las métricas siguen con la vista por proceso
  y un aviso, en vez de detenerse.

## [0.4.1] — 2026-11-25

### Agregado
- **Cierre seguro en 2 fases para *Startup Boost* (`BrowserCloser`):** al analizar, Chrome/Edge ocultos sin ventana ya no bloquean las reglas de caché ni cookies; tras confirmar la limpieza se cierran ordenadamente los procesos en segundo plano dentro de la sesión actual (`ProcessProbe.CurrentSessionId`) sin tocar ventanas visibles.
- **Auto-ajuste de ventana principal (`WindowSizing`):** adapta dimensiones iniciales, mínimos seguros y centrado según el área útil del monitor y escala DPI (`SystemParameters.WorkArea`).
- **Scripts de construcción e inspección MSI (`tools/build-msi.ps1`, `tools/inspect-msi.ps1`):** validan runtime mínimo, inventario de archivos, ausencia de `.pdb`, servicios y claves `Run` sin necesidad de instalar; `Package.wxs` habilita `AllowSameVersionUpgrades`.
- **Documentación de seguridad y galería UI:** [SECURITY.md](SECURITY.md) bilingüe y 3 capturas sintéticas de interfaz en `docs/screenshots/`.
- **Compilación en GitHub Actions** (`.github/workflows/release.yml`): cada push compila sin advertencias, corre las pruebas y genera el zip y el MSI. Con una etiqueta `vX.Y.Z` deja además un borrador de release, que se publica a mano.
- **Paquete MSIX para la Microsoft Store** (`packaging/msix`): sin firmar, porque la Store lo firma al publicarlo.
  El workflow lo sube como artefacto aparte (`PulsoWin-X.Y.Z-store`). Pasos y justificación de capacidades en
  `docs/microsoft-store.md`.

### Cambiado
- **PulsoWin ya no pide administrador al abrir** (requisito 9.2 de la certificación de apps de escritorio de Windows).
  La red abre por interfaz, y el botón «🔐 Ver por proceso» de la pestaña RED lanza un auxiliar elevado
  (`--net-helper`) que solo mide la red con ETW y envía números (PID y bytes) por una tubería privada. Si se rechaza
  el aviso, sigue la vista por interfaz. `--sin-admin` y `--elevado` ya no hacen falta.
- **DPI por monitor** (`PerMonitorV2`) declarado en el manifiesto (requisito 1.3).
- **Windows Update devuelve su resultado por una tubería privada** verificada por PID, no por un archivo en
  `%LOCALAPPDATA%`. Si el aviso se aprobaba con otra cuenta de administrador, el archivo quedaba en su perfil y la app
  informaba un error aunque la actualización se hubiera instalado.
- **Red por proceso más robusta:** el cambio solo cuenta como exitoso cuando el auxiliar envía su primera foto (ETW
  abierto); la última foto se cuenta antes de volver a la vista por interfaz; el total de la sesión se acumula y no
  baja si una fila deja de llegar; cada fila guarda el nombre de su proceso desde el primer byte; los procesos
  cerrados se conservan hasta 256 y luego se descartan los más antiguos.
- Pruebas: **185** (`185/185`, desde 136 en la `0.4.0`). Incluyen `BrowserCloserTests`, `WindowSizingTests`, la tubería real con un auxiliar simulado, las dos puntas autenticadas, la caída del auxiliar, el cierre durante el arranque y la validez de los manifiestos (app y paquete de la Store).
- **Sin firma de código:** SignPath Foundation no aprobó la solicitud (pide más visibilidad pública del proyecto).
  El README ya no la anuncia en trámite y explica cómo verificar las descargas con sus `.sha256`.

### Seguridad
- **Parche `CVE-2026-111497` (Brotli):** el runtime `.NET` autocontenido queda fijado en **`10.0.15`** (`PulsoWin.App.csproj`, mínimo exigido `10.0.14` en `build-msi.ps1` y CI).
- **Hardening de CI:** auditoría `dotnet list package --vulnerable --include-transitive`, verificación automática de `0 .pdb` / cero rutas locales en binarios `Release` e inspección estática del `.msi`.

## [0.4.0] — 2026-11-21

### Agregado
- **Firma de co-diseño** «Co-designed with AI coding assistants (Claude & Gemini)»:
  - **oculta:** `AssemblyMetadata` «CoDesign» incrustado en `PulsoWin.exe`, `PulsoWin.Core.dll` y `PulsoWin.Presentation.dll`; el huevo de pascua la lee de ahí;
  - **visible:** encabezado en cada archivo `.cs` de `src/`, [AUTHORS.md](AUTHORS.md) y créditos del README.
- README: secciones «Code signing policy» y «Privacidad».
- **Idiomas: español e inglés.** Todos los textos de la app (vistas, mensajes, sensores, reglas de limpieza y errores
  visibles) salen de `Texts.resx` / `Texts.en.resx` en `PulsoWin.Core/Localization`. Arranca en el idioma de Windows
  (español o, si no, inglés) y el botón «🌐 EN / ES» lo cambia y reinicia la app conservando el modo administrador.
  Pruebas que exigen las mismas claves y marcadores en cada idioma.

### Cambiado
- **Huevo de pascua:** ahora solo existe cuando la app se usó **más de 20 veces**. En el uso 21 aparece solo, una vez,
  con «Gracias por el uso de la APP, espero sea de aporte y ayuda. =)»; desde ahí el código Konami lo vuelve a abrir.
  El conteo es un número local en `%LOCALAPPDATA%\PulsoWin\usos.txt` (no sale del equipo).

## [0.3.0] — 2026-11-21

> 🔐 **Para ver la red por proceso, PulsoWin debe ejecutarse como Administrador.** Desde esta versión la app
> lo pide al abrir; si se rechaza, abre igual en modo estándar (red por interfaz). `--sin-admin` se salta el aviso.

### Agregado
- **Pestaña RED:** «Aquí te muestro tu tráfico de red actual (los primeros 10)». Top 10 en vivo con PID, proceso,
  descarga, subida y total de la sesión. Con administrador: ETW por proceso (`Microsoft.Diagnostics.Tracing.TraceEvent`,
  MIT; sesión propia con `StopOnDispose`). Sin administrador: tráfico por interfaz y aviso.
- **Motor único `SystemMetricsService`:** CPU (`GetSystemTimes`), RAM (`GlobalMemoryStatusEx`), GPU (NVML o contadores
  de Windows) y red en una sola foto inmutable **cada 1 s**. HUD, pestaña RED y Modo Gadget leen del mismo motor.
- **Modo Gadget:** ventana flotante sin bordes, translúcida, arrastrable, siempre visible e ícono en la bandeja, con
  **5 diales** de aguja suavizada: Red (escala automática), CPU, RAM, GPU y Temp GPU. Ocupa un 10 % menos de pantalla.
- **Pedido de administrador al abrir** (relanzamiento elevado; si se rechaza, sigue en modo estándar).
- Huevo de pascua: el código Konami muestra la firma de autoría. Selección múltiple en las tablas (Ctrl/Shift + clic,
  barra espaciadora, clic derecho). Ícono propio de la app.
- Pruebas: 119 (de 76 en la 0.2.0).

### Cambiado
- START se desvanece en las pestañas donde no hace nada (Actualizar y Red).
- El top de GPU por programa y el uso total de GPU comparten la misma lectura de contadores (`GpuEngineCounters`).

### Seguridad
- Sin drivers de kernel ni temperatura de CPU: el monitoreo no choca con antitrampas (probado junto a Vanguard).
- La sesión ETW se cierra al salir (verificado: 1 sesión mientras mide, 0 al cerrar).

## [0.2.0] — 2026-11-21

Ver la [release v0.2.0](https://github.com/Leonthelee/PulsoWin/releases/tag/v0.2.0).

### Agregado
- Diseño «Neón retro» para jugadores: tema oscuro con acentos magenta y cian, tipografía Bahnschrift,
  tablas, pestañas, botones y barras de desplazamiento propias, y barra de título oscura.
- Cabecera animada con un mando retro original apuntando a un notebook: «PULSA START» en reposo,
  y rayo y barras de progreso animados mientras se analiza, limpia o actualiza.
  Respeta la opción de Windows «Mostrar animaciones».
- HUD en la cabecera (CPU, RAM, temperatura de GPU y espacio liberable) y botón START que lleva a Limpiar y analiza.
- Proyecto `PulsoWin.Presentation` (MVVM con CommunityToolkit.Mvvm): ViewModels testeables, sin WPF.
- 6 pruebas de ViewModels; entre ellas, que cancelar la confirmación no borra nada (61 pruebas en total).
- **Top de consumo** bajo cada marcador del HUD: los 3 programas que más usan CPU, RAM y GPU
  (agrupando sus procesos, como el Administrador de tareas, sin administrador), y las 3 categorías que más liberan.
- **Actualizar sin salir de PulsoWin:** «Buscar» revisa winget y Windows Update en segundo plano y muestra todo
  lo pendiente en una sola lista; «Proceder» instala lo marcado. Las de Windows se instalan con un proceso
  auxiliar que pide **un** permiso de administrador (UAC), acepta solo identificadores válidos (GUID) y
  escribe su resultado únicamente en la carpeta de datos de PulsoWin. Se informa si hace falta reiniciar.
- 9 pruebas más (70 en total): lista única, instala solo los UpdateID marcados, rechazo del UAC, validación de
  identificadores y medición de consumo.
- Casilla «seleccionar todo» en la cabecera de las tablas de Limpiar y Actualizar (todo / nada / algunas).
- 6 pruebas más (76 en total): tamaño de Windows Update y casilla «seleccionar todo».

### Quitado
- El botón «Abrir Windows Update» (abría Configuración de Windows): ahora todo ocurre dentro de la app.
- El botón «Marcar todo»: lo reemplaza la casilla de la cabecera.

### Cambiado
- Front y back separados en tres capas: `Core` (lógica) ← `Presentation` (estado y comandos) ← `App` (vistas).
  `MainWindow.xaml.cs` pasó de 445 líneas a ~50.

### Corregido
- La app ya no se cierra ante un error inesperado: se registra en `%LOCALAPPDATA%\PulsoWin\logs\errores.log`,
  se muestra un aviso y la ventana sigue abierta.
- La pantalla ya no salta cada 2 segundos: tarjetas del HUD de alto fijo y sensores actualizados fila por fila.
- El tamaño de las actualizaciones de Windows ya no muestra el máximo teórico de Windows Update como real
  (una acumulativa figuraba con 90,5 GB): ahora dice «variable» o «hasta X».

## [0.1.0] — 2026-11-21

Primera versión pública (preliminar): limpiador, visor de hardware, pestaña Actualizar (winget + Windows Update),
licencia MIT. Ver la [release v0.1.0](https://github.com/Leonthelee/PulsoWin/releases/tag/v0.1.0).

---

## Cómo volver atrás (rollback)

**Como usuario:** descarga una versión anterior desde
[Releases](https://github.com/Leonthelee/PulsoWin/releases); cada una es un zip independiente.

**En el código:**

```powershell
git tag                              # versiones disponibles
git switch --detach v0.1.0           # mirar o compilar una versión anterior sin tocar nada
git switch main                      # volver
git revert <commit>                  # deshacer un cambio ya publicado creando un commit inverso (seguro)
```

Las ramas `feat/*` se fusionan en `main` solo cuando compilan sin advertencias y pasan todas las pruebas,
así `main` siempre queda en un estado al que se puede volver.
