---

🌐  [English](../README.md) | Español

---

<img width="630" height="738" alt="SAMBA-Util demo" src="../docs/media/samba-util.gif" />

---

# SAMBA‑Util

[![Release](https://img.shields.io/github/v/release/mijocecr/samba-util?label=release)](https://github.com/mijocecr/samba-util/releases/latest)
[![AUR](https://img.shields.io/aur/version/samba-util-bin?label=AUR)](https://aur.archlinux.org/packages/samba-util-bin)
[![CI](https://github.com/mijocecr/samba-util/actions/workflows/ci.yml/badge.svg)](https://github.com/mijocecr/samba-util/actions/workflows/ci.yml)
[![License](https://img.shields.io/github/license/mijocecr/samba-util)](../LICENSE.txt)

SAMBA‑Util es una aplicación gráfica diseñada para simplificar la gestión de
recursos compartidos, usuarios y archivos de configuración de Samba en sistemas
Linux. Ofrece una interfaz clara y accesible que permite a los administradores
configurar Samba sin editar manualmente `smb.conf` ni depender de herramientas
complejas de línea de comandos.

El objetivo del proyecto es ofrecer una utilidad fiable y fácil de usar que haga
la administración de Samba más intuitiva, organizada y segura tanto para usuarios
nuevos como experimentados.

---

## Manuales

- [User manual (English, PDF)](../docs/SAMBA-Util-Manual-EN.pdf)
- [Manual de uso (Español, PDF)](../docs/SAMBA-Util-Manual.pdf)

---

## Propósito

Samba se usa ampliamente para compartir archivos en red, pero su configuración
puede resultar difícil de gestionar con eficiencia mediante archivos de texto o
comandos de terminal. SAMBA‑Util presenta estas capacidades a través de una
interfaz moderna que pone el énfasis en la claridad, la coherencia y la
facilidad de uso, ayudando a evitar errores comunes y a agilizar el flujo de
trabajo.

---

## Funcionalidades principales

### Gestión de recursos compartidos
- Crear, editar y eliminar recursos compartidos de Samba
- Configurar rutas, permisos, máscaras y opciones de visibilidad
- Validar nombres y rutas antes de guardar
- Explorar y detectar carpetas SMB disponibles en la red
- Recargar la configuración de Samba de forma segura y sin interrumpir el servicio

### Gestión de usuarios
- Añadir y eliminar usuarios de Samba
- Sincronizar cuentas del sistema con Samba
- Gestionar contraseñas de forma segura
- Detectar credenciales inválidas u obsoletas

### Impresión
- Activar o desactivar la impresión de Samba respaldada por CUPS
- Añade `[printers]` y `[print$]` solo cuando faltan
- Marca los cambios gestionados para poder revertirlos sin tocar secciones
  personalizadas

### Integración con el sistema
- Leer y escribir `/etc/samba/smb.conf` de forma controlada y segura
- Ejecutar acciones administrativas mediante `sudo`
- Detectar contraseñas de administrador incorrectas sin afectar a la
  autenticación del sistema
- Mostrar el estado del servicio Samba y los registros relevantes

### Interfaz moderna
- Construida con Avalonia para una experiencia coherente entre plataformas
- Diseño limpio y organizado con secciones claras
- Compatibilidad con iconos SVG y PNG
- Diseñada para la legibilidad y la simplicidad

---

## Instalación

Para todas las distribuciones Linux hay un AppImage disponible, además de un
tarball autocontenido. Los paquetes precompilados se publican en la página de
GitHub del proyecto:

**https://github.com/mijocecr/samba-util/releases**

### AUR (Arch Linux / Manjaro / EndeavourOS)

SAMBA‑Util está disponible en el Arch User Repository.

Instalar con `yay`:

```bash
yay -S samba-util-bin
```

Instalar con `paru`:

```bash
paru -S samba-util-bin
```

Clonado manual de AUR:

```bash
git clone https://aur.archlinux.org/samba-util-bin.git
cd samba-util-bin
makepkg -si
```

---

## Ejecutar SAMBA‑Util

### Desde el código fuente:

```bash
git clone https://github.com/mijocecr/samba-util.git
cd samba-util
dotnet run
```

Cuando se inicia desde una terminal interactiva sin pantalla gráfica, SAMBA‑Util
abre su CLI numerada. La CLI ofrece las mismas áreas de gestión que la
aplicación gráfica: recursos compartidos y permisos del sistema de archivos,
usuarios de Samba, descubrimiento en red y recursos remotos, estado y acciones
del servicio, configuración (ruta de `smb.conf`, permisos predeterminados,
protocolo SMB mínimo para cliente y servidor, impresión CUPS) y UFW/firewalld,
registros, conexiones activas y versión de Samba. En cada solicitud de selección,
elige entre las opciones mostradas en pantalla; las operaciones de recursos y
usuarios usan listas numeradas en lugar de exigir que recuerdes o vuelvas a
escribir nombres existentes. Las acciones administrativas requieren
autenticación sudo al iniciar.

---

## Requisitos

- Distribución Linux con `systemd`
- `samba` -> `testparm`, `smbpasswd`, `pdbedit` y los servicios de Samba
- `smbclient` -> `smbclient` y `rpcclient`, usados para el descubrimiento en red
- `xdg-utils` -> `xdg-open`, usado para abrir archivos y recursos remotos
- `gvfs-backends` -> (Debian/Ubuntu) necesario para abrir recursos remotos
- `gvfs-fuse` -> (Debian/Ubuntu) necesario para abrir recursos remotos
- `cups` -> opcional, necesario para compartir impresoras mediante Samba
- Runtime de .NET 10.0 (o compilación autocontenida)
- Privilegios `sudo` para acciones administrativas
- Acceso a `/etc/samba/smb.conf`

  Para todas las distribuciones basadas en Arch ejecuta
  `sudo pacman -S --needed gvfs gvfs-smb kio-extras samba smbclient xdg-utils`
  si tienes problemas con las dependencias.

---

## Compilar un release

Los artefactos se generan con un único script:

```bash
scripts/build-release.sh
```

Escribe `dist/<version>/` con el binario autocontenido de archivo único, el
tarball `SAMBA-Util.tar.gz` usado por el paquete AUR, el archivo `SHA256SUMS` y,
si se define `APPIMAGETOOL`, el AppImage:

```bash
APPIMAGETOOL=/path/to/appimagetool-x86_64.AppImage \
APPIMAGETOOL_FLAGS=--appimage-extract-and-run \
scripts/build-release.sh
```

Después crea el tag `samba-util_v<version>` y sube los archivos de
`dist/<version>/` a un release de GitHub con el mismo tag.

---

## Registro de cambios

Consulta [CHANGELOG.md](../CHANGELOG.md) para ver los cambios de cada versión.

---

## Licencia

SAMBA‑Util se distribuye bajo la **Licencia MIT**, que permite el uso,
modificación y distribución libres.

---

Estado del proyecto
---

SAMBA‑Util es estable, seguro y adecuado para uso en producción en servidores
domésticos, homelabs y entornos de pequeñas oficinas. Se centra en la fiabilidad
y no modifica ningún ajuste de Samba fuera de las acciones explícitas del
usuario.

---

<img width="1312" height="816" alt="SAMBA-Util interface" src="../docs/media/samba-util-poster.png" />

---

Vídeo en YouTube
---
**https://youtu.be/tZ6jXj-cL4Q**
