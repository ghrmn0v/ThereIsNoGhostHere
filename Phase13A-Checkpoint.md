# Phase 13A — Main Menu, Lobby & Pause Menu
15 dekabr 2026 · Texniki yoxlama tamamlandı. Manual qəbul açıqdır.

## İcra və fayllar
Mövcud Gameplay səhnəsində IMGUI və serverin RoundPreparation vəziyyəti istifadə olunur. Bu mərhələdə səhnə, prefab və şəbəkə konfiqurasiyası dəyişdirilməyib. Git-də əvvəlki mərhələlərin dəyişiklikləri də var.
- Assets/_Project/Scripts/Network/NetworkBootstrapUI.cs
- Assets/_Project/Scripts/Network/RoundLobbyView.cs
- Assets/_Project/Scripts/Input/PlayerInputReader.cs
- Assets/_Project/Scripts/Network/PlayerVoice.cs
- Assets/_Project/Input/PlayerControls.inputactions
- Assets/_Project/Scripts/Network/MenuStyle.cs
- Assets/_Project/Scripts/Network/MenuStyle.cs.meta
- Assets/Resources.meta
- Assets/Resources/MenuHouse.png
- Assets/Resources/MenuHouse.png.meta

MenuStyle ortaq ölçüləndirmə, rənglər və klaviatura naviqasiyasını təmin edir. NetworkBootstrapUI üzərində gameTitle və menuArtwork dəyişdirilə bilər. Şəkil təyin edilməsə, müvəqqəti MenuHouse fonu Resources-dan oxunur. Play → Host/Join, Settings xülasəsi, Quit, Pause → Resume/Settings/Leave Game və çıxış təsdiqi mövcuddur. RoundLobbyView iştirakçıları, lideri, rol seçimini, geri sayımı, nəticəni və ləğvi göstərir. Pause lokal idarəetməni və mikrofon ötürməsini bloklayır.

## Sübutlar
- C:/Users/Huseyn/Documents/Codex/2026-12-01/there-is-no-ghost-here-mcp/outputs/Phase13A-Main.png
- C:/Users/Huseyn/Documents/Codex/2026-12-01/there-is-no-ghost-here-mcp/outputs/Phase13A-Lobby.png
- C:/Users/Huseyn/Documents/Codex/2026-12-01/there-is-no-ghost-here-mcp/outputs/Phase13A-Pause.png
- C:/Users/Huseyn/Documents/Codex/2026-12-01/there-is-no-ghost-here-mcp/outputs/Phase13A-Connect.png
- C:/Users/Huseyn/Documents/Codex/2026-12-01/there-is-no-ghost-here-mcp/outputs/Phase13A-Countdown.png
- C:/Users/Huseyn/Documents/Codex/2026-12-01/there-is-no-ghost-here-mcp/outputs/Phase13A-Disconnected.png
- C:/Users/Huseyn/Documents/Codex/2026-12-01/there-is-no-ghost-here-mcp/outputs/Phase13A-Join.log

## Nəticələr
- PASS — Enter ilə Play → Connect. Host və Join metodları işləyib. Phase 12 serveri client 1 bağlantısını qeydə alıb. Server dayandıqda Connection lost göstərilib.
- PASS — Host lider 0, 1/4, erkən Start rədd edilib. Editor sınağında müvəqqəti minimum 1 ilə Kam seçimi və geri sayım işləyib. Start üçün lider şərti UI və server kodunda yoxlanıb.
- PASS — Pause zamanı lokal input bağlı, hərəkət sıfır, interaksiya və atma deaktiv. Aktiv raundda taymer 1187 → 1177, timeScale 1. Bir AudioListener, EventSystem və NetworkManager.
- FAIL → PASS — ikinci Escape menyunu bağladıqdan sonra PlayerLook kursoru yenidən açırdı. PlayerInputReader həmin kadrda düyməni təkrar ötürmür. Input System sınağında Pause → None, Resume → Locked. Modal və revival blokları ayrı-ayrılıqda aktivləşdirildikdə Pause açılmadı.
- PASS — Disconnect çağırışı Main səhifəsinə qaytardı, listening=False. Müvəqqəti klaviaturalar silindi. Edit Mode, səhnə təmiz, kompilyasiya uğurlu. Son Console 0 xəta, 0 xəbərdarlıq. Reload zamanı keçici MCP WebSocket xəbərdarlığı görülüb.
- NOT TESTED — dörd real oyunçu, qeyri-liderin RPC cəhdi, bütün modal pəncərələrdə fiziki Escape, Downed/Dead/Spectator, canlı mikrofon, digər oyunçular və Ghost/Clone hərəkəti, nəticə/ləğv, Stay/Leave düymələrinin tam klik axını, standalone Quit və müxtəlif ekran ölçüləri.
- Mövcud Phase 12 server logunda Built-in Resource Error və IMGUI stripped qeydləri var. Bağlantıya mane olmayıb. Yeni build hazırlanmayıb.

## Sonrakı mərhələ
13B üçün Settings xülasəsindən hər iki giriş yolunu, Back davranışını, saxlanmış səs parametrlərini və Pause action-ını qorumaq lazımdır. Tam parametrlər, düymə konfliktləri və yekun vizual üslub ayrıca təsdiqlənəcək. 13E hazır səs dizaynı materiallarını inteqrasiya edəcək. 13B başlanmayıb.
