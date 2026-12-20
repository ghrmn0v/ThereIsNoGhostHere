# Phase 12 — Final Checkpoint

2026-12-15. Sahibin son qərarları Phase12C-Checkpoint.md-dəki müvəqqəti məhdudiyyətləri əvəz edir.

| Oyunçu | Ötürmə | Qəbul |
|---|---|---|
| Alive və Downed Field, o cümlədən revive prosesi | Yaxın Field-lərə proximity, Kam-a radio | Field proximity və Kam radiosu |
| Kam | Field-lərə radio | Field radiosu |
| Ghost Location və Clone Verification | Bağlı | Field radiosu |
| Dead Field, seçilmiş Alive Field hədəfi | Yalnız həmin hədəfə şəxsi səs | Hədəfin icazəli perspektivi və onun proximity nitqi |
| Hədəfsiz Dead, lobbi və nəticə mərhələləri | Bağlı | Bağlı |

## Dəyişikliklər

- Assets/_Project/Scripts/Network/PlayerVoice.cs
- Phase12-Final-Checkpoint.md
- Builds/Phase12_Final_WindowsClient/ThereIsNoGhostHere.exe və Builds/Phase12_Final_DedicatedServer/ThereIsNoGhostHere_Server.exe, müvafiq build məlumatları ilə.

Private səs mövcud Proximity rejimini (Open Mic, PTT və ya Disabled) istifadə edir. Yeni düymə yoxdur. 2D səs məsafədən, radio sahibliyindən və cızıltıdan asılı deyil. Server owner, round, seçim reviziyası, hədəfin Alive Field və aktiv bağlantının PlayerObject-i olmasını yoxlayır. Səs paketində alıcı seçimi yoxdur. Dead göndərişində tək RpcTarget.Single işləyir və normal marşrut dövrünə keçilmir. Seçim dəyişəndə mikrofon və buferlər təmizlənir, permissionVersion artır. Köhnə versiyalar və təkrar sıra nömrələri rədd edilir. Normal radio üçün hər iki tərəfin Pocket 0-da walkie_talkie olmalıdır. 2–15 m proximity ilkin həddir. Mikrofon razılığı, mute, səs səviyyəsi, VAD, PCM16 və mövcud KamTasks saxlanılıb.

## Fokuslu yoxlama

PASS — Host fixture. Downed proximity hər iki istiqamətdə true. Qarşı tərəfdə radio olmayanda false, sintetik ortaq radio storage ilə hər iki istiqamətdə true. ReportRadioInterference true, əvvəlki raundun sequence göstəricisi 0 qaldı, debug revive Alive icazəsini bərpa etdi. Dead üçün adi ötürmə false. İki sintetik Player ilə privateRecipient seçimi birbaşa quruldu. Hədəfsiz false/false, A true/false, B false/true. Bağlantı siyahısına daxil olmayan obyekt və Downed hədəf rədd edildi.

NOT TESTED — uzaq spectator mikrofonu və real paket çatdırılması, eşidilən cızıltı, gecikmə, fiziki LAN və tam multiplayer qəbul. Phase 13 üçün lokal profil, mikrofon razılığı və mövcud voice/binding ayarlarının UI-si nəzərdə tutulur.

## Build və yekun yoxlama

PASS — Player subtarget-da üç sintetik frame ilə private playback isPlaying=True və spatialBlend=0. İcazə versiyası dəyişdikdə isPlaying=False, bufferedFrames=0.

Əvvəlki server CS0414 xəbərdarlıqları fullVolumeDistance, receivedSequence, localRevision sahələrinin yalnız Client-də oxunmasından yaranırdı. Sahələr və aidiyyəti reset yalnız Client üçün kompilyasiya edilir. Əvvəlki Client xəbərdarlığı Unity-nin build zamanı kompilyasiya gözləyən dəyişikliklər barədə bildirişi idi. Dəqiq hansı importer və ya postprocessor-un səbəb olduğu müəyyən edilmədi.

- Dedicated Server build-3077444576 PASS, 0 xəta, 1 Unity uncompiled code changes xəbərdarlığı. Postprocessing/import dəyişikliklərinin nəzərə alınmaması barədə bildirişdir. Hər iki DLL-də PrivateRoute və eyni üç NGO handler təsdiqləndi. Serverdə mikrofon və playback metodları yoxdur.
- Windows Client build-95cf323c56 PASS, 0 xəta, 0 xəbərdarlıq. Hər iki hədəf bir dəfə build edildi.
- PASS 127.0.0.1 UDP 7777, release Client 1/4 lobbi, owner 1, Disconnect total 0. Codex outputs/Phase12-Final-Server.log və Phase12-Final-Client.log. Serverdə stripped IMGUI qeydi var. Proseslər bağlandı, UDP 7777 boşdur. Gameplay Edit Mode, dirty=False, compilationFailed=False, son Console 0 xəta və 0 xəbərdarlıq.
