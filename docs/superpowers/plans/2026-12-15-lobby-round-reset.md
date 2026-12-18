# Lobby & Round Reset (Midnight Harvest — Plan 6.5) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** เพิ่ม Lobby UI (uGUI greybox: ปุ่ม "Create Room"/Host, Join ตาม flow เดิม 127.0.0.1:7777, รายชื่อผู้เล่น 2–4 คน, ปุ่ม Start ของ host, ปุ่ม Settings (แผงเสียง Master/Music/Ambience/SFX/UI ตาม API contract ของ lusiO), ปุ่ม Quit Game ที่ออก netcode ให้เรียบร้อย), วงจร GAME OVER → แสดงผล → กลับ Lobby ทั้ง host+client → host กด Start เริ่มรอบใหม่ และการรีเซ็ตสถานะทั้งเกมแบบ server-authoritative (เงิน 40 / หนี้ 0 / รอบ 1 / ภาษี / แปลงนา+stocks / Day 1 / PlayerInventory ทั้งหมด) แทน R-key restart เดิมของ Plan 4

**Architecture:** เพิ่ม `LobbyManager : NetworkBehaviour` (server-authoritative: `NetworkVariable<LobbyPhase> _phase`, `NetworkVariable<int> _roundNumber`, `NetworkList<ulong> _players`; ควบคุมด้วยเมธอด `ServerStartRound()` / `ServerReturnToLobby()` เรียกจาก host UI ฝั่ง server โดยตรง — ไม่มี ClientRpc/ServerRpc ให้ client สั่ง start/return) + `LobbyRules` (static ล้วน: label/ข้อความ/การ map ช่องเสียงไป `AudioSettingsStore`/ตำแหน่ง spawn) + `LobbyHud` (uGUI สร้างด้วยโค้ด: MainPanel/LobbyPanel/GameOverPanel + ประกอบ `AudioSettingsPanel`) + `AudioSettingsPanel` (แผงเสียง 5 แถบ slider + Reset to Defaults + Close ตามสัญญา `AudioSettingsStore`/`AudioManager.Instance?.RefreshSettings()`/`PlayerPrefs.Save()`/`Sfx.Play2D(SfxId.UiClick|UiConfirm|UiBack|UiError)`) + `LobbyBootstrap` บน `NetworkManager` (spawn `LobbyManager` prefab เมื่อ `OnServerStarted`, ผูก `EconomyHud.SuppressGameOverPanel`) — ต่อยอดของเดิม: `DayNightCycle` เพิ่ม `ServerReset()`/`ServerSetPaused(bool)` + `NetworkVariable<int> _epoch` ให้ client adopt แบบเงียบ (`DayNightReplica.Sync`), `PlayerInventory.ServerResetForNewRound()`, ใช้ `EconomyManager.ServerRestartRun()` + `FarmManager.ServerResetFarm()` + `DungeonManager.ServerEndRun()` + `DungeonAgent.ServerTeleportTo()` + `PlayerSlots`/`DungeonRules.HomeSpawnPosition`, `EconomyInteractor` เลิกผูกปุ่ม R, `EconomyRules.GameOverMessage` ตัดบรรทัด "[R]", `EconomyHud.SuppressGameOverPanel` ซ่อนแผง game over เดิมเมื่อ lobby เป็นเจ้าของ overlay, `NetworkSession.StartHost(port, holdInLobby = false)` คงพฤติกรรมเดิมของทุกเทสต์ (legacy `StartHost(port)` → LobbyManager เริ่มที่ `Playing`, ไม่ pause) ส่วนปุ่ม Create Room เรียก `StartHost(port, true)` → เริ่มที่ `Lobby` (pause นาฬิกาวัน/คืน) — `FirstPersonController.LockCursor()/UnlockCursor()` เปิดเป็น public ให้ LobbyHud ปลดล็อกเมาส์ตอน overlay แสดง

**Tech Stack:** Unity 6000.3.30f1, URP 17.3.0, C#, Netcode for GameObjects 2.14.0 (`com.unity.netcode.gameobjects`), Unity Transport 2.6.0, Unity Input System 1.20.1, uGUI (legacy `UnityEngine.UI`) 2.0.0, Unity Test Framework 1.6.0 (PlayMode tests) — **ไม่เพิ่ม package ใหม่ ไม่แก้ asmdef**

**Spec:** `docs/superpowers/plans/2026-12-15-lobby-round-reset.md` (แผนนี้) อ่านคู่กับ scope notes `docs/plan65-lobby-notes.md` (GDD: `docs/chromademo-design.md` §5.1 ภาษี/แพ้เมื่อโดนยึดนา, §5.2 วัน/คืน, §5.8 ทำคล่าว ๆ ก่อน) และสัญญาเสียงจาก lusiO ใน `docs/plan65-lobby-notes.md` หัวข้อ "AudioSettings API contract"

**ขอบเขตแผนนี้ (Plan 6.5 เท่านั้น):**
1. Lobby UI greybox: host ปุ่ม "Create Room" (ต่อจาก `ConnectionMenu.HostButton` เดิม — เปลี่ยนแค่ label + เรียก `StartHost(port, true)` ตัว GameObject เดิมยังชื่อ `HostButton`), client ปุ่ม "Join" (flow เดิม), รายชื่อผู้เล่น 2–4 คน (`Player 1 (Host) (You)`, ...), host มีปุ่ม Start
2. Settings: แผงเสียง Master / Music / Ambience / SFX / UI ผ่าน `AudioSettingsStore` + `AudioManager.Instance?.RefreshSettings()` + `PlayerPrefs.Save()` ตอนปิด/Reset + ปุ่ม Reset to Defaults (ตั้ง 5 ค่าเป็น `Default*` — **ห้ามเรียก `AudioSettingsStore.ResetAll()`**) + เสียง UI `UiClick`/`UiConfirm`/`UiBack`/`UiError` — **ห้ามแตะ `Assets/Scripts/Audio/*` และ `Assets/Editor/AudioNetPrefabBuilder.cs`**
3. Quit Game: `NetworkSession.Leave()` (netcode shutdown) → `PlayerPrefs.Save()` → `QuitHandler` (default: `Application.Quit()` / ใน Editor `EditorApplication.isPlaying = false`) — เปิดได้ทั้งก่อนเชื่อมต่อ (MainPanel) และในห้อง (LobbyPanel)
4. GAME OVER (farm seized: debt ceiling / overdue 3) → `LobbyPhase.GameOver` overlay แสดงผล (host มีปุ่ม Return to Lobby; auto-return หลัง `LobbyRules.GameOverAutoReturnSeconds = 5f`) → ทุก peer กลับ `LobbyPhase.Lobby` → host กด Start เริ่มรอบใหม่
5. รีเซ็ตทั้งเกมตอน `ServerStartRound()`: จบ dungeon run (`ServerEndRun`) → `DayNightCycle.ServerReset()` (Day 1 / Day / day duration กลับค่า prefab / unpause / epoch++) → `EconomyManager.ServerRestartRun()` (money 40, debt 0, special 0, round 1, tax 100, due Day 3, roundPaid false, overdue 0, inDungeon false, gameOver false, farm `ServerResetFarm` = plots ว่าง + stocks 0 + seized false) → ผู้เล่นทุกคน `PlayerInventory.ServerResetForNewRound()` (items, relics, selected -1, mana/stamina/potions/bagLevel กลับค่าเริ่มต้น, sprint/timers null) → teleport กลับจุด lobby (`DungeonRules.HomeSpawnPosition`) → `_roundNumber++` → `_phase = Playing` → unpause — แทน R-key restart เดิม (`EconomyInteractor` เลิกผูกปุ่ม R; `ServerRestartRun` ยังคงอยู่และถูกใช้ต่อ)

**ไม่อยู่ในแผนนี้:** ระบบชื่อผู้เล่น/avatar/ห้องหลายห้อง/Relay/Lobby service, ฟอนต์ไทย (ดูหมายเหตุ label ด้านล่าง), การบล็อก interact ระหว่างอยู่ใน Lobby (動手ได้แต่ Start จะ reset ทิ้ง — greybox), UI HUD เต็มรูปแบบ/ศิลป์ (Plan 10), เซฟ/โหลด (Plan 9), แก้ `Assets/Scripts/Audio/*`, พฤติกรรมมอน/ต่อสู้ (Plan 7)

---

## Global Constraints

- Unity **6000.3.30f1** + URP **17.3.0** เท่านั้น; ห้ามเพิ่ม package/แก้ `Packages/manifest.json`/แก้ asmdef (`ChromaDemo.Runtime`, `ChromaDemo.PlayModeTests`) — ห้ามใช้ `Unity.Collections`; struct ใน `NetworkList` ต้อง unmanaged (`ulong` ใช้ได้) ไม่ส่ง string ผ่าน RPC
- Co-op **1–4 ผู้เล่นต่อห้อง**, host = server + client, ต่อตรง IP:port พอร์ตดีฟอลต์ **7777**; ไม่มี dedicated server/Relay
- **Server-authoritative:** `LobbyManager` เป็นเจ้าของ `NetworkVariable<LobbyPhase> _phase` (default `Lobby`), `NetworkVariable<int> _roundNumber` (default `0`), `NetworkList<ulong> _players` — write permission Server ทั้งหมด; **ไม่มี ServerRpc/ClientRpc ใด ๆ ในแผนนี้**: host UI (อยู่บน server) เรียก `LobbyManager.ServerStartRound()` / `ServerReturnToLobby()` ตรง ๆ; client UI แสดงสถานะ/ZERO อำนาจสั่ง; เมธอด `Server*` เรียกได้เฉพาะ server (ไม่ใช่ server / ยังไม่ spawn → `NotServer` / `false`)
- **Backward compatibility (สำคัญมาก — เทสต์เดิม 355 ตัวต้องผ่านไม่แก้):**
  - `NetworkSession.StartHost(ushort port)` เดิม (ไม่มี argument ที่สอง) → `StartInLobby = false` → `LobbyManager.OnNetworkSpawn` (server) ตั้ง начальное `_phase = Playing`, `_roundNumber = 1`, ไม่ pause `DayNightCycle` → พฤติกรรมของ `Coop_Test` ตอนเรียก `session.StartHost(port)` เหมือนก่อนเป๊ะ (Day ticking, ผู้เล่นเดินได้, HUDs โผล่ตามเดิม)
  - ปุ่ม "Create Room" ของ `ConnectionMenu` เรียก `session.StartHost(port, holdInLobby: true)` → `StartInLobby = true` → `LobbyManager` เริ่มที่ `Lobby` และ pause นาฬิกาวัน/คืน (`DayNightCycle.ServerSetPaused(true)`)
  - `LobbyManager.OnNetworkSpawn` server หา `NetworkSession` ด้วย `FindFirstObjectByType<NetworkSession>()`; ถ้าไม่มี (harness ของเทสต์) ถือว่าเริ่มที่ `Lobby` (`startInLobby = session == null || session.StartInLobby`)
  - `CoopSceneTests.Scene_HasConnectionMenu_AndNoStaticPlayer` ตรวจ `ConnectionCanvas/ConnectionPanel/{AddressInput,PortInput,HostButton,JoinButton,LeaveButton,StatusText}` แบบ active — **ห้ามเปลี่ยนชื่อ/ย้าย/ซ่อน objects เหล่านี้ใน scene load**; `ConnectionMenu` แก้แค่ label ของปุ่ม Host เป็น `LobbyRules.CreateRoomLabel` ("Create Room") และ `RequestHost` เรียก `session.StartHost(port, true)`
  - `EconomyRules.GameOverMessage` เปลี่ยนเฉพาะข้อความ (ตัด `\nHost press [R] to restart`) และแก้ assertion ใน `EconomyRulesTests`/`EconomyHudTests` ตาม Task 5; `EconomyInteractorTests.GameOver_BlocksInteract_AndHostPressR_RestartsRun` แก้ให้ตรงพฤติกรรมใหม่ (Task 5) — นี่คือไฟล์เทสต์เดิม的唯一ที่แก้ได้
- **ห้ามแตะไฟล์ของเพื่อนร่วมทีม:** ห้ามแก้/ย้าย/ลบทุกไฟล์ใน `Assets/Scripts/Audio/` และ `Assets/Editor/AudioNetPrefabBuilder.cs`; `Assets/Editor/CoopTestSceneBuilder.cs` มี block เสียง + เศรษฐกิจ + ไอเทม + ดันเจี้ยน — **ห้ามเขียนทับ/ลบ/สลับบรรทัดเดิมทุกบรรทัด** แผนนี้แทรก block lobby ต่อท้าย block ดันเจี้ยนเท่านั้น (หลัง `dungeonBootstrapSo.ApplyModifiedPropertiesWithoutUndo();` ก่อน `EditorSceneManager.MarkSceneDirty(scene);`) และต้องเรียก `LobbyManagerPrefabBuilder` เพื่อให้ prefab มีอยู่
- **สัญญาเสียง (lusiO) — ห้ามฝ่าฝืน:**
  - อ่าน/เขียน volume ผ่าน `AudioSettingsStore` เท่านั้น (`Master, Music, Ambience, Sfx, Ui` float 0..1; defaults `DefaultMaster 0.8`, `DefaultMusic 0.6`, `DefaultAmbience 0.5`, `DefaultSfx 0.8`, `DefaultUi 0.7`; keys `mh.audio.*`)
  - ทุกครั้งที่เปลี่ยนค่า (ทุก slider move) → `AudioSettingsStore.<X> = value` แล้ว `AudioManager.Instance?.RefreshSettings()` ทันที
  - `PlayerPrefs.Save()` ตอนปิดแผง (`Close()`) และตอน Reset to Defaults
  - Reset to Defaults = ตั้ง 5 ค่าเป็น `Default*` + `AudioManager.Instance?.RefreshSettings()` — **ห้ามเรียก `AudioSettingsStore.ResetAll()`** (test helper เท่านั้น)
  - เสียง UI: `Sfx.Play2D(SfxId.UiClick)` (เปิด Settings/ปุ่ม Quit/Create Room/Join/Leave), `Sfx.Play2D(SfxId.UiConfirm)` (Start สำเร็จ, Reset to Defaults), `Sfx.Play2D(SfxId.UiBack)` (ปิด Settings), `Sfx.Play2D(SfxId.UiError)` (Start/Return ผิดพลาด) — null-safe, cooldown จัดการใน `AudioManager` เอง
  - **ห้าม**เรียก `AudioManager.ConfigureMixer(...)`, `mixer.SetFloat(...)`, `AudioManager.TransitionToSnapshot(...)`, ห้ามใช้ setter `AudioManager.<Group>Volume` แทน `AudioSettingsStore`; ห้ามสร้าง/ทำลาย `AudioManager`/`AudioListener` เพิ่ม; Settings เป็น local-only ต่อเครื่อง ไม่ sync ผ่านเน็ต
- **ตัวเลข/ข้อความ/ชื่อที่ pin (ทั้งหมดอยู่ที่ `LobbyRules` หรือ const บนคลาส UI):**
  - `LobbyPhase : byte { Lobby = 0, Playing = 1, GameOver = 2 }`; `LobbyActionResult : byte { Ok = 0, NotServer = 1, NotInLobby = 2, MissingManagers = 3 }`
  - `LobbyRules.HostClientId = 0UL`, `MaxPlayers = ConnectionApprovalPolicy.MaxPlayers` (=4), `GameOverAutoReturnSeconds = 5f`, `VolumeChannelCount = 5`, `VolumeLabels = { "Master", "Music", "Ambience", "SFX", "UI" }`
  - Labels (ภาษาอังกฤษ — **เหตุผล:** ฟอนต์ `LegacyRuntime.ttf` ที่ใช้ทุก HUD ไม่มี glyph ไทย ข้อความไทยจะกลายเป็นกล่อง; ดูคำถามท้ายแผน): `CreateRoomLabel = "Create Room"` (ตรงกับชื่อใน scope notes), `JoinLabel = "Join"`, `LeaveLabel = "Leave"`, `SettingsLabel = "Settings"`, `QuitLabel = "Quit Game"`, `StartLabel = "Start"`, `ReturnToLobbyLabel = "Return to Lobby"`, `SettingsTitleText = "Audio Settings"`, `ResetDefaultsLabel = "Reset to Defaults"`, `CloseLabel = "Close"`, `MainTitleText = "MIDNIGHT HARVEST"`, `LobbyTitleText = "LOBBY"`, `WaitingForHostText = "Waiting for host to start..."`, `HostReadyHintText = "Press Start when everyone is ready."`, `GameOverReturningText = "Returning to Lobby..."`, `GameOverHostHintText = "Press Return to Lobby to continue."`, `PlayerListEmptyText = "No players in room."`
  - ข้อความ format (`CultureInfo.InvariantCulture` ทุกอัน): `FormatPlayerLine(index, isHost, isLocal)` → `"Player {index+1}"` + `" (Host)"` ถ้า isHost + `" (You)"` ถ้า isLocal (index < 0 → 1); `FormatPlayerList(clientIds, localClientId)` → null/ว่าง → `PlayerListEmptyText`, ไม่งั้นต่อบรรทัดด้วย `"\n"` (isHost = id == 0, isLocal = id == localClientId); `FormatLobbyStatus(playerCount, isHost)` → `"Players: {clamp(count,0,4)}/4 - "` + (isHost ? `HostReadyHintText` : `WaitingForHostText`); `FormatGameOverTitle(reason)` → `DebtCeiling` = `"GAME OVER - Farm seized (debt limit reached)"`, `OverdueRounds` = `"GAME OVER - Farm seized (tax overdue)"`, อื่น ๆ `""`; `FormatGameOverCountdown(seconds)` → `"Returning to Lobby in {max(0,seconds):0.0}s"`; `FormatVolumePercent(value)` → `RoundToInt(clamp01(value)*100) + "%"` (เช่น `"80%"`, `"50%"`)
  - `LobbyRules.GetChannelVolume(int channel)` → 0 Master, 1 Music, 2 Ambience, 3 SFX, 4 UI จาก `AudioSettingsStore`; นอกช่วง → `0f`; `SetChannelVolume(int channel, float value)` → clamp01 เขียน `AudioSettingsStore.<X>`; นอกช่วง → no-op; `ResetChannelVolumesToDefaults()` → ตั้ง 5 ค่าเป็น `Default*` (ไม่แตะ `CountdownTickEnabled`)
  - `LobbyRules.LobbySpawnPosition(index) = DungeonRules.HomeSpawnPosition(index)`, `LobbySpawnYaw(index) = DungeonRules.HomeSpawnYaw(index)`
  - `LobbyManager.GetPlayer(index)` → `_players[index]` ถ้าอยู่ในช่วง, ไม่งั้น `ulong.MaxValue`; `TryGetPlayer`? ไม่อยู่ในแผน (ใช้ `GetPlayer`/`PlayerCount`/`ContainsPlayer`)
- **ข้อความ GAME OVER ใหม่:** `EconomyRules.GameOverMessage(DebtCeiling)` = `"GAME OVER - Farm seized (debt limit reached)"`, `(OverdueRounds)` = `"GAME OVER - Farm seized (tax overdue)"` (ไม่มีบรรทัด `[R]`)
- **Reset order (server, ใน `ServerStartRound`) — ห้ามสลับ:** validate ก่อน → `dungeon?.ServerEndRun()` → `cycle.ServerReset()` → (ถ้า `economy.BoundCycle != cycle` → `economy.BindCycle(cycle)`) → `economy.ServerRestartRun()` → ผู้เล่นทุกคน (เรียง `ConnectedClientsIds` ascending, เฉพาะที่มี `PlayerObject != null`, นับ index เฉพาะคนที่ teleport จริง) `PlayerInventory.ServerResetForNewRound()` + `DungeonAgent.ServerTeleportTo(LobbySpawnPosition(i), LobbySpawnYaw(i))` → `_roundNumber++` → `_phase = Playing` → `cycle.ServerSetPaused(false)` → fire `RoundStarted`
- **เครื่องมือ/เครื่อง:** RAM 16GB — ก่อน rebuild prefab/ฉาก หรือรันเทสต์ ให้ตรวจ `unity status` ว่า Editor ว่าง (โหมด Play หยุดอยู่, ฉากไม่ dirty/บันทึกแล้ว) และห้ามเปิด Unity instance ซ้อน; ใช้ `unity status/open/command/capture`; คำสั่ง `unity test --mode PlayMode --filter <class> -o TestResults/<ชื่อ>.xml` ใช้ได้เมื่อไม่มี Editor อื่นเปิดโปรเจกต์เดียวกัน
- **เครื่องนี้ไม่มี git** — ข้ามขั้น "Commit" ในทุก task; ก่อนเริ่ม Task 1 ให้สำรอง `Assets/`, `Packages/`, `ProjectSettings/` ไปที่ `Backups/2026-12-15-pre-lobby/` (root ของโปรเจกต์ นอก `Assets`; ถ้ามีอยู่แล้วให้ข้าม)
- Namespace: runtime = `ChromaDemo`, tests = `ChromaDemo.Tests`, editor builders = `ChromaDemo.EditorTools`; ไฟล์ runtime ใหม่อยู่ใน `Assets/Scripts/Lobby/`, editor ใหม่อยู่ใน `Assets/Editor/`
- UI ใช้ legacy uGUI (`Text`/`Button`/`Slider`/`Image`) ฟอนต์ `Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")` ตัวหนังสือสีขาว; `LobbyHud` ไม่สร้าง `EventSystem` ใน `Awake` (ConnectionMenu สร้าง `ConnectionEventSystem` ไว้แล้ว) — สร้างเฉพาะใน `Start` ถ้า `FindFirstObjectByType<EventSystem>() == null`; ใช้ `Time.deltaTime` ตามสไตล์เดิม; ตัวเลขทุกอัน `CultureInfo.InvariantCulture`
- ทุกชื่อคลาส/เมธอด/ค่า/ชื่อ GameObject/ข้อความ/ชื่อ prefab/ชื่อ path ในแผนนี้ให้ใช้ตามแผนตรงตัว (tests ค้นหาด้วยชื่อ/ตรวจค่าตามนั้น)
- หลังจบแผนนี้คาดหวัง **passed ทั้งหมด 0 failed** — เทสต์เดิม 355 + ใหม่ 30 = **385** (Task 1: 4, Task 2: 3, Task 3: 2, Task 4: 7, Task 5: +1 ใน `EconomyHudTests` และแก้ 3 ไฟล์เทสต์เดิมตามระบุ, Task 6: 4, Task 7: 5, Task 8: 4) — ตัวเลขรวมต้องไม่น้อยกว่า 355 + 30

