# Third-Party Notices & Open-Source Licenses

**ScrcpyDeck** is an independent Windows desktop application licensed under the **Apache License 2.0** (see [`LICENSE`](LICENSE)). ScrcpyDeck is not affiliated with, sponsored by, or endorsed by Genymobile.

ScrcpyDeck uses custom application icons created specifically for this project (`ScrcpyDeck/Assets/app.svg` and `ScrcpyDeck/Assets/app.ico`).

---

## Bundled Runtime Components

The bundled runtime archive (`ScrcpyDeck/Assets/scrcpy-runtime.pak`, compressed with Solid Brotli), extracted at runtime to `%LOCALAPPDATA%\ScrcpyDeck\runtime\v5.1\`, redistributes unmodified prebuilt binaries and supporting libraries from the following open-source projects:

| Component | Version | Bundled Files | License |
| --- | --- | --- | --- |
| **scrcpy** | `5.1` | `scrcpy.exe`, `scrcpy-server`, `scrcpy.png`, `disconnected.png`, `LICENSE.txt` | Apache License 2.0 |
| **Android SDK Platform-Tools** | `37.0.4` | `adb.exe`, `AdbWinApi.dll`, `AdbWinUsbApi.dll` | Apache License 2.0 |
| **SDL3** | `3.4.22` | `SDL3.dll` | zlib License |
| **FFmpeg** | `9.1` | `avcodec-63.dll`, `avformat-63.dll`, `avutil-61.dll`, `swresample-7.dll` | GNU LGPL v2.1 or later |
| **dav1d** | `1.5.5` | Statically linked inside `avcodec-63.dll` | BSD 2-Clause License |
| **zlib** | — | Statically linked inside `avcodec-63.dll` (PNG decoder) | zlib License |
| **libusb** | `1.0.30` | `libusb-1.0.dll` | GNU LGPL v2.1 or later |

---

## Component Details & Corresponding Source Code

### 1. scrcpy (`5.1`)
- **Files:** `scrcpy.exe`, `scrcpy-server`, `scrcpy.png`, `disconnected.png`, `LICENSE.txt`
- **Copyright:** Copyright (C) 2018 Genymobile; Copyright (C) 2018-2026 Romain Vimont
- **Project:** <https://github.com/Genymobile/scrcpy>
- **License:** Apache License 2.0 — full text in [`LICENSES/Apache-2.0.txt`](LICENSES/Apache-2.0.txt)

### 2. Android SDK Platform-Tools (`37.0.4`)
- **Files:** `adb.exe`, `AdbWinApi.dll`, `AdbWinUsbApi.dll`
- **Copyright:** Android Open Source Project (Google LLC and Contributors)
- **Project:** <https://developer.android.com/tools/releases/platform-tools>
- **Upstream Archive:** <https://dl.google.com/android/repository/platform-tools_r37.0.4-win.zip>
- **Archive SHA-256:** `03970b47fa3fa4115287c1ed1a47226bbee4d7af467abf42b31ddcdbac02722a`
- **License:** Apache License 2.0 — full text in [`LICENSES/Apache-2.0.txt`](LICENSES/Apache-2.0.txt)

### 3. SDL3 (`3.4.22`)
- **Files:** `SDL3.dll`
- **Copyright:** Copyright (C) 1997-2026 Sam Lantinga `<slouken@libsdl.org>`
- **Project:** <https://github.com/libsdl-org/SDL>
- **Upstream Source:** <https://github.com/libsdl-org/SDL/archive/refs/tags/release-3.4.22.tar.gz>
- **Source SHA-256:** `57f2e10625fcc9190e3393d1c28dc9162e86c72414c50fff679d3e3c3519c349`
- **License:** zlib License — full text in [`LICENSES/zlib.txt`](LICENSES/zlib.txt)

### 4. FFmpeg (`9.1`)
- **Files:** `avcodec-63.dll` (`63.24.100`), `avformat-63.dll` (`63.16.100`), `avutil-61.dll` (`61.19.100`), `swresample-7.dll`
- **Copyright:** FFmpeg developers (<https://ffmpeg.org/>)
- **Upstream Source (unmodified):** <https://ffmpeg.org/releases/ffmpeg-9.1.tar.xz>
- **Source SHA-256:** `1a4d394ae63d190a526cd052eb4415c156b5c5e2df37efab41a7de0b8fde2433`
- **Build Configuration:** Built as LGPL-only shared Windows DLLs using the upstream `scrcpy` v5.1 build script (`app/deps/ffmpeg.sh`) without `--enable-gpl` and without `--enable-nonfree` (`--disable-everything --enable-shared --disable-static --enable-swresample --enable-libdav1d --enable-d3d11va --enable-zlib`, plus selected decoders/muxers for H.264, HEVC, AV1, VP8, VP9, PCM, Opus, AAC, FLAC, PNG, Matroska, MP4, and WAV).
- **License:** GNU Lesser General Public License (LGPL) version 2.1 or later — full text in [`LICENSES/LGPL-2.1.txt`](LICENSES/LGPL-2.1.txt)

### 5. dav1d (`1.5.5`)
- **Integration:** Statically linked inside `avcodec-63.dll`
- **Copyright:** Copyright (C) 2018-2025, VideoLAN and dav1d authors
- **Project:** <https://code.videolan.org/videolan/dav1d>
- **Upstream Source (unmodified):** <https://downloads.videolan.org/pub/videolan/dav1d/1.5.5/dav1d-1.5.5.tar.xz>
- **Source SHA-256:** `ca96b1d0ba3f01f55de7231d775892b64994ba061aaeeaaa4f662a390b3abf9e`
- **License:** BSD 2-Clause License — full text in [`LICENSES/BSD-2-Clause.txt`](LICENSES/BSD-2-Clause.txt)

### 6. zlib
- **Integration:** Statically linked inside `avcodec-63.dll` (used by FFmpeg's PNG decoder)
- **Copyright:** Copyright (C) 1995-2026 Jean-loup Gailly and Mark Adler
- **Project:** <https://zlib.net/>
- **License:** zlib License — same terms as [`LICENSES/zlib.txt`](LICENSES/zlib.txt)

### 7. libusb (`1.0.30`)
- **Files:** `libusb-1.0.dll`
- **Copyright:** libusb developers (<https://libusb.info/>)
- **Upstream Source (unmodified):** <https://github.com/libusb/libusb/archive/refs/tags/v1.0.30.tar.gz>
- **Source SHA-256:** `2ae28adb0bb9558c86135c4e1c11b320b0805461e207a64a6e520a114094bf07`
- **Build Configuration:** Built as an unmodified LGPL shared Windows DLL (`--enable-shared --disable-static`) using the upstream `scrcpy` v5.1 build script (`app/deps/libusb.sh`).
- **License:** GNU Lesser General Public License (LGPL) version 2.1 or later — full text in [`LICENSES/LGPL-2.1.txt`](LICENSES/LGPL-2.1.txt)

---

## LGPL v2.1 Compliance & Library Replacement

In accordance with the GNU Lesser General Public License version 2.1 (Sections 4 and 6):

1. **Dynamic Linking:** Neither `ScrcpyDeck.exe` nor `scrcpy.exe` statically links to FFmpeg or libusb. Both libraries are dynamically loaded at runtime as standard Windows shared DLLs (`avcodec-63.dll`, `avformat-63.dll`, `avutil-61.dll`, `swresample-7.dll`, and `libusb-1.0.dll`).
2. **User Library Replacement:** You may replace any of these LGPL DLLs with your own ABI-compatible builds in either of two ways:
   - Replace the DLL files directly in `%LOCALAPPDATA%\ScrcpyDeck\runtime\v5.1\`. Once initialized, ScrcpyDeck preserves existing files in that runtime folder.
   - Or configure your own custom `scrcpy.exe` and `adb.exe` folder (containing your custom-built DLLs) in **Preferences → Advanced**.
3. **Corresponding Source:** The bundled FFmpeg (`9.1`) and libusb (`1.0.30`) binaries are unmodified upstream builds. Their exact corresponding source archives and SHA-256 checksums are listed above, and the build scripts used by upstream `scrcpy v5.1` are published at <https://github.com/Genymobile/scrcpy/tree/v5.1/app/deps>.

---

## Full License Texts

Full verbatim copies of all applicable licenses are included in the [`LICENSES/`](LICENSES/) directory, packaged with every binary release, extracted alongside the runtime, and viewable inside the application via **Help → About ScrcpyDeck → Licenses & Notices…**:

- [`LICENSES/Apache-2.0.txt`](LICENSES/Apache-2.0.txt) — Apache License, Version 2.0 (ScrcpyDeck, scrcpy, Android SDK Platform-Tools)
- [`LICENSES/LGPL-2.1.txt`](LICENSES/LGPL-2.1.txt) — GNU Lesser General Public License, Version 2.1 (FFmpeg, libusb)
- [`LICENSES/zlib.txt`](LICENSES/zlib.txt) — zlib License (SDL3, zlib)
- [`LICENSES/BSD-2-Clause.txt`](LICENSES/BSD-2-Clause.txt) — BSD 2-Clause License (dav1d)
