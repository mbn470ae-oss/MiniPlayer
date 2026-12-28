# MiniPlayer

A small music island for Windows 10/11 (64-bit) that sits at the top of the screen.

- Works with apps that report to Windows media controls (Spotify, browsers, Telegram Desktop and more), with an app switcher
- Per-app volume, colors taken from the album cover, several glow and moving gradient styles
- Offline voice control in English and Persian: wake word, hold key, toggle key or always listening
- Keyboard and mouse bindings, editable voice words, English and Persian settings

## Download
Get `MiniPlayer.exe` from the **Releases** page. It runs as administrator and can start with Windows.

## Build
Install the .NET 10 SDK (`winget install Microsoft.DotNet.SDK.10`), then run `build.bat`. The result is `dist\MiniPlayer.exe`.

## Voice commands
| English | Persian |
|---|---|
| next / back | بعدی / قبلی |
| play / pause | پخش / استپ |
| volume up / down / 50 (say the number) | صدا زیاد / صدا کم / صدا پنجاه |
| mute / unmute | بی صدا / وصل صدا |

With the default wake word mode, say "hey player" or «هی ضبط» first.

## فارسی
پلیر کوچک ویندوز با فرمان صوتی فارسی و انگلیسی. فایل `MiniPlayer.exe` را از بخش **Releases** دانلود کنید.

## Third-party
[Vosk](https://alphacephei.com/vosk/) and its models (Apache 2.0), [NAudio](https://github.com/naudio/NAudio) (MIT), [Vazirmatn](https://github.com/rastikerdar/vazirmatn) font (OFL).