## Review Focus

1. **ลำดับ reset และกันเริ่มซ้อน/Started ครึ่งทาง** — `ServerStartRound` ต้อง validate (`IsSpawned && IsServer` → `NotServer`; `Phase != Lobby` → `NotInLobby`; cycle/economy ไม่ spawned → `MissingManagers`) **ก่อน**แก้ state ใด ๆ; เรียกซ้ำระหว่าง `Playing` ต้องได้ `NotInLobby` และไม่รีเซ็ตซ้ำ; หลัง Start สำเร็จต้องได้เงิน 40 / หนี้ 0 / special 0 / รอบ 1 / ภาษี 100 due Day 3 / roundPaid false / overdue 0 / inDungeon false / gameOver false / แปลงว่างทุกแปลง + seeds/fert/rice 0 + seized false / Day 1 Day + duration 210 + unpaused + ResetEpoch เพิ่ม / inventory ว่าง+mana 100+stamina 100+potions 0+bag 0+relic 0 / ผู้เล่นกลับจุด lobby → `LobbyManagerHostTests.Host_StartRound_ResetsAllGameState_AndTeleportsPlayers`, `Host_StartRound_RejectsWrongPhase_AndMissingManagers`, `LobbySceneTests.Host_CreateRoom_PausesDay_StartResetsDirtyState_GameOverReturnsToLobby_StartAgain`
2. **GameOver ระหว่างคืนที่มี dungeon run อยู่ + auto-return/confirm ซ้ำ** — เมื่อ economy เข้า GameOver ระหว่าง `Playing` (แม้ dungeon กำลัง active / ผู้เล่นอยู่ในดัน): ต้อง `DungeonManager.ServerEndRun()` (despawn run, ล้าง players/relics, `InDungeon=false`), teleport ทุกคนกลับจุด lobby, pause นาฬิกาวัน, เปลี่ยน `Phase = GameOver` ครั้งเดียว, ยิง `GameOverShown` ครั้งเดียว; auto-return ครบ `AutoReturnSeconds` → `Phase = Lobby` (economy ยัง gameOver/seized จนกว่า Start) นาฬิกายัง pause; host กด Return to Lobby ได้ทันที (เรียกซ้ำ/second ครั้ง → false) และ Start หลังกลับ lobby ต้องได้รอบใหม่สะอาด (`RoundNumber` = 2) → `LobbyManagerHostTests.Host_GameOver_EndsDungeon_PausesDay_AutoReturns_ThenStartNewRound`, `Host_ReturnToLobby_ConfirmWorksImmediately_OnlyInGameOver`, `LobbySceneTests.Host_CreateRoom_..._StartAgain`
3. **Legacy flow และเทสต์เดิมไม่พัง** — `session.StartHost(port)` (1 arg) ใน `Coop_Test` ต้องได้ `LobbyManager.Phase == Playing`, `RoundNumber == 1`, นาฬิกาไม่ paused, LobbyPanel/GameOverPanel ซ่อน, ผู้เล่นเดิน/Year HUD/ดันเจี้ยนทำงานเหมือนเดิม; ปุ่ม Create Room (`StartHost(port, true)`) → `Lobby` + pause; `ConnectionCanvas/ConnectionPanel/*` ยังอยู่ครบที่ scene load; ปุ่ม R ไม่ restart อีกและ `EconomyRules.GameOverMessage` ไม่มี `[R]`; `EconomyHud` ปกติ (ไม่ผูก lobby) ยังแสดงแผง game over เดิม → `LobbySceneTests.Host_LegacyStartHost_SkipsLobby_StartsInPlaying`, `Scene_HasLobbyWiring_WithoutHost`, `CoopSceneTests` (เดิม), `EconomyInteractorTests.GameOver_BlocksInteract_AndRKey_DoesNotRestart`, `EconomyHudTests.SuppressGameOverPanel_HidesPanel_AndRestoresWhenCleared` + รันเทสต์ scene เดิมทั้งชุด (Task 8 Step 6)
4. **client เห็นการ reset แบบเงียบและไม่ย้อนเสียง/บรรยากาศ** — `DayNightCycle.ServerReset()` ไม่ยิง `PhaseChanged`; `DayNightReplica.Sync` เห็น epoch เปลี่ยน → `Adopt` เงียบ (ไม่คืน DayNightChange) และเมื่อ paused ต้องไม่ advance remaining; บน host เอง `StateReset` event ทำให้ `DayNightAtmosphere.SnapTo(Day)` (blend = 1) โดยไม่ดังระฆัง (`DayNightBell.PlayCount` ไม่เพิ่ม) และ HUD แสดง Day 1 03:30; client อ่าน `_phase` เปลี่ยน Lobby→Playing→GameOver→Lobby ผ่าน `LobbyHud` โดย Start/Return button เป็นของ host เท่านั้น → `DayNightResetTests.Host_ServerReset_RestoresDay1_FullDuration_Unpauses_AndBumpsEpoch`, `Host_ServerSetPaused_StopsCountdown_AndSnapsAtmosphereWithoutBell`, `Replica_Sync_SilentAdoptOnEpochChange_PauseAndNormalTransitions`, `LobbyWithHud_...` ใน Task 7 + ตรวจ 2 อินสแตนซ์ (Task 8 Step 7)
5. **Settings/Quit ทำตามสัญญาเสียงและออก netcode สะอาด** — slider ทุกตัวเขียน `AudioSettingsStore` + เรียก `RefreshSettings` (เห็นผลที่ `AudioManager.Instance.<X>Volume` ทันที), Reset to Defaults ตั้งค่า default ครบและ keys ยังอยู่ใน PlayerPrefs (`HasKey == true` — พิสูจน์ว่าไม่เรียก `ResetAll`), ไม่เรียก `ConfigureMixer`/`SetFloat`/`TransitionToSnapshot`, ปิดแผงเล่น `UiBack` + `PlayerPrefs.Save`, Reset เล่น `UiConfirm`; Quit ต้อง `session.Leave()` (IsActive false, Status = `Disconnected`) ก่อนเรียก `QuitHandler` (และใน PlayMode เทสต์ห้ามเรียก default handler โดยไม่ inject), ทำงานได้ทั้งก่อนเชื่อมต่อและในห้อง; cursor ถูกปลดล็อกตอน overlay แสดง → `LobbyRulesTests.VolumeChannels_...`, `AudioSettingsPanelTests` ทั้ง 4 methods, `LobbyHudTests.Hud_SettingsSliders_...`, `Hud_Quit_LeavesSession_ThenInvokesHandler`, `Scene` test `Host_QuitGame_...`

## จุดต่อยอดกับ Plan 7–10 (ออกแบบไว้ในแผนนี้แล้ว)

- **Plan 7 — มอน/ต่อสู้/ตาย-ไวป์:** ไวป์ (ทุกคน `Dead`) ควรเรียกเส้นทาง GameOver เดียวกัน: เพิ่ม `GameOverReason.Wipe` (หรือ enum แยก) + ให้ `LobbyManager` รับรู้ผ่าน event/method เดิม (`EnterGameOver`) — `LobbyRules.FormatGameOverTitle` เพิ่ม case; การ reset ผ่าน `ServerStartRound` ครอบคลุม inventory/dungeon อยู่แล้ว
- **Plan 9 — เซฟ/โหลด:** `LobbyManager` เป็นเจ้าของ `_roundNumber`; state ถาวรต่อเซฟยังอยู่ที่ economy/inventory เหมือนเดิม; lobby/local settings (`PlayerPrefs`) เป็นของแต่ละเครื่อง
- **Plan 10 — HUD เต็ม/ศิลป์/เสียง/สมดุล:** เปลี่ยน label เป็นไทย + เพิ่มฟอนต์ไทยใน `LobbyRules`/`LobbyHud`/`AudioSettingsPanel`; แทน greybox panel ด้วย artwork; เพิ่มเสียง hover/game over/round start ผ่าน `LobbyManager.RoundStarted`/`GameOverShown`/`PhaseChanged`; บล็อกการ interact ของ farm/economy ระหว่าง `Lobby` ถ้าต้องการ

## ข้อเสนอประสานทีม (แจ้ง lusiO / Dr.animal)

- **lusiO (เสียง):**
  - แผนนี้ใช้ contract ตาม `docs/plan65-lobby-notes.md` เป๊ะ: `AudioSettingsStore.<Master|Music|Ambience|Sfx|Ui>` + `AudioSettingsStore.Default*`, `AudioManager.Instance?.RefreshSettings()`, `PlayerPrefs.Save()` ตอน `Close()`/`ResetToDefaults()`, `Sfx.Play2D(SfxId.UiClick|UiConfirm|UiBack|UiError)`; **ไม่แตะ `Assets/Scripts/Audio/*` และ `AudioNetPrefabBuilder.cs`**; ไม่เรียก `ResetAll()`/`ConfigureMixer`/`SetFloat`/`TransitionToSnapshot`; ไม่สร้าง/ทำลาย `AudioManager`
  - จุดที่อยากให้ยืนยัน: (ก) เปิด Settings ใช้ `UiClick` ตาม contract ("open/close panel") และปิดใช้ `UiBack` (ไม่ใช้ `UiPanelOpen`/`UiPanelClose`) — ถ้าต้องการให้ใช้ `UiPanelOpen`/`UiPanelClose` แทน แก้ได้ที่ `AudioSettingsPanel.Open()/Close()` ที่เดียว; (ข) ปุ่ม Reset to Defaults ใช้ `UiConfirm`; (ค) ยังไม่ทำ checkbox `CountdownTickEnabled` ในแผงนี้ (API พร้อมแล้ว เพิ่มได้ทีหลังเป็นแถวที่ 6)
  - `DayNightCycle.ServerReset()` ยิง event ใหม่ `StateReset` (ไม่ยิง `PhaseChanged`) และ client รับ reset แบบเงียบผ่าน `_epoch` — ถ้า `AudioDirector` อยากเล่นเสียงเริ่มรอบ/ปรับ snapshot ตอนรีเซ็ต ให้ subscribe `LobbyManager.RoundStarted` / `LobbyManager.GameOverShown` / `DayNightCycle.StateReset`; `LobbyManager` spawn เป็น NetworkObject แบบเดียวกับ `DayNightCycle`/`DungeonManager` (ผูกใน `AudioDirector` ได้ผ่าน `FindFirstObjectByType<LobbyManager>()`)
  - `LobbyBootstrap` ตั้ง `EconomyHud.SuppressGameOverPanel = true` ระหว่างมี lobby เพื่อไม่ให้แผง game over เดิมซ้อนกับ overlay ใหม่; ข้อความ `EconomyRules.GameOverMessage` เปลี่ยนเป็นไม่มี `[R]` (Task 5)
- **Dr.animal (environment/prefab):**
  - ไม่แตะ environment/วัสดุ/ห้องดันเจี้ยน; `CoopTestSceneBuilder.cs` แทรก block lobby ต่อท้าย block ดันเจี้ยนโดยคงทุกบรรทัดเดิม — ถ้าแก้ builder ภายหลังขอให้คง block เดิมและ block lobby เช่นกัน
  - HUD เดิม (`DayNightHud`/`FarmHud`/`EconomyHud`/`PlayerHud`/`DungeonHud`) ยังโผล่ตอนเชื่อมต่อเหมือนเดิม; ตอน `Lobby` มี overlay `LobbyCanvas` ของ `LobbyHud` ซ้อนกลางจอ (greybox สีทึบ) และนาฬิกาวัน/คืน pause — `DayNightAtmosphere` ได้ handler `StateReset` → snap กลับ Day โดยไม่ผ่าน transition
  - `EconomyHud` เพิ่ม property `SuppressGameOverPanel` (default false) — ไม่กระทบ layout เดิม

## File Structure (Plan 6.5)

**สร้างใหม่ — runtime (`Assets/Scripts/Lobby/`)**
- `LobbyTypes.cs` — `enum LobbyPhase : byte { Lobby = 0, Playing = 1, GameOver = 2 }`, `enum LobbyActionResult : byte { Ok = 0, NotServer = 1, NotInLobby = 2, MissingManagers = 3 }`
- `LobbyRules.cs` — static ล้วน: ค่าคงที่/ข้อความ/labels/format, `GetChannelVolume`/`SetChannelVolume`/`ResetChannelVolumesToDefaults` (map ไป `AudioSettingsStore`), `LobbySpawnPosition`/`LobbySpawnYaw`
- `LobbyManager.cs` — `NetworkBehaviour` server-authoritative (`_phase`, `_roundNumber`, `_players`; bind cycle/economy/dungeon แบบ lazy ใน `Update` เหมือน manager อื่น), `ServerStartRound()`, `ServerReturnToLobby()`, events `PhaseChanged`/`RoundStarted`/`GameOverShown`, `ConfigureServer`, `[ContextMenu("DEV: Force Game Over (host)")]` สำหรับตรวจมือ
- `LobbyBootstrap.cs` — `MonoBehaviour` บน `NetworkManager` (แบบเดียวกับ `DungeonBootstrap`): spawn `LobbyManager` prefab เมื่อ `OnServerStarted`, find/unbind, ตั้ง/คืน `EconomyHud.SuppressGameOverPanel`
- `AudioSettingsPanel.cs` — `MonoBehaviour` สร้าง `SettingsPanel` (title, 5 rows label+slider+value, Reset to Defaults, Close) ใต้ transform ของตัวเอง; `Open/Close/ResetToDefaults/ApplyChannel`, `IsOpen`, events `Opened/Closed`
- `LobbyHud.cs` — `MonoBehaviour` สร้าง `LobbyCanvas` (`MainPanel`, `LobbyPanel`, `GameOverPanel`, `SettingsRoot` ที่ประกอบ `AudioSettingsPanel`), bind `LobbyManager` อัตโนมัติจาก `FindObjectsByType`, จัดการ cursor ผ่าน `FirstPersonController.UnlockCursor()/LockCursor()`, `QuitHandler`

**สร้างใหม่ — editor (`Assets/Editor/`)**
- `LobbyManagerPrefabBuilder.cs` — `Assets/Resources/Network/LobbyManager.prefab` (`NetworkObject` + `LobbyManager`), เมนู `ChromaDemo/Lobby/Rebuild LobbyManager Prefab`

**สร้างใหม่ — generated by builders**
- `Assets/Resources/Network/LobbyManager.prefab`
- `Assets/Scenes/Coop_Test.unity` (rebuild — เพิ่ม `LobbyHud`, `LobbyBootstrap` บน `NetworkManager`, ลงทะเบียน prefab `LobbyManager`; **คง block เสียง + เศรษฐกิจ + ไอเทม + ดันเจี้ยน และของเดิมทุกบรรทัด**)

**แก้ไข — runtime**
- `Assets/Scripts/Network/NetworkSession.cs` — `StartInLobby` property + `StartHost(ushort port, bool holdInLobby = false)`
- `Assets/Scripts/Network/ConnectionMenu.cs` — Host label → `LobbyRules.CreateRoomLabel`; `RequestHost` → `session.StartHost(port, true)` (คง GameObject names/flow ทั้งหมด)
- `Assets/Scripts/Player/FirstPersonController.cs` — `LockCursor()`/`UnlockCursor()` เปลี่ยนจาก private เป็น public ( comportamento เดิม)
- `Assets/Scripts/DayNight/DayNightCycle.cs` — `_epoch`, `_paused`, `ResetEpoch`, `IsPaused`, `StateReset`, `ServerReset()`, `ServerSetPaused(bool)`, UpdateServer pause gate, UpdateClient ใช้ `DayNightReplica.Sync`
- `Assets/Scripts/DayNight/DayNightReplica.cs` — เพิ่ม `Epoch` + `Sync(epoch, dayNumber, phase, remainingSeconds, deltaTime, paused)` (ของเดิม `Adopt/Apply/Advance` คงไว้ทั้งหมด)
- `Assets/Scripts/DayNight/DayNightAtmosphere.cs` — subscribe/unsubscribe `DayNightCycle.StateReset` → `SnapTo(cycle.CurrentPhase)`
- `Assets/Scripts/Items/PlayerInventory.cs` — `ServerResetForNewRound()` + private `ResetToStartingState()` (ใช้ทั้ง `OnNetworkSpawn` และ reset)
- `Assets/Scripts/Economy/EconomyRules.cs` — `GameOverMessage` ตัดบรรทัด `[R]`
- `Assets/Scripts/Economy/EconomyHud.cs` — เพิ่ม `public bool SuppressGameOverPanel { get; set; }` (default false); `Refresh` เคารพ flag
- `Assets/Scripts/Economy/EconomyInteractor.cs` — ลบ `_restartAction` (ปุ่ม R) และ block restart ใน `Update`; อัปเดต doc comment

**แก้ไข — editor**
- `Assets/Editor/CoopTestSceneBuilder.cs` — แทรก block lobby ต่อท้าย block ดันเจี้ยน (บรรทัดเดิมทุกบรรทัดคงไว้)

**Tests (`Assets/Tests/PlayMode/`)**
- Task 1: `LobbyRulesTests.cs` (4 methods)
- Task 2: `DayNightResetTests.cs` (3 methods) — พอร์ต 47931
- Task 3: `PlayerInventoryResetTests.cs` (2 methods) — พอร์ต 47932
- Task 4: `LobbyManagerHostTests.cs` (7 methods) — พอร์ต 47933
- Task 5: แก้ `EconomyRulesTests.cs`, `EconomyHudTests.cs` (+1 method), `EconomyInteractorTests.cs`
- Task 6: `AudioSettingsPanelTests.cs` (4 methods)
- Task 7: `LobbyHudTests.cs` (5 methods) — พอร์ต 47934
- Task 8: `LobbySceneTests.cs` (4 methods) — พอร์ต 47935
- รวมใหม่ **30 methods**

---

### Task 1: กติกา/ข้อความ/แผนที่ช่องเสียง — `LobbyTypes` + `LobbyRules` (C# ล้วน)

**Files:**
- Create: `Assets/Scripts/Lobby/LobbyTypes.cs`, `Assets/Scripts/Lobby/LobbyRules.cs`
- Test: `Assets/Tests/PlayMode/LobbyRulesTests.cs`

**Interfaces:**
- Consumes: `ConnectionApprovalPolicy.MaxPlayers` (Plan 1), `AudioSettingsStore` + `Default*` (lusiO, `Assets/Scripts/Audio/AudioSettingsStore.cs` — อ่านอย่างเดียว), `GameOverReason` (`EconomyTypes.cs`), `DungeonRules.HomeSpawnPosition/HomeSpawnYaw` (Plan 6)
- Produces:
  - `ChromaDemo.LobbyPhase : byte` — `Lobby = 0`, `Playing = 1`, `GameOver = 2`
  - `ChromaDemo.LobbyActionResult : byte` — `Ok = 0`, `NotServer = 1`, `NotInLobby = 2`, `MissingManagers = 3`
  - `ChromaDemo.LobbyRules` (`public static class`):
    - constants: `HostClientId = 0UL`, `MaxPlayers = ConnectionApprovalPolicy.MaxPlayers`, `GameOverAutoReturnSeconds = 5f`, `VolumeChannelCount = 5`, `InvalidClientId = ulong.MaxValue`, labels/text ตาม Global Constraints (`CreateRoomLabel`, `JoinLabel`, `LeaveLabel`, `SettingsLabel`, `QuitLabel`, `StartLabel`, `ReturnToLobbyLabel`, `SettingsTitleText`, `ResetDefaultsLabel`, `CloseLabel`, `MainTitleText`, `LobbyTitleText`, `WaitingForHostText`, `HostReadyHintText`, `GameOverReturningText`, `GameOverHostHintText`, `PlayerListEmptyText`)
    - `public static readonly string[] VolumeLabels` = `{ "Master", "Music", "Ambience", "SFX", "UI" }`
    - `public static string FormatPlayerLine(int index, bool isHost, bool isLocal)`
    - `public static string FormatPlayerList(IReadOnlyList<ulong> clientIds, ulong localClientId)`
    - `public static string FormatLobbyStatus(int playerCount, bool isHost)`
    - `public static string FormatGameOverTitle(GameOverReason reason)`
    - `public static string FormatGameOverCountdown(float secondsRemaining)`
    - `public static string FormatVolumePercent(float value)`
    - `public static Vector3 LobbySpawnPosition(int index)` · `public static float LobbySpawnYaw(int index)`
    - `public static float GetChannelVolume(int channel)` · `public static void SetChannelVolume(int channel, float value)` · `public static void ResetChannelVolumesToDefaults()`

- [ ] **Step 1: เขียนเทสต์ที่ยังไม่ผ่าน — `Assets/Tests/PlayMode/LobbyRulesTests.cs`**

