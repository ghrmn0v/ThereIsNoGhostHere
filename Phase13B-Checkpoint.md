# Phase 13B — Settings & Fully Customizable Controls
15 dekabr 2026 · Texniki icra tamamlandı. Sahibin yekun qəbulu açıqdır.

## İcra
NetworkBootstrapUI, mövcud MenuStyle və ev fonu saxlanılıb. Main Menu və Pause eyni SettingsView istifadə edir. Apply layihədəki LocalPlayer.v1.<profile> PlayerPrefs JSON profilini və aktiv lokal input surətini yeniləyir. Cancel saxlanmış dəyərləri qaytarır. Back və Escape tətbiq edilməmiş dəyişiklikləri ataraq əvvəlki menyuya qayıdır. Reset Defaults təsdiqdən sonra qaralama yaradır, Apply tələb olunur. Şəbəkə səlahiyyətləri, səhnə, prefab və timeScale dəyişdirilməyib.

- Controls — Move istiqamətləri, Crouch, InteractPress (pickup/placement), InteractHold (E basma/saxlama), ThrowInventory, SelectPocket1–3, ThrowPocketItem, ProximityVoice, RadioVoice, Pause, SpectatePrevious/Next, AstralPrevious/Next, DoorPrimary/Secondary. Input System interactive rebinding klaviatura və siçan düymələrini qəbul edir. Eyni kontekstdə konflikt rədd edilir. Pause və səs düymələri qlobaldır. Escape həmişə ehtiyat çıxışdır. Ayrı düyməni və bütün binding-ləri sıfırlamaq olur. Mouse delta və UI pointer hərəkətləri saxlanıb.
- Audio — Resources/GameAudio mikserində MasterVolume, MusicVolume, SFXVolume, AmbienceVolume, VoiceVolume. Xətti səviyyələr dB-yə çevrilir. PlayerVoice çıxışı Voice qrupundadır. Mikrofon ilkin olaraq deaktiv və muted olur. Cihaz, həssaslıq, mute, proximity Disabled/PTT/Open Mic, radio Disabled/PTT/Toggle. İcazələr və interference qaydaları saxlanılıb. Dizaynerin faylları 13E-də qoşulacaq.
- Graphics — Screen.resolutions və cari ölçü, Windowed/Borderless/Fullscreen, 15 saniyəlik təsdiq. Windows-da bir PC profili görünür. ClientPresentation onun müvəqqəti URP surətində Performance/Balanced/Native/High və fərdi seçimlər tətbiq edir. Əsas işıq kölgələri 512/1024/2048, Off/FXAA/SMAA, render 70–120%. VSync aktivdirsə FPS limiti tətbiq edilmir. Əks halda limitsiz və ya 30/60/90/120/144/240. Batch mode qrafika interfeysini başlatmır.
- Gameplay — müvəqqəti həssaslıq 0.25–3×, FOV 55–80° (standart 60°), invert Y, Medkit və Sacred Milk ipucları. Vacib xəbərdarlıqlar saxlanıb. Subtitle sistemi və ayrıca təhlükəsiz kamera effektləri tapılmadığından əlavə edilməyib.

## Fayllar
- Assets/Resources/GameAudio.mixer
- Assets/Resources/GameAudio.mixer.meta
- Assets/_Project/Input/PlayerControls.inputactions
- Assets/_Project/Scripts/Input/LocalPlayerSettings.cs
- Assets/_Project/Scripts/Input/PlayerInputReader.cs
- Assets/_Project/Scripts/Items/PlayerItemStorage.cs
- Assets/_Project/Scripts/Kam/AstralView.cs
- Assets/_Project/Scripts/Kam/KamPuzzleView.cs
- Assets/_Project/Scripts/Network/ClientPresentation.cs
- Assets/_Project/Scripts/Network/ClientPresentation.cs.meta
- Assets/_Project/Scripts/Network/NetworkBootstrapUI.cs
- Assets/_Project/Scripts/Network/PlayerVoice.cs
- Assets/_Project/Scripts/Network/SettingsView.cs
- Assets/_Project/Scripts/Network/SettingsView.cs.meta
- Assets/_Project/Scripts/Player/RevivalView.cs
- Assets/_Project/Scripts/Player/SpectatorController.cs
- Phase13B-Checkpoint.md

## Unity yoxlamaları
- PASS — Main və aktiv Host Pause menyusundan klaviatura ilə giriş, dörd bölmənin renderi. Escape əvvəl Pause-a qaytardı, növbəti Escape kursoru kilidləyib inputu bərpa etdi.
- PASS — müvəqqəti Input System cihazları ilə Move/up W → P, S konflikti, Escape ləğvi, Crouch → middleButton. Cancel məntiqi ilkin Shift və FOV-u qaytardı. B səs düyməsi ilə konflikt rədd edildi.
- PASS — ayrıca Test13B profilində Apply və Play Mode yenidən başladıqdan sonra P, FOV 68, həssaslıq 1.25, Master 0.5 yükləndi. Reset Defaults təsdiqi və Apply aktiv oyunçuda WASD və 60° bərpa etdi. Zədələnmiş override və diapazon yoxlaması keçdi. Test profili və cihazları silindi.
- PASS — 5 mixer parametri oxundu, Master 50% = −6.02 dB. Mikrofon opt-in deaktiv, capture false. 90 FPS hədəfi, 0.85 render, 1024 kölgə və lokal kamerada SMAA oxundu. Rejim və 1280×720 sınaqlarında vaxt bitdikdə əvvəlki seçim bərpa edildi. Editor pəncərəsi 1320×832 qaldı.
- PASS — bir nəfərlik Editor Host sınağında taymer üçün Field rolu və evə müvəqqəti teleport istifadə edildi. Settings zamanı 1190.29 → 1184.31 s, timeScale 1, hərəkət sıfır, interaction və throw false. Rebind açıq ikən Disconnect Main-ə qaytardı.
- PASS — compile, təmiz Edit Mode, listening false, UDP 7777 boşdur. Son Console 0 xəta, 1 MCP WebSocket xəbərdarlığı (WebSocket is not initialised). Sonrakı MCP sorğuları uğurlu oldu.
- FAIL — açıq qalan təsdiqlənmiş funksional uğursuzluq yoxdur.
- NOT TESTED — standalone yenidən başlatma və fiziki ekran keçidləri, real mikrofon, eşidilən audio, geniş LAN, round outcome, bütün Astral, Downed, Dead, Spectator və Kam tapşırığı kombinasiyaları, ayrıca server build-i.

## Ekran görüntüləri
- C:/Users/Huseyn/Documents/Codex/2026-12-01/there-is-no-ghost-here-mcp/outputs/Phase13B-Controls.png
- C:/Users/Huseyn/Documents/Codex/2026-12-01/there-is-no-ghost-here-mcp/outputs/Phase13B-Audio.png
- C:/Users/Huseyn/Documents/Codex/2026-12-01/there-is-no-ghost-here-mcp/outputs/Phase13B-Graphics.png
- C:/Users/Huseyn/Documents/Codex/2026-12-01/there-is-no-ghost-here-mcp/outputs/Phase13B-Gameplay.png

## 13C öncəsi
Sahibin təsdiqi və 13C tələbləri gözlənilir. Sonrakı UI eyni lokal profildən və dinamik input ipuclarından istifadə etməlidir. Fiziki Windows, audio və multiplayer yoxlamaları birləşdirilmiş manual qəbulda qalır. Yeni build, commit və push edilməyib.
