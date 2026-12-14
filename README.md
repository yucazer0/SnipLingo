# SnipLingo

Select an area of your screen and either copy the text inside it or see its Turkish translation. One small program, two hotkeys.

*Türkçe açıklama aşağıda.*

## Download

Get `SnipLingo.exe` from the [latest release](https://github.com/yucazer0/SnipLingo/releases/latest) and run it; there is nothing to install. The file is not code-signed, so Windows may show a "Windows protected your PC" warning the first time: choose **More info**, then **Run anyway**.

## What it does

**Copy.** Press the copy hotkey, drag a rectangle over any text (a web page, an image, a video frame, an error dialog) and release. The overlay closes at once and the text is in your clipboard. No window, no notification.

**Translate.** Press the translate hotkey and drag a rectangle over foreign-language text. The Turkish translation appears in a box right on top of your selection, covering the original text; the box grows if the translation needs more room. It works both ways: if the text you select is already Turkish, it is translated to English instead. The **Kopyala** (Copy) button in the box, or `Enter`, copies the translation and closes the box; `Ctrl+C` copies without closing; `Esc` or a click elsewhere closes it.

`Esc` or right click cancels a selection.

## Details

- **Copying is offline.** Text is read with the OCR engine built into Windows (`Windows.Media.Ocr`).
- **Translating needs internet.** The text you select is sent to Google's translation endpoint (the unofficial one that needs no key). Do not select passwords or private text. Google may limit or close this endpoint at any time.
- **Fast.** About 0.1 to 0.25 seconds from releasing the mouse to the result (measured on the author's PC). The first translation after starting the program can take around a second.
- **Any hotkey.** Click a hotkey box, then press what you want: a key combination, a single key, or a mouse button (middle and side buttons alone; left and right click together with Ctrl, Alt or Shift).
- **Updates itself.** SnipLingo asks GitHub for the latest release when it starts and every six hours after that. When a newer one exists the tray icon gets an orange dot, Windows shows a notification, and a "Güncelle" (update) option appears in the tray menu and the settings window. Clicking the notification only opens the settings window. Choosing "Güncelle" downloads the new `SnipLingo.exe`, checks its size and SHA-256 against what GitHub reports, swaps the file and restarts. Nothing is updated unless you choose "Güncelle". The check is a plain request to `api.github.com`; no text or settings are sent.
- **Small.** One executable of about 80 KB. While waiting in the tray it holds about 3 MB of memory and uses no CPU (measured on the author's PC).
- **Start with Windows.** Check **Windows açılışında başlat** in settings and click **Başlat** once. SnipLingo will start in the tray when you sign in. Clear the box and click **Başlat** to turn it off. You can also toggle it from the tray menu. If you move the exe, open it there and click **Başlat** again.
- The interface is in Turkish. The translation target is Turkish; `hedef=` in `ayarlar.ini` changes it, and `ters=` sets the language used when the selected text is already in the target language (English by default). `kutu=altinda` in the same file puts the translation box below the selection instead of on top of it.

## Reading other languages

Windows reads each language with its own free OCR language pack. SnipLingo lists the installed ones under "Çevrilecek yazının dili" (language of the text to translate).

- Latin-script languages (German, French, Spanish) can be read with the English pack, with occasional mistakes on accented letters.
- Other scripts (Russian, Japanese, Arabic and so on) need their own pack.

To add a pack, run this in Windows PowerShell as administrator (replace `ja-JP` with your language), then restart SnipLingo:

```powershell
Get-WindowsCapability -Online | Where-Object { $_.Name -like 'Language.OCR*ja-JP*' } | Add-WindowsCapability -Online
```

The program has a step-by-step guide for this ("Başka dil ekle" in the settings window) that prepares the command for the language you pick. SnipLingo itself installs nothing.

## Requirements

Windows 10 or 11 with .NET Framework 4.8 (both ship with it) and at least one OCR language installed.

## Build

No SDK and no downloads: the script uses the C# compiler that is part of Windows.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

This produces `SnipLingo.exe` next to the script. Settings are stored in `ayarlar.ini` beside the executable.

### Publishing an update

1. Raise `SURUM` in `src/SnipLingo.cs` (for example `1.0.0` to `1.0.1`).
2. Commit and push.
3. Run `release.ps1 -Not "what changed"`. It builds the exe, creates the GitHub release `v<SURUM>` and uploads `SnipLingo.exe` to it, using the GitHub sign-in that `git push` already saved on the PC.

Running copies pick the new release up on their next check.

## Known limits

- Very small technical strings can be misread: `0x` may come out as `Ox`, and backslashes in file paths may be read as `X` or dropped. Larger text is read correctly.
- Selecting on a second monitor is implemented but has only been tested on the primary monitor.
- Japanese and Chinese handling (joining characters without spaces) is implemented but has not been tested with those language packs installed.

---

## Türkçe

Ekranda bir alan seç; içindeki yazıyı ya kopyala ya da Türkçesini gör. Tek küçük program, iki kısayol.

### Nasıl kullanılır

1. `SnipLingo.exe` dosyasını aç.
2. İki kutu var: **Yazıyı kopyala** ve **Türkçeye çevir**. Kutuya tıkla, sonra kullanmak istediğin tuşa bas (klavye tuşu, tuş kombinasyonu ya da fare tuşu).
3. **Uygula**, sonra **Başlat**. Pencere kapanır, araç saatin yanındaki simge alanında bekler.
4. Kopyalama kısayoluna basıp alanı seçersen yazı panoya kopyalanır; `Ctrl+V` ile yapıştır.
5. Çeviri kısayoluna basıp alanı seçersen Türkçesi seçtiğin alanın tam üstünde, yabancı yazıyı örten bir kutuda çıkar; çeviri sığmazsa kutu büyür. Seçtiğin yazı Türkçeyse İngilizceye çevrilir. Kutudaki **Kopyala** düğmesi ya da `Enter` çeviriyi kopyalayıp kutuyu kapatır; `Ctrl+C` kapatmadan kopyalar; `Esc` ya da başka yere tıklama kapatır.

Windows’a her girişinde SnipLingo’nun arka planda açılması için **Windows açılışında başlat** kutusunu işaretleyip bir kez **Başlat**’a bas. Kapatmak için işareti kaldırıp **Başlat**’a bas. Aynı ayarı saatin yanındaki simgeye sağ tıklayarak da değiştirebilirsin. Dosyayı taşırsan yeni konumundan açıp tekrar **Başlat**’a bas.

### İndirme ve güncelleme

- Programı [son sürüm sayfasından](https://github.com/yucazer0/SnipLingo/releases/latest) indir: `SnipLingo.exe`. Kurulum yok, dosyayı açman yeter.
- Dosya imzalı olmadığı için Windows ilk açılışta "Windows kişisel bilgisayarınızı korudu" uyarısı gösterebilir: **Ek bilgi**, sonra **Yine de çalıştır**.
- Yeni sürüm çıkınca program bunu kendisi görür: simgenin köşesinde turuncu bir nokta belirir, bir bildirim çıkar, simgenin sağ tık menüsünde ve ayar penceresinin sol altında **Güncelle** seçeneği görünür. Bildirime tıklamak yalnızca ayar penceresini açar. **Güncelle**'yi seçince yeni sürümü indirir, doğrular, kendini yeniler ve yeniden başlar. Sen **Güncelle**'yi seçmeden hiçbir şey değişmez.
- Ayar penceresinin sol altındaki **Sürüm** yazısına tıklarsan o an yeni sürüm var mı diye bakar.

### Bilmen gerekenler

- Kopyalama internetsiz çalışır. Çeviri için internet gerekir ve seçtiğin yazı Google'a gönderilir; şifre ya da özel yazı seçme.
- Türkçe karakterleri (ç, ğ, ı, İ, ö, ş, ü) tanır.
- Yaklaşık 80 KB'lık tek dosya; boşta yaklaşık 3 MB bellek kullanır.

### Başka dildeki yazılar

Windows her dili ayrı, ücretsiz bir yazı tanıma paketiyle okur. Almanca, Fransızca, İspanyolca gibi Latin harfli diller İngilizce paketiyle de okunur (aksanlı harflerde hata olabilir). Rusça, Japonca, Arapça gibi alfabeler için o dilin paketi gerekir.

Ayar penceresindeki **Başka dil ekle** bağlantısı adım adım anlatır ve seçtiğin dil için komutu hazırlar. Kurulumu sen yaparsın; SnipLingo kendisi hiçbir şey kurmaz.