```csharp
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace ChromaDemo.Tests
{
    public class LobbyRulesTests
    {
        [TearDown]
        public void TearDown()
        {
            AudioSettingsStore.ResetAll();
            PlayerPrefs.Save();
        }

        [Test]
        public void Labels_And_Constants_MatchPinnedValues()
        {
            Assert.AreEqual(0UL, LobbyRules.HostClientId);
            Assert.AreEqual(4, LobbyRules.MaxPlayers);
            Assert.AreEqual(5, LobbyRules.VolumeChannelCount);
            Assert.AreEqual(5f, LobbyRules.GameOverAutoReturnSeconds, 0.0001f);
            Assert.AreEqual(ulong.MaxValue, LobbyRules.InvalidClientId);
            Assert.AreEqual("Create Room", LobbyRules.CreateRoomLabel);
            Assert.AreEqual("Settings", LobbyRules.SettingsLabel);
            Assert.AreEqual("Quit Game", LobbyRules.QuitLabel);
            Assert.AreEqual("Start", LobbyRules.StartLabel);
            Assert.AreEqual("Return to Lobby", LobbyRules.ReturnToLobbyLabel);
            CollectionAssert.AreEqual(new[] { "Master", "Music", "Ambience", "SFX", "UI" }, LobbyRules.VolumeLabels);
            Assert.AreEqual((byte)0, (byte)LobbyPhase.Lobby);
            Assert.AreEqual((byte)1, (byte)LobbyPhase.Playing);
            Assert.AreEqual((byte)2, (byte)LobbyPhase.GameOver);
            Assert.AreEqual((byte)0, (byte)LobbyActionResult.Ok);
            Assert.AreEqual((byte)1, (byte)LobbyActionResult.NotServer);
            Assert.AreEqual((byte)2, (byte)LobbyActionResult.NotInLobby);
            Assert.AreEqual((byte)3, (byte)LobbyActionResult.MissingManagers);
        }

        [Test]
        public void FormatPlayerLine_And_PlayerList()
        {
            Assert.AreEqual("Player 1 (Host) (You)", LobbyRules.FormatPlayerLine(0, true, true));
            Assert.AreEqual("Player 2", LobbyRules.FormatPlayerLine(1, false, false));
            Assert.AreEqual("Player 3 (You)", LobbyRules.FormatPlayerLine(2, false, true));
            Assert.AreEqual("Player 1 (Host)", LobbyRules.FormatPlayerLine(-3, true, false));

            Assert.AreEqual(LobbyRules.PlayerListEmptyText, LobbyRules.FormatPlayerList(null, 0));
            Assert.AreEqual(LobbyRules.PlayerListEmptyText, LobbyRules.FormatPlayerList(new List<ulong>(), 0));
            var ids = new List<ulong> { 0UL, 3UL };
            Assert.AreEqual("Player 1 (Host) (You)\nPlayer 2 (You)", LobbyRules.FormatPlayerList(ids, 0));
            Assert.AreEqual("Player 1 (Host)\nPlayer 2", LobbyRules.FormatPlayerList(ids, 3));
            Assert.AreEqual("Player 1 (Host)\nPlayer 2", LobbyRules.FormatPlayerList(ids, 9));
        }

        [Test]
        public void FormatLobbyStatus_GameOverTitle_And_Countdown()
        {
            Assert.AreEqual("Players: 1/4 - Press Start when everyone is ready.", LobbyRules.FormatLobbyStatus(1, true));
            Assert.AreEqual("Players: 2/4 - Waiting for host to start...", LobbyRules.FormatLobbyStatus(2, false));
            Assert.AreEqual("Players: 0/4 - Waiting for host to start...", LobbyRules.FormatLobbyStatus(-5, false));
            Assert.AreEqual("Players: 4/4 - Press Start when everyone is ready.", LobbyRules.FormatLobbyStatus(99, true));

            Assert.AreEqual("GAME OVER - Farm seized (debt limit reached)", LobbyRules.FormatGameOverTitle(GameOverReason.DebtCeiling));
            Assert.AreEqual("GAME OVER - Farm seized (tax overdue)", LobbyRules.FormatGameOverTitle(GameOverReason.OverdueRounds));
            Assert.AreEqual("", LobbyRules.FormatGameOverTitle(GameOverReason.None));
            Assert.IsFalse(LobbyRules.FormatGameOverTitle(GameOverReason.OverdueRounds).Contains("[R]"));

            Assert.AreEqual("Returning to Lobby in 4.9s", LobbyRules.FormatGameOverCountdown(4.94f));
            Assert.AreEqual("Returning to Lobby in 0.0s", LobbyRules.FormatGameOverCountdown(-2f));
            Assert.AreEqual("Returning to Lobby in 0.0s", LobbyRules.FormatGameOverCountdown(float.NaN));

            Assert.AreEqual("80%", LobbyRules.FormatVolumePercent(0.8f));
            Assert.AreEqual("50%", LobbyRules.FormatVolumePercent(0.5f));
            Assert.AreEqual("100%", LobbyRules.FormatVolumePercent(2f));
            Assert.AreEqual("0%", LobbyRules.FormatVolumePercent(-1f));

            Assert.AreEqual(PlayerSlots.SpawnPosition(0), LobbyRules.LobbySpawnPosition(0));
            Assert.AreEqual(PlayerSlots.SpawnPosition(2), LobbyRules.LobbySpawnPosition(2));
            Assert.AreEqual(PlayerSlots.SpawnPosition(1).x, LobbyRules.LobbySpawnPosition(1).x, 0.0001f);
            Assert.AreEqual(PlayerSlots.SpawnRotation(0).eulerAngles.y, LobbyRules.LobbySpawnYaw(0), 0.001f);
            Assert.AreEqual(PlayerSlots.SpawnRotation(3).eulerAngles.y, LobbyRules.LobbySpawnYaw(3), 0.001f);
        }

        [Test]
        public void VolumeChannels_ReadWriteDefaults_And_KeepCountdownTickUntouched()
        {
            AudioSettingsStore.ResetAll();
            AudioSettingsStore.CountdownTickEnabled = false;
            Assert.AreEqual(AudioSettingsStore.DefaultMaster, LobbyRules.GetChannelVolume(0), 0.0001f);
            Assert.AreEqual(AudioSettingsStore.DefaultMusic, LobbyRules.GetChannelVolume(1), 0.0001f);
            Assert.AreEqual(AudioSettingsStore.DefaultAmbience, LobbyRules.GetChannelVolume(2), 0.0001f);
            Assert.AreEqual(AudioSettingsStore.DefaultSfx, LobbyRules.GetChannelVolume(3), 0.0001f);
            Assert.AreEqual(AudioSettingsStore.DefaultUi, LobbyRules.GetChannelVolume(4), 0.0001f);
            Assert.AreEqual(0f, LobbyRules.GetChannelVolume(-1), 0.0001f);
            Assert.AreEqual(0f, LobbyRules.GetChannelVolume(5), 0.0001f);

            LobbyRules.SetChannelVolume(0, 0.25f);
            LobbyRules.SetChannelVolume(1, 1.7f);
            LobbyRules.SetChannelVolume(2, -0.5f);
            LobbyRules.SetChannelVolume(3, 0.4f);
            LobbyRules.SetChannelVolume(4, 0f);
            LobbyRules.SetChannelVolume(5, 0.9f); // out of range: ignored
            Assert.AreEqual(0.25f, AudioSettingsStore.Master, 0.0001f);
            Assert.AreEqual(1f, AudioSettingsStore.Music, 0.0001f);
            Assert.AreEqual(0f, AudioSettingsStore.Ambience, 0.0001f);
            Assert.AreEqual(0.4f, AudioSettingsStore.Sfx, 0.0001f);
            Assert.AreEqual(0f, AudioSettingsStore.Ui, 0.0001f);
            Assert.IsFalse(AudioSettingsStore.CountdownTickEnabled, "Volume helpers must not touch CountdownTick.");

            LobbyRules.ResetChannelVolumesToDefaults();
            Assert.AreEqual(AudioSettingsStore.DefaultMaster, AudioSettingsStore.Master, 0.0001f);
            Assert.AreEqual(AudioSettingsStore.DefaultMusic, AudioSettingsStore.Music, 0.0001f);
            Assert.AreEqual(AudioSettingsStore.DefaultAmbience, AudioSettingsStore.Ambience, 0.0001f);
            Assert.AreEqual(AudioSettingsStore.DefaultSfx, AudioSettingsStore.Sfx, 0.0001f);
            Assert.AreEqual(AudioSettingsStore.DefaultUi, AudioSettingsStore.Ui, 0.0001f);
            Assert.IsTrue(PlayerPrefs.HasKey(AudioSettingsStore.MasterKey), "Reset uses setters (keys stay present), not ResetAll.");
            Assert.IsTrue(PlayerPrefs.HasKey(AudioSettingsStore.UiKey));
            Assert.IsFalse(AudioSettingsStore.CountdownTickEnabled);
        }
    }
}
```

- [ ] **Step 2: รันให้失敗ก่อน**

ตรวจ `unity status` ว่า Editor ว่าง → Run: `unity test --mode PlayMode --filter ChromaDemo.Tests.LobbyRulesTests -o TestResults/lobby-rules-fail.xml`
Expected: FAIL — `LobbyRules`/`LobbyPhase`/`LobbyActionResult` ไม่มี (compile error)

- [ ] **Step 3: Implement `LobbyTypes.cs` + `LobbyRules.cs`**

`LobbyTypes.cs`: ประกาศ enum ตาม Interfaces ข้างบน (ไม่ต้องใช้ `using`) `LobbyRules.cs`: ใช้ `System`, `System.Collections.Generic`, `System.Globalization`, `UnityEngine`; format ทุกตัวใช้ `CultureInfo.InvariantCulture`; `FormatGameOverTitle` ตรงกับข้อความใน Global Constraints; `FormatGameOverCountdown` กัน NaN/Infinity ด้วย `float.IsNaN(s) || float.IsInfinity(s) ? 0f : Mathf.Max(0f, s)`; `LobbySpawnPosition/Yaw` เรียก `DungeonRules.HomeSpawnPosition/HomeSpawnYaw`; `Get/SetChannelVolume` สลับ channel 0..4 ไป `AudioSettingsStore.Master/Music/Ambience/Sfx/Ui`; `ResetChannelVolumesToDefaults` ตั้ง 5 properties เป็น `AudioSettingsStore.Default*` ตามลำดับ (ไม่แตะ `CountdownTickEnabled`, ไม่เรียก `ResetAll()`)

- [ ] **Step 4: รันให้ผ่าน**

Run: `unity test --mode PlayMode --filter ChromaDemo.Tests.LobbyRulesTests -o TestResults/lobby-rules-pass.xml`
Expected: PASS 4/4

---

### Task 2: `DayNightCycle` reset/pause/epoch + `DayNightReplica.Sync` + `DayNightAtmosphere` snap

**Files:**
- Modify: `Assets/Scripts/DayNight/DayNightCycle.cs`, `Assets/Scripts/DayNight/DayNightReplica.cs`, `Assets/Scripts/DayNight/DayNightAtmosphere.cs`
- Test: `Assets/Tests/PlayMode/DayNightResetTests.cs` (พอร์ต 47931)

**Interfaces:**
- Consumes: `DayNightClock.Reset()`/`SetDayDuration(float)` (มีอยู่แล้ว), `DayNightChange`, `DayNightHud`, `DayNightBell`, `DayNightAtmosphere`, `DayNightPhase`, `DayNightReplica.Adopt/Apply/Advance`
- Produces:
  - `DayNightReplica.Epoch { get; private set; }` (default 0)
  - `DayNightReplica.Sync(int epoch, int dayNumber, DayNightPhase phase, float remainingSeconds, float deltaTime, bool paused) -> DayNightChange?`: ถ้า `!HasState || epoch != Epoch` → `Epoch = epoch; Adopt(...); return null;` (เงียบ); ไม่งั้น `change = Apply(...); if (!paused) Advance(deltaTime); return change;`
  - `DayNightCycle.ResetEpoch { get; }` (= `_epoch.Value`), `DayNightCycle.IsPaused { get; }` (= `_paused.Value`), `event Action StateReset`, `bool ServerReset()`, `bool ServerSetPaused(bool paused)`
  - `DayNightCycle` private: `NetworkVariable<int> _epoch` (default 0, Everyone/Server), `NetworkVariable<bool> _paused` (default false, Everyone/Server); `OnNetworkSpawn` client เรียก `_replica.Sync(_epoch.Value, _dayNumber.Value, _phase.Value, _remaining.Value, 0f, true)`; `UpdateClient` เรียก `_replica.Sync(_epoch.Value, _dayNumber.Value, _phase.Value, _remaining.Value, Time.deltaTime, _paused.Value)` แล้วยิง `PhaseChanged` เมื่อมีค่า; `UpdateServer` return ทันทีถ้า `_paused.Value`
  - `DayNightCycle.ServerReset()`: require `IsSpawned && IsServer && _clock != null` (ไม่งั้น `false`); `_clock.SetDayDuration(dayDurationSeconds); _clock.Reset(); _paused.Value = false; PublishAll(); _epoch.Value = _epoch.Value + 1; StateReset?.Invoke(); return true;` — **ไม่ยิง `PhaseChanged`**; (client ที่ sees epoch เปลี่ยน adopts เงียบ; host/local ใช้ `StateReset`)
  - `DayNightCycle.ServerSetPaused(bool paused)`: require spawned/server/clock (ไม่งั้น `false`); ถ้า `_paused.Value != paused` เขียน `_paused.Value = paused`; return `true` (idempotent, ไม่เขียน network เมื่อค่าเท่าเดิม)
  - `DayNightAtmosphere`: `Bind(cycle)` subscribe `_cycle.StateReset += HandleStateReset;`; `Unbind()` unsubscribe; `HandleStateReset()` → `SnapTo(_cycle.CurrentPhase)`

- [ ] **Step 1: เขียนเทสต์ที่ยังไม่ผ่าน — `Assets/Tests/PlayMode/DayNightResetTests.cs`**

```csharp
using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class DayNightResetTests
    {
        private const ushort TestPort = 47931;
        private GameObject _managerGo;
        private GameObject _cycleGo;
        private GameObject _hudGo;
        private GameObject _bellGo;
        private GameObject _atmosphereGo;
        private GameObject _floorGo;
        private NetworkManager _manager;
        private DayNightCycle _cycle;
        private DayNightHud _hud;
        private DayNightBell _bell;
        private DayNightAtmosphere _atmosphere;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private void StartHost()
        {
            GameObject cyclePrefab = Resources.Load<GameObject>("Network/DayNightCycle");
            Assert.IsNotNull(cyclePrefab, "Missing Resources/Network/DayNightCycle.prefab");
            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport };
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(cyclePrefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());

            _cycleGo = UnityEngine.Object.Instantiate(cyclePrefab);
            _cycle = _cycleGo.GetComponent<DayNightCycle>();
            _cycleGo.GetComponent<NetworkObject>().Spawn(true);

            _hudGo = new GameObject("DayNightHud");
            _hud = _hudGo.AddComponent<DayNightHud>();
            _bellGo = new GameObject("DayNightBell");
            _bell = _bellGo.AddComponent<DayNightBell>();
            _atmosphereGo = new GameObject("DayNightAtmosphere");
            _atmosphere = _atmosphereGo.AddComponent<DayNightAtmosphere>();
            _atmosphere.TransitionSeconds = 0.05f;
            _hud.Bind(_cycle);
            _bell.Bind(_cycle);
            _atmosphere.Bind(_cycle);
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_cycleGo != null) UnityEngine.Object.Destroy(_cycleGo);
            if (_hudGo != null) UnityEngine.Object.Destroy(_hudGo);
            if (_bellGo != null) UnityEngine.Object.Destroy(_bellGo);
            if (_atmosphereGo != null) UnityEngine.Object.Destroy(_atmosphereGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            yield return null;
            yield return null;
            foreach (DayNightCycle leftover in UnityEngine.Object.FindObjectsByType<DayNightCycle>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
        }

        [Test]
        public void Unspawned_Defaults_And_Rejects()
        {
            var go = new GameObject("UnspawnedCycle");
            DayNightCycle cycle = go.AddComponent<DayNightCycle>();
            Assert.AreEqual(0, cycle.ResetEpoch);
            Assert.IsFalse(cycle.IsPaused);
            Assert.IsFalse(cycle.ServerReset());
            Assert.IsFalse(cycle.ServerSetPaused(true));
            UnityEngine.Object.DestroyImmediate(go);
        }

        [UnityTest]
        public IEnumerator Host_ServerReset_RestoresDay1_FullDuration_Unpauses_And_BumpsEpoch()
        {
            StartHost();
            yield return null;
            Assert.AreEqual(DayNightClock.DefaultDayDurationSeconds, _cycle.DayDurationSeconds, 0.01f);
            _cycle.ServerConfigureDayDuration(0.25f);
            yield return WaitUntil(() => _cycle.CurrentPhase == DayNightPhase.Night, 3f);
            yield return new WaitForSecondsRealtime(0.15f);
            Assert.AreEqual(1, _bell.PlayCount);
            Assert.AreEqual(0f, _atmosphere.Blend, 0.0001f);
            Assert.IsTrue(_cycle.ServerEndNight()); // Day 2 Day, 0.25s duration kept
            yield return WaitUntil(() => _cycle.CurrentPhase == DayNightPhase.Night && _cycle.DayNumber == 2, 3f);
            yield return new WaitForSecondsRealtime(0.15f);
            Assert.AreEqual(3, _bell.PlayCount); // Night(Day1), Day(Day2), Night(Day2)

            Assert.IsTrue(_cycle.ServerReset());
            Assert.AreEqual(1, _cycle.DayNumber);
            Assert.AreEqual(DayNightPhase.Day, _cycle.CurrentPhase);
            Assert.AreEqual(DayNightClock.DefaultDayDurationSeconds, _cycle.PhaseRemainingSeconds, 0.01f);
            Assert.AreEqual(DayNightClock.DefaultDayDurationSeconds, _cycle.DayDurationSeconds, 0.01f, "Reset restores the prefab day duration.");
            Assert.IsFalse(_cycle.IsPaused);
            Assert.AreEqual(1, _cycle.ResetEpoch);
            Assert.AreEqual(3, _bell.PlayCount, "Reset must be silent: no dawn chime.");
            Assert.AreEqual(1f, _atmosphere.Blend, 0.0001f, "Atmosphere snaps back to Day on StateReset.");
            Assert.AreEqual("Day 1", _hud.transform.Find("DayNightCanvas/DayNightPanel/DayText").GetComponent<UnityEngine.UI.Text>().text);

            float before = _cycle.PhaseRemainingSeconds;
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.Less(_cycle.PhaseRemainingSeconds, before, "Clock ticks again after reset.");
            Assert.IsTrue(_cycle.ServerReset());
            Assert.AreEqual(2, _cycle.ResetEpoch);
        }

        [UnityTest]
        public IEnumerator Host_ServerSetPaused_StopsCountdown_And_SnapsAtmosphereWithoutBell()
        {
            StartHost();
            yield return null;
            _cycle.ServerConfigureDayDuration(10f);
            yield return new WaitForSecondsRealtime(0.15f);
            float remaining = _cycle.PhaseRemainingSeconds;
            Assert.Less(remaining, 10f);

            Assert.IsTrue(_cycle.ServerSetPaused(true));
            Assert.IsTrue(_cycle.IsPaused);
            float pausedAt = _cycle.PhaseRemainingSeconds;
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(pausedAt, _cycle.PhaseRemainingSeconds, 0.0001f, "Paused clock must not count down.");
            Assert.IsTrue(_cycle.ServerSetPaused(true), "Idempotent pause returns true.");

            Assert.IsTrue(_cycle.ServerSetPaused(false));
            Assert.IsFalse(_cycle.IsPaused);
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.Less(_cycle.PhaseRemainingSeconds, pausedAt, "Unpaused clock resumes.");

            _cycle.ServerConfigureDayDuration(0.2f);
            yield return WaitUntil(() => _cycle.CurrentPhase == DayNightPhase.Night, 3f);
            yield return new WaitForSecondsRealtime(0.15f);
            Assert.AreEqual(1, _bell.PlayCount);
            Assert.AreEqual(0f, _atmosphere.Blend, 0.0001f);
            Assert.IsTrue(_cycle.ServerReset());
            Assert.AreEqual(1, _bell.PlayCount, "Silent reset raises no PhaseChanged.");
            Assert.AreEqual(1f, _atmosphere.Blend, 0.0001f);
        }

        [Test]
        public void Replica_Sync_SilentAdoptOnEpochChange_PauseAndNormalTransitions()
        {
            var replica = new DayNightReplica();
            Assert.IsNull(replica.Sync(0, 1, DayNightPhase.Day, 10f, 5f, false), "First sync adopts silently and never advances.");
            Assert.AreEqual(1, replica.DayNumber);
            Assert.AreEqual(10f, replica.PhaseRemainingSeconds, 0.0001f);
            Assert.AreEqual(0, replica.Epoch);

            Assert.IsNull(replica.Sync(0, 1, DayNightPhase.Day, 10f, 2f, false));
            Assert.AreEqual(8f, replica.PhaseRemainingSeconds, 0.0001f);

            Assert.IsNull(replica.Sync(0, 1, DayNightPhase.Day, 8f, 2f, true), "Paused snapshot never fires an event.");
            Assert.AreEqual(8f, replica.PhaseRemainingSeconds, 0.0001f, "Paused replica must not advance.");

            DayNightChange? toNight = replica.Sync(0, 1, DayNightPhase.Night, DayNightClock.Untimed, 0.1f, false);
            Assert.IsTrue(toNight.HasValue);
            Assert.AreEqual(DayNightPhase.Night, toNight.Value.NewPhase);
            Assert.AreEqual(1, replica.DayNumber);

            // Server reset was at Day 1 with a new epoch: silent adopt, even though phase changed Night -> Day.
            Assert.IsNull(replica.Sync(1, 1, DayNightPhase.Day, 210f, 3f, false));
            Assert.AreEqual(1, replica.Epoch);
            Assert.AreEqual(1, replica.DayNumber);
            Assert.AreEqual(DayNightPhase.Day, replica.Phase);
            Assert.AreEqual(210f, replica.PhaseRemainingSeconds, 0.0001f, "Epoch-change sync adopts the snapshot without advancing.");

            Assert.IsNull(replica.Sync(1, 1, DayNightPhase.Day, 205f, 1f, false));
            Assert.AreEqual(204f, replica.PhaseRemainingSeconds, 0.0001f);

            DayNightChange? toNightAgain = replica.Sync(1, 1, DayNightPhase.Night, DayNightClock.Untimed, 0.1f, false);
            Assert.IsTrue(toNightAgain.HasValue);
            Assert.AreEqual(DayNightPhase.Night, toNightAgain.Value.NewPhase);
            DayNightChange? toDay = replica.Sync(1, 2, DayNightPhase.Day, 210f, 0f, false);
            Assert.IsTrue(toDay.HasValue);
            Assert.AreEqual(2, toDay.Value.DayNumber);
        }
    }
}
```

