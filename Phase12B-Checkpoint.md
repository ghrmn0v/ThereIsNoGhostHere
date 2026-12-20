# Phase 12B — Proximity Voice, Radio and Configurable Controls

Texniki implementasiya hazırdır. Sahibin qəbulu açıqdır. Phase 12A-nın təsdiqlənmiş sahiblik qaydası tətbiq edilir.

## Fayllar

Layihə kökü C:\Users\Huseyn\OneDrive\Desktop\ThereIsNoGhostHere

- Assets/_Project/Input/PlayerControls.inputactions — ProximityVoice B, RadioVoice V. Unity Input System binding override ilə dəyişir.
- Assets/_Project/Scripts/Input/PlayerInputReader.cs — runtime asset və hər iki action.
- Assets/_Project/Scripts/Input/LocalPlayerSettings.cs və .meta — yeni lokal PlayerPrefs JSON profili.
- Assets/_Project/Scripts/Network/PlayerVoice.cs — mövcud Player komponenti, capture, server filtri, RPC və playback.
- Phase12B-Checkpoint.md. Scene və prefab redaktəsi tələb olunmadı.

## Lokal istifadə və Phase 13

Yeni profildə hər iki rejim Disabled, muted=true. Lokal PlayerInputReader.RuntimeControls üzərində LocalPlayerSettings.SelectProfile(stableLocalId, controls) istifadə et. Şəbəkə ClientId-si davamlı profil açarı deyil. Hazırda hər Windows istifadəçisi üçün default profil var. Eyni Windows hesabını paylaşan oyunçular üçün fərqli profil seçimini menyuya bağlamaq lazımdır. Current.proximity = ProximityMode.OpenMic və ya PushToTalk, Current.radio = RadioMode.PushToTalk və ya Toggle, Current.muted = false yalnız istifadəçi razılığı ilə. Current.microphone boş olduqda sistem cihazı işləyir. sensitivity VAD həssaslığıdır (0–4), voiceVolume 0–1. Current.Save() ilə saxla. Current.TryRebind(controls, "RadioVoice", 0, "<Keyboard>/k") birbaşa eyni yolu istifadə edən konflikti rədd edir. RestoreDefaults(controls) standartları qaytarır. Phase 13 bütün idarələri, o cümlədən mövcud birbaşa oxunan UI düymələrini menyuya bağlamalıdır. Sprint yoxdur.

## Marşrutlar

GDDv4, Handbook və İtem_Doc_V1_5. Alive Field → Field üçün Pocket-dən asılı olmayan 3D səs. Konkret məsafə tapılmadı. PlayerVoice Inspector-da ilkin tam səs 2 m, son hədd 15 m, SmoothStep zəifləməsi. Kam ↔ Field üçün server hər iki tərəfdə Pocket 0 içində walkie_talkie yoxlayır. Seçilmiş slot və Inventory nəzərə alınmır. Radio 2D-dir. RemoveRadioStatic Active və InProgress olduqda ötürülən səsə filtr və küy əlavə olunur, Inactive düz səsə qaytarır. Proximity həmin effekti almır. Hər alıcıya bir RPC gedir. Disabled ötürməyə aiddir. Focus itəndə capture, toggle və playback dayanır. GameplayBlocked, round ID, Alive və Astral filtrləri hər iki tərəfi qoruyur. Phase 12C üçün Eligible və CanRoute nöqtələrində Astral, Downed, Dead və spectator target siyasətini təsdiqlənmiş qaydalarla genişləndir.

## Trafik

PCM16 mono 16000 Hz × 0.020 s = 320 nümunə, 640 bayt. Saniyədə 50 frame, hər danışan üçün 32000 bayt/s (256 kbit/s). Dedicated 4 aktiv danışan üçün 128000 bayt/s giriş, maksimum 384000 bayt/s çıxış. NGO, UDP və IP başlıqları əlavədir. Bunlar hesablanmış payload hədləridir. 640 bayt standart 1400 bayt UTP paketindən aşağıdır. Faktiki wire ölçüsü və yük testi açıqdır. Unreliable owner RPC, server-only targeted RPC, 20 ms tezlik və 80 ms burst güzəşti, sıra nömrəsi və round yoxlaması. Köhnə və təkrar sıra atılır. 3 frame ilkin buffer, 8 frame-dən artıq geriləmə zamanı sıfırlama, 200 ms fasilədə stop. İtmiş paket yenidən göndərilmir. Paket itkisi nitqdə fasilə yarada bilər. VAD səssiz frame-ləri saxlayır. Diskə səs yazılmır. UNITY_SERVER capture və playback hissələrini çıxarır.

## Sınaqlar

- PASS Editor kompilyasiyası, Host startup, mikrofon bağlı, Console 0 error/0 warning, Shutdown sonrası listening=False və PlayerVoice sayı 0, Gameplay təmiz Edit Mode.
- PASS müvəqqəti profil. B/V, B konflikti rədd, K və 0.42 yenidən yükləndi, restore V. Profil silindi. Proseslərarası restart yoxlanmayıb.
- PASS lokal server fixture. Sintetik fərqli owner və test üçün ortaq storage ilə 2 m Field proximity true, 27 m false, Kam proximity false, radiosuz alıcı false, uzaq radio digər slot seçiləndə true. Fiziki iki müstəqil Pocket testi açıqdır.
- PASS Host real storage pickup, throw RPC ilə radio false, eyni ID 9 pickup ilə true.
- PASS sintetik KamTasks ReportRadioInterference və Reserve/Release ilə Active → Inactive. Eşidilən filtr yoxlanmayıb.
- PASS səssiz PCM rədd edildi. Host-da 320 nümunəli cari frame qəbul edildi, 319 nümunəli və yanlış round frame-lərindən sonra serverSequence 1 qaldı.
- NOT TESTED fiziki mikrofon, uzaq nitq, duplicate playback dinləməsi, canlı paket itkisi, radio və Inventory birlikdə, aktiv capture zamanı reset/cancel, real cihaz dəyişməsi, Dedicated build. Phase 11 standaloneda yeni RPC-lər yoxdur. Bu mərhələdə release build hazırlanmadı.

Manual qəbulda eyni versiyalı Kam və iki Field ilə fərqli cihazlarda səsi razılıqla aktivləşdir. B/V, açıq mikrofon və toggle, focus itkisi, məsafə, radio drop/pickup, Inventory, cızıltı və təmir, ləğv və reconnect zamanı səsi yoxla. Phase 12C və tam Settings UI açıqdır.
