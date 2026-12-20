# Phase 12C — Special Voice States

## Səs icazələri

GDDv4, Handbook, Player_V2_1, Ruh_V1_1 və İtem_Doc_V1_5 nəzərdən keçirildi. Qaydalar AwaitingFirstEntry və ActiveRound üçün tətbiq edilir. Başqa mərhələlərdə 12B məhdudiyyəti saxlanılır.

| Vəziyyət | Ötürmə | Dinləmə |
|---|---|---|
| Alive Field | Yaxın Field-lərə proximity, Kam-a radio | Eyni qayda |
| Kam | Field-lərə radio | Field radiosu |
| Ghost Location və Clone Verification | Bağlı | Field radiosu, mərtəbədən asılı deyil |
| Downed və davam edən revive | Müvəqqəti bağlı | Müvəqqəti bağlı |
| Dead Field, etibarlı hədəf | Qərar gözləyir, bağlı | Seçilmiş Alive Field-in eşitmə perspektivi |
| Dead, hədəfsiz | Bağlı | Bağlı |

Radio üçün ötürən və eşidən oyunçunun Pocket-də Walkie-Talkie olmalıdır. Spectator hədəfin icazəsi ilə məhdudlaşır. Cızıltı KamTasks-dan gəlir. Proximity 2–15 m müvəqqəti həddir. Mikrofon standart olaraq bağlıdır.

Sahib qərarı tələb olunur. Downed üçün hər istiqamətdə proximity və radio icazələrini müəyyənləşdirin. GDD-də “yalnız seçdiyi” və “digər playerlar da onu eşidə bilir” ifadələri ziddiyyətlidir. Dead səsi yalnız hədəfə, başqalarına da, yoxsa heç kimə ötürülməlidir? Lobbi və nəticə ekranları üçün əlavə icazə sənədləşdirilməyib.

## İmplementasiya və lokal sınaq

Dəyişən mənbə Assets/_Project/Scripts/Network/PlayerVoice.cs. Sahibin TargetChanged hadisəsi seçimi serverə çatdırır. Server yalnız cari raund üçün owner sorğusunu və aktiv Alive Field obyektini qəbul edir. Hədəfin eşitdiyi kanallar və hədəfin öz proximity ötürməsi izləyiciyə çatır. Hədəf seçimi reviziyası, NetworkObjectId, göndərən və perspektiv icazə versiyaları, RoundId, sıra və ölçü yoxlanır. Alive/Dead keçidi və Astral dəyişməsi buferi təmizləyir. Kamera və AudioListener yaradılmır. Mövcud LocalPlayerSettings, mikrofon, mute, VAD, PCM16, unreliable RPC, server limitləri və tək marşrut saxlanır.

PASS — lokal Editor Host fixture. Countdown bağlı. Alive ötürmə açıq, Downed hər iki istiqamət bağlı, debug revive açıq. İcazə versiyası 0→2. Köhnə versiya və əvvəlki raund paketləri serverSequence=1 saxladı. Book mode Astral fixture ötürmə false, qəbul true, çıxış ötürmə true, versiya 4. Walkie-Talkie pickup true, RemoveRadioStatic Active. Dead keçidində bufferedFrames 1→0, ötürmə false, hədəfsiz perspektiv null. İki sintetik Field obyektini birbaşa server hədəfi kimi seçəndə hər ikisi uyğun gəldi, ikinci Downed olduqda perspektiv null oldu. Bu sınaq real spectator ox düymələrini və uzaq RPC-ni əhatə etmir. Console sınaq sonunda 0 error və 0 warning.

NOT TESTED — fiziki nitq, gecikmə, real revival/cancel, spectator fallback və şəbəkə üzərindən səs, hər iki Astral rejiminin bütün çıxış səbəbləri, tam lifecycle. Phase 13 üçün profil və razılıq UI-si, idarələrin menyusu və sahib qərarları açıqdır.

## Release və son vəziyyət

- PASS Windows x64 Client — Builds/Phase12_Final_WindowsClient/ThereIsNoGhostHere.exe, build-e2633d7cae, 0 xəta, 1 xəbərdarlıq. Unity uncompiled code changes mesajı verdi. Mono.Cecil ilə Client Assembly-CSharp.dll daxilində yeni Phase 12C metodları və üç RPC handler təsdiqləndi.
- PASS Windows Dedicated Server — Builds/Phase12_Final_DedicatedServer/ThereIsNoGhostHere_Server.exe, build-8d8ca0b81c, 0 xəta, 3 CS0414 xəbərdarlığı (localRevision, receivedSequence, fullVolumeDistance). Server PlayerVoice DLL-də eyni RPC handler-lər mövcuddur, StartCapture, PlayFrame və Update yoxdur.
- PASS localhost 127.0.0.1:7777. Server client 1 total 1, Client OwnerClientId=LocalClientId=1, Waiting for players 1/4. Disconnect sonrası total 0. Codex outputs/Phase12-Server.log və Phase12-Client.log. Serverdə əvvəlki Built-in Resource Error və stripped IMGUI qeydləri mövcuddur. Bu mesajlar qoşulmanı əngəlləmədi.
- NOT TESTED uzaq sintetik voice. Tək Client lobbidə qaldı, gameplay və mikrofon ötürməsi bağlı idi. Ayrı səs probe-u və əlavə build hazırlanmadı.
- Son vəziyyət Gameplay clean Edit Mode, compilationFailed=False, iki proses bağlı, UDP 7777 boş. Hər target bir dəfə build edildi. Phase 11 qovluqları saxlanıldı.