- [ ] **Step 2: รันให้失敗ก่อน**

Run: `unity test --mode PlayMode --filter ChromaDemo.Tests.DayNightResetTests -o TestResults/daynight-reset-fail.xml`
Expected: FAIL — `ServerReset`/`ServerSetPaused`/`ResetEpoch`/`IsPaused`/`Sync`/`Epoch` ไม่มี

- [ ] **Step 3: แก้ `DayNightCycle.cs`, `DayNightReplica.cs`, `DayNightAtmosphere.cs`** ตาม Interfaces (ระวัง: `OnNetworkSpawn` client ต้องใช้ `Sync(..., 0f, true)` แทน `Adopt` เพื่อตั้ง `Epoch` เริ่มต้นแบบเงียบ; ลบ `_lastEpoch` ที่ไม่ต้องใช้; `DayNightReplica.Adopt/Apply/Advance` เดิมไม่แก้พฤติกรรม)

- [ ] **Step 4: รันให้ผ่าน + regression ของเดิม**

Run: `unity test --mode PlayMode --filter ChromaDemo.Tests.DayNightResetTests -o TestResults/daynight-reset-pass.xml` และ `--filter ChromaDemo.Tests.DayNightReplicaTests -o TestResults/daynight-replica-pass.xml` และ `--filter ChromaDemo.Tests.DayNightCycleHostTests -o TestResults/daynight-cycle-pass.xml` และ `--filter ChromaDemo.Tests.DayNightAtmosphereTests -o TestResults/daynight-atmosphere-pass.xml`
Expected: PASS ทุกชุด

---

### Task 3: `PlayerInventory.ServerResetForNewRound()`

**Files:**
- Modify: `Assets/Scripts/Items/PlayerInventory.cs`
- Test: `Assets/Tests/PlayMode/PlayerInventoryResetTests.cs` (พอร์ต 47932)

**Interfaces:**
- Consumes: `PlayerInventory` fields `_items`, `_relics`, `_selectedIndex`, `_mana`, `_stamina`, `_manaPotions`, `_bagLevel`, `startingMana`, `startingStamina`, `startingManaPotions`, `ItemRules.MaxMana/MaxStamina`, `ServerBuy(ShopOfferKind, string)`, `ServerAddRelic(int)`, `ServerApplyJump()`, `ConfigureServer(float,float,int)` (Plan 5/6)
- Produces:
  - `PlayerInventory.ServerResetForNewRound() -> bool`: `!IsSpawned || !IsServer` → `false`; ไม่งั้นเรียก `ResetToStartingState()` แล้ว `true`
  - private `ResolveToStartingState()`: `_items.Clear(); _relics.Clear(); _selectedIndex.Value = -1; _mana.Value = Clamp(startingMana,0,MaxMana); _stamina.Value = Clamp(startingStamina,0,MaxStamina); _manaPotions.Value = Max(0, startingManaPotions); _bagLevel.Value = 0; _sprinting = false; _timeSinceDrain = 0f; _pulseTimer = 0f;` (เนื้อหาเดียวกับ block ใน `OnNetworkSpawn` เดิม — ให้ `OnNetworkSpawn` เรียกเมธอดนี้แทน)

- [ ] **Step 1: เขียนเทสต์ที่ยังไม่ผ่าน — `Assets/Tests/PlayMode/PlayerInventoryResetTests.cs`**

```csharp
using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class PlayerInventoryResetTests
    {
        private const ushort TestPort = 47932;
        private GameObject _managerGo;
        private GameObject _economyGo;
        private GameObject _farmGo;
        private GameObject _floorGo;
        private NetworkManager _manager;
        private PlayerInventory _inventory;
        private EconomyManager _economy;
        private FarmManager _farm;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private IEnumerator StartHost()
        {
            GameObject playerPrefab = Resources.Load<GameObject>("Network/NetworkPlayer");
            GameObject economyPrefab = Resources.Load<GameObject>("Network/EconomyManager");
            GameObject farmPrefab = Resources.Load<GameObject>("Network/FarmManager");
            Assert.IsNotNull(playerPrefab);
            Assert.IsNotNull(economyPrefab);
            Assert.IsNotNull(farmPrefab);
            _floorGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _floorGo.name = "TestFloor";
            _floorGo.transform.position = new Vector3(0f, -0.25f, 0f);
            _floorGo.transform.localScale = new Vector3(200f, 0.5f, 200f);

            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport, PlayerPrefab = playerPrefab };
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(playerPrefab);
            _manager.AddNetworkPrefab(economyPrefab);
            _manager.AddNetworkPrefab(farmPrefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());

            _farmGo = UnityEngine.Object.Instantiate(farmPrefab);
            _farm = _farmGo.GetComponent<FarmManager>();
            _farmGo.GetComponent<NetworkObject>().Spawn(true);
            _economyGo = UnityEngine.Object.Instantiate(economyPrefab);
            _economy = _economyGo.GetComponent<EconomyManager>();
            _economyGo.GetComponent<NetworkObject>().Spawn(true);

            float deadline = Time.realtimeSinceStartup + 5f;
            while ((_inventory == null || _inventory.gameObject.GetComponent<DungeonAgent>() == null) && Time.realtimeSinceStartup < deadline) yield return null;
            NetworkPlayer player = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
            Assert.IsNotNull(player, "Host player was not spawned.");
            _inventory = player.GetComponent<PlayerInventory>();
            Assert.IsNotNull(_inventory);
            yield return WaitUntil(() => _inventory.IsSpawned && _economy.BoundFarm == _farm, 3f);
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(200));
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_economyGo != null) UnityEngine.Object.Destroy(_economyGo);
            if (_farmGo != null) UnityEngine.Object.Destroy(_farmGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            if (_floorGo != null) UnityEngine.Object.Destroy(_floorGo);
            yield return null;
            yield return null;
            foreach (PlayerInventory leftover in UnityEngine.Object.FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            EconomyManager leftoverEconomy = UnityEngine.Object.FindFirstObjectByType<EconomyManager>();
            if (leftoverEconomy != null) UnityEngine.Object.Destroy(leftoverEconomy.gameObject);
            FarmManager leftoverFarm = UnityEngine.Object.FindFirstObjectByType<FarmManager>();
            if (leftoverFarm != null) UnityEngine.Object.Destroy(leftoverFarm.gameObject);
            yield return null;
        }

        [Test]
        public void Unspawned_RejectsReset()
        {
            var go = new GameObject("UnspawnedInventory");
            PlayerInventory inventory = go.AddComponent<PlayerInventory>();
            Assert.IsFalse(inventory.ServerResetForNewRound());
            UnityEngine.Object.DestroyImmediate(go);
        }

        [UnityTest]
        public IEnumerator Host_ServerResetForNewRound_ClearsItemsRelicsAndRestoresStartingStats()
        {
            yield return StartHost();
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.ManaPotion));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.ManaPotion));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.BagUpgrade));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "water_sprayer"));
            Assert.IsTrue(_inventory.ServerAddRelic(2));
            Assert.IsTrue(_inventory.ServerAddRelic(1));
            _inventory.ServerSetSprinting(true);
            _inventory.ServerTick(1f); // drains stamina
            Assert.IsTrue(_inventory.ServerApplyJump()); // drains stamina further

            Assert.AreEqual(1, _inventory.ItemCount);
            Assert.AreEqual(2, _inventory.RelicCount);
            Assert.IsTrue(_inventory.SelectedIndex >= 0);
            Assert.AreEqual(2, _inventory.ManaPotions);
            Assert.AreEqual(1, _inventory.BagLevel);
            Assert.Less(_inventory.Stamina, _inventory.MaxStamina);
            Assert.IsTrue(_inventory.IsSprinting);

            Assert.IsTrue(_inventory.ServerResetForNewRound());
            Assert.AreEqual(0, _inventory.ItemCount);
            Assert.AreEqual(0, _inventory.RelicCount);
            Assert.AreEqual(-1, _inventory.SelectedIndex);
            Assert.AreEqual(ItemRules.MaxMana, _inventory.Mana, 0.0001f);
            Assert.AreEqual(ItemRules.MaxStamina, _inventory.Stamina, 0.0001f);
            Assert.AreEqual(0, _inventory.ManaPotions);
            Assert.AreEqual(0, _inventory.BagLevel);
            Assert.IsFalse(_inventory.IsSprinting);
            Assert.AreEqual(0f, _inventory.Weight, 0.0001f);
            Assert.AreEqual(ItemRules.BaseCapacity, _inventory.Capacity, 0.0001f);

            Assert.IsTrue(_inventory.ServerResetForNewRound(), "Reset is idempotent.");
            Assert.AreEqual(0, _inventory.ItemCount);
        }
    }
}
```

- [ ] **Step 2: รันให้失敗ก่อน**

Run: `unity test --mode PlayMode --filter ChromaDemo.Tests.PlayerInventoryResetTests -o TestResults/inventory-reset-fail.xml`
Expected: FAIL — `ServerResetForNewRound` ไม่มี

- [ ] **Step 3: แก้ `PlayerInventory.cs`** — extract `ResetToStartingState()` และเพิ่ม `ServerResetForNewRound()` ตาม Interfaces; ห้ามแก้ logic อื่น

- [ ] **Step 4: รันให้ผ่าน + regression เดิม**

Run: `unity test --mode PlayMode --filter ChromaDemo.Tests.PlayerInventoryResetTests -o TestResults/inventory-reset-pass.xml` และ `--filter ChromaDemo.Tests.PlayerInventoryHostTests -o TestResults/inventory-host-pass.xml` และ `--filter ChromaDemo.Tests.PlayerInventoryDungeonTests -o TestResults/inventory-dungeon-pass.xml`
Expected: PASS ทุกชุด

---

### Task 4: `LobbyManager` (NetworkBehaviour) + `NetworkSession.StartHost(port, holdInLobby)` + prefab builder + `LobbyBootstrap`

**Files:**
- Create: `Assets/Scripts/Lobby/LobbyManager.cs`, `Assets/Scripts/Lobby/LobbyBootstrap.cs`, `Assets/Editor/LobbyManagerPrefabBuilder.cs`
- Modify: `Assets/Scripts/Network/NetworkSession.cs`, `Assets/Scripts/Economy/EconomyHud.cs` (เพิ่ม `SuppressGameOverPanel` ตาม Interfaces)
- Test: `Assets/Tests/PlayMode/LobbyManagerHostTests.cs` (พอร์ต 47933)

**Interfaces:**
- Consumes: `NetworkSession` (`IsActive`, `Status`, `StartHost`), `DayNightCycle` (`ServerReset`, `ServerSetPaused`, `IsSpawned`, `DayNumber`, `CurrentPhase`, `PhaseRemainingSeconds`), `EconomyManager` (`IsSpawned`, `IsGameOver`, `GameOverReason`, `GameOverStarted`, `BindCycle`, `BoundCycle`, `BoundFarm`, `ServerRestartRun`, `ServerAdvanceDay`, `Money/Debt/SpecialMoney/Round/DueDay/RoundPaid/OverdueRounds/InDungeon/CurrentTax`), `FarmManager` (`IsSpawned`, `PlotCount`, `GetPlot`, `PlotChanged`, `ServerInteract`, `ServerAddSeeds`, `SeedStock/FertilizerStock/RiceStock/IsSeized`), `DungeonManager` (`IsSpawned`, `IsActive`, `RunDay`, `RunSeed`, `PlayerCount`, `RelicCount`, `ServerEndRun`), `DungeonAgent.ServerTeleportTo(Vector3, float)`, `PlayerInventory.ServerResetForNewRound()`, `LobbyRules`, `LobbyPhase`, `LobbyActionResult`
- Produces:
  - `NetworkSession.StartInLobby { get; private set; }` (default false) — set ภายใน `StartHost(ushort port, bool holdInLobby = false)` ก่อน `_manager.StartHost()` (ค่า = `holdInLobby`); signature เดิม `StartHost(ushort port)` ยังเรียกได้ (source compatible)
  - `ChromaDemo.LobbyManager : NetworkBehaviour` (`[RequireComponent(typeof(NetworkObject))]`):
    - `public LobbyPhase Phase => _phase.Value;`
    - `public int RoundNumber => _roundNumber.Value;`
    - `public int PlayerCount => _players.Count;`
    - `public ulong GetPlayer(int index)` (นอกช่วง → `LobbyRules.InvalidClientId`), `public bool ContainsPlayer(ulong clientId)`
    - `public DayNightCycle BoundCycle { get; }`, `public EconomyManager BoundEconomy { get; }`, `public DungeonManager BoundDungeon { get; }`
    - `public float AutoReturnSeconds { get; }` (ค่าที่ใช้จริงหลัง clamp ≥ 0.05)
    - `public void ConfigureServer(float gameOverAutoReturnSeconds = LobbyRules.GameOverAutoReturnSeconds)` — ตั้ง auto-return (clamp ≥ 0.05); เรียกก่อน/หลัง spawn ก็ได้ก่อน Update แรก
    - `public void BindCycle(DayNightCycle cycle)`, `public void BindEconomy(EconomyManager economy)`, `public void BindDungeon(DungeonManager dungeon)` (idempotent; ผูก/ถอด event `GameOverStarted`)
    - `public event Action<LobbyPhase, LobbyPhase> PhaseChanged;` (server-local: previous, next)
    - `public event Action<int> RoundStarted;` (argument = `RoundNumber` ใหม่)
    - `public event Action<GameOverReason> GameOverShown;`
    - `public LobbyActionResult ServerStartRound()`
    - `public bool ServerReturnToLobby()`
    - `[ContextMenu("DEV: Force Game Over (host)")] private void DevForceGameOver()` — เฉพาะ `Application.isPlaying && IsServer && IsSpawned && Phase == Playing`; วนสูงสุด 6 ครั้ง: ถ้า `economy.IsGameOver` break; เรียก `economy.ServerAdvanceDay(economy.DueDay + 1)` (ใช้เฉพาะตรวจมือ ไม่มี keybinding/ไม่มีใน build UI)
  - `ChromaDemo.LobbyBootstrap : MonoBehaviour` (`[RequireComponent(typeof(NetworkManager))]`, แบบเดียวกับ `DungeonBootstrap`): serialized `networkManager`, `lobbyPrefab`, `economyHud` (type `EconomyHud`); `Configure(GameObject prefab, EconomyHud economyHudTarget)`; `ActiveLobby`; `SpawnLobby()` (instantiate prefab, `name = "LobbyManager"`, spawn owner server `destroyWithScene: true`); `Update` หา spawned `LobbyManager` ที่ `NetworkManager == networkManager` → `SetActiveLobby`; `SetActiveLobby`: เก็บ `_activeLobby`, ถ้า `economyHud != null` → `economyHud.SuppressGameOverPanel = true`; `Unbind`: `_activeLobby = null`, `economyHud.SuppressGameOverPanel = false`
  - `EconomyHud.SuppressGameOverPanel { get; set; }` (default `false`): ใน `Refresh()` → `bool show = _economy.IsGameOver && !SuppressGameOverPanel;`; ถ้า `show` → `_gameOverText.text = EconomyRules.GameOverMessage(_economy.GameOverReason)` + `SetGameOverPanel(true)`; ไม่งั้น `_gameOverText.text = string.Empty` + `SetGameOverPanel(false)` (ไม่กระทบพฤติกรรม default เดิม)
  - `ChromaDemo.EditorTools.LobbyManagerPrefabBuilder`: `public const string PrefabPath = "Assets/Resources/Network/LobbyManager.prefab";`, `[MenuItem("ChromaDemo/Lobby/Rebuild LobbyManager Prefab")] public static void RebuildFromMenu()`, `public static GameObject Build()` (เหมือน `DungeonManagerPrefabBuilder`: root `"LobbyManager"` + `NetworkObject` + `LobbyManager`, save prefab, `NetworkPlayerPrefabBuilder.RefreshNetworkObjectHash(prefab)`, log `[LobbyManagerPrefabBuilder] Built ...`)

  **semantics ของ `LobbyManager`:**
  - `OnNetworkSpawn` (server): `NetworkSession session = FindFirstObjectByType<NetworkSession>(); bool startInLobby = session == null || session.StartInLobby; _phase.Value = startInLobby ? Lobby : Playing; _roundNumber.Value = startInLobby ? 0 : 1; RebuildPlayers();` subscribe `NetworkManager.OnClientConnectedCallback` / `OnClientDisconnectCallback`; `_gameOverElapsed = 0f`; `_autoReturnSeconds = Clamp(_configuredAutoReturnSeconds, 0.05f, 3600f)` (default 5)
  - `OnNetworkDespawn`: unsubscribe callbacks + `BindEconomy(null)`; `_cycle = null; _dungeon = null; _economy = null`
  - `Update` (server, spawned): ensure bindings เมื่อ null/`!IsSpawned`/`NetworkManager != NetworkManager` (FindObjectsByType + `IsSpawned && NetworkManager == this.NetworkManager`) → `Bind*`; `EnforcePause()` = ถ้ามี cycle → `cycle.ServerSetPaused(Phase != LobbyPhase.Playing)`; fallback detect: ถ้า `Phase == Playing && _economy != null && _economy.IsSpawned && _economy.IsGameOver` → `EnterGameOver(_economy.GameOverReason)`; ถ้า `Phase == GameOver` → `_gameOverElapsed += Time.deltaTime; if (_gameOverElapsed >= _autoReturnSeconds) ServerReturnToLobby();`
  - `HandleEconomyGameOver(GameOverReason reason)` → `EnterGameOver(reason)` (event จาก economy)
  - `EnterGameOver(reason)`: require server/spawned/`Phase == Playing`; `if (_dungeon != null && _dungeon.IsSpawned) _dungeon.ServerEndRun();` → `TeleportAllToLobby();` → `SetPhase(GameOver)` → `_gameOverElapsed = 0f` → `EnforcePause()` → `GameOverShown?.Invoke(reason)`; (idempotent: เรียกซ้ำระหว่าง GameOver ไม่ทำอะไร)
  - `TeleportAllToLobby()`: คัด `NetworkManager.ConnectedClientsIds` เรียง ascending; index นับเฉพาะ client ที่ `ConnectedClients.TryGetValue` ได้ `PlayerObject != null`; `DungeonAgent agent = playerObject.GetComponent<DungeonAgent>(); if (agent != null) agent.ServerTeleportTo(LobbyRules.LobbySpawnPosition(index), LobbyRules.LobbySpawnYaw(index)); index++;`
  - `ServerStartRound()`: (1) `!IsSpawned || !IsServer` → `NotServer` (2) ensure bindings (helper เดียวกับ Update แบบ synchronous) (3) `Phase != Lobby` → `NotInLobby` (4) `_cycle == null || !_cycle.IsSpawned || _economy == null || !_economy.IsSpawned` → `MissingManagers` (5) `if (_dungeon != null && _dungeon.IsSpawned) _dungeon.ServerEndRun();` (6) `if (!_cycle.ServerReset()) return MissingManagers;` — **หมายเหตุ:** validation ข้อ 4 ต้องผ่านก่อน ข้อ 5 จึงไม่เกิด mutation ครึ่งทาง (7) `if (_economy.BoundCycle != _cycle) _economy.BindCycle(_cycle);` (8) `if (!_economy.ServerRestartRun()) return MissingManagers;` (9) loop connected clients เรียง ascending (เหมือน `TeleportAllToLobby`): `PlayerInventory inv = PlayerObject.GetComponent<PlayerInventory>(); if (inv != null && inv.IsSpawned) inv.ServerResetForNewRound();` + teleport agent ไป `LobbyRules.LobbySpawnPosition(index)/LobbySpawnYaw(index)` (10) `_roundNumber.Value = _roundNumber.Value + 1;` (11) `SetPhase(Playing)` (12) `_cycle.ServerSetPaused(false)` (13) `RoundStarted?.Invoke(_roundNumber.Value);` return `Ok`
  - `ServerReturnToLobby()`: `!IsSpawned || !IsServer || Phase != GameOver` → `false`; `TeleportAllToLobby(); SetPhase(Lobby); _gameOverElapsed = 0f; EnforcePause(); return true;`
  - `SetPhase(next)`: ถ้า `_phase.Value == next` return; prev = `_phase.Value`; `_phase.Value = next; PhaseChanged?.Invoke(prev, next);`
  - `RebuildPlayers()`: `_players.Clear(); var ids = new List<ulong>(NetworkManager.ConnectedClientsIds); ids.Sort(); foreach id → _players.Add(id);`
  - `ConfigureServer(float gameOverAutoReturnSeconds = LobbyRules.GameOverAutoReturnSeconds)`: ตั้ง `_configuredAutoReturnSeconds = Mathf.Max(0.05f, gameOverAutoReturnSeconds)` และ `_autoReturnSeconds = _configuredAutoReturnSeconds` (field เริ่มต้น `_configuredAutoReturnSeconds = LobbyRules.GameOverAutoReturnSeconds`, `_autoReturnSeconds = LobbyRules.GameOverAutoReturnSeconds`; `OnNetworkSpawn` server ตั้ง `_autoReturnSeconds = _configuredAutoReturnSeconds` อีกครั้ง)

