# Sniply

Copy or translate text from any part of your Windows screen, even when you can’t select it with your mouse.

**[Download Sniply for Windows][download]** · [Quick start](#quick-start) · [Türkçe](#türkçe)

## Two shortcuts, one selection

Press a shortcut and drag a rectangle around text in an image, a paused video, a document or an app. Release the mouse to see the result.

| Action | What happens |
| --- | --- |
| **Copy** | Sniply puts the recognized text on your clipboard and closes the selection without a notification. Paste it anywhere with `Ctrl+V`. |
| **Translate** | The translation appears over the selected text. By default, Sniply translates other languages into Turkish and Turkish into English. |

![Translation displayed over the selected area](Sniply-box.png)

## Quick start

Sniply runs on Windows 10 and 11 with .NET Framework 4.8 and at least one Windows OCR language pack. The interface is in Turkish.

1. [Download Sniply.exe][download] and open it. No installation is required.
2. Click the shortcut field next to **Yazıyı kopyala** (Copy) or **Çevir** (Translate), then press the key, key combination or mouse button you want to use. Choose a different shortcut for each action.
3. Under **Okuma dili**, select the language of the text you want to translate. For help adding a language, select **Başka dil ekle**.
4. Select **Uygula** (Apply), then **Başlat** (Start). Sniply stays available in the system tray.

![Sniply settings showing shortcut and language controls](Sniply-preview.png)

### Selection and translation controls

| Control | Action |
| --- | --- |
| `Esc` or right-click while selecting | Cancel the selection |
| **Kopyala** or `Enter` | Copy the translation and close the result |
| `Ctrl+C` | Copy the translation and keep it open |
| `Esc` or a click outside the result | Close the translation |

### Startup and updates

To start Sniply whenever you sign in, check **Windows açılışında başlat** and select **Başlat**. Right-click the tray icon to change this preference, open settings or quit.

Sniply checks GitHub for updates automatically. Select **Güncelle** to download and install an available update. Your shortcuts and preferences are saved in `ayarlar.ini` alongside the executable.

### Privacy and accuracy

- **Copying works offline.** Windows recognizes the text on your device.
- **Translation requires internet access.** Sniply sends the recognized text to Google for translation. The screenshot stays on your device. Avoid translating passwords or confidential information. The service uses an unofficial endpoint and may be unavailable or rate-limited.
- **Check important details.** Small print and similar characters such as `0` and `O` can cause recognition errors. Use the matching OCR language pack and zoom in when possible.

---

## Türkçe

Sniply, Windows’ta fareyle seçemediğin yazıları bile ekran üzerinden kopyalamanı veya çevirmeni sağlar.

**[Windows için Sniply’yi indir][download]** · [Hızlı başlangıç](#hızlı-başlangıç)

### İki kısayol, tek seçim

Bir görselde, duraklatılmış videoda, belgede veya uygulamada okumak istediğin yazıyı bul. İlgili kısayola bas ve fareyle yazının etrafına bir dikdörtgen çiz. Fareyi bıraktığında Sniply seçtiğin işlemi yapar.

| İşlem | Sonuç |
| --- | --- |
| **Yazıyı kopyala** | Metin panoya kopyalanır. Seçim ekranı bildirim göstermeden kapanır. Metni istediğin yere `Ctrl+V` ile yapıştırabilirsin. |
| **Çevir** | Çeviri doğrudan seçtiğin yazının üzerinde görünür. Varsayılan ayarlarda yabancı dillerdeki metinler Türkçeye, Türkçe metinler İngilizceye çevrilir. |

### Hızlı başlangıç

Sniply, Windows 10 ve 11’de çalışır. .NET Framework 4.8 ve en az bir Windows metin tanıma (OCR) dil paketi gerekir. Uygulama arayüzü Türkçedir.

1. [Sniply.exe dosyasını indir][download] ve aç. Kurulum gerekmez.
2. **Yazıyı kopyala** veya **Çevir** seçeneğinin yanındaki kısayol kutusuna tıkla. Kullanmak istediğin tuşa, tuş kombinasyonuna veya fare düğmesine bas. İki işlem için farklı kısayollar seç.
3. **Okuma dili** bölümünden çevireceğin metnin yazıldığı dili seç. Aradığın dil listede yoksa **Başka dil ekle** bağlantısından kurulum rehberini aç.
4. Önce **Uygula**’ya, ardından **Başlat**’a tıkla. Pencere kapanır ve Sniply görev çubuğunun bildirim alanında çalışmaya devam eder.

### Seçim ve çeviri kontrolleri

| Tuş veya işlem | İşlev |
| --- | --- |
| Seçim sırasında `Esc` veya sağ tık | Seçimi iptal eder |
| **Kopyala** veya `Enter` | Çeviriyi kopyalar ve kutuyu kapatır |
| `Ctrl+C` | Çeviriyi kopyalar ve kutuyu açık tutar |
| `Esc` veya kutunun dışına tıklama | Çeviri kutusunu kapatır |

### Otomatik başlatma ve güncellemeler

Her oturum açtığında Sniply’nin çalışması için **Windows açılışında başlat** kutusunu işaretle ve **Başlat**’a tıkla. Görev çubuğundaki Sniply simgesine sağ tıklayarak bu tercihi değiştirebilir, ayarları açabilir veya uygulamayı kapatabilirsin.

Sniply, GitHub’daki güncellemeleri otomatik olarak denetler. Yeni sürümü indirmek ve kurmak için **Güncelle**’yi seç. Kısayolların ve tercihlerin uygulamayla aynı klasördeki `ayarlar.ini` dosyasında saklanır.

### Gizlilik ve metin tanıma doğruluğu

- **Kopyalama çevrimdışı çalışır.** Windows, seçtiğin alandaki yazıyı bilgisayarında tanır.
- **Çeviri için internet gerekir.** Sniply, tanınan metni çeviri için Google’a gönderir. Ekran görüntüsü bilgisayarında kalır. Parolaları veya gizli bilgileri çevirmekten kaçın. Çeviride kullanılan resmî olmayan Google bağlantısı zaman zaman kesilebilir veya kullanım sınırına takılabilir.
- **Önemli bilgileri kontrol et.** Küçük yazılarda ve `0` ile `O` gibi benzer karakterlerde okuma hataları olabilir. Metnin diline uygun OCR paketini kullan ve mümkünse seçimden önce yazıyı büyüt.

[download]: https://github.com/yucazer0/SnipLingo/releases/latest/download/Sniply.exe
