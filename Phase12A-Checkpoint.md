# Phase 12A — Voice Communication Foundation

2026-12-15. Technical foundation implemented. Owner approval pending.

## Owner-approved requirement — Walkie-Talkie possession

Implementation is scheduled for Phase 12B. Phase 12A scope is unchanged.

The server must determine eligibility to transmit and receive radio voice from authoritative Walkie-Talkie ownership in the player's Pocket. The selected slot, held item and visible model have no bearing on eligibility. Selecting another Pocket slot or using an Inventory item must preserve radio access.

Dropping the Walkie-Talkie removes both transmit and receive access. Picking it up restores both, subject to existing gameplay restrictions. Preserve Ghost radio interference and the approved player-state and Astral communication restrictions.

Proximity voice operates independently of Walkie-Talkie ownership.


## Dizayn və seçim

GDDv4, İmplementasiya Handbook-u, İtem_Doc_V1_5 və Player_V2_1 üzrə Field-lər yaxınlıqla, Kam və Field isə radio ilə danışır. Mikrofon səsi diskə yazılmır. Sahibliyi ötürmə düyməsindən ayrı saxla. Q18 üçün konkret düymə və aktivləşmə davranışını 12B-də təsdiqlə. Ghost müdaxiləsi, Astral və player-state qaydaları həmin mərhələdə serverin kanal siyasətində tətbiq edilməlidir.

Seçim Unity 6000.3.28f1 Audio/Microphone + mövcud NGO 2.14.0 və UTP-dir. NGO paketinin LICENSE.md faylı Unity Companion License şərtlərini göstərir. Unity layihəsi üçün əlavə SDK, hesab və dəqiqəlik xidmət ödənişi tələb olunmur. Mövcud Unity lisenziyası və server trafiki tətbiq olunur. PCM16 mono 16 kHz, 320 nümunə, 20 ms, 640 bayt, danışan başına 256 kbit/s xam yük. Server hər dinləyici üçün ayrıca trafik göndərir. Sıxılma, echo cancellation və adaptiv şəbəkə bərpası yoxdur.

Vivox alternativi Dashboard layihəsi və xidmət inteqrasiyası tələb edir. 5000 PCU-dək fair-use çərçivəsində pulsuzdur. Sonrakı ilk tarif hər 5000 PCU üçün 2000 USD-dir. [Tarif](https://unity.com/products/gaming-services/pricing) · [Quraşdırma](https://docs.unity.com/en-us/vivox-unity/developer-guide/implement-vivox-unity/unity-package-manager-vivox) · [Microphone.Start](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Microphone.Start.html)

## İmplementasiya və inteqrasiya

Assets/_Project/Scripts/Network/PlayerVoice.cs və .meta yaradıldı. Assets/_Project/Prefabs/Characters/Player.prefab kökünə bir PlayerVoice əlavə edildi. Əllə təkrar üçün skripti həmin qovluğa yerləşdir, Player prefab kökündə Add Component → PlayerVoice seç və prefabı saxla. Inspector referansı tələb olunmur. AudioSource yalnız ilk səs paketi oxunarkən yaranır. Səhnə, input və paket dəyişiklikləri yoxdur.

StartCapture(deviceName) yalnız lokal owner-in açıq sorğusu ilə işləyir. StopCapture, fokus itkisi və despawn mikrofonu bağlayır. Server yalnız owner-dən uyğun uzunluqda və məhdud tezlikdə unreliable RPC qəbul edir. ServerFrameReceived sinxron callback-dir. Frame massivini saxlamaq lazım olsa, surətini çıxar. 12B-də yalnız serverin icazə verdiyi dinləyicilər üçün SendToListener çağır. Hazırda input binding və kanal abunəçisi yoxdur. Dedicated Server üçün mikrofon və playback kodu UNITY_SERVER ilə çıxarılır. Player NetworkBehaviour siyahısı dəyişdiyi üçün gələcək multiplayer testində hər iki tərəfi eyni mənbədən build et.

## Hədəfli yoxlama

PASS — Editor Host, PlayerVoice spawned, mikrofon bağlı. Sintetik stereo çevrilməsi 32767, 0, -32767 verdi. Lokal Host RPC sınağında 320 və 319 nümunəli iki sorğudan biri qəbul edildi. Üç səssiz frame-dən sonra AudioSource.isPlaying true, fasilədən sonra false oldu. Host dayandırıldı. Gameplay clean Edit Mode, compilation failed=false, son Console 0 error və 0 warning. Refresh zamanı bir keçici MCP WebSocket xəbərdarlığı görüldü.

NOT TESTED — fiziki mikrofon, eşidilən nitq, remote paket ötürülməsi, paket itkisi, Dedicated Server target compilation və release build. Manual qəbulda Player prefabında bir komponenti, Host spawn zamanı bağlı mikrofonu və sessiya bitəndə təmizlənməni yoxla. Kanal və oyunçu qaydaları ayrıca qəbul tələb edir.