- [ ] **Step 1: เขียนเทสต์ที่ยังไม่ผ่าน — `Assets/Tests/PlayMode/LobbyManagerHostTests.cs`**

```csharp
using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class LobbyManagerHostTests
    {
        private const ushort TestPort = 47933;
        private GameObject _managerGo;
        private GameObject _cycleGo;
        private GameObject _economyGo;
        private GameObject _farmGo;
        private GameObject _dungeonGo;
        private GameObject _lobbyGo;
        private GameObject _floorGo;
        private NetworkManager _manager;
        private DayNightCycle _cycle;
        private EconomyManager _economy;
        private FarmManager _farm;
        private DungeonManager _dungeon;
        private LobbyManager _lobby;
        private NetworkPlayer _player;
        private PlayerInventory _inventory;
        private DungeonAgent _agent;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            return Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
        }

        private IEnumerator StartHost(bool withCycle = true, bool withEconomy = true, float autoReturnSeconds = 5f)
        {
            GameObject playerPrefab = Resources.Load<GameObject>("Network/NetworkPlayer");
            GameObject cyclePrefab = Resources.Load<GameObject>("Network/DayNightCycle");
            GameObject economyPrefab = Resources.Load<GameObject>("Network/EconomyManager");
            GameObject farmPrefab = Resources.Load<GameObject>("Network/FarmManager");
            GameObject dungeonPrefab = Resources.Load<GameObject>("Network/DungeonManager");
            GameObject lobbyPrefab = Resources.Load<GameObject>("Network/LobbyManager");
            Assert.IsNotNull(playerPrefab);
            Assert.IsNotNull(cyclePrefab);
            Assert.IsNotNull(economyPrefab);
            Assert.IsNotNull(farmPrefab);
            Assert.IsNotNull(dungeonPrefab);
            Assert.IsNotNull(lobbyPrefab, "Missing Resources/Network/LobbyManager.prefab");

            _floorGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _floorGo.name = "TestFloor";
            _floorGo.transform.position = new Vector3(0f, -0.25f, 0f);
            _floorGo.transform.localScale = new Vector3(2000f, 0.5f, 2000f);

            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport, PlayerPrefab = playerPrefab };
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(playerPrefab);
            _manager.AddNetworkPrefab(cyclePrefab);
            _manager.AddNetworkPrefab(economyPrefab);
            _manager.AddNetworkPrefab(farmPrefab);
            _manager.AddNetworkPrefab(dungeonPrefab);
            _manager.AddNetworkPrefab(lobbyPrefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());

            if (withCycle)
            {
                _cycleGo = UnityEngine.Object.Instantiate(cyclePrefab);
                _cycle = _cycleGo.GetComponent<DayNightCycle>();
                _cycleGo.GetComponent<NetworkObject>().Spawn(true);
            }

            if (withEconomy)
            {
                _farmGo = UnityEngine.Object.Instantiate(farmPrefab);
                _farm = _farmGo.GetComponent<FarmManager>();
                _farmGo.GetComponent<NetworkObject>().Spawn(true);
                _economyGo = UnityEngine.Object.Instantiate(economyPrefab);
                _economy = _economyGo.GetComponent<EconomyManager>();
                _economyGo.GetComponent<NetworkObject>().Spawn(true);
                _dungeonGo = UnityEngine.Object.Instantiate(dungeonPrefab);
                _dungeon = _dungeonGo.GetComponent<DungeonManager>();
                _dungeonGo.GetComponent<NetworkObject>().Spawn(true);
            }

            _lobbyGo = UnityEngine.Object.Instantiate(lobbyPrefab);
            _lobby = _lobbyGo.GetComponent<LobbyManager>();
            _lobby.ConfigureServer(autoReturnSeconds);
            _lobbyGo.GetComponent<NetworkObject>().Spawn(true);

            float deadline = Time.realtimeSinceStartup + 5f;
            while ((_player == null || _inventory == null || _agent == null) && Time.realtimeSinceStartup < deadline)
            {
                _player = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
                if (_player != null)
                {
                    _inventory = _player.GetComponent<PlayerInventory>();
                    _agent = _player.GetComponent<DungeonAgent>();
                }
                if (_player == null || _inventory == null || _agent == null) yield return null;
            }
            Assert.IsNotNull(_player, "Host player was not spawned.");
            Assert.IsNotNull(_inventory);
            Assert.IsNotNull(_agent);
            yield return WaitUntil(() => _inventory.IsSpawned
                && (!withCycle || _lobby.BoundCycle == _cycle)
                && (!withEconomy || (_lobby.BoundEconomy == _economy && _lobby.BoundDungeon == _dungeon && _economy.BoundFarm == _farm && _economy.BoundCycle == _cycle)), 3f);
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_lobbyGo != null) UnityEngine.Object.Destroy(_lobbyGo);
            if (_dungeonGo != null) UnityEngine.Object.Destroy(_dungeonGo);
            if (_economyGo != null) UnityEngine.Object.Destroy(_economyGo);
            if (_farmGo != null) UnityEngine.Object.Destroy(_farmGo);
            if (_cycleGo != null) UnityEngine.Object.Destroy(_cycleGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            if (_floorGo != null) UnityEngine.Object.Destroy(_floorGo);
            yield return null;
            yield return null;
            foreach (LobbyManager leftover in UnityEngine.Object.FindObjectsByType<LobbyManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (DungeonManager leftover in UnityEngine.Object.FindObjectsByType<DungeonManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (PlayerInventory leftover in UnityEngine.Object.FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (DungeonAgent leftover in UnityEngine.Object.FindObjectsByType<DungeonAgent>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (EconomyManager leftover in UnityEngine.Object.FindObjectsByType<EconomyManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (FarmManager leftover in UnityEngine.Object.FindObjectsByType<FarmManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (DayNightCycle leftover in UnityEngine.Object.FindObjectsByType<DayNightCycle>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            yield return null;
        }

        private void DirtyEconomyAndFarm()
        {
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerBuySeeds()); // money 40 -> 20, seeds 4
            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow  (seeds 3)
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // water (plot 0 watered)
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddSpecialMoney(30));
        }

        private void DirtyInventory()
        {
            // Starting money 40 wasn't spent by DirtyEconomyAndFarm? It was (money 20). Use fresh round money path:
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(100)); // money 120
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.ManaPotion));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.BagUpgrade));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "water_sprayer"));
            Assert.IsTrue(_inventory.ServerAddRelic(2));
            Assert.IsTrue(_inventory.ServerApplyJump()); // stamina < max
            Assert.AreEqual(1, _inventory.ItemCount);
            Assert.AreEqual(1, _inventory.RelicCount);
            Assert.AreEqual(1, _inventory.ManaPotions);
            Assert.AreEqual(1, _inventory.BagLevel);
            Assert.Less(_inventory.Stamina, _inventory.MaxStamina);
        }

        private void AssertCleanRoundState(int expectedRoundNumber, int expectedEpoch)
        {
            Assert.AreEqual(LobbyPhase.Playing, _lobby.Phase);
            Assert.AreEqual(expectedRoundNumber, _lobby.RoundNumber);

            Assert.AreEqual(1, _cycle.DayNumber);
            Assert.AreEqual(DayNightPhase.Day, _cycle.CurrentPhase);
            Assert.AreEqual(DayNightClock.DefaultDayDurationSeconds, _cycle.DayDurationSeconds, 0.01f);
            Assert.AreEqual(DayNightClock.DefaultDayDurationSeconds, _cycle.PhaseRemainingSeconds, 0.01f);
            Assert.IsFalse(_cycle.IsPaused);
            Assert.AreEqual(expectedEpoch, _cycle.ResetEpoch);

            Assert.AreEqual(40, _economy.Money);
            Assert.AreEqual(0, _economy.Debt);
            Assert.AreEqual(0, _economy.SpecialMoney);
            Assert.AreEqual(1, _economy.Round);
            Assert.AreEqual(100, _economy.CurrentTax);
            Assert.AreEqual(3, _economy.DueDay);
            Assert.IsFalse(_economy.RoundPaid);
            Assert.AreEqual(0, _economy.OverdueRounds);
            Assert.IsFalse(_economy.InDungeon);
            Assert.IsFalse(_economy.IsGameOver);
            Assert.AreEqual(GameOverReason.None, _economy.GameOverReason);

            Assert.AreEqual(0, _farm.SeedStock);
            Assert.AreEqual(0, _farm.FertilizerStock);
            Assert.AreEqual(0, _farm.RiceStock);
            Assert.IsFalse(_farm.IsSeized);
            Assert.IsTrue(_farm.IsFarmOpen);
            for (int i = 0; i < _farm.PlotCount; i++)
            {
                Assert.AreEqual(FarmPlotState.Empty, _farm.GetPlot(i), "Plot " + i + " must be empty after round start.");
            }

            Assert.IsFalse(_dungeon.IsActive);
            Assert.AreEqual(0, _dungeon.RunDay);
            Assert.AreEqual(0, _dungeon.RunSeed);
            Assert.AreEqual(0, _dungeon.PlayerCount);
            Assert.AreEqual(0, _dungeon.RelicCount);

            Assert.AreEqual(0, _inventory.ItemCount);
            Assert.AreEqual(0, _inventory.RelicCount);
            Assert.AreEqual(-1, _inventory.SelectedIndex);
            Assert.AreEqual(ItemRules.MaxMana, _inventory.Mana, 0.0001f);
            Assert.AreEqual(ItemRules.MaxStamina, _inventory.Stamina, 0.0001f);
            Assert.AreEqual(0, _inventory.ManaPotions);
            Assert.AreEqual(0, _inventory.BagLevel);

            Assert.Less(FlatDistance(LobbyRules.LobbySpawnPosition(0), _player.transform.position), 0.25f,
                "Player must be teleported back to the lobby spawn.");
        }

        [Test]
        public void Unspawned_Rejects_AndExposesDefaults()
        {
            var go = new GameObject("UnspawnedLobby");
            LobbyManager lobby = go.AddComponent<LobbyManager>();
            Assert.AreEqual(LobbyPhase.Lobby, lobby.Phase);
            Assert.AreEqual(0, lobby.RoundNumber);
            Assert.AreEqual(0, lobby.PlayerCount);
            Assert.AreEqual(ulong.MaxValue, lobby.GetPlayer(0));
            Assert.IsFalse(lobby.ContainsPlayer(0));
            Assert.IsNull(lobby.BoundCycle);
            Assert.IsNull(lobby.BoundEconomy);
            Assert.IsNull(lobby.BoundDungeon);
            Assert.AreEqual(LobbyPhase.Lobby, lobby.Phase);
            Assert.AreEqual(LobbyActionResult.NotServer, lobby.ServerStartRound());
            Assert.IsFalse(lobby.ServerReturnToLobby());
            UnityEngine.Object.DestroyImmediate(go);
        }

        [UnityTest]
        public IEnumerator Host_PlayerList_TracksConnectedClients()
        {
            yield return StartHost();
            Assert.AreEqual(LobbyPhase.Lobby, _lobby.Phase);
            Assert.AreEqual(0, _lobby.RoundNumber);
            Assert.AreEqual(1, _lobby.PlayerCount);
            Assert.IsTrue(_lobby.ContainsPlayer(_manager.LocalClientId));
            Assert.AreEqual(_manager.LocalClientId, _lobby.GetPlayer(0));
            Assert.AreEqual(ulong.MaxValue, _lobby.GetPlayer(1));
            Assert.IsTrue(_cycle.IsPaused, "Lobby holds the day/night clock paused.");
            yield return null;
            Assert.IsTrue(_cycle.IsPaused);
        }

        [UnityTest]
        public IEnumerator Host_StartRound_ResetsAllGameState_AndTeleportsPlayers()
        {
            yield return StartHost();
            int rounds = 0;
            int lastRound = 0;
            _lobby.RoundStarted += r => { rounds++; lastRound = r; };

            DirtyEconomyAndFarm();
            DirtyInventory();

            _cycle.ServerConfigureDayDuration(0.2f);
            yield return WaitUntil(() => _cycle.CurrentPhase == DayNightPhase.Night, 3f);
            yield return WaitUntil(() => _dungeon.IsActive && _dungeon.PlayerCount == 1, 3f);
            Assert.IsTrue(_economy.InDungeon);
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(_manager.LocalClientId));
            Assert.AreEqual(1, _cycle.DayNumber);

            // Advance to Day 2 Night so both cycle and dungeon are dirty.
            Assert.IsTrue(_cycle.ServerEndNight());
            yield return WaitUntil(() => _cycle.CurrentPhase == DayNightPhase.Night && _cycle.DayNumber == 2, 3f);
            yield return WaitUntil(() => _dungeon.IsActive && _dungeon.RunDay == 2, 3f);

            Assert.AreEqual(LobbyActionResult.Ok, _lobby.ServerStartRound());
            AssertCleanRoundState(1, 1);
            Assert.AreEqual(1, rounds);
            Assert.AreEqual(1, lastRound);
        }

        [UnityTest]
        public IEnumerator Host_MissingManagers_ReturnsMissingManagers()
        {
            yield return StartHost(withCycle: false, withEconomy: false);
            Assert.AreEqual(LobbyActionResult.MissingManagers, _lobby.ServerStartRound());
            Assert.AreEqual(LobbyPhase.Lobby, _lobby.Phase);
            Assert.AreEqual(0, _lobby.RoundNumber);
        }

        [UnityTest]
        public IEnumerator Host_StartRound_SecondCall_IsRejected_AndReturnToLobbyNeedsGameOver()
        {
            yield return StartHost();
            Assert.IsFalse(_lobby.ServerReturnToLobby(), "Cannot return to lobby while already in lobby.");
            Assert.AreEqual(LobbyActionResult.Ok, _lobby.ServerStartRound());
            Assert.AreEqual(LobbyActionResult.NotInLobby, _lobby.ServerStartRound());
            Assert.AreEqual(1, _lobby.RoundNumber);
            Assert.IsFalse(_lobby.ServerReturnToLobby(), "Cannot return to lobby while playing.");
            Assert.AreEqual(LobbyPhase.Playing, _lobby.Phase);
        }

        [UnityTest]
        public IEnumerator Host_GameOver_EndsDungeon_PausesDay_AutoReturns_ThenStartNewRound()
        {
            yield return StartHost(autoReturnSeconds: 0.3f);
            Assert.AreEqual(LobbyActionResult.Ok, _lobby.ServerStartRound());
            int gameOvers = 0;
            GameOverReason lastReason = GameOverReason.None;
            _lobby.GameOverShown += r => { gameOvers++; lastReason = r; };

            DirtyEconomyAndFarm();
            _cycle.ServerConfigureDayDuration(0.2f);
            yield return WaitUntil(() => _cycle.CurrentPhase == DayNightPhase.Night && _dungeon.IsActive, 3f);

            Assert.AreEqual(1, _economy.ServerAdvanceDay(_economy.DueDay + 1)); // round 1 settle -> overdue 1
            Assert.AreEqual(1, _economy.ServerAdvanceDay(_economy.DueDay + 1)); // round 2 settle -> overdue 2
            Assert.AreEqual(1, _economy.ServerAdvanceDay(_economy.DueDay + 1)); // round 3 settle -> overdue 3 -> game over
            Assert.IsTrue(_economy.IsGameOver);
            Assert.AreEqual(GameOverReason.OverdueRounds, _economy.GameOverReason);
            yield return null;

            Assert.AreEqual(LobbyPhase.GameOver, _lobby.Phase);
            Assert.AreEqual(1, gameOvers);
            Assert.AreEqual(GameOverReason.OverdueRounds, lastReason);
            Assert.IsFalse(_dungeon.IsActive, "Game over ends an active dungeon run.");
            Assert.AreEqual(0, _dungeon.PlayerCount);
            Assert.IsFalse(_economy.InDungeon);
            Assert.IsTrue(_cycle.IsPaused);
            Assert.Less(FlatDistance(LobbyRules.LobbySpawnPosition(0), _player.transform.position), 0.25f);
            Assert.IsTrue(_farm.IsSeized, "Lobby return does not reset the economy; Start does.");

            yield return WaitUntil(() => _lobby.Phase == LobbyPhase.Lobby, 3f);
            Assert.AreEqual(1, gameOvers, "Auto-return must not re-fire GameOverShown.");
            Assert.IsTrue(_cycle.IsPaused, "Lobby keeps the clock paused.");
            Assert.IsTrue(_economy.IsGameOver);

            int started = 0;
            _lobby.RoundStarted += r => started++;
            Assert.AreEqual(LobbyActionResult.Ok, _lobby.ServerStartRound());
            AssertCleanRoundState(2, 2);
            Assert.AreEqual(1, started);
        }

        [UnityTest]
        public IEnumerator Host_ReturnToLobby_ConfirmWorksImmediately_OnlyInGameOver()
        {
            yield return StartHost(autoReturnSeconds: 30f);
            Assert.AreEqual(LobbyActionResult.Ok, _lobby.ServerStartRound());
            for (int guard = 0; guard < 6 && !_economy.IsGameOver; guard++)
            {
                _economy.ServerAdvanceDay(_economy.DueDay + 1);
            }
            Assert.IsTrue(_economy.IsGameOver);
            yield return null;
            Assert.AreEqual(LobbyPhase.GameOver, _lobby.Phase);
            Assert.IsTrue(_lobby.ServerReturnToLobby(), "Host confirm returns immediately.");
            Assert.AreEqual(LobbyPhase.Lobby, _lobby.Phase);
            Assert.IsFalse(_lobby.ServerReturnToLobby(), "Second return is rejected.");
            Assert.IsTrue(_cycle.IsPaused);
        }
    }
}
```

- [ ] **Step 2: รันให้失敗ก่อน**

Run: `unity test --mode PlayMode --filter ChromaDemo.Tests.LobbyManagerHostTests -o TestResults/lobby-manager-fail.xml`
Expected: FAIL — `LobbyManager`/`LobbyManager.prefab` ไม่มี

- [ ] **Step 3: แก้ `NetworkSession.cs`, `EconomyHud.cs` + สร้าง `LobbyManager.cs`, `LobbyBootstrap.cs`, `LobbyManagerPrefabBuilder.cs`** ตาม Interfaces/semantics

- [ ] **Step 4: rebuild prefab ก่อนรันเทสต์**

ตรวจ `unity status` → เรียกเมนู **ChromaDemo > Lobby > Rebuild LobbyManager Prefab** (หรือ `unity command`) → ไฟล์ `Assets/Resources/Network/LobbyManager.prefab` ถูกสร้าง (มี `NetworkObject` + `LobbyManager`)

- [ ] **Step 5: รันให้ผ่าน + regression ของเดิม**

Run: `unity test --mode PlayMode --filter ChromaDemo.Tests.LobbyManagerHostTests -o TestResults/lobby-manager-pass.xml` และ `--filter ChromaDemo.Tests.DungeonManagerHostTests -o TestResults/dungeon-manager-pass.xml` และ `--filter ChromaDemo.Tests.EconomyManagerTaxTests -o TestResults/economy-tax-pass.xml`
Expected: PASS ทุกชุด

---

### Task 5: Legacy cleanup — เลิกปุ่ม R, ข้อความ GAME OVER ใหม่, `EconomyHud.SuppressGameOverPanel` (+ แก้เทสต์เดิมตามระบุ)

**Files:**
- Modify: `Assets/Scripts/Economy/EconomyInteractor.cs`, `Assets/Scripts/Economy/EconomyRules.cs`
- Modify tests: `Assets/Tests/PlayMode/EconomyRulesTests.cs`, `Assets/Tests/PlayMode/EconomyHudTests.cs` (+1 method), `Assets/Tests/PlayMode/EconomyInteractorTests.cs`

**Interfaces:**
- Consumes: `EconomyRules.GameOverMessage(GameOverReason)`, `EconomyHud.Refresh()`, `EconomyInteractor._interactAction`
- Produces:
  - `EconomyRules.GameOverMessage`: `DebtCeiling` → `"GAME OVER - Farm seized (debt limit reached)"`; `OverdueRounds` → `"GAME OVER - Farm seized (tax overdue)"`; อื่น ๆ `""` (ตัดบรรทัดที่สองที่มี `[R]` ออก)
  - `EconomyInteractor`: ลบ field `_restartAction`, บรรทัดสร้าง `new InputAction("EconomyRestart", ...)`, block dispose, การ enable/disable `_restartAction`, และ block `if (IsServer && _economy != null && _economy.IsSpawned && _economy.IsGameOver && _restartAction != null && _restartAction.WasPressedThisFrame()) { _economy.ServerRestartRun(); }`; คง `_interactAction` และพฤติกรรม E เดิม; doc comment: "…The host (server) can press R…" ลบออก

- [ ] **Step 1: แก้ assertion เดิม + เพิ่มเทสต์ suppression**

