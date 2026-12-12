# SnipText

Select an area of your screen and the text inside it lands in your clipboard. Press a hotkey, drag a rectangle, paste. No window, no notification.

*Türkçe açıklama aşağıda.*

## What it does

- Press your hotkey: the screen freezes and dims.
- Drag a rectangle over any text (a web page, an image, a video frame, an error dialog).
- Release the mouse: the overlay closes at once and the recognized text is in your clipboard.
- `Esc` or right click cancels. If no text is found, the clipboard is left untouched.

## Details

- **Offline.** Uses the OCR engine built into Windows (`Windows.Media.Ocr`). Nothing is sent anywhere.
- **Languages.** Reads with the OCR language of your Windows display language. If an English OCR engine is also installed, lines without accented letters (URLs, code, English text) are read with it.
- **Any hotkey.** Click the hotkey box, then press what you want: a key combination, a single key, or a mouse button (middle and side buttons alone; left and right click together with Ctrl, Alt or Shift).
- **Small.** One executable of about 40 KB. While waiting in the tray it holds about 4 MB of memory and uses no CPU (measured on the author's PC).
- **Tray icon.** Right click it for settings, start with Windows, and exit.
- The interface is in Turkish.

## Requirements

Windows 10 or 11 with .NET Framework 4.8 (both ship with it) and at least one OCR language installed (Settings > Time & language > Language & region).

## Build

No SDK and no downloads: the script uses the C# compiler that is part of Windows.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

This produces `SnipText.exe` next to the script. Settings are stored in `ayarlar.ini` beside the executable.

## Known limits

- Very small technical strings can be misread: `0x` may come out as `Ox`, and backslashes in file paths may be read as `X` or dropped. Larger text is read correctly.
- Multi-monitor selection is implemented but has only been tested on the primary monitor.

---

## Türkçe

Ekranda bir alan seç, içindeki yazı panoya kopyalansın. Kısayola bas, fareyle alanı seç, yapıştır. Pencere ya da bildirim çıkmaz.

### Nasıl kullanılır

1. `SnipText.exe` dosyasını aç.
2. Kısayol kutusuna tıkla, sonra kullanmak istediğin tuşa bas (klavye tuşu, tuş kombinasyonu ya da fare tuşu).
3. **Uygula**, sonra **Başlat**. Pencere kapanır, araç saatin yanındaki simge alanında bekler.
4. Kısayola bas, yazının olduğu alanı fareyle seç, bırak. Yazı panodadır; `Ctrl+V` ile yapıştır.

`Esc` ya da sağ tık seçimi iptal eder. Simgeye sağ tıklayınca Ayarlar, Windows açılışında başlat ve Kapat seçenekleri çıkar. Araç çalışırken exe'yi yeniden açarsan ayar penceresi gelir.

### Özellikler

- İnternet gerekmez; Windows'un kendi yazı tanıma motorunu kullanır.
- Türkçe karakterleri (ç, ğ, ı, İ, ö, ş, ü) tanır.
- Yaklaşık 40 KB'lık tek dosya; boşta yaklaşık 4 MB bellek kullanır.
- Derlemek için hiçbir şey indirmek gerekmez: `build.ps1` Windows'un içindeki derleyiciyi kullanır.
