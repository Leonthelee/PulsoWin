# Publicar PulsoWin en la Microsoft Store

En la Store, la firma la pone Microsoft: el paquete MSIX se sube **sin firmar** y la Store lo firma con su
certificado al publicarlo. Así Windows (y Smart App Control) confían en la app sin que el proyecto compre
un certificado.

> El MSI y el zip de GitHub siguen igual (sin firma). El MSIX solo sirve para la Store: fuera de ella
> Windows no instala un paquete sin firmar.

## 1. Cuenta y nombre (se hace una sola vez, en el navegador)

1. Crear la cuenta de desarrollador individual en <https://storedeveloper.microsoft.com>.
   Se verifica la identidad con un documento.
2. En Partner Center → **Aplicaciones y juegos** → **Nueva aplicación**, reservar el nombre **PulsoWin**.
3. En el producto → **Administración de productos** → **Identidad del producto**, copiar los tres valores:

   | Partner Center | Variable del repositorio |
   |---|---|
   | `Package/Identity/Name` | `STORE_NAME` |
   | `Package/Identity/Publisher` (empieza con `CN=`) | `STORE_PUBLISHER` |
   | `Package/Properties/PublisherDisplayName` | `STORE_PUBLISHER_DISPLAY` |

4. Guardarlos en GitHub → Settings → Secrets and variables → Actions → **Variables**. No son secretos:
   aparecen en el paquete publicado. Van las tres o ninguna: con una identidad a medias, el workflow falla
   con un aviso en vez de armar un paquete que la Store rechazaría.

## 2. Armar el paquete

En cada build, el workflow `Build y release` sube el artefacto `PulsoWin-<versión>-store` con el `.msix`.
Si las variables no están, el paquete usa una identidad de prueba: sirve para validarlo, pero no para subirlo.

En local:

```powershell
dotnet publish src\PulsoWin.App\PulsoWin.App.csproj -c Release -r win-x64 --self-contained true -o artifacts\msix-publish
.\packaging\msix\pack.ps1 -PublishDir artifacts\msix-publish -Version 0.4.0 -Out artifacts\msix `
  -Name "<STORE_NAME>" -Publisher "<STORE_PUBLISHER>" -PublisherDisplayName "<STORE_PUBLISHER_DISPLAY>"
```

## 3. Validar antes de subir

Desde una consola **como administrador** (el kit lo exige):

```powershell
& "C:\Program Files (x86)\Windows Kits\10\App Certification Kit\appcert.exe" test -appxpackagepath "<ruta>\PulsoWin-0.4.0-x64.msix" -reportoutputpath "$env:TEMP\pulsowin-wack.xml"
```

## 4. Envío

En el envío, en **Paquetes**, se sube el `.msix`. En **Opciones de envío**, el formulario pide justificar la
única capacidad restringida que queda (máximo 500 caracteres). Texto sugerido:

**runFullTrust**

> PulsoWin is a WPF desktop app (.NET, Win32, full trust) packaged as MSIX. It needs full trust to read system
> info through standard Windows APIs (WMI, performance counters, storage, NVIDIA NVML), to scan and delete the
> temp files and browser caches the user selects, and to query winget for app updates. It never asks for
> administrator rights and sends no telemetry.

## 5. Cómo mencionar la Store (recomendación)

PulsoWin está publicada en la Microsoft Store ([9P191S8158QX](https://apps.microsoft.com/detail/9P191S8158QX)).
Conviene mostrarlo en el repositorio porque da confianza, pero con estas reglas:

- **No escribir «certificada por Microsoft».** La certificación de la Store solo comprueba que la app cumple sus
  políticas técnicas y de contenido. No significa que Microsoft la respalde, y sus reglas de marca prohíben dar a
  entender ese respaldo.
- **Usar «Disponible en Microsoft Store»** con la insignia oficial (*Get it from Microsoft*) enlazada a la ficha.
  Es lo que Microsoft permite y lo que usan los demás proyectos. La imagen en español es
  `https://get.microsoft.com/images/es%20dark.svg`.
- **Aclarar qué versión es.** La versión de la Store no incluye lo que pide administrador («Ver por proceso» en RED
  ni instalar parches de Windows) y tampoco borra cookies; el MSI y el zip de GitHub sí. Basta una línea para que nadie se confunda.

El README ya lo aplica: insignia arriba y sección «Instalar» con la comparación.

## Sin unvirtualizedResources

La certificación rechazó `unvirtualizedResources` (informe del 30-11-2026, política 10.6.3). El paquete ya no
la declara ni desactiva `FileSystemWriteVirtualization`, y el limpiador funciona igual:

- Desde Windows 10 1903, una app empaquetada **modifica y borra en su lugar** los archivos que ya existen en
  AppData ([documentación de MSIX](https://learn.microsoft.com/en-us/windows/msix/desktop/desktop-to-uwp-behind-the-scenes)).
  Temporales y cachés son archivos existentes que se borran enteros: se liberan de verdad. El manifiesto exige
  1903 como mínimo y una prueba lo verifica.
- Lo que la app **crea** (`%LOCALAPPDATA%\PulsoWin`: idioma y bitácoras) va a la carpeta privada del paquete, que
  Windows borra al desinstalar. Si esa carpeta ya existía (versión de GitHub), sus archivos se siguen usando en su
  lugar y quedan después de desinstalar.
- **Cookies: no se borran en la Store.** Borrarlas no elimina un archivo: modifica la base SQLite del navegador, y
  los archivos de transacción de SQLite (`-journal`, `-wal`, `-shm`) y el respaldo quedarían en la carpeta privada,
  invisibles para el navegador. Si el navegador abriera la base a mitad de la escritura, o el proceso se cortara y
  luego se desinstalara la app, las cookies podrían quedar dañadas. Por eso, dentro del paquete
  (`AppPackage.IsPackaged`), la casilla de cookies se desactiva y se explica el motivo. Una prueba de ViewModel
  verifica que ni se planifican ni se borran aunque la casilla se fuerce. El MSI y el zip no cambian.

## Sin allowElevation

El paquete de la Store **no declara** `allowElevation` (en el primer envío seguía en revisión; se retiró para
no depender de esa aprobación) y nunca pide administrador:

- `AppPackage.IsPackaged` detecta la identidad del paquete (`GetCurrentPackageFullName`).
- En la pestaña RED no aparece «🔐 Ver por proceso»: la red se ve por interfaz.
- En Actualizar no se listan parches de Windows; el resumen remite a Configuración › Windows Update.
  Los programas (winget) se siguen actualizando.
- Los modos auxiliares `--wu-install` y `--net-helper` salen con código 1 dentro del paquete.

El MSI y el zip de GitHub no cambian: ahí ambas funciones siguen disponibles con su aviso UAC.

Al reenviar con un paquete que solo declara `runFullTrust`, Partner Center deja de pedir justificación para
`allowElevation` y `unvirtualizedResources`.