`EconomyRulesTests.FormatLines_AndGameOverMessages` (บรรทัด ~290–301):
```csharp
Assert.AreEqual("", EconomyRules.GameOverMessage(GameOverReason.None));
Assert.AreEqual("GAME OVER - Farm seized (debt limit reached)", EconomyRules.GameOverMessage(GameOverReason.DebtCeiling));
Assert.AreEqual("GAME OVER - Farm seized (tax overdue)", EconomyRules.GameOverMessage(GameOverReason.OverdueRounds));
Assert.AreEqual("", EconomyRules.GameOverMessage((GameOverReason)99));
```
`EconomyHudTests.cs` (ทดสอบ `GameOver` เดิม บรรทัด ~151–158): เปลี่ยน
```csharp
Assert.IsTrue(_hud.IsGameOverVisible);
Assert.AreEqual(EconomyRules.GameOverMessage(GameOverReason.OverdueRounds), gameOverText.text);
Assert.IsTrue(_hud.GameOverText.Contains("GAME OVER - Farm seized (tax overdue)"));
Assert.IsFalse(_hud.GameOverText.Contains("[R]"), "Legacy [R] hint is replaced by the lobby flow.");
```
และเพิ่ม method ใหม่ในคลาสเดียวกัน (ใช้ helper/harness เดิมของไฟล์):
```csharp
[UnityTest]
public IEnumerator SuppressGameOverPanel_HidesPanel_AndRestoresWhenCleared()
{
    _hudGo = new GameObject("EconomyHud");
    _hud = _hudGo.AddComponent<EconomyHud>();
    StartEconomy(); // harness เดิมของ EconomyHudTests (farm supplies true, economy money 40)
    yield return null;
    yield return null;
    _hud.Bind(_economy);
    yield return null;
    Assert.AreEqual(1, _economy.ServerAdvanceDay(4));
    Assert.AreEqual(1, _economy.ServerAdvanceDay(7));
    Assert.AreEqual(1, _economy.ServerAdvanceDay(10));
    Assert.IsTrue(_economy.IsGameOver);
    yield return null;
    Assert.IsTrue(_hud.IsGameOverVisible);
    _hud.SuppressGameOverPanel = true;
    yield return null;
    Assert.IsFalse(_hud.IsGameOverVisible, "Lobby HUD owns the game-over overlay when suppression is on.");
    Assert.AreEqual("", _hud.GameOverText);
    _hud.SuppressGameOverPanel = false;
    yield return null;
    Assert.IsTrue(_hud.IsGameOverVisible);
    Assert.AreEqual(EconomyRules.GameOverMessage(GameOverReason.OverdueRounds), _hud.GameOverText);
}
```
> หมายเหตุ: `StartEconomy()` ของ `EconomyHudTests` ตั้ง `_farm.ConfigureServer(..., true, true)` ทำให้ money 40 ถูกใช้ 40 เหลือ 0 แล้วหนี้/ค้างครบ 3 รอบเหมือนเทสต์ `Hud_BoundToEconomy_...` เดิม (ตรวจแล้วว่า `ServerAdvanceDay(4/7/10)` ให้ `OverdueRounds` และ `IsGameOver == true`)
`EconomyInteractorTests.cs`: เปลี่ยนชื่อเทสต์ `GameOver_BlocksInteract_AndHostPressR_RestartsRun` → `GameOver_BlocksInteract_AndRKey_DoesNotRestart` และเปลี่ยน block หลังกด E (บรรทัด ~369–382) เป็น:
```csharp
Press(_keyboard.rKey);
yield return WaitSeconds(0.3f); // helper เดิมของไฟล์ หรือ yield return null หลายเฟรม
Release(_keyboard.rKey);
yield return null;
Assert.IsTrue(_economy.IsGameOver, "R-key restart from Plan 4 is replaced by the lobby flow.");
Assert.AreEqual(0, _economy.Money);
Assert.IsTrue(_farm.IsSeized);

Assert.IsTrue(_economy.ServerRestartRun(), "Server API stays available for the lobby round reset.");
Assert.IsFalse(_economy.IsGameOver);
Assert.AreEqual(40, _economy.Money);
Assert.AreEqual(0, _economy.Debt);
Assert.AreEqual(1, _economy.Round);
Assert.AreEqual(0, _economy.OverdueRounds);
Assert.IsFalse(_farm.IsSeized);
Assert.IsTrue(_farm.IsFarmOpen);
prompt = _interactor.RefreshPrompt();
Assert.IsTrue(prompt.IsActionable);
Assert.AreEqual("Seed stall: [E] Buy 4 seeds (20)", prompt.Text);
```
(ถ้าไฟล์ไม่มี helper `WaitSeconds` ให้เพิ่ม `private static IEnumerator WaitSeconds(float seconds) { float end = Time.time + seconds; while (Time.time < end) yield return null; }`)

- [ ] **Step 2: รันเทสต์เดิมให้เห็นว่า fail ก่อนแก้โค้ด (หรือแก้コードพร้อมกันตามลำดับ) — หลังแก้ครบรัน:**

Run: `unity test --mode PlayMode --filter ChromaDemo.Tests.EconomyRulesTests -o TestResults/economy-rules-pass.xml` และ `--filter ChromaDemo.Tests.EconomyHudTests -o TestResults/economy-hud-pass.xml` และ `--filter ChromaDemo.Tests.EconomyInteractorTests -o TestResults/economy-interactor-pass.xml`
Expected: PASS ทั้ง 3 ชุด (รวม method ใหม่ 1 ตัว)

---

### Task 6: `AudioSettingsPanel` — แผงเสียง 5 แถบตามสัญญา lusiO

**Files:**
- Create: `Assets/Scripts/Lobby/AudioSettingsPanel.cs`
- Test: `Assets/Tests/PlayMode/AudioSettingsPanelTests.cs`

**Interfaces:**
- Consumes: `LobbyRules.VolumeLabels`, `LobbyRules.GetChannelVolume/SetChannelVolume/ResetChannelVolumesToDefaults/FormatVolumePercent`, `LobbyRules.SettingsTitleText/ResetDefaultsLabel/CloseLabel`, `AudioSettingsStore` (via LobbyRules), `AudioManager.Instance?.RefreshSettings()`, `Sfx.Play2D(SfxId)`, `PlayerPrefs.Save()`
- Produces:
  - `ChromaDemo.AudioSettingsPanel : MonoBehaviour`
    - consts: `PanelName = "SettingsPanel"`, `RowsName = "Rows"`, `SliderName = "Slider"`, `LabelName = "Label"`, `ValueTextName = "ValueText"`, `ResetDefaultsButtonName = "ResetDefaultsButton"`, `CloseButtonName = "CloseButton"`, `public static readonly string[] RowNames = { "MasterRow", "MusicRow", "AmbienceRow", "SfxRow", "UiRow" }`
    - `public bool IsOpen { get; private set; }`
    - `public event Action Opened;`
    - `public event Action Closed;`
    - `public void Open()` — `RefreshFromStore()` (slider `SetValueWithoutNotify` + value labels), `SetVisible(true)`, `IsOpen = true`, `Sfx.Play2D(SfxId.UiClick)`, `Opened?.Invoke()`
    - `public void Close()` — `PlayerPrefs.Save()`, `SetVisible(false)`, `IsOpen = false`, `Sfx.Play2D(SfxId.UiBack)`, `Closed?.Invoke()`
    - `public void ResetToDefaults()` — `LobbyRules.ResetChannelVolumesToDefaults()`, `AudioManager.Instance?.RefreshSettings()`, `RefreshFromStore()`, `PlayerPrefs.Save()`, `Sfx.Play2D(SfxId.UiConfirm)`
    - `public void ApplyChannel(int channel, float value)` — `LobbyRules.SetChannelVolume(channel, value)`, `AudioManager.Instance?.RefreshSettings()`; ถ้า channel 0..4 → `slider.SetValueWithoutNotify(clamp01(value))`, `valueText.text = LobbyRules.FormatVolumePercent(clamp01(value))`
    - Hierarchy ที่สร้างใน `Awake()` ใต้ transform ของตัวเอง: `SettingsPanel` (Image) → `SettingsTitleText` (Text = `LobbyRules.SettingsTitleText`), `Rows` → `MasterRow`/`MusicRow`/`AmbienceRow`/`SfxRow`/`UiRow` (แต่ละแถวมี `Label` Text = `VolumeLabels[i]`, `Slider` (min 0 max 1, `onValueChanged` → `ApplyChannel(i, v)`), `ValueText` Text), `ResetDefaultsButton` (Button → `ResetToDefaults` + label text `ResetDefaultsLabel`), `CloseButton` (Button → `Close` + label `CloseLabel`); `Awake` จบด้วย `SetVisible(false)`

- [ ] **Step 1: เขียนเทสต์ที่ยังไม่ผ่าน — `Assets/Tests/PlayMode/AudioSettingsPanelTests.cs`**

```csharp
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChromaDemo.Tests
{
    public class AudioSettingsPanelTests
    {
        private GameObject _panelGo;
        private GameObject _managerGo;
        private AudioSettingsPanel _panel;
        private AudioManager _manager;

        [SetUp]
        public void SetUp()
        {
            AudioSettingsStore.ResetAll();
            PlayerPrefs.Save();
            _managerGo = new GameObject("TestAudioManager");
            _manager = _managerGo.AddComponent<AudioManager>(); // local-only singleton
            _panelGo = new GameObject("SettingsRoot");
            _panel = _panelGo.AddComponent<AudioSettingsPanel>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_panelGo != null) Object.DestroyImmediate(_panelGo);
            if (_managerGo != null) Object.DestroyImmediate(_managerGo);
            AudioSettingsStore.ResetAll();
            PlayerPrefs.Save();
        }

        private Slider RowSlider(int channel)
        {
            return _panel.transform.Find("SettingsPanel/Rows/" + AudioSettingsPanel.RowNames[channel] + "/Slider").GetComponent<Slider>();
        }

        private Text RowValue(int channel)
        {
            return _panel.transform.Find("SettingsPanel/Rows/" + AudioSettingsPanel.RowNames[channel] + "/ValueText").GetComponent<Text>();
        }

        [Test]
        public void Panel_BuildsFiveRows_WithDefaults_AndLabels()
        {
            Assert.IsFalse(_panel.IsOpen);
            Assert.IsFalse(_panelGo.transform.Find("SettingsPanel").gameObject.activeSelf);
            Assert.AreEqual("Audio Settings", _panel.transform.Find("SettingsPanel/SettingsTitleText").GetComponent<Text>().text);
            Assert.AreEqual("Reset to Defaults", _panel.transform.Find("SettingsPanel/ResetDefaultsButton/Label").GetComponent<Text>().text);
            Assert.AreEqual("Close", _panel.transform.Find("SettingsPanel/CloseButton/Label").GetComponent<Text>().text);

            float[] defaults = { AudioSettingsStore.DefaultMaster, AudioSettingsStore.DefaultMusic, AudioSettingsStore.DefaultAmbience, AudioSettingsStore.DefaultSfx, AudioSettingsStore.DefaultUi };
            string[] percents = { "80%", "60%", "50%", "80%", "70%" };
            for (int i = 0; i < 5; i++)
            {
                string row = "SettingsPanel/Rows/" + AudioSettingsPanel.RowNames[i];
                Assert.AreEqual(LobbyRules.VolumeLabels[i], _panel.transform.Find(row + "/Label").GetComponent<Text>().text);
                Assert.AreEqual(defaults[i], RowSlider(i).value, 0.0001f);
                Assert.AreEqual(percents[i], RowValue(i).text);
            }

            _panel.Open();
            Assert.IsTrue(_panel.IsOpen);
            Assert.IsTrue(_panelGo.transform.Find("SettingsPanel").gameObject.activeSelf);
            Assert.AreEqual(SfxId.UiClick, _manager.LastPlayedSfx);
        }

        [UnityTest]
        public IEnumerator SliderChange_WritesStore_RefreshesAudioManager_AndUpdatesLabel()
        {
            _panel.Open();
            yield return null;
            RowSlider(0).value = 0.25f; // Master
            Assert.AreEqual(0.25f, AudioSettingsStore.Master, 0.0001f);
            Assert.AreEqual(0.25f, _manager.MasterVolume, 0.0001f, "RefreshSettings pushes the new value to AudioManager.");
            Assert.AreEqual("25%", RowValue(0).text);

            RowSlider(1).value = 0.5f; // Music
            Assert.AreEqual(0.5f, AudioSettingsStore.Music, 0.0001f);
            Assert.AreEqual(0.5f, _manager.MusicVolume, 0.0001f);
            Assert.AreEqual("50%", RowValue(1).text);

            RowSlider(4).value = 0f; // UI
            Assert.AreEqual(0f, AudioSettingsStore.Ui, 0.0001f);
            Assert.AreEqual(0f, _manager.UiVolume, 0.0001f);
            Assert.AreEqual("0%", RowValue(4).text);

            _panel.ApplyChannel(-1, 0.5f);
            _panel.ApplyChannel(5, 0.5f);
            Assert.AreEqual(0f, AudioSettingsStore.Ui, 0.0001f, "Out-of-range channel is ignored.");
            Assert.AreEqual("50%", RowValue(1).text);
        }

        [Test]
        public void ResetToDefaults_SetsDefaultValues_KeepsKeys_AndPlaysConfirm()
        {
            for (int i = 0; i < 5; i++) LobbyRules.SetChannelVolume(i, 0.1f);
            _panel.Open();
            Assert.AreEqual(0.1f, _manager.MasterVolume, 0.0001f);

            Button reset = _panel.transform.Find("SettingsPanel/ResetDefaultsButton").GetComponent<Button>();
            reset.onClick.Invoke();

            Assert.AreEqual(AudioSettingsStore.DefaultMaster, AudioSettingsStore.Master, 0.0001f);
            Assert.AreEqual(AudioSettingsStore.DefaultMusic, AudioSettingsStore.Music, 0.0001f);
            Assert.AreEqual(AudioSettingsStore.DefaultAmbience, AudioSettingsStore.Ambience, 0.0001f);
            Assert.AreEqual(AudioSettingsStore.DefaultSfx, AudioSettingsStore.Sfx, 0.0001f);
            Assert.AreEqual(AudioSettingsStore.DefaultUi, AudioSettingsStore.Ui, 0.0001f);
            Assert.IsTrue(PlayerPrefs.HasKey(AudioSettingsStore.MasterKey), "Reset to Defaults must not call AudioSettingsStore.ResetAll().");
            Assert.IsTrue(PlayerPrefs.HasKey(AudioSettingsStore.MusicKey));
            Assert.IsTrue(PlayerPrefs.HasKey(AudioSettingsStore.AmbienceKey));
            Assert.IsTrue(PlayerPrefs.HasKey(AudioSettingsStore.SfxKey));
            Assert.IsTrue(PlayerPrefs.HasKey(AudioSettingsStore.UiKey));
            Assert.AreEqual(AudioSettingsStore.DefaultMaster, _manager.MasterVolume, 0.0001f);
            Assert.AreEqual(AudioSettingsStore.DefaultUi, _manager.UiVolume, 0.0001f);
            float[] defaults = { AudioSettingsStore.DefaultMaster, AudioSettingsStore.DefaultMusic, AudioSettingsStore.DefaultAmbience, AudioSettingsStore.DefaultSfx, AudioSettingsStore.DefaultUi };
            for (int i = 0; i < 5; i++) Assert.AreEqual(defaults[i], RowSlider(i).value, 0.0001f);
            Assert.AreEqual("80%", RowValue(0).text);
            Assert.AreEqual("70%", RowValue(4).text);
            Assert.AreEqual(SfxId.UiConfirm, _manager.LastPlayedSfx);
            Assert.IsTrue(_panel.IsOpen);
        }

        [UnityTest]
        public IEnumerator OpenClose_TogglesVisibility_PersistsPrefs_AndPlaysUiSounds()
        {
            _panel.Open();
            yield return null;
            RowSlider(3).value = 0.35f; // SFX
            Assert.AreEqual(0.35f, AudioSettingsStore.Sfx, 0.0001f);
            Assert.AreEqual(0.35f, _manager.SfxVolume, 0.0001f);
            Assert.AreEqual("35%", RowValue(3).text);

            Button close = _panel.transform.Find("SettingsPanel/CloseButton").GetComponent<Button>();
            close.onClick.Invoke();
            Assert.IsFalse(_panel.IsOpen);
            Assert.IsFalse(_panelGo.transform.Find("SettingsPanel").gameObject.activeSelf);
            Assert.AreEqual(SfxId.UiBack, _manager.LastPlayedSfx);
            Assert.AreEqual(0.35f, PlayerPrefs.GetFloat(AudioSettingsStore.SfxKey, -1f), 0.0001f, "Saved value stays after Close.");

            yield return new WaitForSecondsRealtime(0.1f);
            _panel.Open();
            Assert.IsTrue(_panel.IsOpen);
            Assert.AreEqual(0.35f, RowSlider(3).value, 0.0001f, "Re-opening shows the stored value.");
            Assert.AreEqual("Master", _panel.transform.Find("SettingsPanel/Rows/MasterRow/Label").GetComponent<Text>().text);
        }
    }
}
```

- [ ] **Step 2: รันให้失敗ก่อน**

Run: `unity test --mode PlayMode --filter ChromaDemo.Tests.AudioSettingsPanelTests -o TestResults/audio-settings-fail.xml`
Expected: FAIL — `AudioSettingsPanel` ไม่มี

- [ ] **Step 3: Implement `AudioSettingsPanel.cs`** ตาม Interfaces (Slider สร้างด้วยโค้ด: GameObject + `Slider` component, `fillRect = fillArea/fill`, `handleRect = handleSlideArea/handle`, `targetGraphic = handleImage`, `direction = Slider.Direction.LeftToRight`, `minValue = 0f`, `maxValue = 1f`, `wholeNumbers = false`, `interactable = true`; อย่าให้ `onValueChanged` ถูก trigger ตอน `RefreshFromStore` — ใช้ `SetValueWithoutNotify`; ตั้ง label texts ตรงตาม `LobbyRules`)

- [ ] **Step 4: รันให้ผ่าน**

Run: `unity test --mode PlayMode --filter ChromaDemo.Tests.AudioSettingsPanelTests -o TestResults/audio-settings-pass.xml`
Expected: PASS 4/4

---

### Task 7: `LobbyHud` + ปุ่ม Create Room/Join/Quit + cursor + `FirstPersonController` public cursor methods

**Files:**
- Create: `Assets/Scripts/Lobby/LobbyHud.cs`
- Modify: `Assets/Scripts/Network/ConnectionMenu.cs`, `Assets/Scripts/Player/FirstPersonController.cs`
- Test: `Assets/Tests/PlayMode/LobbyHudTests.cs` (พอร์ต 47934)

