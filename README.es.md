<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="Branding/logo/dark.svg">
    <img src="Branding/logo/light.svg" alt="Logotipo de Prismstrap" width="120">
  </picture>
</p>

<h1 align="center">Prismstrap</h1>

<p align="center"><a href="README.md">English</a> · <a href="README.es.md">Español</a></p>

> *Prismstrap es un proyecto comunitario independiente y no está afiliado, respaldado ni patrocinado por Roblox Corporation.*
>
> Prismstrap is an independent community project and is not affiliated with, endorsed by, or sponsored by Roblox Corporation.

[![License][shield-license]][repo-license]
[![Build][shield-workflow]][repo-actions]
[![Policy check][shield-policy]][repo-policy-actions]

Prismstrap es un lanzador de Roblox para Windows hecho por la comunidad. Descarga Roblox de los servidores de Roblox,
deja los archivos intactos, aplica las opciones que el propio Roblox ofrece e inicia el cliente oficial.

**Estado: versión preliminar (0.1.0).** Se basa en un lanzador de código abierto ya existente (ver [Créditos](#créditos)) y
se revisa función por función según su [política](POLICY.md). Lo que la política prohíbe se elimina, no se esconde.

## En qué se diferencia

Gran parte de la base (seguimiento de actividad, presencia de Discord, historial de partidas, temas) viene del proyecto del
que se bifurcó. Lo que Prismstrap añade trata de **seguridad, diagnóstico y compartir**:

- **Una lista cerrada para todo lo que toca el juego.** Los ajustes del motor se limitan a la lista oficial de FastFlags
  de Roblox, y los mods a cursores, sonidos, fuentes y cielos. Nada más se aplica nunca, y una comprobación de CI falla
  si el código lo intenta.
- **Una página de diagnóstico para cuando algo no funciona.** Una página revisa Windows, el espacio en disco, WebView2, la gráfica y tu
  conexión con Roblox, y copia un informe del que ya se quitaron tu nombre, correo, direcciones IP y cookies.
- **Ves cada conexión.** *Red y privacidad* lista cada servidor con el que habla Prismstrap y para qué. La lista está en
  el código, y la compilación falla si se añade una conexión sin listarla.
- **Perfiles que siguen al juego.** Guarda conjuntos de ajustes del motor ("Calidad", "Rendimiento", "Portátil") y asocia
  uno a un juego: se aplica al lanzar ese juego.
- **Paquetes de personalización.** Importa un `.zip` de cursores, sonidos, fuentes o cielos, mira qué contiene y quítalo de
  nuevo con un clic. Los archivos que hayas cambiado tú nunca se sobrescriben ni se borran.
- **Enlaces de invitación que funcionan en un navegador.** Desde el icono de la bandeja puedes copiar un enlace a tu
  servidor que se abre en cualquier navegador y luego ofrece abrirlo en Roblox. La página no tiene código de red y nunca
  abre nada por sí sola.
- **Accesibilidad.** Movimiento reducido, tamaño de la interfaz (del 100 al 150 %) y soporte de alto contraste.
- **Descargas comprobables.** Cada actualización se verifica con su SHA-256, y cada versión lleva una atestación firmada de
  procedencia de la compilación (ver [Instalar](#instalar)).

### Todo lo que trae la 0.1.0

- **Español por defecto**, con las demás traducciones del proyecto original (cámbialo en Ajustes > Apariencia).
- **Ajustes del motor limitados a la lista de Roblox.** El editor rechaza cualquier otro, y los que aparezcan en un archivo
  importado o antiguo se eliminan (se guarda una copia). Ajustes rápidos: MSAA, calidad de texturas, escalado de pantalla
  y API gráfica preferida.
- **Perfiles** (Ajustes > Perfiles): guardar, aplicar, borrar, exportar e importar; asigna números de juego para que un
  perfil se aplique al lanzar ese juego. Las importaciones solo conservan ajustes permitidos y nunca traen asignaciones.
- **Diagnóstico** (Ajustes > Diagnóstico): comprobaciones sin conexión al abrir, prueba de conexión opcional, informe sanitizado que
  se puede copiar y "reinstalar Roblox" con un clic.
- **Red y privacidad** (Ajustes > Red y privacidad).
- **Paquetes de personalización** (Ajustes > Modificadores).
- **Enlaces de invitación web** (menú de la bandeja mientras estás en un juego público).
- **Accesibilidad** (Ajustes > Apariencia).
- **Resumen de la sesión** (Ajustes > Integraciones, desactivado por defecto): una nota local con cuánto jugaste al salir.
- **Limpiar caché y registros**: elimina solo la caché de descargas, los registros antiguos y los temporales de
  Prismstrap, tras mostrar qué se va a borrar.
- **Actualizaciones comprobables**: "Buscar actualizaciones" en Ajustes; las versiones preliminares cuentan mientras la
  versión sea 0.x.
- **Importar ajustes** de Bloxstrap, Corestrap o Fishstrap: una lista cerrada de opciones seguras y FastFlags permitidos.
  No se cambia nada en sus carpetas.
- **Tema de la pantalla de carga independiente**, aparte del tema del menú.

### Limitaciones conocidas de la 0.1.0

- Se ha probado poco en equipos Windows reales: compila, pasa sus pruebas unitarias y sus comprobaciones de interfaz, pero es
  probable que tenga fallos. Cuéntalos en [Issues](https://github.com/Arkot-t/prismstrap/issues).
- El movimiento reducido quita las transiciones entre páginas; las pequeñas animaciones propias de los controles aún no se
  cubren. El alto contraste no se ha verificado visualmente en hardware real. El tamaño de la interfaz se aplica a las
  ventanas que se abran después.
- Las versiones no están firmadas digitalmente (ver Instalar). El manifiesto de winget se genera pero no se publica, y es
  experimental.
- Se quitaron los ajustes rápidos de cursores antiguos, sonidos antiguos y fuente de emojis porque incluían o descargaban
  archivos de otras personas. Puedes seguir usando tus propios cursores, sonidos y fuentes con los paquetes o la carpeta
  de mods.

## Qué hace y qué no hace

Prismstrap existe para hacer Roblox más cómodo: apariencia, comodidad y opciones de rendimiento que Roblox permite.

- Nunca interactúa con el anti-trampas de Roblox, y nunca lee ni escribe la memoria del proceso de Roblox.
- Nunca parchea, reemplaza ni engancha binarios de Roblox, y nunca toca la cookie de sesión.
- No da ventaja en el juego, y no tiene multiinstancia, macros, recorte de RAM ni manipulación de ventanas.
- No tiene telemetría. En el código no existe ningún punto de análisis.
- Los mods se limitan a una lista cerrada: cursores, sonidos, fuentes, cielos y FastFlags permitidos. Nunca se aplican
  ejecutables, bibliotecas, scripts, mallas ni archivos de lugar.
- Todo lo que Roblox no admite oficialmente está desactivado por defecto, se explica al activarlo y se revierte con un clic.

Las reglas completas, cómo las hace cumplir una comprobación de CI y la lista de funciones que tienen otros lanzadores y
que decidimos no añadir (con el motivo) están en [POLICY.md](POLICY.md). Roblox no admite oficialmente los lanzadores de
terceros y puede cambiar su postura en cualquier momento; usa Prismstrap bajo tu responsabilidad.

## Instalar

1. Descarga el último `Prismstrap-vX.Y.Z.exe` de la [página de versiones][repo-releases] de este repositorio. Es el único
   lugar oficial de descarga.
2. Necesitas el [.NET 6 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/6.0) (x64). Windows te ofrecerá
   instalarlo si falta.
3. Ejecútalo, elige tus opciones e instala. Prismstrap se añade a tu menú Inicio.

Las versiones **no están firmadas digitalmente**, así que Windows SmartScreen probablemente avisará la primera vez ("Más
información" → "Ejecutar de todos modos"). Para comprobar que un archivo es el que compiló este repositorio:

- Compara su SHA-256 con el de las notas de la versión (o el archivo `.sha256` que va a su lado):
  `Get-FileHash .\Prismstrap-vX.Y.Z.exe -Algorithm SHA256` en PowerShell.
- Si tienes la [CLI de GitHub](https://cli.github.com/): `gh attestation verify Prismstrap-vX.Y.Z.exe --repo Arkot-t/prismstrap`
  comprueba la atestación firmada de procedencia, que dice qué flujo de trabajo y qué commit produjeron ese archivo exacto.
  No dice que el programa sea seguro; para eso lee el código y la política.

## Un recorrido rápido

| Dónde | Qué |
|---|---|
| Ajustes > Configuración del cliente | Ajustes del motor permitidos y ajustes rápidos. |
| Ajustes > Perfiles | Conjuntos con nombre de esos ajustes; asigna uno a un juego. |
| Ajustes > Modificadores (mods) | Abrir la carpeta de mods, importar o quitar paquetes de personalización, elegir una fuente propia. |
| Ajustes > Integraciones | Seguimiento de actividad, Discord, ubicación del servidor (desactivada por defecto), resumen de la sesión (desactivado por defecto). |
| Ajustes > Apariencia | Tema, idioma, movimiento reducido, tamaño de la interfaz. |
| Ajustes > Red y privacidad | Cada servidor con el que se conecta Prismstrap y para qué. |
| Ajustes > Diagnóstico | Comprobaciones, prueba de conexión, informe que se puede copiar. |
| Icono de la bandeja, en un juego público | Copiar un enlace de invitación web, detalles del servidor, cerrar Roblox. |

## Compilar desde el código fuente

```
git clone --recurse-submodules https://github.com/Arkot-t/prismstrap.git
cd prismstrap
dotnet build Prismstrap.sln
dotnet test Prismstrap.Tests/Prismstrap.Tests.csproj
```

El proyecto apunta a `net6.0-windows` y usa [WPF UI](https://github.com/lepoco/wpfui) como submódulo de Git. `global.json`
fija el SDK de .NET 6. Las pruebas unitarias compilan solo las partes sin dependencia de WPF, así que también corren en Linux.

Comprobaciones que se ejecutan en CI y se pueden ejecutar en local:

```
python3 -I Scripts/Policy/check_policy.py            # APIs prohibidas, nombres de marcas, listas de FastFlags y de red
python3 -I Scripts/Policy/check_policy.py --self-test # demuestra que la guardia detecta infracciones
python3 -I Scripts/Checks/check_xaml.py              # todo icono y texto que nombra una ventana existe
node Scripts/Checks/join.test.js                     # la página de invitaciones
python3 -I Scripts/Packaging/test_make_winget.py     # el generador del manifiesto de winget
```

## Contribuir

Abre un issue antes de un cambio grande. Los cambios de interfaz, sitio y logotipo siguen [DESIGN.md](DESIGN.md). Los pull
requests deben pasar el flujo **Policy check**; los cambios en `POLICY.md` y `Scripts/Policy/` necesitan la revisión del
propietario del código. Para proponer una función que necesite una excepción, sigue la sección 7 de la política.

## Créditos

Prismstrap es una bifurcación de [selvoxel/corestrap](https://github.com/selvoxel/corestrap), la continuación de un lanzador
de Roblox de código abierto creado por **pizzaboxer** y sus colaboradores. Su trabajo se usa bajo la licencia MIT, y el aviso
de copyright original se conserva en [LICENSE](LICENSE). Las traducciones de `Prismstrap/Resources` las escribieron los
traductores de la comunidad de ese proyecto, que aparecen en la página *Acerca de → Traductores* de la aplicación.

Las convenciones de interfaz y sitio de [DESIGN.md](DESIGN.md) se apoyan en la guía de diseño pública de
[emilkowalski/skills](https://github.com/emilkowalski/skills) (MIT, © 2026 Emil Kowalski).

Bibliotecas: WPF UI, Markdig, AvalonEdit, SharpZipLib, DiscordRPC, ShellLink, XamlAnimatedGif y otras; consulta la página
*Acerca de → Licencias* de la aplicación.

## Licencia

MIT. Copyright (c) 2022 pizzaboxer; (c) 2026 Arkot-t. Roblox y sus logotipos son marcas de Roblox Corporation; el nombre
se usa aquí solo para describir la compatibilidad.

[shield-license]: https://img.shields.io/github/license/Arkot-t/prismstrap
[shield-workflow]: https://img.shields.io/github/actions/workflow/status/Arkot-t/prismstrap/ci-release.yml?branch=main&label=build
[shield-policy]: https://img.shields.io/github/actions/workflow/status/Arkot-t/prismstrap/policy-check.yml?branch=main&label=policy

[repo-license]: https://github.com/Arkot-t/prismstrap/blob/main/LICENSE
[repo-actions]: https://github.com/Arkot-t/prismstrap/actions/workflows/ci-release.yml
[repo-policy-actions]: https://github.com/Arkot-t/prismstrap/actions/workflows/policy-check.yml
[repo-releases]: https://github.com/Arkot-t/prismstrap/releases