**Interfaces:**
- Consumes: `LobbyManager` (`Phase`, `RoundNumber`, `PlayerCount`, `GetPlayer`, `IsServer`, `IsSpawned`, `NetworkManager`, `BoundEconomy`, `ServerStartRound()`, `ServerReturnToLobby()`), `NetworkSession` (`IsActive`, `Leave()`), `AudioSettingsPanel`, `LobbyRules`, `FirstPersonController.UnlockCursor()/LockCursor()`, `Sfx.Play2D(SfxId)`, `EconomyHud` (ไม่ผูกตรง — suppression อยู่ที่ `LobbyBootstrap`)
- Produces:
  - `NetworkSession`: (จาก Task 4) `StartHost(ushort port, bool holdInLobby = false)`
  - `ConnectionMenu`: ปุ่ม Host label = `LobbyRules.CreateRoomLabel`; `RequestHost()` เรียก `session.StartHost(port, true)` (คง GameObject names `ConnectionCanvas/ConnectionPanel/{AddressInput,PortInput,HostButton,JoinButton,LeaveButton,StatusText}` และ flow ตรวจ address/port/status เดิมทั้งหมด; `RequestJoin`/`RequestLeave` ไม่เปลี่ยน)
  - `FirstPersonController`: `public void LockCursor()` และ `public void UnlockCursor()` (เปลี่ยน access modifier จาก private เดิม — เนื้อหา/ฟิลด์/พฤติกรรมเหมือนเดิมทุกอย่าง)
  - `ChromaDemo.LobbyHud : MonoBehaviour`:
    - consts: `CanvasName = "LobbyCanvas"`, `MainPanelName = "MainPanel"`, `TitleTextName = "TitleText"`, `SettingsButtonName = "SettingsButton"`, `QuitButtonName = "QuitButton"`, `LobbyPanelName = "LobbyPanel"`, `LobbyTitleTextName = "LobbyTitleText"`, `PlayerListTextName = "PlayerListText"`, `LobbyStatusTextName = "LobbyStatusText"`, `StartButtonName = "StartButton"`, `GameOverPanelName = "GameOverPanel"`, `GameOverTitleTextName = "GameOverTitleText"`, `GameOverHintTextName = "GameOverHintText"`, `ReturnToLobbyButtonName = "ReturnToLobbyButton"`, `SettingsRootName = "SettingsRoot"`
    - `[SerializeField] private NetworkSession session;` (null → `FindFirstObjectByType<NetworkSession>()` ใน `Awake`)
    - `public LobbyManager BoundLobby { get; private set; }`, `public NetworkSession BoundSession => _session;`, `public AudioSettingsPanel SettingsPanel => _settingsPanel;`, `public Action QuitHandler { get; set; }`
    - `public bool IsMainPanelVisible`, `public bool IsLobbyPanelVisible`, `public bool IsGameOverPanelVisible`, `public bool IsSettingsOpen`
    - `public string PlayerListText`, `public string LobbyStatusText`, `public string GameOverTitleText`, `public string GameOverHintText` (อ่านจาก Text ที่สร้าง)
    - `public void Bind(LobbyManager lobby)` (idempotent; เก็บ `_lobby`)
    - `public void OpenSettings()` — ถ้า `_settingsPanel.IsOpen` return; เรียก `_settingsPanel.Open()`
    - `public void RequestStart()` — `bool ok = _lobby != null && _lobby.IsServer && _lobby.IsSpawned && _lobby.ServerStartRound() == LobbyActionResult.Ok; Sfx.Play2D(ok ? SfxId.UiConfirm : SfxId.UiError);`
    - `public void RequestReturnToLobby()` — `bool ok = _lobby != null && _lobby.IsServer && _lobby.IsSpawned && _lobby.ServerReturnToLobby(); Sfx.Play2D(ok ? SfxId.UiConfirm : SfxId.UiError);`
    - `public void RequestQuit()` — `Sfx.Play2D(SfxId.UiClick); NetworkSession s = _session != null ? _session : FindFirstObjectByType<NetworkSession>(); if (s != null && s.IsActive) s.Leave(); PlayerPrefs.Save(); Action handler = QuitHandler; if (handler != null) handler(); else DefaultQuit();`
    - private `static void DefaultQuit()`: `#if UNITY_EDITOR UnityEditor.EditorApplication.isPlaying = false; #else Application.Quit(); #endif`
    - Hierarchy (`LobbyCanvas` เป็น Canvas ScreenSpaceOverlay + CanvasScaler + GraphicRaycaster ใต้ transform ของ LobbyHud):
      - `LobbyCanvas/MainPanel` (Image) → `TitleText` (`LobbyRules.MainTitleText`), `SettingsButton` (label `SettingsLabel`, onClick → `OpenSettings`), `QuitButton` (label `QuitLabel`, onClick → `RequestQuit`)
      - `LobbyCanvas/LobbyPanel` (Image) → `LobbyTitleText` (`LobbyTitleText`), `PlayerListText` (multi-line, верхний-left), `LobbyStatusText`, `StartButton` (label `StartLabel`, onClick → `RequestStart`), `SettingsButton` (onClick → `OpenSettings`), `QuitButton` (onClick → `RequestQuit`)
      - `LobbyCanvas/GameOverPanel` (Image) → `GameOverTitleText`, `GameOverHintText`, `ReturnToLobbyButton` (label `ReturnToLobbyLabel`, onClick → `RequestReturnToLobby`)
      - `LobbyCanvas/SettingsRoot` (GameObject) + `AudioSettingsPanel` component (สร้าง `SettingsPanel` เอง)
      - ปุ่มทุกปุ่มใช้ helper เดียวกับ `ConnectionMenu.CreateButton` (Image + Button + Text child ชื่อ `"Label"`, `SetTopLeft`) — ห้ามสร้าง `EventSystem` ใน `Awake`; ใน `Start()` ถ้า `FindFirstObjectByType<EventSystem>() == null` สร้าง `"LobbyEventSystem"` (`EventSystem` + `InputSystemUIInputModule` + `AssignDefaultActions()`); `MainPanel` วาง top-right (16,16, 360×200) ไม่ทับ `ConnectionPanel` top-left
    - `Update()`: ถ้า `_session == null` → `_session = FindFirstObjectByType<NetworkSession>()` (แก้ปัญหา HUD ถูกสร้างก่อนมี session); หา `LobbyManager` ที่ spawned (`FindObjectsByType<LobbyManager>(None)` ตัวแรกที่ `IsSpawned`) ถ้าไม่ใช่ `_lobby` → `Bind(found)`; ถ้า `_lobby != null && !_lobby.IsSpawned` → `Bind(null)`; `RefreshUi()`; `UpdateCursor()`
    - `RefreshUi()`:
      - `bool sessionActive = _session != null && _session.IsActive;`
      - `MainPanel.SetActive(!sessionActive)` (ถ้า `_session == null` → แสดง MainPanel)
      - `bool inLobby = _lobby != null && _lobby.IsSpawned && _lobby.Phase == LobbyPhase.Lobby;`
      - `bool inGameOver = _lobby != null && _lobby.IsSpawned && _lobby.Phase == LobbyPhase.GameOver;`
      - `LobbyPanel.SetActive(inLobby)`; `GameOverPanel.SetActive(inGameOver)`
      - ถ้า `inLobby`: รวม `List<ulong>` จาก `_lobby.PlayerCount`/`GetPlayer(i)` → `PlayerListText = LobbyRules.FormatPlayerList(list, localClientId)` (localClientId จาก `_lobby.NetworkManager != null ? _lobby.NetworkManager.LocalClientId : 0UL`); `LobbyStatusText = LobbyRules.FormatLobbyStatus(_lobby.PlayerCount, _lobby.IsServer)`; `_startButton.gameObject.SetActive(_lobby.IsServer)`; `_startButton.interactable = _lobby.IsServer`
      - ถ้า `inGameOver`: `_gameOverTitleText.text = LobbyRules.FormatGameOverTitle(_lobby.BoundEconomy != null ? _lobby.BoundEconomy.GameOverReason : GameOverReason.None)`; `_gameOverHintText.text = _lobby.IsServer ? LobbyRules.GameOverHostHintText : LobbyRules.GameOverReturningText`; `_returnButton.gameObject.SetActive(_lobby.IsServer)`
    - `UpdateCursor()`:
      - `bool overlayNeedsCursor = IsLobbyPanelVisible || IsGameOverPanelVisible || IsSettingsOpen;`
      - `FirstPersonController fpc = ResolveLocalFpc();` (`NetworkManager nm = _lobby != null ? _lobby.NetworkManager : null; if (nm != null && nm.LocalClient != null && nm.LocalClient.PlayerObject != null) return nm.LocalClient.PlayerObject.GetComponent<FirstPersonController>(); return null;`)
      - ถ้า `fpc != null`: `if (overlayNeedsCursor) fpc.UnlockCursor(); else if (_lastOverlayNeedsCursor) fpc.LockCursor();`
      - `_lastOverlayNeedsCursor = overlayNeedsCursor;`

- [ ] **Step 1: เขียนเทสต์ที่ยังไม่ผ่าน — `Assets/Tests/PlayMode/LobbyHudTests.cs`**

```csharp
using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChromaDemo.Tests
{
    public class LobbyHudTests
    {
        private const ushort TestPort = 47934;
        private const string Canvas = "LobbyCanvas/";
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private NetworkManager _manager;
        private GameObject _managerGo;
        private GameObject _hudGo;
        private LobbyHud _hud;
        private AudioManager _audio;
        private GameObject _audioGo;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        [SetUp]
        public void SetUp()
        {
            AudioSettingsStore.ResetAll();
            PlayerPrefs.Save();
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            foreach (GameObject go in _spawned) if (go != null) UnityEngine.Object.Destroy(go);
            _spawned.Clear();
            if (_hudGo != null) UnityEngine.Object.Destroy(_hudGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            if (_audioGo != null) UnityEngine.Object.Destroy(_audioGo);
            yield return null;
            yield return null;
            foreach (LobbyManager leftover in UnityEngine.Object.FindObjectsByType<LobbyManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (DayNightCycle leftover in UnityEngine.Object.FindObjectsByType<DayNightCycle>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (EconomyManager leftover in UnityEngine.Object.FindObjectsByType<EconomyManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (NetworkPlayer leftover in UnityEngine.Object.FindObjectsByType<NetworkPlayer>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (NetworkManager leftover in UnityEngine.Object.FindObjectsByType<NetworkManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            AudioSettingsStore.ResetAll();
            PlayerPrefs.Save();
        }

        private LobbyHud CreateHud()
        {
            _hudGo = new GameObject("LobbyHud");
            _hud = _hudGo.AddComponent<LobbyHud>();
            return _hud;
        }

        private IEnumerator StartHostWithLobby(out LobbyManager lobby, out DayNightCycle cycle, out EconomyManager economy)
        {
            GameObject playerPrefab = Resources.Load<GameObject>("Network/NetworkPlayer");
            GameObject cyclePrefab = Resources.Load<GameObject>("Network/DayNightCycle");
            GameObject economyPrefab = Resources.Load<GameObject>("Network/EconomyManager");
            GameObject lobbyPrefab = Resources.Load<GameObject>("Network/LobbyManager");
            Assert.IsNotNull(playerPrefab);
            Assert.IsNotNull(cyclePrefab);
            Assert.IsNotNull(economyPrefab);
            Assert.IsNotNull(lobbyPrefab);

            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport, PlayerPrefab = playerPrefab };
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(playerPrefab);
            _manager.AddNetworkPrefab(cyclePrefab);
            _manager.AddNetworkPrefab(economyPrefab);
            _manager.AddNetworkPrefab(lobbyPrefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            NetworkSession session = _managerGo.AddComponent<NetworkSession>();
            Assert.IsTrue(session.StartHost(TestPort, true));

            GameObject cycleGo = UnityEngine.Object.Instantiate(cyclePrefab);
            _spawned.Add(cycleGo);
            cycle = cycleGo.GetComponent<DayNightCycle>();
            cycleGo.GetComponent<NetworkObject>().Spawn(true);
            GameObject economyGo = UnityEngine.Object.Instantiate(economyPrefab);
            _spawned.Add(economyGo);
            economy = economyGo.GetComponent<EconomyManager>();
            economyGo.GetComponent<NetworkObject>().Spawn(true);
            GameObject lobbyGo = UnityEngine.Object.Instantiate(lobbyPrefab);
            _spawned.Add(lobbyGo);
            lobby = lobbyGo.GetComponent<LobbyManager>();
            lobby.ConfigureServer(30f);
            lobbyGo.GetComponent<NetworkObject>().Spawn(true);

            yield return WaitUntil(() => lobby.BoundCycle == cycle && lobby.BoundEconomy == economy, 3f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Hud_WithoutSession_ShowsMainPanel_AndOpensSettings()
        {
            CreateHud();
            yield return null;
            Assert.IsTrue(_hud.IsMainPanelVisible);
            Assert.IsFalse(_hud.IsLobbyPanelVisible);
            Assert.IsFalse(_hud.IsGameOverPanelVisible);
            Assert.IsFalse(_hud.IsSettingsOpen);
            Assert.AreEqual("Settings", _hud.transform.Find(Canvas + "MainPanel/SettingsButton/Label").GetComponent<Text>().text);
            Assert.AreEqual("Quit Game", _hud.transform.Find(Canvas + "MainPanel/QuitButton/Label").GetComponent<Text>().text);
            Assert.IsNotNull(_hud.transform.Find(Canvas + "LobbyPanel/StartButton").GetComponent<Button>());
            Assert.IsNotNull(_hud.transform.Find(Canvas + "GameOverPanel/ReturnToLobbyButton").GetComponent<Button>());

            _hud.transform.Find(Canvas + "MainPanel/SettingsButton").GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.IsTrue(_hud.IsSettingsOpen);
            Assert.IsTrue(_hud.transform.Find(Canvas + "SettingsRoot/SettingsPanel").gameObject.activeSelf);

            _hud.transform.Find(Canvas + "SettingsRoot/SettingsPanel/CloseButton").GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.IsFalse(_hud.IsSettingsOpen);
        }

        [UnityTest]
        public IEnumerator Hud_SettingsSliders_FollowAudioContract_And_ResetDefaults()
        {
            _audioGo = new GameObject("TestAudioManager");
            _audio = _audioGo.AddComponent<AudioManager>();
            CreateHud();
            yield return null;
            _hud.OpenSettings();
            yield return null;
            Assert.AreEqual(SfxId.UiClick, _audio.LastPlayedSfx);

            Slider master = _hud.transform.Find(Canvas + "SettingsRoot/SettingsPanel/Rows/MasterRow/Slider").GetComponent<Slider>();
            master.value = 0.3f;
            Assert.AreEqual(0.3f, AudioSettingsStore.Master, 0.0001f);
            Assert.AreEqual(0.3f, _audio.MasterVolume, 0.0001f);
            Assert.AreEqual("30%", _hud.transform.Find(Canvas + "SettingsRoot/SettingsPanel/Rows/MasterRow/ValueText").GetComponent<Text>().text);

            _hud.transform.Find(Canvas + "SettingsRoot/SettingsPanel/ResetDefaultsButton").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(AudioSettingsStore.DefaultMaster, AudioSettingsStore.Master, 0.0001f);
            Assert.AreEqual(AudioSettingsStore.DefaultMaster, _audio.MasterVolume, 0.0001f);
            Assert.AreEqual(SfxId.UiConfirm, _audio.LastPlayedSfx);
            Assert.IsTrue(PlayerPrefs.HasKey(AudioSettingsStore.MasterKey));

            _hud.transform.Find(Canvas + "SettingsRoot/SettingsPanel/CloseButton").GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.IsFalse(_hud.IsSettingsOpen);
            Assert.AreEqual(SfxId.UiBack, _audio.LastPlayedSfx);
        }

        [UnityTest]
        public IEnumerator Hud_Quit_LeavesSession_ThenInvokesHandler()
        {
            CreateHud();
            GameObject playerPrefab = Resources.Load<GameObject>("Network/NetworkPlayer");
            Assert.IsNotNull(playerPrefab);
            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport, PlayerPrefab = playerPrefab };
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(playerPrefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            NetworkSession session = _managerGo.AddComponent<NetworkSession>();
            Assert.IsTrue(session.StartHost(TestPort));
            yield return null;
            yield return null;
            int quitCalled = 0;
            bool activeAtQuit = true;
            _hud.QuitHandler = () =>
            {
                quitCalled++;
                activeAtQuit = session.IsActive;
            };

            _hud.transform.Find(Canvas + "MainPanel/QuitButton").GetComponent<Button>().onClick.Invoke();
            yield return WaitUntil(() => quitCalled == 1, 2f);
            Assert.IsFalse(activeAtQuit, "Quit must leave the netcode session before invoking the quit handler.");
            Assert.IsFalse(session.IsActive);
            Assert.AreEqual(NetworkSession.DisconnectedStatus, session.Status);
            yield return null;
            Assert.IsTrue(_hud.IsMainPanelVisible);
        }

        [UnityTest]
        public IEnumerator Hud_HostLobby_ShowsPlayerList_StartOnlyForHost_AndHidesOnPlaying()
        {
            CreateHud();
            LobbyManager lobby;
            DayNightCycle cycle;
            EconomyManager economy;
            yield return StartHostWithLobby(out lobby, out cycle, out economy);
            yield return WaitUntil(() => _hud.BoundLobby == lobby, 2f);
            yield return null;

            Assert.IsFalse(_hud.IsMainPanelVisible, "Connected peers hide the pre-connection main panel.");
            Assert.IsTrue(_hud.IsLobbyPanelVisible);
            Assert.IsFalse(_hud.IsGameOverPanelVisible);
            Assert.AreEqual("Player 1 (Host) (You)", _hud.PlayerListText);
            Assert.AreEqual(LobbyRules.FormatLobbyStatus(1, true), _hud.LobbyStatusText);
            Button start = _hud.transform.Find(Canvas + "LobbyPanel/StartButton").GetComponent<Button>();
            Assert.IsTrue(start.gameObject.activeSelf);
            Assert.IsTrue(start.interactable);
            Assert.IsTrue(cycle.IsPaused);

            start.onClick.Invoke();
            yield return WaitUntil(() => lobby.Phase == LobbyPhase.Playing, 2f);
            yield return null;
            Assert.IsFalse(_hud.IsLobbyPanelVisible);
            Assert.IsFalse(_hud.IsGameOverPanelVisible);
            Assert.IsFalse(cycle.IsPaused);
            Assert.AreEqual(1, lobby.RoundNumber);
        }

        [UnityTest]
        public IEnumerator Hud_GameOverPanel_ShowsResult_And_ReturnToLobbyWorks()
        {
            CreateHud();
            LobbyManager lobby;
            DayNightCycle cycle;
            EconomyManager economy;
            yield return StartHostWithLobby(out lobby, out cycle, out economy);
            yield return WaitUntil(() => _hud.BoundLobby == lobby, 2f);
            Assert.AreEqual(LobbyActionResult.Ok, lobby.ServerStartRound());
            yield return null;

            while (!economy.IsGameOver) economy.ServerAdvanceDay(economy.DueDay + 1);
            yield return WaitUntil(() => lobby.Phase == LobbyPhase.GameOver, 2f);
            yield return null;

            Assert.IsTrue(_hud.IsGameOverPanelVisible);
            Assert.IsFalse(_hud.IsLobbyPanelVisible);
            Assert.AreEqual(LobbyRules.FormatGameOverTitle(GameOverReason.OverdueRounds), _hud.GameOverTitleText);
            Assert.AreEqual(LobbyRules.GameOverHostHintText, _hud.GameOverHintText);
            Button back = _hud.transform.Find(Canvas + "GameOverPanel/ReturnToLobbyButton").GetComponent<Button>();
            Assert.IsTrue(back.gameObject.activeSelf);

            back.onClick.Invoke();
            yield return WaitUntil(() => lobby.Phase == LobbyPhase.Lobby, 2f);
            yield return null;
            Assert.IsTrue(_hud.IsLobbyPanelVisible);
            Assert.IsFalse(_hud.IsGameOverPanelVisible);
            Assert.IsTrue(cycle.IsPaused);
        }
    }
}
```

- [ ] **Step 2: รันให้失敗ก่อน**

Run: `unity test --mode PlayMode --filter ChromaDemo.Tests.LobbyHudTests -o TestResults/lobby-hud-fail.xml`
Expected: FAIL — `LobbyHud` ไม่มี

- [ ] **Step 3: Implement `LobbyHud.cs` + แก้ `ConnectionMenu.cs` (label + `StartHost(port, true)`) + `FirstPersonController.cs` (public `LockCursor`/`UnlockCursor`)** ตาม Interfaces

- [ ] **Step 4: รันให้ผ่าน + regression**

Run: `unity test --mode PlayMode --filter ChromaDemo.Tests.LobbyHudTests -o TestResults/lobby-hud-pass.xml` และ `--filter ChromaDemo.Tests.FirstPersonControllerPlayModeTests -o TestResults/fpc-pass.xml` และ `--filter ChromaDemo.Tests.CoopHostPlayModeTests -o TestResults/coop-host-pass.xml`
Expected: PASS ทุกชุด

---

### Task 8: Wiring ฉาก `Coop_Test` + `LobbyBootstrap` ใน builder + `LobbySceneTests` + full suite + ตรวจรับมือ 2 อินสแตนซ์

**Files:**
- Modify: `Assets/Editor/CoopTestSceneBuilder.cs` (แทรกต่อท้ายเท่านั้น; `LobbyBootstrap` มาจาก Task 4)
- Generated: `Assets/Resources/Network/LobbyManager.prefab`, `Assets/Scenes/Coop_Test.unity`
- Test: `Assets/Tests/PlayMode/LobbySceneTests.cs` (พอร์ต 47935)

**Interfaces:**
- Consumes: `LobbyManagerPrefabBuilder.PrefabPath/Build()`, `LobbyHud`, `LobbyBootstrap`, `EconomyHud`, `NetworkSession`, existing scene objects
- Produces: ฉาก `Coop_Test.unity` มี:
  - `LobbyHud` GameObject (component `LobbyHud`; serialized `session` ผูกกับ `NetworkSession` บน `NetworkManager`)
  - `NetworkManager` มี `LobbyBootstrap` (serialized `networkManager`, `lobbyPrefab`, `economyHud` ผูกครบ)
  - `NetworkManager.NetworkConfig.Prefabs` มี prefab `LobbyManager`
  - block เดิมทุกบรรทัด (room, NetworkManager/NetworkSession, ConnectionMenu, DayNight, Farm, Audio, Economy, Item, PlayerHud, Dungeon) คงอยู่ไม่แก้

- [ ] **Step 1: เขียนเทสต์ที่ยังไม่ผ่าน — `Assets/Tests/PlayMode/LobbySceneTests.cs`**

```csharp
using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChromaDemo.Tests
{
    public class LobbySceneTests
    {
        private const ushort TestPort = 47935;
        private const string Canvas = "LobbyCanvas/";

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private static IEnumerator LoadCoopScene()
        {
            yield return SceneManager.LoadSceneAsync("Coop_Test", LoadSceneMode.Single);
            yield return null;
            yield return null;
        }

        private static IEnumerator StopHost(NetworkSession session, NetworkManager nm)
        {
            session.Leave();
            float deadline = Time.realtimeSinceStartup + 5f;
            while (nm.IsListening && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (NetworkManager candidate in UnityEngine.Object.FindObjectsByType<NetworkManager>(FindObjectsSortMode.None))
            {
                if (candidate != null && candidate.IsListening) candidate.Shutdown();
            }
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Scene_HasLobbyWiring_WithoutHost()
        {
            yield return LoadCoopScene();
            LobbyHud hud = UnityEngine.Object.FindFirstObjectByType<LobbyHud>();
            Assert.IsNotNull(hud, "LobbyHud missing from Coop_Test.");
            NetworkManager nm = UnityEngine.Object.FindFirstObjectByType<NetworkManager>();
            Assert.IsNotNull(nm);
            LobbyBootstrap bootstrap = nm.GetComponent<LobbyBootstrap>();
            Assert.IsNotNull(bootstrap, "LobbyBootstrap must sit on the NetworkManager object.");
            Assert.IsNotNull(bootstrap.GetComponent<NetworkManager>());
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<LobbyManager>(), "LobbyManager must only exist after hosting starts.");

            bool lobbyPrefabRegistered = false;
            foreach (NetworkPrefab entry in nm.NetworkConfig.Prefabs.Prefabs)
            {
                if (entry.Prefab != null && entry.Prefab.GetComponent<LobbyManager>() != null) lobbyPrefabRegistered = true;
            }
            Assert.IsTrue(lobbyPrefabRegistered, "LobbyManager prefab must be registered on NetworkManager.");

            Assert.IsTrue(hud.transform.Find(Canvas + "MainPanel").gameObject.activeSelf);
            Assert.IsFalse(hud.transform.Find(Canvas + "LobbyPanel").gameObject.activeSelf);
            Assert.IsFalse(hud.transform.Find(Canvas + "GameOverPanel").gameObject.activeSelf);
            Assert.IsNotNull(hud.transform.Find(Canvas + "MainPanel/SettingsButton").GetComponent<Button>());
            Assert.IsNotNull(hud.transform.Find(Canvas + "MainPanel/QuitButton").GetComponent<Button>());
            Assert.AreEqual("Settings", hud.transform.Find(Canvas + "MainPanel/SettingsButton/Label").GetComponent<Text>().text);
            Assert.AreEqual("Quit Game", hud.transform.Find(Canvas + "MainPanel/QuitButton/Label").GetComponent<Text>().text);

            // HostButton keeps its legacy GameObject name (CoopSceneTests) but shows the lobby label.
            Text hostLabel = GameObject.Find("ConnectionCanvas/ConnectionPanel/HostButton/Label").GetComponent<Text>();
            Assert.AreEqual("Create Room", hostLabel.text);
            Assert.AreEqual("Join", GameObject.Find("ConnectionCanvas/ConnectionPanel/JoinButton/Label").GetComponent<Text>().text);

            // Existing HUDs stay hidden before hosting (legacy invariants).
            Assert.IsFalse(GameObject.Find("EconomyCanvas") != null && GameObject.Find("EconomyCanvas").GetComponent<Canvas>().enabled);
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<DayNightCycle>());
        }

        [UnityTest]
        public IEnumerator Host_LegacyStartHost_SkipsLobby_StartsInPlaying()
        {
            yield return LoadCoopScene();
            NetworkManager nm = UnityEngine.Object.FindFirstObjectByType<NetworkManager>();
            NetworkSession session = nm.GetComponent<NetworkSession>();
            nm.SetSingleton();
            Assert.IsTrue(session.StartHost(TestPort));
            yield return WaitUntil(() => nm.IsHost && nm.LocalClient != null && nm.LocalClient.PlayerObject != null, 5f);
            LobbyManager lobby = null;
            DayNightCycle cycle = null;
            yield return WaitUntil(() => (lobby = UnityEngine.Object.FindFirstObjectByType<LobbyManager>()) != null && lobby.IsSpawned
                && (cycle = UnityEngine.Object.FindFirstObjectByType<DayNightCycle>()) != null && cycle.IsSpawned, 5f);
            yield return WaitUntil(() => lobby.BoundCycle == cycle, 3f);
            yield return null;
            Assert.IsFalse(session.StartInLobby);
            Assert.AreEqual(LobbyPhase.Playing, lobby.Phase);
            Assert.AreEqual(1, lobby.RoundNumber);
            Assert.IsFalse(cycle.IsPaused, "Legacy StartHost must not hold the clock paused.");
            LobbyHud hud = UnityEngine.Object.FindFirstObjectByType<LobbyHud>();
            yield return WaitUntil(() => hud.BoundLobby == lobby, 2f);
            yield return null;
            Assert.IsFalse(hud.IsMainPanelVisible);
            Assert.IsFalse(hud.IsLobbyPanelVisible);
            Assert.IsFalse(hud.IsGameOverPanelVisible);
            yield return StopHost(session, nm);
        }

        [UnityTest]
        public IEnumerator Host_CreateRoom_PausesDay_StartResetsDirtyState_GameOverReturnsToLobby_StartAgain()
        {
            yield return LoadCoopScene();
            NetworkManager nm = UnityEngine.Object.FindFirstObjectByType<NetworkManager>();
            NetworkSession session = nm.GetComponent<NetworkSession>();
            LobbyHud hud = UnityEngine.Object.FindFirstObjectByType<LobbyHud>();
            nm.SetSingleton();
            Assert.IsTrue(session.StartHost(TestPort, true));
            yield return WaitUntil(() => nm.IsHost && nm.LocalClient != null && nm.LocalClient.PlayerObject != null, 5f);
            LobbyManager lobby = null;
            DayNightCycle cycle = null;
            EconomyManager economy = null;
            FarmManager farm = null;
            yield return WaitUntil(() => (lobby = UnityEngine.Object.FindFirstObjectByType<LobbyManager>()) != null && lobby.IsSpawned
                && (cycle = UnityEngine.Object.FindFirstObjectByType<DayNightCycle>()) != null && cycle.IsSpawned
                && (economy = UnityEngine.Object.FindFirstObjectByType<EconomyManager>()) != null && economy.IsSpawned
                && (farm = UnityEngine.Object.FindFirstObjectByType<FarmManager>()) != null && farm.IsSpawned, 5f);
            yield return WaitUntil(() => lobby.BoundCycle == cycle && lobby.BoundEconomy == economy && economy.BoundFarm == farm, 3f);
            yield return WaitUntil(() => hud.BoundLobby == lobby, 2f);
            yield return null;

            Assert.IsTrue(session.StartInLobby);
            Assert.AreEqual(LobbyPhase.Lobby, lobby.Phase);
            Assert.AreEqual(0, lobby.RoundNumber);
            Assert.IsTrue(cycle.IsPaused, "Create Room holds the day/night clock paused.");
            Assert.IsTrue(hud.IsLobbyPanelVisible);
            Assert.IsFalse(hud.IsMainPanelVisible);
            Assert.AreEqual("Player 1 (Host) (You)", hud.PlayerListText);
            float frozen = cycle.PhaseRemainingSeconds;
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.AreEqual(frozen, cycle.PhaseRemainingSeconds, 0.0001f, "Paused lobby clock does not tick.");

            // Dirty state while in lobby: economy + farm.
            Assert.AreEqual(EconomyActionResult.Ok, economy.ServerBuySeeds()); // money 20, seeds 4
            ulong actor = nm.LocalClientId;
            Assert.AreEqual(FarmActionResult.Ok, farm.ServerInteract(0, actor)); // sow
            Assert.AreEqual(FarmActionResult.Ok, farm.ServerInteract(0, actor)); // water
            Assert.AreEqual(EconomyActionResult.Ok, economy.ServerAddSpecialMoney(30));

            Button start = hud.transform.Find(Canvas + "LobbyPanel/StartButton").GetComponent<Button>();
            Assert.IsTrue(start.gameObject.activeSelf);
            start.onClick.Invoke();
            yield return WaitUntil(() => lobby.Phase == LobbyPhase.Playing, 2f);
            yield return null;

            Assert.AreEqual(1, lobby.RoundNumber);
            Assert.IsFalse(hud.IsLobbyPanelVisible);
            Assert.IsFalse(cycle.IsPaused);
            Assert.AreEqual(1, cycle.DayNumber);
            Assert.AreEqual(DayNightPhase.Day, cycle.CurrentPhase);
            Assert.AreEqual(1, cycle.ResetEpoch);
            Assert.AreEqual(40, economy.Money);
            Assert.AreEqual(0, economy.SpecialMoney);
            Assert.AreEqual(1, economy.Round);
            Assert.AreEqual(3, economy.DueDay);
            Assert.AreEqual(0, farm.SeedStock);
            Assert.AreEqual(0, farm.RiceStock);
            Assert.AreEqual(FarmPlotState.Empty, farm.GetPlot(0));

            // Dirty again, then real tax game over via overdue rounds (money 40 -> debt -> overdue 3).
            Assert.AreEqual(EconomyActionResult.Ok, economy.ServerBuySeeds()); // money 20
            for (int guard = 0; guard < 6 && !economy.IsGameOver; guard++)
            {
                economy.ServerAdvanceDay(economy.DueDay + 1);
            }
            Assert.IsTrue(economy.IsGameOver);
            yield return WaitUntil(() => lobby.Phase == LobbyPhase.GameOver, 2f);
            yield return null;
            Assert.IsTrue(hud.IsGameOverPanelVisible);
            Assert.IsFalse(hud.IsLobbyPanelVisible);
            Assert.AreEqual(LobbyRules.FormatGameOverTitle(economy.GameOverReason), hud.GameOverTitleText);
            Assert.IsTrue(cycle.IsPaused);
            Assert.IsTrue(economy.IsGameOver, "Returning to lobby does not reset the economy.");

            Button back = hud.transform.Find(Canvas + "GameOverPanel/ReturnToLobbyButton").GetComponent<Button>();
            Assert.IsTrue(back.gameObject.activeSelf);
            back.onClick.Invoke();
            yield return WaitUntil(() => lobby.Phase == LobbyPhase.Lobby, 2f);
            yield return null;
            Assert.IsTrue(hud.IsLobbyPanelVisible);
            Assert.IsTrue(cycle.IsPaused);

            Button startAgain = hud.transform.Find(Canvas + "LobbyPanel/StartButton").GetComponent<Button>();
            startAgain.onClick.Invoke();
            yield return WaitUntil(() => lobby.Phase == LobbyPhase.Playing, 2f);
            yield return null;
            Assert.AreEqual(2, lobby.RoundNumber);
            Assert.AreEqual(2, cycle.ResetEpoch);
            Assert.AreEqual(1, cycle.DayNumber);
            Assert.IsFalse(cycle.IsPaused);
            Assert.AreEqual(40, economy.Money);
            Assert.AreEqual(0, economy.Debt);
            Assert.AreEqual(1, economy.Round);
            Assert.AreEqual(3, economy.DueDay);
            Assert.IsFalse(economy.IsGameOver);
            Assert.IsFalse(farm.IsSeized);
            Assert.AreEqual(FarmPlotState.Empty, farm.GetPlot(0));
            yield return StopHost(session, nm);
        }

        [UnityTest]
        public IEnumerator Host_QuitGame_LeavesSession_AndReturnsToMainMenu()
        {
            yield return LoadCoopScene();
            NetworkManager nm = UnityEngine.Object.FindFirstObjectByType<NetworkManager>();
            NetworkSession session = nm.GetComponent<NetworkSession>();
            LobbyHud hud = UnityEngine.Object.FindFirstObjectByType<LobbyHud>();
            nm.SetSingleton();
            Assert.IsTrue(session.StartHost(TestPort, true));
            yield return WaitUntil(() => nm.IsHost && nm.LocalClient != null && nm.LocalClient.PlayerObject != null, 5f);
            LobbyManager lobby = null;
            yield return WaitUntil(() => (lobby = UnityEngine.Object.FindFirstObjectByType<LobbyManager>()) != null && lobby.IsSpawned, 5f);
            yield return WaitUntil(() => hud.BoundLobby == lobby, 2f);
            yield return null;

            int quitCalled = 0;
            bool activeAtQuit = true;
            hud.QuitHandler = () =>
            {
                quitCalled++;
                activeAtQuit = session.IsActive;
            };

            Button quit = hud.transform.Find(Canvas + "LobbyPanel/QuitButton").GetComponent<Button>();
            Assert.IsTrue(quit.gameObject.activeSelf);
            quit.onClick.Invoke();
            yield return WaitUntil(() => quitCalled == 1, 2f);
            Assert.IsFalse(activeAtQuit, "Quit leaves netcode before the quit handler runs.");
            Assert.IsFalse(session.IsActive);
            Assert.AreEqual(NetworkSession.DisconnectedStatus, session.Status);
            yield return WaitUntil(() => UnityEngine.Object.FindFirstObjectByType<LobbyManager>() == null, 3f);
            yield return null;
            yield return null;
            Assert.IsTrue(hud.IsMainPanelVisible, "Back at the main menu after quitting the room.");
            Assert.IsFalse(hud.IsLobbyPanelVisible);
            Button hostButton = GameObject.Find("ConnectionCanvas/ConnectionPanel/HostButton").GetComponent<Button>();
            Assert.IsTrue(hostButton.interactable, "ConnectionMenu is usable again after leaving.");
        }
    }
}
```

- [ ] **Step 2: รันให้失敗ก่อน**

Run: `unity test --mode PlayMode --filter ChromaDemo.Tests.LobbySceneTests -o TestResults/lobby-scene-fail.xml`
Expected: FAIL — ฉากยังไม่มี `LobbyHud`/`LobbyBootstrap`/label "Create Room"

- [ ] **Step 3: แก้ `Assets/Editor/CoopTestSceneBuilder.cs` — แทรก block lobby ต่อท้าย block ดันเจี้ยนเท่านั้น**

หลังบรรทัด `dungeonBootstrapSo.ApplyModifiedPropertiesWithoutUndo();` (ในฟังก์ชัน `Build()`) และก่อน `EditorSceneManager.MarkSceneDirty(scene);` เพิ่ม:
```csharp
// ---- Plan 6.5: Lobby & Round Reset ----
GameObject lobbyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LobbyManagerPrefabBuilder.PrefabPath);
if (lobbyPrefab == null)
{
    lobbyPrefab = LobbyManagerPrefabBuilder.Build();
}

networkManager.AddNetworkPrefab(lobbyPrefab);
var lobbyHudGo = new GameObject("LobbyHud");
LobbyHud lobbyHud = lobbyHudGo.AddComponent<LobbyHud>();
var lobbyHudSo = new SerializedObject(lobbyHud);
lobbyHudSo.FindProperty("session").objectReferenceValue = session;
lobbyHudSo.ApplyModifiedPropertiesWithoutUndo();
var lobbyBootstrap = networkManagerGo.AddComponent<LobbyBootstrap>();
var lobbyBootstrapSo = new SerializedObject(lobbyBootstrap);
lobbyBootstrapSo.FindProperty("networkManager").objectReferenceValue = networkManager;
lobbyBootstrapSo.FindProperty("lobbyPrefab").objectReferenceValue = lobbyPrefab;
lobbyBootstrapSo.FindProperty("economyHud").objectReferenceValue = economyHud;
lobbyBootstrapSo.ApplyModifiedPropertiesWithoutUndo();
```
- **ห้ามแก้/ลบ/สลับบรรทัดเดิมใด ๆ ใน `CoopTestSceneBuilder.cs`**; `LobbyHud.BuildUi` สร้าง Canvas ใน `Awake` runtime เท่านั้น scene ไม่ต้องมี objects ย่อยของ LobbyCanvas

- [ ] **Step 4: rebuild prefab + ฉาก (ตรวจ Editor ว่างก่อน)**

1. `unity status` → ต้อง PlayMode stopped, sceneDirty=false, ไม่มี instance ซ้อน
2. เรียกเมนู **ChromaDemo > Lobby > Rebuild LobbyManager Prefab** (ถ้ายังไม่มี `Assets/Resources/Network/LobbyManager.prefab`) แล้ว **ChromaDemo > Coop > Rebuild Coop_Test Scene** (หรือ `unity command` ถ้ามีคำสั่งเรียกเมนู)
3. ตรวจ `Assets/Resources/Network/LobbyManager.prefab` และ `Assets/Scenes/Coop_Test.unity` ถูกอัปเดต; ตรวจว่า `CoopTestSceneBuilder.cs` ยังมี block เสียง/เศรษฐกิจ/ไอเทม/ดันเจี้ยนครบทุกบรรทัด

- [ ] **Step 5: รันเทสต์ใหม่ + scene tests เดิมที่เกี่ยวข้อง**

Run:
- `unity test --mode PlayMode --filter ChromaDemo.Tests.LobbySceneTests -o TestResults/lobby-scene-pass.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.CoopSceneTests -o TestResults/coop-scene-pass.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.DayNightSceneTests -o TestResults/daynight-scene-pass.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.EconomySceneTests -o TestResults/economy-scene-pass.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.FarmSceneTests -o TestResults/farm-scene-pass.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.ItemSceneTests -o TestResults/item-scene-pass.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.DungeonSceneTests -o TestResults/dungeon-scene-pass.xml`
- `unity test --mode PlayMode --filter ChromaDemo.Tests.AudioSceneTests -o TestResults/audio-scene-pass.xml`

Expected: PASS ทุกชุด

- [ ] **Step 6: รัน full PlayMode suite**

ตรวจ `unity status` → Run: `unity test --mode PlayMode -o TestResults/plan65-full.xml`
Expected: **passed ทั้งหมด 0 failed** — ไม่น้อยกว่า 355 + 30 = 385 (ถ้าระหว่างทางมีเทสต์ของเพื่อนร่วมทีมเพิ่ม ตัวเลขรวมจะมากกว่านี้; ห้ามมี failed และห้ามมี skipped ในกลุ่มที่เพิ่มใหม่)

- [ ] **Step 7: ตรวจรับมือ 2 อินสแตนซ์ (host = Editor PlayMode, client = Windows build)**

เตรียม: ตรวจ `unity status` ว่าง → สร้าง/ใช้ Windows build ของโปรเจกต์เดิม (Build Settings มี `Coop_Test` เป็นฉากแรก) → เปิดทั้งสองฝั่ง

1. **Main menu / Settings (ทั้งสองฝั่ง ก่อนเชื่อม):** เห็น ConnectionPanel (Host เปลี่ยน label เป็น "Create Room", Join, Leave, IP `127.0.0.1`, port `7777`) + MainPanel (Settings, Quit Game); กด Settings → เลื่อน Master/Music/Ambience/SFX/UI → ได้ยิน/ค่า label เปลี่ยน (`ValueText` เป็น %), กด Reset to Defaults → กลับ 80%/60%/50%/80%/70% และค่าเดิมหลังปิด-เปิดแผง/รีสตาร์ตเกม (PlayerPrefs); กด Close → กลับ MainPanel; ทดสอบ Quit Game บน build → เกมปิดเรียบร้อยไม่มี error ใน Player.log
2. **Create Room (host):** กด "Create Room" → LobbyPanel ขึ้น `LOBBY`, `Player 1 (Host) (You)`, `Players: 1/4 - Press Start when everyone is ready.`, ปุ่ม Start + Settings + Quit Game; HUD วัน/คืนค้างที่ `Day 1 DAY 03:30` (ไม่เดิน), เมาส์ปลดล็อกคลิกปุ่มได้
3. **Join (client):** เปิด build → กด Join (127.0.0.1:7777) → client เข้า LobbyPanel: รายชื่อ `Player 1 (Host)` + `Player 2 (You)`, ไม่มีปุ่ม Start (เห็นข้อความ Waiting for host...), host เห็น `Player 1 (Host) (You)` + `Player 2`, `Players: 2/4`; ทั้งสองฝั่งเลื่อนเมาส์/คลิก Settings ได้, เลื่อน WASD ไม่ขยับตัว (cursor หลุด)
4. **Start:** host กด Start → ทั้งสองฝั่ง LobbyPanel หายไป, เมาส์ล็อกเข้า FPS, `Day 1 03:30` เดิน, เมาส์/คีย์บอร์ดทำงาน; HUD economy/farm/day-night ปกติ; เล่นสั้น ๆ: ซื้อเมล็ด → หว่าน → รดน้ำ → เก็บเงิน/ซื้อของให้ state สกปรก (ซื้อ potion/bag/gear, เก็บ relic ถ้าถึงคืน)
5. **Game Over → Lobby → รอบใหม่:** ระหว่าง Playing ให้ host (Editor) เลือก object ที่มี `LobbyManager` ใน Hierarchy → คลิกขวาที่ component → **DEV: Force Game Over (host)** (หรือปล่อยให้ถึงกำหนดภาษีจริง) → ทั้งสองฝั่งเห็น GameOverPanel `GAME OVER - Farm seized (tax overdue)` (client เห็นข้อความ Returning to Lobby..., host มีปุ่ม Return to Lobby) → รอ 5 วิ (หรือ host กด Return to Lobby) → ทั้งสองฝั่งกลับ LobbyPanel รายชื่อครบ 2 คน; host กด Start → ทั้งสองฝั่งได้ Day 1 03:30 เดิม, Money 40, Debt 0, Tax 100 due Day 3, แปลงว่าง, seeds/rice 0, กระเป๋า/ไอเทม/relic/potion/bag ว่าง, อยู่จุดเกิด lobby ทั้งคู่; ไม่มีเสียงระฆังดังซ้ำหรือบรรยากาศค้างเป็นกลางคืน
6. **Quit/Leave:** client กด Quit Game ใน LobbyPanel → เกมปิด, host เห็นรายชื่อเหลือ `Player 1 (Host) (You)` 1 คน; host ปิดห้องด้วย Leave (ConnectionPanel) → กลับ Main menu สร้างห้องใหม่ (Create Room) ได้; client เปิดใหม่ Join เข้าได้อีกครั้ง; ทดสอบ host กด Quit Game ตอนอยู่ Lobby → กลับสู่ Editor PlayMode หยุด, ไม่ค้าง process
7. **บันทึกผล:** จดผลลงท้าย `docs/superpowers/plans/2026-12-15-lobby-round-reset.md` (หรือรายงานส่งกลับ) พร้อมชื่อไฟล์ XML ของ full suite และหมายเหตุถ้ามีข้อจำกัด

---

## Self-check ของแผน (สำหรับผู้รีวิว)

- **Spec coverage:** scope notes ข้อ 1 (Lobby UI: Create Room/Join/player list/Start) → Task 4/7/8; ข้อ 2 (Settings ตาม API contract lusiO) → Task 1/6/7; ข้อ 3 (Quit Game + leave netcode) → Task 7 (RequestQuit) / Task 8 (scene test + manual); ข้อ 4 (GAME OVER → result → Lobby → Start รอบใหม่) → Task 4/7/8; ข้อ 5 (reset ทั้งเกม + DayNightCycle reset + DungeonManager จบ run + แทน R restart) → Task 2/3/4/5; ข้อควรระวังทีม (ห้ามแตะ Audio/*, AudioNetPrefabBuilder, CoopTestSceneBuilder append-only, editor ว่างก่อน rebuild, unity CLI) → Global Constraints + Task 8; automated tests + manual 2-instance + team coordination → Task 1–8 + ข้อเสนอประสานทีม
- **คำถาม/สิ่งที่ต้องตัดสินใจกับเจ้าของเกม:** (1) label ปุ่ม/labels เป็นภาษาอังกฤษ ("Create Room", "Start", "Settings", "Quit Game") เพราะ `LegacyRuntime.ttf` ไม่มี glyph ไทย — ถ้าต้องการไทยต้องเพิ่มฟอนต์ไทย (Plan 10) ; (2) ระหว่าง Lobby อนุญาตให้ผู้เล่นเดิน/interact ในห้องได้แต่ Start จะ reset ทิ้งหรือไม่ (แผนนี้: ล็อกเมาส์/ห้ามเดินผ่าน cursor แต่ไม่ได้บล็อก interaction ฝั่ง server — greybox); (3) หลัง GAME OVER ให้ auto-return 5 วินาที + host กด Return to Lobby ได้ทันที หรือให้รอ host กดอย่างเดียว; (4) `EconomyRules.GameOverMessage` เปลี่ยนข้อความตัด `[R]` (แก้เทสต์เดิม 3 จุดตาม Task 5) — ยืนยันว่าแก้เทสต์เดิมได้; (5) อยากให้เพิ่ม toggle `CountdownTickEnabled` ในแผงเสียงหรือไม่ (แผนนี้ยังไม่ทำ)
